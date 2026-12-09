using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

public partial class DevolucionServiceTests
{
    // Mismo producto vendido en una línea con costo ($40) y otra sin costo: el kardex conserva el costo registrado con
    // el mismo criterio que la rentabilidad (repartido entre las unidades) y lo marca como parcial.
    [Theory]
    [InlineData(2, 40)]
    [InlineData(1, 20)]
    public async Task Completar_ConCostoParcialmenteRegistrado_NoPierdeElCostoConocido(int devueltas, int costoTotal)
    {
        var cliente = await SeedClienteAsync();
        var producto = await SeedProductoAsync(stockActual: 10m);
        var venta = await SeedVentaConDetalleAsync(cliente.Id, producto.Id, 1);
        var conCosto = venta.Detalles.Single();
        (conCosto.CostoUnitarioAlMomento, conCosto.CostoTotalAlMomento) = (40m, 40m);
        _context.VentaDetalles.Add(new VentaDetalle
        {
            VentaId = venta.Id, ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 50m, Subtotal = 50m
        });
        await _context.SaveChangesAsync();
        var dev = await SeedDevolucionAsync(venta.Id, cliente.Id, estado: EstadoDevolucion.Aprobada,
            tipoResolucion: TipoResolucionDevolucion.CambioMismoProducto);
        _context.DevolucionDetalles.Add(new DevolucionDetalle
        {
            DevolucionId = dev.Id, ProductoId = producto.Id, Cantidad = devueltas, PrecioUnitario = 50m,
            Subtotal = 50m * devueltas, AccionRecomendada = AccionProducto.ReintegrarStock
        });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        var version = (await _context.Devoluciones.AsNoTracking().SingleAsync(d => d.Id == dev.Id)).RowVersion;

        await _service.CompletarDevolucionAsync(dev.Id, version);

        var movimiento = await _context.MovimientosStock.AsNoTracking()
            .SingleAsync(m => m.ProductoId == producto.Id && m.Referencia == dev.NumeroDevolucion);
        Assert.Equal((20m, (decimal)costoTotal, "CostoParcialRegistrado"),
            (movimiento.CostoUnitarioAlMomento, movimiento.CostoTotalAlMomento, movimiento.FuenteCosto));
    }
}
