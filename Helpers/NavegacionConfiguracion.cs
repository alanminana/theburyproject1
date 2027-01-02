using System.Security.Claims;

namespace TheBuryProject.Helpers;

/// <summary>
/// Única definición de la navegación de Configuración: Inicio y cuatro grupos con sus secciones, que dibuja la barra de módulo
/// canónica (<c>Shared/_ModuloTabs</c>) y lista la página de inicio. Como <see cref="NavegacionModulos"/>, solo decide qué se
/// MUESTRA con los permisos que ya exige cada controller; la autorización real sigue en el servidor. Un grupo aparece si el
/// usuario ve al menos una de sus secciones, y su enlace abre la primera permitida. Inicio aparece solo si el usuario ve secciones
/// de dos grupos o más: con un solo grupo, la entrada lleva directo a su primera sección y la barra queda como siempre.
/// </summary>
public static class NavegacionConfiguracion
{
    public const string Inicio = "inicio";
    public const string Medios = "medios";
    public const string Servicios = "servicios";
    public const string Rentabilidad = "rentabilidad";
    public const string DolarHoy = "moneda";
    public const string DolarAjustes = "moneda-ajustes";
    public const string DolarPrecios = "moneda-precios";
    public const string DolarHistorial = "moneda-historial";
    public const string Credito = "credito";
    public const string CreditoSinConfirmar = "credito-sin-confirmar";
    public const string Mora = "mora";
    public const string Puntajes = "puntajes";
    public const string Empresa = "empresa";
    public const string Cliente = "cliente";
    public const string Prefijos = "prefijos";
    public const string Documentos = "documentos";
    public const string CalidadDatos = "calidad-datos";

    private sealed record Seccion(string Clave, string Titulo, DestinoNav Destino, Func<ClaimsPrincipal, bool> Permitida);

    private sealed record Grupo(string Clave, string Titulo, string Icono, Seccion[] Secciones);

    private static bool Configura(ClaimsPrincipal u) => u.TienePermiso("configuracion", "view");

    private static bool VeMoneda(ClaimsPrincipal u) => u.TienePermiso("moneda", "view");

    private static readonly DestinoNav DestinoInicio = new("Configuracion");

    private static readonly Grupo[] Grupos =
    [
        new("inicio", "Inicio", "home",
        [
            new(Inicio, "Inicio", DestinoInicio, u => PrimeraDeCadaGrupo(u).Take(2).Count() == 2)
        ]),
        new("ventas-cobros", "Ventas y cobros", "payments",
        [
            new(Medios, "Medios de pago", new("ConfiguracionPago", "MediosPago"), Configura),
            new(Servicios, "Envíos y armados", new("ServiciosVenta"), Configura),
            new(Rentabilidad, "Rentabilidad", new("ConfiguracionRentabilidad"), Configura)
        ]),
        new("dolar", "Dólar", "currency_exchange",
        [
            new(DolarHoy, "Dólar de hoy", new("ConfiguracionMoneda", "Index", "hoy"), VeMoneda),
            new(DolarAjustes, "Ajustes", new("ConfiguracionMoneda", "Index", "ajustes"), VeMoneda),
            new(DolarPrecios, "Precios en dólares", new("ConfiguracionMoneda", "Index", "precios"), VeMoneda),
            new(DolarHistorial, "Historial", new("ConfiguracionMoneda", "Index", "historial"), VeMoneda)
        ]),
        new("creditos-mora", "Créditos y mora", "request_quote",
        [
            new(Credito, "Crédito personal", new("ConfiguracionPago", "CreditoPersonal"), Configura),
            new(CreditoSinConfirmar, "Ventas a crédito sin confirmar", new("VencimientoCreditos"), Configura),
            // MoraController exige cobranzas.viewarrears además de mora.config.
            new(Mora, "Mora", new("Mora", "ConfiguracionExpandida"),
                u => u.TienePermiso("mora", "config") && u.TienePermiso("cobranzas", "viewarrears")),
            new(Puntajes, "Recálculo de puntajes", new("Mantenimiento", "ScoringGlobal"),
                u => u.TienePermiso("configuracion", "recalcularscoringglobal"))
        ]),
        new("datos-documentos", "Datos y documentos", "description",
        [
            new(Empresa, "Datos de la empresa", new("DocumentosConfig", "Empresa"), u => u.TienePermiso("documentos", "managetemplates")),
            new(Cliente, "Datos de cliente", new("ConfiguracionCliente"), Configura),
            new(Prefijos, "Prefijos", new("PrefijosNumeracion"), Configura),
            new(Documentos, "Documentos", new("DocumentosConfig"),
                u => u.TieneCualquierPermiso(("documentos", "managetemplates"), ("documentos", "managerules"), ("documentos", "managetypes"))),
            new(CalidadDatos, "Calidad de datos", new("CalidadDatos"), u => u.TienePermiso("calidaddatos", "view"))
        ])
    ];

    // La primera sección permitida de cada grupo con alguna (sin contar Inicio), en el orden de la barra.
    private static IEnumerable<Seccion> PrimeraDeCadaGrupo(ClaimsPrincipal user) =>
        Grupos.Where(g => g.Clave != "inicio")
            .Select(g => g.Secciones.FirstOrDefault(s => s.Permitida(user)))
            .OfType<Seccion>();

    /// <summary>
    /// Adónde lleva la entrada «Configuración» del menú: Inicio si el usuario ve secciones de dos grupos o más, la primera sección
    /// de su único grupo si ve uno solo, y null si no puede abrir ninguna (la entrada no se muestra).
    /// </summary>
    public static DestinoNav? Entrada(ClaimsPrincipal user)
    {
        var grupos = PrimeraDeCadaGrupo(user).Take(2).ToList();
        return grupos.Count switch
        {
            0 => null,
            1 => grupos[0].Destino,
            _ => DestinoInicio
        };
    }

    /// <summary>true si la entrada lleva a Inicio (el usuario ve secciones de dos grupos o más).</summary>
    public static bool LlevaAInicio(ClaimsPrincipal user) => Entrada(user) == DestinoInicio;

    /// <summary>Los grupos con las secciones que el usuario puede abrir, para la página de inicio. Sin grupos vacíos.</summary>
    public static IReadOnlyList<(string Clave, string Titulo, string Icono, IReadOnlyList<PestanaVisible> Secciones)> Mapa(ClaimsPrincipal user) =>
        Grupos.Where(g => g.Clave != "inicio")
            .Select(g => (g.Clave, g.Titulo, g.Icono,
                Secciones: (IReadOnlyList<PestanaVisible>)g.Secciones.Where(s => s.Permitida(user))
                    .Select(s => new PestanaVisible(s.Clave, s.Titulo, g.Icono, s.Destino, false)).ToList()))
            .Where(g => g.Secciones.Count > 0)
            .ToList();

    private static bool Es(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static bool Coincide(DestinoNav destino, string? controlador, string? accion) =>
        Es(destino.Controlador, controlador) && Es(destino.Accion, string.IsNullOrEmpty(accion) ? "Index" : accion);

    /// <summary>true si la pantalla es Inicio de Configuración o una de sus secciones (una pantalla principal: «‹ Volver a …» solo
    /// si se llegó desde otra, STANDARD §4).</summary>
    public static bool EsSeccion(string? controlador, string? accion) =>
        Grupos.SelectMany(g => g.Secciones).Any(s => Coincide(s.Destino, controlador, accion));

    /// <summary>
    /// La sección de la que depende una pantalla secundaria de Configuración (editar una plantilla de Documentos, una corrección
    /// de Calidad de datos): la primera sección del mismo controlador que el usuario puede abrir, o Inicio. null si el controlador
    /// no es de Configuración.
    /// </summary>
    public static (DestinoNav Destino, string Titulo)? Madre(ClaimsPrincipal user, string? controlador)
    {
        // Primero la sección que abre el Index del controlador (Documentos antes que Datos de la empresa, los dos de DocumentosConfig).
        var secciones = Grupos.Where(g => g.Clave != "inicio").SelectMany(g => g.Secciones)
            .Where(s => Es(s.Destino.Controlador, controlador))
            .OrderBy(s => Es(s.Destino.Accion, "Index") ? 0 : 1)
            .ToList();
        if (secciones.Count == 0)
            return null;
        if (secciones.FirstOrDefault(s => s.Permitida(user)) is { } seccion)
            return (seccion.Destino, seccion.Titulo);
        return Entrada(user) is { } entrada ? (entrada, "Configuración") : null;
    }

    /// <summary>El nombre de la sección que abre la pantalla indicada (para «Volver a …»); null si no es una sección.</summary>
    public static string? TituloDe(string? controlador, string? accion) =>
        Grupos.SelectMany(g => g.Secciones).FirstOrDefault(s => Coincide(s.Destino, controlador, accion)) is { } s
            ? (s.Clave == Inicio ? "Configuración" : s.Titulo)
            : null;

    /// <summary>
    /// Barra de la sección indicada; null si la sección no existe o si el usuario solo tendría una opción. Un nivel con una
    /// única opción tampoco se muestra.
    /// </summary>
    public static BarraModulo? Barra(ClaimsPrincipal user, string? seccion)
    {
        var actual = Grupos.FirstOrDefault(g => g.Secciones.Any(s => s.Clave == seccion));
        if (actual is null)
            return null;

        var grupos = new List<PestanaVisible>();
        foreach (var grupo in Grupos)
        {
            if (grupo.Secciones.FirstOrDefault(s => s.Permitida(user)) is { } primera)
                grupos.Add(new PestanaVisible(grupo.Clave, grupo.Titulo, grupo.Icono, primera.Destino, grupo == actual));
        }

        var secciones = actual.Secciones.Where(s => s.Permitida(user))
            .Select(s => new PestanaVisible(s.Clave, s.Titulo, actual.Icono, s.Destino, s.Clave == seccion))
            .ToList();

        if (grupos.Count < 2 && secciones.Count < 2)
            return null;

        return new BarraModulo("configuracion", "Configuración", grupos.Count < 2 ? [] : grupos, secciones.Count < 2 ? [] : secciones);
    }
}
