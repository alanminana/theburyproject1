using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// DEF-14: «Conectar» terminaba en un 302 a Mercado Libre, que la CSP (form-action 'self') bloquea en Chromium y WebKit. Ahora
/// responde una página propia con un enlace; la política no cambia y la URL (lleva el state) no queda en cachés ni en registros.
/// </summary>
[Collection("HttpIntegration.2")]
public class MercadoLibreConectarHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private sealed class Registros : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Lineas { get; } = new();
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lineas.Enqueue(formatter(state, exception) + exception);
        public void Dispose() { }
    }

    private readonly Registros _registros = new();

    public Task InitializeAsync() => factory.SeedTestUserAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private WebApplicationFactory<Program> App(bool configurado = true, string csp = "Enforce") => factory.WithWebHostBuilder(b =>
    {
        b.UseSetting("Csp:Mode", csp);
        b.UseSetting("MercadoLibre:ClientId", configurado ? "cliente-sintetico" : "");
        b.UseSetting("MercadoLibre:ClientSecret", configurado ? "secreto-sintetico" : "");
        b.UseSetting("MercadoLibre:RedirectUri", configurado ? "https://erp.example.invalid/MercadoLibre/OAuthCallback" : "");
        b.ConfigureLogging(l => { l.SetMinimumLevel(LogLevel.Trace); l.AddFilter(null, LogLevel.Trace); l.AddProvider(_registros); });
    });

    private static HttpClient Cliente(WebApplicationFactory<Program> app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<HttpResponseMessage> ConectarAsync(HttpClient client)
    {
        var html = await client.GetStringAsync("/MercadoLibre");
        var token = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        return await client.PostAsync("/MercadoLibre/Conectar",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
    }

    [Fact]
    public async Task Conectar_MuestraElEnlaceALaAutorizacion_SinRedirigir_SinCache_YConLaCspIntacta()
    {
        using var app = App();
        using var client = Cliente(app);

        var r = await ConectarAsync(client);

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.True(r.Headers.CacheControl!.NoStore);
        Assert.Contains("form-action 'self';", r.Headers.GetValues("Content-Security-Policy").Single() + ";");
        var html = await r.Content.ReadAsStringAsync();
        var enlace = new Uri(WebUtility.HtmlDecode(
            Regex.Match(html, "<a class=\"btn primary\" href=\"([^\"]+)\"[^>]*>Continuar a Mercado Libre</a>").Groups[1].Value));
        Assert.Equal("https://auth.mercadolibre.com.ar/authorization", enlace.GetLeftPart(UriPartial.Path));
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(enlace.Query);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal("cliente-sintetico", query["client_id"]);
        Assert.Equal("https://erp.example.invalid/MercadoLibre/OAuthCallback", query["redirect_uri"]);
        var state = query["state"].ToString();
        using (var scope = app.Services.CreateScope())
            Assert.True(scope.ServiceProvider.GetRequiredService<IMercadoLibreAuthService>().ValidarState(state));

        Assert.DoesNotContain("secreto-sintetico", html);
        Assert.NotEmpty(_registros.Lineas);
        Assert.DoesNotContain(_registros.Lineas, l => l.Contains(state) || l.Contains(Uri.EscapeDataString(state)) || l.Contains("/authorization?"));
    }

    [Fact]
    public async Task Conectar_SinAntiforgery_SeRechaza_YPorGetNoExiste()
    {
        using var app = App();
        using var client = Cliente(app);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/MercadoLibre/Conectar", new FormUrlEncodedContent([]))).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.GetAsync("/MercadoLibre/Conectar")).StatusCode);
    }

    [Fact]
    public async Task Conectar_SinCredenciales_VuelveAConexionConElMotivo()
    {
        using var app = App(configurado: false);
        using var client = Cliente(app);

        // Sin credenciales el botón está deshabilitado, pero el formulario existe y el servidor decide igual.
        var r = await ConectarAsync(client);

        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal("/MercadoLibre", r.Headers.Location!.ToString());
        Assert.Contains("Mercado Libre no está configurado", WebUtility.HtmlDecode(await client.GetStringAsync("/MercadoLibre")));
    }
}
