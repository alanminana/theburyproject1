using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Decide si en esta instalación se puede activar o revaluar la dolarización.</summary>
    public interface ICompuertaDolarizacion
    {
        /// <summary>Null si se permite; si no, el motivo para mostrar.</summary>
        string? MotivoDeBloqueo(AppDbContext context);
    }

    /// <summary>
    /// Hasta completar la integración comercial (fase 3), la activación y la revaluación solo funcionan en el
    /// laboratorio: Development conectado a la base exclusiva de LocalDB. Está en el código a propósito: ninguna
    /// configuración ni permiso lo habilita en otra instalación. La reversión no pasa por esta compuerta.
    /// </summary>
    public sealed class CompuertaSoloLaboratorio(IHostEnvironment entorno) : ICompuertaDolarizacion
    {
        public const string Motivo =
            "La activación está bloqueada fuera del laboratorio hasta completar la integración con ventas, " +
            "presupuestos, compras, devoluciones y reportes.";

        public string? MotivoDeBloqueo(AppDbContext context) =>
            entorno.IsDevelopment()
            && context.Database.IsSqlServer()
            && LaboratorioGuard.EsBaseDeLaboratorio(context.Database.GetConnectionString())
                ? null
                : Motivo;
    }
}
