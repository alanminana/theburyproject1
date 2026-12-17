using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Consume MercadoLibreWebhookEvents pendientes cada 30 segundos (Fase J).
    /// El request del webhook nunca se bloquea: el trabajo real pasa por acá.
    /// Mismo patrón que AlertaStockBackgroundService.
    /// </summary>
    public class MercadoLibreWebhookBackgroundService : BackgroundService
    {
        private static readonly TimeSpan IntervaloEjecucion = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan EsperaInicial = TimeSpan.FromSeconds(20);
        private static readonly TimeSpan IntervaloPurga = TimeSpan.FromDays(1);
        private static readonly TimeSpan IntervaloReencolado = TimeSpan.FromMinutes(5);

        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<MercadoLibreWebhookBackgroundService> _logger;
        private readonly bool _habilitado;
        private readonly int _retencionDias;
        private DateTime _ultimaPurgaUtc = DateTime.MinValue;
        private DateTime _ultimoReencoladoUtc = DateTime.MinValue;

        public MercadoLibreWebhookBackgroundService(
            IServiceProvider serviceProvider,
            ILogger<MercadoLibreWebhookBackgroundService> logger,
            IConfiguration? configuration = null)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
            _habilitado = TheBuryProject.Helpers.MercadoLibreWebhookSwitch.Habilitado(configuration);
            _retencionDias = TheBuryProject.Helpers.MercadoLibreWebhookSwitch.RetencionDias(configuration);
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_habilitado)
            {
                _logger.LogInformation("MercadoLibreWebhookBackgroundService deshabilitado (MercadoLibre:Webhook:Enabled=false)");
                return;
            }

            _logger.LogInformation(
                "MercadoLibreWebhookBackgroundService iniciado. Intervalo: {Segundos}s",
                IntervaloEjecucion.TotalSeconds);

            try
            {
                await Task.Delay(EsperaInicial, stoppingToken);

                while (!stoppingToken.IsCancellationRequested)
                {
                    try
                    {
                        using var scope = _serviceProvider.CreateScope();
                        var processor = scope.ServiceProvider.GetRequiredService<IMercadoLibreWebhookProcessor>();

                        // Notificaciones descartadas en modo simulación: con el modo real activo vuelven a la cola antes de procesar,
                        // cada 5 minutos y en el mismo ciclo (nunca en paralelo con el procesamiento).
                        if (DateTime.UtcNow - _ultimoReencoladoUtc >= IntervaloReencolado)
                        {
                            _ultimoReencoladoUtc = DateTime.UtcNow;
                            await processor.ReencolarDescartadosEnSimulacionAsync(stoppingToken);
                        }

                        var procesados = await processor.ProcesarPendientesAsync(50, stoppingToken);

                        if (procesados > 0)
                            _logger.LogInformation("Webhooks ML procesados: {Cantidad}", procesados);

                        // OP-11: retención de los eventos ya procesados, una vez por día y en el mismo ciclo (nunca en paralelo con el
                        // procesamiento, que solo toca pendientes).
                        if (DateTime.UtcNow - _ultimaPurgaUtc >= IntervaloPurga)
                        {
                            _ultimaPurgaUtc = DateTime.UtcNow;
                            var borrados = await processor.PurgarProcesadosAsync(_retencionDias, stoppingToken);
                            if (borrados > 0)
                                _logger.LogInformation(
                                    "Retención de webhooks ML: {Cantidad} eventos procesados hace más de {Dias} días borrados", borrados, _retencionDias);
                        }
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error en el ciclo de procesamiento de webhooks ML");
                    }

                    await Task.Delay(IntervaloEjecucion, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Shutdown normal
            }
            finally
            {
                _logger.LogInformation("MercadoLibreWebhookBackgroundService detenido");
            }
        }
    }
}
