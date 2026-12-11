namespace TheBuryProject.Data.Esquema
{
    /// <summary>
    /// Estado de compatibilidad del proceso. Una vez compatible queda fijo hasta el reinicio: durante un despliegue la aplicación anterior
    /// sigue atendiendo mientras <c>migrate</c> de la nueva actualiza la base, y no debe cortarse por eso. Mientras no sea compatible, la
    /// aplicación no atiende (<see cref="EsquemaIncompatibleMiddleware"/>) ni arranca tareas de fondo.
    /// </summary>
    public sealed class EstadoEsquema
    {
        private readonly TaskCompletionSource _compatible = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly object _gate = new();
        private string? _ultimoDetalle;

        /// <param name="compatibleDeEntrada">Solo para el entorno Testing (SQLite con EnsureCreated, sin historial de migraciones).</param>
        public EstadoEsquema(bool compatibleDeEntrada = false)
        {
            if (compatibleDeEntrada)
                _compatible.SetResult();
        }

        public bool EsCompatible => _compatible.Task.IsCompleted;

        public Task EsperarCompatibleAsync(CancellationToken cancellationToken) => _compatible.Task.WaitAsync(cancellationToken);

        public void Registrar(ResultadoEsquema resultado, ILogger logger)
        {
            lock (_gate)
            {
                if (EsCompatible)
                    return;

                var detalle = resultado.Describir();
                if (resultado.EsCompatible)
                {
                    if (resultado.Toleradas.Count > 0)
                        logger.LogWarning("Esquema aceptado por configuración ({Clave}): {Detalle}.", VerificadorEsquema.ClaveToleradas, detalle);
                    else if (_ultimoDetalle is not null)
                        logger.LogWarning("Esquema compatible: la aplicación vuelve a atender e inicia las tareas de fondo.");
                    _compatible.TrySetResult();
                    return;
                }

                // Un mismo problema se informa una sola vez como Critical; los reintentos quedan en Debug.
                if (detalle == _ultimoDetalle)
                {
                    logger.LogDebug("El esquema sigue incompatible: {Detalle}", detalle);
                    return;
                }
                _ultimoDetalle = detalle;
                logger.LogCritical(resultado.Error,
                    "ESQUEMA INCOMPATIBLE: la aplicación no atiende ni ejecuta tareas de fondo ({Detalle}). Ver docs/compatibilidad-esquema.md.",
                    detalle);
            }
        }
    }
}
