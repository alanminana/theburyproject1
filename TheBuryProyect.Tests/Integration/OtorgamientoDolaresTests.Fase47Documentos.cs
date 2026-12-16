using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Documentos;
using Xunit;

namespace TheBuryProject.Tests.Integration;

/// <summary>Fase 4.7.5 (C-12): soporte de plantillas para créditos en dólares, siempre como documento de PRUEBA y sin cláusulas definitivas.</summary>
public sealed partial class OtorgamientoDolaresTests
{
    [Fact]
    public async Task F47_DocumentoDePrueba_IncluyeCapitalInteresGastosPlanCondicionesYElDesgloseDeCadaCobro()
    {
        await SembrarAsync();
        await CondicionesPlanAsync(2, tasaUsd: 10m, gastos: 4_000m, financiar: true);   // a 1.000: US$ 4 de gastos, 2 + 2
        var v = await NuevaVentaAsync();
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares, anticipo: 0m, cuotas: 2));
        Assert.True(await _ventas.ConfirmarVentaCreditoAsync(v.VentaId));
        _ctx.ChangeTracker.Clear();
        var cuota1 = await _ctx.Cuotas.ConCreditosEnDolares().AsNoTracking().Where(c => c.CreditoId == v.CreditoId).OrderBy(c => c.NumeroCuota).FirstAsync();
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Cuotas SET RowVersion = X'0102030405060708' WHERE Id = {0}", cuota1.Id);
        _cotizaciones.Publicar(1_600m);
        await CreditosConAjuste(10m).RegistrarPagoCuotaIndividualAsync(Comando(cuota1.Id, 1_600m, "Tarjeta Débito", _cotizaciones.Actual!.Id));   // US$ 1

        var ctx = await new DocumentoContextoBuilder(_ctx).ConstruirPruebaDolaresDeCreditoAsync(v.CreditoId);

        Assert.NotNull(ctx);
        Assert.Equal(true, ctx!.Valores["documento.esPrueba"]);                    // sigue siendo de prueba
        Assert.Equal(4m, ctx.Valores["credito.gastosUsd"]);
        Assert.Equal(true, ctx.Valores["credito.gastosFinanciados"]);
        Assert.Equal(4_000m, ctx.Valores["credito.gastosDeclaradosPesos"]);
        Assert.True((decimal)ctx.Valores["credito.interesUsd"]! > 0m);
        Assert.Equal(10m, ctx.Valores["credito.tasaUsd"]);
        Assert.Contains("Texto PROVISORIO", (string)ctx.Valores["credito.condicionesPago"]!);   // etapa 2: C-12 sin resolver
        Assert.Equal(new[] { 2m, 2m }, ctx.Colecciones["cuotasUsd"].Select(c => (decimal)c["gastosUsd"]!));
        Assert.Equal((decimal)ctx.Valores["credito.totalUsd"]! - 1m, ctx.Valores["credito.saldoCuotasUsd"]);   // con interés y gastos, no solo capital
        var cobro = Assert.Single(ctx.Colecciones["cobrosDolares"]);
        Assert.Equal(1_600m, cobro["pesosCobrados"]);
        Assert.Equal(1m, cobro["usdCancelados"]);
        Assert.Equal(1_600m, cobro["cotizacion"]);
        Assert.Equal(160m, cobro["ajusteMedioPago"]);                           // recargo del 10 %, aparte de la deuda
        Assert.Equal(1_760m, cobro["totalCobrado"]);
    }

    [Fact]
    public async Task F47_DocumentoDePrueba_AntesDeConfirmar_InformaLosGastosFinanciadosDelCredito_NoCero()
    {
        // Cierre 4.7 (navegador): sin cuotas generadas todavía, el documento mostraba «US$ 0,00» de gastos financiados.
        await SembrarAsync();
        await CondicionesPlanAsync(2, tasaUsd: 10m, gastos: 4_000m, financiar: true);
        var v = await NuevaVentaAsync();
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares, anticipo: 0m, cuotas: 2));
        _ctx.ChangeTracker.Clear();

        var ctx = await new DocumentoContextoBuilder(_ctx).ConstruirPruebaDolaresDeCreditoAsync(v.CreditoId);

        Assert.Empty(ctx!.Colecciones["cuotasUsd"]);
        Assert.Equal(4m, ctx.Valores["credito.gastosUsd"]);                        // $ 4.000 a 1.000
        Assert.Equal(true, ctx.Valores["credito.gastosFinanciados"]);
    }

    [Fact]
    public async Task F47_ComprobanteInformativo_MuestraLoRegistrado_ConPunitorioAjusteYDiferenciaDeLaParteDeCuota()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        await ConfigurarPunitoriosAsync();
        await VencerCuotaAsync(cuotas[0], 30);
        await Punitorios().AplicarAsync(cuotas[0], new PunitorioAplicarComando { Motivo = "Mora de prueba" });   // US$ 5
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Cuotas SET RowVersion = X'0102030405060708' WHERE Id = {0}", cuotas[0]);
        _cotizaciones.Publicar(1_600m);
        await CreditosConAjuste(-5m).RegistrarPagoCuotaIndividualAsync(Comando(cuotas[0], 16_000m, "Tarjeta Débito", _cotizaciones.Actual!.Id));

        var pago = await UnicoPagoAsync(cuotas[0]);
        var recibo = await _creditos.ObtenerReciboInformativoAsync(pago.Id);

        Assert.NotNull(recibo);
        Assert.Equal(5m, recibo!.UsdAPunitorio);
        Assert.Equal(5m, recibo.UsdACuota);
        Assert.Equal(-800m, recibo.AjusteMedioPago);                             // descuento 5 % sobre $ 16.000
        Assert.Equal(15_200m, recibo.TotalCobrado);
        Assert.Equal(5_000m, recibo.PesosAlOrigen);                              // solo la parte de cuota, a 1.000
        Assert.Equal(3_000m, recibo.DiferenciaRespectoDelOrigen);
    }
}
