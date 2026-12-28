using System.Globalization;
using System.Reflection;

namespace TheBuryProject.Helpers;

/// <summary>
/// Versión visible del ERP, al pie del menú lateral: «Versión 2026.12.28 · 297632f9», la fecha del commit (hora de Argentina)
/// y sus primeros 8 caracteres, los mismos que muestra scripts/install/actualizar.sh. No hay número a mano: cada versión
/// instalada es un commit de main. La compilación graba el commit y su fecha (target VersionErp de TheBuryProyect.csproj).
/// </summary>
public static class VersionErp
{
    internal const string SinIdentificar = "Versión sin identificar";

    private static readonly (string? Commit, long? Unix) Compilada = Leer(typeof(VersionErp).Assembly);

    /// <summary>El texto de la versión con la que se compiló este ERP.</summary>
    public static string Texto(TimeZoneInfo zona) => Formatear(Compilada.Commit, Compilada.Unix, zona);

    internal static string Formatear(string? commit, long? unix, TimeZoneInfo zona)
    {
        if (commit is not { Length: >= 8 } || unix is null) return SinIdentificar;
        var fecha = TimeZoneInfo.ConvertTimeFromUtc(DateTimeOffset.FromUnixTimeSeconds(unix.Value).UtcDateTime, zona);
        return $"Versión {fecha.ToString("yyyy.MM.dd", CultureInfo.InvariantCulture)} · {commit[..8]}";
    }

    internal static (string? Commit, long? Unix) Leer(Assembly ensamblado)
    {
        var datos = ensamblado.GetCustomAttributes<AssemblyMetadataAttribute>().ToList();
        string? Valor(string clave) => datos.FirstOrDefault(a => a.Key == clave)?.Value;
        var commit = Valor("ErpCommit");
        long? unix = long.TryParse(Valor("ErpCommitUnix"), NumberStyles.None, CultureInfo.InvariantCulture, out var u) ? u : null;
        return (string.IsNullOrWhiteSpace(commit) ? null : commit, unix);
    }
}
