using System.Text.Json;
using System.Text.RegularExpressions;

namespace TheBuryProyect.Tests.Architecture;

/// <summary>
/// La configuración de Codex se genera desde la de Claude (fuente única) con
/// <c>node scripts/agentes/sincronizar-codex.mjs</c>. Estas pruebas fallan si una copia diverge de su fuente, si falta
/// o sobra un archivo generado, o si un rol de Codex puede escribir (AGENTS.md: solo Claude escribe).
/// </summary>
public class ConfiguracionCodexSincronizadaTests
{
    private const string Marca = "Generado por scripts/agentes/sincronizar-codex.mjs";
    private const string Regenerar = "Ejecutar: node scripts/agentes/sincronizar-codex.mjs";

    [Fact]
    public void RolesDeCodex_ReproducenLosAgentesDeClaude()
    {
        var raiz = BuscarRaiz();
        var agentes = Directory.GetFiles(Path.Combine(raiz, ".claude", "agents"), "*.md");
        var roles = Directory.Exists(Path.Combine(raiz, ".codex", "agents"))
            ? Directory.GetFiles(Path.Combine(raiz, ".codex", "agents"), "*.toml")
            : Array.Empty<string>();
        var errores = new List<string>();

        foreach (var agente in agentes)
        {
            var nombre = Path.GetFileNameWithoutExtension(agente);
            var rol = Path.Combine(raiz, ".codex", "agents", nombre + ".toml");
            if (!File.Exists(rol)) { errores.Add($"falta .codex/agents/{nombre}.toml"); continue; }

            var (frontmatter, cuerpo) = Separar(Leer(agente));
            var toml = Leer(rol);
            if (!toml.Contains($"name = \"{nombre}\"\n")) errores.Add($"{nombre}: name distinto");
            if (!toml.Contains("sandbox_mode = \"read-only\"\n")) errores.Add($"{nombre}: el rol de Codex no es de solo lectura");
            var descripcion = Regex.Match(toml, "^description = (\".*\")$", RegexOptions.Multiline);
            if (!descripcion.Success || JsonSerializer.Deserialize<string>(descripcion.Groups[1].Value) != Valor(frontmatter, "description"))
                errores.Add($"{nombre}: description distinta");
            var instrucciones = Regex.Match(toml, "^developer_instructions = '''\n(.*)'''\n", RegexOptions.Multiline | RegexOptions.Singleline);
            if (!instrucciones.Success || !instrucciones.Groups[1].Value.EndsWith(cuerpo, StringComparison.Ordinal))
            {
                errores.Add($"{nombre}: developer_instructions no termina con el cuerpo de .claude/agents/{nombre}.md");
                continue;
            }

            // Lo que precede al cuerpo solo puede ser la adaptación, y es obligatoria si el agente escribe en Claude.
            var prefijo = instrucciones.Groups[1].Value[..^cuerpo.Length];
            var escribe = (Valor(frontmatter, "tools") ?? "").Split(',').Select(h => h.Trim()).Any(h => h is "Write" or "Edit" or "NotebookEdit");
            var adaptado = prefijo.StartsWith("## Adaptación para Codex\n", StringComparison.Ordinal) && prefijo.Contains("`AGENTS.md`");
            if (escribe ? !adaptado : prefijo.Length > 0)
                errores.Add($"{nombre}: {(escribe ? "escribe en Claude y su rol de Codex no lleva la adaptación" : "texto agregado antes del cuerpo")}");
        }

        errores.AddRange(roles
            .Where(r => !File.Exists(Path.Combine(raiz, ".claude", "agents", Path.GetFileNameWithoutExtension(r) + ".md")))
            .Select(r => $"{Path.GetFileName(r)} no tiene agente fuente en .claude/agents"));

        Assert.True(errores.Count == 0, $"{Regenerar}\n{string.Join("\n", errores)}");
    }

    [Fact]
    public void SkillsDeCodex_RemitenASuFuenteONoDivergen()
    {
        var raiz = BuscarRaiz();
        var manuales = JsonDocument.Parse(File.ReadAllText(Path.Combine(raiz, ".claude", "settings.json")))
            .RootElement.TryGetProperty("skillOverrides", out var overrides)
            ? overrides.EnumerateObject().Where(o => o.Value.GetString() == "user-invocable-only").Select(o => o.Name).ToHashSet()
            : new HashSet<string>();
        var errores = new List<string>();
        var esperadas = SkillsDelGenerador(raiz);
        var registradas = new HashSet<string>();

        foreach (var carpeta in Directory.GetDirectories(Path.Combine(raiz, ".agents", "skills")))
        {
            var nombre = Path.GetFileName(carpeta);
            var fuente = Path.Combine(raiz, ".claude", "skills", nombre, "SKILL.md");
            var copia = Path.Combine(carpeta, "SKILL.md");
            if (!File.Exists(fuente) || !File.Exists(copia)) continue;

            var textoCopia = Leer(copia);
            var (fmFuente, _) = Separar(Leer(fuente));
            if (!textoCopia.Contains(Marca))
            {
                // Copia de un instalador externo (skills-lock.json): debe ser idéntica a la de Claude.
                if (textoCopia != Leer(fuente)) errores.Add($".agents/skills/{nombre}: copia distinta de .claude/skills/{nombre}");
                continue;
            }

            registradas.Add(nombre);
            if (!esperadas.Contains(nombre)) errores.Add($".agents/skills/{nombre}: registro generado que ya no figura en SKILLS_CODEX");
            var (fmCopia, cuerpoCopia) = Separar(textoCopia);
            foreach (var clave in new[] { "name", "description" })
            {
                if (Linea(fmCopia, clave) != Linea(fmFuente, clave)) errores.Add($".agents/skills/{nombre}: {clave} distinto de la fuente");
            }
            if (!cuerpoCopia.Contains($"`.claude/skills/{nombre}/SKILL.md`")) errores.Add($".agents/skills/{nombre}: no remite a su fuente");

            var manual = manuales.Contains(nombre) || Valor(fmFuente, "disable-model-invocation") == "true";
            var politica = Path.Combine(carpeta, "agents", "openai.yaml");
            var manualEnCodex = File.Exists(politica) && Leer(politica).Contains("allow_implicit_invocation: false");
            if (manual != manualEnCodex) errores.Add($".agents/skills/{nombre}: manual en Claude = {manual}, en Codex = {manualEnCodex}");
        }

        errores.AddRange(esperadas.Except(registradas).Select(n => $".agents/skills/{n}: falta el registro generado"));
        Assert.True(esperadas.Count > 0, "SKILLS_CODEX vacía o ilegible en scripts/agentes/sincronizar-codex.mjs.");
        Assert.True(errores.Count == 0, $"{Regenerar}\n{string.Join("\n", errores)}");
    }

    private static string Leer(string ruta) => File.ReadAllText(ruta).Replace("\r\n", "\n");

    // La lista de skills registradas vive solo en el generador; la prueba la lee de ahí para no duplicarla.
    private static HashSet<string> SkillsDelGenerador(string raiz)
    {
        var script = Leer(Path.Combine(raiz, "scripts", "agentes", "sincronizar-codex.mjs"));
        var lista = Regex.Match(script, @"const SKILLS_CODEX = \[(.*?)\];", RegexOptions.Singleline);
        Assert.True(lista.Success, "No se encontró SKILLS_CODEX en scripts/agentes/sincronizar-codex.mjs.");
        return Regex.Matches(lista.Groups[1].Value, "'([a-z0-9-]+)'").Select(m => m.Groups[1].Value).ToHashSet();
    }

    private static (string Frontmatter, string Cuerpo) Separar(string texto)
    {
        var m = Regex.Match(texto, "^---\n(.*?)\n---\n", RegexOptions.Singleline);
        Assert.True(m.Success, "Archivo sin frontmatter.");
        return (m.Groups[1].Value, texto[m.Length..].TrimStart('\n').TrimEnd() + "\n");
    }

    private static string? Linea(string frontmatter, string clave) =>
        frontmatter.Split('\n').FirstOrDefault(l => l.StartsWith(clave + ":", StringComparison.Ordinal));

    private static string? Valor(string frontmatter, string clave)
    {
        var valor = Linea(frontmatter, clave)?[(clave.Length + 1)..].Trim();
        if (valor is { Length: >= 2 } && valor[0] == '"' && valor[^1] == '"') return JsonSerializer.Deserialize<string>(valor);
        if (valor is { Length: >= 2 } && valor[0] == '\'' && valor[^1] == '\'') return valor[1..^1].Replace("''", "'");
        return valor;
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
