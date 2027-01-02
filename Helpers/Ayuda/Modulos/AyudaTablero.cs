namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías del Inicio y de lo que está en todas las pantallas: la campana, las notas rápidas y los reportes de problemas (tickets).
    /// Las notas rápidas no piden permisos y van en el módulo general. Cada tarea tiene su recorrido. Matriz:
    /// <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>.
    /// </summary>
    internal static class AyudaTablero
    {
        public const string Clave = "tablero";

        private static readonly PermisoAyuda DashboardVer = new("dashboard", "view");
        private static readonly PermisoAyuda NotificacionesVer = new("notificaciones", "view");
        private static readonly PermisoAyuda NotificacionesLeer = new("notificaciones", "update");
        private static readonly PermisoAyuda NotificacionesEliminar = new("notificaciones", "delete");
        private static readonly PermisoAyuda TicketsVer = new("tickets", "view");
        private static readonly PermisoAyuda TicketsCrear = new("tickets", "create");
        private static readonly PermisoAyuda TicketsCambiarEstado = new("tickets", "changestatus");
        private static readonly PermisoAyuda TicketsResolver = new("tickets", "resolve");
        private static readonly PermisoAyuda TicketsEliminar = new("tickets", "delete");
        private static readonly PermisoAyuda AlertasVer = new("stock", "viewalerts");
        private static readonly PermisoAyuda ProductosVer = new("productos", "view");
        private static readonly PermisoAyuda ComprasVer = new("ordenescompra", "view");
        private static readonly PermisoAyuda ComprasCrear = new("ordenescompra", "create");

        private static readonly PantallaAyuda Inicio = new("Dashboard", "Index");
        private static readonly PantallaAyuda TicketIndex = new("Ticket", "Index");
        private static readonly PantallaAyuda TicketDetalle = new("Ticket", "Details");
        // La campana, las notas y los incidentes están en todas las pantallas: sus recorridos empiezan en el centro de ayuda, que abre
        // cualquiera con sesión (AyudaController no pide permisos), y piden el permiso de la tarea.
        private static readonly PantallaAyuda CentroDeAyuda = new("Ayuda", "Index");
        private static readonly PantallaAyuda Catalogo = new("Catalogo", "Index");
        private static readonly PantallaAyuda NuevaOrdenCompra = new("OrdenCompra", "Create");

        private const string VistaInicio = "Views/Dashboard/Index.cshtml";
        private const string VistaTickets = "Views/Ticket/Index_tw.cshtml";
        private const string VistaLayout = "Views/Shared/_Layout.cshtml";
        private const string VistaNotas = "Views/Shared/_NotasRapidasContenido.cshtml";
        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"{nombre}\"]";

        // La campana y las notas se cierran al tocar afuera (también el «Siguiente» del recorrido): después de abrirlas, un solo paso.
        private static readonly PasoRecorrido AbrirCampana = new("#btn-open-notificaciones", "Abrí tus avisos",
            "Tocá la campana, arriba a la derecha. El número son los avisos que todavía no leíste.", AccionPaso.Tocar);
        private static readonly PasoRecorrido AbrirNotas = new("#btn-open-notas", "Abrí tus notas",
            "Tocá el ícono de las notas, arriba a la derecha. Están en todas las pantallas y en el Inicio.", AccionPaso.Tocar);
        // Los botones de una fila se repiten en cada ticket: el recorrido señala el primero que se ve después de buscar.
        private static readonly PasoRecorrido BuscarTicket = new("#busqueda-tickets", "Buscá el ticket",
            "Escribí parte del título en «Buscar» y tocá «Filtrar». Si ya lo ves en la lista, seguí.", AccionPaso.Completar);

        public static readonly ModuloAyuda Modulo = new(Clave, "Inicio, avisos y reportes", "dashboard",
            "Qué muestra el Inicio, cómo leer los avisos de la campana y cómo reportar un problema o pedir una mejora.");

        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            // De pantalla: salta lo que el rol no ve (los accesos, los números, las cuotas o las alertas).
            new("inicio-panel", "Recorrido por el Inicio",
                "Te muestro las partes del Inicio. Ves solo las que tu rol puede usar. El recorrido no cambia nada: salís con Esc cuando quieras.",
                Inicio, [DashboardVer], [VistaInicio],
                [
                    new("[data-dashboard-status]", "Lo pendiente de hoy",
                        "Cuántas cuotas vencieron y cuántos productos hay que reponer. Tocá cualquiera para bajar a su lista."),
                    new("[data-ayuda-ancla=\"inicio-accesos\"]", "Accesos rápidos",
                        "Botones para ir directo a lo que más se usa. Ves solo los que tu rol puede abrir."),
                    new("[data-ayuda-ancla=\"inicio-indicadores\"]", "Los números del mes",
                        "Lo vencido, lo vendido y lo cobrado en el mes, y cuántos productos hay que reponer. Cada tarjeta lleva a su detalle."),
                    new("#cuotas-por-cobrar", "Cuotas por cobrar",
                        "Las cuotas vencidas y las que vencen en los próximos 7 días. Cambiás de lista con las pestañas."),
                    new("#alertas-stock", "Alertas de stock",
                        "Los productos que llegaron al stock mínimo. Con «Reponer» armás la orden de compra."),
                    new("[data-dashboard-notes]", "Notas rápidas",
                        "Tu anotador personal. Son las mismas notas del ícono de arriba."),
                    new("[data-ayuda-ancla=\"inicio-actividad\"]", "Actividad reciente",
                        "Las últimas ventas, los clientes nuevos y los productos que se quedaron con poco stock.")
                ]),
            new("tickets-resolver", "Resolver un ticket",
                "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.",
                TicketIndex, [TicketsVer], [VistaTickets, "Views/Ticket/_TicketActionModals.cshtml"],
                [
                    new("[data-ayuda-ancla=\"tickets-en-curso\"]", "Los que están en curso",
                        "Tocá «En curso». Solo se resuelven los tickets que están en curso.", AccionPaso.Tocar, Navega: true),
                    new("[data-ticket-status-action]", "Marcar resuelto",
                        "En la fila del ticket, tocá «Marcar resuelto» (el círculo con el tilde).", AccionPaso.Tocar),
                    new("#ticketStatusSelect", "Nuevo estado", "Ya dice «Resuelto». No hace falta cambiarlo."),
                    new("#ticketStatusDescription", "Cómo se resolvió",
                        "Escribí qué se hizo. Es obligatorio y lo va a leer quien lo reportó.", AccionPaso.Completar),
                    new("[data-ticket-status-confirm]", "Confirmar",
                        "Cuando esté listo, tocá «Confirmar cambio». El recorrido termina acá.")
                ],
                PermisosTarea: [TicketsResolver],
                Requisito: new("un ticket «En Curso»", "tickets-gestionar")),

            // ── Inicio ──
            new("inicio-ver-alertas", "Ver las alertas de stock", Introduccion, Inicio, [DashboardVer],
                [VistaInicio, "Views/AlertaStock/_AlertaStockListadoPartial.cshtml"],
                [
                    new("#alertas-stock", "Lo que hay que reponer",
                        "En el Inicio ves los productos que llegaron al stock mínimo. La lista completa está en Inventario."),
                    new(Ancla("inicio-ver-alertas"), "Ver alertas", "Tocá «Ver alertas».", AccionPaso.Tocar),
                    new("[data-ayuda-ancla=\"inventario-alertas-rapidos\"]", "Las alertas",
                        "Acá están todas, en la pestaña Alertas de Inventario. «Pendientes» son las que falta atender. El recorrido termina acá.",
                        Pantalla: Catalogo)
                ],
                // «Ver alertas» lleva a Inventario › Alertas con ver productos; sin él, a otra pantalla.
                PermisosTarea: [AlertasVer, ProductosVer]),
            new("inicio-reponer", "Reponer un producto desde el Inicio", Introduccion, Inicio, [DashboardVer],
                [VistaInicio, "Views/OrdenCompra/Create_tw.cshtml"],
                [
                    new(Ancla("inicio-reponer"), "Reponer",
                        "En «Alertas de stock», tocá «Reponer» en la fila del producto. Se abre una orden de compra nueva con ese producto.",
                        AccionPaso.Tocar),
                    new("[data-ayuda-ancla=\"compras-proveedor\"]", "El proveedor",
                        "Elegí a quién se lo comprás.", AccionPaso.Completar, Pantalla: NuevaOrdenCompra),
                    new("[data-ayuda-ancla=\"compras-agregar\"]", "Los productos",
                        "El producto ya está cargado. Revisá la cantidad y el costo, y sumá otros si hace falta.", AccionPaso.Completar,
                        Pantalla: NuevaOrdenCompra),
                    new("[data-ayuda-ancla=\"compras-guardar\"]", "Guardar",
                        "Cuando esté todo, tocá «Guardar orden». El recorrido termina acá: guardás vos.", Pantalla: NuevaOrdenCompra)
                ],
                PermisosTarea: [AlertasVer, ComprasVer, ComprasCrear],
                Requisito: new("un producto con stock bajo o sin stock", "inventario-cargar-producto")),

            // ── La campana ──
            new("notificaciones-ver", "Ver tus avisos", Introduccion, CentroDeAyuda, [], [VistaLayout],
                [
                    AbrirCampana,
                    new("#notificacionesPanel", "Tus avisos",
                        "Los últimos avisos, primero los más nuevos. Tocá uno para ir a lo que avisa: queda leído. El recorrido termina acá.")
                ],
                PermisosTarea: [NotificacionesVer]),
            new("notificaciones-marcar-leidas", "Marcar todos los avisos como leídos", Introduccion, CentroDeAyuda, [], [VistaLayout],
                [
                    AbrirCampana,
                    new("#marcarTodasLeidasBtn", "Marcar todas como leídas",
                        "Tocá «Marcar todas como leídas» para que el número de la campana vuelva a cero. Los avisos siguen en la lista. El recorrido termina acá.")
                ],
                PermisosTarea: [NotificacionesVer, NotificacionesLeer]),
            new("notificaciones-eliminar", "Eliminar un aviso", Introduccion, CentroDeAyuda, [], [VistaLayout],
                [
                    AbrirCampana,
                    new("#notificacionesPanel", "Eliminar",
                        "Cada aviso tiene «Eliminar» al costado: lo saca de la lista en el momento, sin preguntar, y no se puede deshacer. El recorrido termina acá: lo tocás vos.")
                ],
                PermisosTarea: [NotificacionesVer, NotificacionesEliminar]),

            // ── Notas rápidas ──
            new("notas-anotar", "Anotar una nota o un checklist", Introduccion, CentroDeAyuda, [], [VistaLayout, VistaNotas],
                [
                    AbrirNotas,
                    new("[data-notas-form]", "Escribí",
                        "Elegí «Nota» o «Checklist» y escribí. Mientras dura el recorrido no se guarda nada: tocá «Terminar» y después apretá Enter, y se guarda sola. En un checklist, lo que escribís es el título y después le agregás los ítems.",
                        AccionPaso.Completar)
                ]),
            new("notas-tildar", "Tildar lo que ya hiciste", Introduccion, CentroDeAyuda, [], [VistaLayout, VistaNotas],
                [
                    AbrirNotas,
                    new("[data-notas-scroll]", "Tus notas",
                        "En un checklist, tildá la casilla de cada ítem cuando lo hagas; si te equivocaste, destildala. Cada checklist tiene su campo para sumar ítems: escribilo después de tocar «Terminar», porque mientras dura el recorrido no se guarda nada.",
                        AccionPaso.Completar)
                ]),
            new("notas-borrar", "Borrar una nota", Introduccion, CentroDeAyuda, [], [VistaLayout, VistaNotas],
                [
                    AbrirNotas,
                    new("[data-notas-scroll]", "Borrar",
                        "El tacho de cada nota la borra en el momento, sin preguntar; el de un ítem borra solo ese ítem. No se puede deshacer. El recorrido termina acá: lo tocás vos.")
                ]),

            // ── Tickets ──
            // El panel de incidentes y la ventana del reporte están en todas las pantallas (_Layout): el recorrido empieza en el centro.
            new("tickets-reportar", "Reportar un problema o pedir una mejora", Introduccion, CentroDeAyuda, [],
                [VistaLayout, "Views/Shared/_TicketPanel.cshtml", "Views/Shared/_TicketModal.cshtml"],
                [
                    new("#btn-open-ticket-panel", "Abrí los incidentes",
                        "Tocá el ícono de los incidentes, arriba a la derecha. En pantallas anchas también está el botón flotante, abajo.",
                        AccionPaso.Tocar),
                    new("#tp-nuevo-btn", "Nuevo", "Tocá «Nuevo».", AccionPaso.Tocar),
                    new("#ticket-titulo", "El título", "En pocas palabras, qué pasó o qué te gustaría.", AccionPaso.Completar),
                    new("#ticket-tipo", "El tipo", "Elegí si es un error o un pedido de mejora.", AccionPaso.Completar),
                    new("#ticket-descripcion", "Qué pasó",
                        "Contá qué hacías, qué esperabas y qué pasó. Si tenés una captura, sumala en «Agregar archivos».", AccionPaso.Completar),
                    new("#ticket-modal-submit", "Enviar",
                        "Cuando esté todo, tocá «Enviar reporte». El sistema le agrega la pantalla en la que estabas. El recorrido termina acá: lo mandás vos.")
                ],
                PermisosTarea: [TicketsVer, TicketsCrear]),
            new("tickets-buscar", "Buscar un ticket", Introduccion, TicketIndex, [TicketsVer], [VistaTickets],
                [
                    new(Ancla("tickets-pestanas"), "Por estado",
                        "Cada pestaña muestra los tickets de un estado y cuántos hay. «Todos» los muestra todos."),
                    new("#form-filtros-tickets", "Buscar y filtrar",
                        "Buscá por el título, o filtrá por «Tipo», «Módulo» y fechas, y tocá «Filtrar». «Limpiar» vuelve a mostrar todos.",
                        AccionPaso.Completar),
                    new(Ancla("tickets-lista"), "La lista",
                        "Cada ticket con su tipo y su estado. Desde su fila lo abrís con «Ver detalle» o «Gestionar». El recorrido termina acá.")
                ]),
            new("tickets-ver-detalle", "Ver el detalle de un ticket", Introduccion, TicketIndex, [TicketsVer],
                [VistaTickets, "Views/Ticket/Details_tw.cshtml"],
                [
                    BuscarTicket,
                    new(Ancla("tickets-ver-detalle"), "Ver detalle", "Tocá «Ver detalle» en la fila del ticket.", AccionPaso.Tocar),
                    new(Ancla("tickets-detalle-acciones"), "Lo que podés hacer",
                        "Arriba, quién lo reportó y desde dónde. Con estos botones lo gestionás en el panel o cambiás su estado; «Volver a Tickets», arriba a la izquierda, te lleva al listado. Abajo están la descripción, la resolución, las tareas y los archivos. El recorrido termina acá.",
                        Pantalla: TicketDetalle)
                ],
                Requisito: new("al menos un ticket", "tickets-reportar")),
            new("tickets-gestionar", "Gestionar un ticket en el panel", Introduccion, TicketIndex, [TicketsVer],
                [VistaTickets, "Views/Shared/_TicketPanel.cshtml"],
                [
                    BuscarTicket,
                    new("[data-ticket-panel-open]", "Gestionar", "Tocá «Gestionar» en la fila del ticket.", AccionPaso.Tocar),
                    new("#tp-view-detalle", "El panel",
                        "Se abre al costado, sin salir de la lista: ahí ves el ticket, cambiás su estado y le sumás tareas o archivos, según tus permisos. El recorrido termina acá.")
                ],
                Requisito: new("al menos un ticket", "tickets-reportar")),
            new("tickets-reabrir", "Reabrir un ticket", Introduccion, TicketIndex, [TicketsVer],
                [VistaTickets, "Views/Ticket/_TicketActionModals.cshtml"],
                [
                    new(Ancla("tickets-resueltos"), "Los resueltos",
                        "Tocá «Resueltos». Un ticket cancelado se reabre igual desde «Cancelados».", AccionPaso.Tocar, Navega: true),
                    new("[data-ticket-status-action]", "Reabrir", "Tocá «Reabrir» en la fila del ticket.", AccionPaso.Tocar),
                    new("#ticketStatusDescription", "Por qué",
                        "Contá por qué se reabre: lo va a leer quien lo atienda.", AccionPaso.Completar),
                    new("[data-ticket-status-confirm]", "Confirmar",
                        "Tocá «Confirmar cambio» cuando esté listo. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [TicketsCambiarEstado],
                Requisito: new("un ticket Resuelto o Cancelado", "tickets-resolver")),
            new("tickets-eliminar", "Eliminar un ticket", Introduccion, TicketIndex, [TicketsVer],
                [VistaTickets, "Views/Shared/_ConfirmModal.cshtml"],
                [
                    BuscarTicket,
                    new("[data-ticket-delete-action]", "Eliminar", "Tocá «Eliminar» en la fila del ticket. Se abre una confirmación.",
                        AccionPaso.Tocar),
                    new("#confirmModalAction", "Confirmar",
                        "Si es el ticket correcto, confirmá: sale del listado y no se recupera desde la pantalla. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [TicketsEliminar],
                Requisito: new("al menos un ticket", "tickets-reportar"))
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("inicio-panel", Clave, "Consultar el Inicio",
                "Qué muestra la primera pantalla, cómo volver a ella y cómo cobrar o reponer desde ahí.",
                ["inicio", "dashboard", "panel", "pantalla principal", "resumen", "pendientes", "cuotas vencidas", "cobrar", "alertas de stock",
                 "reponer", "stock bajo", "ventas del mes", "cobranza", "accesos rapidos", "actividad", "volver al inicio", "logo"],
                [DashboardVer], [Inicio],
                "~/Views/Ayuda/Guias/Inicio/_InicioPanel.cshtml", "inicio-panel", [],
                [VistaInicio, "Controllers/DashboardController.cs", "Services/DashboardService.cs"],
                OtrosRecorridos: ["inicio-ver-alertas", "inicio-reponer"]),
            new("notificaciones", Clave, "Ver tus avisos (la campana)",
                "Ver los avisos del sistema, marcarlos como leídos y sacarlos de la lista.",
                ["notificaciones", "avisos", "campana", "alertas", "sin leer", "marcar como leida", "eliminar aviso", "caja abierta",
                 "cierre de caja", "diferencia de caja", "dolar"],
                [NotificacionesVer], [Inicio],
                "~/Views/Ayuda/Guias/Inicio/_Notificaciones.cshtml", "notificaciones-ver", [],
                ["Views/Shared/_Layout.cshtml", "wwwroot/js/notificaciones.js", "Controllers/NotificacionController.cs"],
                OtrosRecorridos: ["notificaciones-marcar-leidas", "notificaciones-eliminar"]),
            new("tickets-reportar", Clave, "Avisar un problema o pedir una mejora",
                "Mandar un reporte de un error o un pedido de mejora desde la pantalla donde pasó.",
                ["reportar", "incidencia", "incidente", "error", "falla", "problema", "no funciona", "mejora", "pedido", "sugerencia", "ticket",
                 "captura", "adjuntar"],
                [TicketsCrear], [Inicio, TicketIndex],
                "~/Views/Ayuda/Guias/Inicio/_ReportarIncidencia.cshtml", "tickets-reportar", [],
                ["Views/Shared/_TicketModal.cshtml", "wwwroot/js/ticket-modal.js", "Views/Shared/_TicketPanel.cshtml", "Controllers/TicketApiController.cs"]),
            new("tickets-seguir", Clave, "Seguir un reporte",
                "Encontrar un ticket, ver en qué estado está, cambiarlo y sumarle tareas o archivos.",
                ["tickets", "incidentes", "reporte", "estado", "pendiente", "en curso", "resuelto", "cancelado", "reabrir", "seguimiento",
                 "buscar ticket", "adjuntos", "checklist"],
                [TicketsVer], [TicketIndex, TicketDetalle],
                "~/Views/Ayuda/Guias/Inicio/_SeguirTickets.cshtml", "tickets-buscar", [],
                [VistaTickets, "Views/Ticket/Details_tw.cshtml", "Views/Shared/_TicketPanel.cshtml", "wwwroot/js/ticket-panel.js", "Services/TicketService.cs"],
                OtrosRecorridos: ["tickets-ver-detalle", "tickets-gestionar", "tickets-reabrir"]),
            new("tickets-resolver", Clave, "Resolver un ticket",
                "Marcar como resuelto un ticket en curso y dejar escrito cómo se resolvió.",
                ["resolver", "resuelto", "cerrar ticket", "terminar", "solucion", "resolucion", "marcar resuelto", "tickets", "incidentes"],
                [TicketsResolver], [TicketIndex, TicketDetalle],
                "~/Views/Ayuda/Guias/Inicio/_ResolverTicket.cshtml", "tickets-resolver", [],
                [VistaTickets, "Views/Ticket/_TicketActionModals.cshtml", "Helpers/TicketUiHelper.cs"]),
            new("tickets-eliminar", Clave, "Eliminar un ticket",
                "Sacar de la lista un ticket repetido o cargado por error.",
                ["eliminar ticket", "borrar ticket", "ticket repetido", "duplicado", "error de carga", "tickets", "incidentes"],
                [TicketsEliminar], [TicketIndex, TicketDetalle],
                "~/Views/Ayuda/Guias/Inicio/_EliminarTicket.cshtml", "tickets-eliminar", [],
                [VistaTickets, "Views/Ticket/Details_tw.cshtml", "Controllers/TicketController.cs (Delete)"]),
            // Sin permisos: cualquiera con sesión tiene notas rápidas (NotaRapidaApiController no pide permiso).
            new("notas-rapidas", CatalogoAyuda.ModuloGeneral, "Anotar algo para no olvidarte (notas rápidas)",
                "Escribir notas personales y listas para tildar, desde cualquier pantalla o desde el Inicio.",
                ["notas", "notas rapidas", "anotador", "recordatorio", "checklist", "lista", "tareas", "pendientes", "tildar", "borrar nota"],
                [], [Inicio],
                "~/Views/Ayuda/Guias/Inicio/_NotasRapidas.cshtml", "notas-anotar", [],
                ["Views/Shared/_NotasRapidasPanel.cshtml", "wwwroot/js/notas-rapidas.js", "Controllers/NotaRapidaApiController.cs"],
                OtrosRecorridos: ["notas-tildar", "notas-borrar"])
        ];
    }
}
