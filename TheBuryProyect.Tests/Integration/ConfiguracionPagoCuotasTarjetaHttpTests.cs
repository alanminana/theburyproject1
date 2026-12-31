using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// D7, «Editar cuotas», por el pipeline HTTP real (antiforgery, permisos, binding, servicio y vista): sin configuracion.update no cambia
/// nada; lo escrito llega sin signo y el servidor lo pone; un rechazo vuelve a abrir la ventana de esa tarjeta con lo escrito y sin
/// guardar ninguna cuota.
/// </summary>
[Collection("HttpIntegration.1")]
public class ConfiguracionPagoCuotasTarjetaHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private sealed record Tarjeta(int MedioId, int TarjetaId, int UnPago, int Tres, int Seis);

    private async Task<AppDbContext> ContextoAsync()
    {
        var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
    }

    /// <summary>Una tarjeta propia de cada prueba (la base es de la clase): 1 pago sin recargo, 3 cuotas +10 %, 6 cuotas +20 %.</summary>
    private async Task<Tarjeta> SembrarAsync(string nombre)
    {
        await using var ctx = await ContextoAsync();
        var medio = await ctx.ConfiguracionesPago.FirstOrDefaultAsync(m => m.TipoPago == TipoPago.TarjetaCredito);
        if (medio == null)
        {
            medio = new ConfiguracionPago { TipoPago = TipoPago.TarjetaCredito, Nombre = "Tarjeta de crédito", Activo = true };
            ctx.ConfiguracionesPago.Add(medio);
            await ctx.SaveChangesAsync();
        }
        var tarjeta = new ConfiguracionTarjeta { ConfiguracionPagoId = medio.Id, NombreTarjeta = nombre, TipoTarjeta = TipoTarjeta.Credito, Activa = true, PermiteCuotas = true };
        ctx.ConfiguracionesTarjeta.Add(tarjeta);
        await ctx.SaveChangesAsync();
        ConfiguracionPagoPlan Plan(int cuotas, decimal ajuste) => new()
        {
            ConfiguracionPagoId = medio.Id, ConfiguracionTarjetaId = tarjeta.Id, TipoPago = TipoPago.TarjetaCredito, CantidadCuotas = cuotas,
            Activo = true, TipoAjuste = TipoAjustePagoPlan.Porcentaje, AjustePorcentaje = ajuste, Orden = cuotas
        };
        var planes = new[] { Plan(1, 0m), Plan(3, 10m), Plan(6, 20m) };
        ctx.ConfiguracionPagoPlanes.AddRange(planes);
        await ctx.SaveChangesAsync();
        return new Tarjeta(medio.Id, tarjeta.Id, planes[0].Id, planes[1].Id, planes[2].Id);
    }

    private async Task<Dictionary<int, decimal>> AjustesAsync(Tarjeta t)
    {
        await using var ctx = await ContextoAsync();
        return await ctx.ConfiguracionPagoPlanes.AsNoTracking()
            .Where(p => p.ConfiguracionTarjetaId == t.TarjetaId)
            .ToDictionaryAsync(p => p.Id, p => p.AjustePorcentaje);
    }

    private static async Task<string> TokenAsync(HttpClient client, string ruta)
    {
        var match = Regex.Match(await client.GetStringAsync(ruta), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "Sin token antiforgery.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static FormUrlEncodedContent Formulario(Tarjeta t, string token, params (int PlanId, string Sentido, string? Porcentaje)[] filas)
    {
        var datos = new List<KeyValuePair<string, string>>
        {
            new("__RequestVerificationToken", token),
            new("ConfiguracionPagoId", t.MedioId.ToString()),
            new("ConfiguracionTarjetaId", t.TarjetaId.ToString())
        };
        for (var i = 0; i < filas.Length; i++)
        {
            datos.Add(new($"Filas[{i}].PlanId", filas[i].PlanId.ToString()));
            datos.Add(new($"Filas[{i}].Sentido", filas[i].Sentido));
            if (filas[i].Porcentaje != null)
                datos.Add(new($"Filas[{i}].Porcentaje", filas[i].Porcentaje!));
        }
        return new FormUrlEncodedContent(datos);
    }

    [Fact]
    public async Task SinPermisoDeCambiar_SeRechazaYNoCambiaNada()
    {
        var t = await SembrarAsync("Visa sin permiso");
        await factory.SeedUserWithConfiguracionViewOnlyPermissionAsync();
        using var client = factory.CreateClientWithUserId(CustomWebApplicationFactory.PunitorioNoAccessUserId);
        var token = await TokenAsync(client, "/Identity/Account/Login");

        var respuesta = await client.PostAsync("/ConfiguracionPago/EditarCuotasTarjeta",
            Formulario(t, token, (t.Tres, "Descuento", "5"), (t.Seis, "Ninguno", null)));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        var ajustes = await AjustesAsync(t);
        Assert.Equal(10m, ajustes[t.Tres]);
        Assert.Equal(20m, ajustes[t.Seis]);
    }

    [Fact]
    public async Task Guardado_ElServidorPoneElSigno_YAvisaArriba()
    {
        var t = await SembrarAsync("Visa guardada");
        await factory.SeedUserWithConfiguracionActualizaAsync();
        using var client = factory.CreateClientWithUserId(CustomWebApplicationFactory.ConfiguracionActualizaUserId);
        var token = await TokenAsync(client, $"/ConfiguracionPago/MediosPago?medioId={t.MedioId}");

        var respuesta = await client.PostAsync("/ConfiguracionPago/EditarCuotasTarjeta", Formulario(t, token,
            (t.UnPago, "Ninguno", null), (t.Tres, "Recargo", "10"), (t.Seis, "Descuento", "7,5")));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains($"medioId={t.MedioId}", respuesta.Headers.Location?.ToString());
        var ajustes = await AjustesAsync(t);
        Assert.Equal(0m, ajustes[t.UnPago]);
        Assert.Equal(10m, ajustes[t.Tres]);
        Assert.Equal(-7.5m, ajustes[t.Seis]);

        var html = WebUtility.HtmlDecode(await client.GetStringAsync(respuesta.Headers.Location!.ToString()));
        Assert.Contains("Se guardaron las cuotas de Visa guardada: 1 cambio.", html);
        Assert.DoesNotMatch("data-medios-cuotas-rechazo=\"[^\"]", html);
        Assert.DoesNotContain("data-cfg-rechazo", html);
    }

    [Fact]
    public async Task Rechazado_NoGuardaNinguna_YReabreLaVentanaConLoEscrito()
    {
        var t = await SembrarAsync("Visa rechazada");
        await factory.SeedUserWithConfiguracionActualizaAsync();
        using var client = factory.CreateClientWithUserId(CustomWebApplicationFactory.ConfiguracionActualizaUserId);
        var token = await TokenAsync(client, $"/ConfiguracionPago/MediosPago?medioId={t.MedioId}");

        var respuesta = await client.PostAsync("/ConfiguracionPago/EditarCuotasTarjeta", Formulario(t, token,
            (t.UnPago, "Recargo", "5"), (t.Tres, "Descuento", "100"), (t.Seis, "Recargo", "20")));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        var ajustes = await AjustesAsync(t);
        Assert.Equal(0m, ajustes[t.UnPago]);
        Assert.Equal(10m, ajustes[t.Tres]);

        var crudo = await client.GetStringAsync(respuesta.Headers.Location!.ToString());
        var html = WebUtility.HtmlDecode(crudo);
        var dialogo = Regex.Match(html, $"<dialog id=\"medios-cuotas-{t.TarjetaId}\".*?</dialog>", RegexOptions.Singleline).Value;
        Assert.Contains("data-cfg-rechazo", dialogo);
        Assert.Contains("Editar las cuotas de Visa rechazada", dialogo);
        const string motivo = "3 cuotas: el descuento tiene que ser menor que 100 %.";
        Assert.Contains(motivo, dialogo);
        // El motivo se dice una vez, en la ventana: arriba no queda un aviso suelto.
        Assert.Equal(1, Regex.Matches(html, Regex.Escape(motivo)).Count);
        Assert.DoesNotContain("role=\"alert\"", dialogo);
        // Lo escrito vuelve en cada cuota, con la que hay que corregir; lo guardado sigue siendo lo que trae la ventana al abrirla de nuevo.
        var rechazo = Regex.Match(crudo, $"<dialog id=\"medios-cuotas-{t.TarjetaId}\"[^>]*data-medios-cuotas-rechazo=\"([^\"]+)\"");
        Assert.True(rechazo.Success, "La ventana no vuelve abierta.");
        using (var datos = System.Text.Json.JsonDocument.Parse(WebUtility.HtmlDecode(rechazo.Groups[1].Value)))
        {
            Assert.Equal(t.Tres, datos.RootElement.GetProperty("error").GetInt32());
            var escrito = datos.RootElement.GetProperty("escrito");
            Assert.Equal("Recargo", escrito.GetProperty(t.UnPago.ToString()).GetProperty("sentido").GetString());
            Assert.Equal("5", escrito.GetProperty(t.UnPago.ToString()).GetProperty("porcentaje").GetString());
            Assert.Equal("Descuento", escrito.GetProperty(t.Tres.ToString()).GetProperty("sentido").GetString());
            Assert.Equal("100", escrito.GetProperty(t.Tres.ToString()).GetProperty("porcentaje").GetString());
        }
        Assert.Contains($"<tr data-medios-cuota=\"{t.Tres}\">", dialogo);
        Assert.Contains("name=\"Filas[1].Porcentaje\"", dialogo);
        Assert.Matches("value=\"10\"\\s", dialogo);

        // El borrador es de esa respuesta: al volver a entrar la ventana no se abre sola.
        Assert.Matches("data-medios-cuotas-rechazo=\"\"", await client.GetStringAsync($"/ConfiguracionPago/MediosPago?medioId={t.MedioId}"));
        Assert.DoesNotMatch("data-medios-cuotas-rechazo=\"[^\"]", await client.GetStringAsync($"/ConfiguracionPago/MediosPago?medioId={t.MedioId}"));
    }
}
