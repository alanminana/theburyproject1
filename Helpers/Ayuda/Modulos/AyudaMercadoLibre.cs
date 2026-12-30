namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías y recorridos de Mercado Libre (panel y modo, conexión, publicaciones, borradores, órdenes, atención, aumentos y configuración).
    /// <see cref="CatalogoAyuda"/> los junta con los demás módulos. Cada función tiene su recorrido; ninguno toca un botón que envía: los que
    /// terminan en uno (conectar, sincronizar, crear venta, finalizar, aplicar un lote, activar el modo real…) lo señalan sin tocarlo.
    /// Matriz: <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>.
    /// </summary>
    internal static class AyudaMercadoLibre
    {
        public const string Clave = "mercadolibre";

        private static readonly PermisoAyuda MlVer = new("mercadolibre", "view");
        private static readonly PermisoAyuda MlConectar = new("mercadolibre", "connect");
        private static readonly PermisoAyuda MlSync = new("mercadolibre", "sync");
        private static readonly PermisoAyuda MlVincular = new("mercadolibre", "link");
        private static readonly PermisoAyuda MlOrdenes = new("mercadolibre", "orders");
        private static readonly PermisoAyuda MlConfig = new("mercadolibre", "config");
        private static readonly PermisoAyuda MlModoReal = new("mercadolibre", "realmode");

        private static readonly PantallaAyuda Panel = new("MercadoLibre", "Dashboard");
        private static readonly PantallaAyuda Conexion = new("MercadoLibre", "Index");
        private static readonly PantallaAyuda Publicaciones = new("MercadoLibre", "Listings");
        private static readonly PantallaAyuda Publicacion = new("MercadoLibre", "Listing");
        private static readonly PantallaAyuda Borradores = new("MercadoLibre", "Borradores");
        private static readonly PantallaAyuda Borrador = new("MercadoLibre", "Borrador");
        private static readonly PantallaAyuda Ordenes = new("MercadoLibre", "Ordenes");
        private static readonly PantallaAyuda Orden = new("MercadoLibre", "Orden");
        private static readonly PantallaAyuda Preguntas = new("MercadoLibre", "Preguntas");
        private static readonly PantallaAyuda Pregunta = new("MercadoLibre", "Pregunta");
        private static readonly PantallaAyuda Mensajes = new("MercadoLibre", "Mensajes");
        private static readonly PantallaAyuda Aumentos = new("MercadoLibre", "Aumentos");
        private static readonly PantallaAyuda AumentoNuevo = new("MercadoLibre", "AumentoNuevo");
        private static readonly PantallaAyuda Aumento = new("MercadoLibre", "Aumento");
        private static readonly PantallaAyuda Configuracion = new("MercadoLibre", "Configuracion");
        private static readonly PantallaAyuda ModoReal = new("MercadoLibre", "ModoReal");

        private const string Vistas = "Views/MercadoLibre1/";
        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda ni envía nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"mercadolibre-{nombre}\"]";

        public static readonly ModuloAyuda Modulo = new(Clave, "Mercado Libre", "storefront",
            "Cómo conectar la cuenta, vincular y sincronizar las publicaciones, atender órdenes y preguntas, y cuándo algo llega de verdad a Mercado Libre.");

        private static readonly PantallaAyuda CrearProducto = new("MercadoLibre", "ListingCrearProducto");

        private static readonly string[] VistasConexion = [Vistas + "_MercadoLibre1Layout.cshtml", Vistas + "Dashboard.cshtml", Vistas + "Index.cshtml"];
        private static readonly string[] VistasPublicaciones = [Vistas + "Listings.cshtml", Vistas + "Listing.cshtml"];
        private static readonly string[] VistasBorradores = [Vistas + "Borradores.cshtml", Vistas + "Borrador.cshtml"];
        private static readonly string[] VistasOrdenes = [Vistas + "Ordenes.cshtml", Vistas + "Orden.cshtml"];
        private static readonly string[] VistasAumentos = [Vistas + "Aumentos.cshtml", Vistas + "Aumento.cshtml"];
        private static readonly string[] VistasConfiguracion =
            [Vistas + "Configuracion.cshtml", Vistas + "_MlModoOperacion.cshtml", Vistas + "_MlVolverSimulacion.cshtml", Vistas + "ModoReal.cshtml"];

        // La conexión no tiene nada que abrir sin enviar: se llega desde el panel por su pestaña.
        // El ancla está en las dos pestañas de la derecha (se arman en el mismo foreach); el motor resalta la primera visible, «Conexión»,
        // que se muestra siempre.
        private static readonly PasoRecorrido IrAConexion = new(Ancla("pestana-conexion"), "Conexión", "Tocá «Conexión», arriba.",
            AccionPaso.Tocar, Navega: true);
        private static readonly PasoRecorrido CuentaConectada = new(Ancla("cuenta"), "La cuenta",
            "Acá ves la cuenta conectada y cómo salió la última prueba de conexión.", Pantalla: Conexion);
        private static readonly PasoRecorrido AbrirPublicacion = new(Ancla("abrir-publicacion"), "Abrí la publicación",
            "Tocá el título de la publicación.", AccionPaso.Tocar);
        private static readonly PasoRecorrido AbrirBorrador = new(Ancla("abrir-borrador"), "Abrí el borrador", "Tocá el título del borrador.", AccionPaso.Tocar);
        private static readonly PasoRecorrido AbrirOrden = new(Ancla("orden-abrir"), "Abrí la orden", "Tocá la flecha de la orden.", AccionPaso.Tocar);
        private static readonly PasoRecorrido AbrirLote = new(Ancla("abrir-lote"), "Abrí el lote", "Tocá el nombre del lote.", AccionPaso.Tocar);
        private static readonly PasoRecorrido ModoDeOperacion = new("#modo-operacion", "El modo de ahora",
            "Acá ves si Mercado Libre está en simulación o en modo real, y los últimos cambios de modo.");

        // Empiezan en listados sin id. Ninguno cruza un formulario: el motor no deja enviar nada mientras corre. Los que terminan en un botón
        // que envía (conectar, sincronizar, crear venta, finalizar, aplicar un lote, activar el modo real…) lo señalan sin tocarlo.
        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            new("mercadolibre-panel", "Revisar el panel", Introduccion, Panel, [MlVer],
                [Vistas + "_MercadoLibre1Layout.cshtml", Vistas + "Dashboard.cshtml"],
                [
                    new("[data-ml-modo-chip]", "El modo",
                        "Arriba, siempre a la vista, el modo: en simulación nada llega a Mercado Libre; en modo real, sí."),
                    new(Ancla("panel-resumen"), "La cuenta",
                        "La cuenta conectada, el modo, la última importación, el último sync y el último error."),
                    new(Ancla("panel-bandeja"), "Lo que falta atender",
                        "Los avisos de lo que espera una acción. Si dice «Todo al día», no hay nada pendiente."),
                    new(Ancla("panel-tarjetas"), "Los números",
                        "Publicaciones, órdenes, preguntas, stock y liquidaciones. Cada tarjeta lleva a su lista."),
                    new(Ancla("panel-diagnostico"), "Más detalle", "Tocá «Diagnóstico avanzado».", AccionPaso.Tocar),
                    new(Ancla("panel-detalle"), "El detalle",
                        "Los números detallados, los avisos de Mercado Libre y los historiales. Es solo para consultar.")
                ]),

            // Conexión
            new("mercadolibre-conectar", "Conectar la cuenta", Introduccion, Panel, [MlVer], VistasConexion,
                [
                    IrAConexion,
                    new(Ancla("sin-configurar"), "Falta configurar",
                        "Si ves este aviso, todavía no se puede conectar: primero hay que configurar la aplicación de Mercado Libre.",
                        Opcional: true, Pantalla: Conexion),
                    new(Ancla("conectar"), "Conectar",
                        "Tocá «Conectar Mercado Libre»: te lleva a Mercado Libre para entrar con la cuenta del vendedor y autorizar al sistema. El recorrido termina acá: lo autorizás vos.",
                        Pantalla: Conexion)
                ],
                PermisosTarea: [MlConectar]),
            new("mercadolibre-probar-conexion", "Probar la conexión", Introduccion, Panel, [MlVer], VistasConexion,
                [
                    IrAConexion,
                    CuentaConectada,
                    new(Ancla("probar"), "Probar",
                        "Tocá «Probar conexión»: le pregunta a Mercado Libre si la cuenta sigue autorizada y anota el resultado. El recorrido termina acá: la probás vos.",
                        Pantalla: Conexion)
                ],
                PermisosTarea: [MlConectar],
                Requisito: new("una cuenta de Mercado Libre conectada", "mercadolibre-conectar")),
            new("mercadolibre-importar-publicaciones", "Traer las publicaciones de la cuenta", Introduccion, Panel, [MlVer], VistasConexion,
                [
                    IrAConexion,
                    CuentaConectada,
                    new(Ancla("importar"), "Importar",
                        "Tocá «Importar publicaciones»: trae de Mercado Libre las publicaciones de la cuenta. Después las vinculás con sus productos. El recorrido termina acá: las traés vos.",
                        Pantalla: Conexion)
                ],
                PermisosTarea: [MlSync],
                Requisito: new("una cuenta de Mercado Libre conectada", "mercadolibre-conectar")),
            new("mercadolibre-desconectar", "Desconectar la cuenta", Introduccion, Panel, [MlVer], VistasConexion,
                [
                    IrAConexion,
                    CuentaConectada,
                    new(Ancla("desconectar"), "Desconectar",
                        "Tocá «Desconectar» y confirmá: el sistema deja de usar la cuenta. Para volver a usarla hay que conectarla de nuevo. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: Conexion)
                ],
                PermisosTarea: [MlConectar],
                Requisito: new("una cuenta de Mercado Libre conectada", "mercadolibre-conectar")),

            // Publicaciones
            new("mercadolibre-sincronizar", "Sincronizar el stock y el precio", Introduccion, Publicaciones, [MlVer],
                [Vistas + "Listings.cshtml"],
                [
                    new(Ancla("vinculadas"), "Las vinculadas",
                        "Tocá «Vinculadas». Solo las publicaciones vinculadas con un producto se pueden sincronizar.",
                        AccionPaso.Tocar, Navega: true),
                    new(Ancla("sync-tipo"), "Qué mandar",
                        "Elegí si mandás el stock y el precio, solo el stock o solo el precio.", AccionPaso.Completar),
                    new(Ancla("publicaciones"), "Marcá las publicaciones",
                        "Marcá la casilla de cada publicación que querés sincronizar.", AccionPaso.Completar, Opcional: true),
                    new("#syncPrev", "Previsualizar",
                        "Tocá «Previsualizar sync» para ver los cambios antes de mandarlos. En simulación, «Simular sync» no envía nada; en modo real, «Aplicar sync» los manda a Mercado Libre. El recorrido termina acá.")
                ],
                PermisosTarea: [MlSync]),
            new("mercadolibre-vincular", "Vincular una publicación con su producto", Introduccion, Publicaciones, [MlVer],
                [Vistas + "Listings.cshtml"],
                [
                    new(Ancla("sin-vincular"), "Las sin vincular",
                        "Tocá «Sin vincular» para ver las publicaciones que todavía no tienen su producto.", AccionPaso.Tocar, Navega: true),
                    new(Ancla("vincular"), "Elegí el producto",
                        "Si el sistema sugiere un producto, revisá que sea el mismo; si no, buscalo y elegilo. Después tocá «Vincular». El recorrido termina acá: lo vinculás vos.",
                        AccionPaso.Completar)
                ],
                PermisosTarea: [MlVincular],
                Requisito: new("una publicación sin vincular", "mercadolibre-importar-publicaciones")),
            new("mercadolibre-crear-producto", "Crear el producto de una publicación", Introduccion, Publicaciones, [MlVer],
                [Vistas + "Listings.cshtml", Vistas + "ListingCrearProducto.cshtml"],
                [
                    new(Ancla("sin-vincular"), "Las sin vincular",
                        "Tocá «Sin vincular» para ver las publicaciones que todavía no tienen su producto.", AccionPaso.Tocar, Navega: true),
                    new(Ancla("crear-producto"), "Crear producto",
                        "Si el producto todavía no existe en el sistema, tocá «Crear producto» en la fila de la publicación.", AccionPaso.Tocar),
                    new(Ancla("crear-producto-datos"), "Los datos",
                        "Revisá el código, el nombre, la categoría y la marca. El precio, el stock y el código vienen de la publicación: ajustalos si difieren.",
                        AccionPaso.Completar, Pantalla: CrearProducto),
                    new(Ancla("crear-producto-guardar"), "Crear y vincular",
                        "Tocá «Crear producto y vincular»: crea el producto y lo deja vinculado con la publicación. El recorrido termina acá: lo creás vos.",
                        Pantalla: CrearProducto)
                ],
                PermisosTarea: [MlVincular],
                Requisito: new("una publicación sin vincular", "mercadolibre-importar-publicaciones")),
            new("mercadolibre-desvincular", "Desvincular una publicación", Introduccion, Publicaciones, [MlVer],
                [Vistas + "Listings.cshtml"],
                [
                    new(Ancla("vinculadas"), "Las vinculadas", "Tocá «Vinculadas».", AccionPaso.Tocar, Navega: true),
                    new(Ancla("desvincular"), "Desvincular",
                        "Tocá «Desvincular producto» en la fila de la publicación y confirmá: queda sin producto y no se sincroniza hasta que la vincules de nuevo. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [MlVincular],
                Requisito: new("una publicación vinculada con su producto", "mercadolibre-vincular")),
            new("mercadolibre-pausar", "Pausar o reactivar una publicación", Introduccion, Publicaciones, [MlVer], VistasPublicaciones,
                [
                    AbrirPublicacion,
                    new(Ancla("estado"), "Pausar o reactivar",
                        "«Pausar publicación» deja de ofrecerla por un tiempo y «Reactivar publicación» la vuelve a ofrecer. El recorrido termina acá: lo decidís vos.",
                        Pantalla: Publicacion)
                ],
                PermisosTarea: [MlSync],
                Requisito: new("una publicación de Mercado Libre que no esté finalizada", "mercadolibre-importar-publicaciones")),
            new("mercadolibre-editar-publicacion", "Cambiar el título, el precio o el stock", Introduccion, Publicaciones, [MlVer],
                VistasPublicaciones,
                [
                    AbrirPublicacion,
                    new("#li-tab-editar", "Editar", "Tocá la pestaña «Editar».", AccionPaso.Tocar, Pantalla: Publicacion),
                    new(Ancla("editar"), "Los datos",
                        "Cambiá el título, el precio, el stock o el código del vendedor y tocá «Guardar cambios». El recorrido termina acá: guardás vos.",
                        AccionPaso.Completar, Pantalla: Publicacion)
                ],
                PermisosTarea: [MlSync],
                Requisito: new("al menos una publicación traída de Mercado Libre", "mercadolibre-importar-publicaciones")),
            new("mercadolibre-finalizar", "Finalizar una publicación", Introduccion, Publicaciones, [MlVer], VistasPublicaciones,
                [
                    AbrirPublicacion,
                    new(Ancla("finalizar"), "Finalizar",
                        "«Finalizar (irreversible)» cierra la publicación en Mercado Libre y no se puede volver a activar. Si solo querés dejar de venderla un tiempo, pausala. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: Publicacion)
                ],
                PermisosTarea: [MlSync],
                Requisito: new("una publicación de Mercado Libre que no esté finalizada", "mercadolibre-importar-publicaciones")),
            new("mercadolibre-aplicar-fotos", "Cambiar las fotos de una publicación", Introduccion, Publicaciones, [MlVer], VistasPublicaciones,
                [
                    AbrirPublicacion,
                    new("#li-tab-fotos", "Fotos", "Tocá la pestaña «Fotos».", AccionPaso.Tocar, Pantalla: Publicacion),
                    new(Ancla("fotos"), "Las fotos",
                        "Escribí la dirección de cada foto, una por línea, y tocá «Aplicar fotos». El recorrido termina acá: las aplicás vos.",
                        AccionPaso.Completar, Pantalla: Publicacion)
                ],
                PermisosTarea: [MlSync],
                Requisito: new("al menos una publicación traída de Mercado Libre", "mercadolibre-importar-publicaciones")),

            // Borradores
            new("mercadolibre-crear-borrador", "Crear un borrador", Introduccion, Borradores, [MlVer], VistasBorradores,
                [
                    new("#ml-borrador-picker", "El producto", "Buscá y elegí el producto del sistema que querés publicar.", AccionPaso.Completar),
                    new("#ml-borrador-submit", "Crear",
                        "Tocá «Crear borrador»: arma la publicación con los datos del producto, sin publicarla. El recorrido termina acá: lo creás vos.")
                ],
                PermisosTarea: [MlSync]),
            new("mercadolibre-preparar-borrador", "Completar y validar un borrador", Introduccion, Borradores, [MlVer], VistasBorradores,
                [
                    AbrirBorrador,
                    new(Ancla("borrador-datos"), "Los datos",
                        "Completá el título, la categoría, los atributos que pide Mercado Libre, el precio y las fotos.",
                        AccionPaso.Completar, Pantalla: Borrador),
                    new(Ancla("borrador-guardar"), "Guardar", "Tocá «Guardar borrador» para guardar lo que cambiaste.", Pantalla: Borrador),
                    new("#ml-publish-flow", "Validar y simular",
                        "Después, «Validar» revisa si a Mercado Libre le falta algo y «Simular publicación» la prueba sin enviarla. El recorrido termina acá: lo hacés vos.",
                        Opcional: true, Pantalla: Borrador)
                ],
                PermisosTarea: [MlSync],
                Requisito: new("al menos un borrador de publicación", "mercadolibre-crear-borrador")),
            new("mercadolibre-descartar-borrador", "Descartar un borrador", Introduccion, Borradores, [MlVer], VistasBorradores,
                [
                    AbrirBorrador,
                    new(Ancla("borrador-descartar"), "Descartar",
                        "Tocá «Descartar» y confirmá. Si no se publicó en Mercado Libre, solo se oculta en el sistema. El recorrido termina acá: lo confirmás vos.",
                        Opcional: true, Pantalla: Borrador)
                ],
                PermisosTarea: [MlSync],
                Requisito: new("al menos un borrador de publicación", "mercadolibre-crear-borrador")),

            // Órdenes
            new("mercadolibre-importar-ordenes", "Traer las órdenes recientes", Introduccion, Ordenes, [MlVer, MlOrdenes], VistasOrdenes,
                [
                    new(Ancla("ordenes-pendientes"), "Las pendientes",
                        "Tocá «Pendientes» para ver las órdenes que falta atender.", AccionPaso.Tocar, Navega: true),
                    new(Ancla("ordenes-importar"), "Importar",
                        "Si falta alguna, tocá «Importar recientes»: trae de Mercado Libre las órdenes nuevas. El recorrido termina acá: las traés vos.")
                ]),
            new("mercadolibre-orden-a-venta", "De la orden a la venta", Introduccion, Ordenes, [MlVer, MlOrdenes], VistasOrdenes,
                [
                    new(Ancla("ordenes-pendientes"), "Las pendientes",
                        "Tocá «Pendientes» para ver las órdenes que falta atender.", AccionPaso.Tocar, Navega: true),
                    new(Ancla("orden-abrir"), "Abrí la orden",
                        "Tocá la flecha de la orden que vas a atender.", AccionPaso.Tocar),
                    new(Ancla("orden-items"), "Los productos",
                        "Revisá que cada producto tenga su producto del sistema. Si dice «Sin vincular», vinculá la publicación antes de crear la venta.",
                        Pantalla: Orden),
                    new(Ancla("orden-venta"), "Venta y caja",
                        "Acá ves si la venta ya se creó. Cuando Mercado Libre acredite la plata, la registrás con «Registrar en caja».",
                        Pantalla: Orden),
                    new(Ancla("orden-acciones"), "Crear la venta",
                        "Con todo vinculado, «Crear venta» crea la venta y descuenta stock real del sistema, también en simulación. El recorrido termina acá: lo decidís vos.",
                        Opcional: true, Pantalla: Orden)
                ],
                Requisito: new("una orden de Mercado Libre pendiente", "mercadolibre-importar-ordenes")),
            new("mercadolibre-orden-ignorar", "Ignorar una orden", Introduccion, Ordenes, [MlVer, MlOrdenes], VistasOrdenes,
                [
                    new(Ancla("ordenes-pendientes"), "Las pendientes", "Tocá «Pendientes».", AccionPaso.Tocar, Navega: true),
                    AbrirOrden,
                    new(Ancla("orden-ignorar"), "Ignorar",
                        "Si la orden no se tiene que atender desde el sistema, tocá «Ignorar» y confirmá: sale de las pendientes sin crear la venta. El recorrido termina acá: lo confirmás vos.",
                        Opcional: true, Pantalla: Orden)
                ],
                Requisito: new("una orden de Mercado Libre pendiente", "mercadolibre-importar-ordenes")),
            new("mercadolibre-orden-envio", "Actualizar el envío de una orden", Introduccion, Ordenes, [MlVer, MlOrdenes], VistasOrdenes,
                [
                    AbrirOrden,
                    new(Ancla("orden-envio"), "El envío",
                        "Acá ves cómo va el envío. Tocá «Actualizar envío» para traer el último estado de Mercado Libre. El recorrido termina acá: lo actualizás vos.",
                        Pantalla: Orden)
                ],
                Requisito: new("al menos una orden de Mercado Libre", "mercadolibre-importar-ordenes")),
            new("mercadolibre-orden-registrar-caja", "Registrar en caja lo acreditado", Introduccion, Ordenes, [MlVer, MlOrdenes], VistasOrdenes,
                [
                    new(Ancla("ordenes-con-venta"), "Con venta", "Tocá «Con venta»: son las órdenes que ya tienen su venta.", AccionPaso.Tocar,
                        Navega: true),
                    AbrirOrden,
                    new(Ancla("orden-venta"), "Lo acreditado",
                        "Cuando Mercado Libre acredite la plata, escribí el «Neto real acreditado» y tocá «Registrar en caja». El recorrido termina acá: lo registrás vos.",
                        AccionPaso.Completar, Pantalla: Orden)
                ],
                Requisito: new("una orden de Mercado Libre con su venta creada", "mercadolibre-orden-a-venta")),
            new("mercadolibre-orden-devolucion", "Resolver una devolución", Introduccion, Ordenes, [MlVer, MlOrdenes], VistasOrdenes,
                [
                    new(Ancla("ordenes-devoluciones"), "Devoluciones", "Tocá «Devoluciones».", AccionPaso.Tocar, Navega: true),
                    AbrirOrden,
                    new(Ancla("orden-devolucion"), "Resolver",
                        "Elegí la «Decisión de devolución» y tocá «Resolver». El recorrido termina acá: lo resolvés vos.",
                        AccionPaso.Completar, Pantalla: Orden)
                ],
                Requisito: new("una orden de Mercado Libre con una devolución por revisar")),

            // Atención
            new("mercadolibre-responder-pregunta", "Responder una pregunta", Introduccion, Preguntas, [MlVer, MlOrdenes],
                [Vistas + "Preguntas.cshtml", Vistas + "Pregunta.cshtml"],
                [
                    new(Ancla("preguntas-pendientes"), "Las pendientes", "Tocá «Pendientes».", AccionPaso.Tocar, Navega: true),
                    new(Ancla("responder"), "Responder", "Tocá «Responder» en la pregunta.", AccionPaso.Tocar),
                    new("#respuesta", "Tu respuesta", "Escribí la respuesta.", AccionPaso.Completar, Pantalla: Pregunta),
                    new(Ancla("pregunta-enviar"), "Enviar",
                        "En simulación, «Simular respuesta» la guarda sin mandarla; en modo real, «Responder en ML» la publica. El recorrido termina acá: la mandás vos.",
                        Pantalla: Pregunta)
                ],
                Requisito: new("una pregunta sin responder")),
            new("mercadolibre-responder-mensaje", "Responder un mensaje", Introduccion, Mensajes, [MlVer, MlOrdenes],
                [Vistas + "Mensajes.cshtml", Vistas + "Orden.cshtml"],
                [
                    new(Ancla("mensaje-abrir"), "La conversación",
                        "Tocá «Ver conversación en la orden» en el mensaje que querés contestar.", AccionPaso.Tocar),
                    new(Ancla("orden-mensaje"), "Tu respuesta",
                        "Escribí la respuesta. En simulación, «Simular respuesta» la guarda sin mandarla; en modo real, «Responder en ML» la manda. El recorrido termina acá: la mandás vos.",
                        AccionPaso.Completar, Pantalla: Orden)
                ],
                Requisito: new("un mensaje de un comprador de Mercado Libre")),

            // Aumentos
            new("mercadolibre-simular-aumento", "Simular un aumento de precios", Introduccion, Aumentos, [MlVer, MlSync],
                [Vistas + "Aumentos.cshtml", Vistas + "AumentoNuevo.cshtml"],
                [
                    new(Ancla("aumento-nuevo"), "Nuevo lote", "Tocá «Nuevo lote».", AccionPaso.Tocar),
                    new(Ancla("aumento-nombre"), "Nombre", "Escribí un nombre que te ayude a reconocer el lote.",
                        AccionPaso.Completar, Pantalla: AumentoNuevo),
                    new(Ancla("aumento-origen"), "De dónde sale el precio",
                        "Elegí si el precio nuevo sale del precio de Mercado Libre o del precio del sistema.", AccionPaso.Completar, Pantalla: AumentoNuevo),
                    new(Ancla("aumento-ajuste"), "Ajuste", "Escribí el porcentaje del ajuste.", AccionPaso.Completar, Pantalla: AumentoNuevo),
                    new(Ancla("aumento-filtros"), "Qué publicaciones",
                        "Si querés, achicá el lote por categoría, marca, estado o precio. Sin elegir nada entran las activas y las pausadas.",
                        AccionPaso.Completar, Pantalla: AumentoNuevo),
                    new(Ancla("aumento-simular"), "Simular",
                        "Tocá «Simular lote»: crea el lote como simulación y te muestra cada precio nuevo. No se envía nada a Mercado Libre. El recorrido termina acá.",
                        Pantalla: AumentoNuevo)
                ]),
            new("mercadolibre-aumento-aplicar", "Aplicar un lote de precios", Introduccion, Aumentos, [MlVer, MlSync], VistasAumentos,
                [
                    AbrirLote,
                    new(Ancla("aumento-aplicar"), "Aplicar",
                        "Revisá los precios nuevos y tocá «Aplicar»: los manda a las publicaciones. En modo real, además marcás «Envío REAL». El recorrido termina acá: lo aplicás vos.",
                        Pantalla: Aumento)
                ],
                Requisito: new("un lote de precios en «Preview» (simulado)", "mercadolibre-simular-aumento")),
            new("mercadolibre-aumento-cancelar", "Cancelar un lote de precios", Introduccion, Aumentos, [MlVer, MlSync], VistasAumentos,
                [
                    AbrirLote,
                    new(Ancla("aumento-cancelar"), "Cancelar",
                        "Si no lo vas a aplicar, tocá «Cancelar» y confirmá: el lote queda cancelado sin cambiar ningún precio. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: Aumento)
                ],
                Requisito: new("un lote de precios en «Preview» (simulado)", "mercadolibre-simular-aumento")),
            new("mercadolibre-aumento-revertir", "Revertir un lote aplicado", Introduccion, Aumentos, [MlVer, MlSync], VistasAumentos,
                [
                    AbrirLote,
                    new(Ancla("aumento-revertir"), "Revertir",
                        "Escribí el «Motivo del rollback» y tocá «Revertir»: vuelve a publicar los precios de antes del lote. En modo real, marcá «REAL». El recorrido termina acá: lo confirmás vos.",
                        AccionPaso.Completar, Pantalla: Aumento)
                ],
                Requisito: new("un lote de precios Aplicado", "mercadolibre-aumento-aplicar")),

            // Configuración
            new("mercadolibre-guardar-configuracion", "Configurar el canal", Introduccion, Configuracion, [MlVer, MlConfig], VistasConfiguracion,
                [
                    new("#cfg-panel-cuenta", "Cuenta",
                        "Elegí la «Cuenta Mercado Libre», la «Lista de precios para ML», la sucursal y el cliente interno de las ventas.",
                        AccionPaso.Completar),
                    new("#cfg-tab-precios", "Precios y stock", "Tocá «Precios y stock».", AccionPaso.Tocar),
                    new("#cfg-panel-precios", "Precios",
                        "Escribí el «Ajuste de canal», la comisión y el envío estimados, el margen mínimo y de dónde sale el stock publicado.",
                        AccionPaso.Completar),
                    new("#cfg-tab-auto", "Automatización", "Tocá «Automatización».", AccionPaso.Tocar),
                    new("#cfg-panel-auto", "Lo que hace solo",
                        "Elegí qué hace el sistema solo, como la «Importación automática de órdenes» o la «Sync automática de stock».",
                        AccionPaso.Completar),
                    new(Ancla("guardar-config"), "Guardar", "Tocá «Guardar configuración». El recorrido termina acá: guardás vos.")
                ]),
            new("mercadolibre-importar-catalogo", "Importar el catálogo de categorías", Introduccion, Configuracion, [MlVer, MlConfig],
                VistasConfiguracion,
                [
                    new("#rutaArchivo", "El archivo", "Escribí dónde está el archivo del catálogo en el servidor.", AccionPaso.Completar),
                    new(Ancla("catalogo"), "Importar",
                        "Tocá «Importar catálogo»: carga las categorías de Mercado Libre para elegirlas en los borradores. El recorrido termina acá: lo importás vos.")
                ]),
            new("mercadolibre-activar-modo-real", "Pasar a modo real", Introduccion, Configuracion, [MlVer, MlConfig], VistasConfiguracion,
                [
                    ModoDeOperacion,
                    new(Ancla("revisar-modo-real"), "Revisar", "Tocá «Revisar y pasar a modo real».", AccionPaso.Tocar),
                    new("#ml-modo-prerrequisitos", "Lo que tiene que estar",
                        "Cada condición tiene que decir «Cumplido». Si alguna falta, no se puede activar.", Pantalla: ModoReal),
                    new("#ml-modo-efectos", "Qué cambia", "Leé qué pasa al activar el modo real.", Pantalla: ModoReal),
                    new("#ml-modo-confirmacion", "Confirmación",
                        "Marcá cada casilla, escribí el motivo, tu contraseña y la frase que se pide.", AccionPaso.Completar, Pantalla: ModoReal),
                    new(Ancla("activar"), "Activar",
                        "Tocá «Activar modo real»: desde ese momento lo que se confirme llega de verdad a Mercado Libre. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: ModoReal)
                ],
                PermisosTarea: [MlModoReal]),
            new("mercadolibre-volver-simulacion", "Volver a simulación", Introduccion, Configuracion, [MlVer, MlConfig], VistasConfiguracion,
                [
                    ModoDeOperacion,
                    new("#ml-volver-motivo", "El motivo", "Escribí por qué volvés a simulación.", AccionPaso.Completar),
                    new("[data-ml-volver]", "Volver",
                        "Tocá «Volver a simulación» y confirmá. Lo que ya se envió a Mercado Libre no se deshace. El recorrido termina acá: lo confirmás vos.")
                ],
                Requisito: new("el modo real activado en Mercado Libre", "mercadolibre-activar-modo-real"))
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("mercadolibre-panel-modo", Clave, "El panel de Mercado Libre y el modo simulación o real",
                "Ver cómo está el canal y saber si lo que hacés llega o no a Mercado Libre.",
                ["mercado libre", "ml", "panel", "modo", "simulacion", "modo real", "real", "bandeja", "pendientes", "canal", "meli"],
                [MlVer], [Panel],
                "~/Views/Ayuda/Guias/MercadoLibre/_PanelYModo.cshtml", "mercadolibre-panel", [],
                [Vistas + "_MercadoLibre1Layout.cshtml", Vistas + "Dashboard.cshtml", Vistas + "_MlModoOperacion.cshtml"]),
            new("mercadolibre-conexion", Clave, "Conectar o desconectar la cuenta de Mercado Libre",
                "Conectar la cuenta de vendedor, probarla, traer las publicaciones y desconectarla.",
                ["conectar", "conexion", "cuenta", "vendedor", "autorizar", "probar conexion", "importar publicaciones", "desconectar"],
                [MlConectar, MlSync], [Conexion],
                "~/Views/Ayuda/Guias/MercadoLibre/_Conexion.cshtml", "mercadolibre-conectar", [],
                [Vistas + "Index.cshtml", Vistas + "Conectar.cshtml",
                 "Controllers/MercadoLibreController.cs (Conectar, OAuthCallback, ProbarConexion, ImportarListings, Desconectar)"],
                OtrosRecorridos: ["mercadolibre-probar-conexion", "mercadolibre-importar-publicaciones", "mercadolibre-desconectar"]),
            new("mercadolibre-publicaciones", Clave, "Vincular y sincronizar las publicaciones",
                "Vincular cada publicación con su producto y mandar a Mercado Libre el stock y el precio del sistema.",
                ["publicaciones", "vincular", "sin vincular", "sincronizar", "sync", "stock", "precio", "previsualizar", "pausar", "reactivar",
                 "finalizar", "fotos", "crear producto"],
                [MlSync, MlVincular], [Publicaciones, Publicacion],
                "~/Views/Ayuda/Guias/MercadoLibre/_Publicaciones.cshtml", "mercadolibre-sincronizar", [],
                [Vistas + "Listings.cshtml", Vistas + "SyncPreview.cshtml", Vistas + "Listing.cshtml",
                 "Controllers/MercadoLibreController.cs (SyncPreview, SyncAplicar, ListingCambiarEstado, ListingEditar*)"],
                OtrosRecorridos: ["mercadolibre-vincular", "mercadolibre-crear-producto", "mercadolibre-desvincular", "mercadolibre-pausar",
                    "mercadolibre-editar-publicacion", "mercadolibre-finalizar", "mercadolibre-aplicar-fotos"]),
            new("mercadolibre-borradores", Clave, "Preparar una publicación nueva (borrador)",
                "Armar una publicación a partir de un producto, validarla y simularla antes de publicar.",
                ["borrador", "nueva publicacion", "publicar", "crear publicacion", "categoria", "validar", "simular publicacion",
                 "publicacion real"],
                [MlSync], [Borradores, Borrador],
                "~/Views/Ayuda/Guias/MercadoLibre/_Borradores.cshtml", "mercadolibre-crear-borrador", [],
                [Vistas + "Borradores.cshtml", Vistas + "Borrador.cshtml", "Controllers/MercadoLibreController.cs (Borrador*)"],
                OtrosRecorridos: ["mercadolibre-preparar-borrador", "mercadolibre-descartar-borrador"]),
            new("mercadolibre-ordenes", Clave, "Atender una orden de Mercado Libre",
                "Crear la venta de una orden, seguir el envío, registrar lo acreditado y resolver devoluciones.",
                ["ordenes", "orden", "crear venta", "venta mercado libre", "envio", "liquidar", "registrar en caja", "acreditado", "devolucion",
                 "reclamo", "ignorar", "importar ordenes"],
                [MlOrdenes], [Ordenes, Orden],
                "~/Views/Ayuda/Guias/MercadoLibre/_Ordenes.cshtml", "mercadolibre-orden-a-venta", [],
                [Vistas + "Ordenes.cshtml", Vistas + "Orden.cshtml",
                 "Controllers/MercadoLibreController.cs (OrdenCrearVenta, OrdenLiquidar, OrdenIgnorar, OrdenActualizarEnvio, OrdenDevolucion)"],
                OtrosRecorridos: ["mercadolibre-importar-ordenes", "mercadolibre-orden-ignorar", "mercadolibre-orden-envio",
                    "mercadolibre-orden-registrar-caja", "mercadolibre-orden-devolucion"]),
            new("mercadolibre-atencion", Clave, "Responder preguntas y mensajes",
                "Contestar las preguntas de las publicaciones y los mensajes de las órdenes.",
                ["preguntas", "responder", "mensajes", "atencion", "comprador", "consulta", "postventa", "simular respuesta"],
                [MlOrdenes], [Preguntas, Pregunta, Mensajes, Orden],
                "~/Views/Ayuda/Guias/MercadoLibre/_Atencion.cshtml", "mercadolibre-responder-pregunta", [],
                [Vistas + "Preguntas.cshtml", Vistas + "Pregunta.cshtml", Vistas + "Mensajes.cshtml", Vistas + "Orden.cshtml"],
                OtrosRecorridos: ["mercadolibre-responder-mensaje"]),
            new("mercadolibre-aumentos", Clave, "Aumentar precios en Mercado Libre por lote",
                "Subir de una vez el precio de muchas publicaciones, simularlo antes y revertirlo si hace falta.",
                ["aumento", "aumentos masivos", "lote", "subir precios", "precios mercado libre", "simular lote", "aplicar", "revertir",
                 "cancelar lote"],
                [MlSync], [Aumentos, AumentoNuevo, Aumento],
                "~/Views/Ayuda/Guias/MercadoLibre/_Aumentos.cshtml", "mercadolibre-simular-aumento", [],
                [Vistas + "Aumentos.cshtml", Vistas + "AumentoNuevo.cshtml", Vistas + "Aumento.cshtml",
                 "Controllers/MercadoLibreController.cs (AumentoSimular, AumentoAplicar, AumentoRevertir, AumentoCancelar)"],
                OtrosRecorridos: ["mercadolibre-aumento-aplicar", "mercadolibre-aumento-cancelar", "mercadolibre-aumento-revertir"]),
            new("mercadolibre-configuracion", Clave, "Configurar Mercado Libre y pasar a modo real",
                "Elegir la lista de precios, el stock y los automatismos, y activar o desactivar el modo real.",
                ["configuracion", "configurar mercado libre", "lista de precios", "ajuste de canal", "automatizacion", "venta automatica",
                 "modo real", "activar modo real", "volver a simulacion", "catalogo de categorias"],
                [MlConfig, MlModoReal], [Configuracion, ModoReal],
                "~/Views/Ayuda/Guias/MercadoLibre/_Configuracion.cshtml", "mercadolibre-guardar-configuracion", [],
                [Vistas + "Configuracion.cshtml", Vistas + "_MlModoOperacion.cshtml", Vistas + "ModoReal.cshtml",
                 Vistas + "_MlVolverSimulacion.cshtml"],
                OtrosRecorridos: ["mercadolibre-importar-catalogo", "mercadolibre-activar-modo-real", "mercadolibre-volver-simulacion"])
        ];
    }
}
