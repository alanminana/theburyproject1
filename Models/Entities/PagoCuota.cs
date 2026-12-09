using TheBuryProject.Models.Base;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.Entities
{
    /// <summary>
    /// Ledger de pagos por cuota (PUN-ML2). Fuente histórica canónica de cuánto se pagó, en qué
    /// fecha comercial, sobre qué cuota y mediante qué movimiento de caja. Reemplaza la necesidad
    /// de inferir esa información desde <c>Cuota.MontoPagado</c> (acumulado) o <c>Cuota.FechaPago</c>
    /// (se pisa en cada cobro): ver PUN-ML1, <c>Legacy_MontoPunitorioSePisaEnCadaCobro...</c>.
    ///
    /// No persiste todavía una fórmula de punitorio nueva ni decide el orden de imputación de un
    /// pago insuficiente (PUN-ML1 §12, decisión P1 pendiente): cuando esa composición no es
    /// confiable, <see cref="ImporteAplicadoCuota"/> e <see cref="ImporteAplicadoPunitorio"/>
    /// quedan en <c>null</c> y <see cref="HistorialCompleto"/> es <c>false</c>. El único valor
    /// siempre confiable es <see cref="ImporteTotal"/> (el importe real del cobro).
    /// </summary>
    public class PagoCuota : AuditableEntity
    {
        public int CuotaId { get; set; }

        /// <summary>
        /// Fecha comercial argentina del pago (<c>IRelojComercial</c>), no la fecha que haya
        /// enviado el navegador ni la hora de servidor sin convertir.
        /// </summary>
        public DateOnly FechaPagoComercial { get; set; }

        /// <summary>
        /// Importe real aplicado en este pago (equivalente a <c>MontoBase</c> del cobro: excluye
        /// recargo del medio de pago, que se audita aparte en <c>Cuota.RecargoMedioPago</c>).
        /// Siempre exacto — nunca se infiere.
        /// </summary>
        public decimal ImporteTotal { get; set; }

        /// <summary>
        /// Parte de <see cref="ImporteTotal"/> aplicada al valor de la cuota. <c>null</c> cuando
        /// la composición no es reconstruible de forma confiable (<see cref="HistorialCompleto"/> = false).
        /// </summary>
        public decimal? ImporteAplicadoCuota { get; set; }

        /// <summary>
        /// Parte de <see cref="ImporteTotal"/> aplicada a punitorio. <c>null</c> en las mismas
        /// condiciones que <see cref="ImporteAplicadoCuota"/>.
        /// </summary>
        public decimal? ImporteAplicadoPunitorio { get; set; }

        /// <summary>
        /// Movimiento de caja asociado. Nulo solo en filas que no llegaron a vincularse a uno
        /// (no debería ocurrir para pagos nuevos; ver diagnóstico de backfill para el histórico).
        /// </summary>
        public int? MovimientoCajaId { get; set; }

        public string? MedioPago { get; set; }

        public OrigenPagoCuota Origen { get; set; }

        public EstadoPagoCuota Estado { get; set; } = EstadoPagoCuota.Aplicado;

        /// <summary>
        /// <c>true</c> cuando <see cref="ImporteAplicadoCuota"/>/<see cref="ImporteAplicadoPunitorio"/>
        /// son confiables. <c>false</c> cuando solo se conoce <see cref="ImporteTotal"/>.
        /// </summary>
        public bool HistorialCompleto { get; set; } = true;

        public string? MotivoIncompleto { get; set; }

        public DateTime? FechaAnulacion { get; set; }

        /// <summary>
        /// Si esta fila es la reversión de otra, apunta al <see cref="PagoCuota"/> revertido.
        /// Sin productor en PUN-ML2 (no existe reversión de cobros todavía).
        /// </summary>
        public int? PagoCuotaOrigenId { get; set; }

        /// <summary>
        /// Aplicación de punitorio (PUN-ML5) a la que se imputó <see cref="ImporteAplicadoPunitorio"/>
        /// (PUN-ML6). <c>null</c> cuando el pago no imputó nada a punitorio; obligatorio en la
        /// práctica cuando <see cref="ImporteAplicadoPunitorio"/> es mayor a cero (siempre apunta a la
        /// aplicación activa cobrada). Fuente de verdad para derivar cuánto de una
        /// <see cref="PunitorioAplicado"/> ya fue efectivamente pagado — no se guarda un acumulado
        /// redundante en esa entidad.
        /// </summary>
        public int? PunitorioAplicadoId { get; set; }

        /// <summary>
        /// Identidad de la operación externa que originó el cobro (p. ej. la intención de un pago de acuerdo de mora): permite
        /// reconocer el pago sin adivinar por importe y fecha. Null en cobros manuales.
        /// </summary>
        public Guid? OperacionExternaId { get; set; }

        // ===== Dolarización fase 4: datos de cada cobro de un crédito en dólares (base de C-13). NULL en pesos fijos. =====

        /// <summary>Dólar oficial comprador aplicado a este cobro. <see cref="ImporteTotal"/> son los pesos efectivamente cobrados.</summary>
        public decimal? TipoCambioCobro { get; set; }

        /// <summary>Id de la <c>DolarCotizacion</c> usada (referencia lógica, sin FK dura).</summary>
        public int? TipoCambioCobroId { get; set; }

        /// <summary>Dólares cancelados por este cobro.</summary>
        public decimal? ImporteUsdAcreditado { get; set; }

        public decimal? ImporteAplicadoCuotaUsd { get; set; }
        public decimal? ImporteAplicadoPunitorioUsd { get; set; }

        /// <summary>SuperAdmin que autorizó usar la última cotización válida estando vencida (C-01).</summary>
        [System.ComponentModel.DataAnnotations.StringLength(100)]
        public string? TipoCambioVencidoAutorizadoPor { get; set; }

        [System.ComponentModel.DataAnnotations.StringLength(500)]
        public string? TipoCambioVencidoMotivo { get; set; }

        public DateTime? TipoCambioVencidoAutorizadoUtc { get; set; }

        // ---- Fase 4.7: complementos de un cobro en dólares (NULL en pesos). Deuda, ajustes y dinero cobrado quedan por separado. ----

        /// <summary>Porcentaje del ajuste del medio de pago (recargo positivo, descuento negativo) vigente al cobrar.</summary>
        public decimal? PorcentajeAjusteMedioPago { get; set; }

        /// <summary>Ajuste del medio de pago en pesos, calculado sobre el equivalente en pesos de la deuda cancelada (<see cref="ImporteTotal"/>).</summary>
        public decimal? ImporteAjusteMedioPago { get; set; }

        /// <summary>Pesos efectivamente cobrados: deuda (<see cref="ImporteTotal"/>) + ajuste. Es lo que entra a caja.</summary>
        public decimal? ImporteCobrado { get; set; }

        /// <summary>Pesos que la parte de cuota cancelada (<see cref="ImporteAplicadoCuotaUsd"/>) valía a la cotización de origen del crédito.</summary>
        public decimal? ImporteCuotaAOrigen { get; set; }

        /// <summary>
        /// Diferencia de cambio (C-13 B): pesos cobrados por la parte de cuota menos su valor a la cotización de origen. Positiva o negativa. No incluye
        /// punitorios (nacen después del otorgamiento) ni ajustes por medio de pago. Dato registrado; sin tratamiento fiscal.
        /// </summary>
        public decimal? DiferenciaCambio { get; set; }

        public virtual Cuota Cuota { get; set; } = null!;
        public virtual MovimientoCaja? MovimientoCaja { get; set; }
        public virtual PagoCuota? PagoCuotaOrigen { get; set; }
        public virtual PunitorioAplicado? PunitorioAplicado { get; set; }
    }
}
