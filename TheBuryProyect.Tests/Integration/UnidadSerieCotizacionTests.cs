using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Tests.Concurrency;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>Host de pruebas con el usuario de las carreras (todos los permisos) para confirmar desde la conversión.</summary>
public sealed class FabricaUnidadSerieCotizacion : CustomWebApplicationFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(s =>
        {
            s.RemoveAll<ICurrentUserService>();
            s.AddScoped<ICurrentUserService, ConcCurrentUser>();
        });
    }
}

/// <summary>
/// A1/A2 (cierre integral final 2026-12-15, decisión del propietario): la conversión de una cotización NO marca la unidad con número de serie;
/// queda EnStock y la marca Vendida la confirmación (en un paso o después), igual que la venta directa. Una venta convertida con la regla
/// anterior (unidad ya Vendida y ligada a su propia línea) se confirma, se edita y se cancela sin volver a marcarla ni descontar el stock dos
/// veces. Servicios reales por DI sobre SQLite; las carreras contra SQL Server están en Concurrency/UnidadSerieCotizacionSqlServerTests.cs.
/// </summary>
[Collection("HttpIntegration.3")]
public sealed class UnidadSerieCotizacionTests(FabricaUnidadSerieCotizacion factory) : IClassFixture<FabricaUnidadSerieCotizacion>, IAsyncLifetime
{
    private const decimal Precio = 10_000m;
    private const decimal StockInicial = 10m;

    public Task InitializeAsync() => EnScopeAsync(async s =>
    {
        var ctx = s.GetRequiredService<AppDbContext>();
        var usuarioId = new ConcCurrentUser().GetUserId(); // vendedor de las ventas
        if (!await ctx.Users.AnyAsync(u => u.Id == usuarioId))
        {
            ctx.Users.Add(new ApplicationUser
            {
                Id = usuarioId, UserName = ConcCurrentUser.Usuario, NormalizedUserName = ConcCurrentUser.Usuario.ToUpperInvariant(),
                Email = "qaconc@example.invalid", NormalizedEmail = "QACONC@EXAMPLE.INVALID", Activo = true, RowVersion = new byte[8]
            });
            await ctx.SaveChangesAsync();
        }
        if (!await ctx.AperturasCaja.AnyAsync(a => !a.Cerrada && a.UsuarioApertura == ConcCurrentUser.Usuario))
            await ConcSeed.SembrarAperturaAsync(ctx);
        return true;
    });

    public Task DisposeAsync() => Task.CompletedTask;

    // ------------------------------------------------------------------ A1: la conversión no marca, la confirmación sí

    [Fact]
    public async Task Convertir_ConUnidad_LaDejaEnStockHastaConfirmar()
    {
        var e = await SembrarAsync();

        var r = await ConvertirAsync(e.CotizacionId);

        Assert.True(r.Exitoso, string.Join(" | ", r.Errores));
        Assert.Equal(new Foto(EstadoVenta.Cotizacion, EstadoUnidad.EnStock, false, 0, 0, StockInicial, 0), await FotoAsync(e, r.VentaId!.Value));
        // La línea vigente ya la tiene: el índice único impide que otra venta la tome.
        Assert.Equal(1, await LineasVigentesConLaUnidadAsync(e.UnidadId));
    }

    [Fact]
    public async Task Convertir_YConfirmarEnUnPaso_MarcaLaUnidadUnaVez_YDescuentaElStockUnaVez()
    {
        var e = await SembrarAsync();

        var r = await ConvertirAsync(e.CotizacionId, confirmar: true);

        Assert.True(r.Exitoso, string.Join(" | ", r.Errores));
        Assert.True(r.VentaConfirmada, r.MensajeConfirmacion);
        Assert.Equal(new Foto(EstadoVenta.Confirmada, EstadoUnidad.Vendida, true, 1, 0, StockInicial - 1, 1), await FotoAsync(e, r.VentaId!.Value));
    }

    [Fact]
    public async Task Convertir_YConfirmarDespues_MarcaLaUnidadUnaVez_YDescuentaElStockUnaVez()
    {
        var e = await SembrarAsync();
        var ventaId = (await ConvertirAsync(e.CotizacionId)).VentaId!.Value;

        Assert.True(await ConfirmarAsync(ventaId));

        Assert.Equal(new Foto(EstadoVenta.Confirmada, EstadoUnidad.Vendida, true, 1, 0, StockInicial - 1, 1), await FotoAsync(e, ventaId));
    }

    [Fact]
    public async Task Convertir_ConUnidadYaEnOtraVenta_SeRechazaConMensaje_SinCrearVenta()
    {
        var e = await SembrarAsync();
        // Una venta directa sin confirmar ya lleva la unidad (sigue EnStock: la venta directa tampoco la marca hasta confirmar).
        await CrearVentaDirectaAsync(e.ClienteId, e.ProductoId, e.UnidadId);
        var codigo = await CodigoAsync(e.UnidadId);

        var r = await ConvertirAsync(e.CotizacionId);

        Assert.False(r.Exitoso);
        Assert.Contains($"La unidad '{codigo}' ya está en otra venta", Assert.Single(r.Errores));
        Assert.Equal((EstadoCotizacion.Emitida, 0), await FotoCotizacionAsync(e.CotizacionId));
        Assert.Equal(1, await LineasVigentesConLaUnidadAsync(e.UnidadId));
    }

    // ------------------------------------------------------------------ A1: venta convertida con la regla anterior

    [Fact]
    public async Task VentaLegada_SeConfirma_SinVolverAMarcarLaUnidad_NiDescontarDosVeces()
    {
        var e = await SembrarAsync();
        var ventaId = (await ConvertirAsync(e.CotizacionId)).VentaId!.Value;
        await DejarComoLaReglaAnteriorAsync(ventaId, e.UnidadId);
        Assert.Equal(new Foto(EstadoVenta.Cotizacion, EstadoUnidad.Vendida, true, 1, 0, StockInicial, 0), await FotoAsync(e, ventaId));

        Assert.True(await ConfirmarAsync(ventaId));

        Assert.Equal(new Foto(EstadoVenta.Confirmada, EstadoUnidad.Vendida, true, 1, 0, StockInicial - 1, 1), await FotoAsync(e, ventaId));
    }

    [Fact]
    public async Task VentaLegada_SeEditaConservandoLaUnidad_YAlConfirmarQuedaLigadaALaLineaVigente()
    {
        var e = await SembrarAsync();
        var ventaId = (await ConvertirAsync(e.CotizacionId)).VentaId!.Value;
        await DejarComoLaReglaAnteriorAsync(ventaId, e.UnidadId);

        await EditarAsync(ventaId, (e.ProductoId, e.UnidadId));

        // La edición recrea la línea; la unidad no se marca otra vez.
        Assert.Equal(EstadoUnidad.Vendida, (await FotoAsync(e, ventaId)).Unidad);
        Assert.Equal(1, await LineasVigentesConLaUnidadAsync(e.UnidadId));
        Assert.True(await ConfirmarAsync(ventaId));
        Assert.Equal(new Foto(EstadoVenta.Confirmada, EstadoUnidad.Vendida, true, 1, 0, StockInicial - 1, 1), await FotoAsync(e, ventaId));
    }

    [Fact]
    public async Task VentaLegada_EditadaConOtraUnidad_AlConfirmarDevuelveLaQuitada()
    {
        var e = await SembrarAsync();
        var otra = await CrearUnidadAsync(e.ProductoId);
        var ventaId = (await ConvertirAsync(e.CotizacionId)).VentaId!.Value;
        await DejarComoLaReglaAnteriorAsync(ventaId, e.UnidadId);

        await EditarAsync(ventaId, (e.ProductoId, otra));
        Assert.True(await ConfirmarAsync(ventaId));

        var quitada = await UnidadAsync(e.UnidadId);
        Assert.Equal((EstadoUnidad.EnStock, (int?)null, (int?)null), (quitada.Estado, quitada.VentaDetalleId, quitada.ClienteId));
        Assert.Equal((EstadoUnidad.Vendida, EstadoUnidad.EnStock, $"ConfirmacionVenta:{ventaId}"), await UltimoMovimientoAsync(e.UnidadId));
        Assert.Equal(new Foto(EstadoVenta.Confirmada, EstadoUnidad.Vendida, true, 1, 0, StockInicial - 1, 1), await FotoAsync(e with { UnidadId = otra }, ventaId));
    }

    [Fact]
    public async Task UnidadVendidaPorOtraVenta_SeSigueRechazandoAlConfirmarYAlEditar()
    {
        var e = await SembrarAsync();
        var ventaId = (await ConvertirAsync(e.CotizacionId)).VentaId!.Value;
        // Inconsistencia sembrada: la unidad figura Vendida por la línea de OTRA venta.
        var ajena = await SembrarAsync();
        var otraVenta = await CrearVentaDirectaAsync(ajena.ClienteId, ajena.ProductoId, ajena.UnidadId);
        var lineaAjena = await EnScopeAsync(s => s.GetRequiredService<AppDbContext>().VentaDetalles.Where(d => d.VentaId == otraVenta).Select(d => d.Id).SingleAsync());
        await EnScopeAsync(s => s.GetRequiredService<AppDbContext>().ProductoUnidades.Where(u => u.Id == e.UnidadId)
            .ExecuteUpdateAsync(x => x.SetProperty(u => u.Estado, EstadoUnidad.Vendida).SetProperty(u => u.VentaDetalleId, (int?)lineaAjena)));
        var esperado = $"La unidad '{await CodigoAsync(e.UnidadId)}' no está disponible (estado: Vendida).";

        Assert.Equal(esperado, (await Assert.ThrowsAsync<InvalidOperationException>(() => ConfirmarAsync(ventaId))).Message);
        Assert.Equal(esperado, (await Assert.ThrowsAsync<InvalidOperationException>(() => EditarAsync(ventaId, (e.ProductoId, e.UnidadId)))).Message);

        var unidad = await UnidadAsync(e.UnidadId);
        Assert.Equal((EstadoUnidad.Vendida, (int?)lineaAjena), (unidad.Estado, unidad.VentaDetalleId));
        Assert.Equal(EstadoVenta.Cotizacion, (await FotoAsync(e, ventaId)).Venta);
        Assert.Equal(StockInicial, (await FotoAsync(e, ventaId)).Stock);
    }

    // ------------------------------------------------------------------ A2: cancelar y eliminar sin confirmar

    [Fact]
    public async Task CancelarConvertidaSinConfirmar_NoTocaLaUnidad_YLaLiberaParaOtraVenta()
    {
        var e = await SembrarAsync();
        var ventaId = (await ConvertirAsync(e.CotizacionId)).VentaId!.Value;

        Assert.True(await CancelarAsync(ventaId));

        Assert.Equal(new Foto(EstadoVenta.Cancelada, EstadoUnidad.EnStock, false, 0, 0, StockInicial, 0), await FotoAsync(e, ventaId));
        Assert.Equal(0, await LineasVigentesConLaUnidadAsync(e.UnidadId));
        await Assert.ThrowsAsync<InvalidOperationException>(() => CancelarAsync(ventaId));
        Assert.Equal(new Foto(EstadoVenta.Cancelada, EstadoUnidad.EnStock, false, 0, 0, StockInicial, 0), await FotoAsync(e, ventaId));

        var otra = await CrearVentaDirectaAsync(e.ClienteId, e.ProductoId, e.UnidadId);
        Assert.True(await ConfirmarAsync(otra));
        Assert.Equal(EstadoUnidad.Vendida, (await UnidadAsync(e.UnidadId)).Estado);
    }

    [Fact]
    public async Task CancelarVentaLegadaSinConfirmar_DevuelveLaUnidadConUnSoloMovimiento()
    {
        var e = await SembrarAsync();
        var ventaId = (await ConvertirAsync(e.CotizacionId)).VentaId!.Value;
        await DejarComoLaReglaAnteriorAsync(ventaId, e.UnidadId);

        Assert.True(await CancelarAsync(ventaId));

        var libre = await UnidadAsync(e.UnidadId);
        Assert.Equal((EstadoUnidad.EnStock, (int?)null, (int?)null, (DateTime?)null), (libre.Estado, libre.VentaDetalleId, libre.ClienteId, libre.FechaVenta));
        Assert.Equal((EstadoUnidad.Vendida, EstadoUnidad.EnStock, $"CancelacionVenta:{ventaId}"), await UltimoMovimientoAsync(e.UnidadId));
        // Sin confirmar no se descontó stock: no se repone nada.
        Assert.Equal(new Foto(EstadoVenta.Cancelada, EstadoUnidad.EnStock, false, 1, 1, StockInicial, 0), await FotoAsync(e, ventaId));

        // Repetirla se rechaza y no duplica nada.
        await Assert.ThrowsAsync<InvalidOperationException>(() => CancelarAsync(ventaId));
        Assert.Equal(new Foto(EstadoVenta.Cancelada, EstadoUnidad.EnStock, false, 1, 1, StockInicial, 0), await FotoAsync(e, ventaId));
    }

    [Fact]
    public async Task CancelarVentaLegadaEditada_DevuelveLaUnidad()
    {
        var e = await SembrarAsync();
        var ventaId = (await ConvertirAsync(e.CotizacionId)).VentaId!.Value;
        await DejarComoLaReglaAnteriorAsync(ventaId, e.UnidadId);
        await EditarAsync(ventaId, (e.ProductoId, e.UnidadId)); // la unidad queda ligada a la línea que la edición dio de baja

        Assert.True(await CancelarAsync(ventaId));

        Assert.Equal(new Foto(EstadoVenta.Cancelada, EstadoUnidad.EnStock, false, 1, 1, StockInicial, 0), await FotoAsync(e, ventaId));
        Assert.Equal((EstadoUnidad.Vendida, EstadoUnidad.EnStock, $"CancelacionVenta:{ventaId}"), await UltimoMovimientoAsync(e.UnidadId));
    }

    [Fact]
    public async Task EliminarConvertidaSinConfirmar_LiberaLaUnidad_SinMovimientos()
    {
        var e = await SembrarAsync();
        var ventaId = (await ConvertirAsync(e.CotizacionId)).VentaId!.Value;

        Assert.True(await EnScopeAsync(s => s.GetRequiredService<IVentaService>().DeleteAsync(ventaId)));

        Assert.Equal((EstadoUnidad.EnStock, 0, 0), await EnScopeAsync(async s =>
        {
            var ctx = s.GetRequiredService<AppDbContext>();
            return ((await UnidadAsync(e.UnidadId)).Estado,
                await ctx.ProductoUnidadMovimientos.CountAsync(m => m.ProductoUnidadId == e.UnidadId && m.EstadoNuevo == EstadoUnidad.Vendida),
                await LineasVigentesConLaUnidadAsync(e.UnidadId));
        }));
        var otra = await CrearVentaDirectaAsync(e.ClienteId, e.ProductoId, e.UnidadId);
        Assert.True(await ConfirmarAsync(otra));
    }

    [Fact]
    public async Task EliminarVentaLegadaEditada_DevuelveLaUnidad()
    {
        var e = await SembrarAsync();
        var ventaId = (await ConvertirAsync(e.CotizacionId)).VentaId!.Value;
        await DejarComoLaReglaAnteriorAsync(ventaId, e.UnidadId);
        await EditarAsync(ventaId, (e.ProductoId, e.UnidadId)); // la unidad queda ligada a la línea que la edición dio de baja

        Assert.True(await EnScopeAsync(s => s.GetRequiredService<IVentaService>().DeleteAsync(ventaId)));

        Assert.Equal(new Foto(EstadoVenta.Cotizacion, EstadoUnidad.EnStock, false, 1, 1, StockInicial, 0), await FotoAsync(e, ventaId));
        Assert.Equal((EstadoUnidad.Vendida, EstadoUnidad.EnStock, $"EliminacionVenta:{ventaId}"), await UltimoMovimientoAsync(e.UnidadId));
        Assert.Equal(0, await LineasVigentesConLaUnidadAsync(e.UnidadId));
    }

    // ------------------------------------------------------------------ operaciones

    private Task<CotizacionConversionResultado> ConvertirAsync(int cotizacionId, bool confirmar = false) => EnScopeAsync(s =>
        s.GetRequiredService<ICotizacionConversionService>().ConvertirAVentaAsync(cotizacionId,
            new CotizacionConversionRequest { UsarPrecioCotizado = true, ConfirmarAdvertencias = true, ConfirmarVenta = confirmar },
            ConcCurrentUser.Usuario));

    private Task<bool> ConfirmarAsync(int ventaId) => EnScopeAsync(s => s.GetRequiredService<IVentaService>().ConfirmarVentaAsync(ventaId));

    private Task<bool> CancelarAsync(int ventaId) => EnScopeAsync(s => s.GetRequiredService<IVentaService>().CancelarVentaAsync(ventaId, "QA unidades"));

    private Task<VentaViewModel?> EditarAsync(int ventaId, (int ProductoId, int UnidadId) linea) => EnScopeAsync(async s =>
    {
        var venta = await s.GetRequiredService<AppDbContext>().Ventas.AsNoTracking().SingleAsync(v => v.Id == ventaId);
        return await s.GetRequiredService<IVentaService>().UpdateAsync(ventaId, new VentaViewModel
        {
            Id = ventaId, RowVersion = venta.RowVersion, ClienteId = venta.ClienteId!.Value, FechaVenta = venta.FechaVenta, Estado = venta.Estado,
            TipoPago = venta.TipoPago,
            Detalles = [new() { ProductoId = linea.ProductoId, ProductoUnidadId = linea.UnidadId, Cantidad = 1, PrecioUnitario = Precio, Subtotal = Precio }]
        });
    });

    private Task<int> CrearVentaDirectaAsync(int clienteId, int productoId, int? unidadId) => EnScopeAsync(async s =>
        (await s.GetRequiredService<IVentaService>().CreateAsync(new VentaViewModel
        {
            ClienteId = clienteId, FechaVenta = DateTime.UtcNow, TipoPago = TipoPago.Efectivo, IdempotencyKey = Guid.NewGuid(),
            Detalles = [new() { ProductoId = productoId, ProductoUnidadId = unidadId, Cantidad = 1, PrecioUnitario = Precio, Subtotal = Precio }]
        })).Id);

    /// <summary>
    /// Estado que dejaba la conversión antes de la corrección: la unidad Vendida, ligada a la línea de la venta convertida y con su movimiento.
    /// Si la conversión todavía la marca (código sin corregir), ya está así.
    /// </summary>
    private Task DejarComoLaReglaAnteriorAsync(int ventaId, int unidadId) => EnScopeAsync(async s =>
    {
        var ctx = s.GetRequiredService<AppDbContext>();
        if (await ctx.ProductoUnidades.Where(u => u.Id == unidadId).Select(u => u.Estado).SingleAsync() == EstadoUnidad.EnStock)
        {
            var linea = await ctx.VentaDetalles.Include(d => d.Venta).SingleAsync(d => d.VentaId == ventaId && !d.IsDeleted && d.ProductoUnidadId == unidadId);
            await s.GetRequiredService<IProductoUnidadService>().MarcarVendidaAsync(unidadId, linea.Id, linea.Venta.ClienteId, "regla anterior");
        }
        return true;
    });

    // ------------------------------------------------------------------ siembra y fotos

    private sealed record Escenario(int ProductoId, int UnidadId, int ClienteId, int CotizacionId);

    /// <summary>
    /// Estado de la venta y de la unidad; si la unidad está ligada a la línea vigente de esta venta que la lleva; cuántas veces se marcó Vendida y
    /// cuántas volvió de Vendida a stock; stock actual del producto y salidas de stock registradas.
    /// </summary>
    private sealed record Foto(EstadoVenta Venta, EstadoUnidad Unidad, bool LigadaALineaVigente, int MarcasVendida, int Reversiones, decimal Stock, int Salidas);

    private Task<Foto> FotoAsync(Escenario e, int ventaId) => EnScopeAsync(async s =>
    {
        var ctx = s.GetRequiredService<AppDbContext>();
        var unidad = await ctx.ProductoUnidades.AsNoTracking().SingleAsync(u => u.Id == e.UnidadId);
        var lineaVigente = await ctx.VentaDetalles.Where(d => d.VentaId == ventaId && !d.IsDeleted && d.ProductoUnidadId == e.UnidadId)
            .Select(d => (int?)d.Id).SingleOrDefaultAsync();
        var movimientos = await ctx.ProductoUnidadMovimientos.AsNoTracking().Where(m => m.ProductoUnidadId == e.UnidadId).ToListAsync();
        return new Foto(
            await ctx.Ventas.Where(v => v.Id == ventaId).Select(v => v.Estado).SingleAsync(),
            unidad.Estado,
            lineaVigente.HasValue && unidad.VentaDetalleId == lineaVigente,
            movimientos.Count(m => m.EstadoNuevo == EstadoUnidad.Vendida),
            movimientos.Count(m => m.EstadoAnterior == EstadoUnidad.Vendida && m.EstadoNuevo == EstadoUnidad.EnStock),
            await ctx.Productos.Where(p => p.Id == e.ProductoId).Select(p => p.StockActual).SingleAsync(),
            await ctx.MovimientosStock.CountAsync(m => m.ProductoId == e.ProductoId && m.Tipo == TipoMovimiento.Salida));
    });

    private Task<(EstadoCotizacion, int)> FotoCotizacionAsync(int cotizacionId) => EnScopeAsync(async s =>
    {
        var ctx = s.GetRequiredService<AppDbContext>();
        return (await ctx.Cotizaciones.Where(c => c.Id == cotizacionId).Select(c => c.Estado).SingleAsync(),
            await ctx.Ventas.IgnoreQueryFilters().CountAsync(v => v.CotizacionOrigenId == cotizacionId));
    });

    private Task<int> LineasVigentesConLaUnidadAsync(int unidadId) =>
        EnScopeAsync(s => s.GetRequiredService<AppDbContext>().VentaDetalles.CountAsync(d => !d.IsDeleted && d.ProductoUnidadId == unidadId));

    private Task<ProductoUnidad> UnidadAsync(int unidadId) =>
        EnScopeAsync(s => s.GetRequiredService<AppDbContext>().ProductoUnidades.AsNoTracking().SingleAsync(u => u.Id == unidadId));

    private Task<string> CodigoAsync(int unidadId) =>
        EnScopeAsync(s => s.GetRequiredService<AppDbContext>().ProductoUnidades.Where(u => u.Id == unidadId).Select(u => u.CodigoInternoUnidad).SingleAsync());

    private Task<(EstadoUnidad, EstadoUnidad, string?)> UltimoMovimientoAsync(int unidadId) => EnScopeAsync(async s =>
    {
        var m = await s.GetRequiredService<AppDbContext>().ProductoUnidadMovimientos.AsNoTracking()
            .Where(x => x.ProductoUnidadId == unidadId).OrderByDescending(x => x.Id).FirstAsync();
        return (m.EstadoAnterior, m.EstadoNuevo, m.OrigenReferencia);
    });

    /// <summary>Cliente, producto con número de serie (stock 10), una unidad EnStock y una cotización emitida en efectivo con esa unidad.</summary>
    private async Task<Escenario> SembrarAsync()
    {
        var (clienteId, productoId) = await EnScopeAsync(async s =>
        {
            var ctx = s.GetRequiredService<AppDbContext>();
            var x = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
            var cliente = new Cliente
            {
                TipoDocumento = "DNI", NumeroDocumento = x, Nombre = "Unidad", Apellido = "QA" + x, Telefono = "0000000000", Domicilio = "QA 123",
                NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
            };
            var producto = new Producto
            {
                Codigo = x, Nombre = "Serie " + x, PrecioCompra = 10m, PrecioVenta = Precio, PorcentajeIVA = 21m, StockActual = StockInicial,
                Activo = true, RequiereNumeroSerie = true,
                Categoria = new Categoria { Codigo = x, Nombre = "Cat " + x, Activo = true },
                Marca = new Marca { Codigo = x, Nombre = "Marca " + x, Activo = true }
            };
            ctx.AddRange(cliente, producto);
            await ctx.SaveChangesAsync();
            return (cliente.Id, producto.Id);
        });
        var unidadId = await CrearUnidadAsync(productoId);
        var cotizacionId = await EnScopeAsync(async s =>
        {
            var ctx = s.GetRequiredService<AppDbContext>();
            var cotizacion = new Cotizacion
            {
                Numero = "COT-UNI-" + Guid.NewGuid().ToString("N")[..10], Fecha = DateTime.UtcNow, FechaVencimiento = DateTime.UtcNow.AddDays(5),
                Estado = EstadoCotizacion.Emitida, ClienteId = clienteId, Subtotal = Precio, TotalBase = Precio,
                MedioPagoSeleccionado = CotizacionMedioPagoTipo.Efectivo,
                Detalles =
                {
                    new CotizacionDetalle
                    {
                        ProductoId = productoId, ProductoUnidadId = unidadId, CodigoProductoSnapshot = "UNI", NombreProductoSnapshot = "UNI",
                        Cantidad = 1, PrecioUnitarioSnapshot = Precio, Subtotal = Precio
                    }
                }
            };
            ctx.Cotizaciones.Add(cotizacion);
            await ctx.SaveChangesAsync();
            return cotizacion.Id;
        });
        return new Escenario(productoId, unidadId, clienteId, cotizacionId);
    }

    private Task<int> CrearUnidadAsync(int productoId) => EnScopeAsync(async s =>
        (await s.GetRequiredService<IProductoUnidadService>().CrearUnidadAsync(productoId, "S-" + Guid.NewGuid().ToString("N")[..10], null, null, "seed")).Id);

    private async Task<T> EnScopeAsync<T>(Func<IServiceProvider, Task<T>> operacion)
    {
        using var scope = factory.Services.CreateScope();
        return await operacion(scope.ServiceProvider);
    }
}
