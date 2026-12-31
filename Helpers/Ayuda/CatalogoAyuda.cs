using System.Security.Claims;

namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>Permiso de módulo (<c>modulo.accion</c>) que habilita una guía: la guía se ve con cualquiera de los suyos.</summary>
    /// <param name="AccionAlternativa">Otra acción del mismo módulo que también alcanza, como en <c>[PermisoRequerido]</c> (completar una venta
    /// pide modificarla o editar borradores). Solo en <see cref="RecorridoAyuda.PermisosTarea"/>.</param>
    public sealed record PermisoAyuda(string Modulo, string Accion, string? AccionAlternativa = null)
    {
        public string Clave => $"{Modulo}.{Accion}";
    }

    /// <summary>Pantalla del ERP (controller y action) a la que pertenece una guía o un recorrido.</summary>
    public sealed record PantallaAyuda(string Controlador, string Accion);

    /// <summary>Qué hace el usuario en un paso de un recorrido de tarea («Mostrame cómo hacerlo»).</summary>
    public enum AccionPaso
    {
        /// <summary>Solo se explica; se avanza con «Siguiente».</summary>
        Mirar,
        /// <summary>El usuario toca el elemento señalado para seguir (abrir una ventana, una pestaña, un enlace). Nunca guarda, confirma ni borra.</summary>
        Tocar,
        /// <summary>El usuario escribe o elige en el elemento señalado y sigue con «Siguiente».</summary>
        Completar
    }

    /// <summary>
    /// Paso de un recorrido. <see cref="Ancla"/> es <c>#id</c> o <c>[data-atributo]</c> y debe existir en alguna de las vistas del recorrido
    /// (lo verifica <c>AyudaCatalogoTests</c>). En un recorrido de pantalla, si el elemento no está visible (permisos, paso del asistente
    /// oculto), el recorrido lo salta. En uno de tarea se lo espera unos segundos (puede aparecer después de tocar algo): si no aparece y el
    /// paso es <see cref="Opcional"/>, se salta; si no, el recorrido avisa y termina.
    /// </summary>
    /// <param name="Pantalla">Pantalla del paso cuando no es la del recorrido (recorridos que pasan de una página a otra).</param>
    /// <param name="Navega">En un paso <see cref="AccionPaso.Tocar"/>: lo señalado es un enlace que carga otra página de la misma pantalla (otra
    /// pestaña, por ejemplo). El recorrido sigue allá en el paso siguiente. Entre pantallas distintas alcanza con <see cref="Pantalla"/>.</param>
    public sealed record PasoRecorrido(
        string Ancla,
        string Titulo,
        string Texto,
        AccionPaso Accion = AccionPaso.Mirar,
        bool Opcional = false,
        PantallaAyuda? Pantalla = null,
        bool Navega = false);

    /// <summary>
    /// Lo que tiene que existir antes de un recorrido de tarea que trabaja sobre algo ya cargado (una orden, un cliente con crédito, una caja
    /// abierta). Si un paso no aparece, el aviso «No encuentro…» lo nombra y ofrece el recorrido que lo crea: en una base sin datos el
    /// recorrido no se corta sin explicar por qué.
    /// </summary>
    /// <param name="Que">Lo que falta, para «Para esto tiene que haber …»: «al menos una orden de compra», «una caja abierta». Sin punto final.</param>
    /// <param name="Recorrido">Clave del recorrido de tarea que lo crea, si hay uno; el aviso lo ofrece solo a quien puede hacerlo.</param>
    public sealed record RequisitoRecorrido(string Que, string? Recorrido = null);

    /// <summary>
    /// Recorrido guiado. El de pantalla resalta y explica cada parte. El de tarea («Mostrame cómo hacerlo») acompaña al usuario mientras hace
    /// la tarea: el usuario toca y escribe en la pantalla real. Ninguno completa campos ni envía formularios.
    /// </summary>
    /// <param name="PermisosPantalla">Permisos que exige abrir la pantalla: el del controller y el de la acción, todos (el filtro los evalúa por
    /// separado). El centro solo ofrece el recorrido a quien los tiene; <c>AyudaCatalogoTests</c> los compara con los atributos.</param>
    /// <param name="Vistas">Vistas (rutas desde la raíz del repo) donde viven las anclas.</param>
    /// <param name="PermisosTarea">Permisos de la tarea, todos: sin uno, el recorrido no se ofrece aunque el usuario abra la pantalla (dar de
    /// baja pide el de borrar; Nueva venta muestra el cotizador solo con los tres de cotizaciones). Uno u otro: un permiso con
    /// <see cref="PermisoAyuda.AccionAlternativa"/>. Vacío o null: alcanza con <paramref name="PermisosPantalla"/>.</param>
    /// <param name="Requisito">Lo que tiene que existir antes (ver <see cref="RequisitoRecorrido"/>); null si el recorrido empieza de cero.</param>
    public sealed record RecorridoAyuda(
        string Clave,
        string Titulo,
        string Introduccion,
        PantallaAyuda Pantalla,
        IReadOnlyList<PermisoAyuda> PermisosPantalla,
        IReadOnlyList<string> Vistas,
        IReadOnlyList<PasoRecorrido> Pasos,
        IReadOnlyList<PermisoAyuda>? PermisosTarea = null,
        RequisitoRecorrido? Requisito = null)
    {
        /// <summary>true si acompaña una tarea (algún paso pide tocar o completar); false si recorre la pantalla.</summary>
        public bool DeTarea => Pasos.Any(p => p.Accion != AccionPaso.Mirar);

        /// <summary>Pantalla donde está el paso: la suya o la del recorrido.</summary>
        public PantallaAyuda PantallaDe(PasoRecorrido paso) => paso.Pantalla ?? Pantalla;
    }

    /// <summary>
    /// Captura real de una pantalla, generada con Playwright (<c>npm run ayuda:capturas</c>). <see cref="Archivo"/> es la ruta bajo
    /// <c>wwwroot/ayuda/capturas</c> sin el sufijo de ancho ni la extensión: se sirven <c>-1366.png</c> y <c>-390.png</c>.
    /// </summary>
    public sealed record CapturaAyuda(string Archivo, string Descripcion);

    /// <summary>
    /// Una guía del centro de ayuda. El contenido vive en un solo parcial Razor (<see cref="Parcial"/>), que se muestra en el centro y en la
    /// ayuda «¿Cómo funciona?» de su pantalla. <see cref="Fuentes"/> son los documentos del repo de donde sale: no se muestran.
    /// </summary>
    /// <param name="Recorrido">Recorrido principal de la guía.</param>
    /// <param name="OtrosRecorridos">Los de las demás tareas de la guía, uno por tarea (cada función del manual tiene el suyo). La guía ofrece
    /// un botón por recorrido. Un recorrido pertenece a una sola guía.</param>
    /// <param name="Condicion">Además de los permisos, cuándo se ofrece: para una pantalla a la que el usuario llega según lo que puede ver
    /// (Inicio de Configuración, solo con secciones de dos grupos o más).</param>
    public sealed record GuiaAyuda(
        string Clave,
        string Modulo,
        string Titulo,
        string Resumen,
        IReadOnlyList<string> PalabrasClave,
        IReadOnlyList<PermisoAyuda> Permisos,
        IReadOnlyList<PantallaAyuda> Pantallas,
        string Parcial,
        string? Recorrido,
        IReadOnlyList<CapturaAyuda> Capturas,
        IReadOnlyList<string> Fuentes,
        IReadOnlyList<string>? OtrosRecorridos = null,
        Func<ClaimsPrincipal, bool>? Condicion = null)
    {
        /// <summary>El recorrido principal y los demás, en ese orden.</summary>
        public IReadOnlyList<string> TodosLosRecorridos =>
            [.. (Recorrido is null ? [] : new[] { Recorrido }), .. OtrosRecorridos ?? []];
    }

    public sealed record ModuloAyuda(string Clave, string Titulo, string Icono, string Descripcion);

    /// <summary>
    /// Guía de un diálogo «¿Cómo funciona?»: su clave y su nombre corto (la pestaña). Con más de cuatro guías el diálogo muestra la lista
    /// «¿Qué querés hacer?» en lugar de pestañas, agrupada por <see cref="Grupo"/> si lo tiene.
    /// </summary>
    public sealed record PestanaAyuda(string Clave, string Etiqueta, string? Grupo = null);

    /// <summary>
    /// Catálogo del centro de ayuda: una sola fuente para el centro (<c>/Ayuda</c>), el buscador, el panel «¿Cómo funciona?» y los recorridos.
    /// Cómo agregar una guía: <c>docs/ui/ayuda/como-agregar-una-guia.md</c>.
    /// </summary>
    public static class CatalogoAyuda
    {
        /// <summary>
        /// Módulo de las guías generales: no piden permisos y las ve cualquier usuario con sesión. La excepción es una guía común a varios
        /// listados (planillas-importar-exportar), que pide los permisos de lo que explica.
        /// </summary>
        public const string ModuloGeneral = "inicio";

        /// <summary>Hasta cuántas guías un diálogo «¿Cómo funciona?» usa pestañas; con más, muestra la lista «¿Qué querés hacer?».</summary>
        public const int MaximoPestanas = 4;

        private static readonly PantallaAyuda DashboardIndex = new("Dashboard", "Index");

        // «Para empezar»: el recorrido del menú y el encabezado, y la guía común de «Importar / Exportar». Nombres propios para no depender
        // de los campos de los módulos que se mudan a Helpers/Ayuda/Modulos.
        private static readonly PantallaAyuda CentroDeAyuda = new("Ayuda", "Index");
        private static readonly PantallaAyuda ManualParaImprimir = new("Ayuda", "Manual");
        private static readonly PantallaAyuda ListadoClientes = new("Cliente", "Index");
        private static readonly PantallaAyuda ListadoProveedores = new("Proveedor", "Index");
        private static readonly PantallaAyuda ListadoInventario = new("Catalogo", "Index");

        /// <summary>
        /// Quién ve «Importar / Exportar» en algún listado (<c>PlanillasUi.VeElMenu</c>): exportar o importar clientes, proveedores o productos
        /// (categorías y marcas van con los de productos; la planilla de precios exige además exportar productos), o cargar el stock contado.
        /// </summary>
        private static readonly PermisoAyuda[] UsanPlanillas =
        [
            new("clientes", "export"), new("clientes", "importar"),
            new("proveedores", "export"), new("proveedores", "importar"),
            new("productos", "export"), new("productos", "importar"),
            new("movimientos", "create")
        ];

        // Recorridos de «Para empezar» y de la guía de planillas. Los de «Importar / Exportar» empiezan en Clientes (lo general) y en
        // Inventario › Productos (precios y stock contado, que solo están ahí); las anclas están en el componente PlanillasMenu.
        private const string IntroduccionTarea =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";
        private static readonly string[] VistasPlanillas =
            ["Views/Shared/Components/PlanillasMenu/Default.cshtml", "Views/Shared/_PlanillaPasos.cshtml"];
        private static readonly PermisoAyuda ClientesVer = new("clientes", "view");
        private static readonly PermisoAyuda ProductosVer = new("productos", "view");
        private static readonly PasoRecorrido AbrirPlanillas = new("[data-ayuda-ancla=\"planillas-menu\"]", "Importar / Exportar",
            "Tocá «Importar / Exportar». El menú muestra solo lo que tu rol puede hacer en este listado.", AccionPaso.Tocar);

        // Una planilla ya subida se abre desde «Tus últimas planillas», en la misma ventana de «Importar planilla…». Los pasos van también en la
        // página de la planilla (Planillas/Lote): no nombran sus botones de aplicar y deshacer, que esa página muestra solo con permiso.
        private static readonly PantallaAyuda PlanillaSubida = new("Planillas", "Lote");
        private static readonly PermisoAyuda[] PuedeSubirClientes = [new("clientes", "importar"), new("clientes", "create", "update")];
        private static readonly string[] VistasPlanillaSubida =
            ["Views/Shared/Components/PlanillasMenu/Default.cshtml", "Views/Shared/_PlanillasAnteriores.cshtml",
             "Views/Planillas/LotePlanilla.cshtml", "Views/Planillas/_DeshacerPlanilla.cshtml"];
        private static PasoRecorrido[] AbrirPlanillaSubida(string cual) =>
        [
            AbrirPlanillas,
            new("[data-ayuda-ancla=\"planillas-importar\"]", "Importar planilla", "Tocá «Importar planilla…».", AccionPaso.Tocar),
            new("[data-ayuda-ancla=\"planillas-anteriores\"]", "Tus últimas planillas",
                "Abajo de la ventana, tocá «Tus últimas planillas». Están las que subiste vos, la más nueva primero.", AccionPaso.Tocar),
            new("[data-ayuda-ancla=\"planillas-anterior-ver\"]", "Ver", $"Tocá «Ver» en {cual}.", AccionPaso.Tocar),
        ];

        public static readonly IReadOnlyList<ModuloAyuda> Modulos =
        [
            new(ModuloGeneral, "Para empezar", "flag",
                "Lo básico para moverte por el sistema: el menú, la ayuda, el manual para imprimir y qué hacer si no ves algo."),
            AyudaTablero.Modulo,
            AyudaVentas.Modulo,
            AyudaClientes.Modulo,
            AyudaCaja.Modulo,
            AyudaDocumentos.Modulo,
            AyudaMoneda.Modulo,
            AyudaProveedores.Modulo,
            AyudaInventario.Modulo,
            AyudaReportes.Modulo,
            AyudaMercadoLibre.Modulo,
            AyudaSeguridad.Modulo,
            AyudaConfiguracion.Modulo
        ];

        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            // De pantalla, sobre lo que está en todas: empieza en el centro de ayuda, que abre cualquiera con sesión (AyudaController no pide
            // permisos). Salta lo que no se ve: el menú plegado del celular, el botón de plegar en la computadora y lo que el rol no tiene.
            new("menu-y-encabezado", "Recorrido por el menú y el encabezado",
                "Te mostramos el menú y la barra de arriba, que están en todas las pantallas. Ves solo lo que tu usuario puede usar. El recorrido no cambia nada: salís con Esc cuando quieras.",
                CentroDeAyuda, [],
                ["Views/Shared/_Layout.cshtml", "Views/Shared/Components/DolarCotizacion/Encabezado.cshtml"],
                [
                    new("#sidebar", "El menú",
                        "Los módulos que podés usar, agrupados. Cada uno te lleva a su pantalla, y el marcado es donde estás. El logo de arriba vuelve al Inicio."),
                    new("#toggleSidebar", "El menú en el celular",
                        "En pantallas chicas el menú está guardado. Este botón lo abre y lo cierra."),
                    new("#collapseSidebar", "Achicar el menú",
                        "Deja solo los íconos para que la pantalla tenga más lugar. El mismo botón vuelve a mostrar el menú entero."),
                    new("[data-page-title]", "Dónde estás",
                        "El nombre de la pantalla. Adentro de un módulo, sus partes están en las pestañas de arriba del contenido."),
                    new("[data-cotizaciones-encabezado]", "El dólar",
                        "El dólar oficial y el blue, compra y venta. Al tocarlo ves de cuándo es cada dato. El sistema usa el oficial comprador; el blue es solo informativo."),
                    new("#btn-open-notificaciones", "Avisos",
                        "La campana muestra los avisos del sistema. El número son los que todavía no leíste."),
                    new("#btn-open-notas", "Notas rápidas",
                        "Tu anotador personal, con notas y listas para tildar. Lo abrís desde cualquier pantalla."),
                    new("#btn-open-ticket-panel", "Incidentes",
                        "Los problemas y pedidos de mejora que se reportaron, con su estado."),
                    new("#btn-ayuda", "¿Cómo funciona?",
                        "Explica la pantalla en la que estás y busca guías. En pantallas chicas se ve solo el signo de pregunta."),
                    new("[data-user-menu-toggle]", "Tu usuario",
                        "Tu nombre y tu rol. Desde acá entrás a «Mi perfil» y cerrás la sesión.")
                ]),
            // De tarea, de «Primeros pasos»: también empiezan en el centro de ayuda (o en el manual, que tampoco pide permisos).
            new("ayuda-pedir", "Pedir ayuda en una pantalla", IntroduccionTarea, CentroDeAyuda, [],
                ["Views/Shared/_Layout.cshtml", "Views/Shared/_AyudaGeneral.cshtml"],
                [
                    new("#btn-ayuda", "¿Cómo funciona?",
                        "Tocá «¿Cómo funciona?», arriba a la derecha. Está en todas las pantallas; en el celular se ve solo el signo de pregunta.",
                        AccionPaso.Tocar),
                    new("[data-ayuda-buscador-defecto]", "Lo de esta pantalla",
                        "Si la pantalla tiene un recorrido, «Recorrer esta pantalla» te muestra cada parte. Debajo están las guías de esta pantalla y las del mismo módulo."),
                    new("#ayuda-general-q", "Buscá",
                        "Si no está lo que buscás, escribí con tus palabras lo que necesitás hacer: aparecen las guías que coinciden. Al pie, «Abrir el centro de ayuda» las tiene todas. El recorrido termina acá.",
                        AccionPaso.Completar)
                ]),
            // Los nombres de esta pantalla viven en Views/Ayuda, que AyudaRotulosTests no lee: van sin «».
            new("ayuda-imprimir-manual", "Imprimir el manual", IntroduccionTarea, ManualParaImprimir, [], ["Views/Ayuda/Manual.cshtml"],
                [
                    new("#manual-rol", "Para quién",
                        "Trae todas tus guías. Si querés solo lo que hace un rol, elegilo acá y tocá Mostrar.", AccionPaso.Completar),
                    new("[data-action=\"print\"]", "Imprimir",
                        "Tocá Imprimir o guardar como PDF. En la ventana que se abre elegís la impresora o guardarlo como PDF. El recorrido termina acá.")
                ]),
            new("ayuda-si-no-ves-algo", "Saber por qué no ves algo", IntroduccionTarea, CentroDeAyuda, [],
                ["Views/Shared/_Layout.cshtml", "Views/Ayuda/Index.cshtml"],
                [
                    new("[data-user-menu-toggle]", "Tu rol",
                        "Arriba a la derecha están tu nombre y tu rol (en el celular, adentro de este menú). Lo que ves depende de los permisos de tu rol."),
                    // En el celular el menú está guardado: se señala el botón que lo abre. Los dos son opcionales, y cada ancho muestra uno.
                    new("#sidebar", "El menú", "Muestra solo los módulos que tu rol puede abrir, y cada pantalla solo los botones que puede usar.",
                        Opcional: true),
                    new("#toggleSidebar", "El menú",
                        "Este botón abre el menú. Muestra solo los módulos que tu rol puede abrir, y cada pantalla solo los botones que puede usar.",
                        Opcional: true),
                    new("#ayuda-rol", "Lo que hace cada rol",
                        "Acá elegís un rol y tocás «Buscar» para ver las guías de lo que puede hacer. Si te falta algo, pedíselo a quien administra los usuarios. El recorrido termina acá.",
                        AccionPaso.Completar)
                ]),
            new("cuenta-cerrar-sesion", "Cerrar sesión", IntroduccionTarea, CentroDeAyuda, [], ["Views/Shared/_Layout.cshtml"],
                [
                    new("[data-user-menu-toggle]", "Tu nombre", "Tocá tu nombre, arriba a la derecha.", AccionPaso.Tocar),
                    new("#user-menu-panel", "Cerrar sesión",
                        "Tocá «Cerrar sesión», al final. Si dejás la computadora, cerrá siempre la sesión. El recorrido termina acá.")
                ]),

            // ── Planillas («Importar / Exportar» de los listados) ──
            new("planillas-importar", "Crear o cambiar con una planilla", IntroduccionTarea, ListadoClientes, [ClientesVer], VistasPlanillas,
                [
                    AbrirPlanillas,
                    new("[data-ayuda-ancla=\"planillas-importar\"]", "Importar planilla", "Tocá «Importar planilla…».", AccionPaso.Tocar),
                    new("[data-ayuda-ancla=\"planillas-importar-pasos\"]", "Los tres pasos",
                        "En «Bajá la planilla» bajás lo que ves en la lista para cambiarlo, o la vacía para cargar nuevos. Completala en Excel o LibreOffice. «¿Qué columnas?» dice cuáles se cambian y cuáles son obligatorias."),
                    new("[data-planilla-archivo-mensaje]", "Elegí el archivo", "Elegí la planilla que completaste.", AccionPaso.Completar),
                    new("[data-ayuda-ancla=\"planillas-importar-subir\"]", "Subir y revisar",
                        "Tocá «Subir y revisar»: todavía no cambia nada. Vas a ver qué pasa con cada fila antes de tocar «Aplicar la planilla». El recorrido termina acá.")
                ],
                PermisosTarea: PuedeSubirClientes),
            new("planillas-exportar", "Exportar un listado", IntroduccionTarea, ListadoClientes, [ClientesVer],
                ["Views/Shared/Components/PlanillasMenu/Default.cshtml"],
                [
                    AbrirPlanillas,
                    new("[data-ayuda-ancla=\"planillas-exportar\"]", "Exportar",
                        "Tocá «Exportar a Excel» o, abajo, «Exportar en CSV». Baja lo que ves en la lista: si querés menos filas, buscá o filtrá antes. El recorrido termina acá.")
                ],
                PermisosTarea: [new("clientes", "export")]),
            new("planillas-columnas", "Ver qué lleva cada columna", IntroduccionTarea, ListadoClientes, [ClientesVer],
                ["Views/Shared/Components/PlanillasMenu/Default.cshtml", "Views/Shared/Components/PlanillasMenu/_Ayuda.cshtml"],
                [
                    new("[data-ayuda-ancla=\"planillas-ayuda\"]", "El signo de pregunta",
                        "Tocá el signo de pregunta, al lado de «Importar / Exportar».", AccionPaso.Tocar),
                    new("[data-dialogo-cerrar]", "Cómo importar y exportar",
                        "La ventana explica cada opción del menú y las columnas de este listado. Cuando termines, «Entendido» la cierra. El recorrido termina acá.")
                ],
                PermisosTarea: [new("clientes", "export", "importar")]),
            new("planillas-precios", "Cambiar precios con una planilla", IntroduccionTarea, ListadoInventario, [ProductosVer], VistasPlanillas,
                [
                    AbrirPlanillas,
                    new("[data-ayuda-ancla=\"planillas-precios\"]", "Importar precios", "Tocá «Importar precios…».", AccionPaso.Tocar),
                    new("[data-ayuda-ancla=\"planillas-precios-pasos\"]", "Los pasos",
                        "Bajá la planilla con lo que ves en la lista y escribí el costo y el precio nuevos en las columnas del título amarillo. Con los precios en dólares, esta planilla no se usa."),
                    new("[data-ayuda-ancla=\"planillas-precios-pie\"]", "Subir y revisar",
                        "Elegí el archivo y tocá «Subir y revisar»: antes de cambiar nada ves qué cambia en cada producto. Con los precios en dólares, acá está «Ir a Precios en dólares». El recorrido termina acá.")
                ],
                PermisosTarea: [new("productos", "export"), new("precios", "view"), new("precios", "importar"), new("precios", "apply")]),
            new("planillas-stock", "Cargar el stock contado con una planilla", IntroduccionTarea, ListadoInventario, [ProductosVer],
                VistasPlanillas,
                [
                    AbrirPlanillas,
                    new("[data-ayuda-ancla=\"planillas-stock\"]", "Importar stock contado", "Tocá «Importar stock contado…».", AccionPaso.Tocar),
                    new("[data-ayuda-ancla=\"planillas-stock-pasos\"]", "Los pasos",
                        "Bajá la planilla y escribí lo que contaste en la columna del título amarillo. Cada diferencia queda como un ajuste de stock."),
                    new("[data-planilla-archivo-mensaje]", "Elegí el archivo", "Elegí la planilla que completaste.", AccionPaso.Completar),
                    new("[data-ayuda-ancla=\"planillas-stock-subir\"]", "Subir y revisar",
                        "Tocá «Subir y revisar»: antes de cargar nada ves la diferencia de cada producto. El recorrido termina acá.")
                ],
                PermisosTarea: [new("movimientos", "view"), new("movimientos", "create")]),
            new("planillas-aplicar", "Aplicar una planilla que subiste", IntroduccionTarea, ListadoClientes, [ClientesVer], VistasPlanillaSubida,
                [
                    .. AbrirPlanillaSubida("la planilla que revisaste y todavía no aplicaste"),
                    new("[data-ayuda-ancla=\"planillas-aplicar\"]", "Aplicar",
                        "Revisá lo que se va a crear y cambiar. Este botón pide confirmar con «Aplicar», y recién ahí cambian los datos. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: PlanillaSubida)
                ],
                PermisosTarea: PuedeSubirClientes,
                Requisito: new("una planilla de clientes que subiste y todavía no aplicaste", "planillas-importar")),
            new("planillas-descartar", "Descartar una planilla que subiste", IntroduccionTarea, ListadoClientes, [ClientesVer], VistasPlanillaSubida,
                [
                    .. AbrirPlanillaSubida("la planilla que no querés aplicar"),
                    new("[data-ayuda-ancla=\"planillas-descartar\"]", "Descartar la planilla",
                        "«Descartar la planilla» la deja sin usar, en el acto: no crea ni cambia nada. El recorrido termina acá: lo tocás vos.",
                        Pantalla: PlanillaSubida)
                ],
                PermisosTarea: PuedeSubirClientes,
                Requisito: new("una planilla de clientes que subiste y todavía no aplicaste", "planillas-importar")),
            new("planillas-deshacer", "Deshacer una planilla aplicada", IntroduccionTarea, ListadoClientes, [ClientesVer], VistasPlanillaSubida,
                [
                    .. AbrirPlanillaSubida("la planilla que aplicaste"),
                    new("[data-ayuda-ancla=\"planillas-deshacer\"]", "Deshacer",
                        "Este botón vuelve todo atrás o nada: lo que cambió vuelve a como estaba y lo que creó se da de baja. Pide confirmar con «Deshacer». Debajo dice qué lo puede impedir. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: PlanillaSubida)
                ],
                PermisosTarea: PuedeSubirClientes,
                Requisito: new("una planilla de clientes que ya aplicaste", "planillas-aplicar")),
            .. AyudaVentas.Recorridos,
            .. AyudaMoneda.Recorridos,
            .. AyudaInventario.Recorridos,
            .. AyudaMercadoLibre.Recorridos,
            .. AyudaSeguridad.Recorridos,
            .. AyudaCaja.Recorridos,
            .. AyudaClientes.Recorridos,
            .. AyudaDocumentos.Recorridos,
            .. AyudaCuenta.Recorridos,
            .. AyudaTablero.Recorridos,
            .. AyudaConfiguracion.Recorridos,
            .. AyudaProveedores.Recorridos,
            .. AyudaReportes.Recorridos
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            // Sin permisos: la ve cualquier usuario con sesión (PuedeVer). Solo describe lo que ve todo el mundo.
            new("primeros-pasos", ModuloGeneral, "Primeros pasos",
                "Entrar y salir, moverte con el menú y las pestañas, pedir ayuda, imprimir el manual y qué hacer si no ves algo.",
                ["empezar", "inicio", "primeros pasos", "menu", "pestanas", "entrar", "salir", "cerrar sesion", "contrasena", "usuario",
                 "ayuda", "manual", "imprimir", "pdf", "permiso", "no veo"],
                [],
                [DashboardIndex, CentroDeAyuda],
                "~/Views/Ayuda/Guias/Inicio/_PrimerosPasos.cshtml",
                "menu-y-encabezado",
                [],
                ["Views/Shared/_Layout.cshtml", "Areas/Identity/Pages/Account/Login.cshtml", "Helpers/NavegacionModulos.cs"],
                OtrosRecorridos: ["ayuda-pedir", "ayuda-imprimir-manual", "ayuda-si-no-ves-algo", "cuenta-cerrar-sesion"]),
            // Común a los cinco listados con «Importar / Exportar» (Clientes, Proveedores y, en Inventario, Productos, Categorías y Marcas). Es
            // del módulo general pero pide permisos: la ve quien puede usar el menú en algún listado. El parcial muestra solo lo que el usuario
            // puede hacer, como el «?» del menú. Un recorrido por cada opción del menú, y aplicar, descartar o deshacer una planilla ya
            // subida desde «Tus últimas planillas» (en Clientes).
            new("planillas-importar-exportar", ModuloGeneral, "Importar y exportar con una planilla",
                "Bajar un listado a Excel o CSV, o subir una planilla para crear o cambiar muchos registros, precios o el stock contado de una vez.",
                ["planilla", "planillas", "excel", "csv", "importar", "exportar", "subir planilla", "descargar", "carga masiva", "muchos a la vez",
                 "precios por planilla", "stock contado", "recuento", "deshacer planilla", "clientes", "proveedores", "productos", "categorias",
                 "marcas"],
                UsanPlanillas,
                [ListadoClientes, ListadoProveedores, ListadoInventario],
                "~/Views/Ayuda/Guias/Inicio/_PlanillasImportarExportar.cshtml",
                "planillas-importar",
                [],
                ["Views/Shared/Components/PlanillasMenu/Default.cshtml", "Views/Shared/Components/PlanillasMenu/_Ayuda.cshtml",
                 "Views/Shared/_PlanillaPasos.cshtml", "Views/Planillas/LotePlanilla.cshtml", "Views/Planillas/LotePrecios.cshtml",
                 "Views/Planillas/LoteStock.cshtml", "Services/Planillas/PlanillasUi.cs"],
                OtrosRecorridos: ["planillas-exportar", "planillas-columnas", "planillas-precios", "planillas-stock", "planillas-aplicar",
                    "planillas-descartar", "planillas-deshacer"]),
            .. AyudaVentas.Guias,
            .. AyudaMoneda.Guias,
            .. AyudaProveedores.Guias,
            .. AyudaInventario.Guias,
            .. AyudaReportes.Guias,
            .. AyudaMercadoLibre.Guias,
            .. AyudaSeguridad.Guias,
            .. AyudaCaja.Guias,
            .. AyudaClientes.Guias,
            .. AyudaDocumentos.Guias,
            .. AyudaTablero.Guias,
            .. AyudaConfiguracion.Guias,
            .. AyudaCuenta.Guias
        ];

        public static ModuloAyuda? Modulo(string? clave) =>
            Modulos.FirstOrDefault(m => string.Equals(m.Clave, clave, StringComparison.OrdinalIgnoreCase));

        public static GuiaAyuda? Guia(string? clave) =>
            Guias.FirstOrDefault(g => string.Equals(g.Clave, clave, StringComparison.OrdinalIgnoreCase));

        public static RecorridoAyuda? Recorrido(string? clave) =>
            Recorridos.FirstOrDefault(r => string.Equals(r.Clave, clave, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// true si el usuario tiene alguno de los permisos de la guía (SuperAdmin ve todas) y cumple su condición, si la tiene. Una guía sin
        /// permisos (las de <see cref="ModuloGeneral"/>) la ve cualquier usuario con sesión.
        /// </summary>
        public static bool PuedeVer(ClaimsPrincipal user, GuiaAyuda guia) =>
            (guia.Permisos.Count == 0
                ? user.Identity?.IsAuthenticated == true
                : user.TieneCualquierPermiso(guia.Permisos.Select(p => (p.Modulo, p.Accion)).ToArray()))
            && (guia.Condicion?.Invoke(user) ?? true);

        public static IReadOnlyList<GuiaAyuda> GuiasVisibles(ClaimsPrincipal user) =>
            Guias.Where(g => PuedeVer(user, g)).ToList();

        /// <summary>true si la pantalla es la del controller y la acción dados (sin distinguir mayúsculas).</summary>
        public static bool Es(PantallaAyuda pantalla, string? controlador, string? accion) =>
            string.Equals(pantalla.Controlador, controlador, StringComparison.OrdinalIgnoreCase)
            && string.Equals(pantalla.Accion, accion, StringComparison.OrdinalIgnoreCase);

        /// <summary>Guías de la pantalla actual que el usuario puede ver.</summary>
        public static IReadOnlyList<GuiaAyuda> GuiasDePantalla(ClaimsPrincipal user, string? controlador, string? accion) =>
            GuiasVisibles(user).Where(g => g.Pantallas.Any(p => Es(p, controlador, accion))).ToList();

        /// <summary>
        /// Guías del módulo de la pantalla actual que no son de esta pantalla: un módulo de <see cref="NavegacionModulos"/> o el de las pantallas
        /// del catálogo con el mismo controlador.
        /// </summary>
        public static IReadOnlyList<GuiaAyuda> GuiasDelModulo(ClaimsPrincipal user, string? controlador, string? accion)
        {
            var visibles = GuiasVisibles(user);
            return visibles
                .Where(g => !g.Pantallas.Any(p => Es(p, controlador, accion)))
                .Where(g => NavegacionModulos.PerteneceA(g.Modulo, controlador)
                    || g.Pantallas.Any(p => string.Equals(p.Controlador, controlador, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        /// <summary>
        /// Guías de un diálogo «¿Cómo funciona?» que el usuario puede ver, en el orden de sus pestañas. El diálogo no muestra las demás aunque
        /// el usuario pueda abrir la pantalla: la guía no permitida tampoco se ve en el centro.
        /// </summary>
        public static IReadOnlyList<(PestanaAyuda Pestana, GuiaAyuda Guia)> GuiasDelDialogo(ClaimsPrincipal user, IEnumerable<PestanaAyuda> pestanas) =>
            pestanas
                .Select(p => (Pestana: p, Guia: Guia(p.Clave)))
                .Where(x => x.Guia is not null && PuedeVer(user, x.Guia))
                .Select(x => (x.Pestana, x.Guia!))
                .ToList();

        /// <summary>Guía a la que pertenece el recorrido.</summary>
        public static GuiaAyuda? GuiaDe(RecorridoAyuda recorrido) =>
            Guias.FirstOrDefault(g => g.TodosLosRecorridos.Contains(recorrido.Clave));

        /// <summary>
        /// true si el usuario puede abrir la pantalla del recorrido, tiene alguno de sus permisos de tarea (si los tiene) y ve su guía.
        /// </summary>
        public static bool PuedeRecorrer(ClaimsPrincipal user, RecorridoAyuda recorrido) =>
            recorrido.PermisosPantalla.All(p => user.TienePermiso(p.Modulo, p.Accion))
            && (recorrido.PermisosTarea ?? []).All(p => user.TienePermiso(p.Modulo, p.Accion)
                || (p.AccionAlternativa is { } alternativa && user.TienePermiso(p.Modulo, alternativa)))
            && GuiaDe(recorrido) is { } guia && PuedeVer(user, guia);

        /// <summary>Recorridos de la guía que el usuario puede hacer, en el orden de la guía.</summary>
        public static IReadOnlyList<RecorridoAyuda> RecorridosDe(ClaimsPrincipal user, GuiaAyuda guia) =>
            guia.TodosLosRecorridos
                .Select(Recorrido)
                .Where(r => r is not null && PuedeRecorrer(user, r))
                .Select(r => r!)
                .ToList();

        /// <summary>
        /// Recorridos que el usuario puede hacer y que pasan por la pantalla actual: los que empiezan en ella y los de tarea con algún paso en
        /// ella (para seguir un recorrido que viene de otra página). Primero el de la pantalla («Recorrer esta pantalla»).
        /// </summary>
        public static IReadOnlyList<RecorridoAyuda> RecorridosDePantalla(ClaimsPrincipal user, string? controlador, string? accion) =>
            Recorridos
                .Where(r => (Es(r.Pantalla, controlador, accion) || r.Pasos.Any(p => Es(r.PantallaDe(p), controlador, accion)))
                    && PuedeRecorrer(user, r))
                .OrderBy(r => r.DeTarea)
                .ToList();

        /// <summary>
        /// Recorrido de tarea pedido con <c>?recorrido=</c> que no pasa por esta pantalla: la que lo pedía mandó al usuario acá (Nueva venta sin
        /// una caja abierta vuelve al listado con su aviso). erp-recorrido.js dice que empieza en otra pantalla y qué tiene que haber antes.
        /// null si es de esta pantalla, no existe, no es de tarea o el usuario no puede hacerlo.
        /// </summary>
        public static RecorridoAyuda? RecorridoPedidoDeOtraPantalla(ClaimsPrincipal user, string? clave, string? controlador, string? accion) =>
            Recorrido(clave) is { DeTarea: true } r && PuedeRecorrer(user, r)
                && !Es(r.Pantalla, controlador, accion) && !r.Pasos.Any(p => Es(r.PantallaDe(p), controlador, accion))
                ? r
                : null;

        /// <summary>Recorrido de la pantalla actual (no de tarea) que ofrece «Recorrer esta pantalla», si hay.</summary>
        public static RecorridoAyuda? RecorridoDeLaPantalla(IEnumerable<RecorridoAyuda> recorridos, string? controlador, string? accion) =>
            recorridos.FirstOrDefault(r => !r.DeTarea && Es(r.Pantalla, controlador, accion));
    }
}
