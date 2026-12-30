namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías y recorridos de Reportes: ventas, márgenes, IVA, comisiones, morosidad, movimientos valorizados, valoración de stock y
    /// diferencias de cambio. Cada función de <c>docs/ui/ayuda/manual-usuario/cobertura.md</c> (sección 9) tiene su recorrido.
    /// </summary>
    internal static class AyudaReportes
    {
        public const string Clave = "reportes";

        private static readonly PermisoAyuda ReportesVer = new("reportes", "view");
        private static readonly PermisoAyuda ReportesStock = new("reportes", "stock");
        private static readonly PermisoAyuda ValoracionVer = new("valoracionstock", "view");
        private static readonly PermisoAyuda ReportesExportar = new("reportes", "export");
        private static readonly PermisoAyuda ConfiguracionVer = new("configuracion", "view");
        private static readonly PermisoAyuda CreditosConfigurar = new("creditos", "configure");

        private static readonly PantallaAyuda ReporteIndex = new("Reporte", "Index");
        private static readonly PantallaAyuda Ventas = new("Reporte", "Ventas");
        private static readonly PantallaAyuda Margenes = new("Reporte", "Margenes");
        private static readonly PantallaAyuda Iva = new("Reporte", "Iva");
        private static readonly PantallaAyuda Comisiones = new("Reporte", "ComisionesVendedores");
        private static readonly PantallaAyuda Morosidad = new("Reporte", "Morosidad");
        private static readonly PantallaAyuda Movimientos = new("Reporte", "MovimientosValorizados");
        private static readonly PantallaAyuda Valoracion = new("ValoracionStock", "Index");
        private static readonly PantallaAyuda Diferencias = new("DiferenciasCambio", "Index");
        private static readonly PantallaAyuda Umbrales = new("ConfiguracionRentabilidad", "Index");

        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos elegís los filtros, y el recorrido no genera ni baja nada. Salís con Esc cuando quieras.";

        private const string VistaIndex = "Views/Reporte/Index_tw.cshtml";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"reportes-{nombre}\"]";

        // Los reportes con filtros empiezan en su pantalla. Morosidad y Diferencias de cambio, que no tienen nada que elegir antes de mirar,
        // empiezan en «Reportes» tocando su tarjeta (cada tarjeta lleva su ancla).
        private static PasoRecorrido AbrirReporte(string ancla, string tarjeta) =>
            new(Ancla(ancla), tarjeta, $"Tocá «{tarjeta}».", AccionPaso.Tocar);

        private static readonly PasoRecorrido Periodo =
            new(Ancla("periodo"), "El período",
                "Tocá «Hoy», «Este mes», «Mes anterior» o «Este año», o escribí las fechas de arriba.", AccionPaso.Completar);

        public static readonly ModuloAyuda Modulo = new(Clave, "Reportes", "leaderboard",
            "Cómo armar y exportar los reportes de ventas, márgenes, IVA, comisiones, morosidad y stock.");

        // Generar el reporte envía el formulario, que el recorrido no envía: los recorridos terminan en el botón, y los de exportar avisan que
        // «Exportar…» aparece después (en Ventas y Movimientos valorizados, solo con resultados).
        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            new("reportes-ventas", "Sacar el reporte de ventas", Introduccion, Ventas, [ReportesVer],
                ["Views/Reporte/Ventas_tw.cshtml"],
                [
                    Periodo,
                    new(Ancla("filtros"), "Los filtros",
                        "Si querés, elegí el «Cliente», el «Producto», la «Categoría», el «Tipo de pago» o el «Vendedor». Vacíos, entra todo.",
                        AccionPaso.Completar),
                    new(Ancla("generar"), "Generar",
                        "Tocá «Generar reporte»: abajo aparecen los totales, la ganancia y cada venta. «Limpiar» vuelve a empezar. El recorrido termina acá.")
                ]),
            new("reportes-ventas-exportar", "Exportar el reporte de ventas", Introduccion, Ventas, [ReportesVer],
                ["Views/Reporte/Ventas_tw.cshtml"],
                [
                    Periodo,
                    new(Ancla("generar"), "Generar y exportar",
                        "Tocá «Generar reporte». Con el reporte en pantalla, arriba aparecen «Exportar Excel» y «Exportar PDF»: bajan lo mismo que ves. El recorrido termina acá.")
                ],
                PermisosTarea: [ReportesExportar]),
            new("reportes-margenes", "Ver los márgenes de los productos", Introduccion, Margenes, [ReportesVer],
                ["Views/Reporte/Margenes_tw.cshtml"],
                [
                    new(Ancla("filtros"), "Categoría y marca",
                        "Elegí la «Categoría» o la «Marca» para ver solo esos productos.", AccionPaso.Completar),
                    new(Ancla("generar"), "Filtrar",
                        "Tocá «Filtrar». La lista muestra el margen de cada producto con su precio y su costo de hoy. El recorrido termina acá.")
                ]),
            new("reportes-margenes-exportar", "Exportar los márgenes a Excel", Introduccion, Margenes, [ReportesVer],
                ["Views/Reporte/Margenes_tw.cshtml"],
                [
                    new(Ancla("filtros"), "Categoría y marca",
                        "Si querés exportar solo una parte, elegí la «Categoría» o la «Marca» y tocá «Filtrar».", AccionPaso.Completar),
                    new(Ancla("exportar"), "Exportar",
                        "Tocá «Exportar Excel»: baja la lista con los filtros que están aplicados. El recorrido termina acá.")
                ],
                PermisosTarea: [ReportesExportar]),
            new("reportes-umbrales", "Cambiar los umbrales de margen", Introduccion, Margenes, [ReportesVer],
                ["Views/Reporte/Margenes_tw.cshtml", "Views/ConfiguracionRentabilidad/Index_tw.cshtml"],
                [
                    new(Ancla("umbrales"), "Umbrales", "Tocá «Configurar umbrales», arriba a la derecha.", AccionPaso.Tocar),
                    new("[data-cfg-bajo]", "Margen bajo y alto",
                        "Acá se definen los porcentajes con los que el reporte marca un margen como bajo o alto. Cambiarlos pide permiso para modificar la configuración. El recorrido termina acá.",
                        Pantalla: Umbrales)
                ],
                PermisosTarea: [ConfiguracionVer]),
            new("reportes-iva", "Ver el IVA de compras y ventas", Introduccion, Iva, [ReportesVer],
                ["Views/Reporte/Iva_tw.cshtml"],
                [
                    Periodo,
                    new(Ancla("filtros"), "Operación y alícuota",
                        "Si querés, elegí el «Tipo de operación» o la «Alícuota (%)».", AccionPaso.Completar),
                    new(Ancla("generar"), "Filtrar",
                        "Tocá «Filtrar»: muestra el neto, el IVA y los totales de compras y de ventas, y la diferencia entre los dos. El recorrido termina acá.")
                ]),
            new("reportes-comisiones", "Ver las comisiones de los vendedores", Introduccion, Comisiones, [ReportesVer],
                ["Views/Reporte/ComisionesVendedores_tw.cshtml"],
                [
                    Periodo,
                    new(Ancla("filtros"), "Vendedor y venta",
                        "Elegí el «Vendedor» y, si querés, el «Tipo de pago», el «Estado venta» o el «Producto». Sin permiso para ver las de todos, ves las tuyas.",
                        AccionPaso.Completar),
                    new(Ancla("generar"), "Filtrar", "Tocá «Filtrar». El recorrido termina acá.")
                ]),
            new("reportes-morosidad", "Ver la morosidad", Introduccion, ReporteIndex, [ReportesVer],
                [VistaIndex, "Views/Reporte/Morosidad_tw.cshtml"],
                [
                    AbrirReporte("tarjeta-morosidad", "Morosidad"),
                    new(Ancla("morosidad-totales"), "Los totales",
                        "«Deuda vencida total», «Deuda vigente» y «Clientes morosos», con el promedio por cliente.", Pantalla: Morosidad),
                    new(Ancla("morosidad-antiguedad"), "Antigüedad",
                        "La deuda vencida, separada por cuántos días lleva vencida. Más abajo, los «Clientes en mora». El recorrido termina acá.",
                        Pantalla: Morosidad)
                ]),
            new("reportes-morosidad-exportar", "Exportar la morosidad", Introduccion, ReporteIndex, [ReportesVer],
                [VistaIndex, "Views/Reporte/Morosidad_tw.cshtml"],
                [
                    AbrirReporte("tarjeta-morosidad", "Morosidad"),
                    new(Ancla("exportar"), "Excel o PDF",
                        "Tocá «Excel» o «PDF», arriba a la derecha: bajan el reporte de hoy. El recorrido termina acá.", Pantalla: Morosidad)
                ],
                PermisosTarea: [ReportesExportar]),
            new("reportes-movimientos", "Ver los movimientos valorizados", Introduccion, Movimientos, [ReportesVer, ReportesStock],
                ["Views/Reporte/MovimientosValorizados_tw.cshtml"],
                [
                    Periodo,
                    new(Ancla("filtros"), "Los filtros",
                        "Si querés, elegí el «Producto», el «Tipo» de movimiento o la «Fuente costo».", AccionPaso.Completar),
                    new(Ancla("generar"), "Generar",
                        "Tocá «Generar reporte»: cada entrada, salida y ajuste con el costo de ese momento. No es el valor del stock de hoy. El recorrido termina acá.")
                ]),
            new("reportes-movimientos-exportar", "Exportar los movimientos valorizados", Introduccion, Movimientos, [ReportesVer, ReportesStock],
                ["Views/Reporte/MovimientosValorizados_tw.cshtml"],
                [
                    Periodo,
                    new(Ancla("generar"), "Generar y exportar",
                        "Tocá «Generar reporte». Si hay movimientos, arriba aparece «Exportar Excel»: baja lo mismo que ves. El recorrido termina acá.")
                ],
                PermisosTarea: [ReportesExportar]),
            new("reportes-valoracion", "Consultar la valoración de stock", Introduccion, Valoracion, [ValoracionVer],
                ["Views/ValoracionStock/Index_tw.cshtml"],
                [
                    new(Ancla("valoracion-resumen"), "Cuánto vale",
                        "Arriba, el «Valor gerencial» a costo promedio, el valor «A último costo (reposición)» y la «Diferencia». Es de uso gerencial: no cambia costos ni márgenes."),
                    new(Ancla("filtros"), "Los filtros",
                        "Escribí el «Código o nombre», o elegí la «Categoría», la «Marca» o el «Cálculo».", AccionPaso.Completar),
                    new(Ancla("generar"), "Buscar",
                        "Tocá «Buscar». «Limpiar filtros» vuelve a mostrar todo. El recorrido termina acá.")
                ]),
            new("reportes-valoracion-exportar", "Exportar la valoración de stock", Introduccion, Valoracion, [ValoracionVer],
                ["Views/ValoracionStock/Index_tw.cshtml"],
                [
                    new(Ancla("filtros"), "Qué exportás",
                        "Si querés una parte, elegí los filtros y tocá «Buscar».", AccionPaso.Completar),
                    new(Ancla("exportar"), "Exportar",
                        "Tocá «Exportar a Excel»: baja la lista con los filtros aplicados. El recorrido termina acá.")
                ]),
            // Diferencias de cambio: la tarjeta solo aparece con el criterio habilitado (hoy, en el laboratorio).
            new("reportes-diferencias", "Revisar las diferencias de cambio", Introduccion, ReporteIndex, [ReportesVer],
                [VistaIndex, "Views/DiferenciasCambio/Index_tw.cshtml"],
                [
                    AbrirReporte("tarjeta-diferencias", "Diferencias de cambio"),
                    new(Ancla("filtros"), "Período y crédito",
                        "Elegí «Desde» y «Hasta», o escribí el «Crédito», y tocá «Filtrar».", AccionPaso.Completar, Pantalla: Diferencias),
                    new(Ancla("diferencias-totales"), "Los totales",
                        "«Diferencias positivas», «Diferencias negativas» y el «Neto», en pesos. Abajo, cada cobro. El recorrido termina acá.",
                        Pantalla: Diferencias)
                ]),
            new("reportes-diferencias-exportar", "Exportar las diferencias de cambio", Introduccion, ReporteIndex, [ReportesVer],
                [VistaIndex, "Views/DiferenciasCambio/Index_tw.cshtml"],
                [
                    AbrirReporte("tarjeta-diferencias", "Diferencias de cambio"),
                    new(Ancla("filtros"), "Exportar CSV",
                        "Elegí las fechas y tocá «Filtrar»; después, «Exportar CSV» baja esa lista. El recorrido termina acá.", AccionPaso.Completar,
                        Pantalla: Diferencias)
                ],
                PermisosTarea: [ReportesExportar]),
            new("reportes-diferencias-vincular", "Vincular un comprobante a una diferencia", Introduccion, ReporteIndex, [ReportesVer],
                [VistaIndex, "Views/DiferenciasCambio/Index_tw.cshtml"],
                [
                    AbrirReporte("tarjeta-diferencias", "Diferencias de cambio"),
                    new(Ancla("diferencias-vincular"), "Vincular comprobante", "En el cobro, tocá «Vincular comprobante».", AccionPaso.Tocar,
                        Pantalla: Diferencias),
                    new(Ancla("diferencias-vincular-datos"), "El comprobante",
                        "Elegí el «Tipo» y escribí el «Número» y la «Fecha»; el importe es opcional. Después tocá «Vincular». El recorrido termina acá: vinculás vos.",
                        AccionPaso.Completar, Pantalla: Diferencias)
                ],
                PermisosTarea: [CreditosConfigurar]),
            new("reportes-diferencias-quitar", "Quitar un comprobante vinculado", Introduccion, ReporteIndex, [ReportesVer],
                [VistaIndex, "Views/DiferenciasCambio/Index_tw.cshtml"],
                [
                    AbrirReporte("tarjeta-diferencias", "Diferencias de cambio"),
                    new(Ancla("diferencias-quitar"), "Quitar", "En el comprobante vinculado, tocá «Quitar».", AccionPaso.Tocar, Pantalla: Diferencias),
                    new(Ancla("diferencias-quitar-motivo"), "El motivo",
                        "Escribí el «Motivo» y tocá «Quitar». No se deshace. El recorrido termina acá: lo confirmás vos.", AccionPaso.Completar,
                        Pantalla: Diferencias)
                ],
                PermisosTarea: [CreditosConfigurar])
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("reportes-ventas", Clave, "Armar el reporte de ventas y exportarlo",
                "Ver cuánto se vendió en un período, con la ganancia y el margen, y llevarlo a Excel o PDF.",
                ["reporte de ventas", "ventas del mes", "cuanto vendi", "ganancia", "margen", "por vendedor", "por tipo de pago", "exportar",
                 "excel", "pdf", "periodo", "estadisticas"],
                [ReportesVer], [ReporteIndex, Ventas],
                "~/Views/Ayuda/Guias/Reportes/_ReporteVentas.cshtml", "reportes-ventas", [],
                ["Views/Reporte/Index_tw.cshtml", "Views/Reporte/Ventas_tw.cshtml", "Views/Reporte/_ReporteNav.cshtml", "wwwroot/js/reportes-ui.js",
                 "Controllers/ReporteController.cs (Ventas, ErrorRango, ExportarVentasExcel, ExportarVentasPdf)"],
                OtrosRecorridos: ["reportes-ventas-exportar"]),
            new("reportes-margenes-iva-comisiones-morosidad", Clave, "Ver los márgenes, el IVA, las comisiones y la morosidad",
                "Consultar el margen de los productos, el IVA de compras y ventas, las comisiones de los vendedores y la deuda vencida.",
                ["margenes", "rentabilidad", "umbrales", "iva", "alicuota", "iva compras", "iva ventas", "comisiones", "vendedores", "morosidad",
                 "deuda vencida", "clientes morosos", "mora"],
                [ReportesVer], [ReporteIndex, Margenes, Iva, Comisiones, Morosidad],
                "~/Views/Ayuda/Guias/Reportes/_MargenesIvaComisionesMorosidad.cshtml", "reportes-margenes", [],
                ["Views/Reporte/Margenes_tw.cshtml", "Views/Reporte/Iva_tw.cshtml", "Views/Reporte/ComisionesVendedores_tw.cshtml",
                 "Views/Reporte/Morosidad_tw.cshtml", "Controllers/ReporteController.cs (Margenes, Iva, ComisionesVendedores, Morosidad, Exportar*)"],
                OtrosRecorridos: ["reportes-margenes-exportar", "reportes-umbrales", "reportes-iva", "reportes-comisiones", "reportes-morosidad",
                    "reportes-morosidad-exportar"]),
            new("reportes-movimientos-valorizados", Clave, "Ver los movimientos de stock valorizados",
                "Ver cuánto valieron las entradas, salidas y ajustes de stock de un período, con el costo de cada momento.",
                ["movimientos valorizados", "costo historico", "entradas", "salidas", "ajustes", "kardex", "stock valorizado", "exportar excel"],
                [ReportesStock], [ReporteIndex, Movimientos],
                "~/Views/Ayuda/Guias/Reportes/_MovimientosValorizados.cshtml", "reportes-movimientos", [],
                ["Views/Reporte/MovimientosValorizados_tw.cshtml",
                 "Controllers/ReporteController.cs (MovimientosValorizados, ExportarMovimientosValorizadosExcel)"],
                OtrosRecorridos: ["reportes-movimientos-exportar"]),
            new("reportes-valoracion-stock", Clave, "Consultar la valoración de stock",
                "Saber cuánto te costó la mercadería que tenés hoy, a costo promedio y a último costo.",
                ["valoracion de stock", "valor del stock", "cuanto vale el stock", "costo promedio", "ultimo costo", "reposicion",
                 "valor gerencial", "inventario valorizado", "promedio movil"],
                [ValoracionVer], [ReporteIndex, Valoracion],
                "~/Views/Ayuda/Guias/Reportes/_ValoracionStock.cshtml", "reportes-valoracion", [],
                ["Views/ValoracionStock/Index_tw.cshtml", "Views/ValoracionStock/_AyudaValoracionStock.cshtml (ayuda vieja)",
                 "Services/ValoracionStockGerencialService.cs", "Controllers/ValoracionStockController.cs"],
                OtrosRecorridos: ["reportes-valoracion-exportar"]),
            new("reportes-diferencias-cambio", Clave, "Revisar las diferencias de cambio",
                "Ver la diferencia de cambio de los cobros de créditos en dólares y anotar la nota de débito o de crédito que la respalda.",
                ["diferencia de cambio", "diferencias de cambio", "cobros en dolares", "cotizacion de origen", "nota de debito",
                 "nota de credito", "csv"],
                [ReportesVer], [ReporteIndex, Diferencias],
                "~/Views/Ayuda/Guias/Reportes/_DiferenciasCambio.cshtml", "reportes-diferencias", [],
                ["Views/DiferenciasCambio/Index_tw.cshtml", "Controllers/DiferenciasCambioController.cs", "Services/Moneda/CriteriosDolares.cs"],
                OtrosRecorridos: ["reportes-diferencias-exportar", "reportes-diferencias-vincular", "reportes-diferencias-quitar"])
        ];
    }
}
