using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// Fase 4.8: contexto de VISUALIZACIÓN de importes del usuario actual. Solo decide cómo se muestran los importes en pesos
    /// de las pantallas de consulta; nunca cambia la moneda comercial de una operación, la moneda cobrada ni ningún dato guardado.
    /// </summary>
    /// <param name="Disponible">El selector existe. La visualización es informativa: la ve todo usuario autenticado, sin permiso propio.</param>
    /// <param name="Preferida">Lo que eligió el usuario.</param>
    /// <param name="Efectiva">Lo que se muestra: USD solo si además hay una cotización del dólar publicada.</param>
    /// <param name="Cotizacion">Oficial comprador efectivo (vigente o, si no hay, el último publicado marcado como desactualizado).</param>
    /// <param name="Aviso">Por qué se muestra en pesos aunque se eligió dólares, o que la cotización está desactualizada.</param>
    public sealed record ContextoMonedaVisualizacion(
        bool Disponible,
        CodigoMoneda Preferida,
        CodigoMoneda Efectiva,
        CotizacionDeuda? Cotizacion,
        string? Aviso,
        decimal? CotizacionPrecios = null)
    {
        public static readonly ContextoMonedaVisualizacion NoDisponible = new(false, CodigoMoneda.ARS, CodigoMoneda.ARS, null, null);

        public bool EnDolares => Efectiva == CodigoMoneda.USD;

        public bool CotizacionVigente => Cotizacion?.Estado == EstadoCotizacionDolar.Vigente;
    }

    /// <summary>
    /// Tanda de permisos de dólares (L4, D-5): cotización de los equivalentes en US$ que se muestran junto a los importes en pesos, para todo usuario
    /// y cualquiera sea su preferencia. Con el catálogo en pesos es el oficial comprador efectivo (vigente o el último publicado, marcado como
    /// desactualizado); con el catálogo dolarizado, la cotización APLICADA a los precios, así el equivalente coincide con la referencia en dólares
    /// de cada producto. Es solo presentación: nunca se guarda ni cambia un precio.
    /// </summary>
    public sealed record CotizacionEquivalentes(decimal Compra, DateTime? FechaUtc, EstadoCotizacionDolar Estado, bool Aplicada)
    {
        /// <summary>Equivalente en US$ de un importe en pesos: la referencia guardada si los precios están dolarizados y la hay; si no, la conversión única.</summary>
        public decimal EquivalenteUsd(decimal pesos, decimal? referenciaUsd = null) =>
            Aplicada && referenciaUsd is { } usd ? usd : ConversionPrecios.AUsd(pesos, Compra);
    }

    public interface IMonedaVisualizacion
    {
        Task<ContextoMonedaVisualizacion> ObtenerAsync(CancellationToken cancellationToken = default);

        /// <summary>Cotización de los equivalentes en US$ (D-5), o null si nunca se publicó una cotización del dólar.</summary>
        Task<CotizacionEquivalentes?> ObtenerCotizacionEquivalentesAsync(CancellationToken cancellationToken = default);

        /// <summary>Guarda la preferencia del usuario. Devuelve true al guardar (la visualización siempre está disponible).</summary>
        Task<bool> GuardarAsync(string usuarioId, CodigoMoneda moneda, CancellationToken cancellationToken = default);
    }

    public sealed class MonedaVisualizacionService(
        AppDbContext context,
        ICotizacionDeudaProvider cotizaciones,
        IHttpContextAccessor httpContextAccessor) : IMonedaVisualizacion
    {
        public const string AvisoSinCotizacion =
            "No hay ninguna cotización del dólar publicada: los importes se muestran en pesos.";

        public const string AvisoDesactualizada =
            "La cotización del dólar está desactualizada: los equivalentes usan el último dato publicado.";

        private ContextoMonedaVisualizacion? _cache;

        public async Task<ContextoMonedaVisualizacion> ObtenerAsync(CancellationToken cancellationToken = default)
        {
            if (_cache is not null)
                return _cache;

            var usuarioId = httpContextAccessor.HttpContext?.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var preferida = usuarioId is null
                ? CodigoMoneda.ARS
                : await context.PreferenciasMonedaUsuario.AsNoTracking()
                    .Where(p => p.UsuarioId == usuarioId)
                    .Select(p => (CodigoMoneda?)p.MonedaVisualizacion)
                    .FirstOrDefaultAsync(cancellationToken) ?? CodigoMoneda.ARS;

            if (preferida == CodigoMoneda.ARS)
                return _cache = new ContextoMonedaVisualizacion(true, preferida, CodigoMoneda.ARS, null, null);

            var cotizacion = await cotizaciones.ObtenerAsync(cancellationToken);
            if (cotizacion is null || cotizacion.Compra <= 0)
                return _cache = new ContextoMonedaVisualizacion(true, preferida, CodigoMoneda.ARS, null, AvisoSinCotizacion);

            var aviso = cotizacion.Estado == EstadoCotizacionDolar.Vigente ? null : AvisoDesactualizada;
            // Con los precios dolarizados, todas las columnas en pesos del catálogo (precios y costos) corresponden a la cotización APLICADA:
            // sus equivalentes en dólares se calculan con ella, así coinciden con el precio en dólares del producto aunque la vigente sea otra.
            var precios = await context.ConfiguracionesMoneda.AsNoTracking()
                .Where(c => c.Id == ConfiguracionMoneda.IdUnico && c.Modo == ModoMonetario.Dolarizado && c.CompraAplicada > 0)
                .Select(c => c.CompraAplicada)
                .FirstOrDefaultAsync(cancellationToken);
            return _cache = new ContextoMonedaVisualizacion(true, preferida, CodigoMoneda.USD, cotizacion, aviso, precios);
        }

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

        public async Task<bool> GuardarAsync(string usuarioId, CodigoMoneda moneda, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(usuarioId);
            if (!Enum.IsDefined(moneda))
                throw new ArgumentOutOfRangeException(nameof(moneda));
            var preferencia = await context.PreferenciasMonedaUsuario.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId, cancellationToken);
            if (preferencia is null)
            {
                preferencia = new PreferenciaMonedaUsuario { UsuarioId = usuarioId };
                context.PreferenciasMonedaUsuario.Add(preferencia);
            }

            preferencia.MonedaVisualizacion = moneda;
            preferencia.ActualizadoUtc = DateTime.UtcNow;
            await context.SaveChangesAsync(cancellationToken);
            _cache = null;
            return true;
        }
    }
}
