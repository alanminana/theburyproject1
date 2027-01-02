using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace TheBuryProject.Helpers
{
    /// <summary>El enlace «‹ Volver a …» (parcial <c>Shared/_VolverAlLugar</c>): la dirección, ya validada, y su texto.</summary>
    public sealed record VolverAlLugar(string Url, string Texto = "Volver");

    /// <summary>
    /// Volver al mismo lugar (S-11 de Proveedores). Lo que se abre o se envía desde un listado, una ficha o una orden lleva la
    /// dirección de origen en <c>returnUrl</c>, con su búsqueda, sus filtros y su página (<see cref="UrlHelperExtensions.DireccionActual"/>).
    /// «Cancelar», «‹ Volver a …» y el destino después de guardar la usan solo si es local
    /// (<see cref="UrlHelperExtensions.GetSafeReturnUrl"/>); si no, van adonde iban antes.
    /// Desde el 2027-01-02 toda pantalla dibuja «‹ Volver a …» con <c>Shared/_Volver</c>, en el mismo lugar (arriba a la izquierda,
    /// antes del título), y <see cref="Resolver"/> decide adónde lleva (STANDARD §4).
    /// </summary>
    public static class VueltaAlLugar
    {
        /// <summary>El nombre del parámetro con la dirección de origen.</summary>
        public const string Parametro = "returnUrl";

        /// <summary><c>ViewData["Volver"]</c>: un <see cref="VolverAlLugar"/> que la pantalla arma porque sabe más (el número de la
        /// orden, el origen de Abrir caja). Gana sobre todo lo demás.</summary>
        public const string ClaveVista = "Volver";

        /// <summary><c>ViewData["SinVolver"] = true</c>: la pantalla no lleva «Volver» (un paso que ya tiene su propio «Cancelar»
        /// con la misma dirección). Usarlo solo con una razón escrita en la vista.</summary>
        public const string ClaveSin = "SinVolver";

        // El texto de «‹ Volver a …» según la pantalla de destino (controlador/acción). Lo que no está acá se nombra con la pestaña
        // del módulo o la sección de Configuración que la abre («Volver a Créditos», «Volver a Medios de pago»).
        private static readonly Dictionary<string, string> Textos = new(StringComparer.OrdinalIgnoreCase)
        {
            ["proveedor/index"] = "Volver a Proveedores",
            ["proveedor/details"] = "Volver al proveedor",
            ["ordencompra/index"] = "Volver a las órdenes de compra",
            ["ordencompra/details"] = "Volver a la orden",
            ["cuentaporpagar/index"] = "Volver a Facturas",
            ["cuentaporpagar/estadocuenta"] = "Volver a la cuenta corriente",
            ["cuentaporpagar/detalle"] = "Volver al comprobante",
            ["cuentaporpagar/pago"] = "Volver al pago",
            ["cuentaporpagar/anticipo"] = "Volver al anticipo",
            ["cuentaporpagar/antiguedad"] = "Volver a Por proveedor",
            ["tesoreria/index"] = "Volver a Pagos hechos",
            ["cliente/details"] = "Volver al cliente",
            ["venta/details"] = "Volver a la venta",
            ["credito/details"] = "Volver al crédito",
            ["credito/cuotasvencidas"] = "Volver a Cuotas vencidas",
            ["documentocliente/index"] = "Volver a Documentación",
            ["documentocliente/details"] = "Volver al documento",
            ["cotizacion/detalles"] = "Volver a la cotización",
            ["devolucion/detalles"] = "Volver a la devolución",
            ["devolucion/notascredito"] = "Volver a Notas de crédito",
            ["ticket/details"] = "Volver al ticket",
            ["mora/index"] = "Volver a Cobranza y mora",
            ["mora/clientesmora"] = "Volver a Clientes en mora",
            ["mora/alertas"] = "Volver a las alertas de mora",
            ["mora/logs"] = "Volver al registro de procesos",
            ["catalogo/index"] = "Volver a Inventario",
            ["alertastock/index"] = "Volver a las alertas de stock",
            ["movimientostock/index"] = "Volver a Movimientos",
            ["listaprecio/index"] = "Volver a Listas de precios",
            ["cambiosprecios/index"] = "Volver a Cambios por lotes",
            ["configuracion/index"] = "Volver a Configuración",
            ["seguridad/index"] = "Volver a Seguridad",
            ["seguridad/index?tab=usuarios"] = "Volver a Usuarios",
            ["seguridad/index?tab=roles"] = "Volver a Roles",
            ["seguridad/roldetails"] = "Volver al rol",
            ["usuarios/details"] = "Volver al usuario",
            ["catalogo/index?tab=alertas"] = "Volver a Alertas",
            ["catalogo/index?tab=movimientos"] = "Volver a Movimientos",
            ["catalogo/index?tab=categorias"] = "Volver a Categorías",
            ["catalogo/index?tab=marcas"] = "Volver a Marcas",
            ["ticket/index"] = "Volver a Tickets",
            ["ayuda/index"] = "Volver al centro de ayuda",
            ["home/index"] = "Volver al inicio",
            ["dashboard/index"] = "Volver al inicio",
        };

        /// <summary>
        /// El enlace de vuelta a <paramref name="returnUrl"/>, o null si no vino o no es local. <paramref name="texto"/> reemplaza al
        /// texto por destino cuando la pantalla sabe más («Volver a la orden OC-2026-0903»).
        /// </summary>
        public static VolverAlLugar? Vuelta(this IUrlHelper url, string? returnUrl, string? texto = null) =>
            url.GetSafeReturnUrl(returnUrl) is { } segura ? new VolverAlLugar(segura, texto ?? Texto(segura)) : null;

        /// <summary>Después de una acción: a <paramref name="returnUrl"/> si es local; si no, a <paramref name="siNo"/>.</summary>
        public static IActionResult VolverO(this Controller controller, string? returnUrl, IActionResult siNo) =>
            controller.Url.GetSafeReturnUrl(returnUrl) is { } segura ? controller.LocalRedirect(segura) : siNo;

        /// <summary>«Volver a …» según la pantalla de destino; «Volver» si no es una pantalla conocida.</summary>
        public static string Texto(string url)
        {
            var ruta = (url ?? string.Empty).Split('?', '#')[0];
            var segmentos = ruta.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segmentos.Length == 0)
                return "Volver";
            var accion = segmentos.Length > 1 ? segmentos[1] : "Index";
            // Una pantalla con pestañas por ?tab= (Seguridad, Inventario) se nombra por la pestaña, si está en el catálogo.
            if (Pestana(url ?? string.Empty) is { } tab && Textos.TryGetValue($"{segmentos[0]}/{accion}?tab={tab}", out var porPestana))
                return porPestana;
            if (Textos.TryGetValue($"{segmentos[0]}/{accion}", out var texto))
                return texto;
            var titulo = NavegacionModulos.TituloDe(segmentos[0], accion) ?? NavegacionConfiguracion.TituloDe(segmentos[0], accion);
            return titulo is null ? "Volver" : $"Volver a {titulo}";
        }

        private static string? Pestana(string url)
        {
            var inicio = url.IndexOf('?');
            if (inicio < 0)
                return null;
            var consulta = url[(inicio + 1)..].Split('#')[0];
            foreach (var par in consulta.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var igual = par.IndexOf('=');
                if (igual > 0 && par[..igual].Equals("tab", StringComparison.OrdinalIgnoreCase))
                    return Uri.UnescapeDataString(par[(igual + 1)..]).ToLowerInvariant();
            }
            return null;
        }

        /// <summary>
        /// Adónde lleva «‹ Volver a …» en la pantalla que se está dibujando (parcial <c>Shared/_Volver</c>), en este orden:
        /// <list type="number">
        /// <item><c>ViewData["Volver"]</c>, si la pantalla lo armó; <c>ViewData["SinVolver"]</c> lo quita;</item>
        /// <item>la dirección de origen (<c>returnUrl</c> de ViewData, de la dirección o del formulario enviado), solo si es local y no
        /// es la pantalla misma;</item>
        /// <item>en una pantalla principal (menú, pestaña o sección de Configuración), nada: se llegó desde el menú;</item>
        /// <item>en el resto, la pantalla principal de la que depende (<see cref="Madre"/>).</item>
        /// </list>
        /// </summary>
        public static VolverAlLugar? Resolver(this IUrlHelper url, ViewContext contexto)
        {
            var datos = contexto.ViewData;
            if (datos[ClaveSin] is true)
                return null;
            if (datos[ClaveVista] is VolverAlLugar explicita)
                return explicita;

            var request = contexto.HttpContext.Request;
            var origen = datos[Parametro] as string;
            if (string.IsNullOrEmpty(origen))
                origen = request.Query[Parametro].FirstOrDefault();
            if (string.IsNullOrEmpty(origen) && request.HasFormContentType)
                origen = request.Form[Parametro].FirstOrDefault();
            if (url.GetSafeReturnUrl(origen) is { } segura && !EsLaMisma(segura, request.DireccionActual()))
                return new VolverAlLugar(segura, Texto(segura));

            var controlador = contexto.RouteData.Values["controller"] as string;
            var accion = contexto.RouteData.Values["action"] as string;
            if (NavegacionModulos.EsPantallaPrincipal(controlador, accion) || NavegacionConfiguracion.EsSeccion(controlador, accion))
                return null;

            return Madre(url, contexto.HttpContext.User, controlador);
        }

        /// <summary>
        /// La pantalla principal de la que depende una pantalla del controlador indicado: la pestaña de su módulo, la sección de
        /// Configuración o, fuera de ellos, la pantalla propia (Cajas para los dólares de caja, Seguridad para los usuarios). Solo la
        /// que el usuario puede ver; null si no hay ninguna.
        /// </summary>
        public static VolverAlLugar? Madre(IUrlHelper url, ClaimsPrincipal user, string? controlador)
        {
            var madre = NavegacionModulos.Madre(user, controlador) ?? NavegacionConfiguracion.Madre(user, controlador);
            if (madre is { } m)
            {
                var destino = url.Action(m.Destino.Accion, m.Destino.Controlador, m.Destino.Tab is null ? null : new { tab = m.Destino.Tab });
                return destino is null ? null : new VolverAlLugar(destino, $"Volver a {m.Titulo}");
            }

            (string Controlador, string Texto, bool Permitida)? propia = controlador?.ToLowerInvariant() switch
            {
                "cajadolares" => ("Caja", "Volver a Cajas", user.TienePermiso("caja", "view")),
                "seguridad" or "usuarios" => ("Seguridad", "Volver a Seguridad", true),
                "ticket" => ("Ticket", "Volver a Tickets", true),
                "ayuda" => ("Ayuda", "Volver al centro de ayuda", true),
                _ => null
            };
            if (propia is not { Permitida: true } p)
                return null;
            return url.Action("Index", p.Controlador) is { } direccion ? new VolverAlLugar(direccion, p.Texto) : null;
        }

        private static bool EsLaMisma(string a, string b) =>
            string.Equals(a.TrimEnd('/'), b.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
    }
}
