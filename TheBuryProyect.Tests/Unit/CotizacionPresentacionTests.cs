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
