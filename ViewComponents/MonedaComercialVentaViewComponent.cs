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
    /// Tanda de permisos de dólares (L5): siempre informa las tres monedas (comercial, de cobro y de visualización); la opción de pactar en dólares
    /// solo se ofrece con ventas.pactardolares.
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
            DateTime? CotizacionPactadaFechaUtc,
            bool PuedePactar = false,
            bool PuedeCobrarDolares = false,
            CotizacionPacto? Referencia = null);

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
            var puedePactar = permisos.MotivoSinPactarDolares() is null;
            // Igual que al guardar (VentaService.ExigirPermisoPactarSiSeElige): una venta que ya está en dólares se sigue editando sin el permiso.
            // Sin el permiso, la opción USD solo se ve si la moneda ya es USD (una venta pactada que se edita): elegirla de cero no se ofrece.
            var motivo = criterios.MotivoCriterioPendiente(CriterioPendienteDolares.FacturacionDeVentasEnDolares)
                ?? (moneda == CodigoMoneda.USD ? null : permisos.MotivoSinPactarDolares());
            // L5: la cotización vigente también alimenta los equivalentes informativos de una venta en pesos (sin permiso propio).
            var referencia = await cotizaciones.ObtenerVigenteAsync(HttpContext.RequestAborted);
            var vigente = motivo is null ? referencia : null;
            if (motivo is null && vigente is null)
                motivo = "No hay una cotización del dólar vigente.";
            return View(new Modelo(
                moneda, motivo is null, motivo, vigente, cotizacionMostradaId ?? vigente?.Id, pactoFijado,
                totalPactadoUsd, cotizacionPactada, cotizacionPactadaFuente, cotizacionPactadaFechaUtc,
                puedePactar, permisos.MotivoSinCajaDolares() is null, referencia));
        }
    }
}
