using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace TheBuryProject.Data.Esquema
{
    /// <summary>Readiness: no listo mientras el esquema no sea compatible (la conexión actual la sigue controlando "sqlserver").</summary>
    public sealed class EsquemaHealthCheck(EstadoEsquema estado) : IHealthCheck
    {
        public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
            Task.FromResult(estado.EsCompatible ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy());
    }
}
