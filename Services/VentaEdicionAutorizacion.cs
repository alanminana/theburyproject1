using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services;

/// <summary>
/// Fase 4.9 (circuito de permisos): quién puede modificar una venta en borrador. <c>ventas.update</c> modifica cualquier venta editable;
/// <c>ventas.editdraft</c> solo las propias o asignadas (<c>Venta.VendedorUserId</c> igual al usuario autenticado), en un estado editable.
/// La propiedad sale únicamente de <c>VendedorUserId</c>: una venta histórica sin ese dato no se atribuye a nadie (ni por <c>CreatedBy</c> ni por
/// <c>VendedorNombre</c>) y solo la modifica quien tiene <c>ventas.update</c>.
/// </summary>
public interface IVentaEdicionAutorizacion
{
    /// <summary>True si el usuario tiene la edición general (<c>ventas.update</c>).</summary>
    bool TieneEdicionGeneral();

    /// <summary>Null si el usuario actual puede modificar la venta; si no, el motivo.</summary>
    Task<string?> MotivoParaNoEditarAsync(int ventaId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Null si el usuario actual puede modificar el crédito de una venta (configurarlo o generar su contrato). Revisa la venta persistida del
    /// crédito, no solo la que llega en la solicitud.
    /// </summary>
    Task<string?> MotivoParaNoEditarCreditoAsync(int creditoId, int? ventaId, CancellationToken cancellationToken = default);

    /// <summary>Null si el usuario actual puede modificar el crédito de la venta <paramref name="ventaId"/> (contrato).</summary>
    Task<string?> MotivoParaNoEditarCreditoDeVentaAsync(int ventaId, CancellationToken cancellationToken = default);
}

public sealed class VentaEdicionAutorizacion(AppDbContext context, ICurrentUserService usuario) : IVentaEdicionAutorizacion
{
    public const string MensajeSinPermiso = "No tenés permiso para modificar ventas.";
    public const string MensajeEstadoNoEditable =
        "Solo se pueden modificar ventas en estado Cotización, Presupuesto, Pendiente Requisitos o Pendiente Financiación.";
    public const string MensajeNoEncontrada = "Venta no encontrada.";

    private static readonly EstadoVenta[] EstadosEditables =
        [EstadoVenta.Cotizacion, EstadoVenta.Presupuesto, EstadoVenta.PendienteRequisitos, EstadoVenta.PendienteFinanciacion];

    public bool TieneEdicionGeneral() => usuario.HasPermission("ventas", "update");

    public async Task<string?> MotivoParaNoEditarAsync(int ventaId, CancellationToken cancellationToken = default)
    {
        if (TieneEdicionGeneral())
            return null;

        // Primero la existencia: una venta inexistente sigue respondiendo como siempre (no encontrada), no como falta de permiso.
        var venta = await context.Ventas.AsNoTracking()
            .Where(v => v.Id == ventaId && !v.IsDeleted)
            .Select(v => new { v.Estado, v.VendedorUserId })
            .FirstOrDefaultAsync(cancellationToken);
        if (venta is null)
            return MensajeNoEncontrada;
        if (!usuario.HasPermission(VentaConstants.PermisoEditarBorrador.Modulo, VentaConstants.PermisoEditarBorrador.Accion))
            return MensajeSinPermiso;

        return MotivoBorradorPropio(venta.Estado, venta.VendedorUserId);
    }

    public async Task<string?> MotivoParaNoEditarCreditoAsync(int creditoId, int? ventaId, CancellationToken cancellationToken = default)
    {
        if (TieneEdicionGeneral())
            return null;
        if (!usuario.HasPermission(VentaConstants.PermisoEditarBorrador.Modulo, VentaConstants.PermisoEditarBorrador.Accion))
            return MensajeSinPermiso;

        // La venta persistida del crédito manda; la de la solicitud también tiene que ser propia (la relación la valida el servicio de crédito).
        var ventas = await context.Ventas.AsNoTracking()
            .Where(v => !v.IsDeleted && (v.CreditoId == creditoId || (ventaId != null && v.Id == ventaId)))
            .Select(v => new { v.Estado, v.VendedorUserId })
            .ToListAsync(cancellationToken);
        if (ventas.Count == 0)
            return MensajeSinPermiso; // un crédito sin venta no es un borrador de venta: solo con ventas.update

        foreach (var venta in ventas)
        {
            if (MotivoBorradorPropio(venta.Estado, venta.VendedorUserId) is { } motivo)
                return motivo;
        }

        return null;
    }

    public Task<string?> MotivoParaNoEditarCreditoDeVentaAsync(int ventaId, CancellationToken cancellationToken = default) =>
        MotivoParaNoEditarAsync(ventaId, cancellationToken);

    private string? MotivoBorradorPropio(EstadoVenta estado, string? vendedorUserId)
    {
        var userId = usuario.GetUserId();
        if (string.IsNullOrWhiteSpace(userId) || userId == "system"
            || string.IsNullOrWhiteSpace(vendedorUserId) || !string.Equals(vendedorUserId, userId, StringComparison.Ordinal))
            return VentaConstants.PermisoEditarBorrador.MensajeVentaAjena;

        return EstadosEditables.Contains(estado) ? null : MensajeEstadoNoEditable;
    }
}
