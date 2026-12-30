namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías de Reportes: ventas, márgenes, IVA, comisiones, morosidad, movimientos valorizados, valoración de stock y diferencias de cambio.
    /// Sin recorridos: son pantallas de consulta (motivos en <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>).
    /// </summary>
    internal static class AyudaReportes
    {
        public const string Clave = "reportes";

        private static readonly PermisoAyuda ReportesVer = new("reportes", "view");
        private static readonly PermisoAyuda ReportesStock = new("reportes", "stock");
        private static readonly PermisoAyuda ValoracionVer = new("valoracionstock", "view");

        private static readonly PantallaAyuda ReporteIndex = new("Reporte", "Index");
        private static readonly PantallaAyuda Ventas = new("Reporte", "Ventas");
        private static readonly PantallaAyuda Margenes = new("Reporte", "Margenes");
        private static readonly PantallaAyuda Iva = new("Reporte", "Iva");
        private static readonly PantallaAyuda Comisiones = new("Reporte", "ComisionesVendedores");
        private static readonly PantallaAyuda Morosidad = new("Reporte", "Morosidad");
        private static readonly PantallaAyuda Movimientos = new("Reporte", "MovimientosValorizados");
        private static readonly PantallaAyuda Valoracion = new("ValoracionStock", "Index");
        private static readonly PantallaAyuda Diferencias = new("DiferenciasCambio", "Index");

        public static readonly ModuloAyuda Modulo = new(Clave, "Reportes", "leaderboard",
            "Cómo armar y exportar los reportes de ventas, márgenes, IVA, comisiones, morosidad y stock.");

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("reportes-ventas", Clave, "Armar el reporte de ventas y exportarlo",
                "Ver cuánto se vendió en un período, con la ganancia y el margen, y llevarlo a Excel o PDF.",
                ["reporte de ventas", "ventas del mes", "cuanto vendi", "ganancia", "margen", "por vendedor", "por tipo de pago", "exportar",
                 "excel", "pdf", "periodo", "estadisticas"],
                [ReportesVer], [ReporteIndex, Ventas],
                "~/Views/Ayuda/Guias/Reportes/_ReporteVentas.cshtml", null, [],
                ["Views/Reporte/Index_tw.cshtml", "Views/Reporte/Ventas_tw.cshtml", "Views/Reporte/_ReporteNav.cshtml", "wwwroot/js/reportes-ui.js",
                 "Controllers/ReporteController.cs (Ventas, ErrorRango, ExportarVentasExcel, ExportarVentasPdf)"]),
            new("reportes-margenes-iva-comisiones-morosidad", Clave, "Ver los márgenes, el IVA, las comisiones y la morosidad",
                "Consultar el margen de los productos, el IVA de compras y ventas, las comisiones de los vendedores y la deuda vencida.",
                ["margenes", "rentabilidad", "umbrales", "iva", "alicuota", "iva compras", "iva ventas", "comisiones", "vendedores", "morosidad",
                 "deuda vencida", "clientes morosos", "mora"],
                [ReportesVer], [ReporteIndex, Margenes, Iva, Comisiones, Morosidad],
                "~/Views/Ayuda/Guias/Reportes/_MargenesIvaComisionesMorosidad.cshtml", null, [],
                ["Views/Reporte/Margenes_tw.cshtml", "Views/Reporte/Iva_tw.cshtml", "Views/Reporte/ComisionesVendedores_tw.cshtml",
                 "Views/Reporte/Morosidad_tw.cshtml", "Controllers/ReporteController.cs (Margenes, Iva, ComisionesVendedores, Morosidad, Exportar*)"]),
            new("reportes-movimientos-valorizados", Clave, "Ver los movimientos de stock valorizados",
                "Ver cuánto valieron las entradas, salidas y ajustes de stock de un período, con el costo de cada momento.",
                ["movimientos valorizados", "costo historico", "entradas", "salidas", "ajustes", "kardex", "stock valorizado", "exportar excel"],
                [ReportesStock], [ReporteIndex, Movimientos],
                "~/Views/Ayuda/Guias/Reportes/_MovimientosValorizados.cshtml", null, [],
                ["Views/Reporte/MovimientosValorizados_tw.cshtml",
                 "Controllers/ReporteController.cs (MovimientosValorizados, ExportarMovimientosValorizadosExcel)"]),
            new("reportes-valoracion-stock", Clave, "Consultar la valoración de stock",
                "Saber cuánto te costó la mercadería que tenés hoy, a costo promedio y a último costo.",
                ["valoracion de stock", "valor del stock", "cuanto vale el stock", "costo promedio", "ultimo costo", "reposicion",
                 "valor gerencial", "inventario valorizado", "promedio movil"],
                [ValoracionVer], [ReporteIndex, Valoracion],
                "~/Views/Ayuda/Guias/Reportes/_ValoracionStock.cshtml", null, [],
                ["Views/ValoracionStock/Index_tw.cshtml", "Views/ValoracionStock/_AyudaValoracionStock.cshtml (ayuda vieja)",
                 "Services/ValoracionStockGerencialService.cs", "Controllers/ValoracionStockController.cs"]),
            new("reportes-diferencias-cambio", Clave, "Revisar las diferencias de cambio",
                "Ver la diferencia de cambio de los cobros de créditos en dólares y anotar la nota de débito o de crédito que la respalda.",
                ["diferencia de cambio", "diferencias de cambio", "cobros en dolares", "cotizacion de origen", "nota de debito",
                 "nota de credito", "csv"],
                [ReportesVer], [ReporteIndex, Diferencias],
                "~/Views/Ayuda/Guias/Reportes/_DiferenciasCambio.cshtml", null, [],
                ["Views/DiferenciasCambio/Index_tw.cshtml", "Controllers/DiferenciasCambioController.cs", "Services/Moneda/CriteriosDolares.cs"])
        ];
    }
}
