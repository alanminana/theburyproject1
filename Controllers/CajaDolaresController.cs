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

        /// <summary>
        /// Lote 3: recibir dólares billete por una venta en efectivo (ya confirmada) o por el cobro en efectivo de una cuota. Se opera en
        /// el turno donde se asentó ese cobro.
        /// </summary>
        [HttpGet]
        [PermisoRequerido(Modulo = "caja", Accion = "movements")]
        public async Task<IActionResult> Recibir(int? ventaId, int? pagoCuotaId, CancellationToken cancellationToken)
        {
            if (ventaId.HasValue == pagoCuotaId.HasValue)
                return BadRequest();
            if (cajaDolares.MotivoNoDisponible() is { } motivo)
            {
                TempData["Error"] = "La caja en dólares no está disponible: " + motivo;
                return VolverAOperacion(ventaId, pagoCuotaId);
            }

            var aperturaId = await cajaDolares.ResolverAperturaAsync(ventaId, pagoCuotaId, cancellationToken);
            if (aperturaId is null)
            {
                TempData["Error"] = "La operación no tiene un cobro en efectivo registrado en caja.";
                return VolverAOperacion(ventaId, pagoCuotaId);
            }

            var rechazo = await ValidarAccesoAsync(aperturaId.Value);
            if (rechazo is not null)
                return rechazo;

            var modelo = new RecepcionDolaresViewModel
            {
                AperturaCajaId = aperturaId.Value, VentaId = ventaId, PagoCuotaId = pagoCuotaId, IdempotencyKey = Guid.NewGuid()
            };
            if (!await CompletarRecepcionAsync(modelo, aceptarCotizacion: true, cancellationToken))
                return VolverAOperacion(ventaId, pagoCuotaId);
            return View("Recibir_tw", modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "caja", Accion = "movements")]
        public async Task<IActionResult> Recibir(RecepcionDolaresViewModel model, CancellationToken cancellationToken)
        {
            if (model.VentaId.HasValue == model.PagoCuotaId.HasValue)
                return BadRequest();
            var rechazo = await ValidarAccesoAsync(model.AperturaCajaId);
            if (rechazo is not null)
                return rechazo;

            if (!ModelState.IsValid)
            {
                if (!await CompletarRecepcionAsync(model, aceptarCotizacion: false, cancellationToken))
                    return VolverAOperacion(model.VentaId, model.PagoCuotaId);
                return View("Recibir_tw", model);
            }

            try
            {
                var resultado = await cajaDolares.RecibirAsync(
                    new RecepcionDolares(model.AperturaCajaId, model.MontoUsd!.Value, model.VentaId, model.PagoCuotaId,
                        model.CotizacionAceptadaId, model.IdempotencyKey),
                    currentUser.GetUsername(), cancellationToken);
                TempData["Success"] = resultado.VueltoPesos > 0m
                    ? $"Recibidos US$ {resultado.Movimiento.MontoUsd:N2} (= ${resultado.EquivalentePesos:N2}). Entregá de vuelto ${resultado.VueltoPesos:N2} en pesos."
                    : $"Recibidos US$ {resultado.Movimiento.MontoUsd:N2} (= ${resultado.EquivalentePesos:N2}). Sin vuelto.";
                return VolverAOperacion(model.VentaId, model.PagoCuotaId);
            }
            catch (InvalidOperationException ex)
            {
                logger.LogWarning(ex, "Recepción de dólares billete rechazada");
                ModelState.AddModelError(string.Empty, ex.Message);
                // Si la cotización cambió, se muestra la nueva y el cajero confirma otra vez con el nuevo equivalente.
                if (!await CompletarRecepcionAsync(model, aceptarCotizacion: true, cancellationToken))
                    return VolverAOperacion(model.VentaId, model.PagoCuotaId);
                return View("Recibir_tw", model);
            }
        }

        /// <summary>
        /// D48-04: el cajero declara que la operación se cobra en dólares billete. Queda un cobro pendiente que impide cerrar la caja hasta
        /// registrar los dólares o descartarlo con motivo; así una recepción interrumpida no deja un ingreso en pesos que no existe.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "caja", Accion = "movements")]
        public async Task<IActionResult> Declarar(int? ventaId, int? pagoCuotaId, CancellationToken cancellationToken)
        {
            if (ventaId.HasValue == pagoCuotaId.HasValue)
                return BadRequest();
            if (cajaDolares.MotivoNoDisponible() is { } motivo)
            {
                TempData["Error"] = "La caja en dólares no está disponible: " + motivo;
                return VolverAOperacion(ventaId, pagoCuotaId);
            }

            var aperturaId = await cajaDolares.ResolverAperturaAsync(ventaId, pagoCuotaId, cancellationToken);
            if (aperturaId is null)
            {
                TempData["Error"] = "La operación no tiene un cobro en efectivo registrado en caja.";
                return VolverAOperacion(ventaId, pagoCuotaId);
            }

            var rechazo = await ValidarAccesoAsync(aperturaId.Value);
            if (rechazo is not null)
                return rechazo;

            try
            {
                await cajaDolares.DeclararAsync(aperturaId.Value, ventaId, pagoCuotaId, currentUser.GetUsername(), cancellationToken);
            }
            catch (InvalidOperationException ex)
            {
                logger.LogWarning(ex, "Declaración de cobro en dólares rechazada");
                TempData["Error"] = ex.Message;
                return VolverAOperacion(ventaId, pagoCuotaId);
            }

            return RedirectToAction(nameof(Recibir), new { ventaId, pagoCuotaId });
        }

        /// <summary>D48-04: lo que faltaba de la operación se cobró en pesos. Cierra la declaración con motivo (auditado).</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "caja", Accion = "movements")]
        public async Task<IActionResult> Descartar(int id, int? ventaId, int? pagoCuotaId, string? motivo, CancellationToken cancellationToken)
        {
            if (ventaId.HasValue == pagoCuotaId.HasValue)
                return BadRequest();
            var declaracion = await cajaDolares.ObtenerDeclaracionAbiertaAsync(ventaId, pagoCuotaId, cancellationToken);
            if (declaracion is null || declaracion.Id != id)
            {
                TempData["Error"] = "Este cobro en dólares ya se resolvió.";
                return VolverAOperacion(ventaId, pagoCuotaId);
            }

            var rechazo = await ValidarAccesoAsync(declaracion.AperturaCajaId);
            if (rechazo is not null)
                return rechazo;

            try
            {
                await cajaDolares.DescartarAsync(id, motivo ?? string.Empty, currentUser.GetUsername(), cancellationToken);
                TempData["Success"] = $"{declaracion.Operacion}: se descartó el cobro en dólares; lo que faltaba quedó cobrado en pesos.";
            }
            catch (InvalidOperationException ex)
            {
                logger.LogWarning(ex, "Descarte de cobro en dólares rechazado");
                TempData["Error"] = ex.Message;
                return RedirectToAction(nameof(Recibir), new { ventaId, pagoCuotaId });
            }

            return VolverAOperacion(ventaId, pagoCuotaId);
        }

        private IActionResult VolverAOperacion(int? ventaId, int? pagoCuotaId) =>
            ventaId is { } v
                ? RedirectToAction("Details", "Venta", new { id = v })
                : Redirect($"/Credito/ReciboDolares/{pagoCuotaId}");

        private async Task<bool> CompletarRecepcionAsync(RecepcionDolaresViewModel modelo, bool aceptarCotizacion, CancellationToken cancellationToken)
        {
            try
            {
                var pendiente = await cajaDolares.ObtenerPendienteAsync(modelo.AperturaCajaId, modelo.VentaId, modelo.PagoCuotaId, cancellationToken);
                modelo.Operacion = pendiente.Operacion;
                modelo.TotalPesos = pendiente.TotalPesos;
                modelo.RecibidoPesos = pendiente.RecibidoPesos;
                modelo.PendientePesos = pendiente.PendientePesos;
                modelo.TipoCambio = pendiente.TipoCambio;
                modelo.OrigenCotizacion = pendiente.OrigenCotizacion;
                if (aceptarCotizacion || modelo.CotizacionAceptadaId == 0)
                {
                    modelo.CotizacionAceptadaId = pendiente.CotizacionId;
                    ModelState.Remove(nameof(RecepcionDolaresViewModel.CotizacionAceptadaId));
                }
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
                return false;
            }

            var apertura = await cajaService.ObtenerAperturaPorIdAsync(modelo.AperturaCajaId);
            modelo.CajaNombre = apertura?.Caja?.Nombre;
            modelo.VueltoMaximoUsd = await cajaDolares.ObtenerVueltoMaximoUsdAsync(cancellationToken);
            var declaracion = await cajaDolares.ObtenerDeclaracionAbiertaAsync(modelo.VentaId, modelo.PagoCuotaId, cancellationToken);
            modelo.DeclaracionId = declaracion?.Id;
            modelo.DeclaradoPor = declaracion?.Usuario;
            modelo.SaldoUsd = (await cajaDolares.ObtenerResumenAsync(modelo.AperturaCajaId, cancellationToken)).Esperado;
            if (modelo.IdempotencyKey == Guid.Empty)
                modelo.IdempotencyKey = Guid.NewGuid();
            return true;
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
