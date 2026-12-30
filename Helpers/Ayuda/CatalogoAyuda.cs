using System.Security.Claims;

namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>Permiso de módulo (<c>modulo.accion</c>) que habilita una guía: la guía se ve con cualquiera de los suyos.</summary>
    public sealed record PermisoAyuda(string Modulo, string Accion)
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
    /// Recorrido guiado. El de pantalla resalta y explica cada parte. El de tarea («Mostrame cómo hacerlo») acompaña al usuario mientras hace
    /// la tarea: el usuario toca y escribe en la pantalla real. Ninguno completa campos ni envía formularios.
    /// </summary>
    /// <param name="PermisosPantalla">Permisos que exige abrir la pantalla: el del controller y el de la acción, todos (el filtro los evalúa por
    /// separado). El centro solo ofrece el recorrido a quien los tiene; <c>AyudaCatalogoTests</c> los compara con los atributos.</param>
    /// <param name="Vistas">Vistas (rutas desde la raíz del repo) donde viven las anclas.</param>
    public sealed record RecorridoAyuda(
        string Clave,
        string Titulo,
        string Introduccion,
        PantallaAyuda Pantalla,
        IReadOnlyList<PermisoAyuda> PermisosPantalla,
        IReadOnlyList<string> Vistas,
        IReadOnlyList<PasoRecorrido> Pasos)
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
        IReadOnlyList<string> Fuentes);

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

        private static readonly PermisoAyuda ProveedoresVer = new("proveedores", "view");
        private static readonly PermisoAyuda ProveedoresCrear = new("proveedores", "create");
        private static readonly PermisoAyuda ProveedoresEditar = new("proveedores", "update");
        private static readonly PermisoAyuda ComprasVer = new("ordenescompra", "view");
        private static readonly PermisoAyuda ComprasCrear = new("ordenescompra", "create");
        private static readonly PermisoAyuda ComprasEditar = new("ordenescompra", "update");
        private static readonly PermisoAyuda ComprasRecibir = new("ordenescompra", "receive");
        private static readonly PermisoAyuda ProductosVer = new("productos", "view");
        private static readonly PermisoAyuda ProductosCrear = new("productos", "create");
        private static readonly PermisoAyuda ProductosEditar = new("productos", "update"); // la pantalla dice «edit»: es el mismo permiso (PermissionAliasHelper)
        private static readonly PermisoAyuda MovimientosVer = new("movimientos", "view");
        private static readonly PermisoAyuda MovimientosCrear = new("movimientos", "create");
        private static readonly PermisoAyuda AlertasVer = new("stock", "viewalerts");
        private static readonly PermisoAyuda PreciosSimular = new("precios", "simulate");

        private static readonly PantallaAyuda DashboardIndex = new("Dashboard", "Index");
        private static readonly PantallaAyuda ProveedorIndex = new("Proveedor", "Index");
        private static readonly PantallaAyuda ProveedorDetails = new("Proveedor", "Details");
        private static readonly PantallaAyuda OrdenCompraIndex = new("OrdenCompra", "Index");
        private static readonly PantallaAyuda OrdenCompraCreate = new("OrdenCompra", "Create");
        private static readonly PantallaAyuda OrdenCompraEdit = new("OrdenCompra", "Edit");
        private static readonly PantallaAyuda OrdenCompraDetails = new("OrdenCompra", "Details");
        private static readonly PantallaAyuda CatalogoIndex = new("Catalogo", "Index");
        private static readonly PantallaAyuda AlertaStockIndex = new("AlertaStock", "Index");
        private static readonly PantallaAyuda MovimientoStockIndex = new("MovimientoStock", "Index");

        // «Para empezar»: el recorrido del menú y el encabezado, y la guía común de «Importar / Exportar». Nombres propios para no depender
        // de los campos de los módulos que se mudan a Helpers/Ayuda/Modulos.
        private static readonly PantallaAyuda CentroDeAyuda = new("Ayuda", "Index");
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
            new("proveedores", "Proveedores y compras", "local_shipping",
                "Cómo cargar un proveedor, hacerle una orden de compra, seguirla y recibir la mercadería."),
            new("inventario", "Inventario", "inventory_2",
                "Cómo buscar un producto, cargarlo, ajustar su stock, atender las alertas y aumentar precios."),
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
            .. AyudaVentas.Recorridos,
            .. AyudaMoneda.Recorridos,
            new("inventario-productos", "Recorrido por Inventario",
                "Te mostramos las partes de la pantalla. El recorrido no cambia nada: podés salir con Esc cuando quieras.",
                CatalogoIndex, [ProductosVer],
                ["Views/Catalogo/Index_tw.cshtml", "Views/Catalogo/_Productos.cshtml", "Views/Catalogo/_ProductosResultados.cshtml",
                 "Views/AlertaStock/_AlertaStockListadoPartial.cshtml", "Views/Shared/_ModuloTabsNav.cshtml",
                 "Views/Shared/_ModuloSubTabsNav.cshtml", "Views/Shared/_Layout.cshtml"],
                [
                    // Cada pestaña (Productos, Alertas, Movimientos, Categorías y marcas) dibuja solo lo suyo: el recorrido muestra lo que está a la vista.
                    new("[data-modulo-tabs]", "Las partes de Inventario",
                        "Productos, Alertas, Movimientos, Categorías y marcas, y Listas de precios. Ves las que tu usuario puede usar."),
                    new("#btn-crear-producto", "Nuevo producto",
                        "Carga un producto. Lo obligatorio está marcado."),
                    new("[data-ayuda-ancla=\"inventario-buscar\"]", "Buscar",
                        "Escribí una parte del nombre, el código, la categoría o la marca. «Más filtros» achica la lista por categoría o marca."),
                    new("#btn-ajuste-masivo", "Aumentar precios",
                        "Sube de una vez el precio de los productos que elijas. Antes de aplicarlo ves cómo queda cada uno."),
                    new("[data-ayuda-ancla=\"inventario-rapidos\"]", "Filtros rápidos",
                        "Activos, Stock bajo, Agotados e Inactivos, con cuántos productos hay en cada uno."),
                    new("[data-ayuda-ancla=\"inventario-tabla\"]", "La lista",
                        "Tocá el nombre de un producto para ver su precio, su stock y sus datos. Cada producto tiene «Editar» (o «Ver», si solo podés mirarlo) y «Más»."),
                    new("[data-ayuda-ancla=\"inventario-alertas\"]", "Alertas",
                        "Los productos que llegaron a su stock mínimo. Desde cada fila ajustás el stock, generás una orden de compra o resolvés la alerta."),
                    new("[data-ajuste-stock-open]", "Registrar ajuste",
                        "Para un conteo, una rotura o algo que entró sin orden de compra. Elegís el producto y decís qué pasó."),
                    new("[data-ayuda-ancla=\"modulo-vistas\"]", "Categorías o marcas",
                        "Elegí qué ver. Cada una tiene su botón para cargar una nueva."),
                    new("#btn-ayuda", "Ayuda de esta pantalla",
                        "Volvé a «¿Cómo funciona?» cuando quieras repasar algo o buscar otra guía.")
                ]),
            .. AyudaMercadoLibre.Recorridos,
            .. AyudaSeguridad.Recorridos,
            .. AyudaCaja.Recorridos,
            .. AyudaClientes.Recorridos,
            .. AyudaTablero.Recorridos,
            .. AyudaConfiguracion.Recorridos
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
                ["Views/Shared/_Layout.cshtml", "Areas/Identity/Pages/Account/Login.cshtml", "Helpers/NavegacionModulos.cs"]),
            // Común a los cinco listados con «Importar / Exportar» (Clientes, Proveedores y, en Inventario, Productos, Categorías y Marcas). Es
            // del módulo general pero pide permisos: la ve quien puede usar el menú en algún listado. El parcial muestra solo lo que el usuario
            // puede hacer, como el «?» del menú. Sin recorrido: hacen falta anclas en el componente compartido (cobertura.md, sección 1).
            new("planillas-importar-exportar", ModuloGeneral, "Importar y exportar con una planilla",
                "Bajar un listado a Excel o CSV, o subir una planilla para crear o cambiar muchos registros, precios o el stock contado de una vez.",
                ["planilla", "planillas", "excel", "csv", "importar", "exportar", "subir planilla", "descargar", "carga masiva", "muchos a la vez",
                 "precios por planilla", "stock contado", "recuento", "deshacer planilla", "clientes", "proveedores", "productos", "categorias",
                 "marcas"],
                UsanPlanillas,
                [ListadoClientes, ListadoProveedores, ListadoInventario],
                "~/Views/Ayuda/Guias/Inicio/_PlanillasImportarExportar.cshtml",
                null,
                [],
                ["Views/Shared/Components/PlanillasMenu/Default.cshtml", "Views/Shared/Components/PlanillasMenu/_Ayuda.cshtml",
                 "Views/Shared/_PlanillaPasos.cshtml", "Views/Planillas/LotePlanilla.cshtml", "Views/Planillas/LotePrecios.cshtml",
                 "Views/Planillas/LoteStock.cshtml", "Services/Planillas/PlanillasUi.cs"]),
            .. AyudaVentas.Guias,
            .. AyudaMoneda.Guias,
            new("cargar-un-proveedor", "proveedores", "Cargar y consultar un proveedor",
                "Qué datos pide, qué muestra su ficha (lo que le debés, sus órdenes y sus productos) y cómo dejar de usarlo.",
                ["proveedor", "proveedores", "alta", "nuevo", "cuit", "razon social", "ficha", "le debes", "deuda", "inactivo", "eliminar", "baja"],
                [ProveedoresVer, ProveedoresCrear, ProveedoresEditar],
                [ProveedorIndex, ProveedorDetails],
                "~/Views/Ayuda/Guias/Proveedores/_CargarUnProveedor.cshtml",
                null,
                [new("proveedores/cargar-un-proveedor/listado", "Pantalla Proveedores, con el buscador, el botón para cargar uno nuevo y la lista")],
                ["docs/cierre-final/decisiones-cierre-integral.md (Q-41: D7 y D11)", "Services/ProveedorService.cs", "Controllers/ProveedorController.cs"]),
            new("orden-de-compra", "proveedores", "Hacer una orden de compra y seguirla",
                "Los estados de una orden, cómo se arma, cómo avanza y cuándo se puede editar, cancelar o eliminar.",
                ["orden", "ordenes", "compra", "compras", "pedido", "pedir", "estado", "borrador", "enviada", "confirmada", "transito", "cancelar", "vencida"],
                [ComprasVer, ComprasCrear, ComprasEditar],
                [OrdenCompraIndex, OrdenCompraCreate, OrdenCompraEdit, OrdenCompraDetails, ProveedorDetails],
                "~/Views/Ayuda/Guias/Compras/_OrdenDeCompra.cshtml",
                null,
                [new("proveedores/orden-de-compra/listado", "Pantalla Órdenes de compra, con el buscador, los filtros y las órdenes con su estado")],
                ["docs/cierre-final/decisiones-cierre-integral.md (Q-41: D2, D3 y D6)", "Helpers/OrdenCompraTransiciones.cs", "Helpers/OrdenCompraUiHelper.cs", "Services/OrdenCompraService.cs"]),
            new("recibir-mercaderia", "proveedores", "Recibir la mercadería de una orden",
                "Cómo registrar lo que llegó, qué pasa con el stock y con la orden si llega una parte, y cuándo se registra la factura.",
                ["recibir", "recepcion", "mercaderia", "llego", "stock", "ingreso", "parcial", "completo", "factura"],
                [ComprasRecibir],
                [OrdenCompraDetails],
                "~/Views/Ayuda/Guias/Compras/_RecibirMercaderia.cshtml",
                null,
                [],
                ["Services/OrdenCompraService.cs (RecepcionarAsync)", "wwwroot/js/ordencompra-details.js"]),
            new("buscar-un-producto", "inventario", "Buscar y consultar un producto",
                "Buscar por nombre o código, usar los filtros rápidos y ver el precio, el stock y los datos de un producto sin salir de la lista.",
                ["buscar", "producto", "codigo", "filtro", "stock bajo", "agotado", "inactivo", "precio", "panel", "columnas", "ver"],
                [ProductosVer],
                [CatalogoIndex],
                "~/Views/Ayuda/Guias/Inventario/_BuscarUnProducto.cshtml",
                "inventario-productos",
                [new("inventario/buscar-un-producto/listado", "Pestaña Productos de Inventario, con el buscador, los filtros rápidos y la lista con precio y stock")],
                ["docs/ux-ui/modulos/catalogo/plan.md (S-01, S-12, S-29 y §9.0)", "Views/Catalogo/_ProductoVer.cshtml", "Services/CatalogoService.cs"]),
            new("cargar-un-producto", "inventario", "Cargar o modificar un producto",
                "Qué datos son obligatorios, cómo se calcula el precio de venta, cómo dejar de vender un producto y dónde se cargan las categorías y las marcas.",
                ["nuevo producto", "alta", "editar", "modificar", "precio de venta", "costo", "ganancia", "margen", "comision", "activo", "desactivar", "eliminar", "categoria", "marca", "numero de serie"],
                [ProductosCrear, ProductosEditar],
                [CatalogoIndex],
                "~/Views/Ayuda/Guias/Inventario/_CargarUnProducto.cshtml",
                null,
                [],
                ["docs/ux-ui/modulos/catalogo/plan.md (S-07 a S-11)", "Views/Catalogo/_ProductoFormulario.cshtml", "wwwroot/js/producto-precio-calculo.js"]),
            new("ajustar-stock", "inventario", "Ajustar el stock y ver los movimientos",
                "Registrar lo que entró, lo que salió o lo que contaste, y dónde ver la historia del stock de cada producto.",
                ["stock", "ajuste", "ajustar", "conteo", "inventario fisico", "entro", "salio", "rotura", "movimiento", "movimientos", "kardex", "remito"],
                [MovimientosVer, MovimientosCrear],
                [CatalogoIndex, MovimientoStockIndex],
                "~/Views/Ayuda/Guias/Inventario/_AjustarStock.cshtml",
                null,
                [new("inventario/ajustar-stock/movimientos", "Pestaña Movimientos de Inventario, con cada entrada, salida y ajuste del stock")],
                ["docs/ux-ui/modulos/catalogo/plan.md (S-04 a S-06 y S-15)", "Views/MovimientoStock/_AjusteStockModal.cshtml", "wwwroot/js/ajuste-stock-modal.js"]),
            new("alertas-de-stock", "inventario", "Alertas de stock",
                "Cuándo aparece una alerta, qué son las críticas y qué hacer con cada una: reponer, generar una orden de compra o resolverla.",
                ["alerta", "alertas", "stock minimo", "stock bajo", "critica", "agotado", "reponer", "resolver", "ignorar", "en proceso"],
                [AlertasVer],
                [CatalogoIndex, AlertaStockIndex, DashboardIndex],
                "~/Views/Ayuda/Guias/Inventario/_AlertasDeStock.cshtml",
                null,
                [new("inventario/alertas-de-stock/listado", "Pestaña Alertas de Inventario, con las alertas pendientes y su prioridad")],
                ["docs/ux-ui/modulos/catalogo/plan.md (S-16 y S-17)", "Services/AlertaStockService.cs", "Helpers/AlertaStockUi.cs"]),
            new("aumentar-precios", "inventario", "Aumentar precios",
                "Subir el precio de muchos productos de una vez, ver antes cómo queda cada uno y deshacerlo si te equivocaste.",
                ["aumento", "aumentar", "precio", "precios", "inflacion", "porcentaje", "masivo", "redondeo", "deshacer", "revertir", "lista de precios"],
                [PreciosSimular],
                [CatalogoIndex],
                "~/Views/Ayuda/Guias/Inventario/_AumentarPrecios.cshtml",
                null,
                [],
                ["docs/ux-ui/modulos/catalogo/plan.md (S-10)", "wwwroot/js/precio-aumento-modal.js", "Services/PrecioService.cs"]),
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
        /// true si el usuario tiene alguno de los permisos de la guía (SuperAdmin ve todas). Una guía sin permisos (las de
        /// <see cref="ModuloGeneral"/>) la ve cualquier usuario con sesión.
        /// </summary>
        public static bool PuedeVer(ClaimsPrincipal user, GuiaAyuda guia) =>
            guia.Permisos.Count == 0
                ? user.Identity?.IsAuthenticated == true
                : user.TieneCualquierPermiso(guia.Permisos.Select(p => (p.Modulo, p.Accion)).ToArray());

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

        /// <summary>true si el usuario puede abrir la pantalla del recorrido y ver su guía.</summary>
        public static bool PuedeRecorrer(ClaimsPrincipal user, RecorridoAyuda recorrido) =>
            recorrido.PermisosPantalla.All(p => user.TienePermiso(p.Modulo, p.Accion))
            && GuiasVisibles(user).Any(g => g.Recorrido == recorrido.Clave);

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

        /// <summary>Recorrido de la pantalla actual (no de tarea) que ofrece «Recorrer esta pantalla», si hay.</summary>
        public static RecorridoAyuda? RecorridoDeLaPantalla(IEnumerable<RecorridoAyuda> recorridos, string? controlador, string? accion) =>
            recorridos.FirstOrDefault(r => !r.DeTarea && Es(r.Pantalla, controlador, accion));
    }
}
