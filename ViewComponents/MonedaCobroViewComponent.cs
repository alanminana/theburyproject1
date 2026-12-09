using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.ViewComponents
{
    /// <summary>
    /// Fase 4.8: «Moneda de cobro» antes de confirmar una venta en efectivo (pesos o dólares billete). Solo aparece con la caja en dólares
    /// disponible (compuerta), una cotización vigente y el permiso de movimientos de caja; el servidor vuelve a exigir todo al confirmar.
    /// </summary>
    public class MonedaCobroViewComponent(ICajaDolaresService cajaDolares, ICurrentUserService usuario) : ViewComponent
    {
        public sealed record Modelo(string Contexto, CondicionesCobroDolares Condiciones, Guid Clave);

        /// <param name="contexto">«venta»: asistente de la venta (formulario); «cotizador»: modal de «Confirmar Mi Venta» (JSON).</param>
        public async Task<IViewComponentResult> InvokeAsync(string contexto)
        {
            if (!usuario.HasPermission("caja", "movements"))
                return Content(string.Empty);
            var condiciones = await cajaDolares.ObtenerCondicionesVentaAsync(HttpContext.RequestAborted);
            if (condiciones is null)
                return Content(string.Empty);
            return View(new Modelo(contexto, condiciones, Guid.NewGuid()));
        }
    }
}
