using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Una serie del encabezado (oficial o blue): solo valores, sin entidades rastreadas, para poder guardarla en caché.</summary>
    public sealed record SerieCotizacionEncabezado(
        decimal? Compra, decimal? Venta, DateTime? FechaDatoUtc, EstadoCotizacionDolar Estado, FuenteCotizacionDolar? Fuente, bool Manual)
    {
        public bool TieneDato => Compra is not null;
    }

    /// <summary>
    /// Tanda de permisos de dólares (L3, D-4): cotizaciones que ve todo usuario autenticado en el encabezado. El oficial es la cotización
    /// efectiva del ERP (manual vigente o última automática, oficial comprador); el blue es solo informativo y no entra en ninguna operación.
    /// </summary>
    public sealed record CotizacionesEncabezado(SerieCotizacionEncabezado Oficial, SerieCotizacionEncabezado Blue)
    {
        public const string ClaveCache = "moneda:cotizaciones-encabezado";

        /// <summary>Tope de antigüedad del caché: el estado vigente/desactualizada puede tardar hasta este lapso en reflejarse.</summary>
        public static readonly TimeSpan Duracion = TimeSpan.FromSeconds(60);

        public bool HayDesactualizada =>
            Oficial.Estado == EstadoCotizacionDolar.Desactualizada || Blue.Estado == EstadoCotizacionDolar.Desactualizada;

        public static CotizacionesEncabezado Desde(EstadoDolar estado)
        {
            var efectiva = estado.Efectiva;
            var oficial = efectiva.Cotizacion is { } c && efectiva.Estado != EstadoCotizacionDolar.SinCotizacion
                ? new SerieCotizacionEncabezado(c.Compra, c.Venta, c.FechaDatoUtc, efectiva.Estado, c.Fuente, efectiva.EsManual)
                : Vacia;
            var blue = estado.Blue is { } b
                ? new SerieCotizacionEncabezado(b.Compra, b.Venta, b.FechaDatoUtc, estado.EstadoBlue, b.Fuente, false)
                : Vacia;
            return new CotizacionesEncabezado(oficial, blue);
        }

        private static readonly SerieCotizacionEncabezado Vacia = new(null, null, null, EstadoCotizacionDolar.SinCotizacion, null, false);
    }
}
