using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data.Esquema;
using Xunit;

namespace TheBuryProject.Tests.Integration;

[Collection("HttpIntegration.4")]
public class EsquemaIncompatibleHttpTests
{
    private const string Pendiente = "29990101000000_MigracionSecreta";

    private sealed class Factory : CustomWebApplicationFactory
    {
        public EstadoEsquema Estado { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<EstadoEsquema>();
                services.AddSingleton(Estado);
                // El monitor verificaría contra el SQLite de test y cambiaría el estado bajo prueba.
                foreach (var d in services.Where(d => d.ImplementationType == typeof(MonitorEsquemaHostedService)).ToList())
                    services.Remove(d);
            });
        }
    }

    [Fact]
    public async Task ConEsquemaIncompatible_NoAtiende_NoExponeDetalle_YSeRecupera()
    {
        using var factory = new Factory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        factory.Estado.Registrar(new ResultadoEsquema(true, true, [Pendiente], [], []), NullLogger.Instance);

        foreach (var url in new[] { "/", "/Identity/Account/Login", "/Dashboard", "/css/tailwind.css", "/hubs/notificaciones/negotiate" })
        {
            var respuesta = await client.GetAsync(url);
            var cuerpo = await respuesta.Content.ReadAsStringAsync();
            Assert.True(respuesta.StatusCode == HttpStatusCode.ServiceUnavailable, $"{url}: {respuesta.StatusCode}");
            Assert.Equal(EsquemaIncompatibleMiddleware.Mensaje, cuerpo);
        }

        var live = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);

        var ready = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.Equal("Unhealthy", await ready.Content.ReadAsStringAsync());

        factory.Estado.Registrar(new ResultadoEsquema(true, true, [], [], []), NullLogger.Instance);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Identity/Account/Login")).StatusCode);
    }
}
