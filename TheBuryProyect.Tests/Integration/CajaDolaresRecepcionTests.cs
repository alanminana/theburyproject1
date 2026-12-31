using AutoMapper;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.8, lote 3: recepción de DÓLARES BILLETE por una venta en efectivo o por el cobro en efectivo de una cuota. La operación
/// no cambia (moneda comercial); la caja registra un cambio: ingreso en dólares y egreso del equivalente en pesos (con el vuelto).
/// </summary>
public sealed class CajaDolaresRecepcionTests : IDisposable
{
    private const decimal Cotizacion = 1_000m;
    private const int CotizacionId = 77;

    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly CajaService _caja;
    private readonly CotizacionFija _cotizacion = new(new CotizacionDeuda(Cotizacion, CotizacionId, DateTime.UtcNow, EstadoCotizacionDolar.Vigente));

    public CajaDolaresRecepcionTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        _caja = new CajaService(_context, mapper, NullLogger<CajaService>.Instance, new StubNotificacionService());
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private sealed class Compuerta(bool abierta) : IPermisosDolares
    {
        public string? MotivoSinCajaDolares() => abierta ? null : "cerrada";
        public string? MotivoSinPactarDolares() => abierta ? null : "cerrada";
    }

    private sealed class CotizacionFija(CotizacionDeuda? valor) : ICotizacionDeudaProvider
    {
        public CotizacionDeuda? Valor { get; set; } = valor;
        public Task<CotizacionDeuda?> ObtenerAsync(CancellationToken cancellationToken = default) => Task.FromResult(Valor);
    }

    private CajaDolaresService Dolares(bool compuerta = true) =>
        new(_context, new Compuerta(compuerta), new RelojComercialFake(), NullLogger<CajaDolaresService>.Instance, _cotizacion);

    private async Task<AperturaCaja> AbrirAsync(decimal pesos = 10_000m, string usuario = "cajero")
    {
        var caja = new Caja { Codigo = "C" + Guid.NewGuid().ToString("N")[..6], Nombre = "Caja", Activa = true };
        _context.Cajas.Add(caja);
        await _context.SaveChangesAsync();
        return await _caja.AbrirCajaAsync(new AbrirCajaViewModel { CajaId = caja.Id, MontoInicial = pesos }, usuario);
    }

    private async Task<MovimientoCaja> MovimientoAsync(int aperturaId, TipoMovimientoCaja tipo, ConceptoMovimientoCaja concepto, decimal monto,
        int? ventaId = null, TipoPago tipoPago = TipoPago.Efectivo)
    {
        var m = new MovimientoCaja
        {
            AperturaCajaId = aperturaId, Tipo = tipo, Concepto = concepto, Monto = monto, Descripcion = "mov",
            VentaId = ventaId, TipoPago = tipoPago, Usuario = "cajero", FechaMovimiento = DateTime.UtcNow
        };
        _context.MovimientosCaja.Add(m);
        await _context.SaveChangesAsync();
        return m;
    }

    /// <summary>Venta en efectivo confirmada con su cobro en pesos asentado en la apertura.</summary>
    private async Task<Venta> VentaCobradaAsync(int aperturaId, decimal total, TipoPago tipoPago = TipoPago.Efectivo)
    {
        var venta = new Venta { Numero = "V-" + Guid.NewGuid().ToString("N")[..6], Estado = EstadoVenta.Confirmada, TipoPago = tipoPago, Total = total };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();
        await MovimientoAsync(aperturaId, TipoMovimientoCaja.Ingreso, ConceptoMovimientoCaja.VentaEfectivo, total, venta.Id, tipoPago);
        return venta;
    }

    private RecepcionDolares Pedido(int aperturaId, decimal usd, int? ventaId = null, int? pagoCuotaId = null, int cotizacionId = CotizacionId, Guid? clave = null) =>
        new(aperturaId, usd, ventaId, pagoCuotaId, cotizacionId, clave ?? Guid.NewGuid());

    [Fact]
    public async Task Venta_DolaresExactos_LaCajaEnPesosQuedaNeta()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);

        var r = await Dolares().RecibirAsync(Pedido(apertura.Id, 150m, ventaId: venta.Id), "cajero");

        Assert.Equal((150_000m, 150_000m, 0m), (r.EquivalentePesos, r.AplicadoPesos, r.VueltoPesos));
        // Pesos: fondo + cobro de la venta − cambio = fondo (los pesos nunca entraron).
        Assert.Equal(10_000m, await _caja.CalcularSaldoActualAsync(apertura.Id));
        Assert.Equal(150m, (await Dolares().ObtenerResumenAsync(apertura.Id)).Esperado);

        var egreso = await _context.MovimientosCaja.AsNoTracking().SingleAsync(m => m.Concepto == ConceptoMovimientoCaja.CambioMoneda);
        Assert.Equal((TipoMovimientoCaja.Egreso, 150_000m, (int?)null), (egreso.Tipo, egreso.Monto, egreso.VentaId));
        var ingreso = await _context.MovimientosCajaDolares.AsNoTracking().SingleAsync();
        Assert.Equal((ConceptoMovimientoCaja.VentaEfectivo, (int?)venta.Id, (int?)egreso.Id, (decimal?)Cotizacion, (int?)CotizacionId),
            (ingreso.Concepto, ingreso.VentaId, ingreso.MovimientoCajaPesosId, ingreso.TipoCambio, ingreso.TipoCambioCotizacionId));

        // La venta no cambia: sigue en pesos, con su total.
        var guardada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal((150_000m, TipoPago.Efectivo, EstadoVenta.Confirmada), (guardada.Total, guardada.TipoPago, guardada.Estado));
    }

    [Fact]
    public async Task Venta_ConVuelto_SaleElVueltoEnPesos()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 145_500m);

        var r = await Dolares().RecibirAsync(Pedido(apertura.Id, 150m, ventaId: venta.Id), "cajero");

        Assert.Equal((150_000m, 145_500m, 4_500m), (r.EquivalentePesos, r.AplicadoPesos, r.VueltoPesos));
        Assert.Equal(10_000m - 4_500m, await _caja.CalcularSaldoActualAsync(apertura.Id));

        // Lo cubierto no pasa del total aunque el equivalente incluya el vuelto; no se reciben más dólares.
        var pendiente = await Dolares().ObtenerPendienteAsync(apertura.Id, venta.Id, null);
        Assert.Equal((145_500m, 0m), (pendiente.RecibidoPesos, pendiente.PendientePesos));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Dolares().RecibirAsync(Pedido(apertura.Id, 1m, ventaId: venta.Id), "cajero"));
    }

    [Fact]
    public async Task Venta_DolaresParciales_ElRestoQuedaEnPesos_YSePuedeCompletar()
    {
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);
        var s = Dolares();

        await s.RecibirAsync(Pedido(apertura.Id, 100m, ventaId: venta.Id), "cajero");
        var pendiente = await s.ObtenerPendienteAsync(apertura.Id, venta.Id, null);
        Assert.Equal((100_000m, 50_000m), (pendiente.RecibidoPesos, pendiente.PendientePesos));

        await s.RecibirAsync(Pedido(apertura.Id, 50m, ventaId: venta.Id), "cajero");
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => s.RecibirAsync(Pedido(apertura.Id, 1m, ventaId: venta.Id), "cajero"));
        Assert.Contains("ya está cubierta", ex.Message);
    }

    [Fact]
    public async Task VueltoDeUnBilleteDeCienOMas_SeRechaza()
    {
        var apertura = await AbrirAsync(pesos: 500_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 50_000m);

        // US$ 150 = $ 150.000 para cubrir $ 50.000: vuelto $ 100.000 = un billete de US$ 100.
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Dolares().RecibirAsync(Pedido(apertura.Id, 150m, ventaId: venta.Id), "cajero"));
        Assert.Contains("vuelto", ex.Message);
        Assert.Empty(_context.MovimientosCajaDolares);
        Assert.False(await _context.MovimientosCaja.AnyAsync(m => m.Concepto == ConceptoMovimientoCaja.CambioMoneda));
    }

    [Fact]
    public async Task CotizacionDistintaDeLaMostrada_SeRechaza()
    {
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Dolares().RecibirAsync(Pedido(apertura.Id, 150m, ventaId: venta.Id, cotizacionId: CotizacionId - 1), "cajero"));
        Assert.Contains("cotización del dólar cambió", ex.Message);
        Assert.Empty(_context.MovimientosCajaDolares);
    }

    [Theory]
    [InlineData(EstadoCotizacionDolar.Desactualizada)]
    [InlineData(null)]
    public async Task Venta_SinCotizacionVigente_NoRecibeDolares(EstadoCotizacionDolar? estado)
    {
        _cotizacion.Valor = estado is { } e ? new CotizacionDeuda(Cotizacion, CotizacionId, DateTime.UtcNow.AddDays(-3), e) : null;
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);

        // B-9: el rechazo dice que falta el dólar de hoy (la caja lo traduce a «Configurar el dólar de hoy» para quien puede cargarlo).
        var ex = await Assert.ThrowsAsync<TheBuryProject.Services.Exceptions.ConfiguracionFaltanteException>(() =>
            Dolares().RecibirAsync(Pedido(apertura.Id, 150m, ventaId: venta.Id), "cajero"));
        Assert.Contains("vigente", ex.Message);
        Assert.Equal(FaltaConfiguracion.CotizacionDolar, ex.Falta);
    }

    [Fact]
    public async Task MismaClave_NoDuplicaElCambio()
    {
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);
        var clave = Guid.NewGuid();
        var s = Dolares();

        var a = await s.RecibirAsync(Pedido(apertura.Id, 100m, ventaId: venta.Id, clave: clave), "cajero");
        var b = await s.RecibirAsync(Pedido(apertura.Id, 100m, ventaId: venta.Id, clave: clave), "cajero");

        Assert.False(a.EsReintento);
        Assert.True(b.EsReintento);
        Assert.Equal(a.Movimiento.Id, b.Movimiento.Id);
        Assert.Single(_context.MovimientosCajaDolares);
        Assert.Equal(1, await _context.MovimientosCaja.CountAsync(m => m.Concepto == ConceptoMovimientoCaja.CambioMoneda));
    }

    [Fact]
    public async Task SinPesosParaElVuelto_SeRechaza()
    {
        var apertura = await AbrirAsync(pesos: 0m);
        var venta = await VentaCobradaAsync(apertura.Id, 95_000m);
        // Los pesos de la caja ya salieron: no hay con qué dar el cambio.
        await MovimientoAsync(apertura.Id, TipoMovimientoCaja.Egreso, ConceptoMovimientoCaja.ExtraccionEfectivo, 95_000m);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Dolares().RecibirAsync(Pedido(apertura.Id, 100m, ventaId: venta.Id), "cajero"));
        Assert.Contains("No hay pesos suficientes", ex.Message);
    }

    [Fact]
    public async Task CobroEnOtroTurno_NoSeRecibeEnEste()
    {
        var turnoVenta = await AbrirAsync();
        var otroTurno = await AbrirAsync(usuario: "otro-cajero");
        var venta = await VentaCobradaAsync(turnoVenta.Id, 150_000m);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Dolares().RecibirAsync(Pedido(otroTurno.Id, 150m, ventaId: venta.Id), "cajero"));
        Assert.Contains("otro turno", ex.Message);
        Assert.Equal(turnoVenta.Id, await Dolares().ResolverAperturaAsync(venta.Id, null));
    }

    [Fact]
    public async Task VentaQueNoEsEnEfectivo_NoRecibeDolares()
    {
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m, TipoPago.Transferencia);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Dolares().RecibirAsync(Pedido(apertura.Id, 150m, ventaId: venta.Id), "cajero"));
    }

    [Fact]
    public async Task CompuertaCerrada_NoRecibeDolares()
    {
        var apertura = await AbrirAsync();
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Dolares(compuerta: false).RecibirAsync(Pedido(apertura.Id, 150m, ventaId: venta.Id), "cajero"));
        Assert.Empty(_context.MovimientosCajaDolares);
    }

    [Fact]
    public async Task CuotaEnDolares_UsaLaCotizacionDelCobro_NoLaDeHoy()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var pagoId = await CobroCuotaEnDolaresAsync(apertura.Id, tipoCambioCobro: 1_200m, cobrado: 120_000m);
        var s = Dolares();

        var pendiente = await s.ObtenerPendienteAsync(apertura.Id, null, pagoId);
        Assert.Equal((1_200m, 120_000m, 555), (pendiente.TipoCambio, pendiente.PendientePesos, pendiente.CotizacionId));

        var r = await s.RecibirAsync(Pedido(apertura.Id, 100m, pagoCuotaId: pagoId, cotizacionId: 555), "cajero");

        Assert.Equal((120_000m, 0m), (r.EquivalentePesos, r.VueltoPesos));
        Assert.Equal(ConceptoMovimientoCaja.CobroCuota, r.Movimiento.Concepto);
        Assert.Equal(pagoId, r.Movimiento.PagoCuotaId);
        Assert.Equal(10_000m, await _caja.CalcularSaldoActualAsync(apertura.Id));
        Assert.Single(await s.ObtenerRecepcionesAsync(null, pagoId));
        Assert.Equal(apertura.Id, await s.ResolverAperturaAsync(null, pagoId));
    }

    private async Task<int> CobroCuotaEnDolaresAsync(int aperturaId, decimal tipoCambioCobro, decimal cobrado)
    {
        var cliente = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = "USD-" + Guid.NewGuid().ToString("N")[..6], Apellido = "Dólar", Nombre = "Cliente",
            NombreCompleto = "Cliente Dólar", Telefono = "0000", Domicilio = "Prueba", Activo = true
        };
        var credito = new Credito
        {
            Cliente = cliente, Numero = "CRED-USD-" + Guid.NewGuid().ToString("N")[..4], MontoSolicitado = 1_000m, MontoAprobado = 1_000m,
            TasaInteres = 0m, CantidadCuotas = 1, MontoCuota = 1_000m, TotalAPagar = 1_000m, SaldoPendiente = 900m,
            Estado = EstadoCredito.Activo, FechaSolicitud = DateTime.UtcNow.AddMonths(-1), PuntajeRiesgoInicial = 100m,
            Modalidad = ModalidadCredito.Dolares, MontoFinanciadoUsd = 1_000m, TipoCambioOrigen = 900m, SaldoPendienteUsd = 900m
        };
        var cuota = new Cuota
        {
            Credito = credito, NumeroCuota = 1, MontoCapital = 1_000m, MontoInteres = 0m, MontoTotal = 1_000m, MontoPagado = 100m,
            FechaVencimiento = DateTime.UtcNow.AddDays(10), Estado = EstadoCuota.Parcial,
            MontoCapitalUsd = 1_000m, MontoInteresUsd = 0m, MontoTotalUsd = 1_000m, MontoPagadoUsd = 100m
        };
        // Sembrado de un crédito en dólares ya otorgado y cobrado (la recepción solo lee el cobro registrado).
        _context.OperacionAutorizada = OperacionCreditoDolares.Otorgar | OperacionCreditoDolares.Cobrar;
        _context.AddRange(cliente, credito, cuota);
        await _context.SaveChangesAsync();

        var movimiento = await MovimientoAsync(aperturaId, TipoMovimientoCaja.Ingreso, ConceptoMovimientoCaja.CobroCuota, cobrado);
        var pago = new PagoCuota
        {
            CuotaId = cuota.Id, FechaPagoComercial = DateOnly.FromDateTime(DateTime.UtcNow), ImporteTotal = cobrado, MedioPago = "Efectivo",
            Origen = OrigenPagoCuota.RegistradoPorSistema, Estado = EstadoPagoCuota.Aplicado, HistorialCompleto = true,
            TipoCambioCobro = tipoCambioCobro, TipoCambioCobroId = 555, ImporteUsdAcreditado = 100m, ImporteCobrado = cobrado,
            MovimientoCajaId = movimiento.Id
        };
        _context.PagosCuota.Add(pago);
        await _context.SaveChangesAsync();
        _context.OperacionAutorizada = default;
        return pago.Id;
    }
}
