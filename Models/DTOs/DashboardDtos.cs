using System.Globalization;

namespace TheBuryProject.Models.DTOs
{
    public class VentasPorDiaDto
    {
        public DateTime Fecha { get; set; }
        public decimal Total { get; set; }
        public int Cantidad { get; set; }
    }

    public class VentasPorMesDto
    {
        public int Anio { get; set; }
        public int Mes { get; set; }
        public string MesNombre { get; set; } = string.Empty;
        public decimal Total { get; set; }
        public int Cantidad { get; set; }
    }

    public class ProductoMasVendidoDto
    {
        public int ProductoId { get; set; }
        public string ProductoNombre { get; set; } = string.Empty;
        public int Cantidad { get; set; }
        public decimal TotalVendido { get; set; }
    }

    /// <summary>
    /// Producto marcado como destacado (EsDestacado) para el panel del dashboard.
    /// </summary>
    public class ProductoDestacadoDto
    {
        public int ProductoId { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public decimal PrecioVenta { get; set; }
        public decimal StockActual { get; set; }
        public decimal StockMinimo { get; set; }
    }

    public class EstadoCreditoDto
    {
        public string Estado { get; set; } = string.Empty;
        public int Cantidad { get; set; }
        public decimal Monto { get; set; }
        /// <summary>Fase 4.4 (C-14): capital financiado (US$) de los créditos en dólares de este estado. <see cref="Monto"/> es solo deuda fija en pesos; no se mezclan.</summary>
        public decimal MontoFinanciadoUsd { get; set; }
        public int CantidadEnDolares { get; set; }
    }

    public class CobranzaPorMesDto
    {
        public int Anio { get; set; }
        public int Mes { get; set; }
        public string MesNombre { get; set; } = string.Empty;
        public decimal MontoEsperado { get; set; }
        public decimal MontoRecaudado { get; set; }
        public decimal PorcentajeEfectividad { get; set; }

        // Fase 4.4 (C-14): créditos en dólares, siempre aparte y en su moneda. La efectividad es dólares recaudados / dólares esperados (nunca pesos contra dólares).
        public decimal MontoEsperadoUsd { get; set; }
        public decimal MontoRecaudadoUsd { get; set; }
        public decimal PorcentajeEfectividadUsd { get; set; }
        /// <summary>Pesos aplicados a esas cuotas en dólares, al valor de cada cobro (no se revalúa con la cotización de hoy). Cierre 4.7: sin punitorio ni recargo/descuento del medio; el dinero recibido es el de Caja (PagoCuota.ImporteCobrado).</summary>
        public decimal PesosCobradosEnDolares { get; set; }
        public bool TieneDolares => MontoEsperadoUsd > 0m || MontoRecaudadoUsd > 0m;
    }

    /// <summary>
    /// Producto con stock bajo/crítico para el panel "Alertas de stock" del dashboard.
    /// </summary>
    public class StockAlertaDto
    {
        public int ProductoId { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public decimal StockActual { get; set; }
        public decimal StockMinimo { get; set; }
        /// <summary>"agotado" | "critico" | "bajo" — clave de severidad para estilos.</summary>
        public string Severidad { get; set; } = "bajo";
        /// <summary>Texto visible del badge ("Agotado" / "Stock crítico" / "Reponer pronto").</summary>
        public string SeveridadTexto { get; set; } = string.Empty;
        /// <summary>Cantidad sugerida de reposición (3x el mínimo - actual).</summary>
        public int CantidadSugerida { get; set; }
    }

    /// <summary>
    /// Evento reciente (venta, alta de cliente o alerta de stock) para el feed "Actividad reciente".
    /// </summary>
    public class ActividadRecienteDto
    {
        /// <summary>"venta" | "cliente" | "stock" — clave de tipo para el ícono/color.</summary>
        public string Tipo { get; set; } = string.Empty;
        public string Titulo { get; set; } = string.Empty;
        public string Detalle { get; set; } = string.Empty;
        /// <summary>Instante UTC del evento, como se guarda. Para mostrarlo como fecha u hora, pasarlo a hora comercial.</summary>
        public DateTime Fecha { get; set; }
        /// <summary>Color del bullet ("emerald" / "primary" / "orange").</summary>
        public string Color { get; set; } = "emerald";
        /// <summary>Texto relativo precalculado ("Hace 15 min", "Hace 2 h", ...).</summary>
        public string TiempoRelativo { get; set; } = string.Empty;
    }
}