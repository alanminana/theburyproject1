using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Helpers;

/// <summary>Adónde se va a arreglar una falta de configuración y quién puede hacerlo.</summary>
/// <param name="Destino">Pantalla de Configuración.</param>
/// <param name="Fragmento">Sección de esa pantalla (ancla), si corresponde.</param>
/// <param name="Rotulo">Texto del enlace junto al rechazo («Configurar el recargo general»).</param>
/// <param name="PuedeArreglar">Los permisos que exige la pantalla de destino para cambiarlo: el de entrar y el de guardar.</param>
public sealed record DestinoConfiguracion(DestinoNav Destino, string? Fragmento, string Rotulo, Func<ClaimsPrincipal, bool> PuedeArreglar);

/// <summary>«Configurar…» ya resuelto para un usuario: el texto y la dirección (con la vuelta, si se pidió).</summary>
public sealed record EnlaceConfigurar(FaltaConfiguracion Falta, string Texto, string Url);

/// <summary>Modelo de <c>Shared/_ConfigurarFaltante</c>: qué falta y, si no es la pantalla actual, adónde se vuelve.</summary>
public sealed record ConfigurarFaltante(FaltaConfiguracion Falta, string? VolverA = null);

/// <summary>
/// Catálogo único de las faltas de configuración (B-9): destino, ancla, rótulo y permiso de escritura de cada una. Lo usan la página de
/// inicio de Configuración (lo que falta) y los rechazos de ventas, crédito, contrato, caja y cotización («Configurar…» junto al mensaje).
/// Solo presentación: el enlace aparece únicamente si el usuario puede guardar en el destino; la autorización real sigue en el servidor.
/// La vuelta se arma con <see cref="UrlHelperExtensions.GetSafeReturnUrl"/>: solo una dirección local.
/// </summary>
public static class DestinosConfiguracion
{
    /// <summary>TempData con lo que falta configurar para el <c>TempData["Error"]</c> de la misma respuesta (lo dibuja _ConfigurarFaltante).</summary>
    public const string ClaveTempData = "ErrorConfigurar";

    private const string ClaveError = "Error";

    private static bool Puede(ClaimsPrincipal u, params (string Modulo, string Accion)[] permisos) => u.TieneTodosLosPermisos(permisos);

    private static readonly DestinoNav CreditoPersonal = new("ConfiguracionPago", "CreditoPersonal");

    // ConfiguracionPago y ConfiguracionContratoCredito exigen configuracion.view para entrar; cada guardado, su permiso de escritura.
    private static readonly IReadOnlyDictionary<FaltaConfiguracion, DestinoConfiguracion> Catalogo = new Dictionary<FaltaConfiguracion, DestinoConfiguracion>
    {
        [FaltaConfiguracion.RecargoGeneral] = new(CreditoPersonal, "recargo-general", "Configurar el recargo general",
            u => Puede(u, ("configuracion", "view"), ("configuracion", "update"))),
        [FaltaConfiguracion.PlanesCreditoPersonal] = new(CreditoPersonal, "s2", "Configurar los planes de cuotas",
            u => Puede(u, ("configuracion", "view"), ("configuracion", "update"))),
        [FaltaConfiguracion.PlantillaContrato] = new(new("ConfiguracionContratoCredito"), null, "Configurar la plantilla del contrato",
            u => Puede(u, ("configuracion", "view"), ("configuracion", "update"))),
        // La sección del recargo por atraso se ve con viewpunitorio y se guarda con managepunitorio (los dos, como su POST).
        [FaltaConfiguracion.RecargoAtraso] = new(CreditoPersonal, "s7", "Configurar el recargo por atraso",
            u => Puede(u, ("configuracion", "view"), ("configuracion", "viewpunitorio"), ("configuracion", "managepunitorio"))),
        [FaltaConfiguracion.CotizacionDolar] = new(new("ConfiguracionMoneda", "Index", "hoy"), null, "Configurar el dólar de hoy",
            u => Puede(u, ("moneda", "view"), ("moneda", "updaterate"))),
        [FaltaConfiguracion.CreditosDolares] = new(CreditoPersonal, "s8", "Configurar los créditos en dólares",
            u => Puede(u, ("configuracion", "view"), ("configuracion", "update"))),
        [FaltaConfiguracion.DatosEmpresa] = new(new("DocumentosConfig", "Empresa"), null, "Configurar los datos de la empresa",
            u => Puede(u, ("documentos", "managetemplates")))
    };

    public static DestinoConfiguracion De(FaltaConfiguracion falta) => Catalogo[falta];

    public static bool PuedeArreglar(ClaimsPrincipal user, FaltaConfiguracion falta) => De(falta).PuedeArreglar(user);

    /// <summary>
    /// «Configurar…» para <paramref name="user"/>, o null si no tiene el permiso de escritura del destino (el rechazo queda como siempre).
    /// <paramref name="volverA"/> viaja como <c>returnUrl</c> solo si es una dirección local.
    /// </summary>
    public static EnlaceConfigurar? Enlace(IUrlHelper url, ClaimsPrincipal user, FaltaConfiguracion falta, string? volverA = null)
    {
        var destino = De(falta);
        if (!destino.PuedeArreglar(user))
            return null;

        var valores = new RouteValueDictionary();
        if (destino.Destino.Tab is { } tab)
            valores["tab"] = tab;
        if (url.GetSafeReturnUrl(volverA) is { } vuelta)
            valores["returnUrl"] = vuelta;

        var direccion = url.Action(destino.Destino.Accion, destino.Destino.Controlador, valores, null, null, destino.Fragmento);
        return direccion is null ? null : new EnlaceConfigurar(falta, destino.Rotulo, direccion);
    }

    /// <summary>
    /// «Configurar…» para una respuesta JSON (<c>configurar = { texto, url }</c>), o null sin falta o sin permiso. Sin vuelta: el navegador
    /// le suma la dirección de la pantalla en la que está (<c>TheBury.enlaceConfigurar</c>, js/configurar-faltante.js).
    /// </summary>
    public static object? ParaJson(ControllerBase controller, FaltaConfiguracion? falta)
    {
        // El permiso antes que la dirección: sin falta o sin permiso no se arma nada (ni se pide el IUrlHelper).
        if (falta is not { } f || controller.User is not { } user || !PuedeArreglar(user, f))
            return null;
        return controller.Url is { } url && Enlace(url, user, f) is { } enlace
            ? new { texto = enlace.Texto, url = enlace.Url }
            : null;
    }

    /// <summary>
    /// Anota en TempData lo que falta configurar para el <c>TempData["Error"]</c> ya cargado (null borra la nota). Queda atado a ese
    /// mensaje: si otra pantalla consume el error sin dibujar el enlace, la nota no aparece junto a un error distinto más adelante.
    /// </summary>
    public static void Anotar(ITempDataDictionary? tempData, FaltaConfiguracion? falta)
    {
        if (tempData is null)
            return;
        if (falta is { } f && tempData.Peek(ClaveError) is string mensaje)
            tempData[ClaveTempData] = $"{f}|{mensaje}";
        else
            tempData.Remove(ClaveTempData);
    }

    /// <inheritdoc cref="Anotar(ITempDataDictionary, FaltaConfiguracion?)"/>
    public static void Anotar(ITempDataDictionary? tempData, Exception ex) =>
        Anotar(tempData, Services.Exceptions.ConfiguracionFaltanteException.De(ex));

    /// <summary>Lo que falta configurar para <paramref name="mensajeMostrado"/> (el <c>TempData["Error"]</c> que dibuja la vista), o null.</summary>
    public static FaltaConfiguracion? Leer(ITempDataDictionary tempData, string? mensajeMostrado)
    {
        if (tempData[ClaveTempData] is not string nota || mensajeMostrado is null)
            return null;
        var corte = nota.IndexOf('|');
        return corte > 0 && nota.AsSpan(corte + 1).SequenceEqual(mensajeMostrado)
            && Enum.TryParse<FaltaConfiguracion>(nota[..corte], out var falta) && Enum.IsDefined(falta)
            ? falta
            : null;
    }

    /// <summary>
    /// Lo mismo para un rechazo que vuelve a dibujar el formulario (error en ModelState, sin redirección): se guarda en ViewData de este
    /// pedido y lo lee el aviso de errores de la vista.
    /// </summary>
    public static void Anotar(ViewDataDictionary viewData, Exception ex) =>
        viewData[ClaveTempData] = Services.Exceptions.ConfiguracionFaltanteException.De(ex);

    /// <inheritdoc cref="Anotar(ViewDataDictionary, Exception)"/>
    public static void Anotar(ViewDataDictionary viewData, FaltaConfiguracion? falta) => viewData[ClaveTempData] = falta;

    public static FaltaConfiguracion? Leer(ViewDataDictionary viewData) => viewData[ClaveTempData] as FaltaConfiguracion?;
}
