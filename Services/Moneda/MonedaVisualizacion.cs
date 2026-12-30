using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// Tanda de permisos de dólares (L4, D-5): cotización de los equivalentes en US$ que se muestran junto a los importes en pesos, para todo usuario.
    /// Con el catálogo en pesos es el oficial comprador efectivo (vigente o el último publicado, marcado como desactualizado); con el catálogo
    /// dolarizado, la cotización APLICADA a los precios, así el equivalente coincide con la referencia en dólares de cada producto. Es solo
    /// presentación: nunca se guarda ni cambia un precio.
    /// </summary>
    public sealed record CotizacionEquivalentes(decimal Compra, DateTime? FechaUtc, EstadoCotizacionDolar Estado, bool Aplicada)
    {
        /// <summary>Equivalente en US$ de un importe en pesos: la referencia guardada si los precios están dolarizados y la hay; si no, la conversión única.</summary>
        public decimal EquivalenteUsd(decimal pesos, decimal? referenciaUsd = null) =>
            Aplicada && referenciaUsd is { } usd ? usd : ConversionPrecios.AUsd(pesos, Compra);
    }

    /// <summary>
    /// Equivalentes en US$ de los importes en pesos (D-5). El selector «Ver en ARS / USD» de la fase 4.8 se retiró el 2026-12-29 (decisión del
    /// propietario): no cambiaba ninguna operación. Su tabla <c>PreferenciasMonedaUsuario</c> queda sin uso hasta una migración autorizada.
    /// </summary>
    public interface IMonedaVisualizacion
    {
        /// <summary>Cotización de los equivalentes en US$ (D-5), o null si nunca se publicó una cotización del dólar.</summary>
        Task<CotizacionEquivalentes?> ObtenerCotizacionEquivalentesAsync(CancellationToken cancellationToken = default);
    }

    public sealed class MonedaVisualizacionService(AppDbContext context, ICotizacionDeudaProvider cotizaciones) : IMonedaVisualizacion
    {
        public async Task<CotizacionEquivalentes?> ObtenerCotizacionEquivalentesAsync(CancellationToken cancellationToken = default)
        {
            var aplicada = await context.ConfiguracionesMoneda.AsNoTracking()
                .Where(c => c.Id == ConfiguracionMoneda.IdUnico && c.Modo == ModoMonetario.Dolarizado && c.CompraAplicada > 0)
                .Select(c => new { c.CompraAplicada, c.AplicadaUtc })
                .FirstOrDefaultAsync(cancellationToken);
            if (aplicada is { CompraAplicada: { } compraAplicada })
                return new CotizacionEquivalentes(compraAplicada, aplicada.AplicadaUtc, EstadoCotizacionDolar.Vigente, Aplicada: true);

            var cotizacion = await cotizaciones.ObtenerAsync(cancellationToken);
            return cotizacion is null || cotizacion.Compra <= 0
                ? null
                : new CotizacionEquivalentes(cotizacion.Compra, cotizacion.FechaDatoUtc, cotizacion.Estado, Aplicada: false);
        }
    }
}
