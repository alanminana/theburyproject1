using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TheBuryProject.Tests.Integration;

/// <summary>FE-D-007 (paginación fuera de rango en CambiosPrecios) y SignalR sin ruido de consola (flaky de E2E).</summary>
[Collection("HttpIntegration.4")]
public class P3PaginacionYSignalRTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public P3PaginacionYSignalRTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Theory]
    [InlineData("/CambiosPrecios?page=-1")]
    [InlineData("/CambiosPrecios?page=0&pageSize=-5")]
    [InlineData("/CambiosPrecios?page=1&pageSize=1000000")]
    public async Task CambiosPrecios_PaginacionFueraDeRango_NoRompe(string url)
    {
        await _factory.SeedTestUserAsync();
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var respuesta = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Fact]
    public void ClienteSignalR_NoEscribeSuPropioLogEnConsola()
    {
        var js = File.ReadAllText(ArchivoRepo("wwwroot", "js", "notificaciones.js"));

        Assert.Contains(".configureLogging(signalR.LogLevel.None)", js);
    }

    /// <summary>
    /// Sin argumentos, withAutomaticReconnect reintenta a los 0 ms. En Firefox ese reintento salía en medio de «Guardar» de Mi perfil
    /// con la cookie que se estaba renovando y la sesión se perdía (4 de 25 guardados).
    /// </summary>
    [Fact]
    public void ClienteSignalR_NoReconectaDeInmediato()
    {
        var js = File.ReadAllText(ArchivoRepo("wwwroot", "js", "notificaciones.js"));

        var plazos = Regex.Match(js, @"\.withAutomaticReconnect\(\[(\d+)[\d,\s]*\]\)");
        Assert.True(plazos.Success, "withAutomaticReconnect tiene que declarar sus plazos.");
        Assert.True(int.Parse(plazos.Groups[1].Value) >= 1000);
    }

    private static string ArchivoRepo(params string[] partes)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(new[] { dir!.FullName }.Concat(partes).ToArray());
    }
}
