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
            bool PuedeDescartar,
            IReadOnlyList<TrasladoDolaresResumen> TrasladosEnTransito,
            string? UsuarioActual,
            bool EsSupervisor);

        public async Task<IViewComponentResult> InvokeAsync(int aperturaId, bool puedeRegistrar)
        {
            // «Disponible» = el usuario puede operar dólares billete (caja.dolares). Sin el permiso igual se muestra lo que ya existe en el turno
            // (saldo, movimientos y cobros pendientes) y se pueden descartar los pendientes: nunca bloquean un cierre por falta de permiso.
            var disponible = cajaDolares.MotivoNoDisponible() is null;
            var resumen = await cajaDolares.ObtenerResumenAsync(aperturaId, HttpContext.RequestAborted);
            var cierre = await context.CierresCaja.AsNoTracking().FirstOrDefaultAsync(c => c.AperturaCajaId == aperturaId, HttpContext.RequestAborted);
            // D48-04: cobros en dólares declarados y sin completar: bloquean el cierre.
            var pendientes = cierre is null
                ? await cajaDolares.ObtenerPendientesAsync(aperturaId, HttpContext.RequestAborted)
                : Array.Empty<Models.Entities.CobroDolaresPendiente>();
            var huboArqueoDolares = cierre?.ArqueoDolaresContado is not null;
            if (!disponible && !resumen.TieneDolares && pendientes.Count == 0 && !huboArqueoDolares)
                return Content(string.Empty);

            var movimientos = await cajaDolares.ObtenerMovimientosAsync(aperturaId, HttpContext.RequestAborted);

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
                puedeRegistrar && cierre is null, enTransito, usuario?.GetUsername(), supervisor));
        }
    }
}
