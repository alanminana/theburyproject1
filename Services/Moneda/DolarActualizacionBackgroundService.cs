using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// Revisa periódicamente si corresponde consultar el dólar. La decisión (habilitado, frecuencia, reintentos) se toma
    /// con lo persistido, así un reinicio no dispara consultas de más. Con la actualización automática desactivada
    /// no hace ninguna llamada externa.
    /// </summary>
    public sealed class DolarActualizacionBackgroundService : BackgroundService
    {
        private static readonly TimeSpan EsperaInicial = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan Revision = TimeSpan.FromMinutes(5);

        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<DolarActualizacionBackgroundService> _logger;

        public DolarActualizacionBackgroundService(
            IServiceScopeFactory scopes, ILogger<DolarActualizacionBackgroundService> logger)
        {
            _scopes = scopes;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await Task.Delay(EsperaInicial, stoppingToken);
                using var temporizador = new PeriodicTimer(Revision);

                do
                {
                    try
                    {
                        using var scope = _scopes.CreateScope();
                        var servicio = scope.ServiceProvider.GetRequiredService<IDolarCotizacionService>();
                        await servicio.ActualizarSiCorrespondeAsync(stoppingToken);

                        // Después de consultar: si la revaluación automática está habilitada, aplica la cotización vigente.
                        var conversiones = scope.ServiceProvider.GetRequiredService<IConversionMonetariaService>();
                        var resultado = await conversiones.RevaluarSiCorrespondeAsync(stoppingToken);
                        if (resultado is { Exitoso: false })
                            _logger.LogWarning("La revaluación automática no se aplicó: {Mensaje}", resultado.Mensaje);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                    {
                        _logger.LogError(ex, "Error en la actualización programada del dólar");
                    }
                }
                while (await temporizador.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Apagado normal.
            }
        }
    }
}
