using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Base;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.Entities
{
    /// <summary>
    /// Inconsistencia detectada por una regla de Calidad de datos sobre un maestro. A lo sumo una abierta por
    /// (entidad, registro, regla, campo); se resuelve sola cuando la revalidación deja de encontrarla.
    /// </summary>
    public class InconsistenciaDato : AuditableEntity
    {
        public EntidadMaestra EntidadTipo { get; set; }
        public int EntidadId { get; set; }

        /// <summary>Código estable de la regla (por ejemplo, PRV-CUIT-PROVISIONAL).</summary>
        [Required, StringLength(40)]
        public string Regla { get; set; } = string.Empty;

        [Required, StringLength(60)]
        public string Campo { get; set; } = string.Empty;

        public GravedadInconsistencia Gravedad { get; set; }
        public EstadoInconsistencia Estado { get; set; } = EstadoInconsistencia.Abierta;
        public OrigenInconsistencia Origen { get; set; }

        /// <summary>Detalle para el usuario. No repite el dato personal: describe el problema.</summary>
        [StringLength(500)]
        public string? Detalle { get; set; }

        public DateTime DetectadaEn { get; set; }
        public DateTime UltimaRevisionEn { get; set; }
        public DateTime? ResueltaEn { get; set; }

        [StringLength(256)]
        public string? ResueltaPor { get; set; }
    }
}
