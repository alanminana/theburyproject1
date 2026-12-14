using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services
{
    /// <summary>
    /// El stock de una venta de Mercado Libre vuelve una sola vez. Regla única para los tres módulos que lo suman: Mercado Libre, que rechaza un segundo
    /// reingreso, y la cancelación de la venta y Devoluciones, que siguen adelante sin volver a sumarlo. Mercado Libre reingresa siempre la venta entera:
    /// si ya lo hizo, no queda ninguna unidad por sumar, tampoco en una devolución parcial.
    /// </summary>
    internal static class MercadoLibreStockDevuelto
    {
        internal static string Referencia(long meliOrderId, string numeroVenta) => $"Devolución ML {meliOrderId} (venta {numeroVenta})";

        /// <summary>
        /// Si la devolución o un reclamo de la orden ya reingresó el stock de la venta. Mira lo que lo devolvió y no solo el estado de la orden, que un
        /// reclamo posterior pisa. Se llama con la venta bloqueada (<see cref="VentaConcurrencia"/> o la propia cancelación): así dos operaciones
        /// simultáneas se esperan y la segunda ve a la primera.
        /// </summary>
        internal static async Task<bool> ExisteAsync(AppDbContext context, Venta venta, CancellationToken ct = default)
        {
            var ordenes = await context.MercadoLibreOrders.IgnoreQueryFilters().AsNoTracking()
                .Where(o => o.VentaId == venta.Id)
                .Select(o => new { o.Id, o.MeliOrderId, o.DevolucionEstado })
                .ToListAsync(ct);
            if (ordenes.Count == 0)
                return false;

            var ids = ordenes.Select(o => o.Id).ToList();
            var referencias = ordenes.Select(o => (string?)Referencia(o.MeliOrderId, venta.Numero)).ToList();
            var productos = context.VentaDetalles.Where(d => d.VentaId == venta.Id).Select(d => d.ProductoId);

            return ordenes.Any(o => o.DevolucionEstado == MercadoLibreDevolucionEstado.StockReingresado)
                || await context.MercadoLibreClaims.AnyAsync(c => ids.Contains(c.MercadoLibreOrderId)
                    && c.Estado == MercadoLibreClaimEstado.Resuelto && c.AccionStock == MercadoLibreClaimAccionStock.ReingresarStock, ct)
                || await context.MovimientosStock.AnyAsync(m => productos.Contains(m.ProductoId)
                    && m.Tipo == TipoMovimiento.Entrada && referencias.Contains(m.Referencia), ct);
        }
    }
}
