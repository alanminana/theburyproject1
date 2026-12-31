using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Helpers;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// Configuración → Inicio: qué falta configurar y todas las secciones que el usuario puede abrir. Se entra con el permiso de
    /// cualquier sección (cada sección sigue exigiendo el suyo). Con una sola sección lleva directo a ella; sin ninguna, acceso
    /// denegado. Solo lectura.
    /// </summary>
    [Authorize]
    public class ConfiguracionController : Controller
    {
        private readonly IConfiguracionResumenService _resumen;

        public ConfiguracionController(IConfiguracionResumenService resumen) => _resumen = resumen;

        [HttpGet]
        public async Task<IActionResult> Index(CancellationToken cancellationToken = default)
        {
            var entrada = NavegacionConfiguracion.Entrada(User);
            if (entrada is null)
                return Forbid();
            if (entrada.Controlador != "Configuracion")
                return RedirectToAction(entrada.Accion, entrada.Controlador, entrada.Tab is null ? null : new { tab = entrada.Tab });

            var resumen = await _resumen.ResumirAsync(ConfiguracionInicioUi.Pedido(User), cancellationToken);
            return View(ConfiguracionInicioUi.Armar(User, resumen));
        }
    }
}
