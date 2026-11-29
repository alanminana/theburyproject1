using TheBuryProject.Models.Base;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.Entities
{
    /// <summary>
    /// Auditoría de una conversión masiva de precios: activación, revaluación o reversión. No se edita ni se borra.
    /// </summary>
    public class ConversionMonetaria : AuditableEntity
    {
        public TipoConversionMonetaria Tipo { get; set; }

        public DateTime FechaUtc { get; set; }

        public string Usuario { get; set; } = string.Empty;

        /// <summary>true cuando la disparó la revaluación automática.</summary>
        public bool Automatica { get; set; }

        public string Motivo { get; set; } = string.Empty;

        /// <summary>Cotización usada (fila de <c>CotizacionesDolar</c>), con su fuente y origen.</summary>
        public int CotizacionId { get; set; }

        public FuenteCotizacionDolar Fuente { get; set; }

        public bool CotizacionManual { get; set; }

        public bool CotizacionDesactualizada { get; set; }

        public decimal? CompraAnterior { get; set; }

        public decimal CompraAplicada { get; set; }

        /// <summary>Período monetario resultante.</summary>
        public int EpocaMonetaria { get; set; }

        /// <summary>Huella de la vista previa que se confirmó.</summary>
        public string Huella { get; set; } = string.Empty;

        public Guid ClaveOperacion { get; set; }

        // Estado inmediatamente anterior y resultante: lo necesario para recuperar la conversión con exactitud.
        public int EpocaAnterior { get; set; }

        public int? CotizacionAnteriorId { get; set; }

        public DateTime? AplicadaAnteriorUtc { get; set; }

        /// <summary>Resumen de todos los importes vigentes tal como quedaron.</summary>
        public string? HuellaPosterior { get; set; }

        /// <summary>Último historial, evento y lote de precios existentes al confirmar.</summary>
        public string? MarcaHistoriales { get; set; }

        /// <summary>En una recuperación, la conversión que dejó sin efecto.</summary>
        public int? RecuperaConversionId { get; set; }

        public int Productos { get; set; }

        public int PreciosLista { get; set; }

        public int Servicios { get; set; }

        public virtual ICollection<ConversionMonetariaItem> Items { get; set; } = new List<ConversionMonetariaItem>();
    }

    /// <summary>Un importe afectado por una conversión: antes y después.</summary>
    public class ConversionMonetariaItem
    {
        public long Id { get; set; }

        public int ConversionId { get; set; }

        public EntidadConvertida Entidad { get; set; }

        public int RegistroId { get; set; }

        public string Campo { get; set; } = string.Empty;

        public decimal ArsAnterior { get; set; }

        public decimal? UsdAnterior { get; set; }

        /// <summary>Referencia USD usada en la operación (en una reversión, la que se usó para volver a pesos).</summary>
        public decimal Usd { get; set; }

        public decimal ArsResultante { get; set; }

        /// <summary>Margen en pesos del precio de lista antes de la operación, cuando se recalculó.</summary>
        public decimal? MargenAnterior { get; set; }

        public virtual ConversionMonetaria Conversion { get; set; } = null!;
    }
}
