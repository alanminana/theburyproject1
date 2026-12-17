using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// T2-08: el control del despliegue (docs/cierre-final/licencias.md, paso 3.4) busca en el log de <c>app</c> los mensajes de licencia de AutoMapper.
/// AutoMapper valida la clave en segundo plano al construir la configuración, y el IMapper es un singleton: antes se construía con la primera
/// página que lo usaba, así que un log recién desplegado podía no tener ninguna línea de licencia, igual que con una clave válida. Ahora se
/// construye al iniciar (Program.cs) y la categoría queda en Information (appsettings.json): una clave válida deja su línea con el vencimiento.
/// </summary>
[Collection("HttpIntegration.2")]
public sealed class LicenciaAutoMapperArranqueHttpTests
{
    private const string Categoria = "LuckyPennySoftware.AutoMapper.License";
    // Sintética, con la forma de un JWT: tres partes en base64url. No es una clave de Lucky Penny.
    private const string ClaveCorrupta = "eyJhbGciOiJSUzI1NiJ9.eyJzdWIiOiJUMjA4LVNJTlRFVElDTyJ9.firma-sintetica-T208";

    [Fact]
    public async Task AlIniciar_SinNingunPedido_LaLicenciaYaSeValido_YDejaUnaLineaQueEncuentraElControlDelDespliegue()
    {
        var captura = new Captura();
        await using var fabrica = Fabrica(captura, clave: null);

        _ = fabrica.Services;   // arranca el host; no se hace ningún pedido

        var linea = await captura.EsperarAsync(e => e.Categoria == Categoria);
        Assert.True(linea.Nivel >= LogLevel.Information);
        Assert.Matches("(?i)luckypenny|license", linea.Categoria + " " + linea.Mensaje);   // el grep del paso 3.4
    }

    [Fact]
    public async Task ConUnaClaveCorrupta_AlIniciarRegistraElError_YNuncaEscribeLaClave()
    {
        var captura = new Captura();
        await using var fabrica = Fabrica(captura, ClaveCorrupta);

        _ = fabrica.Services;

        var error = await captura.EsperarAsync(e => e.Categoria == Categoria && e.Nivel >= LogLevel.Error);
        Assert.Contains("license key", error.Mensaje, StringComparison.OrdinalIgnoreCase);
        await Task.Delay(500);   // las líneas siguientes de la misma validación
        foreach (var parte in ClaveCorrupta.Split('.').Append("T208-SINTETICO"))
            Assert.DoesNotContain(captura.Todas, e => e.Mensaje.Contains(parte, StringComparison.Ordinal));
    }

    [Fact]
    public async Task LaCategoriaDeLicencia_QuedaEnInformation_PeroNoEnDebug_QueTraeLosDetallesDeLaClave()
    {
        await using var fabrica = Fabrica(new Captura(), clave: null);

        var logger = fabrica.Services.GetRequiredService<ILoggerFactory>().CreateLogger(Categoria);

        Assert.True(logger.IsEnabled(LogLevel.Information));   // «You have a valid license key … expires on …»
        Assert.False(logger.IsEnabled(LogLevel.Debug));        // «The Lucky Penny license key details: {license}»
    }

    private static WebApplicationFactory<Program> Fabrica(Captura captura, string? clave) =>
        new CustomWebApplicationFactory().WithWebHostBuilder(b =>
        {
            b.UseSetting("AUTOMAPPER_LICENSE_KEY", clave ?? string.Empty);
            b.ConfigureLogging(l => l.AddProvider(captura));
        });

    private sealed record Entrada(string Categoria, LogLevel Nivel, string Mensaje);

    private sealed class Captura : ILoggerProvider
    {
        private readonly ConcurrentQueue<Entrada> _entradas = new();
        public IReadOnlyCollection<Entrada> Todas => _entradas.ToArray();

        /// <summary>
        /// Plazo corto a propósito: con el IMapper construido al iniciar, la línea ya está escrita cuando el host termina de arrancar (medido: 0 ms).
        /// Sin eso aparecía a los 18-20 s, cuando la primera tarea en segundo plano pedía el IMapper: esta prueba tiene que fallar en ese caso.
        /// </summary>
        public async Task<Entrada> EsperarAsync(Func<Entrada, bool> condicion)
        {
            for (var hasta = DateTime.UtcNow.AddSeconds(5); DateTime.UtcNow < hasta; await Task.Delay(100))
                if (_entradas.FirstOrDefault(condicion) is { } encontrada)
                    return encontrada;
            throw new Xunit.Sdk.XunitException($"No apareció la línea esperada. Hay {_entradas.Count(e => e.Categoria == Categoria)} de {Categoria}.");
        }

        public ILogger CreateLogger(string categoryName) => new Registro(this, categoryName);
        public void Dispose() { }

        private sealed class Registro(Captura padre, string categoria) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                padre._entradas.Enqueue(new Entrada(categoria, logLevel, formatter(state, exception) + (exception is null ? "" : " " + exception)));
        }
    }
}
