using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Base;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.Entities
{
    /// <summary>
    /// Resultado de una fila de un lote. En la importación inicial se registran las filas que no se crearon (sin cambios,
    /// origen modificado, conflicto, error); en una corrección, todas las filas, con los valores antes y después.
    /// </summary>
    public class ImportacionLoteItem : AuditableEntity
    {
        public int ImportacionLoteId { get; set; }
        public ImportacionLote? ImportacionLote { get; set; }

        /// <summary>Número de fila del archivo (corrección), contando el encabezado como fila 1.</summary>
        public int? Fila { get; set; }

        public EntidadMaestra EntidadTipo { get; set; }
        public int? EntidadId { get; set; }

        [StringLength(100)]
        public string? ClaveOrigen { get; set; }

        public AccionImportacionItem Accion { get; set; }

        [StringLength(1000)]
        public string? Mensaje { get; set; }

        /// <summary>Cambios por campo en JSON: <c>[{"campo","antes","despues"}]</c>.</summary>
        public string? CambiosJson { get; set; }

        /// <summary>Versión (RowVersion) del registro al exportar el archivo de corrección.</summary>
        public byte[]? VersionEsperada { get; set; }

        public bool Aplicado { get; set; }
    }
}
