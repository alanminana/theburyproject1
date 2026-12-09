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

        public static string MotivoPlanSinTasa(int cuotas) =>
            $"El plan de {cuotas} cuota{(cuotas == 1 ? "" : "s")} no tiene configurada la tasa para créditos en dólares: un SuperAdmin debe cargarla (no se usa la de pesos).";

        public static string MotivoPlanNoHabilitado(int cuotas) =>
            $"El plan de {cuotas} cuota{(cuotas == 1 ? "" : "s")} no admite créditos en dólares (habilitación por plan, C-15).";
    }

    public sealed record PlanCreditoDolares(
        int Id, int CantidadCuotas, bool Activo, bool PermiteDolares,
        decimal? TasaMensualUsd = null, decimal? GastosAdministrativosDolares = null, bool FinanciarGastosDolares = false);

    /// <summary>Fase 4.7: condiciones de los créditos en dólares de un plan (independientes de las de pesos). La tasa es obligatoria para otorgar.</summary>
    public sealed record CondicionesPlanDolares(int PlanId, int CantidadCuotas, decimal TasaMensualUsd, decimal GastosAdministrativosPesos, bool FinanciarGastos);

    public sealed record EventoHabilitacionDolares(DateTime FechaUtc, string Usuario, string Accion, string? Detalle);

    public sealed record EstadoHabilitacionDolares(
        bool GlobalHabilitado, bool EsLaboratorio, string? MotivoCompuertaOtorgar, IReadOnlyList<PlanCreditoDolares> Planes,
        IReadOnlyList<EventoHabilitacionDolares> Historial,
        EstadoAutorizacionDolares? Instalacion = null, IReadOnlyList<EventoAutorizacionDolares>? HistorialInstalacion = null)
    {
        /// <summary>A10: autorización de la instalación (cerrada si no se informó).</summary>
        public EstadoAutorizacionDolares AutorizacionInstalacion => Instalacion ?? EstadoAutorizacionDolares.Cerrada;

        public IReadOnlyList<EventoAutorizacionDolares> EventosInstalacion => HistorialInstalacion ?? [];
    }

    /// <summary>
    /// Fase 4.5 (C-15): habilitación de los créditos en dólares. Todo nace desactivado. La habilitación global y la de cada plan solo la cambia un SuperAdmin
    /// (rol verificado en el servidor), con motivo y auditoría. La habilitación controla OTORGAR créditos nuevos; nunca impide cobrar los ya otorgados.
    /// Esta habilitación no alcanza sola: la instalación además debe estar autorizada (<see cref="IInstalacionDolares"/>) o ser el laboratorio.
    /// </summary>
    public interface IHabilitacionCreditosDolares
    {
        /// <summary>Null si el usuario actual puede otorgar un crédito en dólares con <paramref name="cantidadCuotas"/> cuotas (permiso + global + plan); si no, el motivo.</summary>
        Task<string?> MotivoParaOtorgarAsync(int? cantidadCuotas, CancellationToken cancellationToken = default);

        /// <summary>
        /// Fase 4.9 (C-15 ajustada): como <see cref="MotivoParaOtorgarAsync"/> pero SIN el permiso del usuario actual (habilitación global y plan).
        /// Lo usa la confirmación de un crédito cuyas condiciones ya autorizó alguien con el permiso. Por defecto (dobles de prueba) es la regla
        /// completa, que también exige el permiso.
        /// </summary>
        Task<string?> MotivoHabilitacionSinPermisoAsync(int cantidadCuotas, CancellationToken cancellationToken = default) =>
            MotivoParaOtorgarAsync(cantidadCuotas, cancellationToken);

        Task<EstadoHabilitacionDolares> ObtenerEstadoAsync(CancellationToken cancellationToken = default);
        Task CambiarGlobalAsync(bool habilitar, string motivo, CancellationToken cancellationToken = default);
        Task CambiarPlanAsync(int planId, bool permiteDolares, string motivo, CancellationToken cancellationToken = default);

        /// <summary>Fase 4.7: condiciones en dólares del plan de <paramref name="cantidadCuotas"/> cuotas, o null si no está habilitado o no tiene tasa.</summary>
        Task<CondicionesPlanDolares?> ObtenerCondicionesAsync(int cantidadCuotas, CancellationToken cancellationToken = default);

        /// <summary>Fase 4.7: cambia tasa, gastos y financiación de gastos en dólares de un plan. Solo SuperAdmin, con motivo, auditado. No altera créditos otorgados.</summary>
        Task CambiarCondicionesPlanAsync(int planId, decimal? tasaMensualUsd, decimal? gastosAdministrativosDolares, bool financiarGastos, string motivo,
            CancellationToken cancellationToken = default);
    }

    public sealed class HabilitacionCreditosDolares(
        AppDbContext context, ICurrentUserService usuario, ISeguridadAuditoriaService auditoria, ICompuertaCreditosDolarizados? compuerta = null,
        IInstalacionDolares? instalacion = null) : IHabilitacionCreditosDolares
    {
        public const string ModuloAuditoria = "creditos";
        public const string AccionGlobal = "HabilitacionCreditosDolares";
        public const string AccionPlan = "HabilitacionPlanDolares";
        public const string AccionCondiciones = "CondicionesPlanDolares";

        public async Task<string?> MotivoParaOtorgarAsync(int? cantidadCuotas, CancellationToken cancellationToken = default)
        {
            if (!usuario.HasPermission(PermisoCreditosDolares.Modulo, PermisoCreditosDolares.Accion))
                return PermisoCreditosDolares.MotivoSinPermiso;
            return await MotivoGlobalYPlanAsync(cantidadCuotas, cancellationToken);
        }

        public Task<string?> MotivoHabilitacionSinPermisoAsync(int cantidadCuotas, CancellationToken cancellationToken = default) =>
            MotivoGlobalYPlanAsync(cantidadCuotas, cancellationToken);

        private async Task<string?> MotivoGlobalYPlanAsync(int? cantidadCuotas, CancellationToken cancellationToken)
        {
            if (!await GlobalHabilitadoAsync(cancellationToken))
                return PermisoCreditosDolares.MotivoGlobalDeshabilitado;
            if (cantidadCuotas is not int cuotas)
                return await context.ConfiguracionCreditoPersonalCuotas.AsNoTracking()
                        .AnyAsync(p => p.Activo && p.PermiteDolares && p.TasaMensualUsd != null, cancellationToken)
                    ? null
                    : "Ningún plan admite créditos en dólares con tasa configurada todavía (habilitación y condiciones por plan).";

            var plan = await context.ConfiguracionCreditoPersonalCuotas.AsNoTracking()
                .Where(p => p.CantidadCuotas == cuotas && p.Activo && p.PermiteDolares)
                .Select(p => new { p.TasaMensualUsd })
                .FirstOrDefaultAsync(cancellationToken);
            if (plan is null)
                return PermisoCreditosDolares.MotivoPlanNoHabilitado(cuotas);
            return plan.TasaMensualUsd is null ? PermisoCreditosDolares.MotivoPlanSinTasa(cuotas) : null;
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
                .Select(p => new PlanCreditoDolares(p.Id, p.CantidadCuotas, p.Activo, p.PermiteDolares,
                    p.TasaMensualUsd, p.GastosAdministrativosDolares, p.FinanciarGastosDolares))
                .ToListAsync(cancellationToken);
            var historial = await context.SeguridadEventosAuditoria.AsNoTracking()
                .Where(e => e.Modulo == ModuloAuditoria && (e.Accion == AccionGlobal || e.Accion == AccionPlan || e.Accion == AccionCondiciones))
                .OrderByDescending(e => e.FechaEvento).Take(20)
                .Select(e => new EventoHabilitacionDolares(e.FechaEvento, e.UsuarioNombre, e.Accion, e.Detalle))
                .ToListAsync(cancellationToken);
            var motivo = compuerta is null ? ReglaInstalacionDolares.MotivoNoAutorizada
                : await compuerta.MotivoDeBloqueoAsync(OperacionCreditoDolares.Otorgar, null, cancellationToken);
            return new EstadoHabilitacionDolares(await GlobalHabilitadoAsync(cancellationToken), instalacion?.EsLaboratorio() == true, motivo, planes, historial,
                instalacion is null ? null : await instalacion.ObtenerEstadoAsync(cancellationToken),
                instalacion is null ? null : await instalacion.ListarHistorialAsync(20, cancellationToken));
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

        public async Task<CondicionesPlanDolares?> ObtenerCondicionesAsync(int cantidadCuotas, CancellationToken cancellationToken = default)
        {
            var plan = await context.ConfiguracionCreditoPersonalCuotas.AsNoTracking()
                .Where(p => p.CantidadCuotas == cantidadCuotas && p.Activo && p.PermiteDolares && p.TasaMensualUsd != null)
                .Select(p => new { p.Id, p.CantidadCuotas, p.TasaMensualUsd, p.GastosAdministrativosDolares, p.FinanciarGastosDolares })
                .FirstOrDefaultAsync(cancellationToken);
            return plan is null
                ? null
                : new CondicionesPlanDolares(plan.Id, plan.CantidadCuotas, plan.TasaMensualUsd!.Value, plan.GastosAdministrativosDolares ?? 0m,
                    plan.FinanciarGastosDolares && (plan.GastosAdministrativosDolares ?? 0m) > 0m);
        }

        public async Task CambiarCondicionesPlanAsync(int planId, decimal? tasaMensualUsd, decimal? gastosAdministrativosDolares, bool financiarGastos,
            string motivo, CancellationToken cancellationToken = default)
        {
            ExigirSuperAdminYMotivo(motivo);
            if (tasaMensualUsd is < 0m or > 1000m)
                throw new ArgumentException("La tasa en dólares debe estar entre 0 y 1000 %.");
            if (gastosAdministrativosDolares is < 0m)
                throw new ArgumentException("Los gastos administrativos no pueden ser negativos.");
            if (tasaMensualUsd is { } t && decimal.Round(t, 4) != t)
                throw new ArgumentException("La tasa admite hasta 4 decimales.");
            if (gastosAdministrativosDolares is { } g && decimal.Round(g, 2) != g)
                throw new ArgumentException("Los gastos admiten hasta 2 decimales.");

            var plan = await context.ConfiguracionCreditoPersonalCuotas.FirstOrDefaultAsync(p => p.Id == planId, cancellationToken)
                ?? throw new KeyNotFoundException("No existe el plan indicado.");
            var gastos = gastosAdministrativosDolares is 0m ? null : gastosAdministrativosDolares;
            var financiar = financiarGastos && gastos is > 0m;
            if (plan.TasaMensualUsd == tasaMensualUsd && plan.GastosAdministrativosDolares == gastos && plan.FinanciarGastosDolares == financiar)
                return;

            static string Texto(decimal? tasa, decimal? gastos, bool financiar) =>
                $"tasa {(tasa is null ? "sin configurar" : tasa.Value.ToString("0.####", System.Globalization.CultureInfo.GetCultureInfo("es-AR")) + " %")}, " +
                $"gastos {(gastos is null ? "ninguno" : "$ " + gastos.Value.ToString("N2", System.Globalization.CultureInfo.GetCultureInfo("es-AR")))}" +
                (gastos is null ? "" : financiar ? " (financiados)" : " (no financiados)");

            var antes = Texto(plan.TasaMensualUsd, plan.GastosAdministrativosDolares, plan.FinanciarGastosDolares);
            plan.TasaMensualUsd = tasaMensualUsd;
            plan.GastosAdministrativosDolares = gastos;
            plan.FinanciarGastosDolares = financiar;
            plan.FechaActualizacion = DateTime.UtcNow;
            plan.UsuarioActualizacion = usuario.GetUsername();
            auditoria.AgregarEvento(ModuloAuditoria, AccionCondiciones, nameof(ConfiguracionCreditoPersonalCuota),
                $"Plan de {plan.CantidadCuotas} cuotas (id {plan.Id}), créditos en dólares: {antes} → {Texto(tasaMensualUsd, gastos, financiar)}. " +
                $"Motivo: {motivo.Trim()}. Los créditos ya otorgados conservan sus condiciones.");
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
