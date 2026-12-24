using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Base;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.Entities
{
    /// <summary>
    /// Vínculo entre un registro del ERP y su registro en el sistema de origen (trazabilidad de la importación de
    /// maestros). Hace idempotente la reimportación: una clave de origen ya vinculada no se vuelve a crear.
    /// </summary>
    public class RegistroOrigen : AuditableEntity
    {
        /// <summary>Sistema del que viene el dato (por ejemplo, MARTINEZ).</summary>
        [Required, StringLength(30)]
        public string SistemaOrigen { get; set; } = string.Empty;

        public EntidadMaestra EntidadTipo { get; set; }

        /// <summary>Clave estable en el origen: <c>TABLA:código</c>, como la escribe el paquete.</summary>
        [Required, StringLength(100)]
        public string ClaveOrigen { get; set; } = string.Empty;

        /// <summary>Id del registro creado en el ERP.</summary>
        public int EntidadId { get; set; }

        /// <summary>Código visible asignado por el paquete (PRD000001, CAT0001, MAR0001), si la entidad lo tiene.</summary>
        [StringLength(50)]
        public string? CodigoAsignado { get; set; }

        /// <summary>sha256 de la fila original; distinto en una reimportación = el origen cambió.</summary>
        [Required, StringLength(64)]
        public string HashOrigen { get; set; } = string.Empty;

        [Required, StringLength(64)]
        public string HashNormalizado { get; set; } = string.Empty;

        /// <summary>Valores originales usados (columnas origen_* del paquete), en JSON.</summary>
        public string? DatosOrigen { get; set; }

        /// <summary>Motivos del estado comercial asignado al importar (separados por «|»). No son inconsistencias.</summary>
        [StringLength(500)]
        public string? MotivosEstado { get; set; }

        public int ImportacionLoteId { get; set; }
        public ImportacionLote? ImportacionLote { get; set; }

        public DateTime FechaImportacion { get; set; }
    }
}
