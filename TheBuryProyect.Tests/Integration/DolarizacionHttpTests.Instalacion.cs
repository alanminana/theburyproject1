using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Tests.Integration;

/// <summary>A10: la pantalla y los endpoints de autorización de la instalación (solo SuperAdmin, con confirmación, motivo y declaración).</summary>
public partial class DolarizacionHttpTests
{
    private const string RutaCreditosDolares = "/Configuracion/CreditosDolares";

    private async Task<ConfiguracionMoneda> ConfiguracionEnBaseAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await context.ConfiguracionesMoneda.AsNoTracking().FirstAsync();
    }

    /// <summary>Deja la instalación como nueva (escritura directa a la base: no pasa por la barrera de guardado a propósito, es la limpieza de la prueba).</summary>
    private async Task RestablecerInstalacionAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.ConfiguracionesMoneda.ExecuteUpdateAsync(s => s
            .SetProperty(c => c.InstalacionDolaresAutorizada, false)
            .SetProperty(c => c.InstalacionDolaresCambiadaPor, (string?)null)
            .SetProperty(c => c.InstalacionDolaresCambiadaUtc, (DateTime?)null)
            .SetProperty(c => c.InstalacionDolaresPrimeraAutorizacionUtc, (DateTime?)null));
    }

    [Fact]
    public async Task Instalacion_LaPantallaMuestraElEstadoCerrado_YLosAvisosDeCriteriosPendientes()
    {
        using var client = _factory.CreateClient();

        var html = await TextoAsync(client, RutaCreditosDolares);

        Assert.Contains("data-instalacion-dolares", html);
        Assert.Contains("data-autorizada=\"false\"", html);
        Assert.Contains("Cerrada (nunca autorizada)", html);
        Assert.Contains("data-form-autorizar", html);
        Assert.Contains("data-criterios-pendientes", html);
        Assert.Contains("Aunque se autorice, fuera del laboratorio siguen cerradas", html);
        // Etapa 2 (E-08): los pagos mixtos y las devoluciones en la moneda pagada ya no figuran como bloqueados.
        Assert.Contains("Los pagos en pesos y dólares billete y las devoluciones en la moneda pagada ya están disponibles", html);
        Assert.DoesNotContain("pagos mixtos, cuenta corriente", html);
        Assert.DoesNotContain("data-form-revocar", html);
    }

    [Theory]
    [InlineData("/Instalacion/Autorizar")]
    [InlineData("/Instalacion/Revocar")]
    public async Task Instalacion_SinPermisoNiRol_NoSePuedeCambiar(string accion)
    {
        using var client = _factory.CreateClientWithUserId(UsuarioSinPermisos);

        var respuesta = await client.PostAsync(RutaCreditosDolares + accion, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["motivo"] = "Intento sin permiso", ["declaraAprobaciones"] = "true", ["confirmacion"] = "AUTORIZAR"
        }));

        Assert.True(respuesta.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect or HttpStatusCode.BadRequest,
            $"Se esperaba acceso denegado y llegó {(int)respuesta.StatusCode}.");
        Assert.False((await ConfiguracionEnBaseAsync()).InstalacionDolaresAutorizada);
    }

    [Fact]
    public async Task Instalacion_SuperAdmin_AutorizaConConfirmacion_YRevoca_ConAuditoria_YSinConfirmacionNoHaceNada()
    {
        try
        {
            using var client = _factory.CreateClient();
            var token = Antiforgery(await TextoAsync(client, RutaCreditosDolares));

            // Sin la palabra de confirmación, o sin la declaración, no cambia nada.
            await client.PostAsync(RutaCreditosDolares + "/Instalacion/Autorizar", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token, ["motivo"] = "Activación aprobada", ["declaraAprobaciones"] = "true", ["confirmacion"] = "si"
            }));
            await client.PostAsync(RutaCreditosDolares + "/Instalacion/Autorizar", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token, ["motivo"] = "Activación aprobada", ["confirmacion"] = "AUTORIZAR"
            }));
            Assert.False((await ConfiguracionEnBaseAsync()).InstalacionDolaresAutorizada);

            await client.PostAsync(RutaCreditosDolares + "/Instalacion/Autorizar", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token, ["motivo"] = "Activación aprobada", ["declaraAprobaciones"] = "true", ["confirmacion"] = "AUTORIZAR"
            }));
            var autorizada = await ConfiguracionEnBaseAsync();
            Assert.True(autorizada.InstalacionDolaresAutorizada);
            Assert.NotNull(autorizada.InstalacionDolaresPrimeraAutorizacionUtc);
            Assert.False(string.IsNullOrWhiteSpace(autorizada.InstalacionDolaresCambiadaPor));

            var html = await TextoAsync(client, RutaCreditosDolares);
            Assert.Contains("data-autorizada=\"true\"", html);
            Assert.Contains("data-form-revocar", html);
            Assert.Contains("Activación aprobada", html);   // historial

            await client.PostAsync(RutaCreditosDolares + "/Instalacion/Revocar", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = Antiforgery(html), ["motivo"] = "Se suspende por ahora"
            }));
            Assert.False((await ConfiguracionEnBaseAsync()).InstalacionDolaresAutorizada);
            Assert.Contains("Revocada", await TextoAsync(client, RutaCreditosDolares));
        }
        finally
        {
            await RestablecerInstalacionAsync();
        }
    }
}
