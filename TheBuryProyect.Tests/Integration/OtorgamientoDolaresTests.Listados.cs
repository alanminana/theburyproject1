using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>Fase 4.4: los listados del crédito (Index y panel por cliente) ven los créditos en dólares, con su deuda en dólares y su equivalente aparte.</summary>
public sealed partial class OtorgamientoDolaresTests
{
    [Fact]
    public async Task Listados_GetAllYGetByClienteId_VenElCreditoEnDolares_ConSaldoEnDolaresYEquivalenteAparte()
    {
        _cotizaciones.Publicar(1_600m);
        var (creditoId, cuotas) = await CreditoOtorgadoAsync(100m, cuotas: 2);
        await PagarIndividualAsync(cuotas[0], 80_000m);                       // cancela US$ 50 de la primera cuota
        var clienteId = (await _ctx.Creditos.ConCreditosEnDolares().AsNoTracking().FirstAsync(c => c.Id == creditoId)).ClienteId;
        _cotizaciones.Publicar(2_000m);                                       // el dólar sube después

        var todos = await _creditos.GetAllAsync();
        var delCliente = await _creditos.GetByClienteIdAsync(clienteId);

        foreach (var lista in new[] { todos, delCliente })
        {
            var credito = Assert.Single(lista, c => c.Id == creditoId);
            Assert.True(credito.EsEnDolares);
            Assert.Equal(150m, credito.SaldoPendienteUsd);                   // 200 − 50
            Assert.Equal(300_000m, credito.SaldoEquivalentePesos);           // 150 × 2.000 (a la cotización de hoy)
            Assert.Equal(2_000m, credito.CotizacionEquivalente);
            var primera = credito.Cuotas.Single(c => c.NumeroCuota == 1);
            Assert.Equal(50m, primera.SaldoPendienteUsd);
            Assert.Equal(100_000m, primera.SaldoEquivalentePesos);
        }
    }

    [Fact]
    public async Task Listados_ElFiltroDeCuotasVencidasEncuentraElCreditoEnDolares()
    {
        _cotizaciones.Publicar(1_600m);
        var (creditoId, cuotas) = await CreditoOtorgadoAsync(100m);
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Cuotas SET FechaVencimiento = {0}, Estado = {1} WHERE Id = {2}",
            DateTime.UtcNow.Date.AddDays(-10), (int)EstadoCuota.Vencida, cuotas[0]);
        _ctx.ChangeTracker.Clear();

        var vencidos = await _creditos.GetAllAsync(new CreditoFilterViewModel { SoloCuotasVencidas = true });

        Assert.Contains(vencidos, c => c.Id == creditoId);
    }
}
