using System.Text;
using TheBuryProject.Helpers;
using TheBuryProject.Services.Planillas;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// PLA-005: <c>docs/planillas/diccionario-columnas.md</c> es el que genera <see cref="DiccionarioPlanillas"/> desde las definiciones
/// de columnas de cada planilla. Cambiar una columna sin regenerarlo hace fallar esta prueba. Para regenerarlo:
/// <c>BURY_DICCIONARIO_OUT=&lt;raíz del repo&gt;/docs/planillas/diccionario-columnas.md dotnet test --filter DiccionarioPlanillasTests</c>.
/// </summary>
public class DiccionarioPlanillasTests
{
    private static readonly string Raiz = BuscarRaiz();

    private static string Normalizar(string texto) => texto.Replace("\r\n", "\n").TrimEnd('\n');

    [Fact]
    public void ElDiccionarioVersionado_EsElQueGeneraElCodigo()
    {
        var actual = DiccionarioPlanillas.Generar();
        var salida = Environment.GetEnvironmentVariable(DiccionarioPlanillas.VariableRegenerar);
        if (!string.IsNullOrWhiteSpace(salida))
            File.WriteAllText(salida, actual, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        var ruta = Path.Combine(Raiz, DiccionarioPlanillas.Ruta.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(ruta), $"Falta {DiccionarioPlanillas.Ruta}: generarlo con {DiccionarioPlanillas.VariableRegenerar}.");
        Assert.True(Normalizar(File.ReadAllText(ruta)) == Normalizar(actual),
            $"{DiccionarioPlanillas.Ruta} está desactualizado respecto de las columnas de las planillas: regenerarlo con {DiccionarioPlanillas.VariableRegenerar}.");
    }

    [Fact]
    public void ElDiccionario_TraeCadaColumnaDeCadaPlanilla()
    {
        var diccionario = DiccionarioPlanillas.Generar();
        // «Subir planilla» (Q-43) reemplaza a «Cambiar datos» y «Dar de alta», que ya no se suben.
        var encabezados = PlanillaUnica.Entidades.SelectMany(PlanillaUnica.Encabezados)
            .Concat(PlanillaService.EncabezadosPrecios)
            .Concat(PlanillaService.EncabezadosLista)
            .Concat(PlanillaService.ColumnasStock.Select(c => c.Encabezado))
            .Distinct();
        foreach (var encabezado in encabezados)
            Assert.Contains($"| {encabezado} |", diccionario);

        // Las columnas de cada planilla son las que se leen al subirla.
        Assert.Equal(PlanillaService.EncabezadosPrecios, PlanillaService.ColumnasPrecios.Select(c => c.Encabezado));
        Assert.Equal(PlanillaService.EncabezadosLista, PlanillaService.ColumnasLista.Select(c => c.Encabezado));
        foreach (var entidad in PlanillaUnica.Entidades)
        {
            Assert.Equal(PlanillaUnica.Encabezados(entidad), PlanillaUnica.ColumnasPlanilla(entidad).Select(c => c.Encabezado));
            Assert.Contains($"\n### {CalidadDatosUi.Plural(entidad)}\n", diccionario);
        }
        Assert.DoesNotContain("Cambiar datos con una planilla", diccionario);
        Assert.DoesNotContain("Dar de alta con una planilla", diccionario);
    }

    private static string BuscarRaiz()
    {
        var actual = new DirectoryInfo(AppContext.BaseDirectory);
        while (actual != null && !File.Exists(Path.Combine(actual.FullName, "TheBuryProyect.csproj")))
            actual = actual.Parent;
        return actual?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }
}
