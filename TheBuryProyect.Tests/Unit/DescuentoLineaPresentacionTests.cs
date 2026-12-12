using System.Globalization;
using TheBuryProject.Helpers;

namespace TheBuryProject.Tests.Unit;

/// <summary>DEF-24: <c>VentaDetalle.Descuento</c> es un porcentaje (o un importe en filas legacy), nunca se imprime crudo.</summary>
public class DescuentoLineaPresentacionTests
{
    [Fact]
    public void Porcentual_InformaPorcentajeEImporteRealmenteDescontado()
    {
        var r = DescuentoLineaPresentacion.Resolver(699_999.99m, 2, 5m, 1_329_999.98m)!.Value;

        Assert.Equal(5m, r.Porcentaje);
        Assert.Equal(70_000.00m, r.Importe);
    }

    [Fact]
    public void Texto_MuestraPorcentajeEImporteEnPesos()
    {
        var anterior = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-AR");
        try
        {
            var texto = DescuentoLineaPresentacion.Resolver(699_999.99m, 2, 5m, 1_329_999.98m).ToString()!;

            Assert.StartsWith("5 % (-", texto);
            Assert.Contains("70.000,00", texto);
        }
        finally
        {
            CultureInfo.CurrentCulture = anterior;
        }
    }

    [Fact]
    public void LegacyImporteFijo_SoloImporte()
    {
        var r = DescuentoLineaPresentacion.Resolver(1_000m, 2, 50m, 1_950m)!.Value;

        Assert.Null(r.Porcentaje);
        Assert.Equal(50m, r.Importe);
    }

    [Fact]
    public void Ambiguo_PorcentajeEImporteCoinciden_SoloImporte()
    {
        var r = DescuentoLineaPresentacion.Resolver(100m, 1, 10m, 90m)!.Value;

        Assert.Null(r.Porcentaje);
        Assert.Equal(10m, r.Importe);
    }

    [Theory]
    [InlineData(0, 2000)]      // sin descuento
    [InlineData(10, 2000)]     // Subtotal no refleja ningún descuento: no se inventa un importe
    [InlineData(10, 2100)]
    public void SinImporteDeterminable_NoMuestraNada(decimal descuento, decimal subtotal)
    {
        Assert.Null(DescuentoLineaPresentacion.Resolver(1_000m, 2, descuento, subtotal));
    }
}
