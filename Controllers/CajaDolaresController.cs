using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Models.Constants;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// Fase 4.8: movimientos manuales de DÓLARES BILLETE de una apertura (depósito, extracción, gasto, ajuste). Mismos permisos y
    /// padrón que los movimientos en pesos; el libro en dólares es independiente. Solo con la compuerta de dolarización abierta.
    /// </summary>
    [Authorize]
    [PermisoRequerido(Modulo = "caja", Accion = "view")]
    public class CajaDolaresController(
        ICajaDolaresService cajaDolares,
        ICajaService cajaService,
        ICajaVendedorService cajaVendedor,
        ICurrentUserService currentUser,
        ILogger<CajaDolaresController> logger) : Controller
    {
        [HttpGet]
        [PermisoRequerido(Modulo = "caja", Accion = "movements")]
        public async Task<IActionResult> RegistrarMovimiento(int aperturaId)
        {
            var rechazo = await ValidarAccesoAsync(aperturaId);
            if (rechazo is not null)
                return rechazo;

            var modelo = new MovimientoCajaDolaresViewModel { AperturaCajaId = aperturaId, IdempotencyKey = Guid.NewGuid() };
            await CompletarAsync(modelo);
            return View("RegistrarMovimiento_tw", modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "caja", Accion = "movements")]
        public async Task<IActionResult> RegistrarMovimiento(MovimientoCajaDolaresViewModel model, CancellationToken cancellationToken)
        {
            var rechazo = await ValidarAccesoAsync(model.AperturaCajaId);
            if (rechazo is not null)
                return rechazo;

            if (!ModelState.IsValid)
            {
                await CompletarAsync(model);
                return View("RegistrarMovimiento_tw", model);
            }

            try
            {
                await cajaDolares.RegistrarManualAsync(
                    new MovimientoDolaresManual(model.AperturaCajaId, model.Tipo, model.Concepto, model.MontoUsd,
                        model.Descripcion, model.Referencia, model.Observaciones, model.IdempotencyKey),
                    currentUser.GetUsername(), cancellationToken);
                TempData["Success"] = $"Movimiento en dólares registrado: US$ {model.MontoUsd:N2}";
                return RedirectToAction("DetallesApertura", "Caja", new { id = model.AperturaCajaId });
            }
            catch (InvalidOperationException ex)
            {
                logger.LogWarning(ex, "Movimiento en dólares rechazado");
                ModelState.AddModelError(string.Empty, ex.Message);
                await CompletarAsync(model);
                return View("RegistrarMovimiento_tw", model);
            }
        }

        /// <summary>Compuerta, apertura existente y padrón de la caja (igual que los movimientos en pesos).</summary>
        private async Task<IActionResult?> ValidarAccesoAsync(int aperturaId)
        {
            if (cajaDolares.MotivoNoDisponible() is { } motivo)
            {
                TempData["Error"] = "La caja en dólares no está disponible: " + motivo;
                return RedirectToAction("Index", "Caja");
            }

            var apertura = await cajaService.ObtenerAperturaPorIdAsync(aperturaId);
            if (apertura is null)
            {
                TempData["Error"] = "La apertura de caja no existe.";
                return RedirectToAction("Index", "Caja");
            }

            var supervisor = currentUser.IsInRole(Roles.SuperAdmin) || currentUser.IsInRole(Roles.Administrador);
            if (!supervisor && !await cajaVendedor.EsMiembroAsync(apertura.CajaId, currentUser.GetUserId()))
            {
                TempData["Error"] = "No tenés permiso para operar esta caja.";
                return RedirectToAction("Index", "Caja");
            }

            if (apertura.Cerrada)
            {
                TempData["Error"] = "La caja está cerrada.";
                return RedirectToAction("DetallesApertura", "Caja", new { id = aperturaId });
            }

            return null;
        }

        private async Task CompletarAsync(MovimientoCajaDolaresViewModel modelo)
        {
            var apertura = await cajaService.ObtenerAperturaPorIdAsync(modelo.AperturaCajaId);
            modelo.CajaNombre = apertura?.Caja?.Nombre;
            modelo.SaldoUsd = (await cajaDolares.ObtenerResumenAsync(modelo.AperturaCajaId)).Esperado;
            if (modelo.IdempotencyKey == Guid.Empty)
                modelo.IdempotencyKey = Guid.NewGuid();
        }
    }
}
