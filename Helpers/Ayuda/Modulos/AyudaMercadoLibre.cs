namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías y recorridos de Mercado Libre (panel y modo, conexión, publicaciones, borradores, órdenes, atención, aumentos y configuración).
    /// <see cref="CatalogoAyuda"/> los junta con los demás módulos. Ningún recorrido toca un botón que envía: terminan en «Previsualizar sync»,
    /// «Crear venta» y «Simular lote» sin tocarlos. Matriz y motivos de cada tarea sin recorrido: <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>.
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

        // Empiezan en listados sin id. Ninguno cruza un formulario: el motor no deja enviar nada mientras corre.
        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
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
                ]),
            new("mercadolibre-orden-a-venta", "De la orden a la venta", Introduccion, Ordenes, [MlVer, MlOrdenes],
                [Vistas + "Ordenes.cshtml", Vistas + "Orden.cshtml"],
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
                ]),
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
                ])
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("mercadolibre-panel-modo", Clave, "El panel de Mercado Libre y el modo simulación o real",
                "Ver cómo está el canal y saber si lo que hacés llega o no a Mercado Libre.",
                ["mercado libre", "ml", "panel", "modo", "simulacion", "modo real", "real", "bandeja", "pendientes", "canal", "meli"],
                [MlVer], [Panel],
                "~/Views/Ayuda/Guias/MercadoLibre/_PanelYModo.cshtml", null, [],
                [Vistas + "_MercadoLibre1Layout.cshtml", Vistas + "Dashboard.cshtml", Vistas + "_MlModoOperacion.cshtml"]),
            new("mercadolibre-conexion", Clave, "Conectar o desconectar la cuenta de Mercado Libre",
                "Conectar la cuenta de vendedor, probarla, traer las publicaciones y desconectarla.",
                ["conectar", "conexion", "cuenta", "vendedor", "autorizar", "probar conexion", "importar publicaciones", "desconectar"],
                [MlConectar, MlSync], [Conexion],
                "~/Views/Ayuda/Guias/MercadoLibre/_Conexion.cshtml", null, [],
                [Vistas + "Index.cshtml", Vistas + "Conectar.cshtml",
                 "Controllers/MercadoLibreController.cs (Conectar, OAuthCallback, ProbarConexion, ImportarListings, Desconectar)"]),
            new("mercadolibre-publicaciones", Clave, "Vincular y sincronizar las publicaciones",
                "Vincular cada publicación con su producto y mandar a Mercado Libre el stock y el precio del sistema.",
                ["publicaciones", "vincular", "sin vincular", "sincronizar", "sync", "stock", "precio", "previsualizar", "pausar", "reactivar",
                 "finalizar", "fotos", "crear producto"],
                [MlSync, MlVincular], [Publicaciones, Publicacion],
                "~/Views/Ayuda/Guias/MercadoLibre/_Publicaciones.cshtml", "mercadolibre-sincronizar", [],
                [Vistas + "Listings.cshtml", Vistas + "SyncPreview.cshtml", Vistas + "Listing.cshtml",
                 "Controllers/MercadoLibreController.cs (SyncPreview, SyncAplicar, ListingCambiarEstado, ListingEditar*)"]),
            new("mercadolibre-borradores", Clave, "Preparar una publicación nueva (borrador)",
                "Armar una publicación a partir de un producto, validarla y simularla antes de publicar.",
                ["borrador", "nueva publicacion", "publicar", "crear publicacion", "categoria", "validar", "simular publicacion",
                 "publicacion real"],
                [MlSync], [Borradores, Borrador],
                "~/Views/Ayuda/Guias/MercadoLibre/_Borradores.cshtml", null, [],
                [Vistas + "Borradores.cshtml", Vistas + "Borrador.cshtml", "Controllers/MercadoLibreController.cs (Borrador*)"]),
            new("mercadolibre-ordenes", Clave, "Atender una orden de Mercado Libre",
                "Crear la venta de una orden, seguir el envío, registrar lo acreditado y resolver devoluciones.",
                ["ordenes", "orden", "crear venta", "venta mercado libre", "envio", "liquidar", "registrar en caja", "acreditado", "devolucion",
                 "reclamo", "ignorar", "importar ordenes"],
                [MlOrdenes], [Ordenes, Orden],
                "~/Views/Ayuda/Guias/MercadoLibre/_Ordenes.cshtml", "mercadolibre-orden-a-venta", [],
                [Vistas + "Ordenes.cshtml", Vistas + "Orden.cshtml",
                 "Controllers/MercadoLibreController.cs (OrdenCrearVenta, OrdenLiquidar, OrdenIgnorar, OrdenActualizarEnvio, OrdenDevolucion)"]),
            new("mercadolibre-atencion", Clave, "Responder preguntas y mensajes",
                "Contestar las preguntas de las publicaciones y los mensajes de las órdenes.",
                ["preguntas", "responder", "mensajes", "atencion", "comprador", "consulta", "postventa", "simular respuesta"],
                [MlOrdenes], [Preguntas, Pregunta, Mensajes, Orden],
                "~/Views/Ayuda/Guias/MercadoLibre/_Atencion.cshtml", null, [],
                [Vistas + "Preguntas.cshtml", Vistas + "Pregunta.cshtml", Vistas + "Mensajes.cshtml", Vistas + "Orden.cshtml"]),
            new("mercadolibre-aumentos", Clave, "Aumentar precios en Mercado Libre por lote",
                "Subir de una vez el precio de muchas publicaciones, simularlo antes y revertirlo si hace falta.",
                ["aumento", "aumentos masivos", "lote", "subir precios", "precios mercado libre", "simular lote", "aplicar", "revertir",
                 "cancelar lote"],
                [MlSync], [Aumentos, AumentoNuevo, Aumento],
                "~/Views/Ayuda/Guias/MercadoLibre/_Aumentos.cshtml", "mercadolibre-simular-aumento", [],
                [Vistas + "Aumentos.cshtml", Vistas + "AumentoNuevo.cshtml", Vistas + "Aumento.cshtml",
                 "Controllers/MercadoLibreController.cs (AumentoSimular, AumentoAplicar, AumentoRevertir, AumentoCancelar)"]),
            new("mercadolibre-configuracion", Clave, "Configurar Mercado Libre y pasar a modo real",
                "Elegir la lista de precios, el stock y los automatismos, y activar o desactivar el modo real.",
                ["configuracion", "configurar mercado libre", "lista de precios", "ajuste de canal", "automatizacion", "venta automatica",
                 "modo real", "activar modo real", "volver a simulacion", "catalogo de categorias"],
                [MlConfig, MlModoReal], [Configuracion, ModoReal],
                "~/Views/Ayuda/Guias/MercadoLibre/_Configuracion.cshtml", null, [],
                [Vistas + "Configuracion.cshtml", Vistas + "_MlModoOperacion.cshtml", Vistas + "ModoReal.cshtml",
                 Vistas + "_MlVolverSimulacion.cshtml"])
        ];
    }
}
