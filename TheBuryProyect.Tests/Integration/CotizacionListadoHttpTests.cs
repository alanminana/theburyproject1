using System.Net;

namespace TheBuryProject.Tests.Integration;

/// <summary>Cotizaciones guardadas sobre la vista Razor real: lo que la búsqueda en vivo (erp-listado.js) necesita de la respuesta.</summary>
[Collection("HttpIntegration.4")]
public sealed class CotizacionListadoHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory;

    public CotizacionListadoHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public Task InitializeAsync() => _factory.SeedTestUserAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Parcial_DevuelveSoloLaRegionQueLaPantallaReemplaza()
    {
        var pantalla = await LeerAsync("/Cotizacion/Listado?busqueda=luna");
        Assert.Contains("data-listado=\"cotizaciones-resultados\"", pantalla);
        Assert.Single(pantalla.Split("<div id=\"cotizaciones-resultados\"").Skip(1));

        // Entera traería estilos con el nonce de otra respuesta, que la política de seguridad de la página rechaza.
        var parcial = await LeerAsync("/Cotizacion/Listado?busqueda=luna&parcial=true");
        Assert.StartsWith("<div id=\"cotizaciones-resultados\"", parcial.TrimStart());
        Assert.DoesNotContain("<html", parcial);
        // Los enlaces de la región conservan la búsqueda y llevan a la pantalla completa.
        Assert.Contains("busqueda=luna", parcial);
        Assert.DoesNotContain("parcial", parcial);
    }

    private async Task<string> LeerAsync(string url)
    {
        var respuesta = await _factory.CreateAuthenticatedClient().GetAsync(url);
        var html = await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.StatusCode == HttpStatusCode.OK, $"{respuesta.StatusCode} en {url}: {html}");
        return html;
    }
}
