using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Base;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.Entities
{
    /// <summary>
    /// Cotización del dólar aceptada por el ERP (historial). Una fila nunca cambia de valores: solo se actualiza
    /// <see cref="UltimaVerificacionUtc"/> cuando el proveedor confirma el mismo dato, o se anula una carga manual.
    /// El usuario que la registró es <see cref="AuditableEntity.CreatedBy"/>.
    /// </summary>
    public class DolarCotizacion : AuditableEntity
    {
        public TipoDolar Tipo { get; set; }
        public FuenteCotizacionDolar Fuente { get; set; }
        public OrigenCotizacionDolar Origen { get; set; }

        /// <summary>Pesos por dólar, comprador.</summary>
        public decimal Compra { get; set; }

        /// <summary>Pesos por dólar, vendedor. Opcional en cargas manuales: el ERP solo calcula con el comprador.</summary>
        public decimal? Venta { get; set; }

        /// <summary>Fecha del dato según el proveedor (UTC). En cargas manuales, el momento de la carga.</summary>
        public DateTime FechaDatoUtc { get; set; }

        /// <summary>Momento en que el ERP registró el dato (UTC).</summary>
        public DateTime RegistradaUtc { get; set; }

        /// <summary>Última vez que el proveedor devolvió este mismo dato (UTC).</summary>
        public DateTime UltimaVerificacionUtc { get; set; }

        /// <summary>Solo cargas manuales: hasta cuándo tiene prioridad sobre las automáticas. Null = hasta que se quite.</summary>
        public DateTime? ManualHastaUtc { get; set; }

        /// <summary>Solo cargas manuales: momento en que un usuario le quitó la prioridad (o la reemplazó otra carga).</summary>
        public DateTime? ManualFinalizadaUtc { get; set; }

        [StringLength(100)]
        public string? ManualFinalizadaPor { get; set; }

        [StringLength(500)]
        public string? Motivo { get; set; }
    }
}
