using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Base;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.Entities
{
    /// <summary>
    /// Una corrida de importación: la inicial de maestros desde un paquete, o una corrección por CSV desde Calidad de datos.
    /// </summary>
    public class ImportacionLote : AuditableEntity
    {
        public TipoImportacionLote Tipo { get; set; }
        public EstadoImportacionLote Estado { get; set; } = EstadoImportacionLote.EnCurso;

        /// <summary>Entidad corregida (solo en una corrección).</summary>
        public EntidadMaestra? Entidad { get; set; }

        [StringLength(30)]
        public string? SistemaOrigen { get; set; }

        /// <summary>hash_funcional del paquete (importación inicial).</summary>
        [StringLength(64)]
        public string? PaqueteHash { get; set; }

        [StringLength(20)]
        public string? PaqueteVersion { get; set; }

        /// <summary>Nombre del archivo subido (corrección). Solo el nombre, nunca una ruta del servidor.</summary>
        [StringLength(260)]
        public string? ArchivoNombre { get; set; }

        /// <summary>sha256 del archivo subido: confirmar exige el mismo archivo de la vista previa.</summary>
        [StringLength(64)]
        public string? ArchivoHash { get; set; }

        [StringLength(256)]
        public string? Usuario { get; set; }

        public DateTime Inicio { get; set; }
        public DateTime? Fin { get; set; }

        public int TotalFilas { get; set; }
        public int Creados { get; set; }
        public int Modificados { get; set; }
        public int SinCambios { get; set; }
        public int Conflictos { get; set; }
        public int Errores { get; set; }

        /// <summary>Resumen en JSON (conteos por entidad, conciliación, avisos). Sin datos personales.</summary>
        public string? Resumen { get; set; }

        public ICollection<ImportacionLoteItem> Items { get; set; } = new List<ImportacionLoteItem>();
    }
}
