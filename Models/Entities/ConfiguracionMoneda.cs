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

        /// <summary>
        /// Fase 4 (C-15): un SuperAdmin habilitó los créditos en dólares. Desactivada por defecto. Apagar la dolarización de precios no la
        /// cambia, y apagarla no altera los créditos ya otorgados. No alcanza por sí sola: la compuerta además exige el laboratorio de la fase 4.
        /// </summary>
        public bool CreditosEnDolaresHabilitados { get; set; }

        /// <summary>
        /// Fase 4.8 (D48-02): al recibir dólares billete, el vuelto en pesos tiene que ser MENOR que el equivalente de este importe en dólares.
        /// Arranca en US$ 100 (el billete más grande) y no puede superarlo. Lo cambia un usuario con moneda.configure, con motivo y auditoría.
        /// El valor definitivo queda sujeto a la aprobación comercial.
        /// </summary>
        public decimal VueltoMaximoUsd { get; set; } = 100m;

        /// <summary>
        /// A10 (T1): autorización EXPLÍCITA de ESTA instalación para operar en dólares. Nace en false (cerrada). Solo la cambia
        /// <c>IInstalacionDolares</c>, un SuperAdmin, con motivo y auditoría; <c>CreditosDolaresSaveGuard</c> rechaza cualquier otro camino de escritura.
        /// Nunca se deduce del entorno (<c>Environment</c>) ni de una variable de configuración.
        /// </summary>
        public bool InstalacionDolaresAutorizada { get; set; }

        /// <summary>Usuario que dejó la autorización en su estado actual (autorizó o revocó).</summary>
        public string? InstalacionDolaresCambiadaPor { get; set; }

        public DateTime? InstalacionDolaresCambiadaUtc { get; set; }

        /// <summary>
        /// Primera vez que se autorizó (no se borra al revocar). Si no es null, la instalación puede tener operaciones en dólares: revocar cierra lo nuevo
        /// (precios, otorgar, caja) pero NO impide cobrar lo ya otorgado, igual que deshabilitar el otorgamiento (C-15).
        /// </summary>
        public DateTime? InstalacionDolaresPrimeraAutorizacionUtc { get; set; }
    }
}
