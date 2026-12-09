using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.ViewComponents
{
    /// <summary>Tarjeta de cotizaciones del Dashboard y de la configuración. Solo lee la base: nunca consulta al proveedor.</summary>
    public class DolarCotizacionViewComponent : ViewComponent
    {
        private readonly IDolarCotizacionService _dolar;
        private readonly ILogger<DolarCotizacionViewComponent> _logger;

        public DolarCotizacionViewComponent(IDolarCotizacionService dolar, ILogger<DolarCotizacionViewComponent> logger)
        {
            _dolar = dolar;
            _logger = logger;
        }

        public async Task<IViewComponentResult> InvokeAsync(bool mostrarEnlace = true, EstadoDolar? estado = null)
        {
            ViewData["MostrarEnlaceMoneda"] = mostrarEnlace;
            try
            {
                return View(estado ?? await _dolar.ObtenerEstadoAsync(HttpContext.RequestAborted));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Un problema con las cotizaciones no puede romper el Dashboard.
                _logger.LogError(ex, "No se pudo cargar la tarjeta de cotizaciones");
                return View((EstadoDolar?)null);
            }
        }
    }
}
