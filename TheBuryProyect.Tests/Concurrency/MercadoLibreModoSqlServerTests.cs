using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

/// <summary>
/// Control del modo real de Mercado Libre sobre SQL Server real (rowversion que rota en cada UPDATE, transacciones y ExecuteUpdate
/// verdaderos). Cada «usuario» trabaja con su propio contexto, su propio UserManager y su propio servicio, como dos peticiones
/// simultáneas. Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL con catálogo «qa_fin_conc*». Datos sintéticos;
/// nada llama a Mercado Libre.
/// </summary>
public sealed class MercadoLibreModoSqlServerFixture : IAsyncLifetime
{
    public string? Cadena { get; private set; }

    public async Task InitializeAsync()
    {
        if (ConcEnv.SkipReason() != null) return;
        var b = new SqlConnectionStringBuilder(ConcEnv.ConnectionString!);
        b.InitialCatalog += "_mlmodo";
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

    public AppDbContext Nuevo() => new(Opciones());

    public DbContextOptions<AppDbContext> Opciones() => new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Cadena!).Options;
}

public sealed class MercadoLibreModoSqlServerTests(MercadoLibreModoSqlServerFixture fx) : IClassFixture<MercadoLibreModoSqlServerFixture>
{
    private const string Clave = "Clave-QA-sintetica-1";
    private const long MeliUserId = 990000789;

    private sealed class Fabrica(DbContextOptions<AppDbContext> opciones) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(opciones);
    }

    private sealed class Usuario(string id, string nombre) : ICurrentUserService
    {
        public string GetUsername() => nombre;
        public string GetUserId() => id;
        public bool IsAuthenticated() => true;
        public string? GetEmail() => null;
        public bool IsInRole(string role) => false;
        public bool HasPermission(string modulo, string accion) => modulo == "mercadolibre" && accion is "realmode" or "config";
        public string? GetIpAddress() => "127.0.0.1";
    }

    private sealed class SinNotificaciones : INotificacionService
    {
        public Task CrearNotificacionParaRolAsync(string rol, TipoNotificacion tipo, string titulo, string mensaje,
            string? url = null, PrioridadNotificacion prioridad = PrioridadNotificacion.Media) => Task.CompletedTask;
        public Task<Notificacion> CrearNotificacionAsync(CrearNotificacionViewModel model) => throw new NotSupportedException();
        public Task CrearNotificacionParaUsuarioAsync(string usuario, TipoNotificacion tipo, string titulo, string mensaje, string? url = null, PrioridadNotificacion prioridad = PrioridadNotificacion.Media) => throw new NotSupportedException();
        public Task<List<NotificacionViewModel>> ObtenerNotificacionesUsuarioAsync(string usuario, bool soloNoLeidas = false, int limite = 50) => throw new NotSupportedException();
        public Task<int> ObtenerCantidadNoLeidasAsync(string usuario) => throw new NotSupportedException();
        public Task<Notificacion?> ObtenerNotificacionPorIdAsync(int id) => throw new NotSupportedException();
        public Task MarcarComoLeidaAsync(int notificacionId, string usuario, byte[]? rowVersion = null) => throw new NotSupportedException();
        public Task MarcarTodasComoLeidasAsync(string usuario) => throw new NotSupportedException();
        public Task EliminarNotificacionAsync(int id, string usuario, byte[]? rowVersion = null) => throw new NotSupportedException();
        public Task LimpiarNotificacionesAntiguasAsync(int diasAntiguedad = 30) => throw new NotSupportedException();
        public Task<ListaNotificacionesViewModel> ObtenerResumenNotificacionesAsync(string usuario) => throw new NotSupportedException();
    }

    private sealed record Sesion(AppDbContext Ctx, MercadoLibreModoService Servicio, UserManager<ApplicationUser> Usuarios) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Usuarios.Dispose();
            await Ctx.DisposeAsync();
        }
    }

    private static UserManager<ApplicationUser> Usuarios(AppDbContext ctx)
    {
        var identidad = new IdentityOptions();
        identidad.Lockout.MaxFailedAccessAttempts = 5;
        identidad.Lockout.AllowedForNewUsers = true;
        return new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser>(ctx), Options.Create(identidad), new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(), Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
    }

    private MercadoLibreConfiguracionService Configuracion() =>
        new(new Fabrica(fx.Opciones()), NullLogger<MercadoLibreConfiguracionService>.Instance);

    private Sesion Abrir(string userId, string nombre)
    {
        var ctx = fx.Nuevo();
        var usuario = new Usuario(userId, nombre);
        var usuarios = Usuarios(ctx);
        var servicio = new MercadoLibreModoService(
            ctx, Configuracion(), usuario, new SeguridadAuditoriaService(ctx, usuario, NullLogger<SeguridadAuditoriaService>.Instance),
            new SinNotificaciones(), usuarios,
            Options.Create(new MercadoLibreOptions { ClientId = "cliente-qa", ClientSecret = "secreto-qa", RedirectUri = "https://qa.invalid/cb" }),
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["MercadoLibre:Webhook:Enabled"] = "true" }).Build(),
            NullLogger<MercadoLibreModoService>.Instance);
        return new Sesion(ctx, servicio, usuarios);
    }

    /// <summary>Base limpia: una cuenta sintética lista para activar, la configuración en simulación y dos usuarios con contraseña.</summary>
    private async Task<(string A, string B)> RestablecerAsync()
    {
        await using (var ctx = fx.Nuevo())
        {
            await ctx.MercadoLibreSyncLogs.ExecuteDeleteAsync();
            await ctx.SeguridadEventosAuditoria.Where(e => e.Modulo == "mercadolibre").ExecuteDeleteAsync();
            await ctx.MercadoLibreConfiguraciones.ExecuteDeleteAsync();
            await ctx.MercadoLibreWebhookEvents.ExecuteDeleteAsync();
            await ctx.MercadoLibreAccounts.IgnoreQueryFilters().ExecuteDeleteAsync();
            ctx.MercadoLibreAccounts.Add(new MercadoLibreAccount
            {
                MeliUserId = MeliUserId, Nickname = "TIENDA_QA_SQL", SiteId = "MLA",
                AccessTokenEncrypted = "token-sintetico", RefreshTokenEncrypted = "refresh-sintetico",
                AccessTokenExpiresAtUtc = DateTime.UtcNow.AddHours(5), Activa = true,
                UltimaPruebaConexionUtc = DateTime.UtcNow.AddMinutes(-5), UltimaPruebaConexionOk = true
            });
            ctx.MercadoLibreWebhookEvents.Add(new MercadoLibreWebhookEvent
            {
                Topic = "orders_v2", Resource = "/orders/1", MeliUserId = MeliUserId, RawBody = "{}", RecibidoUtc = DateTime.UtcNow.AddDays(-1), Procesado = true
            });
            await ctx.SaveChangesAsync();
        }
        await Configuracion().GetAsync();

        return (await UsuarioAsync("modo.a"), await UsuarioAsync("modo.b"));
    }

    private async Task<string> UsuarioAsync(string nombre)
    {
        await using var ctx = fx.Nuevo();
        using var usuarios = Usuarios(ctx);
        var existente = await usuarios.FindByNameAsync(nombre);
        if (existente is not null)
        {
            await usuarios.SetLockoutEndDateAsync(existente, null);
            await usuarios.ResetAccessFailedCountAsync(existente);
            return existente.Id;
        }
        var usuario = new ApplicationUser { UserName = nombre, Email = $"{nombre}@qa.invalid", EmailConfirmed = true, Activo = true };
        Assert.True((await usuarios.CreateAsync(usuario, Clave)).Succeeded);
        return usuario.Id;
    }

    private static ActivarModoRealViewModel Solicitud(MercadoLibreModoRealViewModel vista) => new()
    {
        Motivo = "Prueba de concurrencia sintética",
        Confirmacion = "MODO REAL",
        Contrasena = Clave,
        DeclaraRespaldo = true, DeclaraAutorizacion = true, DeclaraLectura = true, DeclaraWebhook = true,
        AdvertenciasLeidas = vista.Advertencias.Select(a => a.Codigo).ToList(),
        RowVersion = vista.RowVersion
    };

    private async Task<(bool ModoSimulacion, decimal? Margen, List<string> Eventos, int Lineas)> EstadoAsync()
    {
        await using var ctx = fx.Nuevo();
        var config = await ctx.MercadoLibreConfiguraciones.AsNoTracking().OrderBy(c => c.Id).FirstAsync();
        var eventos = await ctx.SeguridadEventosAuditoria.AsNoTracking()
            .Where(e => e.Modulo == "mercadolibre" && (e.Accion == MercadoLibreModoService.AccionActivar || e.Accion == MercadoLibreModoService.AccionVolver))
            .OrderBy(e => e.Id).Select(e => e.Accion).ToListAsync();
        var lineas = await ctx.MercadoLibreSyncLogs.AsNoTracking().CountAsync(l => l.Operacion == MercadoLibreModoService.OperacionCambioModo);
        return (config.ModoSimulacion, config.MargenMinimoPorcentaje, eventos, lineas);
    }

    private static async Task<T[]> EnParaleloAsync<T>(params Func<Task<T>>[] operaciones)
    {
        var inicio = new TaskCompletionSource();
        var tareas = operaciones.Select(async op => { await inicio.Task; return await op(); }).ToList();
        inicio.SetResult();
        return await Task.WhenAll(tareas);
    }

    [SqlServerConcFact]
    public async Task DosActivacionesConLaMismaVistaPrevia_SoloUnaCambiaElModoYSeAuditaUnaVez()
    {
        var (a, b) = await RestablecerAsync();
        await using var sa = Abrir(a, "modo.a");
        await using var sb = Abrir(b, "modo.b");
        var vista = await sa.Servicio.ObtenerVistaPreviaAsync();

        var resultados = await EnParaleloAsync(
            () => sa.Servicio.ActivarModoRealAsync(Solicitud(vista)),
            () => sb.Servicio.ActivarModoRealAsync(Solicitud(vista)));

        Assert.Single(resultados, r => r.Cambio);
        var estado = await EstadoAsync();
        Assert.False(estado.ModoSimulacion);
        Assert.Equal(new[] { MercadoLibreModoService.AccionActivar }, estado.Eventos);
        Assert.Equal(1, estado.Lineas);
    }

    [SqlServerConcFact]
    public async Task DosVueltasASimulacionALaVez_SoloUnaSeAplicaYSeAuditaUnaVez()
    {
        var (a, b) = await RestablecerAsync();
        await using (var activar = Abrir(a, "modo.a"))
            Assert.True((await activar.Servicio.ActivarModoRealAsync(Solicitud(await activar.Servicio.ObtenerVistaPreviaAsync()))).Cambio);

        await using var sa = Abrir(a, "modo.a");
        await using var sb = Abrir(b, "modo.b");
        var resultados = await EnParaleloAsync(
            () => sa.Servicio.VolverASimulacionAsync("Botón de pánico A"),
            () => sb.Servicio.VolverASimulacionAsync("Botón de pánico B"));

        Assert.All(resultados, r => Assert.True(r.Exitoso));
        Assert.Single(resultados, r => r.Cambio);
        var estado = await EstadoAsync();
        Assert.True(estado.ModoSimulacion);
        Assert.Equal(new[] { MercadoLibreModoService.AccionActivar, MercadoLibreModoService.AccionVolver }, estado.Eventos);
        Assert.Equal(2, estado.Lineas);
    }

    [SqlServerConcFact]
    public async Task ActivarYVolverALaVez_ElModoFinalCoincideConElUltimoEventoAuditado()
    {
        var (a, b) = await RestablecerAsync();
        await using var sa = Abrir(a, "modo.a");
        await using var sb = Abrir(b, "modo.b");
        var vista = await sa.Servicio.ObtenerVistaPreviaAsync();

        var resultados = await EnParaleloAsync(
            () => sa.Servicio.ActivarModoRealAsync(Solicitud(vista)),
            () => sb.Servicio.VolverASimulacionAsync("Vuelta simultánea"));

        Assert.True(resultados[0].Cambio, resultados[0].Mensaje);   // nadie más tocó la versión: activar siempre entra
        var estado = await EstadoAsync();
        // Volver entra solo si llegó después de la activación; si llegó antes, no había nada que revertir. Sin estados intermedios.
        var esperado = resultados[1].Cambio
            ? new[] { MercadoLibreModoService.AccionActivar, MercadoLibreModoService.AccionVolver }
            : new[] { MercadoLibreModoService.AccionActivar };
        Assert.Equal(esperado, estado.Eventos);
        Assert.Equal(resultados[1].Cambio, estado.ModoSimulacion);
        Assert.Equal(esperado.Length, estado.Lineas);
    }

    [SqlServerConcFact]
    public async Task ActivarYGuardarConLaMismaVersion_GanaUnoYElOtroNoPisaNada()
    {
        var (a, _) = await RestablecerAsync();
        var configuracion = Configuracion();
        var formulario = await configuracion.GetViewModelAsync();
        formulario.MargenMinimoPorcentaje = 12m;
        await using var sa = Abrir(a, "modo.a");
        var vista = await sa.Servicio.ObtenerVistaPreviaAsync();
        Assert.Equal(formulario.RowVersion, vista.RowVersion);

        var resultados = await EnParaleloAsync(
            async () => (await sa.Servicio.ActivarModoRealAsync(Solicitud(vista))).Cambio,
            async () =>
            {
                try { await configuracion.GuardarAsync(formulario, "otro.usuario"); return true; }
                catch (InvalidOperationException ex) when (ex.Message == MercadoLibreConfiguracionService.MensajeConcurrenciaGuardar) { return false; }
            });

        Assert.Single(resultados, r => r);
        var estado = await EstadoAsync();
        if (resultados[0])
        {
            Assert.False(estado.ModoSimulacion);
            Assert.Null(estado.Margen);
            Assert.Equal(new[] { MercadoLibreModoService.AccionActivar }, estado.Eventos);
        }
        else
        {
            Assert.True(estado.ModoSimulacion);
            Assert.Equal(12m, estado.Margen);
            Assert.Empty(estado.Eventos);
        }
    }

    [SqlServerConcFact]
    public async Task VolverYGuardarConUnFormularioViejo_VolverSiempreEntraYGuardarNoRestituyeElModoReal()
    {
        var (a, b) = await RestablecerAsync();
        await using (var activar = Abrir(a, "modo.a"))
            Assert.True((await activar.Servicio.ActivarModoRealAsync(Solicitud(await activar.Servicio.ObtenerVistaPreviaAsync()))).Cambio);
        var configuracion = Configuracion();
        var formulario = await configuracion.GetViewModelAsync();   // abierto en modo real
        formulario.MargenMinimoPorcentaje = 8m;
        await using var sb = Abrir(b, "modo.b");

        var resultados = await EnParaleloAsync(
            async () => (await sb.Servicio.VolverASimulacionAsync("Pánico con un formulario abierto")).Cambio,
            async () =>
            {
                try { await configuracion.GuardarAsync(formulario, "otro.usuario"); return true; }
                catch (InvalidOperationException ex) when (ex.Message == MercadoLibreConfiguracionService.MensajeConcurrenciaGuardar) { return false; }
            });

        Assert.True(resultados[0]);
        var estado = await EstadoAsync();
        Assert.True(estado.ModoSimulacion);
        Assert.Equal(resultados[1] ? 8m : null, estado.Margen);
        Assert.Equal(new[] { MercadoLibreModoService.AccionActivar, MercadoLibreModoService.AccionVolver }, estado.Eventos);
    }
}
