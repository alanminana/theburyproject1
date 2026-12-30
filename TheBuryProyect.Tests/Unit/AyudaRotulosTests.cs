using System.Net;
using System.Text.RegularExpressions;
using TheBuryProject.Helpers.Ayuda;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Las guías quedan viejas cuando una pantalla cambia el nombre de un botón, un campo o una pestaña. Una guía escribe cada nombre de la
/// pantalla así: <c>&lt;strong&gt;«Nombre»&lt;/strong&gt;</c>, y los recorridos de tarea, entre «» en sus textos. Esta prueba exige que cada uno
/// exista tal cual (mayúsculas incluidas) en el código que dibuja las pantallas: vistas fuera de <c>Views/Ayuda</c>, scripts propios y los
/// helpers, modelos y controllers que arman textos. Si falla después de un rediseño, se corrige la guía (<c>/manual-usuario actualizar</c>).
/// Lo que no es un nombre de la pantalla (un ejemplo, un motivo de muestra) no va en <c>&lt;strong&gt;«…»&lt;/strong&gt;</c>.
/// </summary>
public class AyudaRotulosTests
{
    private static readonly string Raiz = BuscarRaiz();

    private static readonly Regex RotuloDeGuia = new("<strong>«(?<rotulo>[^»<]+)»</strong>", RegexOptions.Compiled);
    private static readonly Regex RotuloDeRecorrido = new("«(?<rotulo>[^»«]+)»", RegexOptions.Compiled);

    /// <summary>
    /// Nombres que las guías citan y que no están escritos tal cual en el código: se arman con datos (un número, el nombre de una lista) o
    /// los muestra el navegador. Cada excepción dice por qué.
    /// </summary>
    private static readonly Dictionary<string, string> Excepciones = new(StringComparer.Ordinal)
    {
    };

    private static readonly Lazy<string> Codigo = new(LeerCodigoDeLasPantallas);

    [Fact]
    public void CadaNombreQueCitaUnaGuia_ExisteEnLasPantallas()
    {
        var faltantes = new List<string>();
        foreach (var guia in CatalogoAyuda.Guias)
        {
            var parcial = File.ReadAllText(Ruta(guia.Parcial));
            foreach (Match m in RotuloDeGuia.Matches(SinComentarios(parcial)))
            {
                var rotulo = Normalizar(m.Groups["rotulo"].Value);
                if (!Existe(rotulo)) faltantes.Add($"{guia.Clave}: «{rotulo}»");
            }
        }
        Assert.True(faltantes.Count == 0,
            "Estos nombres de las guías ya no están en ninguna pantalla (¿cambió el botón o el campo?):\n" + string.Join("\n", faltantes.Distinct()));
    }

    [Fact]
    public void CadaNombreQueCitaUnRecorridoDeTarea_ExisteEnLasPantallas()
    {
        var faltantes = new List<string>();
        foreach (var recorrido in CatalogoAyuda.Recorridos.Where(r => r.DeTarea))
        {
            foreach (var paso in recorrido.Pasos)
            {
                foreach (Match m in RotuloDeRecorrido.Matches(paso.Titulo + " " + paso.Texto))
                {
                    var rotulo = Normalizar(m.Groups["rotulo"].Value);
                    if (!Existe(rotulo)) faltantes.Add($"{recorrido.Clave}: «{rotulo}»");
                }
            }
        }
        Assert.True(faltantes.Count == 0,
            "Estos nombres de los recorridos ya no están en ninguna pantalla:\n" + string.Join("\n", faltantes.Distinct()));
    }

    [Fact]
    public void UnPasoTocar_NuncaCaeEnUnBotonQueEnvia()
    {
        // Un paso «tocar» avanza cuando el usuario toca lo señalado: tiene que abrir algo, no guardar, confirmar ni borrar. El envío queda
        // bloqueado durante el recorrido, así que un paso «tocar» sobre un botón de envío avanzaría sin que pase nada.
        foreach (var recorrido in CatalogoAyuda.Recorridos)
        {
            var marcado = recorrido.Vistas.Select(v => File.ReadAllLines(Ruta(v))).SelectMany(l => l).ToList();
            foreach (var paso in recorrido.Pasos.Where(p => p.Accion == AccionPaso.Tocar))
            {
                var buscado = paso.Ancla.StartsWith('#') ? $"id=\"{paso.Ancla[1..]}\"" : paso.Ancla.Trim('[', ']');
                var linea = marcado.FirstOrDefault(l => l.Contains(buscado, StringComparison.Ordinal));
                Assert.True(linea is not null, $"{recorrido.Clave}: el ancla {paso.Ancla} no está en sus vistas");
                Assert.DoesNotContain("type=\"submit\"", linea!);
            }
        }
    }

    [Fact]
    public void LaPruebaDetectaUnNombreQueNoExiste()
    {
        Assert.True(Existe("Nuevo usuario"));
        Assert.False(Existe("Guardar sin cobrar"));
    }

    private static bool Existe(string rotulo) =>
        Excepciones.ContainsKey(rotulo) || Codigo.Value.Contains(rotulo, StringComparison.Ordinal);

    /// <summary>Entidades HTML a texto y espacios corridos a uno, igual en las guías y en el código.</summary>
    private static string Normalizar(string texto) =>
        Regex.Replace(WebUtility.HtmlDecode(texto).Replace('\u00A0', ' '), @"\s+", " ").Trim();

    private static string SinComentarios(string razor) => Regex.Replace(razor, @"@\*.*?\*@", " ", RegexOptions.Singleline);

    private static string LeerCodigoDeLasPantallas()
    {
        var ayuda = Path.Combine(Raiz, "Views", "Ayuda") + Path.DirectorySeparatorChar;
        var helpersAyuda = Path.Combine(Raiz, "Helpers", "Ayuda") + Path.DirectorySeparatorChar;
        var archivos = new[]
            {
                ("Views", "*.cshtml"), ("ViewComponents", "*.cs"), ("wwwroot/js", "*.js"), ("Helpers", "*.cs"),
                ("Models", "*.cs"), ("ViewModels", "*.cs"), ("Controllers", "*.cs"), ("Services", "*.cs"),
                ("Areas", "*.cshtml"), ("Areas", "*.cs")
            }
            .Where(x => Directory.Exists(Path.Combine(Raiz, x.Item1)))
            .SelectMany(x => Directory.EnumerateFiles(Path.Combine(Raiz, x.Item1), x.Item2, SearchOption.AllDirectories))
            .Where(f => !f.StartsWith(ayuda, StringComparison.OrdinalIgnoreCase) && !f.StartsWith(helpersAyuda, StringComparison.OrdinalIgnoreCase));
        return string.Join("\n", archivos.Select(f => Normalizar(File.ReadAllText(f))));
    }

    private static string Ruta(string relativa) => Path.Combine(Raiz, relativa.TrimStart('~', '/').Replace('/', Path.DirectorySeparatorChar));

    private static string BuscarRaiz()
    {
        var actual = new DirectoryInfo(AppContext.BaseDirectory);
        while (actual != null && !File.Exists(Path.Combine(actual.FullName, "TheBuryProyect.csproj")))
            actual = actual.Parent;
        return actual?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }
}
