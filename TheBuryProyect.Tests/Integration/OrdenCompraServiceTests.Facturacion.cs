using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tanda 4 de Proveedores (S-05, S-06, A-2): recibir desde Enviada, el filtro «Para facturar» del listado y la lectura de los comprobantes
/// de Cuentas por pagar que muestran la ficha y el listado de la orden.
/// </summary>
public partial class OrdenCompraServiceTests
{
    private async Task<(OrdenCompra Orden, OrdenCompraDetalle Detalle, Producto Producto)> SeedOrdenConDetalleAsync(
        EstadoOrdenCompra estado, int cantidad = 10, int recibidas = 0)
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id, cantidad: cantidad, estado: estado);
        var detalle = await _context.Set<OrdenCompraDetalle>().FirstAsync(d => d.OrdenCompraId == orden.Id);
        if (recibidas > 0)
        {
            detalle.CantidadRecibida = recibidas;
            await _context.SaveChangesAsync();
            _context.ChangeTracker.Clear();
        }
        return (orden, detalle, producto);
    }

    private async Task<ComprobanteProveedor> SeedComprobanteAsync(OrdenCompra orden, decimal total, decimal saldo,
        TipoComprobanteProveedor tipo = TipoComprobanteProveedor.Factura,
        EstadoComprobanteProveedor estado = EstadoComprobanteProveedor.Pendiente, bool borrado = false)
    {
        var comprobante = new ComprobanteProveedor
        {
            ProveedorId = orden.ProveedorId,
            OrdenCompraId = orden.Id,
            Tipo = tipo,
            NumeroComprobante = "0001-" + Guid.NewGuid().ToString("N")[..8],
            FechaEmision = DateTime.UtcNow.Date,
            ImporteNeto = total,
            ImporteTotal = total,
            SaldoPendiente = saldo,
            Estado = estado,
            IsDeleted = borrado
        };
        _context.ComprobantesProveedor.Add(comprobante);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return comprobante;
    }

    // A-2: una orden enviada se recibe sin pasar por Confirmada; en parte queda En tránsito, como una confirmada.
    [Theory]
    [InlineData(4, EstadoOrdenCompra.EnTransito)]
    [InlineData(10, EstadoOrdenCompra.Recibida)]
    public async Task Recepcionar_DesdeEnviada_RecibeYMueveElStock(int cantidad, EstadoOrdenCompra queda)
    {
        var (orden, detalle, producto) = await SeedOrdenConDetalleAsync(EstadoOrdenCompra.Enviada);

        var resultado = await _service.RecepcionarAsync(orden.Id, orden.RowVersion, new List<RecepcionDetalleViewModel>
        {
            new() { DetalleId = detalle.Id, ProductoId = producto.Id, CantidadARecepcionar = cantidad }
        });

        Assert.Equal(queda, resultado.Estado);
        Assert.Equal(queda == EstadoOrdenCompra.Recibida, resultado.FechaRecepcion.HasValue);
        Assert.Equal(cantidad, (await _context.Set<Producto>().AsNoTracking().FirstAsync(p => p.Id == producto.Id)).StockActual);
    }

    [Theory]
    [InlineData(EstadoOrdenCompra.Borrador)]
    [InlineData(EstadoOrdenCompra.Recibida)]
    [InlineData(EstadoOrdenCompra.Cancelada)]
    public async Task Recepcionar_FueraDeEnviadaConfirmadaOEnTransito_SeRechazaConElMensaje(EstadoOrdenCompra estado)
    {
        var (orden, detalle, producto) = await SeedOrdenConDetalleAsync(estado);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.RecepcionarAsync(orden.Id, orden.RowVersion,
            new List<RecepcionDetalleViewModel> { new() { DetalleId = detalle.Id, ProductoId = producto.Id, CantidadARecepcionar = 1 } }));

        Assert.Equal(TheBuryProject.Services.OrdenCompraService.NoSeRecibe, ex.Message);
        Assert.Equal(0m, (await _context.Set<Producto>().AsNoTracking().FirstAsync(p => p.Id == producto.Id)).StockActual);
    }

    // OC-01/OC-05: «Para facturar» = llegó mercadería (toda o una parte) y la orden no tiene comprobante vigente.
    [Fact]
    public async Task Search_ParaFacturar_CuentaYFiltraLasQueLlegaronSinComprobanteVigente()
    {
        var (recibidaSinFactura, _, _) = await SeedOrdenConDetalleAsync(EstadoOrdenCompra.Recibida, recibidas: 10);
        var (enParteSinFactura, _, _) = await SeedOrdenConDetalleAsync(EstadoOrdenCompra.EnTransito, recibidas: 4);
        var (conFactura, _, _) = await SeedOrdenConDetalleAsync(EstadoOrdenCompra.Recibida, recibidas: 10);
        await SeedComprobanteAsync(conFactura, 1000m, 1000m);
        var (conFacturaAnulada, _, _) = await SeedOrdenConDetalleAsync(EstadoOrdenCompra.Recibida, recibidas: 10);
        await SeedComprobanteAsync(conFacturaAnulada, 1000m, 0m, estado: EstadoComprobanteProveedor.Anulado);
        var (conFacturaBorrada, _, _) = await SeedOrdenConDetalleAsync(EstadoOrdenCompra.Recibida, recibidas: 10);
        await SeedComprobanteAsync(conFacturaBorrada, 1000m, 1000m, borrado: true);
        var (esperandoSinNada, _, _) = await SeedOrdenConDetalleAsync(EstadoOrdenCompra.Enviada);
        var (canceladaConAlgo, _, _) = await SeedOrdenConDetalleAsync(EstadoOrdenCompra.Cancelada, recibidas: 3);

        var todas = await _service.SearchAsync();
        var paraFacturar = await _service.SearchAsync(new OrdenCompraFilterViewModel { Vista = VistaOrdenesCompra.ParaFacturar });

        var esperadas = new[] { recibidaSinFactura.Id, enParteSinFactura.Id, conFacturaAnulada.Id, conFacturaBorrada.Id }.Order();
        Assert.Equal(4, todas.Conteos.ParaFacturar);
        Assert.Equal(4, todas.Conteos.De(VistaOrdenesCompra.ParaFacturar));
        Assert.Equal(esperadas, paraFacturar.Items.Select(o => o.Id).Order());
        Assert.DoesNotContain(paraFacturar.Items, o => o.Id == conFactura.Id || o.Id == esperandoSinNada.Id || o.Id == canceladaConAlgo.Id);
    }

    [Fact]
    public async Task ObtenerComprobantes_DevuelveLosVigentesDeCadaOrden()
    {
        var (orden, _, _) = await SeedOrdenConDetalleAsync(EstadoOrdenCompra.Recibida, recibidas: 10);
        var (otra, _, _) = await SeedOrdenConDetalleAsync(EstadoOrdenCompra.Recibida, recibidas: 10);
        var factura = await SeedComprobanteAsync(orden, 1210m, 210m);
        var nota = await SeedComprobanteAsync(orden, 100m, 100m, TipoComprobanteProveedor.NotaCredito);
        await SeedComprobanteAsync(orden, 999m, 0m, estado: EstadoComprobanteProveedor.Anulado);
        await SeedComprobanteAsync(orden, 999m, 999m, borrado: true);
        var deOtra = await SeedComprobanteAsync(otra, 50m, 50m);

        var comprobantes = await _service.ObtenerComprobantesAsync(new[] { orden.Id, otra.Id, orden.Id });

        Assert.Equal(new[] { factura.Id, nota.Id, deOtra.Id }.Order(), comprobantes.Select(c => c.Id).Order());
        var f = new FacturacionOrdenCompra(comprobantes.Where(c => c.OrdenCompraId == orden.Id));
        Assert.Equal(1110m, f.Facturado);
        Assert.Equal(210m, f.Saldo);
        Assert.Equal(factura.Id, f.APagar!.Id);
        Assert.Equal(orden.ProveedorId, f.APagar.ProveedorId);
        Assert.Empty(await _service.ObtenerComprobantesAsync(Array.Empty<int>()));
    }
}
