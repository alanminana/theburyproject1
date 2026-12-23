using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Base;
using Microsoft.AspNetCore.Identity;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.Entities
{
    public class Venta  : AuditableEntity
    {
        /// <summary>
        /// FIN-S-018: clave de idempotencia de la creación (la emite el formulario). Un reintento o doble envío con la
        /// misma clave devuelve la venta ya creada en lugar de crear otra. Índice único filtrado; null en ventas que no
        /// nacen del formulario (conversión de cotización, Mercado Libre, históricas).
        /// </summary>
        public Guid? IdempotencyKey { get; set; }

        /// <summary>
        /// FIN-S-018: huella (SHA-256 en hex) del contenido funcional de la solicitud que creó la venta. Un reintento con la
        /// misma clave solo se acepta si su huella coincide; con otro carrito o datos se rechaza.
        /// </summary>
        [StringLength(64)]
        public string? IdempotencyHuella { get; set; }

        /// <summary>
        /// Fase 4.9: clave del envío que CONFIRMÓ la venta (la emite el formulario al mostrarse). Un reintento o doble envío
        /// con la misma clave sobre la venta ya confirmada no repite stock, caja, cobro ni factura. Índice único filtrado;
        /// null en las ventas confirmadas antes o por caminos sin clave.
        /// </summary>
        public Guid? ClaveConfirmacion { get; set; }

        [Required]
        [StringLength(20)]
        public string Numero { get; set; } = string.Empty;

        /// <summary>
        /// H-01: número original de cotización («COT-…») cuando la venta nació como cotización y fue renumerada a «VTA-…»
        /// al emitir el primer documento que copia el número (contrato/pagaré) o al confirmarse. Referencia histórica:
        /// null en ventas que nunca se renumeraron (nacieron «VTA-» o ya estaban confirmadas).
        /// </summary>
        [StringLength(20)]
        public string? NumeroOrigen { get; set; }

        public int? ClienteId { get; set; }

        [StringLength(200)]
        public string? NombreClienteLibre { get; set; }

        /// <summary>Número de documento del contacto sin registrar (de cualquier tipo, ver <see cref="TipoDocumentoClienteLibre"/>).</summary>
        [StringLength(20)]
        public string? DniClienteLibre { get; set; }

        /// <summary>Tipo de documento del contacto sin registrar (TiposDocumentoIdentidad). Vacío = DNI (ventas anteriores).</summary>
        [StringLength(20)]
        public string? TipoDocumentoClienteLibre { get; set; }

        [StringLength(30)]
        public string? TelefonoClienteLibre { get; set; }

        [Required]
        public DateTime FechaVenta { get; set; } = DateTime.UtcNow;

        [Required]
        public EstadoVenta Estado { get; set; } = EstadoVenta.Cotizacion;

        [Required]
        public TipoPago TipoPago { get; set; } = TipoPago.Efectivo;

        public decimal Subtotal { get; set; }
        public decimal Descuento { get; set; } = 0;
        public decimal IVA { get; set; }
        public decimal Total { get; set; }

        /// <summary>Trazabilidad informativa (ver TrazabilidadMonetaria). Null en modo pesos y en lo anterior.</summary>
        public decimal? CotizacionAplicada { get; set; }

        // ── Fase 4.9: moneda comercial (VP-02). Las ventas anteriores quedan en ARS y no se recalculan. ──

        /// <summary>Moneda en la que se pacta la operación. USD: lo que debe el cliente está fijado en dólares; los pesos (y la factura) son su equivalente a la cotización pactada.</summary>
        public CodigoMoneda MonedaComercial { get; set; } = CodigoMoneda.ARS;

        /// <summary>Total pactado en dólares (equivalente del total a cobrar a la cotización pactada, al centavo). Solo en ventas en USD.</summary>
        public decimal? TotalPactadoUsd { get; set; }

        /// <summary>Cotización (dólar oficial comprador) con la que se calcularon los importes de una venta en USD. Queda fija (inmutable) al confirmar.</summary>
        public decimal? CotizacionPactada { get; set; }

        /// <summary>Registro de cotización (<see cref="DolarCotizacion"/>) de <see cref="CotizacionPactada"/>.</summary>
        public int? CotizacionPactadaId { get; set; }

        /// <summary>Fuente de la cotización pactada, como texto congelado (p. ej. «DolarApi · automática»).</summary>
        [StringLength(80)]
        public string? CotizacionPactadaFuente { get; set; }

        /// <summary>Fecha del dato de la cotización pactada (UTC).</summary>
        public DateTime? CotizacionPactadaFechaUtc { get; set; }

        /// <summary>
        /// P-02 / P5: versión del criterio fiscal (alícuota de servicios, redondeo, discriminación del recargo) con la que se
        /// calculó esta operación. Los reportes y comprobantes la releen con ESA versión. 1 = reglas vigentes al 2026-11-12
        /// (backfill de toda venta existente). Ver Helpers/CriterioFiscal.cs.
        /// </summary>
        public int CriterioFiscalVersion { get; set; } = Helpers.CriterioFiscalRegistry.VersionInicial;

        /// <summary>
        /// P-02 / P5: alícuota (%) de los servicios (armados/envío) con la que se calculó esta operación, congelada al crearla.
        /// Null = operación anterior al snapshot: se relee con la alícuota de su versión (comportamiento previo; su tratamiento
        /// definitivo queda pendiente de decisión, ver docs/p02-versionado-fiscal-diseno.md §8).
        /// </summary>
        public decimal? AlicuotaServiciosSnapshot { get; set; }

        // Crédito personal
        public int? CreditoId { get; set; }

        // Snapshot de límite aplicado al momento de crear la operación
        public decimal? LimiteAplicado { get; set; }
        public decimal? PuntajeAlMomento { get; set; }
        public int? PresetIdAlMomento { get; set; }
        public decimal? OverrideAlMomento { get; set; }
        public decimal? ExcepcionAlMomento { get; set; }

        // Autorización
        public EstadoAutorizacionVenta EstadoAutorizacion { get; set; } = EstadoAutorizacionVenta.NoRequiere;
        public bool RequiereAutorizacion { get; set; } = false;

        [StringLength(200)]
        public string? UsuarioSolicita { get; set; }

        public DateTime? FechaSolicitudAutorizacion { get; set; }

        [StringLength(200)]
        public string? UsuarioAutoriza { get; set; }

        public DateTime? FechaAutorizacion { get; set; }

        [StringLength(1000)]
        public string? MotivoAutorizacion { get; set; }

        [StringLength(1000)]
        public string? MotivoRechazo { get; set; }

        /// <summary>
        /// Razones de autorización en formato JSON (TipoRazonAutorizacion[])
        /// </summary>
        public string? RazonesAutorizacionJson { get; set; }

        /// <summary>
        /// Requisitos pendientes en formato JSON (TipoRequisitoPendiente[])
        /// </summary>
        public string? RequisitosPendientesJson { get; set; }

        /// <summary>
        /// H4-E2: nota de crédito del cliente con la que se paga la venta (TipoPago = NotaCredito). Es la selección del
        /// operador; el consumo real del saldo ocurre al confirmar y queda en <see cref="NotaCreditoUso"/>.
        /// </summary>
        public int? NotaCreditoId { get; set; }

        // Información adicional
        public int? AperturaCajaId { get; set; }

        [StringLength(450)]
        public string? VendedorUserId { get; set; }

        [StringLength(200)]
        public string? VendedorNombre { get; set; }

        [StringLength(500)]
        public string? Observaciones { get; set; }

        public DateTime? FechaConfirmacion { get; set; }
        public DateTime? FechaFacturacion { get; set; }
        public DateTime? FechaEntrega { get; set; }
        public DateTime? FechaCancelacion { get; set; }

        /// <summary>
        /// Fecha en que se configuró el financiamiento del crédito personal.
        /// Se usa para evitar redireccionamientos repetidos a ConfigurarVenta.
        /// </summary>
        public DateTime? FechaConfiguracionCredito { get; set; }

        [StringLength(500)]
        public string? MotivoCancelacion { get; set; }

        // Trazabilidad: cotización origen (nullable — solo ventas generadas por conversión)
        public int? CotizacionOrigenId { get; set; }

        /// <summary>
        /// Descuento (negativo) o recargo (positivo) del medio de pago Efectivo/Transferencia que el cotizador mostró y
        /// la venta cobró: porcentaje y monto aplicados sobre el total de lista. Null = sin ajuste. Tarjeta/débito/digital
        /// lo guardan en <see cref="DatosTarjeta"/>.
        /// </summary>
        [System.ComponentModel.DataAnnotations.Schema.Column(TypeName = "decimal(9,4)")]
        public decimal? AjusteMedioPagoPorcentaje { get; set; }

        [System.ComponentModel.DataAnnotations.Schema.Column(TypeName = "decimal(18,2)")]
        public decimal? AjusteMedioPagoMonto { get; set; }

        // Navigation properties
        public virtual Cliente? Cliente { get; set; }
        public virtual Cotizacion? CotizacionOrigen { get; set; }
        public virtual Credito? Credito { get; set; }
        public virtual NotaCredito? NotaCredito { get; set; }
        public virtual AperturaCaja? AperturaCaja { get; set; }
        public virtual ApplicationUser? VendedorUser { get; set; }
        public virtual ICollection<VentaDetalle> Detalles { get; set; } = new List<VentaDetalle>();
        public virtual ICollection<Factura> Facturas { get; set; } = new List<Factura>();
        public virtual DatosTarjeta? DatosTarjeta { get; set; }
        public virtual DatosCheque? DatosCheque { get; set; }
        public virtual VentaEnvio? Envio { get; set; }
        public virtual ICollection<MovimientoCaja> MovimientosCaja { get; set; } = new List<MovimientoCaja>();

        // Montos derivados (no persistidos). Ventas nuevas: Total = productos + armados + envío, todo con el
        // recargo del medio de pago. Ventas legacy (VentaEnvio.IncluidoEnTotal = false): Total = sólo productos
        // y el envío se cobra aparte. Fórmula única en VentaMontos.
        // ImporteEnvio (importe del envío, esté o no dentro de Total) requiere Envio cargado (Include): sin él vale 0.
        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public decimal ImporteEnvio => Helpers.VentaMontos.NormalizarImporteEnvio(Envio?.CostoEnvio);

        /// <summary>Envío que se suma a Total para llegar a lo que hay que cobrar (sólo envíos legacy).</summary>
        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public decimal ImporteEnvioFueraDelTotal => Helpers.VentaMontos.NormalizarImporteEnvio(Envio?.CostoFueraDelTotal);

        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public decimal TotalACobrar => Helpers.VentaMontos.CalcularTotalACobrar(Total, Envio?.CostoFueraDelTotal);

        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public decimal TotalFacturable => Helpers.VentaMontos.CalcularTotalFacturable(Total);
    }
}
