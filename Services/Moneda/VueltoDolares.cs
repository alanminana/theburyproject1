using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services.Moneda
{
    public sealed record EventoVueltoDolares(DateTime FechaUtc, string Usuario, string? Detalle);

    public sealed record EstadoVueltoDolares(decimal VueltoMaximoUsd, IReadOnlyList<EventoVueltoDolares> Historial);

    /// <summary>
    /// Fase 4.8 (D48-02): tope del vuelto en pesos al recibir dólares billete. El vuelto tiene que ser MENOR que el equivalente de este importe
    /// en dólares. Arranca en US$ 100 (el billete más grande) y nunca puede superarlo. Lo cambia un usuario con moneda.configure, con motivo,
    /// y el cambio queda auditado junto con el valor anterior. El valor definitivo está sujeto a la aprobación comercial.
    /// </summary>
    public interface IVueltoDolaresConfiguracion
    {
        Task<EstadoVueltoDolares> ObtenerAsync(CancellationToken cancellationToken = default);

        Task CambiarAsync(decimal vueltoMaximoUsd, string motivo, CancellationToken cancellationToken = default);
    }

    public sealed class VueltoDolaresConfiguracion(AppDbContext context, ICurrentUserService usuario, ISeguridadAuditoriaService auditoria)
        : IVueltoDolaresConfiguracion
    {
        public const string Modulo = "moneda";
        public const string Permiso = "configure";
        public const string AccionAuditoria = "VueltoMaximoDolares";
        public const decimal Minimo = 1m;

        public async Task<EstadoVueltoDolares> ObtenerAsync(CancellationToken cancellationToken = default)
        {
            var valor = await context.ConfiguracionesMoneda.AsNoTracking()
                .Where(c => c.Id == ConfiguracionMoneda.IdUnico)
                .Select(c => (decimal?)c.VueltoMaximoUsd)
                .FirstOrDefaultAsync(cancellationToken) ?? CajaDolaresService.BilleteMayorUsd;
            var historial = await context.SeguridadEventosAuditoria.AsNoTracking()
                .Where(e => e.Modulo == Modulo && e.Accion == AccionAuditoria)
                .OrderByDescending(e => e.FechaEvento).Take(10)
                .Select(e => new EventoVueltoDolares(e.FechaEvento, e.UsuarioNombre, e.Detalle))
                .ToListAsync(cancellationToken);
            return new EstadoVueltoDolares(valor, historial);
        }

        public async Task CambiarAsync(decimal vueltoMaximoUsd, string motivo, CancellationToken cancellationToken = default)
        {
            if (!usuario.HasPermission(Modulo, Permiso))
                throw new UnauthorizedAccessException("No tenés el permiso para configurar la moneda (moneda.configure).");
            var texto = motivo?.Trim() ?? string.Empty;
            if (texto.Length < 5)
                throw new ArgumentException("Indicá el motivo del cambio (al menos 5 caracteres).");
            if (texto.Length > 300)
                throw new ArgumentException("El motivo no puede superar los 300 caracteres.");
            if (vueltoMaximoUsd < Minimo || vueltoMaximoUsd > CajaDolaresService.BilleteMayorUsd)
                throw new ArgumentException($"El tope del vuelto debe estar entre US$ {Minimo:N2} y US$ {CajaDolaresService.BilleteMayorUsd:N2} (el billete más grande).");
            if (decimal.Round(vueltoMaximoUsd, 2) != vueltoMaximoUsd)
                throw new ArgumentException("El tope admite hasta dos decimales.");

            var config = await context.ConfiguracionesMoneda.FirstOrDefaultAsync(c => c.Id == ConfiguracionMoneda.IdUnico, cancellationToken)
                ?? throw new InvalidOperationException("No existe la configuración monetaria.");
            if (config.VueltoMaximoUsd == vueltoMaximoUsd)
                return;

            var cultura = System.Globalization.CultureInfo.GetCultureInfo("es-AR");
            var anterior = config.VueltoMaximoUsd;
            config.VueltoMaximoUsd = vueltoMaximoUsd;
            config.UpdatedAt = DateTime.UtcNow;
            config.UpdatedBy = usuario.GetUsername();
            auditoria.AgregarEvento(Modulo, AccionAuditoria, nameof(ConfiguracionMoneda),
                $"Tope del vuelto al recibir dólares billete: US$ {anterior.ToString("N2", cultura)} → US$ {vueltoMaximoUsd.ToString("N2", cultura)}. " +
                $"Motivo: {texto}. Pendiente de aprobación comercial (D48-02).");
            await context.SaveChangesAsync(cancellationToken);   // el cambio y su auditoría se guardan juntos
        }
    }
}
