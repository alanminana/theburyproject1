using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using TheBuryProject.Models.Base;

namespace TheBuryProject.Models.Entities
{
    /// <summary>
    /// Registro de apertura de caja
    /// </summary>
    public class AperturaCaja  : AuditableEntity
    {
        [Required]
        public int CajaId { get; set; }

        [Required]
        public DateTime FechaApertura { get; set; } = DateTime.UtcNow;

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal MontoInicial { get; set; }

        /// <summary>Fase 4.8: fondo inicial en dólares billete. Va solo al saldo y al arqueo en dólares; nunca a los de pesos.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal MontoInicialUsd { get; set; }

        [Required]
        [StringLength(50)]
        public string UsuarioApertura { get; set; } = string.Empty;

        [StringLength(500)]
        public string? ObservacionesApertura { get; set; }

        public bool Cerrada { get; set; } = false;

        // Navegación
        public virtual Caja Caja { get; set; } = null!;
        public virtual ICollection<MovimientoCaja> Movimientos { get; set; } = new List<MovimientoCaja>();
        public virtual CierreCaja? Cierre { get; set; }
        public virtual ICollection<MovimientoCajaDolares> MovimientosDolares { get; set; } = new List<MovimientoCajaDolares>();
    }
}