using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;

namespace TheBuryProject.Tests.Integration;

// ---------------------------------------------------------------------------
// CRE-UX-01 — Configuración > Créditos y mora > «Ventas a crédito sin confirmar», extremo a extremo por HTTP real: la página se arma
// (plazo, interruptor apagado, simulación), quién la ve y quién guarda, antiforgery, rango del plazo y persistencia.
// La regla y la simulación las prueban BorradorCreditoVencimientoTests (SQLite) y VencimientoCreditosSqlServerTests.
// ---------------------------------------------------------------------------

[Collection("HttpIntegration.1")]
public class VencimientoCreditosHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Url = "/VencimientoCreditos";

    private readonly CustomWebApplicationFactory _factory;

    public VencimientoCreditosHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Index_SinPermiso_DevuelveForbidden()
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.NoPermsUserId);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task Index_ConPermisoDeEdicion_MuestraElPlazoEditableElInterruptorApagadoYLaSimulacion()
    {
        await _factory.SeedUserWithConfiguracionActualizaAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ConfiguracionActualizaUserId);

        var response = await client.GetAsync(Url);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("data-vencimiento-creditos", html);
        Assert.Contains("data-vencimiento-interruptor=\"apagado\"", html);
        Assert.Contains("data-vencimiento-simulacion", html);
        Assert.False(EsSoloLectura(InputDias(html)), "Con configuracion.update el plazo se puede editar.");
        // Un solo botón para enviar: el de guardar el plazo (la simulación no tiene «aplicar»).
        Assert.Single(Regex.Matches(Formulario(html), "type=\"submit\""));
        Assert.Single(Regex.Matches(html, "<form[^>]*action=\"/VencimientoCreditos"));
    }

    [Fact]
    public async Task Index_SoloConPermisoDeVer_MuestraElPlazoEnSoloLecturaYSinGuardar()
    {
        await _factory.SeedUserWithConfiguracionViewOnlyPermissionAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PunitorioNoAccessUserId);

        var response = await client.GetAsync(Url);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(EsSoloLectura(InputDias(html)), "Sin configuracion.update el plazo es de solo lectura.");
        Assert.Contains("data-vencimiento-simulacion", html);
        Assert.DoesNotContain("type=\"submit\"", Formulario(html));
    }

    [Fact]
    public async Task Guardar_SinTokenAntiforgery_SeRechazaSinCambiarNada()
    {
        await _factory.SeedUserWithConfiguracionActualizaAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ConfiguracionActualizaUserId);
        var antes = await PlazoGuardadoAsync();

        var response = await client.PostAsync(Url, new FormUrlEncodedContent(new Dictionary<string, string> { ["Dias"] = "21" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(antes, await PlazoGuardadoAsync());
    }

    [Fact]
    public async Task Guardar_SoloConPermisoDeVer_DevuelveForbiddenSinCambiarNada()
    {
        await _factory.SeedUserWithConfiguracionViewOnlyPermissionAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PunitorioNoAccessUserId);
        var token = await TokenAsync(client);
        var antes = await PlazoGuardadoAsync();

        var response = await client.PostAsync(Url, Formulario(token, "21"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(antes, await PlazoGuardadoAsync());
    }

    [Fact]
    public async Task Guardar_ConPermiso_GuardaElPlazoYVuelveALaPagina_YVacioLoDesactiva()
    {
        await _factory.SeedUserWithConfiguracionActualizaAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ConfiguracionActualizaUserId);

        var response = await client.PostAsync(Url, Formulario(await TokenAsync(client), "12"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal((int?)12, await PlazoGuardadoAsync());
        Assert.Contains("value=\"12\"", InputDias(await (await client.GetAsync(Url)).Content.ReadAsStringAsync()));

        response = await client.PostAsync(Url, Formulario(await TokenAsync(client), ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Null(await PlazoGuardadoAsync());
    }

    [Theory]
    [InlineData("91")]
    [InlineData("-1")]
    public async Task Guardar_FueraDeRango_VuelveConElErrorYNoGuarda(string dias)
    {
        await _factory.SeedUserWithConfiguracionActualizaAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ConfiguracionActualizaUserId);
        var antes = await PlazoGuardadoAsync();

        var response = await client.PostAsync(Url, Formulario(await TokenAsync(client), dias));
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("data-cfg-rechazado=\"si\"", html);
        Assert.Matches("id=\"Dias-error\"[^>]*>[^<]+<", html);
        Assert.Contains($"value=\"{dias}\"", InputDias(html));
        Assert.Equal(antes, await PlazoGuardadoAsync());
    }

    private async Task<int?> PlazoGuardadoAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await ctx.ConfiguracionesCredito.AsNoTracking().OrderBy(c => c.Id)
            .Select(c => c.DiasVencimientoBorradorCredito).FirstOrDefaultAsync();
    }

    private static FormUrlEncodedContent Formulario(string token, string dias) => new(new Dictionary<string, string>
    {
        ["__RequestVerificationToken"] = token,
        ["Dias"] = dias
    });

    private static string InputDias(string html)
    {
        var input = Regex.Match(html, "<input[^>]*name=\"Dias\"[^>]*>");
        Assert.True(input.Success, "La página no tiene el campo del plazo.");
        return input.Value;
    }

    private static bool EsSoloLectura(string input) => Regex.IsMatch(input, "\\sreadonly(=|\\s|>|/)");

    private static string Formulario(string html)
    {
        var form = Regex.Match(html, "<form[^>]*class=\"cfg-formulario\"[\\s\\S]*?</form>");
        Assert.True(form.Success, "La página no tiene el formulario del plazo.");
        return form.Value;
    }

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var html = await (await client.GetAsync(Url)).Content.ReadAsStringAsync();
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"", RegexOptions.CultureInvariant);
        Assert.True(match.Success, "No se encontró el token antiforgery.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }
}
