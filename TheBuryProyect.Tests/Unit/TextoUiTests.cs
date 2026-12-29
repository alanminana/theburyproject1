using TheBuryProject.Helpers;

namespace TheBuryProject.Tests.Unit;

public class TextoUiTests
{
    [Theory]
    [InlineData(1, "día", null, "1 día")]
    [InlineData(0, "día", null, "0 días")]
    [InlineData(3, "día", null, "3 días")]
    [InlineData(1, "plan", "planes", "1 plan")]
    [InlineData(2, "plan", "planes", "2 planes")]
    [InlineData(2, "garantía activa", "garantías activas", "2 garantías activas")]
    public void Cantidad_UsaSingularSoloConUno(int cantidad, string singular, string? plural, string esperado)
    {
        Assert.Equal(esperado, TextoUi.Cantidad(cantidad, singular, plural));
    }
}
