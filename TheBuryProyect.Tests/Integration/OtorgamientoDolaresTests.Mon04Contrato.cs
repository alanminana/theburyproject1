using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// MON-04: el contrato y el pagaré de un crédito en dólares imprimen los mismos importes que el plan guardado y la equivalencia en pesos correcta.
/// La prueba de la etapa 2 usa la cotización redonda 1.000; esta usa 1.437,25, donde convertir el capital a dólares redondea al centavo y la
/// equivalencia en pesos ya no coincide con lo financiado: el documento tiene que decir la verdadera y aclarar que es informativa.
/// </summary>
public sealed partial class OtorgamientoDolaresTests
{
    private static readonly CultureInfo EsAr = CultureInfo.GetCultureInfo("es-AR");

    [Fact]
    public async Task Mon04_ContratoYPagareEnDolares_ImprimenElPlanGuardado_YLaEquivalenciaEnPesosALaCotizacionDeOrigen()
    {
        await SembrarAsync();
        _cotizaciones.Publicar(1_437.25m);
        var v = await NuevaVentaAsync();
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares, anticipo: 500m, cuotas: 3));
        _ctx.ChangeTracker.Clear();
        await SembrarDocumentosAsync();

        await ServicioContratos(new InstalacionDolaresDePrueba(laboratorio: true)).GenerarAsync(v.VentaId, "lab");

        _ctx.ChangeTracker.Clear();
        var docs = await _ctx.DocumentosGenerados.AsNoTracking().Include(d => d.TipoDocumento).Where(d => d.VentaId == v.VentaId).ToListAsync();
        var contrato = docs.Single(d => d.TipoDocumento.Codigo == "CONTRATO").ContenidoRenderizado;
        var pagare = docs.Single(d => d.TipoDocumento.Codigo == "PAGARE").ContenidoRenderizado;

        // Capital: (3.000 − 500) / 1.437,25 = 1,7394… → US$ 1,74. Equivalencia informativa: 1,74 × 1.437,25 = 2.500,815 → $ 2.500,82 (no $ 2.500).
        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(2_500m, v.Total - 500m);
        Assert.Equal(1.74m, credito.MontoFinanciadoUsd);
        Assert.Equal(1_437.25m, credito.TipoCambioOrigen);
        Assert.Equal(2_500.82m, CreditoDolaresCalculador.ImporteEnPesos(credito.MontoFinanciadoUsd!.Value, credito.TipoCambioOrigen!.Value));
        Assert.Contains("Cotización de origen: $ 1.437,2500 del ", contrato);
        Assert.Contains("Equivalente informativo del capital financiado: $ 2500,82; no es una deuda en pesos.", contrato);
        // La diferencia con lo financiado en pesos es solo el redondeo del capital al centavo de dólar: menos de medio centavo por la cotización.
        Assert.True(Math.Abs(2_500.82m - (v.Total - 500m)) <= 0.005m * 1_437.25m);

        // Condiciones: cantidad de cuotas, moneda, cotización de cada pago e imputación, en el contrato; y la misma promesa en el pagaré.
        Assert.Contains("3 cuotas mensuales en dólares estadounidenses, pagaderas en pesos al dólar oficial comprador vigente el día de cada pago; " +
                        "cada pago cancela primero los punitorios aplicados y después la cuota.", contrato);
        Assert.Contains("en pesos al dólar oficial comprador vigente el día de cada pago", pagare);

        // El plan que se imprimió es el que la confirmación persiste, centavo por centavo.
        Assert.True(await _ventas.ConfirmarVentaCreditoAsync(v.VentaId));
        _ctx.ChangeTracker.Clear();
        var cuotas = await _ctx.Cuotas.ConCreditosEnDolares().AsNoTracking().Where(c => c.CreditoId == v.CreditoId).OrderBy(c => c.NumeroCuota).ToListAsync();
        Assert.Equal(3, cuotas.Count);
        Assert.All(cuotas, c => Assert.Equal(c.MontoTotalUsd, c.MontoCapitalUsd + c.MontoInteresUsd + (c.MontoGastosUsd ?? 0m)));
        Assert.Equal(credito.MontoFinanciadoUsd, cuotas.Sum(c => c.MontoCapitalUsd));
        var totalUsd = cuotas.Sum(c => c.MontoTotalUsd!.Value);

        var impresas = Regex.Matches(contrato, @"^Cuota (\d+): vence (\d{2}/\d{2}/\d{4}) — US\$ ([\d.,]+)\r?$", RegexOptions.Multiline)
            .Select(m => (Numero: int.Parse(m.Groups[1].Value), Vence: m.Groups[2].Value, Usd: decimal.Parse(m.Groups[3].Value, NumberStyles.Number, EsAr)))
            .ToList();
        Assert.Equal(cuotas.Select(c => (c.NumeroCuota, c.FechaVencimiento.ToString("dd/MM/yyyy"), c.MontoTotalUsd!.Value)), impresas);
        Assert.Equal(totalUsd, impresas.Sum(c => c.Usd));

        // El total en dólares, en números y en letras, es el mismo en el contrato, en el pagaré y en el plan.
        var total = $"{FormatoUsd.Texto(totalUsd)} ({NumeroALetras.ImporteDolares(totalUsd)})";
        Assert.Contains($"SALDO FINANCIADO EN DÓLARES ESTADOUNIDENSES: {total}, en 3 cuotas.", contrato);
        Assert.Contains($"la suma de {total} en 3 cuotas", pagare);
        // Ningún importe en pesos se ofrece como deuda: ni el financiado ni la cuota en pesos.
        Assert.DoesNotContain("financiado en 3 cuotas de", contrato);
        Assert.DoesNotContain("la suma de $", pagare);
    }
}
