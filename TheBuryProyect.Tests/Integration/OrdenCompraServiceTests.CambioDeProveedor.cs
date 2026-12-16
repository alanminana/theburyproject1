using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// P11-A (decisión del propietario): una orden con un cheque o un comprobante del proveedor (factura o nota) sin anular no
/// cambia de proveedor; antes hay que anularlos. Sin esta regla quedaba un cheque o una factura de A sobre una orden de B,
/// el mismo par que el alta del cheque o de la factura ya rechaza («no pertenece al proveedor seleccionado»).
/// </summary>
public partial class OrdenCompraServiceTests
{
    private Task<OrdenCompra> CambiarProveedorAsync(OrdenCompra orden, int proveedorId, int productoId) =>
        _service.UpdateAsync(new OrdenCompra
        {
            Id = orden.Id,
            RowVersion = orden.RowVersion,
            Numero = orden.Numero,
            ProveedorId = proveedorId,
            FechaEmision = orden.FechaEmision,
            Detalles = new List<OrdenCompraDetalle> { new() { Id = orden.Detalles.Single().Id, ProductoId = productoId, Cantidad = 1, PrecioUnitario = 10m } }
        });

    private async Task SeedChequeAsync(int proveedorId, int ordenId, EstadoCheque estado)
    {
        _context.Cheques.Add(new Cheque
        {
            Numero = "CHQ-" + Guid.NewGuid().ToString("N")[..8], Banco = "QA", Monto = 100m, FechaEmision = DateTime.UtcNow.Date,
            FechaVencimiento = DateTime.UtcNow.Date.AddDays(30), Estado = estado, ProveedorId = proveedorId, OrdenCompraId = ordenId
        });
        await _context.SaveChangesAsync();
    }

    private async Task SeedComprobanteAsync(int proveedorId, int ordenId, TipoComprobanteProveedor tipo, EstadoComprobanteProveedor estado)
    {
        _context.ComprobantesProveedor.Add(new ComprobanteProveedor
        {
            ProveedorId = proveedorId, OrdenCompraId = ordenId, Tipo = tipo, NumeroComprobante = "A-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            FechaEmision = DateTime.UtcNow.Date, ImporteNeto = 100m, ImporteIva = 21m, ImporteTotal = 121m,
            SaldoPendiente = estado == EstadoComprobanteProveedor.Pendiente ? 121m : 0m, Estado = estado
        });
        await _context.SaveChangesAsync();
    }

    private async Task<int> ProveedorGuardadoAsync(int ordenId) =>
        await _context.OrdenesCompra.AsNoTracking().Where(o => o.Id == ordenId).Select(o => o.ProveedorId).SingleAsync();

    [Theory]
    [InlineData(EstadoCheque.Emitido)]
    [InlineData(EstadoCheque.Entregado)]
    [InlineData(EstadoCheque.Cobrado)]
    [InlineData(EstadoCheque.Rechazado)]
    public async Task Update_CambiarProveedor_ConUnChequeSinAnular_SeRechazaYLaOrdenNoCambia(EstadoCheque estado)
    {
        var (a, b) = (await SeedProveedorAsync(), await SeedProveedorAsync());
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(a.Id, producto.Id);
        await SeedChequeAsync(a.Id, orden.Id, estado);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CambiarProveedorAsync(orden, b.Id, producto.Id));

        Assert.Contains("cheques sin anular", ex.Message);
        _context.ChangeTracker.Clear();
        Assert.Equal(a.Id, await ProveedorGuardadoAsync(orden.Id));
    }

    [Theory]
    [InlineData(TipoComprobanteProveedor.Factura, EstadoComprobanteProveedor.Pendiente)]
    [InlineData(TipoComprobanteProveedor.Factura, EstadoComprobanteProveedor.ParcialmentePagado)]
    [InlineData(TipoComprobanteProveedor.Factura, EstadoComprobanteProveedor.Pagado)]
    [InlineData(TipoComprobanteProveedor.NotaDebito, EstadoComprobanteProveedor.Pendiente)]
    [InlineData(TipoComprobanteProveedor.NotaCredito, EstadoComprobanteProveedor.Pendiente)]
    public async Task Update_CambiarProveedor_ConUnComprobanteSinAnular_SeRechazaYLaOrdenNoCambia(TipoComprobanteProveedor tipo, EstadoComprobanteProveedor estado)
    {
        var (a, b) = (await SeedProveedorAsync(), await SeedProveedorAsync());
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(a.Id, producto.Id);
        await SeedComprobanteAsync(a.Id, orden.Id, tipo, estado);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CambiarProveedorAsync(orden, b.Id, producto.Id));

        Assert.Contains("facturas o notas del proveedor sin anular", ex.Message);
        _context.ChangeTracker.Clear();
        Assert.Equal(a.Id, await ProveedorGuardadoAsync(orden.Id));
    }

    [Fact]
    public async Task Update_CambiarProveedor_ConElChequeYLaFacturaAnulados_SePermite()
    {
        var (a, b) = (await SeedProveedorAsync(), await SeedProveedorAsync());
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(a.Id, producto.Id);
        await SeedChequeAsync(a.Id, orden.Id, EstadoCheque.Anulado);
        await SeedComprobanteAsync(a.Id, orden.Id, TipoComprobanteProveedor.Factura, EstadoComprobanteProveedor.Anulado);

        var editada = await CambiarProveedorAsync(orden, b.Id, producto.Id);

        Assert.Equal(b.Id, editada.ProveedorId);
    }

    [Fact]
    public async Task Update_SinCambiarDeProveedor_ConChequeYFacturaVigentes_SigueSiendoEditable()
    {
        var a = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(a.Id, producto.Id);
        await SeedChequeAsync(a.Id, orden.Id, EstadoCheque.Emitido);
        await SeedComprobanteAsync(a.Id, orden.Id, TipoComprobanteProveedor.Factura, EstadoComprobanteProveedor.Pendiente);

        var editada = await CambiarProveedorAsync(orden, a.Id, producto.Id);

        Assert.Equal((a.Id, 10m), (editada.ProveedorId, editada.Total));
    }
}
