using Microsoft.AspNetCore.Mvc;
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
                return contexto.Disponible ? View(contexto) : Content(string.Empty);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Un problema con la preferencia o la cotización no puede romper el encabezado: se muestra en pesos.
                logger.LogError(ex, "No se pudo cargar la moneda de visualización");
                return Content(string.Empty);
            }
        }
    }
}
