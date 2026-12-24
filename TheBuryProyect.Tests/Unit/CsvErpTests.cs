using TheBuryProject.Helpers;

namespace TheBuryProject.Tests.Unit;

public class CsvErpTests
{
    [Theory]
    [InlineData("=SUMA(A1)", "\"'=SUMA(A1)\"")]
    [InlineData("+54 11", "\"'+54 11\"")]
    [InlineData("@usuario", "\"'@usuario\"")]
    [InlineData("-15.50", "\"-15.50\"")]
    [InlineData("Dice \"hola\"", "\"Dice \"\"hola\"\"\"")]
    [InlineData(null, "\"\"")]
    public void Celda_NeutralizaFormulas_YEscapaComillas(string? valor, string esperado) =>
        Assert.Equal(esperado, CsvErp.Celda(valor));

    [Theory]
    [InlineData("=SUMA(A1)")]
    [InlineData("-texto")]
    [InlineData("'apóstrofo propio")]
    [InlineData("'=ya tenía apóstrofo")]
    [InlineData("normal")]
    public void IdaYVuelta_DevuelveElValorOriginal(string valor)
    {
        var celda = CsvErp.Leer(new StringReader(CsvErp.Celda(valor) + "\r\n")).Single().Single();
        Assert.Equal(valor, CsvErp.QuitarNeutralizacion(celda));
    }

    [Fact]
    public void Leer_RespetaComillasSeparadoresYSaltosDentroDeLaCelda()
    {
        var texto = "a;b;c\r\n\"x;y\";\"linea1\nlinea2\";\"con \"\"comillas\"\"\"\r\n;;\r\nultima;sin;salto";
        var filas = CsvErp.Leer(new StringReader(texto)).ToList();

        Assert.Equal(4, filas.Count);
        Assert.Equal(new[] { "a", "b", "c" }, filas[0]);
        Assert.Equal(new[] { "x;y", "linea1\nlinea2", "con \"comillas\"" }, filas[1]);
        Assert.Equal(new[] { "", "", "" }, filas[2]);
        Assert.Equal(new[] { "ultima", "sin", "salto" }, filas[3]);
    }

    [Fact]
    public void Leer_ComillaSinCerrar_EsUnArchivoMalformado() =>
        Assert.Throws<FormatException>(() => CsvErp.Leer(new StringReader("a;\"b\r\n")).ToList());

    [Fact]
    public void MuchosApostrofos_NoAgotanLaPila_YSeTratanIgual()
    {
        // Revisión: la versión recursiva se caía (StackOverflow, no atrapable) con unos 40.000 apóstrofos.
        var apostrofos = new string('\'', 200_000);
        Assert.Equal(apostrofos + "=1+1", CsvErp.QuitarNeutralizacion("'" + apostrofos + "=1+1"));
        Assert.Equal(apostrofos + "x", CsvErp.QuitarNeutralizacion(apostrofos + "x"));
        Assert.Equal("\"'" + apostrofos + "=A1\"", CsvErp.Celda(apostrofos + "=A1"));
        Assert.Equal("\"" + apostrofos + "\"", CsvErp.Celda(apostrofos));
    }

    [Fact]
    public void ConBom_AnteponeElBomUtf8()
    {
        var bytes = CsvErp.ConBom("ñ");
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF, 0xC3, 0xB1 }, bytes);
    }
}
