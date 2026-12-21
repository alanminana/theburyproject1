using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Servicio en background para vencer automáticamente cotizaciones emitidas con fecha expirada.
    /// Se ejecuta diariamente a las 03:05 UTC, que son las 00:05 de Argentina: vence las del día que acaba de terminar y no las que
    /// vencen ese mismo día. Los cinco minutos son por si el reloj del servidor atrasa: justo a medianoche podría leer el día anterior.
    /// </summary>
    public class CotizacionVencimientoBackgroundService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<CotizacionVencimientoBackgroundService> _logger;
        private readonly IRelojComercial _reloj;
        private readonly TimeSpan _horaEjecucionUtc = new TimeSpan(3, 5, 0);

        public CotizacionVencimientoBackgroundService(
            IServiceProvider serviceProvider,
            ILogger<CotizacionVencimientoBackgroundService> logger,
            IRelojComercial? reloj = null)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
            _reloj = reloj ?? RelojComercial.Sistema;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation(
                "CotizacionVencimientoBackgroundService iniciado. Se ejecutará diariamente a las {HoraEjecucion} UTC",
                _horaEjecucionUtc.ToString(@"hh\:mm"));

            try
            {
                await EsperarHastaProximaEjecucionAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                _logger.LogInformation("CotizacionVencimientoBackgroundService cancelado durante espera inicial");
                return;
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await EjecutarCorridaAsync(stoppingToken);

                    await EsperarUnDiaAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    _logger.LogInformation("CotizacionVencimientoBackgroundService cancelado durante ejecución");
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error en CotizacionVencimientoBackgroundService");
                    try
                    {
                        await EsperarUnDiaAsync(stoppingToken);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        _logger.LogInformation("CotizacionVencimientoBackgroundService cancelado después de un error");
                        break;
                    }
                }
            }

            _logger.LogInformation("CotizacionVencimientoBackgroundService detenido");
        }

        /// <summary>
        /// Una corrida: vence las cotizaciones emitidas expiradas y deja el resultado en el log. Si alguna quedó pendiente (cambió
        /// mientras se vencía), avisa cuál y por qué; las demás ya vencieron y la pendiente se vuelve a evaluar en la corrida siguiente.
        /// </summary>
        internal async Task EjecutarCorridaAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Iniciando vencimiento automático de cotizaciones...");

            using var scope = _serviceProvider.CreateScope();
            var cotizacionService = scope.ServiceProvider.GetRequiredService<ICotizacionService>();
            var resultado = await cotizacionService.VencerEmitidasAsync(_reloj.AhoraUtc, "Sistema", stoppingToken);

            if (resultado.Exitoso)
                _logger.LogInformation(
                    "Vencimiento automático completado: {CantidadVencidas} cotizaciones vencidas de {CantidadEvaluadas} evaluadas.",
                    resultado.CantidadVencidas, resultado.CantidadEvaluadas);
            else if (resultado.CantidadPendientes > 0)
                _logger.LogWarning(
                    "Vencimiento automático parcial. {Resumen} Pendientes: {Pendientes}",
                    string.Join(" ", resultado.Errores),
                    string.Join("; ", resultado.Pendientes.Select(p => $"{p.Numero}: {p.Motivo}")));
            else
                _logger.LogError("Vencimiento automático sin vencer ninguna cotización: {Errores}", string.Join(" ", resultado.Errores));
        }

        private TimeSpan CalcularTiempoEsperaHastaSiguienteEjecucion()
        {
            var ahora = DateTime.UtcNow;
            var proximaEjecucion = ahora.Date.Add(_horaEjecucionUtc);

            if (ahora >= proximaEjecucion)
                proximaEjecucion = proximaEjecucion.AddDays(1);

            var tiempoEspera = proximaEjecucion - ahora;

            _logger.LogInformation(
                "Próxima ejecución de vencimiento programada para: {FechaHora} UTC ({MinutosRestantes} minutos)",
                proximaEjecucion.ToString("dd/MM/yyyy HH:mm:ss"),
                (int)tiempoEspera.TotalMinutes);

            return tiempoEspera;
        }

        private async Task EsperarUnDiaAsync(CancellationToken stoppingToken)
        {
            var tiempoEspera = CalcularTiempoEsperaHastaSiguienteEjecucion();
            await Task.Delay(tiempoEspera, stoppingToken);
        }

        private async Task EsperarHastaProximaEjecucionAsync(CancellationToken stoppingToken)
        {
            var tiempoEspera = CalcularTiempoEsperaHastaSiguienteEjecucion();

#if DEBUG
            var tiempoEsperaMaximo = TimeSpan.FromSeconds(30);
            if (tiempoEspera > tiempoEsperaMaximo)
            {
                _logger.LogWarning(
                    "Modo DEBUG: Esperando máximo 30 segundos en lugar de {MinutosRestantes} minutos",
                    (int)tiempoEspera.TotalMinutes);
                tiempoEspera = tiempoEsperaMaximo;
            }
#endif

            await Task.Delay(tiempoEspera, stoppingToken);
        }
    }
}
