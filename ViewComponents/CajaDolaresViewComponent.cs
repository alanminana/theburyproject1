using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.ViewComponents
{
    /// <summary>Fase 4.8: bloque «Dólares billete» del detalle de una apertura: saldo, arqueo y movimientos propios, aparte de los pesos.</summary>
    public class CajaDolaresViewComponent(ICajaDolaresService cajaDolares, AppDbContext context) : ViewComponent
    {
        public sealed record Modelo(
            int AperturaId,
            ResumenCajaDolares Resumen,
            IReadOnlyList<Models.Entities.MovimientoCajaDolares> Movimientos,
            Models.Entities.CierreCaja? Cierre,
            bool PuedeRegistrar,
            IReadOnlyList<Models.Entities.CobroDolaresPendiente> CobrosPendientes);

        public async Task<IViewComponentResult> InvokeAsync(int aperturaId, bool puedeRegistrar)
        {
            var disponible = cajaDolares.MotivoNoDisponible() is null;
            var resumen = await cajaDolares.ObtenerResumenAsync(aperturaId, HttpContext.RequestAborted);
            // Sin la caja en dólares disponible solo se muestra lo que ya existe (nunca hay dólares fuera del laboratorio).
            if (!disponible && !resumen.TieneDolares)
                return Content(string.Empty);

            var movimientos = await cajaDolares.ObtenerMovimientosAsync(aperturaId, HttpContext.RequestAborted);
            var cierre = await context.CierresCaja.AsNoTracking().FirstOrDefaultAsync(c => c.AperturaCajaId == aperturaId, HttpContext.RequestAborted);
            // D48-04: cobros en dólares declarados y sin completar: bloquean el cierre.
            var pendientes = cierre is null && disponible
                ? await cajaDolares.ObtenerPendientesAsync(aperturaId, HttpContext.RequestAborted)
                : Array.Empty<Models.Entities.CobroDolaresPendiente>();
            if (!disponible && !resumen.TieneDolares && pendientes.Count == 0)
                return Content(string.Empty);
            return View(new Modelo(aperturaId, resumen, movimientos, cierre, disponible && puedeRegistrar && cierre is null, pendientes));
        }
    }
}
