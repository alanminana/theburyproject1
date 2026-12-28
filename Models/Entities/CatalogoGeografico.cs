using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.Entities
{
    /// <summary>
    /// Provincia de la lista oficial (Georef, la API pública del Estado). La clave es el código INDEC («06» Buenos Aires).
    /// Las 24 vienen sembradas con la migración; la descarga solo actualiza sus nombres.
    /// </summary>
    public class ProvinciaOficial
    {
        [StringLength(2)]
        public string Id { get; set; } = string.Empty;

        [Required]
        [StringLength(80)]
        public string Nombre { get; set; } = string.Empty;
    }

    /// <summary>
    /// Localidad de la lista oficial. Es un caché de lectura que la descarga reemplaza entero: los clientes guardan el nombre como
    /// texto, así que nada depende de estas filas.
    /// </summary>
    public class LocalidadOficial
    {
        /// <summary>Código INDEC de la localidad (por ejemplo «0643401002»).</summary>
        [StringLength(12)]
        public string Id { get; set; } = string.Empty;

        [Required]
        [StringLength(2)]
        public string ProvinciaId { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string Nombre { get; set; } = string.Empty;

        /// <summary>Partido o departamento: distingue nombres repetidos (Gerli está en Avellaneda y en Lanús).</summary>
        [StringLength(80)]
        public string? Departamento { get; set; }

        [StringLength(40)]
        public string? Categoria { get; set; }
    }

    /// <summary>Fila única con el estado de la lista oficial: qué se descargó, cuándo y el último intento.</summary>
    public class CatalogoGeograficoEstado
    {
        public const int IdUnico = 1;

        public int Id { get; set; } = IdUnico;

        /// <summary>Cambia con cada descarga que modifica la lista: el caché en memoria se arma por revisión.</summary>
        public Guid? Revision { get; set; }

        public DateTime? UltimaActualizacionUtc { get; set; }
        public DateTime? UltimoIntentoUtc { get; set; }
        public ResultadoActualizacionCatalogo UltimoResultado { get; set; }

        [StringLength(500)]
        public string? UltimoMensaje { get; set; }

        public int CantidadLocalidades { get; set; }

        /// <summary>SHA-256 del contenido descargado: una descarga igual no reescribe la lista.</summary>
        [StringLength(64)]
        public string? Huella { get; set; }
    }
}
