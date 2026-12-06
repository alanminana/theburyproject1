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

        public bool ActualizacionAutomatica { get; set; }

        public FuenteCotizacionDolar FuenteAutomatica { get; set; } = FuenteCotizacionDolar.DolarApi;

        public int FrecuenciaMinutos { get; set; } = 180;

        /// <summary>Antigüedad máxima del dato antes de marcarlo desactualizado. 96 h cubre fines de semana largos.</summary>
        public int HorasVigenciaDato { get; set; } = 96;

        /// <summary>Variación máxima del oficial comprador que se acepta sin confirmación de un usuario.</summary>
        public decimal VariacionMaximaPorcentaje { get; set; } = 15m;
    }
}
