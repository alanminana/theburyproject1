namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías y recorridos de Cajas (apertura, movimientos, turno, cierre, dólares billete, administración e historial).
    /// <see cref="CatalogoAyuda"/> los junta con los demás módulos. Matriz y motivos de cada tarea sin recorrido:
    /// <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>.
    /// </summary>
    internal static class AyudaCaja
    {
        public const string Clave = "caja";

        private static readonly PermisoAyuda CajaVer = new("caja", "view");
        private static readonly PermisoAyuda CajaAbrir = new("caja", "open");
        private static readonly PermisoAyuda CajaMovimientos = new("caja", "movements");
        private static readonly PermisoAyuda CajaCerrar = new("caja", "close");
        private static readonly PermisoAyuda CajaDolares = new("caja", "dolares");
        private static readonly PermisoAyuda CajaCrear = new("caja", "create");
        private static readonly PermisoAyuda CajaEditar = new("caja", "update");
        private static readonly PermisoAyuda CajaEliminar = new("caja", "delete");

        private static readonly PantallaAyuda CajaIndex = new("Caja", "Index");
        private static readonly PantallaAyuda Abrir = new("Caja", "Abrir");
        private static readonly PantallaAyuda Movimiento = new("Caja", "RegistrarMovimiento");
        private static readonly PantallaAyuda Turno = new("Caja", "DetallesApertura");
        private static readonly PantallaAyuda Cerrar = new("Caja", "Cerrar");
        private static readonly PantallaAyuda Historial = new("Caja", "Historial");
        private static readonly PantallaAyuda DetalleCierre = new("Caja", "DetallesCierre");
        private static readonly PantallaAyuda Cheques = new("Caja", "Cheques");
        private static readonly PantallaAyuda DolaresMovimiento = new("CajaDolares", "RegistrarMovimiento");
        private static readonly PantallaAyuda DolaresTrasladar = new("CajaDolares", "Trasladar");
        private static readonly PantallaAyuda DolaresRecibir = new("CajaDolares", "Recibir");

        private const string VistaIndex = "Views/Caja/Index_tw.cshtml";
        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"caja-{nombre}\"]";

        public static readonly ModuloAyuda Modulo = new(Clave, "Cajas", "account_balance_wallet",
            "Cómo abrir la caja, anotar lo que entra y sale, seguir el turno y cerrarla con el arqueo.");

        // Todos empiezan en «Cajas» (la tarjeta o la lista de la caja), porque las demás pantallas necesitan saber de qué caja o turno se trata.
        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            new("caja-abrir", "Abrir la caja", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, "Views/Caja/Abrir_tw.cshtml"],
                [
                    new(Ancla("abrir"), "Elegí la caja",
                        "En «Tus cajas», tocá «Abrir» en la caja que vas a usar. Si dice «Sin acceso», pedile al administrador que te habilite.",
                        AccionPaso.Tocar),
                    new(Ancla("abrir-caja"), "La caja",
                        "Revisá que sea la caja que vas a usar. Solo aparecen las libres en las que estás habilitado.",
                        AccionPaso.Completar, Pantalla: Abrir),
                    new("#caja-ultimo-cierre", "El último cierre",
                        "Acá ves lo que se contó la última vez que se cerró esta caja.", Opcional: true, Pantalla: Abrir),
                    new(Ancla("abrir-fondo"), "Fondo inicial",
                        "Contá el efectivo de la caja y escribilo. El sistema propone lo del último cierre y los botones de abajo ponen un importe redondo.",
                        AccionPaso.Completar, Pantalla: Abrir),
                    new(Ancla("abrir-dolares"), "Dólares billete",
                        "Si la caja empieza con dólares billete, escribí cuántos hay. Se cuentan aparte de los pesos.",
                        AccionPaso.Completar, Opcional: true, Pantalla: Abrir),
                    new(Ancla("abrir-observaciones"), "Observaciones",
                        "Si querés, anotá una novedad del día.", AccionPaso.Completar, Pantalla: Abrir),
                    new(Ancla("abrir-acciones"), "Abrir",
                        "Cuando esté todo, tocá «Abrir caja». El recorrido termina acá: abrís vos.", Pantalla: Abrir)
                ]),
            new("caja-registrar-movimiento", "Registrar un ingreso o un egreso", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, "Views/Caja/RegistrarMovimiento_tw.cshtml"],
                [
                    new(Ancla("movimiento"), "Abrí el movimiento",
                        "Tocá «Movimiento» en la tarjeta de tu caja abierta. También está «Nuevo movimiento» en el turno.", AccionPaso.Tocar),
                    new("#tipo-toggle", "Ingreso o egreso", "Tocá «Ingreso» si entra plata o «Egreso» si sale.",
                        AccionPaso.Completar, Pantalla: Movimiento),
                    new("#select-concepto", "Concepto", "Elegí qué es. La lista cambia según el tipo.",
                        AccionPaso.Completar, Pantalla: Movimiento),
                    new(Ancla("movimiento-monto"), "Monto", "Escribí cuánto es.", AccionPaso.Completar, Pantalla: Movimiento),
                    new(Ancla("movimiento-referencia"), "Comprobante", "Si hay un comprobante, anotá su número. Es opcional.",
                        AccionPaso.Completar, Pantalla: Movimiento),
                    new(Ancla("movimiento-descripcion"), "Descripción",
                        "Contá qué fue y por qué. Es obligatoria y sirve para entender el cierre.", AccionPaso.Completar, Pantalla: Movimiento),
                    new("#submit-btn", "Registrar",
                        "Cuando esté todo, tocá el botón de abajo. Un movimiento registrado no se borra ni se cambia. El recorrido termina acá.",
                        Pantalla: Movimiento)
                ]),
            new("caja-seguir-turno", "Seguir el turno", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, "Views/Caja/DetallesApertura_tw.cshtml", "Views/Caja/_ConciliacionCards.cshtml",
                 "Views/Caja/_ConciliacionTabs.cshtml", "Views/Shared/Components/CajaDolares/Default.cshtml"],
                [
                    new(Ancla("ver-turno"), "Abrí el turno", "Tocá «Ver turno» en la tarjeta de la caja.", AccionPaso.Tocar),
                    new("[data-cc-cards]", "Los números del turno",
                        "«Caja esperada» es el efectivo que debería haber ahora. Las demás tarjetas muestran lo vendido, lo cobrado y lo pendiente.",
                        Pantalla: Turno),
                    new("[data-caja-dolares]", "Dólares billete", "Los dólares billete se llevan aparte. No se suman a los pesos.",
                        Opcional: true, Pantalla: Turno),
                    new(Ancla("turno-pestanas"), "Las pestañas",
                        "«Ventas», «Movimientos», «Conciliación» y «Auditoría» muestran cada parte del turno. En «Conciliación» hay una calculadora para contar billetes, que no guarda nada.",
                        Pantalla: Turno),
                    new(Ancla("turno-acciones"), "Imprimir y cerrar",
                        "«Imprimir» saca el turno en papel. Con el turno abierto también están «Nuevo movimiento» y «Cerrar caja». El recorrido termina acá.",
                        Pantalla: Turno)
                ]),
            new("caja-cerrar", "Cerrar la caja", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, "Views/Caja/Cerrar_tw.cshtml"],
                [
                    new(Ancla("cerrar"), "Empezá el cierre",
                        "Tocá «Cerrar caja» en la tarjeta de tu caja. Todavía no se cierra nada: primero se cuenta.", AccionPaso.Tocar),
                    new("#monto-esperado", "Lo que debería haber", "Es el efectivo que el sistema espera encontrar en la caja.", Pantalla: Cerrar),
                    new(Ancla("cerrar-contado"), "Lo que contaste", "Contá el efectivo y escribí el total.", AccionPaso.Completar, Pantalla: Cerrar),
                    new("[data-cierre-conteo]", "Contar billete por billete",
                        "Si preferís, abrí «Contar por denominación», cargá cuántos billetes hay de cada uno y tocá «Usar como efectivo contado».",
                        Pantalla: Cerrar),
                    new("#result", "La diferencia",
                        "Acá ves si está «Exacto» o si hay «Sobrante» o «Faltante». Si hay diferencia, aparece «Justificación de la diferencia» y tenés que escribir el motivo.",
                        Pantalla: Cerrar),
                    new(Ancla("cerrar-dolares"), "Dólares billete",
                        "Si el turno tuvo dólares, contalos acá. Si no tuvo y encontrás billetes, declaralos.", Pantalla: Cerrar),
                    new(Ancla("cerrar-notas"), "Notas",
                        "Si querés, anotá el detalle de los billetes y una novedad para quien abra después.", AccionPaso.Completar, Pantalla: Cerrar),
                    new(Ancla("cerrar-acciones"), "Cerrar",
                        "Cuando esté todo, tocá «Cerrar caja» y confirmá. El cierre no se puede deshacer. El recorrido termina acá: cerrás vos.",
                        Pantalla: Cerrar)
                ])
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("caja-abrir", Clave, "Abrir la caja",
                "Empezar el turno con el efectivo contado, para poder vender y cobrar.",
                ["abrir caja", "turno", "apertura", "fondo inicial", "efectivo", "empezar el dia", "caja cerrada", "no deja vender", "dolares billete"],
                [CajaAbrir], [CajaIndex, Abrir],
                "~/Views/Ayuda/Guias/Caja/_AbrirCaja.cshtml", "caja-abrir", [],
                ["Views/Caja/Abrir_tw.cshtml", "wwwroot/js/caja-abrir.js", VistaIndex, "Controllers/CajaController.cs (Abrir)", "Services/CajaService.cs"]),
            new("caja-registrar-movimiento", Clave, "Registrar un ingreso o un egreso de la caja",
                "Anotar plata que entra o sale de la caja fuera de una venta: un gasto, una extracción, un depósito.",
                ["movimiento", "ingreso", "egreso", "gasto", "extraccion", "deposito", "retiro", "ajuste", "concepto", "caja chica", "sacar plata"],
                [CajaMovimientos], [CajaIndex, Movimiento, Turno],
                "~/Views/Ayuda/Guias/Caja/_RegistrarMovimiento.cshtml", "caja-registrar-movimiento", [],
                ["Views/Caja/RegistrarMovimiento_tw.cshtml", "wwwroot/js/caja-registrar-movimiento.js", "Helpers/ConceptosMovimientoCajaManual.cs",
                 "Controllers/CajaController.cs (RegistrarMovimiento)"]),
            new("caja-seguir-turno", Clave, "Seguir el turno de caja",
                "Ver lo vendido, lo cobrado, los movimientos y el efectivo que debería haber en la caja.",
                ["turno", "ver turno", "caja esperada", "efectivo esperado", "conciliacion", "movimientos", "ventas del turno", "auditoria",
                 "imprimir turno", "contar billetes"],
                [CajaVer], [CajaIndex, Turno],
                "~/Views/Ayuda/Guias/Caja/_SeguirTurno.cshtml", "caja-seguir-turno", [],
                ["Views/Caja/DetallesApertura_tw.cshtml", "Views/Caja/_ConciliacionCards.cshtml", "Views/Caja/_ConciliacionTabs.cshtml",
                 "wwwroot/js/caja-conciliacion.js"]),
            new("caja-cerrar", Clave, "Cerrar la caja con el arqueo",
                "Contar el efectivo, justificar la diferencia y terminar el turno. No se puede deshacer.",
                ["cerrar caja", "cierre", "arqueo", "contar", "diferencia", "faltante", "sobrante", "justificacion", "fin del dia", "billetes",
                 "denominacion", "dolares contados"],
                [CajaCerrar], [CajaIndex, Cerrar, Turno],
                "~/Views/Ayuda/Guias/Caja/_CerrarCaja.cshtml", "caja-cerrar", [],
                ["Views/Caja/Cerrar_tw.cshtml", "Views/Caja/_ConteoDenominaciones.cshtml", "wwwroot/js/caja-cerrar.js",
                 "Controllers/CajaController.cs (Cerrar)", "Services/CajaService.cs (CerrarCajaAsync)"]),
            new("caja-turno-vencido", Clave, "Cerrar un turno que quedó abierto del día anterior",
                "Qué hacer cuando la caja no se cerró ayer y hoy no deja vender ni cobrar.",
                ["turno vencido", "vencida", "dia anterior", "caja abierta ayer", "no deja vender", "bloqueo", "olvide cerrar", "cerrar ayer"],
                [CajaCerrar], [CajaIndex, Turno, Cerrar],
                "~/Views/Ayuda/Guias/Caja/_TurnoVencido.cshtml", null, [],
                [VistaIndex, "Views/Caja/DetallesApertura_tw.cshtml", "Services/CajaService.cs (EsAperturaVencida)"]),
            new("caja-dolares-billete", Clave, "Dólares billete en el turno",
                "Registrar movimientos en dólares, pasarlos a otra caja y resolver los cobros en dólares pendientes.",
                ["dolares", "dolares billete", "usd", "movimiento en dolares", "traslado", "trasladar", "recibir dolares", "cobro en dolares",
                 "descartar", "en transito", "anular traslado"],
                [CajaDolares, CajaMovimientos], [CajaIndex, Turno, DolaresMovimiento, DolaresTrasladar, DolaresRecibir],
                "~/Views/Ayuda/Guias/Caja/_DolaresBillete.cshtml", null, [],
                ["Views/Shared/Components/CajaDolares/Default.cshtml", "Views/CajaDolares/RegistrarMovimiento_tw.cshtml",
                 "Views/CajaDolares/Trasladar_tw.cshtml", "Views/CajaDolares/Recibir_tw.cshtml", "Services/Moneda/CajaDolares.cs"]),
            new("caja-administrar", Clave, "Crear, cambiar o dar de baja una caja",
                "Crear cajas, elegir quién las usa, archivarlas, reactivarlas o eliminarlas.",
                ["nueva caja", "crear caja", "editar caja", "usuarios habilitados", "asignar cajero", "archivar", "archivadas", "reactivar",
                 "eliminar caja", "codigo", "sucursal"],
                [CajaCrear, CajaEditar, CajaEliminar], [CajaIndex],
                "~/Views/Ayuda/Guias/Caja/_AdministrarCajas.cshtml", null, [],
                [VistaIndex, "Views/Caja/_CreateModal_tw.cshtml", "Views/Caja/_EditModal_tw.cshtml", "wwwroot/js/caja-index.js"]),
            new("caja-historial-cheques", Clave, "Consultar cierres anteriores y cheques recibidos",
                "Buscar un cierre, ver su detalle e imprimirlo, y revisar los cheques recibidos.",
                ["historial", "cierres anteriores", "cierre de ayer", "diferencias", "sobrantes", "faltantes", "exactitud", "cheques",
                 "cheques recibidos", "vencimiento", "imprimir cierre"],
                [CajaVer], [CajaIndex, Historial, DetalleCierre, Cheques],
                "~/Views/Ayuda/Guias/Caja/_HistorialYCheques.cshtml", null, [],
                ["Views/Caja/Historial_tw.cshtml", "Views/Caja/DetallesCierre_tw.cshtml", "Views/Caja/Cheques_tw.cshtml"])
        ];
    }
}
