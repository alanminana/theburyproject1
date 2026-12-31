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
        private static readonly PermisoAyuda VentasCrear = new("ventas", "create");
        private static readonly PermisoAyuda VentasPactar = new("ventas", "pactardolares");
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

        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"{nombre}\"]";

        // Las vistas de la pantalla del dólar tienen su dirección (?tab=hoy, ajustes, precios, historial): el primer paso abre la que hace falta.
        private static PasoRecorrido Vista(string nombre) =>
            new(Ancla("modulo-vistas"), nombre, $"Tocá «{nombre}».", AccionPaso.Tocar, Navega: true);

        private const string SubVistas = "Views/Shared/_ModuloSubTabsNav.cshtml";
        private static readonly string[] VistasHoy =
            [SubVistas, "Views/ConfiguracionMoneda/_DolarHoy.cshtml", "Views/ConfiguracionMoneda/_CargaManual.cshtml"];
        private static readonly string[] VistasAjustes = [SubVistas, "Views/ConfiguracionMoneda/_DolarAjustes.cshtml"];
        private static readonly string[] VistasPrecios =
            [SubVistas, "Views/ConfiguracionMoneda/_DolarPrecios.cshtml", "Views/ConversionMoneda/VistaPrevia_tw.cshtml",
             "Views/ConversionMoneda/Detalle_tw.cshtml", "Views/ConversionMoneda/Recuperar_tw.cshtml"];

        // Pasar a dólares, actualizarlos al dólar de hoy y volver a pesos abren la misma vista previa. Un nombre por operación: el botón
        // final repite el que la abrió (NombreImporte.Operacion).
        private static RecorridoAyuda Conversion(string clave, string titulo, string ancla, string boton, string queHace,
            PermisoAyuda permiso, RequisitoRecorrido? requisito = null) =>
            new(clave, titulo, Introduccion, MonedaIndex, [MonedaVer], VistasPrecios,
                [
                    Vista("Precios en dólares"),
                    new(Ancla(ancla), "Ver cómo queda", $"Tocá «{boton}». Antes de cambiar nada ves cómo queda cada precio.", AccionPaso.Tocar),
                    new(Ancla("moneda-conversion-resumen"), "Qué se va a hacer", queHace, Pantalla: VistaPrevia),
                    new("#importes", "Los importes", "Cada importe como está hoy y cómo va a quedar.", Pantalla: VistaPrevia),
                    new(Ancla("moneda-conversion-confirmar"), "Confirmar",
                        $"Escribí el motivo, marcá «Revisé la cotización y los importes» y tocá otra vez «{boton}». El recorrido termina acá: lo confirmás vos.",
                        AccionPaso.Completar, Pantalla: VistaPrevia)
                ],
                PermisosTarea: [permiso],
                Requisito: requisito);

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
                        "En el encabezado ves el dólar oficial desde cualquier pantalla. Si el dato es viejo, lo indica. Si podés cargarlo, ahí también está «Cargar a mano».")
                ]),

            // ── Dólar de hoy ──────────────────────────────────────────
            new("moneda-actualizar", "Actualizar la cotización", Introduccion, MonedaIndex, [MonedaVer], VistasHoy,
                [
                    Vista("Dólar de hoy"),
                    new(Ancla("moneda-vigente"), "El dólar que usa el sistema",
                        "Es el precio de compra del dólar oficial. Al lado dice si está al día y abajo, de dónde salió."),
                    new(Ancla("moneda-actualizar"), "Actualizar ahora",
                        "Tocá «Actualizar ahora»: consulta la fuente una vez. Si el dólar cambió de golpe, el valor queda para revisar y no se usa hasta que alguien lo acepte. El recorrido termina acá: lo actualizás vos.")
                ],
                PermisosTarea: [MonedaActualizar]),
            new("moneda-cargar-a-mano", "Cargar el dólar a mano", Introduccion, MonedaIndex, [MonedaVer], VistasHoy,
                [
                    Vista("Dólar de hoy"),
                    new("[data-dialogo-abrir=\"dolar-manual\"]", "Cargar a mano", "Tocá «Cargar a mano».", AccionPaso.Tocar),
                    new(Ancla("moneda-manual-valores"), "Compra y venta", "Escribí el valor de compra y el de venta del dólar.", AccionPaso.Completar),
                    new(Ancla("moneda-manual-vigencia"), "¿Hasta cuándo se usa?",
                        "Elegí «Hasta una fecha y hora» o «Hasta que alguien lo quite».", AccionPaso.Completar),
                    new(Ancla("moneda-manual-motivo"), "Motivo", "Escribí por qué lo cargás a mano. Queda en el historial.", AccionPaso.Completar),
                    new(Ancla("moneda-manual-usar"), "Usar este valor",
                        "Tocá «Usar este valor». Si es muy distinto del actual, te pide confirmarlo. El recorrido termina acá: lo cargás vos.")
                ],
                PermisosTarea: [MonedaActualizar]),
            // «Quitar el valor a mano» aparece solo mientras se usa un valor cargado a mano.
            new("moneda-quitar-manual", "Dejar de usar el dólar cargado a mano", Introduccion, MonedaIndex, [MonedaVer], VistasHoy,
                [
                    Vista("Dólar de hoy"),
                    new(Ancla("moneda-vigente"), "El dólar que usa el sistema", "Abajo dice de dónde salió: acá, que se cargó a mano."),
                    new(Ancla("moneda-quitar-manual"), "Quitar el valor a mano",
                        "Tocá «Quitar el valor a mano» y confirmá: vuelve a usarse el último valor automático. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [MonedaActualizar],
                Requisito: new("un dólar cargado a mano que se esté usando", "moneda-cargar-a-mano")),
            // «Revisar» aparece solo cuando hay un valor retenido.
            new("moneda-revisar-valor", "Revisar un dólar que cambió de golpe", Introduccion, MonedaIndex, [MonedaVer], VistasHoy,
                [
                    Vista("Dólar de hoy"),
                    new(Ancla("moneda-retenida"), "El aviso",
                        "Explica por qué el valor que llegó no se usa: un valor por revisar no se usa hasta que alguien lo acepte."),
                    new("[data-dialogo-abrir=\"dolar-revisar\"]", "Revisar", "Tocá «Revisar».", AccionPaso.Tocar),
                    new(Ancla("moneda-revisar-datos"), "¿Es correcto este valor?",
                        "Lo que llegó, el «Último valor automático» y la diferencia. Comparalo con otra fuente, como un banco o un diario."),
                    new(Ancla("moneda-revisar-pie"), "Aceptar o no",
                        "«Aceptar este valor» lo pasa a usar, después de confirmar. «Cerrar sin aceptar» lo deja sin usar. El recorrido termina acá: lo decidís vos.")
                ],
                PermisosTarea: [MonedaActualizar],
                Requisito: new("un valor del dólar por revisar, porque cambió de golpe")),

            // ── Ajustes ───────────────────────────────────────────────
            new("moneda-automatica", "Cambiar la actualización automática", Introduccion, MonedaIndex, [MonedaVer], VistasAjustes,
                [
                    Vista("Ajustes"),
                    new(Ancla("moneda-automatica"), "Actualización automática",
                        "Cada cuánto y de qué fuente se consulta el dólar, después de cuánto un dato es viejo y qué cambio pide revisión."),
                    new("[data-dialogo-abrir=\"dolar-automatica\"]", "Cambiar", "Tocá «Cambiar».", AccionPaso.Tocar),
                    new(Ancla("moneda-automatica-campos"), "Los valores",
                        "Cambiá la frecuencia, la fuente, las horas que sirve un dato o la variación que pide revisión.", AccionPaso.Completar),
                    new(Ancla("moneda-automatica-guardar"), "Guardar", "Tocá «Guardar». El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [MonedaConfigurar]),
            // La sección del vuelto aparece solo si el ERP recibe dólares billete.
            new("moneda-vuelto", "Cambiar el tope del vuelto en dólares", Introduccion, MonedaIndex, [MonedaVer], VistasAjustes,
                [
                    Vista("Ajustes"),
                    new(Ancla("moneda-vuelto"), "Vuelto cuando pagan con dólares",
                        "El tope del vuelto cuando un cliente paga con dólares billete. Cada cambio queda registrado."),
                    new("[data-dialogo-abrir=\"dolar-vuelto\"]", "Cambiar", "Tocá «Cambiar».", AccionPaso.Tocar),
                    new("#vuelto-maximo-usd", "El tope",
                        "En «El vuelto tiene que ser menor a», escribí el importe en dólares: hasta US$ 100, el billete más grande.", AccionPaso.Completar),
                    new("#vuelto-motivo", "Motivo del cambio", "Escribí el «Motivo del cambio».", AccionPaso.Completar),
                    new(Ancla("moneda-vuelto-guardar"), "Guardar", "Tocá «Guardar». El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [MonedaConfigurar]),

            // ── Precios en dólares ────────────────────────────────────
            Conversion("moneda-pasar-a-dolares", "Pasar los precios a dólares", "moneda-activar", "Pasar los precios a dólares",
                "Con qué dólar se calcula el valor en dólares de cada costo y cada precio.", MonedaActivar),
            Conversion("moneda-actualizar-precios", "Actualizar los precios al dólar de hoy", "moneda-revaluar",
                "Actualizar los precios al dólar de hoy", "El dólar que usan los precios y el de hoy.", MonedaRevaluar,
                new("precios en dólares y un dólar de hoy distinto del que usan los precios", "moneda-pasar-a-dolares")),
            Conversion("moneda-volver-a-pesos", "Volver a precios en pesos", "moneda-revertir", "Volver a precios en pesos",
                "Los precios dejan de seguir al dólar y quedan en pesos.", MonedaActivar,
                new("precios en dólares", "moneda-pasar-a-dolares")),
            new("moneda-cuando-cambia", "Elegir qué pasa con los precios cuando cambia el dólar", Introduccion, MonedaIndex, [MonedaVer],
                VistasPrecios,
                [
                    Vista("Precios en dólares"),
                    new("[data-dialogo-abrir=\"dolar-aplicacion\"]", "Cambiar", "Tocá «Cambiar», en «Cuando cambia el dólar».", AccionPaso.Tocar),
                    new(Ancla("moneda-aplicacion-opciones"), "¿Qué pasa con los precios?",
                        "Elegí «No cambian hasta que alguien revise los importes y lo confirme» o «Cambian solos apenas hay un valor nuevo».",
                        AccionPaso.Completar),
                    new(Ancla("moneda-aplicacion-guardar"), "Guardar", "Tocá «Guardar». El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [MonedaConfigurar]),
            new("moneda-ver-cambios-precios", "Ver los cambios de precios por el dólar", Introduccion, MonedaIndex, [MonedaVer], VistasPrecios,
                [
                    Vista("Precios en dólares"),
                    new(Ancla("moneda-conversiones"), "Cambios de precios por el dólar",
                        "Cada vez que los precios cambiaron por el dólar: cuándo, qué se hizo, con qué dólar, quién y por qué."),
                    new(Ancla("moneda-ver-importes"), "Ver importes", "Tocá «Ver importes» en el cambio que querés ver.", AccionPaso.Tocar),
                    new("#importes", "Importes afectados", "Cada importe antes y después del cambio. El recorrido termina acá.",
                        Pantalla: DetalleConversion)
                ],
                Requisito: new("un cambio de precios por el dólar ya confirmado", "moneda-pasar-a-dolares")),
            new("moneda-recuperar", "Recuperar los precios de antes de un cambio", Introduccion, MonedaIndex, [MonedaVer], VistasPrecios,
                [
                    Vista("Precios en dólares"),
                    new(Ancla("moneda-ver-importes"), "Ver importes", "Tocá «Ver importes» en el cambio que se confirmó por error.", AccionPaso.Tocar),
                    new(Ancla("moneda-recuperar"), "Recuperar",
                        "Tocá «¿Se confirmó por error? Recuperar el estado anterior».", AccionPaso.Tocar, Pantalla: DetalleConversion),
                    new(Ancla("moneda-recuperar-resultado"), "Cómo va a quedar", "Cómo quedan los precios si recuperás el estado anterior.",
                        Pantalla: Recuperar),
                    new(Ancla("moneda-recuperar-confirmar"), "Confirmar",
                        "Escribí el motivo, marcá la confirmación y tocá «Recuperar el estado anterior». El recorrido termina acá: lo confirmás vos.",
                        AccionPaso.Completar, Pantalla: Recuperar)
                ],
                PermisosTarea: [MonedaActivar],
                Requisito: new("un cambio de precios por el dólar ya confirmado", "moneda-pasar-a-dolares")),

            // ── Historial ─────────────────────────────────────────────
            new("moneda-ver-historial", "Ver el historial del dólar", Introduccion, MonedaIndex, [MonedaVer],
                [SubVistas, "Views/ConfiguracionMoneda/_DolarHistorial.cshtml"],
                [
                    Vista("Historial"),
                    new("#historial", "Las cotizaciones", "Cada cotización registrada, con su origen. Con «Columnas» elegís qué datos ver."),
                    new(Ancla("moneda-consultas"), "Consultas a la fuente", "Tocá «Consultas a la fuente».", AccionPaso.Tocar),
                    new(Ancla("moneda-consultas"), "Cada consulta",
                        "El resultado de cada consulta. Sirve para entender por qué el dólar no se actualizó. El recorrido termina acá.")
                ]),

            // ── Una venta en dólares ──────────────────────────────────
            // Usa las anclas que ya tiene Nueva venta: el bloque «Moneda de la venta» no tiene una propia y se señala su texto de ayuda.
            new("moneda-pactar-venta", "Hacer una venta en dólares", Introduccion, VentaCreate, [VentasVer, VentasCrear],
                ["Views/Venta/Create_tw.cshtml", "Views/Cotizacion/_CotizadorForm.cshtml", "Views/Cotizacion/_CotizadorMoneda.cshtml"],
                [
                    new(Ancla("cotizar-productos"), "Productos",
                        "Buscá el producto por nombre, código o ID y elegilo de la lista.", AccionPaso.Completar),
                    new("#cotizacion-moneda-ayuda", "Moneda de la venta",
                        "En «Moneda de la venta», elegí «Dólares»: el cliente debe el total en dólares, calculado con el dólar oficial de hoy, y la factura sale en pesos.",
                        AccionPaso.Completar),
                    new(Ancla("comparar-pagos"), "Forma de pago",
                        "Cada forma de pago muestra cuánto se paga, en dólares. Elegí la que prefiera el cliente.", AccionPaso.Completar),
                    new("#cotizacion-totales-bar", "Total a cobrar",
                        "El total queda en dólares y abajo, «Se factura en pesos:» con el importe en pesos."),
                    new(Ancla("cotizar-acciones"), "Guardar la venta",
                        "Una venta en dólares se cobra al completarla: guardala con «Completar después» («Guardar y continuar» si no cobrás vos). Al confirmarla queda fijo el total en dólares y la cotización usada. El recorrido termina acá: la guardás vos.")
                ],
                PermisosTarea: [VentasPactar],
                Requisito: new("una caja abierta", "venta-abrir-caja"))
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("tres-monedas", Clave, "Las monedas de una operación",
                "La moneda en que se pactó la operación, la que entró a la caja y el equivalente en dólares de referencia.",
                ["dolar", "pesos", "usd", "ars", "moneda", "equivalente", "pactar", "cobrada", "comercial"],
                [MonedaVer, VentasVer],
                [MonedaIndex, VentaCreate, VentaEdit],
                Carpeta + "_TresMonedas.cshtml",
                "moneda-pactar-venta",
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
                ["docs/dolarizacion/permisos-y-configuracion.md", "Services/Moneda/DolarCotizacionService.cs", "Services/Moneda/DolarReglas.cs"],
                OtrosRecorridos: ["moneda-actualizar", "moneda-cargar-a-mano", "moneda-quitar-manual", "moneda-revisar-valor"]),
            new("automatica-y-vuelto", Clave, "Actualización automática y vuelto en dólares",
                "Fuente, frecuencia y vigencia de la actualización automática, y el tope del vuelto al recibir dólares billete.",
                ["automatica", "frecuencia", "vigencia", "fuente", "dolarapi", "bluelytics", "vuelto", "billete", "tope"],
                [MonedaVer, MonedaActualizar, MonedaConfigurar],
                [MonedaIndex],
                Carpeta + "_AutomaticaYVuelto.cshtml",
                "moneda-automatica",
                [],
                ["docs/dolarizacion/permisos-y-configuracion.md", "Services/Moneda/VueltoDolares.cs", "Services/Moneda/ConversionPrecios.cs"],
                OtrosRecorridos: ["moneda-vuelto"]),
            // Desde la etapa 3: las tres tareas que la matriz tenía en «Parcial» (sección 11). Desde la decisión del 2026-12-30 cada función
            // tiene su recorrido: los que cambian todos los precios juntos llegan hasta el botón final y no lo tocan.
            new("historial-del-dolar", Clave, "Ver el historial del dólar y las consultas a la fuente",
                "Cada cotización registrada con su origen, y qué respondió la fuente en cada consulta.",
                ["historial", "cotizaciones anteriores", "columnas", "oficial", "blue", "origen", "consultas", "fuente", "fallo",
                 "no aceptado", "sin cambios"],
                [MonedaVer],
                [MonedaIndex],
                Carpeta + "_HistorialDelDolar.cshtml",
                "moneda-ver-historial",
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
                "moneda-pasar-a-dolares",
                [],
                ["Views/ConfiguracionMoneda/_DolarPrecios.cshtml", "Views/ConversionMoneda/VistaPrevia_tw.cshtml",
                 "Views/ConversionMoneda/Recuperar_tw.cshtml", "Services/Moneda/ConversionMonetariaService.cs (VerificarPrecondicionesAsync)",
                 "Controllers/ConversionMonedaController.cs"],
                OtrosRecorridos: ["moneda-volver-a-pesos", "moneda-recuperar"]),
            new("cuando-cambia-el-dolar", Clave, "Qué pasa con los precios cuando cambia el dólar",
                "Elegir si los precios se actualizan solos o después de revisarlos, actualizarlos al dólar de hoy y ver los cambios que se hicieron.",
                ["cambia el dolar", "actualizar precios", "revaluar", "revaluacion", "automatico", "solos", "revisar importes", "dolar de hoy",
                 "cambios de precios", "ver importes"],
                [MonedaRevaluar, MonedaConfigurar],
                [MonedaIndex, VistaPrevia, DetalleConversion],
                Carpeta + "_CuandoCambiaElDolar.cshtml",
                "moneda-cuando-cambia",
                [],
                ["Views/ConfiguracionMoneda/_DolarPrecios.cshtml (dolar-aplicacion)", "Views/ConfiguracionMoneda/_CapacidadAuditoria.cshtml",
                 "Views/ConversionMoneda/Detalle_tw.cshtml",
                 "Services/Moneda/ConversionMonetariaService.cs (RevaluarSiCorrespondeAsync, GuardarModoRevaluacionAsync)"],
                OtrosRecorridos: ["moneda-actualizar-precios", "moneda-ver-cambios-precios"])
        ];
    }
}
