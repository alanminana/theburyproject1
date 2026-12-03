using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Moneda;
using Xunit;

namespace TheBuryProject.Tests.Integration;

/// <summary>Fase 4.7.1: tasa y gastos administrativos propios de los créditos en dólares, por plan.</summary>
public sealed partial class OtorgamientoDolaresTests
{
    private async Task CondicionesPlanAsync(int cuotas, decimal? tasaUsd, decimal? gastos = null, bool financiar = false, decimal? tasaPesos = null)
    {
        _ctx.ChangeTracker.Clear();
        var plan = await _ctx.ConfiguracionCreditoPersonalCuotas.FirstAsync(p => p.CantidadCuotas == cuotas);
        plan.TasaMensualUsd = tasaUsd;
        plan.GastosAdministrativosDolares = gastos;
        plan.FinanciarGastosDolares = financiar;
        if (tasaPesos is not null) plan.TasaMensual = tasaPesos;
        await _ctx.SaveChangesAsync();
        _ctx.ChangeTracker.Clear();
    }

    [Fact]
    public async Task F47_PlanSinTasaEnDolares_NoOtorgaEnDolares_AunqueAdmitaDolares()
    {
        await SembrarAsync();
        await CondicionesPlanAsync(4, tasaUsd: null);
        var v = await NuevaVentaAsync();

        var ex = await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() =>
            _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares)));

        Assert.Contains("tasa para créditos en dólares", ex.Message);
        Assert.Equal(ModalidadCredito.PesosFijos, (await CreditoAsync(v.CreditoId)).Modalidad);
    }

    [Fact]
    public async Task F47_LaTasaEnDolaresEsIndependiente_YLaDePesosNoCambia()
    {
        await SembrarAsync();
        await CondicionesPlanAsync(4, tasaUsd: 12m);

        var usd = await NuevaVentaAsync();
        // El formulario manda 10 % (la de pesos): en dólares manda la del plan, nunca el formulario.
        await _creditos.ConfigurarCreditoAsync(Comando(usd.VentaId, usd.CreditoId, usd.Total, ModalidadCredito.Dolares));
        Assert.True(await _ventas.ConfirmarVentaCreditoAsync(usd.VentaId));
        var pesos = await NuevaVentaAsync();
        await _creditos.ConfigurarCreditoAsync(Comando(pesos.VentaId, pesos.CreditoId, pesos.Total, ModalidadCredito.PesosFijos));

        var creditoUsd = await CreditoAsync(usd.CreditoId);
        Assert.Equal(12m, creditoUsd.TasaInteresAplicada);
        var interesEsperado = Math.Round(creditoUsd.MontoFinanciadoUsd!.Value * 12m / 100m, 2, MidpointRounding.AwayFromZero);
        Assert.Equal(interesEsperado, creditoUsd.Cuotas.Sum(c => c.MontoInteresUsd));

        var creditoPesos = await CreditoAsync(pesos.CreditoId);
        Assert.Equal(10m, creditoPesos.TasaInteresAplicada);            // pesos: la del formulario/plan de pesos, como siempre
        Assert.Null(creditoPesos.GastosAdministrativosUsd);
    }

    [Fact]
    public async Task F47_GastosFinanciados_SeConviertenUnaVezAlOrigen_YVanAparteEnLasCuotas()
    {
        await SembrarAsync();
        await CondicionesPlanAsync(3, tasaUsd: 0m, gastos: 10_000m, financiar: true);   // a 1.000: US$ 10 → 3,33 + 3,33 + 3,34
        var v = await NuevaVentaAsync();

        // Reconfigurar dos veces no suma gastos: se recalculan.
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares, cuotas: 3));
        _ctx.ChangeTracker.Clear();
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares, cuotas: 3));
        Assert.True(await _ventas.ConfirmarVentaCreditoAsync(v.VentaId));

        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(10m, credito.GastosAdministrativosUsd);
        Assert.Equal(10_000m, credito.GastosAdministrativos);            // declarados en pesos
        var cuotas = credito.Cuotas.OrderBy(c => c.NumeroCuota).ToList();
        Assert.Equal(new decimal?[] { 3.33m, 3.33m, 3.34m }, cuotas.Select(c => c.MontoGastosUsd).ToArray());
        Assert.All(cuotas, c => Assert.Equal(c.MontoCapitalUsd + c.MontoInteresUsd + c.MontoGastosUsd, c.MontoTotalUsd));
        Assert.Equal(credito.MontoFinanciadoUsd, cuotas.Sum(c => c.MontoCapitalUsd));   // los gastos no son capital
        Assert.Equal(0m, cuotas.Sum(c => c.MontoInteresUsd));                           // ni generan interés
        Assert.Equal(credito.MontoFinanciadoUsd + 10m, cuotas.Sum(c => c.MontoTotalUsd));
    }

    [Fact]
    public async Task F47_GastosNoFinanciados_SoloSeDeclaran_ComoEnPesos()
    {
        await SembrarAsync();
        await CondicionesPlanAsync(4, tasaUsd: 10m, gastos: 5_000m, financiar: false);
        var v = await NuevaVentaAsync();
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares));
        Assert.True(await _ventas.ConfirmarVentaCreditoAsync(v.VentaId));

        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(5_000m, credito.GastosAdministrativos);
        Assert.Null(credito.GastosAdministrativosUsd);
        Assert.All(credito.Cuotas, c => Assert.Null(c.MontoGastosUsd));
    }

    [Fact]
    public async Task F47_CambiarLasCondicionesDelPlan_NoAlteraLosCreditosYaOtorgados()
    {
        await SembrarAsync();
        await CondicionesPlanAsync(4, tasaUsd: 10m, gastos: 4_000m, financiar: true);
        var v = await NuevaVentaAsync();
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares));
        Assert.True(await _ventas.ConfirmarVentaCreditoAsync(v.VentaId));
        var antes = await CreditoAsync(v.CreditoId);

        _ctx.ChangeTracker.Clear();
        var plan = await _ctx.ConfiguracionCreditoPersonalCuotas.AsNoTracking().FirstAsync(p => p.CantidadCuotas == 4);
        await _habilitacion.CambiarCondicionesPlanAsync(plan.Id, 30m, 90_000m, true, "Cambio de prueba posterior");

        var despues = await CreditoAsync(v.CreditoId);
        Assert.Equal(antes.TasaInteresAplicada, despues.TasaInteresAplicada);
        Assert.Equal(antes.GastosAdministrativosUsd, despues.GastosAdministrativosUsd);
        Assert.Equal(antes.Cuotas.OrderBy(c => c.Id).Select(c => (c.MontoTotalUsd, c.MontoGastosUsd, c.MontoInteresUsd)),
            despues.Cuotas.OrderBy(c => c.Id).Select(c => (c.MontoTotalUsd, c.MontoGastosUsd, c.MontoInteresUsd)));
    }

    [Fact]
    public async Task F47_CondicionesDelPlan_SoloSuperAdmin_ConMotivo_YQuedanAuditadasConAntesYDespues()
    {
        await SembrarAsync();
        var plan = await _ctx.ConfiguracionCreditoPersonalCuotas.AsNoTracking().FirstAsync(p => p.CantidadCuotas == 6);

        ComoUsuario("gerente", superAdmin: false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _habilitacion.CambiarCondicionesPlanAsync(plan.Id, 5m, null, false, "Motivo válido"));
        ComoUsuario("super.admin", superAdmin: true);
        await Assert.ThrowsAsync<ArgumentException>(() => _habilitacion.CambiarCondicionesPlanAsync(plan.Id, 5m, null, false, "x"));
        await Assert.ThrowsAsync<ArgumentException>(() => _habilitacion.CambiarCondicionesPlanAsync(plan.Id, -1m, null, false, "Motivo válido"));

        await _habilitacion.CambiarCondicionesPlanAsync(plan.Id, 7.5m, 3_000m, true, "Alta de condiciones en dólares");

        _ctx.ChangeTracker.Clear();
        var guardado = await _ctx.ConfiguracionCreditoPersonalCuotas.AsNoTracking().FirstAsync(p => p.Id == plan.Id);
        Assert.Equal(7.5m, guardado.TasaMensualUsd);
        Assert.Equal(3_000m, guardado.GastosAdministrativosDolares);
        Assert.True(guardado.FinanciarGastosDolares);
        Assert.Equal(plan.TasaMensual, guardado.TasaMensual);           // la de pesos no se toca
        var evento = Assert.Single(_auditoria.Eventos, e => e.Accion == HabilitacionCreditosDolares.AccionCondiciones);
        Assert.Contains("10 %", evento.Detalle);                           // antes (la tasa sembrada por las pruebas)
        Assert.Contains("7,5 %", evento.Detalle);                          // después
        Assert.Contains("Alta de condiciones en dólares", evento.Detalle);
    }

    [Theory]
    [InlineData(10.00, 3, new[] { 3.33, 3.33, 3.34 })]
    [InlineData(0.05, 9, new[] { 0.00, 0.00, 0.00, 0.00, 0.00, 0.00, 0.00, 0.00, 0.05 })]
    [InlineData(12.00, 4, new[] { 3.00, 3.00, 3.00, 3.00 })]
    public void F47_DistribuirGastos_SumaExacta_ConElRestoEnLaUltima(double gastos, int cuotas, double[] esperado)
    {
        var resultado = CreditoDolaresCalculador.DistribuirGastos((decimal)gastos, cuotas);
        Assert.Equal(esperado.Select(e => (decimal)e).ToArray(), resultado);
        Assert.Equal((decimal)gastos, resultado.Sum());
    }
}
