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
        private static readonly PermisoAyuda ProductosEliminar = new("productos", "delete");
        private static readonly PermisoAyuda MovimientosVer = new("movimientos", "view");
        private static readonly PermisoAyuda MovimientosCrear = new("movimientos", "create");
        private static readonly PermisoAyuda AlertasVer = new("stock", "viewalerts");
        private static readonly PermisoAyuda StockAjustar = new("stock", "adjust");
        private static readonly PermisoAyuda ComprasVer = new("ordenescompra", "view");
        private static readonly PermisoAyuda ComprasCrear = new("ordenescompra", "create");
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
        private static readonly PantallaAyuda HistorialPrecios = new("CambiosPrecios", "Historial");
        private static readonly PantallaAyuda PreciosDolaresIndex = new("PreciosDolares", "Index");
        private static readonly PantallaAyuda PreciosDolaresProducto = new("PreciosDolares", "Producto");

        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"{nombre}\"]";

        // Pasos que se repiten: buscar el producto y abrir su «Más», las pestañas de Inventario y el primer paso de las tareas de Alertas.
        private static PasoRecorrido BuscarProducto(string texto = "Escribí una parte del nombre o el código. La lista cambia mientras escribís.") =>
            new(Ancla("inventario-buscar"), "Buscá el producto", texto, AccionPaso.Completar);
        private static readonly PasoRecorrido AbrirMas =
            new("[data-row-actions-open]", "Abrí sus opciones", "Tocá «Más» en la fila del producto.", AccionPaso.Tocar);
        private static readonly PasoRecorrido AbrirEdicion =
            new("[data-prod-edit-id]", "Editar", "Tocá «Editar» en la fila del producto. Se abre el panel con sus datos.", AccionPaso.Tocar);
        private static readonly PasoRecorrido AbrirFicha =
            new("#catalogo-menu-inventario", "Stock y unidades",
                "Tocá «Stock y unidades». Se abre la ficha de inventario del producto.", AccionPaso.Tocar);
        private static readonly PasoRecorrido AbrirGestionUnidades =
            new(Ancla("inventario-ficha-gestionar"), "Gestionar unidades",
                "Tocá «Gestionar unidades». Aparece solo si el producto lleva número de serie.", AccionPaso.Tocar, Pantalla: FichaInventario);
        private static readonly PasoRecorrido PestanaCategorias =
            new("[data-modulo-tabs]", "Categorías y marcas", "Tocá «Categorías y marcas».", AccionPaso.Tocar, Navega: true);
        private static readonly PasoRecorrido VistaMarcas =
            new(Ancla("modulo-vistas"), "Marcas", "Tocá «Marcas».", AccionPaso.Tocar, Navega: true);
        private static readonly PasoRecorrido AlertasPendientes =
            new(Ancla("inventario-alertas-rapidos"), "Las pendientes",
                "Tocá «Pendientes»: son las alertas que falta atender. «Críticas» muestra las de productos agotados o con muy poco stock.",
                AccionPaso.Tocar, Navega: true);
        private static PasoRecorrido EstadoDelLote(string estado, string texto) =>
            new(Ancla("inventario-lote-estados"), estado, $"Tocá «{estado}»: {texto}", AccionPaso.Tocar, Navega: true);
        private static readonly PasoRecorrido AbrirLote =
            new(Ancla("inventario-lote-abrir"), "Abrí el lote", "Tocá el nombre del lote. Se abre con cada precio que cambia.", AccionPaso.Tocar);

        private static readonly string[] VistasProductos =
            ["Views/Catalogo/_Productos.cshtml", "Views/Catalogo/_ProductoFila.cshtml", "Views/Catalogo/_ProductoFormulario.cshtml"];
        private static readonly string[] VistasEntidades =
            ["Views/Shared/_ModuloTabsNav.cshtml", "Views/Shared/_ModuloSubTabsNav.cshtml", "Views/Catalogo/_Categorias.cshtml",
             "Views/Catalogo/_Marcas.cshtml", "Views/Catalogo/_EntidadDialogo.cshtml"];
        private static readonly string[] VistasAlertas =
            ["Views/AlertaStock/Index_tw.cshtml", "Views/AlertaStock/_AlertaStockListadoPartial.cshtml",
             "Views/AlertaStock/_AlertaAcciones.cshtml", "Views/AlertaStock/_AlertasCabeceraAcciones.cshtml"];
        private static readonly string[] VistasUnidades =
            ["Views/Catalogo/_Productos.cshtml", "Views/Catalogo/_ProductoFila.cshtml", "Views/Producto/FichaInventario.cshtml",
             "Views/Producto/Unidades.cshtml"];
        private static readonly string[] VistasListas =
            ["Views/ListaPrecio/Index_tw.cshtml", "Views/ListaPrecio/Form_tw.cshtml", "Views/ListaPrecio/Precios_tw.cshtml",
             "Views/ListaPrecio/FijarPrecio_tw.cshtml", "Views/CambiosPrecios/Historial.cshtml"];
        private static readonly string[] VistasLotes =
            ["Views/CambiosPrecios/Index.cshtml", "Views/CambiosPrecios/Preview.cshtml", "Views/CambiosPrecios/Autorizar.cshtml",
             "Views/CambiosPrecios/Aplicar.cshtml", "Views/CambiosPrecios/Revertir.cshtml"];
        private static readonly string[] VistasDolares = ["Views/PreciosDolares/Index_tw.cshtml", "Views/PreciosDolares/Producto_tw.cshtml"];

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
                ],
                PermisosTarea: [ProductosCrear]),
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
                ],
                PermisosTarea: [MovimientosVer, MovimientosCrear],
                Requisito: new("al menos un producto", "inventario-cargar-producto")),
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
                ],
                PermisosTarea: [ListasCrear]),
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
                ],
                PermisosTarea: [PreciosSimular],
                Requisito: new("al menos una lista de precios", "inventario-crear-lista")),

            // ── Productos ─────────────────────────────────────────────
            // Editar abre el mismo panel que el alta (las anclas están en los dos y el recorrido señala el que se ve).
            new("inventario-editar-producto", "Modificar un producto", Introduccion, CatalogoIndex, [ProductosVer], VistasProductos,
                [
                    BuscarProducto(),
                    AbrirEdicion,
                    new(Ancla("inventario-producto-datos"), "Lo esencial",
                        "Cambiá el nombre, el código, la categoría o la marca. El título del panel dice qué producto estás cambiando.",
                        AccionPaso.Completar),
                    new(Ancla("inventario-producto-precio"), "Costo y precio",
                        "El «Costo de compra con IVA», la «Ganancia en %» y el «Precio de venta con IVA». Sin permiso para aplicar precios se ven pero no se cambian.",
                        AccionPaso.Completar),
                    new(Ancla("inventario-producto-stock"), "Stock y estado",
                        "El stock no se escribe acá: se cambia con «Ajustar stock». Acá cambiás el «Stock mínimo», la «Comisión del vendedor» y «Activo».",
                        AccionPaso.Completar),
                    new(Ancla("inventario-producto-guardar"), "Guardar",
                        "Tocá «Guardar cambios». El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [ProductosEditar],
                Requisito: new("al menos un producto", "inventario-cargar-producto")),
            new("inventario-cambiar-comision", "Cambiar la comisión de un producto", Introduccion, CatalogoIndex, [ProductosVer], VistasProductos,
                [
                    BuscarProducto(),
                    new("[data-comision-producto-id]", "La comisión",
                        "Tocá el porcentaje de la columna «Comisión» en la fila del producto. Se abre su panel de edición.", AccionPaso.Tocar),
                    new("#prod-edit-comisionPorcentaje", "Comisión del vendedor",
                        "Escribí el porcentaje de la «Comisión del vendedor».", AccionPaso.Completar),
                    new(Ancla("inventario-producto-guardar"), "Guardar",
                        "Tocá «Guardar cambios». El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [ProductosEditar],
                Requisito: new("al menos un producto", "inventario-cargar-producto")),
            // La estrella guarda al tocarla: el recorrido la señala y no la toca.
            new("inventario-destacar-producto", "Destacar un producto", Introduccion, CatalogoIndex, [ProductosVer], VistasProductos,
                [
                    BuscarProducto(),
                    new("[data-es-destacado]", "La estrella",
                        "Tocá la estrella al lado del nombre: el producto aparece en «Productos destacados» del Inicio. Se guarda en el momento; tocala de nuevo para quitarlo. El recorrido termina acá.")
                ],
                PermisosTarea: [ProductosEditar],
                Requisito: new("al menos un producto", "inventario-cargar-producto")),
            new("inventario-desactivar-producto", "Dejar de vender un producto", Introduccion, CatalogoIndex, [ProductosVer], VistasProductos,
                [
                    BuscarProducto(),
                    AbrirEdicion,
                    new(Ancla("inventario-producto-stock"), "Activo",
                        "Abajo de este grupo, sacale la marca «Activo». Deja de aparecer en Venta y en Cotización, y conservás toda su historia.",
                        AccionPaso.Completar),
                    new(Ancla("inventario-producto-guardar"), "Guardar",
                        "Tocá «Guardar cambios». Lo volvés a encontrar con el filtro «Inactivos». El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [ProductosEditar],
                Requisito: new("al menos un producto", "inventario-cargar-producto")),
            // Termina en el ítem del menú: la confirmación la arma inventario-productos.js y la confirma el usuario.
            new("inventario-eliminar-producto", "Eliminar un producto", Introduccion, CatalogoIndex, [ProductosVer], VistasProductos,
                [
                    BuscarProducto(),
                    AbrirMas,
                    new("#catalogo-menu-eliminar", "Eliminar producto",
                        "Tocá «Eliminar producto…» y confirmá con «Eliminar producto». No se puede deshacer desde el sistema: si solo querés dejar de venderlo, desactivalo. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [ProductosEliminar],
                Requisito: new("al menos un producto", "inventario-cargar-producto")),
            new("inventario-cambiar-precio", "Cambiar el precio de un producto", Introduccion, CatalogoIndex, [ProductosVer], VistasProductos,
                [
                    BuscarProducto(),
                    AbrirMas,
                    new("#catalogo-menu-precio", "Cambiar precio",
                        "Tocá «Cambiar precio». Se abre el panel «Editar» con el cursor en el precio.", AccionPaso.Tocar),
                    new(Ancla("inventario-producto-precio"), "El precio nuevo",
                        "Escribí el «Precio de venta con IVA». Si preferís, cambiá el «Costo de compra con IVA» o la «Ganancia en %» y el precio se calcula solo.",
                        AccionPaso.Completar),
                    new(Ancla("inventario-producto-guardar"), "Guardar",
                        "Tocá «Guardar cambios». El cambio queda en «Cambios de precio» del producto. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [ProductosEditar, PreciosAplicar],
                Requisito: new("al menos un producto", "inventario-cargar-producto")),
            new("inventario-revertir-precio", "Volver al precio anterior", Introduccion, CatalogoIndex, [ProductosVer],
                ["Views/Catalogo/_Productos.cshtml", "Views/Catalogo/_ProductoFila.cshtml", "Views/Catalogo/_ProductoVer.cshtml"],
                [
                    BuscarProducto(),
                    new("[data-prod-ver-id]", "Abrí el producto", "Tocá el nombre del producto. Se abre su panel.", AccionPaso.Tocar),
                    new(Ancla("inventario-ver-precios"), "Cambios de precio", "Tocá «Cambios de precio».", AccionPaso.Tocar),
                    new(Ancla("inventario-ver-precios-lista"), "Revertir",
                        "En el cambio que querés deshacer, tocá «Revertir» y confirmá con «Revertir ajuste completo». Si fue un aumento de varios productos, vuelven todos. El recorrido termina acá: lo revertís vos.")
                ],
                PermisosTarea: [PreciosRevertir],
                Requisito: new("un producto al que ya le cambiaste el precio", "inventario-cambiar-precio")),
            // Termina en «Ver cómo quedan», que pide el servidor sin cambiar nada; el usuario sigue con «Aplicar».
            new("inventario-aumentar-precios", "Aumentar los precios de varios productos", Introduccion, CatalogoIndex, [ProductosVer],
                ["Views/Catalogo/_Productos.cshtml", "Views/Catalogo/_ProductoPaneles.cshtml"],
                [
                    new("#btn-ajuste-masivo", "Aumentar precios",
                        "Tocá «Aumentar precios». Si marcás antes algunos productos en la lista, el aumento parte de esos.", AccionPaso.Tocar),
                    new(Ancla("inventario-aumento-alcance"), "¿A qué productos?",
                        "Elegí a qué productos: los que seleccionaste, los que estás viendo, una categoría, una marca o «Todo el catálogo».",
                        AccionPaso.Completar),
                    new(Ancla("inventario-aumento-cuanto"), "¿Cuánto?",
                        "Elegí «Porcentaje» o «Monto fijo en pesos», escribí el «Aumento» y elegí el «Redondeo» y el «Motivo».", AccionPaso.Completar),
                    new("#precio-btn-next", "Revisá",
                        "Tocá «Ver cómo quedan»: ves cada precio antes de cambiarlo. Confirmás con «Aplicar» y, si te equivocaste, «Deshacer» lo vuelve atrás. El recorrido termina acá.")
                ],
                PermisosTarea: [PreciosSimular]),
            new("inventario-publicar-ml", "Crear un borrador en Mercado Libre", Introduccion, CatalogoIndex, [ProductosVer], VistasProductos,
                [
                    BuscarProducto(),
                    AbrirMas,
                    new("#catalogo-menu-mercadolibre", "Crear borrador",
                        "Tocá «Crear borrador en Mercado Libre…» y confirmá con «Crear borrador». No se publica: lo revisás en Mercado Libre, en Borradores. El recorrido termina acá: lo creás vos.")
                ],
                PermisosTarea: [MlSync],
                Requisito: new("al menos un producto", "inventario-cargar-producto")),

            // ── Unidades con número de serie ─────────────────────────
            // Desde Productos: la ficha y la gestión de unidades piden el id del producto. Las pestañas de Unidades no tienen dirección propia.
            new("inventario-agregar-unidades", "Cargar unidades con número de serie", Introduccion, CatalogoIndex, [ProductosVer], VistasUnidades,
                [
                    BuscarProducto("Buscá un producto que lleve número de serie, por el nombre o el código."),
                    AbrirMas,
                    AbrirFicha,
                    AbrirGestionUnidades,
                    new("#tab-agregar", "Agregar unidades", "Tocá «Agregar unidades».", AccionPaso.Tocar, Pantalla: Unidades),
                    new("#agregar", "Cargalas",
                        "Para una sola, en «Alta individual» escribí el «Número de serie» y tocá «Agregar unidad». Para varias, en «Carga masiva» escribí un número por línea, tocá «Previsualizar» y después «Confirmar carga». Cargar unidades no suma stock. El recorrido termina acá: las cargás vos.",
                        AccionPaso.Completar, Pantalla: Unidades)
                ],
                PermisosTarea: [ProductosEditar],
                Requisito: new("un producto que lleve número de serie", "inventario-cargar-producto")),
            new("inventario-gestionar-unidad", "Cambiar el estado de una unidad", Introduccion, CatalogoIndex, [ProductosVer], VistasUnidades,
                [
                    BuscarProducto("Buscá un producto que lleve número de serie, por el nombre o el código."),
                    AbrirMas,
                    AbrirFicha,
                    AbrirGestionUnidades,
                    new(Ancla("inventario-unidad-gestionar"), "Gestionar",
                        "En «Ver unidades», tocá «Gestionar» en la fila de la unidad.", AccionPaso.Tocar, Pantalla: Unidades),
                    new("#manage-form", "Qué hacer",
                        "Elegí «Reintegrar a stock», «Dar de baja», «Marcar faltante» o «Finalizar reparacion»: la ventana muestra cómo queda. Dar de baja o marcar faltante no cambia el stock. El recorrido termina acá: confirmás vos con «Confirmar».",
                        AccionPaso.Completar, Pantalla: Unidades)
                ],
                PermisosTarea: [ProductosEditar],
                Requisito: new("un producto con número de serie y al menos una unidad cargada", "inventario-agregar-unidades")),
            new("inventario-conciliar-stock", "Conciliar el stock con las unidades", Introduccion, CatalogoIndex, [ProductosVer], VistasUnidades,
                [
                    BuscarProducto("Buscá un producto que lleve número de serie, por el nombre o el código."),
                    AbrirMas,
                    AbrirFicha,
                    AbrirGestionUnidades,
                    new("#tab-conciliar", "Conciliar stock", "Tocá «Conciliar stock».", AccionPaso.Tocar, Pantalla: Unidades),
                    new("#conciliar", "Stock y unidades",
                        "Compara el stock del producto con las unidades que están en stock y no cambia nada solo. Desde acá revisás los movimientos, cargás las unidades que faltan o ajustás el stock a las unidades, con un motivo. El recorrido termina acá.",
                        Pantalla: Unidades)
                ],
                PermisosTarea: [ProductosEditar],
                Requisito: new("un producto que lleve número de serie", "inventario-cargar-producto")),
            // «Cambiar en Trazabilidad», en la edición, lleva a la pestaña también en un producto sin número de serie.
            new("inventario-trazabilidad", "Activar o desactivar el número de serie", Introduccion, CatalogoIndex, [ProductosVer],
                ["Views/Catalogo/_Productos.cshtml", "Views/Catalogo/_ProductoFila.cshtml", "Views/Catalogo/_ProductoFormulario.cshtml",
                 "Views/Producto/Unidades.cshtml"],
                [
                    BuscarProducto(),
                    AbrirEdicion,
                    new("[data-prod-edit-trazabilidad]", "Trazabilidad",
                        "Tocá «Cambiar en Trazabilidad», al lado del número de serie.", AccionPaso.Tocar),
                    new("#trazabilidad", "Activar o desactivar",
                        "«Activar trazabilidad» hace que la venta pida elegir la unidad. «Desactivar trazabilidad» se puede solo cuando el producto no tiene unidades activas; las unidades y su historia se conservan. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: Unidades)
                ],
                PermisosTarea: [ProductosEditar],
                Requisito: new("al menos un producto", "inventario-cargar-producto")),
            new("inventario-agregar-unidades-fisicas", "Agregar unidades sin número de serie", Introduccion, CatalogoIndex, [ProductosVer], VistasUnidades,
                [
                    BuscarProducto("Buscá un producto que no lleve número de serie, por el nombre o el código."),
                    AbrirMas,
                    AbrirFicha,
                    new(Ancla("inventario-ficha-pestanas"), "Unidades físicas", "Tocá «Unidades físicas».", AccionPaso.Tocar,
                        Pantalla: FichaInventario),
                    new(Ancla("inventario-ficha-fisicas"), "Agregar unidades físicas",
                        "Escribí la «Cantidad» y, si querés, la ubicación y las observaciones. Tocá «Agregar unidades»: no cambia el stock del producto. El recorrido termina acá: las agregás vos.",
                        AccionPaso.Completar, Pantalla: FichaInventario)
                ],
                PermisosTarea: [ProductosEditar],
                Requisito: new("un producto que no lleve número de serie", "inventario-cargar-producto")),
            new("inventario-buscar-unidad", "Buscar una unidad por su número", Introduccion, MovimientoStockIndex, [MovimientosVer],
                ["Views/MovimientoStock/_MovimientoStockListadoPartial.cshtml", "Views/Producto/UnidadesGlobal.cshtml"],
                [
                    new(Ancla("inventario-unidades-fisicas"), "Unidades físicas",
                        "Tocá «Unidades físicas»: las unidades de todos los productos.", AccionPaso.Tocar),
                    new(Ancla("inventario-unidades-buscar"), "Buscá la unidad",
                        "Escribí el código, el número de serie o el producto, elegí el estado si hace falta y tocá «Filtrar». En cada unidad, «Historial» muestra todo lo que le pasó. El recorrido termina acá.",
                        AccionPaso.Completar, Pantalla: UnidadesGlobal)
                ],
                PermisosTarea: [ProductosVer]),

            // ── Movimientos ───────────────────────────────────────────
            new("inventario-ver-movimientos", "Ver los movimientos del stock", Introduccion, MovimientoStockIndex, [MovimientosVer],
                ["Views/MovimientoStock/_MovimientoStockListadoPartial.cshtml", "Views/MovimientoStock/Kardex_tw.cshtml"],
                [
                    new(Ancla("inventario-movimientos-filtros"), "Filtrá",
                        "Elegí un producto y tocá «Filtrar». «Más filtros» achica la lista por tipo y por fechas.", AccionPaso.Completar),
                    new(Ancla("inventario-movimientos-tabla"), "Los movimientos",
                        "Cada entrada, salida y ajuste, con lo que lo originó (una compra, una venta, un ajuste) y quién lo hizo."),
                    new(Ancla("inventario-movimientos-historial"), "Historial",
                        "Tocá «Historial» en la fila: se abren todos los movimientos de ese producto.", AccionPaso.Tocar),
                    new("#kdx-filtros", "Filtrá el historial",
                        "Filtrá por fechas, por tipo o por un texto de la referencia o el motivo.", AccionPaso.Completar, Pantalla: Kardex),
                    new("[data-action=\"print\"]", "Imprimir",
                        "«Imprimir / PDF» lo imprime o lo guarda como PDF. El recorrido termina acá.", Pantalla: Kardex)
                ],
                Requisito: new("al menos un movimiento de stock", "inventario-ajustar-stock")),

            // ── Alertas ───────────────────────────────────────────────
            // Empiezan en Alertas (AlertaStock/Index): la pestaña de Inventario no tiene un ancla propia.
            new("inventario-alerta-ajustar", "Reponer el stock de una alerta", Introduccion, AlertaStockIndex, [AlertasVer],
                [.. VistasAlertas, "Views/MovimientoStock/_AjusteStockModal.cshtml"],
                [
                    AlertasPendientes,
                    new("[data-ajuste-stock-producto]", "Ajustar stock",
                        "Si la mercadería ya está, tocá «Ajustar stock» en la fila. Se abre el ajuste con el producto elegido.", AccionPaso.Tocar),
                    new(Ancla("inventario-ajuste-tipo"), "¿Qué pasó?",
                        "Elegí «Entró mercadería» o «Conté el stock».", AccionPaso.Completar),
                    new(Ancla("inventario-ajuste-cantidad"), "Cantidad",
                        "Escribí la cantidad. Debajo ves en cuánto queda el stock.", AccionPaso.Completar),
                    new(Ancla("inventario-ajuste-motivo"), "Motivo", "Escribí por qué.", AccionPaso.Completar),
                    new(Ancla("inventario-ajuste-registrar"), "Registrar",
                        "Tocá «Registrar ajuste» y confirmá con «Registrar movimiento». El recorrido termina acá: lo registrás vos.")
                ],
                PermisosTarea: [MovimientosVer, MovimientosCrear],
                Requisito: new("una alerta de stock pendiente (sale cuando un producto llega a su stock mínimo)", "inventario-alertas-generar")),
            new("inventario-alerta-resolver", "Resolver una alerta", Introduccion, AlertaStockIndex, [AlertasVer], VistasAlertas,
                [
                    AlertasPendientes,
                    new(Ancla("inventario-alerta-resolver"), "Resolver",
                        "Cuando ya te ocupaste, tocá «Resolver» y confirmá: la saca de las pendientes y no cambia el stock. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [StockAjustar],
                Requisito: new("una alerta de stock pendiente (sale cuando un producto llega a su stock mínimo)", "inventario-alertas-generar")),
            new("inventario-alerta-orden-compra", "Generar una orden de compra desde una alerta", Introduccion, AlertaStockIndex, [AlertasVer],
                VistasAlertas,
                [
                    AlertasPendientes,
                    new(Ancla("inventario-alerta-mas"), "Más", "Tocá «Más» en la fila de la alerta.", AccionPaso.Tocar),
                    new(Ancla("inventario-alerta-compra"), "Generar orden de compra",
                        "Tocá «Generar orden de compra»: se abre una orden nueva con el producto. Si la alerta dice «Reponer», es cuánto conviene pedir. El recorrido termina acá.")
                ],
                PermisosTarea: [ComprasVer, ComprasCrear],
                Requisito: new("una alerta de stock pendiente (sale cuando un producto llega a su stock mínimo)", "inventario-alertas-generar")),
            new("inventario-alerta-en-proceso", "Marcar una alerta en proceso", Introduccion, AlertaStockIndex, [AlertasVer], VistasAlertas,
                [
                    AlertasPendientes,
                    new(Ancla("inventario-alerta-mas"), "Más", "Tocá «Más» en la fila de la alerta.", AccionPaso.Tocar),
                    new(Ancla("inventario-alerta-en-proceso"), "Marcar en proceso",
                        "Tocá «Marcar en proceso»: avisa que alguien ya se ocupa. El recorrido termina acá: lo marcás vos.")
                ],
                PermisosTarea: [StockAjustar],
                Requisito: new("una alerta de stock pendiente (sale cuando un producto llega a su stock mínimo)", "inventario-alertas-generar")),
            new("inventario-alerta-ignorar", "Ignorar una alerta", Introduccion, AlertaStockIndex, [AlertasVer], VistasAlertas,
                [
                    AlertasPendientes,
                    new(Ancla("inventario-alerta-mas"), "Más", "Tocá «Más» en la fila de la alerta.", AccionPaso.Tocar),
                    new(Ancla("inventario-alerta-ignorar"), "Ignorar",
                        "Tocá «Ignorar…» y confirmá: la cierra sin resolver el faltante. Si el stock sigue bajo, la próxima revisión crea otra. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [StockAjustar],
                Requisito: new("una alerta de stock pendiente (sale cuando un producto llega a su stock mínimo)", "inventario-alertas-generar")),
            new("inventario-alertas-generar", "Generar las alertas ahora", Introduccion, AlertaStockIndex, [AlertasVer], VistasAlertas,
                [
                    new(Ancla("inventario-alertas-mas"), "Más", "Tocá «Más», arriba a la derecha.", AccionPaso.Tocar),
                    new(Ancla("inventario-alertas-generar"), "Generar alertas ahora",
                        "Tocá «Generar alertas ahora» para revisar el stock en el momento. Si no, el sistema lo revisa cada 2 horas y al confirmar cada venta. El recorrido termina acá.")
                ],
                PermisosTarea: [StockAjustar]),

            // ── Categorías y marcas ───────────────────────────────────
            // La pestaña «Categorías y marcas» tiene su dirección (?tab=categorias): el primer paso la abre.
            new("inventario-crear-categoria", "Crear una categoría", Introduccion, CatalogoIndex, [ProductosVer], VistasEntidades,
                [
                    PestanaCategorias,
                    new("#btn-crear-categoria", "Nueva categoría", "Tocá «Nueva categoría».", AccionPaso.Tocar),
                    new(Ancla("inventario-entidad-datos"), "Los datos",
                        "Escribí el «Código» y el «Nombre», que son obligatorios. Si va dentro de otra, elegila arriba de la descripción. El IVA por defecto lo toman los productos sin alícuota propia.",
                        AccionPaso.Completar),
                    new(Ancla("inventario-entidad-opciones"), "Opciones",
                        "«Control de serie por defecto»: los productos nuevos de esta categoría piden número de serie.", AccionPaso.Completar),
                    new(Ancla("inventario-entidad-guardar"), "Guardar", "Tocá el botón de guardar. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [CategoriasCrear]),
            new("inventario-editar-categoria", "Editar una categoría", Introduccion, CatalogoIndex, [ProductosVer], VistasEntidades,
                [
                    PestanaCategorias,
                    new("[data-cat-edit-id]", "Editar", "Tocá «Editar» en la fila de la categoría.", AccionPaso.Tocar),
                    new(Ancla("inventario-entidad-datos"), "Los datos", "Cambiá lo que necesites.", AccionPaso.Completar),
                    new(Ancla("inventario-entidad-opciones"), "Activa",
                        "Sacale la marca «Activa» para que deje de ofrecerse, sin perder nada.", AccionPaso.Completar),
                    new(Ancla("inventario-entidad-guardar"), "Guardar", "Tocá el botón de guardar. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [CategoriasEditar]),
            new("inventario-eliminar-categoria", "Eliminar una categoría", Introduccion, CatalogoIndex, [ProductosVer], VistasEntidades,
                [
                    PestanaCategorias,
                    new(Ancla("inventario-categoria-mas"), "Más", "Tocá «Más» en la fila de la categoría.", AccionPaso.Tocar),
                    new("[data-cat-delete-id]", "Eliminar",
                        "Tocá «Eliminar…» y confirmá. No se puede deshacer, y una categoría con productos o subcategorías con stock no se elimina: si dejó de usarse, desactivala. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [CategoriasEliminar]),
            new("inventario-crear-marca", "Crear una marca", Introduccion, CatalogoIndex, [ProductosVer], VistasEntidades,
                [
                    PestanaCategorias,
                    VistaMarcas,
                    new("#btn-crear-marca", "Nueva marca", "Tocá «Nueva marca».", AccionPaso.Tocar),
                    new(Ancla("inventario-entidad-datos"), "Los datos",
                        "Escribí el «Código» y el «Nombre», que son obligatorios. Si va dentro de otra, elegila arriba de la descripción.",
                        AccionPaso.Completar),
                    new(Ancla("inventario-entidad-guardar"), "Guardar", "Tocá el botón de guardar. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [MarcasCrear]),
            new("inventario-editar-marca", "Editar una marca", Introduccion, CatalogoIndex, [ProductosVer], VistasEntidades,
                [
                    PestanaCategorias,
                    VistaMarcas,
                    new("[data-marca-edit-id]", "Editar", "Tocá «Editar» en la fila de la marca.", AccionPaso.Tocar),
                    new(Ancla("inventario-entidad-datos"), "Los datos", "Cambiá lo que necesites.", AccionPaso.Completar),
                    new(Ancla("inventario-entidad-opciones"), "Activa",
                        "Sacale la marca «Activa» para que deje de ofrecerse, sin perder nada.", AccionPaso.Completar),
                    new(Ancla("inventario-entidad-guardar"), "Guardar", "Tocá el botón de guardar. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [MarcasEditar]),
            new("inventario-eliminar-marca", "Eliminar una marca", Introduccion, CatalogoIndex, [ProductosVer], VistasEntidades,
                [
                    PestanaCategorias,
                    VistaMarcas,
                    new(Ancla("inventario-marca-mas"), "Más", "Tocá «Más» en la fila de la marca.", AccionPaso.Tocar),
                    new("[data-marca-delete-id]", "Eliminar",
                        "Tocá «Eliminar…» y confirmá. No se puede deshacer: si dejó de usarse, desactivala. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [MarcasEliminar]),

            // ── Listas de precios ─────────────────────────────────────
            // Las tareas de una lista empiezan en el listado y abren la lista con un paso «Tocar».
            new("inventario-editar-lista", "Editar una lista de precios", Introduccion, ListaPrecioIndex, [PreciosVer], VistasListas,
                [
                    new(Ancla("inventario-lista-editar"), "Editar", "Tocá «Editar» en la fila de la lista.", AccionPaso.Tocar),
                    new(Ancla("inventario-lista-datos"), "Datos",
                        "Cambiá el «Nombre» o el «Código», o marcá «Lista predeterminada (la usan Venta y Cotización)».",
                        AccionPaso.Completar, Pantalla: ListaPrecioEditar),
                    new(Ancla("inventario-lista-sugerido"), "Precio sugerido",
                        "«Margen sobre costo (%)» y «Recargo (%)» calculan el sugerido. No cambian ningún precio fijado.",
                        AccionPaso.Completar, Pantalla: ListaPrecioEditar),
                    new(Ancla("inventario-lista-guardar"), "Guardar",
                        "Tocá «Guardar cambios». El recorrido termina acá: guardás vos.", Pantalla: ListaPrecioEditar)
                ],
                PermisosTarea: [ListasEditar],
                Requisito: new("al menos una lista de precios", "inventario-crear-lista")),
            new("inventario-baja-lista", "Dar de baja una lista de precios", Introduccion, ListaPrecioIndex, [PreciosVer], VistasListas,
                [
                    new(Ancla("inventario-lista-mas"), "Más", "Tocá «Más» en la fila de la lista.", AccionPaso.Tocar),
                    new(Ancla("inventario-lista-baja"), "Dar de baja",
                        "Tocá «Dar de baja…» y confirmá con «Dar de baja la lista». La lista deja de poder usarse; sus precios y su historial se conservan. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [ListasEliminar],
                Requisito: new("una lista de precios que no sea la predeterminada", "inventario-crear-lista")),
            new("inventario-fijar-precio", "Fijar el precio de un producto en una lista", Introduccion, ListaPrecioIndex, [PreciosVer], VistasListas,
                [
                    new(Ancla("inventario-lista-precios"), "Precios", "Tocá «Precios» en la fila de la lista.", AccionPaso.Tocar),
                    new(Ancla("inventario-lista-buscar"), "Buscá el producto",
                        "Escribí el código o el nombre y tocá «Buscar».", AccionPaso.Completar, Pantalla: ListaPrecioPrecios),
                    new(Ancla("inventario-lista-fijar"), "Fijar precio", "Tocá «Fijar precio» en la fila del producto.", AccionPaso.Tocar,
                        Pantalla: ListaPrecioPrecios),
                    new("#precio", "El precio",
                        "Escribí el precio. Arriba ves el costo, el precio base y el sugerido por la lista.", AccionPaso.Completar,
                        Pantalla: ListaPrecioFijar),
                    new(Ancla("inventario-fijar-guardar"), "Fijar",
                        "Tocá «Fijar precio»: rige desde ahora. El recorrido termina acá: lo fijás vos.", Pantalla: ListaPrecioFijar)
                ],
                PermisosTarea: [PreciosAplicar],
                Requisito: new("una lista de precios y al menos un producto", "inventario-crear-lista")),
            new("inventario-historial-precios", "Ver el historial de precios de un producto", Introduccion, ListaPrecioIndex, [PreciosVer],
                VistasListas,
                [
                    new(Ancla("inventario-lista-precios"), "Precios", "Tocá «Precios» en la fila de la lista.", AccionPaso.Tocar),
                    new(Ancla("inventario-lista-buscar"), "Buscá el producto",
                        "Escribí el código o el nombre y tocá «Buscar».", AccionPaso.Completar, Pantalla: ListaPrecioPrecios),
                    new(Ancla("inventario-lista-historial"), "Historial", "Tocá «Historial» en la fila del producto.", AccionPaso.Tocar,
                        Pantalla: ListaPrecioPrecios),
                    new(Ancla("inventario-historial-exportar"), "Exportar",
                        "«Exportar Excel» descarga el historial en una planilla.", Opcional: true, Pantalla: HistorialPrecios),
                    new(Ancla("inventario-historial-cambios"), "Los cambios",
                        "Cada cambio de precio del producto, con la fecha, el motivo y el usuario. Arriba, su precio en cada lista. El recorrido termina acá.",
                        Pantalla: HistorialPrecios)
                ],
                Requisito: new("una lista de precios y al menos un producto", "inventario-crear-lista")),

            // ── Cambios por lotes ─────────────────────────────────────
            new("inventario-autorizar-lote", "Aprobar o rechazar un lote", Introduccion, LotesIndex, [PreciosVer], VistasLotes,
                [
                    EstadoDelLote("Simulados", "son los lotes que esperan la aprobación."),
                    AbrirLote,
                    new(Ancla("inventario-lote-autorizar"), "Autorizar", "Tocá «Autorizar».", AccionPaso.Tocar, Pantalla: LotePreview),
                    new(Ancla("inventario-lote-aprobar"), "Aprobar",
                        "Si está bien, escribí una nota si querés y tocá «Aprobar lote». Aprobar no cambia ningún precio: se cambian al aplicar.",
                        AccionPaso.Completar, Pantalla: LoteAutorizar),
                    new(Ancla("inventario-lote-rechazar"), "Rechazar",
                        "Si no, escribí el motivo y tocá «Rechazar lote». El recorrido termina acá: lo decidís vos.", Pantalla: LoteAutorizar)
                ],
                PermisosTarea: [PreciosAprobar],
                Requisito: new("un lote de cambio de precios Simulado", "inventario-simular-lote")),
            new("inventario-aplicar-lote", "Aplicar un lote aprobado", Introduccion, LotesIndex, [PreciosVer], VistasLotes,
                [
                    EstadoDelLote("Aprobados", "son los lotes listos para aplicar."),
                    AbrirLote,
                    new(Ancla("inventario-lote-aplicar"), "Aplicar precios", "Tocá «Aplicar precios».", AccionPaso.Tocar, Pantalla: LotePreview),
                    new("#FechaVigencia", "Vigencia",
                        "Dejala vacía para que rija desde ahora, o elegí la fecha y la hora.", AccionPaso.Completar, Pantalla: LoteAplicar),
                    new(Ancla("inventario-lote-aplicar-confirmar"), "Aplicar",
                        "Tocá el botón de aplicar y confirmá: los precios anteriores se cierran apenas confirmás. El recorrido termina acá: lo aplicás vos.",
                        Pantalla: LoteAplicar)
                ],
                PermisosTarea: [PreciosAplicar],
                Requisito: new("un lote de cambio de precios Aprobado", "inventario-autorizar-lote")),
            new("inventario-revertir-lote", "Revertir un lote aplicado", Introduccion, LotesIndex, [PreciosVer], VistasLotes,
                [
                    EstadoDelLote("Aplicados", "son los lotes que ya cambiaron precios."),
                    AbrirLote,
                    new(Ancla("inventario-lote-revertir"), "Revertir", "Tocá «Revertir».", AccionPaso.Tocar, Pantalla: LotePreview),
                    new(Ancla("inventario-lote-revertir-motivo"), "Motivo",
                        "Escribí el «Motivo de la reversión».", AccionPaso.Completar, Pantalla: LoteRevertir),
                    new(Ancla("inventario-lote-revertir-confirmar"), "Revertir",
                        "Tocá el botón de revertir y confirmá: los precios anteriores vuelven a regir de inmediato. El recorrido termina acá: lo revertís vos.",
                        Pantalla: LoteRevertir)
                ],
                PermisosTarea: [PreciosRevertir],
                Requisito: new("un lote de cambio de precios Aplicado", "inventario-aplicar-lote")),
            new("inventario-cancelar-lote", "Cancelar un lote simulado", Introduccion, LotesIndex, [PreciosVer], VistasLotes,
                [
                    EstadoDelLote("Simulados", "son los lotes que todavía no se aprobaron."),
                    AbrirLote,
                    new(Ancla("inventario-lote-cancelar"), "Cancelar lote",
                        "Tocá «Cancelar lote» y confirmá con «Cancelar el lote». Ningún precio cambia y el lote ya no se puede aplicar. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: LotePreview)
                ],
                PermisosTarea: [PreciosAprobar],
                Requisito: new("un lote de cambio de precios Simulado", "inventario-simular-lote")),

            // ── Precios en dólares por producto ───────────────────────
            // Con el ERP en pesos la pantalla no muestra estas secciones: el recorrido avisa que no las encuentra.
            new("inventario-usd-producto", "Cambiar los dólares de un producto", Introduccion, PreciosDolaresIndex, [PreciosVer], VistasDolares,
                [
                    new(Ancla("inventario-usd-buscar"), "Buscá el producto",
                        "Escribí el código o el nombre y tocá «Buscar».", AccionPaso.Completar),
                    new(Ancla("inventario-usd-editar"), "Editar", "Tocá «Editar» en la fila del producto.", AccionPaso.Tocar),
                    new(Ancla("inventario-usd-base"), "Precio y costos base",
                        "Escribí los importes en dólares: debajo de cada uno ves cuánto da hoy en pesos. Tocá «Guardar precios base». El recorrido termina acá: guardás vos.",
                        AccionPaso.Completar, Pantalla: PreciosDolaresProducto)
                ],
                PermisosTarea: [PreciosAplicar],
                Requisito: new("precios en dólares y al menos un producto", "moneda-pasar-a-dolares")),
            new("inventario-usd-listas", "Cambiar los dólares de un producto en una lista", Introduccion, PreciosDolaresIndex, [PreciosVer],
                VistasDolares,
                [
                    new(Ancla("inventario-usd-buscar"), "Buscá el producto",
                        "Escribí el código o el nombre y tocá «Buscar».", AccionPaso.Completar),
                    new(Ancla("inventario-usd-editar"), "Editar", "Tocá «Editar» en la fila del producto.", AccionPaso.Tocar),
                    new(Ancla("inventario-usd-listas"), "Precios de lista vigentes",
                        "Cada lista en la que el producto tiene precio, con su precio y su costo en dólares. Cada una se guarda con su botón, que lleva el nombre de la lista. El recorrido termina acá: guardás vos.",
                        AccionPaso.Completar, Pantalla: PreciosDolaresProducto)
                ],
                PermisosTarea: [PreciosAplicar],
                Requisito: new("precios en dólares y un producto con precio en alguna lista", "moneda-pasar-a-dolares")),
            new("inventario-usd-servicios", "Cambiar el envío y el armado en dólares", Introduccion, PreciosDolaresIndex, [PreciosVer],
                VistasDolares,
                [
                    new("#servicios-titulo", "Envío y armado", "El precio y el costo en dólares del envío y del armado."),
                    new(Ancla("inventario-usd-servicios"), "Cambialos",
                        "Escribí el precio y el costo de cada uno y guardalo con su botón. El recorrido termina acá: guardás vos.",
                        AccionPaso.Completar)
                ],
                PermisosTarea: [ConfiguracionEditar],
                Requisito: new("precios en dólares", "moneda-pasar-a-dolares"))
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
                ["docs/ux-ui/modulos/catalogo/plan.md (S-07 a S-11)", "Views/Catalogo/_ProductoFormulario.cshtml", "wwwroot/js/producto-precio-calculo.js"],
                OtrosRecorridos: ["inventario-editar-producto", "inventario-cambiar-comision", "inventario-destacar-producto",
                                  "inventario-desactivar-producto", "inventario-eliminar-producto"]),
            new("cambiar-precio-de-un-producto", Clave, "Cambiar el precio de un producto",
                "Cambiar el precio de venta de un solo producto y volver al precio anterior si te equivocaste.",
                ["precio", "cambiar precio", "precio de venta", "corregir", "revertir", "deshacer", "historial de precios", "cambios de precio"],
                [PreciosAplicar, PreciosRevertir],
                [CatalogoIndex],
                "~/Views/Ayuda/Guias/Inventario/_CambiarPrecioDeUnProducto.cshtml",
                "inventario-cambiar-precio",
                [],
                ["Views/Catalogo/_Productos.cshtml (menú «Más»)", "wwwroot/js/producto-editar-modal.js", "Services/ProductoService.cs (UpdateAsync)",
                 "wwwroot/js/historial-precio-modal.js"],
                OtrosRecorridos: ["inventario-revertir-precio"]),
            new("unidades-con-numero-de-serie", Clave, "Unidades con número de serie",
                "Cargar las unidades de un producto con su número de serie, seguir su estado y conciliar el stock con las unidades.",
                ["numero de serie", "serie", "unidad", "unidades", "trazabilidad", "serializado", "faltante", "baja", "reparacion", "conciliar", "imei"],
                [ProductosEditar],
                [CatalogoIndex, FichaInventario, Unidades, UnidadesGlobal],
                "~/Views/Ayuda/Guias/Inventario/_UnidadesConNumeroDeSerie.cshtml",
                "inventario-agregar-unidades",
                [],
                ["Views/Producto/FichaInventario.cshtml", "Views/Producto/Unidades.cshtml", "Views/Producto/UnidadesGlobal.cshtml",
                 "wwwroot/js/producto-unidades.js", "Controllers/ProductoController.cs (Unidades)"],
                OtrosRecorridos: ["inventario-gestionar-unidad", "inventario-conciliar-stock", "inventario-trazabilidad",
                                  "inventario-agregar-unidades-fisicas", "inventario-buscar-unidad"]),
            new("categorias-y-marcas", Clave, "Categorías y marcas",
                "Cargar, cambiar o eliminar las categorías y las marcas con las que se ordenan los productos.",
                ["categoria", "categorias", "marca", "marcas", "rubro", "subcategoria", "padre", "eliminar", "nueva categoria", "nueva marca"],
                [CategoriasCrear, CategoriasEditar, CategoriasEliminar, MarcasCrear, MarcasEditar, MarcasEliminar],
                [CatalogoIndex],
                "~/Views/Ayuda/Guias/Inventario/_CategoriasYMarcas.cshtml",
                "inventario-crear-categoria",
                [],
                ["Views/Catalogo/_Categorias.cshtml", "Views/Catalogo/_Marcas.cshtml", "Views/Catalogo/_EntidadDialogo.cshtml",
                 "wwwroot/js/catalogo-entidad-modal.js"],
                OtrosRecorridos: ["inventario-editar-categoria", "inventario-eliminar-categoria", "inventario-crear-marca",
                                  "inventario-editar-marca", "inventario-eliminar-marca"]),
            new("producto-a-mercado-libre", Clave, "Publicar un producto en Mercado Libre",
                "Crear desde Inventario el borrador de una publicación de Mercado Libre con los datos de un producto.",
                ["mercado libre", "publicar", "publicacion", "borrador", "ml", "vender por internet"],
                [MlSync],
                [CatalogoIndex],
                "~/Views/Ayuda/Guias/Inventario/_ProductoAMercadoLibre.cshtml",
                "inventario-publicar-ml",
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
                ["docs/ux-ui/modulos/catalogo/plan.md (S-04 a S-06 y S-15)", "Views/MovimientoStock/_AjusteStockModal.cshtml", "wwwroot/js/ajuste-stock-modal.js"],
                OtrosRecorridos: ["inventario-ver-movimientos"]),
            new("alertas-de-stock", Clave, "Alertas de stock",
                "Cuándo aparece una alerta, qué son las críticas y qué hacer con cada una: reponer, generar una orden de compra o resolverla.",
                ["alerta", "alertas", "stock minimo", "stock bajo", "critica", "agotado", "reponer", "resolver", "ignorar", "en proceso"],
                [AlertasVer],
                [CatalogoIndex, AlertaStockIndex, DashboardIndex],
                "~/Views/Ayuda/Guias/Inventario/_AlertasDeStock.cshtml",
                "inventario-alerta-ajustar",
                [new("inventario/alertas-de-stock/listado", "Pestaña Alertas de Inventario, con las alertas pendientes y su prioridad")],
                ["docs/ux-ui/modulos/catalogo/plan.md (S-16 y S-17)", "Services/AlertaStockService.cs", "Helpers/AlertaStockUi.cs"],
                OtrosRecorridos: ["inventario-alerta-resolver", "inventario-alerta-orden-compra", "inventario-alerta-en-proceso",
                                  "inventario-alerta-ignorar", "inventario-alertas-generar"]),
            new("aumentar-precios", Clave, "Aumentar precios",
                "Subir el precio de muchos productos de una vez, ver antes cómo queda cada uno y deshacerlo si te equivocaste.",
                ["aumento", "aumentar", "precio", "precios", "inflacion", "porcentaje", "masivo", "redondeo", "deshacer", "revertir", "lista de precios"],
                [PreciosSimular],
                [CatalogoIndex],
                "~/Views/Ayuda/Guias/Inventario/_AumentarPrecios.cshtml",
                "inventario-aumentar-precios",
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
                 "Views/ListaPrecio/FijarPrecio_tw.cshtml", "Controllers/ListaPrecioController.cs"],
                OtrosRecorridos: ["inventario-editar-lista", "inventario-fijar-precio", "inventario-historial-precios", "inventario-baja-lista"]),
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
                 "Views/CambiosPrecios/Aplicar.cshtml", "Views/CambiosPrecios/Revertir.cshtml", "Controllers/CambiosPreciosController.cs"],
                OtrosRecorridos: ["inventario-autorizar-lote", "inventario-aplicar-lote", "inventario-revertir-lote", "inventario-cancelar-lote"]),
            new("precios-dolares-por-producto", Clave, "Precios en dólares de cada producto",
                "Cargar en dólares el precio y el costo de un producto, sus precios de lista y los de envío y armado.",
                ["dolar", "dolares", "usd", "precio en dolares", "costo en dolares", "dolarizado", "envio", "armado"],
                [PreciosAplicar, ConfiguracionEditar],
                [PreciosDolaresIndex, PreciosDolaresProducto],
                "~/Views/Ayuda/Guias/Inventario/_PreciosDolaresPorProducto.cshtml",
                "inventario-usd-producto",
                [],
                ["Views/PreciosDolares/Index_tw.cshtml", "Views/PreciosDolares/Producto_tw.cshtml", "Controllers/PreciosDolaresController.cs"],
                OtrosRecorridos: ["inventario-usd-listas", "inventario-usd-servicios"])
        ];
    }
}
