using System.Text;
using System.Text.RegularExpressions;

namespace TheBuryProyect.Tests.Architecture;

/// <summary>
/// Guarda de codificación: los fuentes propios deben ser UTF-8 válido, sin carácter de reemplazo
/// (U+FFFD) ni texto doblemente codificado.
/// </summary>
public class CodificacionArchivosTests
{
    private static readonly string[] Carpetas =
    {
        "Areas", "Controllers", "Data", "Exceptions", "Extensions", "Filters", "Helpers", "Hubs",
        "Middleware", "Migrations", "Models", "Security", "Services", "TheBuryProyect.Tests",
        "Validation", "ViewComponents", "ViewModels", "Views", "docs", "e2e", "scripts",
        "wwwroot/css", "wwwroot/js"
    };

    private static readonly HashSet<string> Extensiones = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".cshtml", ".css", ".js", ".json", ".md", ".mjs", ".ps1", ".sh", ".sql", ".ts", ".yml"
    };

    private static readonly string[] Generadas = { "artifacts", "bin", "node_modules", "obj", "TestResults" };

    // "Ã" o "Â" seguidas de un byte de continuación leído como Latin-1, o comillas/guiones leídos como cp1252.
    private static readonly Regex Mojibake = new("[\u00C2\u00C3][\u0080-\u00BF]|\u00E2\u20AC");

    [Fact]
    public void FuentesPropios_SonUtf8_SinCaracteresDanados()
    {
        var raiz = BuscarRaiz();
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        var danados = new List<string>();

        foreach (var archivo in Carpetas.SelectMany(c => Enumerar(Path.Combine(raiz, c))))
        {
            var ruta = Path.GetRelativePath(raiz, archivo);
            string texto;
            try
            {
                texto = utf8.GetString(File.ReadAllBytes(archivo));
            }
            catch (DecoderFallbackException)
            {
                danados.Add($"{ruta}: no es UTF-8 válido");
                continue;
            }

            if (texto.Contains('\uFFFD'))
                danados.Add($"{ruta}: contiene U+FFFD");
            else if (Mojibake.IsMatch(texto))
                danados.Add($"{ruta}: texto doblemente codificado");
        }

        Assert.True(danados.Count == 0, string.Join(Environment.NewLine, danados));
    }

    private static IEnumerable<string> Enumerar(string carpeta)
    {
        if (!Directory.Exists(carpeta))
            return Enumerable.Empty<string>();

        return Directory.EnumerateFiles(carpeta)
            .Where(f => Extensiones.Contains(Path.GetExtension(f)))
            .Concat(Directory.EnumerateDirectories(carpeta)
                .Where(d => !Generadas.Contains(Path.GetFileName(d)))
                .SelectMany(Enumerar));
    }

    private static string BuscarRaiz()
    {
        var actual = new DirectoryInfo(AppContext.BaseDirectory);
        while (actual != null)
        {
            if (File.Exists(Path.Combine(actual.FullName, "TheBuryProyect.csproj")))
                return actual.FullName;
            actual = actual.Parent;
        }

        throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }
}
