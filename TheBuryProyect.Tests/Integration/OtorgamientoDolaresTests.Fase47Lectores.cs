using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Helpers;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using Xunit;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Cierre de la 4.7: lectores (dashboard y KPIs de mora) frente a los campos nuevos del cobro en dólares. Con un cobro real que cancela punitorio y
/// cuota y lleva recargo o descuento del medio, la COBRANZA mide la deuda de cuota cancelada (como en pesos, Cuota.MontoPagado), sin punitorio ni
/// ajuste; el DINERO INGRESADO es el de caja (PagoCuota.ImporteCobrado). Antes de la corrección los lectores sumaban ImporteTotal (cuota + punitorio).
/// </summary>
public sealed partial class OtorgamientoDolaresTests
{
    private sealed class ScoringNulo : IClienteScoringService
    {
        public Task<ConfiguracionScoringCliente> GetConfiguracionAsync(CancellationToken ct = default) => Task.FromResult(ConfiguracionScoringCliente.CrearDefault());
        public Task<ClienteScoringResultado?> RecalcularAsync(int clienteId, CancellationToken ct = default) => Task.FromResult<ClienteScoringResultado?>(null);
        public Task<ClienteScoringResultado?> RecalcularYAuditarAsync(int clienteId, string origen, string? observacion = null, string? registradoPor = null, CancellationToken ct = default) =>
            Task.FromResult<ClienteScoringResultado?>(null);
        public Task<RecalculoGlobalScoringResultado> RecalcularTodosAsync(RecalculoGlobalScoringOpciones opciones, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private MoraService MoraLectora() => new(
        _ctx, new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper(), NullLogger<MoraService>.Instance,
        _creditos, new ScoringNulo(), RelojComercial.Sistema, null, _cotizaciones);

    [Theory]
    [InlineData(10, 17_600)]     // recargo 10 %: entran $ 17.600
    [InlineData(-5, 15_200)]     // descuento 5 %: entran $ 15.200
    public async Task F47_Lectores_CobroConPunitorioYAjuste_LaCobranzaEsLaCuotaCancelada_YLaCajaElDineroIngresado(double porcentaje, double cajaEsperada)
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        await ConfigurarPunitoriosAsync();
        await VencerCuotaAsync(cuotas[0], 30);
        await Punitorios().AplicarAsync(cuotas[0], new PunitorioAplicarComando { Motivo = "Mora de prueba" });   // US$ 5
        _cotizaciones.Publicar(1_600m);

        // $ 16.000 a 1.600 = US$ 10: US$ 5 al punitorio ($ 8.000) y US$ 5 a la cuota ($ 8.000); el medio ajusta sobre los $ 16.000.
        Assert.NotNull(await CreditosConAjuste((decimal)porcentaje)
            .RegistrarPagoCuotaIndividualAsync(Comando(cuotas[0], 16_000m, "Tarjeta Débito", _cotizaciones.Actual!.Id)));

        var pago = await UnicoPagoAsync(cuotas[0]);
        Assert.Equal(16_000m, pago.ImporteTotal);
        Assert.Equal(8_000m, pago.ImporteAplicadoCuota);
        Assert.Equal((decimal)cajaEsperada, pago.ImporteCobrado);
        Assert.Equal(new[] { (decimal)cajaEsperada }, _caja.Cobros);                   // dinero ingresado

        var dashboard = await new DashboardService(_ctx, NullLogger<DashboardService>.Instance, RelojComercial.Sistema, _cotizaciones).GetDashboardDataAsync();
        Assert.Equal(8_000m, dashboard.CobranzaHoy);                                     // deuda de cuota cancelada: sin punitorio ni ajuste
        Assert.Equal(8_000m, dashboard.CobranzaMes);
        var hoy = RelojComercial.Sistema.HoyComercial;
        var mes = Assert.Single(dashboard.CobranzaUltimos6Meses, m => m.Mes == hoy.Month && m.Anio == hoy.Year);
        Assert.Equal(5m, mes.MontoRecaudadoUsd);                                         // dólares de cuota, no los US$ 5 del punitorio
        Assert.Equal(8_000m, mes.PesosCobradosEnDolares);

        var kpis = await MoraLectora().GetDashboardKPIsAsync();
        Assert.Equal(1, kpis.CobrosHoy);
        Assert.Equal(8_000m, kpis.MontoCobradoHoy);
    }

    [Fact]
    public async Task F47_CobroAnteriorALa47_SinDiferenciaRegistrada_NoSeRecalcula_SeInformaAparte_YLaCobranzaUsaLoAcreditado()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m, cuotas: 2);
        _cotizaciones.Publicar(1_600m);
        await PagarIndividualAsync(cuotas[0], 80_000m);                  // cobro de la 4.7: +30.000
        await PagarIndividualAsync(cuotas[1], 48_000m);                  // US$ 30
        // El segundo queda como un cobro anterior a la 4.7: sin parte en dólares, valor a origen, diferencia, ajuste ni cobrado.
        var anterior = (await UnicoPagoAsync(cuotas[1])).Id;
        await _ctx.Database.ExecuteSqlRawAsync(
            "UPDATE PagosCuota SET ImporteAplicadoCuotaUsd = NULL, ImporteAplicadoPunitorioUsd = NULL, ImporteCuotaAOrigen = NULL, DiferenciaCambio = NULL, " +
            "ImporteAjusteMedioPago = NULL, PorcentajeAjusteMedioPago = NULL, ImporteCobrado = NULL WHERE Id = {0}", anterior);
        _ctx.ChangeTracker.Clear();

        var reporte = await Diferencias().ConsultarAsync(new FiltroDiferenciasCambio(null, null, null, null));
        Assert.Single(reporte.Filas);
        Assert.Equal(30_000m, reporte.Neto);                             // el anterior no se recalcula ni suma
        Assert.Equal(1, reporte.CobrosSinDiferenciaRegistrada);
        Assert.Equal(0, (await Diferencias().ConsultarAsync(new FiltroDiferenciasCambio(null, null, null, "NO-EXISTE"))).CobrosSinDiferenciaRegistrada);

        var dashboard = await new DashboardService(_ctx, NullLogger<DashboardService>.Instance, RelojComercial.Sistema, _cotizaciones).GetDashboardDataAsync();
        Assert.Equal(128_000m, dashboard.CobranzaHoy);                   // 80.000 + 48.000: el anterior cae en lo acreditado (todo fue cuota)
        var hoy = RelojComercial.Sistema.HoyComercial;
        Assert.Equal(80m, Assert.Single(dashboard.CobranzaUltimos6Meses, m => m.Mes == hoy.Month && m.Anio == hoy.Year).MontoRecaudadoUsd);
    }
}
