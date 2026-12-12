using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Data.Esquema;
using Xunit;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Sin paralelismo: en .NET 10 <c>BackgroundService.StartAsync</c> encola todo <c>ExecuteAsync</c> en el pool de hilos, y detenerlo
/// espera a que un worker tome ese trabajo aunque ya esté cancelado. Con el pool ocupado por otras pruebas, las esperas de estas
/// pruebas vencían sin que hubiera un defecto (runner Windows).
/// </summary>
[CollectionDefinition(nameof(CompatibilidadEsquemaTests), DisableParallelization = true)]
[Collection(nameof(CompatibilidadEsquemaTests))]
public class CompatibilidadEsquemaTests : IDisposable
{
    private const string Futura = "29990101000000_MigracionDeUnaVersionPosterior";

    private readonly SqliteConnection _conexion = new("Filename=:memory:");
    private readonly AppDbContext _context;
    private readonly List<string> _conocidas;

    public CompatibilidadEsquemaTests()
    {
        _conexion.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options);
        _conocidas = _context.Database.GetMigrations().ToList();
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    private void SembrarHistorial(IEnumerable<string> ids)
    {
        using var cmd = _conexion.CreateCommand();
        cmd.CommandText = "CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\" (\"MigrationId\" TEXT PRIMARY KEY, \"ProductVersion\" TEXT NOT NULL)";
        cmd.ExecuteNonQuery();
        foreach (var id in ids)
        {
            cmd.CommandText = $"INSERT INTO \"__EFMigrationsHistory\" VALUES ('{id}', '10.0.0')";
            cmd.ExecuteNonQuery();
        }
    }

    private Task<ResultadoEsquema> Verificar(params string[] toleradas) => VerificadorEsquema.VerificarAsync(_context, toleradas);

    [Fact]
    public async Task HistorialAlDia_EsCompatible()
    {
        SembrarHistorial(_conocidas);

        var r = await Verificar();

        Assert.True(r.EsCompatible, r.Describir());
    }

    [Fact]
    public async Task SinHistorial_NoEsCompatible()
    {
        var r = await Verificar();

        Assert.True(r.Verificado);
        Assert.False(r.TieneHistorial);
        Assert.False(r.EsCompatible);
    }

    [Fact]
    public async Task PendientesYDesconocidas_SeInformanPorSeparado()
    {
        SembrarHistorial(_conocidas.SkipLast(2).Append(Futura));

        var r = await Verificar();

        Assert.Equal(_conocidas.TakeLast(2), r.Pendientes);
        Assert.Equal([Futura], r.Desconocidas);
        Assert.False(r.EsCompatible);
    }

    [Fact]
    public async Task Desconocida_SoloSeToleraSiSeNombraExactamente()
    {
        SembrarHistorial(_conocidas.Append(Futura));

        Assert.False((await Verificar()).EsCompatible);
        Assert.False((await Verificar("29990101000000")).EsCompatible);
        var tolerada = await Verificar(Futura);
        Assert.True(tolerada.EsCompatible);
        Assert.Equal([Futura], tolerada.Toleradas);
    }

    [Fact]
    public async Task Tolerancia_NuncaCubreUnaPendiente()
    {
        SembrarHistorial(_conocidas.SkipLast(1));

        var r = await Verificar(_conocidas[^1]);

        Assert.False(r.EsCompatible);
        Assert.Equal([_conocidas[^1]], r.Pendientes);
    }

    [Fact]
    public async Task BaseInaccesible_NoSeVerificaNiSeDaPorCompatible()
    {
        await using var conexion = new SqliteConnection($"DataSource={Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "no.db")};Mode=ReadOnly");
        await using var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conexion).Options);

        var r = await VerificadorEsquema.VerificarAsync(context, []);

        Assert.False(r.Verificado);
        Assert.False(r.EsCompatible);
        Assert.NotNull(r.Error);
    }

    [Fact]
    public async Task AntesDeMigrar_BaseExistenteConHistorialIlegible_NoPermiteDdl()
    {
        using (var cmd = _conexion.CreateCommand())
        {
            cmd.CommandText = "CREATE TABLE \"__EFMigrationsHistory\" (\"Otra\" TEXT)";
            cmd.ExecuteNonQuery();
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => VerificadorEsquema.VerificarAntesDeMigrarAsync(_context, []));
    }

    [Fact]
    public void Estado_SeRecupera_YDespuesQuedaCompatibleHastaReiniciar()
    {
        var estado = new EstadoEsquema();

        estado.Registrar(ResultadoEsquema.NoVerificable(new InvalidOperationException("caida")), NullLogger.Instance);
        Assert.False(estado.EsCompatible);

        estado.Registrar(new ResultadoEsquema(true, true, [], [], []), NullLogger.Instance);
        Assert.True(estado.EsCompatible);

        // Durante un deploy la base queda más nueva mientras esta instancia sigue atendiendo.
        estado.Registrar(new ResultadoEsquema(true, true, [], [Futura], []), NullLogger.Instance);
        Assert.True(estado.EsCompatible);
    }

    private sealed class Servicio : BackgroundService
    {
        public static int Instancias;
        public static readonly TaskCompletionSource Iniciado = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Servicio() => Interlocked.Increment(ref Instancias);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            Iniciado.TrySetResult();
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
    }

    private sealed class ServicioQueFalla : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Yield();
            throw new InvalidOperationException("falla del servicio");
        }
    }

    [Fact]
    public async Task ServicioDeFondo_NoSeConstruyeNiArrancaHastaQueElEsquemaEsCompatible()
    {
        var estado = new EstadoEsquema();
        using var sp = new ServiceCollection().BuildServiceProvider();
        using var envoltorio = new HostedServiceCondicionado<Servicio>(sp, estado);

        await envoltorio.StartAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5)); // no bloquea el arranque
        await Task.Delay(100);
        Assert.Equal(0, Servicio.Instancias);

        estado.Registrar(new ResultadoEsquema(true, true, [], [], []), NullLogger.Instance);
        await Servicio.Iniciado.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await envoltorio.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task ServicioDeFondo_SePuedeDetenerSinHaberArrancado()
    {
        using var sp = new ServiceCollection().BuildServiceProvider();
        using var envoltorio = new HostedServiceCondicionado<ServicioQueFalla>(sp, new EstadoEsquema());

        await envoltorio.StartAsync(CancellationToken.None);

        await envoltorio.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task ServicioDeFondo_UnaExcepcionSigueLlegandoAlHost()
    {
        using var sp = new ServiceCollection().BuildServiceProvider();
        using var envoltorio = new HostedServiceCondicionado<ServicioQueFalla>(sp, new EstadoEsquema(compatibleDeEntrada: true));

        await envoltorio.StartAsync(CancellationToken.None);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => envoltorio.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal("falla del servicio", ex.Message);
    }

    [Fact]
    public void Registro_CondicionaLosPropios_YRechazaLosQueQuedarianSinCondicionar()
    {
        var services = new ServiceCollection();
        services.AddHostedService<TheBuryProject.Services.MoraBackgroundService>();
        services.AddHostedService<MonitorEsquemaHostedService>();

        services.CondicionarHostedServicesAlEsquema();

        Assert.Equal(
            [typeof(HostedServiceCondicionado<TheBuryProject.Services.MoraBackgroundService>), typeof(MonitorEsquemaHostedService)],
            services.Select(d => d.ImplementationType));
    }
}
