using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Base;

namespace TheBuryProject.Models.Entities
{
    public enum EstadoCobroDolaresPendiente
    {
        /// <summary>El cajero declaró que la operación se cobra en dólares billete y todavía falta registrar (parte de) la recepción.</summary>
        Pendiente = 0,

        /// <summary>La recepción cubrió la operación.</summary>
        Completado = 1,

        /// <summary>Un usuario indicó, con motivo, que lo que faltaba se cobró en pesos.</summary>
        Descartado = 2,

        /// <summary>La operación se anuló (venta cancelada o cobro de cuota anulado): ya no hay nada que recibir. Lo resuelve el cierre de caja.</summary>
        OperacionAnulada = 3
    }

    /// <summary>
    /// Fase 4.8 (D48-04): estado pendiente EXPLÍCITO de un cobro en dólares billete. El ingreso en pesos de la operación se registra al
    /// confirmarla y la recepción de los dólares es un paso posterior: si ese paso se interrumpe, la caja en pesos tendría un ingreso que
    /// no existe. Al declarar el cobro en dólares queda este registro, que impide cerrar la caja hasta completar la recepción o descartarla
    /// con motivo (auditado). Exactamente uno de <see cref="VentaId"/> o <see cref="PagoCuotaId"/>.
    /// </summary>
    public class CobroDolaresPendiente : AuditableEntity
    {
        public int AperturaCajaId { get; set; }

        public int? VentaId { get; set; }

        public int? PagoCuotaId { get; set; }

        [Required]
        [StringLength(100)]
        public string Operacion { get; set; } = string.Empty;

        public EstadoCobroDolaresPendiente Estado { get; set; } = EstadoCobroDolaresPendiente.Pendiente;

        [Required]
        [StringLength(50)]
        public string Usuario { get; set; } = string.Empty;

        public DateTime FechaDeclaracion { get; set; } = DateTime.UtcNow;

        [StringLength(50)]
        public string? ResueltoPor { get; set; }

        public DateTime? FechaResolucion { get; set; }

        [StringLength(300)]
        public string? MotivoDescarte { get; set; }

        public virtual AperturaCaja AperturaCaja { get; set; } = null!;
    }
}
