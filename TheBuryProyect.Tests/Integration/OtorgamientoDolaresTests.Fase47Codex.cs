using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using Xunit;

namespace TheBuryProject.Tests.Integration;

/// <summary>Revisión de Codex sobre 4.7: redondeos de la corrida (origen y reparto punitorio/cuota) y reintento idempotente con punitorio.</summary>
public sealed partial class OtorgamientoDolaresTests
{
    private const decimal CotizacionConMedioCentavo = 1_000.5m;   // US$ 0,01 = $ 10,005: cada centavo de dólar redondea distinto

    [Fact]
    public async Task F47_Codex_VariosCobrosALaCotizacionDeOrigen_NoGeneranDiferenciaDeCambioFicticia()
    {
        _cotizaciones.Publicar(CotizacionConMedioCentavo);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);            // origen = 1.000,50

        await PagarIndividualAsync(cuotas[0], 10.01m);                   // US$ 0,01 (R(10,005) = 10,01)
        await PagarIndividualAsync(cuotas[0], 10.00m);                   // US$ 0,01 más: la corrida completa vale R(20,01) = 20,01

        _ctx.ChangeTracker.Clear();
        var pagos = await _ctx.PagosCuota.ConCreditosEnDolares().AsNoTracking().Where(p => p.CuotaId == cuotas[0]).ToListAsync();
        Assert.Equal(2, pagos.Count);
        Assert.Equal(20.01m, pagos.Sum(p => p.ImporteCuotaAOrigen));    // R(0,02 × 1.000,50), no 10,01 + 10,01
        Assert.Equal(0m, pagos.Sum(p => p.DiferenciaCambio));            // misma cotización: diferencia nula
    }

    [Fact]
    public async Task F47_Codex_RepartoPunitorioCuota_SigueLaCorrida_YElPunitorioSumaSuValorExacto()
    {
        _cotizaciones.Publicar(CotizacionConMedioCentavo);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        await ConfigurarPunitoriosAsync();
        await VencerCuotaAsync(cuotas[0], 30);
        var aplicado = await Punitorios().AplicarAsync(cuotas[0], new PunitorioAplicarComando { Motivo = "Mora de prueba" });
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE PunitoriosAplicados SET Importe = 0.02 WHERE Id = {0}", aplicado.Id);   // US$ 0,02 exactos
        _ctx.ChangeTracker.Clear();

        await PagarIndividualAsync(cuotas[0], 10.01m);                   // US$ 0,01 de punitorio
        await PagarIndividualAsync(cuotas[0], 20.01m);                   // US$ 0,01 de punitorio + US$ 0,01 de cuota

        _ctx.ChangeTracker.Clear();
        var pagos = await _ctx.PagosCuota.ConCreditosEnDolares().AsNoTracking().Where(p => p.CuotaId == cuotas[0]).OrderBy(p => p.Id).ToListAsync();
        Assert.Equal(0.02m, pagos.Sum(p => p.ImporteAplicadoPunitorioUsd));
        Assert.Equal(20.01m, pagos.Sum(p => p.ImporteAplicadoPunitorio));   // R(0,02 × 1.000,50): sin el centavo de más
        Assert.Equal(10.01m, pagos[1].ImporteAplicadoCuota);
        Assert.Equal(pagos.Sum(p => p.ImporteTotal), pagos.Sum(p => (p.ImporteAplicadoPunitorio ?? 0m) + (p.ImporteAplicadoCuota ?? 0m)));
        Assert.Equal(0m, pagos[1].DiferenciaCambio);                      // misma cotización que el origen
    }

    [Fact]
    public async Task F47_Codex_ReintentoDeUnCobroQueSoloCanceloParteDelPunitorio_NoLoInformaSaldado()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        await ConfigurarPunitoriosAsync();
        await VencerCuotaAsync(cuotas[0], 30);
        await Punitorios().AplicarAsync(cuotas[0], new PunitorioAplicarComando { Motivo = "Mora de prueba" });   // US$ 5
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Cuotas SET RowVersion = X'0102030405060708' WHERE Id = {0}", cuotas[0]);
        _ctx.ChangeTracker.Clear();
        _cotizaciones.Publicar(1_600m);
        var operacion = Guid.NewGuid();

        var original = await PagarIndividualAsync(cuotas[0], 3_200m, operacion);   // US$ 2 de los US$ 5
        var reintento = await PagarIndividualAsync(cuotas[0], 3_200m, operacion);

        Assert.NotNull(original);
        Assert.NotNull(reintento);
        Assert.Equal(original!.PagoCuotaId, reintento!.PagoCuotaId);
        Assert.NotEqual(EstadoCuota.Pagada, reintento.EstadoFinal);
        Assert.True(reintento.PunitorioRestante > 0m);
        Assert.False(reintento.Dolares!.CancelaSaldo);
        Assert.Equal(3m, reintento.Dolares.PunitorioPendienteUsd);
    }

    [Fact]
    public async Task F47_Codex_CobroPrevioSinDesglose_CuentaComoCuotaEnLaCorridaDeOrigen()
    {
        _cotizaciones.Publicar(CotizacionConMedioCentavo);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        await PagarIndividualAsync(cuotas[0], 10.01m);
        // Un cobro registrado antes de 4.7 no tenía la parte de cuota separada.
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE PagosCuota SET ImporteAplicadoCuotaUsd = NULL WHERE CuotaId = {0}", cuotas[0]);
        _ctx.ChangeTracker.Clear();

        await PagarIndividualAsync(cuotas[0], 10.00m);

        _ctx.ChangeTracker.Clear();
        var nuevo = await _ctx.PagosCuota.ConCreditosEnDolares().AsNoTracking().Where(p => p.CuotaId == cuotas[0]).OrderBy(p => p.Id).LastAsync();
        Assert.Equal(10.00m, nuevo.ImporteCuotaAOrigen);                 // R(0,02 · c) − R(0,01 · c), no 10,01
        Assert.Equal(0m, nuevo.DiferenciaCambio);
    }
}
