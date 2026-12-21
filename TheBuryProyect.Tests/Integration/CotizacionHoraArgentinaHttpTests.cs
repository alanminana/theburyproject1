using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Cotizaciones a las 22:30 de Argentina del 10/11 (en UTC ya es 11/11): la que vence el 10 todavía se puede pasar a venta, en el detalle,
/// en el listado y en los importes que pide el diálogo, y el filtro por fecha encuentra lo guardado esa noche.
/// </summary>
[Collection("HttpIntegration.4")]
public sealed class CotizacionHoraArgentinaHttpTests(FactoryRelojFranjaCritica factory) : IClassFixture<FactoryRelojFranjaCritica>
{
    [Fact]
    public async Task LaQueVenceHoy_SePuedePasarAVentaHastaLaNoche()
    {
        var (hoy, ayer) = (await SembrarAsync("COT-HA-HOY", new DateTime(2026, 11, 10)), await SembrarAsync("COT-HA-AYER", new DateTime(2026, 11, 9)));

        var vigente = await LeerAsync($"/Cotizacion/Detalles/{hoy}");
        Assert.Contains("Vence hoy.", vigente);
        Assert.Contains("La podés pasar a venta durante todo el día de hoy.", vigente);
        Assert.Contains("id=\"cotizacion-btn-convertir\"", vigente);

        var vencida = await LeerAsync($"/Cotizacion/Detalles/{ayer}");
        Assert.Contains("Venció el 09/11/2026: ya no se puede pasar a venta.", vencida);
        Assert.DoesNotContain("id=\"cotizacion-btn-convertir\"", vencida);

        var porVencer = await LeerAsync("/Cotizacion/Listado?busqueda=COT-HA-&vista=PorVencer&parcial=true");
        Assert.Contains("COT-HA-HOY", porVencer);
        Assert.Contains("Vence hoy", porVencer);
        Assert.DoesNotContain("COT-HA-AYER", porVencer);
        Assert.Contains("COT-HA-AYER", await LeerAsync("/Cotizacion/Listado?busqueda=COT-HA-&vista=Vencidas&parcial=true"));

        // El filtro usa el mismo día que se ve en la columna «Fecha».
        var delDia = await LeerAsync("/Cotizacion/Listado?busqueda=COT-HA-&fechaDesde=2026-11-10&fechaHasta=2026-11-10&parcial=true");
        Assert.Contains("COT-HA-HOY", delDia);
        Assert.Contains("10/11/2026", delDia);
        Assert.DoesNotContain("COT-HA-HOY", await LeerAsync("/Cotizacion/Listado?busqueda=COT-HA-&fechaDesde=2026-11-11&fechaHasta=2026-11-11&parcial=true"));
    }

    private async Task<int> SembrarAsync(string numero, DateTime vence)
    {
        await factory.SeedTestUserAsync();
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cotizacion = new Cotizacion
        {
            Numero = numero, Fecha = FactoryRelojFranjaCritica.InstanteUtc.UtcDateTime, Estado = EstadoCotizacion.Emitida, NombreClienteLibre = "Mostrador",
            Subtotal = 100m, TotalBase = 100m, FechaVencimiento = vence
        };
        context.Cotizaciones.Add(cotizacion);
        await context.SaveChangesAsync();
        return cotizacion.Id;
    }

    private async Task<string> LeerAsync(string url)
    {
        using var client = factory.CreateAuthenticatedClient();
        var respuesta = await client.GetAsync(url);
        var html = await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.StatusCode == HttpStatusCode.OK, $"{respuesta.StatusCode} en {url}: {html}");
        return WebUtility.HtmlDecode(html);
    }
}
