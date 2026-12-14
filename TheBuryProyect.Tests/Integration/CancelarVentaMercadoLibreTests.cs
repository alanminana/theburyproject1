using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Tests.Concurrency;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// P13: si Mercado Libre ya reingresó el stock de una orden, su venta se cancela sin volver a sumarlo. Todo lo demás de la cancelación queda igual:
/// condiciones, reversión de caja, anulación de la factura y unidades físicas. Servicios reales por DI; las carreras están en
/// Concurrency/BajaProveedorYOrdenMlSqlServerTests.DineroYStockMl.cs. La misma garantía al completar una devolución está en el archivo .Devoluciones.cs.
/// </summary>
[Collection("HttpIntegration.2")]
public sealed partial class CancelarVentaMercadoLibreTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private const string Usuario = "Sistema"; // sin HttpContext, el usuario actual
    private const string Marca = "Stock=ya reingresado por Mercado Libre";

    public enum Camino
    {
        SinOrdenMl, SinDevolucion, NoReingresa, Danado, ReclamoDanado,
        Devolucion, DevolucionYReclamoPosterior, Reclamo, ReclamoYOtroReclamo, SoloElMovimiento
    }

    [Theory]
    // Mercado Libre no devolvió el stock: cancelar lo suma, como siempre.
    [InlineData(Camino.SinOrdenMl, EstadoVenta.Confirmada, false)]
    [InlineData(Camino.SinDevolucion, EstadoVenta.Confirmada, false)]
    [InlineData(Camino.SinDevolucion, EstadoVenta.Facturada, false)]
    [InlineData(Camino.NoReingresa, EstadoVenta.Confirmada, false)]
    [InlineData(Camino.Danado, EstadoVenta.Confirmada, false)]
    [InlineData(Camino.ReclamoDanado, EstadoVenta.Confirmada, false)]
    // Mercado Libre ya lo devolvió: cancelar no lo suma, aunque un reclamo posterior haya pisado el estado de la orden.
    [InlineData(Camino.Devolucion, EstadoVenta.Confirmada, true)]
    [InlineData(Camino.Devolucion, EstadoVenta.Facturada, true)]
    [InlineData(Camino.DevolucionYReclamoPosterior, EstadoVenta.Confirmada, true)]
    [InlineData(Camino.Reclamo, EstadoVenta.Confirmada, true)]
    [InlineData(Camino.Reclamo, EstadoVenta.Facturada, true)]
    [InlineData(Camino.ReclamoYOtroReclamo, EstadoVenta.Confirmada, true)]
    [InlineData(Camino.SoloElMovimiento, EstadoVenta.Confirmada, true)]
    public async Task Cancelar_SumaElStockSoloSiMercadoLibreNoLoDevolvio(Camino camino, EstadoVenta estado, bool yaDevuelto)
    {
        var v = await SembrarAsync(camino != Camino.SinOrdenMl, estado);
        await RecorrerAsync(camino, v);
        Assert.Equal(yaDevuelto ? 10m : 8m, (await FotoAsync(v)).Stock);

        Assert.True(await CancelarAsync(v.VentaId));

        var foto = await FotoAsync(v);
        // Había 10, se vendieron 2: quedan 10 por cualquier camino, con una sola entrada.
        Assert.Equal((EstadoVenta.Cancelada, 10m, 1), (foto.Estado, foto.Stock, foto.Entradas));
        // Caja y factura, igual en todos los caminos: un egreso por el importe de la venta y la factura anulada.
        Assert.Equal((1, 100m, estado == EstadoVenta.Facturada), (foto.Reversiones, foto.Revertido, foto.FacturaAnulada));
        // La unidad con serie que seguía vendida vuelve a disponible; la que el reclamo apartó por dañada, no.
        Assert.Equal(camino == Camino.ReclamoDanado ? EstadoUnidad.Devuelta : EstadoUnidad.EnStock, foto.Unidad);
        Assert.Equal(yaDevuelto, foto.Auditoria.Contains(Marca));
        Assert.EndsWith("Motivo=QA P13", foto.Auditoria);

        // Repetirla se rechaza y no cambia nada.
        await Assert.ThrowsAsync<InvalidOperationException>(() => CancelarAsync(v.VentaId));
        Assert.Equal(foto, await FotoAsync(v));
    }

    /// <summary>Las demás condiciones siguen: con una devolución viva no se cancela, aunque Mercado Libre ya haya devuelto el stock.</summary>
    [Fact]
    public async Task Cancelar_ConUnaDevolucionViva_SigueRechazada()
    {
        var v = await SembrarAsync(conOrden: true, EstadoVenta.Confirmada);
        await RecorrerAsync(Camino.Devolucion, v);
        await EnScopeAsync(async s =>
        {
            var ctx = s.GetRequiredService<AppDbContext>();
            ctx.Devoluciones.Add(new Devolucion
            {
                VentaId = v.VentaId, ClienteId = v.ClienteId, NumeroDevolucion = "DEV-" + v.VentaId, Estado = EstadoDevolucion.Pendiente,
                Descripcion = "QA", FechaDevolucion = DateTime.UtcNow
            });
            return await ctx.SaveChangesAsync();
        });
        var antes = await FotoAsync(v);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CancelarAsync(v.VentaId));

        Assert.Contains("tiene devoluciones registradas", ex.Message);
        Assert.Equal(antes, await FotoAsync(v));
    }

    // ------------------------------------------------------------------ recorridos

    private async Task RecorrerAsync(Camino camino, Sembrada v)
    {
        switch (camino)
        {
            case Camino.NoReingresa: await DecidirAsync(v, MercadoLibreDevolucionEstado.NoReingresa); break;
            case Camino.Danado: await DecidirAsync(v, MercadoLibreDevolucionEstado.Danado); break;
            case Camino.ReclamoDanado: await ResolverReclamoAsync(v, MercadoLibreClaimAccionStock.Danado); break;
            case Camino.Devolucion: await DecidirAsync(v, MercadoLibreDevolucionEstado.StockReingresado); break;
            case Camino.Reclamo: await ResolverReclamoAsync(v, MercadoLibreClaimAccionStock.ReingresarStock); break;
            case Camino.DevolucionYReclamoPosterior:
                await DecidirAsync(v, MercadoLibreDevolucionEstado.StockReingresado);
                await ResolverReclamoAsync(v, MercadoLibreClaimAccionStock.NoReingresar);
                break;
            case Camino.ReclamoYOtroReclamo:
                await ResolverReclamoAsync(v, MercadoLibreClaimAccionStock.ReingresarStock);
                await ResolverReclamoAsync(v, MercadoLibreClaimAccionStock.NoReingresar);
                break;
            case Camino.SoloElMovimiento:
                // Antes de P10 el stock y la orden se guardaban por separado: puede haber entradas sin el estado en la orden.
                await DecidirAsync(v, MercadoLibreDevolucionEstado.StockReingresado);
                await EnScopeAsync(s => s.GetRequiredService<AppDbContext>().MercadoLibreOrders.Where(o => o.Id == v.OrdenId)
                    .ExecuteUpdateAsync(x => x.SetProperty(o => o.DevolucionEstado, MercadoLibreDevolucionEstado.Ninguna)));
                break;
        }
    }

    private Task DecidirAsync(Sembrada v, MercadoLibreDevolucionEstado decision) => EnScopeAsync(async s =>
    {
        await s.GetRequiredService<IMercadoLibreOrderService>().DecidirDevolucionAsync(v.OrdenId, decision, null, Usuario);
        return true;
    });

    private Task ResolverReclamoAsync(Sembrada v, MercadoLibreClaimAccionStock accion) => EnScopeAsync(async s =>
    {
        var ctx = s.GetRequiredService<AppDbContext>();
        var reclamo = new MercadoLibreClaim
        {
            MercadoLibreOrderId = v.OrdenId, MercadoLibreClaimId = "QA-" + Guid.NewGuid().ToString("N"), Tipo = MercadoLibreClaimTipo.Devolucion,
            Estado = MercadoLibreClaimEstado.PendienteRevision, Motivo = "QA", FechaCreacionUtc = DateTime.UtcNow
        };
        ctx.Add(reclamo);
        await ctx.SaveChangesAsync();
        await s.GetRequiredService<IMercadoLibreOrderService>().ResolverClaimAsync(
            reclamo.Id, accion, MercadoLibreClaimAccionEconomica.SinImpacto, "QA", null, Usuario);
        return true;
    });

    private Task<bool> CancelarAsync(int ventaId) =>
        EnScopeAsync(s => s.GetRequiredService<IVentaService>().CancelarVentaAsync(ventaId, "QA P13"));

    // ------------------------------------------------------------------ siembra y fotos

    private sealed record Sembrada(int VentaId, int OrdenId, int ProductoId, int ClienteId, int UnidadId);

    private sealed record Foto(
        EstadoVenta Estado, decimal Stock, int Entradas, int Reversiones, decimal Revertido, bool FacturaAnulada, EstadoUnidad Unidad, string Auditoria);

    /// <summary>Venta de contado de 2 × $50 ya descontada del stock (10 → 8), con su ingreso en caja y una unidad con serie.</summary>
    private Task<Sembrada> SembrarAsync(bool conOrden, EstadoVenta estado) => EnScopeAsync(async s =>
    {
        var ctx = s.GetRequiredService<AppDbContext>();
        var apertura = await ConcSeed.SembrarAperturaAsync(ctx, Usuario);
        var x = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var cliente = new Cliente { Nombre = "QA", Apellido = x, TipoDocumento = "DNI", NumeroDocumento = x, Telefono = "0", Domicilio = "QA" };
        var producto = new Producto
        {
            Codigo = x, Nombre = "QA " + x, Categoria = new Categoria { Codigo = x, Nombre = x }, Marca = new Marca { Codigo = x, Nombre = x },
            PrecioCompra = 10m, PrecioVenta = 50m, PorcentajeIVA = 21m, StockActual = 8m, Activo = true
        };
        ctx.AddRange(cliente, producto);
        await ctx.SaveChangesAsync();

        var venta = new Venta
        {
            Numero = "VML" + x, ClienteId = cliente.Id, Estado = estado, TipoPago = TipoPago.Efectivo, FechaVenta = DateTime.UtcNow,
            AperturaCajaId = apertura, Subtotal = 100m, Total = 100m
        };
        venta.Detalles.Add(new VentaDetalle
        {
            ProductoId = producto.Id, Cantidad = 2, PrecioUnitario = 50m, Subtotal = 100m, CostoUnitarioAlMomento = 10m, CostoTotalAlMomento = 20m
        });
        ctx.Ventas.Add(venta);
        await ctx.SaveChangesAsync();

        var unidad = new ProductoUnidad
        {
            ProductoId = producto.Id, CodigoInternoUnidad = "U-" + x, NumeroSerie = "S-" + x, Estado = EstadoUnidad.Vendida,
            VentaDetalleId = venta.Detalles.Single().Id, ClienteId = cliente.Id, FechaVenta = DateTime.UtcNow
        };
        ctx.AddRange(unidad, new MovimientoCaja
        {
            AperturaCajaId = apertura, Tipo = TipoMovimientoCaja.Ingreso, Concepto = ConceptoMovimientoCaja.VentaEfectivo, TipoPago = TipoPago.Efectivo,
            EstadoAcreditacion = EstadoAcreditacionMovimientoCaja.Acreditado, Monto = 100m, Descripcion = "Venta " + venta.Numero,
            Referencia = venta.Numero, ReferenciaId = venta.Id, VentaId = venta.Id, Usuario = Usuario, FechaMovimiento = DateTime.UtcNow
        });
        if (estado == EstadoVenta.Facturada)
            ctx.Facturas.Add(new Factura { VentaId = venta.Id, Numero = "B-" + x, Subtotal = 100m, Total = 100m });
        await ctx.SaveChangesAsync();
        if (!conOrden)
            return new Sembrada(venta.Id, 0, producto.Id, cliente.Id, unidad.Id);

        var orden = new MercadoLibreOrder
        {
            Account = new MercadoLibreAccount
            {
                MeliUserId = Random.Shared.NextInt64(1, long.MaxValue), Nickname = "QA", AccessTokenEncrypted = "x", RefreshTokenEncrypted = "x", Activa = true
            },
            MeliOrderId = 700_000 + venta.Id, Status = "paid", TotalAmount = 100m, FechaCreacionUtc = DateTime.UtcNow, VentaId = venta.Id,
            EstadoInterno = MercadoLibreOrderEstadoInterno.VentaCreada
        };
        orden.Items.Add(new MercadoLibreOrderItem { ItemId = "MLA" + x, Titulo = "QA", Cantidad = 2, PrecioUnitario = 50m, UnidadesAsignadas = unidad.Id.ToString() });
        ctx.Add(orden);
        await ctx.SaveChangesAsync();
        return new Sembrada(venta.Id, orden.Id, producto.Id, cliente.Id, unidad.Id);
    });

    private Task<Foto> FotoAsync(Sembrada v) => EnScopeAsync(async s =>
    {
        var ctx = s.GetRequiredService<AppDbContext>();
        var reversiones = await ctx.MovimientosCaja
            .Where(m => m.VentaId == v.VentaId && m.Tipo == TipoMovimientoCaja.Egreso && m.Concepto == ConceptoMovimientoCaja.ReversionVenta)
            .Select(m => m.Monto).ToListAsync();
        return new Foto(
            await ctx.Ventas.Where(x => x.Id == v.VentaId).Select(x => x.Estado).SingleAsync(),
            await ctx.Productos.Where(x => x.Id == v.ProductoId).Select(x => x.StockActual).SingleAsync(),
            await ctx.MovimientosStock.CountAsync(m => m.ProductoId == v.ProductoId && m.Tipo == TipoMovimiento.Entrada),
            reversiones.Count, reversiones.Sum(),
            await ctx.Facturas.AnyAsync(f => f.VentaId == v.VentaId && f.Anulada),
            await ctx.ProductoUnidades.Where(u => u.Id == v.UnidadId).Select(u => u.Estado).SingleAsync(),
            string.Join("|", await ctx.SeguridadEventosAuditoria
                .Where(e => e.Accion == "CancelarVenta" && e.Entidad == "Venta:" + v.VentaId).Select(e => e.Detalle).ToListAsync()));
    });

    private async Task<T> EnScopeAsync<T>(Func<IServiceProvider, Task<T>> operacion)
    {
        using var scope = factory.Services.CreateScope();
        return await operacion(scope.ServiceProvider);
    }
}
