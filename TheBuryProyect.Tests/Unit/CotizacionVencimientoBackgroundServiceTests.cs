using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Tests.Integration;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// A7: la corrida nocturna deja en el log cuántas cotizaciones vencieron y, si alguna quedó pendiente, cuál y por qué, sin detalle
/// técnico. Antes informaba «completado» aunque el lote se hubiera revertido.
/// </summary>
public sealed class CotizacionVencimientoBackgroundServiceTests
{
    [Fact]
    public async Task Corrida_ConPendientes_AvisaCuantasVencieronCualesQuedaronYPorQue()
    {
        var logger = await CorrerAsync(new CotizacionVencimientoResultado
        {
            Exitoso = false,
            CantidadEvaluadas = 3,
            CantidadVencidas = 2,
            CotizacionesVencidasIds = [1, 3],
            CantidadPendientes = 1,
            Pendientes = [new CotizacionVencimientoPendiente { CotizacionId = 2, Numero = "COT-2", Motivo = "Cambió mientras se vencía." }],
            Errores = ["Se vencieron 2 de 3 cotizaciones; quedó 1 pendiente para la próxima corrida."]
        });

        var aviso = Assert.Single(logger.Entradas, e => e.Nivel == LogLevel.Warning).Mensaje;
        Assert.Contains("Se vencieron 2 de 3 cotizaciones; quedó 1 pendiente para la próxima corrida.", aviso);
        Assert.Contains("COT-2: Cambió mientras se vencía.", aviso);
        Assert.DoesNotContain(logger.Entradas, e => e.Mensaje.Contains("completado", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Corrida_SinVencerNinguna_RegistraElErrorYNoDiceCompletado()
    {
        var logger = await CorrerAsync(CotizacionVencimientoResultado.Fallido(["Ocurrió un error interno al vencer cotizaciones."]));

        Assert.Contains("Ocurrió un error interno al vencer cotizaciones.", Assert.Single(logger.Entradas, e => e.Nivel == LogLevel.Error).Mensaje);
        Assert.DoesNotContain(logger.Entradas, e => e.Mensaje.Contains("completado", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Corrida_Completa_InformaLasVencidas()
    {
        var logger = await CorrerAsync(new CotizacionVencimientoResultado
        {
            Exitoso = true, CantidadEvaluadas = 2, CantidadVencidas = 2, CotizacionesVencidasIds = [1, 2]
        });

        Assert.Contains(logger.Entradas, e => e.Nivel == LogLevel.Information
            && e.Mensaje == "Vencimiento automático completado: 2 cotizaciones vencidas de 2 evaluadas.");
        Assert.DoesNotContain(logger.Entradas, e => e.Nivel >= LogLevel.Warning);
    }

    private static async Task<LoggerCapturador<CotizacionVencimientoBackgroundService>> CorrerAsync(CotizacionVencimientoResultado resultado)
    {
        var logger = new LoggerCapturador<CotizacionVencimientoBackgroundService>();
        await using var servicios = new ServiceCollection()
            .AddScoped<ICotizacionService>(_ => new CotizacionServiceFijo(resultado))
            .BuildServiceProvider();

        await new CotizacionVencimientoBackgroundService(servicios, logger).EjecutarCorridaAsync(CancellationToken.None);

        return logger;
    }

    private sealed class CotizacionServiceFijo(CotizacionVencimientoResultado resultado) : ICotizacionService
    {
        public Task<CotizacionVencimientoResultado> VencerEmitidasAsync(DateTime fechaReferenciaUtc, string usuario, CancellationToken cancellationToken = default) =>
            Task.FromResult(resultado);

        public Task<CotizacionResultado> CrearAsync(CotizacionCrearRequest request, string usuario, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CotizacionResultado?> ObtenerAsync(int id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CotizacionListadoResultado> ListarAsync(CotizacionFiltros filtros, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CotizacionCancelacionResultado> CancelarAsync(int id, CotizacionCancelacionRequest request, string usuario, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
