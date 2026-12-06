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
    /// <param name="Disponible">El selector existe (compuerta de dolarización abierta: hoy, solo el laboratorio).</param>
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

    public interface IMonedaVisualizacion
    {
        Task<ContextoMonedaVisualizacion> ObtenerAsync(CancellationToken cancellationToken = default);

        /// <summary>Guarda la preferencia del usuario. Devuelve false si la visualización en dólares no está disponible.</summary>
        Task<bool> GuardarAsync(string usuarioId, CodigoMoneda moneda, CancellationToken cancellationToken = default);
    }

    public sealed class MonedaVisualizacionService(
        AppDbContext context,
        ICompuertaDolarizacion compuerta,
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

            if (compuerta.MotivoDeBloqueo(context) is not null)
                return _cache = ContextoMonedaVisualizacion.NoDisponible;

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

        public async Task<bool> GuardarAsync(string usuarioId, CodigoMoneda moneda, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(usuarioId);
            if (!Enum.IsDefined(moneda))
                throw new ArgumentOutOfRangeException(nameof(moneda));
            if (compuerta.MotivoDeBloqueo(context) is not null)
                return false;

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
