using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Tests.Unit;

/// <summary>Presentación de la cotización (H-7 y H-8): textos y anchos; ningún importe se recalcula.</summary>
public class CotizacionPresentacionTests
{
    [Theory]
    [InlineData(CotizacionMedioPagoTipo.TarjetaDebito, "Tarjeta debito", "Tarjeta de débito")]
    [InlineData(CotizacionMedioPagoTipo.TarjetaCredito, "Tarjeta Crédito", "Tarjeta de crédito")]
    [InlineData(CotizacionMedioPagoTipo.CreditoPersonal, "Credito personal", "Crédito personal")]
    [InlineData(CotizacionMedioPagoTipo.MercadoPago, "MercadoPago", "Mercado Pago")]
    [InlineData(CotizacionMedioPagoTipo.Efectivo, "", "Efectivo")]
    [InlineData(CotizacionMedioPagoTipo.TarjetaCredito, "Plan Ahora 12", "Plan Ahora 12")]
    public void Nombre_CorrigeElGenerico_YRespetaElPropio(CotizacionMedioPagoTipo tipo, string guardado, string esperado)
        => Assert.Equal(esperado, CotizacionPagoUi.Nombre(tipo, guardado));

    [Theory]
    [InlineData(12.5, 12.5, 0)] // tarjeta: el mismo ajuste en los dos campos
    [InlineData(0, 10, 10)]     // crédito personal: solo interés
    [InlineData(5, 10, 10)]     // distintos: se muestran los dos
    public void InteresAparte_NoRepiteElRecargo(decimal recargo, decimal interes, decimal esperado)
        => Assert.Equal(esperado, CotizacionPagoUi.InteresAparte(new CotizacionPagoSimuladoResultado { RecargoPorcentaje = recargo, InteresPorcentaje = interes }));

    [Fact]
    public void Pdf_LaColumnaDeImportes_CreceSoloSiHaceFalta()
    {
        // Hasta seis cifras la columna queda como siempre; desde el millón se ensancha con el importe más largo.
        Assert.Equal(70f, CotizacionPdfService.AnchoImporte(70, 12, [999_999.99m]));
        var millon = CotizacionPdfService.AnchoImporte(70, 12, [1m, 1_000_000m]);
        var cienMillones = CotizacionPdfService.AnchoImporte(70, 12, [100_000_000m]);
        Assert.InRange(millon, 75f, 85f);
        Assert.InRange(cienMillones, millon + 1f, 100f);
        Assert.Equal(70f, CotizacionPdfService.AnchoImporte(70, 12, []));
        Assert.InRange(CotizacionPdfService.AnchoImporte(70, 12, [999_999_999_999.99m]), 100f, 109.9f);
        Assert.Equal(110f, CotizacionPdfService.AnchoImporte(70, 12, [9_999_999_999_999_999.99m]));
    }

    [Fact]
    public void Pdf_ElArmadoDeLaLinea_SeDetallaComoEnImprimir()
    {
        Assert.Null(CotizacionPdfService.ArmadoTexto(new CotizacionDetalleResultado()));
        Assert.Equal("Caja cerrada (sin armado)", CotizacionPdfService.ArmadoTexto(new CotizacionDetalleResultado { EntregaCajaCerrada = true }));

        var tipo = TipoServicioVentaExtensions.Todos.First(t => !t.EsEnvio());
        var texto = CotizacionPdfService.ArmadoTexto(new CotizacionDetalleResultado
        {
            TipoArmado = tipo, Cantidad = 2m, ArmadoPrecioUnitario = 15_000m, ArmadoSubtotal = 30_000m
        })!.Replace('\u00a0', ' ');
        Assert.Equal($"{tipo.NombreVisible()}\n2 × $ 15.000,00 = $ 30.000,00", texto);
    }

    [Theory]
    [InlineData(1_000)]
    [InlineData(1_500_000)]
    [InlineData(999_999_999)]
    [InlineData(4_999_999_999_999_999)] // el máximo de la base: antes que no caber, se parte en renglones
    public void Pdf_ConImportesGrandesYArmado_SeGenera(long precio)
    {
        var pdf = new CotizacionPdfService().Generar(CotizacionGrande(precio), incluirDescuentos: true);

        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
        // Para revisar el resultado a la vista: QA_EXPORT_DIR=<carpeta>.
        if (Environment.GetEnvironmentVariable("QA_EXPORT_DIR") is { Length: > 0 } carpeta)
            File.WriteAllBytes(Path.Combine(carpeta, $"cotizacion-{precio}.pdf"), pdf);
    }

    // ── En dólares (a $ 1.000): el total es el pactado y lo que se lee nunca suma otra cosa ───────────────

    [Fact]
    public void EnDolares_EnPesosNoCambiaNada() => Assert.Null(CotizacionImpresaUsd.De(CotizacionGrande(1_000m), incluirDescuentos: true));

    [Fact]
    public void EnDolares_ElDetalleCompleto_SiSumaElTotalPactado()
    {
        var usd = CotizacionImpresaUsd.De(EnDolares(100_000m, descuento: 10_000m, armados: 5_000m, envio: 3_000m, ajuste: -8_000m), incluirDescuentos: true)!;

        Assert.Equal(["Subtotal US$ 100,00", "Descuento total − US$ 10,00", "Armados US$ 5,00", "Envío US$ 3,00", "Descuento por la forma de pago − US$ 8,00"], Renglones(usd));
        Assert.Equal(("US$ 90,00", true, null), (Simple(usd.Total), usd.ConSubtotales, usd.Incluye));
    }

    [Fact]
    public void EnDolares_SinPermisoDeDescuentos_ElSubtotalVaNetoYNoSeNombran()
    {
        var usd = CotizacionImpresaUsd.De(EnDolares(100_000m, descuento: 10_000m, armados: 5_000m), incluirDescuentos: false)!;

        Assert.Equal(["Subtotal US$ 90,00", "Armados US$ 5,00"], Renglones(usd));
        Assert.Equal("US$ 95,00", Simple(usd.Total));
    }

    [Fact]
    public void EnDolares_SiLosCentavosNoCierran_JuntaRenglones_YSiTampoco_QuedaSoloElTotal()
    {
        // 100,00 + 5,004 + 3,004 = 108,008: por separado dan US$ 108,00 y juntos, US$ 108,01.
        var juntos = CotizacionImpresaUsd.De(EnDolares(100_000m, armados: 5_004m, envio: 3_004m), incluirDescuentos: true)!;
        Assert.Equal(["Subtotal US$ 100,00", "Armados y envío US$ 8,01"], Renglones(juntos));
        Assert.Equal(("US$ 108,01", null), (Simple(juntos.Total), juntos.Incluye));

        // 100,004 + 5,004 = 105,008: no hay forma de que dos renglones sumen US$ 105,01.
        var soloTotal = CotizacionImpresaUsd.De(EnDolares(100_004m, armados: 5_004m), incluirDescuentos: true)!;
        Assert.Empty(soloTotal.Conceptos);
        Assert.Equal(("US$ 105,01", "Incluye armados"), (Simple(soloTotal.Total), soloTotal.Incluye));
    }

    [Fact]
    public void EnDolares_SiLosSubtotalesRedondeadosNoSuman_NoSeMuestran()
    {
        // Dos renglones de US$ 10,005: redondeados suman US$ 20,02 y el total es US$ 20,01.
        var usd = CotizacionImpresaUsd.De(EnDolares(20_010m, renglones: 2), incluirDescuentos: true)!;

        Assert.False(usd.ConSubtotales);
        Assert.Equal("US$ 20,01", Simple(usd.Total));
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(new CotizacionPdfService().Generar(EnDolares(20_010m, renglones: 2)), 0, 4));
    }

    [Theory]
    [InlineData(90_000, 3, "US$ 30,00")]
    [InlineData(100_000, 3, "US$ 33,33 aprox.")] // 3 × 33,33 no da US$ 100,00
    public void EnDolares_LaCuotaAvisaCuandoEsAproximada(decimal subtotal, int cuotas, string esperado)
        => Assert.Equal(esperado, Simple(CotizacionImpresaUsd.De(EnDolares(subtotal, cuotas: cuotas), incluirDescuentos: true)!.ValorCuota!));

    private static string Simple(string texto) => texto.Replace('\u00a0', ' ');

    private static string[] Renglones(CotizacionImpresaUsd usd) => usd.Conceptos.Select(c => Simple($"{c.Nombre} {c.Importe}")).ToArray();

    private static CotizacionResultado EnDolares(
        decimal subtotal, decimal descuento = 0m, decimal armados = 0m, decimal envio = 0m, decimal ajuste = 0m, int renglones = 1, int? cuotas = null)
    {
        var totalBase = subtotal - descuento + armados + envio;
        var total = totalBase + ajuste;
        return new CotizacionResultado
        {
            Numero = "COT-USD", Estado = EstadoCotizacion.Emitida, MonedaComercial = CodigoMoneda.USD, CotizacionPactada = 1_000m,
            TotalPactadoUsd = TheBuryProject.Services.Moneda.PactoVentaUsd.TotalUsd(total, 1_000m),
            Subtotal = subtotal, DescuentoTotal = descuento, ImporteArmados = armados, TieneEnvio = envio > 0m, ImporteEnvio = envio, EnvioIncluidoEnTotal = true,
            TotalBase = totalBase, TotalSeleccionado = total, TotalACobrar = total,
            CantidadCuotasSeleccionada = cuotas, ValorCuotaSeleccionada = cuotas is { } n ? decimal.Round(total / n, 2) : null,
            Detalles = Enumerable.Range(0, renglones).Select(_ => new CotizacionDetalleResultado
            {
                NombreProductoSnapshot = "Producto", CodigoProductoSnapshot = "P", Cantidad = 1m, PrecioUnitarioSnapshot = subtotal / renglones,
                Subtotal = (subtotal - descuento) / renglones
            }).ToArray()
        };
    }

    private static CotizacionResultado CotizacionGrande(decimal precio) => new()
    {
        Numero = "COT-QA-0002", Fecha = new DateTime(2026, 12, 14), Estado = EstadoCotizacion.Emitida, NombreClienteLibre = "Cliente Mostrador",
        MedioPagoSeleccionado = CotizacionMedioPagoTipo.TarjetaDebito, PlanSeleccionado = "Visa · 1 pago",
        Subtotal = precio * 2 + 500m, DescuentoTotal = 0m, ImporteArmados = 30_000m, EnvioIncluidoEnTotal = true,
        TotalBase = precio * 2 + 30_500m, TotalSeleccionado = precio * 2 + 30_500m, TotalACobrar = precio * 2 + 30_500m,
        Detalles =
        [
            new CotizacionDetalleResultado
            {
                CodigoProductoSnapshot = "PLC-0001", NombreProductoSnapshot = "Placard seis puertas con espejo", Cantidad = 2m, PrecioUnitarioSnapshot = precio,
                DescuentoPorcentajeSnapshot = 0m, Subtotal = precio * 2, TipoArmado = TipoServicioVentaExtensions.Todos.First(t => !t.EsEnvio()),
                ArmadoPrecioUnitario = 15_000m, ArmadoSubtotal = 30_000m
            },
            new CotizacionDetalleResultado { CodigoProductoSnapshot = "B-1", NombreProductoSnapshot = "Percha", Cantidad = 1m, PrecioUnitarioSnapshot = 500m, DescuentoImporteSnapshot = precio, Subtotal = 500m, EntregaCajaCerrada = true }
        ],
        OpcionesPago =
        [
            new CotizacionPagoSimuladoResultado
            {
                MedioPago = CotizacionMedioPagoTipo.TarjetaDebito, NombreMedioPago = "Tarjeta debito", Plan = "Visa · 1 pago", RecargoPorcentaje = 12.5m,
                InteresPorcentaje = 12.5m, Total = precio * 2 + 30_500m, Seleccionado = true
            }
        ]
    };
}
