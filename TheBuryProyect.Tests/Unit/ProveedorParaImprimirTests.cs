using TheBuryProject.Helpers;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// El CUIT y la dirección del proveedor en lo que se imprime (la orden de compra, el estado de cuenta y la orden de pago): un solo
/// formato, el de la ficha del proveedor.
/// </summary>
public class ProveedorParaImprimirTests
{
    [Theory]
    [InlineData("20123456786", "20-12345678-6")]
    [InlineData("00000000000", "pendiente")]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void Cuit(string? cuit, string? esperado) => Assert.Equal(esperado, ProveedorParaImprimir.Cuit(cuit));

    [Fact]
    public void Direccion_EnUnRenglon_SinLasPartesQueFaltan()
    {
        Assert.Equal("Av. Siempre Viva 742, Rosario, Santa Fe, 2000", ProveedorParaImprimir.Direccion(" Av. Siempre Viva 742 ", "Rosario", "Santa Fe", "2000"));
        Assert.Equal("Rosario, 2000", ProveedorParaImprimir.Direccion(null, "Rosario", " ", "2000"));
        Assert.Null(ProveedorParaImprimir.Direccion(null, "", "  ", null));
    }
}
