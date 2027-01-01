using Microsoft.AspNetCore.Mvc;

namespace TheBuryProject.Helpers
{
    /// <summary>El enlace «‹ Volver a …» (parcial <c>Shared/_VolverAlLugar</c>): la dirección, ya validada, y su texto.</summary>
    public sealed record VolverAlLugar(string Url, string Texto = "Volver");

    /// <summary>
    /// Volver al mismo lugar (S-11 de Proveedores). Lo que se abre o se envía desde un listado, una ficha o una orden lleva la
    /// dirección de origen en <c>returnUrl</c>, con su búsqueda, sus filtros y su página (<see cref="UrlHelperExtensions.DireccionActual"/>).
    /// «Cancelar», «‹ Volver a …» y el destino después de guardar la usan solo si es local
    /// (<see cref="UrlHelperExtensions.GetSafeReturnUrl"/>); si no, van adonde iban antes.
    /// </summary>
    public static class VueltaAlLugar
    {
        /// <summary>El nombre del parámetro con la dirección de origen.</summary>
        public const string Parametro = "returnUrl";

        // El texto de «‹ Volver a …» según la pantalla de destino (controlador/acción).
        private static readonly Dictionary<string, string> Textos = new(StringComparer.OrdinalIgnoreCase)
        {
            ["proveedor/index"] = "Volver a Proveedores",
            ["proveedor/details"] = "Volver al proveedor",
            ["ordencompra/index"] = "Volver a las órdenes de compra",
            ["ordencompra/details"] = "Volver a la orden",
            ["cuentaporpagar/index"] = "Volver a Cuentas por pagar",
            ["cuentaporpagar/estadocuenta"] = "Volver a la cuenta corriente",
            ["cuentaporpagar/detalle"] = "Volver al comprobante",
            ["cuentaporpagar/pago"] = "Volver al pago",
            ["cuentaporpagar/anticipo"] = "Volver al anticipo",
            ["cuentaporpagar/antiguedad"] = "Volver a la antigüedad de deuda",
            ["tesoreria/index"] = "Volver a Tesorería",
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
            return Textos.TryGetValue($"{segmentos[0]}/{accion}", out var texto) ? texto : "Volver";
        }
    }
}
