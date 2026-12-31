using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// Fase 4.8: DÓLARES BILLETE de una apertura (movimientos manuales, recepción por una venta o cuota, cobros declarados y traslados). Mismos
    /// permisos y padrón que los movimientos en pesos más el permiso caja.dolares (atributo y servicio). Descartar un cobro declarado no lo exige:
    /// resolver un pendiente que bloquea el cierre nunca depende del permiso de operar dólares.
    /// </summary>
    [Authorize]
    [PermisoRequerido(Modulo = "caja", Accion = "view")]
    public class CajaDolaresController(
        ICajaDolaresService cajaDolares,
        ICajaService cajaService,
        ICajaVendedorService cajaVendedor,
        ICurrentUserService currentUser,
        ILogger<CajaDolaresController> logger,
        ITrasladoDolaresService? traslados = null) : Controller
    {
        [HttpGet]
        [PermisoRequerido(Modulo = "caja", Accion = "movements")]
        [PermisoRequerido(Modulo = PermisosDolares.ModuloCaja, Accion = PermisosDolares.AccionCajaDolares)]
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
        [PermisoRequerido(Modulo = PermisosDolares.ModuloCaja, Accion = PermisosDolares.AccionCajaDolares)]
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
        [PermisoRequerido(Modulo = PermisosDolares.ModuloCaja, Accion = PermisosDolares.AccionCajaDolares)]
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
        [PermisoRequerido(Modulo = PermisosDolares.ModuloCaja, Accion = PermisosDolares.AccionCajaDolares)]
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
        [PermisoRequerido(Modulo = PermisosDolares.ModuloCaja, Accion = PermisosDolares.AccionCajaDolares)]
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

            // V-2: descartar resuelve un pendiente que bloquea el cierre; no exige el permiso de operar dólares billete (solo caja.movements y
            // el padrón de la caja), así quien cierra la caja siempre puede resolverlo.
            var rechazo = await ValidarAccesoAsync(declaracion.AperturaCajaId, exigirPermisoDolares: false);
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
                // Quien opera dólares billete vuelve a Recibir (ahí está su formulario de descarte). Sin caja.dolares, Recibir lo rechazaría:
                // vuelve a la caja donde descartó (revisión de Codex de la tanda de dólares), para corregir el motivo mientras el pendiente
                // sigue bloqueando el cierre.
                return cajaDolares.MotivoNoDisponible() is null
                    ? RedirectToAction(nameof(Recibir), new { ventaId, pagoCuotaId })
                    : RedirectToAction("DetallesApertura", "Caja", new { id = declaracion.AperturaCajaId });
            }

            return VolverAOperacion(ventaId, pagoCuotaId);
        }

        /// <summary>Fase 4.8: enviar dólares billete del turno a otra caja. Quedan en tránsito hasta que la caja destino los recibe.</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = "caja", Accion = "movements")]
        [PermisoRequerido(Modulo = PermisosDolares.ModuloCaja, Accion = PermisosDolares.AccionCajaDolares)]
        public async Task<IActionResult> Trasladar(int aperturaId, CancellationToken cancellationToken)
        {
            var rechazo = await ValidarAccesoAsync(aperturaId);
            if (rechazo is not null)
                return rechazo;

            var modelo = new TrasladoDolaresViewModel { AperturaOrigenId = aperturaId, IdempotencyKey = Guid.NewGuid() };
            await CompletarTrasladoAsync(modelo, cancellationToken);
            return View("Trasladar_tw", modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "caja", Accion = "movements")]
        [PermisoRequerido(Modulo = PermisosDolares.ModuloCaja, Accion = PermisosDolares.AccionCajaDolares)]
        public async Task<IActionResult> Trasladar(TrasladoDolaresViewModel model, CancellationToken cancellationToken)
        {
            var rechazo = await ValidarAccesoAsync(model.AperturaOrigenId);
            if (rechazo is not null)
                return rechazo;

            if (!ModelState.IsValid)
            {
                await CompletarTrasladoAsync(model, cancellationToken);
                return View("Trasladar_tw", model);
            }

            try
            {
                var traslado = await Traslados.EnviarAsync(
                    new EnvioTrasladoDolares(model.AperturaOrigenId, model.CajaDestinoId, model.MontoUsd!.Value, model.Motivo, model.IdempotencyKey),
                    currentUser.GetUsername(), cancellationToken);
                TempData["Success"] = $"Traslado #{traslado.Id} enviado: US$ {traslado.MontoUsd:N2} en tránsito hasta que la caja destino lo reciba.";
                return RedirectToAction("DetallesApertura", "Caja", new { id = model.AperturaOrigenId });
            }
            catch (InvalidOperationException ex)
            {
                logger.LogWarning(ex, "Traslado de dólares rechazado");
                ModelState.AddModelError(string.Empty, ex.Message);
                await CompletarTrasladoAsync(model, cancellationToken);
                return View("Trasladar_tw", model);
            }
        }

        /// <summary>La caja destino cuenta los dólares y los ingresa en su turno abierto (padrón de esa caja).</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "caja", Accion = "movements")]
        [PermisoRequerido(Modulo = PermisosDolares.ModuloCaja, Accion = PermisosDolares.AccionCajaDolares)]
        public async Task<IActionResult> RecibirTraslado(int id, int aperturaId, CancellationToken cancellationToken)
        {
            var rechazo = await ValidarAccesoAsync(aperturaId);
            if (rechazo is not null)
                return rechazo;

            try
            {
                var traslado = await Traslados.RecibirAsync(id, aperturaId, currentUser.GetUsername(), cancellationToken);
                TempData["Success"] = $"Traslado #{traslado.Id} recibido: US$ {traslado.MontoUsd:N2} ingresaron a este turno.";
            }
            catch (InvalidOperationException ex)
            {
                logger.LogWarning(ex, "Recepción de traslado de dólares rechazada");
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction("DetallesApertura", "Caja", new { id = aperturaId });
        }

        /// <summary>
        /// Anula un traslado en tránsito: los dólares vuelven al turno abierto de la caja de origen. Quien lo envió o un supervisor (SuperAdmin o
        /// Administrador), aunque ya no esté en el padrón: si no, un cambio de padrón dejaría los dólares sin nadie que pueda recuperarlos.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "caja", Accion = "movements")]
        [PermisoRequerido(Modulo = PermisosDolares.ModuloCaja, Accion = PermisosDolares.AccionCajaDolares)]
        public async Task<IActionResult> AnularTraslado(int id, int aperturaId, string? motivo, CancellationToken cancellationToken)
        {
            if (cajaDolares.MotivoNoDisponible() is { } bloqueo)
            {
                TempData["Error"] = "La caja en dólares no está disponible: " + bloqueo;
                return RedirectToAction("Index", "Caja");
            }

            var supervisor = currentUser.IsInRole(Roles.SuperAdmin) || currentUser.IsInRole(Roles.Administrador);
            try
            {
                var traslado = await Traslados.AnularAsync(id, motivo ?? string.Empty, currentUser.GetUsername(), supervisor, cancellationToken);
                TempData["Success"] = $"Traslado #{traslado.Id} anulado: US$ {traslado.MontoUsd:N2} volvieron a la caja de origen.";
            }
            catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Anulación de traslado de dólares rechazada");
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction("DetallesApertura", "Caja", new { id = aperturaId });
        }

        private ITrasladoDolaresService Traslados =>
            traslados ?? throw new InvalidOperationException("Los traslados de dólares no están disponibles en esta instalación.");

        private async Task CompletarTrasladoAsync(TrasladoDolaresViewModel modelo, CancellationToken cancellationToken)
        {
            var apertura = await cajaService.ObtenerAperturaPorIdAsync(modelo.AperturaOrigenId);
            modelo.CajaNombre = apertura?.Caja?.Nombre;
            modelo.SaldoUsd = (await cajaDolares.ObtenerResumenAsync(modelo.AperturaOrigenId, cancellationToken)).Esperado;
            modelo.CajasDestino = apertura is null
                ? Array.Empty<(int, string)>()
                : await Traslados.ObtenerCajasDestinoAsync(apertura.CajaId, cancellationToken);
            if (modelo.IdempotencyKey == Guid.Empty)
                modelo.IdempotencyKey = Guid.NewGuid();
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
                modelo.VentaPactadaEnDolares = pendiente.VentaPactadaEnDolares;
                if (aceptarCotizacion || modelo.CotizacionAceptadaId == 0)
                {
                    modelo.CotizacionAceptadaId = pendiente.CotizacionId;
                    ModelState.Remove(nameof(RecepcionDolaresViewModel.CotizacionAceptadaId));
                }
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
                DestinosConfiguracion.Anotar(TempData, ex);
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

        /// <summary>Permiso de operar dólares billete (salvo para resolver pendientes), apertura existente y padrón de la caja (igual que en pesos).</summary>
        private async Task<IActionResult?> ValidarAccesoAsync(int aperturaId, bool exigirPermisoDolares = true)
        {
            if (exigirPermisoDolares && cajaDolares.MotivoNoDisponible() is { } motivo)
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
