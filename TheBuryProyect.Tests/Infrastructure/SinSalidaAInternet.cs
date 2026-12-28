using System.Net;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Services.Interfaces;
using Xunit;

namespace TheBuryProject.Tests.Infrastructure;

/// <summary>
/// Ninguna prueba sale de la máquina: todo HttpClient sin handler propio pasa por un proxy en un puerto cerrado, salvo hacia el equipo local. Así un
/// cliente real (Mercado Libre, BCRA, cotización del dólar, lista oficial de localidades) que una prueba olvide reemplazar falla en el acto en vez de llamar al servicio verdadero.
/// </summary>
internal static class SinSalidaAInternet
{
    public static readonly Uri PuertoCerrado = new("http://127.0.0.1:9");

    [ModuleInitializer]
    internal static void Bloquear() => HttpClient.DefaultProxy = new WebProxy(PuertoCerrado) { BypassProxyOnLocal = true };
}

[Collection("HttpIntegration.4")]
public class SinSalidaAInternetTests(CustomWebApplicationFactory app) : IClassFixture<CustomWebApplicationFactory>
{
    [Theory]
    [InlineData("https://api.mercadolibre.com/")]
    [InlineData("https://auth.mercadolibre.com.ar/")]
    [InlineData("https://api.bcra.gob.ar/")]
    [InlineData("https://apis.datos.gob.ar/georef/api/")]
    public void LosServiciosExternos_VanAlPuertoCerrado(string url)
    {
        Assert.Equal(SinSalidaAInternet.PuertoCerrado, HttpClient.DefaultProxy.GetProxy(new Uri(url)));
        Assert.True(HttpClient.DefaultProxy.IsBypassed(new Uri("http://127.0.0.1:5000/")));
    }

    [Fact]
    public async Task ElClienteRealDeMercadoLibre_NoLlegaAMercadoLibre()
    {
        Assert.Equal(SinSalidaAInternet.PuertoCerrado, HttpClient.DefaultProxy.GetProxy(new Uri("https://api.mercadolibre.com/")));
        using var scope = app.Services.CreateScope();

        var error = await Record.ExceptionAsync(() =>
            scope.ServiceProvider.GetRequiredService<IMercadoLibreApiClient>().GetCurrentUserAsync("token-inventado"));

        Assert.NotNull(error);
        Assert.Contains("127.0.0.1:9", error.ToString());
    }

    [Fact]
    public async Task ElClienteRealDeGeoref_NoLlegaALaApiDelEstado()
    {
        using var scope = app.Services.CreateScope();

        var error = await Record.ExceptionAsync(() =>
            scope.ServiceProvider.GetRequiredService<TheBuryProject.Services.Geografia.IGeorefCliente>().DescargarAsync(CancellationToken.None));

        Assert.IsType<TheBuryProject.Services.Geografia.GeorefException>(error);
        Assert.Contains("127.0.0.1:9", error.ToString());
    }
}
