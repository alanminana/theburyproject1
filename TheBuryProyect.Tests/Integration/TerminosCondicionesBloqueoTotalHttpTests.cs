using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// SEG-BAJA: un usuario con cookie ya emitida que no aceptó los términos vigentes no puede hacer POST ni llamar APIs
/// (antes el middleware solo redirigía GET con Accept text/html).
/// </summary>
[Collection("HttpIntegration.2")]
public sealed class TerminosCondicionesBloqueoTotalHttpTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory = new() { ExigirTerminosEnTodasLasPeticiones = true };

    public void Dispose() => _factory.Dispose();

    private HttpClient Cliente() => _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task SinAceptar_NavegacionHtml_RedirigeAlLogin()
    {
        await _factory.SeedTestUserAsync();
        using var cliente = Cliente();
        using var req = new HttpRequestMessage(HttpMethod.Get, "/Proveedor/Index");
        req.Headers.Accept.ParseAdd("text/html");

        var resp = await cliente.SendAsync(req);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.StartsWith("/Identity/Account/Login", resp.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("POST", "/Proveedor/Create")]
    [InlineData("POST", "/api/cualquier-cosa")]
    [InlineData("PUT", "/api/cualquier-cosa")]
    [InlineData("DELETE", "/api/cualquier-cosa")]
    [InlineData("GET", "/api/cualquier-cosa")]
    public async Task SinAceptar_PostYApis_Responden403(string metodo, string url)
    {
        await _factory.SeedTestUserAsync();
        using var cliente = Cliente();
        using var req = new HttpRequestMessage(new HttpMethod(metodo), url);
        req.Headers.Accept.ParseAdd("application/json");
        if (metodo != "GET" && metodo != "DELETE") req.Content = new FormUrlEncodedContent(new Dictionary<string, string>());

        var resp = await cliente.SendAsync(req);

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        Assert.Contains("terminos_pendientes", await resp.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SinAceptar_LoginYHealth_NoSeBloquean()
    {
        await _factory.SeedTestUserAsync();
        using var cliente = Cliente();

        foreach (var url in new[] { "/Identity/Account/Login", "/Identity/Account/AccessDenied", "/health/live" })
        {
            var resp = await cliente.GetAsync(url);
            var cuerpo = await resp.Content.ReadAsStringAsync();
            Assert.DoesNotContain("terminos_pendientes", cuerpo);
        }
    }

    // El navegador manda solo los informes de la CSP, con la cookie de la sesión: en la pantalla de Términos se perdían con 403.
    [Fact]
    public async Task SinAceptar_InformeDeLaCsp_SeRecibe()
    {
        await _factory.SeedTestUserAsync();
        // Con la CSP apagada (el valor de la suite) el punto responde 404 por diseño.
        using var conCsp = _factory.WithWebHostBuilder(b => b.UseSetting("Csp:Mode", "Enforce"));
        using var cliente = conCsp.CreateClient();
        using var informe = new StringContent("{\"csp-report\":{\"violated-directive\":\"img-src\"}}", System.Text.Encoding.UTF8, "application/csp-report");

        var resp = await cliente.PostAsync("/csp-report", informe);

        Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
    }

    [Fact]
    public async Task TrasAceptar_PostYApis_YaNoLosBloqueaElMiddleware()
    {
        await _factory.SeedTestUserAsync();
        using (var scope = _factory.Services.CreateScope())
        {
            var terminos = scope.ServiceProvider.GetRequiredService<ITerminosCondicionesService>();
            await terminos.RegistrarAceptacionAsync(TestAuthHandler.UserId, "testuser", "Test");
        }
        using var cliente = Cliente();
        using var req = new HttpRequestMessage(HttpMethod.Post, "/Proveedor/Create") { Content = new FormUrlEncodedContent(new Dictionary<string, string>()) };
        req.Headers.Accept.ParseAdd("application/json");

        var resp = await cliente.SendAsync(req);

        Assert.DoesNotContain("terminos_pendientes", await resp.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// SEC-04: el área Identity no es una excepción. Con términos pendientes el perfil no se modifica y las páginas
    /// deshabilitadas no llegan a su 404 (responde antes el middleware), pero tampoco a ningún handler.
    /// </summary>
    [Fact]
    public async Task SinAceptar_PerfilYPaginasDeIdentity_NoSeEjecutan_YTrasAceptarElPerfilSiSeGuarda()
    {
        await _factory.SeedTestUserAsync();
        using var cliente = Cliente();
        const string perfil = "/Identity/Account/Manage";
        // El login está exento: es un token antiforgery válido para esta misma sesión, así que el rechazo es por los términos.
        var token = await TokenAsync(cliente, "/Identity/Account/Login");
        var antes = await CuentaAsync();

        foreach (var ruta in new[] { perfil, perfil + "/Index", perfil + "/ChangePassword", perfil + "/DeletePersonalData", perfil + "/ResetAuthenticator" })
        {
            using var post = await PostAsync(cliente, ruta, token);
            Assert.Equal(HttpStatusCode.Forbidden, post.StatusCode);
            Assert.Contains("terminos_pendientes", await post.Content.ReadAsStringAsync());

            using var get = new HttpRequestMessage(HttpMethod.Get, ruta);
            get.Headers.Accept.ParseAdd("text/html");
            using var pagina = await cliente.SendAsync(get);
            Assert.Equal(HttpStatusCode.Redirect, pagina.StatusCode);
            Assert.StartsWith("/Identity/Account/Login", pagina.Headers.Location!.OriginalString);
        }
        Assert.Equal(antes, await CuentaAsync());

        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ITerminosCondicionesService>()
                .RegistrarAceptacionAsync(TestAuthHandler.UserId, "testuser", "Test");

        // Control positivo: mismo pedido y mismo token, ya sin términos pendientes.
        using var borrado = await PostAsync(cliente, perfil + "/DeletePersonalData", token);
        Assert.Equal(HttpStatusCode.NotFound, borrado.StatusCode);
        Assert.Equal(antes, await CuentaAsync());
        using var guardado = await PostAsync(cliente, perfil, token);
        Assert.Equal(HttpStatusCode.Redirect, guardado.StatusCode);
        Assert.Contains("11 5555-0000", await CuentaAsync());
    }

    private static async Task<string> TokenAsync(HttpClient cliente, string ruta)
    {
        var html = await (await cliente.GetAsync(ruta)).Content.ReadAsStringAsync();
        return WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient cliente, string ruta, string token) =>
        cliente.PostAsync(ruta, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.PhoneNumber"] = "11 5555-0000",
            ["__RequestVerificationToken"] = token,
        }));

    private async Task<string> CuentaAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return JsonSerializer.Serialize(await db.Users.AsNoTracking().SingleAsync(u => u.Id == TestAuthHandler.UserId));
    }
}
