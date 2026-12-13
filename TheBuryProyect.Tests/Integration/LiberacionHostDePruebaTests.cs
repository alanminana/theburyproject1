using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Cada página renderizada vigila wwwroot (asp-append-version). ASP.NET no libera ese vigilante al cerrar el host: en un
/// servidor hay un solo host, pero la suite crea más de cien en el mismo proceso y Linux admite 128 por usuario.
/// </summary>
[Collection("HttpIntegration")]
public class LiberacionHostDePruebaTests
{
    [Fact]
    public async Task AlLiberarLaFactory_SeLiberaElVigilanteDeWwwroot()
    {
        var factory = new CustomWebApplicationFactory();
        var wwwroot = await RenderizarYObtenerWwwrootAsync(factory.Services, factory.CreateClient());

        await factory.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(() => wwwroot.Watch("css/*.css"));
    }

    [Fact]
    public async Task AlLiberarUnaDerivada_SeLiberaElSuyo_YNoElDeLaFactoryPadre()
    {
        await using var padre = new CustomWebApplicationFactory();
        var wwwrootPadre = await RenderizarYObtenerWwwrootAsync(padre.Services, padre.CreateClient());
        var derivada = padre.WithWebHostBuilder(b => b.UseSetting("Csp:Mode", "Enforce"));
        var wwwrootDerivada = await RenderizarYObtenerWwwrootAsync(derivada.Services, derivada.CreateClient());

        await derivada.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(() => wwwrootDerivada.Watch("css/*.css"));
        Assert.NotNull(wwwrootPadre.Watch("css/*.css"));
    }

    private static async Task<Microsoft.Extensions.FileProviders.IFileProvider> RenderizarYObtenerWwwrootAsync(
        IServiceProvider servicios, HttpClient cliente)
    {
        (await cliente.GetAsync("/Identity/Account/Login")).EnsureSuccessStatusCode();
        return servicios.GetRequiredService<IWebHostEnvironment>().WebRootFileProvider;
    }
}
