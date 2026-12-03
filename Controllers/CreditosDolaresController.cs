using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Models.Constants;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// Fase 4.5 (C-15): habilitación de los créditos en dólares (global y por plan). Ver el estado exige el permiso de configurar créditos; cambiarlo, el rol
    /// SuperAdmin (verificado también por el servicio) y un motivo, que queda auditado. Fuera del laboratorio la compuerta sigue cerrada por código.
    /// </summary>
    [Authorize]
    [PermisoRequerido(Modulo = "creditos", Accion = "configure")]
    [Route("Configuracion/CreditosDolares")]
    public class CreditosDolaresController(IHabilitacionCreditosDolares habilitacion) : Controller
    {
        [HttpGet("")]
        public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
            View("Index_tw", await habilitacion.ObtenerEstadoAsync(cancellationToken));

        [HttpPost("Global")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.SuperAdmin)]
        public Task<IActionResult> Global(bool habilitar, string? motivo, CancellationToken cancellationToken) =>
            EjecutarAsync(() => habilitacion.CambiarGlobalAsync(habilitar, motivo ?? string.Empty, cancellationToken),
                habilitar ? "Créditos en dólares habilitados para otorgar." : "Créditos en dólares deshabilitados para otorgar: los ya otorgados se siguen cobrando.");

        [HttpPost("Plan/{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.SuperAdmin)]
        public Task<IActionResult> Plan(int id, bool permiteDolares, string? motivo, CancellationToken cancellationToken) =>
            EjecutarAsync(() => habilitacion.CambiarPlanAsync(id, permiteDolares, motivo ?? string.Empty, cancellationToken),
                permiteDolares ? "El plan ahora admite créditos en dólares." : "El plan ya no admite créditos en dólares nuevos.");

        private async Task<IActionResult> EjecutarAsync(Func<Task> cambio, string exito)
        {
            try
            {
                await cambio();
                TempData["Success"] = exito;
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException or InvalidOperationException)
            {
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
