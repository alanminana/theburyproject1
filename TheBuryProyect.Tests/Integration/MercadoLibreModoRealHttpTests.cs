using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Control del modo real de Mercado Libre por el pipeline HTTP completo (permisos, antiforgery, vistas). La API de Mercado Libre está
/// reemplazada por un manejador que registra y rechaza todo pedido: ver la vista previa, activar y volver a simulación no deben llamarla
/// nunca. Datos sintéticos; nada sale de la máquina.
/// </summary>
[Collection("HttpIntegration.1")]
public class MercadoLibreModoRealHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string Clave = "Test123!";
    private const long MeliUserId = 990000456;

    /// <summary>Cualquier pedido a la API de Mercado Libre queda registrado y falla: la prueba lo exige vacío.</summary>
    private sealed class ApiProhibida : HttpMessageHandler
    {
        public List<string> Pedidos { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            lock (Pedidos) Pedidos.Add($"{request.Method} {request.RequestUri}");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        }
    }

    private readonly ApiProhibida _api = new();
    private readonly string _sfx = Guid.NewGuid().ToString("N")[..8];
    private WebApplicationFactory<Program> _app = null!;

    public async Task InitializeAsync()
    {
        await factory.SeedTestUserAsync();
        _app = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("MercadoLibre:ClientId", "cliente-sintetico");
            b.UseSetting("MercadoLibre:ClientSecret", "secreto-sintetico");
            b.UseSetting("MercadoLibre:RedirectUri", "https://erp.example.invalid/MercadoLibre/OAuthCallback");
            b.ConfigureTestServices(s => s.AddHttpClient<IMercadoLibreApiClient, MercadoLibreApiClient>().ConfigurePrimaryHttpMessageHandler(() => _api));
        });

        using var scope = _app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await RolesPermisosSeeder.SeedAsync(context, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());

        if (!await context.MercadoLibreAccounts.AnyAsync(a => a.MeliUserId == MeliUserId))
        {
            context.MercadoLibreAccounts.Add(new MercadoLibreAccount
            {
                MeliUserId = MeliUserId, Nickname = "TIENDA_SINTETICA", SiteId = "MLA",
                AccessTokenEncrypted = "token-sintetico-no-descifrable", RefreshTokenEncrypted = "refresh-sintetico-no-descifrable",
                AccessTokenExpiresAtUtc = DateTime.UtcNow.AddHours(5), Activa = true
            });
            await context.SaveChangesAsync();
        }

        // Cada prueba arranca en simulación con la prueba de conexión vigente (preparación del escenario, fuera del código productivo).
        await context.MercadoLibreConfiguraciones.ExecuteUpdateAsync(s => s.SetProperty(c => c.ModoSimulacion, true));
        await context.MercadoLibreAccounts.Where(a => a.MeliUserId == MeliUserId).ExecuteUpdateAsync(s => s
            .SetProperty(a => a.Activa, true)
            .SetProperty(a => a.UltimaPruebaConexionUtc, DateTime.UtcNow.AddMinutes(-5))
            .SetProperty(a => a.UltimaPruebaConexionOk, true)
            .SetProperty(a => a.AccessTokenExpiresAtUtc, DateTime.UtcNow.AddHours(5)));
    }

    public Task DisposeAsync()
    {
        _app.Dispose();
        return Task.CompletedTask;
    }

    private async Task<string> UsuarioAsync(string nombre, string rol)
    {
        using var scope = _app.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = $"{nombre}_{_sfx}", Email = $"{nombre}_{_sfx}@qa.invalid", EmailConfirmed = true, Activo = true };
        Assert.True((await userManager.CreateAsync(user, Clave)).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, rol)).Succeeded);
        return user.Id;
    }

    private async Task<string> RolAsync(string nombre, params string[] claims)
    {
        using var scope = _app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rol = $"{nombre}_{_sfx}";
        var roleId = Guid.NewGuid().ToString();
        context.Roles.Add(new IdentityRole { Id = roleId, Name = rol, NormalizedName = rol.ToUpperInvariant() });
        await context.SaveChangesAsync();
        foreach (var claim in claims)
        {
            var partes = claim.Split('.', 2);
            var accion = await context.AccionesModulo.Include(a => a.Modulo).SingleAsync(a => a.Modulo.Clave == partes[0] && a.Clave == partes[1]);
            context.RolPermisos.Add(new RolPermiso
            {
                RoleId = roleId, ModuloId = accion.ModuloId, AccionId = accion.Id, ClaimValue = claim, IsDeleted = false, RowVersion = new byte[8]
            });
        }
        await context.SaveChangesAsync();
        return rol;
    }

    private HttpClient Navegador(string userId)
    {
        var client = _app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.Timeout = TimeSpan.FromMinutes(5);
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserIdHeader, userId);
        return client;
    }

    private static string Campo(string html, string nombre) =>
        WebUtility.HtmlDecode(Regex.Match(html, $"name=\"{Regex.Escape(nombre)}\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);

    private static async Task<string> TokenAsync(HttpClient navegador)
    {
        var html = await navegador.GetStringAsync("/Identity/Account/Login");
        return Campo(html, "__RequestVerificationToken");
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient navegador, string ruta, IEnumerable<KeyValuePair<string, string>> campos) =>
        navegador.PostAsync(ruta, new FormUrlEncodedContent(campos));

    /// <summary>Formulario completo de activación a partir de la vista previa (token, RowVersion y advertencias que muestra).</summary>
    private static List<KeyValuePair<string, string>> Activacion(string vistaPrevia, string contrasena = Clave)
    {
        var campos = new List<KeyValuePair<string, string>>
        {
            new("__RequestVerificationToken", Campo(vistaPrevia, "__RequestVerificationToken")),
            new("RowVersion", Campo(vistaPrevia, "RowVersion")),
            new("Motivo", "Prueba HTTP sintética del modo real"),
            new("Confirmacion", "MODO REAL"),
            new("Contrasena", contrasena),
            new("DeclaraRespaldo", "true"), new("DeclaraAutorizacion", "true"), new("DeclaraLectura", "true"), new("DeclaraWebhook", "true")
        };
        foreach (Match m in Regex.Matches(vistaPrevia, "name=\"AdvertenciasLeidas\" value=\"([^\"]+)\""))
            campos.Add(new("AdvertenciasLeidas", m.Groups[1].Value));
        return campos;
    }

    private async Task<bool> ModoSimulacionAsync()
    {
        await using var db = await _app.Services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
        return await db.MercadoLibreConfiguraciones.AsNoTracking().OrderBy(c => c.Id).Select(c => c.ModoSimulacion).FirstAsync();
    }

    private async Task<List<SeguridadEventoAuditoria>> EventosAsync(string usuarioId)
    {
        await using var db = await _app.Services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
        return await db.SeguridadEventosAuditoria.AsNoTracking().Where(e => e.Modulo == "mercadolibre" && e.UsuarioId == usuarioId)
            .OrderBy(e => e.Id).ToListAsync();
    }

    [Fact]
    public async Task SuperAdmin_VeLaVistaPreviaActivaYVuelve_SinLlamarNuncaALaApi()
    {
        var superId = await UsuarioAsync("super", Roles.SuperAdmin);
        using var navegador = Navegador(superId);

        var vista = WebUtility.HtmlDecode(await navegador.GetStringAsync("/MercadoLibre/ModoReal"));
        Assert.Contains("Pasar a modo real", vista);
        Assert.Contains("data-confirm=", vista);
        Assert.Contains("autocomplete=\"current-password\"", vista);
        Assert.Contains("Modo: Simulación", vista);   // D10: chip del encabezado del módulo
        Assert.NotEmpty(Campo(vista, "RowVersion"));

        var activar = await PostAsync(navegador, "/MercadoLibre/ActivarModoReal", Activacion(vista));
        Assert.Equal(HttpStatusCode.Redirect, activar.StatusCode);
        Assert.Equal("/MercadoLibre/Configuracion#modo-operacion", activar.Headers.Location!.ToString());
        Assert.False(await ModoSimulacionAsync());

        var configuracion = WebUtility.HtmlDecode(await navegador.GetStringAsync("/MercadoLibre/Configuracion"));
        Assert.Contains("Mercado Libre pasó a modo real", configuracion);
        Assert.Contains("Modo: Real", configuracion);
        Assert.Contains("data-ml-volver", configuracion);
        Assert.Contains("name=\"RowVersion\"", configuracion);   // D11
        Assert.Contains("Modo: Real", WebUtility.HtmlDecode(await navegador.GetStringAsync("/MercadoLibre/Dashboard")));

        var volver = await PostAsync(navegador, "/MercadoLibre/VolverASimulacion", new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Campo(configuracion, "__RequestVerificationToken"),
            ["motivo"] = "Vuelta HTTP sintética"
        });
        Assert.Equal(HttpStatusCode.Redirect, volver.StatusCode);
        Assert.True(await ModoSimulacionAsync());
        // Límite de esta base (SQLite): la vuelta a simulación es un ExecuteUpdate y SqliteRowVersionRotationInterceptor solo rota el
        // RowVersion en SaveChanges, así que acá un Guardar con el formulario de arriba (abierto en real) no se rechazaría. En SQL Server la
        // columna rowversion rota en cada UPDATE: ese caso lo prueba
        // MercadoLibreModoSqlServerTests.GuardarConUnFormularioAbiertoAntesDeVolver_SeRechazaConElAvisoDeConcurrencia.

        Assert.Equal(new[] { MercadoLibreModoService.AccionActivar, MercadoLibreModoService.AccionVolver },
            (await EventosAsync(superId)).Select(e => e.Accion));
        Assert.Empty(_api.Pedidos);
    }

    [Fact]
    public async Task Administrador_NoVeNiActivaElModoReal_PeroPuedeVolverASimulacion()
    {
        var superId = await UsuarioAsync("super2", Roles.SuperAdmin);
        var adminId = await UsuarioAsync("admin", Roles.Administrador);
        using var super = Navegador(superId);
        using var admin = Navegador(adminId);

        var vista = await super.GetStringAsync("/MercadoLibre/ModoReal");
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/MercadoLibre/ModoReal")).StatusCode);

        var formulario = Activacion(vista);
        formulario[0] = new("__RequestVerificationToken", await TokenAsync(admin));
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(admin, "/MercadoLibre/ActivarModoReal", formulario)).StatusCode);
        Assert.True(await ModoSimulacionAsync());

        // La tarjeta de Configuración le muestra el estado, sin el botón de activar.
        var configuracion = WebUtility.HtmlDecode(await admin.GetStringAsync("/MercadoLibre/Configuracion"));
        Assert.Contains("Modo de operación", configuracion);
        Assert.DoesNotContain("href=\"/MercadoLibre/ModoReal\"", configuracion);
        Assert.Contains("por defecto, solo SuperAdmin", configuracion);

        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(super, "/MercadoLibre/ActivarModoReal", Activacion(vista))).StatusCode);
        Assert.False(await ModoSimulacionAsync());

        // D1: volver a simulación acepta mercadolibre.config.
        var volver = await PostAsync(admin, "/MercadoLibre/VolverASimulacion", new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await TokenAsync(admin),
            ["motivo"] = "El administrador vuelve a simulación"
        });
        Assert.Equal(HttpStatusCode.Redirect, volver.StatusCode);
        Assert.True(await ModoSimulacionAsync());
        Assert.Equal(MercadoLibreModoService.AccionVolver, Assert.Single(await EventosAsync(adminId)).Accion);
        Assert.Empty(_api.Pedidos);
    }

    [Fact]
    public async Task ConPermisoRealmodeSinConfig_ActivaYVuelveDesdeLaVistaDelModo()
    {
        var rol = await RolAsync("SoloRealmode", "mercadolibre.view", "mercadolibre.realmode");
        var userId = await UsuarioAsync("realmode", rol);
        using var navegador = Navegador(userId);

        var activar = await PostAsync(navegador, "/MercadoLibre/ActivarModoReal", Activacion(await navegador.GetStringAsync("/MercadoLibre/ModoReal")));
        Assert.Equal("/MercadoLibre/ModoReal", activar.Headers.Location!.ToString());
        Assert.False(await ModoSimulacionAsync());

        var vista = WebUtility.HtmlDecode(await navegador.GetStringAsync("/MercadoLibre/ModoReal"));
        Assert.Contains("Modo real activo", vista);
        Assert.Contains("data-ml-volver", vista);

        var volver = await PostAsync(navegador, "/MercadoLibre/VolverASimulacion", new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Campo(vista, "__RequestVerificationToken"),
            ["motivo"] = "Vuelta desde la vista del modo"
        });
        Assert.Equal("/MercadoLibre/ModoReal", volver.Headers.Location!.ToString());
        Assert.True(await ModoSimulacionAsync());
    }

    [Fact]
    public async Task SoloView_NoVeNiCambiaElModo()
    {
        var rol = await RolAsync("SoloView", "mercadolibre.view");
        var userId = await UsuarioAsync("view", rol);
        using var navegador = Navegador(userId);
        var token = await TokenAsync(navegador);

        Assert.Equal(HttpStatusCode.Forbidden, (await navegador.GetAsync("/MercadoLibre/ModoReal")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(navegador, "/MercadoLibre/VolverASimulacion",
            new Dictionary<string, string> { ["__RequestVerificationToken"] = token, ["motivo"] = "Sin permiso suficiente" })).StatusCode);
        Assert.Contains("Modo: Simulación", WebUtility.HtmlDecode(await navegador.GetStringAsync("/MercadoLibre/Dashboard")));
    }

    [Fact]
    public async Task SinTokenAntiforgery_NiActivaNiVuelve()
    {
        var superId = await UsuarioAsync("csrf", Roles.SuperAdmin);
        using var navegador = Navegador(superId);
        var formulario = Activacion(await navegador.GetStringAsync("/MercadoLibre/ModoReal"));
        formulario.RemoveAt(0);

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(navegador, "/MercadoLibre/ActivarModoReal", formulario)).StatusCode);
        Assert.True(await ModoSimulacionAsync());

        await using (var db = await _app.Services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync())
            await db.MercadoLibreConfiguraciones.ExecuteUpdateAsync(s => s.SetProperty(c => c.ModoSimulacion, false));
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(navegador, "/MercadoLibre/VolverASimulacion",
            new Dictionary<string, string> { ["motivo"] = "Sin token antiforgery" })).StatusCode);
        Assert.False(await ModoSimulacionAsync());
    }

    [Fact]
    public async Task ContrasenaIncorrecta_VuelveALaVistaPreviaConservandoElMotivo_YCuentaElIntento()
    {
        var superId = await UsuarioAsync("clave", Roles.SuperAdmin);
        using var navegador = Navegador(superId);

        var respuesta = await PostAsync(navegador, "/MercadoLibre/ActivarModoReal",
            Activacion(await navegador.GetStringAsync("/MercadoLibre/ModoReal"), "Incorrecta-999"));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
        Assert.Contains(MercadoLibreModoService.MensajeReautenticacion, html);
        Assert.Contains("Prueba HTTP sintética del modo real</textarea>", html);
        Assert.DoesNotContain("Incorrecta-999", html);
        Assert.True(await ModoSimulacionAsync());
        Assert.Equal(MercadoLibreModoService.AccionRechazo, Assert.Single(await EventosAsync(superId)).Accion);

        using var scope = _app.Services.CreateScope();
        var usuario = await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(superId);
        Assert.Equal(1, usuario!.AccessFailedCount);
    }

    [Fact]
    public async Task VolverASimulacion_ConCuentaInactivaTokenVencidoYApiCaida_Funciona()
    {
        var superId = await UsuarioAsync("panico", Roles.SuperAdmin);
        using var navegador = Navegador(superId);
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(navegador, "/MercadoLibre/ActivarModoReal",
            Activacion(await navegador.GetStringAsync("/MercadoLibre/ModoReal")))).StatusCode);

        await using (var db = await _app.Services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync())
            await db.MercadoLibreAccounts.Where(a => a.MeliUserId == MeliUserId).ExecuteUpdateAsync(s => s
                .SetProperty(a => a.Activa, false)
                .SetProperty(a => a.AccessTokenExpiresAtUtc, DateTime.UtcNow.AddDays(-2))
                .SetProperty(a => a.UltimaPruebaConexionOk, false));

        var volver = await PostAsync(navegador, "/MercadoLibre/VolverASimulacion", new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await TokenAsync(navegador),
            ["motivo"] = "Mercado Libre no responde"
        });

        Assert.Equal(HttpStatusCode.Redirect, volver.StatusCode);
        Assert.True(await ModoSimulacionAsync());
        Assert.Empty(_api.Pedidos);
    }
}
