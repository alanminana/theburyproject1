using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Dólar oficial comprador con el que se expresa HOY una deuda en dólares (valuación: cupo, mora, reportes).</summary>
    /// <param name="Estado">Una cotización desactualizada sirve para valuar (la última válida) pero no para cobrar sin autorización (C-01 B).</param>
    public sealed record CotizacionDeuda(decimal Compra, int Id, DateTime FechaDatoUtc, EstadoCotizacionDolar Estado);

    /// <summary>Punto único para obtener la cotización con la que se valúa una deuda en dólares (C-08, C-10, C-14).</summary>
    public interface ICotizacionDeudaProvider
    {
        /// <summary>La cotización efectiva (la última válida, vigente o no), o null si nunca hubo una.</summary>
        Task<CotizacionDeuda?> ObtenerAsync(CancellationToken cancellationToken = default);
    }

    public sealed class CotizacionDeudaProvider(IDolarCotizacionService cotizaciones) : ICotizacionDeudaProvider
    {
        public async Task<CotizacionDeuda?> ObtenerAsync(CancellationToken cancellationToken = default)
        {
            var efectiva = (await cotizaciones.ObtenerEstadoAsync(cancellationToken)).Efectiva;
            return efectiva.Cotizacion is { } c
                ? new CotizacionDeuda(c.Compra, c.Id, c.FechaDatoUtc, efectiva.Estado)
                : null;
        }
    }
}
