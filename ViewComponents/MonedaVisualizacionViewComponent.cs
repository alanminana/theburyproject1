using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.ViewComponents
{
    /// <summary>Fase 4.8: selector ARS/USD del encabezado y configuración de la capa de visualización (moneda-visualizacion.js).</summary>
    public class MonedaVisualizacionViewComponent(IMonedaVisualizacion visualizacion, ILogger<MonedaVisualizacionViewComponent> logger) : ViewComponent
    {
        public async Task<IViewComponentResult> InvokeAsync(bool enMenu = false)
        {
            try
            {
                var contexto = await visualizacion.ObtenerAsync(HttpContext.RequestAborted);
                // En pantallas chicas el selector va en el menú de usuario, para no tapar el título de la página.
                ViewData["MonedaVisEnMenu"] = enMenu;
                ViewData["MonedaVisVolver"] = Volver(HttpContext.Request, Url);
                return contexto.Disponible ? View(contexto) : Content(string.Empty);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Un problema con la preferencia o la cotización no puede romper el encabezado: se muestra en pesos.
                logger.LogError(ex, "No se pudo cargar la moneda de visualización");
                return Content(string.Empty);
            }
        }

        /// <summary>
        /// Adónde vuelve el selector: la misma pantalla con su consulta (conserva filtros y paginado), sin repetir un returnUrl externo que haya
        /// llegado en la consulta. El controlador igual solo redirige a direcciones locales; esto evita además reflejar la dirección externa en la página.
        /// </summary>
        internal static string Volver(HttpRequest request, Microsoft.AspNetCore.Mvc.IUrlHelper url)
        {
            var consulta = new QueryBuilder();
            foreach (var (clave, valores) in QueryHelpers.ParseQuery(request.QueryString.Value))
                foreach (var valor in valores)
                    if (valor is not null && (!clave.Equals("returnUrl", StringComparison.OrdinalIgnoreCase) || url.IsLocalUrl(valor)))
                        consulta.Add(clave, valor);
            return request.Path + consulta.ToQueryString();
        }
    }
}
