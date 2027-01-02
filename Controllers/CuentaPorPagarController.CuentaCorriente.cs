using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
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

        // S-12: sin período, los últimos 3 meses; «periodo» = anio o todo, o Desde y Hasta escritos. El saldo anterior y el de cada
        // página los calcula el servicio. Sin página, la última: lo más reciente. enUnaPagina: el período entero, para imprimirlo completo.
        // returnUrl (S-11): «‹ Volver a …» a Facturas o a Por proveedor; la vista la conserva al cambiar de período y de página.
        [HttpGet]
        public async Task<IActionResult> EstadoCuenta(int proveedorId, string? periodo, DateTime? desde, DateTime? hasta,
            [FromServices] IRelojComercial reloj, int? pagina = null, bool enUnaPagina = false, string? returnUrl = null)
        {
            RecordarVuelta(returnUrl);
            var hoy = reloj.InicioDiaComercial.Date;
            var (elegido, inicio, fin) = EstadoCuentaViewModel.ResolverPeriodo(periodo, desde, hasta, hoy);
            var cuenta = await _service.ObtenerEstadoCuentaAsync(proveedorId,
                new ConsultaEstadoCuenta(inicio, fin, pagina, enUnaPagina ? 0 : EstadoCuentaViewModel.MovimientosPorPagina));
            if (cuenta is null)
                return NotFound();

            return View("EstadoCuenta_tw", new EstadoCuentaViewModel
            {
                Cuenta = cuenta,
                Periodo = elegido,
                EnUnaPagina = enUnaPagina,
                Hoy = hoy,
                Pendientes = await _service.ObtenerPendientesAsync(proveedorId),
                // CXP-20: los adelantos ya están en los movimientos; aparte, solo lo que queda a favor, para usarlo.
                NotasCreditoAFavor = await _service.ObtenerNotasCreditoConSaldoAsync(proveedorId),
                // Del más viejo al más nuevo, como las notas de crédito de arriba (la lista del servicio viene del más nuevo).
                AdelantosAFavor = (await _service.ObtenerAnticiposConSaldoAsync(proveedorId)).OrderBy(a => a.Fecha).ThenBy(a => a.Id).ToList(),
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
