using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// Fase 4.9 (lote 1): «Confirmar y facturar» atómico e idempotente contra SQL Server real (servicios reales: venta, stock, caja,
// facturas). Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL (catálogo «qa_fin_conc*»).
// ---------------------------------------------------------------------------------------------

public sealed class ConfirmarYFacturarSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_f49cf";
}

public class ConfirmarYFacturarSqlServerTests : IClassFixture<ConfirmarYFacturarSqlHostFixture>, IAsyncLifetime
{
    private const decimal Precio = 10_000m;
    private readonly ConfirmarYFacturarSqlHostFixture _fx;

    public ConfirmarYFacturarSqlServerTests(ConfirmarYFacturarSqlHostFixture fx) => _fx = fx;

    public Task DisposeAsync() => Task.CompletedTask;

    public async Task InitializeAsync()
    {
        if (ConcEnv.SkipReason() != null) return;
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userId = new ConcCurrentUser().GetUserId();
        if (await ctx.Users.AnyAsync(u => u.Id == userId)) return;
        ctx.Users.Add(new ApplicationUser
        {
            Id = userId, UserName = ConcCurrentUser.Usuario, NormalizedUserName = ConcCurrentUser.Usuario.ToUpperInvariant(),
            Email = "qaconc@example.invalid", NormalizedEmail = "QACONC@EXAMPLE.INVALID", Activo = true, RowVersion = new byte[8]
        });
        await ctx.SaveChangesAsync();
    }

    private async Task<(int VentaId, int ProductoId)> SembrarVentaEfectivoAsync()
    {
        int productoId, clienteId;
        using (var scope = _fx.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
            var cliente = new Cliente
            {
                TipoDocumento = "DNI", NumeroDocumento = sufijo, Nombre = "F49", Apellido = "QA" + sufijo,
                Telefono = "0000000000", Domicilio = "QA 123", PuntajeCliente = 5, NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
            };
            var categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true };
            var marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true };
            ctx.AddRange(cliente, categoria, marca);
            await ctx.SaveChangesAsync();
            var producto = new Producto
            {
                Codigo = sufijo, Nombre = "Prod-" + sufijo, CategoriaId = categoria.Id, MarcaId = marca.Id,
                PrecioCompra = 10m, PrecioVenta = Precio, PorcentajeIVA = 21m, StockActual = 10m, Activo = true
            };
            ctx.Productos.Add(producto);
            await ctx.SaveChangesAsync();
            productoId = producto.Id;
            clienteId = cliente.Id;
        }

        using var s = _fx.Services.CreateScope();
        var creada = await s.ServiceProvider.GetRequiredService<IVentaService>().CreateAsync(new VentaViewModel
        {
            ClienteId = clienteId,
            FechaVenta = DateTime.UtcNow,
            TipoPago = TipoPago.Efectivo,
            Detalles = new List<VentaDetalleViewModel> { new() { ProductoId = productoId, Cantidad = 1, PrecioUnitario = Precio, Subtotal = Precio } }
        });
        return (creada.Id, productoId);
    }

    private async Task<ResultadoConfirmarYFacturar> ConfirmarYFacturarAsync(int ventaId, Guid clave, DateTime? emision = null)
    {
        using var scope = _fx.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IVentaService>().ConfirmarYFacturarAsync(
            ventaId, cobroDolares: null,
            new FacturaViewModel { VentaId = ventaId, Tipo = TipoFactura.B, FechaEmision = emision ?? DateTime.UtcNow }, clave);
    }

    private sealed record Foto(EstadoVenta Estado, decimal Stock, int Facturas, int MovimientosVenta, int MovimientosStock);

    private async Task<Foto> FotoAsync(int ventaId, int productoId)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return new Foto(
            await ctx.Ventas.AsNoTracking().Where(v => v.Id == ventaId).Select(v => v.Estado).FirstAsync(),
            await ctx.Productos.AsNoTracking().Where(p => p.Id == productoId).Select(p => p.StockActual).FirstAsync(),
            await ctx.Facturas.AsNoTracking().CountAsync(f => f.VentaId == ventaId && !f.IsDeleted),
            await ctx.MovimientosCaja.AsNoTracking().CountAsync(m => m.VentaId == ventaId && !m.IsDeleted),
            await ctx.MovimientosStock.AsNoTracking().CountAsync(m => m.ProductoId == productoId && !m.IsDeleted));
    }

    [SqlServerConcFact(DisplayName = "F49 [CYF-01] dos envíos simultáneos con la MISMA clave: una venta, una factura, un ingreso, un descuento de stock")]
    public async Task CYF01_MismaClaveEnParalelo_SeProcesaUnaSolaVez()
    {
        var (ventaId, productoId) = await SembrarVentaEfectivoAsync();
        var clave = Guid.NewGuid();

        var resultados = await Task.WhenAll(
            Task.Run(() => ConfirmarYFacturarAsync(ventaId, clave)),
            Task.Run(() => ConfirmarYFacturarAsync(ventaId, clave)));

        Assert.All(resultados, r => Assert.True(r.Facturada));
        Assert.Single(resultados, r => r.YaProcesada);
        Assert.Equal(resultados[0].NumeroFactura, resultados[1].NumeroFactura);
        Assert.Equal(new Foto(EstadoVenta.Facturada, 9m, 1, 1, 1), await FotoAsync(ventaId, productoId));
    }

    [SqlServerConcFact(DisplayName = "F49 [CYF-02] dos envíos simultáneos con claves DISTINTAS: uno gana, el otro se rechaza sin efectos")]
    public async Task CYF02_ClavesDistintasEnParalelo_UnoGana()
    {
        var (ventaId, productoId) = await SembrarVentaEfectivoAsync();

        var tareas = new[]
        {
            Task.Run(() => ConfirmarYFacturarAsync(ventaId, Guid.NewGuid())),
            Task.Run(() => ConfirmarYFacturarAsync(ventaId, Guid.NewGuid())),
        };
        try { await Task.WhenAll(tareas); } catch { /* el perdedor lanza: se evalúa abajo */ }

        Assert.Single(tareas, t => t.IsCompletedSuccessfully && t.Result.Facturada && !t.Result.YaProcesada);
        Assert.Single(tareas, t => t.IsFaulted);
        Assert.Equal(new Foto(EstadoVenta.Facturada, 9m, 1, 1, 1), await FotoAsync(ventaId, productoId));
    }

    [SqlServerConcFact(DisplayName = "F49 [CYF-03] la factura falla: no queda confirmada (stock, caja intactos) y el reintento del mismo envío factura una vez")]
    public async Task CYF03_FacturaFalla_RevierteTodo_YReintentoLimpio()
    {
        var (ventaId, productoId) = await SembrarVentaEfectivoAsync();
        var antes = await FotoAsync(ventaId, productoId);
        var clave = Guid.NewGuid();

        await Assert.ThrowsAsync<InvalidOperationException>(() => ConfirmarYFacturarAsync(ventaId, clave, new DateTime(2999, 1, 1)));
        Assert.Equal(antes, await FotoAsync(ventaId, productoId));

        var r = await ConfirmarYFacturarAsync(ventaId, clave);
        Assert.True(r.Facturada);
        Assert.Equal(new Foto(EstadoVenta.Facturada, 9m, 1, 1, antes.MovimientosStock + 1), await FotoAsync(ventaId, productoId));
    }
}
