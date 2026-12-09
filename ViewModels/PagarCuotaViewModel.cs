using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using TheBuryProject.Helpers;

namespace TheBuryProject.ViewModels
{
    public class PagarCuotaViewModel
    {
        /// <summary>Identidad de la operación externa que origina el cobro (se guarda en PagoCuota.OperacionExternaId).</summary>
        [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
        public Guid? OperacionExternaId { get; set; }

        /// <summary>Fase 4.3: cotización (id) que se le mostró al operador en un cobro en dólares; el servidor exige que siga siendo la vigente.</summary>
        [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
        public int? TipoCambioAceptadoId { get; set; }

        /// <summary>
        /// Fase 4.8: moneda de cobro «Dólares billete» elegida antes de confirmar el cobro de una cuota de un crédito en dólares: dólares que entrega
        /// el cliente. Se reciben en la misma transacción que el cobro (cubren todo lo cobrado; el vuelto, en pesos).
        /// </summary>
        [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
        public decimal? DolaresBilleteUsd { get; set; }

        // NUEVA PROPIEDAD
        public int CreditoId { get; set; }

        public int CuotaId { get; set; }

        [Display(Name = "Número de Cuota")]
        public int NumeroCuota { get; set; }

        [Display(Name = "Monto Cuota")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal MontoCuota { get; set; }

        [Display(Name = "Punitorio")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal MontoPunitorio { get; set; }

        [Display(Name = "Total a Pagar")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal TotalAPagar { get; set; }

        [Display(Name = "Monto Pagado")]
        [Required(ErrorMessage = "El monto pagado es requerido")]
        [Range(0.01, double.MaxValue, ErrorMessage = "El monto debe ser mayor a 0")]
        [ModelBinder(typeof(DecimalModelBinder))]
        public decimal MontoPagado { get; set; }

        [Display(Name = "Fecha de Pago")]
        [Required(ErrorMessage = "La fecha de pago es requerida")]
        [DataType(DataType.Date)]
        public DateTime FechaPago { get; set; } = DateTime.UtcNow;

        [Display(Name = "Medio de Pago")]
        [Required(ErrorMessage = "El medio de pago es requerido")]
        public string MedioPago { get; set; } = "Efectivo";

        [Display(Name = "Número de Comprobante")]
        public string? ComprobantePago { get; set; }

        [Display(Name = "Observaciones")]
        [DataType(DataType.MultilineText)]
        public string? Observaciones { get; set; }

        // Información adicional para mostrar
        public string? ClienteNombre { get; set; }
        public DateTime FechaVencimiento { get; set; }
        public bool EstaVencida { get; set; }
        public int DiasAtraso { get; set; }
        public List<SelectListItem> Cuotas { get; set; } = new();
    }
}
