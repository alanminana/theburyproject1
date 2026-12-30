namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías y recorridos de Inventario: Productos, Alertas, Movimientos, Categorías y marcas, Listas de precios (con los cambios por lotes),
    /// las unidades con número de serie y los precios en dólares de cada producto. <see cref="CatalogoAyuda"/> los junta con los demás
    /// módulos. Matriz y motivos de cada tarea sin recorrido: <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>.
    /// </summary>
    internal static class AyudaInventario
    {
        public const string Clave = "inventario";

        private static readonly PermisoAyuda ProductosVer = new("productos", "view");
        private static readonly PermisoAyuda ProductosCrear = new("productos", "create");
        private static readonly PermisoAyuda ProductosEditar = new("productos", "update"); // la pantalla dice «edit»: es el mismo permiso (PermissionAliasHelper)
        private static readonly PermisoAyuda MovimientosVer = new("movimientos", "view");
        private static readonly PermisoAyuda MovimientosCrear = new("movimientos", "create");
        private static readonly PermisoAyuda AlertasVer = new("stock", "viewalerts");
        private static readonly PermisoAyuda CategoriasCrear = new("categorias", "create");
        private static readonly PermisoAyuda CategoriasEditar = new("categorias", "update");
        private static readonly PermisoAyuda CategoriasEliminar = new("categorias", "delete");
        private static readonly PermisoAyuda MarcasCrear = new("marcas", "create");
        private static readonly PermisoAyuda MarcasEditar = new("marcas", "update");
        private static readonly PermisoAyuda MarcasEliminar = new("marcas", "delete");
        private static readonly PermisoAyuda PreciosVer = new("precios", "view");
        private static readonly PermisoAyuda PreciosSimular = new("precios", "simulate");
        private static readonly PermisoAyuda PreciosAprobar = new("precios", "approve");
        private static readonly PermisoAyuda PreciosAplicar = new("precios", "apply");
        private static readonly PermisoAyuda PreciosRevertir = new("precios", "revert");
        private static readonly PermisoAyuda ListasCrear = new("precios", "create");
        private static readonly PermisoAyuda ListasEditar = new("precios", "update");
        private static readonly PermisoAyuda ListasEliminar = new("precios", "delete");
        private static readonly PermisoAyuda ConfiguracionEditar = new("configuracion", "update");
        private static readonly PermisoAyuda MlSync = new("mercadolibre", "sync");

        private static readonly PantallaAyuda DashboardIndex = new("Dashboard", "Index");
        private static readonly PantallaAyuda CatalogoIndex = new("Catalogo", "Index");
        private static readonly PantallaAyuda AlertaStockIndex = new("AlertaStock", "Index");
        private static readonly PantallaAyuda MovimientoStockIndex = new("MovimientoStock", "Index");
        private static readonly PantallaAyuda Kardex = new("MovimientoStock", "Kardex");
        private static readonly PantallaAyuda FichaInventario = new("Producto", "Inventario");
        private static readonly PantallaAyuda Unidades = new("Producto", "Unidades");
        private static readonly PantallaAyuda UnidadesGlobal = new("Producto", "UnidadesGlobal");
        private static readonly PantallaAyuda ListaPrecioIndex = new("ListaPrecio", "Index");
        private static readonly PantallaAyuda ListaPrecioCrear = new("ListaPrecio", "Crear");
        private static readonly PantallaAyuda ListaPrecioEditar = new("ListaPrecio", "Editar");
        private static readonly PantallaAyuda ListaPrecioPrecios = new("ListaPrecio", "Precios");
        private static readonly PantallaAyuda ListaPrecioFijar = new("ListaPrecio", "FijarPrecio");
        private static readonly PantallaAyuda LotesIndex = new("CambiosPrecios", "Index");
        private static readonly PantallaAyuda LoteSimular = new("CambiosPrecios", "Simular");
        private static readonly PantallaAyuda LotePreview = new("CambiosPrecios", "Preview");
        private static readonly PantallaAyuda LoteAutorizar = new("CambiosPrecios", "Autorizar");
        private static readonly PantallaAyuda LoteAplicar = new("CambiosPrecios", "Aplicar");
        private static readonly PantallaAyuda LoteRevertir = new("CambiosPrecios", "Revertir");
        private static readonly PantallaAyuda PreciosDolaresIndex = new("PreciosDolares", "Index");
        private static readonly PantallaAyuda PreciosDolaresProducto = new("PreciosDolares", "Producto");

        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"{nombre}\"]";

        public static readonly ModuloAyuda Modulo = new(Clave, "Inventario", "inventory_2",
            "Cómo buscar y cargar productos, ajustar su stock, atender las alertas y manejar los precios: aumentos, listas y cambios por lotes.");

        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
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
            // Termina en «Guardar producto», sin tocarlo. El panel de alta y el de edición usan el mismo formulario: las anclas están en los
            // dos y el recorrido señala el que se ve.
            new("inventario-cargar-producto", "Cargar un producto", Introduccion, CatalogoIndex, [ProductosVer],
                ["Views/Catalogo/Index_tw.cshtml", "Views/Catalogo/_ProductoFormulario.cshtml"],
                [
                    new("#btn-crear-producto", "Abrí el panel", "Tocá «Nuevo producto». Se abre un panel al costado.", AccionPaso.Tocar),
                    new(Ancla("inventario-producto-datos"), "Lo esencial",
                        "Escribí el nombre y el código, y elegí la categoría y la marca. Lo que dice «(obligatorio)» no puede quedar vacío.",
                        AccionPaso.Completar),
                    new(Ancla("inventario-producto-precio"), "Costo y precio",
                        "Escribí el «Costo de compra con IVA» y la «Ganancia en %»: el «Precio de venta con IVA» se calcula solo. También podés escribir el precio y se calcula la ganancia.",
                        AccionPaso.Completar),
                    new(Ancla("inventario-producto-stock"), "Stock",
                        "Cargá el «Stock inicial» y el «Stock mínimo». Cuando el stock llega al mínimo, el producto aparece en «Stock bajo» y en Alertas.",
                        AccionPaso.Completar),
                    new(Ancla("inventario-producto-guardar"), "Guardar",
                        "Revisá los datos y tocá «Guardar producto». El recorrido termina acá: guardás vos.")
                ]),
            // Desde la fila del producto, como lo cuenta la guía. Termina en «Registrar ajuste», que todavía pide confirmar.
            new("inventario-ajustar-stock", "Ajustar el stock", Introduccion, CatalogoIndex, [ProductosVer],
                ["Views/Catalogo/_Productos.cshtml", "Views/Catalogo/_ProductoFila.cshtml", "Views/MovimientoStock/_AjusteStockModal.cshtml"],
                [
                    new(Ancla("inventario-buscar"), "Buscá el producto",
                        "Escribí una parte del nombre o el código. La lista cambia mientras escribís.", AccionPaso.Completar),
                    new("[data-row-actions-open]", "Abrí sus opciones", "Tocá «Más» en la fila del producto.", AccionPaso.Tocar),
                    new("#catalogo-menu-ajustar", "Ajustar stock", "Tocá «Ajustar stock». Se abre la ventana con el producto elegido.",
                        AccionPaso.Tocar),
                    new(Ancla("inventario-ajuste-tipo"), "¿Qué pasó?",
                        "Elegí «Entró mercadería», «Salió mercadería» o «Conté el stock».", AccionPaso.Completar),
                    new(Ancla("inventario-ajuste-cantidad"), "Cantidad",
                        "Escribí la cantidad. Debajo ves en cuánto queda el stock.", AccionPaso.Completar),
                    new(Ancla("inventario-ajuste-motivo"), "Motivo",
                        "Escribí por qué, por ejemplo un conteo. La «Referencia», como un número de remito, es opcional.", AccionPaso.Completar),
                    new(Ancla("inventario-ajuste-registrar"), "Registrar",
                        "Tocá «Registrar ajuste», revisá el resumen y confirmá con «Registrar movimiento». El recorrido termina acá: lo registrás vos.")
                ]),
            // Empieza en el listado de listas y sigue en la pantalla de alta. Termina en «Crear lista», sin tocarlo.
            new("inventario-crear-lista", "Crear una lista de precios", Introduccion, ListaPrecioIndex, [PreciosVer],
                ["Views/ListaPrecio/Index_tw.cshtml", "Views/ListaPrecio/Form_tw.cshtml"],
                [
                    new(Ancla("inventario-lista-nueva"), "Nueva lista", "Tocá «Nueva lista».", AccionPaso.Tocar),
                    new(Ancla("inventario-lista-datos"), "Datos",
                        "Escribí el «Nombre» y el «Código». Si querés que Venta y Cotización usen esta lista, marcá «Lista predeterminada (la usan Venta y Cotización)».",
                        AccionPaso.Completar, Pantalla: ListaPrecioCrear),
                    new(Ancla("inventario-lista-sugerido"), "Precio sugerido",
                        "«Margen sobre costo (%)» y «Recargo (%)» calculan un precio sugerido. No cambian ningún precio: se cobra recién cuando lo fijás.",
                        AccionPaso.Completar, Pantalla: ListaPrecioCrear),
                    new("[data-lp-avanzadas]", "Opciones avanzadas",
                        "Si hace falta, abrí «Opciones avanzadas»: el tipo, las cuotas, el margen mínimo, el redondeo, el orden y las notas.",
                        AccionPaso.Completar, Pantalla: ListaPrecioCrear),
                    new(Ancla("inventario-lista-guardar"), "Crear",
                        "Tocá «Crear lista» cuando esté todo. El recorrido termina acá: la creás vos.", Pantalla: ListaPrecioCrear)
                ]),
            // Empieza en el listado de lotes y sigue en «Nueva simulación». Termina en «Simular», sin tocarlo: simular no cambia precios,
            // pero guarda el lote.
            new("inventario-simular-lote", "Simular un cambio de precios por lotes", Introduccion, LotesIndex, [PreciosVer],
                ["Views/CambiosPrecios/Index.cshtml", "Views/CambiosPrecios/Simular.cshtml"],
                [
                    new(Ancla("inventario-lote-nuevo"), "Nueva simulación", "Tocá «Nueva simulación».", AccionPaso.Tocar),
                    new(Ancla("inventario-lote-cambio"), "El cambio",
                        "Poné un «Nombre del lote», elegí «Cómo se calcula» y el «Sentido», y escribí el «Valor».",
                        AccionPaso.Completar, Pantalla: LoteSimular),
                    new(Ancla("inventario-lote-listas"), "Listas",
                        "Marcá las listas de precios que cambian.", AccionPaso.Completar, Pantalla: LoteSimular),
                    new(Ancla("inventario-lote-alcance"), "Alcance",
                        "Para cambiar solo una parte, abrí «Limitar el alcance» y elegí categorías o marcas. Sin límites, entran todos los productos con precio en esas listas.",
                        AccionPaso.Completar, Pantalla: LoteSimular),
                    new(Ancla("inventario-lote-simular"), "Simular",
                        "Tocá «Simular» para ver cómo queda cada precio. Simular no cambia ningún precio. El recorrido termina acá.",
                        Pantalla: LoteSimular)
                ])
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("buscar-un-producto", Clave, "Buscar y consultar un producto",
                "Buscar por nombre o código, usar los filtros rápidos y ver el precio, el stock y los datos de un producto sin salir de la lista.",
                ["buscar", "producto", "codigo", "filtro", "stock bajo", "agotado", "inactivo", "precio", "panel", "columnas", "ver"],
                [ProductosVer],
                [CatalogoIndex],
                "~/Views/Ayuda/Guias/Inventario/_BuscarUnProducto.cshtml",
                "inventario-productos",
                [new("inventario/buscar-un-producto/listado", "Pestaña Productos de Inventario, con el buscador, los filtros rápidos y la lista con precio y stock")],
                ["docs/ux-ui/modulos/catalogo/plan.md (S-01, S-12, S-29 y §9.0)", "Views/Catalogo/_ProductoVer.cshtml", "Services/CatalogoService.cs"]),
            new("cargar-un-producto", Clave, "Cargar o modificar un producto",
                "Qué datos son obligatorios, cómo se calcula el precio de venta y cómo dejar de vender un producto.",
                ["nuevo producto", "alta", "editar", "modificar", "precio de venta", "costo", "ganancia", "margen", "comision", "activo", "desactivar", "eliminar", "numero de serie"],
                [ProductosCrear, ProductosEditar],
                [CatalogoIndex],
                "~/Views/Ayuda/Guias/Inventario/_CargarUnProducto.cshtml",
                "inventario-cargar-producto",
                [],
                ["docs/ux-ui/modulos/catalogo/plan.md (S-07 a S-11)", "Views/Catalogo/_ProductoFormulario.cshtml", "wwwroot/js/producto-precio-calculo.js"]),
            new("cambiar-precio-de-un-producto", Clave, "Cambiar el precio de un producto",
                "Cambiar el precio de venta de un solo producto y volver al precio anterior si te equivocaste.",
                ["precio", "cambiar precio", "precio de venta", "corregir", "revertir", "deshacer", "historial de precios", "cambios de precio"],
                [PreciosAplicar, PreciosRevertir],
                [CatalogoIndex],
                "~/Views/Ayuda/Guias/Inventario/_CambiarPrecioDeUnProducto.cshtml",
                null,
                [],
                ["Views/Catalogo/_Productos.cshtml (menú «Más»)", "wwwroot/js/producto-editar-modal.js", "Services/ProductoService.cs (UpdateAsync)",
                 "wwwroot/js/historial-precio-modal.js"]),
            new("unidades-con-numero-de-serie", Clave, "Unidades con número de serie",
                "Cargar las unidades de un producto con su número de serie, seguir su estado y conciliar el stock con las unidades.",
                ["numero de serie", "serie", "unidad", "unidades", "trazabilidad", "serializado", "faltante", "baja", "reparacion", "conciliar", "imei"],
                [ProductosEditar],
                [CatalogoIndex, FichaInventario, Unidades, UnidadesGlobal],
                "~/Views/Ayuda/Guias/Inventario/_UnidadesConNumeroDeSerie.cshtml",
                null,
                [],
                ["Views/Producto/FichaInventario.cshtml", "Views/Producto/Unidades.cshtml", "Views/Producto/UnidadesGlobal.cshtml",
                 "wwwroot/js/producto-unidades.js", "Controllers/ProductoController.cs (Unidades)"]),
            new("categorias-y-marcas", Clave, "Categorías y marcas",
                "Cargar, cambiar o eliminar las categorías y las marcas con las que se ordenan los productos.",
                ["categoria", "categorias", "marca", "marcas", "rubro", "subcategoria", "padre", "eliminar", "nueva categoria", "nueva marca"],
                [CategoriasCrear, CategoriasEditar, CategoriasEliminar, MarcasCrear, MarcasEditar, MarcasEliminar],
                [CatalogoIndex],
                "~/Views/Ayuda/Guias/Inventario/_CategoriasYMarcas.cshtml",
                null,
                [],
                ["Views/Catalogo/_Categorias.cshtml", "Views/Catalogo/_Marcas.cshtml", "Views/Catalogo/_EntidadDialogo.cshtml",
                 "wwwroot/js/catalogo-entidad-modal.js"]),
            new("producto-a-mercado-libre", Clave, "Publicar un producto en Mercado Libre",
                "Crear desde Inventario el borrador de una publicación de Mercado Libre con los datos de un producto.",
                ["mercado libre", "publicar", "publicacion", "borrador", "ml", "vender por internet"],
                [MlSync],
                [CatalogoIndex],
                "~/Views/Ayuda/Guias/Inventario/_ProductoAMercadoLibre.cshtml",
                null,
                [],
                ["Views/Catalogo/_Productos.cshtml (menú «Más»)", "wwwroot/js/inventario-productos.js", "Controllers/MercadoLibreController.cs (BorradorCrear)"]),
            new("ajustar-stock", Clave, "Ajustar el stock y ver los movimientos",
                "Registrar lo que entró, lo que salió o lo que contaste, y dónde ver la historia del stock de cada producto.",
                ["stock", "ajuste", "ajustar", "conteo", "inventario fisico", "entro", "salio", "rotura", "movimiento", "movimientos", "kardex", "remito"],
                [MovimientosVer, MovimientosCrear],
                [CatalogoIndex, MovimientoStockIndex, Kardex, FichaInventario],
                "~/Views/Ayuda/Guias/Inventario/_AjustarStock.cshtml",
                "inventario-ajustar-stock",
                [new("inventario/ajustar-stock/movimientos", "Pestaña Movimientos de Inventario, con cada entrada, salida y ajuste del stock")],
                ["docs/ux-ui/modulos/catalogo/plan.md (S-04 a S-06 y S-15)", "Views/MovimientoStock/_AjusteStockModal.cshtml", "wwwroot/js/ajuste-stock-modal.js"]),
            new("alertas-de-stock", Clave, "Alertas de stock",
                "Cuándo aparece una alerta, qué son las críticas y qué hacer con cada una: reponer, generar una orden de compra o resolverla.",
                ["alerta", "alertas", "stock minimo", "stock bajo", "critica", "agotado", "reponer", "resolver", "ignorar", "en proceso"],
                [AlertasVer],
                [CatalogoIndex, AlertaStockIndex, DashboardIndex],
                "~/Views/Ayuda/Guias/Inventario/_AlertasDeStock.cshtml",
                null,
                [new("inventario/alertas-de-stock/listado", "Pestaña Alertas de Inventario, con las alertas pendientes y su prioridad")],
                ["docs/ux-ui/modulos/catalogo/plan.md (S-16 y S-17)", "Services/AlertaStockService.cs", "Helpers/AlertaStockUi.cs"]),
            new("aumentar-precios", Clave, "Aumentar precios",
                "Subir el precio de muchos productos de una vez, ver antes cómo queda cada uno y deshacerlo si te equivocaste.",
                ["aumento", "aumentar", "precio", "precios", "inflacion", "porcentaje", "masivo", "redondeo", "deshacer", "revertir", "lista de precios"],
                [PreciosSimular],
                [CatalogoIndex],
                "~/Views/Ayuda/Guias/Inventario/_AumentarPrecios.cshtml",
                null,
                [],
                ["docs/ux-ui/modulos/catalogo/plan.md (S-10)", "wwwroot/js/precio-aumento-modal.js", "Services/PrecioService.cs"]),
            // Antes, la ayuda vieja de Listas de precios (_ListaPrecioAyuda, pestaña «Lo básico»). Esa ventana sigue en las pantallas de listas
            // por los campos y el simulador, y muestra este parcial.
            new("listas-de-precios", Clave, "Crear y usar una lista de precios",
                "Crear una lista, fijar el precio de cada producto, elegir la que usan Venta y Cotización, y darla de baja.",
                ["lista", "listas", "lista de precios", "predeterminada", "fijar precio", "precio fijado", "sugerido", "margen", "recargo", "mayorista", "contado", "baja"],
                [ListasCrear, ListasEditar, ListasEliminar, PreciosAplicar],
                [ListaPrecioIndex, ListaPrecioCrear, ListaPrecioEditar, ListaPrecioPrecios, ListaPrecioFijar],
                "~/Views/Ayuda/Guias/Inventario/_ListasDePrecios.cshtml",
                "inventario-crear-lista",
                [],
                ["Views/ListaPrecio/Index_tw.cshtml", "Views/ListaPrecio/Form_tw.cshtml", "Views/ListaPrecio/Precios_tw.cshtml",
                 "Views/ListaPrecio/FijarPrecio_tw.cshtml", "Controllers/ListaPrecioController.cs"]),
            // Antes, la pestaña «¿Qué precio se usa?» de la ayuda vieja de Listas de precios, que ahora muestra este parcial. El sugerido del
            // ejemplo (143.000) lo verifica ListaPrecioAyudaTests.
            new("que-precio-se-cobra", Clave, "Qué precio cobra el sistema",
                "Costo, precio base, precio sugerido y precio fijado: cuál se cobra en una venta y qué cambia solo cuando cambiás otro.",
                ["precio", "que precio", "precio base", "costo", "sugerido", "fijado", "lista predeterminada", "recargo", "medio de pago", "cobra"],
                [PreciosVer],
                [CatalogoIndex, ListaPrecioIndex, ListaPrecioPrecios, ListaPrecioFijar, LotesIndex],
                "~/Views/Ayuda/Guias/Inventario/_QuePrecioSeCobra.cshtml",
                null,
                [],
                ["Services/PrecioService.cs", "Helpers/ListaPrecioAyudaCampos.cs", "Views/ListaPrecio/_ListaPrecioAyuda.cshtml (ayuda vieja)"]),
            new("cambios-por-lotes", Clave, "Cambiar precios por lotes",
                "Cambiar los precios ya fijados en una o más listas: simular, aprobar, aplicar y, si hace falta, revertir.",
                ["lote", "lotes", "cambio masivo", "simulacion", "simular", "aprobar", "autorizar", "aplicar", "revertir", "vigencia", "lista de precios"],
                [PreciosSimular, PreciosAprobar, PreciosAplicar, PreciosRevertir],
                [LotesIndex, LoteSimular, LotePreview, LoteAutorizar, LoteAplicar, LoteRevertir],
                "~/Views/Ayuda/Guias/Inventario/_CambiosPorLotes.cshtml",
                "inventario-simular-lote",
                [],
                ["Views/CambiosPrecios/Index.cshtml", "Views/CambiosPrecios/Simular.cshtml", "Views/CambiosPrecios/Preview.cshtml",
                 "Views/CambiosPrecios/Aplicar.cshtml", "Views/CambiosPrecios/Revertir.cshtml", "Controllers/CambiosPreciosController.cs"]),
            new("precios-dolares-por-producto", Clave, "Precios en dólares de cada producto",
                "Cargar en dólares el precio y el costo de un producto, sus precios de lista y los de envío y armado.",
                ["dolar", "dolares", "usd", "precio en dolares", "costo en dolares", "dolarizado", "envio", "armado"],
                [PreciosAplicar, ConfiguracionEditar],
                [PreciosDolaresIndex, PreciosDolaresProducto],
                "~/Views/Ayuda/Guias/Inventario/_PreciosDolaresPorProducto.cshtml",
                null,
                [],
                ["Views/PreciosDolares/Index_tw.cshtml", "Views/PreciosDolares/Producto_tw.cshtml", "Controllers/PreciosDolaresController.cs"])
        ];
    }
}
