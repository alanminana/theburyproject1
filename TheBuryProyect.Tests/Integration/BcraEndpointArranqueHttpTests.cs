using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// La aplicación arrancada como en producción (Program.cs, DI real del cliente HTTP tipado) consulta la API real del BCRA; con
/// E2E:BcraBaseUrl igual al simulador de las regresiones consulta el simulador y lo avisa en el log; con cualquier otro valor no arranca.
/// </summary>
[Collection("HttpIntegration.1")]
public sealed class BcraEndpointArranqueHttpTests
{
    private const string Cuil = "20111222339";

    [Fact]
    public async Task SinLaClave_ElServicioDeLaDi_ConsultaLaApiRealDelBcra()
    {
        var registro = new RegistroDePedidos();
        await using var fabrica = Fabrica(registro, valor: null, new Captura());

        await ConsultarAsync(fabrica);

        Assert.Equal(new Uri("https://api.bcra.gob.ar/CentralDeDeudores/v1.0/Deudas/" + Cuil), Assert.Single(registro.Uris));
    }

    [Fact]
    public async Task ConElSimuladorDeLasRegresiones_ConsultaElSimulador_YLoAvisaAlArrancar()
    {
        var registro = new RegistroDePedidos();
        var captura = new Captura();
        await using var fabrica = Fabrica(registro, "http://bcra-sim:8080/CentralDeDeudores/v1.0/Deudas/", captura);

        await ConsultarAsync(fabrica);

        Assert.Equal(new Uri("http://bcra-sim:8080/CentralDeDeudores/v1.0/Deudas/" + Cuil), Assert.Single(registro.Uris));
        Assert.Contains(captura.Todas, e => e.Nivel == LogLevel.Warning
            && e.Mensaje.Contains("E2E:BcraBaseUrl activo", StringComparison.Ordinal)
            && e.Mensaje.Contains("http://bcra-sim:8080/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ConOtraDireccion_LaAplicacionNoArranca()
    {
        await using var fabrica = Fabrica(new RegistroDePedidos(), "https://otro.example/CentralDeDeudores/v1.0/Deudas/", new Captura());

        var error = Assert.Throws<InvalidOperationException>(() => fabrica.Services);

        Assert.Contains("E2E:BcraBaseUrl solo admite el simulador", error.Message);
    }

    private static async Task ConsultarAsync(WebApplicationFactory<Program> fabrica)
    {
        int clienteId;
        await using (var db = await fabrica.Services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync())
        {
            var cliente = new Cliente
            {
                Nombre = "Sintetico", Apellido = "BCRA", TipoDocumento = "DNI", NumeroDocumento = "11122233",
                Email = "bcra-endpoint@example.invalid", Activo = true, CuilCuit = Cuil,
            };
            db.Clientes.Add(cliente);
            await db.SaveChangesAsync();
            clienteId = cliente.Id;
        }

        using var scope = fabrica.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ISituacionCrediticiaBcraService>().ForzarActualizacionAsync(clienteId);
    }

    private static WebApplicationFactory<Program> Fabrica(RegistroDePedidos registro, string? valor, Captura captura) =>
        new CustomWebApplicationFactory().WithWebHostBuilder(b =>
        {
            if (valor is not null) b.UseSetting(BcraEndpoint.ClaveConfiguracion, valor);
            b.ConfigureLogging(l => l.AddProvider(captura));
            b.ConfigureTestServices(s => s
                .AddHttpClient<ISituacionCrediticiaBcraService, SituacionCrediticiaBcraService>()
                .ConfigurePrimaryHttpMessageHandler(() => registro));
        });

    /// <summary>Contesta 404 (sin registro) a todo y anota a qué dirección fue cada pedido: nada sale de la máquina.</summary>
    private sealed class RegistroDePedidos : HttpMessageHandler
    {
        private readonly ConcurrentQueue<Uri> _uris = new();
        public IReadOnlyCollection<Uri> Uris => _uris.ToArray();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _uris.Enqueue(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private sealed record Entrada(LogLevel Nivel, string Mensaje);

    private sealed class Captura : ILoggerProvider
    {
        private readonly ConcurrentQueue<Entrada> _entradas = new();
        public IReadOnlyCollection<Entrada> Todas => _entradas.ToArray();
        public ILogger CreateLogger(string categoryName) => new Registro(this);
        public void Dispose() { }

        private sealed class Registro(Captura padre) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                padre._entradas.Enqueue(new Entrada(logLevel, formatter(state, exception)));
        }
    }
}
