using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using TheBuryProject.Models.Base;

namespace TheBuryProject.Models.Entities
{
    public enum EstadoTrasladoDolares
    {
        /// <summary>Los dólares salieron de la caja de origen y todavía no los recibió la caja destino.</summary>
        EnTransito = 0,

        /// <summary>La caja destino los contó y los ingresó en su turno.</summary>
        Recibido = 1,

        /// <summary>No llegaron a recibirse: volvieron a la caja de origen (reintegro en su turno abierto), con motivo.</summary>
        Anulado = 2
    }

    /// <summary>
    /// Fase 4.8: traslado de DÓLARES BILLETE entre dos cajas, en dos pasos. Enviar registra el egreso en el turno abierto de la caja de origen
    /// (los dólares quedan «en tránsito»); recibir lo confirma alguien de la caja destino e ingresa los dólares en SU turno abierto. Mientras
    /// está en tránsito se puede anular: los dólares vuelven a la caja de origen. Cada paso deja su movimiento en el libro de dólares.
    /// </summary>
    public class TrasladoDolares : AuditableEntity
    {
        public int CajaOrigenId { get; set; }

        /// <summary>Turno de la caja de origen donde salió el dinero.</summary>
        public int AperturaOrigenId { get; set; }

        public int CajaDestinoId { get; set; }

        /// <summary>Turno de la caja destino que lo recibió (o, si se anuló, el turno de la caja de origen que recibió el reintegro).</summary>
        public int? AperturaResolucionId { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal MontoUsd { get; set; }

        [Required]
        [StringLength(300)]
        public string Motivo { get; set; } = string.Empty;

        public EstadoTrasladoDolares Estado { get; set; } = EstadoTrasladoDolares.EnTransito;

        [Required]
        [StringLength(50)]
        public string UsuarioEnvio { get; set; } = string.Empty;

        public DateTime FechaEnvio { get; set; } = DateTime.UtcNow;

        [StringLength(50)]
        public string? UsuarioResolucion { get; set; }

        public DateTime? FechaResolucion { get; set; }

        [StringLength(300)]
        public string? MotivoAnulacion { get; set; }

        /// <summary>Egreso en el libro de dólares de la caja de origen.</summary>
        public int MovimientoSalidaId { get; set; }

        /// <summary>Ingreso en la caja destino (recibido) o reintegro en la caja de origen (anulado).</summary>
        public int? MovimientoResolucionId { get; set; }

        public Guid IdempotencyKey { get; set; }

        public virtual Caja CajaOrigen { get; set; } = null!;
        public virtual Caja CajaDestino { get; set; } = null!;
        public virtual AperturaCaja AperturaOrigen { get; set; } = null!;
        public virtual AperturaCaja? AperturaResolucion { get; set; }
        public virtual MovimientoCajaDolares MovimientoSalida { get; set; } = null!;
        public virtual MovimientoCajaDolares? MovimientoResolucion { get; set; }
    }
}
