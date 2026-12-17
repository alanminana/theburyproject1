using System.Text.RegularExpressions;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// axe landmark-unique: dos landmarks del mismo rol no pueden compartir nombre. Una sección con título
/// (<c>&lt;section aria-labelledby="x"&gt;</c>) ya es un landmark region, así que la región de scroll de su tabla
/// (<c>role="region"</c>, componente <c>data-oc-scroll-region</c>) lleva su propio <c>aria-label</c> («Tabla de …»)
/// y no el mismo <c>aria-labelledby</c>. Así fallaban Reporte/Margenes, Iva, ComisionesVendedores, Morosidad,
/// MovimientosValorizados, Ventas y DiferenciasCambio/Index (nueve pares).
/// </summary>
public class LandmarksNombreUnicoContractTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Raiz del repo no encontrada");
    }

    // Landmarks que toman nombre de aria-labelledby: section/aside/nav/form/main, o cualquier elemento con role de landmark.
    private static readonly Regex Etiqueta = new(@"<(?<tag>[a-z][a-z0-9]*)\b(?<attrs>[^>]*)>", RegexOptions.IgnoreCase);
    private static readonly Regex LabelledBy = new(@"\baria-labelledby=""(?<id>[^""@]+)""", RegexOptions.IgnoreCase);
    private static readonly Regex Role = new(@"\brole=""(?<role>[a-z]+)""", RegexOptions.IgnoreCase);
    // Rol implícito de cada etiqueta con nombre (section con nombre = region) y roles explícitos que son landmark.
    private static readonly Dictionary<string, string> RolPorTag = new(StringComparer.OrdinalIgnoreCase)
    {
        ["section"] = "region", ["aside"] = "complementary", ["nav"] = "navigation", ["form"] = "form", ["main"] = "main",
    };
    private static readonly string[] RolesLandmark = ["region", "complementary", "navigation", "form", "main", "search"];

    /// <summary>Ids de aria-labelledby que nombran a más de un landmark del mismo rol en el mismo documento (lo que mide landmark-unique).</summary>
    internal static IReadOnlyList<string> NombresRepetidos(string html)
    {
        var porRolEId = new Dictionary<(string Rol, string Id), int>();
        foreach (Match m in Etiqueta.Matches(html))
        {
            var attrs = m.Groups["attrs"].Value;
            var lb = LabelledBy.Match(attrs);
            if (!lb.Success) continue;
            var role = Role.Match(attrs);
            var rol = role.Success ? role.Groups["role"].Value.ToLowerInvariant() : RolPorTag.GetValueOrDefault(m.Groups["tag"].Value);
            if (rol is null || !RolesLandmark.Contains(rol)) continue;
            var clave = (rol, lb.Groups["id"].Value);
            porRolEId[clave] = porRolEId.GetValueOrDefault(clave) + 1;
        }
        return porRolEId.Where(kv => kv.Value > 1).Select(kv => kv.Key.Id).Distinct().ToList();
    }

    [Fact]
    public void Detector_ReconoceSeccionYRegionConElMismoNombre()
    {
        const string defectuoso = """
            <section data-oc-scroll class="card-erp-panel" aria-labelledby="t1"><h2 id="t1">Productos</h2>
              <div class="overflow-x-auto" tabindex="0" data-oc-scroll-region role="region" aria-labelledby="t1"><table></table></div>
            </section>
            """;
        const string corregido = """
            <section data-oc-scroll class="card-erp-panel" aria-labelledby="t1"><h2 id="t1">Productos</h2>
              <div class="overflow-x-auto" tabindex="0" data-oc-scroll-region role="region" aria-label="Tabla de productos"><table></table></div>
            </section>
            """;
        Assert.Equal(["t1"], NombresRepetidos(defectuoso));
        Assert.Empty(NombresRepetidos(corregido));
    }

    // Pares que el análisis estático no puede separar porque están en ramas Razor excluyentes (nunca se dibujan juntos).
    // Cliente/Index: la sección del error de carga (@if (errorCarga)) y la del listado (else) comparten título.
    private static readonly HashSet<string> RamasExcluyentes = ["Views/Cliente/Index_tw.cshtml (cliente-list-title)"];

    [Fact]
    public void Vistas_NingunLandmarkRepiteElNombreDeOtro()
    {
        var root = Root();
        var ofensores = new List<string>();
        foreach (var carpeta in new[] { "Views", "Areas" })
            foreach (var f in Directory.EnumerateFiles(Path.Combine(root, carpeta), "*.cshtml", SearchOption.AllDirectories))
                foreach (var id in NombresRepetidos(File.ReadAllText(f)))
                {
                    var caso = $"{Path.GetRelativePath(root, f).Replace('\\', '/')} ({id})";
                    if (!RamasExcluyentes.Contains(caso)) ofensores.Add(caso);
                }
        Assert.True(ofensores.Count == 0, "Landmarks con el mismo nombre (dar a la región de scroll su propio aria-label): " + string.Join(", ", ofensores));
    }

    [Fact]
    public void RamasExcluyentes_SiguenVigentes()
    {
        // Si una excepción deja de detectarse (se corrigió o cambió la vista), se saca de la lista para que no tape un caso real.
        var cliente = File.ReadAllText(Path.Combine(Root(), "Views/Cliente/Index_tw.cshtml"));
        Assert.Contains("cliente-list-title", NombresRepetidos(cliente));
        Assert.Matches(new Regex(@"@if \(errorCarga\)[\s\S]*aria-labelledby=""cliente-list-title""[\s\S]*\belse\b[\s\S]*aria-labelledby=""cliente-list-title"""), cliente);
    }

    [Theory]
    [InlineData("Views/Reporte/Margenes_tw.cshtml", "Tabla de productos")]
    [InlineData("Views/Reporte/Iva_tw.cshtml", "Tabla de compras por alícuota")]
    [InlineData("Views/Reporte/Iva_tw.cshtml", "Tabla de ventas por alícuota")]
    [InlineData("Views/Reporte/Iva_tw.cshtml", "Tabla de notas de crédito fiscales por alícuota")]
    [InlineData("Views/Reporte/ComisionesVendedores_tw.cshtml", "Tabla de resumen por vendedor")]
    [InlineData("Views/Reporte/Morosidad_tw.cshtml", "Tabla de clientes en mora")]
    [InlineData("Views/Reporte/MovimientosValorizados_tw.cshtml", "Tabla de detalle de movimientos")]
    [InlineData("Views/Reporte/Ventas_tw.cshtml", "Tabla de ventas del período")]
    [InlineData("Views/DiferenciasCambio/Index_tw.cshtml", "Tabla de detalle por cobro")]
    public void RegionDeScroll_TieneNombrePropio(string vista, string nombre)
    {
        var html = File.ReadAllText(Path.Combine(Root(), vista));
        Assert.Matches(new Regex($@"<div\b(?=[^>]*\brole=""region"")(?=[^>]*\baria-label=""{Regex.Escape(nombre)}"")[^>]*>"), html);
    }
}
