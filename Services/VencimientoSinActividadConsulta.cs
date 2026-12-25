using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services;

/// <summary>
/// DEF-007: qué ventas canceladas se cancelaron solas por falta de movimiento. Lo dice el evento de auditoría que el vencimiento
/// escribe en la misma transacción (<c>Ventas/VencimientoSinActividad</c>, entidad <c>Venta:{id}</c>), no el texto del motivo:
/// un motivo cargado a mano con el mismo texto no la etiqueta como vencida. Solo lectura, sin migración.
/// </summary>
public static class VencimientoSinActividadConsulta
{
    // Contrato del evento que escribe VentaService.AuditarVencimiento (lo fijan sus pruebas de vencimiento).
    internal const string Modulo = "Ventas";
    internal const string Accion = "VencimientoSinActividad";

    /// <summary>
    /// Casos en los que el vencimiento canceló la venta. En los demás (venta ya cancelada a mano, eliminada o con otro medio) el
    /// evento también lleva <c>Venta:{id}</c>, pero solo liberó el crédito: la cancelación, si la hubo, no fue por vencimiento.
    /// </summary>
    private static readonly string CasoBorrador = $"Caso={CasoVencimientoCredito.BorradorSinPlan};";
    private static readonly string CasoPlan = $"Caso={CasoVencimientoCredito.PlanSinContrato};";

    /// <summary>Entradas por consulta: acota la cantidad de parámetros de cada IN.</summary>
    private const int Lote = 500;

    internal static string Entidad(int ventaId) => $"Venta:{ventaId}";

    /// <summary>Marca <see cref="VentaViewModel.VencidaSinActividad"/> en las canceladas. Sin canceladas no consulta la base.</summary>
    public static async Task MarcarAsync(AppDbContext context, IEnumerable<VentaViewModel> ventas, CancellationToken ct = default)
    {
        var canceladas = ventas.Where(v => v.Estado == EstadoVenta.Cancelada).ToList();
        if (canceladas.Count == 0)
            return;

        var vencidas = new HashSet<string>(StringComparer.Ordinal);
        foreach (var lote in canceladas.Select(v => Entidad(v.Id)).Distinct().Chunk(Lote))
        {
            var entidades = lote.ToList();
            vencidas.UnionWith(await context.SeguridadEventosAuditoria.AsNoTracking()
                .Where(e => e.Modulo == Modulo && e.Accion == Accion && entidades.Contains(e.Entidad)
                            && e.Detalle != null && (e.Detalle.Contains(CasoBorrador) || e.Detalle.Contains(CasoPlan)))
                .Select(e => e.Entidad)
                .Distinct()
                .ToListAsync(ct));
        }

        foreach (var venta in canceladas)
            venta.VencidaSinActividad = vencidas.Contains(Entidad(venta.Id));
    }
}
