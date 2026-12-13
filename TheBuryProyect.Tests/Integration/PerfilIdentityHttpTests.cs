using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// /Identity/Account/Manage respondía 500 ("sections have been defined but have not been rendered ... Manage/_Layout"):
/// la app reemplaza la página de perfil por una propia con el layout del sistema.
/// </summary>
[Collection("HttpIntegration.4")]
public class PerfilIdentityHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public PerfilIdentityHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Theory]
    [InlineData("/Identity/Account/Manage")]
    [InlineData("/Identity/Account/Manage/Index")]
    public async Task Perfil_Autenticado_Responde200_ConElLayoutDelSistema(string ruta)
    {
        await _factory.SeedTestUserAsync();
        var client = _factory.CreateAuthenticatedClient();

        var response = await client.GetAsync(ruta);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("id=\"profile-form\"", html);
        Assert.Contains("name=\"Input.PhoneNumber\"", html);
        Assert.Contains("value=\"testuser\"", html);
        Assert.Contains("__RequestVerificationToken", html);
        // El menú de usuario enlaza al perfil.
        Assert.Matches("role=\"menuitem\"[^>]*href=\"/Identity/Account/Manage", html);
    }

    [Fact]
    public async Task Perfil_Anonimo_NoSeSirve()
    {
        var client = _factory.CreateAuthenticatedClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.AnonimoHeader, "1");

        var response = await client.GetAsync("/Identity/Account/Manage");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Perfil_GuardaElTelefono_YRechazaUnoInvalido()
    {
        await _factory.SeedTestUserAsync();
        var client = _factory.CreateAuthenticatedClient();
        const string ruta = "/Identity/Account/Manage";

        var invalido = await PostAsync(client, ruta, "abc");
        Assert.Equal(HttpStatusCode.OK, invalido.StatusCode);
        Assert.Contains("aria-invalid=\"true\"", await invalido.Content.ReadAsStringAsync());

        var valido = await PostAsync(client, ruta, "11 5555-0000");
        Assert.Equal(HttpStatusCode.Redirect, valido.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var telefono = await db.Users.Where(u => u.Id == TestAuthHandler.UserId).Select(u => u.PhoneNumber).SingleAsync();
        Assert.Equal("11 5555-0000", telefono);
    }

    /// <summary>
    /// El paquete Identity.UI trae su propio _ValidationScriptsPartial, que fuera de Development carga un CDN y agrega scripts
    /// en línea sin nonce: la CSP los bloquea. El perfil debe usar el del sistema, con los archivos locales.
    /// </summary>
    [Fact]
    public async Task Perfil_ConCsp_SoloCargaScriptsLocales_YNingunoEnLineaSinNonce()
    {
        await _factory.SeedTestUserAsync();
        using var conCsp = _factory.WithWebHostBuilder(b => b.UseSetting("Csp:Mode", "ReportOnly"));

        var html = await conCsp.CreateClient().GetStringAsync("/Identity/Account/Manage");

        var scripts = Regex.Matches(html, "<script\\b[^>]*>").Select(m => m.Value).ToList();
        Assert.All(scripts.Where(s => s.Contains("src=")), s => Assert.Matches("src=\"/(?!/)", s));
        Assert.All(scripts.Where(s => !s.Contains("src=")), s => Assert.Contains("nonce=\"", s));
        Assert.Contains(scripts, s => s.Contains("/lib/jquery-validation/dist/jquery.validate.min.js"));
        Assert.Contains(scripts, s => s.Contains("/js/jquery-validate-messages-es.js"));
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string ruta, string telefono)
    {
        var html = await client.GetStringAsync(ruta);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        return await client.PostAsync(ruta, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.PhoneNumber"] = telefono,
            ["__RequestVerificationToken"] = token
        }));
    }
}
