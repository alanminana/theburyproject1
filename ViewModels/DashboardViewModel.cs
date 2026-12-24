using TheBuryProject.Models.DTOs;

namespace TheBuryProject.ViewModels
{
    public class DashboardViewModel
    {
        // KPIs Generales
        public int TotalClientes { get; set; }
        public int ClientesActivos { get; set; }
        public int ClientesNuevosMes { get; set; }
        // Ventas netas de devoluciones (con IVA): brutas del período - devoluciones Aprobadas/Completadas con fecha de
        // devolución en el período. Misma definición que ReporteService.GenerarReporteVentasAsync.
        public decimal VentasTotalesHoy { get; set; }
        public decimal VentasTotalesMes { get; set; }
        public decimal VentasTotalesAnio { get; set; }
        public decimal VentasBrutasMes { get; set; }
        public decimal DevolucionesMes { get; set; }
        public int CantidadDevolucionesMes { get; set; }
        public int CantidadVentasMes { get; set; }

        /// <summary>Fase 4.9: ventas del mes pactadas en dólares (en US$ pactados; su equivalente en pesos ya está en los totales en pesos).</summary>
        public int CantidadVentasUsdMes { get; set; }
        public decimal VentasUsdPactadoMes { get; set; }
        public decimal VentasUsdPesosMes { get; set; }
        public decimal TicketPromedio { get; set; }

        // KPIs de Créditos
        public int CreditosActivos { get; set; }
        public decimal? MontoTotalCreditos { get; set; }
        public decimal SaldoPendienteTotal { get; set; }
        public int CuotasVencidasTotal { get; set; }
        public decimal MontoVencidoTotal { get; set; }

        // Fase 4 (C-14): la deuda en dólares se muestra aparte, en dólares. Los totales en pesos de arriba ya incluyen su equivalente a la cotización
        // del día, para que ninguna deuda quede sin contar; con solo créditos en pesos estos dos valores son 0.
        public decimal SaldoPendienteUsd { get; set; }
        public decimal MontoVencidoUsd { get; set; }
        /// <summary>Fase 4.5: de qué cotización sale el equivalente en pesos de la parte en dólares (vigente, vencida u origen). Null sin deuda en dólares.</summary>
        public string? EtiquetaCotizacionEquivalente { get; set; }

        // KPIs de Cobranza
        public decimal CobranzaHoy { get; set; }
        public decimal CobranzaMes { get; set; }
        public decimal CobranzaAnio { get; set; }
        public decimal TasaMorosidad { get; set; }
        public decimal EfectividadCobranza { get; set; }
        /// <summary>Fase 4.4 (C-14): efectividad de cobranza de los créditos en dólares, medida en dólares (recaudado / esperado). <see cref="EfectividadCobranza"/> es solo pesos fijos.</summary>
        /// <remarks>4.6: null cuando en el mes no venció ninguna cuota en dólares (no hay base para medir: no es 0 %).</remarks>
        public decimal? EfectividadCobranzaUsd { get; set; }

        // KPIs de Stock
        public int ProductosTotales { get; set; }
        public int ProductosStockBajo { get; set; }
        public decimal ValorStockPrecioVenta { get; set; }
        public decimal ValorStockCostoActual { get; set; }
        public decimal ValorTotalStock { get; set; }

        // Datos para gráficos
        public List<VentasPorDiaDto> VentasUltimos7Dias { get; set; } = new();
        public List<VentasPorMesDto> VentasUltimos12Meses { get; set; } = new();
        public List<ProductoMasVendidoDto> ProductosMasVendidos { get; set; } = new();
        public List<EstadoCreditoDto> CreditosPorEstado { get; set; } = new();
        public List<CobranzaPorMesDto> CobranzaUltimos6Meses { get; set; } = new();

        // Alertas y Cuotas
        public List<CuotaProximaVencerDto> CuotasProximasVencer { get; set; } = new();
        public List<CuotaVencidaDto> CuotasVencidasLista { get; set; } = new();
        public int CuotasProximasVencerCount { get; set; }
        public decimal MontoCuotasProximasVencer { get; set; }

        // Órdenes de Compra pendientes (Pagos Proveedores)
        public List<OrdenCompraPendienteDto> OrdenesCompraPendientes { get; set; } = new();
        public int OrdenesCompraPendientesCount { get; set; }
        public decimal MontoOrdenesCompraPendientes { get; set; }

        // Panel "Alertas de stock" (productos por debajo del mínimo)
        public List<StockAlertaDto> AlertasStockRecientes { get; set; } = new();

        // Panel "Productos destacados" (productos con EsDestacado = true)
        public List<ProductoDestacadoDto> ProductosDestacados { get; set; } = new();

        // Feed "Actividad reciente" (ventas, altas de cliente y alertas de stock)
        public List<ActividadRecienteDto> ActividadReciente { get; set; } = new();
    }

    /// <summary>
    /// DTO para cuotas próximas a vencer (próximos 7 días)
    /// </summary>
    public class CuotaProximaVencerDto
    {
        public int CuotaId { get; set; }
        public int CreditoId { get; set; }
        public string CreditoNumero { get; set; } = string.Empty;
        public int NumeroCuota { get; set; }
        public string ClienteNombre { get; set; } = string.Empty;
        public string ClienteDocumento { get; set; } = string.Empty;
        public string? ClienteTipoDocumento { get; set; }
        public int ClienteId { get; set; }
        public DateTime FechaVencimiento { get; set; }
        public decimal Monto { get; set; }
        /// <summary>Fase 4: saldo en dólares si la cuota es de un crédito en dólares (entonces <see cref="Monto"/> es su equivalente en pesos); null en pesos fijos.</summary>
        public decimal? MontoUsd { get; set; }
        public int DiasParaVencer { get; set; }
        public List<CreditoProductoAsociadoViewModel> ProductosAsociados { get; set; } = new();
    }

    /// <summary>
    /// DTO para cuotas vencidas sin pagar
    /// </summary>
    public class CuotaVencidaDto
    {
        public int CuotaId { get; set; }
        public int CreditoId { get; set; }
        public string CreditoNumero { get; set; } = string.Empty;
        public int NumeroCuota { get; set; }
        public string ClienteNombre { get; set; } = string.Empty;
        public string ClienteDocumento { get; set; } = string.Empty;
        public string? ClienteTipoDocumento { get; set; }
        public int ClienteId { get; set; }
        public DateTime FechaVencimiento { get; set; }
        public decimal Monto { get; set; }
        /// <summary>Fase 4: saldo en dólares si la cuota es de un crédito en dólares (entonces <see cref="Monto"/> es su equivalente en pesos); null en pesos fijos.</summary>
        public decimal? MontoUsd { get; set; }
        public int DiasVencidos { get; set; }
        public decimal MontoPunitorio { get; set; }
        public List<CreditoProductoAsociadoViewModel> ProductosAsociados { get; set; } = new();
    }

    /// <summary>
    /// DTO para órdenes de compra pendientes (panel Pagos Proveedores)
    /// </summary>
    public class OrdenCompraPendienteDto
    {
        public int OrdenCompraId { get; set; }
        public string Numero { get; set; } = string.Empty;
        public string ProveedorNombre { get; set; } = string.Empty;
        public int ProveedorId { get; set; }
        public DateTime FechaEmision { get; set; }
        public DateTime? FechaEntregaEstimada { get; set; }
        public decimal Total { get; set; }
        public string Estado { get; set; } = string.Empty;
        public string EstadoColor { get; set; } = "neutral";
    }
}
