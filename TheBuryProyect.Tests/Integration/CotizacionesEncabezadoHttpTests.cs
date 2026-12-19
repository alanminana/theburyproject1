using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tanda de permisos de dólares (L3, D-4): el encabezado muestra oficial y blue a todo usuario autenticado, desde un caché corto que cada escritura
/// de cotizaciones descarta. Pintar una pantalla nunca consulta al proveedor.
/// </summary>
[Collection("HttpIntegration.4")]
public sealed class CotizacionesEncabezadoHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory;

    public CotizacionesEncabezadoHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public Task InitializeAsync() => _factory.SeedTestUserAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>Solo el bloque del encabezado: el Dashboard tiene además su propia tarjeta de cotizaciones.</summary>
    private static async Task<string> EncabezadoAsync(HttpClient client, string url = "/Cliente")
    {
        var respuesta = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var html = await respuesta.Content.ReadAsStringAsync();
        var bloque = Regex.Match(html, "<details class=\"cot-enc\"[\\s\\S]*?</details>").Value;
        Assert.False(string.IsNullOrEmpty(bloque), "El encabezado no muestra las cotizaciones.");
        return bloque;
    }

    [Fact]
    public async Task UnaCargaNueva_SeVeEnElEncabezado_SinEsperarAQueVenzaElCache_YSinConsultarAlProveedor()
    {
        using var client = _factory.CreateClient();
        int intentosAntes;
        using (var scope = _factory.Services.CreateScope())
            intentosAntes = await scope.ServiceProvider.GetRequiredService<AppDbContext>().IntentosActualizacionDolar.CountAsync();

        var antes = await EncabezadoAsync(client);
        Assert.Contains("data-cotizaciones-encabezado", antes);
        Assert.Contains("solo informativo", antes);
        using (var scope = _factory.Services.CreateScope())
            Assert.NotNull(scope.ServiceProvider.GetRequiredService<IMemoryCache>().Get(CotizacionesEncabezado.ClaveCache));

        using (var scope = _factory.Services.CreateScope())
        {
            var dolar = scope.ServiceProvider.GetRequiredService<IDolarCotizacionService>();
            var resultado = await dolar.CargarManualAsync(
                new CargaManualDolar(1234.5m, 1284.5m, null, "Prueba del encabezado de cotizaciones", ConfirmaVariacion: true), "prueba");
            Assert.True(resultado.Exitoso, resultado.Mensaje);
        }

        var despues = await EncabezadoAsync(client);
        Assert.Contains("1.234,50", despues);
        Assert.Contains("1.284,50", despues);
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(intentosAntes, await context.IntentosActualizacionDolar.CountAsync());
            var manual = await context.CotizacionesDolar.Where(c => c.Compra == 1234.5m).ToListAsync();
            foreach (var fila in manual)
            {
                fila.ManualFinalizadaUtc = DateTime.UtcNow;
                fila.ManualFinalizadaPor = "prueba";
            }
            await context.SaveChangesAsync();
            scope.ServiceProvider.GetRequiredService<IMemoryCache>().Remove(CotizacionesEncabezado.ClaveCache);
        }
    }

    [Fact]
    public async Task SinSesion_NoHayCotizacionesEnElEncabezado()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.AnonimoHeader, "1");

        var respuesta = await client.GetAsync("/Identity/Account/Login");

        Assert.DoesNotContain("data-cotizaciones-encabezado", await respuesta.Content.ReadAsStringAsync());
    }
}
