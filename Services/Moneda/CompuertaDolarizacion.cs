using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Decide si en esta instalación se puede activar o revaluar la dolarización (y operar caja, traslados y visualización en dólares).</summary>
    public interface ICompuertaDolarizacion
    {
        /// <summary>Null si se permite; si no, el motivo para mostrar.</summary>
        string? MotivoDeBloqueo(AppDbContext context);
    }

    /// <summary>
    /// A10 (T2): abre en el laboratorio (Development conectado a la base exclusiva de LocalDB) o en una instalación que un SuperAdmin autorizó
    /// explícitamente (<see cref="IInstalacionDolares"/>). Nunca por <c>Environment</c>, variable ni permiso. La reversión no pasa por esta compuerta.
    /// </summary>
    public sealed class CompuertaInstalacionDolares(IHostEnvironment entorno) : ICompuertaDolarizacion
    {
        public string? MotivoDeBloqueo(AppDbContext context) =>
            EsLaboratorio(entorno, context)
                ? null
                : ReglaInstalacionDolares.Evaluar(false, InstalacionDolares.LeerEstado(context), CapacidadDolares.OperarEnDolares);

        private static bool EsLaboratorio(IHostEnvironment entorno, AppDbContext context) =>
            entorno.IsDevelopment()
            && context.Database.IsSqlServer()
            && LaboratorioGuard.EsBaseDeLaboratorio(context.Database.GetConnectionString());
    }
}
