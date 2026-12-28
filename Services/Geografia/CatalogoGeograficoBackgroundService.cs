namespace TheBuryProject.Services.Geografia
{
    /// <summary>
    /// Revisa cada hora si toca descargar la lista oficial de localidades. La decisión se toma con lo guardado
    /// (<see cref="CatalogoGeograficoService.CorrespondeDescargar"/>), así un reinicio no consulta de más.
    /// </summary>
    public sealed class CatalogoGeograficoBackgroundService : BackgroundService
    {
        private static readonly TimeSpan EsperaInicial = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan Revision = TimeSpan.FromHours(1);

        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<CatalogoGeograficoBackgroundService> _logger;

        public CatalogoGeograficoBackgroundService(
            IServiceScopeFactory scopes, ILogger<CatalogoGeograficoBackgroundService> logger)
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
                        await scope.ServiceProvider.GetRequiredService<ICatalogoGeograficoService>()
                            .ActualizarSiCorrespondeAsync(stoppingToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                    {
                        _logger.LogError(ex, "Error en la actualización programada de la lista oficial de localidades");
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
