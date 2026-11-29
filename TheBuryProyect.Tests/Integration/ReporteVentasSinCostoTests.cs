using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// D-09: una venta sin costo registrado se identifica. No se le estima el costo con el actual del producto (que cambia
/// con cada revaluación) ni su ingreso se convierte en ganancia. Los totales de venta no cambian.
/// </summary>
public sealed partial class ReporteVentasSinCostoTests : IDisposable
{
    private static readonly DateTime Hoy = new(2026, 10, 15);

    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly ReporteService _reporte;
    private int _clienteId;

    public ReporteVentasSinCostoTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _reporte = new ReporteService(
            _context, NullLogger<ReporteService>.Instance, null, new RelojComercialFake(DateOnly.FromDateTime(Hoy)));
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task VentaSinCosto_SeIdentifica_YNoSeEstimaConElCostoActual()
    {
        var producto = await ProductoAsync(costoActual: 60m);
        await VentaAsync((producto, 0m));
        await VentaAsync((producto, 40m));

        var antes = await ReporteAsync();
        producto.PrecioCompra = 90m;
        await _context.SaveChangesAsync();
        var despues = await ReporteAsync();

        // Cada venta: $ 121 con IVA, $ 100 netos. Solo la que tiene costo aporta ganancia.
        Assert.Equal((242m, 40m, 60m, 100m), (antes.TotalVentas, antes.TotalCosto, antes.TotalGanancia, antes.TotalIngresoNetoSinCosto));
        Assert.Equal(60m, antes.MargenPromedio);
        Assert.Equal(1, antes.CantidadVentasSinCosto);
        // Cambiar el costo actual no cambia ningún resultado histórico.
        Assert.Equal((antes.TotalVentas, antes.TotalCosto, antes.TotalGanancia), (despues.TotalVentas, despues.TotalCosto, despues.TotalGanancia));
        var sinCosto = Assert.Single(antes.Ventas, v => v.SinCostoRegistrado);
        Assert.Equal((100m, 100m, 0m, 0m), (sinCosto.IngresoNeto, sinCosto.IngresoNetoSinCosto, sinCosto.Ganancia, sinCosto.MargenPorcentaje));
    }

    [Fact]
    public async Task VentaMixta_SoloLaLineaSinCostoQuedaFueraDeLaGanancia_TambienPorProductoYAgrupada()
    {
        var conCosto = await ProductoAsync(costoActual: 60m);
        var sinCosto = await ProductoAsync(costoActual: 75m);
        await VentaAsync((conCosto, 40m), (sinCosto, 0m));

        var reporte = await ReporteAsync();

        var venta = Assert.Single(reporte.Ventas);
        Assert.True(venta.SinCostoRegistrado);
        Assert.Equal((200m, 100m, 40m, 60m), (venta.IngresoNeto, venta.IngresoNetoSinCosto, venta.Costo, venta.Ganancia));
        Assert.Equal(60m, venta.MargenPorcentaje);
        var porProducto = reporte.ProductosMasVendidos.ToDictionary(p => p.ProductoId, p => (p.GananciaTotal, p.MargenPromedio));
        Assert.Equal((60m, 60m), porProducto[conCosto.Id]);
        Assert.Equal((0m, 0m), porProducto[sinCosto.Id]);
        var porDia = Assert.Single(await _reporte.ObtenerVentasAgrupadasAsync(Hoy, Hoy, "dia"));
        Assert.Equal((242m, 60m), (porDia.Monto, porDia.Ganancia));
        var porCategoria = await _reporte.ObtenerVentasAgrupadasAsync(Hoy, Hoy, "categoria");
        Assert.Equal(60m, porCategoria.Sum(c => c.Ganancia));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Devolucion_DeLineasSinCosto_NoRestaGananciaNiInventaCosto(bool mixta)
    {
        var producto = await ProductoAsync(costoActual: 60m);
        // Con "mixta" el mismo producto se vendió en dos líneas: una con costo y otra sin él.
        var venta = mixta
            ? await VentaAsync((producto, 40m), (producto, 0m))
            : await VentaAsync((producto, 0m));
        var unidades = mixta ? 2 : 1;
        await DevolucionAsync(venta, producto, unidades, 121m * unidades);

        var reporte = await ReporteAsync();

        // Se devolvió todo: la ganancia queda en cero.
        Assert.Equal(0m, reporte.TotalGanancia);
        Assert.Equal(mixta ? 40m : 0m, reporte.TotalCostoDevuelto);
        Assert.Equal(100m, reporte.TotalDevolucionesNetoSinCosto);
    }

    [Theory]
    [InlineData(0, "SinCostoRegistrado", 0)]
    [InlineData(35, "VentaDetalleSnapshot", 35)]
    public async Task ReponerStockDeUnaVenta_UsaSuCostoCongelado_YSinElNoUsaElCostoActual(
        int costoDeLaVenta, string fuente, int esperado)
    {
        var producto = await ProductoAsync(costoActual: 60m);
        var movimientos = new MovimientoStockService(_context, NullLogger<MovimientoStockService>.Instance);

        var movimiento = Assert.Single(await movimientos.RegistrarEntradasAsync(
            [(producto.Id, 1m, "Devolución")], "Devolución", "qa",
            costos: [new MovimientoStockCostoLinea(producto.Id, 1m, "Devolución", costoDeLaVenta, "VentaDetalleSnapshot")]));

        Assert.Equal(((decimal)esperado, (decimal)esperado, fuente),
            (movimiento.CostoUnitarioAlMomento, movimiento.CostoTotalAlMomento, movimiento.FuenteCosto));
    }

    private Task<ReporteVentasResultadoViewModel> ReporteAsync()
    {
        _context.ChangeTracker.Clear();
        return _reporte.GenerarReporteVentasAsync(new ReporteVentasFiltroViewModel { FechaDesde = Hoy, FechaHasta = Hoy });
    }

    private async Task<Producto> ProductoAsync(decimal costoActual)
    {
        var codigo = Guid.NewGuid().ToString("N")[..8];
        var producto = new Producto
        {
            Codigo = codigo, Nombre = "Prod-" + codigo, PrecioCompra = costoActual, PrecioVenta = 121m, PorcentajeIVA = 21m,
            Categoria = new Categoria { Codigo = codigo, Nombre = "Cat-" + codigo, Activo = true },
            Marca = new Marca { Codigo = codigo, Nombre = "Marca-" + codigo, Activo = true },
            StockActual = 50m, Activo = true
        };
        _context.Productos.Add(producto);
        await _context.SaveChangesAsync();
        return producto;
    }

    /// <summary>Cada línea: una unidad a $ 121 con IVA ($ 100 netos) con el costo congelado indicado.</summary>
    private async Task<Venta> VentaAsync(params (Producto Producto, decimal Costo)[] lineas)
    {
        if (_clienteId == 0)
        {
            var cliente = new Cliente { Nombre = "Test", Apellido = "Costo", TipoDocumento = "DNI", NumeroDocumento = "30999888" };
            _context.Clientes.Add(cliente);
            await _context.SaveChangesAsync();
            _clienteId = cliente.Id;
        }

        var venta = new Venta
        {
            Numero = Guid.NewGuid().ToString("N")[..8], ClienteId = _clienteId, Estado = EstadoVenta.Facturada,
            TipoPago = TipoPago.Efectivo, CriterioFiscalVersion = 1, FechaVenta = Hoy.AddHours(10),
            Subtotal = 100m * lineas.Length, IVA = 21m * lineas.Length, Total = 121m * lineas.Length,
            Detalles = lineas.Select(l => new VentaDetalle
            {
                ProductoId = l.Producto.Id, Cantidad = 1, PrecioUnitario = 121m, Subtotal = 121m, SubtotalFinal = 121m,
                PorcentajeIVA = 21m, SubtotalNeto = 100m, SubtotalFinalNeto = 100m, SubtotalIVA = 21m,
                SubtotalFinalIVA = 21m, CostoUnitarioAlMomento = l.Costo, CostoTotalAlMomento = l.Costo
            }).ToList()
        };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();
        return venta;
    }

    private async Task DevolucionAsync(Venta venta, Producto producto, int cantidad, decimal subtotal)
    {
        _context.Devoluciones.Add(new Devolucion
        {
            VentaId = venta.Id, ClienteId = _clienteId, NumeroDevolucion = "D-" + Guid.NewGuid().ToString("N")[..8],
            FechaDevolucion = Hoy.AddHours(12), Motivo = MotivoDevolucion.DefectoFabrica, Descripcion = "test",
            Estado = EstadoDevolucion.Completada, TotalDevolucion = subtotal,
            Detalles = new List<DevolucionDetalle>
            {
                new()
                {
                    ProductoId = producto.Id, Cantidad = cantidad, PrecioUnitario = subtotal / cantidad, Subtotal = subtotal,
                    EstadoProducto = EstadoProductoDevuelto.Nuevo
                }
            }
        });
        await _context.SaveChangesAsync();
    }
}
