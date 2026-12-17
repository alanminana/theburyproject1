using System.Text.RegularExpressions;

namespace TheBuryProject.Tests.Architecture;

/// <summary>
/// Control del modo real de Mercado Libre (docs/mercadolibre-control-modo-real-diseno.md §6): <c>MercadoLibreModoSaveGuard</c> frena en
/// <c>SaveChanges</c> todo cambio de <c>ModoSimulacion</c> sin la llave del contexto, pero no ve <c>ExecuteUpdate</c> ni SQL crudo. Esta prueba
/// por texto asegura que la llave, las escrituras masivas y el SQL sobre el flag queden solo en <c>MercadoLibreModoService</c>.
/// </summary>
public class MercadoLibreModoArquitecturaTests
{
    private static readonly string[] CarpetasDeCodigo =
        { "Services", "Controllers", "Areas", "Helpers", "ViewComponents", "Hubs", "Middleware", "Filters", "Extensions", "Views", "ViewModels", "Data", "Models" };

    private const string Servicio = "Services/MercadoLibreModoService.cs";

    [Fact]
    public void LaLlaveDelGuard_SoloLaFijaElServicioDelModo()
    {
        var escritura = new Regex(@"CambioModoMercadoLibrePermitido\s*=[^=>]", RegexOptions.Compiled);
        var infractores = ArchivosCs()
            .Where(a => !string.Equals(a.Relativa, Servicio, StringComparison.OrdinalIgnoreCase))
            .Where(a => escritura.IsMatch(File.ReadAllText(a.Ruta)))
            .Select(a => a.Relativa).ToList();

        Assert.True(infractores.Count == 0,
            "Solo MercadoLibreModoService puede habilitar el cambio del modo de Mercado Libre: " + string.Join(", ", infractores));
    }

    [Fact]
    public void ExecuteUpdateSobreElModo_SoloEnElServicioDelModo()
    {
        // SetProperty(c => c.ModoSimulacion, ...) esquiva el guard de SaveChanges: solo la vuelta a simulación (tolerante) lo usa.
        var masiva = new Regex(@"SetProperty\s*\(\s*\w+\s*=>\s*\w+\s*\.\s*ModoSimulacion\b", RegexOptions.Compiled);
        var infractores = ArchivosCs()
            .Where(a => !string.Equals(a.Relativa, Servicio, StringComparison.OrdinalIgnoreCase))
            .Where(a => masiva.IsMatch(File.ReadAllText(a.Ruta)))
            .Select(a => a.Relativa).ToList();

        Assert.True(infractores.Count == 0,
            "Escriben ModoSimulacion con ExecuteUpdate fuera de MercadoLibreModoService: " + string.Join(", ", infractores));
    }

    [Fact]
    public void NingunSqlCrudo_CambiaElModo()
    {
        var sql = new Regex(@"(?is)\bUPDATE\b[^;""]{0,200}MercadoLibreConfiguraciones[^;""]{0,400}\bModoSimulacion\b", RegexOptions.Compiled);
        var infractores = ArchivosCs()
            .Where(a => sql.IsMatch(File.ReadAllText(a.Ruta)))
            .Select(a => a.Relativa).ToList();

        Assert.True(infractores.Count == 0, "SQL crudo que cambia ModoSimulacion: " + string.Join(", ", infractores));
    }

    [Fact]
    public void ElGuard_CorreEnLasDosSobrecargasDeGuardado()
    {
        var contexto = File.ReadAllText(Path.Combine(RepoRoot(), "Data", "AppDbContext.cs"));
        // SaveChanges(bool) usa la variante sincrónica y SaveChangesAsync(bool, ct) la asincrónica (consulta la base sin bloquear el hilo).
        Assert.Single(Regex.Matches(contexto, @"MercadoLibreModoSaveGuard\.Verificar\(this\);"));
        Assert.Single(Regex.Matches(contexto, @"MercadoLibreModoSaveGuard\.VerificarAsync\(this, cancellationToken\)"));
        Assert.Matches(@"public bool CambioModoMercadoLibrePermitido \{ get; set; \}", contexto);
    }

    [Fact]
    public void LaPrueba_RevisaArchivosReales()
    {
        // Una ruta mal resuelta haría pasar las demás sin revisar nada.
        var archivos = ArchivosCs().Select(a => a.Relativa).ToList();
        Assert.Contains(Servicio, archivos, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("Services/MercadoLibreConfiguracionService.cs", archivos, StringComparer.OrdinalIgnoreCase);
        Assert.Matches(@"SetProperty\s*\(\s*\w+\s*=>\s*\w+\s*\.\s*ModoSimulacion\b", File.ReadAllText(Path.Combine(RepoRoot(), "Services", "MercadoLibreModoService.cs")));
    }

    private static IEnumerable<(string Ruta, string Relativa)> ArchivosCs()
    {
        var raiz = RepoRoot();
        foreach (var carpeta in CarpetasDeCodigo)
        {
            var dir = Path.Combine(raiz, carpeta);
            if (!Directory.Exists(dir)) continue;
            foreach (var ruta in Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories)
                         .Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase)))
            {
                var relativa = Path.GetRelativePath(raiz, ruta).Replace('\\', '/');
                if (relativa.StartsWith("Data/Migrations/", StringComparison.OrdinalIgnoreCase)) continue;
                yield return (ruta, relativa);
            }
        }
    }

    private static string RepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current != null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TheBuryProyect.csproj"))) return current.FullName;
            current = current.Parent;
        }
        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
    }
}
