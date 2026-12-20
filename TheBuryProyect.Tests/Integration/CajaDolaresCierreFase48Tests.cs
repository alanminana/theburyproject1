using AutoMapper;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.8, cierre de la fase:
/// - D48-02: tope del vuelto configurable (permiso, motivo, auditoría; nunca más de US$ 100).
/// - Idempotencia exacta de la recepción: el reintento devuelve el resultado original y una clave con otros datos se rechaza.
/// - D48-04: cobro en dólares pendiente explícito. Una recepción interrumpida no deja un ingreso en pesos inexistente sin resolver.
/// - Atomicidad de la recepción, anulación de la venta, devolución y conciliación de ambas monedas.
/// </summary>
public sealed class CajaDolaresCierreFase48Tests : IDisposable
{
    private const decimal Cotizacion = 1_000m;
    private const int CotizacionId = 77;

    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly CajaService _caja;
    private readonly AuditoriaEnMemoria _auditoria = new();

    public CajaDolaresCierreFase48Tests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = NuevoContexto();
        _context.Database.EnsureCreated();
        _caja = NuevaCaja(_context);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private AppDbContext NuevoContexto(params IInterceptor[] interceptores) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).AddInterceptors(interceptores).Options);

    private static CajaService NuevaCaja(AppDbContext context)
    {
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        return new CajaService(context, mapper, NullLogger<CajaService>.Instance, new StubNotificacionService());
    }

    private sealed class Compuerta(bool abierta) : IPermisosDolares
    {
        public string? MotivoSinCajaDolares() => abierta ? null : "cerrada";
        public string? MotivoSinPactarDolares() => abierta ? null : "cerrada";
    }

    private sealed class CotizacionFija : ICotizacionDeudaProvider
    {
        public Task<CotizacionDeuda?> ObtenerAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<CotizacionDeuda?>(new CotizacionDeuda(Cotizacion, CotizacionId, DateTime.UtcNow, EstadoCotizacionDolar.Vigente));
    }

    private sealed class AuditoriaEnMemoria : ISeguridadAuditoriaService
    {
        public List<(string Modulo, string Accion, string? Detalle)> Eventos { get; } = new();
        public Task RegistrarEventoAsync(string modulo, string accion, string entidad, string? detalle = null)
        {
            Eventos.Add((modulo, accion, detalle));
            return Task.CompletedTask;
        }
        public void AgregarEvento(string modulo, string accion, string entidad, string? detalle = null) => Eventos.Add((modulo, accion, detalle));
        public Task<AuditoriaQueryResult> ConsultarEventosAsync(string? usuario = null, string? modulo = null, string? accion = null,
            DateOnly? desde = null, DateOnly? hasta = null, int skip = 0, int? take = null) => Task.FromResult(new AuditoriaQueryResult());
    }

    /// <summary>Falla al guardar el ingreso en dólares: simula una interrupción entre el egreso en pesos y el ingreso en dólares.</summary>
    private sealed class FallaAlGuardarDolares : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<MovimientoCajaDolares>().Any(e => e.State == EntityState.Added))
                throw new InvalidOperationException("corte simulado");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private CajaDolaresService Dolares(AppDbContext? context = null, bool compuerta = true) =>
        new(context ?? _context, new Compuerta(compuerta), new RelojComercialFake(), NullLogger<CajaDolaresService>.Instance, new CotizacionFija(), _auditoria);

    private async Task<AperturaCaja> AbrirAsync(decimal pesos = 10_000m, string usuario = "cajero")
    {
        var caja = new Caja { Codigo = "C" + Guid.NewGuid().ToString("N")[..6], Nombre = "Caja", Activa = true };
        _context.Cajas.Add(caja);
        await _context.SaveChangesAsync();
        return await _caja.AbrirCajaAsync(new AbrirCajaViewModel { CajaId = caja.Id, MontoInicial = pesos }, usuario);
    }

    private async Task<Venta> VentaCobradaAsync(int aperturaId, decimal total, bool pactadaEnDolares = false)
    {
        var venta = new Venta { Numero = "V-" + Guid.NewGuid().ToString("N")[..6], Estado = EstadoVenta.Confirmada, TipoPago = TipoPago.Efectivo, Total = total };
        if (pactadaEnDolares)
        {
            // CK_Ventas_PactoUsdCompleto: la cotización pactada va con su registro.
            var cotizacion = new DolarCotizacion
            {
                Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
                Compra = Cotizacion, Venta = Cotizacion + 40m, FechaDatoUtc = DateTime.UtcNow, RegistradaUtc = DateTime.UtcNow,
                UltimaVerificacionUtc = DateTime.UtcNow
            };
            _context.CotizacionesDolar.Add(cotizacion);
            await _context.SaveChangesAsync();
            venta.Estado = EstadoVenta.Facturada;   // VP-05: se confirma y se factura en el mismo paso.
            venta.MonedaComercial = CodigoMoneda.USD;
            venta.TotalPactadoUsd = total / Cotizacion;
            venta.CotizacionPactada = Cotizacion;
            venta.CotizacionPactadaId = cotizacion.Id;
        }
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();
        _context.MovimientosCaja.Add(new MovimientoCaja
        {
            AperturaCajaId = aperturaId, Tipo = TipoMovimientoCaja.Ingreso, Concepto = ConceptoMovimientoCaja.VentaEfectivo, Monto = total,
            Descripcion = "Venta", Referencia = venta.Numero, VentaId = venta.Id, TipoPago = TipoPago.Efectivo, Usuario = "cajero",
            FechaMovimiento = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();
        return venta;
    }

    private static RecepcionDolares Pedido(int aperturaId, decimal usd, int? ventaId = null, int cotizacionId = CotizacionId, Guid? clave = null) =>
        new(aperturaId, usd, ventaId, null, cotizacionId, clave ?? Guid.NewGuid());

    private async Task FijarTopeAsync(decimal usd)
    {
        var config = await _context.ConfiguracionesMoneda.SingleAsync();
        config.VueltoMaximoUsd = usd;
        await _context.SaveChangesAsync();
    }

    private Task<CierreCaja> CerrarAsync(int aperturaId, decimal efectivo, decimal? dolares) =>
        _caja.CerrarCajaAsync(new CerrarCajaViewModel { AperturaCajaId = aperturaId, EfectivoContado = efectivo, DolaresContados = dolares }, "cajero");

    // ---------------------------------------------------------------- idempotencia exacta

    [Fact]
    public async Task Reintento_DevuelveExactamenteElResultadoOriginal_ConVuelto()
    {
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 145_500m);
        var clave = Guid.NewGuid();

        var original = await Dolares().RecibirAsync(Pedido(apertura.Id, 150m, venta.Id, clave: clave), "cajero");
        var reintento = await Dolares().RecibirAsync(Pedido(apertura.Id, 150m, venta.Id, clave: clave), "cajero");

        Assert.False(original.EsReintento);
        Assert.True(reintento.EsReintento);
        Assert.Equal((original.Movimiento.Id, original.TipoCambio, original.EquivalentePesos, original.AplicadoPesos, original.VueltoPesos),
            (reintento.Movimiento.Id, reintento.TipoCambio, reintento.EquivalentePesos, reintento.AplicadoPesos, reintento.VueltoPesos));
        Assert.Equal((150_000m, 145_500m, 4_500m), (reintento.EquivalentePesos, reintento.AplicadoPesos, reintento.VueltoPesos));
        Assert.Single(_context.MovimientosCajaDolares);
    }

    [Fact]
    public async Task MismaClave_ConOtrosDatos_SeRechaza_SinRegistrarNada()
    {
        var apertura = await AbrirAsync(pesos: 500_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 300_000m);
        var otraVenta = await VentaCobradaAsync(apertura.Id, 300_000m);
        var clave = Guid.NewGuid();
        await Dolares().RecibirAsync(Pedido(apertura.Id, 100m, venta.Id, clave: clave), "cajero");

        foreach (var distinto in new[]
                 {
                     Pedido(apertura.Id, 120m, venta.Id, clave: clave),                          // otro importe
                     Pedido(apertura.Id, 100m, otraVenta.Id, clave: clave),                     // otra operación
                     Pedido(apertura.Id, 100m, venta.Id, cotizacionId: CotizacionId + 1, clave: clave) // otra cotización
                 })
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Dolares().RecibirAsync(distinto, "cajero"));
            Assert.Contains("otros datos", ex.Message);
        }
        var otroUsuario = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Dolares().RecibirAsync(Pedido(apertura.Id, 100m, venta.Id, clave: clave), "otro"));
        Assert.Contains("otros datos", otroUsuario.Message);

        Assert.Single(_context.MovimientosCajaDolares);
        Assert.Equal(1, await _context.MovimientosCaja.CountAsync(m => m.Concepto == ConceptoMovimientoCaja.CambioMoneda));
    }

    [Fact]
    public async Task Reintento_DeUnaRecepcionHistoricaSinVueltoGuardado_SeRechazaConMensajePropio_SinRegistrarNada()
    {
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 145_500m);
        var clave = Guid.NewGuid();
        var original = await Dolares().RecibirAsync(Pedido(apertura.Id, 150m, venta.Id, clave: clave), "cajero");
        // Registro anterior a la columna (la migración deja NULL las recepciones que tuvieron vuelto).
        await _context.Database.ExecuteSqlRawAsync("UPDATE MovimientosCajaDolares SET VueltoPesos = NULL WHERE Id = {0}", original.Movimiento.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Dolares().RecibirAsync(Pedido(apertura.Id, 150m, venta.Id, clave: clave), "cajero"));
        Assert.Contains("ya estaba registrada", ex.Message);
        Assert.DoesNotContain("otros datos", ex.Message);
        Assert.Single(_context.MovimientosCajaDolares.AsNoTracking());
        Assert.Equal(1, await _context.MovimientosCaja.CountAsync(m => m.Concepto == ConceptoMovimientoCaja.CambioMoneda));
    }

    // ---------------------------------------------------------------- D48-02: tope configurable

    [Fact]
    public async Task TopeConfigurado_LimitaElVuelto()
    {
        await FijarTopeAsync(10m); // US$ 10 = $ 10.000
        var apertura = await AbrirAsync(pesos: 500_000m);
        Assert.Equal(10m, await Dolares().ObtenerVueltoMaximoUsdAsync());

        var bajoTope = await VentaCobradaAsync(apertura.Id, 145_500m);  // vuelto $ 4.500
        var r = await Dolares().RecibirAsync(Pedido(apertura.Id, 150m, bajoTope.Id), "cajero");
        Assert.Equal(4_500m, r.VueltoPesos);

        var enElTope = await VentaCobradaAsync(apertura.Id, 140_000m);  // vuelto $ 10.000 = el tope: se rechaza (tiene que ser menor)
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Dolares().RecibirAsync(Pedido(apertura.Id, 150m, enElTope.Id), "cajero"));
        Assert.Contains($"US$ {10m:N2}", ex.Message);
    }

    [Fact]
    public async Task TopePorDefecto_EsCienDolares()
    {
        Assert.Equal(100m, (await _context.ConfiguracionesMoneda.AsNoTracking().SingleAsync()).VueltoMaximoUsd);
        Assert.Equal(100m, await Dolares().ObtenerVueltoMaximoUsdAsync());
    }

    [Fact]
    public async Task CambiarTope_ExigePermisoMotivoYRango_YQuedaAuditado()
    {
        var sinPermiso = new VueltoDolaresConfiguracion(_context, new PermisosCurrentUserService(), _auditoria);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sinPermiso.CambiarAsync(50m, "motivo válido"));

        var config = new VueltoDolaresConfiguracion(_context, new PermisosCurrentUserService("moneda.configure"), _auditoria);
        await Assert.ThrowsAsync<ArgumentException>(() => config.CambiarAsync(50m, "no"));
        await Assert.ThrowsAsync<ArgumentException>(() => config.CambiarAsync(150m, "motivo válido"));
        await Assert.ThrowsAsync<ArgumentException>(() => config.CambiarAsync(0.5m, "motivo válido"));
        await Assert.ThrowsAsync<ArgumentException>(() => config.CambiarAsync(50.005m, "motivo válido"));
        Assert.Empty(_auditoria.Eventos);

        await config.CambiarAsync(50m, "Prueba de la regla comercial");

        Assert.Equal(50m, (await config.ObtenerAsync()).VueltoMaximoUsd);
        var evento = Assert.Single(_auditoria.Eventos);
        Assert.Equal(("moneda", VueltoDolaresConfiguracion.AccionAuditoria), (evento.Modulo, evento.Accion));
        Assert.Contains("US$ 100,00 → US$ 50,00", evento.Detalle);
        Assert.Contains("aprobación comercial", evento.Detalle);
    }

    // ---------------------------------------------------------------- D48-04: cobro en dólares pendiente

    [Fact]
    public async Task Declarado_SinRecibir_BloqueaElCierre_YAlCompletarseCierra()
    {
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);

        var declaracion = await Dolares().DeclararAsync(apertura.Id, venta.Id, null, "cajero");
        Assert.Equal(EstadoCobroDolaresPendiente.Pendiente, declaracion.Estado);
        // Declarar otra vez devuelve la misma declaración.
        Assert.Equal(declaracion.Id, (await Dolares().DeclararAsync(apertura.Id, venta.Id, null, "cajero")).Id);

        // El turno no cierra con un ingreso en pesos que en realidad fueron dólares.
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CerrarAsync(apertura.Id, 160_000m, null));
        Assert.Contains(venta.Numero, ex.Message);
        Assert.False((await _context.AperturasCaja.AsNoTracking().SingleAsync(a => a.Id == apertura.Id)).Cerrada);

        await Dolares().RecibirAsync(Pedido(apertura.Id, 150m, venta.Id), "cajero");
        Assert.Equal(EstadoCobroDolaresPendiente.Completado,
            (await _context.CobrosDolaresPendientes.AsNoTracking().SingleAsync()).Estado);

        // Pesos: fondo (la venta entró y salió por el cambio); dólares: 150.
        var cierre = await CerrarAsync(apertura.Id, 10_000m, 150m);
        Assert.False(cierre.TieneDiferencia);
        Assert.Equal(0m, cierre.ArqueoDolaresDiferencia);
    }

    [Fact]
    public async Task RecepcionParcial_QuedaPendiente_YSoloSeResuelveDescartandoConMotivo()
    {
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);

        await Dolares().RecibirAsync(Pedido(apertura.Id, 100m, venta.Id), "cajero");   // cubre $ 100.000 de $ 150.000
        var pendiente = await _context.CobrosDolaresPendientes.AsNoTracking().SingleAsync();
        Assert.Equal((EstadoCobroDolaresPendiente.Pendiente, (int?)venta.Id), (pendiente.Estado, pendiente.VentaId));
        await Assert.ThrowsAsync<InvalidOperationException>(() => CerrarAsync(apertura.Id, 60_000m, 100m));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Dolares().DescartarAsync(pendiente.Id, "no", "cajero"));
        await Dolares().DescartarAsync(pendiente.Id, "El cliente pagó el resto en pesos", "cajero");

        var descartado = await _context.CobrosDolaresPendientes.AsNoTracking().SingleAsync();
        Assert.Equal((EstadoCobroDolaresPendiente.Descartado, "cajero", "El cliente pagó el resto en pesos"),
            (descartado.Estado, descartado.ResueltoPor, descartado.MotivoDescarte));
        var evento = Assert.Single(_auditoria.Eventos);
        Assert.Equal(CajaDolaresService.AccionDescarte, evento.Accion);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Dolares().DescartarAsync(pendiente.Id, "otra vez el motivo", "cajero"));

        // Pesos: 10.000 + 150.000 − 100.000 = 60.000; dólares: 100.
        var cierre = await CerrarAsync(apertura.Id, 60_000m, 100m);
        Assert.False(cierre.TieneDiferencia);
    }

    [Fact]
    public async Task CobroPendiente_QuienNoTieneCajaDolares_LoDescarta_YLaCajaCierra()
    {
        // V-2: el pendiente bloquea el cierre; resolverlo nunca depende del permiso de operar dólares billete (caja.dolares).
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);
        await Dolares().RecibirAsync(Pedido(apertura.Id, 100m, venta.Id), "cajero");   // cubre $ 100.000 de $ 150.000
        var pendiente = await _context.CobrosDolaresPendientes.AsNoTracking().SingleAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Dolares(compuerta: false).RecibirAsync(Pedido(apertura.Id, 50m, venta.Id), "otro"));
        await Dolares(compuerta: false).DescartarAsync(pendiente.Id, "El cliente pagó el resto en pesos", "otro");

        var cierre = await CerrarAsync(apertura.Id, 60_000m, 100m);
        Assert.False(cierre.TieneDiferencia);
    }

    [Fact]
    public async Task Declarar_OperacionCubierta_OCompuertaCerrada_SeRechaza()
    {
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);
        await Dolares().RecibirAsync(Pedido(apertura.Id, 150m, venta.Id), "cajero");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Dolares().DeclararAsync(apertura.Id, venta.Id, null, "cajero"));
        Assert.Contains("ya está cubierta", ex.Message);

        var otra = await VentaCobradaAsync(apertura.Id, 1_000m);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Dolares(compuerta: false).DeclararAsync(apertura.Id, otra.Id, null, "cajero"));
        Assert.Empty(_context.CobrosDolaresPendientes);
    }

    [Fact]
    public async Task VentaPactadaEnDolares_CobradaEnPesos_NoDeclaraNiRecibeDolaresDespues_YLaCajaCierra()
    {
        // Fase 4.9: los dólares de una venta pactada en USD se reciben al confirmarla. Declarar después dejaba un pendiente que bloqueaba el
        // cierre y que la recepción siempre rechazaba.
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m, pactadaEnDolares: true);

        Assert.True((await Dolares().ObtenerPendienteAsync(apertura.Id, venta.Id, null)).VentaPactadaEnDolares);
        var declarar = await Assert.ThrowsAsync<InvalidOperationException>(() => Dolares().DeclararAsync(apertura.Id, venta.Id, null, "cajero"));
        Assert.Equal(CajaDolaresService.MotivoVentaPactadaUsd, declarar.Message);
        Assert.Empty(_context.CobrosDolaresPendientes);
        var recibir = await Assert.ThrowsAsync<InvalidOperationException>(() => Dolares().RecibirAsync(Pedido(apertura.Id, 150m, venta.Id), "cajero"));
        Assert.Equal(CajaDolaresService.MotivoVentaPactadaUsd, recibir.Message);
        Assert.Empty(_context.MovimientosCajaDolares);

        // Una venta en pesos conserva la recepción posterior.
        var enPesos = await VentaCobradaAsync(apertura.Id, 1_000m);
        Assert.False((await Dolares().ObtenerPendienteAsync(apertura.Id, enPesos.Id, null)).VentaPactadaEnDolares);

        var cierre = await CerrarAsync(apertura.Id, 161_000m, null);
        Assert.False(cierre.TieneDiferencia);
    }

    [Fact]
    public async Task VentaCanceladaConCobroDeclarado_ElCierreLaResuelve_YRevierteEnPesos()
    {
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);
        await Dolares().DeclararAsync(apertura.Id, venta.Id, null, "cajero");

        // Cancelación: la caja revierte el ingreso en pesos y la venta deja de admitir dólares.
        await _caja.RegistrarContramovimientoVentaAsync(venta.Id, venta.Numero, "cancelada", "cajero");
        var v = await _context.Ventas.SingleAsync(x => x.Id == venta.Id);
        v.Estado = EstadoVenta.Cancelada;
        await _context.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Dolares().RecibirAsync(Pedido(apertura.Id, 150m, venta.Id), "cajero"));

        var cierre = await CerrarAsync(apertura.Id, 10_000m, null);
        Assert.False(cierre.TieneDiferencia);
        Assert.Equal(EstadoCobroDolaresPendiente.OperacionAnulada, (await _context.CobrosDolaresPendientes.AsNoTracking().SingleAsync()).Estado);
    }

    [Fact]
    public async Task VentaCanceladaDespuesDeRecibirDolares_DevuelvePesos_YLosDolaresQuedanEnCaja()
    {
        var apertura = await AbrirAsync(pesos: 200_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 145_500m);
        await Dolares().RecibirAsync(Pedido(apertura.Id, 150m, venta.Id), "cajero");   // vuelto $ 4.500

        await _caja.RegistrarContramovimientoVentaAsync(venta.Id, venta.Numero, "cancelada", "cajero");

        // D48-01/D48-05: la venta es en pesos; la reversión devuelve pesos. Los dólares ya se cambiaron y siguen en el libro de dólares.
        // Pesos: 200.000 + 145.500 − 150.000 (cambio) − 145.500 (reversión) = 50.000.
        Assert.Equal(50_000m, await _caja.CalcularSaldoActualAsync(apertura.Id));
        Assert.Equal(150m, (await Dolares().ObtenerResumenAsync(apertura.Id)).Esperado);
        var cierre = await CerrarAsync(apertura.Id, 50_000m, 150m);
        Assert.False(cierre.TieneDiferencia);
        Assert.Equal(0m, cierre.ArqueoDolaresDiferencia);
    }

    /// <summary>
    /// El egreso en pesos de un reembolso no toca el libro de dólares. Desde la etapa 2 (decisión 5) la parte cobrada en dólares billete se devuelve
    /// en dólares: ese reparto lo hace DevolucionService (ver DevolucionMonedaPagadaTests) y a la caja en pesos solo le llega la parte en pesos.
    /// </summary>
    [Fact]
    public async Task EgresoEnPesosDeUnReembolso_NoTocaLosDolares()
    {
        var apertura = await AbrirAsync(pesos: 200_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);
        await Dolares().RecibirAsync(Pedido(apertura.Id, 150m, venta.Id), "cajero");

        await _caja.RegistrarMovimientoDevolucionAsync(1, venta.Id, venta.Numero, "DEV-1", 30_000m, "cajero");

        Assert.Equal(170_000m, await _caja.CalcularSaldoActualAsync(apertura.Id));
        Assert.Equal(150m, (await Dolares().ObtenerResumenAsync(apertura.Id)).Esperado);
    }

    // ---------------------------------------------------------------- atomicidad

    [Fact]
    public async Task CorteEntreElEgresoEnPesosYElIngresoEnDolares_NoDejaNada()
    {
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);

        using (var conCorte = NuevoContexto(new FallaAlGuardarDolares()))
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                Dolares(conCorte).RecibirAsync(Pedido(apertura.Id, 150m, venta.Id), "cajero"));
            Assert.Equal("corte simulado", ex.Message);
        }

        // La transacción de la recepción se revirtió completa: ni el egreso en pesos ni el ingreso en dólares.
        Assert.False(await _context.MovimientosCaja.AsNoTracking().AnyAsync(m => m.Concepto == ConceptoMovimientoCaja.CambioMoneda));
        Assert.Empty(_context.MovimientosCajaDolares.AsNoTracking());
        Assert.Equal(160_000m, await _caja.CalcularSaldoActualAsync(apertura.Id));
    }

    // ---------------------------------------------------------------- conciliación

    [Fact]
    public async Task Conciliacion_ElCambioPorDolaresFiguraComoEgresoEnEfectivo()
    {
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 145_500m);
        await Dolares().RecibirAsync(Pedido(apertura.Id, 150m, venta.Id), "cajero");

        var movimientos = await _context.MovimientosCaja.AsNoTracking().Where(m => m.AperturaCajaId == apertura.Id).ToListAsync();
        var fisico = CajaService.CalcularResumenFisico(await _context.AperturasCaja.AsNoTracking()
            .Include(a => a.Movimientos).SingleAsync(a => a.Id == apertura.Id));

        // Efectivo esperado = fondo + venta − cambio (que incluye el vuelto) = 10.000 + 145.500 − 150.000.
        Assert.Equal(5_500m, fisico.CajaFisicaEsperada);
        var cambio = Assert.Single(movimientos, m => m.Concepto == ConceptoMovimientoCaja.CambioMoneda);
        Assert.Equal((TipoMovimientoCaja.Egreso, TipoPago.Efectivo, 150_000m), (cambio.Tipo, cambio.TipoPago, cambio.Monto));
    }
}
