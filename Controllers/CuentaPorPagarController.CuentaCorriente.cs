using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    // Tanda 7 de Proveedores: la cuenta corriente, el detalle del pago y el del adelanto viven en este archivo (un solo escritor en la
    // tanda: S-12, la impresión del estado de cuenta y de la orden de pago). Los atributos de la clase están en CuentaPorPagarController.cs.
    public partial class CuentaPorPagarController
    {
        [HttpGet]
        public async Task<IActionResult> Pago(int id, string? returnUrl)
        {
            var pago = await _service.ObtenerPagoAsync(id);
            RecordarVuelta(returnUrl);
            return pago is null ? NotFound() : View("Pago_tw", pago);
        }

        [HttpGet]
        public async Task<IActionResult> EstadoCuenta(int proveedorId)
        {
            var cuenta = await _service.ObtenerEstadoCuentaAsync(proveedorId);
            if (cuenta is null)
                return NotFound();

            return View("EstadoCuenta_tw", new EstadoCuentaViewModel
            {
                Cuenta = cuenta,
                Pendientes = await _service.ObtenerPendientesAsync(proveedorId),
                Pagos = await _service.ListarPagosAsync(proveedorId),
                Anticipos = await _service.ListarAnticiposAsync(proveedorId),
                PuedeRegistrarComprobantes = User.TienePermiso("cuentasporpagar", "createinvoice"),
                PuedeRegistrarPagos = User.TienePermiso("cuentasporpagar", "pay"),
                Deuda = await _service.ObtenerDeudaAsync(proveedorId)
            });
        }

        [HttpGet]
        public async Task<IActionResult> Anticipo(int id, string? returnUrl)
        {
            var anticipo = await _service.ObtenerAnticipoAsync(id);
            RecordarVuelta(returnUrl);
            return anticipo is null ? NotFound() : View("Anticipo_tw", anticipo);
        }
    }
}
