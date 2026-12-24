using System.Security.Claims;

namespace TheBuryProject.Helpers;

/// <summary>
/// Única definición de la navegación de Configuración: cuatro grupos y sus secciones, que dibuja la barra de módulo canónica
/// (<c>Shared/_ModuloTabs</c>). Como <see cref="NavegacionModulos"/>, solo decide qué se MUESTRA con los permisos que ya exige
/// cada controller; la autorización real sigue en el servidor. Un grupo aparece si el usuario ve al menos una de sus secciones,
/// y su enlace abre la primera permitida.
/// </summary>
public static class NavegacionConfiguracion
{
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
    public const string Cliente = "cliente";
    public const string Prefijos = "prefijos";
    public const string Documentos = "documentos";
    public const string CalidadDatos = "calidad-datos";

    private sealed record Seccion(string Clave, string Titulo, DestinoNav Destino, Func<ClaimsPrincipal, bool> Permitida);

    private sealed record Grupo(string Clave, string Titulo, string Icono, Seccion[] Secciones);

    private static bool Configura(ClaimsPrincipal u) => u.TienePermiso("configuracion", "view");

    private static bool VeMoneda(ClaimsPrincipal u) => u.TienePermiso("moneda", "view");

    private static readonly Grupo[] Grupos =
    [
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
            new(Cliente, "Datos de cliente", new("ConfiguracionCliente"), Configura),
            new(Prefijos, "Prefijos", new("PrefijosNumeracion"), Configura),
            new(Documentos, "Documentos", new("DocumentosConfig"),
                u => u.TieneCualquierPermiso(("documentos", "managetemplates"), ("documentos", "managerules"), ("documentos", "managetypes"))),
            new(CalidadDatos, "Calidad de datos", new("CalidadDatos"), u => u.TienePermiso("calidaddatos", "view"))
        ])
    ];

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
