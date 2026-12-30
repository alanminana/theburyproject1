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
        /// <summary>Módulo de las guías generales: no piden permisos y las ve cualquier usuario con sesión.</summary>
        public const string ModuloGeneral = "inicio";

        /// <summary>Hasta cuántas guías un diálogo «¿Cómo funciona?» usa pestañas; con más, muestra la lista «¿Qué querés hacer?».</summary>
        public const int MaximoPestanas = 4;

        private static readonly PermisoAyuda VentasVer = new("ventas", "view");
        private static readonly PermisoAyuda VentasCrear = new("ventas", "create");
        private static readonly PermisoAyuda VentasEditar = new("ventas", "update");
        private static readonly PermisoAyuda VentasBorradores = new("ventas", "editdraft");
        private static readonly PermisoAyuda VentasConfirmar = new("ventas", "confirm");
        private static readonly PermisoAyuda VentasFacturar = new("ventas", "invoice");
        private static readonly PermisoAyuda CotizacionesVer = new("cotizaciones", "view");
        private static readonly PermisoAyuda MonedaVer = new("moneda", "view");
        private static readonly PermisoAyuda MonedaActualizar = new("moneda", "updaterate");
        private static readonly PermisoAyuda MonedaConfigurar = new("moneda", "configure");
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
        private static readonly PantallaAyuda VentaCreate = new("Venta", "Create");
        private static readonly PantallaAyuda VentaEdit = new("Venta", "Edit");
        private static readonly PantallaAyuda VentaConfirmacion = new("Venta", "Confirmacion");
        private static readonly PantallaAyuda VentaDetails = new("Venta", "Details");
        private static readonly PantallaAyuda MonedaIndex = new("ConfiguracionMoneda", "Index");
        private static readonly PantallaAyuda ProveedorIndex = new("Proveedor", "Index");
        private static readonly PantallaAyuda ProveedorDetails = new("Proveedor", "Details");
        private static readonly PantallaAyuda OrdenCompraIndex = new("OrdenCompra", "Index");
        private static readonly PantallaAyuda OrdenCompraCreate = new("OrdenCompra", "Create");
        private static readonly PantallaAyuda OrdenCompraEdit = new("OrdenCompra", "Edit");
        private static readonly PantallaAyuda OrdenCompraDetails = new("OrdenCompra", "Details");
        private static readonly PantallaAyuda CatalogoIndex = new("Catalogo", "Index");
        private static readonly PantallaAyuda AlertaStockIndex = new("AlertaStock", "Index");
        private static readonly PantallaAyuda MovimientoStockIndex = new("MovimientoStock", "Index");

        public static readonly IReadOnlyList<ModuloAyuda> Modulos =
        [
            new(ModuloGeneral, "Para empezar", "flag",
                "Lo básico para moverte por el sistema: el menú, la ayuda, el manual para imprimir y qué hacer si no ves algo."),
            AyudaTablero.Modulo,
            new("ventas", "Ventas", "point_of_sale",
                "Cómo preparar una venta, cobrarla y facturarla, y cómo pasar de una cotización a una venta."),
            AyudaCaja.Modulo,
            AyudaDocumentos.Modulo,
            new("moneda", "Dólar", "currency_exchange",
                "Qué cotización del dólar usa el ERP, cómo se actualiza y qué cambia según la moneda en que mirás los importes."),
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
            new("venta-asistente", "Recorrido por Nueva venta",
                "Te mostramos las partes de la pantalla. El recorrido no completa datos ni guarda nada: podés salir con Esc cuando quieras.",
                VentaCreate, [VentasVer, VentasCrear],
                ["Views/Venta/Create_tw.cshtml", "Views/Venta/_VentaWizardForm.cshtml", "Views/Cotizacion/_CotizadorForm.cshtml",
                 "Views/Shared/Components/DolarCotizacion/Encabezado.cshtml", "Views/Shared/_Layout.cshtml"],
                [
                    new("[data-ayuda-ancla=\"cotizar-productos\"]", "Productos",
                        "Buscá por nombre, código o ID y agregá los productos."),
                    new("[data-ayuda-ancla=\"cotizar-cliente\"]", "Cliente",
                        "Buscá un cliente registrado por nombre, DNI o CUIT. Para opciones como el crédito personal hace falta uno registrado."),
                    new("#cotizacion-totales-bar", "Total a cobrar",
                        "El total con la forma de pago elegida, con envío y recargos incluidos. Se calcula solo."),
                    new("[data-ayuda-ancla=\"comparar-pagos\"]", "Formas de pago",
                        "Cuánto se paga con cada una. Elegí la que prefiera el cliente."),
                    new("#btn-cotizar-siguiente", "Completar después",
                        "Guarda la venta sin cobrarla y abre lo que falta. Si no tenés permiso para cobrar, el botón se llama «Guardar y continuar». Con permiso, «Cobrar ahora» la cobra en el momento."),
                    new("[data-cotizaciones-encabezado]", "La cotización del dólar",
                        "El dólar oficial que usa el ERP, siempre a la vista. Si no hay cotización o el dato es viejo, lo indica."),
                    new("#btn-ayuda", "Ayuda de esta pantalla",
                        "Volvé a «¿Cómo funciona?» cuando quieras repasar un paso o buscar otra guía.")
                ]),
            new("moneda-cotizaciones", "Recorrido por la pantalla del dólar",
                "Te mostramos qué dólar usa el sistema, cómo se actualiza y dónde se cambia. El recorrido no consulta la fuente ni guarda nada.",
                MonedaIndex, [MonedaVer],
                ["Views/ConfiguracionMoneda/_DolarHoy.cshtml", "Views/ConfiguracionMoneda/_DolarAjustes.cshtml",
                 "Views/ConfiguracionMoneda/_DolarPrecios.cshtml", "Views/ConfiguracionMoneda/_DolarHistorial.cshtml",
                 "Views/Shared/_ModuloTabs.cshtml", "Views/Shared/_ModuloSubTabsNav.cshtml",
                 "Views/Shared/Components/DolarCotizacion/Encabezado.cshtml", "Views/Shared/_Layout.cshtml"],
                [
                    // Cada vista (hoy, ajustes, precios, historial) dibuja solo sus anclas: el recorrido muestra las que están a la vista.
                    new("[data-ayuda-ancla=\"moneda-vigente\"]", "El dólar que usa el sistema",
                        "Es el precio de compra del dólar oficial. Al lado dice si está al día y abajo, de dónde salió."),
                    new("[data-ayuda-ancla=\"moneda-manual\"]", "Actualizar o cargar a mano",
                        "«Actualizar ahora» consulta la fuente una vez. Si no responde, «Cargar a mano» te deja escribir el valor con un motivo."),
                    new("[data-ayuda-ancla=\"moneda-retenida\"]", "Un aviso para resolver",
                        "Si el dólar cambió de golpe, el dato es viejo o la consulta falló, se explica acá. Un valor por revisar no se usa hasta que alguien lo acepte."),
                    new("[data-ayuda-ancla=\"moneda-automatica\"]", "Actualización automática",
                        "Cada cuánto se consulta el dólar, desde cuándo un dato es viejo y qué cambio pide revisión. Se modifica con «Cambiar»."),
                    new("[data-ayuda-ancla=\"moneda-vuelto\"]", "Vuelto cuando pagan con dólares",
                        "El tope del vuelto en pesos cuando un cliente paga con dólares billete. Cada cambio pide un motivo y queda registrado."),
                    new("[data-ayuda-ancla=\"moneda-precios\"]", "Precios en pesos o en dólares",
                        "Dice si los precios siguen al dólar y con qué valor. Antes de cambiar algo ves cómo queda cada precio."),
                    new("#historial", "Historial",
                        "Cada cotización registrada, con su origen. Con «Columnas» elegís qué datos ver."),
                    new("[data-ayuda-ancla=\"moneda-consultas\"]", "Consultas a la fuente",
                        "Abrilas para ver el resultado de cada consulta. Sirven para entender por qué el dólar no se actualizó."),
                    new("[data-ayuda-ancla=\"modulo-vistas\"]", "Las otras vistas",
                        "Dólar de hoy, Ajustes, Precios en dólares e Historial. Cada una tiene su propio recorrido."),
                    new("[data-cotizaciones-encabezado]", "La cotización, siempre a la vista",
                        "En el encabezado ves el dólar oficial desde cualquier pantalla. Si el dato es viejo, lo indica.")
                ]),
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
                [DashboardIndex],
                "~/Views/Ayuda/Guias/Inicio/_PrimerosPasos.cshtml",
                null,
                [],
                ["Views/Shared/_Layout.cshtml", "Areas/Identity/Pages/Account/Login.cshtml", "Helpers/NavegacionModulos.cs"]),
            new("hacer-una-venta", "ventas", "Hacer una venta",
                "Cargar productos, cliente, entrega y forma de pago; cobrar en el momento o completar la venta después.",
                ["vender", "nueva venta", "asistente", "cliente", "producto", "carrito", "forma de pago", "envio", "domicilio"],
                [VentasCrear, VentasEditar, VentasBorradores],
                [VentaCreate, VentaEdit],
                "~/Views/Ayuda/Guias/Ventas/_HacerUnaVenta.cshtml",
                "venta-asistente",
                [new("ventas/hacer-una-venta/asistente", "Pantalla Nueva venta, con los productos, las formas de pago y el total a cobrar")],
                ["docs/cierre-final/aceptacion-propietario.md (F-1)", "docs/p07-recorridos-integrales.md", "Helpers/VentaMontos.cs"]),
            new("confirmar-cobrar-facturar", "ventas", "Confirmar, cobrar y facturar",
                "Cuándo una venta queda confirmada, quién la cobra, qué turno de caja hace falta y cómo se factura.",
                ["confirmar", "cobrar", "cobro", "caja", "turno", "facturar", "factura", "comprobante", "cajero"],
                [VentasConfirmar, VentasCrear, VentasFacturar],
                [VentaEdit, VentaConfirmacion, VentaDetails],
                "~/Views/Ayuda/Guias/Ventas/_ConfirmarCobrarFacturar.cshtml",
                null,
                [],
                ["docs/dolarizacion/fase-4-9-venta-comercial-usd.md (Circuito de permisos definitivo)", "docs/numeracion-cotizacion-venta.md"]),
            new("cotizacion-a-venta", "ventas", "De cotización a venta",
                "Qué significa un número COT y uno VTA, cómo se convierte una cotización y quién puede aplicar descuentos.",
                ["cotizacion", "presupuesto", "convertir", "numero", "cot", "vta", "descuento"],
                [VentasVer, CotizacionesVer],
                [VentaCreate, VentaDetails],
                "~/Views/Ayuda/Guias/Ventas/_CotizacionAVenta.cshtml",
                null,
                [],
                ["docs/numeracion-cotizacion-venta.md", "docs/cierre-final/aceptacion-propietario.md (F-4)"]),
            new("tres-monedas", "moneda", "Las monedas de una operación",
                "La moneda en que se pactó la operación, la que entró a la caja y el equivalente en dólares de referencia.",
                ["dolar", "pesos", "usd", "ars", "moneda", "equivalente", "pactar", "cobrada", "comercial"],
                [MonedaVer, VentasVer],
                [MonedaIndex, VentaCreate, VentaEdit],
                "~/Views/Ayuda/Guias/Moneda/_TresMonedas.cshtml",
                null,
                [],
                ["docs/dolarizacion/fase-4-8-multimoneda.md (Tres monedas que no se mezclan)", "docs/dolarizacion/permisos-y-configuracion.md"]),
            new("actualizar-cotizacion", "moneda", "Actualizar o cargar a mano la cotización",
                "Cómo se actualiza el dólar oficial, qué pasa cuando la fuente no responde y por qué un salto grande pide revisión.",
                ["cotizacion", "dolar", "actualizar", "manual", "cargar", "revisar", "retenida", "variacion", "fuente", "oficial", "blue"],
                [MonedaVer],
                [MonedaIndex],
                "~/Views/Ayuda/Guias/Moneda/_ActualizarCotizacion.cshtml",
                "moneda-cotizaciones",
                [new("moneda/actualizar-cotizacion/pantalla", "Pantalla Dólar de hoy, con el valor que usa el sistema y los botones para actualizarlo o cargarlo a mano")],
                ["docs/dolarizacion/permisos-y-configuracion.md", "Services/Moneda/DolarCotizacionService.cs", "Services/Moneda/DolarReglas.cs"]),
            new("automatica-y-vuelto", "moneda", "Actualización automática y vuelto en dólares",
                "Fuente, frecuencia y vigencia de la actualización automática, y el tope del vuelto al recibir dólares billete.",
                ["automatica", "frecuencia", "vigencia", "fuente", "dolarapi", "bluelytics", "vuelto", "billete", "tope"],
                [MonedaVer, MonedaActualizar, MonedaConfigurar],
                [MonedaIndex],
                "~/Views/Ayuda/Guias/Moneda/_AutomaticaYVuelto.cshtml",
                null,
                [],
                ["docs/dolarizacion/permisos-y-configuracion.md", "Services/Moneda/VueltoDolares.cs", "Services/Moneda/ConversionPrecios.cs"]),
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
