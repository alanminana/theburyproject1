using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// CFG-UX-01 por el pipeline HTTP real (antiforgery, permisos, binding y servicios): eliminar un medio y volver a agregarlo
/// recupera la misma fila; el recargo general de crédito personal sin configurar se muestra así y no pasa a 0 al guardar.
/// </summary>
[Collection("HttpIntegration.2")]
public class ConfiguracionPagoMedioRecuperacionHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory;

    public ConfiguracionPagoMedioRecuperacionHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public Task InitializeAsync() => _factory.SeedTestUserAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<AppDbContext> ContextoAsync()
    {
        var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
    }

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var login = await client.GetAsync("/Identity/Account/Login");
        var match = Regex.Match(await login.Content.ReadAsStringAsync(), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "Sin token antiforgery.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    /// <summary>Deja la fila del tipo en el estado pedido (la base es compartida por las pruebas de la clase).</summary>
    private async Task<int> PrepararMedioAsync(TipoPago tipo, string nombre, bool eliminado = false, decimal? tasaCreditoPersonal = null)
    {
        await using var ctx = await ContextoAsync();
        var medio = await ctx.ConfiguracionesPago.FirstOrDefaultAsync(c => c.TipoPago == tipo);
        if (medio == null)
        {
            medio = new ConfiguracionPago { TipoPago = tipo, Nombre = nombre };
            ctx.ConfiguracionesPago.Add(medio);
        }
        medio.Nombre = nombre;
        medio.IsDeleted = eliminado;
        medio.Activo = !eliminado;
        if (tipo == TipoPago.CreditoPersonal)
            medio.TasaInteresMensualCreditoPersonal = tasaCreditoPersonal;
        await ctx.SaveChangesAsync();
        return medio.Id;
    }

    [Fact]
    public async Task EliminarYVolverAAgregar_RecuperaLaMismaFila_YLoDiceSinErroresDeLaBase()
    {
        var id = await PrepararMedioAsync(TipoPago.Transferencia, "Transferencia bancaria");
        var client = _factory.CreateAuthenticatedClient();
        var token = await TokenAsync(client);

        var baja = await client.PostAsync($"/ConfiguracionPago/EliminarMedioPagoGlobal/{id}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.Redirect, baja.StatusCode);

        var alta = await client.PostAsync("/ConfiguracionPago/CrearMedioPagoGlobal", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["TipoPago"] = ((int)TipoPago.Transferencia).ToString(),
            ["Nombre"] = "Transferencia",
            ["Activo"] = "true",
            ["__RequestVerificationToken"] = token
        }));

        Assert.Equal(HttpStatusCode.Redirect, alta.StatusCode);
        Assert.Contains($"medioId={id}", alta.Headers.Location?.ToString());
        await using var ctx = await ContextoAsync();
        var fila = Assert.Single(await ctx.ConfiguracionesPago.Where(c => c.TipoPago == TipoPago.Transferencia).ToListAsync());
        Assert.Equal(id, fila.Id);
        Assert.False(fila.IsDeleted);
        Assert.True(fila.Activo);
        Assert.True(await ctx.SeguridadEventosAuditoria.AnyAsync(e => e.Accion == "MedioPagoGlobal" && e.Detalle!.StartsWith("Volvió a cargar el medio eliminado Transferencia")));

        // Otra vez el mismo tipo: se rechaza con el motivo, no con el error del índice.
        var repetida = await client.PostAsync("/ConfiguracionPago/CrearMedioPagoGlobal", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["TipoPago"] = ((int)TipoPago.Transferencia).ToString(),
            ["Nombre"] = "Otra",
            ["Activo"] = "true",
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, repetida.StatusCode);
        var pantalla = await (await client.GetAsync(repetida.Headers.Location)).Content.ReadAsStringAsync();
        Assert.Contains("Ya hay un medio de pago de este tipo", WebUtility.HtmlDecode(pantalla));
        Assert.DoesNotContain("IX_ConfiguracionesPago_TipoPago", pantalla);
    }

    [Fact]
    public async Task EliminarCreditoPersonal_ConPlanesActivos_VuelveAlMedioConElMotivo_YSinPlanesActivosSeElimina()
    {
        var id = await PrepararMedioAsync(TipoPago.CreditoPersonal, "Crédito personal", tasaCreditoPersonal: 3m);
        int planId;
        await using (var ctx = await ContextoAsync())
        {
            var plan = new ConfiguracionCreditoPersonalCuota { CantidadCuotas = 97, TasaMensual = 10m, Activo = true };
            ctx.ConfiguracionCreditoPersonalCuotas.Add(plan);
            await ctx.SaveChangesAsync();
            planId = plan.Id;
        }

        try
        {
            var client = _factory.CreateAuthenticatedClient();
            var token = await TokenAsync(client);
            var activos = 0;
            await using (var ctx = await ContextoAsync())
                activos = await ctx.ConfiguracionCreditoPersonalCuotas.CountAsync(c => c.Activo);

            var rechazo = await client.PostAsync($"/ConfiguracionPago/EliminarMedioPagoGlobal/{id}",
                new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));

            Assert.Equal(HttpStatusCode.Redirect, rechazo.StatusCode);
            Assert.Contains($"medioId={id}", rechazo.Headers.Location?.ToString());
            var pantalla = WebUtility.HtmlDecode(await (await client.GetAsync(rechazo.Headers.Location)).Content.ReadAsStringAsync());
            Assert.Contains($"No se puede eliminar el crédito personal: tiene {TheBuryProject.Helpers.TextoUi.Cantidad(activos, "plan activo", "planes activos")}.", pantalla);
            Assert.Contains("Configuración › Créditos y mora › Crédito personal", pantalla);
            await using (var ctx = await ContextoAsync())
            {
                var medio = await ctx.ConfiguracionesPago.SingleAsync(c => c.Id == id);
                Assert.False(medio.IsDeleted);
                Assert.True(medio.Activo);
            }

            // Sin planes activos, la baja sigue como siempre.
            List<int> desactivados;
            await using (var ctx = await ContextoAsync())
            {
                var planesActivos = await ctx.ConfiguracionCreditoPersonalCuotas.Where(c => c.Activo).ToListAsync();
                desactivados = planesActivos.Select(c => c.Id).ToList();
                planesActivos.ForEach(c => c.Activo = false);
                await ctx.SaveChangesAsync();
            }

            var baja = await client.PostAsync($"/ConfiguracionPago/EliminarMedioPagoGlobal/{id}",
                new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));

            Assert.Equal(HttpStatusCode.Redirect, baja.StatusCode);
            await using (var ctx = await ContextoAsync())
            {
                Assert.True((await ctx.ConfiguracionesPago.SingleAsync(c => c.Id == id)).IsDeleted);
                // Lo que estaba activo antes de la prueba vuelve a estarlo (la base es compartida por la clase).
                var restaurar = await ctx.ConfiguracionCreditoPersonalCuotas.Where(c => desactivados.Contains(c.Id) && c.Id != planId).ToListAsync();
                restaurar.ForEach(c => c.Activo = true);
                await ctx.SaveChangesAsync();
            }
        }
        finally
        {
            await using (var ctx = await ContextoAsync())
            {
                await ctx.ConfiguracionCreditoPersonalCuotas.Where(c => c.Id == planId).ExecuteDeleteAsync();
            }
            await PrepararMedioAsync(TipoPago.CreditoPersonal, "Crédito personal", tasaCreditoPersonal: 3m);
        }
    }

    private static Dictionary<string, string> FormularioCreditoPersonal(string token, string tasa) => new()
    {
        ["DefaultsGlobales.TasaMensual"] = tasa,
        ["DefaultsGlobales.GastosAdministrativos"] = "0",
        ["DefaultsGlobales.MinCuotas"] = "1",
        ["DefaultsGlobales.MaxCuotas"] = "12",
        ["__RequestVerificationToken"] = token
    };

    private static Match CampoRecargoGeneral(string html) =>
        Regex.Match(html, "<input[^>]*name=\"DefaultsGlobales.TasaMensual\"[^>]*>");

    [Fact]
    public async Task RecargoGeneralSinConfigurar_SeMuestraAsi_GuardarVacioLoConserva_YUnCeroSeGuarda()
    {
        await PrepararMedioAsync(TipoPago.CreditoPersonal, "Crédito personal", tasaCreditoPersonal: null);
        var client = _factory.CreateAuthenticatedClient();
        var token = await TokenAsync(client);

        var html = WebUtility.HtmlDecode(await (await client.GetAsync("/ConfiguracionPago/CreditoPersonal")).Content.ReadAsStringAsync());
        var campo = CampoRecargoGeneral(html);
        Assert.True(campo.Success);
        Assert.Contains("placeholder=\"Sin configurar\"", campo.Value);
        Assert.DoesNotContain("required", campo.Value);
        Assert.DoesNotContain("value=\"0\"", campo.Value);
        Assert.Contains("Recargo sin configurar", html);

        var vacio = await client.PostAsync("/ConfiguracionPago/CreditoPersonal", new FormUrlEncodedContent(FormularioCreditoPersonal(token, "")));
        Assert.Equal(HttpStatusCode.Redirect, vacio.StatusCode);
        await using (var ctx = await ContextoAsync())
            Assert.Null((await ctx.ConfiguracionesPago.SingleAsync(c => c.TipoPago == TipoPago.CreditoPersonal)).TasaInteresMensualCreditoPersonal);

        var cero = await client.PostAsync("/ConfiguracionPago/CreditoPersonal", new FormUrlEncodedContent(FormularioCreditoPersonal(token, "0")));
        Assert.Equal(HttpStatusCode.Redirect, cero.StatusCode);
        await using (var ctx = await ContextoAsync())
            Assert.Equal(0m, (await ctx.ConfiguracionesPago.SingleAsync(c => c.TipoPago == TipoPago.CreditoPersonal)).TasaInteresMensualCreditoPersonal);

        var configurado = CampoRecargoGeneral(WebUtility.HtmlDecode(await (await client.GetAsync("/ConfiguracionPago/CreditoPersonal")).Content.ReadAsStringAsync()));
        Assert.Contains("required", configurado.Value);
        Assert.Contains("value=\"0\"", configurado.Value);
    }

    [Fact]
    public async Task ConElMedioCreditoPersonalEliminado_GuardarLaPantallaSeRechazaConElMotivo()
    {
        await PrepararMedioAsync(TipoPago.CreditoPersonal, "Crédito personal", eliminado: true, tasaCreditoPersonal: 3m);
        var client = _factory.CreateAuthenticatedClient();
        var token = await TokenAsync(client);

        var respuesta = await client.PostAsync("/ConfiguracionPago/CreditoPersonal", new FormUrlEncodedContent(FormularioCreditoPersonal(token, "7")));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("Crédito personal está eliminado", WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
        await using var ctx = await ContextoAsync();
        Assert.Equal(3m, (await ctx.ConfiguracionesPago.SingleAsync(c => c.TipoPago == TipoPago.CreditoPersonal)).TasaInteresMensualCreditoPersonal);
        await PrepararMedioAsync(TipoPago.CreditoPersonal, "Crédito personal", tasaCreditoPersonal: 3m);
    }
}
