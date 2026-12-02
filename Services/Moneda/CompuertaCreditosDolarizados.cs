using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// Compuerta de los créditos referenciados en dólares (fase 4, C-15). Todo camino que otorgue o cobre uno debe pasar por
    /// <see cref="AutorizarAsync"/> antes de guardar; además <see cref="CreditosDolaresSaveGuard"/> rechaza en el guardado cualquier
    /// intento que no haya pasado por acá. Mientras C-00 (legal) y C-13 (contador) estén pendientes, solo abre en el laboratorio de la
    /// fase 4 (Development + base <see cref="LaboratorioGuard.BaseFase4"/> de LocalDB). El código lo fija: ninguna configuración ni
    /// permiso lo habilita en otra instalación.
    /// </summary>
    public interface ICompuertaCreditosDolarizados
    {
        /// <summary>Null si se permite; si no, el motivo para mostrar.</summary>
        Task<string?> MotivoDeBloqueoAsync(AppDbContext context, CancellationToken cancellationToken = default);

        /// <summary>Verifica la compuerta y, si abre, autoriza ESTE contexto a guardar créditos en dólares. Lanza si está cerrada.</summary>
        Task AutorizarAsync(AppDbContext context, CancellationToken cancellationToken = default);
    }

    public sealed class CompuertaCreditosDolarizados(IHostEnvironment entorno, IDolarCotizacionService cotizaciones) : ICompuertaCreditosDolarizados
    {
        public const string MotivoFueraDelLaboratorio =
            "Los créditos en dólares solo están disponibles en el laboratorio de la fase 4 hasta la aprobación legal y contable.";
        public const string MotivoNoHabilitados = "Un SuperAdmin todavía no habilitó los créditos en dólares.";
        public const string MotivoLectoresPendientes =
            "Todavía hay código que lee deuda de créditos y no sabe manejar dólares (ver LectoresDeDeudaEnDolares).";
        public const string MotivoSinCotizacionVigente = "No hay una cotización oficial vigente del dólar.";

        /// <summary>Regla pura de la compuerta (sin base de datos), para probarla sin infraestructura.</summary>
        public static string? Evaluar(
            bool esLaboratorioFase4, bool habilitadosPorSuperAdmin, EstadoCotizacionDolar estadoCotizacion, int lectoresPendientes)
        {
            if (!esLaboratorioFase4) return MotivoFueraDelLaboratorio;
            if (lectoresPendientes > 0) return MotivoLectoresPendientes;
            if (!habilitadosPorSuperAdmin) return MotivoNoHabilitados;
            if (estadoCotizacion != EstadoCotizacionDolar.Vigente) return MotivoSinCotizacionVigente;
            return null;
        }

        public static bool EsLaboratorioFase4(string entornoNombre, bool esSqlServer, string? connectionString)
        {
            if (!string.Equals(entornoNombre, Environments.Development, StringComparison.OrdinalIgnoreCase) || !esSqlServer
                || string.IsNullOrWhiteSpace(connectionString))
                return false;
            try
            {
                var cadena = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString);
                return string.Equals(cadena.DataSource, LaboratorioGuard.ServidorExclusivo, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(cadena.InitialCatalog, LaboratorioGuard.BaseFase4, StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public async Task<string?> MotivoDeBloqueoAsync(AppDbContext context, CancellationToken cancellationToken = default)
        {
            if (!EsLaboratorioFase4(entorno.EnvironmentName, context.Database.IsSqlServer(), context.Database.GetConnectionString()))
                return Evaluar(false, false, EstadoCotizacionDolar.SinCotizacion, LectoresDeDeudaEnDolares.Pendientes);

            var habilitado = await context.ConfiguracionesMoneda.AsNoTracking()
                .Where(c => c.Id == ConfiguracionMoneda.IdUnico)
                .Select(c => c.CreditosEnDolaresHabilitados)
                .FirstOrDefaultAsync(cancellationToken);

            var estado = (await cotizaciones.ObtenerEstadoAsync(cancellationToken)).Efectiva.Estado;
            return Evaluar(true, habilitado, estado, LectoresDeDeudaEnDolares.Pendientes);
        }

        public async Task AutorizarAsync(AppDbContext context, CancellationToken cancellationToken = default)
        {
            var motivo = await MotivoDeBloqueoAsync(context, cancellationToken);
            if (motivo != null)
                throw new CreditoDolarizadoNoHabilitadoException(motivo);
            context.CreditosEnDolaresAutorizados = true;
        }
    }
}
