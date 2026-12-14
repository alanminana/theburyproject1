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
// Tres carreras sin evidencia previa contra SQL Server real (servicios reales): anular dos veces la misma factura, la misma unidad física en
// dos ventas, y vencer una cotización mientras se convierte. Las DOS operaciones se detienen después de leer el estado previo y antes de su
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
                Escribe("UPDATE [Cotizaciones]"), s => VencerAsync(s, vencimiento.AddHours(1)));

            Assert.Single(new[] { conversion, lote }, r => r == Ok);
            Assert.Equal(conversion == Ok ? (EstadoCotizacion.ConvertidaAVenta, 1) : (EstadoCotizacion.Vencida, 0), await FotoCotizacionAsync(cotizacionId));

            // Quien perdió reintenta: la conversión explica que está vencida; el lote vence a la otra y no toca la convertida.
            if (conversion == Ok)
                Assert.Equal(Ok, await EjecutarAsync(s => VencerAsync(s, vencimiento.AddHours(1)), null));
            else
                Assert.Contains("vencida", await EjecutarAsync(s => ConvertirAsync(s, cotizacionId), null));
            Assert.Equal(conversion == Ok ? (EstadoCotizacion.ConvertidaAVenta, 1) : (EstadoCotizacion.Vencida, 0), await FotoCotizacionAsync(cotizacionId));
            Assert.Equal((EstadoCotizacion.Vencida, 0), await FotoCotizacionAsync(acompananteId));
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

    private static async Task<string> VenderUnidadAsync(IServiceProvider s, int clienteId, int productoId, int unidadId)
    {
        await s.GetRequiredService<IVentaService>().CreateAsync(new VentaViewModel
        {
            ClienteId = clienteId, FechaVenta = DateTime.UtcNow, TipoPago = TipoPago.Efectivo, IdempotencyKey = Guid.NewGuid(),
            Detalles = [new() { ProductoId = productoId, ProductoUnidadId = unidadId, Cantidad = 1, PrecioUnitario = Precio, Subtotal = Precio }]
        });
        return Ok;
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

    private Task<int> MovimientosDeCajaAsync(int ventaId) => ConContextoAsync(c => c.MovimientosCaja.CountAsync(m => m.VentaId == ventaId));

    private Task<(EstadoCotizacion, int)> FotoCotizacionAsync(int id) => ConContextoAsync(async c =>
        (await c.Cotizaciones.Where(x => x.Id == id).Select(x => x.Estado).SingleAsync(), await c.Ventas.CountAsync(v => v.CotizacionOrigenId == id)));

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

    private async Task<int> SembrarCotizacionAsync(DateTime vencimiento)
    {
        var (clienteId, productoId) = (await SembrarClienteAsync(), await SembrarProductoAsync());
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
                        ProductoId = productoId, CodigoProductoSnapshot = "RES", NombreProductoSnapshot = "RES",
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
