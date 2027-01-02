using System.Text.RegularExpressions;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// «‹ Volver a …» en todas las pantallas y en el mismo lugar (pedido del propietario, 2027-01-02; STANDARD §4). Toda vista completa
/// dibuja <c>Shared/_Volver</c> una sola vez y antes del título; el destino lo decide <c>VueltaAlLugar.Resolver</c> (en una pantalla
/// principal abierta desde el menú no dibuja nada). Nadie más dibuja un «Volver» de encabezado a mano.
/// </summary>
public class VolverEnTodasLasPantallasTests
{
    private static readonly string Raiz = BuscarRaiz();
    private static readonly string Vistas = Path.Combine(Raiz, "Views");

    private static readonly Regex ParcialVolver = new(@"<partial\s+name=""_Volver""\s*/>", RegexOptions.Compiled);

    /// <summary>Vistas completas que no llevan «Volver», cada una con su razón.</summary>
    private static readonly Dictionary<string, string> SinVolver = new(StringComparer.OrdinalIgnoreCase)
    {
    };

    /// <summary>Vistas completas con el ícono de «atrás» en algo que no es el «Volver» de la pantalla, cada una con su razón.</summary>
    private static readonly Dictionary<string, string> OtrosUsosDelIcono = new(StringComparer.OrdinalIgnoreCase)
    {
    };

    public static IEnumerable<object[]> PantallasCompletas() =>
        VistasCompletas().Select(v => new object[] { v });

    [Theory]
    [MemberData(nameof(PantallasCompletas))]
    public void TodaPantalla_DibujaVolver_UnaVez_YAntesDelTitulo(string vista)
    {
        if (SinVolver.ContainsKey(vista) || LaDibujaSuLayout(vista))
            return;

        var html = File.ReadAllText(Path.Combine(Vistas, vista));
        var usos = UsosDeVolver(vista, html);
        Assert.True(usos.Count == 1,
            $"{vista}: tiene que dibujar <partial name=\"_Volver\" /> una vez, directo o con su encabezado común (tiene {usos.Count}).");

        var titulo = html.IndexOf("<h1", StringComparison.Ordinal);
        Assert.True(titulo < 0 || usos[0] < titulo, $"{vista}: «Volver» va antes del título (el primer <h1>).");
    }

    // Dónde dibuja la vista «Volver»: el parcial mismo o un parcial que lo incluye (el encabezado común de Configuración).
    private static List<int> UsosDeVolver(string vista, string html)
    {
        var usos = ParcialVolver.Matches(html).Select(m => m.Index).ToList();
        foreach (Match parcial in Regex.Matches(html, @"<partial\s+name=""(?<nombre>[^""]+)"""))
        {
            var nombre = parcial.Groups["nombre"].Value;
            if (nombre == "_Volver" || nombre.StartsWith('@'))
                continue;
            var archivo = ArchivoDelParcial(vista, nombre);
            if (archivo is not null && ParcialVolver.IsMatch(File.ReadAllText(archivo)))
                usos.Add(parcial.Index);
        }
        usos.Sort();
        return usos;
    }

    private static string? ArchivoDelParcial(string vista, string nombre)
    {
        if (nombre.StartsWith("~/", StringComparison.Ordinal))
            return Existe(Path.Combine(Raiz, nombre[2..].Replace('/', Path.DirectorySeparatorChar)));
        var archivo = nombre.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase) ? nombre : nombre + ".cshtml";
        var carpeta = Path.GetDirectoryName(Path.Combine(Vistas, vista))!;
        return Existe(Path.Combine(carpeta, archivo)) ?? Existe(Path.Combine(Vistas, "Shared", archivo));
    }

    private static string? Existe(string archivo) => File.Exists(archivo) ? archivo : null;

    [Theory]
    [MemberData(nameof(PantallasCompletas))]
    public void NingunaPantalla_DibujaOtroVolverAMano(string vista)
    {
        if (OtrosUsosDelIcono.ContainsKey(vista))
            return;
        var html = File.ReadAllText(Path.Combine(Vistas, vista));
        Assert.False(html.Contains("arrow_back", StringComparison.Ordinal),
            $"{vista}: el ícono de «atrás» es del «Volver» común (Shared/_Volver); esta vista dibuja otro a mano.");
    }

    [Fact]
    public void SoloVolver_UsaElEnlaceDeVuelta()
    {
        var propio = Path.Combine(Vistas, "Shared", "_Volver.cshtml");
        var otros = Directory.EnumerateFiles(Vistas, "*.cshtml", SearchOption.AllDirectories)
            .Where(f => !string.Equals(f, propio, StringComparison.OrdinalIgnoreCase))
            .Where(f => File.ReadAllText(f).Contains("partial name=\"_VolverAlLugar\"", StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(Vistas, f))
            .ToList();
        Assert.True(otros.Count == 0, "Dibujan _VolverAlLugar por su cuenta (usar _Volver y ViewData[\"Volver\"]): " + string.Join(", ", otros));
    }

    [Fact]
    public void LasExcepciones_SiguenExistiendo()
    {
        foreach (var vista in SinVolver.Keys.Concat(OtrosUsosDelIcono.Keys))
            Assert.True(File.Exists(Path.Combine(Vistas, vista)), $"La excepción {vista} ya no existe: sacarla de la lista.");
    }

    // Vistas completas: las que no empiezan con «_», fuera de Shared (errores, layout) y de las guías de ayuda, y con layout (las de
    // impresión, con Layout = null, no son pantallas del ERP).
    private static IEnumerable<string> VistasCompletas() =>
        Directory.EnumerateFiles(Vistas, "*.cshtml", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(Vistas, f))
            .Where(v => !Path.GetFileName(v).StartsWith('_'))
            .Where(v => !v.StartsWith("Shared" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            .Where(v => !v.StartsWith(Path.Combine("Ayuda", "Guias") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            .Where(v => !Regex.IsMatch(File.ReadAllText(Path.Combine(Vistas, v)), @"Layout\s*=\s*null"))
            .OrderBy(v => v, StringComparer.Ordinal);

    // Una carpeta con su propio layout (Mercado Libre) puede dibujar «Volver» ahí, una vez para todas sus pantallas.
    private static bool LaDibujaSuLayout(string vista)
    {
        var carpeta = Path.GetDirectoryName(Path.Combine(Vistas, vista))!;
        var inicio = Path.Combine(carpeta, "_ViewStart.cshtml");
        if (!File.Exists(inicio))
            return false;
        var layout = Regex.Match(File.ReadAllText(inicio), @"Layout\s*=\s*""(?<nombre>[^""]+)""").Groups["nombre"].Value;
        var archivo = Path.Combine(carpeta, layout + ".cshtml");
        return File.Exists(archivo) && ParcialVolver.Matches(File.ReadAllText(archivo)).Count == 1;
    }

    private static string BuscarRaiz()
    {
        var actual = new DirectoryInfo(AppContext.BaseDirectory);
        while (actual != null && !File.Exists(Path.Combine(actual.FullName, "TheBuryProyect.csproj")))
            actual = actual.Parent;
        return actual?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }
}
