using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Models.Constants;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// Fase 4.5 (C-15): habilitación de los créditos en dólares (global y por plan); fase 4.7: condiciones en dólares de cada plan (tasa y gastos). Ver el estado exige el permiso de configurar créditos; cambiarlo, el rol
    /// SuperAdmin (verificado también por el servicio) y un motivo, que queda auditado. A10: además la instalación debe estar autorizada explícitamente (cerrada por defecto).
    /// </summary>
    [Authorize]
    [PermisoRequerido(Modulo = "creditos", Accion = "configure")]
    [Route("Configuracion/CreditosDolares")]
    public class CreditosDolaresController(IHabilitacionCreditosDolares habilitacion, IInstalacionDolares instalacion) : Controller
    {
        [HttpGet("")]
        public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
            View("Index_tw", await habilitacion.ObtenerEstadoAsync(cancellationToken));

        /// <summary>A10 (T1): autoriza esta instalación a operar en dólares. Exige la palabra de confirmación, el motivo y la declaración de aprobaciones.</summary>
        [HttpPost("Instalacion/Autorizar")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.SuperAdmin)]
        public Task<IActionResult> AutorizarInstalacion(string? motivo, bool declaraAprobaciones, string? confirmacion, CancellationToken cancellationToken) =>
            !string.Equals(confirmacion?.Trim(), ConfirmacionAutorizar, StringComparison.Ordinal)
                ? Task.FromResult(Rechazar($"Escribí {ConfirmacionAutorizar} para confirmar la autorización."))
                : EjecutarAsync(() => instalacion.AutorizarAsync(motivo ?? string.Empty, declaraAprobaciones, cancellationToken),
                    "Instalación autorizada para operar en dólares. Siguen bloqueadas las operaciones con criterio fiscal, contable o legal pendiente.");

        [HttpPost("Instalacion/Revocar")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.SuperAdmin)]
        public Task<IActionResult> RevocarInstalacion(string? motivo, CancellationToken cancellationToken) =>
            EjecutarAsync(() => instalacion.RevocarAsync(motivo ?? string.Empty, cancellationToken),
                "Autorización revocada: no se pueden iniciar operaciones nuevas en dólares. Los créditos en dólares ya otorgados se siguen cobrando.");

        public const string ConfirmacionAutorizar = "AUTORIZAR";

        private IActionResult Rechazar(string mensaje)
        {
            TempData["Error"] = mensaje;
            return RedirectToAction(nameof(Index));
        }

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

        /// <summary>
        /// Fase 4.7: tasa y gastos de los créditos en dólares de un plan. Los importes llegan como texto (punto o coma decimal) y se interpretan acá,
        /// sin depender de la cultura del pedido. Vacío = sin configurar (tasa) o sin gastos.
        /// </summary>
        [HttpPost("Condiciones/{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.SuperAdmin)]
        public async Task<IActionResult> Condiciones(int id, string? tasaMensualUsd, string? gastosAdministrativosDolares, bool financiarGastos, string? motivo,
            CancellationToken cancellationToken)
        {
            if (!IntentarLeer(tasaMensualUsd, out var tasa) || !IntentarLeer(gastosAdministrativosDolares, out var gastos))
            {
                TempData["Error"] = "Revisá los importes: usá números con hasta 4 decimales en la tasa y 2 en los gastos.";
                return RedirectToAction(nameof(Index));
            }
            return await EjecutarAsync(() => habilitacion.CambiarCondicionesPlanAsync(id, tasa, gastos, financiarGastos, motivo ?? string.Empty, cancellationToken),
                "Condiciones en dólares del plan guardadas. Los créditos ya otorgados conservan las suyas.");
        }

        private static bool IntentarLeer(string? texto, out decimal? valor)
        {
            valor = null;
            if (string.IsNullOrWhiteSpace(texto))
                return true;
            var normalizado = texto.Trim().Replace(" ", string.Empty);
            if (normalizado.Contains(',') && normalizado.Contains('.'))
                normalizado = normalizado.Replace(".", string.Empty);   // 1.234,56
            normalizado = normalizado.Replace(',', '.');
            if (!decimal.TryParse(normalizado, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var leido))
                return false;
            valor = leido;
            return true;
        }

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
