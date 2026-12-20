using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.8: cobro de una cuota de un crédito en dólares con DÓLARES BILLETE elegidos antes de confirmar. El monto en pesos es el equivalente
/// de los billetes a la cotización del cobro, y la recepción (cambio en pesos + ingreso en dólares) ocurre en la misma transacción del cobro.
/// </summary>
public sealed partial class OtorgamientoDolaresTests
{
    private sealed class CompuertaCajaDolares : IPermisosDolares
    {
        public bool Abierta { get; set; } = true;
        public string? MotivoSinCajaDolares() => Abierta ? null : "cerrada por la prueba";
        public string? MotivoSinPactarDolares() => Abierta ? null : "cerrada por la prueba";
    }

    private readonly CompuertaCajaDolares _compuertaCaja = new();

    private CajaDolaresService CajaDolares() =>
        new(_ctx, _compuertaCaja, new RelojComercialFake(), NullLogger<CajaDolaresService>.Instance, _cotizaciones);

    private CreditoService CreditosConCajaDolares()
    {
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        var creditoDisponible = new CreditoDisponibleService(_ctx, NullLogger<CreditoDisponibleService>.Instance, _cotizaciones);
        return new CreditoService(
            _ctx, mapper, NullLogger<CreditoService>.Instance, new FinancialCalculationService(), _caja, creditoDisponible, _usuario,
            compuertaDolares: _compuerta, cotizacionesDolares: _cotizaciones, auditoria: _auditoria, habilitacionDolares: _habilitacion,
            cajaDolares: CajaDolares());
    }

    private Task<PagoCuotaResultado?> PagarConBilletesAsync(int cuotaId, decimal usd, string medio = "Efectivo", decimal pesosInformados = 1m, Guid? operacion = null) =>
        CreditosConCajaDolares().RegistrarPagoCuotaIndividualAsync(
            new PagoCuotaIndividualComando(cuotaId, pesosInformados, medio, null, null, RowVersionFija, operacion ?? Guid.NewGuid(), null,
                _cotizaciones.Actual?.Id, DolaresBilleteUsd: usd));

    [Fact]
    public async Task Billetes_CubrenLaCuota_ElCobroEsElEquivalente_YLaCajaRecibeDolares()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);

        // El monto en pesos informado por el formulario se ignora: manda el equivalente de los billetes a la cotización del cobro.
        var r = await PagarConBilletesAsync(cuotas[0], 100m, pesosInformados: 1m);

        Assert.NotNull(r);
        Assert.Equal((100_000m, 100m), (r!.ImporteRecibido, r.Dolares!.UsdAcreditados));
        var pago = Assert.Single((await CuotaAsync(cuotas[0])).Pagos);

        _ctx.ChangeTracker.Clear();
        var ingreso = await _ctx.MovimientosCajaDolares.AsNoTracking().SingleAsync();
        Assert.Equal(((int?)pago.Id, 100m, (decimal?)Cotizacion), (ingreso.PagoCuotaId, ingreso.MontoUsd, ingreso.TipoCambio));
        var cambio = await _ctx.MovimientosCaja.AsNoTracking().SingleAsync(m => m.Concepto == ConceptoMovimientoCaja.CambioMoneda);
        Assert.Equal((TipoMovimientoCaja.Egreso, 100_000m), (cambio.Tipo, cambio.Monto));
    }

    [Fact]
    public async Task Billetes_QueSuperanLaDeuda_CobranElSaldo_YElExcedenteEsVueltoEnPesos()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        var apertura = await _ctx.AperturasCaja.FirstAsync();
        apertura.MontoInicial = 10_000m;   // fondo para el vuelto
        await _ctx.SaveChangesAsync();

        // US$ 101 = $ 101.000 sobre una deuda de US$ 100 ($ 100.000): se cobra la deuda y $ 1.000 vuelven en pesos.
        var r = await PagarConBilletesAsync(cuotas[0], 101m);

        Assert.Equal((100_000m, 100m, EstadoCuota.Pagada), (r!.ImporteRecibido, r.Dolares!.UsdAcreditados, r.EstadoFinal));
        _ctx.ChangeTracker.Clear();
        var ingreso = await _ctx.MovimientosCajaDolares.AsNoTracking().SingleAsync();
        Assert.Equal((101m, (decimal?)101_000m, (decimal?)1_000m), (ingreso.MontoUsd, ingreso.EquivalentePesos, ingreso.VueltoPesos));
        var cambio = await _ctx.MovimientosCaja.AsNoTracking().SingleAsync(m => m.Concepto == ConceptoMovimientoCaja.CambioMoneda);
        Assert.Equal(101_000m, cambio.Monto);
    }

    [Fact]
    public async Task Billetes_Parciales_PaganParteDeLaCuota()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);

        var r = await PagarConBilletesAsync(cuotas[0], 40m);

        Assert.Equal((40_000m, 40m, EstadoCuota.Parcial), (r!.ImporteRecibido, r.Dolares!.UsdAcreditados, r.EstadoFinal));
        _ctx.ChangeTracker.Clear();
        Assert.Equal(40m, (await _ctx.MovimientosCajaDolares.AsNoTracking().SingleAsync()).MontoUsd);
    }

    [Fact]
    public async Task Billetes_ConOtroMedio_SeRechazaSinCobrar()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);

        await Assert.ThrowsAsync<PagoCuotaRechazadoException>(() => PagarConBilletesAsync(cuotas[0], 100m, medio: "Transferencia"));
        await AsertarSinCobroAsync(cuotas[0]);
    }

    [Fact]
    public async Task Billetes_SinPermisoDeMovimientosDeCaja_SeRechazaSinCobrar()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        ComoUsuario("cobrador", superAdmin: false);
        _usuario.Permisos.Add("cobranzas.create");
        _usuario.Permisos.Add("creditos.pay");

        var ex = await Assert.ThrowsAsync<PagoCuotaRechazadoException>(() => PagarConBilletesAsync(cuotas[0], 100m));
        Assert.Contains("caja.movements", ex.Message);
        await AsertarSinCobroAsync(cuotas[0]);
    }

    [Fact]
    public async Task Billetes_ConLaCajaEnDolaresCerrada_SeRechazaSinCobrar()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        _compuertaCaja.Abierta = false;

        await Assert.ThrowsAsync<PagoCuotaRechazadoException>(() => PagarConBilletesAsync(cuotas[0], 100m));
        await AsertarSinCobroAsync(cuotas[0]);
    }

    [Fact]
    public async Task Billetes_Reintento_ConLaMismaOperacion_NoDuplicaLaRecepcion()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        var operacion = Guid.NewGuid();

        await PagarConBilletesAsync(cuotas[0], 40m, operacion: operacion);
        await PagarConBilletesAsync(cuotas[0], 40m, operacion: operacion);

        _ctx.ChangeTracker.Clear();
        Assert.Single((await CuotaAsync(cuotas[0])).Pagos);
        Assert.Single(await _ctx.MovimientosCajaDolares.AsNoTracking().ToListAsync());
    }

    private async Task AsertarSinCobroAsync(int cuotaId)
    {
        _ctx.ChangeTracker.Clear();
        Assert.Empty((await CuotaAsync(cuotaId)).Pagos);
        Assert.False(await _ctx.MovimientosCajaDolares.AsNoTracking().AnyAsync());
        Assert.False(await _ctx.MovimientosCaja.AsNoTracking().AnyAsync(m => m.Concepto == ConceptoMovimientoCaja.CambioMoneda));
    }
}
