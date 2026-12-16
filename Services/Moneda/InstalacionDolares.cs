using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Qué se quiere hacer en dólares. Cada capacidad tiene una sola regla, en <see cref="ReglaInstalacionDolares"/>.</summary>
    public enum CapacidadDolares
    {
        /// <summary>Activar o revaluar precios, caja en dólares, traslados, visualización: cualquier operación NUEVA en dólares.</summary>
        OperarEnDolares,

        /// <summary>Otorgar un crédito nuevo o pactar una venta en dólares.</summary>
        OtorgarCredito,

        /// <summary>Cobrar lo ya otorgado: sobrevive a una revocación si la instalación llegó a estar autorizada.</summary>
        CobrarCredito
    }

    /// <summary>Decisiones fiscales, contables o legales que NO tomó nadie todavía. Mientras estén pendientes su superficie sigue cerrada fuera del laboratorio.</summary>
    public enum CriterioPendienteDolares
    {
        /// <summary>C-12 (asesor legal): cláusulas del contrato y del pagaré de un crédito en dólares. Cierra otorgar créditos en dólares.</summary>
        ContratosYPagares,

        /// <summary>C-13 / VP-05 (contador): cotización y mención fiscal de la factura de una venta pactada en dólares. Cierra las ventas en dólares.</summary>
        FacturacionDeVentasEnDolares,

        /// <summary>C-13 / VP-06 (contador): tratamiento contable y fiscal de la diferencia de cambio. Cierra sus pantallas y reportes.</summary>
        DiferenciaDeCambio
    }

    public sealed record CriterioDolaresInfo(string Codigo, string Descripcion, string Decide, bool Resuelto);

    /// <summary>
    /// A10 (T7): registro único, en código, de los criterios fiscales, contables y legales pendientes. Todos nacen sin resolver. Cuando el propietario, el
    /// contador o el asesor legal decidan, una PR pone <c>Resuelto = true</c> citando la decisión: ninguna configuración, permiso ni autorización de la
    /// instalación lo hace. Hasta entonces la superficie queda abierta solo en el laboratorio. Ya bloqueadas por código aparte, sin depender de este registro:
    /// cuenta corriente, cheques y notas de crédito como medio de pago de una venta en dólares, cancelación anticipada (C-06), acuerdos de pago y
    /// refinanciaciones (C-09). Etapa 2: los pagos mixtos y las devoluciones de ventas en dólares (VP-07) ya no están bloqueados (decisiones 4 y 5).
    /// </summary>
    public static class CriteriosPendientesDolares
    {
        public static readonly IReadOnlyDictionary<CriterioPendienteDolares, CriterioDolaresInfo> Registro =
            new Dictionary<CriterioPendienteDolares, CriterioDolaresInfo>
            {
                [CriterioPendienteDolares.ContratosYPagares] = new("C-12", "contratos y pagarés de créditos en dólares", "asesor legal", false),
                [CriterioPendienteDolares.FacturacionDeVentasEnDolares] = new("C-13/VP-05", "factura y mención fiscal de ventas en dólares", "contador", false),
                [CriterioPendienteDolares.DiferenciaDeCambio] = new("C-13/VP-06", "diferencia de cambio", "contador", false)
            };

        /// <summary>Null si la superficie puede abrirse (laboratorio o criterio resuelto); si no, el motivo para mostrar.</summary>
        public static string? Motivo(CriterioPendienteDolares criterio, bool laboratorio)
        {
            if (laboratorio)
                return null;
            var info = Registro[criterio];
            return info.Resuelto
                ? null
                : $"Bloqueado hasta que el {info.Decide} defina el criterio de {info.Descripcion} ({info.Codigo}). Autorizar la instalación no lo habilita.";
        }
    }

    /// <summary>Autorización persistida de la instalación (A10, T1). <see cref="PrimeraAutorizacionUtc"/> no se borra al revocar.</summary>
    public sealed record EstadoAutorizacionDolares(
        bool Autorizada, string? CambiadaPor, DateTime? CambiadaUtc, DateTime? PrimeraAutorizacionUtc)
    {
        public static readonly EstadoAutorizacionDolares Cerrada = new(false, null, null, null);

        /// <summary>Estuvo autorizada alguna vez: puede haber créditos en dólares que seguir cobrando.</summary>
        public bool PuedeTenerOperaciones => PrimeraAutorizacionUtc != null;
    }

    public sealed record EventoAutorizacionDolares(DateTime FechaUtc, string Usuario, string Accion, string? Detalle);

    /// <summary>
    /// A10 (T2): LA regla de si esta instalación puede operar en dólares. Pura (sin base de datos ni entorno) para probarla sin infraestructura.
    /// <list type="bullet">
    /// <item>El laboratorio (Development + LocalDB de laboratorio) sigue abierto: es el entorno de pruebas de las fases 4.x.</item>
    /// <item>Cualquier otra instalación (producción incluida) solo abre con la autorización explícita guardada en la base. Nunca por
    /// <c>Environment</c>, variable o permiso.</item>
    /// <item>Revocar cierra lo nuevo; cobrar lo ya otorgado sigue abierto si alguna vez estuvo autorizada.</item>
    /// </list>
    /// Las superficies con criterio fiscal, contable o legal pendiente NO usan esta regla: ver <see cref="CriteriosPendientesDolares"/>.
    /// </summary>
    public static class ReglaInstalacionDolares
    {
        public const string MotivoNoAutorizada =
            "Esta instalación no está autorizada para operar en dólares. Un SuperAdmin debe autorizarla explícitamente (Configuración → Créditos en dólares).";

        public const string MotivoRevocada =
            "La autorización de esta instalación para operar en dólares fue revocada: solo se pueden cobrar los créditos en dólares ya otorgados.";

        public static string? Evaluar(bool laboratorio, EstadoAutorizacionDolares estado, CapacidadDolares capacidad)
        {
            if (laboratorio || estado.Autorizada)
                return null;
            if (capacidad == CapacidadDolares.CobrarCredito && estado.PuedeTenerOperaciones)
                return null;
            return estado.PuedeTenerOperaciones ? MotivoRevocada : MotivoNoAutorizada;
        }
    }

    /// <summary>
    /// A10 (T1/T2): autorización explícita de la instalación para operar en dólares y regla única que consumen las compuertas. Todo nace cerrado.
    /// Solo un SuperAdmin la cambia (rol verificado en el servidor), con motivo y la declaración de que existen las aprobaciones que corresponden;
    /// cada cambio queda auditado. No habilita las superficies con criterio fiscal, contable o legal pendiente (<see cref="CriteriosPendientesDolares"/>).
    /// </summary>
    public interface IInstalacionDolares
    {
        /// <summary>¿Es el laboratorio de dolarización (Development + base exclusiva de LocalDB)? No consulta la base.</summary>
        bool EsLaboratorio();

        /// <summary>
        /// Null si la superficie del <paramref name="criterio"/> puede abrirse; si no, el motivo. Abre en el laboratorio o con el criterio resuelto en
        /// <see cref="CriteriosPendientesDolares"/>; la autorización de la instalación NO la abre.
        /// </summary>
        string? MotivoCriterioPendiente(CriterioPendienteDolares criterio);

        EstadoAutorizacionDolares ObtenerEstado();
        Task<EstadoAutorizacionDolares> ObtenerEstadoAsync(CancellationToken cancellationToken = default);

        /// <summary>Null si se puede; si no, el motivo para mostrar.</summary>
        string? MotivoDeBloqueo(CapacidadDolares capacidad);

        Task<string?> MotivoDeBloqueoAsync(CapacidadDolares capacidad, CancellationToken cancellationToken = default);

        /// <summary>Solo SuperAdmin. <paramref name="declaraAprobaciones"/> debe ser true: quien autoriza declara que cuenta con las aprobaciones que corresponden.</summary>
        Task AutorizarAsync(string motivo, bool declaraAprobaciones, CancellationToken cancellationToken = default);

        /// <summary>Solo SuperAdmin. Cierra lo nuevo; cobrar los créditos en dólares ya otorgados sigue permitido.</summary>
        Task RevocarAsync(string motivo, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<EventoAutorizacionDolares>> ListarHistorialAsync(int cantidad = 20, CancellationToken cancellationToken = default);
    }

    public sealed class InstalacionDolares(
        IHostEnvironment entorno, AppDbContext context, ICurrentUserService usuario, ISeguridadAuditoriaService auditoria) : IInstalacionDolares
    {
        public const string ModuloAuditoria = "moneda";
        public const string AccionAutorizar = "AutorizacionInstalacionDolares";
        public const string AccionRevocar = "RevocacionInstalacionDolares";
        public const string MotivoSoloSuperAdmin = "Solo un SuperAdmin puede autorizar o revocar las operaciones en dólares de esta instalación.";
        public const string MotivoSinDeclaracion = "Para autorizar tenés que declarar que contás con las aprobaciones del propietario, el contador y el asesor legal que correspondan.";

        // Una lectura por alcance (pedido): la regla se consulta varias veces por pantalla. Autorizar y revocar la invalidan.
        private EstadoAutorizacionDolares? _estado;

        public bool EsLaboratorio() => CompuertaCreditosDolarizados.EsLaboratorioFase4(
            entorno.EnvironmentName, context.Database.IsSqlServer(), context.Database.GetConnectionString());

        public string? MotivoCriterioPendiente(CriterioPendienteDolares criterio) => CriteriosPendientesDolares.Motivo(criterio, EsLaboratorio());

        public EstadoAutorizacionDolares ObtenerEstado() => _estado ??= LeerEstado(context);

        public async Task<EstadoAutorizacionDolares> ObtenerEstadoAsync(CancellationToken cancellationToken = default) =>
            _estado ??= await LeerEstadoAsync(context, cancellationToken);

        public string? MotivoDeBloqueo(CapacidadDolares capacidad) =>
            EsLaboratorio() ? null : ReglaInstalacionDolares.Evaluar(false, ObtenerEstado(), capacidad);

        public async Task<string?> MotivoDeBloqueoAsync(CapacidadDolares capacidad, CancellationToken cancellationToken = default) =>
            EsLaboratorio() ? null : ReglaInstalacionDolares.Evaluar(false, await ObtenerEstadoAsync(cancellationToken), capacidad);

        /// <summary>
        /// Lectura de una sola fila, sin seguimiento. Falla CERRADO: sin fila (base sin configurar) o si la base no responde, la instalación está
        /// cerrada. Una compuerta nunca abre por no poder leer su propia autorización.
        /// </summary>
        public static EstadoAutorizacionDolares LeerEstado(AppDbContext context)
        {
            try
            {
                return context.ConfiguracionesMoneda.AsNoTracking().Where(c => c.Id == ConfiguracionMoneda.IdUnico)
                    .Select(Proyeccion).FirstOrDefault() ?? EstadoAutorizacionDolares.Cerrada;
            }
            catch (Exception ex) when (ex is DbException or InvalidOperationException or PlatformNotSupportedException)
            {
                return EstadoAutorizacionDolares.Cerrada;
            }
        }

        public static async Task<EstadoAutorizacionDolares> LeerEstadoAsync(AppDbContext context, CancellationToken cancellationToken = default)
        {
            try
            {
                return await context.ConfiguracionesMoneda.AsNoTracking().Where(c => c.Id == ConfiguracionMoneda.IdUnico)
                    .Select(Proyeccion).FirstOrDefaultAsync(cancellationToken) ?? EstadoAutorizacionDolares.Cerrada;
            }
            catch (Exception ex) when (ex is DbException or InvalidOperationException or PlatformNotSupportedException)
            {
                return EstadoAutorizacionDolares.Cerrada;
            }
        }

        private static readonly System.Linq.Expressions.Expression<Func<ConfiguracionMoneda, EstadoAutorizacionDolares>> Proyeccion =
            c => new EstadoAutorizacionDolares(
                c.InstalacionDolaresAutorizada, c.InstalacionDolaresCambiadaPor, c.InstalacionDolaresCambiadaUtc, c.InstalacionDolaresPrimeraAutorizacionUtc);

        public Task AutorizarAsync(string motivo, bool declaraAprobaciones, CancellationToken cancellationToken = default)
        {
            ExigirSuperAdminYMotivo(motivo);
            if (!declaraAprobaciones)
                throw new ArgumentException(MotivoSinDeclaracion);
            return CambiarAsync(true, motivo, cancellationToken);
        }

        public Task RevocarAsync(string motivo, CancellationToken cancellationToken = default)
        {
            ExigirSuperAdminYMotivo(motivo);
            return CambiarAsync(false, motivo, cancellationToken);
        }

        private async Task CambiarAsync(bool autorizar, string motivo, CancellationToken cancellationToken)
        {
            var config = await context.ConfiguracionesMoneda.FirstOrDefaultAsync(c => c.Id == ConfiguracionMoneda.IdUnico, cancellationToken)
                ?? throw new InvalidOperationException("No existe la configuración monetaria.");
            if (config.InstalacionDolaresAutorizada == autorizar)
                return;

            var quien = usuario.GetUsername();
            var ahora = DateTime.UtcNow;
            config.InstalacionDolaresAutorizada = autorizar;
            config.InstalacionDolaresCambiadaPor = quien;
            config.InstalacionDolaresCambiadaUtc = ahora;
            if (autorizar)
                config.InstalacionDolaresPrimeraAutorizacionUtc ??= ahora;
            config.UpdatedAt = ahora;
            config.UpdatedBy = quien;

            auditoria.AgregarEvento(ModuloAuditoria, autorizar ? AccionAutorizar : AccionRevocar, nameof(ConfiguracionMoneda),
                autorizar
                    ? $"Autorizó esta instalación a operar en dólares. Motivo: {motivo.Trim()}. Declaró contar con las aprobaciones del propietario, el contador y el asesor legal que correspondan. " +
                      "Siguen bloqueadas las operaciones con criterio fiscal, contable o legal pendiente."
                    : $"Revocó la autorización de esta instalación para operar en dólares. Motivo: {motivo.Trim()}. Los créditos en dólares ya otorgados se siguen cobrando.");

            // Única puerta de escritura de los campos de autorización: CreditosDolaresSaveGuard rechaza cualquier otra.
            context.CambioAutorizacionInstalacionDolaresPermitido = true;
            try
            {
                await context.SaveChangesAsync(cancellationToken);   // el cambio y su auditoría se guardan juntos
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new InvalidOperationException("Otro usuario modificó la configuración monetaria al mismo tiempo. Revisá el estado actual y volvé a intentarlo.");
            }
            finally
            {
                context.CambioAutorizacionInstalacionDolaresPermitido = false;
                _estado = null;
            }
        }

        public async Task<IReadOnlyList<EventoAutorizacionDolares>> ListarHistorialAsync(int cantidad = 20, CancellationToken cancellationToken = default) =>
            await context.SeguridadEventosAuditoria.AsNoTracking()
                .Where(e => e.Modulo == ModuloAuditoria && (e.Accion == AccionAutorizar || e.Accion == AccionRevocar))
                .OrderByDescending(e => e.FechaEvento).Take(Math.Clamp(cantidad, 1, 100))
                .Select(e => new EventoAutorizacionDolares(e.FechaEvento, e.UsuarioNombre, e.Accion, e.Detalle))
                .ToListAsync(cancellationToken);

        private void ExigirSuperAdminYMotivo(string motivo)
        {
            if (!usuario.IsInRole(Roles.SuperAdmin))
                throw new UnauthorizedAccessException(MotivoSoloSuperAdmin);
            if (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length < 5)
                throw new ArgumentException("Indicá el motivo del cambio (al menos 5 caracteres).");
            if (motivo.Trim().Length > 300)
                throw new ArgumentException("El motivo no puede superar los 300 caracteres.");
        }
    }
}
