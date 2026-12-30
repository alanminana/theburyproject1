using System.Net;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Manual para imprimir del centro de ayuda (<c>/Ayuda/Manual</c>) y guías generales: el manual muestra solo las guías que el usuario puede ver,
/// respeta el módulo y el rol elegidos, y la guía «Primeros pasos» (sin permisos) la ve cualquiera con sesión y nadie sin sesión.
/// </summary>
[Collection("HttpIntegration.2")]
public sealed class AyudaManualHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public AyudaManualHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static async Task<string> HtmlAsync(HttpClient client, string url)
    {
        var respuesta = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ElManualDeUnVendedor_TieneSusGuias_YNoLasDelDolar()
    {
        await _factory.SeedUsuariosCircuitoAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoVendedorUserId);

        var html = await HtmlAsync(client, "/Ayuda/Manual");

        Assert.Contains("id=\"guia-primeros-pasos\"", html);
        Assert.Contains("id=\"guia-hacer-una-venta\"", html);
        Assert.Contains("id=\"guia-tres-monedas\"", html);
        Assert.DoesNotContain("id=\"guia-actualizar-cotizacion\"", html);
        Assert.DoesNotContain("id=\"guia-cargar-un-proveedor\"", html);
        // El índice enlaza cada guía que se imprime.
        Assert.Contains("href=\"#guia-hacer-una-venta\"", html);
        Assert.Contains("data-action=\"print\"", html);
    }

    [Fact]
    public async Task ElManual_NoSeConfundeConUnModulo_YFiltraPorModuloYRol()
    {
        await _factory.SeedTestUserAsync();
        await _factory.SeedUsuariosCircuitoAsync();
        using var client = _factory.CreateAuthenticatedClient();

        var completo = await HtmlAsync(client, "/Ayuda/Manual");
        Assert.Contains("Manual de uso", completo);
        Assert.Contains("id=\"guia-actualizar-cotizacion\"", completo);

        var ventas = await HtmlAsync(client, "/Ayuda/Manual?modulo=ventas");
        Assert.Contains("id=\"modulo-ventas\"", ventas);
        Assert.DoesNotContain("id=\"modulo-moneda\"", ventas);
        Assert.DoesNotContain("id=\"guia-primeros-pasos\"", ventas);

        // Lo que puede hacer un rol, visto por quien administra. La matriz de roles usa las claves de módulo y acción, que en la base de
        // prueba son inventadas: el rol no tiene ninguna guía de un módulo, y las generales entran igual para todos los roles.
        var deUnRol = await HtmlAsync(client, "/Ayuda/Manual?rol=TestCircuitoVendedorRole");
        Assert.Contains("id=\"guia-primeros-pasos\"", deUnRol);
        Assert.DoesNotContain("id=\"guia-hacer-una-venta\"", deUnRol);
        Assert.DoesNotContain("id=\"guia-actualizar-cotizacion\"", deUnRol);
        Assert.Contains("lo que puede hacer el rol TestCircuitoVendedorRole", deUnRol);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/Ayuda/Manual?modulo=inexistente")).StatusCode);
    }

    [Fact]
    public async Task LaGuiaGeneral_LaVeCualquierUsuarioConSesion_YNadieSinSesion()
    {
        await _factory.SeedUserWithTicketsVerAsync();
        using var conSesion = _factory.CreateClientWithUserId(CustomWebApplicationFactory.TicketsVerUserId);

        var manual = await HtmlAsync(conSesion, "/Ayuda/Manual");
        Assert.Contains("id=\"guia-primeros-pasos\"", manual);
        Assert.DoesNotContain("id=\"guia-hacer-una-venta\"", manual);
        Assert.Contains("Primeros pasos", await HtmlAsync(conSesion, "/Ayuda/Guia/primeros-pasos"));

        using var sinSesion = _factory.CreateAuthenticatedClient();
        sinSesion.DefaultRequestHeaders.Add(TestAuthHandler.AnonimoHeader, "1");
        foreach (var url in new[] { "/Ayuda/Guia/primeros-pasos", "/Ayuda/Manual" })
        {
            var respuesta = await sinSesion.GetAsync(url);
            Assert.NotEqual(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.DoesNotContain("Primeros pasos", await respuesta.Content.ReadAsStringAsync());
        }
    }
}
