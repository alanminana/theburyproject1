using TheBuryProject.Models.Base;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.Entities
{
    /// <summary>
    /// Fila única de configuración monetaria (Id = <see cref="IdUnico"/>, sembrada por la migración). Todo nace desactivado:
    /// modo pesos y sin actualización automática, así el ERP no hace llamadas externas hasta que alguien lo habilite.
    /// </summary>
    public class ConfiguracionMoneda : AuditableEntity
    {
        public const int IdUnico = 1;

        /// <summary>Solo lo cambiará el proceso de conversión controlado; esta pantalla no lo edita.</summary>
        public ModoMonetario Modo { get; set; } = ModoMonetario.Pesos;

        /// <summary>Aumenta en cada activación y reversión. Una reversión de precios no puede cruzar períodos.</summary>
        public int EpocaMonetaria { get; set; }

        /// <summary>
        /// Cotización APLICADA a los precios (distinta de la consultada): todas las columnas en pesos corresponden a ella.
        /// Estos tres datos son null en modo pesos.
        /// </summary>
        public int? CotizacionAplicadaId { get; set; }

        public decimal? CompraAplicada { get; set; }

        public DateTime? AplicadaUtc { get; set; }

        /// <summary>Aplicar sola cada cotización vigente a los precios. Si es false, la aplica un usuario.</summary>
        public bool RevaluacionAutomatica { get; set; }

        public bool ActualizacionAutomatica { get; set; }

        public FuenteCotizacionDolar FuenteAutomatica { get; set; } = FuenteCotizacionDolar.DolarApi;

        public int FrecuenciaMinutos { get; set; } = 180;

        /// <summary>Antigüedad máxima del dato antes de marcarlo desactualizado. 96 h cubre fines de semana largos.</summary>
        public int HorasVigenciaDato { get; set; } = 96;

        /// <summary>Variación máxima del oficial comprador que se acepta sin confirmación de un usuario.</summary>
        public decimal VariacionMaximaPorcentaje { get; set; } = 15m;
    }
}
