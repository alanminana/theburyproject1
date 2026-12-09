using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services.Moneda
{
    [Flags]
    public enum OperacionCreditoDolares
    {
        /// <summary>Confirmar un crédito nuevo en dólares: exige cotización vigente (C-02).</summary>
        Otorgar = 1,

        /// <summary>Cobrar una cuota de un crédito en dólares: admite una cotización vencida si un SuperAdmin la autoriza con motivo (C-01 B).</summary>
        Cobrar = 2
    }

    /// <summary>
    /// Autorización expresa de un SuperAdmin para cobrar con la última cotización válida cuando está vencida (C-01 B). Queda registrada en el
    /// cobro (<c>PagoCuota.TipoCambioVencido*</c>): usuario, motivo, fecha y la cotización usada. No sirve para otorgar.
    /// </summary>
    public sealed record AutorizacionCotizacionVencida(string Motivo, bool EsSuperAdmin)
    {
        public bool EsValida => EsSuperAdmin && !string.IsNullOrWhiteSpace(Motivo);
    }

    /// <summary>
    /// Compuerta de los créditos referenciados en dólares (fase 4, C-15). Todo camino que otorgue o cobre uno debe pasar por
    /// <see cref="AutorizarAsync"/> antes de guardar; además <see cref="CreditosDolaresSaveGuard"/> rechaza en el guardado cualquier
    /// intento que no haya pasado por acá. A10 (T2): abre en el laboratorio de la fase 4 (Development + bases de laboratorio de LocalDB) o en
    /// una instalación que un SuperAdmin autorizó explícitamente (<see cref="IInstalacionDolares"/>; cerrada por defecto, auditada). Ninguna
    /// variable, entorno ni permiso la habilita. Cobrar lo ya otorgado sobrevive a una revocación (<see cref="ReglaInstalacionDolares"/>).
    /// </summary>
    public interface ICompuertaCreditosDolarizados
    {
        /// <summary>Null si se permite; si no, el motivo para mostrar.</summary>
        Task<string?> MotivoDeBloqueoAsync(
            OperacionCreditoDolares operacion,
            AutorizacionCotizacionVencida? autorizacionVencida = null, CancellationToken cancellationToken = default);

        /// <summary>Verifica la compuerta y, si abre, autoriza ESTE contexto a guardar créditos en dólares. Lanza si está cerrada.</summary>
        Task AutorizarAsync(
            OperacionCreditoDolares operacion,
            AutorizacionCotizacionVencida? autorizacionVencida = null, CancellationToken cancellationToken = default);
    }

    public sealed class CompuertaCreditosDolarizados(
        IHostEnvironment entorno, IDolarCotizacionService cotizaciones, AppDbContext context) : ICompuertaCreditosDolarizados
    {
        public const string MotivoNoHabilitados = "Un SuperAdmin todavía no habilitó los créditos en dólares.";
        public const string MotivoLectoresPendientes =
            "Todavía hay código que lee deuda de créditos y no sabe manejar dólares (ver LectoresDeDeudaEnDolares).";
        public const string MotivoSinCotizacionVigente = "No hay una cotización oficial vigente del dólar.";
        public const string MotivoSinCotizacion = "Nunca hubo una cotización oficial válida del dólar: no se puede cobrar.";

        /// <summary>
        /// Regla pura de la compuerta (sin base de datos), para probarla sin infraestructura. <paramref name="motivoInstalacion"/> es el resultado de
        /// <see cref="ReglaInstalacionDolares.Evaluar"/> (null si la instalación puede operar en dólares).
        /// </summary>
        public static string? Evaluar(
            string? motivoInstalacion, bool habilitadosPorSuperAdmin, EstadoCotizacionDolar estadoCotizacion, int lectoresPendientes,
            OperacionCreditoDolares operacion = OperacionCreditoDolares.Otorgar, bool autorizacionVencidaValida = false,
            string? motivoCriterioContratos = null)
        {
            if (motivoInstalacion != null) return motivoInstalacion;
            // A10 (T7): sin cláusulas aprobadas (C-12) no se otorga ni se configura un crédito en dólares fuera del laboratorio. Cobrar lo ya otorgado no depende de eso.
            if (operacion == OperacionCreditoDolares.Otorgar && motivoCriterioContratos != null) return motivoCriterioContratos;
            if (lectoresPendientes > 0) return MotivoLectoresPendientes;
            // C-15: la habilitación (global y por plan) controla OTORGAR créditos nuevos. Deshabilitar nunca impide cobrar los ya otorgados.
            if (!habilitadosPorSuperAdmin && operacion == OperacionCreditoDolares.Otorgar) return MotivoNoHabilitados;

            return estadoCotizacion switch
            {
                EstadoCotizacionDolar.Vigente => null,
                // C-01 B: cobrar con la última válida vencida, solo con autorización expresa de un SuperAdmin; otorgar nunca.
                EstadoCotizacionDolar.Desactualizada when operacion == OperacionCreditoDolares.Cobrar && autorizacionVencidaValida => null,
                EstadoCotizacionDolar.SinCotizacion when operacion == OperacionCreditoDolares.Cobrar => MotivoSinCotizacion,
                _ => MotivoSinCotizacionVigente
            };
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
                    && LaboratorioGuard.BasesLaboratorioDolares.Contains(cadena.InitialCatalog, StringComparer.OrdinalIgnoreCase);
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public async Task<string?> MotivoDeBloqueoAsync(
            OperacionCreditoDolares operacion,
            AutorizacionCotizacionVencida? autorizacionVencida = null, CancellationToken cancellationToken = default)
        {
            var laboratorio = EsLaboratorioFase4(entorno.EnvironmentName, context.Database.IsSqlServer(), context.Database.GetConnectionString());
            var capacidad = operacion == OperacionCreditoDolares.Cobrar ? CapacidadDolares.CobrarCredito : CapacidadDolares.OtorgarCredito;
            var motivoInstalacion = laboratorio
                ? null
                : ReglaInstalacionDolares.Evaluar(false, await InstalacionDolares.LeerEstadoAsync(context, cancellationToken), capacidad);
            if (motivoInstalacion != null)
                return Evaluar(motivoInstalacion, false, EstadoCotizacionDolar.SinCotizacion, LectoresDeDeudaEnDolares.Pendientes, operacion);
            // A10 (T7): el criterio de contratos y pagarés (C-12) no depende de la base ni de la cotización: se decide antes de consultarlas.
            var motivoContratos = CriteriosPendientesDolares.Motivo(CriterioPendienteDolares.ContratosYPagares, laboratorio);
            if (operacion == OperacionCreditoDolares.Otorgar && motivoContratos != null)
                return motivoContratos;

            var habilitado = await context.ConfiguracionesMoneda.AsNoTracking()
                .Where(c => c.Id == ConfiguracionMoneda.IdUnico)
                .Select(c => c.CreditosEnDolaresHabilitados)
                .FirstOrDefaultAsync(cancellationToken);

            var estado = (await cotizaciones.ObtenerEstadoAsync(cancellationToken)).Efectiva.Estado;
            return Evaluar(null, habilitado, estado, LectoresDeDeudaEnDolares.Pendientes, operacion, autorizacionVencida?.EsValida == true, motivoContratos);
        }

        public async Task AutorizarAsync(
            OperacionCreditoDolares operacion,
            AutorizacionCotizacionVencida? autorizacionVencida = null, CancellationToken cancellationToken = default)
        {
            var motivo = await MotivoDeBloqueoAsync(operacion, autorizacionVencida, cancellationToken);
            if (motivo != null)
                throw new CreditoDolarizadoNoHabilitadoException(motivo);
            context.OperacionAutorizada |= operacion;
        }
    }
}
