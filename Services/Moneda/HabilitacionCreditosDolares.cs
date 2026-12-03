using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Fase 4.5 (C-15): permiso específico para otorgar créditos NUEVOS en dólares. Cobrar los ya otorgados no lo requiere.</summary>
    public static class PermisoCreditosDolares
    {
        public const string Modulo = "creditos";
        public const string Accion = "otorgardolarizado";
        public const string MotivoSinPermiso = "No tenés el permiso para otorgar créditos en dólares (creditos.otorgardolarizado).";
        public const string MotivoGlobalDeshabilitado = "Los créditos en dólares no están habilitados: solo un SuperAdmin puede habilitarlos.";
        public const string MotivoSoloSuperAdmin = "Solo un SuperAdmin puede habilitar o deshabilitar los créditos en dólares.";

        public static string MotivoPlanNoHabilitado(int cuotas) =>
            $"El plan de {cuotas} cuota{(cuotas == 1 ? "" : "s")} no admite créditos en dólares (habilitación por plan, C-15).";
    }

    public sealed record PlanCreditoDolares(int Id, int CantidadCuotas, bool Activo, bool PermiteDolares);

    public sealed record EventoHabilitacionDolares(DateTime FechaUtc, string Usuario, string Accion, string? Detalle);

    public sealed record EstadoHabilitacionDolares(
        bool GlobalHabilitado, bool EsLaboratorio, string? MotivoCompuertaOtorgar, IReadOnlyList<PlanCreditoDolares> Planes,
        IReadOnlyList<EventoHabilitacionDolares> Historial);

    /// <summary>
    /// Fase 4.5 (C-15): habilitación de los créditos en dólares. Todo nace desactivado. La habilitación global y la de cada plan solo la cambia un SuperAdmin
    /// (rol verificado en el servidor), con motivo y auditoría. La habilitación controla OTORGAR créditos nuevos; nunca impide cobrar los ya otorgados.
    /// Fuera del laboratorio la compuerta sigue cerrada por código, haga lo que haga esta configuración.
    /// </summary>
    public interface IHabilitacionCreditosDolares
    {
        /// <summary>Null si el usuario actual puede otorgar un crédito en dólares con <paramref name="cantidadCuotas"/> cuotas (permiso + global + plan); si no, el motivo.</summary>
        Task<string?> MotivoParaOtorgarAsync(int? cantidadCuotas, CancellationToken cancellationToken = default);

        Task<EstadoHabilitacionDolares> ObtenerEstadoAsync(CancellationToken cancellationToken = default);
        Task CambiarGlobalAsync(bool habilitar, string motivo, CancellationToken cancellationToken = default);
        Task CambiarPlanAsync(int planId, bool permiteDolares, string motivo, CancellationToken cancellationToken = default);
    }

    public sealed class HabilitacionCreditosDolares(
        AppDbContext context, ICurrentUserService usuario, ISeguridadAuditoriaService auditoria, ICompuertaCreditosDolarizados? compuerta = null,
        ILaboratorioDolares? laboratorio = null) : IHabilitacionCreditosDolares
    {
        public const string ModuloAuditoria = "creditos";
        public const string AccionGlobal = "HabilitacionCreditosDolares";
        public const string AccionPlan = "HabilitacionPlanDolares";

        public async Task<string?> MotivoParaOtorgarAsync(int? cantidadCuotas, CancellationToken cancellationToken = default)
        {
            if (!usuario.HasPermission(PermisoCreditosDolares.Modulo, PermisoCreditosDolares.Accion))
                return PermisoCreditosDolares.MotivoSinPermiso;
            if (!await GlobalHabilitadoAsync(cancellationToken))
                return PermisoCreditosDolares.MotivoGlobalDeshabilitado;
            if (cantidadCuotas is not int cuotas)
                return await context.ConfiguracionCreditoPersonalCuotas.AsNoTracking().AnyAsync(p => p.Activo && p.PermiteDolares, cancellationToken)
                    ? null
                    : "Ningún plan admite créditos en dólares todavía (habilitación por plan, C-15).";

            var planHabilitado = await context.ConfiguracionCreditoPersonalCuotas.AsNoTracking()
                .AnyAsync(p => p.CantidadCuotas == cuotas && p.Activo && p.PermiteDolares, cancellationToken);
            return planHabilitado ? null : PermisoCreditosDolares.MotivoPlanNoHabilitado(cuotas);
        }

        private Task<bool> GlobalHabilitadoAsync(CancellationToken cancellationToken) =>
            context.ConfiguracionesMoneda.AsNoTracking()
                .Where(c => c.Id == ConfiguracionMoneda.IdUnico)
                .Select(c => c.CreditosEnDolaresHabilitados)
                .FirstOrDefaultAsync(cancellationToken);

        public async Task<EstadoHabilitacionDolares> ObtenerEstadoAsync(CancellationToken cancellationToken = default)
        {
            var planes = await context.ConfiguracionCreditoPersonalCuotas.AsNoTracking()
                .OrderBy(p => p.Orden).ThenBy(p => p.CantidadCuotas)
                .Select(p => new PlanCreditoDolares(p.Id, p.CantidadCuotas, p.Activo, p.PermiteDolares))
                .ToListAsync(cancellationToken);
            var historial = await context.SeguridadEventosAuditoria.AsNoTracking()
                .Where(e => e.Modulo == ModuloAuditoria && (e.Accion == AccionGlobal || e.Accion == AccionPlan))
                .OrderByDescending(e => e.FechaEvento).Take(20)
                .Select(e => new EventoHabilitacionDolares(e.FechaEvento, e.UsuarioNombre, e.Accion, e.Detalle))
                .ToListAsync(cancellationToken);
            var motivo = compuerta is null ? CompuertaCreditosDolarizados.MotivoFueraDelLaboratorio
                : await compuerta.MotivoDeBloqueoAsync(OperacionCreditoDolares.Otorgar, null, cancellationToken);
            return new EstadoHabilitacionDolares(await GlobalHabilitadoAsync(cancellationToken), laboratorio?.EsLaboratorio() == true, motivo, planes, historial);
        }

        public async Task CambiarGlobalAsync(bool habilitar, string motivo, CancellationToken cancellationToken = default)
        {
            ExigirSuperAdminYMotivo(motivo);
            var config = await context.ConfiguracionesMoneda.FirstOrDefaultAsync(c => c.Id == ConfiguracionMoneda.IdUnico, cancellationToken)
                ?? throw new InvalidOperationException("No existe la configuración monetaria.");
            if (config.CreditosEnDolaresHabilitados == habilitar)
                return;

            config.CreditosEnDolaresHabilitados = habilitar;
            auditoria.AgregarEvento(ModuloAuditoria, AccionGlobal, nameof(ConfiguracionMoneda),
                $"{(habilitar ? "Habilitó" : "Deshabilitó")} el otorgamiento de créditos en dólares. Motivo: {motivo.Trim()}. " +
                (habilitar ? "" : "Los créditos en dólares ya otorgados se siguen cobrando."));
            await context.SaveChangesAsync(cancellationToken);   // el cambio y su auditoría se guardan juntos
        }

        public async Task CambiarPlanAsync(int planId, bool permiteDolares, string motivo, CancellationToken cancellationToken = default)
        {
            ExigirSuperAdminYMotivo(motivo);
            var plan = await context.ConfiguracionCreditoPersonalCuotas.FirstOrDefaultAsync(p => p.Id == planId, cancellationToken)
                ?? throw new KeyNotFoundException("No existe el plan indicado.");
            if (plan.PermiteDolares == permiteDolares)
                return;

            plan.PermiteDolares = permiteDolares;
            auditoria.AgregarEvento(ModuloAuditoria, AccionPlan, nameof(ConfiguracionCreditoPersonalCuota),
                $"Plan de {plan.CantidadCuotas} cuotas (id {plan.Id}): {(permiteDolares ? "admite" : "ya no admite")} créditos en dólares. Motivo: {motivo.Trim()}.");
            await context.SaveChangesAsync(cancellationToken);
        }

        private void ExigirSuperAdminYMotivo(string motivo)
        {
            if (!usuario.IsInRole(Roles.SuperAdmin))
                throw new UnauthorizedAccessException(PermisoCreditosDolares.MotivoSoloSuperAdmin);
            if (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length < 5)
                throw new ArgumentException("Indicá el motivo del cambio (al menos 5 caracteres).");
            if (motivo.Trim().Length > 300)
                throw new ArgumentException("El motivo no puede superar los 300 caracteres.");
        }
    }
}
