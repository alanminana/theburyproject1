using System.Diagnostics;
using System.Net;
using System.Text;
using Microsoft.Data.SqlClient;
using Xunit;

namespace TheBuryProject.Tests.Integration;

// ---------------------------------------------------------------------------------------------
// Compatibilidad de esquema con la aplicación como proceso real en Production contra SQL Server, usando un login SIN DDL
// (db_datareader + db_datawriter, igual que docker/db-init) para la app y uno con db_ddladmin para --migrate.
//
// NO corre por defecto: requiere QA_ARRANQUE_SQL (credenciales de administración a un SQL Server DESCARTABLE en loopback, el mismo
// contrato que ArranqueProductionSinBaseTests). Crea una base T2Esq_* y dos logins, y los borra al final. Nunca toca TheBuryProjectDb.
// ---------------------------------------------------------------------------------------------

[Collection("HttpIntegration.4")]
public class CompatibilidadEsquemaSqlServerTests : IAsyncLifetime
{
    private const string Clave = "Qa#Esquema-Strong9";
    private const string Futura = "29990101000000_MigracionDeUnaVersionPosterior";
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(90);

    private readonly string _sufijo = Guid.NewGuid().ToString("N")[..8];
    private bool _habilitado;
    private string Base => "T2Esq_arranque_" + _sufijo;
    private string LoginApp => "t2esq_app_" + _sufijo;
    private string LoginMig => "t2esq_mig_" + _sufijo;

    public async Task InitializeAsync()
    {
        _habilitado = ArranqueSqlEnv.SkipReason() == null;
        if (!_habilitado) return;
        await SqlAsync("master", $"CREATE DATABASE [{Base}];");
        await SqlAsync("master", $"CREATE LOGIN [{LoginApp}] WITH PASSWORD = N'{Clave}', CHECK_POLICY = OFF; CREATE LOGIN [{LoginMig}] WITH PASSWORD = N'{Clave}', CHECK_POLICY = OFF;");
        await SqlAsync(Base, $"""
            CREATE USER [{LoginApp}] FOR LOGIN [{LoginApp}]; CREATE USER [{LoginMig}] FOR LOGIN [{LoginMig}];
            ALTER ROLE db_datareader ADD MEMBER [{LoginApp}]; ALTER ROLE db_datawriter ADD MEMBER [{LoginApp}];
            ALTER ROLE db_datareader ADD MEMBER [{LoginMig}]; ALTER ROLE db_datawriter ADD MEMBER [{LoginMig}]; ALTER ROLE db_ddladmin ADD MEMBER [{LoginMig}];
            """);
    }

    public async Task DisposeAsync()
    {
        if (!_habilitado) return;
        SqlConnection.ClearAllPools();
        await SqlAsync("master", $"""
            IF DB_ID(N'{Base}') IS NOT NULL BEGIN ALTER DATABASE [{Base}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{Base}]; END;
            IF SUSER_ID(N'{LoginApp}') IS NOT NULL DROP LOGIN [{LoginApp}];
            IF SUSER_ID(N'{LoginMig}') IS NOT NULL DROP LOGIN [{LoginMig}];
            """);
    }

    [ArranqueSqlFact]
    public async Task Production_CicloCompleto_MigrarAtenderBloquearRecuperarYTolerar()
    {
        // 1. Base vacía: la app (sin migrar) queda viva pero no lista.
        await using (var app = Iniciar(LoginApp, inicializar: false))
        {
            await app.EsperarAsync("/health/live", HttpStatusCode.OK);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, await app.EstadoAsync("/health/ready"));
            Assert.Equal(HttpStatusCode.ServiceUnavailable, await app.EstadoAsync("/Identity/Account/Login"));

            // 2. --migrate con la app viva: se recupera sola, sin reiniciar.
            var (codigo, salida) = await MigrarAsync();
            Assert.True(codigo == 0, salida);
            await app.EsperarAsync("/health/ready", HttpStatusCode.OK);
            Assert.Equal(HttpStatusCode.OK, await app.EstadoAsync("/Identity/Account/Login"));
            Assert.Contains("ESQUEMA INCOMPATIBLE", app.Salida());
        }

        // El login de la app no tiene DDL.
        await Assert.ThrowsAsync<SqlException>(() => SqlAsync(Base, "CREATE TABLE dbo.T2NoDebe (Id int);", LoginApp));

        // 3. Migración pendiente (historial incompleto): no atiende y no expone nombres.
        var ultima = (string)(await EscalarAsync("SELECT MAX(MigrationId) FROM __EFMigrationsHistory"))!;
        await SqlAsync(Base, $"DELETE FROM __EFMigrationsHistory WHERE MigrationId = N'{ultima}';");
        await using (var app = Iniciar(LoginApp, inicializar: false))
        {
            await app.EsperarAsync("/health/live", HttpStatusCode.OK);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, await app.EstadoAsync("/health/ready"));
            var (_, cuerpo) = await app.GetAsync("/Identity/Account/Login");
            Assert.DoesNotContain(ultima, cuerpo);
            Assert.DoesNotContain(Base, cuerpo);

            await SqlAsync(Base, $"INSERT INTO __EFMigrationsHistory VALUES (N'{ultima}', N'10.0.0');");
            await app.EsperarAsync("/health/ready", HttpStatusCode.OK);
        }

        // 4. Base más nueva que el código: bloquea con y sin InitializeOnStartup, no siembra, y --migrate falla.
        await SqlAsync(Base, $"INSERT INTO __EFMigrationsHistory VALUES (N'{Futura}', N'10.0.0');");
        await SqlAsync(Base, "DELETE FROM AspNetUserRoles; DELETE FROM AspNetUsers;");
        await using (var app = Iniciar(LoginMig, inicializar: true))
        {
            await app.EsperarAsync("/health/live", HttpStatusCode.OK);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, await app.EstadoAsync("/health/ready"));
            Assert.Contains(Futura, app.Salida());
        }
        Assert.Equal(0, (int)(await EscalarAsync("SELECT COUNT(*) FROM AspNetUsers"))!);
        var (fallo, salidaFallo) = await MigrarAsync();
        Assert.True(fallo == 1, salidaFallo);

        // 5. Tolerancia explícita (rollback de imagen): atiende.
        await using (var app = Iniciar(LoginApp, inicializar: false, tolerar: Futura))
            await app.EsperarAsync("/health/ready", HttpStatusCode.OK);
    }

    [ArranqueSqlFact]
    public async Task Production_BaseFueraDeLineaAlArrancar_SeRecuperaSola()
    {
        var (codigo, salida) = await MigrarAsync();
        Assert.True(codigo == 0, salida);
        SqlConnection.ClearAllPools();
        await SqlAsync("master", $"ALTER DATABASE [{Base}] SET OFFLINE WITH ROLLBACK IMMEDIATE;");
        try
        {
            await using var app = Iniciar(LoginApp, inicializar: false);
            await app.EsperarAsync("/health/live", HttpStatusCode.OK);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, await app.EstadoAsync("/health/ready"));

            await SqlAsync("master", $"ALTER DATABASE [{Base}] SET ONLINE;");
            await app.EsperarAsync("/health/ready", HttpStatusCode.OK);
        }
        finally
        {
            await SqlAsync("master", $"ALTER DATABASE [{Base}] SET ONLINE;");
        }
    }

    private async Task<(int Codigo, string Salida)> MigrarAsync()
    {
        await using var proceso = Iniciar(LoginMig, inicializar: false, argumento: "--migrate");
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        await proceso.Proceso.WaitForExitAsync(cts.Token);
        return (proceso.Proceso.ExitCode, proceso.Salida());
    }

    private AppEnProceso Iniciar(string login, bool inicializar, string? tolerar = null, string? argumento = null)
    {
        var dll = Path.Combine(Path.GetDirectoryName(typeof(Program).Assembly.Location)!, "TheBuryProyect.dll");
        var basis = new SqlConnectionStringBuilder(ArranqueSqlEnv.ConnectionString)
        { InitialCatalog = Base, ConnectTimeout = 5, IntegratedSecurity = false };
        basis.Remove("User ID");
        basis.Remove("Password");

        var puerto = PuertoLibre();
        var psi = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(dll)!,
        };
        psi.ArgumentList.Add(dll);
        if (argumento != null) psi.ArgumentList.Add(argumento);
        psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        psi.Environment["ASPNETCORE_URLS"] = $"http://127.0.0.1:{puerto}";
        psi.Environment["ConnectionStrings__DefaultConnection"] = basis.ConnectionString;
        psi.Environment["ErpDb__User"] = login;
        psi.Environment["ErpDb__Password"] = Clave;
        psi.Environment["Admin__Email"] = "t2esq@example.invalid";
        psi.Environment["Admin__Password"] = "Prueba#Admin-Esquema9";
        psi.Environment["Database__InitializeOnStartup"] = inicializar ? "true" : "false";
        if (tolerar != null) psi.Environment["Database__MigracionesPosterioresToleradas"] = tolerar;

        var buffer = new StringBuilder();
        var p = new Process { StartInfo = psi };
        p.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (buffer) buffer.AppendLine(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (buffer) buffer.AppendLine(e.Data); };
        Assert.True(p.Start());
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        return new AppEnProceso(p, puerto, () => { lock (buffer) return buffer.ToString(); });
    }

    private sealed class AppEnProceso(Process proceso, int puerto, Func<string> salida) : IAsyncDisposable
    {
        private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false })
        { BaseAddress = new Uri($"http://127.0.0.1:{puerto}"), Timeout = TimeSpan.FromSeconds(20) };

        public Process Proceso => proceso;
        public string Salida() => salida();

        public async Task<(HttpStatusCode Estado, string Cuerpo)> GetAsync(string url)
        {
            using var r = await _http.GetAsync(url);
            return (r.StatusCode, await r.Content.ReadAsStringAsync());
        }

        public async Task<HttpStatusCode> EstadoAsync(string url) => (await GetAsync(url)).Estado;

        public async Task EsperarAsync(string url, HttpStatusCode esperado)
        {
            var fin = DateTime.UtcNow + Limite;
            HttpStatusCode? ultimo = null;
            while (DateTime.UtcNow < fin && !proceso.HasExited)
            {
                try
                {
                    ultimo = await EstadoAsync(url);
                    if (ultimo == esperado) return;
                }
                catch (HttpRequestException) { }
                catch (TaskCanceledException) { }
                await Task.Delay(500);
            }
            Assert.Fail($"{url}: esperado {esperado}, último {ultimo}, terminó={proceso.HasExited}.\n{Salida()}");
        }

        public async ValueTask DisposeAsync()
        {
            _http.Dispose();
            if (!proceso.HasExited)
            {
                proceso.Kill(entireProcessTree: true);
                await proceso.WaitForExitAsync();
            }
            proceso.Dispose();
        }
    }

    private static int PuertoLibre()
    {
        var l = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var puerto = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return puerto;
    }

    private SqlConnection Conexion(string catalogo, string? login = null)
    {
        var csb = new SqlConnectionStringBuilder(ArranqueSqlEnv.ConnectionString) { InitialCatalog = catalogo };
        if (login != null) { csb.UserID = login; csb.Password = Clave; csb.IntegratedSecurity = false; csb.Pooling = false; }
        return new SqlConnection(csb.ConnectionString);
    }

    private async Task SqlAsync(string catalogo, string sql, string? login = null)
    {
        await using var c = Conexion(catalogo, login);
        await c.OpenAsync();
        await using var cmd = new SqlCommand(sql, c) { CommandTimeout = 120 };
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task<object?> EscalarAsync(string sql)
    {
        await using var c = Conexion(Base);
        await c.OpenAsync();
        await using var cmd = new SqlCommand(sql, c);
        return await cmd.ExecuteScalarAsync();
    }
}
