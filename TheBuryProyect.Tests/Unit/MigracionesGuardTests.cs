using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TheBuryProject.Data;

namespace TheBuryProject.Tests.Unit;

/// <summary>Protección de bases reales: con historial y migraciones pendientes, el arranque no migra sin habilitación explícita.</summary>
public class MigracionesGuardTests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    public MigracionesGuardTests() => _conn.Open();
    public void Dispose() => _conn.Dispose();

    private AppDbContext Ctx() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
    // Estas pruebas cubren la regla GENÉRICA de AllowMigrations; la protección específica de la fase 4 (que la migración de créditos
    // en dólares esté pendiente en este árbol) se levanta acá para aislarla y se prueba aparte en AislamientoFase4Tests.
    private static IConfiguration Cfg(bool? allow) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { [MigracionesGuard.ClaveHabilitacionFase4] = "true" }
            .Concat(allow == null ? [] : new Dictionary<string, string?> { ["Database:AllowMigrations"] = allow.ToString() })).Build();

    private void SimularBaseConHistorial()
    {
        using var ctx = Ctx();
        var primera = ctx.Database.GetMigrations().First();
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = "CREATE TABLE \"__EFMigrationsHistory\" (\"MigrationId\" TEXT PRIMARY KEY, \"ProductVersion\" TEXT); " +
                          $"INSERT INTO \"__EFMigrationsHistory\" VALUES ('{primera}', '10.0.0');";
        cmd.ExecuteNonQuery();
    }

    [Fact]
    public async Task BaseNuevaSinHistorial_NoPideHabilitacion()
    {
        await using var ctx = Ctx();
        await MigracionesGuard.AsegurarAutorizadoAsync(ctx, Cfg(null));
    }

    [Fact]
    public async Task BaseConHistorialYPendientes_SinHabilitar_Falla_YNoTocaElHistorial()
    {
        SimularBaseConHistorial();
        await using var ctx = Ctx();
        var ex = await Assert.ThrowsAsync<MigracionesNoAutorizadasException>(() => MigracionesGuard.AsegurarAutorizadoAsync(ctx, Cfg(null)));
        Assert.Contains("Database:AllowMigrations", ex.Message);
        Assert.Single(await ctx.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task BaseConTablasPeroSinHistorial_SinHabilitar_Falla()
    {
        using (var cmd = _conn.CreateCommand()) { cmd.CommandText = "CREATE TABLE Clientes (Id INTEGER PRIMARY KEY)"; cmd.ExecuteNonQuery(); }
        await using var ctx = Ctx();
        var ex = await Assert.ThrowsAsync<MigracionesNoAutorizadasException>(() => MigracionesGuard.AsegurarAutorizadoAsync(ctx, Cfg(null)));
        Assert.Contains("historial", ex.Message);
    }

    [Fact]
    public async Task ErrorAlVerificar_FallaCerrado()
    {
        var ctx = Ctx();
        await ctx.DisposeAsync();
        await Assert.ThrowsAsync<MigracionesNoAutorizadasException>(() => MigracionesGuard.AsegurarAutorizadoAsync(ctx, Cfg(null)));
    }

    [Fact]
    public async Task ServidorInaccesible_NoEsBaseInexistente_FallaCerrado()
    {
        await using var ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=127.0.0.1,1;Database=x;User Id=u;Password=p;Connect Timeout=2;TrustServerCertificate=True").Options);
        await Assert.ThrowsAsync<MigracionesNoAutorizadasException>(() => MigracionesGuard.AsegurarAutorizadoAsync(ctx, Cfg(null)));
    }

    [Fact]
    public async Task ConfiguracionFalse_TambienFalla()
    {
        SimularBaseConHistorial();
        await using var ctx = Ctx();
        await Assert.ThrowsAsync<MigracionesNoAutorizadasException>(() => MigracionesGuard.AsegurarAutorizadoAsync(ctx, Cfg(false)));
    }

    [Fact]
    public async Task Habilitada_Permite()
    {
        SimularBaseConHistorial();
        await using var ctx = Ctx();
        await MigracionesGuard.AsegurarAutorizadoAsync(ctx, Cfg(true));
    }

    [Fact]
    public async Task ModoMigrate_ExplicitoPorComando_Permite()
    {
        SimularBaseConHistorial();
        await using var ctx = Ctx();
        await MigracionesGuard.AsegurarAutorizadoAsync(ctx, Cfg(null), explicitoPorComando: true);
    }

    [Theory]
    [InlineData("Server=.;Database=TheBuryProjectDb;Trusted_Connection=True", null, true)]
    [InlineData("Server=.;Database=theburyprojectdb;Trusted_Connection=True", null, true)]
    [InlineData("Server=.;Database=TheBuryProjectDb_DesignTime;Trusted_Connection=True", null, false)]
    [InlineData("Server=.;Database=TheBuryProjectDb_qa;Trusted_Connection=True", null, false)]
    [InlineData("Server=.;Database=TheBuryProjectDb;Trusted_Connection=True", true, false)]
    public void CliDeEf_ContraLaBaseReal_ExigeHabilitacion(string cs, bool? allow, bool debeFallar)
    {
        if (debeFallar)
            Assert.Throws<MigracionesNoAutorizadasException>(() => MigracionesGuard.ValidarDestinoDeDiseno(cs, Cfg(allow)));
        else
            MigracionesGuard.ValidarDestinoDeDiseno(cs, Cfg(allow));
    }

    private static AppDbContext ContextoDiseno(string cs, bool? allow) => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlServer(cs).AddInterceptors(new GuardConexionRealInterceptor(Cfg(allow))).Options);

    [Fact]
    public void Interceptor_BloqueaAbrirConexionAlaBaseReal_AunqueSeCambieElDestinoDespues()
    {
        // simula `dotnet ef database update --connection <real>`: contexto creado contra _DesignTime y destino cambiado luego
        using var ctx = ContextoDiseno("Server=127.0.0.1,1;Database=TheBuryProjectDb_DesignTime;Connect Timeout=1;User Id=u;Password=p;TrustServerCertificate=True", null);
        ctx.Database.SetConnectionString("Server=127.0.0.1,1;Database=TheBuryProjectDb;Connect Timeout=1;User Id=u;Password=p;TrustServerCertificate=True");
        Assert.Throws<MigracionesNoAutorizadasException>(() => ctx.Database.OpenConnection());
    }

    [Fact]
    public void Interceptor_ConexionSinCatalogo_SeTrataComoReal()
    {
        using var ctx = ContextoDiseno("Server=127.0.0.1,1;Connect Timeout=1;User Id=u;Password=p;TrustServerCertificate=True", null);
        Assert.Throws<MigracionesNoAutorizadasException>(() => ctx.Database.OpenConnection());
    }

    [Fact]
    public void Interceptor_BaseDeDiseno_NoBloquea()
    {
        using var ctx = ContextoDiseno("Server=127.0.0.1,1;Database=TheBuryProjectDb_DesignTime;Connect Timeout=1;User Id=u;Password=p;TrustServerCertificate=True", null);
        var ex = Record.Exception(() => ctx.Database.OpenConnection());
        Assert.IsNotType<MigracionesNoAutorizadasException>(ex); // falla por servidor inaccesible, no por el guard
    }

    [Fact]
    public async Task Interceptor_BloqueaTambienLaAperturaAsincrona()
    {
        await using var ctx = ContextoDiseno("Server=127.0.0.1,1;Database=TheBuryProjectDb;Connect Timeout=1;User Id=u;Password=p;TrustServerCertificate=True", null);
        await Assert.ThrowsAsync<MigracionesNoAutorizadasException>(() => ctx.Database.OpenConnectionAsync());
    }
}
