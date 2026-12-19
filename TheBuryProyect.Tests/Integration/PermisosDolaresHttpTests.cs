using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tanda de permisos de dólares (2026-12-19), por HTTP y con intentos directos: las operaciones con dólares billete exigen caja.dolares en el
/// atributo de cada acción (además de caja.movements y el padrón), descartar un cobro declarado no lo exige (nunca bloquea un cierre), y la página de
/// la autorización general de la instalación (A10) ya no existe. Un rechazo no produce efectos.
/// </summary>
[Collection("HttpIntegration.4")]
public sealed class PermisosDolaresHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory;

    public PermisosDolaresHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        await _factory.SeedUsuariosPermisosDolaresAsync();
        await _factory.SeedUserWithVentaSinDescuentoAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<(int Movimientos, int Pendientes, int Traslados)> HuellaDolaresAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await context.MovimientosCajaDolares.CountAsync(), await context.CobrosDolaresPendientes.CountAsync(),
            await context.TrasladosDolares.CountAsync());
    }

    [Theory]
    [InlineData("/CajaDolares/RegistrarMovimiento?aperturaId=1", false)]
    [InlineData("/CajaDolares/Recibir?ventaId=1", false)]
    [InlineData("/CajaDolares/Trasladar?aperturaId=1", false)]
    [InlineData("/CajaDolares/RegistrarMovimiento", true)]
    [InlineData("/CajaDolares/Recibir", true)]
    [InlineData("/CajaDolares/Declarar", true)]
    [InlineData("/CajaDolares/Trasladar", true)]
    [InlineData("/CajaDolares/RecibirTraslado", true)]
    [InlineData("/CajaDolares/AnularTraslado", true)]
    public async Task CajeroConMovimientosSinCajaDolares_NoOperaDolaresBillete_NiPorPostDirecto(string url, bool post)
    {
        var antes = await HuellaDolaresAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.DolaresCajeroSinPermisoUserId);

        var respuesta = post
            ? await client.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["AperturaCajaId"] = "1", ["aperturaId"] = "1", ["ventaId"] = "1", ["id"] = "1", ["MontoUsd"] = "10",
                ["Tipo"] = "0", ["Concepto"] = "0", ["IdempotencyKey"] = Guid.NewGuid().ToString(), ["motivo"] = "intento directo"
            }))
            : await client.GetAsync(url);

        Assert.True(respuesta.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect,
            $"{url}: se esperaba acceso denegado y llegó {(int)respuesta.StatusCode}.");
        if (respuesta.StatusCode == HttpStatusCode.Redirect)
            Assert.Contains("AccessDenied", respuesta.Headers.Location?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(antes, await HuellaDolaresAsync());
    }

    [Fact]
    public async Task DescartarUnCobroDeclarado_NoExigeCajaDolares_LlegaALaAccion()
    {
        // Sin cobro declarado la acción responde «ya se resolvió» (redirección a la operación), no acceso denegado: el permiso de dólares
        // no la bloquea, así quien cierra la caja siempre puede resolver el pendiente.
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.DolaresCajeroSinPermisoUserId);

        var respuesta = await client.PostAsync("/CajaDolares/Descartar", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["id"] = "999999", ["ventaId"] = "999999", ["motivo"] = "se cobró en pesos"
        }));

        Assert.NotEqual(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.DoesNotContain("AccessDenied", respuesta.Headers.Location?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CajeroConCajaDolares_PasaElAtributo()
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.DolaresCajeroConPermisoUserId);

        var respuesta = await client.GetAsync("/CajaDolares/RegistrarMovimiento?aperturaId=999999");

        Assert.NotEqual(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.DoesNotContain("AccessDenied", respuesta.Headers.Location?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    // ---------------------------------------------------------------- Créditos en dólares en Crédito personal (L2, D-2)

    private async Task<bool> GlobalHabilitadoAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await context.ConfiguracionesMoneda.AsNoTracking().Where(c => c.Id == ConfiguracionMoneda.IdUnico)
            .Select(c => c.CreditosEnDolaresHabilitados).SingleAsync();
    }

    private static string Token(string html) =>
        WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);

    [Fact]
    public async Task CreditosDolares_QuienTieneConfiguracionUpdate_LosCambiaDesdeCreditoPersonal_ConMotivoYAuditoria()
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.DolaresConfiguraCreditosUserId);
        var pagina = await client.GetAsync("/ConfiguracionPago/CreditoPersonal");
        Assert.Equal(HttpStatusCode.OK, pagina.StatusCode);
        var html = await pagina.Content.ReadAsStringAsync();
        Assert.Contains("data-creditos-dolares", html);
        Assert.Contains("data-form-global", html);
        Assert.DoesNotContain("AUTORIZAR", html);
        var antes = await GlobalHabilitadoAsync();
        const string motivo = "Prueba HTTP de la sección de Crédito personal";

        async Task<HttpResponseMessage> CambiarAsync(bool habilitar, string texto) =>
            await client.PostAsync("/ConfiguracionPago/CreditosDolaresGlobal", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = Token(html), ["habilitar"] = habilitar.ToString().ToLowerInvariant(), ["motivo"] = texto
            }));

        try
        {
            var respuesta = await CambiarAsync(!antes, motivo);

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            var destino = respuesta.Headers.Location?.ToString() ?? string.Empty;
            Assert.Contains("/ConfiguracionPago/CreditoPersonal", destino, StringComparison.OrdinalIgnoreCase);
            Assert.EndsWith("#s8", destino);
            Assert.Equal(!antes, await GlobalHabilitadoAsync());
            using var scope = _factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.True(await context.SeguridadEventosAuditoria.AsNoTracking().AnyAsync(e =>
                e.Accion == HabilitacionCreditosDolares.AccionGlobal && e.Detalle!.Contains(motivo)));
        }
        finally
        {
            await CambiarAsync(antes, "Restituye el valor de la prueba");
        }
        Assert.Equal(antes, await GlobalHabilitadoAsync());
    }

    [Theory]
    [InlineData("/ConfiguracionPago/CreditosDolaresGlobal")]
    [InlineData("/ConfiguracionPago/CreditosDolaresPlan/1")]
    [InlineData("/ConfiguracionPago/CreditosDolaresCondiciones/1")]
    public async Task CreditosDolares_SinConfiguracionUpdate_NoSeCambianNiPorPostDirecto(string url)
    {
        var antes = await GlobalHabilitadoAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.DolaresCajeroConPermisoUserId);

        var respuesta = await client.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["habilitar"] = (!antes).ToString().ToLowerInvariant(), ["permiteDolares"] = "true", ["tasaMensualUsd"] = "10",
            ["motivo"] = "intento directo sin permiso"
        }));

        Assert.True(respuesta.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect,
            $"{url}: se esperaba acceso denegado y llegó {(int)respuesta.StatusCode}.");
        if (respuesta.StatusCode == HttpStatusCode.Redirect)
            Assert.Contains("AccessDenied", respuesta.Headers.Location?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(antes, await GlobalHabilitadoAsync());
    }

    [Theory]
    [InlineData("/Configuracion/CreditosDolares", false)]
    [InlineData("/Configuracion/CreditosDolares/Instalacion/Autorizar", true)]
    [InlineData("/Configuracion/CreditosDolares/Instalacion/Revocar", true)]
    [InlineData("/Configuracion/CreditosDolares/Global", true)]
    [InlineData("/CreditosDolares", false)]
    public async Task LaPaginaDeLaAutorizacionGeneral_YaNoExiste(string url, bool post)
    {
        using var client = _factory.CreateClient();

        var respuesta = post
            ? await client.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string> { ["motivo"] = "x", ["confirmacion"] = "AUTORIZAR" }))
            : await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    // ------------------------------------------------------------------ L5: monedas de la venta y del presupuesto

    [Fact]
    public async Task SinPermisoDePactar_NoSeOfreceLaOpcionDeDolares_YLaVentaInformaSusTresMonedas()
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.VentaSinDescuentoUserId);

        var cotizador = await client.GetStringAsync("/Cotizacion");
        Assert.DoesNotContain("data-cotizacion-moneda-opcion", cotizador);
        Assert.Contains("data-cotizacion-moneda-resumen", cotizador);

        // TestAuthHandler: el nombre de usuario de cualquier cliente de prueba es «testuser».
        await AbrirCajaAsync("testuser");
        var venta = await client.GetStringAsync("/Venta/Create");
        Assert.DoesNotContain($"name=\"MonedaComercial\" value=\"{(int)TheBuryProject.Models.Enums.CodigoMoneda.USD}\"", venta);
        Assert.Contains("data-venta-monedas", venta);
        Assert.Contains("<dt>Moneda de la venta</dt><dd>Pesos (ARS)</dd>", venta);
        Assert.Contains("se elige al confirmar, en pesos.", venta);
    }

    private async Task AbrirCajaAsync(string usuario)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (await context.AperturasCaja.AnyAsync(a => !a.Cerrada && a.UsuarioApertura == usuario))
            return;
        var caja = new Caja { Codigo = "CAJA-L5-" + Guid.NewGuid().ToString("N")[..6], Nombre = "Caja monedas de la venta", RowVersion = new byte[8] };
        context.Cajas.Add(caja);
        await context.SaveChangesAsync();
        context.AperturasCaja.Add(new AperturaCaja { CajaId = caja.Id, UsuarioApertura = usuario, MontoInicial = 0m, RowVersion = new byte[8] });
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task ConPermisoDePactar_ElCotizadorOfreceLaMonedaDelPresupuesto()
    {
        var client = _factory.CreateAuthenticatedClient();

        var cotizador = await client.GetStringAsync("/Cotizacion");

        Assert.Contains("data-cotizacion-moneda-opcion", cotizador);
    }
}
