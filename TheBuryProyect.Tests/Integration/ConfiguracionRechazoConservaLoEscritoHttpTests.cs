using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Prefijos y «Envíos y armados»: si el servidor rechaza un valor, la pantalla vuelve con todo lo que la persona escribió.
/// Antes redirigía y los demás campos volvían a lo guardado. El caso real es "1.500": el navegador lo acepta en un campo
/// numérico y el servidor lo rechaza por ambiguo.
/// </summary>
[Collection("HttpIntegration.3")]
public class ConfiguracionRechazoConservaLoEscritoHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private async Task<(HttpClient Client, Dictionary<string, string> Datos)> AbrirAsync(string ruta)
    {
        await factory.SeedUserWithConfiguracionActualizaAsync();
        var client = factory.CreateClientWithUserId(CustomWebApplicationFactory.ConfiguracionActualizaUserId);
        var token = Regex.Match(await client.GetStringAsync(ruta), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success, "No se encontró el token antiforgery.");
        return (client, new() { ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value) });
    }

    private static string Campo(string html, string id) => Regex.Match(html, $"<input[^>]*id=\"{id}\"[^>]*>").Value;

    [Fact]
    public async Task ServiciosVenta_ImporteAmbiguo_DevuelveLoEscritoYMarcaElCampo()
    {
        var (client, datos) = await AbrirAsync("/ServiciosVenta");
        foreach (var (grupo, esEnvio) in new[] { ("Envios", true), ("Armados", false) })
        {
            var tipos = TipoServicioVentaExtensions.Todos.Where(t => t.EsEnvio() == esEnvio).ToList();
            for (var i = 0; i < tipos.Count; i++)
            {
                datos[$"{grupo}[{i}].Tipo"] = tipos[i].ToString();
                datos[$"{grupo}[{i}].Precio"] = "0";
                datos[$"{grupo}[{i}].Costo"] = "0";
                datos[$"{grupo}[{i}].Activo"] = "true";
            }
        }
        datos["Envios[0].Precio"] = "4321.5";
        datos["Envios[1].Precio"] = "1.500";
        datos["Armados[2].Costo"] = "77";
        datos["Armados[1].Activo"] = "false";

        var respuesta = await client.PostAsync("/ServiciosVenta/Guardar", new FormUrlEncodedContent(datos));
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("value=\"4321.5\"", Campo(html, "envio-precio-0"));
        Assert.Contains("value=\"1.500\"", Campo(html, "envio-precio-1"));
        Assert.Contains("aria-invalid=\"true\"", Campo(html, "envio-precio-1"));
        Assert.DoesNotContain("aria-invalid", Campo(html, "envio-precio-0"));
        Assert.Contains("value=\"77\"", Campo(html, "armado-costo-2"));
        Assert.DoesNotContain("checked", Campo(html, "Armados_1__Activo"));
        Assert.Contains("data-cfg-rechazado=\"si\"", html);
        Assert.Contains("es ambiguo", html);

        using (var scope = factory.Services.CreateScope())
            Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>().ServiciosVentaPrecios.AnyAsync(s => s.Precio != 0m));

        // El aviso es de esa respuesta: al volver a entrar no reaparece.
        Assert.DoesNotContain("es ambiguo", WebUtility.HtmlDecode(await client.GetStringAsync("/ServiciosVenta")));
        client.Dispose();
    }

    [Fact]
    public async Task Prefijos_FormatoInvalido_DevuelveLoEscrito()
    {
        var (client, datos) = await AbrirAsync("/PrefijosNumeracion");
        var tipos = Enum.GetValues<TipoPrefijoNumeracion>();
        for (var i = 0; i < tipos.Length; i++)
        {
            datos[$"Items[{i}].Tipo"] = tipos[i].ToString();
            datos[$"Items[{i}].Prefijo"] = tipos[i].PrefijoPorDefecto();
        }
        datos["Items[0].Prefijo"] = "ZZ";
        datos["Items[1].Prefijo"] = "A--B";
        datos["Items[2].Prefijo"] = "";

        var respuesta = await client.PostAsync("/PrefijosNumeracion/Guardar", new FormUrlEncodedContent(datos));
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("value=\"ZZ\"", Campo(html, "prefijo-0"));
        Assert.Contains("value=\"A--B\"", Campo(html, "prefijo-1"));
        Assert.Contains("value=\"\"", Campo(html, "prefijo-2"));
        Assert.Contains("data-cfg-rechazado=\"si\"", html);
        Assert.Contains("no es válido", html);

        using (var scope = factory.Services.CreateScope())
            Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>().PrefijosNumeracion.AnyAsync());
        client.Dispose();
    }
}
