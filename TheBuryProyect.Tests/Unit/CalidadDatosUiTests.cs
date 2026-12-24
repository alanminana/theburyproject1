using TheBuryProject.Helpers;

namespace TheBuryProject.Tests.Unit;

/// <summary>Textos de Calidad de datos dentro de una frase: minúscula inicial, salvo siglas.</summary>
public class CalidadDatosUiTests
{
    [Theory]
    [InlineData("Falta el domicilio.", "falta el domicilio")]
    [InlineData("CUIT provisional 00000000000: no es un CUIT fiscal válido.", "CUIT provisional 00000000000: no es un CUIT fiscal válido")]
    [InlineData("El código de barras no es un EAN/UPC válido.", "el código de barras no es un EAN/UPC válido")]
    [InlineData("", "")]
    public void EnFrase_PasaAMinuscula_SalvoUnaSigla(string texto, string esperado) =>
        Assert.Equal(esperado, CalidadDatosUi.EnFrase(texto));

    [Fact]
    public void ListaEnFrase_EmpiezaConMayuscula_YSeparaConPuntoYComa() =>
        Assert.Equal("CUIT provisional; falta la dirección",
            CalidadDatosUi.ListaEnFrase(["CUIT provisional.", "Falta la dirección."]));
}
