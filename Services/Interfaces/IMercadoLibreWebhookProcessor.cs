namespace TheBuryProject.Services.Interfaces
{
    /// <summary>
    /// Procesa en background los MercadoLibreWebhookEvents pendientes (Fase J).
    /// El endpoint del webhook solo guarda crudo y responde 200; acá se hace el
    /// trabajo real, idempotente por (topic, resource, user_id) y con reintentos acotados.
    /// </summary>
    public interface IMercadoLibreWebhookProcessor
    {
        /// <summary>
        /// Procesa hasta <paramref name="max"/> eventos pendientes.
        /// Devuelve cuántos quedaron marcados como procesados.
        /// </summary>
        Task<int> ProcesarPendientesAsync(int max = 50, CancellationToken ct = default);

        /// <summary>
        /// Retención (OP-11): borra los eventos ya procesados hace más de <paramref name="retencionDias"/> días, en lotes. Los
        /// pendientes no se tocan. Con 0 o menos no borra nada. Devuelve cuántos borró.
        /// </summary>
        Task<int> PurgarProcesadosAsync(int retencionDias, CancellationToken ct = default);
    }
}
