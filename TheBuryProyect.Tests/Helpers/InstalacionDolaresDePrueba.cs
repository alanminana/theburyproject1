using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Helpers;

/// <summary>
/// A10: doble de <see cref="IInstalacionDolares"/> para pruebas que no ejercitan la autorización (solo consumen la regla). <paramref name="laboratorio"/> abre
/// todas las superficies con criterio pendiente; <paramref name="criteriosResueltos"/> abre solo esos criterios. Los cambios de autorización no existen acá.
/// </summary>
internal sealed class InstalacionDolaresDePrueba(
    bool laboratorio = true, bool autorizada = false, params CriterioPendienteDolares[] criteriosResueltos) : IInstalacionDolares
{
    public bool EsLaboratorio() => laboratorio;

    public string? MotivoCriterioPendiente(CriterioPendienteDolares criterio) =>
        laboratorio || criteriosResueltos.Contains(criterio) ? null : CriteriosPendientesDolares.Motivo(criterio, false);

    public EstadoAutorizacionDolares ObtenerEstado() =>
        autorizada ? new EstadoAutorizacionDolares(true, "prueba", DateTime.UtcNow, DateTime.UtcNow) : EstadoAutorizacionDolares.Cerrada;

    public Task<EstadoAutorizacionDolares> ObtenerEstadoAsync(CancellationToken cancellationToken = default) => Task.FromResult(ObtenerEstado());

    public string? MotivoDeBloqueo(CapacidadDolares capacidad) => ReglaInstalacionDolares.Evaluar(laboratorio, ObtenerEstado(), capacidad);

    public Task<string?> MotivoDeBloqueoAsync(CapacidadDolares capacidad, CancellationToken cancellationToken = default) =>
        Task.FromResult(MotivoDeBloqueo(capacidad));

    public Task AutorizarAsync(string motivo, bool declaraAprobaciones, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task RevocarAsync(string motivo, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<IReadOnlyList<EventoAutorizacionDolares>> ListarHistorialAsync(int cantidad = 20, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<EventoAutorizacionDolares>>([]);
}
