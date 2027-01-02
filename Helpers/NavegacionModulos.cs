using System.Security.Claims;

namespace TheBuryProject.Helpers;

/// <summary>Destino MVC de una entrada de navegación. <see cref="Tab"/> es la pestaña interna de Inventario (?tab=).</summary>
public sealed record DestinoNav(string Controlador, string Accion = "Index", string? Tab = null);

/// <summary>Pestaña de un módulo, ya resuelta para un usuario. <see cref="Contador"/>: la cantidad que muestra al lado del
/// título (las alertas pendientes de Inventario); null no muestra nada.</summary>
public sealed record PestanaVisible(string Clave, string Titulo, string Icono, DestinoNav Destino, bool Activa, int? Contador = null);

/// <summary>Entrada del menú lateral, ya resuelta para un usuario.</summary>
public sealed record ModuloVisible(string Clave, string Titulo, string Icono, string Grupo, DestinoNav Destino, bool Activo);

/// <summary>Barra de pestañas de la pantalla actual (y sus sub-pestañas, si la pestaña activa las tiene).</summary>
public sealed record BarraModulo(
    string ModuloClave,
    string ModuloTitulo,
    IReadOnlyList<PestanaVisible> Pestanas,
    IReadOnlyList<PestanaVisible> SubPestanas);

/// <summary>
/// Única definición de la navegación por módulos: la usan el menú lateral y las barras de pestañas.
/// Solo decide qué se MUESTRA, replicando los permisos que ya exige cada controller; la autorización real
/// sigue en el servidor ([PermisoRequerido]). Regla: un módulo aparece si el usuario puede ver al menos una
/// de sus pestañas, y su enlace abre la primera permitida (nadie pierde el acceso por agrupar pantallas).
/// </summary>
public static class NavegacionModulos
{
    private sealed record Pestana(
        string Clave,
        string Titulo,
        string Icono,
        Func<ClaimsPrincipal, bool> Permitida,
        Func<ClaimsPrincipal, DestinoNav> Destino,
        string[] Paginas,
        Pestana[]? SubPestanas = null);

    private sealed record Modulo(
        string Clave,
        string Titulo,
        string Icono,
        string Grupo,
        string[] Controladores,
        Pestana[] Pestanas);

    private static Func<ClaimsPrincipal, bool> Permiso(string modulo, string accion) =>
        u => u.TienePermiso(modulo, accion);

    private static Pestana Fija(string clave, string titulo, string icono, Func<ClaimsPrincipal, bool> permitida,
        DestinoNav destino, string[]? paginas = null, Pestana[]? sub = null) =>
        new(clave, titulo, icono, permitida, _ => destino, paginas ?? [], sub);

    /// <summary>
    /// Pestaña de Inventario: dentro del catálogo es un panel de la misma pantalla. Quien no puede ver el
    /// catálogo (productos.view) conserva la pantalla completa propia de la función, si existe.
    /// </summary>
    private static Pestana DelCatalogo(string clave, string titulo, string icono, string tab,
        Func<ClaimsPrincipal, bool> permiso, string? controladorPropio = null, Pestana[]? vistas = null) =>
        new(clave, titulo, icono,
            u => controladorPropio is null ? u.TienePermiso("productos", "view") && permiso(u) : permiso(u),
            u => u.TienePermiso("productos", "view")
                ? new DestinoNav("Catalogo", "Index", tab)
                : new DestinoNav(controladorPropio!),
            controladorPropio is null ? [] : [$"{controladorPropio}/Index"],
            vistas);

    private static bool VeMora(ClaimsPrincipal u) =>
        u.TienePermiso("cobranzas", "viewarrears") && u.TienePermiso("mora", "view");

    private static readonly Modulo[] Modulos =
    [
        new("ventas", "Ventas", "shopping_bag", "Operaciones",
            ["Venta", "Cotizacion", "Devolucion", "ContratoVentaCredito"],
            [
                Fija("ventas", "Ventas", "shopping_bag", Permiso("ventas", "view"), new("Venta"), ["Venta/Index"]),
                Fija("cotizaciones", "Cotizaciones", "request_quote", Permiso("cotizaciones", "view"), new("Cotizacion", "Listado"), ["Cotizacion/Listado"]),
                Fija("devoluciones", "Devoluciones", "assignment_return", Permiso("devoluciones", "view"), new("Devolucion"), ["Devolucion/Index"])
            ]),

        new("clientes", "Clientes", "group", "Operaciones",
            ["Cliente", "ClienteReferencia", "Credito", "Mora", "DocumentoCliente"],
            [
                Fija("clientes", "Clientes", "group", Permiso("clientes", "view"), new("Cliente"), ["Cliente/Index"]),
                Fija("creditos", "Créditos", "credit_score", Permiso("creditos", "view"), new("Credito"), ["Credito/Index"]),
                Fija("mora", "Cobranza y mora", "running_with_errors", VeMora, new("Mora"),
                    ["Mora/Index", "Mora/ClientesMora", "Mora/Alertas", "Mora/Logs"],
                    [
                        Fija("mora-panel", "Panel", "monitoring", VeMora, new("Mora"), ["Mora/Index"]),
                        Fija("mora-clientes", "Clientes en mora", "groups", VeMora, new("Mora", "ClientesMora"), ["Mora/ClientesMora"]),
                        Fija("mora-alertas", "Alertas", "notifications_active", VeMora, new("Mora", "Alertas"), ["Mora/Alertas"]),
                        Fija("mora-registro", "Registro de procesos", "history", VeMora, new("Mora", "Logs"), ["Mora/Logs"])
                    ]),
                Fija("documentacion", "Documentación", "folder_shared", Permiso("clientes", "viewdocs"),
                    new("DocumentoCliente"), ["DocumentoCliente/Index"])
            ]),

        new("cajas", "Cajas", "point_of_sale", "Operaciones", ["Caja"],
            [Fija("cajas", "Cajas", "point_of_sale", Permiso("caja", "view"), new("Caja"))]),

        new("documentos", "Documentos", "description", "Operaciones", ["Documento"],
            [Fija("documentos", "Documentos", "description", Permiso("documentos", "view"), new("Documento"))]),

        new("inventario", "Inventario", "inventory_2", "Gestión",
            ["Catalogo", "Producto", "Categoria", "Marca", "MovimientoStock", "AlertaStock", "ListaPrecio", "CambiosPrecios"],
            // Rediseño de Inventario (S-28): cinco pestañas. Categorías y Marcas comparten una, con una vista para cada una
            // (?tab=categorias y ?tab=marcas; el propietario las prefirió separadas, 2026-12-28); Alertas y Movimientos siguen
            // aparte porque piden permisos distintos.
            [
                DelCatalogo("productos", "Productos", "grid_view", "productos", _ => true),
                DelCatalogo("alertas", "Alertas", "notifications", "alertas", Permiso("stock", "viewalerts"), "AlertaStock"),
                DelCatalogo("movimientos", "Movimientos", "sync_alt", "movimientos", Permiso("movimientos", "view"), "MovimientoStock"),
                DelCatalogo("categorias", "Categorías y marcas", "category", "categorias", _ => true, vistas:
                [
                    DelCatalogo("vista-categorias", "Categorías", "category", "categorias", _ => true),
                    DelCatalogo("vista-marcas", "Marcas", "sell", "marcas", _ => true)
                ]),
                Fija("precios", "Listas de precios", "price_change", Permiso("precios", "view"), new("ListaPrecio"),
                    ["ListaPrecio/Index", "CambiosPrecios/Index"],
                    [
                        Fija("precios-listas", "Listas", "sell", Permiso("precios", "view"), new("ListaPrecio"), ["ListaPrecio/Index"]),
                        Fija("precios-lotes", "Cambios por lotes", "price_change", Permiso("precios", "view"), new("CambiosPrecios"), ["CambiosPrecios/Index"])
                    ])
            ]),

        new("proveedores", "Proveedores", "local_shipping", "Gestión",
            ["Proveedor", "OrdenCompra", "CuentaPorPagar", "Tesoreria"],
            [
                Fija("proveedores", "Proveedores", "local_shipping", Permiso("proveedores", "view"), new("Proveedor"), ["Proveedor/Index"]),
                Fija("ordenes", "Órdenes de compra", "shopping_cart", Permiso("ordenescompra", "view"), new("OrdenCompra"), ["OrdenCompra/Index"]),
                // Tanda 7 de Proveedores (S-09, A-1): Tesorería deja de ser una pestaña y pasa a «Facturas y pagos › Pagos hechos».
                // La pestaña se ve con cualquiera de los dos permisos y abre la primera vista permitida; cada vista conserva el
                // permiso de su controller (Pagos hechos sigue pidiendo tesoreria.view), así un rol a medida no gana ni pierde acceso.
                new("cxp", "Facturas y pagos", "account_balance_wallet",
                    u => u.TienePermiso("cuentasporpagar", "view") || u.TienePermiso("tesoreria", "view"),
                    u => u.TienePermiso("cuentasporpagar", "view") ? new DestinoNav("CuentaPorPagar") : new DestinoNav("Tesoreria"),
                    ["CuentaPorPagar/Index", "CuentaPorPagar/Antiguedad", "Tesoreria/Index"],
                    [
                        Fija("cxp-facturas", "Facturas", "receipt_long", Permiso("cuentasporpagar", "view"), new("CuentaPorPagar"), ["CuentaPorPagar/Index"]),
                        Fija("cxp-pagos", "Pagos hechos", "payments", Permiso("tesoreria", "view"), new("Tesoreria"), ["Tesoreria/Index"]),
                        Fija("cxp-por-proveedor", "Por proveedor", "groups", Permiso("cuentasporpagar", "view"),
                            new("CuentaPorPagar", "Antiguedad"), ["CuentaPorPagar/Antiguedad"])
                    ])
            ]),

        new("reportes", "Reportes", "leaderboard", "Análisis", ["Reporte", "ValoracionStock"],
            [
                Fija("reportes", "Reportes", "leaderboard", Permiso("reportes", "view"), new("Reporte")),
                Fija("valoracion", "Valoración de stock", "monetization_on", Permiso("valoracionstock", "view"), new("ValoracionStock"))
            ]),

        new("mercadolibre", "Mercado Libre", "storefront", "Integraciones", ["MercadoLibre"],
            [Fija("mercadolibre", "Mercado Libre", "storefront", Permiso("mercadolibre", "view"), new("MercadoLibre", "Dashboard"))])
    ];

    private static bool Es(string? a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>Indica si el controller pertenece a un módulo (para cargar sus assets compartidos).</summary>
    public static bool PerteneceA(string moduloClave, string? controlador) =>
        Modulos.Any(m => Es(m.Clave, moduloClave) && m.Controladores.Any(c => Es(controlador, c)));

    public static IReadOnlyList<ModuloVisible> Menu(ClaimsPrincipal user, string? controlador)
    {
        var menu = new List<ModuloVisible>();
        foreach (var modulo in Modulos)
        {
            var primera = modulo.Pestanas.FirstOrDefault(p => p.Permitida(user));
            if (primera is null) continue;

            menu.Add(new ModuloVisible(modulo.Clave, modulo.Titulo, modulo.Icono, modulo.Grupo,
                primera.Destino(user), modulo.Controladores.Any(c => Es(controlador, c))));
        }
        return menu;
    }

    /// <summary>
    /// Barra de pestañas de una pantalla principal de módulo; null en el resto (formularios y detalles usan miga),
    /// o cuando el usuario solo tendría una opción (no se muestra una barra de una sola pestaña).
    /// El catálogo (Catalogo/Index) tiene sus propias pestañas en la misma tarjeta y no usa esta barra.
    /// </summary>
    public static BarraModulo? Barra(ClaimsPrincipal user, string? controlador, string? accion)
    {
        var pagina = $"{controlador}/{accion}";
        foreach (var modulo in Modulos)
        {
            var actual = modulo.Pestanas.FirstOrDefault(p => p.Paginas.Any(x => Es(pagina, x)));
            if (actual is null) continue;

            var pestanas = Visibles(modulo.Pestanas, user, pagina);
            var sub = actual.SubPestanas is null ? [] : Visibles(actual.SubPestanas, user, pagina);
            if (pestanas.Count < 2 && sub.Count < 2) return null;

            return new BarraModulo(modulo.Clave, modulo.Titulo,
                pestanas.Count < 2 ? [] : pestanas,
                sub.Count < 2 ? [] : sub);
        }
        return null;
    }

    /// <summary>
    /// Pestañas de un módulo con la indicada como activa, para las pantallas que las dibujan en su propia tarjeta (el
    /// catálogo y las pantallas propias de Alertas y Movimientos): las mismas pestañas, en el mismo orden, que la barra.
    /// </summary>
    public static BarraModulo BarraDe(ClaimsPrincipal user, string moduloClave, string claveActiva)
    {
        var modulo = Modulos.First(m => Es(m.Clave, moduloClave));
        var pestanas = modulo.Pestanas.Where(p => p.Permitida(user))
            .Select(p => new PestanaVisible(p.Clave, p.Titulo, p.Icono, p.Destino(user), Es(p.Clave, claveActiva)))
            .ToList();
        return new BarraModulo(modulo.Clave, modulo.Titulo, pestanas, []);
    }

    /// <summary>
    /// Vistas (sub-pestañas) de una pestaña, con la indicada como activa, para las pantallas que las dibujan en su propia
    /// tarjeta (Categorías · Marcas del catálogo). Con menos de dos vistas visibles, ninguna.
    /// </summary>
    public static BarraModulo VistasDe(ClaimsPrincipal user, string moduloClave, string clavePestana, string claveVistaActiva)
    {
        var modulo = Modulos.First(m => Es(m.Clave, moduloClave));
        var pestana = modulo.Pestanas.First(p => Es(p.Clave, clavePestana));
        var vistas = (pestana.SubPestanas ?? []).Where(p => p.Permitida(user))
            .Select(p => new PestanaVisible(p.Clave, p.Titulo, p.Icono, p.Destino(user), Es(p.Clave, claveVistaActiva)))
            .ToList();
        return new BarraModulo(modulo.Clave, modulo.Titulo, [], vistas.Count < 2 ? [] : vistas);
    }

    // Sin sesión: sirve para leer los destinos fijos de las pestañas (los de Inventario dependen del permiso de ver el catálogo).
    private static readonly ClaimsPrincipal SinUsuario = new(new ClaimsIdentity());

    // Las pantallas principales fuera de los módulos: las que abren el menú lateral y el del usuario, y las pestañas propias de
    // Mercado Libre (_MercadoLibre1Layout).
    private static readonly string[] OtrasPrincipales =
    [
        "Home/Index", "Dashboard/Index", "Seguridad/Index", "Ticket/Index", "Ayuda/Index", "Catalogo/Index",
        "MercadoLibre/Listings", "MercadoLibre/Ordenes", "MercadoLibre/Preguntas", "MercadoLibre/Mensajes", "MercadoLibre/Aumentos",
        "MercadoLibre/Borradores", "MercadoLibre/Index", "MercadoLibre/Configuracion"
    ];

    private static readonly HashSet<string> Principales = ArmarPrincipales();

    private static HashSet<string> ArmarPrincipales()
    {
        var paginas = new HashSet<string>(OtrasPrincipales, StringComparer.OrdinalIgnoreCase);
        foreach (var pestana in Modulos.SelectMany(m => m.Pestanas).SelectMany(p => (p.SubPestanas ?? []).Prepend(p)))
        {
            paginas.UnionWith(pestana.Paginas);
            if (pestana.Destino(SinUsuario) is { Controlador: { Length: > 0 } c } destino)
                paginas.Add($"{c}/{destino.Accion}");
        }
        return paginas;
    }

    /// <summary>
    /// true si la pantalla se abre desde el menú lateral o desde una pestaña de módulo (Clientes, Ventas › Cotizaciones, Cobranza y
    /// mora › Alertas, Inventario…). Esas pantallas llevan «‹ Volver a …» solo si se llegó desde otra (STANDARD §4). Las secciones de
    /// Configuración las responde <see cref="NavegacionConfiguracion.EsSeccion"/>.
    /// </summary>
    public static bool EsPantallaPrincipal(string? controlador, string? accion) =>
        !string.IsNullOrEmpty(controlador) && Principales.Contains($"{controlador}/{(string.IsNullOrEmpty(accion) ? "Index" : accion)}");

    /// <summary>
    /// La pantalla principal de la que depende una pantalla del controlador indicado (una ficha, un formulario, una pantalla
    /// secundaria), para «‹ Volver a …» cuando no vino una dirección de origen: la pestaña del módulo que abre ese controlador y que el
    /// usuario puede ver; si el controlador no tiene pestaña propia (Producto, ClienteReferencia), la primera pestaña permitida de su
    /// módulo, con el nombre del módulo. null si el controlador no es de ningún módulo o el usuario no ve ninguna pestaña.
    /// </summary>
    public static (DestinoNav Destino, string Titulo)? Madre(ClaimsPrincipal user, string? controlador)
    {
        if (string.IsNullOrEmpty(controlador))
            return null;
        var modulo = Modulos.FirstOrDefault(m => m.Controladores.Any(c => Es(c, controlador)));
        if (modulo is null)
            return null;

        var propia = modulo.Pestanas.FirstOrDefault(p => p.Permitida(user)
            && (Es(p.Destino(user).Controlador, controlador) || p.Paginas.Any(x => x.StartsWith(controlador + "/", StringComparison.OrdinalIgnoreCase))));
        if (propia is not null)
            return (propia.Destino(user), propia.Titulo);

        var primera = modulo.Pestanas.FirstOrDefault(p => p.Permitida(user));
        return primera is null ? null : (primera.Destino(user), modulo.Titulo);
    }

    /// <summary>El nombre de la pestaña que abre la pantalla indicada (para «Volver a …»); null si no es una pestaña.</summary>
    public static string? TituloDe(string? controlador, string? accion)
    {
        var pagina = $"{controlador}/{(string.IsNullOrEmpty(accion) ? "Index" : accion)}";
        foreach (var pestana in Modulos.SelectMany(m => m.Pestanas))
        {
            if (pestana.Paginas.Any(x => Es(x, pagina))
                || (pestana.Destino(SinUsuario) is { Controlador: { Length: > 0 } c } d && Es($"{c}/{d.Accion}", pagina)))
                return pestana.Titulo;
        }
        return null;
    }

    private static IReadOnlyList<PestanaVisible> Visibles(Pestana[] pestanas, ClaimsPrincipal user, string pagina) =>
        pestanas.Where(p => p.Permitida(user))
            .Select(p => new PestanaVisible(p.Clave, p.Titulo, p.Icono, p.Destino(user),
                p.Paginas.Any(x => Es(pagina, x))))
            .ToList();
}
