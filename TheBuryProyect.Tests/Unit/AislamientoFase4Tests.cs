using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TheBuryProject.Data;

namespace TheBuryProject.Tests.Unit;

/// <summary>Fase 4: el laboratorio es una base independiente y la migración de créditos en dólares no se aplica por accidente.</summary>
public sealed class AislamientoFase4Tests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    public AislamientoFase4Tests() => _conn.Open();
    public void Dispose() => _conn.Dispose();

    private AppDbContext Ctx() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);

    private static IConfiguration Cfg(params (string, string)[] valores) =>
        new ConfigurationBuilder().AddInMemoryCollection(valores.ToDictionary(v => v.Item1, v => (string?)v.Item2)).Build();

    private void SimularBaseConHistorial()
    {
        using var ctx = Ctx();
        var primera = ctx.Database.GetMigrations().First();
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = "CREATE TABLE \"__EFMigrationsHistory\" (\"MigrationId\" TEXT PRIMARY KEY, \"ProductVersion\" TEXT); " +
                          $"INSERT INTO \"__EFMigrationsHistory\" VALUES ('{primera}', '10.0.0');";
        cmd.ExecuteNonQuery();
    }

    [Theory]
    [InlineData("", LaboratorioGuard.BaseExclusiva)]
    [InlineData("   \n", LaboratorioGuard.BaseExclusiva)]
    [InlineData("TheBuryDolar_f4", LaboratorioGuard.BaseFase4)]
    [InlineData("theburydolar_f4\r\nlo que sea", LaboratorioGuard.BaseFase4)]
    public void Marcador_ElegiLaBaseDeLaListaCerrada(string contenido, string esperada) =>
        Assert.Equal(esperada, LaboratorioGuard.LeerBaseDeMarcador(contenido));

    [Theory]
    [InlineData("TheBuryProjectDb")]
    [InlineData("master")]
    [InlineData("OtraBase")]
    public void Marcador_NoPuedeApuntarAUnaBaseReal(string contenido) =>
        Assert.Throws<LaboratorioBaseNoPermitidaException>(() => LaboratorioGuard.LeerBaseDeMarcador(contenido));

    [Theory]
    [InlineData(@"Server=(localdb)\MSSQLLocalDB;Database=TheBuryDolar_f4;Trusted_Connection=True", true)]
    [InlineData(@"Server=(localdb)\MSSQLLocalDB;Database=TheBuryDolar_dev;Trusted_Connection=True", false)]
    [InlineData(@"Server=(localdb)\MSSQLLocalDB;Database=TheBuryProjectDb;Trusted_Connection=True", false)]
    [InlineData(@"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True", false)]
    [InlineData(@"Server=servidor-real;Database=TheBuryDolar_f4;Trusted_Connection=True", false)]
    [InlineData("", false)]
    [InlineData("cadena inválida;;", false)]
    public void Fase4Habilitada_SoloEnSuLaboratorio(string cadena, bool esperado) =>
        Assert.Equal(esperado, MigracionesGuard.Fase4Habilitada(cadena, Cfg()));

    [Fact]
    public void Fase4Habilitada_ConLaClaveExplicitaEnCualquierBase() =>
        Assert.True(MigracionesGuard.Fase4Habilitada("Server=x;Database=TheBuryProjectDb", Cfg((MigracionesGuard.ClaveHabilitacionFase4, "true"))));

    [Fact]
    public async Task BaseConHistorial_NiAllowMigrationsNiMigrateHabilitanLaFase4()
    {
        SimularBaseConHistorial();
        await using var ctx = Ctx();

        var generica = Cfg(("Database:AllowMigrations", "true"));
        await Assert.ThrowsAsync<MigracionesNoAutorizadasException>(() => MigracionesGuard.AsegurarAutorizadoAsync(ctx, generica));
        await Assert.ThrowsAsync<MigracionesNoAutorizadasException>(() => MigracionesGuard.AsegurarAutorizadoAsync(ctx, Cfg(), explicitoPorComando: true));
    }

    [Fact]
    public async Task BaseConHistorial_ConLaHabilitacionExplicitaDeLaFase4_Pasa()
    {
        SimularBaseConHistorial();
        await using var ctx = Ctx();

        await MigracionesGuard.AsegurarAutorizadoAsync(ctx,
            Cfg(("Database:AllowMigrations", "true"), (MigracionesGuard.ClaveHabilitacionFase4, "true")));
    }

    [Fact]
    public async Task BaseNueva_SeCreaSinPedirNada()
    {
        await using var ctx = Ctx();
        await MigracionesGuard.AsegurarAutorizadoAsync(ctx, Cfg());
    }
}
