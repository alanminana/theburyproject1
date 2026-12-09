using TheBuryProject.Models.Enums;

using Microsoft.AspNetCore.Mvc.Rendering;

namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// ViewModel para filtros de reporte de ventas
    /// </summary>
    public class ReporteVentasFiltroViewModel
    {
        public DateTime? FechaDesde { get; set; }
        public DateTime? FechaHasta { get; set; }
        public int? ClienteId { get; set; }
        public int? ProductoId { get; set; }
        public int? CategoriaId { get; set; }
        public int? MarcaId { get; set; }
        public TipoPago? TipoPago { get; set; }
        public string? VendedorId { get; set; }

        // Para agrupación
        public string? AgruparPor { get; set; } // "dia", "mes", "producto", "cliente", "categoria"
    }

    /// <summary>
    /// ViewModel para resultados de reporte de ventas
    /// </summary>
    public class ReporteVentasResultadoViewModel
    {
        public List<VentaReporteItemViewModel> Ventas { get; set; } = new();

        /// <summary>Ventas brutas del período: Σ Venta.Total (con IVA), sin descontar devoluciones.</summary>
        public decimal TotalVentas { get; set; }

        /// <summary>
        /// Devoluciones (Aprobadas o Completadas) con fecha de devolución dentro del período, con IVA, valuadas por lo
        /// realmente cobrado (<c>Devolucion.TotalDevolucion</c>). Pueden corresponder a ventas de períodos anteriores.
        /// </summary>
        public decimal TotalDevoluciones { get; set; }
        public int CantidadDevoluciones { get; set; }

        /// <summary>Porción neta (sin IVA) de las devoluciones del período.</summary>
        public decimal TotalDevolucionesNeto { get; set; }

        /// <summary>Costo de las unidades devueltas (costo de la venta original), que se revierte de la ganancia.</summary>
        public decimal TotalCostoDevuelto { get; set; }

        /// <summary>Ventas netas de devoluciones (con IVA): <see cref="TotalVentas"/> - <see cref="TotalDevoluciones"/>.</summary>
        public decimal TotalVentasNetas => TotalVentas - TotalDevoluciones;

        /// <summary>Ingreso neto sin IVA de las ventas del período (sin recargo de débito), antes de devoluciones.</summary>
        public decimal TotalIngresoNeto { get; set; }

        /// <summary>Σ ganancia por venta (sin IVA), antes de devoluciones.</summary>
        public decimal TotalGananciaVentas { get; set; }

        public decimal TotalRecargoDebito { get; set; }
        public decimal TotalCosto { get; set; }

        /// <summary>Ganancia neta: ingreso neto sin IVA - costo, menos la porción neta devuelta más el costo revertido.</summary>
        public decimal TotalGanancia { get; set; }
        public decimal MargenPromedio { get; set; }
        public int CantidadVentas { get; set; }

        /// <summary>Ventas con alguna línea sin costo registrado: ese ingreso no entra en la ganancia ni en el margen.</summary>
        public int CantidadVentasSinCosto { get; set; }
        public decimal TotalIngresoNetoSinCosto { get; set; }
        public decimal TotalDevolucionesNetoSinCosto { get; set; }
        public int CantidadProductosVendidos { get; set; }
        public decimal TicketPromedio { get; set; }

        // Estadísticas adicionales
        public Dictionary<string, decimal> VentasPorTipoPago { get; set; } = new();
        public List<ProductoMasVendidoViewModel> ProductosMasVendidos { get; set; } = new();
        public List<ClienteTopViewModel> ClientesTop { get; set; } = new();
        public List<ProductoMasVendidoViewModel> ProductosMenosVendidos { get; set; } = new();
        public List<ClienteTopViewModel> ClientesFrecuentes { get; set; } = new();

        /// <summary>§19. Null en modo pesos cuando ninguna operación tiene cotización registrada.</summary>
        public ResumenReferenciaUsdViewModel? ReferenciaUsd { get; set; }
    }

    /// <summary>
    /// Referencia en USD de las operaciones que guardaron su cotización. Informativa: no reemplaza ningún importe
    /// histórico. Las operaciones sin cotización quedan afuera y se cuentan aparte.
    /// </summary>
    public class ResumenReferenciaUsdViewModel
    {
        public int VentasConCotizacion { get; set; }
        public int VentasSinCotizacion { get; set; }
        public int DevolucionesSinCotizacion { get; set; }
        public decimal TotalVentasHistorico { get; set; }
        public decimal TotalVentasUsd { get; set; }
        public decimal GananciaHistorica { get; set; }
        public decimal GananciaUsd { get; set; }

        /// <summary>Hay al menos una venta o devolución con cotización: sin ninguna, los totales no son «cero».</summary>
        public bool HayReferencia { get; set; }

        /// <summary>Cotización aplicada hoy; null en modo pesos (no hay equivalente actual).</summary>
        public decimal? CotizacionActual { get; set; }
        public decimal? TotalVentasEquivalenteActual { get; set; }
        public decimal? GananciaEstimadaActual { get; set; }
    }

    /// <summary>
    /// ViewModel para item de venta en reporte
    /// </summary>
    public class VentaReporteItemViewModel
    {
        public int Id { get; set; }
        public string NumeroVenta { get; set; } = string.Empty;
        public DateTime FechaVenta { get; set; }
        public string ClienteNombre { get; set; } = string.Empty;
        public string VendedorNombre { get; set; } = string.Empty;
        public TipoPago TipoPago { get; set; }
        public string TipoPagoDescripcion => TipoPago.ToString();

        /// <summary>Fase 4.9: moneda comercial y pacto en US$ (los importes de la fila son en pesos).</summary>
        public CodigoMoneda MonedaComercial { get; set; }
        public decimal? TotalPactadoUsd { get; set; }
        public decimal? CotizacionPactada { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Descuento { get; set; }
        public decimal IVA { get; set; }
        public decimal RecargoDebitoAplicado { get; set; }
        public decimal Total { get; set; }
        public decimal TotalProductos => Total - RecargoDebitoAplicado;

        /// <summary>Ingreso neto sin IVA de la venta, sin el recargo de débito (base de la ganancia y del margen).</summary>
        public decimal IngresoNeto { get; set; }
        public decimal Costo { get; set; }
        public decimal Ganancia { get; set; }
        public decimal MargenPorcentaje { get; set; }
        public int CantidadProductos { get; set; }

        /// <summary>Alguna línea no tiene costo registrado.</summary>
        public bool SinCostoRegistrado { get; set; }
        public decimal IngresoNetoSinCosto { get; set; }

        /// <summary>Pesos por dólar registrados con la operación; null si no se guardó (no se completa).</summary>
        public decimal? CotizacionAplicada { get; set; }
        public decimal? TotalUsd { get; set; }
        public decimal? CostoUsd { get; set; }
        public decimal? GananciaUsd { get; set; }

        /// <summary>La referencia en USD de la operación valuada a la cotización aplicada hoy.</summary>
        public decimal? TotalEquivalenteActual { get; set; }
        public decimal? GananciaEstimadaActual { get; set; }
    }

    /// <summary>
    /// ViewModel para productos más vendidos
    /// </summary>
    public class ProductoMasVendidoViewModel
    {
        public int ProductoId { get; set; }
        public string ProductoCodigo { get; set; } = string.Empty;
        public string ProductoNombre { get; set; } = string.Empty;
        public string CategoriaNombre { get; set; } = string.Empty;
        public int CantidadVendida { get; set; }
        public decimal MontoTotal { get; set; }
        public decimal GananciaTotal { get; set; }
        public decimal MargenPromedio { get; set; }
        public bool SinCostoRegistrado { get; set; }
    }

    /// <summary>
    /// ViewModel para clientes top
    /// </summary>
    public class ClienteTopViewModel
    {
        public int ClienteId { get; set; }
        public string ClienteNombre { get; set; } = string.Empty;
        public string ClienteDocumento { get; set; } = string.Empty;
        public int CantidadCompras { get; set; }
        public decimal MontoTotal { get; set; }
        public decimal TicketPromedio { get; set; }
        public DateTime? UltimaCompra { get; set; }
    }

    /// <summary>
    /// ViewModel para reporte de márgenes de productos
    /// </summary>
    public class ReporteMargenesViewModel
    {
        public List<ProductoMargenViewModel> Productos { get; set; } = new();
        public decimal MargenPromedioGeneral { get; set; }
        public decimal GananciaTotalPotencial { get; set; }
        public int ProductosConMargenBajo { get; set; }
        public int ProductosConMargenAlto { get; set; }
        public decimal MargenBajoMax { get; set; } = 20m;
        public decimal MargenAltoMin { get; set; } = 35m;

        /// <summary>D-15: productos con costo en cero (desconocido), fuera del margen y de la ganancia potencial.</summary>
        public int ProductosSinCosto { get; set; }

        /// <summary>Pesos por dólar aplicados hoy; null en modo pesos.</summary>
        public decimal? CotizacionActual { get; set; }
    }

    /// <summary>
    /// ViewModel para margen de producto
    /// </summary>
    public class ProductoMargenViewModel
    {
        public int Id { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string CategoriaNombre { get; set; } = string.Empty;
        public string? MarcaNombre { get; set; }
        public decimal PrecioCompra { get; set; }
        public decimal PrecioVenta { get; set; }

        /// <summary>D-15: un costo en cero es desconocido; no hay ganancia ni margen que mostrar.</summary>
        public bool CostoRegistrado => PrecioCompra > 0m;

        /// <summary>Referencias en USD; null en modo pesos.</summary>
        public decimal? PrecioCompraUsd { get; set; }
        public decimal? PrecioVentaUsd { get; set; }

        /// <summary>Precio de venta sin IVA (a la alícuota vigente del producto): base de la ganancia y del margen.</summary>
        public decimal PrecioVentaNeto { get; set; }
        public decimal Ganancia { get; set; }
        public decimal MargenPorcentaje { get; set; }
        public decimal StockActual { get; set; }
        public decimal GananciaPotencial { get; set; }
        public int VentasUltimos30Dias { get; set; }
        public decimal RotacionMensual { get; set; }

        // Umbrales configurables (ConfiguracionRentabilidad): los mismos que usan los contadores
        // "Margen bajo/alto" del resumen, para que la etiqueta de cada fila no los contradiga.
        public decimal MargenBajoMax { get; set; } = 20m;
        public decimal MargenAltoMin { get; set; } = 35m;

        public string MargenCategoria =>
            !CostoRegistrado ? "Sin costo registrado"
            : MargenPorcentaje < MargenBajoMax ? "Bajo"
            : MargenPorcentaje >= MargenAltoMin ? "Alto"
            : "Normal";
    }

    /// <summary>
    /// ViewModel para reporte de morosidad
    /// </summary>
    public class ReporteMorosidadViewModel
    {
        public List<ClienteMorosoViewModel> ClientesMorosos { get; set; } = new();
        public decimal TotalDeudaVencida { get; set; }
        /// <summary>Fase 4.5: de qué cotización sale el equivalente en pesos de la parte en dólares (vigente, vencida u origen). Null sin deuda en dólares.</summary>
        public string? EtiquetaCotizacionEquivalente { get; set; }

        /// <summary>
        /// Fase 4 (C-14): parte de <see cref="TotalDeudaVencida"/> que es deuda en dólares, en dólares (0 sin créditos en dólares).
        /// <see cref="TotalDeudaVencida"/> incluye su equivalente en pesos a la cotización del día; los créditos en pesos no cambian.
        /// </summary>
        public decimal TotalDeudaVencidaUsd { get; set; }
        /// <summary>H-22: parte de la deuda vencida DENTRO de los dias de gracia (todavia no es mora).</summary>
        public decimal TotalDeudaEnGracia { get; set; }
        /// <summary>H-22: parte de la deuda vencida FUERA de la gracia: la misma que muestra la bandeja de cobranza.</summary>
        public decimal TotalDeudaEnMora { get; set; }
        /// <summary>Dias de gracia vigentes con los que se clasifico.</summary>
        public int DiasGracia { get; set; }
        /// <summary>Clientes con deuda EN MORA (los que estan en la bandeja de cobranza).</summary>
        public int CantidadClientesEnMora { get; set; }
        public decimal TotalDeudaVigente { get; set; }
        public int CantidadClientesMorosos { get; set; }
        public int CantidadCreditosVencidos { get; set; }
        public decimal PromedioDeudaPorCliente { get; set; }
        public decimal DeudaMayor30Dias { get; set; }
        public decimal DeudaMayor60Dias { get; set; }
        public decimal DeudaMayor90Dias { get; set; }
    }

    /// <summary>
    /// ViewModel para cliente moroso
    /// </summary>
    public class ClienteMorosoViewModel
    {
        public int ClienteId { get; set; }
        public string ClienteNombre { get; set; } = string.Empty;
        public string ClienteDocumento { get; set; } = string.Empty;
        public string? ClienteTelefono { get; set; }
        public int CantidadCreditosVencidos { get; set; }
        public decimal TotalDeudaVencida { get; set; }

        /// <summary>Fase 4 (C-14): parte de la deuda vencida del cliente que está en dólares, en dólares (0 sin créditos en dólares).</summary>
        public decimal TotalDeudaVencidaUsd { get; set; }
        /// <summary>H-22: deuda vencida dentro de los dias de gracia.</summary>
        public decimal DeudaEnGracia { get; set; }
        /// <summary>H-22: deuda vencida fuera de la gracia (mora).</summary>
        public decimal DeudaEnMora { get; set; }
        public decimal TotalDeudaVigente { get; set; }
        public DateTime? FechaPrimerVencimiento { get; set; }
        public int DiasMaximoAtraso { get; set; }
        public decimal MontoCuotaVencidaMasAntigua { get; set; }
        public int CreditoIdMasAntiguo { get; set; }

        public string NivelRiesgo => DiasMaximoAtraso switch
        {
            < 30 => "Bajo",
            < 60 => "Medio",
            < 90 => "Alto",
            _ => "Crítico"
        };

        public string BadgeRiesgo => DiasMaximoAtraso switch
        {
            < 30 => "bg-warning",
            < 60 => "bg-danger",
            < 90 => "bg-dark",
            _ => "bg-dark text-white"
        };
    }

    /// <summary>
    /// ViewModel para ventas agrupadas (para gráficos)
    /// </summary>
    public class VentasAgrupadasViewModel
    {
        public string Etiqueta { get; set; } = string.Empty;
        public decimal Monto { get; set; }
        public int Cantidad { get; set; }
        public decimal Ganancia { get; set; }
    }

    public class ReporteMovimientosValorizadosFiltroViewModel
    {
        public DateTime? FechaDesde { get; set; }
        public DateTime? FechaHasta { get; set; }
        public int? ProductoId { get; set; }
        public TipoMovimiento? Tipo { get; set; }
        public string? FuenteCosto { get; set; }
        public string? Texto { get; set; }
    }

    public class ReporteMovimientoValorizadoItemViewModel
    {
        public int Id { get; set; }
        public DateTime Fecha { get; set; }
        public TipoMovimiento Tipo { get; set; }
        public string TipoDescripcion => Tipo.ToString();
        public int ProductoId { get; set; }
        public string ProductoCodigo { get; set; } = string.Empty;
        public string ProductoNombre { get; set; } = string.Empty;
        public decimal Cantidad { get; set; }
        public decimal CostoUnitarioAlMomento { get; set; }
        public decimal CostoTotalAlMomento { get; set; }
        public decimal ImpactoValorizado { get; set; }
        public string FuenteCosto { get; set; } = "NoInformado";
        public string? Referencia { get; set; }
        public string? Motivo { get; set; }
        public string? CreatedBy { get; set; }
    }

    public class ReporteMovimientosValorizadosViewModel
    {
        public ReporteMovimientosValorizadosFiltroViewModel Filtros { get; set; } = new();
        public List<ReporteMovimientoValorizadoItemViewModel> Items { get; set; } = new();
        public int CantidadMovimientos { get; set; }
        public decimal EntradasValorizadas { get; set; }
        public decimal SalidasValorizadas { get; set; }
        public decimal AjustesValorizadosNetos { get; set; }
        public decimal NetoValorizado { get; set; }
        public int MovimientosSinCostoInformado { get; set; }
    }

    public class ComisionVendedorFilterViewModel
    {
        public string? VendedorUserId { get; set; }
        public DateTime? FechaDesde { get; set; }
        public DateTime? FechaHasta { get; set; }
        public TipoPago? TipoPago { get; set; }
        public EstadoVenta? EstadoVenta { get; set; }
        public int? ProductoId { get; set; }
        public string? ClienteTexto { get; set; }
    }

    public class ComisionVendedorItemViewModel
    {
        public DateTime FechaVenta { get; set; }
        public string NumeroVenta { get; set; } = string.Empty;
        public int VentaId { get; set; }
        public string? VendedorUserId { get; set; }
        public string VendedorNombre { get; set; } = string.Empty;
        public string ClienteNombre { get; set; } = string.Empty;
        public int ProductoId { get; set; }
        public string ProductoNombre { get; set; } = string.Empty;
        public int Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
        public decimal PrecioFinalItem { get; set; }
        public TipoPago TipoPago { get; set; }
        public string TipoPagoDescripcion { get; set; } = string.Empty;
        public EstadoVenta EstadoVenta { get; set; }
        public string EstadoVentaDescripcion { get; set; } = string.Empty;
        public decimal ComisionPorcentajeAplicada { get; set; }
        public decimal ComisionMonto { get; set; }
    }

    public class ComisionVendedorResumenViewModel
    {
        public string? VendedorUserId { get; set; }
        public string VendedorNombre { get; set; } = string.Empty;
        public decimal TotalVendido { get; set; }
        public decimal TotalComision { get; set; }
        public int CantidadVentas { get; set; }
        public int CantidadProductosVendidos { get; set; }
        public decimal PromedioComisionPorcentaje { get; set; }
        public List<ComisionVendedorItemViewModel> Items { get; set; } = new();
    }

    public class ComisionVendedorReporteViewModel
    {
        public ComisionVendedorFilterViewModel Filtros { get; set; } = new();
        public List<ComisionVendedorItemViewModel> Items { get; set; } = new();
        public List<ComisionVendedorResumenViewModel> ResumenPorVendedor { get; set; } = new();
        public decimal TotalVendido { get; set; }
        public decimal TotalComision { get; set; }
        public int CantidadVentas { get; set; }
        public int CantidadProductosVendidos { get; set; }
        public decimal PromedioComisionPorcentaje { get; set; }
        public IEnumerable<SelectListItem> Vendedores { get; set; } = Enumerable.Empty<SelectListItem>();
        public IEnumerable<SelectListItem> Productos { get; set; } = Enumerable.Empty<SelectListItem>();
        public IEnumerable<SelectListItem> TiposPago { get; set; } = Enumerable.Empty<SelectListItem>();
        public IEnumerable<SelectListItem> EstadosVenta { get; set; } = Enumerable.Empty<SelectListItem>();
    }
}
