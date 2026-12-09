using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using TheBuryProject.Models.Base;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.Entities
{
    /// <summary>
    /// Fase 4.8: movimiento de DÓLARES BILLETE de una apertura de caja. Es un libro aparte del de pesos (<see cref="MovimientoCaja"/>):
    /// sus importes son dólares y nunca se suman a los totales, arqueos ni cierres en pesos. Saldo, arqueo y cierre en dólares son
    /// independientes. La cotización y el equivalente en pesos son informativos (lo que se usó al registrar un cobro o un cambio).
    /// </summary>
    public class MovimientoCajaDolares : AuditableEntity
    {
        [Required]
        public int AperturaCajaId { get; set; }

        [Required]
        public DateTime FechaMovimiento { get; set; } = DateTime.UtcNow;

        [Required]
        public TipoMovimientoCaja Tipo { get; set; }

        [Required]
        public ConceptoMovimientoCaja Concepto { get; set; }

        /// <summary>Dólares billete que entraron o salieron (siempre positivo; el sentido lo da <see cref="Tipo"/>).</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal MontoUsd { get; set; }

        /// <summary>Cotización usada para convertir, si el movimiento cancela un importe en pesos (cobro, cambio). Null en un movimiento manual.</summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal? TipoCambio { get; set; }

        /// <summary>Pesos que representó el movimiento a <see cref="TipoCambio"/>. Informativo; no entra en la caja en pesos.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? EquivalentePesos { get; set; }

        /// <summary>Cotización del dólar (DolarCotizacion) usada, cuando corresponde.</summary>
        public int? TipoCambioCotizacionId { get; set; }

        [Required]
        [StringLength(500)]
        public string Descripcion { get; set; } = string.Empty;

        [StringLength(100)]
        public string? Referencia { get; set; }

        public int? VentaId { get; set; }

        public int? PagoCuotaId { get; set; }

        [Required]
        [StringLength(50)]
        public string Usuario { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Observaciones { get; set; }

        public Guid? IdempotencyKey { get; set; }

        /// <summary>
        /// Fase 4.8, recepción de dólares billete: egreso en pesos (concepto CambioMoneda) por el equivalente que este ingreso de dólares
        /// reemplaza. Así la caja en pesos refleja lo que realmente quedó (incluido el vuelto) y la operación sigue siendo en pesos.
        /// </summary>
        public int? MovimientoCajaPesosId { get; set; }

        /// <summary>
        /// Recepción de dólares billete: vuelto entregado en pesos (incluido en <see cref="EquivalentePesos"/>; lo aplicado a la operación es
        /// la diferencia). Se guarda para que un reintento devuelva exactamente el resultado original. Null en los demás movimientos.
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? VueltoPesos { get; set; }

        // Navegación
        public virtual AperturaCaja AperturaCaja { get; set; } = null!;
        public virtual Venta? Venta { get; set; }
        public virtual MovimientoCaja? MovimientoCajaPesos { get; set; }
    }
}
