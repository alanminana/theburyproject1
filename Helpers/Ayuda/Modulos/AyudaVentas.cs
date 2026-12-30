namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías y recorridos de Ventas, Cotizaciones y Devoluciones (las tres pestañas del módulo Ventas). <see cref="CatalogoAyuda"/> los junta
    /// con los demás módulos. Matriz y motivos de cada tarea sin recorrido: <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>.
    /// </summary>
    internal static class AyudaVentas
    {
        public const string Clave = "ventas";

        private static readonly PermisoAyuda VentasVer = new("ventas", "view");
        private static readonly PermisoAyuda VentasCrear = new("ventas", "create");
        private static readonly PermisoAyuda VentasEditar = new("ventas", "update");
        private static readonly PermisoAyuda VentasBorradores = new("ventas", "editdraft");
        /// <summary>Modificar una venta o, si no, editar borradores: cualquiera de los dos abre una venta guardada (Venta/Edit).</summary>
        private static readonly PermisoAyuda VentasEditarOBorradores = new("ventas", "update", "editdraft");
        private static readonly PermisoAyuda VentasConfirmar = new("ventas", "confirm");
        private static readonly PermisoAyuda VentasFacturar = new("ventas", "invoice");
        private static readonly PermisoAyuda VentasAutorizar = new("ventas", "authorize");
        private static readonly PermisoAyuda VentasRechazar = new("ventas", "reject");
        private static readonly PermisoAyuda VentasCancelar = new("ventas", "cancel");
        private static readonly PermisoAyuda CreditosConfigurar = new("creditos", "configure");
        private static readonly PermisoAyuda CajaDolares = new("caja", "dolares");
        private static readonly PermisoAyuda CotizacionesVer = new("cotizaciones", "view");
        private static readonly PermisoAyuda CotizacionesCrear = new("cotizaciones", "create");
        private static readonly PermisoAyuda CotizacionesCancelar = new("cotizaciones", "cancel");
        private static readonly PermisoAyuda DevolucionesVer = new("devoluciones", "view");
        private static readonly PermisoAyuda DevolucionesCrear = new("devoluciones", "create");
        private static readonly PermisoAyuda DevolucionesAprobar = new("devoluciones", "approve");
        private static readonly PermisoAyuda DevolucionesCompletar = new("devoluciones", "complete");
        private static readonly PermisoAyuda DevolucionesRechazar = new("devoluciones", "reject");
        private static readonly PermisoAyuda NotasCreditoVer = new("notascredito", "view");
        private static readonly PermisoAyuda NotasCreditoVincular = new("notascredito", "linkfiscal");
        private static readonly PermisoAyuda CotizacionesConvertir = new("cotizaciones", "convert");
        private static readonly PermisoAyuda DocumentosGenerar = new("documentos", "generate");
        private static readonly PermisoAyuda RmasCrear = new("rmas", "create");
        private static readonly PermisoAyuda CajaAbrir = new("caja", "open");
        private static readonly PermisoAyuda CajaCrear = new("caja", "create");

        private static readonly PantallaAyuda VentaIndex = new("Venta", "Index");
        private static readonly PantallaAyuda VentaCreate = new("Venta", "Create");
        private static readonly PantallaAyuda VentaEdit = new("Venta", "Edit");
        private static readonly PantallaAyuda VentaDetails = new("Venta", "Details");
        private static readonly PantallaAyuda VentaConfirmacion = new("Venta", "Confirmacion");
        private static readonly PantallaAyuda VentaFacturar = new("Venta", "Facturar");
        private static readonly PantallaAyuda CreditoConfigurar = new("Credito", "ConfigurarVenta");
        private static readonly PantallaAyuda DolaresRecibir = new("CajaDolares", "Recibir");
        private static readonly PantallaAyuda CotizacionIndex = new("Cotizacion", "Index");
        private static readonly PantallaAyuda CotizacionListado = new("Cotizacion", "Listado");
        private static readonly PantallaAyuda CotizacionDetalles = new("Cotizacion", "Detalles");
        private static readonly PantallaAyuda DevolucionIndex = new("Devolucion", "Index");
        private static readonly PantallaAyuda DevolucionDetalles = new("Devolucion", "Detalles");
        private static readonly PantallaAyuda NotasCredito = new("Devolucion", "NotasCredito");
        private static readonly PantallaAyuda CajaAbrirPantalla = new("Caja", "Abrir");
        private static readonly PantallaAyuda CajaCrearPantalla = new("Caja", "Create");

        private const string Cotizador = "Views/Cotizacion/_CotizadorForm.cshtml";
        private const string VentaListado = "Views/Venta/Index_tw.cshtml";
        private const string VentaResultados = "Views/Venta/_VentasResultados.cshtml";
        private const string VentaFila = "Views/Venta/_VentaFila.cshtml";
        private const string VentaDetalle = "Views/Venta/Details_tw.cshtml";
        private const string VentaDecision = "Views/Venta/_VentaDecisionModal.cshtml";
        private const string VentaWizard = "Views/Venta/_VentaWizardForm.cshtml";
        private const string CotizacionListadoVista = "Views/Cotizacion/Listado_tw.cshtml";
        private const string CotizacionResultados = "Views/Cotizacion/_CotizacionesResultados.cshtml";
        private const string CotizacionDetalle = "Views/Cotizacion/Detalles_tw.cshtml";
        private const string DevolucionListado = "Views/Devolucion/Index.cshtml";
        private const string DevolucionResultados = "Views/Devolucion/_DevolucionesResultados.cshtml";
        private const string DevolucionDetalle = "Views/Devolucion/Detalles.cshtml";
        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"{nombre}\"]";

        public static readonly ModuloAyuda Modulo = new(Clave, "Ventas", "point_of_sale",
            "Cómo preparar una venta, cobrarla y facturarla, guardar cotizaciones y registrar devoluciones.");

        // Pasos comunes de los recorridos que empiezan en un listado y siguen en una venta, una cotización o una devolución concreta: el
        // centro de ayuda abre la pantalla sin id (AyudaCatalogoTests), así que se busca la fila y se abre con «Ver».
        private static PasoRecorrido BuscarVenta(string texto) => new("#venta-buscar", "Buscá la venta", texto, AccionPaso.Completar);

        private static PasoRecorrido AbrirVenta(string texto) => new(Ancla("venta-ver"), "Abrí la venta", texto, AccionPaso.Tocar);

        private static PasoRecorrido MasAccionesVenta(bool opcional = false) =>
            new(Ancla("venta-mas-acciones"), "Más acciones", "Tocá «Más acciones».", AccionPaso.Tocar, Opcional: opcional, Pantalla: VentaDetails);

        private static PasoRecorrido PorConfirmar(string texto) =>
            new(Ancla("venta-por-confirmar"), "Las ventas por confirmar", texto, AccionPaso.Tocar, Navega: true);

        private static PasoRecorrido BuscarCotizacion() =>
            new("#cotizaciones-buscar", "Buscá la cotización", "Escribí el número o el cliente. La lista cambia mientras escribís.", AccionPaso.Completar);

        private static PasoRecorrido AbrirCotizacion() =>
            new(Ancla("cotizacion-ver"), "Abrí la cotización", "Tocá «Ver» en la cotización.", AccionPaso.Tocar);

        private static PasoRecorrido MasAccionesCotizacion() =>
            new(Ancla("cotizacion-mas-acciones"), "Más acciones", "Tocá «Más acciones».", AccionPaso.Tocar, Pantalla: CotizacionDetalles);

        private static PasoRecorrido BuscarDevolucion(string texto) => new("#devoluciones-buscar", "Buscá la devolución", texto, AccionPaso.Completar);

        private static PasoRecorrido AbrirDevolucion(string texto) => new(Ancla("devolucion-ver"), "Abrí la devolución", texto, AccionPaso.Tocar);

        private static PasoRecorrido MasAccionesDevolucion(bool opcional = false) =>
            new(Ancla("devolucion-mas-acciones"), "Más acciones", "Tocá «Más acciones».", AccionPaso.Tocar, Opcional: opcional, Pantalla: DevolucionDetalles);

        private const string BuscarVentaTexto = "Escribí el número de venta, el cliente o el documento. La lista cambia mientras escribís.";
        // Después de un filtro rápido: el primer paso de la página nueva tiene que estar siempre (el motor espera el que falta sin globo previo).
        private const string BuscarEnFiltroTexto = "Si hay muchas, escribí el número de venta o el cliente. La lista cambia mientras escribís.";
        private const string BuscarDevolucionTexto = "Escribí el número de la devolución, la venta o el cliente. La lista cambia mientras escribís.";

        // Cada función de la sección 3 de la matriz tiene el suyo (decisión del propietario, 2026-12-30). Lo que no se deshace (cobrar,
        // facturar, anular, cancelar, rechazar, aprobar) termina en su botón sin tocarlo. «Cobrar ahora», «Seguir con el crédito» y «Elegir las
        // cuotas» guardan la venta antes de abrir lo que sigue: por eso esos recorridos terminan en ese botón.
        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            // ── Ventas ──
            // Era el recorrido de pantalla de Nueva venta; desde la etapa 3 acompaña la tarea con las mismas anclas del cotizador y termina
            // en los botones de la barra, sin tocarlos. Una pantalla tiene un solo recorrido (AyudaCatalogoTests).
            new("venta-asistente", "Hacer una venta", Introduccion, VentaCreate, [VentasVer, VentasCrear],
                ["Views/Venta/Create_tw.cshtml", Cotizador],
                [
                    new(Ancla("cotizar-productos"), "Productos",
                        "Buscá el producto por nombre, código o ID y elegilo de la lista. Después ajustá la cantidad.", AccionPaso.Completar),
                    new(Ancla("cotizar-cliente"), "Cliente",
                        "Buscá al cliente por nombre, DNI o CUIT. Si no está registrado, abrí «El cliente no está registrado» y cargá sus datos.",
                        AccionPaso.Completar),
                    new(Ancla("cotizar-entrega"), "Entrega",
                        "Elegí «Retira en el local» o «Envío a domicilio». El envío pide quién recibe y el domicilio, y se suma al total.",
                        AccionPaso.Completar),
                    new(Ancla("comparar-pagos"), "Forma de pago",
                        "Cada forma de pago muestra cuánto se paga. Tocá «Elegir» en la que prefiera el cliente.", AccionPaso.Completar),
                    new("#cotizacion-totales-bar", "Total a cobrar",
                        "El total con la forma de pago elegida, con el envío y los recargos incluidos. Se calcula solo."),
                    new(Ancla("cotizar-acciones"), "Cobrar o completar después",
                        "«Cobrar ahora» abre «Revisá antes de cobrar». «Completar después» guarda la venta sin cobrar; si no cobrás vos, se llama «Guardar y continuar». El recorrido termina acá: elegís vos.")
                ],
                // Sin los tres de cotizaciones, Nueva venta es el formulario por pasos, que no tiene estas anclas.
                PermisosTarea: [CotizacionesVer, CotizacionesCrear, CotizacionesConvertir],
                Requisito: new("una caja abierta", "venta-abrir-caja")),
            new("venta-cobrar", "Cobrar una venta en el momento", Introduccion, VentaCreate, [VentasVer, VentasCrear],
                ["Views/Venta/Create_tw.cshtml", Cotizador],
                [
                    new(Ancla("cotizar-productos"), "Productos",
                        "Buscá el producto por nombre, código o ID, elegilo y ajustá la cantidad.", AccionPaso.Completar),
                    new(Ancla("cotizar-cliente"), "Cliente",
                        "Buscá al cliente por nombre, DNI o CUIT, o abrí «El cliente no está registrado» y cargá sus datos.", AccionPaso.Completar),
                    new(Ancla("comparar-pagos"), "Forma de pago", "Tocá «Elegir» en la forma de pago con que paga el cliente.", AccionPaso.Completar),
                    new("[data-puede-facturar-bloque]", "Factura",
                        "Si hay que facturar, marcá «Facturar al cobrar» y completá los datos de la factura.", AccionPaso.Completar, Opcional: true),
                    new("#cotizacion-totales-bar", "Total a cobrar", "Lo que paga el cliente con la forma de pago elegida. Se calcula solo."),
                    new(Ancla("cotizar-acciones"), "Cobrar",
                        "Tocá «Cobrar ahora»: la venta se guarda, se revisa que se pueda cobrar y se abre «Revisá antes de cobrar» con el resumen. Ahí tocás «Confirmar y cobrar» (o «Cobrar y facturar»). El recorrido termina acá: cobrás vos.")
                ],
                // El cotizador y «Cobrar ahora» exigen además los tres permisos de Cotizaciones (Create_tw y _CotizadorForm).
                PermisosTarea: [VentasConfirmar, CotizacionesVer, CotizacionesCrear, CotizacionesConvertir],
                Requisito: new("una caja abierta a tu nombre", "venta-abrir-caja")),
            new("venta-completar", "Completar una venta guardada", Introduccion, VentaIndex, [VentasVer],
                ["Views/Venta/Index_tw.cshtml", "Views/Venta/_VentasResultados.cshtml", "Views/Venta/_VentaFila.cshtml", "Views/Venta/Details_tw.cshtml",
                 "Views/Venta/_VentaWizardForm.cshtml"],
                [
                    new(Ancla("venta-por-confirmar"), "Las ventas por confirmar",
                        "Tocá «Por confirmar»: son las ventas guardadas que todavía no se cobraron.", AccionPaso.Tocar, Navega: true),
                    BuscarVenta(BuscarEnFiltroTexto),
                    new(Ancla("venta-ver"), "Abrí la venta",
                        "Tocá «Ver» en la venta que querés completar.", AccionPaso.Tocar),
                    new(Ancla("venta-completar"), "Completar venta",
                        "Tocá «Completar venta». Si no aparece, la venta no se puede cambiar o te falta el turno de caja.",
                        AccionPaso.Tocar, Pantalla: VentaDetails),
                    new(Ancla("venta-pasos"), "Los cuatro pasos",
                        "La venta abre en el primer paso que falta. Completalo y seguí con «Continuar». Tocá un paso de arriba para ir a otro.",
                        AccionPaso.Completar, Pantalla: VentaEdit),
                    new(Ancla("venta-botones"), "Guardar o cobrar",
                        "En el último paso aparecen «Confirmar y cobrar» y «Guardar sin confirmar». Si no cobrás vos, el botón es «Guardar cambios». El recorrido termina acá: guardás vos.",
                        Pantalla: VentaEdit)
                ],
                PermisosTarea: [VentasEditarOBorradores],
                Requisito: new("una venta «Por confirmar»", "venta-asistente")),
            // Quien cobra sin poder editar la venta (el cajero) la confirma en «Confirmar la venta»; quien la edita, en el último paso de
            // «Completar venta» (venta-completar).
            new("venta-confirmar", "Confirmar y cobrar una venta", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, VentaResultados, VentaFila, VentaDetalle, "Views/Venta/Confirmacion_tw.cshtml"],
                [
                    PorConfirmar("Tocá «Por confirmar»: son las ventas guardadas que todavía no se cobraron."),
                    BuscarVenta(BuscarEnFiltroTexto),
                    AbrirVenta("Tocá «Ver» en la venta que vas a cobrar."),
                    new("#btn-ir-confirmacion", "Confirmar y cobrar",
                        "Tocá «Confirmar y cobrar». Si en su lugar ves «Completar venta», la venta se cobra en el último paso de «Completar venta».",
                        AccionPaso.Tocar, Pantalla: VentaDetails),
                    new(Ancla("venta-confirmacion-cobro"), "Cobro",
                        "Revisá la forma de pago y, si aparece, con qué moneda paga. Para facturar, elegí el «Tipo de factura».",
                        AccionPaso.Completar, Pantalla: VentaConfirmacion),
                    new(Ancla("venta-confirmacion-botones"), "Confirmar",
                        "«Confirmar, cobrar y facturar» cobra y emite la factura. Si no facturás ahora, el otro botón cobra y la factura queda para después. En un crédito, el botón es «Confirmar y generar cuotas». El recorrido termina acá: confirmás vos.",
                        Pantalla: VentaConfirmacion)
                ],
                PermisosTarea: [VentasConfirmar],
                Requisito: new("una venta «Por confirmar»", "venta-asistente")),
            new("venta-facturar", "Facturar una venta cobrada", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, VentaFila, VentaDetalle],
                [
                    BuscarVenta(BuscarVentaTexto),
                    AbrirVenta("Tocá «Ver» en la venta que vas a facturar."),
                    new(Ancla("venta-facturar"), "Facturar",
                        "Tocá «Facturar». Aparece en las ventas cobradas que todavía no tienen factura.", AccionPaso.Tocar, Pantalla: VentaDetails),
                    new(Ancla("venta-factura-datos"), "Datos de la factura",
                        "Elegí el «Tipo de factura» y revisá la «Fecha de la factura». El «Punto de venta (opcional)» se puede dejar vacío.",
                        AccionPaso.Completar, Pantalla: VentaDetails),
                    new(Ancla("venta-emitir-factura"), "Emitir",
                        "Tocá «Emitir factura». Una factura emitida se corrige anulándola. El recorrido termina acá: facturás vos.", Pantalla: VentaDetails)
                ],
                PermisosTarea: [VentasFacturar],
                Requisito: new("una venta Confirmada que todavía no tiene factura", "venta-cobrar")),
            new("venta-imprimir-factura", "Imprimir la factura de una venta", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, VentaFila, VentaDetalle],
                [
                    BuscarVenta(BuscarVentaTexto),
                    AbrirVenta("Tocá «Ver» en la venta facturada."),
                    new(Ancla("venta-imprimir-factura"), "Imprimir factura",
                        "Tocá «Imprimir factura»: la factura se abre en otra pestaña, lista para imprimir. El recorrido termina acá.", Pantalla: VentaDetails)
                ],
                Requisito: new("una venta Facturada", "venta-facturar")),
            new("venta-imprimir-detalle", "Imprimir el detalle de una venta", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, VentaFila, VentaDetalle],
                [
                    BuscarVenta(BuscarVentaTexto),
                    AbrirVenta("Tocá «Ver» en la venta."),
                    MasAccionesVenta(opcional: true),
                    new("[data-action=\"print\"]", "Imprimir este detalle",
                        "Tocá «Imprimir este detalle»: se abre la ventana del navegador para imprimir la venta. El recorrido termina acá.",
                        Pantalla: VentaDetails)
                ],
                Requisito: new("al menos una venta", "venta-asistente")),
            new("venta-buscar", "Buscar una venta", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, VentaResultados, VentaFila],
                [
                    BuscarVenta(BuscarVentaTexto),
                    new(Ancla("venta-ver"), "Abrir una venta",
                        "«Ver» abre el detalle de la venta. «Más» tiene lo que se hace sin abrirla, como devolver productos.", Opcional: true),
                    new(Ancla("venta-mas-filtros"), "Más filtros", "Tocá «Más filtros».", AccionPaso.Tocar),
                    new("#ventas-filtros", "Los filtros",
                        "Elegí las fechas, el estado, la forma de pago o la autorización. Se aplican al tocar «Aplicar filtros», cuando termine el recorrido.",
                        AccionPaso.Completar),
                    new(Ancla("venta-filtros-rapidos"), "Filtros rápidos",
                        "«Todas», «Por autorizar», «Por confirmar» y «Por entregar» muestran cada grupo, con cuántas ventas tiene. El recorrido termina acá.")
                ]),
            new("venta-autorizar", "Autorizar una venta", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, VentaResultados, VentaFila, VentaDetalle, VentaDecision],
                [
                    new(Ancla("venta-por-autorizar"), "Las ventas por autorizar",
                        "Tocá «Por autorizar»: son las ventas que esperan que alguien las autorice.", AccionPaso.Tocar, Navega: true),
                    BuscarVenta(BuscarEnFiltroTexto),
                    AbrirVenta("Tocá «Ver» en la venta."),
                    new(Ancla("venta-autorizar"), "Autorizar",
                        "Arriba están los motivos por los que pide autorización. Tocá «Autorizar».", AccionPaso.Tocar, Pantalla: VentaDetails),
                    new(Ancla("venta-decision-motivo"), "Por qué la autorizás",
                        "Escribí el motivo. La autorización queda registrada a tu nombre.", AccionPaso.Completar, Pantalla: VentaDetails),
                    new(Ancla("venta-decision-confirmar"), "Autorizar",
                        "Tocá «Autorizar». El recorrido termina acá: autorizás vos.", Pantalla: VentaDetails)
                ],
                PermisosTarea: [VentasAutorizar],
                Requisito: new("una venta que diga «Falta autorizar»")),
            new("venta-rechazar", "Rechazar una venta", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, VentaResultados, VentaFila, VentaDetalle, VentaDecision],
                [
                    new(Ancla("venta-por-autorizar"), "Las ventas por autorizar",
                        "Tocá «Por autorizar»: son las ventas que esperan que alguien las autorice.", AccionPaso.Tocar, Navega: true),
                    BuscarVenta(BuscarEnFiltroTexto),
                    AbrirVenta("Tocá «Ver» en la venta."),
                    new(Ancla("venta-rechazar"), "Rechazar", "Tocá «Rechazar».", AccionPaso.Tocar, Pantalla: VentaDetails),
                    new(Ancla("venta-decision-motivo"), "Por qué la rechazás",
                        "Escribí el motivo. Quien cargó la venta lo va a leer en el detalle.", AccionPaso.Completar, Pantalla: VentaDetails),
                    new(Ancla("venta-decision-confirmar"), "Rechazar",
                        "Tocá «Rechazar». La venta queda «No autorizada» y no se puede deshacer. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: VentaDetails)
                ],
                PermisosTarea: [VentasRechazar],
                Requisito: new("una venta que diga «Falta autorizar»")),
            new("venta-credito", "Vender con crédito personal", Introduccion, VentaCreate, [VentasVer, VentasCrear],
                ["Views/Venta/Create_tw.cshtml", Cotizador],
                [
                    new(Ancla("cotizar-productos"), "Productos",
                        "Buscá el producto por nombre, código o ID, elegilo y ajustá la cantidad.", AccionPaso.Completar),
                    new(Ancla("cotizar-cliente"), "Cliente",
                        "Buscá al cliente por nombre, DNI o CUIT. Para un crédito personal tiene que estar registrado.", AccionPaso.Completar),
                    new(Ancla("comparar-pagos"), "Crédito personal",
                        "En «Crédito personal», mirá las cuotas y tocá «Elegir».", AccionPaso.Completar),
                    new(Ancla("cotizar-acciones"), "Seguir con el crédito",
                        "Tocá «Seguir con el crédito»: se abre «Venta con crédito personal». Elegí el «Vencimiento de la primera cuota», tocá «Generar contrato» (la venta queda guardada) y, con el contrato listo, «Confirmar venta». El recorrido termina acá: seguís vos.")
                ],
                PermisosTarea: [CreditosConfigurar, CotizacionesVer, CotizacionesCrear, CotizacionesConvertir],
                Requisito: new("una caja abierta", "venta-abrir-caja")),
            new("venta-credito-cuotas", "Elegir las cuotas al completar una venta", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, VentaResultados, VentaFila, VentaDetalle, VentaWizard],
                [
                    PorConfirmar("Tocá «Por confirmar»: son las ventas guardadas que todavía no se cobraron."),
                    BuscarVenta(BuscarEnFiltroTexto),
                    AbrirVenta("Tocá «Ver» en la venta."),
                    new(Ancla("venta-completar"), "Completar venta", "Tocá «Completar venta».", AccionPaso.Tocar, Pantalla: VentaDetails),
                    new(Ancla("venta-pasos"), "Forma de pago", "Tocá «Forma de pago» en los pasos de arriba.", AccionPaso.Tocar, Pantalla: VentaEdit),
                    new("#select-tipo-pago", "¿Cómo paga?", "Elegí «Crédito personal».", AccionPaso.Completar, Pantalla: VentaEdit),
                    // El bloque y no el botón: en una venta hecha desde el cotizador con crédito, las cuotas ya están y «Elegir las cuotas» no aparece.
                    new("#panel-configuracion-credito", "Las cuotas",
                        "Si ves «Elegir las cuotas», tocalo: la venta se guarda y aparecen la «Cantidad de cuotas», el «Anticipo» y la «Primera fecha de vencimiento». Si ya están, completalas acá. Después tocás «Guardar las cuotas» y «Generar contrato de venta». El recorrido termina acá: seguís vos.",
                        Pantalla: VentaEdit)
                ],
                PermisosTarea: [CreditosConfigurar],
                Requisito: new("una venta «Por confirmar»", "venta-asistente")),
            new("venta-envio", "Cambiar el estado de un envío", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, VentaResultados, VentaFila, VentaDetalle],
                [
                    new(Ancla("venta-por-entregar"), "Las ventas por entregar",
                        "Tocá «Por entregar»: son las ventas con envío que todavía no se entregaron.", AccionPaso.Tocar, Navega: true),
                    BuscarVenta(BuscarEnFiltroTexto),
                    AbrirVenta("Tocá «Ver» en la venta."),
                    MasAccionesVenta(),
                    new(Ancla("venta-cambiar-envio"), "Cambiar estado del envío", "Tocá «Cambiar estado del envío».", AccionPaso.Tocar,
                        Pantalla: VentaDetails),
                    new("#envio-nuevo-estado", "Nuevo estado",
                        "Elegí el estado. «Reprogramado» pide la «Nueva fecha de entrega», y «Entrega fallida», por qué no se pudo entregar.",
                        AccionPaso.Completar, Pantalla: VentaDetails),
                    new(Ancla("venta-envio-guardar"), "Guardar", "Tocá «Guardar estado». El recorrido termina acá: guardás vos.", Pantalla: VentaDetails)
                ],
                PermisosTarea: [VentasEditar],
                Requisito: new("una venta con envío a domicilio que todavía no se entregó", "venta-asistente")),
            new("venta-entregas-cerradas", "Ver las entregas cerradas", Introduccion, VentaIndex, [VentasVer],
                [VentaResultados, "Views/Venta/_EntregasCerradas.cshtml"],
                [
                    new(Ancla("venta-por-entregar"), "Las ventas por entregar", "Tocá «Por entregar».", AccionPaso.Tocar, Navega: true),
                    new("#envios-historial", "Entregas cerradas",
                        "Abajo, tocá «Entregas cerradas»: los envíos del mes que ya terminaron, con su venta y su cliente.", AccionPaso.Tocar),
                    new("#form-envios-mes", "El mes",
                        "Elegí otro mes: se muestra al tocar «Ver mes», cuando termine el recorrido. Cada venta se abre tocando su número. El recorrido termina acá.",
                        AccionPaso.Completar)
                ]),
            // Recibir dólares billete y completar un cobro en dólares envían un formulario (CajaDolares/Declarar) antes de abrir «Recibir»:
            // los recorridos terminan en ese botón. La pantalla «Recibir» se abre solo con una venta o una cuota (sin id responde 400).
            new("venta-recibir-dolares", "Registrar los dólares billete de una venta", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, VentaFila, VentaDetalle],
                [
                    BuscarVenta("Escribí el número de venta, el cliente o el documento. Tiene que ser una venta en pesos cobrada en efectivo."),
                    AbrirVenta("Tocá «Ver» en la venta."),
                    MasAccionesVenta(),
                    new(Ancla("venta-recibir-dolares"), "Dólares billete",
                        "Tocá «Recibir dólares billete»: se abre la pantalla para anotar cuántos dólares entregó el cliente y el vuelto en pesos. El recorrido termina acá: lo registrás vos.",
                        Pantalla: VentaDetails)
                ],
                PermisosTarea: [CajaDolares],
                Requisito: new("una venta en pesos cobrada en efectivo", "venta-cobrar")),
            new("venta-completar-cobro-dolares", "Completar un cobro en dólares pendiente", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, VentaFila, VentaDetalle],
                [
                    BuscarVenta(BuscarVentaTexto),
                    AbrirVenta("Tocá «Ver» en la venta."),
                    new(Ancla("venta-completar-cobro-dolares"), "Cobro en dólares sin terminar",
                        "Tocá «Completar cobro en dólares»: se abre la pantalla para anotar los dólares o, si al final pagó en pesos, «Se cobró en pesos: descartar». Hasta resolverlo no se puede cerrar la caja. El recorrido termina acá.",
                        Pantalla: VentaDetails)
                ],
                PermisosTarea: [CajaDolares],
                Requisito: new("una venta con un cobro en dólares sin terminar", "venta-recibir-dolares")),
            new("venta-anular-factura", "Anular la factura de una venta", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, VentaFila, VentaDetalle],
                [
                    BuscarVenta(BuscarVentaTexto),
                    AbrirVenta("Tocá «Ver» en la venta facturada."),
                    MasAccionesVenta(),
                    new(Ancla("venta-anular-factura"), "Anular factura", "Tocá «Anular factura».", AccionPaso.Tocar, Pantalla: VentaDetails),
                    new("#anular-factura-motivo", "Por qué se anula",
                        "Escribí el motivo. La venta no se cancela: vuelve a quedar confirmada y después podés facturarla de nuevo o cancelarla.",
                        AccionPaso.Completar, Pantalla: VentaDetails),
                    new(Ancla("venta-anular-confirmar"), "Anular",
                        "Tocá «Anular factura». No se puede deshacer. El recorrido termina acá: lo confirmás vos.", Pantalla: VentaDetails)
                ],
                PermisosTarea: [VentasFacturar],
                Requisito: new("una venta Facturada", "venta-facturar")),
            new("venta-cancelar", "Cancelar una venta", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, VentaFila, VentaDetalle, VentaDecision],
                [
                    BuscarVenta(BuscarVentaTexto),
                    AbrirVenta("Tocá «Ver» en la venta."),
                    MasAccionesVenta(),
                    new(Ancla("venta-cancelar"), "Cancelar venta",
                        "Tocá «Cancelar venta». Si la venta tiene factura, primero hay que anularla.", AccionPaso.Tocar, Pantalla: VentaDetails),
                    new(Ancla("venta-decision-motivo"), "Por qué se cancela",
                        "Escribí el motivo y marcá «Confirmo que quiero cancelar esta venta».", AccionPaso.Completar, Pantalla: VentaDetails),
                    new(Ancla("venta-decision-confirmar"), "Cancelar",
                        "Tocá «Cancelar venta». Es definitivo: si la venta estaba confirmada, los productos vuelven al stock. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: VentaDetails)
                ],
                PermisosTarea: [VentasCancelar],
                Requisito: new("una venta sin factura", "venta-asistente")),
            // El aviso de caja de Ventas aparece solo sin turno propio; los pasos siguientes son los de Cajas.
            new("venta-abrir-caja", "Abrir la caja desde Ventas", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, "Views/Venta/_CajaRequeridaAviso.cshtml", "Views/Caja/Abrir_tw.cshtml"],
                [
                    new(Ancla("venta-nueva"), "Hace falta un turno de caja",
                        "Para cargar y cobrar ventas hace falta tu turno de caja. Sin turno, arriba de la lista aparece un aviso con lo que podés hacer."),
                    new("#btn-abrir-caja", "Abrí la caja",
                        "El aviso dice «Abrí una caja para vender». Tocá «Abrir caja».", AccionPaso.Tocar),
                    new(Ancla("caja-abrir-caja"), "La caja", "Elegí la caja que vas a usar.", AccionPaso.Completar, Pantalla: CajaAbrirPantalla),
                    new(Ancla("caja-abrir-fondo"), "Fondo inicial",
                        "Contá el efectivo de la caja y escribilo en «Fondo inicial».", AccionPaso.Completar, Pantalla: CajaAbrirPantalla),
                    new(Ancla("caja-abrir-acciones"), "Abrir",
                        "Tocá «Abrir caja». Con el turno abierto ya podés vender y cobrar. El recorrido termina acá: abrís vos.", Pantalla: CajaAbrirPantalla)
                ],
                PermisosTarea: [CajaAbrir],
                Requisito: new("al menos una caja creada", "venta-crear-caja")),
            new("venta-crear-caja", "Crear la primera caja desde Ventas", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, "Views/Venta/_CajaRequeridaAviso.cshtml", "Views/Caja/Create_tw.cshtml"],
                [
                    new(Ancla("venta-nueva"), "Hace falta una caja",
                        "Para vender hace falta una caja con su turno abierto. Si todavía no hay ninguna, arriba de la lista aparece el aviso «Todavía no hay cajas»."),
                    new("#btn-crear-caja", "Creá la caja",
                        "Tocá «Crear caja» en el aviso.", AccionPaso.Tocar),
                    new("[data-caja-form-codigo]", "Código", "Escribí un código corto para la caja.", AccionPaso.Completar, Pantalla: CajaCrearPantalla),
                    new("[data-caja-form-nombre]", "Nombre",
                        "Escribí el nombre con que la van a reconocer. Después tocá «Crear caja», al pie. El recorrido termina acá: la creás vos.",
                        AccionPaso.Completar, Pantalla: CajaCrearPantalla)
                ],
                PermisosTarea: [CajaCrear]),

            // ── Cotizaciones ──
            new("cotizacion-guardar", "Guardar una cotización", Introduccion, CotizacionIndex, [CotizacionesVer],
                ["Views/Cotizacion/Index_tw.cshtml", Cotizador],
                [
                    new(Ancla("cotizar-productos"), "Productos",
                        "Buscá el producto por nombre, código o ID y elegilo de la lista. Para guardar hace falta al menos uno.", AccionPaso.Completar),
                    new(Ancla("cotizar-cliente"), "Cliente",
                        "Buscá al cliente por nombre, DNI o CUIT, o abrí «El cliente no está registrado» y escribí su nombre y teléfono.",
                        AccionPaso.Completar),
                    new(Ancla("comparar-pagos"), "Formas de pago",
                        "Cuánto se paga con cada una. Se guardan todas: el cliente elige después."),
                    new("#cotizacion-condiciones", "Vencimiento y notas",
                        "Abrí «Más opciones» para cambiar hasta cuándo vale la cotización y escribir notas. Las notas se imprimen.",
                        AccionPaso.Completar),
                    new(Ancla("cotizar-acciones"), "Guardar",
                        "Tocá «Guardar cotización». Si el cliente ya decidió, «Cobrar ahora» la convierte en venta y la cobra. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [CotizacionesCrear]),
            new("cotizacion-buscar", "Buscar una cotización", Introduccion, CotizacionListado, [CotizacionesVer],
                [CotizacionListadoVista, CotizacionResultados],
                [
                    BuscarCotizacion(),
                    new(Ancla("cotizacion-ver"), "Abrir una cotización",
                        "«Ver» abre la cotización, con sus formas de pago y lo que se puede hacer con ella.", Opcional: true),
                    new(Ancla("cotizacion-mas-filtros"), "Más filtros", "Tocá «Más filtros».", AccionPaso.Tocar),
                    new("#cotizaciones-filtros", "Fechas",
                        "Elegí «Desde» y «Hasta» qué fecha. Se aplican al tocar «Aplicar filtros», cuando termine el recorrido.", AccionPaso.Completar),
                    new(Ancla("cotizacion-filtros-rapidos"), "Filtros rápidos",
                        "«Vigentes», «Por vencer», «Vencidas», «Pasadas a venta» y «Canceladas» muestran cada grupo, con cuántas tiene. El recorrido termina acá.")
                ]),
            new("cotizacion-pasar-a-venta", "Pasar una cotización a venta", Introduccion, CotizacionListado, [CotizacionesVer],
                [CotizacionListadoVista, CotizacionResultados, CotizacionDetalle],
                [
                    BuscarCotizacion(),
                    AbrirCotizacion(),
                    new("#cotizacion-btn-convertir", "Pasar a venta",
                        "Tocá «Pasar a venta». Está en las cotizaciones vigentes. Se revisan los productos y los precios de hoy.", AccionPaso.Tocar,
                        Pantalla: CotizacionDetalles),
                    new("#cotizacion-conversion-contenido", "Qué cambió",
                        "Ves el total cotizado y lo que cambió desde entonces. Si cambió un precio, elegí con cuál seguir; si falta el cliente, buscalo.",
                        AccionPaso.Completar, Pantalla: CotizacionDetalles),
                    new("#cotizacion-btn-confirmar-conversion", "Pasar a venta",
                        "Tocá «Pasar a venta»: se crea la venta y se abre. El recorrido termina acá: lo confirmás vos.", Pantalla: CotizacionDetalles)
                ],
                PermisosTarea: [CotizacionesConvertir],
                Requisito: new("una cotización Vigente", "cotizacion-guardar")),
            new("cotizacion-imprimir", "Imprimir una cotización", Introduccion, CotizacionListado, [CotizacionesVer],
                [CotizacionListadoVista, CotizacionResultados, CotizacionDetalle],
                [
                    BuscarCotizacion(),
                    AbrirCotizacion(),
                    MasAccionesCotizacion(),
                    new(Ancla("cotizacion-imprimir"), "Imprimir",
                        "Tocá «Imprimir»: el presupuesto se abre en otra pestaña, listo para imprimir. El recorrido termina acá.", Pantalla: CotizacionDetalles)
                ],
                Requisito: new("al menos una cotización guardada", "cotizacion-guardar")),
            new("cotizacion-descargar-pdf", "Descargar una cotización en PDF", Introduccion, CotizacionListado, [CotizacionesVer],
                [CotizacionListadoVista, CotizacionResultados, CotizacionDetalle],
                [
                    BuscarCotizacion(),
                    AbrirCotizacion(),
                    MasAccionesCotizacion(),
                    new(Ancla("cotizacion-descargar"), "Descargar PDF",
                        "Tocá «Descargar PDF»: se baja el presupuesto en un archivo, para mandarlo. El recorrido termina acá.", Pantalla: CotizacionDetalles)
                ],
                Requisito: new("al menos una cotización guardada", "cotizacion-guardar")),
            new("cotizacion-numerar", "Emitir el presupuesto numerado", Introduccion, CotizacionListado, [CotizacionesVer],
                [CotizacionListadoVista, CotizacionResultados, CotizacionDetalle],
                [
                    BuscarCotizacion(),
                    AbrirCotizacion(),
                    MasAccionesCotizacion(),
                    new(Ancla("cotizacion-numerar"), "Emitir presupuesto numerado",
                        "Tocá «Emitir presupuesto numerado»: se genera el presupuesto con su número y se abre en otra pestaña. El recorrido termina acá: lo emitís vos.",
                        Pantalla: CotizacionDetalles)
                ],
                PermisosTarea: [DocumentosGenerar],
                Requisito: new("una cotización guardada y una regla de documento para el presupuesto", "cotizacion-guardar")),
            new("cotizacion-cancelar", "Cancelar una cotización", Introduccion, CotizacionListado, [CotizacionesVer],
                [CotizacionListadoVista, CotizacionResultados, CotizacionDetalle],
                [
                    BuscarCotizacion(),
                    AbrirCotizacion(),
                    MasAccionesCotizacion(),
                    new(Ancla("cotizacion-cancelar"), "Cancelar cotización", "Tocá «Cancelar cotización».", AccionPaso.Tocar, Pantalla: CotizacionDetalles),
                    new("#cotizacion-cancelar-motivo", "Motivo de la cancelación",
                        "Escribí por qué se cancela. Queda guardado con la cotización.", AccionPaso.Completar, Pantalla: CotizacionDetalles),
                    new("#cotizacion-cancelar-btn", "Cancelar",
                        "Tocá «Cancelar cotización». Ya no se va a poder pasar a venta. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: CotizacionDetalles)
                ],
                PermisosTarea: [CotizacionesCancelar],
                Requisito: new("una cotización Vigente", "cotizacion-guardar")),

            // ── Devoluciones ──
            new("devolucion-registrar", "Devolver productos de una venta", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, VentaFila, "Views/Shared/_VentaDevolucionModal.cshtml"],
                [
                    BuscarVenta("Escribí el número de venta, el cliente o el documento. La venta tiene que estar confirmada, facturada o entregada, y tener 30 días o menos."),
                    new(Ancla("venta-mas"), "Más", "Tocá «Más» en el renglón de la venta.", AccionPaso.Tocar),
                    new(Ancla("venta-devolver"), "Devolver productos",
                        "Tocá «Devolver productos». Se abre la ventana con los productos de la venta.", AccionPaso.Tocar),
                    new("#devolucion-items-body", "Qué devuelve", "Elegí qué productos devuelve y cuántos.", AccionPaso.Completar),
                    new("#devolucion-tipo-resolucion", "Cómo se resuelve",
                        "Elegí «Nota de crédito», «Reembolso en efectivo», «Cambio por el mismo producto» o «Cambio por otro producto».",
                        AccionPaso.Completar),
                    new("#devolucion-motivo", "Por qué",
                        "Elegí el «Motivo» y contá qué pasó en una o dos frases. Lo lee quien aprueba la devolución.", AccionPaso.Completar),
                    new("#btn-submit-devolucion", "Registrar",
                        "Tocá «Registrar devolución». Después alguien con permiso la aprueba. El recorrido termina acá: la registrás vos.")
                ],
                PermisosTarea: [DevolucionesCrear],
                Requisito: new("una venta cobrada en los últimos 30 días", "venta-cobrar")),
            new("devolucion-nueva", "Empezar una devolución desde Devoluciones", Introduccion, DevolucionIndex, [DevolucionesVer],
                [DevolucionListado],
                [
                    new(Ancla("devolucion-nueva-boton"), "Nueva devolución", "Tocá «Nueva devolución».", AccionPaso.Tocar),
                    new("#devolucion-nueva-buscar", "¿De qué venta es?",
                        "Escribí el número de la venta, el cliente o el documento.", AccionPaso.Completar),
                    new(Ancla("devolucion-nueva-buscar-venta"), "Buscar la venta",
                        "Tocá «Buscar la venta»: se abre Ventas con esa venta. Ahí, en su renglón, tocá «Más» y «Devolver productos». El recorrido termina acá.")
                ],
                PermisosTarea: [DevolucionesCrear]),
            new("devolucion-aprobar", "Aprobar una devolución", Introduccion, DevolucionIndex, [DevolucionesVer],
                [DevolucionListado, DevolucionResultados, DevolucionDetalle],
                [
                    BuscarDevolucion(BuscarDevolucionTexto),
                    AbrirDevolucion("Tocá «Ver» en la devolución que vas a aprobar."),
                    new(Ancla("devolucion-aprobar"), "Aprobar",
                        "Revisá qué devuelve y cómo se resuelve, y tocá «Aprobar». Con una nota de crédito, la nota se genera al aprobar. El recorrido termina acá: aprobás vos.",
                        Pantalla: DevolucionDetalles)
                ],
                PermisosTarea: [DevolucionesAprobar],
                Requisito: new("una devolución «Por aprobar»", "devolucion-registrar")),
            new("devolucion-completar", "Completar una devolución", Introduccion, DevolucionIndex, [DevolucionesVer],
                [DevolucionListado, DevolucionResultados, DevolucionDetalle],
                [
                    BuscarDevolucion(BuscarDevolucionTexto),
                    AbrirDevolucion("Tocá «Ver» en la devolución aprobada."),
                    new(Ancla("devolucion-completar"), "Completar",
                        "Tocá «Completar» cuando entregues el dinero o el producto.", AccionPaso.Tocar, Pantalla: DevolucionDetalles),
                    new(Ancla("devolucion-completar-efectos"), "Qué pasa al completarla",
                        "La ventana dice qué sale de tu caja y qué pasa con cada producto. Si es un cambio por otro producto, elegí cuál se lleva.",
                        AccionPaso.Completar, Pantalla: DevolucionDetalles),
                    new(Ancla("devolucion-completar-confirmar"), "Completar devolución",
                        "Tocá «Completar devolución». No se puede deshacer. El recorrido termina acá: lo confirmás vos.", Pantalla: DevolucionDetalles)
                ],
                PermisosTarea: [DevolucionesCompletar],
                Requisito: new("una devolución aprobada sin completar", "devolucion-aprobar")),
            new("devolucion-reclamo", "Crear un reclamo al proveedor", Introduccion, DevolucionIndex, [DevolucionesVer],
                [DevolucionListado, DevolucionResultados, DevolucionDetalle],
                [
                    BuscarDevolucion(BuscarDevolucionTexto),
                    AbrirDevolucion("Tocá «Ver» en la devolución."),
                    MasAccionesDevolucion(opcional: true),
                    new(Ancla("devolucion-reclamar"), "Crear reclamo al proveedor", "Tocá «Crear reclamo al proveedor».", AccionPaso.Tocar,
                        Pantalla: DevolucionDetalles),
                    new("#rma-proveedor", "Proveedor", "Elegí a qué proveedor le reclamás.", AccionPaso.Completar, Pantalla: DevolucionDetalles),
                    new("#rma-motivo", "Qué se le reclama",
                        "Revisá el texto: viene con lo que contó el cliente. Cambialo si hace falta.", AccionPaso.Completar, Pantalla: DevolucionDetalles),
                    new(Ancla("devolucion-reclamar-confirmar"), "Crear reclamo",
                        "Tocá «Crear reclamo». El recorrido termina acá: lo creás vos.", Pantalla: DevolucionDetalles)
                ],
                PermisosTarea: [RmasCrear],
                Requisito: new("una devolución aprobada sin reclamo al proveedor", "devolucion-aprobar")),
            new("devolucion-vincular-fiscal", "Vincular el comprobante fiscal de una nota de crédito", Introduccion, DevolucionIndex,
                [DevolucionesVer],
                [DevolucionListado, DevolucionResultados, DevolucionDetalle],
                [
                    BuscarDevolucion(BuscarDevolucionTexto),
                    AbrirDevolucion("Tocá «Ver» en la devolución con nota de crédito."),
                    MasAccionesDevolucion(),
                    new(Ancla("devolucion-fiscal"), "Vincular comprobante fiscal", "Tocá «Vincular comprobante fiscal».", AccionPaso.Tocar,
                        Pantalla: DevolucionDetalles),
                    new("#ncf-tipo", "El comprobante",
                        "Copiá los datos de la nota de crédito que emitió el sistema de facturación: «Tipo», «Fecha de emisión», «Punto de venta», «Número», «Importe» y, si lo tiene, el CAE.",
                        AccionPaso.Completar, Pantalla: DevolucionDetalles),
                    new(Ancla("devolucion-fiscal-confirmar"), "Vincular",
                        "Tocá «Vincular comprobante». No cambia ningún importe. El recorrido termina acá: lo vinculás vos.", Pantalla: DevolucionDetalles)
                ],
                PermisosTarea: [NotasCreditoVincular],
                Requisito: new("una devolución aprobada con nota de crédito", "devolucion-aprobar")),
            new("devolucion-rechazar", "Rechazar una devolución", Introduccion, DevolucionIndex, [DevolucionesVer],
                [DevolucionListado, DevolucionResultados, DevolucionDetalle],
                [
                    BuscarDevolucion(BuscarDevolucionTexto),
                    AbrirDevolucion("Tocá «Ver» en la devolución."),
                    MasAccionesDevolucion(opcional: true),
                    new(Ancla("devolucion-rechazar"), "Rechazar devolución", "Tocá «Rechazar devolución».", AccionPaso.Tocar,
                        Pantalla: DevolucionDetalles),
                    new("#devolucion-rechazar-motivo", "Por qué se rechaza", "Escribí el motivo.", AccionPaso.Completar, Pantalla: DevolucionDetalles),
                    new(Ancla("devolucion-rechazar-confirmar"), "Rechazar",
                        "Tocá «Rechazar devolución». No se puede deshacer. El recorrido termina acá: lo confirmás vos.", Pantalla: DevolucionDetalles)
                ],
                PermisosTarea: [DevolucionesRechazar],
                Requisito: new("una devolución «Por aprobar»", "devolucion-registrar")),
            new("devolucion-cancelar", "Cancelar una devolución cargada por error", Introduccion, DevolucionIndex, [DevolucionesVer],
                [DevolucionListado, DevolucionResultados, DevolucionDetalle],
                [
                    BuscarDevolucion(BuscarDevolucionTexto),
                    AbrirDevolucion("Tocá «Ver» en la devolución que se cargó mal."),
                    MasAccionesDevolucion(),
                    new(Ancla("devolucion-cancelar"), "Cancelar por error de carga", "Tocá «Cancelar por error de carga».", AccionPaso.Tocar,
                        Pantalla: DevolucionDetalles),
                    new("#devolucion-cancelar-motivo", "Por qué se cancela", "Escribí el motivo.", AccionPaso.Completar, Pantalla: DevolucionDetalles),
                    new(Ancla("devolucion-cancelar-confirmar"), "Cancelar",
                        "Tocá «Cancelar devolución». No se puede deshacer. El recorrido termina acá: lo confirmás vos.", Pantalla: DevolucionDetalles)
                ],
                PermisosTarea: [DevolucionesRechazar],
                Requisito: new("una devolución «Por aprobar»", "devolucion-registrar")),
            new("devolucion-buscar", "Buscar una devolución", Introduccion, DevolucionIndex, [DevolucionesVer],
                [DevolucionListado, DevolucionResultados],
                [
                    BuscarDevolucion(BuscarDevolucionTexto),
                    new(Ancla("devolucion-ver"), "Abrir una devolución", "«Ver» abre la devolución, con lo que falta hacer.", Opcional: true),
                    new(Ancla("devolucion-mas-filtros"), "Más filtros", "Tocá «Más filtros».", AccionPaso.Tocar),
                    new("#devoluciones-filtros", "Los filtros",
                        "Elegí el «Estado» o «Cómo se resuelve». Se aplican al tocar «Aplicar filtros», cuando termine el recorrido.", AccionPaso.Completar),
                    new(Ancla("devolucion-filtros-rapidos"), "Filtros rápidos",
                        "«Por aprobar» y «Por completar» muestran lo que falta hacer, con cuántas hay. El recorrido termina acá.")
                ]),
            new("devolucion-garantias", "Ver las garantías", Introduccion, DevolucionIndex, [DevolucionesVer],
                [DevolucionListado, DevolucionResultados],
                [
                    new(Ancla("devolucion-garantias"), "Garantías", "Tocá «Garantías».", AccionPaso.Tocar, Navega: true),
                    new("#devoluciones-buscar", "Buscá", "Escribí la garantía, el cliente o el producto.", AccionPaso.Completar),
                    new(Ancla("devolucion-filtros-rapidos"), "Filtros rápidos",
                        "«Por vencer» y «En uso» muestran las garantías de cada grupo. El recorrido termina acá.")
                ]),
            new("devolucion-descargar", "Descargar la planilla de devoluciones", Introduccion, DevolucionIndex, [DevolucionesVer],
                [DevolucionListado, DevolucionResultados],
                [
                    new("#devoluciones-buscar", "Elegí qué bajar",
                        "Buscá o filtrá: la planilla trae lo que muestra la lista.", AccionPaso.Completar),
                    new(Ancla("devolucion-descargar"), "Descargar planilla",
                        "Tocá «Descargar planilla»: se baja la lista en un archivo CSV. Aparece cuando la lista tiene devoluciones. El recorrido termina acá.")
                ],
                Requisito: new("al menos una devolución", "devolucion-registrar")),
            new("notas-credito-consultar", "Ver las notas de crédito de un cliente", Introduccion, DevolucionIndex, [DevolucionesVer],
                [DevolucionListado, DevolucionResultados, DevolucionDetalle, "Views/Devolucion/NotasCredito.cshtml"],
                [
                    BuscarDevolucion("Escribí el cliente: las notas de crédito salen de sus devoluciones."),
                    AbrirDevolucion("Tocá «Ver» en una devolución que se resolvió con nota de crédito."),
                    new("#devolucion-nota-credito", "Nota de crédito",
                        "Tocá «Nota de crédito»: su número, su saldo y cuándo vence.", AccionPaso.Tocar, Pantalla: DevolucionDetalles),
                    new(Ancla("devolucion-ver-notas"), "Todas las del cliente",
                        "Tocá «Ver todas las notas de crédito del cliente».", AccionPaso.Tocar, Pantalla: DevolucionDetalles),
                    new(Ancla("devolucion-notas-anteriores"), "Anteriores",
                        "Las usadas, vencidas o canceladas están en «Anteriores».", Opcional: true, Pantalla: NotasCredito),
                    new(Ancla("devolucion-notas-saldo"), "Con saldo",
                        "Las notas que todavía se pueden usar, con su saldo y su vencimiento. Se usan como forma de pago al completar una venta. El recorrido termina acá.",
                        Pantalla: NotasCredito)
                ],
                PermisosTarea: [NotasCreditoVer],
                Requisito: new("una devolución aprobada con nota de crédito", "devolucion-aprobar")),
            new("notas-credito-usar", "Pagar una venta con una nota de crédito", Introduccion, VentaIndex, [VentasVer],
                [VentaListado, VentaResultados, VentaFila, VentaDetalle, VentaWizard],
                [
                    BuscarVenta("Escribí el número de la venta por confirmar o el cliente que tiene la nota de crédito. La lista cambia mientras escribís."),
                    AbrirVenta("Tocá «Ver» en la venta."),
                    new(Ancla("venta-completar"), "Completar venta", "Tocá «Completar venta».", AccionPaso.Tocar, Pantalla: VentaDetails),
                    new(Ancla("venta-pasos"), "Forma de pago", "Tocá «Forma de pago» en los pasos de arriba.", AccionPaso.Tocar, Pantalla: VentaEdit),
                    new("#select-tipo-pago", "¿Cómo paga?", "Elegí «Nota de crédito».", AccionPaso.Completar, Pantalla: VentaEdit),
                    new("#select-nota-credito", "Nota de crédito del cliente",
                        "Elegí la nota. Tiene que alcanzar para toda la venta: lo que sobre queda a favor del cliente.", AccionPaso.Completar,
                        Pantalla: VentaEdit),
                    new(Ancla("venta-botones"), "Guardar o cobrar",
                        "Seguí con «Continuar» hasta el último paso y ahí guardá o confirmá la venta. El recorrido termina acá: lo hacés vos.",
                        Pantalla: VentaEdit)
                ],
                PermisosTarea: [VentasEditarOBorradores],
                Requisito: new("una venta «Por confirmar» de un cliente con nota de crédito", "venta-asistente"))
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            // ── Ventas ──
            new("hacer-una-venta", Clave, "Hacer una venta",
                "Cargar productos, cliente, entrega y forma de pago; cobrar en el momento o completar la venta después.",
                ["vender", "nueva venta", "asistente", "cliente", "producto", "carrito", "forma de pago", "envio", "domicilio", "cobrar ahora",
                 "completar despues", "revisa antes de cobrar", "abrir caja", "sin caja", "turno"],
                [VentasCrear, VentasEditar, VentasBorradores],
                [VentaCreate, VentaEdit, VentaIndex],
                "~/Views/Ayuda/Guias/Ventas/_HacerUnaVenta.cshtml",
                "venta-asistente",
                [new("ventas/hacer-una-venta/asistente", "Pantalla Nueva venta, con los productos, las formas de pago y el total a cobrar")],
                ["Views/Cotizacion/_CotizadorForm.cshtml", "wwwroot/js/cotizacion-simulador.js (cobrarAhora, completarDespues)",
                 "Views/Venta/_CajaRequeridaAviso.cshtml", "Helpers/VentaMontos.cs", "docs/cierre-final/aceptacion-propietario.md (F-1)"],
                OtrosRecorridos: ["venta-cobrar", "venta-abrir-caja", "venta-crear-caja"]),
            new("completar-una-venta", Clave, "Completar una venta guardada",
                "Terminar una venta que quedó «Por confirmar»: revisar sus cuatro pasos y cobrarla o guardarla.",
                ["completar venta", "por confirmar", "venta guardada", "borrador", "terminar venta", "editar venta", "modificar venta",
                 "cambiaron los precios", "guardar sin confirmar", "salir sin guardar"],
                [VentasEditar, VentasBorradores],
                [VentaIndex, VentaDetails, VentaEdit],
                "~/Views/Ayuda/Guias/Ventas/_CompletarUnaVenta.cshtml",
                "venta-completar",
                [],
                ["Views/Venta/_VentaWizardForm.cshtml", "Views/Venta/_ConfirmacionImportes.cshtml", "Views/Venta/Details_tw.cshtml",
                 "Helpers/VentaAccionesUi.cs", "Controllers/VentaController.cs (Edit)"]),
            new("confirmar-cobrar-facturar", Clave, "Confirmar, cobrar y facturar",
                "Cuándo una venta queda confirmada, quién la cobra, qué turno de caja hace falta y cómo se factura.",
                ["confirmar", "cobrar", "cobro", "caja", "turno", "facturar", "factura", "comprobante", "cajero"],
                [VentasConfirmar, VentasCrear, VentasFacturar],
                [VentaEdit, VentaConfirmacion, VentaDetails],
                "~/Views/Ayuda/Guias/Ventas/_ConfirmarCobrarFacturar.cshtml",
                "venta-confirmar",
                [],
                ["docs/dolarizacion/fase-4-9-venta-comercial-usd.md (Circuito de permisos definitivo)", "docs/numeracion-cotizacion-venta.md",
                 "Views/Venta/Confirmacion_tw.cshtml"]),
            new("facturar-una-venta", Clave, "Facturar una venta cobrada o reimprimir la factura",
                "Emitir la factura de una venta que se cobró sin facturar, imprimirla de nuevo o imprimir el detalle.",
                ["facturar despues", "emitir factura", "factura", "reimprimir", "imprimir factura", "comprobante", "tipo de factura",
                 "punto de venta", "imprimir detalle"],
                [VentasFacturar, VentasVer],
                [VentaDetails, VentaFacturar],
                "~/Views/Ayuda/Guias/Ventas/_FacturarUnaVenta.cshtml",
                "venta-facturar",
                [],
                ["Views/Venta/Details_tw.cshtml (facturar-modal, Más acciones)", "Views/Venta/Facturar_tw.cshtml",
                 "Views/Shared/_FacturaCamposEmision.cshtml", "Helpers/VentaAccionesUi.cs"],
                OtrosRecorridos: ["venta-imprimir-factura", "venta-imprimir-detalle"]),
            new("buscar-ventas", Clave, "Buscar una venta",
                "Encontrar una venta por número, cliente o documento, usar los filtros y abrirla.",
                ["buscar venta", "listado", "ventas", "filtros", "por autorizar", "por confirmar", "por entregar", "entregas cerradas",
                 "columnas", "numero de venta"],
                [VentasVer],
                [VentaIndex],
                "~/Views/Ayuda/Guias/Ventas/_BuscarVentas.cshtml",
                "venta-buscar",
                [],
                ["Views/Venta/Index_tw.cshtml", "Views/Venta/_VentasResultados.cshtml", "Views/Venta/_VentaFila.cshtml",
                 "Views/Venta/_EntregasCerradas.cshtml"]),
            new("autorizar-una-venta", Clave, "Autorizar o rechazar una venta",
                "Revisar por qué una venta pide autorización y autorizarla o rechazarla con un motivo.",
                ["autorizar", "autorizacion", "rechazar", "por autorizar", "no autorizada", "excepcion", "motivo", "aprobar venta"],
                [VentasAutorizar, VentasRechazar],
                [VentaIndex, VentaDetails],
                "~/Views/Ayuda/Guias/Ventas/_AutorizarUnaVenta.cshtml",
                "venta-autorizar",
                [],
                ["Views/Venta/Details_tw.cshtml (Autorizar, Rechazar)", "Views/Venta/_VentaDecisionModal.cshtml",
                 "Views/Venta/_VentaAutorizarRazones.cshtml", "Controllers/VentaController.cs (AutorizarConfirmed, RechazarConfirmed)"],
                OtrosRecorridos: ["venta-rechazar"]),
            new("vender-a-credito", Clave, "Vender con crédito personal",
                "Elegir las cuotas, generar el contrato y confirmar una venta con crédito personal.",
                ["credito personal", "cuotas", "financiar", "anticipo", "primera cuota", "vencimiento", "contrato", "pagare",
                 "elegir las cuotas", "generar contrato"],
                [CreditosConfigurar, VentasConfirmar],
                [VentaCreate, VentaEdit, CreditoConfigurar],
                "~/Views/Ayuda/Guias/Ventas/_VenderACredito.cshtml",
                "venta-credito",
                [],
                ["Views/Cotizacion/_CotizadorForm.cshtml (modal-confirmar-credito)", "wwwroot/js/cotizacion-simulador.js (abrirModalCreditoPersonal)",
                 "Views/Credito/_ConfigurarVentaEmbebida.cshtml", "Views/Credito/ConfigurarVenta_tw.cshtml"],
                OtrosRecorridos: ["venta-credito-cuotas"]),
            new("seguir-un-envio", Clave, "Seguir el envío de una venta",
                "Ver qué falta entregar y cambiar el estado del envío hasta que llega al cliente.",
                ["envio", "entrega", "por entregar", "despachado", "en camino", "entregado", "reprogramar", "entrega fallida",
                 "estado del envio", "entregas cerradas"],
                [VentasEditar],
                [VentaIndex, VentaDetails],
                "~/Views/Ayuda/Guias/Ventas/_SeguirUnEnvio.cshtml",
                "venta-envio",
                [],
                ["Views/Venta/Details_tw.cshtml (modal-actualizar-envio)", "ViewModels/VentaEnvioViewModel.cs",
                 "Views/Venta/_EntregasCerradas.cshtml", "Controllers/VentaController.cs (CambiarEstadoEnvio)"],
                OtrosRecorridos: ["venta-entregas-cerradas"]),
            new("recibir-dolares-de-una-venta", Clave, "Registrar los dólares billete de una venta",
                "Registrar los dólares billete con que el cliente pagó una venta en efectivo ya cobrada.",
                ["dolares", "dolares billete", "usd", "pago en dolares", "recibir dolares", "cobro en dolares", "completar cobro"],
                [CajaDolares],
                // Sin Venta/Details y con un título que no repite el botón: el diálogo de esa pantalla lleva el texto de cada guía, la ayuda
                // general lista los títulos del módulo, y en una venta pactada en dólares el detalle no debe nombrar «Recibir dólares billete»
                // (PermisosDolaresHttpTests). La guía queda en el centro de ayuda y en la pantalla Recibir.
                [DolaresRecibir],
                "~/Views/Ayuda/Guias/Ventas/_RecibirDolaresDeUnaVenta.cshtml",
                "venta-recibir-dolares",
                [],
                ["Views/Venta/Details_tw.cshtml (puedeRecibirDolares, Completar cobro en dólares)", "Views/CajaDolares/Recibir_tw.cshtml",
                 "Controllers/CajaDolaresController.cs (Declarar)"],
                OtrosRecorridos: ["venta-completar-cobro-dolares"]),
            new("anular-o-cancelar-una-venta", Clave, "Anular la factura o cancelar una venta",
                "Corregir una venta confirmada: anular su factura y, si hace falta, cancelarla. No se puede deshacer.",
                ["anular factura", "cancelar venta", "anular", "corregir venta", "error", "devolver stock", "venta cancelada"],
                [VentasFacturar, VentasCancelar],
                [VentaIndex, VentaDetails],
                "~/Views/Ayuda/Guias/Ventas/_AnularOCancelarUnaVenta.cshtml",
                "venta-anular-factura",
                [],
                ["Views/Venta/Details_tw.cshtml (modal-anular-factura, modal-cancelar-venta)", "Views/Venta/_VentaFila.cshtml",
                 "Helpers/VentaAccionesUi.cs (PuedeCancelar)"],
                OtrosRecorridos: ["venta-cancelar"]),
            // ── Cotizaciones ──
            new("guardar-una-cotizacion", Clave, "Guardar una cotización",
                "Armar un presupuesto para un cliente y guardarlo, con todas las formas de pago.",
                ["cotizacion", "cotizar", "presupuesto", "nueva cotizacion", "guardar cotizacion", "precio", "vencimiento"],
                [CotizacionesCrear],
                [CotizacionIndex, CotizacionListado],
                "~/Views/Ayuda/Guias/Ventas/_GuardarUnaCotizacion.cshtml",
                "cotizacion-guardar",
                [],
                ["Views/Cotizacion/Index_tw.cshtml", "Views/Cotizacion/_CotizadorForm.cshtml", "wwwroot/js/cotizacion-simulador.js (guardarSolo)",
                 "Controllers/CotizacionApiController.cs (guardar)"]),
            new("buscar-cotizaciones", Clave, "Buscar una cotización guardada",
                "Encontrar una cotización por número o cliente y ver cuáles están vigentes, por vencer o vencidas.",
                ["buscar cotizacion", "cotizaciones guardadas", "vigentes", "por vencer", "vencidas", "pasadas a venta", "canceladas",
                 "presupuestos"],
                [CotizacionesVer],
                [CotizacionListado],
                "~/Views/Ayuda/Guias/Ventas/_BuscarCotizaciones.cshtml",
                "cotizacion-buscar",
                [],
                ["Views/Cotizacion/Listado_tw.cshtml", "Views/Cotizacion/_CotizacionesResultados.cshtml"]),
            new("cotizacion-a-venta", Clave, "De cotización a venta",
                "Qué significa un número COT y uno VTA, cómo se convierte una cotización y quién puede aplicar descuentos.",
                ["cotizacion", "presupuesto", "convertir", "numero", "cot", "vta", "descuento", "pasar a venta"],
                [VentasVer, CotizacionesVer],
                [VentaCreate, VentaDetails, CotizacionDetalles],
                "~/Views/Ayuda/Guias/Ventas/_CotizacionAVenta.cshtml",
                "cotizacion-pasar-a-venta",
                [],
                ["docs/numeracion-cotizacion-venta.md", "docs/cierre-final/aceptacion-propietario.md (F-4)",
                 "Views/Cotizacion/Detalles_tw.cshtml (cotizacion-conversion-modal)"]),
            new("imprimir-una-cotizacion", Clave, "Imprimir o numerar una cotización",
                "Imprimir el presupuesto, descargarlo en PDF o emitirlo con número.",
                ["imprimir cotizacion", "pdf", "descargar", "presupuesto numerado", "emitir presupuesto", "mandar presupuesto"],
                [CotizacionesVer],
                [CotizacionDetalles],
                "~/Views/Ayuda/Guias/Ventas/_ImprimirUnaCotizacion.cshtml",
                "cotizacion-imprimir",
                [],
                ["Views/Cotizacion/Detalles_tw.cshtml (cotizacion-mas)", "Controllers/CotizacionController.cs (Imprimir, DescargarPdf)"],
                OtrosRecorridos: ["cotizacion-descargar-pdf", "cotizacion-numerar"]),
            new("cancelar-una-cotizacion", Clave, "Cancelar una cotización",
                "Dar por terminada una cotización que el cliente no va a usar. No se puede deshacer.",
                ["cancelar cotizacion", "anular cotizacion", "presupuesto", "cliente no compra", "motivo"],
                [CotizacionesCancelar],
                [CotizacionDetalles],
                "~/Views/Ayuda/Guias/Ventas/_CancelarUnaCotizacion.cshtml",
                "cotizacion-cancelar",
                [],
                ["Views/Cotizacion/Detalles_tw.cshtml (cotizacion-cancelar-panel)", "Controllers/CotizacionApiController.cs (cancelar)"]),
            // ── Devoluciones ──
            new("devolver-productos", Clave, "Devolver productos de una venta",
                "Registrar qué devuelve el cliente, cómo se resuelve y por qué. Después alguien la aprueba.",
                ["devolucion", "devolver", "devolver productos", "nueva devolucion", "cambio", "nota de credito", "reembolso",
                 "producto fallado", "garantia", "arrepentimiento"],
                [DevolucionesCrear],
                [VentaIndex, VentaDetails, DevolucionIndex],
                "~/Views/Ayuda/Guias/Ventas/_DevolverProductos.cshtml",
                "devolucion-registrar",
                [],
                ["Views/Shared/_VentaDevolucionModal.cshtml", "wwwroot/js/venta-devolucion-modal.js", "Views/Devolucion/Index.cshtml (devolucion-nueva)",
                 "Helpers/VentaAccionesUi.cs (PuedeDevolver)"],
                OtrosRecorridos: ["devolucion-nueva"]),
            new("aprobar-completar-devolucion", Clave, "Aprobar y completar una devolución",
                "Revisar una devolución, aprobarla y completarla cuando se entrega el dinero o el producto.",
                ["aprobar devolucion", "completar devolucion", "por aprobar", "por completar", "reembolso", "reclamo al proveedor",
                 "comprobante fiscal", "nota de credito"],
                [DevolucionesAprobar, DevolucionesCompletar],
                [DevolucionIndex, DevolucionDetalles],
                "~/Views/Ayuda/Guias/Ventas/_AprobarCompletarDevolucion.cshtml",
                "devolucion-aprobar",
                [],
                ["Views/Devolucion/Detalles.cshtml", "Views/Devolucion/_CambioEntrega.cshtml", "Helpers/DevolucionEstadoUi.cs",
                 "Controllers/DevolucionController.cs (Aprobar, Completar, CrearRMA, VincularNcFiscal)"],
                OtrosRecorridos: ["devolucion-completar", "devolucion-reclamo", "devolucion-vincular-fiscal"]),
            new("rechazar-cancelar-devolucion", Clave, "Rechazar o cancelar una devolución",
                "Rechazar una devolución que no corresponde o cancelar una cargada por error. No se puede deshacer.",
                ["rechazar devolucion", "cancelar devolucion", "error de carga", "devolucion equivocada", "motivo"],
                [DevolucionesRechazar],
                [DevolucionDetalles],
                "~/Views/Ayuda/Guias/Ventas/_RechazarCancelarDevolucion.cshtml",
                "devolucion-rechazar",
                [],
                ["Views/Devolucion/Detalles.cshtml (devolucion-rechazar, devolucion-cancelar)", "Controllers/DevolucionController.cs (Rechazar, Cancelar)"],
                OtrosRecorridos: ["devolucion-cancelar"]),
            new("buscar-devoluciones", Clave, "Buscar devoluciones y garantías",
                "Encontrar una devolución o una garantía, ver qué falta hacer y descargar la lista.",
                ["buscar devolucion", "devoluciones", "garantias", "por aprobar", "por completar", "terminadas", "descargar planilla",
                 "garantia vencida"],
                [DevolucionesVer],
                [DevolucionIndex],
                "~/Views/Ayuda/Guias/Ventas/_BuscarDevoluciones.cshtml",
                "devolucion-buscar",
                [],
                ["Views/Devolucion/Index.cshtml", "Views/Devolucion/_DevolucionesResultados.cshtml"],
                OtrosRecorridos: ["devolucion-garantias", "devolucion-descargar"]),
            new("notas-de-credito", Clave, "Notas de crédito de un cliente",
                "Ver el saldo a favor de un cliente y usarlo para pagar una venta.",
                ["nota de credito", "notas de credito", "saldo a favor", "credito a favor", "usar nota", "pagar con nota"],
                [NotasCreditoVer],
                [NotasCredito, DevolucionDetalles],
                "~/Views/Ayuda/Guias/Ventas/_NotasDeCredito.cshtml",
                "notas-credito-consultar",
                [],
                ["Views/Devolucion/NotasCredito.cshtml", "Controllers/DevolucionController.cs (NotasCredito)", "Views/Venta/_VentaWizardForm.cshtml (select-nota-credito)"],
                OtrosRecorridos: ["notas-credito-usar"])
        ];
    }
}
