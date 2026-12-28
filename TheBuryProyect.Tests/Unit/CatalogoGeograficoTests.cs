using TheBuryProject.Helpers;
using TheBuryProject.Services.Geografia;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Unit;

/// <summary>Q-44: comparación de nombres, búsqueda mientras se escribe y ubicación de lo ya guardado en la lista oficial.</summary>
public class CatalogoGeograficoTests
{
    private static readonly CatalogoGeografico Catalogo = CatalogoGeograficoPrueba.Catalogo();

    [Theory]
    [InlineData("  Gral.  San   Martín ", "GENERAL SAN MARTIN")]
    [InlineData("Villa San Martín (Est. Loreto)", "VILLA SAN MARTIN EST LORETO")]
    [InlineData("1° de Mayo", "1 DE MAYO")]
    [InlineData("CAÑUELAS", "CANUELAS")]
    [InlineData("Cnel. Suárez", "CORONEL SUAREZ")]
    [InlineData("Sta. Rosa", "SANTA ROSA")]
    [InlineData(null, "")]
    [InlineData("  ", "")]
    public void Comparable_IgnoraTildesMayusculasSignosYAbreviaturas(string? texto, string esperado) =>
        Assert.Equal(esperado, NombresGeograficos.Comparable(texto));

    [Fact]
    public void Buscar_PrimeroLasQueEmpiezanIgual()
    {
        var nombres = Catalogo.Buscar("lan", null, 10).Select(s => s.Nombre).ToArray();

        Assert.Equal(["Lanús Este", "Lanús Oeste"], nombres);
    }

    [Fact]
    public void Buscar_NombreRepetido_DevuelveUnoPorPartido()
    {
        var gerli = Catalogo.Buscar("gerli", "Buenos Aires", 10);

        Assert.Equal(2, gerli.Count);
        Assert.All(gerli, s => Assert.Equal("Buenos Aires", s.Provincia));
        Assert.Equal(["Avellaneda", "Lanús"], gerli.Select(s => s.Departamento).Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void Buscar_ConProvincia_FiltraYSiNoHayNada_BuscaEnTodoElPais()
    {
        Assert.Equal(["General Belgrano"], Catalogo.Buscar("belgrano", "Buenos Aires", 10).Select(s => s.Nombre).ToArray());
        Assert.Equal(["Villa General Belgrano"], Catalogo.Buscar("belgrano", "Córdoba", 10).Select(s => s.Nombre).ToArray());

        var palermo = Assert.Single(Catalogo.Buscar("palermo", "Buenos Aires", 10));
        Assert.Equal("Ciudad Autónoma de Buenos Aires", palermo.Provincia);
    }

    [Theory]
    [InlineData("CABA")]
    [InlineData("Capital Federal")]
    [InlineData("02")]
    [InlineData("ciudad autonoma de buenos aires")]
    public void Buscar_AceptaLaProvinciaPorCodigoNombreOEquivalencia(string provincia) =>
        Assert.Equal("Palermo", Assert.Single(Catalogo.Buscar("pal", provincia, 10)).Nombre);

    [Fact]
    public void Buscar_TodasLasPalabrasEmpiezanAlgunaDelNombre()
    {
        Assert.Equal("San Miguel del Monte", Assert.Single(Catalogo.Buscar("san monte", null, 10)).Nombre);
        Assert.Equal("Villa San Martín (Est. Loreto)", Assert.Single(Catalogo.Buscar("loreto", null, 10)).Nombre);
    }

    [Theory]
    [InlineData("l")]
    [InlineData(" ")]
    [InlineData("..")]
    [InlineData(null)]
    public void Buscar_MenosDeDosLetras_NoSugiere(string? texto) => Assert.Empty(Catalogo.Buscar(texto, null, 10));

    [Fact]
    public void Buscar_RespetaLaCantidad_YNoPasaDelMaximo()
    {
        Assert.Single(Catalogo.Buscar("an", null, 1));
        Assert.True(Catalogo.Buscar("an", null, 500).Count <= CatalogoGeografico.MaximoResultados);
        Assert.Empty(CatalogoGeografico.Inicial.Buscar("lanus", null, 10));
    }

    [Theory]
    [InlineData("San Miguel del Monte", "Buenos Aires", ClasificacionLocalidad.Oficial, "San Miguel del Monte", "Buenos Aires")]
    [InlineData("SAN MIGUEL DEL MONTE", "Buenos Aires", ClasificacionLocalidad.Escritura, "San Miguel del Monte", "Buenos Aires")]
    [InlineData("GRAL BELGRANO", "Bs. As.", ClasificacionLocalidad.Escritura, "General Belgrano", "Buenos Aires")]
    [InlineData("MONTE", "Buenos Aires", ClasificacionLocalidad.Partido, null, "Buenos Aires")]
    [InlineData("Palermo", "Buenos Aires", ClasificacionLocalidad.OtraProvincia, null, "Buenos Aires")]
    [InlineData("Udaondo", "Buenos Aires", ClasificacionLocalidad.SinCoincidencia, null, "Buenos Aires")]
    [InlineData("LOBOS", null, ClasificacionLocalidad.CompletarProvincia, "Lobos", "Buenos Aires")]
    [InlineData("Concepción", null, ClasificacionLocalidad.Ambigua, null, null)]
    [InlineData("Palermo", "CABA", ClasificacionLocalidad.Oficial, "Palermo", "Ciudad Autónoma de Buenos Aires")]
    [InlineData("Godoy Cruz", "Mendoza", ClasificacionLocalidad.SinLista, null, "Mendoza")]
    [InlineData("Lobos", "Provincia inventada", ClasificacionLocalidad.SinDato, null, null)]
    [InlineData("  ", "Buenos Aires", ClasificacionLocalidad.SinDato, null, "Buenos Aires")]
    public void Identificar_UbicaLoGuardado(
        string? localidad, string? provincia, ClasificacionLocalidad clase, string? oficial, string? provinciaOficial)
    {
        var resultado = Catalogo.Identificar(localidad, provincia);

        Assert.Equal(clase, resultado.Clasificacion);
        Assert.Equal(oficial, resultado.Localidad);
        Assert.Equal(provinciaOficial, resultado.Provincia);
    }

    [Fact]
    public void Identificar_OtraProvincia_DiceDondeFigura()
    {
        Assert.Equal("Ciudad Autónoma de Buenos Aires", Catalogo.Identificar("Palermo", "Buenos Aires").Detalle);
        Assert.Equal("Corrientes, Tucumán", Catalogo.Identificar("Concepción", null).Detalle);
    }

    [Fact]
    public void SinLocalidadesDescargadas_NoOpina_YLasProvinciasSiguenResolviendose()
    {
        var inicial = CatalogoGeografico.Inicial;

        Assert.False(inicial.TieneLocalidades);
        Assert.Equal(ClasificacionLocalidad.SinLista, inicial.Identificar("SAN MIGUEL DEL MONTE", "Buenos Aires").Clasificacion);
        Assert.Equal(ClasificacionLocalidad.SinLista, inicial.Identificar("Lobos", null).Clasificacion);
        Assert.Equal(24, inicial.Provincias.Count);
        Assert.Equal(ProvinciasArgentinas.CodigoTierraDelFuego, inicial.ResolverProvincia("Tierra del Fuego")?.Codigo);
        Assert.Equal(ProvinciasArgentinas.CodigoCaba, inicial.ResolverProvincia("C.A.B.A.")?.Codigo);
        Assert.Equal("Entre Ríos", inicial.ResolverProvincia("ENTRE RIOS")?.Nombre);
        Assert.Null(inicial.ResolverProvincia("Narnia"));
    }
}
