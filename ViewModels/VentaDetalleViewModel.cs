using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Enums;
using TheBuryProject.Validation;

namespace TheBuryProject.ViewModels
{
    public class VentaDetalleViewModel
    {
        public int Id { get; set; }

        public int VentaId { get; set; }

        [Display(Name = "Producto")]
        [Required(ErrorMessage = "El producto es requerido")]
        public int ProductoId { get; set; }

        public string? ProductoNombre { get; set; }
        public string? ProductoCodigo { get; set; }
        public int StockDisponible { get; set; }

        [Display(Name = "Cantidad")]
        [Required(ErrorMessage = "La cantidad es requerida")]
        [Range(1, int.MaxValue, ErrorMessage = "La cantidad debe ser mayor a 0")]
        public int Cantidad { get; set; }

        [Display(Name = "Precio Unitario")]
        [Required(ErrorMessage = "El precio es requerido")]
        [MontoArgentino(Minimo = 0.01)]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal PrecioUnitario { get; set; }

        // VENTA-CREDITO-ELEGIBILIDAD-DESCUENTO-FIX: porcentaje (0-100) sobre PrecioUnitario*Cantidad,
        // no importe absoluto. Único consumidor autoritativo: VentaService.CalcularSubtotalLineaConDescuento.
        [Display(Name = "Descuento")]
        [Range(0d, 100d, ErrorMessage = "El descuento debe estar entre 0 y 100")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal Descuento { get; set; }

        [Display(Name = "Subtotal")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal Subtotal { get; set; }

        [Display(Name = "IVA")]
        [DisplayFormat(DataFormatString = "{0:N2}%")]
        public decimal PorcentajeIVA { get; set; }

        public int? AlicuotaIVAId { get; set; }

        [Display(Name = "Alícuota IVA")]
        public string? AlicuotaIVANombre { get; set; }

        [Display(Name = "Precio Unitario Neto")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal PrecioUnitarioNeto { get; set; }

        [Display(Name = "IVA Unitario")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal IVAUnitario { get; set; }

        [Display(Name = "Subtotal Neto")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal SubtotalNeto { get; set; }

        [Display(Name = "IVA Línea")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal SubtotalIVA { get; set; }

        [Display(Name = "Descuento General Prorrateado")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal DescuentoGeneralProrrateado { get; set; }

        [Display(Name = "Subtotal Final Neto")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal SubtotalFinalNeto { get; set; }

        [Display(Name = "IVA Final Línea")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal SubtotalFinalIVA { get; set; }

        [Display(Name = "Subtotal Final")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal SubtotalFinal { get; set; }

        [Display(Name = "Costo Unitario al Momento")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal CostoUnitarioAlMomento { get; set; }

        /// <summary>Snapshot de la comisión del vendedor calculada para la línea (solo lectura).</summary>
        public decimal ComisionPorcentajeAplicada { get; set; }

        public decimal ComisionMonto { get; set; }

        /// <summary>Armado opcional de la línea (Armado N.º 1..6). Null = sin armado.</summary>
        [Display(Name = "Armado")]
        public TipoServicioVenta? TipoArmado { get; set; }

        /// <summary>El producto se entrega en caja cerrada, sin armar: no suma ningún costo de armado.</summary>
        [Display(Name = "Caja cerrada / sin armado")]
        public bool EntregaCajaCerrada { get; set; }

        /// <summary>Si la venta tiene envío: true = la línea viaja a domicilio, false = la retira el cliente.</summary>
        [Display(Name = "Enviar a domicilio")]
        public bool EnviarADomicilio { get; set; } = true;

        /// <summary>Snapshot del precio global del armado (lo fija el servidor, nunca el cliente).</summary>
        public decimal ArmadoPrecioUnitario { get; set; }

        /// <summary>ArmadoPrecioUnitario × Cantidad.</summary>
        public decimal ArmadoSubtotal { get; set; }

        public string? ArmadoDisplay => TipoArmado?.NombreVisible();

        [Display(Name = "Costo Total al Momento")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal CostoTotalAlMomento { get; set; }

        [Display(Name = "Observaciones")]
        [StringLength(200)]
        public string? Observaciones { get; set; }

        // Forma de pago por ítem (Fase 16.2 — todos nullable para compatibilidad con ventas existentes)
        public TipoPago? TipoPago { get; set; }
        public int? ProductoCondicionPagoPlanId { get; set; }
        public decimal? PorcentajeAjustePlanAplicado { get; set; }
        public decimal? MontoAjustePlanAplicado { get; set; }
        public string? ResumenFormaPago { get; set; }

        // Trazabilidad individual (Fase 8.2.E — nullable para compatibilidad con ventas históricas)
        public int? ProductoUnidadId { get; set; }

        // Trazabilidad individual — metadatos del producto para seed de edición (Fase 8.2.S)
        public bool RequiereNumeroSerie { get; set; }
        public string? ProductoUnidadCodigoInterno { get; set; }

        // Número de serie de la unidad vendida, para mostrarla en el detalle de la venta (H-QA02-1).
        public string? ProductoUnidadNumeroSerie { get; set; }
    }
}
