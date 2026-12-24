using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// 2026-12-24, pedido del propietario: un proveedor inactivo no recibe órdenes de compra nuevas, igual que un cliente
/// inactivo no inicia ventas. La orden que ya era suya se sigue editando, y pasar una orden a un proveedor inactivo se rechaza.
/// </summary>
public partial class OrdenCompraServiceTests
{
    private async Task<Proveedor> SeedProveedorInactivoAsync()
    {
        var proveedor = await SeedProveedorAsync();
        proveedor.Activo = false;
        await _context.SaveChangesAsync();
        return proveedor;
    }

    [Fact]
    public async Task Create_ConProveedorInactivo_SeRechazaYNoSeGuarda()
    {
        var proveedor = await SeedProveedorInactivoAsync();
        var producto = await SeedProductoAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(new OrdenCompra
        {
            Numero = "OC-INACT-0001",
            ProveedorId = proveedor.Id,
            Estado = EstadoOrdenCompra.Borrador,
            FechaEmision = DateTime.UtcNow,
            Detalles = new List<OrdenCompraDetalle> { new() { ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 10m } }
        }));

        Assert.Equal("El proveedor está inactivo: no se puede crearle una orden de compra. Si corresponde, reactivalo desde su ficha.", ex.Message);
        _context.ChangeTracker.Clear();
        Assert.False(await _context.OrdenesCompra.AnyAsync(o => o.ProveedorId == proveedor.Id));
    }

    [Fact]
    public async Task Update_PasarLaOrdenAUnProveedorInactivo_SeRechazaYLaOrdenNoCambia()
    {
        var activo = await SeedProveedorAsync();
        var inactivo = await SeedProveedorInactivoAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(activo.Id, producto.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CambiarProveedorAsync(orden, inactivo.Id, producto.Id));

        Assert.Contains("El proveedor está inactivo: no se puede pasarle esta orden de compra.", ex.Message);
        _context.ChangeTracker.Clear();
        Assert.Equal(activo.Id, await ProveedorGuardadoAsync(orden.Id));
    }

    [Fact]
    public async Task Update_OrdenDeUnProveedorQueQuedoInactivo_SigueSiendoEditable()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);
        proveedor.Activo = false;
        await _context.SaveChangesAsync();

        var editada = await CambiarProveedorAsync(orden, proveedor.Id, producto.Id);

        Assert.Equal((proveedor.Id, 10m), (editada.ProveedorId, editada.Total));
    }
}
