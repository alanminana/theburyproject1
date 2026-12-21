using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Configuración → Dólar: permisos, antiforgery, renderizado y carga manual por HTTP.
/// Ningún caso consulta un proveedor externo (las pruebas no ejecutan "Actualizar ahora" con permiso).
/// </summary>
[Collection("HttpIntegration.4")]
public class MonedaCotizacionesHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string UsuarioSinPermisos = "usuario-inexistente-sin-permisos";
    private readonly CustomWebApplicationFactory _factory;

    public MonedaCotizacionesHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await RolesPermisosSeeder.SeedAsync(context, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var html = await client.GetStringAsync("/ConfiguracionMoneda");
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success, "La pantalla no incluye el token antiforgery.");
        return token.Groups[1].Value;
    }

    [Theory]
    [InlineData(Roles.Administrador, new[] { "moneda.updaterate", "moneda.view" })]
    [InlineData(Roles.Gerente, new string[0])]
    [InlineData(Roles.Vendedor, new string[0])]
    [InlineData(Roles.Cajero, new string[0])]
    [InlineData(Roles.Contador, new string[0])]
    public async Task Seed_AsignaLosPermisosDeMonedaSoloDondeCorresponde(string rol, string[] esperados)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var roleId = await context.Roles.Where(r => r.Name == rol).Select(r => r.Id).SingleAsync();

        var claims = await context.RolPermisos
            .Where(p => p.RoleId == roleId && p.ClaimValue.StartsWith("moneda."))
            .Select(p => p.ClaimValue)
            .OrderBy(c => c)
            .ToArrayAsync();

        Assert.Equal(esperados.Order().ToArray(), claims);
    }

    /// <summary>Cada vista tiene su URL y dibuja solo lo suyo; un enlace viejo con filtro del historial sigue abriendo el historial.</summary>
    [Theory]
    [InlineData("", "hoy", "Dólar de hoy", "El blue es solo informativo")]
    [InlineData("?tab=hoy", "hoy", "Dólar de hoy", "El sistema usa este dólar")]
    [InlineData("?tab=inexistente", "hoy", "Dólar de hoy", "El sistema usa este dólar")]
    [InlineData("?tab=ajustes", "ajustes", "Ajustes del dólar", "Actualización automática")]
    [InlineData("?tab=precios", "precios", "Precios en dólares", "Los precios están en pesos")]
    [InlineData("?tab=historial", "historial", "Historial del dólar", "Consultas a la fuente")]
    [InlineData("?tipo=Blue", "historial", "Historial del dólar", "Consultas a la fuente")]
    public async Task Pantalla_CadaVistaDibujaSoloLoSuyo(string query, string vista, string titulo, string texto)
    {
        using var client = _factory.CreateClient();

        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/ConfiguracionMoneda" + query));

        Assert.Matches($"<h1[^>]*>{titulo}</h1>", html);
        Assert.Contains($"data-dolar-vista=\"{vista}\"", html);
        Assert.Contains(texto, html);
        foreach (var (marca, propia) in new[]
                 {
                     ("data-dolar-situacion", "hoy"), ("data-config-resumen", "ajustes"),
                     ("data-moneda-modo", "precios"), ("data-moneda-consultas", "historial")
                 })
            Assert.Equal(propia == vista, html.Contains(marca));
        // Ninguna ventana se abre sola al entrar.
        Assert.DoesNotContain("data-dialogo-al-cargar", html);
    }

    [Fact]
    public async Task Dashboard_IncluyeLaTarjetaDeCotizaciones()
    {
        using var client = _factory.CreateClient();

        var respuesta = await client.GetAsync("/Dashboard");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
        Assert.Contains("data-dolar-card", html);
        Assert.Contains("dolar-cotizacion.css", html);
        Assert.DoesNotContain("No se pudieron cargar las cotizaciones", html);
    }

    [Theory]
    [InlineData("/ConfiguracionMoneda/Actualizar")]
    [InlineData("/ConfiguracionMoneda/CargarManual")]
    [InlineData("/ConfiguracionMoneda/FinalizarManual")]
    [InlineData("/ConfiguracionMoneda/ConfirmarRechazada")]
    [InlineData("/ConfiguracionMoneda/GuardarConfiguracion")]
    public async Task SinPermiso_NingunaAccionNiLaPantallaSonAccesibles(string url)
    {
        using var client = _factory.CreateClientWithUserId(UsuarioSinPermisos);

        var post = await client.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string>()));
        var get = await client.GetAsync("/ConfiguracionMoneda");

        foreach (var respuesta in new[] { post, get })
            Assert.True(respuesta.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect,
                $"{url}: se esperaba acceso denegado y llegó {(int)respuesta.StatusCode}.");
    }

    [Fact]
    public async Task CargaManual_SinTokenAntiforgery_SeRechaza()
    {
        using var client = _factory.CreateClient();

        var respuesta = await client.PostAsync("/ConfiguracionMoneda/CargarManual",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["Manual.Compra"] = "1600" }));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task CargaManual_InterpretaDecimalesYHoraDeArgentina_YConservaElFormularioSiFalla()
    {
        using var client = _factory.CreateClient();
        var token = await TokenAsync(client);

        var invalida = await client.PostAsync("/ConfiguracionMoneda/CargarManual", Formulario(token, motivo: "no"));
        var htmlError = WebUtility.HtmlDecode(await invalida.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, invalida.StatusCode);
        Assert.Contains("No se guardaron los cambios", htmlError);
        Assert.Contains("value=\"1575.5\"", htmlError);

        var valida = await client.PostAsync("/ConfiguracionMoneda/CargarManual", Formulario(token, "Cotización del banco"));
        var html = WebUtility.HtmlDecode(await valida.Content.ReadAsStringAsync());
        Assert.Contains("Cotización manual registrada", html);
        Assert.Contains("$ 1.575,50", html);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var guardada = await context.CotizacionesDolar.SingleAsync(c => c.Origen == OrigenCotizacionDolar.Manual);
        Assert.Equal(1575.5m, guardada.Compra);
        // 23:30 en Argentina (UTC-3) son las 02:30 del día siguiente en UTC.
        Assert.Equal(new DateTime(2099, 1, 2, 2, 30, 0), guardada.ManualHastaUtc);
        // Con el servicio de auditoría real: el evento se guarda junto con la carga.
        var evento = await context.SeguridadEventosAuditoria.SingleAsync(e => e.Accion == "CargaManualDolar");
        Assert.Contains("Cotización del banco", evento.Detalle);

        static FormUrlEncodedContent Formulario(string token, string motivo) => new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Manual.Compra"] = "1575.50",
            ["Manual.Vigencia"] = "fecha",
            ["Manual.VigenteHasta"] = "2099-01-01T23:30",
            ["Manual.Motivo"] = motivo,
            ["Manual.ConfirmaVariacion"] = "false"
        });
    }
}
