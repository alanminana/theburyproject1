using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>Cambios de producto: lo que el cliente se lleva sale del stock al completar la devolución.</summary>
public partial class DevolucionServiceTests
{
    private const int SinNumero = CambioEntregaRenglon.SinNumero;

    private async Task<Devolucion> SeedCambioAprobadoAsync(
        TipoResolucionDevolucion tipo, Producto devuelto, int cantidad = 1,
        AccionProducto accion = AccionProducto.ReintegrarStock, ProductoUnidad? unidad = null)
    {
        var cliente = await SeedClienteAsync();
        var venta = unidad is null
            ? await SeedVentaConDetalleAsync(cliente.Id, devuelto.Id, cantidad)
            : await SeedVentaConDetalleYUnidadAsync(cliente.Id, devuelto.Id, unidad.Id, cantidad);
        var dev = await SeedDevolucionAsync(venta.Id, cliente.Id, EstadoDevolucion.Aprobada, tipo);
        _context.DevolucionDetalles.Add(new DevolucionDetalle
        {
            DevolucionId = dev.Id, ProductoId = devuelto.Id, ProductoUnidadId = unidad?.Id, Cantidad = cantidad,
            PrecioUnitario = 50m, Subtotal = 50m * cantidad, AccionRecomendada = accion
        });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return await _context.Devoluciones.AsNoTracking().SingleAsync(d => d.Id == dev.Id);
    }

    private static CambioEntregaRenglon[] Lleva(Producto producto, int? cantidad = 1, params int?[] unidades) =>
        [new() { Codigo = producto.Codigo, Cantidad = cantidad, Unidades = [.. unidades] }];

    private Task<decimal> StockAsync(Producto producto) =>
        _context.Productos.AsNoTracking().IgnoreQueryFilters().Where(p => p.Id == producto.Id).Select(p => p.StockActual).SingleAsync();

    private Task<List<MovimientoStock>> MovimientosAsync(Devolucion dev) =>
        _context.MovimientosStock.AsNoTracking().Where(m => m.Referencia == dev.NumeroDevolucion).OrderBy(m => m.Id).ToListAsync();

    private Task<ProductoUnidad> UnidadAsync(ProductoUnidad unidad) =>
        _context.ProductoUnidades.AsNoTracking().SingleAsync(u => u.Id == unidad.Id);

    /// <summary>Rechazada con ese mensaje: la devolución sigue aprobada y no se movió nada.</summary>
    private async Task RechazaSinMoverNadaAsync(Devolucion dev, string mensaje, params CambioEntregaRenglon[] seLleva)
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CompletarDevolucionAsync(dev.Id, dev.RowVersion, seLleva));

        Assert.Contains(mensaje, ex.Message);
        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoDevolucion.Aprobada, (await _context.Devoluciones.AsNoTracking().SingleAsync(d => d.Id == dev.Id)).Estado);
        Assert.Empty(await MovimientosAsync(dev));
        Assert.Empty(await _context.ProductoUnidadMovimientos.AsNoTracking().ToListAsync());
    }

    [Theory]
    [InlineData(AccionProducto.ReintegrarStock, 10)]
    [InlineData(AccionProducto.Cuarentena, 10)]
    [InlineData(AccionProducto.Descarte, 8)]
    public async Task Cambio_MismoProducto_LoQueSeLlevaSaleDelStock(AccionProducto accion, int stockFinal)
    {
        var producto = await SeedProductoAsync(stockActual: 10m);
        var dev = await SeedCambioAprobadoAsync(TipoResolucionDevolucion.CambioMismoProducto, producto, cantidad: 2, accion);

        await _service.CompletarDevolucionAsync(dev.Id, dev.RowVersion);

        Assert.Equal(stockFinal, await StockAsync(producto));
        var salida = Assert.Single(await MovimientosAsync(dev), m => m.Tipo == TipoMovimiento.Salida);
        Assert.Equal((producto.Id, 2m, 10m, 8m), (salida.ProductoId, salida.Cantidad, salida.StockAnterior, salida.StockNuevo));
        Assert.Equal($"Entrega por cambio, devolución {dev.NumeroDevolucion}", salida.Motivo);
    }

    [Fact]
    public async Task Cambio_LaSalidaTomaElCostoActualDelProducto_ComoUnaVenta()
    {
        var producto = await SeedProductoAsync(stockActual: 10m);
        var dev = await SeedCambioAprobadoAsync(TipoResolucionDevolucion.CambioMismoProducto, producto, cantidad: 2);
        await _context.Productos.Where(p => p.Id == producto.Id).ExecuteUpdateAsync(p => p.SetProperty(x => x.PrecioCompra, 33m));

        await _service.CompletarDevolucionAsync(dev.Id, dev.RowVersion);

        var salida = Assert.Single(await MovimientosAsync(dev), m => m.Tipo == TipoMovimiento.Salida);
        Assert.Equal((33m, 66m), (salida.CostoUnitarioAlMomento, salida.CostoTotalAlMomento));
    }

    [Fact]
    public async Task Cambio_MismoProducto_NoTieneDiferenciaDePrecio_AunqueHoyCueste_Distinto()
    {
        var producto = await SeedProductoAsync(stockActual: 10m);
        var dev = await SeedCambioAprobadoAsync(TipoResolucionDevolucion.CambioMismoProducto, producto);
        await _context.Productos.Where(p => p.Id == producto.Id).ExecuteUpdateAsync(p => p.SetProperty(x => x.PrecioVenta, 80m));

        Assert.Null(await _service.ObtenerDiferenciaDeCambioAsync(dev, null));
        var completada = await _service.CompletarDevolucionAsync(dev.Id, dev.RowVersion);

        Assert.Equal(EstadoDevolucion.Completada, completada.Estado);
        Assert.Null(await _service.ObtenerDineroDelCambioAsync(completada));
        Assert.Empty(await _context.MovimientosCaja.ToListAsync());
        Assert.Empty(await _context.NotasCredito.ToListAsync());
    }

    [Fact]
    public async Task Cambio_OtroProducto_SaleElQueSeEligio()
    {
        var devuelto = await SeedProductoAsync(stockActual: 10m);
        var elegido = await SeedProductoAsync(stockActual: 5m);
        // Dos de $ 25 por uno de $ 50: a precio de hoy cuestan lo mismo, no hay diferencia que resolver.
        await _context.Productos.Where(p => p.Id == elegido.Id).ExecuteUpdateAsync(p => p.SetProperty(x => x.PrecioVenta, 25m));
        var dev = await SeedCambioAprobadoAsync(TipoResolucionDevolucion.CambioOtroProducto, devuelto);

        var completada = await _service.CompletarDevolucionAsync(dev.Id, dev.RowVersion, Lleva(elegido, 2));

        Assert.Equal((11m, 3m), (await StockAsync(devuelto), await StockAsync(elegido)));
        Assert.Equal(new[] { (elegido.Id, TipoMovimiento.Salida, 2m), (devuelto.Id, TipoMovimiento.Entrada, 1m) },
            (await MovimientosAsync(dev)).Select(m => (m.ProductoId, m.Tipo, m.Cantidad)));
        var entregado = Assert.Single(await _service.ObtenerEntregadoEnCambioAsync(completada));
        Assert.Equal((elegido.Codigo, 2m), (entregado.Codigo, entregado.Cantidad));
        Assert.Empty(await _context.NotasCredito.ToListAsync());
    }

    [Fact]
    public async Task Cambio_OtroProducto_PuedeLlevarseMasDeUno_YLosRenglonesVaciosNoCuentan()
    {
        var devuelto = await SeedProductoAsync(stockActual: 0m);
        var (uno, dos) = (await SeedProductoAsync(stockActual: 5m), await SeedProductoAsync(stockActual: 5m));
        // Devuelve cuatro: lo que se lleva (cuatro, del mismo precio) vale lo mismo.
        var dev = await SeedCambioAprobadoAsync(TipoResolucionDevolucion.CambioOtroProducto, devuelto, cantidad: 4);

        await _service.CompletarDevolucionAsync(dev.Id, dev.RowVersion, [.. Lleva(uno), new(), .. Lleva(dos, 3)]);

        Assert.Equal((4m, 2m), (await StockAsync(uno), await StockAsync(dos)));
    }

    [Fact]
    public async Task Cambio_OtroProducto_ElServidorValidaQueYCuantos()
    {
        var devuelto = await SeedProductoAsync(stockActual: 10m);
        var elegido = await SeedProductoAsync(stockActual: 5m);
        var inactivo = await SeedProductoAsync(stockActual: 5m);
        await _context.Productos.Where(p => p.Id == inactivo.Id).ExecuteUpdateAsync(p => p.SetProperty(x => x.Activo, false));
        var dev = await SeedCambioAprobadoAsync(TipoResolucionDevolucion.CambioOtroProducto, devuelto);

        await RechazaSinMoverNadaAsync(dev, "Falta decir qué producto se lleva");
        await RechazaSinMoverNadaAsync(dev, "Falta decir qué producto se lleva", new CambioEntregaRenglon { Cantidad = 1 });
        await RechazaSinMoverNadaAsync(dev, "No hay un producto activo con el código «NO-EXISTE»", new CambioEntregaRenglon { Codigo = "NO-EXISTE", Cantidad = 1 });
        await RechazaSinMoverNadaAsync(dev, "No hay un producto activo", Lleva(inactivo));
        await RechazaSinMoverNadaAsync(dev, "Escribí cuántos se lleva", Lleva(elegido, null));
        await RechazaSinMoverNadaAsync(dev, "Escribí cuántos se lleva", Lleva(elegido, 0));
        await RechazaSinMoverNadaAsync(dev, "es lo que el cliente devuelve", Lleva(devuelto));
        await RechazaSinMoverNadaAsync(dev, "está en dos renglones", [.. Lleva(elegido), .. Lleva(elegido)]);
    }

    [Fact]
    public async Task Cambio_SinStock_NoSeCompleta_YLoQueTraeElClienteNoCuenta()
    {
        var producto = await SeedProductoAsync(stockActual: 0m);
        var dev = await SeedCambioAprobadoAsync(TipoResolucionDevolucion.CambioMismoProducto, producto);
        var falta = $"No hay stock de {producto.Nombre} para el cambio: hay 0 y se necesita 1";

        await RechazaSinMoverNadaAsync(dev, falta);
        Assert.StartsWith(falta, Assert.Single(await _service.ObtenerEntregaDeCambioAsync(dev)).Falta);

        var otro = await SeedCambioAprobadoAsync(TipoResolucionDevolucion.CambioOtroProducto, producto);
        var pocos = await SeedProductoAsync(stockActual: 2m);
        await RechazaSinMoverNadaAsync(otro, "hay 2 y se necesitan 3", Lleva(pocos, 3));
        Assert.Equal((0m, 2m), (await StockAsync(producto), await StockAsync(pocos)));
    }

    [Fact]
    public async Task Cambio_MismoProductoDadoDeBaja_NoSeCompletaSinEntregarNada()
    {
        var producto = await SeedProductoAsync(stockActual: 0m);
        var dev = await SeedCambioAprobadoAsync(TipoResolucionDevolucion.CambioMismoProducto, producto);
        await _context.Productos.Where(p => p.Id == producto.Id).ExecuteUpdateAsync(p => p.SetProperty(x => x.IsDeleted, true));

        await RechazaSinMoverNadaAsync(dev, "hay 0 y se necesita 1");
    }

    [Fact]
    public async Task Cambio_ProductoConSerie_SaleLaUnidadElegida()
    {
        var producto = await SeedProductoAsync(stockActual: 2m);
        await _context.Productos.Where(p => p.Id == producto.Id).ExecuteUpdateAsync(p => p.SetProperty(x => x.RequiereNumeroSerie, true));
        var trae = await SeedProductoUnidadAsync(producto.Id);
        var (queda, sale) = (await SeedProductoUnidadAsync(producto.Id, EstadoUnidad.EnStock), await SeedProductoUnidadAsync(producto.Id, EstadoUnidad.EnStock));
        var dev = await SeedCambioAprobadoAsync(TipoResolucionDevolucion.CambioMismoProducto, producto, unidad: trae);

        await RechazaSinMoverNadaAsync(dev, "Elegí qué unidad");
        await RechazaSinMoverNadaAsync(dev, "Elegí qué unidad", Lleva(producto, 1, (int?)null));
        await RechazaSinMoverNadaAsync(dev, "Elegí una unidad de la lista", Lleva(producto, 1, SinNumero));
        await RechazaSinMoverNadaAsync(dev, "ya no está en stock", Lleva(producto, 1, trae.Id));

        var completada = await _service.CompletarDevolucionAsync(dev.Id, dev.RowVersion, Lleva(producto, 1, sale.Id));

        Assert.Equal(2m, await StockAsync(producto));
        Assert.Equal((EstadoUnidad.Devuelta, EstadoUnidad.EnStock), ((await UnidadAsync(trae)).Estado, (await UnidadAsync(queda)).Estado));
        var entregada = await UnidadAsync(sale);
        var linea = await _context.VentaDetalles.AsNoTracking().SingleAsync(d => d.VentaId == dev.VentaId);
        Assert.Equal((EstadoUnidad.Vendida, (int?)linea.Id, (int?)dev.ClienteId), (entregada.Estado, entregada.VentaDetalleId, entregada.ClienteId));
        Assert.NotNull(entregada.FechaVenta);
        var movimiento = await _context.ProductoUnidadMovimientos.AsNoTracking().SingleAsync(m => m.ProductoUnidadId == sale.Id);
        Assert.Equal((EstadoUnidad.EnStock, EstadoUnidad.Vendida, $"Devolucion:{dev.Id}"),
            (movimiento.EstadoAnterior, movimiento.EstadoNuevo, movimiento.OrigenReferencia));
        Assert.Contains(dev.NumeroDevolucion, movimiento.Motivo);
        Assert.Equal(sale.Id, Assert.Single(Assert.Single(await _service.ObtenerEntregadoEnCambioAsync(completada)).Unidades).Id);
    }

    [Fact]
    public async Task Cambio_ConSerieObligatoria_PeroSinUnidadesCargadas_NoSale()
    {
        var producto = await SeedProductoAsync(stockActual: 3m);
        await _context.Productos.Where(p => p.Id == producto.Id).ExecuteUpdateAsync(p => p.SetProperty(x => x.RequiereNumeroSerie, true));
        var dev = await SeedCambioAprobadoAsync(TipoResolucionDevolucion.CambioMismoProducto, producto);

        await RechazaSinMoverNadaAsync(dev, "se entrega con número de unidad: hay 0 en stock para elegir y se necesita 1");
    }

    [Fact]
    public async Task Cambio_ConUnidadesPeroSinSerieObligatoria_HayQueDecirCualSale()
    {
        // Tres en stock: dos con número y una sin.
        var devuelto = await SeedProductoAsync();
        var elegido = await SeedProductoAsync(stockActual: 3m);
        var (una, otra) = (await SeedProductoUnidadAsync(elegido.Id, EstadoUnidad.EnStock), await SeedProductoUnidadAsync(elegido.Id, EstadoUnidad.EnStock));
        // Devuelve dos: se lleva dos del mismo precio, sin diferencia.
        var dev = await SeedCambioAprobadoAsync(TipoResolucionDevolucion.CambioOtroProducto, devuelto, cantidad: 2);

        await RechazaSinMoverNadaAsync(dev, "Elegí qué unidad", Lleva(elegido));
        await RechazaSinMoverNadaAsync(dev, "Elegí las 2 unidades", Lleva(elegido, 2, una.Id, null));
        await RechazaSinMoverNadaAsync(dev, "dos veces la misma unidad", Lleva(elegido, 2, una.Id, una.Id));
        await RechazaSinMoverNadaAsync(dev, "hay 1 sin número de unidad", Lleva(elegido, 2, SinNumero, SinNumero));

        await _service.CompletarDevolucionAsync(dev.Id, dev.RowVersion, Lleva(elegido, 2, SinNumero, una.Id));

        Assert.Equal(1m, await StockAsync(elegido));
        Assert.Equal((EstadoUnidad.Vendida, EstadoUnidad.EnStock), ((await UnidadAsync(una)).Estado, (await UnidadAsync(otra)).Estado));
    }

    [Fact]
    public async Task Cambio_LaUnidadQueDevuelveYaEnStock_NoCuentaParaElCambio()
    {
        // Mercado Libre ya reingresó la unidad devuelta antes de completar el cambio.
        var producto = await SeedProductoAsync(stockActual: 1m);
        var trae = await SeedProductoUnidadAsync(producto.Id, EstadoUnidad.EnStock);
        var dev = await SeedCambioAprobadoAsync(TipoResolucionDevolucion.CambioMismoProducto, producto, unidad: trae);

        await RechazaSinMoverNadaAsync(dev, "sin contar lo que devuelve, hay 0 y se necesita 1");
        var enPantalla = await _service.ObtenerDevolucionAsync(dev.Id);
        Assert.NotNull(Assert.Single(await _service.ObtenerEntregaDeCambioAsync(enPantalla!)).Falta); // lo avisa y ofrece «Rechazar»
        _context.ChangeTracker.Clear();

        // Con otra unidad en stock, sale esa.
        await _context.Productos.Where(p => p.Id == producto.Id).ExecuteUpdateAsync(p => p.SetProperty(x => x.StockActual, 2m));
        var otra = await SeedProductoUnidadAsync(producto.Id, EstadoUnidad.EnStock);
        await _service.CompletarDevolucionAsync(dev.Id, dev.RowVersion, Lleva(producto, 1, otra.Id));
        Assert.Equal(EstadoUnidad.Vendida, (await UnidadAsync(otra)).Estado);
    }

    /// <summary>El servicio de stock real; antes de registrar las salidas, otra caja mueve ese stock.</summary>
    public class StockQueOtraCajaMueve : DispatchProxy
    {
        public IMovimientoStockService Real { get; set; } = null!;
        public Func<Task> OtraCaja { get; set; } = null!;

        protected override object? Invoke(MethodInfo? metodo, object?[]? args)
        {
            if (metodo!.Name == nameof(IMovimientoStockService.RegistrarSalidasAsync))
                OtraCaja().GetAwaiter().GetResult();
            return metodo.Invoke(Real, args);
        }
    }

    [Fact]
    public async Task Cambio_OtraCajaVendeLaQueNoTieneNumero_MientrasSeCompleta_NoSale()
    {
        // Dos en stock: una con número y una sin. El cambio se lleva la que no tiene.
        var devuelto = await SeedProductoAsync();
        var elegido = await SeedProductoAsync(stockActual: 2m);
        await SeedProductoUnidadAsync(elegido.Id, EstadoUnidad.EnStock);
        var dev = await SeedCambioAprobadoAsync(TipoResolucionDevolucion.CambioOtroProducto, devuelto);
        var stock = DispatchProxy.Create<IMovimientoStockService, StockQueOtraCajaMueve>();
        var intermediario = (StockQueOtraCajaMueve)(object)stock;
        intermediario.Real = new MovimientoStockService(_context, NullLogger<MovimientoStockService>.Instance);
        intermediario.OtraCaja = () => _context.Productos.Where(p => p.Id == elegido.Id).ExecuteUpdateAsync(p => p
            .SetProperty(x => x.StockActual, 1m)
            .SetProperty(x => x.RowVersion, new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 }));
        var servicio = CrearServicio(_context, stock);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => servicio.CompletarDevolucionAsync(dev.Id, dev.RowVersion, Lleva(elegido, 1, SinNumero)));

        Assert.Contains("El stock fue modificado por otro usuario", ex.Message);
        _context.ChangeTracker.Clear();
        Assert.Empty(await MovimientosAsync(dev));
        Assert.Equal(EstadoDevolucion.Aprobada, (await _context.Devoluciones.AsNoTracking().SingleAsync(d => d.Id == dev.Id)).Estado);
    }

    [Fact]
    public async Task Cambio_EnviadoDosVeces_TieneUnaSolaSalida()
    {
        var producto = await SeedProductoAsync(stockActual: 10m);
        var dev = await SeedCambioAprobadoAsync(TipoResolucionDevolucion.CambioMismoProducto, producto);
        // El segundo envío la leyó aprobada antes de que el primero terminara.
        await using var otroContexto = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        await otroContexto.Devoluciones.FirstAsync(d => d.Id == dev.Id);
        var otroServicio = CrearServicio(otroContexto);

        await _service.CompletarDevolucionAsync(dev.Id, dev.RowVersion);
        // SQLite no renueva el RowVersion solo.
        await _context.Devoluciones.Where(d => d.Id == dev.Id).ExecuteUpdateAsync(d => d.SetProperty(x => x.RowVersion, new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 }));

        await Assert.ThrowsAsync<InvalidOperationException>(() => otroServicio.CompletarDevolucionAsync(dev.Id, dev.RowVersion));
        _context.ChangeTracker.Clear();
        var repetida = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CompletarDevolucionAsync(dev.Id, dev.RowVersion));

        Assert.Contains("Solo se pueden completar devoluciones aprobadas", repetida.Message);
        Assert.Single(await MovimientosAsync(dev), m => m.Tipo == TipoMovimiento.Salida);
        Assert.Equal(10m, await StockAsync(producto));
    }

    [Theory]
    [InlineData(TipoResolucionDevolucion.NotaCredito)]
    [InlineData(TipoResolucionDevolucion.CambioMismoProducto)]
    public async Task SoloElCambioPorOtroProducto_TomaElProductoDelFormulario(TipoResolucionDevolucion tipo)
    {
        var devuelto = await SeedProductoAsync(stockActual: 10m);
        var otro = await SeedProductoAsync(stockActual: 5m);
        var dev = await SeedCambioAprobadoAsync(tipo, devuelto);

        await _service.CompletarDevolucionAsync(dev.Id, dev.RowVersion, Lleva(otro));

        Assert.Equal(5m, await StockAsync(otro));
        Assert.Equal(tipo == TipoResolucionDevolucion.NotaCredito ? 11m : 10m, await StockAsync(devuelto));
    }
}
