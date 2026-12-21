using System.Security.Claims;
using AutoMapper;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Services.Validators;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.2: circuito de otorgamiento de un crédito en dólares (solo laboratorio), con los servicios reales (VentaService, CreditoService,
/// FinancialCalculationService, ValidacionVentaService) sobre SQLite. La compuerta general sigue cerrada por los lectores pendientes: acá se
/// reemplaza ÚNICAMENTE la compuerta y la cotización por dobles controlados; las barreras de guardado y los filtros son los de producción.
/// </summary>
public sealed partial class OtorgamientoDolaresTests : IDisposable
{
    private const decimal Cotizacion = 1_000m;

    private readonly SqliteConnection _conn;
    private readonly AppDbContext _ctx;
    private readonly HttpContextAccessor _accessor = new();
    private readonly UsuarioDolares _usuario = new();
    private readonly CompuertaControlada _compuerta;
    private readonly CotizacionControlada _cotizaciones = new();
    private readonly StubCajaConAnticipo _caja;
    private readonly AuditoriaFalsa _auditoria = new();
    private readonly VentaService _ventas;
    private readonly HabilitacionCreditosDolares _habilitacion;
    private readonly CreditoService _creditos;
    private Cliente _cliente = null!;
    private Producto _producto = null!;

    public OtorgamientoDolaresTests()
    {
        _conn = new SqliteConnection("DataSource=:memory:");
        _conn.Open();
        _ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options, _accessor);
        _ctx.Database.EnsureCreated();
        // SQLite guarda los decimales como texto: los CHECK de importes en dólares (comparaciones y sumas) comparan texto o float y dan falsos rechazos.
        // Los CHECK reales se prueban en SQL Server (CreditosDolaresSqlServerTests); acá se prueba la lógica del servicio.
        _ctx.Database.ExecuteSqlRaw("PRAGMA ignore_check_constraints = ON");
        _compuerta = new CompuertaControlada(_ctx);

        var creditoDisponible = new CreditoDisponibleService(_ctx, NullLogger<CreditoDisponibleService>.Instance, _cotizaciones);
        var garante = new GaranteService(_ctx, NullLogger<GaranteService>.Instance);
        var aptitud = new ClienteAptitudService(_ctx, NullLogger<ClienteAptitudService>.Instance, creditoDisponible, garante);
        var validacion = new ValidacionVentaService(
            _ctx, aptitud, new FakeSituacionCrediticiaBcraService(), NullLogger<ValidacionVentaService>.Instance);

        var apertura = SembrarCaja();
        _caja = new StubCajaConAnticipo(apertura) { Contexto = _ctx };
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        var financiero = new FinancialCalculationService();
        _habilitacion = new HabilitacionCreditosDolares(_ctx, _usuario, _auditoria, _compuerta);
        HabilitarDolares(planes: Enumerable.Range(1, 24));

        _ventas = new VentaService(
            _ctx, mapper, NullLogger<VentaService>.Instance,
            new StubAlertaStock(), new StubMovimientoStock(), financiero, new VentaValidator(),
            new VentaNumberGenerator(_ctx, NullLogger<VentaNumberGenerator>.Instance),
            new PrecioVigenteResolver(_ctx), _usuario, validacion, _caja, creditoDisponible,
            new StubContratoVentaCreditoService(), new StubConfiguracionPagoServiceVenta(),
            compuertaDolares: _compuerta, cotizacionesDolares: _cotizaciones, habilitacionDolares: _habilitacion);

        _creditos = new CreditoService(
            _ctx, mapper, NullLogger<CreditoService>.Instance, financiero, _caja, creditoDisponible, _usuario,
            compuertaDolares: _compuerta, cotizacionesDolares: _cotizaciones, auditoria: _auditoria, habilitacionDolares: _habilitacion);

        ComoUsuario("super.admin", superAdmin: true);
    }

    public void Dispose()
    {
        _ctx.Dispose();
        _conn.Dispose();
    }

    // ---------------------------------------------------------------- escenario

    private AperturaCaja SembrarCaja()
    {
        var caja = new Caja { Codigo = "C42", Nombre = "Caja 4.2", RowVersion = new byte[8] };
        _ctx.Cajas.Add(caja);
        _ctx.SaveChanges();
        var apertura = new AperturaCaja { CajaId = caja.Id, UsuarioApertura = "x", MontoInicial = 0m, Cerrada = false, RowVersion = new byte[8] };
        _ctx.AperturasCaja.Add(apertura);
        _ctx.SaveChanges();
        return apertura;
    }

    /// <summary>C-15: habilitación global y planes que admiten dólares (sembrado directo: la habilitación real por SuperAdmin se prueba aparte).</summary>
    private void HabilitarDolares(IEnumerable<int> planes, bool global = true)
    {
        var config = _ctx.ConfiguracionesMoneda.Single(c => c.Id == ConfiguracionMoneda.IdUnico);
        config.CreditosEnDolaresHabilitados = global;
        foreach (var cuotas in planes)
        {
            var plan = _ctx.ConfiguracionCreditoPersonalCuotas.FirstOrDefault(p => p.CantidadCuotas == cuotas);
            if (plan is null)
                _ctx.ConfiguracionCreditoPersonalCuotas.Add(new ConfiguracionCreditoPersonalCuota { CantidadCuotas = cuotas, Activo = true, PermiteDolares = true, Orden = cuotas, TasaMensualUsd = 10m });
            else
            {
                plan.PermiteDolares = true;
                plan.TasaMensualUsd ??= 10m;   // 4.7: la tasa en dólares es propia del plan (la de las pruebas de 4.2 era 10 %)
            }
        }
        _ctx.SaveChanges();
        _ctx.ChangeTracker.Clear();
    }

    private void ComoUsuario(string nombre, bool superAdmin)
    {
        _usuario.Nombre = nombre;
        _usuario.EsSuperAdmin = superAdmin;
        _accessor.HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, nombre) }, "test"))
        };
    }

    private async Task SembrarAsync()
    {
        _ctx.Set<ConfiguracionCredito>().Add(new ConfiguracionCredito
        {
            ReferenciasVerificadasMinimas = 0, ValidarDocumentacion = false, ValidarLimiteCredito = false, ValidarMora = false
        });
        (await _ctx.PuntajesCreditoLimite.FindAsync(1))!.LimiteMonto = 1_000_000m;
        _cliente = new Cliente
        {
            Nombre = "Ana", Apellido = "Dolares", TipoDocumento = "DNI",
            NumeroDocumento = Guid.NewGuid().ToString("N")[..8], Telefono = "3415551000",
            NivelRiesgo = NivelRiesgoCredito.AprobadoTotal, PuntajeCliente = 1, Activo = true,
            CuilCuit = "20123456786", SituacionCrediticiaBcra = 1, SituacionCrediticiaConsultaOk = true,
            SituacionCrediticiaUltimaConsultaUtc = DateTime.UtcNow.AddDays(-1),
            SituacionCrediticiaBcraUltimoExito = 1, SituacionCrediticiaUltimoExitoUtc = DateTime.UtcNow.AddDays(-1)
        };
        _ctx.Clientes.Add(_cliente);
        var sufijo = Guid.NewGuid().ToString("N")[..8];
        var categoria = new Categoria { Codigo = $"C{sufijo}", Nombre = $"Cat {sufijo}", Activo = true };
        var marca = new Marca { Codigo = $"M{sufijo}", Nombre = $"Mar {sufijo}", Activo = true };
        _ctx.Categorias.Add(categoria);
        _ctx.Marcas.Add(marca);
        await _ctx.SaveChangesAsync();
        _producto = new Producto
        {
            Codigo = $"P{sufijo}", Nombre = $"Prod {sufijo}", CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 500m, PrecioVenta = 1_000m, StockActual = 10m, PorcentajeIVA = 21m, Activo = true
        };
        _ctx.Productos.Add(_producto);
        await _ctx.SaveChangesAsync();
    }

    /// <summary>Crea la venta a crédito por el servicio real (queda con su crédito PendienteConfiguracion) y devuelve ids y total.</summary>
    private async Task<(int VentaId, int CreditoId, decimal Total)> NuevaVentaAsync(int cantidad = 3)
    {
        var creada = await _ventas.CreateAsync(new VentaViewModel
        {
            ClienteId = _cliente.Id, FechaVenta = DateTime.UtcNow, Estado = EstadoVenta.Cotizacion, TipoPago = TipoPago.CreditoPersonal,
            Detalles = new List<VentaDetalleViewModel>
            {
                new() { ProductoId = _producto.Id, Cantidad = cantidad, PrecioUnitario = 1_000m, Subtotal = 1_000m * cantidad }
            }
        });
        var venta = await _ctx.Ventas.AsNoTracking().FirstAsync(v => v.Id == creada.Id);
        Assert.NotNull(venta.CreditoId);
        return (venta.Id, venta.CreditoId!.Value, venta.Total);
    }

    private ConfiguracionCreditoComando Comando(
        int ventaId, int creditoId, decimal total, ModalidadCredito modalidad, decimal anticipo = 1_000m, int cuotas = 4,
        bool acepta = true, int? cotizacionId = null, decimal gastos = 0m) => new()
    {
        CreditoId = creditoId, VentaId = ventaId, Monto = total, Anticipo = anticipo, CantidadCuotas = cuotas, TasaMensual = 10m,
        GastosAdministrativos = gastos, FechaPrimeraCuota = DateTime.UtcNow.Date.AddMonths(1),
        MetodoCalculo = MetodoCalculoCredito.Global, FuenteConfiguracion = FuenteConfiguracionCredito.Global,
        CuotasMinPermitidas = 1, CuotasMaxPermitidas = 24, Modalidad = modalidad, AceptaDolares = acepta,
        TipoCambioAceptadoId = modalidad == ModalidadCredito.Dolares ? (cotizacionId ?? _cotizaciones.Actual?.Id) : null
    };

    private async Task<Credito> CreditoAsync(int id)
    {
        _ctx.ChangeTracker.Clear();
        return await _ctx.Creditos.ConCreditosEnDolares().AsNoTracking().Include(c => c.Cuotas).FirstAsync(c => c.Id == id);
    }

    private async Task<Venta> VentaAsync(int id)
    {
        _ctx.ChangeTracker.Clear();
        return await _ctx.Ventas.AsNoTracking().FirstAsync(v => v.Id == id);
    }

    /// <summary>Venta + crédito en dólares Configurado, listo para confirmar.</summary>
    private async Task<(int VentaId, int CreditoId, decimal Total)> ConfiguradaEnDolaresAsync(decimal anticipo = 1_000m, int cuotas = 4)
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares, anticipo, cuotas));
        _ctx.ChangeTracker.Clear();
        return v;
    }

    // ---------------------------------------------------------------- configurar en dólares

    [Fact]
    public async Task Configurar_EnDolares_ConvierteUnaVezConLaCotizacionAceptadaYRegistraQuienAcepto()
    {
        var v = await ConfiguradaEnDolaresAsync(anticipo: 1_000m);

        var credito = await CreditoAsync(v.CreditoId);
        var financiadoPesos = v.Total - 1_000m;
        Assert.Equal(ModalidadCredito.Dolares, credito.Modalidad);
        Assert.Equal(EstadoCredito.Configurado, credito.Estado);
        Assert.Equal(financiadoPesos, credito.MontoAprobado);
        Assert.Equal(CreditoDolaresCalculador.ConvertirFinanciadoAUsd(financiadoPesos, Cotizacion), credito.MontoFinanciadoUsd);
        Assert.Equal(credito.MontoFinanciadoUsd, credito.SaldoPendienteUsd);
        Assert.Equal(Cotizacion, credito.TipoCambioOrigen);
        Assert.Equal(_cotizaciones.Actual!.Id, credito.TipoCambioOrigenId);
        Assert.Equal("super.admin", credito.AceptacionDolaresPor);
        Assert.NotNull(credito.AceptacionDolaresUtc);
        Assert.Empty(credito.Cuotas);
    }

    [Fact]
    public async Task Configurar_EnPesos_NoCambiaNada_YNoNecesitaLaCompuertaNiSuperAdmin()
    {
        await SembrarAsync();
        _compuerta.Abierta = false;
        ComoUsuario("vendedor", superAdmin: false);
        var v = await NuevaVentaAsync();

        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.PesosFijos));

        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(ModalidadCredito.PesosFijos, credito.Modalidad);
        Assert.Null(credito.MontoFinanciadoUsd);
        Assert.Null(credito.TipoCambioOrigen);
        Assert.Null(credito.AceptacionDolaresPor);
        Assert.Equal(v.Total - 1_000m, credito.MontoAprobado);
    }

    [Fact]
    public async Task Configurar_EnDolares_SinSuperAdminAutenticado_SeRechazaYNoSePersisteNada()
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();
        ComoUsuario("vendedor", superAdmin: false);

        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() =>
            _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares)));

        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(ModalidadCredito.PesosFijos, credito.Modalidad);
        Assert.Equal(EstadoCredito.PendienteConfiguracion, credito.Estado);
        Assert.Null(credito.MontoFinanciadoUsd);
    }

    [Fact]
    public async Task Configurar_EnDolares_ConLaCompuertaCerrada_SeRechaza()
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();
        _compuerta.Abierta = false;

        var ex = await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() =>
            _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares)));

        Assert.Equal(CompuertaControlada.MotivoCerrada, ex.Message);
        Assert.Equal(EstadoCredito.PendienteConfiguracion, (await CreditoAsync(v.CreditoId)).Estado);
    }

    [Fact]
    public async Task Configurar_EnDolares_SinAceptacionExpresaDelCliente_SeRechaza()
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();

        var ex = await Assert.ThrowsAsync<ConfiguracionCreditoRechazadaException>(() =>
            _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares, acepta: false)));

        Assert.Contains("aceptación expresa", ex.Message);
        Assert.Equal(ModalidadCredito.PesosFijos, (await CreditoAsync(v.CreditoId)).Modalidad);
    }

    [Fact]
    public async Task Configurar_EnDolares_ConGastosAdministrativosDelFormulario_SeRechaza_PorqueSalenDelPlan()
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();

        var ex = await Assert.ThrowsAsync<ConfiguracionCreditoRechazadaException>(() =>
            _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares, gastos: 50m)));

        Assert.Contains("configuración del plan", ex.Message);   // 4.7: los gastos en dólares salen del plan, no del formulario
    }

    [Fact]
    public async Task Configurar_EnDolares_ConUnaCotizacionDistintaDeLaQueVioElCliente_PideNuevaAceptacionYNoGuardaNada()
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();
        var mostradaId = _cotizaciones.Actual!.Id;
        _cotizaciones.Publicar(1_050m);

        var ex = await Assert.ThrowsAsync<CotizacionCambioDuranteOtorgamientoException>(() =>
            _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares, cotizacionId: mostradaId)));

        Assert.Equal(1_050m, ex.CotizacionVigente);
        Assert.Equal(_cotizaciones.Actual!.Id, ex.CotizacionVigenteId);
        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(ModalidadCredito.PesosFijos, credito.Modalidad);
        Assert.Equal(EstadoCredito.PendienteConfiguracion, credito.Estado);
        Assert.Null(credito.TipoCambioOrigen);
    }

    [Fact]
    public async Task Configurar_EnDolares_SinIndicarLaCotizacionAceptada_SeRechaza()
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();
        var cmd = new ConfiguracionCreditoComando
        {
            CreditoId = v.CreditoId, VentaId = v.VentaId, Monto = v.Total, Anticipo = 0m, CantidadCuotas = 4, TasaMensual = 10m,
            FechaPrimeraCuota = DateTime.UtcNow.Date.AddMonths(1), MetodoCalculo = MetodoCalculoCredito.Global,
            FuenteConfiguracion = FuenteConfiguracionCredito.Global, CuotasMinPermitidas = 1, CuotasMaxPermitidas = 24,
            Modalidad = ModalidadCredito.Dolares, AceptaDolares = true, TipoCambioAceptadoId = null
        };

        await Assert.ThrowsAsync<CotizacionCambioDuranteOtorgamientoException>(() => _creditos.ConfigurarCreditoAsync(cmd));
    }

    [Fact]
    public async Task Configurar_EnDolares_ConUnaCotizacionVencida_NuncaSeOtorga()
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();
        _cotizaciones.Actual = _cotizaciones.Actual! with { Estado = EstadoCotizacionDolar.Desactualizada };
        _compuerta.Abierta = true; // la compuerta de producción también la rechazaría; acá se prueba la verificación propia del servicio

        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() =>
            _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares)));
    }

    // ---------------------------------------------------------------- modalidad inmutable

    [Fact]
    public async Task Modalidad_UnaVezConfiguradoEnDolares_NoSePuedePasarAPesos()
    {
        var v = await ConfiguradaEnDolaresAsync();

        var ex = await Assert.ThrowsAsync<ConfiguracionCreditoRechazadaException>(() =>
            _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.PesosFijos)));

        Assert.Contains("no se puede cambiar", ex.Message);
        Assert.Equal(ModalidadCredito.Dolares, (await CreditoAsync(v.CreditoId)).Modalidad);
    }

    [Fact]
    public async Task Modalidad_UnaVezConfiguradoEnPesos_NoSePuedePasarADolares()
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.PesosFijos));
        _ctx.ChangeTracker.Clear();

        var ex = await Assert.ThrowsAsync<ConfiguracionCreditoRechazadaException>(() =>
            _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares)));

        Assert.Contains("no se puede cambiar", ex.Message);
        Assert.Equal(ModalidadCredito.PesosFijos, (await CreditoAsync(v.CreditoId)).Modalidad);
    }

    [Fact]
    public async Task Modalidad_ConfiguradoEnPesosYDevueltoAPendiente_NoSePuedePasarADolares()
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.PesosFijos));
        // Lo mismo que hace EditAjax cuando el borrador queda desactualizado: vuelve a pendiente, pero la modalidad ya está fijada.
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Creditos SET Estado = {0} WHERE Id = {1}", (int)EstadoCredito.PendienteConfiguracion, v.CreditoId);
        _ctx.ChangeTracker.Clear();

        var ex = await Assert.ThrowsAsync<ConfiguracionCreditoRechazadaException>(() =>
            _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares)));

        Assert.Contains("no se puede cambiar", ex.Message);
        Assert.Equal(ModalidadCredito.PesosFijos, (await CreditoAsync(v.CreditoId)).Modalidad);
    }

    [Fact]
    public async Task Modalidad_LaBarreraDeGuardadoTampocoAdmiteElCambioSiElCreditoYaFueConfigurado()
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.PesosFijos));
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Creditos SET Estado = {0} WHERE Id = {1}", (int)EstadoCredito.PendienteConfiguracion, v.CreditoId);
        _ctx.ChangeTracker.Clear();

        var credito = await _ctx.Creditos.ConCreditosEnDolares().FirstAsync(c => c.Id == v.CreditoId);
        credito.Modalidad = ModalidadCredito.Dolares;
        credito.MontoFinanciadoUsd = 10m;
        credito.TipoCambioOrigen = Cotizacion;
        _ctx.OperacionAutorizada = OperacionCreditoDolares.Otorgar | OperacionCreditoDolares.Cobrar;

        await Assert.ThrowsAsync<MezclaDeMonedasException>(() => _ctx.SaveChangesAsync());
    }

    [Fact]
    public async Task Modalidad_LaBarreraDeGuardadoRechazaCambiarlaAunConLaCompuertaAbierta()
    {
        var v = await ConfiguradaEnDolaresAsync();
        var credito = await _ctx.Creditos.ConCreditosEnDolares().FirstAsync(c => c.Id == v.CreditoId);
        credito.Modalidad = ModalidadCredito.PesosFijos;
        _ctx.OperacionAutorizada = OperacionCreditoDolares.Otorgar | OperacionCreditoDolares.Cobrar;

        await Assert.ThrowsAsync<MezclaDeMonedasException>(() => _ctx.SaveChangesAsync());
    }

    [Fact]
    public async Task Reconfigurar_EnDolares_ConOtraCotizacionVigente_RecalculaConLaNueva()
    {
        var v = await ConfiguradaEnDolaresAsync(anticipo: 1_000m);
        _cotizaciones.Publicar(1_250m);

        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares, anticipo: 1_000m));

        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(1_250m, credito.TipoCambioOrigen);
        Assert.Equal(CreditoDolaresCalculador.ConvertirFinanciadoAUsd(v.Total - 1_000m, 1_250m), credito.MontoFinanciadoUsd);
    }

    // ---------------------------------------------------------------- confirmar

    [Fact]
    public async Task Confirmar_GeneraLasCuotasEnDolares_QueSumanExactamenteElPlan_YElAnticipoVaEnPesos()
    {
        var v = await ConfiguradaEnDolaresAsync(anticipo: 1_000m, cuotas: 4);

        Assert.True(await _ventas.ConfirmarVentaCreditoAsync(v.VentaId));

        var credito = await CreditoAsync(v.CreditoId);
        var venta = await VentaAsync(v.VentaId);
        Assert.Equal(EstadoVenta.Confirmada, venta.Estado);
        Assert.Equal(EstadoCredito.Generado, credito.Estado);
        Assert.Equal(4, credito.Cuotas.Count);

        var cuotas = credito.Cuotas.OrderBy(c => c.NumeroCuota).ToList();
        // Consistencia venta - crédito - cuotas: el capital de las cuotas es EXACTAMENTE el financiado en dólares y cada cuota cierra.
        Assert.Equal(credito.MontoFinanciadoUsd, cuotas.Sum(c => c.MontoCapitalUsd));
        Assert.All(cuotas, c =>
        {
            Assert.Equal(c.MontoCapitalUsd + c.MontoInteresUsd, c.MontoTotalUsd);
            Assert.Equal(0m, c.MontoPagadoUsd);
            Assert.Equal(0m, c.MontoPagado);
            Assert.Equal(EstadoCuota.Pendiente, c.Estado);
            // Las columnas en pesos son el equivalente congelado al origen, no deuda.
            Assert.Equal(CreditoDolaresCalculador.ImporteEnPesos(c.MontoTotalUsd!.Value, Cotizacion), c.MontoTotal);
        });
        var recargoUsd = Math.Round(credito.MontoFinanciadoUsd!.Value * 10m / 100m, 2, MidpointRounding.AwayFromZero);
        Assert.Equal(credito.MontoFinanciadoUsd + recargoUsd, cuotas.Sum(c => c.MontoTotalUsd));
        Assert.Equal(credito.MontoFinanciadoUsd, credito.SaldoPendienteUsd);

        // El anticipo se paga en pesos y no se convierte: es lo que no se financió.
        Assert.Equal(new[] { v.Total - credito.MontoAprobado }, _caja.Anticipos);
        Assert.Equal(1_000m, _caja.Anticipos[0]);
    }

    [Fact]
    public async Task Confirmar_UnCreditoEnPesos_SigueIgualQueSiempre_SinTocarLasColumnasEnDolares()
    {
        await SembrarAsync();
        _compuerta.Abierta = false;
        ComoUsuario("vendedor", superAdmin: false);
        var v = await NuevaVentaAsync();
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.PesosFijos, anticipo: 0m, cuotas: 3));
        _ctx.ChangeTracker.Clear();

        Assert.True(await _ventas.ConfirmarVentaCreditoAsync(v.VentaId));

        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(3, credito.Cuotas.Count);
        Assert.Equal(v.Total * 1.10m, credito.Cuotas.Sum(c => c.MontoTotal));
        Assert.All(credito.Cuotas, c =>
        {
            Assert.Null(c.MontoTotalUsd);
            Assert.Null(c.MontoCapitalUsd);
            Assert.Null(c.MontoPagadoUsd);
        });
        Assert.Null(credito.SaldoPendienteUsd);
        Assert.Empty(_caja.Anticipos);
    }

    [Fact]
    public async Task Confirmar_ConUnaCotizacionNuevaDelMismoValor_PideOtraAceptacion_ConUnMensajeQueNoDiceQueCambio()
    {
        // QA del laboratorio: el mensaje decía «cambió de 1.590,0000 a 1.590,0000». La regla no cambia: un registro nuevo pide aceptarlo otra vez.
        var v = await ConfiguradaEnDolaresAsync();
        _cotizaciones.Publicar(Cotizacion);

        var ex = await Assert.ThrowsAsync<CotizacionCambioDuranteOtorgamientoException>(() => _ventas.ConfirmarVentaCreditoAsync(v.VentaId));

        Assert.StartsWith("Se registró una cotización del dólar nueva (con el mismo valor", ex.Message);
        Assert.DoesNotContain("cambió de", ex.Message);
        await AssertSinOtorgarAsync(v);
    }

    [Fact]
    public async Task Confirmar_SiLaCotizacionCambioDespuesDeConfigurar_PideNuevaAceptacionYNoPersisteNada()
    {
        var v = await ConfiguradaEnDolaresAsync();
        var stockAntes = (await _ctx.Productos.AsNoTracking().FirstAsync(p => p.Id == _producto.Id)).StockActual;
        _cotizaciones.Publicar(1_100m);

        var ex = await Assert.ThrowsAsync<CotizacionCambioDuranteOtorgamientoException>(() => _ventas.ConfirmarVentaCreditoAsync(v.VentaId));

        Assert.Equal(1_100m, ex.CotizacionVigente);
        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(EstadoCredito.Configurado, credito.Estado);
        Assert.Empty(credito.Cuotas);
        Assert.NotEqual(EstadoVenta.Confirmada, (await VentaAsync(v.VentaId)).Estado);
        Assert.Equal(stockAntes, (await _ctx.Productos.AsNoTracking().FirstAsync(p => p.Id == _producto.Id)).StockActual);
        Assert.Empty(_caja.Anticipos);
    }

    [Fact]
    public async Task Confirmar_ConLaCompuertaCerradaDespuesDeConfigurar_SeRechazaYNoPersisteNada()
    {
        var v = await ConfiguradaEnDolaresAsync();
        _compuerta.Abierta = false;

        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => _ventas.ConfirmarVentaCreditoAsync(v.VentaId));

        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(EstadoCredito.Configurado, credito.Estado);
        Assert.Empty(credito.Cuotas);
        Assert.Empty(_caja.Anticipos);
    }

    [Fact]
    public async Task Confirmar_FallaDespuesDeGenerarLasCuotas_RevierteTodo_SinPersistenciaParcial()
    {
        var v = await ConfiguradaEnDolaresAsync();
        _caja.FallarAnticipo = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _ventas.ConfirmarVentaCreditoAsync(v.VentaId));

        _ctx.ChangeTracker.Clear();
        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(EstadoCredito.Configurado, credito.Estado);
        Assert.Empty(credito.Cuotas);
        Assert.NotEqual(EstadoVenta.Confirmada, (await VentaAsync(v.VentaId)).Estado);
    }

    [Fact]
    public async Task Confirmar_DobleEnvio_SoloLaPrimeraGeneraCuotasYAnticipo()
    {
        var v = await ConfiguradaEnDolaresAsync();

        Assert.True(await _ventas.ConfirmarVentaCreditoAsync(v.VentaId));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _ventas.ConfirmarVentaCreditoAsync(v.VentaId));

        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(4, credito.Cuotas.Count);
        Assert.Single(_caja.Anticipos);
    }

    [Fact]
    public async Task Confirmar_SinAceptacionRegistrada_SeRechaza()
    {
        var v = await ConfiguradaEnDolaresAsync();
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Creditos SET AceptacionDolaresPor = NULL, AceptacionDolaresUtc = NULL WHERE Id = {0}", v.CreditoId);
        _ctx.ChangeTracker.Clear();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _ventas.ConfirmarVentaCreditoAsync(v.VentaId));

        Assert.Contains("aceptación expresa", ex.Message);
    }

    // ---------------------------------------------------------------- lectura de la venta

    [Fact]
    public async Task Venta_LaConsultaDeDetalleVeSuCreditoEnDolares_YSusDatosEstanEnDolares()
    {
        var v = await ConfiguradaEnDolaresAsync(anticipo: 1_000m);

        var detalle = await _ventas.GetByIdAsync(v.VentaId);
        Assert.Equal(EstadoCredito.Configurado, detalle!.CreditoEstado);

        var datos = await _ventas.ObtenerDatosCreditoVentaAsync(v.VentaId);
        Assert.NotNull(datos);
        Assert.True(datos!.EsEnDolares);
        Assert.Equal(Cotizacion, datos.TipoCambioOrigen);
        Assert.Equal(CreditoDolaresCalculador.ConvertirFinanciadoAUsd(v.Total - 1_000m, Cotizacion), datos.MontoAFinanciarUsd);
        Assert.Equal(1_000m, datos.AnticipoPesos);

        await _ventas.ConfirmarVentaCreditoAsync(v.VentaId);
        var confirmados = await _ventas.ObtenerDatosCreditoVentaAsync(v.VentaId);
        Assert.Equal(4, confirmados!.Cuotas.Count);
        Assert.All(confirmados.Cuotas, c => Assert.Equal(ModalidadCredito.Dolares, c.Moneda));
        Assert.Equal(confirmados.MontoAFinanciarUsd, confirmados.Cuotas.Sum(c => c.MontoUsd) - confirmados.InteresTotalUsd);
        Assert.Equal(0m, confirmados.Cuotas.Last().SaldoUsd);
    }

    // ---------------------------------------------------------------- cancelar

    [Fact]
    public async Task Cancelar_UnaVentaConCreditoEnDolaresSinConfirmar_CancelaElCreditoYSuSaldoEnDolares()
    {
        var v = await ConfiguradaEnDolaresAsync();

        Assert.True(await _ventas.CancelarVentaAsync(v.VentaId, "El cliente desistió"));

        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(EstadoCredito.Cancelado, credito.Estado);
        Assert.Equal(0m, credito.SaldoPendienteUsd);
        Assert.Equal(0m, credito.SaldoPendiente);
    }

    [Fact]
    public async Task Cancelar_UnaVentaConCreditoEnDolaresSinConfirmar_ConLaCompuertaCerrada_SeRechazaSinCambios()
    {
        var v = await ConfiguradaEnDolaresAsync();
        _compuerta.Abierta = false;

        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => _ventas.CancelarVentaAsync(v.VentaId, "Prueba"));

        Assert.Equal(EstadoCredito.Configurado, (await CreditoAsync(v.CreditoId)).Estado);
        Assert.NotEqual(EstadoVenta.Cancelada, (await VentaAsync(v.VentaId)).Estado);
    }

    // Cambiar la forma de pago suelta el crédito por la misma compuerta que cancelar: ninguna restricción de dólares se afloja.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CambiarDeMedio_UnaVentaConCreditoEnDolaresSinConfirmar_LoLiberaSoloConLaCompuertaAbierta(bool abierta)
    {
        var v = await ConfiguradaEnDolaresAsync();
        _compuerta.Abierta = abierta;
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Ventas SET RowVersion = X'0102030405060708' WHERE Id = {0}", v.VentaId);
        _ctx.ChangeTracker.Clear();
        var vm = (await _ventas.GetByIdAsync(v.VentaId))!;
        vm.RowVersion = [1, 2, 3, 4, 5, 6, 7, 8];
        vm.TipoPago = TipoPago.Efectivo;

        if (abierta)
            await _ventas.UpdateAsync(v.VentaId, vm);
        else
            await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => _ventas.UpdateAsync(v.VentaId, vm));

        _ctx.ChangeTracker.Clear();
        var credito = await CreditoAsync(v.CreditoId);
        var venta = await VentaAsync(v.VentaId);
        Assert.Equal(abierta ? EstadoCredito.Cancelado : EstadoCredito.Configurado, credito.Estado);
        Assert.Equal(abierta, credito.SaldoPendienteUsd == 0m);
        Assert.Equal(abierta ? TipoPago.Efectivo : TipoPago.CreditoPersonal, venta.TipoPago);
        Assert.Equal(abierta ? null : v.CreditoId, venta.CreditoId);
    }

    [Fact]
    public async Task Cancelar_UnaVentaConCreditoEnDolaresYaOtorgadoSinCobros_SeCancelaComoEnPesos_SinNadaQueRevertirEnDolares()
    {
        var v = await ConfiguradaEnDolaresAsync(anticipo: 0m);
        await _ventas.ConfirmarVentaCreditoAsync(v.VentaId);

        Assert.True(await _ventas.CancelarVentaAsync(v.VentaId, "El cliente desistió"));

        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(EstadoCredito.Cancelado, credito.Estado);
        Assert.Equal(0m, credito.SaldoPendienteUsd);
        Assert.All(credito.Cuotas, c => Assert.Equal(EstadoCuota.Cancelada, c.Estado));
        Assert.Equal(EstadoVenta.Cancelada, (await VentaAsync(v.VentaId)).Estado);
    }

    [Fact]
    public async Task Cancelar_UnaVentaConCreditoEnDolaresYaOtorgadoConAnticipoCobrado_SeRechazaComoEnPesos()
    {
        var v = await ConfiguradaEnDolaresAsync(anticipo: 1_000m);
        await _ventas.ConfirmarVentaCreditoAsync(v.VentaId);
        _ctx.MovimientosCaja.Add(new MovimientoCaja
        {
            AperturaCajaId = 1, Tipo = TipoMovimientoCaja.Ingreso, Concepto = ConceptoMovimientoCaja.AnticipoCredito, Monto = 1_000m,
            VentaId = v.VentaId, ReferenciaId = v.CreditoId, Usuario = "x", FechaMovimiento = DateTime.UtcNow
        });
        await _ctx.SaveChangesAsync();

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => _ventas.CancelarVentaAsync(v.VentaId, "Prueba"));

        Assert.Equal(EstadoCredito.Generado, (await CreditoAsync(v.CreditoId)).Estado);
        Assert.Equal(EstadoVenta.Confirmada, (await VentaAsync(v.VentaId)).Estado);
    }

    // ---------------------------------------------------------------- dobles

    private sealed class AuditoriaFalsa : ISeguridadAuditoriaService
    {
        public List<(string Modulo, string Accion, string Entidad, string? Detalle)> Eventos { get; } = new();
        public Task RegistrarEventoAsync(string modulo, string accion, string entidad, string? detalle = null)
        {
            Eventos.Add((modulo, accion, entidad, detalle));
            return Task.CompletedTask;
        }
        public void AgregarEvento(string modulo, string accion, string entidad, string? detalle = null) => Eventos.Add((modulo, accion, entidad, detalle));
        public Task<AuditoriaQueryResult> ConsultarEventosAsync(
            string? usuario = null, string? modulo = null, string? accion = null, DateOnly? desde = null, DateOnly? hasta = null, int skip = 0, int? take = null) =>
            Task.FromResult(new AuditoriaQueryResult());
    }

    private sealed class UsuarioDolares : ICurrentUserService
    {
        public string Nombre { get; set; } = "x";
        public bool EsSuperAdmin { get; set; }
        public string GetUsername() => Nombre;
        public string GetUserId() => "system";
        public bool IsAuthenticated() => true;
        public string? GetEmail() => null;
        public bool IsInRole(string role) => EsSuperAdmin && role == "SuperAdmin";
        public HashSet<string> Permisos { get; } = new(StringComparer.OrdinalIgnoreCase);
        // Como el real: SuperAdmin tiene todos los permisos; el resto, los asignados.
        public bool HasPermission(string modulo, string accion) => modulo == "ventas" || EsSuperAdmin || Permisos.Contains($"{modulo}.{accion}");
        public string? GetIpAddress() => null;
    }

    /// <summary>Reemplaza SOLO la decisión de abrir la compuerta; autoriza el contexto igual que la real.</summary>
    private sealed class CompuertaControlada(AppDbContext contexto) : ICompuertaCreditosDolarizados
    {
        public const string MotivoCerrada = "Compuerta cerrada por la prueba.";
        public bool Abierta { get; set; } = true;

        public Task<string?> MotivoDeBloqueoAsync(
            OperacionCreditoDolares operacion, AutorizacionCotizacionVencida? autorizacionVencida = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<string?>(Abierta ? null : MotivoCerrada);

        public async Task AutorizarAsync(
            OperacionCreditoDolares operacion, AutorizacionCotizacionVencida? autorizacionVencida = null, CancellationToken cancellationToken = default)
        {
            var motivo = await MotivoDeBloqueoAsync(operacion, autorizacionVencida, cancellationToken);
            if (motivo != null) throw new CreditoDolarizadoNoHabilitadoException(motivo);
            contexto.OperacionAutorizada |= operacion;
        }
    }

    private sealed class CotizacionControlada : ICotizacionDeudaProvider
    {
        private int _ultimoId = 1;
        public CotizacionDeuda? Actual { get; set; } = new(Cotizacion, 1, DateTime.UtcNow, EstadoCotizacionDolar.Vigente);

        public void Publicar(decimal compra) =>
            Actual = new CotizacionDeuda(compra, ++_ultimoId, DateTime.UtcNow, EstadoCotizacionDolar.Vigente);

        public Task<CotizacionDeuda?> ObtenerAsync(CancellationToken cancellationToken = default) => Task.FromResult(Actual);
    }

    private sealed class StubMovimientoStock : IMovimientoStockService
    {
        public Task<List<MovimientoStock>> RegistrarSalidasAsync(
            List<(int productoId, decimal cantidad, string? referencia)> salidas, string motivo, string? usuarioActual = null,
            IReadOnlyList<MovimientoStockCostoLinea>? costos = null) => Task.FromResult(new List<MovimientoStock>());
        public Task<List<MovimientoStock>> RegistrarEntradasAsync(
            List<(int productoId, decimal cantidad, string? referencia)> entradas, string motivo, string? usuarioActual = null,
            int? ordenCompraId = null, IReadOnlyList<MovimientoStockCostoLinea>? costos = null) => Task.FromResult(new List<MovimientoStock>());
        public Task<IEnumerable<MovimientoStock>> GetAllAsync() => throw new NotImplementedException();
        public Task<MovimientoStock?> GetByIdAsync(int id) => throw new NotImplementedException();
        public Task<IEnumerable<MovimientoStock>> GetByProductoIdAsync(int productoId) => throw new NotImplementedException();
        public Task<IEnumerable<MovimientoStock>> GetByOrdenCompraIdAsync(int ordenCompraId) => throw new NotImplementedException();
        public Task<IEnumerable<MovimientoStock>> GetByTipoAsync(TipoMovimiento tipo) => throw new NotImplementedException();
        public Task<IEnumerable<MovimientoStock>> GetByFechaRangoAsync(DateTime fechaDesde, DateTime fechaHasta) => throw new NotImplementedException();
        public Task<IEnumerable<MovimientoStock>> SearchAsync(int? productoId = null, TipoMovimiento? tipo = null, DateTime? fechaDesde = null, DateTime? fechaHasta = null, string? orderBy = null, string? orderDirection = "desc") => throw new NotImplementedException();
        public Task<(IEnumerable<MovimientoStock> Items, int Total, decimal TotalEntradas, decimal TotalSalidas, int TotalAjustes)> SearchPaginadoAsync(int? productoId = null, TipoMovimiento? tipo = null, DateTime? fechaDesde = null, DateTime? fechaHasta = null, string? orderBy = null, string? orderDirection = "desc", int pageNumber = 1, int pageSize = 20) => throw new NotImplementedException();
        public Task<MovimientoStock> CreateAsync(MovimientoStock movimiento) => throw new NotImplementedException();
        public Task<MovimientoStock> RegistrarAjusteAsync(int productoId, TipoMovimiento tipo, decimal cantidad, string? referencia, string motivo, string? usuarioActual = null, int? ordenCompraId = null, Guid? requestId = null) => throw new NotImplementedException();
        public Task<bool> HayStockDisponibleAsync(int productoId, decimal cantidad) => throw new NotImplementedException();
        public Task<(bool Valido, string Mensaje)> ValidarCantidadAsync(decimal cantidad) => throw new NotImplementedException();
    }

    private sealed class StubAlertaStock : IAlertaStockService
    {
        public Task<int> VerificarYGenerarAlertasAsync(IEnumerable<int> productoIds) => Task.FromResult(0);
        public Task<int> GenerarAlertasStockBajoAsync(CancellationToken ct = default) => Task.FromResult(0);
        public Task<List<AlertaStock>> GetAlertasPendientesAsync() => throw new NotImplementedException();
        public Task<PaginatedResult<AlertaStockViewModel>> BuscarAsync(AlertaStockFiltroViewModel filtro) => throw new NotImplementedException();
        public Task<(int Pendientes, int Criticas)> ContarPorEstadoAsync(AlertaStockFiltroViewModel filtro) => throw new NotImplementedException();
        public Task<AlertaStockViewModel?> GetByIdAsync(int id) => throw new NotImplementedException();
        public Task<bool> ResolverAlertaAsync(int id, string usuarioResolucion, string? observaciones = null, byte[]? rowVersion = null) => throw new NotImplementedException();
        public Task<bool> IgnorarAlertaAsync(int id, string usuarioResolucion, string? observaciones = null, byte[]? rowVersion = null) => throw new NotImplementedException();
        public Task<bool> MarcarEnProcesoAsync(int id, string usuario, string? observaciones = null, byte[]? rowVersion = null) => throw new NotImplementedException();
        public Task<AlertaStockEstadisticasViewModel> GetEstadisticasAsync() => throw new NotImplementedException();
        public Task<List<AlertaStockViewModel>> GetAlertasByProductoIdAsync(int productoId) => throw new NotImplementedException();
        public Task<AlertaStock?> VerificarYGenerarAlertaAsync(int productoId) => throw new NotImplementedException();
        public Task<int> LimpiarAlertasAntiguasAsync(int diasAntiguedad = 30, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<ProductoCriticoViewModel>> GetProductosCriticosAsync() => throw new NotImplementedException();
    }
}
