using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Etapa 2 de dolarización (decisión 4 del propietario, pagos mixtos; reemplaza a D49-04 «el anticipo es en pesos o en billetes»): el anticipo de
/// una venta pactada en dólares puede pagarse con una parte en pesos MÁS dólares billete. Cada parte se convierte una vez a la cotización del pacto,
/// la caja en pesos recibe el anticipo completo y el cambio convierte solo los billetes; lo que ya existía (pesos solos, billetes solos) no cambia.
/// </summary>
public sealed partial class OtorgamientoDolaresTests
{
    [Theory]
    [InlineData(ModalidadCredito.Dolares)]
    [InlineData(ModalidadCredito.PesosFijos)]
    public async Task Mixto_PesosYBilletes_CadaParteSeConvierteUnaVez_YLaCajaRecibeAmbas(ModalidadCredito modalidad)
    {
        var v = await NuevaVentaPactadaAsync();
        await _creditos.ConfigurarCreditoAsync(ComandoPacto(v, modalidad, anticipoPesos: 500m, billete: 1.25m, mixto: true));

        var credito = await CreditoAsync(v.CreditoId);
        var equivalente = decimal.Round(1.25m * v.Q, 2, MidpointRounding.AwayFromZero);
        var anticipoUsd = PactoVentaUsd.TotalUsd(500m, v.Q) + 1.25m;
        Assert.Equal(EstadoCredito.Configurado, credito.Estado);
        Assert.Equal(v.Total - 500m - equivalente, credito.MontoAprobado);
        Assert.Equal((anticipoUsd, 1.25m), (credito.AnticipoPactoUsd!.Value, credito.AnticipoBilletePactoUsd!.Value));
        if (modalidad == ModalidadCredito.Dolares)
            Assert.Equal(v.TotalUsd - anticipoUsd, credito.MontoFinanciadoUsd);
        else
            Assert.Null(credito.MontoFinanciadoUsd);

        Assert.True(await VentasPacto().ConfirmarVentaCreditoAsync(v.VentaId));

        _ctx.ChangeTracker.Clear();
        var anticipo = await _ctx.MovimientosCaja.AsNoTracking().SingleAsync(m => m.Concepto == ConceptoMovimientoCaja.AnticipoCredito);
        var cambio = await _ctx.MovimientosCaja.AsNoTracking().SingleAsync(m => m.Concepto == ConceptoMovimientoCaja.CambioMoneda);
        var dolares = await _ctx.MovimientosCajaDolares.AsNoTracking().SingleAsync();
        // La caja en pesos asienta el anticipo completo y el cambio convierte solo los billetes: en pesos quedan los $ 500 entregados.
        Assert.Equal((TipoMovimientoCaja.Ingreso, 500m + equivalente), (anticipo.Tipo, anticipo.Monto));
        Assert.Equal((TipoMovimientoCaja.Egreso, equivalente), (cambio.Tipo, cambio.Monto));
        Assert.Equal((ConceptoMovimientoCaja.AnticipoCredito, 1.25m, (decimal?)v.Q, (int?)v.VentaId),
            (dolares.Concepto, dolares.MontoUsd, dolares.TipoCambio, dolares.VentaId));
        Assert.Equal(cambio.Id, dolares.MovimientoCajaPesosId);
        Assert.Equal(EstadoCredito.Generado, (await CreditoAsync(v.CreditoId)).Estado);
    }

    [Theory]
    [InlineData(1_234.57, 333.33, 0.37)]
    [InlineData(1_000.5, 10.01, 1.01)]
    [InlineData(987.65, 0.01, 2.5)]
    public async Task Mixto_Redondeo_CadaMonedaCierraPorSuLado(double cotizacion, double pesos, double billete)
    {
        _cotizaciones.Publicar((decimal)cotizacion);
        var v = await NuevaVentaPactadaAsync(cantidad: 7);
        var (p, b) = ((decimal)pesos, (decimal)billete);
        if (PactoVentaUsd.TotalUsd(p, v.Q) < 0.01m)
        {
            // Una parte en pesos que no llega a US$ 0,01 no distingue el mixto de un anticipo solo en billetes: se pide elegir ese.
            var ex = await Assert.ThrowsAnyAsync<InvalidOperationException>(
                () => _creditos.ConfigurarCreditoAsync(ComandoPacto(v, ModalidadCredito.Dolares, anticipoPesos: p, billete: b, cuotas: 5, mixto: true)));
            Assert.Contains("dólares billete", ex.Message);
            return;
        }
        await _creditos.ConfigurarCreditoAsync(ComandoPacto(v, ModalidadCredito.Dolares, anticipoPesos: p, billete: b, cuotas: 5, mixto: true));

        var credito = await CreditoAsync(v.CreditoId);
        var equivalente = decimal.Round(b * v.Q, 2, MidpointRounding.AwayFromZero);
        Assert.Equal(v.Total, p + equivalente + credito.MontoAprobado);
        Assert.Equal(v.TotalUsd, credito.AnticipoPactoUsd + credito.MontoFinanciadoUsd);
        Assert.Equal(PactoVentaUsd.TotalUsd(p, v.Q) + b, credito.AnticipoPactoUsd);

        Assert.True(await VentasPacto().ConfirmarVentaCreditoAsync(v.VentaId));
        credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(credito.MontoFinanciadoUsd, credito.Cuotas.Sum(c => c.MontoCapitalUsd));
    }

    [Theory]
    [InlineData(0, 1.25)]       // mixto sin parte en pesos
    [InlineData(500, null)]     // mixto sin billetes
    public async Task Mixto_Incompleto_SeRechaza_SinConfigurar(double pesos, double? billete)
    {
        var v = await NuevaVentaPactadaAsync();

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => _creditos.ConfigurarCreditoAsync(
            ComandoPacto(v, ModalidadCredito.Dolares, anticipoPesos: (decimal)pesos, billete: (decimal?)billete, mixto: true)));

        Assert.NotEqual(EstadoCredito.Configurado, (await CreditoAsync(v.CreditoId)).Estado);
        Assert.Equal(0, await MovimientosCajaAsync());
    }

    [Fact]
    public async Task Mixto_QueCubreTodoElPactado_SeRechaza_SinConfigurar()
    {
        var v = await NuevaVentaPactadaAsync();
        var pesos = v.Total - decimal.Round(1.25m * v.Q, 2, MidpointRounding.AwayFromZero);

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => _creditos.ConfigurarCreditoAsync(
            ComandoPacto(v, ModalidadCredito.Dolares, anticipoPesos: pesos, billete: 1.25m, mixto: true)));

        var credito = await CreditoAsync(v.CreditoId);
        Assert.NotEqual(EstadoCredito.Configurado, credito.Estado);
        Assert.Null(credito.AnticipoPactoUsd);
    }

    [Fact]
    public async Task Mixto_SiFallaLaRecepcionDeLosBilletes_NoQuedaNada_NiLaParteEnPesos()
    {
        var v = await NuevaVentaPactadaAsync();
        await _creditos.ConfigurarCreditoAsync(ComandoPacto(v, ModalidadCredito.Dolares, anticipoPesos: 500m, billete: 1m, mixto: true));
        var ventas = VentasPacto();
        _compuertaCaja.Abierta = false;

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => ventas.ConfirmarVentaCreditoAsync(v.VentaId));

        Assert.Equal(EstadoCredito.Configurado, (await CreditoAsync(v.CreditoId)).Estado);
        Assert.NotEqual(EstadoVenta.Confirmada, (await VentaAsync(v.VentaId)).Estado);
        Assert.Equal(0, await MovimientosCajaAsync());
    }

    // ---- Cálculo puro: el mixto suma las dos partes; sin «mixto» los billetes mandan como siempre; la reconstrucción no relaja lo existente. ----

    [Theory]
    [InlineData("1000", "500", "1.25", "1750", "1.75")]
    [InlineData("1234.57", "333.33", "0.37", "790.12", "0.64")]
    [InlineData("1000.5", "10.01", "1.01", "1020.52", "1.02")]
    public void CalcularAnticipo_Mixto_SumaLasDosPartes(string q, string pesos, string billete, string totalPesos, string totalUsd)
    {
        var a = PactoVentaUsd.CalcularAnticipo(decimal.Parse(pesos, Inv), decimal.Parse(billete, Inv), decimal.Parse(q, Inv), mixto: true);

        Assert.Equal((decimal.Parse(totalPesos, Inv), decimal.Parse(totalUsd, Inv), (decimal?)decimal.Parse(billete, Inv)), (a.Pesos, a.Usd, a.Billete));
        // Lo persistido (pesos totales, billetes, US$) vuelve a dar el mismo anticipo.
        Assert.Equal(a, PactoVentaUsd.ReconstruirAnticipo(a.Pesos, a.Billete, a.Usd, decimal.Parse(q, Inv)));
    }

    [Fact]
    public void CalcularAnticipo_SinMixto_ConBilletes_IgnoraLosPesos_ComoSiempre()
    {
        Assert.Equal(new PactoVentaUsd.AnticipoPacto(1_250m, 1.25m, 1.25m), PactoVentaUsd.CalcularAnticipo(999_999m, 1.25m, 1_000m));
    }

    [Fact]
    public void ReconstruirAnticipo_SoloBilletes_PesosDeMas_NoCoincide()
    {
        // Un anticipo guardado solo en billetes (US$ = billetes) no se reinterpreta como mixto: unos pesos de más no pasan la comprobación.
        var a = PactoVentaUsd.ReconstruirAnticipo(1_254m, 1.25m, 1.25m, 1_000m);
        Assert.NotEqual(1_254m, a.Pesos);
    }

    [Fact]
    public void ReconstruirAnticipo_MixtoSinParteEnPesos_Lanza()
    {
        Assert.ThrowsAny<InvalidOperationException>(() => PactoVentaUsd.ReconstruirAnticipo(1_250m, 1.25m, 1.75m, 1_000m));
    }

    private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
}
