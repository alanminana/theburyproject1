namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías del Inicio y de lo que está en todas las pantallas: la campana, las notas rápidas y los reportes de problemas (tickets).
    /// Las notas rápidas no piden permisos y van en el módulo general. Matriz y motivos de cada tarea sin recorrido:
    /// <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>.
    /// </summary>
    internal static class AyudaTablero
    {
        public const string Clave = "tablero";

        private static readonly PermisoAyuda DashboardVer = new("dashboard", "view");
        private static readonly PermisoAyuda NotificacionesVer = new("notificaciones", "view");
        private static readonly PermisoAyuda TicketsVer = new("tickets", "view");
        private static readonly PermisoAyuda TicketsCrear = new("tickets", "create");
        private static readonly PermisoAyuda TicketsResolver = new("tickets", "resolve");
        private static readonly PermisoAyuda TicketsEliminar = new("tickets", "delete");

        private static readonly PantallaAyuda Inicio = new("Dashboard", "Index");
        private static readonly PantallaAyuda TicketIndex = new("Ticket", "Index");
        private static readonly PantallaAyuda TicketDetalle = new("Ticket", "Details");

        private const string VistaInicio = "Views/Dashboard/Index.cshtml";
        private const string VistaTickets = "Views/Ticket/Index_tw.cshtml";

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
                ])
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("inicio-panel", Clave, "Consultar el Inicio",
                "Qué muestra la primera pantalla, cómo volver a ella y cómo cobrar o reponer desde ahí.",
                ["inicio", "dashboard", "panel", "pantalla principal", "resumen", "pendientes", "cuotas vencidas", "cobrar", "alertas de stock",
                 "reponer", "stock bajo", "ventas del mes", "cobranza", "accesos rapidos", "actividad", "volver al inicio", "logo"],
                [DashboardVer], [Inicio],
                "~/Views/Ayuda/Guias/Inicio/_InicioPanel.cshtml", "inicio-panel", [],
                [VistaInicio, "Controllers/DashboardController.cs", "Services/DashboardService.cs"]),
            new("notificaciones", Clave, "Ver tus avisos (la campana)",
                "Ver los avisos del sistema, marcarlos como leídos y sacarlos de la lista.",
                ["notificaciones", "avisos", "campana", "alertas", "sin leer", "marcar como leida", "eliminar aviso", "caja abierta",
                 "cierre de caja", "diferencia de caja", "dolar"],
                [NotificacionesVer], [Inicio],
                "~/Views/Ayuda/Guias/Inicio/_Notificaciones.cshtml", null, [],
                ["Views/Shared/_Layout.cshtml", "wwwroot/js/notificaciones.js", "Controllers/NotificacionController.cs"]),
            new("tickets-reportar", Clave, "Avisar un problema o pedir una mejora",
                "Mandar un reporte de un error o un pedido de mejora desde la pantalla donde pasó.",
                ["reportar", "incidencia", "incidente", "error", "falla", "problema", "no funciona", "mejora", "pedido", "sugerencia", "ticket",
                 "captura", "adjuntar"],
                [TicketsCrear], [Inicio, TicketIndex],
                "~/Views/Ayuda/Guias/Inicio/_ReportarIncidencia.cshtml", null, [],
                ["Views/Shared/_TicketModal.cshtml", "wwwroot/js/ticket-modal.js", "Views/Shared/_TicketPanel.cshtml", "Controllers/TicketApiController.cs"]),
            new("tickets-seguir", Clave, "Seguir un reporte",
                "Encontrar un ticket, ver en qué estado está, cambiarlo y sumarle tareas o archivos.",
                ["tickets", "incidentes", "reporte", "estado", "pendiente", "en curso", "resuelto", "cancelado", "reabrir", "seguimiento",
                 "buscar ticket", "adjuntos", "checklist"],
                [TicketsVer], [TicketIndex, TicketDetalle],
                "~/Views/Ayuda/Guias/Inicio/_SeguirTickets.cshtml", null, [],
                [VistaTickets, "Views/Ticket/Details_tw.cshtml", "Views/Shared/_TicketPanel.cshtml", "wwwroot/js/ticket-panel.js", "Services/TicketService.cs"]),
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
                "~/Views/Ayuda/Guias/Inicio/_EliminarTicket.cshtml", null, [],
                [VistaTickets, "Views/Ticket/Details_tw.cshtml", "Controllers/TicketController.cs (Delete)"]),
            // Sin permisos: cualquiera con sesión tiene notas rápidas (NotaRapidaApiController no pide permiso).
            new("notas-rapidas", CatalogoAyuda.ModuloGeneral, "Anotar algo para no olvidarte (notas rápidas)",
                "Escribir notas personales y listas para tildar, desde cualquier pantalla o desde el Inicio.",
                ["notas", "notas rapidas", "anotador", "recordatorio", "checklist", "lista", "tareas", "pendientes", "tildar", "borrar nota"],
                [], [Inicio],
                "~/Views/Ayuda/Guias/Inicio/_NotasRapidas.cshtml", null, [],
                ["Views/Shared/_NotasRapidasPanel.cshtml", "wwwroot/js/notas-rapidas.js", "Controllers/NotaRapidaApiController.cs"])
        ];
    }
}
