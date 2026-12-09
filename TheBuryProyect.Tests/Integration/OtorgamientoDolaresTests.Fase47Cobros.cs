using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using Xunit;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.7.2-4.7.4: cobro de créditos en dólares con punitorio en dólares (cobrado primero), recargo o descuento del medio de pago sobre el
/// equivalente en pesos y diferencia de cambio registrada. Servicios reales sobre SQLite (los CHECK reales se prueban en SQL Server).
/// El crédito se otorga a la cotización de origen 1.000 (constante de la clase).
/// </summary>
public sealed partial class OtorgamientoDolaresTests
{
    private CreditoService CreditosConAjuste(decimal porcentaje) =>
        new(_ctx, new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper(),
            NullLogger<CreditoService>.Instance, new FinancialCalculationService(), _caja,
            new CreditoDisponibleService(_ctx, NullLogger<CreditoDisponibleService>.Instance, _cotizaciones), _usuario,
            configuracionPagoService: new StubConfiguracionPagoAjuste { AjustePorcentaje = porcentaje },
            compuertaDolares: _compuerta, cotizacionesDolares: _cotizaciones, auditoria: _auditoria, habilitacionDolares: _habilitacion);

    private PunitorioService Punitorios() =>
        new(_ctx, new PunitorioCalculator(), RelojComercial.Sistema, _usuario, NullLogger<PunitorioService>.Instance, _compuerta);

    private async Task<PagoCuota> UnicoPagoAsync(int cuotaId)
    {
        _ctx.ChangeTracker.Clear();
        return await _ctx.PagosCuota.ConCreditosEnDolares().AsNoTracking().SingleAsync(p => p.CuotaId == cuotaId);
    }

    private static PagoCuotaIndividualComando Comando(int cuotaId, decimal pesos, string medio, int? cotizacionId, Guid? operacion = null) =>
        new(cuotaId, pesos, medio, null, null, RowVersionFija, operacion ?? Guid.NewGuid(), null, cotizacionId);

    // ---------------------------------------------------------------- diferencia de cambio (C-13 B)

    [Theory]
    [InlineData(1_600, 80_000, 50, 50_000, 30_000)]     // el dólar subió: diferencia positiva
    [InlineData(800, 40_000, 50, 50_000, -10_000)]      // el dólar bajó: diferencia negativa
    public async Task F47_DiferenciaDeCambio_SeRegistraConElOrigenYLaDelCobro_PositivaONegativa(
        double cotizacion, double pesos, double usdEsperados, double aOrigenEsperado, double diferenciaEsperada)
    {
        var (creditoId, cuotas) = await CreditoOtorgadoAsync(100m);
        _cotizaciones.Publicar((decimal)cotizacion);

        Assert.True(await PagarAsync(creditoId, cuotas[0], (decimal)pesos));

        var pago = await UnicoPagoAsync(cuotas[0]);
        Assert.Equal((decimal)usdEsperados, pago.ImporteAplicadoCuotaUsd);
        Assert.Equal((decimal)aOrigenEsperado, pago.ImporteCuotaAOrigen);
        Assert.Equal((decimal)diferenciaEsperada, pago.DiferenciaCambio);
        Assert.Equal(pago.ImporteAplicadoCuota, pago.ImporteCuotaAOrigen + pago.DiferenciaCambio);   // pesos de la cuota = origen + diferencia
        Assert.Equal(0m, pago.ImporteAjusteMedioPago);
        Assert.Equal(pago.ImporteTotal, pago.ImporteCobrado);
    }

    // ---------------------------------------------------------------- medios de pago (recargo y descuento)

    [Theory]
    [InlineData(10, 8_000, 88_000)]      // recargo 10 % sobre $ 80.000
    [InlineData(-5, -4_000, 76_000)]     // descuento 5 %
    public async Task F47_AjusteDelMedio_SeCalculaSobreElEquivalenteEnPesos_YDeudaAjusteYCobradoQuedanSeparados(
        double porcentaje, double ajusteEsperado, double cobradoEsperado)
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        _cotizaciones.Publicar(1_600m);
        var servicio = CreditosConAjuste((decimal)porcentaje);
        var cotizacionId = _cotizaciones.Actual!.Id;

        // Antes de confirmar: dólares cancelados, ajuste y total a cobrar.
        var vista = await servicio.PrevisualizarPagoCuotaAsync(Comando(cuotas[0], 80_000m, "Tarjeta Débito", cotizacionId));
        Assert.Equal(50m, vista!.Dolares!.UsdACuota);
        Assert.Equal((decimal)ajusteEsperado, vista.Dolares.AjusteMedioPago);
        Assert.Equal((decimal)cobradoEsperado, vista.Dolares.TotalACobrar);

        var resultado = await servicio.RegistrarPagoCuotaIndividualAsync(Comando(cuotas[0], 80_000m, "Tarjeta Débito", cotizacionId));
        Assert.NotNull(resultado);

        var pago = await UnicoPagoAsync(cuotas[0]);
        Assert.Equal(80_000m, pago.ImporteTotal);                        // deuda cancelada en pesos
        Assert.Equal((decimal)ajusteEsperado, pago.ImporteAjusteMedioPago);
        Assert.Equal((decimal)cobradoEsperado, pago.ImporteCobrado);     // lo que entra a caja
        Assert.Equal((decimal)porcentaje, pago.PorcentajeAjusteMedioPago);
        Assert.Equal(50m, pago.ImporteUsdAcreditado);                    // el ajuste no cancela dólares
        Assert.Equal(30_000m, pago.DiferenciaCambio);                    // ni entra en la diferencia de cambio
        Assert.Equal(new[] { (decimal)cobradoEsperado }, _caja.Cobros);  // caja: base + ajuste
        Assert.Equal(50m, (await CuotaAsync(cuotas[0])).MontoPagadoUsd);
    }

    [Fact]
    public async Task F47_ReintentoDelMismoCobroConAjuste_DevuelveElOriginal_SinDuplicarCajaNiAjuste()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        _cotizaciones.Publicar(1_600m);
        var servicio = CreditosConAjuste(10m);
        var operacion = Guid.NewGuid();
        var cotizacionId = _cotizaciones.Actual!.Id;

        await servicio.RegistrarPagoCuotaIndividualAsync(Comando(cuotas[0], 80_000m, "Tarjeta Débito", cotizacionId, operacion));
        await servicio.RegistrarPagoCuotaIndividualAsync(Comando(cuotas[0], 80_000m, "Tarjeta Débito", cotizacionId, operacion));

        Assert.Single(_caja.Cobros);
        var pago = await UnicoPagoAsync(cuotas[0]);
        Assert.Equal(8_000m, pago.ImporteAjusteMedioPago);
        Assert.Equal(50m, (await CuotaAsync(cuotas[0])).MontoPagadoUsd);
    }

    // ---------------------------------------------------------------- punitorios en dólares

    private async Task ConfigurarPunitoriosAsync()
    {
        // Pesos: 50 % (alto a propósito, para probar que dólares NO la usa). Dólares: 5 % cada 30 días, sin gracia.
        _ctx.ConfiguracionesPunitorio.Add(new ConfiguracionPunitorio
        {
            Moneda = ModalidadCredito.PesosFijos, Porcentaje = 50m, PeriodoDias = 30, DiasGracia = 0, VigenteDesde = new DateOnly(2000, 1, 1), Activa = true, AplicacionRetroactiva = true
        });
        _ctx.ConfiguracionesPunitorio.Add(new ConfiguracionPunitorio
        {
            Moneda = ModalidadCredito.Dolares, Porcentaje = 5m, PeriodoDias = 30, DiasGracia = 0, VigenteDesde = new DateOnly(2000, 1, 1), Activa = true, AplicacionRetroactiva = true
        });
        await _ctx.SaveChangesAsync();
        _ctx.ChangeTracker.Clear();
    }

    private async Task VencerCuotaAsync(int cuotaId, int dias)
    {
        var hoy = RelojComercial.Sistema.HoyComercial;
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Cuotas SET FechaVencimiento = {0}, Estado = {1} WHERE Id = {2}",
            hoy.AddDays(-dias).ToDateTime(TimeOnly.MinValue), (int)EstadoCuota.Vencida, cuotaId);
        _ctx.ChangeTracker.Clear();
    }

    [Fact]
    public async Task F47_PunitorioEnDolares_UsaSuPropiaTasa_SobreElSaldoVencidoEnUsd()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        await ConfigurarPunitoriosAsync();
        await VencerCuotaAsync(cuotas[0], 30);

        var calculo = await Punitorios().CalcularCuotaAsync(cuotas[0]);

        Assert.True(calculo.EnDolares);
        Assert.Equal(5m, calculo.PunitorioCalculado);                    // 5 % de US$ 100, no el 50 % de pesos
        Assert.Equal(100m, calculo.SaldoImpago);
    }

    [Fact]
    public async Task F47_SinVersionDeDolares_NoHayPunitorio_AunqueExistaLaDePesos()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        _ctx.ConfiguracionesPunitorio.Add(new ConfiguracionPunitorio
        {
            Moneda = ModalidadCredito.PesosFijos, Porcentaje = 50m, PeriodoDias = 30, DiasGracia = 0, VigenteDesde = new DateOnly(2000, 1, 1), Activa = true, AplicacionRetroactiva = true
        });
        await _ctx.SaveChangesAsync();
        await VencerCuotaAsync(cuotas[0], 30);

        var calculo = await Punitorios().CalcularCuotaAsync(cuotas[0]);

        Assert.Null(calculo.PunitorioCalculado);
        Assert.Equal(EstadoResultadoPunitorio.SinConfiguracion, calculo.EstadoCalculo);
    }

    [Fact]
    public async Task F47_PunitorioAplicado_SeCobraPrimeroEnPesosALaCotizacionDelCobro_YDespuesLaCuota()
    {
        var (creditoId, cuotas) = await CreditoOtorgadoAsync(100m);
        await ConfigurarPunitoriosAsync();
        await VencerCuotaAsync(cuotas[0], 30);
        var aplicado = await Punitorios().AplicarAsync(cuotas[0], new PunitorioAplicarComando { Motivo = "Mora de prueba" });
        Assert.Equal(ModalidadCredito.Dolares, aplicado.Moneda);
        Assert.Equal(5m, aplicado.Importe);                               // US$
        _cotizaciones.Publicar(1_600m);

        // $ 16.000 a 1.600 = US$ 10: US$ 5 al punitorio ($ 8.000) y US$ 5 a la cuota ($ 8.000).
        Assert.True(await PagarAsync(creditoId, cuotas[0], 16_000m));

        var pago = await UnicoPagoAsync(cuotas[0]);
        Assert.Equal(10m, pago.ImporteUsdAcreditado);
        Assert.Equal(5m, pago.ImporteAplicadoPunitorioUsd);
        Assert.Equal(5m, pago.ImporteAplicadoCuotaUsd);
        Assert.Equal(8_000m, pago.ImporteAplicadoPunitorio);
        Assert.Equal(8_000m, pago.ImporteAplicadoCuota);
        Assert.Equal(aplicado.Id, pago.PunitorioAplicadoId);
        Assert.Equal(3_000m, pago.DiferenciaCambio);                      // solo sobre la cuota: 8.000 − 5 × 1.000
        var cuota = await CuotaAsync(cuotas[0]);
        Assert.Equal(5m, cuota.MontoPagadoUsd);
        _ctx.ChangeTracker.Clear();
        Assert.Equal(EstadoPunitorioAplicado.Pagado,
            (await _ctx.PunitoriosAplicados.ConCreditosEnDolares().AsNoTracking().SingleAsync(p => p.Id == aplicado.Id)).Estado);
    }

    [Fact]
    public async Task F47_CobroMenorAlPunitorio_SoloCancelaPunitorio_YLaCuotaSigueIgual()
    {
        var (creditoId, cuotas) = await CreditoOtorgadoAsync(100m);
        await ConfigurarPunitoriosAsync();
        await VencerCuotaAsync(cuotas[0], 30);
        await Punitorios().AplicarAsync(cuotas[0], new PunitorioAplicarComando { Motivo = "Mora de prueba" });
        _cotizaciones.Publicar(1_600m);

        Assert.True(await PagarAsync(creditoId, cuotas[0], 3_200m));      // US$ 2 de los US$ 5

        var pago = await UnicoPagoAsync(cuotas[0]);
        Assert.Equal(2m, pago.ImporteAplicadoPunitorioUsd);
        Assert.Equal(0m, pago.ImporteAplicadoCuotaUsd);
        Assert.Equal(0m, pago.DiferenciaCambio);
        Assert.Equal(0m, (await CuotaAsync(cuotas[0])).MontoPagadoUsd);
        Assert.Equal(3m, await Punitorios().ObtenerPunitorioAplicadoPendienteAsync(cuotas[0]));
    }

    [Fact]
    public async Task F47_CambiarLaConfiguracionDePunitorios_NoAlteraUnPunitorioYaAplicado()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        await ConfigurarPunitoriosAsync();
        await VencerCuotaAsync(cuotas[0], 30);
        var aplicado = await Punitorios().AplicarAsync(cuotas[0], new PunitorioAplicarComando { Motivo = "Mora de prueba" });

        _ctx.ConfiguracionesPunitorio.Add(new ConfiguracionPunitorio
        {
            Moneda = ModalidadCredito.Dolares, Porcentaje = 20m, PeriodoDias = 30, DiasGracia = 0, VigenteDesde = RelojComercial.Sistema.HoyComercial.AddDays(1), Activa = true
        });
        await _ctx.SaveChangesAsync();

        Assert.Equal(5m, await Punitorios().ObtenerPunitorioAplicadoPendienteAsync(cuotas[0]));
        _ctx.ChangeTracker.Clear();
        Assert.Equal(5m, (await _ctx.PunitoriosAplicados.ConCreditosEnDolares().AsNoTracking().SingleAsync(p => p.Id == aplicado.Id)).Importe);
    }

    [Fact]
    public async Task F47_PunitorioDeUnCreditoEnPesos_SigueIgual_ConSuTasaDePesos()
    {
        await ConfigurarPunitoriosAsync();
        await SembrarAsync();
        var v = await NuevaVentaAsync();
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.PesosFijos, anticipo: 0m, cuotas: 1));
        Assert.True(await _ventas.ConfirmarVentaCreditoAsync(v.VentaId));
        _ctx.ChangeTracker.Clear();
        var cuota = await _ctx.Cuotas.AsNoTracking().SingleAsync(c => c.CreditoId == v.CreditoId);
        await VencerCuotaAsync(cuota.Id, 30);

        var calculo = await Punitorios().CalcularCuotaAsync(cuota.Id);

        Assert.False(calculo.EnDolares);
        Assert.Equal(Math.Round(cuota.MontoTotal * 0.5m, 2), calculo.PunitorioCalculado);   // 50 % de pesos
    }
}
