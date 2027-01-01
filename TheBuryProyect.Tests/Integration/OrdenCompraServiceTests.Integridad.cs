using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// B-2 (P-41): se elimina solo un borrador y sin facturas ni notas del proveedor vigentes. B-10 (P-45): el cambio de estado controla la
/// versión que tenía la pantalla, y al editar una línea con el Id de otra orden se rechaza. La factura en vuelo contra la eliminación se
/// prueba en SQL Server (OrdenCompraIntegridadSqlServerTests, OC-DEL-01).
/// </summary>
public partial class OrdenCompraServiceTests
{
    private const string OrdenModificadaPorOtro = "La orden fue modificada por otro usuario. Recargá la página y volvé a intentar.";
    private const string LineaAjena = "Una de las líneas no pertenece a esta orden. Recargá la página y volvé a intentar.";

    private async Task<(bool Eliminada, EstadoOrdenCompra Estado)> FotoDeOrdenAsync(int ordenId)
    {
        var orden = await _context.OrdenesCompra.IgnoreQueryFilters().AsNoTracking().SingleAsync(o => o.Id == ordenId);
        return (orden.IsDeleted, orden.Estado);
    }

    /// <summary>La versión con un byte cambiado: la de una pantalla abierta antes de otro guardado.</summary>
    private static byte[] OtraVersion(byte[] version)
    {
        var otra = (byte[])version.Clone();
        otra[0] ^= 0xFF;
        return otra;
    }

    /// <summary>
    /// Otro usuario guardó la orden: en SQLite la versión no se renueva al guardar, así que se cambia a mano en la base. La orden que
    /// sigue rastreada en el contexto conserva la vieja, como la que el servicio leyó antes de ese guardado.
    /// </summary>
    private Task CambiarVersionEnLaBaseAsync(int ordenId) =>
        _context.Database.ExecuteSqlAsync($"UPDATE OrdenesCompra SET RowVersion = randomblob(8) WHERE Id = {ordenId}");

    // ------------------------------------------------------------------ B-2: eliminar solo un borrador

    [Theory]
    [InlineData(EstadoOrdenCompra.Enviada, "Enviada", "Si ya no la vas a usar, cancelala.")]
    [InlineData(EstadoOrdenCompra.Confirmada, "Confirmada", "Si ya no la vas a usar, cancelala.")]
    [InlineData(EstadoOrdenCompra.EnTransito, "En tránsito", "Si ya no la vas a usar, cancelala.")]
    [InlineData(EstadoOrdenCompra.Recibida, "Recibida", "Queda en el historial.")]
    [InlineData(EstadoOrdenCompra.Cancelada, "Cancelada", "Queda en el historial.")]
    public async Task Eliminar_FueraDeBorrador_SeRechazaDiciendoQueHacer_YNoSeElimina(EstadoOrdenCompra estado, string nombre, string queHacer)
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id, estado: estado);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.DeleteAsync(orden.Id));

        Assert.Equal($"La orden {orden.Numero} está {nombre}: solo se eliminan las órdenes en Borrador. {queHacer}", ex.Message);
        Assert.Equal((false, estado), await FotoDeOrdenAsync(orden.Id));
    }

    [Theory]
    [InlineData(TipoComprobanteProveedor.Factura, EstadoComprobanteProveedor.Pendiente)]
    [InlineData(TipoComprobanteProveedor.Factura, EstadoComprobanteProveedor.ParcialmentePagado)]
    [InlineData(TipoComprobanteProveedor.Factura, EstadoComprobanteProveedor.Pagado)]
    [InlineData(TipoComprobanteProveedor.NotaDebito, EstadoComprobanteProveedor.Pendiente)]
    [InlineData(TipoComprobanteProveedor.NotaCredito, EstadoComprobanteProveedor.Pendiente)]
    public async Task Eliminar_BorradorConUnComprobanteSinAnular_SeRechaza_YElNumeroNoSeLibera(TipoComprobanteProveedor tipo, EstadoComprobanteProveedor estado)
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);
        await SeedComprobanteAsync(proveedor.Id, orden.Id, tipo, estado);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.DeleteAsync(orden.Id));

        Assert.Equal(
            $"No se puede eliminar la orden {orden.Numero}: tiene facturas o notas del proveedor sin anular. Anulalas primero o, si no corresponde anularlas, cancelá la orden.",
            ex.Message);
        Assert.Equal((false, EstadoOrdenCompra.Borrador), await FotoDeOrdenAsync(orden.Id));
        Assert.Null(_context.Database.CurrentTransaction);
        Assert.True(await _service.NumeroOrdenExisteAsync(orden.Numero));
    }

    [Fact]
    public async Task Eliminar_BorradorConLaFacturaAnuladaOBorrada_SePermite()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);
        await SeedComprobanteAsync(proveedor.Id, orden.Id, TipoComprobanteProveedor.Factura, EstadoComprobanteProveedor.Anulado);
        await SeedComprobanteAsync(proveedor.Id, orden.Id, TipoComprobanteProveedor.Factura, EstadoComprobanteProveedor.Pendiente);
        foreach (var vigente in await _context.ComprobantesProveedor.Where(c => c.OrdenCompraId == orden.Id && c.Estado != EstadoComprobanteProveedor.Anulado).ToListAsync())
            vigente.IsDeleted = true;
        await _context.SaveChangesAsync();

        Assert.True(await _service.DeleteAsync(orden.Id));

        Assert.True((await FotoDeOrdenAsync(orden.Id)).Eliminada);
    }

    [Fact]
    public async Task Eliminar_LaOrdenCambiaEntreLaLecturaYElGuardado_SeRechazaConElMensajeDeSiempre()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);
        await CambiarVersionEnLaBaseAsync(orden.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.DeleteAsync(orden.Id));

        Assert.Equal(OrdenModificadaPorOtro, ex.Message);
        Assert.False((await FotoDeOrdenAsync(orden.Id)).Eliminada);
        Assert.Null(_context.Database.CurrentTransaction);
    }

    // ------------------------------------------------------------------ B-10: la versión en el cambio de estado

    [Fact]
    public async Task CambiarEstado_ConLaVersionDeLaPantalla_Cambia()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);

        Assert.True(await _service.CambiarEstadoAsync(orden.Id, EstadoOrdenCompra.Enviada, orden.RowVersion));

        Assert.Equal((false, EstadoOrdenCompra.Enviada), await FotoDeOrdenAsync(orden.Id));
    }

    [Theory]
    [InlineData(EstadoOrdenCompra.Enviada)]
    [InlineData(EstadoOrdenCompra.Cancelada)]
    public async Task CambiarEstado_ConUnaVersionVieja_SeRechazaYNoCambia(EstadoOrdenCompra destino)
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CambiarEstadoAsync(orden.Id, destino, OtraVersion(orden.RowVersion)));

        Assert.Equal(OrdenModificadaPorOtro, ex.Message);
        Assert.Equal((false, EstadoOrdenCompra.Borrador), await FotoDeOrdenAsync(orden.Id));
    }

    // Con la pantalla vieja sobre una orden que otro ya envió, el aviso es que la modificaron, no «de Enviada a Enviada».
    [Fact]
    public async Task CambiarEstado_PantallaViejaSobreUnaOrdenQueOtroYaAvanzo_AvisaQueLaModificaron()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);
        var versionDeLaPantalla = orden.RowVersion;
        await _service.CambiarEstadoAsync(orden.Id, EstadoOrdenCompra.Enviada);
        await CambiarVersionEnLaBaseAsync(orden.Id);
        _context.ChangeTracker.Clear();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CambiarEstadoAsync(orden.Id, EstadoOrdenCompra.Enviada, versionDeLaPantalla));

        Assert.Equal(OrdenModificadaPorOtro, ex.Message);
        Assert.Equal((false, EstadoOrdenCompra.Enviada), await FotoDeOrdenAsync(orden.Id));
    }

    [Fact]
    public async Task CambiarEstado_LaOrdenCambiaEntreLaLecturaYElGuardado_SeRechazaConElMensajeDeSiempre()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);
        var version = orden.RowVersion;
        await CambiarVersionEnLaBaseAsync(orden.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CambiarEstadoAsync(orden.Id, EstadoOrdenCompra.Enviada, version));

        Assert.Equal(OrdenModificadaPorOtro, ex.Message);
        Assert.Equal((false, EstadoOrdenCompra.Borrador), await FotoDeOrdenAsync(orden.Id));
    }

    // ------------------------------------------------------------------ B-10: la línea de otra orden

    [Fact]
    public async Task Update_ConLaLineaDeOtraOrden_SeRechazaSinGuardarNada()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var a = await SeedOrdenAsync(proveedor.Id, producto.Id, cantidad: 10);
        var b = await SeedOrdenAsync(proveedor.Id, producto.Id, cantidad: 3);
        var (lineaDeA, lineaDeB) = (a.Detalles.Single().Id, b.Detalles.Single().Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(new OrdenCompra
        {
            Id = a.Id, RowVersion = a.RowVersion, Numero = a.Numero, ProveedorId = proveedor.Id, FechaEmision = a.FechaEmision,
            Observaciones = "tocada",
            Detalles =
            [
                new() { Id = lineaDeA, ProductoId = producto.Id, Cantidad = 5, PrecioUnitario = 10m },
                new() { Id = lineaDeB, ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 10m }
            ]
        }));

        Assert.Equal(LineaAjena, ex.Message);
        _context.ChangeTracker.Clear();
        var lineas = (await _context.OrdenCompraDetalles.IgnoreQueryFilters().AsNoTracking().OrderBy(d => d.Id).ToListAsync())
            .Select(d => (d.Id, d.OrdenCompraId, d.Cantidad, d.IsDeleted));
        Assert.Equal(new[] { (lineaDeA, a.Id, 10, false), (lineaDeB, b.Id, 3, false) }, lineas);
        Assert.Null((await _context.OrdenesCompra.AsNoTracking().SingleAsync(o => o.Id == a.Id)).Observaciones);
    }

    [Theory]
    [InlineData(999_999)]
    [InlineData(-1)]
    public async Task Update_ConUnaLineaQueNoExiste_SeRechaza(int idInexistente)
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(new OrdenCompra
        {
            Id = orden.Id, RowVersion = orden.RowVersion, Numero = orden.Numero, ProveedorId = proveedor.Id, FechaEmision = orden.FechaEmision,
            Detalles = [new() { Id = idInexistente, ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 10m }]
        }));

        Assert.Equal(LineaAjena, ex.Message);
        _context.ChangeTracker.Clear();
        Assert.Single(await _context.OrdenCompraDetalles.AsNoTracking().Where(d => d.OrdenCompraId == orden.Id && !d.IsDeleted).ToListAsync());
    }

    // Una línea que la orden ya no tiene (la quitó otra edición) tampoco vuelve como nueva con su Id viejo.
    [Fact]
    public async Task Update_ConUnaLineaYaQuitada_SeRechaza()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var otro = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);
        var lineaQuitada = orden.Detalles.Single().Id;
        await _service.UpdateAsync(new OrdenCompra
        {
            Id = orden.Id, RowVersion = orden.RowVersion, Numero = orden.Numero, ProveedorId = proveedor.Id, FechaEmision = orden.FechaEmision,
            Detalles = [new() { ProductoId = otro.Id, Cantidad = 1, PrecioUnitario = 10m }]
        });
        _context.ChangeTracker.Clear();
        var actual = await _context.OrdenesCompra.AsNoTracking().SingleAsync(o => o.Id == orden.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(new OrdenCompra
        {
            Id = orden.Id, RowVersion = actual.RowVersion, Numero = orden.Numero, ProveedorId = proveedor.Id, FechaEmision = orden.FechaEmision,
            Detalles = [new() { Id = lineaQuitada, ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 10m }]
        }));

        Assert.Equal(LineaAjena, ex.Message);
    }
}
