using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

/// <summary>
/// A10 sobre SQL Server real (migraciones completas desde una base vacía, incluida la de A10): autorización y revocación de la instalación
/// con varios usuarios a la vez, atomicidad del cambio con su auditoría, la barrera de guardado y la apertura de la cobranza de lo ya otorgado
/// mientras otro usuario autoriza o revoca. Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL con catálogo «qa_fin_conc*».
/// </summary>
public sealed class InstalacionDolaresSqlServerFixture : IAsyncLifetime
{
    public string? Cadena { get; private set; }

    public async Task InitializeAsync()
    {
        if (ConcEnv.SkipReason() != null) return;
        var b = new SqlConnectionStringBuilder(ConcEnv.ConnectionString!);
        b.InitialCatalog += "_instdolares";
        Cadena = b.ConnectionString;
        await using var ctx = Nuevo();
        await ctx.Database.EnsureDeletedAsync();
        await ctx.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (Cadena is null) return;
        await using var ctx = Nuevo();
        await ctx.Database.EnsureDeletedAsync();
    }

    public AppDbContext Nuevo() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Cadena!).Options);
}

public sealed class InstalacionDolaresSqlServerTests(InstalacionDolaresSqlServerFixture fx) : IClassFixture<InstalacionDolaresSqlServerFixture>
{
    private sealed class Entorno(string nombre) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = nombre;
        public string ApplicationName { get; set; } = "pruebas";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private sealed class Usuario(string nombre, bool superAdmin = true) : ICurrentUserService
    {
        public string GetUsername() => nombre;
        public string GetUserId() => nombre;
        public bool IsAuthenticated() => true;
        public string? GetEmail() => null;
        public bool IsInRole(string role) => superAdmin && role == Roles.SuperAdmin;
        public bool HasPermission(string modulo, string accion) => superAdmin;
        public string? GetIpAddress() => null;
    }

    // Cada «usuario» trabaja con su propio contexto y su propio servicio, como dos peticiones simultáneas.
    private (AppDbContext Ctx, InstalacionDolares Servicio) Sesion(string nombre, bool superAdmin = true)
    {
        var ctx = fx.Nuevo();
        var usuario = new Usuario(nombre, superAdmin);
        return (ctx, new InstalacionDolares(new Entorno("Production"), ctx, usuario, new SeguridadAuditoriaService(ctx, usuario, NullLogger<SeguridadAuditoriaService>.Instance)));
    }

    private async Task<EstadoAutorizacionDolares> EstadoAsync()
    {
        await using var ctx = fx.Nuevo();
        return await InstalacionDolares.LeerEstadoAsync(ctx);
    }

    private async Task<List<string>> AccionesAuditadasAsync()
    {
        await using var ctx = fx.Nuevo();
        return await ctx.SeguridadEventosAuditoria.AsNoTracking()
            .Where(e => e.Modulo == InstalacionDolares.ModuloAuditoria
                        && (e.Accion == InstalacionDolares.AccionAutorizar || e.Accion == InstalacionDolares.AccionRevocar))
            .OrderBy(e => e.Id).Select(e => e.Accion).ToListAsync();
    }

    private async Task RestablecerAsync()
    {
        await using var ctx = fx.Nuevo();
        await ctx.Database.ExecuteSqlRawAsync(
            "UPDATE ConfiguracionesMoneda SET InstalacionDolaresAutorizada = 0, InstalacionDolaresCambiadaPor = NULL, InstalacionDolaresCambiadaUtc = NULL, InstalacionDolaresPrimeraAutorizacionUtc = NULL");
        await ctx.Database.ExecuteSqlRawAsync(
            $"DELETE FROM SeguridadEventosAuditoria WHERE Modulo = '{InstalacionDolares.ModuloAuditoria}' AND Accion IN ('{InstalacionDolares.AccionAutorizar}','{InstalacionDolares.AccionRevocar}')");
    }

    private static async Task<(int Exitos, int Rechazos)> EjecutarEnParaleloAsync(params Func<Task>[] operaciones)
    {
        var inicio = new TaskCompletionSource();
        var tareas = operaciones.Select(async op =>
        {
            await inicio.Task;
            try { await op(); return true; }
            catch (InvalidOperationException) { return false; }   // «otro usuario modificó… al mismo tiempo»
        }).ToList();
        inicio.SetResult();
        var resultados = await Task.WhenAll(tareas);
        return (resultados.Count(r => r), resultados.Count(r => !r));
    }

    [SqlServerConcFact]
    public async Task DespuesDeMigrar_LaInstalacionEstaDesautorizadaPorDefecto()
    {
        await RestablecerAsync();
        var estado = await EstadoAsync();

        Assert.False(estado.Autorizada);
        Assert.Equal(EstadoAutorizacionDolares.Cerrada, estado);
        Assert.False(estado.PuedeTenerOperaciones);
        Assert.Null(estado.CambiadaPor);
        Assert.Null(estado.PrimeraAutorizacionUtc);
        await using var ctx = fx.Nuevo();
        Assert.Equal(ModoMonetario.Pesos, (await ctx.ConfiguracionesMoneda.AsNoTracking().SingleAsync()).Modo);
        Assert.Equal(ReglaInstalacionDolares.MotivoNoAutorizada,
            new CompuertaInstalacionDolares(new Entorno("Production")).MotivoDeBloqueo(ctx));
        Assert.Equal(ReglaInstalacionDolares.MotivoNoAutorizada,
            new CompuertaInstalacionDolares(new Entorno("Production")).MotivoDeBloqueoCobroCredito(ctx));
    }

    [SqlServerConcFact]
    public async Task AutorizarEnParalelo_DosUsuarios_QuedaAutorizadaUnaSolaVez_YCadaExitoTieneSuAuditoria()
    {
        await RestablecerAsync();
        var a = Sesion("super.a"); var b = Sesion("super.b");
        try
        {
            var (exitos, rechazos) = await EjecutarEnParaleloAsync(
                () => a.Servicio.AutorizarAsync("Autorización de prueba A", true),
                () => b.Servicio.AutorizarAsync("Autorización de prueba B", true));

            var estado = await EstadoAsync();
            var acciones = await AccionesAuditadasAsync();
            Assert.True(estado.Autorizada);
            Assert.NotNull(estado.PrimeraAutorizacionUtc);
            Assert.Equal(2, exitos + rechazos);
            Assert.True(exitos >= 1);
            // Auditoría y cambio se guardan juntos: tantos eventos como autorizaciones que realmente se aplicaron.
            Assert.Equal(exitos, acciones.Count(x => x == InstalacionDolares.AccionAutorizar));
        }
        finally { await a.Ctx.DisposeAsync(); await b.Ctx.DisposeAsync(); }
    }

    [SqlServerConcFact]
    public async Task AutorizarVsRevocar_ElEstadoFinalCoincideConElUltimoEventoAuditado_YLaPrimeraAutorizacionNoSePierde()
    {
        for (var vuelta = 0; vuelta < 5; vuelta++)
        {
            await RestablecerAsync();
            var inicial = Sesion("super.inicial");
            await inicial.Servicio.AutorizarAsync("Autorización inicial de la ronda", true);
            await inicial.Ctx.DisposeAsync();
            var primera = (await EstadoAsync()).PrimeraAutorizacionUtc;

            var a = Sesion("super.a"); var b = Sesion("super.b");
            try
            {
                var (exitos, _) = await EjecutarEnParaleloAsync(
                    () => a.Servicio.RevocarAsync("Revocación concurrente A", CancellationToken.None),
                    () => b.Servicio.AutorizarAsync("Autorización concurrente B", true));

                var estado = await EstadoAsync();
                var acciones = await AccionesAuditadasAsync();
                Assert.NotNull(estado.PrimeraAutorizacionUtc);
                Assert.Equal(primera, estado.PrimeraAutorizacionUtc);   // la fecha de la primera autorización no se reescribe
                // Coherencia: el estado persistido es el del último evento auditado (nunca un estado sin su evento).
                var esperada = acciones.Last() == InstalacionDolares.AccionAutorizar;
                Assert.Equal(esperada, estado.Autorizada);
                Assert.True(exitos >= 1);
            }
            finally { await a.Ctx.DisposeAsync(); await b.Ctx.DisposeAsync(); }
        }
    }

    [SqlServerConcFact]
    public async Task UnNoSuperAdmin_NoCambiaNada_NiConcurrenciaDeSuperAdmins()
    {
        await RestablecerAsync();
        var intruso = Sesion("vendedor", superAdmin: false);
        var admin = Sesion("super.a");
        try
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => intruso.Servicio.AutorizarAsync("Intento sin rol", true));
            await admin.Servicio.AutorizarAsync("Autorización legítima", true);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => intruso.Servicio.RevocarAsync("Intento sin rol"));

            Assert.True((await EstadoAsync()).Autorizada);
            Assert.Equal([InstalacionDolares.AccionAutorizar], await AccionesAuditadasAsync());
        }
        finally { await intruso.Ctx.DisposeAsync(); await admin.Ctx.DisposeAsync(); }
    }

    [SqlServerConcFact]
    public async Task LaBarreraDeGuardado_RechazaEscribirLosCamposDeAutorizacionPorOtroCamino()
    {
        await RestablecerAsync();
        await using var ctx = fx.Nuevo();
        var config = await ctx.ConfiguracionesMoneda.SingleAsync();
        config.InstalacionDolaresAutorizada = true;

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => ctx.SaveChangesAsync());
        Assert.False((await EstadoAsync()).Autorizada);
    }

    [SqlServerConcFact]
    public async Task Cobranza_DeLoYaOtorgado_NuncaSeCierraDespuesDeLaPrimeraAutorizacion_AunqueOtroUsuarioAutorice_Y_Revoque()
    {
        await RestablecerAsync();
        var primera = Sesion("super.primera");
        await primera.Servicio.AutorizarAsync("Primera autorización de la prueba", true);
        await primera.Ctx.DisposeAsync();

        using var parar = new CancellationTokenSource();
        var violaciones = new List<string>();
        var lecturas = 0;

        // Cajeros que cobran cuotas de créditos ya otorgados: leen la compuerta de cobranza en un bucle.
        async Task CobrarAsync()
        {
            var entorno = new Entorno("Production");
            while (!parar.IsCancellationRequested)
            {
                await using var ctx = fx.Nuevo();
                var cobro = new CompuertaInstalacionDolares(entorno).MotivoDeBloqueoCobroCredito(ctx);
                Interlocked.Increment(ref lecturas);
                if (cobro is not null)
                    lock (violaciones) violaciones.Add("cobranza cerrada: " + cobro);
            }
        }
        var cajeros = new[] { Task.Run(CobrarAsync), Task.Run(CobrarAsync), Task.Run(CobrarAsync) };

        // Un SuperAdmin alterna autorizar y revocar mientras se cobra.
        var admin = Sesion("super.alterna");
        try
        {
            for (var i = 0; i < 20; i++)
            {
                await admin.Servicio.RevocarAsync($"Revocación número {i + 1}");
                admin.Ctx.ChangeTracker.Clear();
                await admin.Servicio.AutorizarAsync($"Autorización número {i + 1}", true);
                admin.Ctx.ChangeTracker.Clear();
            }
            await admin.Servicio.RevocarAsync("Revocación final de la prueba");
        }
        finally
        {
            parar.Cancel();
            await Task.WhenAll(cajeros);
            await admin.Ctx.DisposeAsync();
        }

        Assert.True(lecturas > 0);
        Assert.Empty(violaciones);
        // Revocada al final: lo nuevo está cerrado y lo ya otorgado se sigue cobrando.
        await using var ctxFinal = fx.Nuevo();
        var compuerta = new CompuertaInstalacionDolares(new Entorno("Production"));
        Assert.Equal(ReglaInstalacionDolares.MotivoRevocada, compuerta.MotivoDeBloqueo(ctxFinal));
        Assert.Null(compuerta.MotivoDeBloqueoCobroCredito(ctxFinal));
    }

    [SqlServerConcFact]
    public async Task Cobranza_EnInstalacionNuncaAutorizada_SigueCerrada()
    {
        await RestablecerAsync();
        await using var ctx = fx.Nuevo();
        var compuerta = new CompuertaInstalacionDolares(new Entorno("Production"));

        Assert.Equal(ReglaInstalacionDolares.MotivoNoAutorizada, compuerta.MotivoDeBloqueoCobroCredito(ctx));
    }
}
