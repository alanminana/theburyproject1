using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;

namespace TheBuryProject.ViewModels
{
    public class CuotaViewModel
    {
        public int Id { get; set; }

        [Display(Name = "Crédito")]
        public int CreditoId { get; set; }

        // NUEVAS PROPIEDADES
        public string CreditoNumero { get; set; } = string.Empty;
        public string ClienteNombre { get; set; } = string.Empty;

        [Display(Name = "Cuota Nro.")]
        public int NumeroCuota { get; set; }

        [Display(Name = "Capital")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal MontoCapital { get; set; }

        [Display(Name = "Interés")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal MontoInteres { get; set; }

        [Display(Name = "Total Cuota")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal MontoTotal { get; set; }

        [Display(Name = "Fecha Vencimiento")]
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:dd/MM/yyyy}")]
        public DateTime FechaVencimiento { get; set; }

        [Display(Name = "Fecha Pago")]
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:dd/MM/yyyy}")]
        public DateTime? FechaPago { get; set; }

        [Display(Name = "Monto Pagado")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal MontoPagado { get; set; }

        [Display(Name = "Punitorio")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal MontoPunitorio { get; set; }

        [Display(Name = "Estado")]
        public EstadoCuota Estado { get; set; }

        [Display(Name = "Medio de Pago")]
        public string? MedioPago { get; set; }

        [Display(Name = "Recargo medio de pago")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal RecargoMedioPago { get; set; }

        [Display(Name = "Comprobante")]
        public string? ComprobantePago { get; set; }

        [Display(Name = "Observaciones")]
        [DataType(DataType.MultilineText)]
        public string? Observaciones { get; set; }

        /// <summary>
        /// PUN-ML9-E: RowVersion (Base64) de la cuota al momento de la lectura, para que el pago
        /// múltiple pueda enviarlo de vuelta al confirmar y el servidor detecte concurrencia.
        /// </summary>
        public string CuotaRowVersionBase64 { get; set; } = string.Empty;

        // Propiedades calculadas
        public string EstadoTexto => Estado.ToString();

        /// <summary>
        /// PUN-ML7: "en mora hoy", derivado con <see cref="EstadoCuotaResolver.EstaVencidaDerivado"/>
        /// contra la fecha comercial de Argentina (antes: <c>DateTime.UtcNow</c> directo — cruzaba de
        /// día hasta 3hs antes de la medianoche real, y solo consideraba <see cref="EstadoCuota.Pendiente"/>,
        /// dejando afuera una cuota <see cref="EstadoCuota.Parcial"/> vencida, a diferencia del resto
        /// del sistema — ver <c>ClienteScoringCalculator</c>/<c>MoraService</c>/<c>ClienteAptitudService</c>).
        /// Un ViewModel no recibe DI: usa <see cref="RelojComercial.Sistema"/>, el mismo reloj de
        /// producción por defecto que ya usan los servicios cuando no se les inyecta uno de test.
        /// </summary>
        public bool EstaVencida =>
            EstadoCuotaResolver.EstaVencidaDerivado(Estado, FechaVencimiento, RelojComercial.Sistema.HoyComercial);
        public int DiasAtraso =>
            EstadoCuotaResolver.DiasAtrasoDerivado(Estado, FechaVencimiento, RelojComercial.Sistema.HoyComercial);
        /// <summary>
        /// Saldo de la cuota en pesos. En pesos fijos es lo de siempre. En un crédito en dólares las columnas en pesos NO son deuda: hay que
        /// informar <see cref="SaldoEquivalentePesos"/> (equivalente a la cotización del día) y, si falta, falla en voz alta en vez de mostrar un
        /// importe en pesos que no es el real.
        /// </summary>
        public decimal SaldoPendiente => EsEnDolares
            ? SaldoEquivalentePesos ?? throw new InvalidOperationException(
                "La cuota de un crédito en dólares necesita su equivalente en pesos (SaldoEquivalentePesos) para expresar el saldo.")
            : MontoTotal + MontoPunitorio - MontoPagado;

        // ---- Fase 4: créditos en dólares. Todo nulo / pesos fijos para los créditos de siempre. ----
        public ModalidadCredito Modalidad { get; set; } = ModalidadCredito.PesosFijos;
        public bool EsEnDolares => Modalidad == ModalidadCredito.Dolares;
        public decimal? MontoCapitalUsd { get; set; }
        public decimal? MontoInteresUsd { get; set; }
        public decimal? MontoTotalUsd { get; set; }
        public decimal? MontoPagadoUsd { get; set; }
        public decimal? MontoPunitorioUsd { get; set; }

        /// <summary>Saldo en dólares (total + punitorio − pagado); null en pesos fijos.</summary>
        public decimal? SaldoPendienteUsd => EsEnDolares
            ? (MontoTotalUsd ?? 0m) + (MontoPunitorioUsd ?? 0m) - (MontoPagadoUsd ?? 0m)
            : null;

        /// <summary>Equivalente en pesos del saldo en dólares a la cotización informada en <see cref="CotizacionEquivalente"/> (lo completa quien arma la vista).</summary>
        public decimal? SaldoEquivalentePesos { get; set; }

        public decimal? CotizacionEquivalente { get; set; }
        /// <summary>Fase 4.5: de dónde sale <see cref="CotizacionEquivalente"/>: vigente (actual), vencida o de origen (no actuales). Solo lectura.</summary>
        public TheBuryProject.Services.Moneda.OrigenCotizacionEquivalente? OrigenEquivalente { get; set; }
        public DateTime? FechaCotizacionEquivalenteUtc { get; set; }
        public string EtiquetaEquivalente => TheBuryProject.Services.Moneda.ReferenciaCotizacion.Etiqueta(OrigenEquivalente, CotizacionEquivalente, FechaCotizacionEquivalenteUtc);

        // Propiedades de alerta visual
        [Display(Name = "Color de Alerta")]
        public string ColorAlerta { get; set; } = "#FF0000"; // Default rojo

        [Display(Name = "Descripción Alerta")]
        public string? DescripcionAlerta { get; set; }

        [Display(Name = "Prioridad")]
        public int NivelPrioridad { get; set; } = 5; // Default alta prioridad
    }
}