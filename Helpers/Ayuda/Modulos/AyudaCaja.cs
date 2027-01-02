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

        private const string VistaTurno = "Views/Caja/DetallesApertura_tw.cshtml";
        private const string VistaDolares = "Views/Shared/Components/CajaDolares/Default.cshtml";

        private static readonly PasoRecorrido VerTurno =
            new(Ancla("ver-turno"), "Abrí el turno", "Tocá «Ver turno» en la tarjeta de tu caja.", AccionPaso.Tocar);

        private static readonly PasoRecorrido EditarCaja =
            new(Ancla("editar"), "Editar la caja",
                "En «Tus cajas», tocá «Editar» en la fila de la caja. Con un turno abierto «Editar» se ve apagado: cambiala cuando esté cerrada.",
                AccionPaso.Tocar);

        private static readonly PasoRecorrido GuardarCaja =
            new(Ancla("form-guardar"), "Guardar", "Tocá «Guardar cambios». El recorrido termina acá: guardás vos.");

        public static readonly ModuloAyuda Modulo = new(Clave, "Cajas", "account_balance_wallet",
            "Cómo abrir la caja, anotar lo que entra y sale, seguir el turno y cerrarla con el arqueo.");

        // Todos empiezan en «Cajas» (la tarjeta o la lista de la caja), porque las demás pantallas necesitan saber de qué caja o turno se trata.
        // Cada función de la guía tiene su recorrido (cobertura.md, sección 5).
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
                ],
                PermisosTarea: [CajaAbrir],
                Requisito: new("al menos una caja creada que no esté abierta", "caja-crear")),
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
                ],
                PermisosTarea: [CajaMovimientos],
                Requisito: new("una caja abierta", "caja-abrir")),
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
                ],
                Requisito: new("una caja abierta", "caja-abrir")),
            new("caja-cerrar", "Cerrar la caja", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, "Views/Caja/Cerrar_tw.cshtml"],
                [
                    new(Ancla("cerrar"), "Empezá el cierre",
                        "Tocá «Cerrar caja» en la tarjeta de tu caja. Todavía no se cierra nada: primero se cuenta.", AccionPaso.Tocar),
                    new(Ancla("cerrar-contado"), "Lo que contaste",
                        "Arriba, «Caja física esperada» es lo que debería haber. Contá el efectivo y escribí el total acá.",
                        AccionPaso.Completar, Pantalla: Cerrar),
                    new("[data-cierre-conteo]", "Contar billete por billete",
                        "Si preferís, abrí «Contar por denominación», cargá cuántos billetes hay de cada uno y tocá «Usar como efectivo contado».",
                        AccionPaso.Completar, Pantalla: Cerrar),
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
                ],
                PermisosTarea: [CajaCerrar],
                Requisito: new("una caja abierta", "caja-abrir")),
            new("caja-turno-vencido", "Cerrar un turno vencido", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, "Views/Caja/Cerrar_tw.cshtml"],
                [
                    new(Ancla("ver-vencidos"), "Los turnos vencidos",
                        "Si una caja quedó abierta desde el día anterior, arriba aparece un aviso. Tocá «Ver turnos vencidos».", AccionPaso.Tocar),
                    new(Ancla("vencida"), "La caja vencida",
                        "Su tarjeta dice «Vencida». Hasta cerrarla, esa caja no sirve para vender, cobrar cuotas ni registrar movimientos."),
                    new(Ancla("cerrar-vencida"), "Empezá el cierre",
                        "Tocá «Cerrar caja» en esa tarjeta. Todavía no se cierra nada: primero se cuenta.", AccionPaso.Tocar),
                    new(Ancla("cerrar-contado"), "Lo que hay hoy",
                        "Contá el efectivo que hay hoy en la caja y escribí el total: es lo que queda como cierre de ese turno.",
                        AccionPaso.Completar, Pantalla: Cerrar),
                    new(Ancla("cerrar-acciones"), "Cerrar",
                        "Si hay diferencia, escribí la justificación. Después tocá «Cerrar caja» y confirmá. El cierre no se puede deshacer. El recorrido termina acá: cerrás vos.",
                        Pantalla: Cerrar)
                ],
                PermisosTarea: [CajaCerrar],
                Requisito: new("una caja que quedó abierta desde un día anterior")),

            // Dólares billete: todo pasa por el turno (DetallesApertura) y el bloque del componente CajaDolares, que no lleva anclas propias.
            new("caja-dolares-movimiento", "Registrar un movimiento en dólares", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, VistaTurno, VistaDolares, "Views/CajaDolares/RegistrarMovimiento_tw.cshtml"],
                [
                    VerTurno,
                    new("[data-caja-dolares]", "Dólares billete",
                        "Tocá «Movimiento en dólares», en el bloque «Dólares billete».", AccionPaso.Tocar, Pantalla: Turno),
                    new(Ancla("dolares-tipo"), "Ingreso o egreso", "Elegí «Ingreso» si entran dólares o «Egreso» si salen.",
                        AccionPaso.Completar, Pantalla: DolaresMovimiento),
                    new(Ancla("dolares-importe"), "Concepto e importe", "Elegí el «Concepto» y escribí el «Importe» en dólares.",
                        AccionPaso.Completar, Pantalla: DolaresMovimiento),
                    new(Ancla("dolares-descripcion"), "Descripción", "Contá qué fue. La «Descripción» es obligatoria.",
                        AccionPaso.Completar, Pantalla: DolaresMovimiento),
                    new(Ancla("dolares-registrar"), "Registrar",
                        "Tocá «Registrar». Los dólares se llevan aparte de los pesos. El recorrido termina acá: registrás vos.",
                        Pantalla: DolaresMovimiento)
                ],
                PermisosTarea: [CajaMovimientos, CajaDolares],
                Requisito: new("una caja abierta", "caja-abrir")),
            new("caja-dolares-trasladar", "Trasladar dólares a otra caja", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, VistaTurno, VistaDolares, "Views/CajaDolares/Trasladar_tw.cshtml"],
                [
                    VerTurno,
                    new("[data-caja-dolares]", "Dólares billete",
                        "Tocá «Trasladar a otra caja», en el bloque «Dólares billete».", AccionPaso.Tocar, Pantalla: Turno),
                    new(Ancla("dolares-destino"), "Adónde y cuánto", "Elegí la «Caja destino» y escribí cuántos dólares trasladás.",
                        AccionPaso.Completar, Pantalla: DolaresTrasladar),
                    new(Ancla("dolares-motivo"), "Motivo", "Escribí el «Motivo». Queda registrado en las dos cajas.",
                        AccionPaso.Completar, Pantalla: DolaresTrasladar),
                    new(Ancla("dolares-enviar"), "Enviar",
                        "Tocá «Enviar traslado». Los dólares quedan en tránsito hasta que la otra caja los recibe. El recorrido termina acá: enviás vos.",
                        Pantalla: DolaresTrasladar)
                ],
                PermisosTarea: [CajaMovimientos, CajaDolares],
                Requisito: new("una caja abierta con dólares billete y otra caja activa", "caja-abrir")),
            new("caja-dolares-recibir-traslado", "Recibir dólares de otra caja", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, VistaTurno, VistaDolares],
                [
                    VerTurno,
                    new("[data-traslados-en-transito]", "Dólares en tránsito",
                        "Acá están los traslados que salieron de una caja y todavía no llegaron a la otra. No bloquean el cierre.", Pantalla: Turno),
                    new(Ancla("dolares-traslado-recibir"), "Recibir",
                        "Contá los billetes y, si está bien, tocá «Recibir» en el traslado que llega a tu caja. El recorrido termina acá: recibís vos.",
                        Pantalla: Turno)
                ],
                PermisosTarea: [CajaMovimientos, CajaDolares],
                Requisito: new("una caja abierta con dólares en camino desde otra caja", "caja-dolares-trasladar")),
            new("caja-dolares-anular-traslado", "Anular un traslado de dólares", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, VistaTurno, VistaDolares],
                [
                    VerTurno,
                    new(Ancla("dolares-traslado-anular"), "El motivo",
                        "En el traslado que enviaste y todavía no se recibió, escribí el «Motivo para anular».", AccionPaso.Completar, Pantalla: Turno),
                    new(Ancla("dolares-traslado-anular"), "Anular",
                        "Tocá «Anular y reintegrar»: los dólares vuelven a tu caja. No se deshace. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: Turno)
                ],
                PermisosTarea: [CajaMovimientos, CajaDolares],
                Requisito: new("una caja abierta con un traslado de dólares enviado y todavía sin recibir", "caja-dolares-trasladar")),
            new("caja-dolares-recibir-cobro", "Completar un cobro en dólares", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, VistaTurno, VistaDolares, "Views/CajaDolares/Recibir_tw.cshtml"],
                [
                    VerTurno,
                    // El enlace de la operación y no el recuadro: tocar el recuadro no lleva a ningún lado.
                    new(Ancla("dolares-cobro-pendiente"), "Cobros sin completar",
                        "La caja no se puede cerrar con un cobro en dólares sin completar. Tocá la operación pendiente.", AccionPaso.Tocar,
                        Pantalla: Turno),
                    new(Ancla("dolares-recibidos"), "Lo que te dieron",
                        "Escribí los «Dólares recibidos». Abajo ves el equivalente en pesos y el vuelto.", AccionPaso.Completar,
                        Pantalla: DolaresRecibir),
                    new(Ancla("dolares-recibir"), "Recibir",
                        "Tocá «Recibir dólares». El recorrido termina acá: registrás vos.", Pantalla: DolaresRecibir)
                ],
                PermisosTarea: [CajaMovimientos, CajaDolares],
                Requisito: new("una caja abierta con un cobro en dólares sin completar", "venta-recibir-dolares")),
            // Sin caja.dolares también se resuelve el pendiente (se cobró en pesos): el bloque muestra el descarte en lugar de «Recibir».
            new("caja-dolares-descartar", "Descartar un cobro en dólares", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, VistaTurno, VistaDolares],
                [
                    VerTurno,
                    new("[data-cobro-dolares-descartar]", "El motivo",
                        "Si el cliente pagó en pesos lo que faltaba, escribí el «Motivo del descarte».", AccionPaso.Completar, Pantalla: Turno),
                    new("[data-cobro-dolares-descartar]", "Descartar",
                        "Tocá «Se cobró en pesos: descartar». No se deshace. El recorrido termina acá: lo confirmás vos.", Pantalla: Turno)
                ],
                PermisosTarea: [CajaMovimientos],
                Requisito: new("una caja abierta con un cobro en dólares sin completar", "caja-abrir")),

            // Administrar las cajas: «Tus cajas» y el panel lateral de alta y edición (se carga al tocar el botón).
            new("caja-crear", "Crear una caja", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, "Views/Caja/_CreateModal_tw.cshtml"],
                [
                    new("[data-caja-open-create]", "Nueva caja",
                        "Tocá «Nueva caja». Si todavía no hay ninguna, el botón es «Crear primera caja». Se abre un panel al costado.",
                        AccionPaso.Tocar),
                    new(Ancla("form-datos"), "Código y nombre",
                        "Escribí el «Código», por ejemplo CAJA-01, y el «Nombre». El código no puede repetirse.", AccionPaso.Completar),
                    new(Ancla("form-activa"), "Caja activa", "Dejá encendido «Caja activa» para poder abrirla.", AccionPaso.Completar),
                    new(Ancla("form-guardar"), "Crear",
                        "Tocá «Crear caja». Crearla no abre ningún turno. El recorrido termina acá: creás vos.")
                ],
                // «Nueva caja», «Editar» y el «Más» de la fila los ve quien administra cajas (Administrador, SuperAdmin o caja.update: EsAdminCaja).
                PermisosTarea: [CajaCrear, CajaEditar]),
            new("caja-editar", "Elegir quién usa una caja", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, "Views/Caja/_EditModal_tw.cshtml"],
                [
                    EditarCaja,
                    new(Ancla("form-usuarios"), "Usuarios habilitados",
                        "Marcá a las personas que pueden abrir y operar esta caja. Sin nadie marcado, solo un administrador puede operarla.",
                        AccionPaso.Completar),
                    new(Ancla("form-datos"), "Los datos", "Si hace falta, cambiá también el «Código» o el «Nombre».", AccionPaso.Completar),
                    GuardarCaja
                ],
                PermisosTarea: [CajaEditar],
                Requisito: new("al menos una caja creada que no esté abierta", "caja-crear")),
            new("caja-archivar", "Archivar una caja", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, "Views/Caja/_EditModal_tw.cshtml"],
                [
                    EditarCaja,
                    new(Ancla("form-activa"), "Caja activa",
                        "Apagá «Caja activa». La caja pasa a «Archivadas»: ya no se puede abrir, pero su historial queda.", AccionPaso.Completar),
                    GuardarCaja
                ],
                PermisosTarea: [CajaEditar],
                Requisito: new("al menos una caja creada que no esté abierta", "caja-crear")),
            new("caja-reactivar", "Reactivar una caja archivada", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, "Views/Caja/_EditModal_tw.cshtml"],
                [
                    // «Mostrar» filtra en el navegador (caja-index.js): «Aplicar filtros» no envía nada y anda durante el recorrido.
                    new(Ancla("filtros"), "Más filtros", "En «Tus cajas», tocá «Más filtros».", AccionPaso.Tocar),
                    new("#caja-filtros", "Las archivadas",
                        "En «Mostrar» elegí «Archivadas» y tocá «Aplicar filtros»: la lista muestra las cajas que dejaron de usarse. Después tocá «Siguiente».",
                        AccionPaso.Completar),
                    new(Ancla("reactivar"), "Reactivar", "Tocá «Reactivar» en la caja. Se abre su edición.", AccionPaso.Tocar),
                    new(Ancla("form-activa"), "Caja activa", "Encendé «Caja activa».", AccionPaso.Completar),
                    GuardarCaja
                ],
                PermisosTarea: [CajaEditar],
                Requisito: new("al menos una caja archivada", "caja-archivar")),
            new("caja-eliminar", "Eliminar una caja", Introduccion, CajaIndex, [CajaVer], [VistaIndex],
                [
                    new(Ancla("tus-cajas"), "Elegí la caja",
                        "En «Tus cajas», buscá la caja que vas a eliminar. Si tuvo movimientos, mejor archivala: apagá «Caja activa» en su edición.",
                        AccionPaso.Completar),
                    new(Ancla("mas"), "Más", "Tocá «Más» en la fila de la caja.", AccionPaso.Tocar),
                    new(Ancla("eliminar"), "Eliminar",
                        "Tocá «Eliminar» y confirmá. No se deshace: la caja sale de la lista para siempre y sus cierres no se borran. Una archivada se elimina con «Eliminar permanentemente», en su «Más», después de elegir «Archivadas» en «Mostrar». El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [CajaEliminar, CajaEditar],
                Requisito: new("al menos una caja creada que no esté abierta", "caja-crear")),

            new("caja-historial", "Ver un cierre anterior", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, "Views/Caja/Historial_tw.cshtml", "Views/Caja/DetallesCierre_tw.cshtml"],
                [
                    new(Ancla("historial"), "Historial de cierres", "Tocá «Historial de cierres».", AccionPaso.Tocar),
                    new(Ancla("historial-totales"), "Los totales",
                        "Arriba ves los totales del período: «Cierres del período», «Exactitud», «Sobrantes» y «Faltantes».", Pantalla: Historial),
                    // «Más filtros» se explica sin abrirlo, como en Proveedores: el panel es un popover (capa superior), en un celular el globo
                    // quedaba debajo, y «Aplicar filtros» envía el formulario, que el recorrido no deja enviar.
                    new(Ancla("historial-filtros"), "Caja y fechas",
                        "Para buscar un cierre en particular, en «Más filtros» elegís la «Caja» y las fechas «Desde» y «Hasta», y tocás «Aplicar filtros». Cada filtro aplicado queda arriba de la lista: tocalo para quitarlo.",
                        Pantalla: Historial),
                    new(Ancla("historial-ver"), "Ver el cierre",
                        "Tocá «Ver» en la fila del cierre.", AccionPaso.Tocar, Pantalla: Historial),
                    new("[data-caja-print]", "El cierre",
                        "Muestra lo esperado, lo contado y la diferencia, con las mismas pestañas del turno, y no se puede cambiar. «Imprimir» lo saca en papel. El recorrido termina acá.",
                        Pantalla: DetalleCierre)
                ],
                Requisito: new("al menos un cierre de caja", "caja-cerrar")),
            new("caja-cheques", "Ver los cheques recibidos", Introduccion, CajaIndex, [CajaVer],
                [VistaIndex, "Views/Caja/Cheques_tw.cshtml"],
                [
                    new("[data-caja-cheques-link]", "Cheques recibidos", "Tocá «Cheques recibidos».", AccionPaso.Tocar),
                    new(Ancla("cheques-totales"), "Los totales",
                        "Arriba ves el «Total en cheques» y cuántos están «Por vencer / vencidos».", Pantalla: Cheques),
                    new(Ancla("cheques-lista"), "La lista",
                        "Ordenada por vencimiento. Es solo informativa: los cheques no entran al efectivo de la caja. El recorrido termina acá.",
                        Pantalla: Cheques)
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
                "~/Views/Ayuda/Guias/Caja/_TurnoVencido.cshtml", "caja-turno-vencido", [],
                [VistaIndex, "Views/Caja/DetallesApertura_tw.cshtml", "Services/CajaService.cs (EsAperturaVencida)"]),
            new("caja-dolares-billete", Clave, "Dólares billete en el turno",
                "Registrar movimientos en dólares, pasarlos a otra caja y resolver los cobros en dólares pendientes.",
                ["dolares", "dolares billete", "usd", "movimiento en dolares", "traslado", "trasladar", "recibir dolares", "cobro en dolares",
                 "descartar", "en transito", "anular traslado"],
                [CajaDolares, CajaMovimientos], [CajaIndex, Turno, DolaresMovimiento, DolaresTrasladar, DolaresRecibir],
                "~/Views/Ayuda/Guias/Caja/_DolaresBillete.cshtml", "caja-dolares-movimiento", [],
                ["Views/Shared/Components/CajaDolares/Default.cshtml", "Views/CajaDolares/RegistrarMovimiento_tw.cshtml",
                 "Views/CajaDolares/Trasladar_tw.cshtml", "Views/CajaDolares/Recibir_tw.cshtml", "Services/Moneda/CajaDolares.cs"],
                OtrosRecorridos: ["caja-dolares-trasladar", "caja-dolares-recibir-traslado", "caja-dolares-anular-traslado",
                    "caja-dolares-recibir-cobro", "caja-dolares-descartar"]),
            new("caja-administrar", Clave, "Crear, cambiar o dar de baja una caja",
                "Crear cajas, elegir quién las usa, archivarlas, reactivarlas o eliminarlas.",
                ["nueva caja", "crear caja", "editar caja", "usuarios habilitados", "asignar cajero", "archivar", "archivadas", "reactivar",
                 "eliminar caja", "codigo", "sucursal"],
                [CajaCrear, CajaEditar, CajaEliminar], [CajaIndex],
                "~/Views/Ayuda/Guias/Caja/_AdministrarCajas.cshtml", "caja-crear", [],
                [VistaIndex, "Views/Caja/_CreateModal_tw.cshtml", "Views/Caja/_EditModal_tw.cshtml", "wwwroot/js/caja-index.js"],
                OtrosRecorridos: ["caja-editar", "caja-archivar", "caja-reactivar", "caja-eliminar"]),
            new("caja-historial-cheques", Clave, "Consultar cierres anteriores y cheques recibidos",
                "Buscar un cierre, ver su detalle e imprimirlo, y revisar los cheques recibidos.",
                ["historial", "cierres anteriores", "cierre de ayer", "diferencias", "sobrantes", "faltantes", "exactitud", "cheques",
                 "cheques recibidos", "vencimiento", "imprimir cierre"],
                [CajaVer], [CajaIndex, Historial, DetalleCierre, Cheques],
                "~/Views/Ayuda/Guias/Caja/_HistorialYCheques.cshtml", "caja-historial", [],
                ["Views/Caja/Historial_tw.cshtml", "Views/Caja/DetallesCierre_tw.cshtml", "Views/Caja/Cheques_tw.cshtml"],
                OtrosRecorridos: ["caja-cheques"])
        ];
    }
}
