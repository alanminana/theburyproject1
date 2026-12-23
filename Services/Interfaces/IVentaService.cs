using TheBuryProject.Models.Entities;
using TheBuryProject.ViewModels;
using TheBuryProject.ViewModels.Requests;
using TheBuryProject.ViewModels.Responses;

namespace TheBuryProject.Services.Interfaces
{
    public interface IVentaService
    {
        Task<List<VentaViewModel>> GetAllAsync(VentaFilterViewModel? filter = null);
        Task<VentaViewModel?> GetByIdAsync(int id);
        Task<VentaViewModel> CreateAsync(VentaViewModel viewModel);
        Task<VentaViewModel?> UpdateAsync(int id, VentaViewModel viewModel);
        Task<bool> DeleteAsync(int id);
        Task<bool> PrepararVentaDesdeCotizacionAsync(int id)
        {
            throw new NotImplementedException();
        }

        // VENTA-COTIZACION-REWORK-03 (auditoría en vivo del usuario, 2026-09-15): expone la
        // misma lógica de autorización/creación de crédito que ya usa CreateAsync (antes
        // privada), para que quien cree una Venta con TipoPago=CreditoPersonal FUERA del POST
        // estándar de Venta/Create — hoy sólo CotizacionConversionService — reutilice
        // exactamente el mismo proceso real en vez de inventar un segundo camino de
        // autorización. Default en NotImplementedException: ningún stub de test existente que
        // implementa esta interfaz necesita tocarse salvo que efectivamente ejerza esta rama
        // (CotizacionConversionService sólo la llama cuando TipoPago == CreditoPersonal).

        /// <summary>
        /// Aplica el resultado de <see cref="IValidacionVentaService.ValidarVentaCreditoPersonalAsync"/>
        /// a una <see cref="Venta"/> con TipoPago=CreditoPersonal AÚN NO GUARDADA (setea
        /// RequiereAutorizacion/EstadoAutorizacion/RazonesAutorizacionJson/Estado). Debe llamarse
        /// antes de persistir la venta. <paramref name="validacion"/> no debe tener NoViable=true
        /// (mismo contrato que la rama interna de CreateAsync: el caller decide qué hacer con un
        /// NoViable antes de llegar acá — para conversión de cotización, rechazar esa alternativa).
        /// </summary>
        Task AplicarResultadoValidacionAsync(Venta venta, ValidacionVentaResult validacion, string usuarioActual)
        {
            throw new NotImplementedException();
        }

        // VENTA-COTIZACION-EXCEPCION-01: misma extensión que AplicarResultadoValidacionAsync
        // arriba, para el mecanismo de excepción documental. Antes esta decisión (permiso
        // ventas.authorize + alcance excepcionable: documentación/cupo, nunca mora) vivía
        // inline en CreateAsync; se expone acá para que CotizacionConversionService la
        // reutilice al convertir una cotización con Crédito personal "No apto" en vez de
        // reimplementar el gate o inventar un criterio propio de qué es exceptuable.

        /// <summary>
        /// Si <paramref name="validacion"/>.NoViable es true, aplica la excepción documental
        /// cuando corresponde (mutando <paramref name="validacion"/> a un estado autorizado,
        /// igual que la rama interna de CreateAsync) o lanza <see cref="InvalidOperationException"/>
        /// con el mismo mensaje que ya usa CreateAsync si no corresponde. Si NoViable es false,
        /// no hace nada. Debe llamarse antes de <see cref="AplicarResultadoValidacionAsync"/>.
        /// </summary>
        void AplicarExcepcionDocumentalSiCorresponde(
            ValidacionVentaResult validacion,
            bool aplicarExcepcionDocumental,
            string? motivoExcepcionDocumental,
            string usuarioActual)
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// Crea el <see cref="Models.Entities.Credito"/> real (PendienteConfiguracion) para una
        /// venta con TipoPago=CreditoPersonal ya persistida (requiere <c>venta.Id</c>) y aprobable
        /// (RequiereAutorizacion=false). Si <c>venta.CotizacionOrigenId</c> está seteado, precarga
        /// cuotas/anticipo intencionados desde esa cotización (mismo comportamiento que ya tiene
        /// para ventas creadas directamente desde Cotización vía CreateAsync).
        /// </summary>
        Task CrearCreditoPendienteParaVentaAsync(Venta venta)
        {
            throw new NotImplementedException();
        }

        Task<bool> ConfirmarVentaAsync(int id);

        /// <summary>
        /// Fase 4.8: confirma una venta en efectivo cobrándola en dólares billete en la MISMA transacción (ingreso en pesos, cambio y dólares).
        /// Sin <paramref name="cobroDolares"/> equivale a <see cref="ConfirmarVentaAsync(int)"/>.
        /// </summary>
        Task<bool> ConfirmarVentaAsync(int id, TheBuryProject.Services.Moneda.CobroDolaresConfirmacion? cobroDolares) =>
            cobroDolares is null
                ? ConfirmarVentaAsync(id)
                : throw new NotSupportedException("Esta implementación no admite cobrar en dólares al confirmar.");

        /// <summary>
        /// Fase 4.9: como <see cref="ConfirmarVentaAsync(int, TheBuryProject.Services.Moneda.CobroDolaresConfirmacion?)"/> y guarda la
        /// clave del envío (<see cref="Venta.ClaveConfirmacion"/>), para reconocer un reintento del mismo formulario.
        /// </summary>
        Task<bool> ConfirmarVentaAsync(int id, TheBuryProject.Services.Moneda.CobroDolaresConfirmacion? cobroDolares, Guid? claveOperacion) =>
            claveOperacion is null
                ? ConfirmarVentaAsync(id, cobroDolares)
                : throw new NotSupportedException("Esta implementación no admite claves de confirmación.");
        /// <summary>
        /// Confirma una venta con crédito personal: genera cuotas, marca crédito como Generado
        /// </summary>
        Task<bool> ConfirmarVentaCreditoAsync(int id);

        /// <summary>
        /// Fase 4.9: huella de la venta y su crédito tal como se confirmarían (<see cref="VentaHuellaCondiciones"/>). La muestra la pantalla de
        /// confirmación y vuelve con el envío; <see cref="ConfirmacionEsperada"/> la hace verificar dentro de la transacción. Null si no existe.
        /// </summary>
        Task<string?> CalcularHuellaConfirmacionAsync(int id) => Task.FromResult<string?>(null);
        /// <summary>
        /// Fase 4.9: aviso anticipado (solo lectura) de que la autorización de un crédito en dólares ya no vale (importes, moneda, cotización, plan o
        /// cliente cambiaron, o el registro está incompleto). No reemplaza la validación de <see cref="ConfirmarVentaCreditoAsync"/>, que vuelve a
        /// exigirla con los bloqueos tomados. Null si no corresponde (no es un crédito en dólares, no tiene autorización registrada o sigue vigente).
        /// </summary>
        Task<string?> MotivoAutorizacionDolaresInvalidadaAsync(int id) => Task.FromResult<string?>(null);
        Task<bool> CancelarVentaAsync(int id, string motivo);
        /// <summary>
        /// H2-C2: vence el crédito sin confirmar <paramref name="creditoId"/> que lleva más de <paramref name="plazoDias"/> días sin
        /// movimiento, si la regla única del vencimiento lo marca como «Vencería» también con los locks tomados (orden Crédito → Venta).
        /// Con su venta a crédito vigente (sin plan, o con plan y sin contrato) la cancela con la misma lógica que
        /// <see cref="CancelarVentaAsync"/>; si ninguna venta lo usa (cancelada, eliminada u otra forma de pago) libera solo el crédito.
        /// Todo queda auditado en la misma transacción. Si dejó de corresponder devuelve <c>Vencido = false</c> con el motivo, sin efectos.
        /// Una guardia (anticipo, pagos, devoluciones) lanza InvalidOperationException, también sin efectos.
        /// </summary>
        Task<VencimientoCreditoResultado> VencerCreditoSinActividadAsync(int creditoId, DateTime ahoraUtc, int plazoDias)
        {
            throw new NotImplementedException();
        }
        Task AsociarCreditoAVentaAsync(int ventaId, int creditoId);
        Task<bool> FacturarVentaAsync(int id, FacturaViewModel facturaViewModel);

        /// <summary>
        /// Fase 4.9: confirmar y facturar en UNA transacción (stock, caja, cobro en dólares y factura): si la facturación falla no
        /// queda nada confirmado. <paramref name="claveOperacion"/> identifica el envío del formulario: un reintento con la misma
        /// clave sobre una venta ya procesada no repite nada y devuelve <see cref="ResultadoConfirmarYFacturar.YaProcesada"/>.
        /// </summary>
        Task<ResultadoConfirmarYFacturar> ConfirmarYFacturarAsync(
            int id,
            TheBuryProject.Services.Moneda.CobroDolaresConfirmacion? cobroDolares,
            FacturaViewModel facturaViewModel,
            Guid? claveOperacion)
        {
            // Implementación mínima para dobles de prueba: los dos pasos por separado (sin atomicidad). VentaService la reemplaza.
            return ConfirmarYFacturarEnDosPasosAsync(this, id, cobroDolares, facturaViewModel);
        }

        private static async Task<ResultadoConfirmarYFacturar> ConfirmarYFacturarEnDosPasosAsync(
            IVentaService servicio, int id, TheBuryProject.Services.Moneda.CobroDolaresConfirmacion? cobro, FacturaViewModel factura)
        {
            if (!await servicio.ConfirmarVentaAsync(id, cobro))
                return new ResultadoConfirmarYFacturar(false, false, false, null);
            var facturada = await servicio.FacturarVentaAsync(id, factura);
            return new ResultadoConfirmarYFacturar(true, facturada, false, null);
        }

        Task<int?> AnularFacturaAsync(int facturaId, string motivo);

        // Autorización
        Task<bool> AutorizarVentaAsync(int id, string usuarioAutoriza, string motivo);

        /// <summary>
        /// D-02: autoriza solo las razones indicadas (cada una de forma expresa). La venta pasa a Autorizada cuando todas sus
        /// razones estan autorizadas. La implementacion por defecto delega en la sobrecarga sin razones (dobles de prueba).
        /// </summary>
        Task<bool> AutorizarVentaAsync(int id, string usuarioAutoriza, string motivo, IReadOnlyCollection<TheBuryProject.ViewModels.TipoRazonAutorizacion>? razonesAutorizadas)
            => AutorizarVentaAsync(id, usuarioAutoriza, motivo);
        Task<bool> RechazarVentaAsync(int id, string usuarioAutoriza, string motivo);
        Task<bool> RegistrarExcepcionDocumentalAsync(int id, string usuarioAutoriza, string motivo);

        /// <summary>
        /// D-02: gate de referencias verificadas para continuar una venta a crédito personal (configurar el crédito,
        /// confirmar). Si el cliente no alcanza el mínimo, solo avanza con una autorización registrada que cubrió esa razón
        /// (un segundo usuario con ventas.authorize); si no, lanza <see cref="InvalidOperationException"/> con el motivo.
        /// No hace nada para ventas que no son crédito personal. La implementación real es <c>VentaService</c>; los dobles de
        /// prueba heredan este no-op (nunca enmascara la regla: la fuente es la validación unificada).
        /// </summary>
        Task AsegurarReferenciasAutorizadasAsync(int ventaId) => Task.CompletedTask;

        // Métodos para datos adicionales
        Task<bool> GuardarDatosTarjetaAsync(int ventaId, DatosTarjetaViewModel datosTarjeta);
        Task<bool> GuardarDatosChequeAsync(int ventaId, DatosChequeViewModel datosCheque);
        Task<DatosTarjetaViewModel> CalcularCuotasTarjetaAsync(int tarjetaId, decimal monto, int cuotas);
        Task<DatosCreditoPersonallViewModel?> ObtenerDatosCreditoVentaAsync(int ventaId);

        Task<CalculoTotalesVentaResponse> CalcularTotalesPreviewAsync(List<DetalleCalculoVentaRequest> detalles, decimal descuentoGeneral, bool descuentoEsPorcentaje);
        Task<CalculoTotalesVentaResponse> CalcularTotalesPreviewConPagoGlobalAsync(
            List<DetalleCalculoVentaRequest> detalles,
            decimal descuentoGeneral,
            bool descuentoEsPorcentaje,
            global::TheBuryProject.Models.Enums.TipoPago tipoPago,
            int? configuracionTarjetaId,
            int? configuracionPagoPlanId)
        {
            return CalcularTotalesPreviewAsync(detalles, descuentoGeneral, descuentoEsPorcentaje);
        }

        /// <summary>
        /// Preview completo del wizard: productos + armados por línea + envío opcional, con el recargo del
        /// medio de pago sobre el conjunto. La implementación por defecto ignora los servicios (stubs).
        /// </summary>
        Task<CalculoTotalesVentaResponse> CalcularTotalesPreviewConServiciosAsync(CalcularTotalesVentaRequest request)
        {
            return CalcularTotalesPreviewConPagoGlobalAsync(
                request.Detalles,
                request.DescuentoGeneral,
                request.DescuentoEsPorcentaje,
                request.TipoPago,
                request.TarjetaId,
                request.ConfiguracionPagoPlanId);
        }

        /// <summary>
        /// Resuelve el total efectivo de una venta: usa venta.Total si es válido,
        /// o recalcula desde los detalles (subtotal − descuento + IVA).
        /// Devuelve null si la venta no existe.
        /// </summary>
        Task<decimal?> GetTotalVentaAsync(int ventaId);

        /// <summary>
        /// H4-E2: notas de crédito del cliente que hoy podrían pagar una venta (vigentes o parcialmente usadas, con saldo
        /// y no vencidas). La elegibilidad definitiva con el total de la venta la decide el backend al guardar/confirmar.
        /// </summary>
        Task<IReadOnlyList<Models.NotaCreditoDisponibleDto>> ObtenerNotasCreditoDisponiblesAsync(int clienteId)
            => Task.FromResult<IReadOnlyList<Models.NotaCreditoDisponibleDto>>(Array.Empty<Models.NotaCreditoDisponibleDto>());
    }
}

namespace TheBuryProject.Services.Interfaces
{
    /// <summary>Resultado de <see cref="IVentaService.ConfirmarYFacturarAsync"/>.</summary>
    /// <param name="YaProcesada">El mismo envío (misma clave) ya había confirmado y facturado la venta: no se repitió nada.</param>
    /// <param name="NumeroFactura">Factura vigente de la venta, si la tiene.</param>
    public sealed record ResultadoConfirmarYFacturar(bool Confirmada, bool Facturada, bool YaProcesada, string? NumeroFactura);
}
