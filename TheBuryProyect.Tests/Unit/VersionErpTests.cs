using TheBuryProject.Helpers;
using TheBuryProject.Services;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Versión visible del ERP (Helpers/VersionErp.cs, pie del menú lateral): el formato y que la compilación la grabe
/// (target VersionErp de TheBuryProyect.csproj).
/// </summary>
public class VersionErpTests
{
    private const string Commit = "297632f9f7d327e23eab59c93007585232a6abbe";
    private static readonly TimeZoneInfo Zona = RelojComercial.Sistema.ZonaComercial;

    [Fact]
    public void Formatear_FechaDelCommitYSusOchoPrimerosCaracteres()
    {
        var unix = new DateTimeOffset(2026, 12, 28, 19, 13, 0, TimeSpan.Zero).ToUnixTimeSeconds();   // 16:13 en Argentina

        Assert.Equal("Versión 2026.12.28 · 297632f9", VersionErp.Formatear(Commit, unix, Zona));
    }

    [Fact]
    public void Formatear_UnCommitDeLaNocheLlevaLaFechaDeArgentina()
    {
        var unix = new DateTimeOffset(2026, 12, 29, 1, 30, 0, TimeSpan.Zero).ToUnixTimeSeconds();    // 28/12 a las 22:30 en Argentina

        Assert.Equal("Versión 2026.12.28 · 297632f9", VersionErp.Formatear(Commit, unix, Zona));
    }

    [Theory]
    [InlineData(null, 1766949180L)]
    [InlineData("297632f", 1766949180L)]
    [InlineData(Commit, null)]
    public void Formatear_SinCommitOSinFecha_DiceSinIdentificar(string? commit, long? unix)
    {
        Assert.Equal(VersionErp.SinIdentificar, VersionErp.Formatear(commit, unix, Zona));
    }

    [Fact]
    public void Compilacion_EnUnClon_GrabaElCommitYSuFecha()
    {
        // Se compila en un clon o un worktree (desarrollo y CI): el target lee el repositorio. Dentro de la imagen no hay .git,
        // y ahí la versión llega por version-erp.txt (git archive o ERP_VERSION).
        if (!Path.Exists(Path.Combine(RaizDelRepositorio(), ".git"))) return;

        var (commit, unix) = VersionErp.Leer(typeof(VersionErp).Assembly);

        Assert.Matches("^[0-9a-f]{40}$", commit);
        Assert.NotNull(unix);
        Assert.NotEqual(VersionErp.SinIdentificar, VersionErp.Texto(Zona));
    }

    private static string RaizDelRepositorio()
    {
        var actual = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (actual is not null && !File.Exists(Path.Combine(actual.FullName, "TheBuryProyect.csproj"))) actual = actual.Parent;
        return actual?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }
}
