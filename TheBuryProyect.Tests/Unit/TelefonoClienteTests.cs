using TheBuryProject.Helpers;
using TheBuryProject.Services.CalidadDatos;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Teléfono del cliente con el área en su propio campo: cómo se muestra, qué separadores se quitan y cuándo el área queda
/// pendiente. Nada completa, recorta ni deduce dígitos.
/// </summary>
public class TelefonoClienteTests
{
    [Theory]
    [InlineData("2271", "555123", "2271 555123")]
    [InlineData("000", "555123", "000 555123")]
    [InlineData(" 0221 ", " 1555512345 ", "0221 1555512345")]
    [InlineData(null, "000 555123", "000 555123")]
    [InlineData("", "555123", "555123")]
    [InlineData("2271", null, "")]
    [InlineData(null, null, "")]
    public void Completo_MuestraAreaYNumero_SinInventarNada(string? area, string? numero, string esperado) =>
        Assert.Equal(esperado, TelefonoCliente.Completo(area, numero));

    [Theory]
    [InlineData("555-123", "555123")]
    [InlineData("15 5551 2345", "1555512345")]
    [InlineData("ABC123456", "ABC123456")]
    [InlineData("(011)420.286", "(011)420.286")]
    [InlineData(null, "")]
    public void QuitarSeparadores_SoloQuitaEspaciosYGuiones(string? numero, string esperado) =>
        Assert.Equal(esperado, TelefonoCliente.QuitarSeparadores(numero));

    [Theory]
    [InlineData("11", true)]
    [InlineData("221", true)]
    [InlineData("2271", true)]
    [InlineData("000", true)]
    [InlineData("0221", true)]
    [InlineData("1", false)]
    [InlineData("02226", false)]
    [InlineData("22a", false)]
    [InlineData("", false)]
    public void AreaValida_DeDosACuatroNumeros(string area, bool esperado) =>
        Assert.Equal(esperado, TelefonoCliente.AreaValida(area));

    [Theory]
    [InlineData("555123", true)]
    [InlineData("5551237", true)]
    [InlineData("55512378", true)]
    [InlineData("555123789", true)]
    [InlineData("1555512345", true)]
    [InlineData("555-123", true)]
    [InlineData("12345", false)]
    [InlineData("12345678901", false)]
    [InlineData("ABC123456", false)]
    public void NumeroValido_DeSeisADiezNumeros(string numero, bool esperado) =>
        Assert.Equal(esperado, TelefonoCliente.NumeroValido(numero));

    [Theory]
    [InlineData("000", "555123", true)]
    [InlineData(null, "000 555123", true)]
    [InlineData("2271", "555123", false)]
    [InlineData(null, "555123", false)]
    [InlineData("000", null, false)]
    public void AreaPendiente_El000DelAreaODelFormatoDeAntes(string? area, string? numero, bool esperado) =>
        Assert.Equal(esperado, TelefonoCliente.AreaPendiente(area, numero));

    [Theory]
    [InlineData("CLI-TEL-AREA-PROVISIONAL", "CodigoArea", "En el teléfono principal.")]
    [InlineData("CLI-TEL-AREA-PROVISIONAL", "Telefono", "En el teléfono principal.")]
    [InlineData("CLI-TEL-LONGITUD", "TelefonoAlternativo", "En el teléfono alternativo.")]
    [InlineData("CLI-TEL-AREA-FALTANTE", "CodigoAreaAlternativo", "En el teléfono alternativo.")]
    [InlineData("PRV-TEL-INVALIDO", "Telefono", null)]
    [InlineData("CLI-EMAIL-INVALIDO", "Email", null)]
    public void Donde_DiceCualDeLosDosTelefonos_SoloEnLasReglasDeTelefonoDelCliente(string regla, string campo, string? esperado) =>
        Assert.Equal(esperado, TelefonoCliente.Donde(regla, campo));

    [Fact]
    public void LaVistaPreviaDeUnaPlanilla_DistingueLaMismaReglaEnLosDosTelefonos()
    {
        var principal = CatalogoReglasCalidad.Clave("CLI-TEL-AREA-PROVISIONAL", "CodigoArea");
        var alternativo = CatalogoReglasCalidad.Clave("CLI-TEL-AREA-PROVISIONAL", "CodigoAreaAlternativo");
        Assert.NotEqual(principal, alternativo);
        Assert.EndsWith("En el teléfono principal.", CatalogoReglasCalidad.Describir(principal));
        Assert.EndsWith("En el teléfono alternativo.", CatalogoReglasCalidad.Describir(alternativo));

        // Las demás reglas siguen con el código solo, como las vistas previas guardadas de antes.
        Assert.Equal("CLI-EMAIL-INVALIDO", CatalogoReglasCalidad.Clave("CLI-EMAIL-INVALIDO", "Email"));
        var descripcion = CatalogoReglasCalidad.Buscar("CLI-TEL-AREA-PROVISIONAL")!.Descripcion;
        Assert.Equal(descripcion, CatalogoReglasCalidad.Describir("CLI-TEL-AREA-PROVISIONAL"));
        Assert.Equal("CODIGO-QUE-NO-EXISTE", CatalogoReglasCalidad.Describir("CODIGO-QUE-NO-EXISTE"));
    }
}
