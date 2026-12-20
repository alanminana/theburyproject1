using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.ViewComponents
{
    /// <summary>
    /// Tarjeta de cotizaciones del Dashboard y de la configuración y, con <c>encabezado: true</c>, el resumen compacto del encabezado global
    /// (tanda de permisos de dólares, L3). Solo lee la base, nunca consulta al proveedor; el encabezado además lee de un caché corto que
    /// <see cref="DolarCotizacionService"/> descarta en cada escritura.
    /// </summary>
    public class DolarCotizacionViewComponent : ViewComponent
    {
        private readonly IDolarCotizacionService _dolar;
        private readonly ILogger<DolarCotizacionViewComponent> _logger;
        private readonly IMemoryCache? _cache;

        public DolarCotizacionViewComponent(IDolarCotizacionService dolar, ILogger<DolarCotizacionViewComponent> logger, IMemoryCache? cache = null)
        {
            _dolar = dolar;
            _logger = logger;
            _cache = cache;
        }

        public async Task<IViewComponentResult> InvokeAsync(bool mostrarEnlace = true, EstadoDolar? estado = null, bool encabezado = false)
        {
            ViewData["MostrarEnlaceMoneda"] = mostrarEnlace;
            if (encabezado)
                return await EncabezadoAsync();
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

        private async Task<IViewComponentResult> EncabezadoAsync()
        {
            try
            {
                if (_cache?.Get<CotizacionesEncabezado>(CotizacionesEncabezado.ClaveCache) is not { } resumen)
                {
                    resumen = CotizacionesEncabezado.Desde(await _dolar.ObtenerEstadoAsync(HttpContext.RequestAborted));
                    _cache?.Set(CotizacionesEncabezado.ClaveCache, resumen, CotizacionesEncabezado.Duracion);
                }
                return View("Encabezado", resumen);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // El encabezado está en todas las pantallas: un problema con las cotizaciones no puede romperlo.
                _logger.LogError(ex, "No se pudieron cargar las cotizaciones del encabezado");
                return Content(string.Empty);
            }
        }
    }
}
