using TheBuryProject.Models.Entities;

namespace TheBuryProject.ViewModels.Responses
{
    public class CalculoTotalesVentaResponse
    {
        public decimal Subtotal { get; set; }

        public decimal DescuentoGeneralAplicado { get; set; }

        public decimal IVA { get; set; }

        public decimal Total { get; set; }

        public decimal? RecargoDebitoAplicado { get; set; }

        public decimal? PorcentajeRecargoDebitoAplicado { get; set; }

        public decimal? TotalConRecargoDebito { get; set; }

        public List<DetalleCalculoTotalesVentaResponse> Detalles { get; set; } = new();

        /// <summary>Fase 4.9: los mismos importes en la moneda comercial y en la otra (null si no hay cotización disponible).</summary>
        public ResumenMonedaVentaResponse? Moneda { get; set; }

        public int? MaxCuotasSinInteresEfectivo { get; set; }

        public bool CuotasSinInteresLimitadasPorProducto { get; set; }

        public decimal AjusteItemsAplicado { get; set; }

        public decimal? TotalConAjusteItems { get; set; }

        public decimal AjustePagoGlobalAplicado { get; set; }

        public decimal? PorcentajeAjustePagoGlobalAplicado { get; set; }

        public decimal? TotalConAjustePagoGlobal { get; set; }

        public int? CantidadCuotasPagoGlobal { get; set; }

        public decimal? ValorCuotaPagoGlobal { get; set; }

        public string? NombrePlanPagoGlobal { get; set; }

        /// <summary>Productos con descuentos, sin armados ni envío ni recargos.</summary>
        public decimal TotalProductos { get; set; }

        /// <summary>Suma de armados (precio × unidades) de todas las líneas, sin recargo.</summary>
        public decimal TotalArmados { get; set; }

        /// <summary>Envío seleccionado, sin recargo (0 si no hay).</summary>
        public decimal ImporteEnvio { get; set; }
    }

    public class DetalleCalculoTotalesVentaResponse : ILineaConIvaProrrateable
    {
        public int ProductoId { get; set; }

        public decimal PorcentajeIVA { get; set; }

        public int? AlicuotaIVAId { get; set; }

        public string? AlicuotaIVANombre { get; set; }

        public decimal SubtotalNeto { get; set; }

        public decimal SubtotalIVA { get; set; }

        public decimal Subtotal { get; set; }

        public decimal DescuentoGeneralProrrateado { get; set; }

        public decimal SubtotalFinalNeto { get; set; }

        public decimal SubtotalFinalIVA { get; set; }

        public decimal SubtotalFinal { get; set; }

        /// <summary>Precio global del armado elegido para la línea (0 = sin armado).</summary>
        public decimal ArmadoPrecioUnitario { get; set; }

        /// <summary>ArmadoPrecioUnitario × cantidad.</summary>
        public decimal ArmadoSubtotal { get; set; }
    }
}

namespace TheBuryProject.ViewModels.Responses
{
    /// <summary>
    /// Fase 4.9: resumen de la venta en las dos monedas. En una venta en USD es el pacto (cotización vigente con la que se calcularon los
    /// importes); en una venta en pesos es solo un equivalente informativo a la cotización vigente. El IVA no se convierte: es fiscal, en pesos.
    /// </summary>
    public sealed class ResumenMonedaVentaResponse
    {
        public string MonedaComercial { get; set; } = "ARS";
        public bool Disponible { get; set; }
        public string? Motivo { get; set; }
        public decimal? Cotizacion { get; set; }
        public int? CotizacionId { get; set; }
        public string? CotizacionFuente { get; set; }
        public DateTime? CotizacionFechaUtc { get; set; }
        public decimal TotalPesos { get; set; }
        public decimal? TotalUsd { get; set; }
        public decimal? DescuentoUsd { get; set; }
        public decimal? AjusteMedioPagoPesos { get; set; }
        public decimal? AjusteMedioPagoUsd { get; set; }
        public decimal? ArmadosUsd { get; set; }
        public decimal? EnvioUsd { get; set; }
        public List<LineaMonedaVentaResponse> Lineas { get; set; } = new();
    }

    public sealed class LineaMonedaVentaResponse
    {
        public int ProductoId { get; set; }
        public decimal PrecioUnitarioPesos { get; set; }
        public decimal? PrecioUnitarioUsd { get; set; }
        public decimal SubtotalPesos { get; set; }
        public decimal? SubtotalUsd { get; set; }
        /// <summary>El precio en USD es el publicado en el catálogo dolarizado (no una conversión desde pesos).</summary>
        public bool PrecioPublicadoUsd { get; set; }
    }
}
