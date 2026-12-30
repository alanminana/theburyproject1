namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías y recorrido del dólar (Configuración › Dólar: Dólar de hoy, Ajustes, Precios en dólares e Historial, y las vistas previas de
    /// ConversionMoneda). <see cref="CatalogoAyuda"/> los junta con los demás módulos. Matriz y motivos de cada tarea sin recorrido:
    /// <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>, sección 11.
    /// </summary>
    internal static class AyudaMoneda
    {
        public const string Clave = "moneda";

        private static readonly PermisoAyuda VentasVer = new("ventas", "view");
        private static readonly PermisoAyuda MonedaVer = new("moneda", "view");
        private static readonly PermisoAyuda MonedaActualizar = new("moneda", "updaterate");
        private static readonly PermisoAyuda MonedaConfigurar = new("moneda", "configure");
        private static readonly PermisoAyuda MonedaActivar = new("moneda", "activate");
        private static readonly PermisoAyuda MonedaRevaluar = new("moneda", "revalue");

        private static readonly PantallaAyuda VentaCreate = new("Venta", "Create");
        private static readonly PantallaAyuda VentaEdit = new("Venta", "Edit");
        private static readonly PantallaAyuda MonedaIndex = new("ConfiguracionMoneda", "Index");
        private static readonly PantallaAyuda VistaPrevia = new("ConversionMoneda", "VistaPrevia");
        private static readonly PantallaAyuda DetalleConversion = new("ConversionMoneda", "Detalle");
        private static readonly PantallaAyuda Recuperar = new("ConversionMoneda", "Recuperar");

        private const string Carpeta = "~/Views/Ayuda/Guias/Moneda/";

        public static readonly ModuloAyuda Modulo = new(Clave, "Dólar", "currency_exchange",
            "Qué cotización del dólar usa el ERP, cómo se actualiza y qué cambia según la moneda en que mirás los importes.");

        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            new("moneda-cotizaciones", "Recorrido por la pantalla del dólar",
                "Te mostramos qué dólar usa el sistema, cómo se actualiza y dónde se cambia. El recorrido no consulta la fuente ni guarda nada.",
                MonedaIndex, [MonedaVer],
                ["Views/ConfiguracionMoneda/_DolarHoy.cshtml", "Views/ConfiguracionMoneda/_DolarAjustes.cshtml",
                 "Views/ConfiguracionMoneda/_DolarPrecios.cshtml", "Views/ConfiguracionMoneda/_DolarHistorial.cshtml",
                 "Views/Shared/_ModuloTabs.cshtml", "Views/Shared/_ModuloSubTabsNav.cshtml",
                 "Views/Shared/Components/DolarCotizacion/Encabezado.cshtml", "Views/Shared/_Layout.cshtml"],
                [
                    // Cada vista (hoy, ajustes, precios, historial) dibuja solo sus anclas: el recorrido muestra las que están a la vista.
                    new("[data-ayuda-ancla=\"moneda-vigente\"]", "El dólar que usa el sistema",
                        "Es el precio de compra del dólar oficial. Al lado dice si está al día y abajo, de dónde salió."),
                    new("[data-ayuda-ancla=\"moneda-manual\"]", "Actualizar o cargar a mano",
                        "«Actualizar ahora» consulta la fuente una vez. Si no responde, «Cargar a mano» te deja escribir el valor con un motivo."),
                    new("[data-ayuda-ancla=\"moneda-retenida\"]", "Un aviso para resolver",
                        "Si el dólar cambió de golpe, el dato es viejo o la consulta falló, se explica acá. Un valor por revisar no se usa hasta que alguien lo acepte."),
                    new("[data-ayuda-ancla=\"moneda-automatica\"]", "Actualización automática",
                        "Cada cuánto se consulta el dólar, desde cuándo un dato es viejo y qué cambio pide revisión. Se modifica con «Cambiar»."),
                    new("[data-ayuda-ancla=\"moneda-vuelto\"]", "Vuelto cuando pagan con dólares",
                        "El tope del vuelto en pesos cuando un cliente paga con dólares billete. Cada cambio pide un motivo y queda registrado."),
                    new("[data-ayuda-ancla=\"moneda-precios\"]", "Precios en pesos o en dólares",
                        "Dice si los precios siguen al dólar y con qué valor. Antes de cambiar algo ves cómo queda cada precio."),
                    new("#historial", "Historial",
                        "Cada cotización registrada, con su origen. Con «Columnas» elegís qué datos ver."),
                    new("[data-ayuda-ancla=\"moneda-consultas\"]", "Consultas a la fuente",
                        "Abrilas para ver el resultado de cada consulta. Sirven para entender por qué el dólar no se actualizó."),
                    new("[data-ayuda-ancla=\"modulo-vistas\"]", "Las otras vistas",
                        "Dólar de hoy, Ajustes, Precios en dólares e Historial. Cada una tiene su propio recorrido."),
                    new("[data-cotizaciones-encabezado]", "La cotización, siempre a la vista",
                        "En el encabezado ves el dólar oficial desde cualquier pantalla. Si el dato es viejo, lo indica.")
                ])
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("tres-monedas", Clave, "Las monedas de una operación",
                "La moneda en que se pactó la operación, la que entró a la caja y el equivalente en dólares de referencia.",
                ["dolar", "pesos", "usd", "ars", "moneda", "equivalente", "pactar", "cobrada", "comercial"],
                [MonedaVer, VentasVer],
                [MonedaIndex, VentaCreate, VentaEdit],
                Carpeta + "_TresMonedas.cshtml",
                null,
                [],
                ["docs/dolarizacion/fase-4-8-multimoneda.md (Tres monedas que no se mezclan)", "docs/dolarizacion/permisos-y-configuracion.md"]),
            new("actualizar-cotizacion", Clave, "Actualizar o cargar a mano la cotización",
                "Cómo se actualiza el dólar oficial, qué pasa cuando la fuente no responde y por qué un salto grande pide revisión.",
                ["cotizacion", "dolar", "actualizar", "manual", "cargar", "revisar", "retenida", "variacion", "fuente", "oficial", "blue"],
                [MonedaVer],
                [MonedaIndex],
                Carpeta + "_ActualizarCotizacion.cshtml",
                "moneda-cotizaciones",
                [new("moneda/actualizar-cotizacion/pantalla", "Pantalla Dólar de hoy, con el valor que usa el sistema y los botones para actualizarlo o cargarlo a mano")],
                ["docs/dolarizacion/permisos-y-configuracion.md", "Services/Moneda/DolarCotizacionService.cs", "Services/Moneda/DolarReglas.cs"]),
            new("automatica-y-vuelto", Clave, "Actualización automática y vuelto en dólares",
                "Fuente, frecuencia y vigencia de la actualización automática, y el tope del vuelto al recibir dólares billete.",
                ["automatica", "frecuencia", "vigencia", "fuente", "dolarapi", "bluelytics", "vuelto", "billete", "tope"],
                [MonedaVer, MonedaActualizar, MonedaConfigurar],
                [MonedaIndex],
                Carpeta + "_AutomaticaYVuelto.cshtml",
                null,
                [],
                ["docs/dolarizacion/permisos-y-configuracion.md", "Services/Moneda/VueltoDolares.cs", "Services/Moneda/ConversionPrecios.cs"]),
            // Desde la etapa 3: las tres tareas que la matriz tenía en «Parcial» (sección 11). Sin recorrido: pasar a dólares o volver a
            // pesos cambia todos los precios juntos, «Cuando cambia el dólar» son dos pasos evidentes y el historial es una consulta.
            new("historial-del-dolar", Clave, "Ver el historial del dólar y las consultas a la fuente",
                "Cada cotización registrada con su origen, y qué respondió la fuente en cada consulta.",
                ["historial", "cotizaciones anteriores", "columnas", "oficial", "blue", "origen", "consultas", "fuente", "fallo",
                 "no aceptado", "sin cambios"],
                [MonedaVer],
                [MonedaIndex],
                Carpeta + "_HistorialDelDolar.cshtml",
                null,
                [],
                ["Views/ConfiguracionMoneda/_DolarHistorial.cshtml", "Views/ConfiguracionMoneda/_DolarHoy.cshtml (Últimos cambios del oficial)",
                 "Controllers/ConfiguracionMonedaController.cs (CantidadIntentos)", "Views/Shared/_TablaColumnasPanel.cshtml"]),
            new("precios-en-dolares", Clave, "Pasar los precios a dólares o volver a pesos",
                "Qué cambia cuando los precios siguen al dólar, cómo se revisa todo antes de confirmar y cómo se vuelve a precios en pesos.",
                ["precios en dolares", "seguir al dolar", "dolarizar", "dolarizacion", "activar", "volver a pesos", "revertir", "recuperar",
                 "vista previa", "referencia en dolares"],
                [MonedaActivar],
                [MonedaIndex, VistaPrevia, DetalleConversion, Recuperar],
                Carpeta + "_PreciosEnDolares.cshtml",
                null,
                [],
                ["Views/ConfiguracionMoneda/_DolarPrecios.cshtml", "Views/ConversionMoneda/VistaPrevia_tw.cshtml",
                 "Views/ConversionMoneda/Recuperar_tw.cshtml", "Services/Moneda/ConversionMonetariaService.cs (VerificarPrecondicionesAsync)",
                 "Controllers/ConversionMonedaController.cs"]),
            new("cuando-cambia-el-dolar", Clave, "Qué pasa con los precios cuando cambia el dólar",
                "Elegir si los precios se actualizan solos o después de revisarlos, actualizarlos al dólar de hoy y ver los cambios que se hicieron.",
                ["cambia el dolar", "actualizar precios", "revaluar", "revaluacion", "automatico", "solos", "revisar importes", "dolar de hoy",
                 "cambios de precios", "ver importes"],
                [MonedaRevaluar, MonedaConfigurar],
                [MonedaIndex, VistaPrevia, DetalleConversion],
                Carpeta + "_CuandoCambiaElDolar.cshtml",
                null,
                [],
                ["Views/ConfiguracionMoneda/_DolarPrecios.cshtml (dolar-aplicacion)", "Views/ConfiguracionMoneda/_CapacidadAuditoria.cshtml",
                 "Views/ConversionMoneda/Detalle_tw.cshtml",
                 "Services/Moneda/ConversionMonetariaService.cs (RevaluarSiCorrespondeAsync, GuardarModoRevaluacionAsync)"])
        ];
    }
}
