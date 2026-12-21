using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Configuración → Dólar: la confirmación de variación de la carga manual aparece solo después
/// de que el servidor detecta la variación excesiva y vale únicamente para ese valor; sin moneda.configure, la
/// configuración se muestra como valores y no como controles deshabilitados. Base propia: carga cotizaciones manuales.
/// Ningún caso consulta un proveedor externo.
/// </summary>
[Collection("HttpIntegration.4")]
public class MonedaConfiguracionPantallaHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string UsuarioAdministrador = "test-moneda-administrador";
    private readonly CustomWebApplicationFactory _factory;

    public MonedaConfiguracionPantallaHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await RolesPermisosSeeder.SeedAsync(context, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());

        if (!await context.Users.AnyAsync(u => u.Id == UsuarioAdministrador))
        {
            var rolId = await context.Roles.Where(r => r.Name == Roles.Administrador).Select(r => r.Id).SingleAsync();
            context.Users.Add(new ApplicationUser
            {
                Id = UsuarioAdministrador,
                UserName = "test-moneda-administrador",
                NormalizedUserName = "TEST-MONEDA-ADMINISTRADOR",
                Email = "test-moneda-administrador@test.com",
                NormalizedEmail = "TEST-MONEDA-ADMINISTRADOR@TEST.COM",
                Activo = true,
                RowVersion = new byte[8]
            });
            await context.SaveChangesAsync();
            context.UserRoles.Add(new IdentityUserRole<string> { UserId = UsuarioAdministrador, RoleId = rolId });
            await context.SaveChangesAsync();
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CargaManual_ConfirmacionDeVariacion_ApareceSoloTrasElRechazoYValeParaEseValorYUsuario()
    {
        using var client = _factory.CreateClient();
        var token = await TokenAsync(client);

        // Sin cotización efectiva no hay variación que controlar.
        Assert.Contains("Cotización manual registrada", await PostarAsync(client, token, "1000", confirma: false));
        var inicial = WebUtility.HtmlDecode(await client.GetStringAsync("/ConfiguracionMoneda"));
        Assert.DoesNotContain("data-confirmar-variacion", inicial);
        Assert.DoesNotContain("name=\"Manual.ConfirmaVariacion\"", inicial);
        Assert.DoesNotContain("name=\"Manual.TokenVariacion\"", inicial);

        // Marcada de antemano, aun enviando el valor «confirmado» a mano, no saltea el control: se rechaza y recién ahí
        // aparece la confirmación, sin marcar y con la constancia del servidor.
        var anticipada = await PostarAsync(client, token, "2000", confirma: true, extra: new() { ["Manual.CompraConfirmada"] = "2000" });
        Assert.Contains("varía", anticipada);
        Assert.Contains("data-confirmar-variacion", anticipada);
        var casilla = Regex.Match(anticipada, "<input[^>]*type=\"checkbox\"[^>]*name=\"Manual.ConfirmaVariacion\"[^>]*>");
        Assert.True(casilla.Success, "Falta la casilla de confirmación de variación.");
        Assert.DoesNotContain("checked", casilla.Value);
        Assert.Matches("<dialog id=\"dolar-manual\"[^>]*data-dialogo-al-cargar", anticipada);
        var constancia = Constancia(anticipada);
        Assert.Equal(1000m, await CompraManualAbiertaAsync());

        // Constancia alterada, de un valor distinto o de otro usuario: vuelve a controlar.
        Assert.Contains("varía", await PostarAsync(client, token, "2000", confirma: true, extra: new() { ["Manual.TokenVariacion"] = constancia + "x" }));
        var otroValor = await PostarAsync(client, token, "2500", confirma: true, extra: new() { ["Manual.TokenVariacion"] = constancia });
        Assert.Contains("varía", otroValor);
        Assert.Contains("value=\"2500\"", otroValor);
        using (var otroUsuario = _factory.CreateClientWithUserId(UsuarioAdministrador))
        {
            var tokenOtro = await TokenAsync(otroUsuario);
            Assert.Contains("varía", await PostarAsync(otroUsuario, tokenOtro, "2000", confirma: true, extra: new() { ["Manual.TokenVariacion"] = constancia }));
        }
        Assert.Equal(1000m, await CompraManualAbiertaAsync());

        // Confirmación del mismo valor, con la constancia que emitió el servidor para este usuario: se registra.
        Assert.Contains("Cotización manual registrada",
            await PostarAsync(client, token, "2000", confirma: true, extra: new() { ["Manual.TokenVariacion"] = constancia }));
        Assert.Equal(2000m, await CompraManualAbiertaAsync());
    }

    [Fact]
    public async Task SinPermisoDeConfigurar_MuestraLaConfiguracionComoValores()
    {
        using var lectura = _factory.CreateClientWithUserId(UsuarioAdministrador);
        var ajustes = await HtmlAsync(lectura, "ajustes");
        var precios = await HtmlAsync(lectura, "precios");

        Assert.Contains("data-config-resumen", ajustes);
        Assert.Contains("Los precios no cambian hasta que alguien revise los importes y lo confirme.", precios);
        foreach (var html in new[] { ajustes, precios })
        {
            Assert.Contains("Solo lectura: tu rol no permite cambiar esta configuración.", html);
            Assert.DoesNotMatch("<fieldset[^>]*disabled", html);
            Assert.DoesNotContain("moneda:configure", html);
        }
        Assert.DoesNotContain("name=\"Config.FrecuenciaMinutos\"", ajustes);
        Assert.DoesNotContain("name=\"vueltoMaximoUsd\"", ajustes);
        Assert.DoesNotContain("name=\"automatica\"", precios);
        // Pasar los precios a dólares exige moneda.activate.
        Assert.DoesNotContain("tipo=Activacion", precios);

        // moneda.updaterate: puede actualizar y cargar.
        var hoy = await HtmlAsync(lectura, "hoy");
        Assert.Contains("Actualizar ahora", hoy);
        Assert.Contains("name=\"Manual.Compra\"", hoy);
        Assert.DoesNotContain("Solo lectura", hoy);

        using var superAdmin = _factory.CreateClient();
        var completo = await HtmlAsync(superAdmin, "ajustes");
        Assert.Contains("name=\"Config.FrecuenciaMinutos\"", completo);
        Assert.Contains("name=\"vueltoMaximoUsd\"", completo);
        Assert.Contains("data-erp-ayuda", completo);
        var preciosCompleto = await HtmlAsync(superAdmin, "precios");
        Assert.Contains("name=\"automatica\"", preciosCompleto);
        Assert.Contains("tipo=Activacion", preciosCompleto);
    }

    /// <summary>Un rechazo no pierde lo escrito: vuelve a la misma vista con la ventana abierta y lo guardado sin cambios.</summary>
    [Fact]
    public async Task Ajustes_SiElServidorRechaza_ReabreLaVentanaConLoEscrito()
    {
        using var client = _factory.CreateClient();
        var token = await TokenAsync(client);
        var antes = await ConfiguracionAsync();

        var configuracion = await EnviarAsync(client, "/ConfiguracionMoneda/GuardarConfiguracion", new()
        {
            ["__RequestVerificationToken"] = token,
            ["Config.RowVersion"] = Convert.ToBase64String(antes.RowVersion),
            ["Config.FuenteAutomatica"] = nameof(FuenteCotizacionDolar.DolarApi),
            ["Config.FrecuenciaMinutos"] = "180",
            ["Config.HorasVigenciaDato"] = "900",
            ["Config.VariacionMaximaPorcentaje"] = "12",
            ["Config.ActualizacionAutomatica"] = "false"
        });
        Assert.Contains("data-dolar-vista=\"ajustes\"", configuracion);
        Assert.Matches("<dialog id=\"dolar-automatica\"[^>]*data-dialogo-al-cargar", configuracion);
        Assert.DoesNotMatch("<dialog id=\"dolar-vuelto\"[^>]*data-dialogo-al-cargar", configuracion);
        Assert.Contains("value=\"900\"", configuracion);
        Assert.Contains("Ingresá entre 1 y 720 horas.", configuracion);

        // Más que el billete más grande, y con el motivo escrito.
        var vuelto = await EnviarAsync(client, "/ConfiguracionMoneda/GuardarVueltoDolares", new()
        {
            ["__RequestVerificationToken"] = token, ["vueltoMaximoUsd"] = "150", ["motivo"] = "Pedido de la gerencia"
        });
        Assert.Contains("data-dolar-vista=\"ajustes\"", vuelto);
        Assert.Matches("<dialog id=\"dolar-vuelto\"[^>]*data-dialogo-al-cargar", vuelto);
        Assert.Contains("value=\"150\"", vuelto);
        Assert.Contains("Pedido de la gerencia", vuelto);
        Assert.Contains("el billete más grande", vuelto);

        // Sin la versión no se guarda la forma de aplicación, y se vuelve a la vista de origen.
        var aplicacion = await EnviarAsync(client, "/ConversionMoneda/GuardarRevaluacion", new()
        {
            ["__RequestVerificationToken"] = token, ["automatica"] = "true"
        });
        Assert.Contains("data-dolar-vista=\"precios\"", aplicacion);
        Assert.Contains("El formulario está incompleto.", aplicacion);

        var despues = await ConfiguracionAsync();
        Assert.Equal((antes.HorasVigenciaDato, antes.VariacionMaximaPorcentaje, antes.VueltoMaximoUsd, antes.RevaluacionAutomatica),
            (despues.HorasVigenciaDato, despues.VariacionMaximaPorcentaje, despues.VueltoMaximoUsd, despues.RevaluacionAutomatica));
    }

    private static async Task<string> HtmlAsync(HttpClient client, string tab) =>
        WebUtility.HtmlDecode(await client.GetStringAsync($"/ConfiguracionMoneda?tab={tab}"));

    private async Task<ConfiguracionMoneda> ConfiguracionAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().ConfiguracionesMoneda.AsNoTracking().SingleAsync();
    }

    private static async Task<string> EnviarAsync(HttpClient client, string url, Dictionary<string, string> campos)
    {
        var respuesta = await client.PostAsync(url, new FormUrlEncodedContent(campos));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private async Task<decimal?> CompraManualAbiertaAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await context.CotizacionesDolar.AsNoTracking()
            .Where(c => c.Origen == OrigenCotizacionDolar.Manual && c.ManualFinalizadaUtc == null)
            .Select(c => (decimal?)c.Compra)
            .SingleOrDefaultAsync();
    }

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var html = await client.GetStringAsync("/ConfiguracionMoneda");
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success, "La pantalla no incluye el token antiforgery.");
        return token.Groups[1].Value;
    }

    private static string Constancia(string html)
    {
        var constancia = Regex.Match(html, "name=\"Manual.TokenVariacion\"\\s+value=\"([^\"]+)\"");
        Assert.True(constancia.Success, "Falta la constancia del rechazo por variación.");
        return constancia.Groups[1].Value;
    }

    private static async Task<string> PostarAsync(HttpClient client, string token, string compra, bool confirma,
        Dictionary<string, string>? extra = null)
    {
        var campos = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Manual.Compra"] = compra,
            ["Manual.Vigencia"] = "indefinida",
            ["Manual.Motivo"] = "Valor publicado por el banco",
            ["Manual.ConfirmaVariacion"] = confirma ? "true" : "false"
        };
        foreach (var (campo, valor) in extra ?? [])
            campos[campo] = valor;

        var respuesta = await client.PostAsync("/ConfiguracionMoneda/CargarManual", new FormUrlEncodedContent(campos));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }
}
