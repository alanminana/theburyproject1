using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Qué se le puede ofrecer al usuario en el asistente de ventas respecto de un crédito en dólares (solo vista: el servidor revalida todo al guardar).</summary>
    /// <param name="Disponible">La compuerta está abierta, hay cotización vigente y el usuario es SuperAdmin.</param>
    /// <param name="Motivo">Por qué no está disponible (para mostrar), o null.</param>
    public sealed record OfertaCreditoDolares(bool Disponible, string? Motivo, CotizacionDeuda? Cotizacion);

    public interface IOfertaCreditoDolaresService
    {
        Task<OfertaCreditoDolares> ObtenerAsync(bool esSuperAdmin, CancellationToken cancellationToken = default);
    }

    public sealed class OfertaCreditoDolaresService(
        ICompuertaCreditosDolarizados compuerta, ICotizacionDeudaProvider cotizaciones, IHabilitacionCreditosDolares? habilitacion = null)
        : IOfertaCreditoDolaresService
    {
        /// <summary>C-15: otorgar exige el permiso específico (antes, el rol SuperAdmin).</summary>
        public const string MotivoSoloSuperAdmin = PermisoCreditosDolares.MotivoSinPermiso;

        public async Task<OfertaCreditoDolares> ObtenerAsync(bool esSuperAdmin, CancellationToken cancellationToken = default)
        {
            var motivo = await compuerta.MotivoDeBloqueoAsync(OperacionCreditoDolares.Otorgar, null, cancellationToken);
            if (motivo is not null)
                return new OfertaCreditoDolares(false, motivo, null);
            if (!esSuperAdmin)
                return new OfertaCreditoDolares(false, MotivoSoloSuperAdmin, null);
            // C-15: permiso específico, habilitación global y al menos un plan que admita dólares (el plan elegido se revalida al otorgar).
            if (habilitacion is not null && await habilitacion.MotivoParaOtorgarAsync(null, cancellationToken) is { } motivoHabilitacion)
                return new OfertaCreditoDolares(false, motivoHabilitacion, null);

            var cotizacion = await cotizaciones.ObtenerAsync(cancellationToken);
            return cotizacion is { Estado: EstadoCotizacionDolar.Vigente }
                ? new OfertaCreditoDolares(true, null, cotizacion)
                : new OfertaCreditoDolares(false, CompuertaCreditosDolarizados.MotivoSinCotizacionVigente, null);
        }
    }
}
