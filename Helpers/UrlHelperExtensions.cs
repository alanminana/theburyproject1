using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace TheBuryProject.Helpers
{
    public static class UrlHelperExtensions
    {
        public static string? GetSafeReturnUrl(this IUrlHelper url, string? returnUrl)
            => !string.IsNullOrWhiteSpace(returnUrl) && url.IsLocalUrl(returnUrl) ? returnUrl : null;

        /// <summary>
        /// «Volver a Inventario» en una pantalla vecina (Calidad de datos, Precios en dólares): la dirección de Inventario de la
        /// que vino el usuario (parámetro <c>volverA</c>), solo si es local y de un controlador del módulo; si no, null.
        /// Una ruta con segmentos <c>.</c> o <c>..</c> (también codificados, <c>%2e%2e</c>) se rechaza: el navegador la normaliza
        /// y <c>/Catalogo/../Usuario</c> terminaría fuera de Inventario.
        /// </summary>
        public static string? VolverAInventario(this IUrlHelper url, string? volverA)
        {
            var segura = url.GetSafeReturnUrl(volverA);
            if (segura is null)
                return null;
            var segmentos = Uri.UnescapeDataString(segura.Split('?', '#')[0]).Split('/', '\\');
            if (segmentos.Any(s => s is "." or ".."))
                return null;
            var controlador = segmentos.Length > 1 ? segmentos[1] : string.Empty;
            return NavegacionModulos.PerteneceA("inventario", controlador) ? segura : null;
        }

        /// <summary>La dirección de la pantalla actual sin <c>parcial</c>: la que se vuelve a abrir entera.</summary>
        public static string DireccionActual(this HttpRequest request) =>
            request.Path + QueryString.Create(request.Query.Where(q => !string.Equals(q.Key, "parcial", StringComparison.OrdinalIgnoreCase)));

        /// <summary>
        /// Redirige a returnUrl (si es local) o a la acción Index del controller.
        /// </summary>
        public static IActionResult RedirectToReturnUrlOrIndex(this Controller controller, string? returnUrl)
        {
            var safeUrl = controller.Url.GetSafeReturnUrl(returnUrl);
            return safeUrl != null ? controller.LocalRedirect(safeUrl) : controller.RedirectToAction("Index");
        }
    }
}
