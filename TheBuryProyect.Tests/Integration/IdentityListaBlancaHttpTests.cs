using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Areas.Identity.Pages;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Pipeline de producción para el área Identity: cookie real, antiforgery y bloqueo total de términos ENCENDIDO
/// (CustomWebApplicationFactory lo apaga por defecto). Agrega un testigo que anota cada handler de Razor Page que
/// efectivamente llega a ejecutarse: un 404 no prueba por sí solo que el handler no corrió.
/// </summary>
public sealed class IdentityListaBlancaFactory : CookieAuthWebApplicationFactory
{
    public TestigoDeHandlers Testigo { get; } = new();

    public IdentityListaBlancaFactory() => ExigirTerminosEnTodasLasPeticiones = true;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services => services.Configure<MvcOptions>(o => o.Filters.Add(Testigo)));
    }

    public sealed class TestigoDeHandlers : IAsyncPageFilter
    {
        private readonly ConcurrentQueue<string> _ejecutados = new();

        public string[] Ejecutados => _ejecutados.ToArray();

        public void Reiniciar() => _ejecutados.Clear();

        public Task OnPageHandlerSelectionAsync(PageHandlerSelectedContext context) => Task.CompletedTask;

        public Task OnPageHandlerExecutionAsync(PageHandlerExecutingContext context, PageHandlerExecutionDelegate next)
        {
            _ejecutados.Enqueue($"{context.HttpContext.Request.Method} {context.ActionDescriptor.ViewEnginePath}" +
                                $" -> {context.HandlerMethod?.MethodInfo.Name ?? "(sin handler)"}");
            return next();
        }
    }
}

/// <summary>
/// SEC-04: del área Identity se sirven solo Login, Logout, Lockout, AccessDenied y Manage/Index. Las demás páginas del
/// paquete Identity.UI (cambio de contraseña y email propios, 2FA, borrado y descarga de datos personales…) respondían
/// 500 en GET, pero sus POST se ejecutaban. Ahora responden 404 a cualquier verbo y handler, sin efectos.
/// </summary>
[Collection("HttpIntegration.4")]
public class IdentityListaBlancaHttpTests : IClassFixture<IdentityListaBlancaFactory>
{
    private const string Password = "Test1234!";
    private const string CookieDeSesion = ".AspNetCore.Identity.Application";
    private const string Perfil = "/Identity/Account/Manage";

    // Literal a propósito: no se reutiliza la lista del código productivo, que es lo que se está probando.
    private static readonly string[] Permitidas =
        ["/Account/AccessDenied", "/Account/Lockout", "/Account/Login", "/Account/Logout", "/Account/Manage/Index"];

    // Inventario mínimo conocido de Identity.UI 10.0.16 fuera de la lista. Una página nueva del paquete no hace falta
    // agregarla: las pruebas recorren los endpoints reales, y la que no esté permitida tiene que dar 404 igual.
    private static readonly string[] BloqueadasConocidas =
    [
        "/Error",
        "/Account/ConfirmEmail", "/Account/ConfirmEmailChange", "/Account/ExternalLogin", "/Account/ForgotPassword",
        "/Account/ForgotPasswordConfirmation", "/Account/LoginWith2fa", "/Account/LoginWithRecoveryCode", "/Account/Register",
        "/Account/RegisterConfirmation", "/Account/ResendEmailConfirmation", "/Account/ResetPassword",
        "/Account/ResetPasswordConfirmation",
        "/Account/Manage/ChangePassword", "/Account/Manage/DeletePersonalData", "/Account/Manage/Disable2fa",
        "/Account/Manage/DownloadPersonalData", "/Account/Manage/Email", "/Account/Manage/EnableAuthenticator",
        "/Account/Manage/ExternalLogins", "/Account/Manage/GenerateRecoveryCodes", "/Account/Manage/PersonalData",
        "/Account/Manage/ResetAuthenticator", "/Account/Manage/SetPassword", "/Account/Manage/ShowRecoveryCodes",
        "/Account/Manage/TwoFactorAuthentication",
    ];

    private readonly IdentityListaBlancaFactory _factory;

    public IdentityListaBlancaHttpTests(IdentityListaBlancaFactory factory) => _factory = factory;

    // ---------------------------------------------------------------------------------------------
    // Inventario y metadata
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task Inventario_DelAreaIdentity_TieneLasCincoPermitidas_YTodasLasDemasQuedanMarcadas()
    {
        var paginas = await PaginasAsync();

        Assert.All(paginas, p => Assert.Equal("Identity", p.Area)); // no hay Razor Pages fuera del área
        var rutas = paginas.Select(p => p.Pagina).Distinct().ToList();
        Assert.Empty(Permitidas.Concat(BloqueadasConocidas).Except(rutas, StringComparer.OrdinalIgnoreCase));

        Assert.All(paginas.Where(p => !p.Permitida), p =>
        {
            Assert.NotNull(p.Metadata.GetMetadata<PaginaIdentityDeshabilitadaAttribute>());
            // Sin IAllowAnonymous en el endpoint compilado, el FallbackPolicy redirigiría al login antes del 404.
            Assert.NotNull(p.Metadata.GetMetadata<IAllowAnonymous>());
            // Efectiva = la última: un POST sin token no puede contestar 400 en lugar de 404.
            Assert.IsType<IgnoreAntiforgeryTokenAttribute>(p.Metadata.GetOrderedMetadata<IAntiforgeryPolicy>()[^1]);
        });
        Assert.All(paginas.Where(p => p.Permitida), p =>
            Assert.Null(p.Metadata.GetMetadata<PaginaIdentityDeshabilitadaAttribute>()));

        // El perfil es la única permitida que exige sesión.
        Assert.All(paginas.Where(p => p.Permitida), p =>
            Assert.Equal(p.Pagina != "/Account/Manage/Index", p.Metadata.GetMetadata<IAllowAnonymous>() is not null));
    }

    // ---------------------------------------------------------------------------------------------
    // Barrido: toda ruta no permitida × verbo × handler × antiforgery × forma de escribir la URL
    // ---------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("Vendedor")]
    [InlineData("SuperAdmin")]
    public async Task RutaNoPermitida_CualquierVerboHandlerYToken_Responde404_SinEjecutarNadaNiTocarLaBase(string? rol)
    {
        var cliente = NuevoNavegador();
        ApplicationUser? usuario = null;
        if (rol is not null)
        {
            usuario = await SembrarAsync("barrido", rol, con2fa: true);
            await SembrarSesionAsync(cliente, usuario);
        }
        var tokenValido = await TokenAsync(cliente, rol is null ? "/Identity/Account/Login" : Perfil);
        var bloqueadas = (await PaginasAsync()).Where(p => !p.Permitida).ToList();
        Assert.True(bloqueadas.Count >= BloqueadasConocidas.Length);

        _factory.Testigo.Reiniciar();
        var antes = await FotoAsync();
        var fallos = new List<string>();
        var pedidos = 0;

        async Task ProbarAsync(string verbo, string url, string? token)
        {
            using var respuesta = await EnviarAsync(cliente, verbo, url, token);
            pedidos++;
            var cuerpo = await respuesta.Content.ReadAsStringAsync();
            if (respuesta.StatusCode != HttpStatusCode.NotFound || cuerpo.Length != 0 || respuesta.Headers.Contains("Set-Cookie"))
                fallos.Add($"{verbo} {url} (token {(token is null ? "ausente" : token == tokenValido ? "válido" : "inválido")}) => {(int)respuesta.StatusCode}");
        }

        foreach (var pagina in bloqueadas)
        {
            var handlers = pagina.Handlers.Append("Arbitrario").Select(h => "?handler=" + h).Prepend(string.Empty);
            foreach (var handler in handlers)
            {
                foreach (var verbo in new[] { "GET", "HEAD", "OPTIONS" })
                    await ProbarAsync(verbo, pagina.Url + handler, null);
                foreach (var verbo in new[] { "POST", "PUT", "PATCH", "DELETE" })
                    foreach (var token in new[] { null, "token-inventado", tokenValido })
                        await ProbarAsync(verbo, pagina.Url + handler, token);
            }

            foreach (var variante in new[] { pagina.Url.ToUpperInvariant(), pagina.Url.ToLowerInvariant(), pagina.Url + "/" })
                foreach (var verbo in new[] { "GET", "POST", "DELETE" })
                    await ProbarAsync(verbo, variante, tokenValido);
        }

        Assert.True(fallos.Count == 0, $"{fallos.Count} de {pedidos} pedidos no dieron 404 vacío:\n{string.Join("\n", fallos.Take(40))}");
        Assert.True(pedidos > 1000, $"Barrido demasiado chico: {pedidos} pedidos.");
        Assert.Empty(_factory.Testigo.Ejecutados);
        Assert.Equal(antes, await FotoAsync());
        if (usuario is not null)
            Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync(Perfil)).StatusCode); // la sesión sigue en pie
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RutaNoPermitida_EnNavegacionHtml_MuestraLaPagina404DelSistema_IgualQueRegister(bool autenticado)
    {
        var cliente = NuevoNavegador();
        if (autenticado)
            await SembrarSesionAsync(cliente, await SembrarAsync("html", "Vendedor"));

        async Task<(HttpStatusCode, string)> VerAsync(string url)
        {
            using var pedido = new HttpRequestMessage(HttpMethod.Get, url);
            pedido.Headers.Accept.ParseAdd("text/html");
            var respuesta = await cliente.SendAsync(pedido);
            var html = await respuesta.Content.ReadAsStringAsync();
            return (respuesta.StatusCode, Regex.Match(html, "<h1[^>]*>(.*?)</h1>", RegexOptions.Singleline).Groups[1].Value.Trim());
        }

        var referencia = await VerAsync("/Identity/Account/Register");
        Assert.Equal(HttpStatusCode.NotFound, referencia.Item1);
        Assert.NotEmpty(referencia.Item2);
        foreach (var pagina in BloqueadasConocidas)
            Assert.Equal(referencia, await VerAsync("/Identity" + pagina));
    }

    // ---------------------------------------------------------------------------------------------
    // Operaciones sensibles, una por una, con el pedido que SÍ se ejecutaba: sesión propia, token válido y datos correctos
    // ---------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("ChangePassword")]
    [InlineData("SetPassword")]
    [InlineData("DeletePersonalData")]
    [InlineData("DownloadPersonalData")]
    [InlineData("PersonalData")]
    [InlineData("Email?handler=ChangeEmail")]
    [InlineData("Email?handler=SendVerificationEmail")]
    [InlineData("EnableAuthenticator")]
    [InlineData("ResetAuthenticator")]
    [InlineData("Disable2fa")]
    [InlineData("TwoFactorAuthentication")]
    [InlineData("GenerateRecoveryCodes")]
    [InlineData("ShowRecoveryCodes")]
    [InlineData("ExternalLogins?handler=LinkLogin")]
    [InlineData("ExternalLogins?handler=RemoveLogin")]
    public async Task OperacionSobreLaCuentaPropia_ConTokenYDatosCorrectos_Responde404_YLaCuentaQuedaIgual(string operacion)
    {
        var usuario = await SembrarAsync("propia", "Vendedor", con2fa: true);
        var cliente = NuevoNavegador();
        await SembrarSesionAsync(cliente, usuario);
        var token = await TokenAsync(cliente, Perfil);
        _factory.Testigo.Reiniciar();
        var antes = await FotoAsync();

        foreach (var verbo in new[] { "GET", "POST" })
        {
            using var respuesta = await EnviarAsync(cliente, verbo, $"{Perfil}/{operacion}", token);

            Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
            Assert.Empty(await respuesta.Content.ReadAsStringAsync()); // DownloadPersonalData devolvía el JSON de la cuenta
        }

        Assert.Empty(_factory.Testigo.Ejecutados);
        Assert.Equal(antes, await FotoAsync());
        // La contraseña anterior sigue siendo la vigente y la sesión no se cerró.
        Assert.True(await ClaveVigenteAsync(usuario.Id, Password));
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync(Perfil)).StatusCode);
    }

    [Fact]
    public async Task DeletePersonalData_DelUltimoSuperAdmin_NoBorraLaCuenta()
    {
        // Factory propia: el resto de la clase siembra otros SuperAdmin.
        using var factory = new IdentityListaBlancaFactory();
        var prueba = new IdentityListaBlancaHttpTests(factory);
        var superAdmin = await prueba.SembrarAsync("ultimo", "SuperAdmin");
        var cliente = prueba.NuevoNavegador();
        await prueba.SembrarSesionAsync(cliente, superAdmin);
        var token = await TokenAsync(cliente, Perfil);
        Assert.Equal(1, await prueba.SuperAdminsActivosAsync());
        var antes = await prueba.FotoAsync();

        using var respuesta = await EnviarAsync(cliente, "POST", $"{Perfil}/DeletePersonalData", token);

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal(1, await prueba.SuperAdminsActivosAsync());
        Assert.Equal(antes, await prueba.FotoAsync());
    }

    [Theory]
    [InlineData("LoginWithRecoveryCode")]
    [InlineData("LoginWith2fa")]
    public async Task SegundoFactor_ConCodigoDeRecuperacionValido_NoEmiteSesion(string pagina)
    {
        var usuario = await SembrarAsync("dosfa", "Vendedor", con2fa: true);
        string codigo;
        using (var scope = _factory.Services.CreateScope())
        {
            var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            codigo = (await um.GenerateNewTwoFactorRecoveryCodesAsync((await um.FindByIdAsync(usuario.Id))!, 1))!.Single();
        }
        var cliente = NuevoNavegador();
        // Paso 1 correcto: deja la cookie intermedia de segundo factor, no una sesión.
        var login = await LoginAsync(cliente, usuario.UserName!);
        Assert.Contains(login.Headers.GetValues("Set-Cookie"), c => c.StartsWith("Identity.TwoFactorUserId=", StringComparison.Ordinal));
        Assert.False(EmiteSesion(login));
        var token = await TokenAsync(cliente, "/Identity/Account/Login");
        var antes = await FotoAsync();
        _factory.Testigo.Reiniciar();

        using var respuesta = await EnviarAsync(cliente, "POST", $"/Identity/Account/{pagina}", token,
            new() { ["Input.RecoveryCode"] = codigo, ["Input.TwoFactorCode"] = "000000" });

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.False(EmiteSesion(respuesta));
        Assert.Empty(_factory.Testigo.Ejecutados);
        Assert.Equal(antes, await FotoAsync()); // el código de recuperación tampoco se consumió
    }

    // ---------------------------------------------------------------------------------------------
    // Regresión de las cinco permitidas
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task Permitidas_Anonimo_LoginLockoutYAccesoDenegadoSeVen_LogoutYPerfilLlevanAlLogin()
    {
        var cliente = NuevoNavegador();

        foreach (var pagina in new[] { "Login", "Lockout", "AccessDenied" })
            Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/Identity/Account/" + pagina)).StatusCode);

        foreach (var url in new[] { "/Identity/Account/Logout", Perfil, Perfil + "/Index", Perfil + "/", Perfil.ToUpperInvariant() })
        {
            var respuesta = await cliente.GetAsync(url);
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Contains("/Identity/Account/Login", respuesta.Headers.Location!.OriginalString);
        }
    }

    [Fact]
    public async Task Perfil_PostAnonimoOSinTokenValido_NoCambiaNada()
    {
        var usuario = await SembrarAsync("perfil", "Vendedor");
        var cliente = NuevoNavegador();
        await SembrarSesionAsync(cliente, usuario);
        var anonimo = NuevoNavegador();
        var tokenAnonimo = await TokenAsync(anonimo, "/Identity/Account/Login");
        var antes = await FotoAsync();
        _factory.Testigo.Reiniciar();
        var campos = new Dictionary<string, string> { ["Input.PhoneNumber"] = "11 4444-0000" };

        using var sinSesion = await EnviarAsync(anonimo, "POST", Perfil, tokenAnonimo, campos);
        using var sinToken = await EnviarAsync(cliente, "POST", Perfil, null, campos);
        using var inventado = await EnviarAsync(cliente, "POST", Perfil, "token-inventado", campos);
        using var deOtro = await EnviarAsync(cliente, "POST", Perfil, tokenAnonimo, campos);

        Assert.Equal(HttpStatusCode.Redirect, sinSesion.StatusCode);
        Assert.Contains("/Identity/Account/Login", sinSesion.Headers.Location!.OriginalString);
        Assert.All(new[] { sinToken, inventado, deOtro }, r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        Assert.Empty(_factory.Testigo.Ejecutados);
        Assert.Equal(antes, await FotoAsync());
    }

    [Fact]
    public async Task Perfil_SoloModificaElTelefonoPropio_AunqueSeEnvienIdNombreYEmailAjenos()
    {
        var ajeno = await SembrarAsync("ajeno", "Vendedor");
        var usuario = await SembrarAsync("duenio", "Vendedor");
        var cliente = NuevoNavegador();
        await SembrarSesionAsync(cliente, usuario);
        var token = await TokenAsync(cliente, Perfil);
        var ajenoAntes = await UsuarioAsync(ajeno.Id);
        var antes = await UsuarioAsync(usuario.Id);
        _factory.Testigo.Reiniciar();

        var campos = new Dictionary<string, string> { ["Input.PhoneNumber"] = "11 5555-0000" };
        foreach (var prefijo in new[] { "", "Input.", "user.", "User." })
        {
            campos[prefijo + "Id"] = campos[prefijo + "UserId"] = ajeno.Id;
            campos[prefijo + "UserName"] = campos[prefijo + "Username"] = "suplantado";
            campos[prefijo + "Email"] = "suplantado@example.invalid";
            campos[prefijo + "Activo"] = "false";
            campos[prefijo + "Roles"] = "SuperAdmin";
        }
        using var respuesta = await EnviarAsync(cliente, "POST", $"{Perfil}?id={ajeno.Id}&userId={ajeno.Id}", token, campos);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(["POST /Account/Manage/Index -> OnPostAsync"], _factory.Testigo.Ejecutados); // control positivo del testigo
        var despues = await UsuarioAsync(usuario.Id);
        Assert.Equal(("11 5555-0000", "11 5555-0000"), (despues.PhoneNumber, despues.Telefono));
        // Todo lo demás, igual: también el SecurityStamp, porque guardar el teléfono no cierra sesiones. Solo cambian los sellos de concurrencia.
        (despues.PhoneNumber, despues.Telefono, despues.ConcurrencyStamp, despues.RowVersion) =
            (antes.PhoneNumber, antes.Telefono, antes.ConcurrencyStamp, antes.RowVersion);
        Assert.Equal(JsonSerializer.Serialize(antes), JsonSerializer.Serialize(despues));
        Assert.Equal(JsonSerializer.Serialize(ajenoAntes), JsonSerializer.Serialize(await UsuarioAsync(ajeno.Id)));
        Assert.Equal(["Vendedor"], await RolesAsync(usuario.Id));
    }

    [Fact]
    public async Task Logout_ExigeToken_YRevocaLasCookiesAnteriores_TambienParaElPerfil()
    {
        var usuario = await SembrarAsync("salida", "Vendedor");
        var cliente = NuevoNavegador();
        var otro = NuevoNavegador();
        await SembrarSesionAsync(cliente, usuario);
        await SembrarSesionAsync(otro, usuario);
        var tokenDelOtro = await TokenAsync(otro, Perfil);

        using var sinToken = await EnviarAsync(cliente, "POST", "/Identity/Account/Logout", null);
        Assert.Equal(HttpStatusCode.BadRequest, sinToken.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await otro.GetAsync(Perfil)).StatusCode);

        using var logout = await EnviarAsync(cliente, "POST", "/Identity/Account/Logout", await TokenAsync(cliente, Perfil));
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);

        var antes = await UsuarioAsync(usuario.Id);
        using var get = await otro.GetAsync(Perfil);
        using var post = await EnviarAsync(otro, "POST", Perfil, tokenDelOtro, new() { ["Input.PhoneNumber"] = "11 3333-0000" });
        Assert.All(new[] { get, post }, r => Assert.Contains("/Identity/Account/Login", r.Headers.Location!.OriginalString));
        Assert.Equal(antes.PhoneNumber, (await UsuarioAsync(usuario.Id)).PhoneNumber);
    }

    // ---------------------------------------------------------------------------------------------
    // Ayudas
    // ---------------------------------------------------------------------------------------------

    private sealed record PaginaDelArea(string Area, string Pagina, string Url, string[] Handlers, EndpointMetadataCollection Metadata)
    {
        public bool Permitida => Permitidas.Contains(Pagina, StringComparer.OrdinalIgnoreCase);
    }

    private sealed class EndpointElegido : IEndpointFeature
    {
        public Endpoint? Endpoint { get; set; }
    }

    /// <summary>
    /// Una entrada por endpoint real de Razor Pages. La metadata es la del endpoint que el ruteo elige para esa URL:
    /// la del inventario (EndpointDataSource) es la de la página sin compilar y no incluye filtros ni atributos.
    /// </summary>
    private async Task<List<PaginaDelArea>> PaginasAsync()
    {
        var paginas = new List<PaginaDelArea>();
        foreach (var endpoint in _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>())
        {
            if (endpoint.Metadata.GetMetadata<PageActionDescriptor>() is not { } descriptor)
                continue;
            var url = "/" + endpoint.RoutePattern.RawText!.TrimStart('/');
            var elegido = new EndpointElegido();
            await _factory.Server.SendAsync(c =>
            {
                c.Request.Method = "OPTIONS"; // elige la misma página sin ejecutar ningún handler
                c.Request.Path = url;
                c.Features.Set<IEndpointFeature>(elegido); // el contexto devuelto ya viene sin sus features
            });
            var metadata = elegido.Endpoint!.Metadata;
            var compilada = metadata.GetMetadata<CompiledPageActionDescriptor>()!;
            Assert.Equal(descriptor.ViewEnginePath, compilada.ViewEnginePath);
            paginas.Add(new PaginaDelArea(descriptor.AreaName ?? string.Empty, descriptor.ViewEnginePath, url,
                compilada.HandlerMethods.Where(h => !string.IsNullOrEmpty(h.Name)).Select(h => h.Name!).Distinct().ToArray(), metadata));
        }
        Assert.NotEmpty(paginas);
        return paginas;
    }

    private HttpClient NuevoNavegador() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    private static async Task<string> TokenAsync(HttpClient cliente, string url)
    {
        var html = await (await cliente.GetAsync(url)).Content.ReadAsStringAsync();
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, $"No se encontró el token antiforgery en {url}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    /// <summary>Los campos por defecto son los que las páginas de Identity.UI necesitan para completar la operación.</summary>
    private static Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, string verbo, string url, string? token,
        Dictionary<string, string>? campos = null)
    {
        var pedido = new HttpRequestMessage(new HttpMethod(verbo), url);
        if (verbo is not ("GET" or "HEAD" or "OPTIONS"))
        {
            var cuerpo = new Dictionary<string, string>(campos ?? new()
            {
                ["Input.Password"] = Password,
                ["Input.OldPassword"] = Password,
                ["Input.NewPassword"] = "Otra12345!",
                ["Input.ConfirmPassword"] = "Otra12345!",
                ["Input.NewEmail"] = "cambiado@example.invalid",
                ["Input.Code"] = "000000",
                ["loginProvider"] = "x",
                ["providerKey"] = "x",
                ["provider"] = "x",
            });
            if (token is not null)
                cuerpo["__RequestVerificationToken"] = token;
            pedido.Content = new FormUrlEncodedContent(cuerpo);
        }
        return cliente.SendAsync(pedido);
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient cliente, string userName) =>
        await EnviarAsync(cliente, "POST", "/Identity/Account/Login", await TokenAsync(cliente, "/Identity/Account/Login"),
            new() { ["Input.UserName"] = userName, ["Input.Password"] = Password });

    private static bool EmiteSesion(HttpResponseMessage respuesta) =>
        respuesta.Headers.TryGetValues("Set-Cookie", out var cookies) &&
        cookies.Any(c => c.StartsWith(CookieDeSesion + "=", StringComparison.Ordinal) && !c.StartsWith(CookieDeSesion + "=;", StringComparison.Ordinal));

    /// <summary>Login real por formulario. Con 2FA activo el login no emite sesión, así que se activa después de entrar.</summary>
    private async Task SembrarSesionAsync(HttpClient cliente, ApplicationUser usuario)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var con2fa = (await UsuarioAsync(usuario.Id)).TwoFactorEnabled;
        Task Fijar2faAsync(bool valor) => db.Users.Where(u => u.Id == usuario.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.TwoFactorEnabled, valor));
        if (con2fa) await Fijar2faAsync(false);
        Assert.True(EmiteSesion(await LoginAsync(cliente, usuario.UserName!)));
        if (con2fa) await Fijar2faAsync(true);
    }

    private async Task<ApplicationUser> SembrarAsync(string prefijo, string rol, bool con2fa = false)
    {
        using var scope = _factory.Services.CreateScope();
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var rm = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userName = $"{prefijo}_{Guid.NewGuid():N}"[..28];
        var usuario = new ApplicationUser { UserName = userName, Email = $"{userName}@example.invalid", EmailConfirmed = true, Activo = true, LockoutEnabled = true };
        Assert.True((await um.CreateAsync(usuario, Password)).Succeeded);
        if (!await rm.RoleExistsAsync(rol)) await rm.CreateAsync(new IdentityRole(rol));
        Assert.True((await um.AddToRoleAsync(usuario, rol)).Succeeded);
        if (con2fa)
        {
            await um.ResetAuthenticatorKeyAsync(usuario);
            await um.SetTwoFactorEnabledAsync(usuario, true);
        }
        // El bloqueo total de términos está encendido: sin esto toda solicitud autenticada daría 302/403.
        await scope.ServiceProvider.GetRequiredService<ITerminosCondicionesService>()
            .RegistrarAceptacionAsync(usuario.Id, userName, "Usuario Sintético");
        return usuario;
    }

    private async Task<T> ConBaseAsync<T>(Func<AppDbContext, Task<T>> consulta)
    {
        using var scope = _factory.Services.CreateScope();
        return await consulta(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<ApplicationUser> UsuarioAsync(string id) => ConBaseAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == id));

    private Task<string[]> RolesAsync(string id) => ConBaseAsync(db =>
        (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == id select r.Name!).ToArrayAsync());

    private Task<int> SuperAdminsActivosAsync() => ConBaseAsync(db =>
        (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id join u in db.Users on ur.UserId equals u.Id
         where r.Name == "SuperAdmin" && u.Activo select u.Id).CountAsync());

    /// <summary>Contenido completo de las tablas de cuentas (filas, tokens, logins, claims, roles) más el total de auditoría.</summary>
    private Task<string> FotoAsync() => ConBaseAsync(async db => JsonSerializer.Serialize(new
    {
        Usuarios = await db.Users.IgnoreQueryFilters().AsNoTracking().OrderBy(u => u.Id).ToListAsync(),
        Tokens = await db.UserTokens.AsNoTracking().OrderBy(t => t.UserId).ThenBy(t => t.Name).ToListAsync(),
        Logins = await db.UserLogins.AsNoTracking().ToListAsync(),
        Claims = await db.UserClaims.AsNoTracking().ToListAsync(),
        Roles = await db.UserRoles.AsNoTracking().OrderBy(r => r.UserId).ThenBy(r => r.RoleId).ToListAsync(),
        Auditoria = await db.SeguridadEventosAuditoria.IgnoreQueryFilters().CountAsync(),
    }));

    private async Task<bool> ClaveVigenteAsync(string id, string clave)
    {
        using var scope = _factory.Services.CreateScope();
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await um.CheckPasswordAsync((await um.FindByIdAsync(id))!, clave);
    }
}
