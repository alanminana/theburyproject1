using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Controllers;

/// <summary>
/// Fase 4.8: selector global de moneda de VISUALIZACIÓN (encabezado de todas las pantallas). Es una preferencia personal de
/// cada usuario: no requiere permiso granular y no cambia ningún importe, operación ni moneda cobrada.
/// </summary>
[Authorize]
public class MonedaVisualizacionController(IMonedaVisualizacion visualizacion) : Controller
{
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cambiar(CodigoMoneda moneda, string? returnUrl, CancellationToken cancellationToken)
    {
        var usuarioId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(usuarioId) || !Enum.IsDefined(moneda))
            return BadRequest();

        if (!await visualizacion.GuardarAsync(usuarioId, moneda, cancellationToken))
            TempData["Error"] = "La visualización en dólares no está disponible en esta instalación.";

        return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Index", "Home");
    }
}
