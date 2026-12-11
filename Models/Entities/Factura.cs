using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using TheBuryProject.Models.Base;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.Entities
{
    public class Factura  : AuditableEntity
    {
        [Required]
        public int VentaId { get; set; }

        [Required]
        [StringLength(50)]
        public string Numero { get; set; } = string.Empty;

        [Required]
        public TipoFactura Tipo { get; set; } = TipoFactura.B;

        [StringLength(50)]
        public string? PuntoVenta { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateTime FechaEmision { get; set; } = DateTime.UtcNow;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Subtotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal IVA { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Total { get; set; }

        // ── Fase 4.9 (VP-05): factura en pesos de una venta pactada en USD. Cotización de facturación guardada APARTE de la pactada, aunque hoy
        //    coincidan (se confirma y factura en el mismo paso). Null en facturas de ventas en pesos. Criterio fiscal pendiente del contador (D48-03). ──

        [Column(TypeName = "decimal(18,4)")]
        public decimal? CotizacionFactura { get; set; }

        public int? CotizacionFacturaId { get; set; }

        [StringLength(80)]
        public string? CotizacionFacturaFuente { get; set; }

        public DateTime? CotizacionFacturaFechaUtc { get; set; }

        /// <summary>Total pactado en USD de la venta al emitir (referencia; el comprobante es en pesos).</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? TotalPactadoUsd { get; set; }

        public bool Anulada { get; set; } = false;

        public DateTime? FechaAnulacion { get; set; }

        [StringLength(500)]
        public string? MotivoAnulacion { get; set; }

        // Navegación
        public virtual Venta Venta { get; set; } = null!;
    }
}