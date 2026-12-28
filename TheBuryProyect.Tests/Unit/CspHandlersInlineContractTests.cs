using System.Text.RegularExpressions;

namespace TheBuryProject.Tests.Unit;

/// <summary>D-05: las vistas no deben volver a usar handlers inline (onclick=, onsubmit=, javascript: ...); usar data-action (wwwroot/js/csp-actions.js).</summary>
public class CspHandlersInlineContractTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Raiz del repo no encontrada");
    }

    private static readonly Regex Inline = new(@"[\s""']on(click|change|submit|input|keydown|keyup|mouseover|mouseout|load|error|focus|blur)\s*=|href\s*=\s*""javascript:", RegexOptions.IgnoreCase);

    [Fact]
    public void Vistas_NoUsanHandlersInline()
    {
        var root = Root();
        var ofensores = new List<string>();
        foreach (var carpeta in new[] { "Views", "Areas" })
            foreach (var f in Directory.EnumerateFiles(Path.Combine(root, carpeta), "*.cshtml", SearchOption.AllDirectories))
            {
                var lineas = File.ReadAllLines(f);
                for (var i = 0; i < lineas.Length; i++)
                    if (Inline.IsMatch(lineas[i])) ofensores.Add($"{Path.GetRelativePath(root, f)}:{i + 1}");
            }
        Assert.True(ofensores.Count == 0, "Handlers inline (usar data-action): " + string.Join(", ", ofensores.Take(10)));
    }

    [Fact]
    public void ScriptsPropios_NoGeneranHandlersInlineEnHtml()
    {
        var root = Root();
        var js = Directory.EnumerateFiles(Path.Combine(root, "wwwroot", "js"), "*.js")
            .Where(f => !f.EndsWith(".min.js")).Where(f => Regex.IsMatch(File.ReadAllText(f), @"\son(click|change|submit|input)=""")).ToList();
        Assert.True(js.Count == 0, "JS que arma HTML con handlers inline: " + string.Join(", ", js.Select(Path.GetFileName)));
    }

    [Fact]
    public void Layout_IncluyeCspActions()
    {
        Assert.Contains("csp-actions.js", File.ReadAllText(Path.Combine(Root(), "Views", "Shared", "_Layout.cshtml")));
    }

    [Fact]
    public void FuncionesInvocadasPorDataAttributes_EstanEnLaListaPermitidaDeCspActions()
    {
        var root = Root();
        var js = File.ReadAllText(Path.Combine(root, "wwwroot", "js", "csp-actions.js"));
        var lista = Regex.Match(js, @"PERMITIDAS = \[(.*?)\]", RegexOptions.Singleline).Groups[1].Value;
        var permitidas = Regex.Matches(lista, "'([A-Za-z0-9_]+)'").Select(m => m.Groups[1].Value).ToHashSet();
        var usadas = new HashSet<string>();
        var attr = new Regex(@"data-(?:fn|change-fn|submit-fn)=""([A-Za-z0-9_]+)""");
        foreach (var f in FuentesQueArmanMarcado(root))
            foreach (Match m in attr.Matches(File.ReadAllText(f))) usadas.Add(m.Groups[1].Value);
        Assert.Empty(usadas.Except(permitidas));
    }

    /// <summary>
    /// csp-actions.js ya no atiende data-input-fn, data-key-fn/data-keys, data-change-next-opacity ni las acciones
    /// remove-closest y click-id (se retiraron sin consumidores): un uso nuevo no haría nada en silencio.
    /// </summary>
    [Fact]
    public void AtributosRetiradosDeCspActions_NoSeUsan()
    {
        var root = Root();
        var retirados = new Regex(@"data-(?:input-fn|key-fn|keys|change-next-opacity)\b|data-action=""(?:remove-closest|click-id)""");
        var ofensores = FuentesQueArmanMarcado(root)
            .Where(f => retirados.IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(root, f))
            .ToList();
        Assert.True(ofensores.Count == 0, "Atributos que csp-actions.js ya no atiende: " + string.Join(", ", ofensores));
    }

    private static IEnumerable<string> FuentesQueArmanMarcado(string root) =>
        Directory.EnumerateFiles(Path.Combine(root, "Views"), "*.cshtml", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Combine(root, "Areas"), "*.cshtml", SearchOption.AllDirectories))
            .Concat(Directory.EnumerateFiles(Path.Combine(root, "wwwroot", "js"), "*.js").Where(x => !x.EndsWith("csp-actions.js")));

    /// <summary>
    /// DEF-UNI-01: un clic fuera del diálogo «Gestionar unidad» lo cierra. Desde que es un &lt;dialog&gt; nativo, el clic en el
    /// fondo lo resuelve el panel compartido de Inventario (pide confirmar solo si ya se escribió algo).
    /// </summary>
    [Fact]
    public void Unidades_ModalGestionar_CierraConClicEnElFondo()
    {
        var html = File.ReadAllText(Path.Combine(Root(), "Views", "Producto", "Unidades.cshtml"));
        Assert.Contains("<dialog id=\"modal-manage\"", html);
        // El script de la pantalla está en su archivo (rediseño de Inventario, S-14).
        var script = File.ReadAllText(Path.Combine(Root(), "wwwroot", "js", "producto-unidades.js"));
        Assert.Contains("InvUI.panelFormulario(dialogo, { cierres: '[data-manage-close]' })", script);
        var compartido = File.ReadAllText(Path.Combine(Root(), "wwwroot", "js", "inventario-ui.js"));
        Assert.Matches(@"addEventListener\('pointerup'[\s\S]{0,160}afuera\(e\)\) intentarCerrar\(\)", compartido);
    }
}
