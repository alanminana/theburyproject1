using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.ViewComponents
{
    /// <summary>Fase 4.8: bloque «Dólares billete» del detalle de una apertura: saldo, arqueo y movimientos propios, aparte de los pesos.</summary>
    public class CajaDolaresViewComponent(
        ICajaDolaresService cajaDolares,
        AppDbContext context,
        ITrasladoDolaresService? traslados = null,
        TheBuryProject.Services.Interfaces.ICurrentUserService? usuario = null) : ViewComponent
    {
        public sealed record Modelo(
            int AperturaId,
            ResumenCajaDolares Resumen,
            IReadOnlyList<Models.Entities.MovimientoCajaDolares> Movimientos,
            Models.Entities.CierreCaja? Cierre,
            bool PuedeRegistrar,
            IReadOnlyList<Models.Entities.CobroDolaresPendiente> CobrosPendientes,
            IReadOnlyList<TrasladoDolaresResumen> TrasladosEnTransito,
            string? UsuarioActual,
            bool EsSupervisor);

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

            // Traslados en tránsito de esta caja (salientes y entrantes): solo con el turno abierto, que es donde se reciben o anulan.
            IReadOnlyList<TrasladoDolaresResumen> enTransito = Array.Empty<TrasladoDolaresResumen>();
            if (cierre is null && disponible && traslados is not null)
            {
                var cajaId = await context.AperturasCaja.AsNoTracking().Where(a => a.Id == aperturaId).Select(a => a.CajaId).FirstOrDefaultAsync(HttpContext.RequestAborted);
                enTransito = await traslados.ObtenerEnTransitoAsync(cajaId, HttpContext.RequestAborted);
            }
            var supervisor = usuario is not null
                && (usuario.IsInRole(TheBuryProject.Models.Constants.Roles.SuperAdmin) || usuario.IsInRole(TheBuryProject.Models.Constants.Roles.Administrador));
            return View(new Modelo(aperturaId, resumen, movimientos, cierre, disponible && puedeRegistrar && cierre is null, pendientes,
                enTransito, usuario?.GetUsername(), supervisor));
        }
    }
}
