using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.ViewComponents
{
    /// <summary>
    /// Fase 4.9 (VP-02): «Moneda de la venta» en el asistente. El selector solo aparece con las ventas en dólares disponibles (permiso
    /// ventas.pactardolares y criterio fiscal VP-05 resuelto o laboratorio); sin él la moneda actual se conserva en un campo oculto, para que
    /// guardar nunca cambie la moneda de una venta.
    /// El servidor vuelve a exigir todo (medio, cotización vigente, reconfirmación) al guardar y al confirmar.
    /// </summary>
    public class MonedaComercialVentaViewComponent(
        IPermisosDolares permisos, ICriteriosDolares criterios, ICotizacionPactoProvider cotizaciones) : ViewComponent
    {
        public sealed record Modelo(
            CodigoMoneda Moneda,
            bool Disponible,
            string? Motivo,
            CotizacionPacto? Vigente,
            int? CotizacionMostradaId,
            bool PactoFijado,
            decimal? TotalPactadoUsd,
            decimal? CotizacionPactada,
            string? CotizacionPactadaFuente,
            DateTime? CotizacionPactadaFechaUtc);

        /// <param name="moneda">Moneda actual de la operación (en un alta, la sugerida por la preferencia del usuario).</param>
        /// <param name="cotizacionMostradaId">Cotización con la que se mostraron los importes al volver por un error (se conserva).</param>
        /// <param name="pactoFijado">La venta ya está confirmada: la moneda y el pacto solo se muestran.</param>
        public async Task<IViewComponentResult> InvokeAsync(
            CodigoMoneda moneda,
            int? cotizacionMostradaId = null,
            bool pactoFijado = false,
            decimal? totalPactadoUsd = null,
            decimal? cotizacionPactada = null,
            string? cotizacionPactadaFuente = null,
            DateTime? cotizacionPactadaFechaUtc = null)
        {
            var motivo = criterios.MotivoCriterioPendiente(CriterioPendienteDolares.FacturacionDeVentasEnDolares) ?? permisos.MotivoSinPactarDolares();
            var vigente = motivo is null ? await cotizaciones.ObtenerVigenteAsync(HttpContext.RequestAborted) : null;
            if (motivo is null && vigente is null)
                motivo = "No hay una cotización del dólar vigente.";
            return View(new Modelo(
                moneda, motivo is null, motivo, vigente, cotizacionMostradaId ?? vigente?.Id, pactoFijado,
                totalPactadoUsd, cotizacionPactada, cotizacionPactadaFuente, cotizacionPactadaFechaUtc));
        }
    }
}
