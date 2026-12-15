using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Interfaces
{
    /// <summary>
    /// Servicio de validación unificada para ventas con crédito personal.
    /// Consolida la evaluación de documentación, cupo, mora y permisos.
    /// </summary>
    public interface IValidacionVentaService
    {
        /// <summary>
        /// Prevalida si un cliente puede recibir crédito para el monto especificado.
        /// NO persiste nada; solo devuelve resultado para informar en UI.
        /// Evalúa: documentación, cupo/límite, mora, estado de aptitud.
        /// </summary>
        /// <param name="clienteId">ID del cliente</param>
        /// <param name="monto">Monto a validar</param>
        /// <returns>Resultado de prevalidación: Aprobable, RequiereAutorizacion, o NoViable</returns>
        Task<PrevalidacionResultViewModel> PrevalidarAsync(int clienteId, decimal monto);

        /// <summary>
        /// Prevalidación en edición: <paramref name="ventaId"/> es la venta que se está editando; su crédito propio pendiente
        /// no cuenta como cupo ya usado. Implementación por defecto: ignora la venta (los dobles de prueba no la necesitan).
        /// </summary>
        Task<PrevalidacionResultViewModel> PrevalidarAsync(int clienteId, decimal monto, int? ventaId)
            => PrevalidarAsync(clienteId, monto);

        /// <summary>
        /// Valida si una venta con crédito personal puede proceder.
        /// Evalúa documentación, cupo disponible, mora y estado de aptitud del cliente.
        /// </summary>
        /// <param name="clienteId">ID del cliente</param>
        /// <param name="montoVenta">Monto total de la venta</param>
        /// <param name="creditoId">ID del crédito (opcional, si ya existe)</param>
        /// <returns>Resultado de validación con razones y requisitos</returns>
        Task<ValidacionVentaResult> ValidarVentaCreditoPersonalAsync(
            int clienteId, 
            decimal montoVenta, 
            int? creditoId = null);

        /// <summary>
        /// Misma evaluación que <see cref="ValidarVentaCreditoPersonalAsync"/>, sin el refresco BCRA/Veraz: no consulta afuera
        /// ni guarda la situación del cliente, y usa la última situación guardada. Es para vistas previas que se sirven por GET
        /// con permisos de consulta (Cotizador); la operación que crea la venta vuelve a validar con el refresco. La aptitud que
        /// usa conserva su comportamiento: si la instalación no tiene configuración de crédito, la crea con los valores por
        /// defecto, como cualquier evaluación de aptitud. Implementación por defecto: no disponible (los dobles de prueba no la
        /// necesitan y el llamador la omite).
        /// </summary>
        Task<ValidacionVentaResult> EvaluarVentaCreditoPersonalSinActualizarAsync(int clienteId, decimal montoVenta)
            => throw new NotSupportedException("La evaluación de solo lectura no está disponible en esta implementación.");

        /// <summary>
        /// Valida si una venta existente puede ser confirmada.
        /// Re-evalúa todos los requisitos antes de confirmar.
        /// </summary>
        /// <param name="ventaId">ID de la venta</param>
        /// <returns>Resultado de validación</returns>
        Task<ValidacionVentaResult> ValidarConfirmacionVentaAsync(int ventaId);
    }
}
