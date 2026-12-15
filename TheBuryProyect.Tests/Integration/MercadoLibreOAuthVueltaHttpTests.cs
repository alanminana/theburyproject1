using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// La vuelta de Mercado Libre solo la completa quien apretó «Conectar», en el mismo navegador y una sola vez; y si Mercado Libre contesta mal,
/// se vuelve a Conexión con un motivo entendible en lugar de un error 500 con el code y el state en la dirección.
/// </summary>
[Collection("HttpIntegration.2")]
public class MercadoLibreOAuthVueltaHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    /// <summary>Mercado Libre simulado dentro del proceso: no hay red.</summary>
    private sealed class MercadoLibreSimulado : HttpMessageHandler
    {
        public Func<string, HttpResponseMessage>? Responder { get; set; }
        public List<string> Pedidos { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var ruta = request.RequestUri!.AbsolutePath;
            Pedidos.Add(ruta);
            return Task.FromResult(Responder?.Invoke(ruta) ?? (ruta == "/oauth/token" ? Json(Token) : Json(Usuario)));
        }

        public static HttpResponseMessage Json(string cuerpo, string tipo = "application/json") => new(HttpStatusCode.OK) { Content = new StringContent(cuerpo, null, tipo) };
        private const string Token = """{"access_token":"acceso-sintetico","refresh_token":"renovacion-sintetica","expires_in":21600,"scope":"read","user_id":900000001}""";
        private const string Usuario = """{"id":900000001,"nickname":"VENDEDOR_SINTETICO","site_id":"MLA"}""";
    }

    private readonly MercadoLibreSimulado _ml = new();

    public async Task InitializeAsync()
    {
        await factory.SeedTestUserAsync();
        await using var db = await ContextoAsync();
        await db.MercadoLibreAccounts.IgnoreQueryFilters().ExecuteDeleteAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private Task<AppDbContext> ContextoAsync() => factory.Services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();

    private async Task<int> CuentasAsync()
    {
        await using var db = await ContextoAsync();
        return await db.MercadoLibreAccounts.IgnoreQueryFilters().CountAsync();
    }

    private WebApplicationFactory<Program> App() => factory.WithWebHostBuilder(b =>
    {
        b.UseSetting("MercadoLibre:ClientId", "cliente-sintetico");
        b.UseSetting("MercadoLibre:ClientSecret", "secreto-sintetico");
        b.UseSetting("MercadoLibre:RedirectUri", "https://erp.example.invalid/MercadoLibre/OAuthCallback");
        b.ConfigureTestServices(s => s.AddHttpClient<IMercadoLibreApiClient, MercadoLibreApiClient>().ConfigurePrimaryHttpMessageHandler(() => _ml));
    });

    private static HttpClient Navegador(WebApplicationFactory<Program> app) => app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    /// <summary>Aprieta «Conectar» y devuelve el state que viaja en el enlace a Mercado Libre.</summary>
    private static async Task<(string State, HttpResponseMessage Respuesta)> ConectarAsync(HttpClient navegador)
    {
        var token = WebUtility.HtmlDecode(Regex.Match(await navegador.GetStringAsync("/MercadoLibre"), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        var r = await navegador.PostAsync("/MercadoLibre/Conectar", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
        var enlace = WebUtility.HtmlDecode(Regex.Match(await r.Content.ReadAsStringAsync(), "href=\"([^\"]+)\"[^>]*>Continuar a Mercado Libre</a>").Groups[1].Value);
        return (QueryHelpers.ParseQuery(new Uri(enlace).Query)["state"].ToString(), r);
    }

    /// <summary>Vuelve de Mercado Libre y devuelve el aviso que ve la persona en Conexión.</summary>
    private static async Task<string> VolverAsync(HttpClient navegador, string consulta)
    {
        var r = await navegador.GetAsync("/MercadoLibre/OAuthCallback?" + consulta);
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal("/MercadoLibre", r.Headers.Location!.ToString());
        return WebUtility.HtmlDecode(await navegador.GetStringAsync("/MercadoLibre"));
    }

    private static string Autorizada(string state) => $"code=TG-sintetico&state={Uri.EscapeDataString(state)}";

    [Fact]
    public async Task QuienConecto_CompletaLaVuelta_UnaSolaVez()
    {
        using var app = App();
        using var navegador = Navegador(app);
        var (state, respuesta) = await ConectarAsync(navegador);
        var cookie = Assert.Single(respuesta.Headers.GetValues("Set-Cookie"), c => c.StartsWith("ml-oauth="));
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=lax", cookie);
        Assert.DoesNotContain(state, cookie);

        Assert.Contains("Cuenta VENDEDOR_SINTETICO conectada correctamente.", await VolverAsync(navegador, Autorizada(state)));
        Assert.Equal(1, await CuentasAsync());

        _ml.Pedidos.Clear();
        Assert.Contains("venció o no corresponde a esta sesión", await VolverAsync(navegador, Autorizada(state)));
        Assert.Empty(_ml.Pedidos);
    }

    [Fact]
    public async Task ElEnlaceDeOtraPersona_NoConectaSuCuentaEnMiSesion()
    {
        using var app = App();
        using var atacante = Navegador(app);
        using var victima = Navegador(app);
        var (ajeno, _) = await ConectarAsync(atacante);

        // Sin haber apretado «Conectar», y también con una conexión propia en curso.
        Assert.Contains("venció o no corresponde a esta sesión", await VolverAsync(victima, Autorizada(ajeno)));
        await ConectarAsync(victima);
        Assert.Contains("venció o no corresponde a esta sesión", await VolverAsync(victima, Autorizada(ajeno)));

        Assert.Empty(_ml.Pedidos);
        Assert.Equal(0, await CuentasAsync());
    }

    // R-D3 (decisión del propietario, 2026-12-15): la vuelta revalida el permiso para conectar. Antes solo exigía «ver», así que
    // quien perdía «conectar» mientras autorizaba en Mercado Libre igual terminaba vinculando la cuenta.
    [Fact]
    public async Task QuienPerdioElPermisoDeConectarMientrasAutorizaba_NoVinculaLaCuenta()
    {
        await factory.FijarPermisoMercadoLibreConectarAsync(conPermiso: true);
        using var app = App();
        using var navegador = Navegador(app);
        navegador.DefaultRequestHeaders.Add(TheBuryProject.Tests.Infrastructure.TestAuthHandler.UserIdHeader, CustomWebApplicationFactory.MercadoLibreConectarUserId);
        var (state, _) = await ConectarAsync(navegador);
        Assert.False(string.IsNullOrEmpty(state));

        await factory.FijarPermisoMercadoLibreConectarAsync(conPermiso: false);
        try
        {
            var r = await navegador.GetAsync("/MercadoLibre/OAuthCallback?" + Autorizada(state));

            Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
            Assert.Empty(_ml.Pedidos);
            Assert.Equal(0, await CuentasAsync());
        }
        finally
        {
            await factory.FijarPermisoMercadoLibreConectarAsync(conPermiso: true);
        }
    }

    [Fact]
    public async Task QuienTienePermisoDeConectar_SinSerSuperAdmin_CompletaLaVuelta()
    {
        await factory.FijarPermisoMercadoLibreConectarAsync(conPermiso: true);
        using var app = App();
        using var navegador = Navegador(app);
        navegador.DefaultRequestHeaders.Add(TheBuryProject.Tests.Infrastructure.TestAuthHandler.UserIdHeader, CustomWebApplicationFactory.MercadoLibreConectarUserId);
        var (state, _) = await ConectarAsync(navegador);

        Assert.Contains("Cuenta VENDEDOR_SINTETICO conectada correctamente.", await VolverAsync(navegador, Autorizada(state)));
        Assert.Equal(1, await CuentasAsync());
    }

    [Theory]
    [InlineData("html")]
    [InlineData("corte")]
    [InlineData("tiempo agotado")]
    [InlineData("error 500")]
    [InlineData("usuario vacío")]
    public async Task SiMercadoLibreContestaMal_VuelveAConexionConUnMotivo_YSinCuentaAMedias(string falla)
    {
        _ml.Responder = ruta => falla switch
        {
            "html" => MercadoLibreSimulado.Json("<html>mantenimiento</html>", "text/html"),
            "error 500" => new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("secreto-sintetico") },
            "corte" => throw new HttpRequestException("conexión cortada"),
            "tiempo agotado" => throw new TaskCanceledException("30 s", new TimeoutException()),
            _ => ruta == "/users/me" ? MercadoLibreSimulado.Json("{}") : null!
        };
        using var app = App();
        using var navegador = Navegador(app);
        var (state, _) = await ConectarAsync(navegador);

        Assert.Contains("No se pudo completar la conexión: Mercado Libre no respondió como se esperaba.", await VolverAsync(navegador, Autorizada(state)));
        Assert.Equal(0, await CuentasAsync());
    }

    [Fact]
    public async Task SiLaPersonaRechaza_SeDiceEnCastellano_YElTextoDeLaDireccionNoSeMuestra()
    {
        using var app = App();
        using var navegador = Navegador(app);

        var rechazo = await VolverAsync(navegador, "error=access_denied&error_description=The+user+has+denied+access");
        Assert.Contains("No se autorizó el acceso en Mercado Libre", rechazo);
        Assert.DoesNotContain("The user has denied access", rechazo);

        Assert.DoesNotContain("Llamá al 0800", await VolverAsync(navegador, "error=otro&error_description=Llam%C3%A1+al+0800"));
    }
}
