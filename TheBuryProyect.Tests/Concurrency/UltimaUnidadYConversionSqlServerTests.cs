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
// Carreras sin evidencia previa contra SQL Server real (servicios reales): dos ventas por la última unidad de un producto, dos
// conversiones de la misma cotización y conversión contra cancelación. La compuerta detiene a la primera operación después de leer y antes
// de escribir; la segunda corre entera. Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL (catálogo «qa_fin_conc*»).
// ---------------------------------------------------------------------------------------------

public sealed class UltimaUnidadYConversionSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_car";
}

public class UltimaUnidadYConversionSqlServerTests(UltimaUnidadYConversionSqlHostFixture fx, ITestOutputHelper output)
    : IClassFixture<UltimaUnidadYConversionSqlHostFixture>
{
    private const decimal Precio = 10_000m;

    private static bool EscribeStock(string sql) =>
        sql.Contains("UPDATE", StringComparison.Ordinal) && sql.Contains("[StockActual]", StringComparison.Ordinal);

    private static bool InsertaVenta(string sql) => sql.Contains("INSERT INTO [Ventas]", StringComparison.Ordinal);

    private static bool InsertaCotizacion(string sql) => sql.Contains("INSERT INTO [Cotizaciones]", StringComparison.Ordinal);

    [SqlServerConcFact(DisplayName = "[CAR-01] dos ventas distintas por la última unidad: confirma una sola, sin stock negativo ni doble ingreso")]
    public async Task UltimaUnidad_DosVentas_ConfirmaUnaSola()
    {
        var (clienteId, productoId) = await SembrarAsync(stock: 1m);
        var (otroClienteId, _) = await SembrarAsync(stock: 0m); // clientes distintos: con el mismo, el lock del cliente ya serializa las dos
        var primera = await CrearVentaAsync(clienteId, productoId);
        var segunda = await CrearVentaAsync(otroClienteId, productoId);

        var (r1, r2) = await EnCarreraAsync(EscribeStock, s => ConfirmarAsync(s, primera), s => ConfirmarAsync(s, segunda));

        Assert.Single(new[] { r1, r2 }, r => r == "OK");
        Assert.Single(new[] { r1, r2 }, r => r.Contains("stock", StringComparison.OrdinalIgnoreCase));
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var estados = await ctx.Ventas.AsNoTracking().Where(v => v.Id == primera || v.Id == segunda).Select(v => v.Estado).ToListAsync();
        Assert.Single(estados, e => e == EstadoVenta.Confirmada);
        Assert.Equal(0m, await ctx.Productos.Where(p => p.Id == productoId).Select(p => p.StockActual).SingleAsync());
        Assert.Equal(1, await ctx.MovimientosStock.CountAsync(m => m.ProductoId == productoId));
        Assert.Equal(1, await ctx.MovimientosCaja.CountAsync(m => m.VentaId == primera || m.VentaId == segunda));
    }

    [SqlServerConcFact(DisplayName = "[CAR-02] dos conversiones simultáneas de la misma cotización: una sola venta")]
    public async Task MismaCotizacion_DosConversiones_UnaSolaVenta()
    {
        var cotizacionId = await SembrarCotizacionAsync();

        var (r1, r2) = await EnCarreraAsync(InsertaVenta, s => ConvertirAsync(s, cotizacionId), s => ConvertirAsync(s, cotizacionId));

        Assert.Single(new[] { r1, r2 }, r => r == "OK");
        Assert.Equal((EstadoCotizacion.ConvertidaAVenta, 1), await FotoCotizacionAsync(cotizacionId));
    }

    [SqlServerConcFact(DisplayName = "[CAR-03] convertir contra cancelar la misma cotización: gana una y no queda una venta de una cotización cancelada")]
    public async Task ConvertirContraCancelar_QuedaUnSoloResultado()
    {
        var cotizacionId = await SembrarCotizacionAsync();

        var (conversion, cancelacion) = await EnCarreraAsync(InsertaVenta, s => ConvertirAsync(s, cotizacionId), async s =>
        {
            var r = await s.GetRequiredService<ICotizacionService>().CancelarAsync(
                cotizacionId, new CotizacionCancelacionRequest { Motivo = "El cliente desistió" }, ConcCurrentUser.Usuario);
            return r.Exitoso ? "OK" : string.Join(" | ", r.Errores);
        });

        Assert.Single(new[] { conversion, cancelacion }, r => r == "OK");
        Assert.Equal(conversion == "OK" ? (EstadoCotizacion.ConvertidaAVenta, 1) : (EstadoCotizacion.Cancelada, 0),
            await FotoCotizacionAsync(cotizacionId));
    }

    // R-D2: el reintento con cambios guarda la cotización nueva y cancela la anterior con un UPDATE condicionado a «sigue emitida», en la
    // misma transacción. Acá ese reintento choca con la conversión de la anterior. Las dos se detienen después de leer y antes de su
    // primera escritura, y se liberan primero una, primero la otra o a la vez. Si el reemplazo escribe primero, la versión de la fila hace
    // fallar la conversión entera: no queda venta. Si la conversión escribe primero, el reemplazo ya no la ve emitida y no la toca. Nunca
    // queda una cotización convertida y cancelada a la vez, ni una venta de una cotización cancelada, y el reintento siempre guarda la nueva.
    [SqlServerConcFact(DisplayName = "[CAR-53] reintento que reemplaza la cotización contra su conversión: gana una y la convertida nunca queda cancelada ni sin su venta")]
    public async Task ReemplazoContraConversion_NuncaPisaUnaCotizacionConvertida()
    {
        foreach (var primero in new[] { "conversión", "reemplazo", "a la vez" })
        {
            var (anterior, clienteId, productoId) = await SembrarCotizacionConDatosAsync();
            var (pc, pr) = (new GatePlan("conversión", InsertaVenta), new GatePlan("reemplazo", InsertaCotizacion));
            var tc = EjecutarAsync(s => ConvertirAsync(s, anterior), pc);
            var tr = EjecutarAsync(s => ReemplazarAsync(s, anterior, clienteId, productoId), pr);
            try
            {
                await LlegarAsync(pc, tc);
                await LlegarAsync(pr, tr);
                Assert.False(tc.IsCompleted || tr.IsCompleted, "Una operación terminó antes de que la otra leyera.");
                if (primero != "a la vez")
                {
                    var (plan, tarea) = primero == "conversión" ? (pc, tc) : (pr, tr);
                    plan.Release.TrySetResult();
                    await tarea.WaitAsync(TimeSpan.FromSeconds(60));
                }
            }
            finally
            {
                pc.Release.TrySetResult();
                pr.Release.TrySetResult();
            }
            var (conversion, reemplazo) = (await tc.WaitAsync(TimeSpan.FromSeconds(60)), await tr.WaitAsync(TimeSpan.FromSeconds(60)));
            output.WriteLine($"primero {primero}: conversión «{conversion}» | reemplazo «{reemplazo}»");

            Assert.StartsWith("OK ", reemplazo);
            var nueva = int.Parse(reemplazo[3..]);
            using var scope = fx.Services.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cotizaciones = await ctx.Cotizaciones.AsNoTracking().Where(c => c.Id == anterior || c.Id == nueva).ToDictionaryAsync(c => c.Id);
            var (vieja, reintento) = (cotizaciones[anterior], cotizaciones[nueva]);
            var ventasDeLaAnterior = await ctx.Ventas.CountAsync(v => v.CotizacionOrigenId == anterior);
            var ventasDelCliente = await ctx.Ventas.CountAsync(v => v.ClienteId == clienteId);

            Assert.Equal(EstadoCotizacion.Emitida, reintento.Estado);
            if (conversion == "OK")
            {
                // Ganó la conversión: la anterior queda convertida, con su venta, y sin rastro de un reemplazo que no ocurrió.
                Assert.Equal((EstadoCotizacion.ConvertidaAVenta, (string?)null, 1, 1),
                    (vieja.Estado, vieja.MotivoCancelacion, ventasDeLaAnterior, ventasDelCliente));
            }
            else
            {
                // Ganó el reemplazo: la anterior queda cancelada con su motivo y la conversión no dejó ninguna venta.
                Assert.Equal((EstadoCotizacion.Cancelada, $"Reemplazada por {reintento.Numero} en un nuevo intento de pasarla a venta", 0, 0),
                    (vieja.Estado, vieja.MotivoCancelacion, ventasDeLaAnterior, ventasDelCliente));
            }
            if (primero == "conversión")
                Assert.Equal("OK", conversion);
            if (primero == "reemplazo")
                Assert.NotEqual("OK", conversion);
        }
    }

    private static async Task LlegarAsync(GatePlan plan, Task<string> operacion)
    {
        if (await Task.WhenAny(plan.Reached.Task, operacion).WaitAsync(TimeSpan.FromSeconds(60)) != plan.Reached.Task)
            Assert.Fail($"«{plan.Nombre}» no llegó a escribir ({await operacion}). Comandos:\n" + string.Join("\n", plan.Trace));
    }

    /// <summary>El reintento del vendedor que guardó la cotización: la nueva, para el mismo cliente, reemplaza a la anterior.</summary>
    private static async Task<string> ReemplazarAsync(IServiceProvider s, int anterior, int clienteId, int productoId)
    {
        var r = await s.GetRequiredService<ICotizacionService>().CrearAsync(new CotizacionCrearRequest
        {
            Simulacion = new CotizacionSimulacionRequest
            {
                ClienteId = clienteId,
                Productos = [new CotizacionProductoRequest { ProductoId = productoId, Cantidad = 2 }]
            },
            ReemplazaCotizacionId = anterior
        }, ConcCurrentUser.Usuario);
        return $"OK {r.Id}";
    }

    /// <summary>Detiene la primera antes de escribir, deja correr la segunda (hasta que termine o quede esperando un lock) y libera la primera.</summary>
    private async Task<(string Primera, string Segunda)> EnCarreraAsync(
        Func<string, bool> compuerta, Func<IServiceProvider, Task<string>> primera, Func<IServiceProvider, Task<string>> segunda)
    {
        var plan = new GatePlan("primera", compuerta);
        var t1 = EjecutarAsync(primera, plan);
        if (await Task.WhenAny(plan.Reached.Task, t1, Task.Delay(TimeSpan.FromSeconds(30))) != plan.Reached.Task)
            Assert.Fail("La primera operación no llegó a la compuerta. Comandos:\n" + string.Join("\n", plan.Trace));
        var t2 = EjecutarAsync(segunda, null);
        await Task.WhenAny(t2, Task.Delay(TimeSpan.FromSeconds(5)));
        output.WriteLine($"Con la primera detenida, la segunda {(t2.IsCompleted ? "terminó" : "quedó esperando")}.");
        plan.Release.TrySetResult();
        var resultado = (await t1, await t2);
        output.WriteLine($"primera: {resultado.Item1}\nsegunda: {resultado.Item2}");
        return resultado;
    }

    private Task<string> EjecutarAsync(Func<IServiceProvider, Task<string>> operacion, GatePlan? plan) => Task.Run(async () =>
    {
        ConcGateInterceptor.Plan.Value = plan;
        using var scope = fx.Services.CreateScope();
        try { return await operacion(scope.ServiceProvider); }
        catch (InvalidOperationException ex) { return ex.Message; }
    });

    private static async Task<string> ConfirmarAsync(IServiceProvider s, int ventaId) =>
        await s.GetRequiredService<IVentaService>().ConfirmarVentaAsync(ventaId) ? "OK" : "no encontrada";

    private static async Task<string> ConvertirAsync(IServiceProvider s, int cotizacionId)
    {
        var r = await s.GetRequiredService<ICotizacionConversionService>().ConvertirAVentaAsync(
            cotizacionId, new CotizacionConversionRequest { UsarPrecioCotizado = true, ConfirmarAdvertencias = true }, ConcCurrentUser.Usuario);
        return r.Exitoso ? "OK" : string.Join(" | ", r.Errores);
    }

    private async Task<(EstadoCotizacion, int)> FotoCotizacionAsync(int id)
    {
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await ctx.Cotizaciones.Where(c => c.Id == id).Select(c => c.Estado).SingleAsync(),
            await ctx.Ventas.CountAsync(v => v.CotizacionOrigenId == id));
    }

    private async Task<int> CrearVentaAsync(int clienteId, int productoId)
    {
        using var scope = fx.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IVentaService>().CreateAsync(new VentaViewModel
        {
            ClienteId = clienteId, FechaVenta = DateTime.UtcNow, TipoPago = TipoPago.Efectivo,
            Detalles = [new() { ProductoId = productoId, Cantidad = 1, PrecioUnitario = Precio, Subtotal = Precio }]
        })).Id;
    }

    private async Task<int> SembrarCotizacionAsync() => (await SembrarCotizacionConDatosAsync()).CotizacionId;

    private async Task<(int CotizacionId, int ClienteId, int ProductoId)> SembrarCotizacionConDatosAsync()
    {
        var (clienteId, productoId) = await SembrarAsync(stock: 10m);
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cotizacion = new Cotizacion
        {
            Numero = "COT-CAR-" + Guid.NewGuid().ToString("N")[..10], Fecha = DateTime.UtcNow, Estado = EstadoCotizacion.Emitida,
            ClienteId = clienteId, Subtotal = Precio, TotalBase = Precio, MedioPagoSeleccionado = CotizacionMedioPagoTipo.Efectivo,
            CreatedBy = ConcCurrentUser.Usuario, // la guardó el mismo vendedor que convierte o reintenta (sin esto el fixture pone «System»)
            Detalles =
            {
                new CotizacionDetalle
                {
                    ProductoId = productoId, CodigoProductoSnapshot = "CAR", NombreProductoSnapshot = "CAR",
                    Cantidad = 1, PrecioUnitarioSnapshot = Precio, Subtotal = Precio
                }
            }
        };
        ctx.Cotizaciones.Add(cotizacion);
        await ctx.SaveChangesAsync();
        return (cotizacion.Id, clienteId, productoId);
    }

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
            Categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true },
            Marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true }
        };
        ctx.AddRange(cliente, producto);
        await ctx.SaveChangesAsync();
        return (cliente.Id, producto.Id);
    }
}
