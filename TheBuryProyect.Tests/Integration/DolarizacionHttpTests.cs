using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Dolarización por HTTP fuera del laboratorio: permisos, antiforgery, pantallas y la declaración de la cotización que viaja con los
/// formularios. Desde la tanda de permisos de dólares (2026-12-19) activar la gobierna el permiso moneda.activate (sin autorización de la
/// instalación); las precondiciones del servicio (cotización válida, huella de la vista previa) siguen siendo las mismas.
/// </summary>
[Collection("HttpIntegration.4")]
public partial class DolarizacionHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string UsuarioSinPermisos = "usuario-inexistente-sin-permisos";
    private readonly CustomWebApplicationFactory _factory;

    public DolarizacionHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await RolesPermisosSeeder.SeedAsync(context, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData("/ConversionMoneda/VistaPrevia?tipo=Activacion")]
    [InlineData("/ConversionMoneda/Detalle/1")]
    [InlineData("/PreciosDolares")]
    [InlineData("/ConversionMoneda/Activar", true)]
    [InlineData("/ConversionMoneda/Revertir", true)]
    [InlineData("/ConversionMoneda/AplicarCotizacion", true)]
    [InlineData("/ConversionMoneda/GuardarRevaluacion", true)]
    [InlineData("/PreciosDolares/GuardarProducto", true)]
    [InlineData("/PreciosDolares/GuardarPrecioLista", true)]
    [InlineData("/PreciosDolares/GuardarServicio", true)]
    public async Task SinPermiso_NadaEsAccesible(string url, bool post = false)
    {
        using var client = _factory.CreateClientWithUserId(UsuarioSinPermisos);

        var respuesta = post
            ? await client.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string>()))
            : await client.GetAsync(url);

        Assert.True(respuesta.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect,
            $"{url}: se esperaba acceso denegado y llegó {(int)respuesta.StatusCode}.");
    }

    [Fact]
    public async Task SinCotizacionValida_LaActivacionSeMuestraBloqueadaYElPostNoCambiaNada()
    {
        using var client = _factory.CreateClient();

        var configuracion = await TextoAsync(client, "/ConfiguracionMoneda?tab=precios");
        Assert.Contains("Los precios están en pesos", configuracion);
        Assert.DoesNotContain("no está autorizada para operar en dólares", configuracion);

        var vista = await TextoAsync(client, "/ConversionMoneda/VistaPrevia?tipo=Activacion");
        Assert.Contains("No se puede ejecutar todavía", vista);
        Assert.Contains("No hay una cotización oficial válida.", vista);
        Assert.DoesNotContain("no está autorizada para operar en dólares", vista);
        Assert.DoesNotContain("name=\"ClaveOperacion\"", vista);

        var token = Antiforgery(await client.GetStringAsync("/ConfiguracionMoneda"));
        var respuesta = await client.PostAsync("/ConversionMoneda/Activar", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token, ["Huella"] = "ABC", ["ClaveOperacion"] = Guid.NewGuid().ToString(),
                ["Motivo"] = "Intento sin cotización válida", ["Confirmo"] = "true"
            }));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("No se aplicó ningún cambio", WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(ModoMonetario.Pesos, (await context.ConfiguracionesMoneda.SingleAsync()).Modo);
        Assert.Equal(0, await context.ConversionesMonetarias.CountAsync());
    }

    [Fact]
    public async Task Confirmacion_SinAntiforgery_SeRechaza()
    {
        using var client = _factory.CreateClient();

        var respuesta = await client.PostAsync("/ConversionMoneda/Activar",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["Motivo"] = "sin token" }));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Dolarizado_ElFormularioDeServiciosSoloGuardaSiDeclaraLaCotizacionAplicada()
    {
        await FijarModoAsync(dolarizado: true);
        try
        {
            using var client = _factory.CreateClient();
            var html = await client.GetStringAsync("/ServiciosVenta");
            var declarado = Regex.Match(html, "name=\"token-monetario\" content=\"([^\"]+)\"");
            Assert.True(declarado.Success, "En modo dolarizado la página debe declarar la cotización aplicada.");
            Assert.Contains("token-monetario.js", html);
            var antiforgery = Antiforgery(html);

            var sinDeclarar = await GuardarAsync(client, antiforgery, null, "6000");
            Assert.Contains("La cotización aplicada o el modo monetario cambiaron", sinDeclarar);
            Assert.Equal((5_000m, (decimal?)5m), await ServicioAsync());

            var vencida = await GuardarAsync(client, antiforgery, "1:999999", "6000");
            Assert.Contains("La cotización aplicada o el modo monetario cambiaron", vencida);
            Assert.Equal((5_000m, (decimal?)5m), await ServicioAsync());

            await GuardarAsync(client, antiforgery, declarado.Groups[1].Value, "6000");
            Assert.Equal((6_000m, (decimal?)6m), await ServicioAsync());
        }
        finally
        {
            await FijarModoAsync(dolarizado: false);
        }
    }

    private async Task<string> GuardarAsync(HttpClient client, string antiforgery, string? declarado, string precio)
    {
        var campos = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = antiforgery,
            ["Envios[0].Tipo"] = nameof(TipoServicioVenta.EnvioCiudad),
            ["Envios[0].Precio"] = precio,
            ["Envios[0].Costo"] = "3000",
            ["Envios[0].Activo"] = "true"
        };
        if (declarado != null)
            campos["TokenMonetario"] = declarado;

        var respuesta = await client.PostAsync("/ServiciosVenta/Guardar", new FormUrlEncodedContent(campos));
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private async Task<(decimal, decimal?)> ServicioAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var fila = await context.ServiciosVentaPrecios.AsNoTracking()
            .SingleAsync(s => s.Tipo == TipoServicioVenta.EnvioCiudad);
        return (fila.Precio, fila.PrecioUsd);
    }

    /// <summary>Deja el estado que produciría una conversión, sin pasar por ella (la compuerta la bloquea acá).</summary>
    private async Task FijarModoAsync(bool dolarizado)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var moneda = await context.ConfiguracionesMoneda.SingleAsync();
        moneda.Modo = dolarizado ? ModoMonetario.Dolarizado : ModoMonetario.Pesos;
        moneda.EpocaMonetaria = dolarizado ? 1 : 2;
        moneda.CompraAplicada = dolarizado ? 1000m : null;
        moneda.CotizacionAplicadaId = dolarizado ? 1 : null;

        var servicio = await context.ServiciosVentaPrecios
            .FirstOrDefaultAsync(s => s.Tipo == TipoServicioVenta.EnvioCiudad);
        if (servicio == null)
        {
            servicio = new ServicioVentaPrecio { Tipo = TipoServicioVenta.EnvioCiudad };
            context.ServiciosVentaPrecios.Add(servicio);
        }

        servicio.Precio = 5_000m;
        servicio.Costo = 3_000m;
        servicio.PrecioUsd = dolarizado ? 5m : null;
        servicio.CostoUsd = dolarizado ? 3m : null;

        context.ProyeccionSuspendida = true;
        await context.SaveChangesAsync();
    }

    // S-24 (rediseño de Catálogo): llegando desde Inventario, Precios en dólares ofrece «Volver a Inventario» y lo conserva al
    // guardar. Una dirección de otro sitio o de otro módulo no se ofrece ni se lleva.
    [Fact]
    public async Task PreciosDolares_DesdeInventario_OfreceVolver_YLoConservaAlGuardar()
    {
        using var client = _factory.CreateAuthenticatedClient();
        const string lista = "/Catalogo?tab=productos&searchTerm=TV";

        var conVuelta = await TextoAsync(client, "/PreciosDolares?volverA=" + Uri.EscapeDataString(lista));
        Assert.Contains("Volver a Inventario", conVuelta);
        Assert.Contains($"href=\"{lista}\"", conVuelta);
        foreach (var ajena in new[] { "https://ejemplo.com/Catalogo", "//ejemplo.com/Catalogo", "/Cliente" })
            Assert.DoesNotContain("Volver a Inventario", await TextoAsync(client, "/PreciosDolares?volverA=" + Uri.EscapeDataString(ajena)));

        // Sin importes el guardado se rechaza sin tocar nada, y vuelve al producto con la misma vuelta.
        async Task<string?> DestinoAsync(string volverA)
        {
            var token = Antiforgery(await client.GetStringAsync("/PreciosDolares"));
            var respuesta = await client.PostAsync("/PreciosDolares/GuardarProducto", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token, ["Id"] = "1", ["VolverA"] = volverA,
            }));
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            return respuesta.Headers.Location?.OriginalString;
        }

        Assert.Equal("/PreciosDolares/Producto/1?volverA=" + Uri.EscapeDataString(lista), await DestinoAsync(lista));
        Assert.Equal("/PreciosDolares/Producto/1", await DestinoAsync("https://ejemplo.com/Catalogo"));
    }

    private static async Task<string> TextoAsync(HttpClient client, string url) =>
        WebUtility.HtmlDecode(await client.GetStringAsync(url));

    private static string Antiforgery(string html)
    {
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success, "La pantalla no incluye el token antiforgery.");
        return token.Groups[1].Value;
    }
}
