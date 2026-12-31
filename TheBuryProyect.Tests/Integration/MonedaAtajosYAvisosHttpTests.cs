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
/// Configuración › Dólar, D3 del plan de Configuración: «Cargar a mano» desde el chip del encabezado, que abre la ventana en Dólar de
/// hoy solo con moneda.updaterate; el aviso «Los precios usan otro dólar»; la confirmación al cambiar la fuente; un nombre por
/// operación; y el aviso de la vista previa de una conversión cuando el dólar no está al día. Base propia: publica cotizaciones y
/// cambia el modo, y cada caso deja las cotizaciones ocultas y el modo como estaba. Ningún caso consulta un proveedor externo.
/// </summary>
[Collection("HttpIntegration.4")]
public sealed class MonedaAtajosYAvisosHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string VentanaManualAbierta = "<dialog id=\"dolar-manual\"[^>]*data-dialogo-al-cargar";
    private readonly CustomWebApplicationFactory _factory;
    private readonly string _sfx = Guid.NewGuid().ToString("N")[..8];

    public MonedaAtajosYAvisosHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await RolesPermisosSeeder.SeedAsync(context, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ElChip_OfreceCargarAMano_SoloConPermisoDeActualizar()
    {
        using var conPermiso = await ClienteConPermisosAsync("moneda.view", "moneda.updaterate");
        using var soloVer = await ClienteConPermisosAsync("moneda.view");
        using var superAdmin = _factory.CreateClient();

        foreach (var cliente in new[] { conPermiso, superAdmin })
        {
            var chip = Encabezado(await LeerAsync(cliente, "/ConfiguracionMoneda?tab=ajustes"));
            Assert.Contains("Ver el dólar de hoy", chip);
            var enlace = Regex.Match(chip, "<a[^>]*data-cotizacion-cargar[^>]*>Cargar a mano</a>");
            Assert.True(enlace.Success, "El chip no ofrece «Cargar a mano».");
            Assert.Contains("href=\"/ConfiguracionMoneda?tab=hoy&cargar=1\"", enlace.Value);
        }

        var sinCargar = Encabezado(await LeerAsync(soloVer, "/ConfiguracionMoneda?tab=ajustes"));
        Assert.Contains("Ver el dólar de hoy", sinCargar);
        Assert.DoesNotContain("data-cotizacion-cargar", sinCargar);
        Assert.DoesNotContain("cargar=1", sinCargar);
    }

    /// <summary>El parámetro solo decide si la ventana se abre al llegar: un valor distinto de «1» abre la página como siempre.</summary>
    [Theory]
    [InlineData("/ConfiguracionMoneda?tab=hoy&cargar=1", true)]
    [InlineData("/ConfiguracionMoneda?cargar=1", true)]
    [InlineData("/ConfiguracionMoneda?tab=hoy", false)]
    [InlineData("/ConfiguracionMoneda?tab=hoy&cargar=si", false)]
    [InlineData("/ConfiguracionMoneda?tab=hoy&cargar=0", false)]
    public async Task CargarUno_AbreLaVentanaDeCargarAMano(string url, bool abierta)
    {
        using var client = await ClienteConPermisosAsync("moneda.view", "moneda.updaterate");

        var html = await LeerAsync(client, url);

        Assert.Contains("<dialog id=\"dolar-manual\"", html);
        Assert.Equal(abierta, Regex.IsMatch(html, VentanaManualAbierta));
        Assert.Equal(abierta ? 1 : 0, Regex.Matches(html, "data-dialogo-al-cargar").Count);
    }

    [Fact]
    public async Task CargarUno_SinPermisoDeActualizar_OEnOtraVista_NoAbreNinguna()
    {
        using var soloVer = await ClienteConPermisosAsync("moneda.view");
        var lectura = await LeerAsync(soloVer, "/ConfiguracionMoneda?tab=hoy&cargar=1");
        Assert.DoesNotContain("id=\"dolar-manual\"", lectura);
        Assert.DoesNotContain("data-dialogo-al-cargar", lectura);
        Assert.Contains("Solo lectura: tu rol no permite actualizar ni cargar cotizaciones.", lectura);

        using var superAdmin = _factory.CreateClient();
        foreach (var tab in new[] { "ajustes", "precios", "historial" })
        {
            var html = await LeerAsync(superAdmin, $"/ConfiguracionMoneda?tab={tab}&cargar=1");
            Assert.Contains($"data-dolar-vista=\"{tab}\"", html);
            Assert.DoesNotContain("id=\"dolar-manual\"", html);
            Assert.DoesNotContain("data-dialogo-al-cargar", html);
        }
    }

    /// <summary>Esc en una ventana con lo escrito pregunta antes de cerrarla: lo hace configuracion-general.js, común a Configuración.</summary>
    [Fact]
    public async Task LasVistasDelDolar_CarganLoComunDeConfiguracion()
    {
        using var client = _factory.CreateClient();
        foreach (var tab in new[] { "hoy", "ajustes", "precios", "historial" })
        {
            var html = await LeerAsync(client, $"/ConfiguracionMoneda?tab={tab}");
            Assert.Contains("/js/configuracion-general.js", html);
            Assert.Equal(tab is "hoy" or "ajustes", html.Contains("/js/dolar-configuracion.js", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Ajustes_OtraFuente_TraeQueCambia_YLaGuardadaNoPregunta()
    {
        var guardada = (await ConfiguracionAsync()).FuenteAutomatica;
        var otra = guardada == FuenteCotizacionDolar.DolarApi ? FuenteCotizacionDolar.Bluelytics : FuenteCotizacionDolar.DolarApi;
        using var client = _factory.CreateClient();

        var html = await LeerAsync(client, "/ConfiguracionMoneda?tab=ajustes");

        var formulario = Regex.Match(html, "<form[^>]*data-moneda-config[^>]*>").Value;
        Assert.Contains("data-confirm-title=\"Cambiar la fuente del dólar\"", formulario);
        Assert.Contains("data-confirm-label=\"Cambiar la fuente\"", formulario);
        Assert.Contains("data-confirm-tone=\"primary\"", formulario);
        Assert.DoesNotMatch("\\sdata-confirm=\"", formulario);
        Assert.Contains($"data-fuente-guardada=\"{guardada}\"", html);

        var opcionOtra = Regex.Match(html, $"<option[^>]*value=\"{otra}\"[^>]*>").Value;
        Assert.Contains($"data-confirmar-fuente=\"La fuente del dólar pasa de {guardada} a {otra}. Desde que guardes, el sistema usa el " +
            $"último valor que informó {otra}", opcionOtra);
        Assert.DoesNotMatch("data-confirmar-fuente=\"[^\"]", Regex.Match(html, $"<option[^>]*value=\"{guardada}\"[^>]*>").Value);
    }

    [Fact]
    public async Task DolarDeHoy_ConLosPreciosEnOtroDolar_AvisaYLlevaAPreciosEnDolares()
    {
        var antes = await ConfiguracionAsync();
        await OcultarCotizacionesAsync();
        try
        {
            await PublicarOficialAsync(1300m, DateTime.UtcNow.AddMinutes(-5));
            using var client = _factory.CreateClient();
            Assert.DoesNotContain("data-dolar-precios-otro", await LeerAsync(client, "/ConfiguracionMoneda?tab=hoy"));

            await ModoAsync(ModoMonetario.Dolarizado, 1200m, 1);
            var hoy = await LeerAsync(client, "/ConfiguracionMoneda?tab=hoy");
            var aviso = Regex.Match(hoy, "<div[^>]*data-dolar-precios-otro[\\s\\S]*?</a>").Value;
            Assert.Contains("alert-erp-info", aviso);
            Assert.Contains("Los precios usan otro dólar", aviso);
            Assert.Contains("Se calcularon con $ 1.200,00 y el sistema usa hoy $ 1.300,00.", aviso);
            Assert.Contains("href=\"/ConfiguracionMoneda?tab=precios\"", aviso);
            Assert.Contains("Distinto del que usan los precios", await LeerAsync(client, "/ConfiguracionMoneda?tab=precios"));

            await ModoAsync(ModoMonetario.Dolarizado, 1300m, 1);
            Assert.DoesNotContain("data-dolar-precios-otro", await LeerAsync(client, "/ConfiguracionMoneda?tab=hoy"));
        }
        finally
        {
            await ModoAsync(antes.Modo, antes.CompraAplicada, antes.EpocaMonetaria);
            await OcultarCotizacionesAsync();
        }
    }

    [Fact]
    public async Task VistaPrevia_ConUnDolarViejo_LoAvisaComoDolarDeHoy_YConUnoAlDiaNo()
    {
        await OcultarCotizacionesAsync();
        try
        {
            await PublicarOficialAsync(1250m, DateTime.UtcNow.AddDays(-10));
            using var client = _factory.CreateClient();
            Assert.Contains("Dato viejo", await LeerAsync(client, "/ConfiguracionMoneda?tab=hoy"));

            var vieja = await LeerAsync(client, "/ConversionMoneda/VistaPrevia?tipo=Activacion");
            var aviso = Regex.Match(vieja, "<section[^>]*data-cotizacion-vieja[\\s\\S]*?</section>").Value;
            Assert.Contains("alert-erp-warning", aviso);
            Assert.Contains("El dólar no está al día", aviso);
            Assert.Contains("El último dato es del", aviso);
            Assert.Contains("href=\"/ConfiguracionMoneda?tab=hoy\"", aviso);

            await PublicarOficialAsync(1260m, DateTime.UtcNow.AddMinutes(-5));
            var alDia = await LeerAsync(client, "/ConversionMoneda/VistaPrevia?tipo=Activacion");
            Assert.DoesNotContain("data-cotizacion-vieja", alDia);
            // Un nombre por operación: el título de la vista previa es el del botón que la abrió.
            Assert.Contains("Pasar los precios a dólares", alDia);
            Assert.DoesNotContain("Activar la dolarización", alDia);
        }
        finally
        {
            await OcultarCotizacionesAsync();
        }
    }

    private static string Encabezado(string html)
    {
        var bloque = Regex.Match(html, "<details class=\"cot-enc\"[\\s\\S]*?</details>").Value;
        Assert.False(string.IsNullOrEmpty(bloque), "El encabezado no muestra las cotizaciones.");
        return bloque;
    }

    private static async Task<string> LeerAsync(HttpClient client, string url)
    {
        var respuesta = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private async Task<ConfiguracionMoneda> ConfiguracionAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().ConfiguracionesMoneda.AsNoTracking().SingleAsync();
    }

    private async Task ModoAsync(ModoMonetario modo, decimal? compra, int epoca)
    {
        using var scope = _factory.Services.CreateScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<AppDbContext>().ConfiguracionesMoneda
            .Where(c => c.Id == ConfiguracionMoneda.IdUnico)
            .ExecuteUpdateAsync(c => c
                .SetProperty(x => x.Modo, modo)
                .SetProperty(x => x.CompraAplicada, compra)
                .SetProperty(x => x.EpocaMonetaria, epoca)));
    }

    private async Task PublicarOficialAsync(decimal compra, DateTime fechaDatoUtc)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.CotizacionesDolar.Add(new DolarCotizacion
        {
            Tipo = TipoDolar.Oficial, Fuente = (await ConfiguracionAsync()).FuenteAutomatica, Origen = OrigenCotizacionDolar.Automatica,
            Compra = compra, Venta = compra + 50m, FechaDatoUtc = fechaDatoUtc, RegistradaUtc = fechaDatoUtc, UltimaVerificacionUtc = fechaDatoUtc
        });
        await context.SaveChangesAsync();
    }

    private async Task OcultarCotizacionesAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().CotizacionesDolar.IgnoreQueryFilters()
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true));
    }

    private async Task<HttpClient> ClienteConPermisosAsync(params string[] permisos)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var nombre = $"MonAtajos_{string.Join("_", permisos.Select(p => p.Replace('.', '-')))}_{_sfx}";
        var roleId = Guid.NewGuid().ToString();
        context.Roles.Add(new IdentityRole { Id = roleId, Name = nombre, NormalizedName = nombre.ToUpperInvariant() });
        await context.SaveChangesAsync();
        foreach (var claim in permisos)
        {
            var partes = claim.Split('.', 2);
            var accion = await context.AccionesModulo.Include(a => a.Modulo)
                .SingleAsync(a => a.Modulo.Clave == partes[0] && a.Clave == partes[1]);
            context.RolPermisos.Add(new RolPermiso
            {
                RoleId = roleId, ModuloId = accion.ModuloId, AccionId = accion.Id,
                ClaimValue = claim, IsDeleted = false, RowVersion = new byte[8]
            });
        }
        await context.SaveChangesAsync();

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = $"u_{nombre}", Email = $"u_{nombre}@test.com", EmailConfirmed = true, Activo = true };
        Assert.True((await userManager.CreateAsync(user, "Test123!")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, nombre)).Succeeded);
        return _factory.CreateClientWithUserId(user.Id);
    }
}
