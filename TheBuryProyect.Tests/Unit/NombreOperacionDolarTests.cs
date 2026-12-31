using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Un nombre por operación del dólar (D3 del plan de Configuración): antes cada una tenía tres (el botón, el título de la vista previa
/// y el historial). Ahora el botón que la empieza en Precios en dólares nombra también el título y el botón final de la vista previa,
/// «Qué se hizo» y el detalle. Solo es el texto: el valor guardado sigue siendo el del enum.
/// </summary>
public class NombreOperacionDolarTests
{
    private static readonly string Raiz = BuscarRaiz();

    [Theory]
    [InlineData(TipoConversionMonetaria.Activacion, "Pasar los precios a dólares")]
    [InlineData(TipoConversionMonetaria.Revaluacion, "Actualizar los precios al dólar de hoy")]
    [InlineData(TipoConversionMonetaria.Reversion, "Volver a precios en pesos")]
    public void CadaOperacion_SeLlamaComoElBotonQueLaEmpieza(TipoConversionMonetaria tipo, string boton)
    {
        Assert.Equal(boton, NombreImporte.Operacion(tipo));
        Assert.Contains($"asp-route-tipo=\"@TipoConversionMonetaria.{tipo}\">{boton}</a>", Leer("Views/ConfiguracionMoneda/_DolarPrecios.cshtml"));
    }

    [Fact]
    public void Recuperar_SeLlamaComoSuBoton()
    {
        var nombre = NombreImporte.Operacion(TipoConversionMonetaria.Recuperacion);

        Assert.Equal("Recuperar el estado anterior", nombre);
        Assert.Contains($">{nombre}</button>", Leer("Views/ConversionMoneda/Recuperar_tw.cshtml"));
    }

    [Fact]
    public void LaVistaPrevia_UsaElMismoNombreEnElTituloYEnElBotonFinal()
    {
        var vista = Leer("Views/ConversionMoneda/VistaPrevia_tw.cshtml");

        Assert.Contains("var nombre = NombreImporte.Operacion(vista.Tipo);", vista);
        Assert.Contains("ViewData[\"Seccion\"] = nombre;", vista);
        Assert.Contains(">@nombre</button>", vista);
    }

    private static string Leer(string relativa) => File.ReadAllText(Path.Combine(Raiz, relativa.Replace('/', Path.DirectorySeparatorChar)));

    private static string BuscarRaiz()
    {
        var actual = new DirectoryInfo(AppContext.BaseDirectory);
        while (actual != null && !File.Exists(Path.Combine(actual.FullName, "TheBuryProyect.csproj")))
            actual = actual.Parent;
        return actual?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }
}
