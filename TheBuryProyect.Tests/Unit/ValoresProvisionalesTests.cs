using TheBuryProject.Helpers;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Valores provisionales autorizados para la importación de maestros (DEC-07, DEC-10 y DEC-11): se detectan solo por
/// su valor exacto y no se confunden con datos reales.
/// </summary>
public class ValoresProvisionalesTests
{
    [Theory]
    [InlineData("00000000000", true)]
    [InlineData(" 00000000000 ", true)]
    [InlineData("20123456786", false)]
    [InlineData("0000000000", false)]
    [InlineData(null, false)]
    public void EsCuitProvisional(string? cuit, bool esperado) =>
        Assert.Equal(esperado, ValoresProvisionales.EsCuitProvisional(cuit));

    [Theory]
    [InlineData("SIN DOMICILIO", true)]
    [InlineData("sin domicilio ", true)]
    [InlineData("SIN DOMICILIO 123", false)]
    [InlineData("Belgrano 123", false)]
    [InlineData("", false)]
    public void EsDomicilioProvisional(string domicilio, bool esperado) =>
        Assert.Equal(esperado, ValoresProvisionales.EsDomicilioProvisional(domicilio));

    [Theory]
    [InlineData("000 401234", true)]
    [InlineData("(000) 40-1234", true)]
    [InlineData("02271 401234", false)]
    [InlineData("0054 11 4444 5555", false)]
    [InlineData("+54 9 11 4444 5555", false)]
    [InlineData(null, false)]
    public void TieneAreaProvisional(string? telefono, bool esperado) =>
        Assert.Equal(esperado, ValoresProvisionales.TieneAreaProvisional(telefono));

    [Theory]
    [InlineData("000", true)]
    [InlineData(" 000 ", true)]
    [InlineData("0", false)]
    [InlineData("0000", false)]
    [InlineData("0221", false)]
    [InlineData(null, false)]
    public void EsCodigoAreaProvisional(string? area, bool esperado) =>
        Assert.Equal(esperado, ValoresProvisionales.EsCodigoAreaProvisional(area));

    [Theory]
    [InlineData("00000000000", "pendiente")]
    [InlineData("30714421095", "30-71442109-5")]
    [InlineData("123", "123")]
    [InlineData(null, "")]
    public void CuitParaMostrar(string? cuit, string esperado) =>
        Assert.Equal(esperado, ValoresProvisionales.CuitParaMostrar(cuit));
}
