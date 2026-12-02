using TheBuryProject.Services;
using System.ComponentModel.DataAnnotations;

namespace TheBuryProject.ViewModels
{
    public class DatosCreditoPersonallViewModel
    {
        public int CreditoId { get; set; }
        public string CreditoNumero { get; set; } = string.Empty;

        [Display(Name = "Crédito Total Asignado")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal CreditoTotalAsignado { get; set; }

        [Display(Name = "Crédito Disponible")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal CreditoDisponible { get; set; }

        [Display(Name = "Monto a Financiar")]
        [Required(ErrorMessage = "El monto a financiar es requerido")]
        [Range(0.01, double.MaxValue, ErrorMessage = "El monto debe ser mayor a cero")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal MontoAFinanciar { get; set; }

        [Display(Name = "Cantidad de Cuotas")]
        [Required(ErrorMessage = "La cantidad de cuotas es requerida")]
        [Range(1, 120, ErrorMessage = "La cantidad de cuotas debe estar entre 1 y 120")]
        public int CantidadCuotas { get; set; }

        [Display(Name = "Monto por Cuota")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal MontoCuota { get; set; }

        [Display(Name = "Fecha Primera Cuota")]
        [Required(ErrorMessage = "La fecha de primera cuota es requerida")]
        [DataType(DataType.Date)]
        public DateTime FechaPrimeraCuota { get; set; } = RelojComercial.Sistema.InicioDiaComercial.AddMonths(1);

        [Display(Name = "Tasa de Interés Mensual (%)")]
        [DisplayFormat(DataFormatString = "{0:N2}")]
        public decimal TasaInteresMensual { get; set; }

        [Display(Name = "Total a Pagar")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal TotalAPagar { get; set; }

        [Display(Name = "Interés Total")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal InteresTotal { get; set; }

        [Display(Name = "Saldo Restante del Crédito")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal SaldoRestante { get; set; }

        public List<VentaCreditoCuotaViewModel> Cuotas { get; set; } = new List<VentaCreditoCuotaViewModel>();

        // Fase 4: crédito referenciado en dólares. Con Modalidad = PesosFijos estos campos quedan vacíos y todo se ve como siempre.
        public TheBuryProject.Models.Enums.ModalidadCredito Modalidad { get; set; } = TheBuryProject.Models.Enums.ModalidadCredito.PesosFijos;
        public bool EsEnDolares => Modalidad == TheBuryProject.Models.Enums.ModalidadCredito.Dolares;
        public decimal? TipoCambioOrigen { get; set; }

        /// <summary>Capital financiado en dólares: convertido una sola vez al otorgar a <see cref="TipoCambioOrigen"/>.</summary>
        public decimal? MontoAFinanciarUsd { get; set; }
        public decimal? MontoCuotaUsd { get; set; }
        public decimal? TotalAPagarUsd { get; set; }
        public decimal? InteresTotalUsd { get; set; }
        public decimal? SaldoRestanteUsd { get; set; }

        /// <summary>Lo que el cliente paga en pesos y no se financia (en dólares: total de la venta menos el monto financiado en pesos).</summary>
        public decimal? AnticipoPesos { get; set; }

        /// <summary>
        /// VENTA-CREDITO-DATOS-HYDRATION: true cuando el monto de cuota ya fue calculado
        /// (crédito con cuotas generadas). En estado Configurado sin cuotas generadas
        /// todavía, <see cref="MontoCuota"/> queda en 0 porque el campo Credito.MontoCuota
        /// solo se completa al confirmar la venta (VentaService.GenerarCuotasCreditoAsync).
        /// La vista usa este flag para no mostrar "$0.00" por cuota mientras el
        /// cronograma todavía no existe.
        /// </summary>
        public bool MontoCuotaDisponible => MontoCuota > 0;
    }

}
