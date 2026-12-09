using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Tests.Infrastructure;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

public partial class OrdenCompraServiceTests
{
    // D-10: la actualización del costo es manual. Recibir mercadería a otro precio no toca costos ni referencias.
    [Fact]
    public async Task Recepcionar_Dolarizado_NoModificaElCostoNiSuReferenciaEnDolares()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync(stockInicial: 0m);
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id, cantidad: 4, precioUnitario: 999m,
            estado: EstadoOrdenCompra.Confirmada);
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_000m);
        await _context.Productos.Where(p => p.Id == producto.Id).ExecuteUpdateAsync(p => p
            .SetProperty(x => x.PrecioCompraUsd, 0.01m)
            .SetProperty(x => x.PrecioVentaUsd, 0.015m));
        _context.ChangeTracker.Clear();
        var detalle = await _context.Set<OrdenCompraDetalle>().AsNoTracking().SingleAsync(d => d.OrdenCompraId == orden.Id);
        var version = (await _context.Set<OrdenCompra>().AsNoTracking().SingleAsync(o => o.Id == orden.Id)).RowVersion;

        await _service.RecepcionarAsync(orden.Id, version,
            [new RecepcionDetalleViewModel { DetalleId = detalle.Id, ProductoId = producto.Id, CantidadARecepcionar = 4 }]);

        var despues = await _context.Set<Producto>().AsNoTracking().SingleAsync(p => p.Id == producto.Id);
        Assert.Equal((4m, 10m, (decimal?)0.01m, 15m, (decimal?)0.015m),
            (despues.StockActual, despues.PrecioCompra, despues.PrecioCompraUsd, despues.PrecioVenta, despues.PrecioVentaUsd));
    }
}
