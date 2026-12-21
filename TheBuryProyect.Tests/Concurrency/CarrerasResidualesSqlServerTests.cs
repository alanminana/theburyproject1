using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// Carreras sin evidencia previa contra SQL Server real (servicios reales): anular dos veces la misma factura, la misma unidad física en
// dos ventas, vencer una cotización mientras se convierte, y eliminar una venta mientras se confirma, se edita o se vende su unidad. Las DOS operaciones se detienen después de leer el estado previo y antes de su
// primera escritura: ninguna retiene bloqueos incompatibles, así que esperar a las dos no puede colgar y prueba que las dos leyeron lo mismo.
// Después se liberan en un orden fijo o a la vez. Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL («qa_fin_conc*»).
// ---------------------------------------------------------------------------------------------

public sealed class CarrerasResidualesSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_carres";
}

public class CarrerasResidualesSqlServerTests(CarrerasResidualesSqlHostFixture fx, ITestOutputHelper output)
    : IClassFixture<CarrerasResidualesSqlHostFixture>
{
    private const decimal Precio = 10_000m;
    private const string Ok = "OK";

    private enum Orden { PrimeroA, PrimeroB, ALaVez }

    private static Func<string, bool> Escribe(params string[] comandos) => sql => comandos.Any(c => sql.Contains(c, StringComparison.Ordinal));

    [SqlServerConcFact(DisplayName = "[CRES-01] anular dos veces la misma factura: una sola anulación, caja intacta y un rechazo entendible")]
    public async Task MismaFactura_DosAnulaciones_UnaSola()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var (ventaId, facturaId) = await SembrarVentaFacturadaAsync();
            var movimientos = await MovimientosDeCajaAsync(ventaId);
            Assert.Equal(1, movimientos); // el cobro de la venta

            var escribe = Escribe("UPDATE [Facturas]");
            var (a, b) = await EnCarreraAsync(orden, escribe, s => AnularAsync(s, facturaId, "motivo A"), escribe, s => AnularAsync(s, facturaId, "motivo B"));

            Assert.Single(new[] { a, b }, r => r == Ok);
            Assert.Contains("factura", a == Ok ? b : a);
            Assert.DoesNotContain("TÉCNICO", a + b);
            using var scope = fx.Services.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var factura = await ctx.Facturas.AsNoTracking().Include(f => f.Venta).SingleAsync(f => f.Id == facturaId);
            Assert.Equal((true, a == Ok ? "motivo A" : "motivo B", EstadoVenta.Confirmada), (factura.Anulada, factura.MotivoAnulacion, factura.Venta.Estado));
            Assert.Equal(movimientos, await MovimientosDeCajaAsync(ventaId));
        }
    }

    [SqlServerConcFact(DisplayName = "[CRES-02] la misma unidad física en dos ventas: queda en una sola y la otra recibe un mensaje de negocio, sin gastar números de venta")]
    public async Task MismaUnidad_DosVentas_QuedaEnUnaSola()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var (productoId, unidadId) = await SembrarUnidadAsync();
            var (clienteA, clienteB) = (await SembrarClienteAsync(), await SembrarClienteAsync()); // distintos: con el mismo no actuaría el índice

            var escribe = Escribe("INSERT INTO [Ventas]", "INSERT INTO [VentaDetalles]");
            var (a, b) = await EnCarreraAsync(orden, escribe, s => VenderUnidadAsync(s, clienteA, productoId, unidadId),
                escribe, s => VenderUnidadAsync(s, clienteB, productoId, unidadId));

            Assert.Single(new[] { a, b }, r => r == Ok);
            Assert.Contains("ya está en otra venta", a == Ok ? b : a);
            using var scope = fx.Services.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(a == Ok ? clienteA : clienteB,
                await ctx.VentaDetalles.Where(d => d.ProductoUnidadId == unidadId).Select(d => d.Venta.ClienteId).SingleAsync());
            Assert.Equal(1, await ctx.Ventas.IgnoreQueryFilters().CountAsync(v => v.ClienteId == clienteA || v.ClienteId == clienteB));
            // El choque de la unidad no es un choque de número: quien pierde intenta guardar una sola vez, igual que quien gana, en lugar de
            // repetir con otros números (dejaría huecos en la numeración).
            Assert.Equal(GuardadosDeVenta(_planA!), GuardadosDeVenta(_planB!));
        }

        // Con varias unidades en la venta, el mensaje nombra la que está ocupada.
        var ((productoLibre, libre), (productoOcupado, ocupada)) = (await SembrarUnidadAsync(), await SembrarUnidadAsync());
        var (primero, segundo) = (await SembrarClienteAsync(), await SembrarClienteAsync());
        Assert.Equal(Ok, await EjecutarAsync(s => VenderUnidadAsync(s, primero, productoOcupado, ocupada), null));
        var codigo = await ConContextoAsync(c => c.ProductoUnidades.Where(u => u.Id == ocupada).Select(u => u.CodigoInternoUnidad).SingleAsync());
        Assert.Contains($"La unidad '{codigo}' ya está en otra venta", await EjecutarAsync(async s =>
        {
            await s.GetRequiredService<IVentaService>().CreateAsync(new VentaViewModel
            {
                ClienteId = segundo, FechaVenta = DateTime.UtcNow, TipoPago = TipoPago.Efectivo, IdempotencyKey = Guid.NewGuid(),
                Detalles =
                [
                    new() { ProductoId = productoLibre, ProductoUnidadId = libre, Cantidad = 1, PrecioUnitario = Precio, Subtotal = Precio },
                    new() { ProductoId = productoOcupado, ProductoUnidadId = ocupada, Cantidad = 1, PrecioUnitario = Precio, Subtotal = Precio }
                ]
            });
            return Ok;
        }, null));
    }

    [SqlServerConcFact(DisplayName = "[CRES-03] vencer una cotización mientras se convierte: un solo desenlace, nunca vencida y con venta")]
    public async Task VencerMientrasSeConvierte_UnSoloDesenlace()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var vencimiento = DateTime.UtcNow.AddHours(1);
            var cotizacionId = await SembrarCotizacionAsync(vencimiento);
            var acompananteId = await SembrarCotizacionAsync(vencimiento); // otra del mismo lote, que nadie convierte

            var (conversion, lote) = await EnCarreraAsync(orden,
                Escribe("INSERT INTO [Ventas]", "UPDATE [Cotizaciones]"), s => ConvertirAsync(s, cotizacionId),
                Escribe("UPDATE [Cotizaciones]"), s => VencerAsync(s, vencimiento.AddDays(2))); // vence al terminar su día

            Assert.Single(new[] { conversion, lote }, r => r == Ok);
            Assert.Equal(conversion == Ok ? (EstadoCotizacion.ConvertidaAVenta, 1) : (EstadoCotizacion.Vencida, 0), await FotoCotizacionAsync(cotizacionId));

            // Quien perdió reintenta: la conversión explica que está vencida; el lote vence a la otra y no toca la convertida.
            if (conversion == Ok)
                Assert.Equal(Ok, await EjecutarAsync(s => VencerAsync(s, vencimiento.AddDays(2)), null));
            else
                Assert.Contains("vencida", await EjecutarAsync(s => ConvertirAsync(s, cotizacionId), null));
            Assert.Equal(conversion == Ok ? (EstadoCotizacion.ConvertidaAVenta, 1) : (EstadoCotizacion.Vencida, 0), await FotoCotizacionAsync(cotizacionId));
            Assert.Equal((EstadoCotizacion.Vencida, 0), await FotoCotizacionAsync(acompananteId));
        }
    }

    /// <summary>Eliminar bloquea la venta antes de leerla: se detiene ahí, con la otra operación ya leída y validada.</summary>
    private static readonly Func<string, bool> Bloquea = Escribe("FROM [Ventas] WITH (UPDLOCK");

    /// <summary>
    /// Confirmar (dos pasos) se detiene al pedir el lock de la venta, antes de leerla y de tocar el stock (cierre residual 2026-12-15). Sin ese
    /// lock (código anterior) no lo pide y se detiene en su primer guardado.
    /// </summary>
    private static readonly Func<string, bool> ConfirmarTomaLaVenta = Escribe("FROM [Ventas] WITH (UPDLOCK", "UPDATE [Ventas]");

    /// <summary>Cancelar toma el lock de la venta con un UPDATE (ExecuteUpdate) antes de leerla.</summary>
    private static bool CancelarTomaLaVenta(string sql) =>
        sql.Contains("UPDATE [v]", StringComparison.Ordinal) && sql.Contains("FROM [Ventas] AS [v]", StringComparison.Ordinal);

    [SqlServerConcFact(DisplayName = "[CRES-04] eliminar una venta mientras se confirma: un solo desenlace, con la unidad, el stock y la caja de acuerdo")]
    public async Task EliminarMientrasSeConfirma_UnSoloDesenlace()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var (ventaId, productoId, unidadId) = await SembrarVentaConUnidadAsync();

            var (eliminar, confirmar) = await EnCarreraAsync(orden, Bloquea, s => EliminarAsync(s, ventaId),
                ConfirmarTomaLaVenta, s => ConfirmarAsync(s, ventaId));

            Assert.Single(new[] { eliminar, confirmar }, r => r == Ok);
            var confirmada = confirmar == Ok;
            if (confirmada)
                Assert.Contains("Solo se pueden eliminar ventas", eliminar);
            var (estado, eliminada, ocupada, estadoUnidad, stock) = await FotoUnidadAsync(ventaId, productoId, unidadId);
            Assert.Equal(confirmada ? (EstadoVenta.Confirmada, false, 1, EstadoUnidad.Vendida, 9m) : (EstadoVenta.Cotizacion, true, 0, EstadoUnidad.EnStock, 10m),
                (estado, eliminada, ocupada, estadoUnidad, stock));
            Assert.Equal(confirmada ? 1 : 0, await MovimientosDeCajaAsync(ventaId));
        }
    }

    [SqlServerConcFact(DisplayName = "[CRES-05] eliminar una venta mientras otra toma su unidad: la eliminación termina y la unidad queda disponible o en la otra, nunca en dos")]
    public async Task EliminarMientrasOtraTomaLaUnidad_QuedaEnUnaSola()
    {
        // Sin PrimeroB: con la venta original todavía vigente, la otra se rechaza siempre (CRES-02).
        foreach (var orden in new[] { Orden.PrimeroA, Orden.ALaVez })
        {
            var (ventaId, productoId, unidadId) = await SembrarVentaConUnidadAsync();
            var otroCliente = await SembrarClienteAsync();

            var (eliminar, vender) = await EnCarreraAsync(orden, Bloquea, s => EliminarAsync(s, ventaId),
                Escribe("INSERT INTO [Ventas]", "INSERT INTO [VentaDetalles]"), s => VenderUnidadAsync(s, otroCliente, productoId, unidadId));

            Assert.Equal(Ok, eliminar);
            if (vender != Ok)
            {
                Assert.Contains("ya está en otra", vender);
                Assert.Equal(Ok, await EjecutarAsync(s => VenderUnidadAsync(s, otroCliente, productoId, unidadId), null));
            }
            Assert.Equal((EstadoVenta.Cotizacion, true, 1, EstadoUnidad.EnStock, 10m), await FotoUnidadAsync(ventaId, productoId, unidadId));
            Assert.Equal(otroCliente, await ConContextoAsync(c => c.VentaDetalles.Where(d => !d.IsDeleted && d.ProductoUnidadId == unidadId).Select(d => d.Venta.ClienteId).SingleAsync()));
        }
    }

    [SqlServerConcFact(DisplayName = "[CRES-06] eliminar una venta mientras una edición le pone una unidad: la venta eliminada nunca la retiene")]
    public async Task EliminarMientrasSeEdita_NoRetieneLaUnidad()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            // Pasar la línea a «unidad física» no cambia ningún importe: la edición puede no tocar la fila de la venta.
            var (productoId, unidadId) = await SembrarUnidadAsync();
            var clienteId = await SembrarClienteAsync();
            Assert.Equal(Ok, await EjecutarAsync(s => VenderUnidadAsync(s, clienteId, productoId, null), null));
            var leida = await ConContextoAsync(c => c.Ventas.AsNoTracking().SingleAsync(v => v.ClienteId == clienteId));

            var (eliminar, editar) = await EnCarreraAsync(orden, Bloquea, s => EliminarAsync(s, leida.Id),
                Escribe("UPDATE [Ventas]", "UPDATE [VentaDetalles]"), async s => await s.GetRequiredService<IVentaService>().UpdateAsync(leida.Id, new VentaViewModel
                {
                    Id = leida.Id, RowVersion = leida.RowVersion, ClienteId = clienteId, FechaVenta = leida.FechaVenta, Estado = leida.Estado, TipoPago = leida.TipoPago,
                    Detalles = [new() { ProductoId = productoId, ProductoUnidadId = unidadId, Cantidad = 1, PrecioUnitario = Precio, Subtotal = Precio }]
                }) is null ? "no encontrada" : Ok);

            Assert.DoesNotContain("TÉCNICO", eliminar + editar);
            if (orden == Orden.PrimeroA)
                Assert.NotEqual(Ok, editar); // ya estaba eliminada
            Assert.Equal((EstadoVenta.Cotizacion, eliminar == Ok, eliminar == Ok ? 0 : 1, EstadoUnidad.EnStock, 10m), await FotoUnidadAsync(leida.Id, productoId, unidadId));
        }
    }

    [SqlServerConcFact(DisplayName = "[CRES-07] explicar que la unidad está en otra venta no se interbloquea con quien está eliminando esa venta")]
    public async Task ExplicarUnidadOcupada_NoSeInterbloqueaConLaEliminacion()
    {
        var (ventaId, productoId, unidadId) = await SembrarVentaConUnidadAsync();
        var otroCliente = await SembrarClienteAsync();

        // 1. La eliminación ya leyó sus líneas y se detiene antes de darlas de baja.
        var (baja, choco) = (new GatePlan("eliminar", Escribe("UPDATE [VentaDetalles]")), false);
        // 2. La venta nueva choca con la unidad y se detiene antes de averiguar su código: su transacción retiene la clave del índice.
        var venta = new GatePlan("vender", sql =>
        {
            if (choco && sql.Contains("[CodigoInternoUnidad]", StringComparison.Ordinal)) return true;
            choco |= sql.Contains("INSERT INTO [VentaDetalles]", StringComparison.Ordinal);
            return false;
        });
        var eliminar = EjecutarAsync(s => EliminarAsync(s, ventaId), baja);
        Task<string>? vender = null;
        try
        {
            await LlegarAsync(baja, eliminar);
            vender = EjecutarAsync(s => VenderUnidadAsync(s, otroCliente, productoId, unidadId), venta);
            await LlegarAsync(venta, vender);
            // 3. La eliminación bloquea su línea y queda esperando esa clave. 4. Sigue la venta nueva.
            baja.Release.TrySetResult();
            await Task.WhenAny(eliminar, Task.Delay(TimeSpan.FromSeconds(2)));
            Assert.False(eliminar.IsCompleted, "La eliminación no llegó a esperar la clave del índice: la prueba no ejerce el cruce.");
        }
        finally
        {
            baja.Release.TrySetResult();
            venta.Release.TrySetResult();
        }

        var r = (Eliminar: await eliminar.WaitAsync(TimeSpan.FromSeconds(60)), Vender: await vender!.WaitAsync(TimeSpan.FromSeconds(60)));
        output.WriteLine($"PrimeroB — A: {r.Eliminar} | B: {r.Vender}");
        Assert.Equal(Ok, r.Eliminar);
        Assert.Contains("ya está en otra venta", r.Vender);
        Assert.Equal((EstadoVenta.Cotizacion, true, 0, EstadoUnidad.EnStock, 10m), await FotoUnidadAsync(ventaId, productoId, unidadId));
    }

    [SqlServerConcFact(DisplayName = "[CRES-08] eliminar una venta convertida desde una cotización (también con la unidad ya Vendida por la regla anterior) la deja en stock y se puede vender")]
    public async Task EliminarVentaConvertida_DevuelveLaUnidadAStock()
    {
        var (productoId, unidadId) = await SembrarUnidadAsync();
        var cotizacionId = await SembrarCotizacionAsync(DateTime.UtcNow.AddDays(5), (productoId, unidadId));
        Assert.Equal(Ok, await EjecutarAsync(s => ConvertirAsync(s, cotizacionId), null));
        var ventaId = await ConContextoAsync(c => c.Ventas.Where(v => v.CotizacionOrigenId == cotizacionId).Select(v => v.Id).SingleAsync());
        // A1 (cierre 2026-12-15): la conversión ya no marca la unidad; la ocupa la línea vigente y el stock todavía no se descontó.
        Assert.Equal((EstadoVenta.Cotizacion, false, 1, EstadoUnidad.EnStock, 10m), await FotoUnidadAsync(ventaId, productoId, unidadId));
        // Venta convertida con la regla anterior (la conversión dejaba la unidad Vendida, ligada a su línea): se siembra ese estado.
        await SembrarMarcaDeLaReglaAnteriorAsync(ventaId, unidadId);
        Assert.Equal((EstadoVenta.Cotizacion, false, 1, EstadoUnidad.Vendida, 10m), await FotoUnidadAsync(ventaId, productoId, unidadId));

        Assert.Equal(Ok, await EjecutarAsync(s => EliminarAsync(s, ventaId), null));

        Assert.Equal((EstadoVenta.Cotizacion, true, 0, EstadoUnidad.EnStock, 10m), await FotoUnidadAsync(ventaId, productoId, unidadId));
        var libre = await ConContextoAsync(c => c.ProductoUnidades.AsNoTracking().SingleAsync(u => u.Id == unidadId));
        Assert.Equal(((int?)null, (int?)null, (DateTime?)null), (libre.VentaDetalleId, libre.ClienteId, libre.FechaVenta));
        var movimiento = await ConContextoAsync(c => c.ProductoUnidadMovimientos.Where(m => m.ProductoUnidadId == unidadId).OrderByDescending(m => m.Id).FirstAsync());
        Assert.Equal((EstadoUnidad.Vendida, EstadoUnidad.EnStock, $"EliminacionVenta:{ventaId}"), (movimiento.EstadoAnterior, movimiento.EstadoNuevo, movimiento.OrigenReferencia));

        var otroCliente = await SembrarClienteAsync();
        Assert.Equal(Ok, await EjecutarAsync(s => VenderUnidadAsync(s, otroCliente, productoId, unidadId), null));
    }

    /// <summary>
    /// Cierre residual 2026-12-15 (A2): confirmar en dos pasos leía la venta sin lock, descontaba el stock y recién al guardar tocaba la venta;
    /// cancelar toma la venta y después los productos. Sin RCSI, a la vez se interbloqueaban (la víctima veía «Transaction … was deadlocked»), y
    /// con la venta ya cancelada confirmar fallaba por concurrencia optimista (texto técnico en inglés). Ahora confirmar toma la venta antes de
    /// leerla (orden Cliente -> Venta, el de «Confirmar y facturar», eliminar y cancelar): se serializan, la que pierde recibe un mensaje de
    /// negocio, y estado, stock y caja quedan de acuerdo. «A la vez» se repite porque el interbloqueo dependía del instante.
    /// </summary>
    [SqlServerConcFact(DisplayName = "[CRES-09] confirmar y cancelar a la vez una venta directa: sin interbloqueo ni error técnico; la que pierde recibe un mensaje de negocio y estado, stock y caja quedan de acuerdo")]
    public async Task ConfirmarYCancelarALaVez_SinErrorTecnico()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        for (var ronda = 0; ronda < (orden == Orden.ALaVez ? 3 : 1); ronda++)
        {
            var (clienteId, productoId) = (await SembrarClienteAsync(), await SembrarProductoAsync());
            var ventaId = await EjecutarConIdAsync(async s => (await s.GetRequiredService<IVentaService>().CreateAsync(new VentaViewModel
            {
                ClienteId = clienteId, FechaVenta = DateTime.UtcNow, TipoPago = TipoPago.Efectivo, IdempotencyKey = Guid.NewGuid(),
                Detalles = [new() { ProductoId = productoId, Cantidad = 1, PrecioUnitario = Precio, Subtotal = Precio }]
            })).Id);

            var (cancelar, confirmar) = await EnCarreraAsync(orden, CancelarTomaLaVenta, s => CancelarAsync(s, ventaId),
                ConfirmarTomaLaVenta, s => ConfirmarAsync(s, ventaId));

            Assert.DoesNotContain("ERROR TÉCNICO", cancelar + confirmar);
            Assert.True(cancelar == Ok || confirmar == Ok, "Ninguna de las dos terminó.");
            if (orden == Orden.PrimeroA)
                Assert.Equal(Ok, cancelar); // y confirmar lee la venta cancelada bajo el lock y la rechaza
            if (orden == Orden.PrimeroB)
                Assert.Equal((Ok, Ok), (cancelar, confirmar)); // se cancela la venta ya confirmada

            var (canceloOk, confirmoOk) = (cancelar == Ok, confirmar == Ok);
            var (estado, stock, salidas, caja) = await ConContextoAsync(async c => (
                await c.Ventas.Where(v => v.Id == ventaId).Select(v => v.Estado).SingleAsync(),
                await c.Productos.Where(p => p.Id == productoId).Select(p => p.StockActual).SingleAsync(),
                await c.MovimientosStock.CountAsync(m => m.ProductoId == productoId && m.Tipo == TipoMovimiento.Salida),
                await c.MovimientosCaja.CountAsync(m => m.VentaId == ventaId)));
            Assert.Equal(canceloOk
                    ? (EstadoVenta.Cancelada, 10m, confirmoOk ? 1 : 0, confirmoOk ? 2 : 0)
                    : (EstadoVenta.Confirmada, 9m, 1, 1),
                (estado, stock, salidas, caja));
        }
    }

    // ------------------------------------------------------------------ carrera

    private GatePlan? _planA, _planB;

    private static int GuardadosDeVenta(GatePlan plan) => plan.Trace.Count(c => c.Contains("INSERT INTO [Ventas]", StringComparison.Ordinal));

    private async Task<(string A, string B)> EnCarreraAsync(
        Orden orden, Func<string, bool> escribeA, Func<IServiceProvider, Task<string>> a, Func<string, bool> escribeB, Func<IServiceProvider, Task<string>> b)
    {
        var (pa, pb) = (new GatePlan("A", escribeA), new GatePlan("B", escribeB));
        (_planA, _planB) = (pa, pb);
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
                Assert.Equal(Ok, await tarea.WaitAsync(TimeSpan.FromSeconds(60)));
            }
        }
        finally
        {
            pa.Release.TrySetResult();
            pb.Release.TrySetResult();
        }
        var r = (await ta.WaitAsync(TimeSpan.FromSeconds(60)), await tb.WaitAsync(TimeSpan.FromSeconds(60)));
        output.WriteLine($"{orden} — A: {r.Item1} | B: {r.Item2}");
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

    private static async Task<string> AnularAsync(IServiceProvider s, int facturaId, string motivo) =>
        await s.GetRequiredService<IVentaService>().AnularFacturaAsync(facturaId, motivo) is null ? "no encontrada" : Ok;

    private static async Task<string> VenderUnidadAsync(IServiceProvider s, int clienteId, int productoId, int? unidadId)
    {
        await s.GetRequiredService<IVentaService>().CreateAsync(new VentaViewModel
        {
            ClienteId = clienteId, FechaVenta = DateTime.UtcNow, TipoPago = TipoPago.Efectivo, IdempotencyKey = Guid.NewGuid(),
            Detalles = [new() { ProductoId = productoId, ProductoUnidadId = unidadId, Cantidad = 1, PrecioUnitario = Precio, Subtotal = Precio }]
        });
        return Ok;
    }

    private static async Task<string> EliminarAsync(IServiceProvider s, int ventaId) =>
        await s.GetRequiredService<IVentaService>().DeleteAsync(ventaId) ? Ok : "no encontrada";

    private static async Task<string> ConfirmarAsync(IServiceProvider s, int ventaId) =>
        await s.GetRequiredService<IVentaService>().ConfirmarVentaAsync(ventaId) ? Ok : "no encontrada";

    private static async Task<string> CancelarAsync(IServiceProvider s, int ventaId) =>
        await s.GetRequiredService<IVentaService>().CancelarVentaAsync(ventaId, "QA CRES-09") ? Ok : "no encontrada";

    private async Task<int> EjecutarConIdAsync(Func<IServiceProvider, Task<int>> operacion)
    {
        using var scope = fx.Services.CreateScope();
        return await operacion(scope.ServiceProvider);
    }

    private static async Task<string> ConvertirAsync(IServiceProvider s, int cotizacionId)
    {
        var r = await s.GetRequiredService<ICotizacionConversionService>().ConvertirAVentaAsync(
            cotizacionId, new CotizacionConversionRequest { UsarPrecioCotizado = true, ConfirmarAdvertencias = true }, ConcCurrentUser.Usuario);
        return r.Exitoso ? Ok : string.Join(" | ", r.Errores);
    }

    private static async Task<string> VencerAsync(IServiceProvider s, DateTime referencia)
    {
        var r = await s.GetRequiredService<ICotizacionService>().VencerEmitidasAsync(referencia, "proceso nocturno");
        return r.Exitoso ? Ok : string.Join(" | ", r.Errores);
    }

    // ------------------------------------------------------------------ datos

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = fx.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>Estado que dejaba la conversión antes del cierre 2026-12-15. Si la conversión todavía la marca (código sin corregir), ya está así.</summary>
    private async Task SembrarMarcaDeLaReglaAnteriorAsync(int ventaId, int unidadId)
    {
        using var scope = fx.Services.CreateScope();
        var c = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (await c.ProductoUnidades.Where(u => u.Id == unidadId).Select(u => u.Estado).SingleAsync() != EstadoUnidad.EnStock)
            return;
        var linea = await c.VentaDetalles.Include(d => d.Venta).SingleAsync(d => d.VentaId == ventaId && !d.IsDeleted && d.ProductoUnidadId == unidadId);
        await scope.ServiceProvider.GetRequiredService<IProductoUnidadService>().MarcarVendidaAsync(unidadId, linea.Id, linea.Venta.ClienteId, "regla anterior");
    }

    private Task<int> MovimientosDeCajaAsync(int ventaId) => ConContextoAsync(c => c.MovimientosCaja.CountAsync(m => m.VentaId == ventaId));

    private Task<(EstadoCotizacion, int)> FotoCotizacionAsync(int id) => ConContextoAsync(async c =>
        (await c.Cotizaciones.Where(x => x.Id == id).Select(x => x.Estado).SingleAsync(), await c.Ventas.CountAsync(v => v.CotizacionOrigenId == id)));

    /// <summary>Estado de la venta, si está eliminada, en cuántas líneas vigentes figura la unidad (de cualquier venta), estado de la unidad y stock.</summary>
    private Task<(EstadoVenta, bool, int, EstadoUnidad, decimal)> FotoUnidadAsync(int ventaId, int productoId, int unidadId) => ConContextoAsync(async c =>
    {
        var venta = await c.Ventas.AsNoTracking().SingleAsync(v => v.Id == ventaId);
        return (venta.Estado, venta.IsDeleted, await c.VentaDetalles.CountAsync(d => !d.IsDeleted && d.ProductoUnidadId == unidadId),
            await c.ProductoUnidades.Where(u => u.Id == unidadId).Select(u => u.Estado).SingleAsync(),
            await c.Productos.Where(p => p.Id == productoId).Select(p => p.StockActual).SingleAsync());
    });

    private Task<int> SembrarClienteAsync() => ConContextoAsync(async c =>
    {
        var usuarioId = new ConcCurrentUser().GetUserId();
        if (!await c.Users.AnyAsync(u => u.Id == usuarioId))
            c.Users.Add(new ApplicationUser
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
        c.Clientes.Add(cliente);
        await c.SaveChangesAsync();
        return cliente.Id;
    });

    private Task<int> SembrarProductoAsync() => ConContextoAsync(async c =>
    {
        var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var producto = new Producto
        {
            Codigo = sufijo, Nombre = "Prod-" + sufijo, PrecioCompra = 10m, PrecioVenta = Precio, PorcentajeIVA = 21m, StockActual = 10m, Activo = true,
            Categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true },
            Marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true }
        };
        c.Productos.Add(producto);
        await c.SaveChangesAsync();
        return producto.Id;
    });

    private async Task<(int ProductoId, int UnidadId)> SembrarUnidadAsync()
    {
        var productoId = await SembrarProductoAsync();
        return (productoId, await ConContextoAsync(async c =>
        {
            var unidad = new ProductoUnidad { ProductoId = productoId, CodigoInternoUnidad = "U-" + Guid.NewGuid().ToString("N")[..10], Estado = EstadoUnidad.EnStock };
            c.ProductoUnidades.Add(unidad);
            await c.SaveChangesAsync();
            return unidad.Id;
        }));
    }

    private async Task<(int VentaId, int ProductoId, int UnidadId)> SembrarVentaConUnidadAsync()
    {
        var (productoId, unidadId) = await SembrarUnidadAsync();
        var clienteId = await SembrarClienteAsync();
        Assert.Equal(Ok, await EjecutarAsync(s => VenderUnidadAsync(s, clienteId, productoId, unidadId), null));
        return (await ConContextoAsync(c => c.VentaDetalles.Where(d => d.ProductoUnidadId == unidadId).Select(d => d.VentaId).SingleAsync()), productoId, unidadId);
    }

    private async Task<(int VentaId, int FacturaId)> SembrarVentaFacturadaAsync()
    {
        var (clienteId, productoId) = (await SembrarClienteAsync(), await SembrarProductoAsync());
        using var scope = fx.Services.CreateScope();
        var ventas = scope.ServiceProvider.GetRequiredService<IVentaService>();
        var ventaId = (await ventas.CreateAsync(new VentaViewModel
        {
            ClienteId = clienteId, FechaVenta = DateTime.UtcNow, TipoPago = TipoPago.Efectivo,
            Detalles = [new() { ProductoId = productoId, Cantidad = 1, PrecioUnitario = Precio, Subtotal = Precio }]
        })).Id;
        var r = await ventas.ConfirmarYFacturarAsync(ventaId, cobroDolares: null,
            new FacturaViewModel { VentaId = ventaId, Tipo = TipoFactura.B, FechaEmision = DateTime.UtcNow }, Guid.NewGuid());
        Assert.True(r.Facturada);
        return (ventaId, await ConContextoAsync(c => c.Facturas.Where(f => f.VentaId == ventaId).Select(f => f.Id).SingleAsync()));
    }

    private async Task<int> SembrarCotizacionAsync(DateTime vencimiento, (int ProductoId, int UnidadId)? unidad = null)
    {
        var (clienteId, productoId) = (await SembrarClienteAsync(), unidad?.ProductoId ?? await SembrarProductoAsync());
        return await ConContextoAsync(async c =>
        {
            var cotizacion = new Cotizacion
            {
                Numero = "COT-RES-" + Guid.NewGuid().ToString("N")[..10], Fecha = DateTime.UtcNow, FechaVencimiento = vencimiento, Estado = EstadoCotizacion.Emitida,
                ClienteId = clienteId, Subtotal = Precio, TotalBase = Precio, MedioPagoSeleccionado = CotizacionMedioPagoTipo.Efectivo,
                Detalles =
                {
                    new CotizacionDetalle
                    {
                        ProductoId = productoId, ProductoUnidadId = unidad?.UnidadId, CodigoProductoSnapshot = "RES", NombreProductoSnapshot = "RES",
                        Cantidad = 1, PrecioUnitarioSnapshot = Precio, Subtotal = Precio
                    }
                }
            };
            c.Cotizaciones.Add(cotizacion);
            await c.SaveChangesAsync();
            return cotizacion.Id;
        });
    }
}
