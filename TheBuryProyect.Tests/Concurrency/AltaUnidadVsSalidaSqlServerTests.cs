using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// INV-UX-01 (Codex C-1 de la PR #431) contra SQL Server real, con servicios reales. Regla UNI-11: nunca más unidades físicas en
// stock que stock agregado. La venta y el cambio «sin número» validan su stock común (stock agregado menos unidades en stock) y lo
// descuentan con la versión de fila del producto. El alta de unidades, el reintegro a stock y la conciliación también cambian ese
// stock común: si no participaran de la misma versión, las dos operaciones validarían a la vez y quedaría una unidad en stock con
// stock agregado 0. Las DOS operaciones se detienen después de leer y validar y antes de su primera escritura (ninguna retiene
// bloqueos incompatibles), y se liberan primero una, primero la otra o a la vez. Gana una sola; la otra recibe un mensaje de
// negocio, nunca un error técnico. Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL («qa_fin_conc*»).
// ---------------------------------------------------------------------------------------------

public sealed class AltaUnidadVsSalidaSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_inv";
}

public class AltaUnidadVsSalidaSqlServerTests(AltaUnidadVsSalidaSqlHostFixture fx, ITestOutputHelper output)
    : IClassFixture<AltaUnidadVsSalidaSqlHostFixture>
{
    private const decimal Precio = 10_000m;
    private const string Ok = "OK";
    private const string StockModificado = "El stock fue modificado por otro usuario/proceso. Recargá e intentá nuevamente.";

    private enum Orden { PrimeroA, PrimeroB, ALaVez }

    private static Func<string, bool> Escribe(params string[] comandos) => sql => comandos.Any(c => sql.Contains(c, StringComparison.Ordinal));

    // El alta corregida escribe primero la fila del producto; la anterior iba directo a la unidad. La compuerta detiene a cualquiera
    // de las dos antes de su primera escritura, así la misma prueba demuestra la falla sin la corrección.
    private static readonly Func<string, bool> EscribeAlta = Escribe("UPDATE [Productos]", "INSERT INTO [ProductoUnidades]");
    private static readonly Func<string, bool> EscribeVuelta = Escribe("UPDATE [Productos]", "UPDATE [ProductoUnidades]");
    private static readonly Func<string, bool> EscribeStock = Escribe("UPDATE [Productos]");

    /// <summary>
    /// La conciliación ya contó las unidades y va a leer el producto para ajustarlo (sin la corrección, recién ahí lo leía por primera
    /// vez). Con estado: una compuerta nueva por carrera.
    /// </summary>
    private static Func<string, bool> ConciliacionContoYLeeElProducto()
    {
        var conto = false;
        return sql =>
        {
            if (conto && sql.Contains("FROM [Productos]", StringComparison.Ordinal))
                return true;
            conto |= sql.Contains("FROM [ProductoUnidades]", StringComparison.Ordinal);
            return false;
        };
    }

    [SqlServerConcFact(DisplayName = "[INV-01] alta de una unidad contra una venta sin número del último stock común: gana una y nunca quedan más unidades que stock")]
    public async Task AltaContraVentaSinNumero_NuncaQuedanMasUnidadesQueStock()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var (clienteId, productoId) = await SembrarAsync(stock: 1m);
            var ventaId = await CrearVentaAsync(clienteId, productoId);

            var (alta, venta) = await EnCarreraAsync(orden,
                EscribeAlta, s => AltaAsync(s, productoId),
                EscribeStock, s => ConfirmarAsync(s, ventaId));

            AsegurarUnaSolaGana(orden, alta, venta);
            if (alta == Ok)
                Assert.Equal(StockModificado, Perdedor(venta));
            else
                Assert.Equal(ProductoUnidadService.MensajeStockCambiado, alta);
            var foto = await FotoAsync(productoId);
            AsegurarUni11(foto);
            Assert.Equal(alta == Ok ? (1m, 1, 1) : (0m, 0, 0), foto);
            Assert.Equal(venta == Ok, await EstadoVentaAsync(ventaId) == EstadoVenta.Confirmada);
        }
    }

    [SqlServerConcFact(DisplayName = "[INV-02] alta de una unidad contra un cambio por devolución que se lleva el último stock común sin número: gana uno y nunca quedan más unidades que stock")]
    public async Task AltaContraCambioSinNumero_NuncaQuedanMasUnidadesQueStock()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var (_, elegido) = await SembrarAsync(stock: 1m);
            var devolucionId = await SembrarCambioAprobadoAsync();
            var codigo = await ConContextoAsync(c => c.Productos.Where(p => p.Id == elegido).Select(p => p.Codigo).SingleAsync());

            var (alta, cambio) = await EnCarreraAsync(orden,
                EscribeAlta, s => AltaAsync(s, elegido),
                EscribeStock, s => CompletarCambioAsync(s, devolucionId, codigo));

            AsegurarUnaSolaGana(orden, alta, cambio);
            if (alta == Ok)
                Assert.Equal(StockModificado, cambio);
            else
                Assert.Equal(ProductoUnidadService.MensajeStockCambiado, alta);
            var foto = await FotoAsync(elegido);
            AsegurarUni11(foto);
            Assert.Equal(alta == Ok ? (1m, 1, 1) : (0m, 0, 0), foto);
            var estado = await ConContextoAsync(c => c.Devoluciones.Where(d => d.Id == devolucionId).Select(d => d.Estado).SingleAsync());
            Assert.Equal(cambio == Ok ? EstadoDevolucion.Completada : EstadoDevolucion.Aprobada, estado);
        }
    }

    [SqlServerConcFact(DisplayName = "[INV-03] reintegro a stock de una unidad faltante contra una venta sin número del último stock común: gana uno y nunca quedan más unidades que stock")]
    public async Task ReintegroContraVentaSinNumero_NuncaQuedanMasUnidadesQueStock()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var (clienteId, productoId) = await SembrarAsync(stock: 1m);
            var unidadId = await SembrarUnidadAsync(productoId, EstadoUnidad.Faltante);
            var ventaId = await CrearVentaAsync(clienteId, productoId);

            var (reintegro, venta) = await EnCarreraAsync(orden,
                EscribeVuelta, s => ReintegrarAsync(s, unidadId),
                EscribeStock, s => ConfirmarAsync(s, ventaId));

            AsegurarUnaSolaGana(orden, reintegro, venta);
            if (reintegro == Ok)
                Assert.Equal(StockModificado, Perdedor(venta));
            else
                Assert.Equal(ProductoUnidadService.MensajeStockCambiado, reintegro);
            var foto = await FotoAsync(productoId);
            AsegurarUni11(foto);
            Assert.Equal(reintegro == Ok ? (1m, 1, 1) : (0m, 0, 1), foto);
            var estadoUnidad = await ConContextoAsync(c => c.ProductoUnidades.Where(u => u.Id == unidadId).Select(u => u.Estado).SingleAsync());
            Assert.Equal(reintegro == Ok ? EstadoUnidad.EnStock : EstadoUnidad.Faltante, estadoUnidad);
        }
    }

    [SqlServerConcFact(DisplayName = "[INV-04] dos altas simultáneas de la misma unidad: se agrega una sola, la otra recibe un rechazo de negocio y reenviarla después es un alta nueva")]
    public async Task DosAltasSimultaneas_UnaSolaYElReenvioEsUnAltaNueva()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var (_, productoId) = await SembrarAsync(stock: 2m);

            var (a, b) = await EnCarreraAsync(orden,
                EscribeAlta, s => AltaAsync(s, productoId),
                EscribeAlta, s => AltaAsync(s, productoId));

            AsegurarUnaSolaGana(orden, a, b);
            Assert.Equal(ProductoUnidadService.MensajeStockCambiado, a == Ok ? b : a);
            var foto = await FotoAsync(productoId);
            AsegurarUni11(foto);
            Assert.Equal((2m, 1, 1), foto);

            // Quien perdió recarga y reenvía: no es un duplicado del alta ganadora sino otra unidad, con el correlativo siguiente.
            Assert.Equal(Ok, await EjecutarAsync(s => AltaAsync(s, productoId), null));
            Assert.Equal((2m, 2, 2), await FotoAsync(productoId));
            var codigos = await ConContextoAsync(c => c.ProductoUnidades.Where(u => u.ProductoId == productoId)
                .OrderBy(u => u.Id).Select(u => u.CodigoInternoUnidad).ToListAsync());
            Assert.Equal(["-U-0001", "-U-0002"], codigos.Select(cod => cod[^7..]));
        }
    }

    [SqlServerConcFact(DisplayName = "[INV-05] alta de una unidad contra la conciliación que baja el stock agregado a las unidades contadas: gana una y nunca quedan más unidades que stock")]
    public async Task AltaContraConciliacion_NuncaQuedanMasUnidadesQueStock()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var (_, productoId) = await SembrarAsync(stock: 2m);

            var (alta, conciliacion) = await EnCarreraAsync(orden,
                EscribeAlta, s => AltaAsync(s, productoId),
                ConciliacionContoYLeeElProducto(), s => ConciliarHaciaAbajoAsync(s, productoId));

            AsegurarUnaSolaGana(orden, alta, conciliacion);
            if (alta == Ok)
                Assert.Contains(conciliacion, new[] { StockModificado, ProductoUnidadService.MensajeStockCambiado });
            else
                Assert.Equal(ProductoUnidadService.MensajeStockCambiado, alta);
            var foto = await FotoAsync(productoId);
            AsegurarUni11(foto);
            Assert.Equal(alta == Ok ? (2m, 1, 1) : (0m, 0, 0), foto);
            var ajustes = await ConContextoAsync(c => c.MovimientosStock.CountAsync(m => m.ProductoId == productoId && m.Tipo == TipoMovimiento.Ajuste));
            Assert.Equal(conciliacion == Ok ? 1 : 0, ajustes);
        }
    }

    // ------------------------------------------------------------------ oráculo

    /// <summary>Gana una sola (la que se libera primero, si hay orden) y ninguna termina en un error técnico.</summary>
    private static void AsegurarUnaSolaGana(Orden orden, string a, string b)
    {
        Assert.DoesNotContain("TÉCNICO", a + b);
        Assert.Single(new[] { a, b }, r => r == Ok);
        if (orden == Orden.PrimeroA)
            Assert.Equal(Ok, a);
        if (orden == Orden.PrimeroB)
            Assert.Equal(Ok, b);
    }

    /// <summary>
    /// La venta que pierde contra el alta o el reintegro lee el rechazo del stock. Bajo carga, un interbloqueo la traduce como
    /// operación simultánea: también es un mensaje de negocio (sin cambios), pero se distingue para no esconder un cambio de causa.
    /// </summary>
    private string Perdedor(string venta)
    {
        if (venta == VentaConcurrencia.MensajeOperacionSimultanea)
        {
            output.WriteLine("La venta perdió por interbloqueo (mensaje de operación simultánea), no por la versión del producto.");
            return StockModificado;
        }
        return venta;
    }

    /// <summary>UNI-11: nunca más unidades físicas en stock que stock agregado.</summary>
    private static void AsegurarUni11((decimal Stock, int EnStock, int Unidades) foto) =>
        Assert.True(foto.EnStock <= foto.Stock, $"UNI-11 violada: {foto.EnStock} unidades en stock con stock agregado {foto.Stock}.");

    // ------------------------------------------------------------------ carrera

    private async Task<(string A, string B)> EnCarreraAsync(
        Orden orden, Func<string, bool> escribeA, Func<IServiceProvider, Task<string>> a, Func<string, bool> escribeB, Func<IServiceProvider, Task<string>> b)
    {
        var (pa, pb) = (new GatePlan("A", escribeA), new GatePlan("B", escribeB));
        var (ta, tb) = (EjecutarAsync(a, pa), EjecutarAsync(b, pb));
        try
        {
            // Las dos quedan detenidas a la vez: cada una ya leyó y validó el estado previo, y ninguna escribió.
            await LlegarAsync(pa, ta);
            await LlegarAsync(pb, tb);
            Assert.False(ta.IsCompleted || tb.IsCompleted, "Una operación terminó antes de que la otra leyera.");
            if (orden != Orden.ALaVez)
            {
                var (plan, tarea) = orden == Orden.PrimeroA ? (pa, ta) : (pb, tb);
                plan.Release.TrySetResult();
                await tarea.WaitAsync(TimeSpan.FromSeconds(60));
            }
        }
        finally
        {
            pa.Release.TrySetResult();
            pb.Release.TrySetResult();
        }
        var r = (await ta.WaitAsync(TimeSpan.FromSeconds(60)), await tb.WaitAsync(TimeSpan.FromSeconds(60)));
        output.WriteLine($"{orden} (RCSI {(fx.RcsiActivo ? "ON" : "OFF")}) — A: {r.Item1} | B: {r.Item2}");
        return r;
    }

    private static async Task LlegarAsync(GatePlan plan, Task<string> operacion)
    {
        if (await Task.WhenAny(plan.Reached.Task, operacion).WaitAsync(TimeSpan.FromSeconds(60)) != plan.Reached.Task)
            Assert.Fail($"«{plan.Nombre}» no llegó a escribir ({await operacion}). Comandos:\n" + string.Join("\n", plan.Trace));
    }

    private Task<string> EjecutarAsync(Func<IServiceProvider, Task<string>> operacion, GatePlan? plan) => Task.Run(async () =>
    {
        ConcGateInterceptor.Plan.Value = plan;
        using var scope = fx.Services.CreateScope();
        try { return await operacion(scope.ServiceProvider); }
        // Un rechazo de dominio es una InvalidOperationException sin causa; EF también la usa para envolver un interbloqueo.
        catch (InvalidOperationException ex) when (ex.GetType() == typeof(InvalidOperationException) && ex.InnerException is null) { return ex.Message; }
        catch (Exception ex) { return $"ERROR TÉCNICO {ex.GetType().Name}: {ex.Message} <- {ex.GetBaseException().Message}"; }
    });

    // ------------------------------------------------------------------ operaciones

    private static async Task<string> AltaAsync(IServiceProvider s, int productoId)
    {
        await s.GetRequiredService<IProductoUnidadService>().CrearUnidadAsync(productoId, usuario: ConcCurrentUser.Usuario);
        return Ok;
    }

    private static async Task<string> ReintegrarAsync(IServiceProvider s, int unidadId)
    {
        await s.GetRequiredService<IProductoUnidadService>().ReintegrarAStockAsync(unidadId, "Apareció en el depósito", ConcCurrentUser.Usuario);
        return Ok;
    }

    private static async Task<string> ConciliarHaciaAbajoAsync(IServiceProvider s, int productoId)
    {
        await s.GetRequiredService<IProductoUnidadService>().ConciliarStockConUnidadesAsync(
            productoId, haciaArriba: false, "Recuento QA INV-05", ConcCurrentUser.Usuario);
        return Ok;
    }

    private static async Task<string> ConfirmarAsync(IServiceProvider s, int ventaId) =>
        await s.GetRequiredService<IVentaService>().ConfirmarVentaAsync(ventaId) ? Ok : "no encontrada";

    /// <summary>Completa el cambio: el cliente se lleva una unidad del producto elegido, sin número de unidad (no tiene ninguna registrada).</summary>
    private static async Task<string> CompletarCambioAsync(IServiceProvider s, int devolucionId, string codigo)
    {
        var version = await s.GetRequiredService<AppDbContext>().Devoluciones.Where(d => d.Id == devolucionId).Select(d => d.RowVersion).SingleAsync();
        await s.GetRequiredService<IDevolucionService>().CompletarDevolucionAsync(
            devolucionId, version, [new CambioEntregaRenglon { Codigo = codigo, Cantidad = 1, Unidades = [] }]);
        return Ok;
    }

    // ------------------------------------------------------------------ datos

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = fx.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>Stock agregado, unidades en stock y unidades activas del producto.</summary>
    private Task<(decimal Stock, int EnStock, int Unidades)> FotoAsync(int productoId) => ConContextoAsync(async c => (
        await c.Productos.Where(p => p.Id == productoId).Select(p => p.StockActual).SingleAsync(),
        await c.ProductoUnidades.CountAsync(u => u.ProductoId == productoId && u.Estado == EstadoUnidad.EnStock),
        await c.ProductoUnidades.CountAsync(u => u.ProductoId == productoId)));

    private Task<EstadoVenta> EstadoVentaAsync(int ventaId) =>
        ConContextoAsync(c => c.Ventas.Where(v => v.Id == ventaId).Select(v => v.Estado).SingleAsync());

    private async Task<int> CrearVentaAsync(int clienteId, int productoId)
    {
        using var scope = fx.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IVentaService>().CreateAsync(new VentaViewModel
        {
            ClienteId = clienteId, FechaVenta = DateTime.UtcNow, TipoPago = TipoPago.Efectivo,
            Detalles = [new() { ProductoId = productoId, Cantidad = 1, PrecioUnitario = Precio, Subtotal = Precio }]
        })).Id;
    }

    private Task<int> SembrarUnidadAsync(int productoId, EstadoUnidad estado) => ConContextoAsync(async c =>
    {
        var unidad = new ProductoUnidad { ProductoId = productoId, CodigoInternoUnidad = "INV-" + Guid.NewGuid().ToString("N")[..10], Estado = estado };
        c.ProductoUnidades.Add(unidad);
        await c.SaveChangesAsync();
        return unidad.Id;
    });

    /// <summary>Una venta confirmada de otro producto y su devolución aprobada, resuelta con un cambio por otro producto.</summary>
    private async Task<int> SembrarCambioAprobadoAsync()
    {
        var (clienteId, devuelto) = await SembrarAsync(stock: 5m);
        var ventaId = await CrearVentaAsync(clienteId, devuelto);
        Assert.Equal(Ok, await EjecutarAsync(s => ConfirmarAsync(s, ventaId), null));

        using var scope = fx.Services.CreateScope();
        var devoluciones = scope.ServiceProvider.GetRequiredService<IDevolucionService>();
        var creada = await devoluciones.CrearDevolucionAsync(
            new Devolucion { VentaId = ventaId, ClienteId = clienteId, Descripcion = "QA INV-02", TipoResolucion = TipoResolucionDevolucion.CambioOtroProducto },
            [new DevolucionDetalle { ProductoId = devuelto, Cantidad = 1, AccionRecomendada = AccionProducto.ReintegrarStock }]);
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var version = await ctx.Devoluciones.Where(d => d.Id == creada.Id).Select(d => d.RowVersion).SingleAsync();
        await devoluciones.AprobarDevolucionAsync(creada.Id, ConcCurrentUser.Usuario, version);
        return creada.Id;
    }

    /// <summary>Un cliente y un producto sin número de serie obligatorio (las ventas y los cambios pueden salir sin elegir unidad).</summary>
    private async Task<(int ClienteId, int ProductoId)> SembrarAsync(decimal stock)
    {
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var usuarioId = new ConcCurrentUser().GetUserId();
        if (!await ctx.Users.AnyAsync(u => u.Id == usuarioId))
            ctx.Users.Add(new ApplicationUser
            {
                Id = usuarioId, UserName = ConcCurrentUser.Usuario, NormalizedUserName = ConcCurrentUser.Usuario.ToUpperInvariant(),
                Email = "qaconc@example.invalid", NormalizedEmail = "QACONC@EXAMPLE.INVALID", Activo = true, RowVersion = new byte[8]
            });
        var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var cliente = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = sufijo, Nombre = "Carrera", Apellido = "QA" + sufijo, Telefono = "0000000000",
            Domicilio = "QA 123", PuntajeCliente = 5, NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
        };
        var producto = new Producto
        {
            Codigo = sufijo, Nombre = "Prod-" + sufijo, PrecioCompra = 10m, PrecioVenta = Precio, PorcentajeIVA = 21m, StockActual = stock, Activo = true,
            RequiereNumeroSerie = false,
            Categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true },
            Marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true }
        };
        ctx.AddRange(cliente, producto);
        await ctx.SaveChangesAsync();
        return (cliente.Id, producto.Id);
    }
}
