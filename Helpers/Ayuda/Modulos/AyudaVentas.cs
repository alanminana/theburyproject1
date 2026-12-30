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

        private const string Cotizador = "Views/Cotizacion/_CotizadorForm.cshtml";
        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"{nombre}\"]";

        public static readonly ModuloAyuda Modulo = new(Clave, "Ventas", "point_of_sale",
            "Cómo preparar una venta, cobrarla y facturarla, guardar cotizaciones y registrar devoluciones.");

        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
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
                ]),
            new("venta-completar", "Completar una venta guardada", Introduccion, VentaIndex, [VentasVer],
                ["Views/Venta/_VentasResultados.cshtml", "Views/Venta/_VentaFila.cshtml", "Views/Venta/Details_tw.cshtml",
                 "Views/Venta/_VentaWizardForm.cshtml"],
                [
                    new("[data-ayuda-por-confirmar]", "Las ventas por confirmar",
                        "Tocá «Por confirmar»: son las ventas guardadas que todavía no se cobraron.", AccionPaso.Tocar, Navega: true),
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
                ]),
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
                ])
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
                 "Views/Venta/_CajaRequeridaAviso.cshtml", "Helpers/VentaMontos.cs", "docs/cierre-final/aceptacion-propietario.md (F-1)"]),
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
                null,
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
                null,
                [],
                ["Views/Venta/Details_tw.cshtml (facturar-modal, Más acciones)", "Views/Venta/Facturar_tw.cshtml",
                 "Views/Shared/_FacturaCamposEmision.cshtml", "Helpers/VentaAccionesUi.cs"]),
            new("buscar-ventas", Clave, "Buscar una venta",
                "Encontrar una venta por número, cliente o documento, usar los filtros y abrirla.",
                ["buscar venta", "listado", "ventas", "filtros", "por autorizar", "por confirmar", "por entregar", "entregas cerradas",
                 "columnas", "numero de venta"],
                [VentasVer],
                [VentaIndex],
                "~/Views/Ayuda/Guias/Ventas/_BuscarVentas.cshtml",
                null,
                [],
                ["Views/Venta/Index_tw.cshtml", "Views/Venta/_VentasResultados.cshtml", "Views/Venta/_VentaFila.cshtml",
                 "Views/Venta/_EntregasCerradas.cshtml"]),
            new("autorizar-una-venta", Clave, "Autorizar o rechazar una venta",
                "Revisar por qué una venta pide autorización y autorizarla o rechazarla con un motivo.",
                ["autorizar", "autorizacion", "rechazar", "por autorizar", "no autorizada", "excepcion", "motivo", "aprobar venta"],
                [VentasAutorizar, VentasRechazar],
                [VentaIndex, VentaDetails],
                "~/Views/Ayuda/Guias/Ventas/_AutorizarUnaVenta.cshtml",
                null,
                [],
                ["Views/Venta/Details_tw.cshtml (Autorizar, Rechazar)", "Views/Venta/_VentaDecisionModal.cshtml",
                 "Views/Venta/_VentaAutorizarRazones.cshtml", "Controllers/VentaController.cs (AutorizarConfirmed, RechazarConfirmed)"]),
            new("vender-a-credito", Clave, "Vender con crédito personal",
                "Elegir las cuotas, generar el contrato y confirmar una venta con crédito personal.",
                ["credito personal", "cuotas", "financiar", "anticipo", "primera cuota", "vencimiento", "contrato", "pagare",
                 "elegir las cuotas", "generar contrato"],
                [CreditosConfigurar, VentasConfirmar],
                [VentaCreate, VentaEdit, CreditoConfigurar],
                "~/Views/Ayuda/Guias/Ventas/_VenderACredito.cshtml",
                null,
                [],
                ["Views/Cotizacion/_CotizadorForm.cshtml (modal-confirmar-credito)", "wwwroot/js/cotizacion-simulador.js (abrirModalCreditoPersonal)",
                 "Views/Credito/_ConfigurarVentaEmbebida.cshtml", "Views/Credito/ConfigurarVenta_tw.cshtml"]),
            new("seguir-un-envio", Clave, "Seguir el envío de una venta",
                "Ver qué falta entregar y cambiar el estado del envío hasta que llega al cliente.",
                ["envio", "entrega", "por entregar", "despachado", "en camino", "entregado", "reprogramar", "entrega fallida",
                 "estado del envio", "entregas cerradas"],
                [VentasEditar],
                [VentaIndex, VentaDetails],
                "~/Views/Ayuda/Guias/Ventas/_SeguirUnEnvio.cshtml",
                null,
                [],
                ["Views/Venta/Details_tw.cshtml (modal-actualizar-envio)", "ViewModels/VentaEnvioViewModel.cs",
                 "Views/Venta/_EntregasCerradas.cshtml", "Controllers/VentaController.cs (CambiarEstadoEnvio)"]),
            new("recibir-dolares-de-una-venta", Clave, "Registrar los dólares billete de una venta",
                "Registrar los dólares billete con que el cliente pagó una venta en efectivo ya cobrada.",
                ["dolares", "dolares billete", "usd", "pago en dolares", "recibir dolares", "cobro en dolares", "completar cobro"],
                [CajaDolares],
                // Sin Venta/Details y con un título que no repite el botón: el diálogo de esa pantalla lleva el texto de cada guía, la ayuda
                // general lista los títulos del módulo, y en una venta pactada en dólares el detalle no debe nombrar «Recibir dólares billete»
                // (PermisosDolaresHttpTests). La guía queda en el centro de ayuda y en la pantalla Recibir.
                [DolaresRecibir],
                "~/Views/Ayuda/Guias/Ventas/_RecibirDolaresDeUnaVenta.cshtml",
                null,
                [],
                ["Views/Venta/Details_tw.cshtml (puedeRecibirDolares, Completar cobro en dólares)", "Views/CajaDolares/Recibir_tw.cshtml",
                 "Controllers/CajaDolaresController.cs (Declarar)"]),
            new("anular-o-cancelar-una-venta", Clave, "Anular la factura o cancelar una venta",
                "Corregir una venta confirmada: anular su factura y, si hace falta, cancelarla. No se puede deshacer.",
                ["anular factura", "cancelar venta", "anular", "corregir venta", "error", "devolver stock", "venta cancelada"],
                [VentasFacturar, VentasCancelar],
                [VentaIndex, VentaDetails],
                "~/Views/Ayuda/Guias/Ventas/_AnularOCancelarUnaVenta.cshtml",
                null,
                [],
                ["Views/Venta/Details_tw.cshtml (modal-anular-factura, modal-cancelar-venta)", "Views/Venta/_VentaFila.cshtml",
                 "Helpers/VentaAccionesUi.cs (PuedeCancelar)"]),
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
                null,
                [],
                ["Views/Cotizacion/Listado_tw.cshtml", "Views/Cotizacion/_CotizacionesResultados.cshtml"]),
            new("cotizacion-a-venta", Clave, "De cotización a venta",
                "Qué significa un número COT y uno VTA, cómo se convierte una cotización y quién puede aplicar descuentos.",
                ["cotizacion", "presupuesto", "convertir", "numero", "cot", "vta", "descuento", "pasar a venta"],
                [VentasVer, CotizacionesVer],
                [VentaCreate, VentaDetails, CotizacionDetalles],
                "~/Views/Ayuda/Guias/Ventas/_CotizacionAVenta.cshtml",
                null,
                [],
                ["docs/numeracion-cotizacion-venta.md", "docs/cierre-final/aceptacion-propietario.md (F-4)",
                 "Views/Cotizacion/Detalles_tw.cshtml (cotizacion-conversion-modal)"]),
            new("imprimir-una-cotizacion", Clave, "Imprimir o numerar una cotización",
                "Imprimir el presupuesto, descargarlo en PDF o emitirlo con número.",
                ["imprimir cotizacion", "pdf", "descargar", "presupuesto numerado", "emitir presupuesto", "mandar presupuesto"],
                [CotizacionesVer],
                [CotizacionDetalles],
                "~/Views/Ayuda/Guias/Ventas/_ImprimirUnaCotizacion.cshtml",
                null,
                [],
                ["Views/Cotizacion/Detalles_tw.cshtml (cotizacion-mas)", "Controllers/CotizacionController.cs (Imprimir, DescargarPdf)"]),
            new("cancelar-una-cotizacion", Clave, "Cancelar una cotización",
                "Dar por terminada una cotización que el cliente no va a usar. No se puede deshacer.",
                ["cancelar cotizacion", "anular cotizacion", "presupuesto", "cliente no compra", "motivo"],
                [CotizacionesCancelar],
                [CotizacionDetalles],
                "~/Views/Ayuda/Guias/Ventas/_CancelarUnaCotizacion.cshtml",
                null,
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
                null,
                [],
                ["Views/Shared/_VentaDevolucionModal.cshtml", "wwwroot/js/venta-devolucion-modal.js", "Views/Devolucion/Index.cshtml (devolucion-nueva)",
                 "Helpers/VentaAccionesUi.cs (PuedeDevolver)"]),
            new("aprobar-completar-devolucion", Clave, "Aprobar y completar una devolución",
                "Revisar una devolución, aprobarla y completarla cuando se entrega el dinero o el producto.",
                ["aprobar devolucion", "completar devolucion", "por aprobar", "por completar", "reembolso", "reclamo al proveedor",
                 "comprobante fiscal", "nota de credito"],
                [DevolucionesAprobar, DevolucionesCompletar],
                [DevolucionIndex, DevolucionDetalles],
                "~/Views/Ayuda/Guias/Ventas/_AprobarCompletarDevolucion.cshtml",
                null,
                [],
                ["Views/Devolucion/Detalles.cshtml", "Views/Devolucion/_CambioEntrega.cshtml", "Helpers/DevolucionEstadoUi.cs",
                 "Controllers/DevolucionController.cs (Aprobar, Completar, CrearRMA, VincularNcFiscal)"]),
            new("rechazar-cancelar-devolucion", Clave, "Rechazar o cancelar una devolución",
                "Rechazar una devolución que no corresponde o cancelar una cargada por error. No se puede deshacer.",
                ["rechazar devolucion", "cancelar devolucion", "error de carga", "devolucion equivocada", "motivo"],
                [DevolucionesRechazar],
                [DevolucionDetalles],
                "~/Views/Ayuda/Guias/Ventas/_RechazarCancelarDevolucion.cshtml",
                null,
                [],
                ["Views/Devolucion/Detalles.cshtml (devolucion-rechazar, devolucion-cancelar)", "Controllers/DevolucionController.cs (Rechazar, Cancelar)"]),
            new("buscar-devoluciones", Clave, "Buscar devoluciones y garantías",
                "Encontrar una devolución o una garantía, ver qué falta hacer y descargar la lista.",
                ["buscar devolucion", "devoluciones", "garantias", "por aprobar", "por completar", "terminadas", "descargar planilla",
                 "garantia vencida"],
                [DevolucionesVer],
                [DevolucionIndex],
                "~/Views/Ayuda/Guias/Ventas/_BuscarDevoluciones.cshtml",
                null,
                [],
                ["Views/Devolucion/Index.cshtml", "Views/Devolucion/_DevolucionesResultados.cshtml"]),
            new("notas-de-credito", Clave, "Notas de crédito de un cliente",
                "Ver el saldo a favor de un cliente y usarlo para pagar una venta.",
                ["nota de credito", "notas de credito", "saldo a favor", "credito a favor", "usar nota", "pagar con nota"],
                [NotasCreditoVer],
                [NotasCredito, DevolucionDetalles],
                "~/Views/Ayuda/Guias/Ventas/_NotasDeCredito.cshtml",
                null,
                [],
                ["Views/Devolucion/NotasCredito.cshtml", "Controllers/DevolucionController.cs (NotasCredito)", "Views/Venta/_VentaWizardForm.cshtml (select-nota-credito)"])
        ];
    }
}
