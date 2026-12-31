using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Configuración → Prefijos por el pipeline HTTP real: el motivo de un rechazo va junto al documento que lo causó, y un prefijo
/// vacío no es un error (el servicio lo devuelve al original).
/// </summary>
[Collection("HttpIntegration.2")]
public class PrefijosNumeracionPantallaHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory;

    public PrefijosNumeracionPantallaHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync() => await _factory.SeedTestUserAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<HttpResponseMessage> GuardarAsync(HttpClient client, string? defecto = null, string valor = "")
    {
        var html = await client.GetStringAsync("/PrefijosNumeracion");
        var datos = Regex.Matches(html, "<input[^>]*name=\"(Items\\[\\d+\\]\\.\\w+|__RequestVerificationToken)\"[^>]*>")
            .Select(m => new KeyValuePair<string, string>(m.Groups[1].Value,
                defecto != null && m.Value.Contains($"data-defecto=\"{defecto}\"")
                    ? valor
                    : WebUtility.HtmlDecode(Regex.Match(m.Value, " value=\"([^\"]*)\"").Groups[1].Value)))
            .DistinctBy(c => c.Key) // la página trae un token por formulario
            .ToList();
        return await client.PostAsync("/PrefijosNumeracion/Guardar", new FormUrlEncodedContent(datos));
    }

    private async Task<int> GuardadosAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().PrefijosNumeracion.CountAsync();
    }

    // D6: con los tipos de documento sembrados, los prefijos de contrato y pagaré se muestran solo para leer, con el tipo que manda.
    [Fact]
    public async Task ConTiposDeDocumento_ContratoYPagareSonSoloLectura()
    {
        using (var scope = _factory.Services.CreateScope())
            await TheBuryProject.Services.Documentos.DocumentoSeeder.EnsureAsync(
                scope.ServiceProvider.GetRequiredService<AppDbContext>(), Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
        using var client = _factory.CreateAuthenticatedClient();

        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/PrefijosNumeracion"));

        Assert.Matches("<input[^>]*readonly=\"readonly\"[^>]*data-defecto=\"PAG\"|<input[^>]*data-defecto=\"PAG\"[^>]*readonly", html);
        Assert.Contains("el número lo pone el tipo de documento «Pagaré»", html);
        Assert.Contains("el número lo pone el tipo de documento «Contrato»", html);
        // Los demás siguen editables.
        Assert.DoesNotMatch("<input[^>]*readonly[^>]*data-defecto=\"GAR\"", html);
    }

    [Fact]
    public async Task Rechazo_VaJuntoAlDocumentoQueLoCauso()
    {
        using var client = _factory.CreateAuthenticatedClient();

        using var resp = await GuardarAsync(client, "GAR", "A--B");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var html = WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
        var id = Regex.Match(html, "id=\"(prefijo-\\d+)\"[^>]*data-defecto=\"GAR\"").Groups[1].Value;
        var errores = Regex.Matches(html, "<span[^>]*id=\"(prefijo-\\d+)-error\"[^>]*>([^<]+)</span>");
        var error = Assert.Single(errores);
        Assert.Equal(id, error.Groups[1].Value);
        Assert.Contains("«Garantía» no es válido", error.Groups[2].Value);
        Assert.Equal(0, await GuardadosAsync());
    }

    [Fact]
    public async Task SinTocarOVacio_SeAcepta_YNoGuardaNadaDistintoDelOriginal()
    {
        using var client = _factory.CreateAuthenticatedClient();

        using (var sinTocar = await GuardarAsync(client))
            Assert.Equal(HttpStatusCode.Redirect, sinTocar.StatusCode);
        using (var vacio = await GuardarAsync(client, "VTA", ""))
            Assert.Equal(HttpStatusCode.Redirect, vacio.StatusCode);

        var html = await client.GetStringAsync("/PrefijosNumeracion");
        Assert.Matches("<input(?=[^>]*data-defecto=\"VTA\")[^>]* value=\"VTA\"", html);
        Assert.Equal(0, await GuardadosAsync());
    }
}
