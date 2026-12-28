using TheBuryProject.Services.Planillas;

namespace TheBuryProject.Services.Geografia
{
    /// <summary>
    /// Revisa cada hora si toca descargar la lista oficial de localidades. La decisión se toma con lo guardado
    /// (<see cref="CatalogoGeograficoService.CorrespondeDescargar"/>), así un reinicio no consulta de más.
    /// Después, con la lista en la base, corrige solo lo seguro de los clientes
    /// (<see cref="PlanillaService.CorregirLocalidadesAutomaticamenteAsync"/>): una importación o un dato escrito a mano
    /// quedan con el nombre oficial en la hora siguiente. <see cref="ClaveCorreccionAutomatica"/> en false la apaga.
    /// </summary>
    public sealed class CatalogoGeograficoBackgroundService : BackgroundService
    {
        public const string ClaveCorreccionAutomatica = "Geografia:CorreccionAutomatica";

        private static readonly TimeSpan EsperaInicial = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan Revision = TimeSpan.FromHours(1);

        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<CatalogoGeograficoBackgroundService> _logger;
        private readonly bool _corregir;

        public CatalogoGeograficoBackgroundService(
            IServiceScopeFactory scopes, IConfiguration configuracion, ILogger<CatalogoGeograficoBackgroundService> logger)
        {
            _scopes = scopes;
            _logger = logger;
            _corregir = configuracion.GetValue(ClaveCorreccionAutomatica, true);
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

                    if (_corregir)
                        await CorregirAsync(stoppingToken);
                }
                while (await temporizador.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Apagado normal.
            }
        }

        private async Task CorregirAsync(CancellationToken stoppingToken)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var lote = await scope.ServiceProvider.GetRequiredService<PlanillaService>()
                    .CorregirLocalidadesAutomaticamenteAsync(stoppingToken);
                if (lote != null)
                    _logger.LogInformation(
                        "Corrección automática de localidades {LoteId}: {Modificados} clientes corregidos, {Conflictos} que cambiaron mientras tanto (van en la próxima vuelta)",
                        lote.Id, lote.Modificados, lote.Conflictos);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Error en la corrección automática de localidades");
            }
        }
    }
}
