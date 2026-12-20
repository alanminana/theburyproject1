using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Services.Validators;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.9 (lotes 2 a 4): venta pactada en dólares. Al guardar se fija la cotización vigente (oficial comprador, VP-04) con su fuente,
/// fecha e identificador y el total en US$; al confirmar (solo junto con la factura, VP-05) se exige que siga vigente; los billetes cubren
/// el total PACTADO; la factura queda en pesos con su propia cotización; el pacto confirmado es inmutable. Las ventas en pesos no cambian.
/// </summary>
public sealed partial class CobroDolaresAlConfirmarTests
{
    private const int CotizacionNuevaId = 78;

    /// <summary>Cotización vigente que la prueba puede cambiar (simula una actualización entre mostrar y confirmar).</summary>
    private sealed class CotizacionVariable : ICotizacionDeudaProvider
    {
        public decimal Compra { get; set; } = Cotizacion;
        public int Id { get; set; } = CotizacionId;
        public EstadoCotizacionDolar Estado { get; set; } = EstadoCotizacionDolar.Vigente;
        public Task<CotizacionDeuda?> ObtenerAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<CotizacionDeuda?>(new CotizacionDeuda(Compra, Id, DateTime.UtcNow, Estado));
    }

    private readonly CotizacionVariable _cotizacionUsd = new();

    /// <summary>A10: por defecto el laboratorio (todo abierto); las pruebas de criterios pendientes la reemplazan.</summary>
    private ICriteriosDolares? _instalacionUsd = new TheBuryProject.Tests.Helpers.CriteriosDolaresDePrueba();

    private VentaService VentasUsd() =>
        new(_context, Mapper, NullLogger<VentaService>.Instance, new AlertaStockNula(), new StubMovimientoStockEfectivo(),
            new FinancialCalculationService(), new VentaValidator(),
            new VentaNumberGenerator(_context, NullLogger<VentaNumberGenerator>.Instance), new PrecioVigenteResolver(_context),
            _usuario, new ValidacionOk(), _caja, new CreditoDisponibleNulo(), new StubContratoVentaCreditoService(),
            new StubConfiguracionPagoServiceVenta(), cotizacionesDolares: _cotizacionUsd,
            cajaDolares: new CajaDolaresService(_context, _compuerta, new RelojComercialFake(), NullLogger<CajaDolaresService>.Instance, _cotizacionUsd),
            criteriosDolares: _instalacionUsd);

    private async Task SembrarCotizacionesAsync()
    {
        // El vendedor de la venta es el usuario actual (FK a AspNetUsers).
        if (!await _context.Users.AnyAsync(u => u.Id == "u-cajero"))
            _context.Users.Add(new ApplicationUser { Id = "u-cajero", UserName = Cajero, NormalizedUserName = Cajero.ToUpperInvariant() });
        foreach (var (id, compra) in new[] { (CotizacionId, Cotizacion), (CotizacionNuevaId, 1_100m) })
        {
            if (await _context.CotizacionesDolar.AnyAsync(c => c.Id == id)) continue;
            _context.CotizacionesDolar.Add(new DolarCotizacion
            {
                Id = id, Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
                Compra = compra, Venta = compra + 40m, FechaDatoUtc = DateTime.UtcNow, RegistradaUtc = DateTime.UtcNow, UltimaVerificacionUtc = DateTime.UtcNow
            });
        }
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }

    /// <summary>Alta por el camino real (CreateAsync) de una venta de un producto de <paramref name="precio"/> pesos.</summary>
    private async Task<Venta> CrearAsync(CodigoMoneda moneda, decimal precio = 145_500m, TipoPago tipoPago = TipoPago.Efectivo, int? mostrada = CotizacionId)
    {
        await SembrarCotizacionesAsync();
        _usuario.Supervisor = true;
        if (!await _context.AperturasCaja.AnyAsync())
            await AbrirAsync(pesos: 10_000m);
        var base_ = await PresupuestoAsync(precio, tipoPago);
        var productoId = await _context.VentaDetalles.AsNoTracking().Where(d => d.VentaId == base_.Id).Select(d => d.ProductoId).SingleAsync();
        var creada = await VentasUsd().CreateAsync(new VentaViewModel
        {
            ClienteId = base_.ClienteId!.Value, FechaVenta = DateTime.UtcNow, Estado = EstadoVenta.Presupuesto, TipoPago = tipoPago,
            MonedaComercial = moneda, CotizacionPactoMostradaId = mostrada,
            Detalles = [new() { ProductoId = productoId, Cantidad = 1, PrecioUnitario = precio }]
        });
        _context.ChangeTracker.Clear();
        return await _context.Ventas.AsNoTracking().Include(v => v.Detalles).SingleAsync(v => v.Id == creada.Id);
    }

    /// <summary>Tras un rechazo: la venta conserva su estado y su pacto, y la caja no registró nada (ni pesos de la venta ni dólares).</summary>
    private async Task AsertarUsdSinEfectosAsync(Venta antes, int aperturaId, decimal fondo)
    {
        _context.ChangeTracker.Clear();
        var ahora = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == antes.Id);
        Assert.Equal((antes.Estado, antes.TotalPactadoUsd, antes.CotizacionPactadaId), (ahora.Estado, ahora.TotalPactadoUsd, ahora.CotizacionPactadaId));
        Assert.False(await _context.MovimientosCaja.AsNoTracking().AnyAsync(m => m.VentaId == antes.Id));
        Assert.False(await _context.MovimientosCajaDolares.AsNoTracking().AnyAsync());
        Assert.False(await _context.Facturas.AsNoTracking().AnyAsync(f => f.VentaId == antes.Id));
        Assert.Equal(fondo, await _caja.CalcularSaldoActualAsync(aperturaId));
    }

    [Fact]
    public async Task VentaEnUsd_AlGuardar_FijaCotizacionFuenteFechaYTotalPactado()
    {
        var venta = await CrearAsync(CodigoMoneda.USD);

        Assert.Equal(CodigoMoneda.USD, venta.MonedaComercial);
        Assert.Equal((Cotizacion, (int?)CotizacionId), (venta.CotizacionPactada!.Value, venta.CotizacionPactadaId));
        Assert.False(string.IsNullOrWhiteSpace(venta.CotizacionPactadaFuente));
        Assert.NotNull(venta.CotizacionPactadaFechaUtc);
        // Total a cobrar 145.500 a $ 1.000 = US$ 145,50 (al centavo).
        Assert.Equal(PactoVentaUsd.TotalUsd(venta.TotalACobrar, Cotizacion), venta.TotalPactadoUsd);
        Assert.Equal(Cotizacion, venta.CotizacionAplicada);
        Assert.All(venta.Detalles, d => Assert.Equal(ConversionPrecios.AUsd(d.PrecioUnitario, Cotizacion), d.PrecioUnitarioUsd));
    }

    // ===== Criterio fiscal de la factura de una venta en dólares (C-13/VP-05): ningún permiso lo abre =====

    [Fact]
    public async Task VentaEnUsd_FueraDelLaboratorio_AunConElPermisoDePactar_SigueCerradaPorElCriterioFiscal()
    {
        _instalacionUsd = new TheBuryProject.Tests.Helpers.CriteriosDolaresDePrueba(laboratorio: false);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CrearAsync(CodigoMoneda.USD));

        Assert.Contains("C-13/VP-05", ex.Message);
        Assert.False(await _context.Ventas.AnyAsync(v => v.MonedaComercial == CodigoMoneda.USD));
    }

    [Fact]
    public async Task VentaEnUsd_SinElServicioDeCriterios_FallaCerrada()
    {
        _instalacionUsd = null;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CrearAsync(CodigoMoneda.USD));

        Assert.Contains(PermisosDolares.MotivoNoDisponible, ex.Message);
    }

    [Fact]
    public async Task VentaEnUsd_ConElCriterioResuelto_SeCreaComoSiempre()
    {
        _instalacionUsd = new TheBuryProject.Tests.Helpers.CriteriosDolaresDePrueba(
            laboratorio: false, CriterioPendienteDolares.FacturacionDeVentasEnDolares);

        var venta = await CrearAsync(CodigoMoneda.USD);

        Assert.Equal(CodigoMoneda.USD, venta.MonedaComercial);
    }

    [Fact]
    public async Task A10_VentaEnPesos_NoDependeDeLaInstalacionNiDeLosCriterios()
    {
        _instalacionUsd = null;

        var venta = await CrearAsync(CodigoMoneda.ARS, mostrada: null);

        Assert.Equal(CodigoMoneda.ARS, venta.MonedaComercial);
    }

    [Fact]
    public async Task VentaEnPesos_NoTienePacto_NiCambiaNada()
    {
        var venta = await CrearAsync(CodigoMoneda.ARS, mostrada: null);

        Assert.Equal(CodigoMoneda.ARS, venta.MonedaComercial);
        Assert.Null(venta.TotalPactadoUsd);
        Assert.Null(venta.CotizacionPactada);
        Assert.Null(venta.CotizacionPactadaId);
        Assert.Equal(145_500m, venta.Total);
    }

    [Fact]
    public async Task VentaEnUsd_ConCotizacionMostradaDistintaDeLaVigente_PideReconfirmar_YNoGuardaNada()
    {
        var antes = await _context.Ventas.CountAsync();

        var ex = await Assert.ThrowsAsync<CotizacionPactoCambiadaException>(() => CrearAsync(CodigoMoneda.USD, mostrada: CotizacionNuevaId));

        Assert.Equal(CotizacionId, ex.Vigente?.Id);
        _context.ChangeTracker.Clear();
        // Solo existe el presupuesto auxiliar que arma la prueba: la venta en USD no se creó.
        Assert.Equal(antes + 1, await _context.Ventas.CountAsync());
        Assert.False(await _context.Ventas.AnyAsync(v => v.MonedaComercial == CodigoMoneda.USD));
    }

    // D49-P1: el crédito personal ya se admite (OtorgamientoDolaresTests.Fase49Financiacion); cuenta corriente y cheques siguen sin reglas en dólares.
    [Theory]
    [InlineData(TipoPago.CuentaCorriente)]
    [InlineData(TipoPago.Cheque)]
    public async Task VentaEnUsd_ConMedioSinReglasEnDolares_SeRechaza(TipoPago tipoPago)
    {
        var ex = await Assert.ThrowsAnyAsync<InvalidOperationException>(() => CrearAsync(CodigoMoneda.USD, tipoPago: tipoPago));
        Assert.Contains("dólares", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    // ===== Tanda de permisos de dólares (V-4): pactar exige ventas.pactardolares al ELEGIR la moneda, no al confirmar =====

    [Fact]
    public async Task VentaEnUsd_SinPermisoDePactar_NoSeCrea_YNoQuedaNingunaVentaEnDolares()
    {
        _usuario.PermisoPactar = false;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CrearAsync(CodigoMoneda.USD));

        Assert.Contains(PermisosDolares.MotivoSinPactarDolares, ex.Message);
        Assert.False(await _context.Ventas.AnyAsync(v => v.MonedaComercial == CodigoMoneda.USD));
    }

    [Fact]
    public async Task VentaEnPesos_SinPermisoDePactar_SeCreaComoSiempre()
    {
        _usuario.PermisoPactar = false;

        var venta = await CrearAsync(CodigoMoneda.ARS);

        Assert.Equal(CodigoMoneda.ARS, venta.MonedaComercial);
        Assert.Null(venta.TotalPactadoUsd);
    }

    [Fact]
    public async Task VentaYaPactadaEnUsd_ElCajeroSinPermisoDePactar_LaConfirmaYFactura()
    {
        // Circuito Vendedor → Cajero → Gerente: quien pactó tenía el permiso; quien confirma usa sus permisos de siempre.
        await AbrirAsync(pesos: 10_000m);
        var venta = await CrearAsync(CodigoMoneda.USD, tipoPago: TipoPago.Transferencia);
        _usuario.PermisoPactar = false;

        var r = await VentasUsd().ConfirmarYFacturarAsync(venta.Id, null, Factura(venta.Id), Guid.NewGuid());

        Assert.True(r.Facturada);
        _context.ChangeTracker.Clear();
        var guardada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal((EstadoVenta.Facturada, venta.TotalPactadoUsd), (guardada.Estado, guardada.TotalPactadoUsd));
    }

    [Fact]
    public async Task VentaEnUsd_ConfirmarSinFacturar_SeRechaza_SinEfectos()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await CrearAsync(CodigoMoneda.USD);

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => VentasUsd().ConfirmarVentaAsync(venta.Id));

        await AsertarUsdSinEfectosAsync(venta, apertura.Id, 10_000m);
    }

    [Fact]
    public async Task VentaEnUsd_ConfirmarYFacturar_ConBilletes_CubreElPactado_VueltoEnPesos_FacturaEnPesosConSuCotizacion()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await CrearAsync(CodigoMoneda.USD);

        var r = await VentasUsd().ConfirmarYFacturarAsync(venta.Id, Cobro(150m), Factura(venta.Id), Guid.NewGuid());

        Assert.True(r.Facturada);
        _context.ChangeTracker.Clear();
        // US$ 150 − US$ 145,50 pactados = US$ 4,50 de vuelto, entregado en pesos a $ 1.000.
        Assert.Equal(10_000m - 4_500m, await _caja.CalcularSaldoActualAsync(apertura.Id));
        var factura = await _context.Facturas.AsNoTracking().SingleAsync(f => f.VentaId == venta.Id);
        Assert.Equal(venta.Total, factura.Total);
        Assert.Equal(((decimal?)Cotizacion, (int?)CotizacionId, venta.TotalPactadoUsd), (factura.CotizacionFactura, factura.CotizacionFacturaId, factura.TotalPactadoUsd));
        Assert.False(string.IsNullOrWhiteSpace(factura.CotizacionFacturaFuente));
    }

    [Fact]
    public async Task VentaEnUsd_BilletesPorDebajoDelPactado_NoConfirmaNada()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await CrearAsync(CodigoMoneda.USD);

        await Assert.ThrowsAnyAsync<InvalidOperationException>(
            () => VentasUsd().ConfirmarYFacturarAsync(venta.Id, Cobro(145.49m), Factura(venta.Id), Guid.NewGuid()));

        await AsertarUsdSinEfectosAsync(venta, apertura.Id, 10_000m);
        Assert.False(await _context.Facturas.AnyAsync(f => f.VentaId == venta.Id));
    }

    [Fact]
    public async Task VentaEnUsd_SiLaCotizacionCambioDesdeQueSeGuardo_NoConfirma_YPideRevisar()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await CrearAsync(CodigoMoneda.USD);
        _cotizacionUsd.Compra = 1_100m;
        _cotizacionUsd.Id = CotizacionNuevaId;

        var ex = await Assert.ThrowsAsync<CotizacionPactoCambiadaException>(
            () => VentasUsd().ConfirmarYFacturarAsync(venta.Id, null, Factura(venta.Id), Guid.NewGuid()));

        Assert.Equal(CotizacionNuevaId, ex.Vigente?.Id);
        await AsertarUsdSinEfectosAsync(venta, apertura.Id, 10_000m);
    }

    [Fact]
    public async Task VentaEnUsd_PorTransferencia_ConfirmaYFactura_SinDolaresEnCaja()
    {
        await AbrirAsync(pesos: 10_000m);
        var venta = await CrearAsync(CodigoMoneda.USD, tipoPago: TipoPago.Transferencia);

        var r = await VentasUsd().ConfirmarYFacturarAsync(venta.Id, null, Factura(venta.Id), Guid.NewGuid());

        Assert.True(r.Facturada);
        _context.ChangeTracker.Clear();
        Assert.False(await _context.MovimientosCajaDolares.AnyAsync());
        var guardada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal((EstadoVenta.Facturada, venta.TotalPactadoUsd), (guardada.Estado, guardada.TotalPactadoUsd));
    }

    [Fact]
    public async Task VentaEnUsd_ConfirmadaElPactoEsInmutable()
    {
        await AbrirAsync(pesos: 10_000m);
        var venta = await CrearAsync(CodigoMoneda.USD, tipoPago: TipoPago.Transferencia);
        await VentasUsd().ConfirmarYFacturarAsync(venta.Id, null, Factura(venta.Id), Guid.NewGuid());
        _context.ChangeTracker.Clear();

        var guardada = await _context.Ventas.SingleAsync(v => v.Id == venta.Id);
        guardada.TotalPactadoUsd = 1m;
        await Assert.ThrowsAsync<PactoUsdInmutableException>(() => _context.SaveChangesAsync());
        _context.ChangeTracker.Clear();

        var factura = await _context.Facturas.SingleAsync(f => f.VentaId == venta.Id);
        factura.CotizacionFactura = 2m;
        await Assert.ThrowsAsync<PactoUsdInmutableException>(() => _context.SaveChangesAsync());
        _context.ChangeTracker.Clear();
    }

    [Fact]
    public async Task VentaEnUsd_RecepcionPosteriorDeDolares_SeRechaza()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await CrearAsync(CodigoMoneda.USD);

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => new CajaDolaresService(
                _context, _compuerta, new RelojComercialFake(), NullLogger<CajaDolaresService>.Instance, _cotizacionUsd)
            .RecibirAsync(new RecepcionDolares(apertura.Id, 50m, venta.Id, null, CotizacionId, Guid.NewGuid()), Cajero));
    }
}
