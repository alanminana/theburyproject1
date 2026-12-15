using Microsoft.Data.SqlClient;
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
// A1/A2 (cierre integral final 2026-12-15): la unidad con número de serie de una venta convertida desde el Cotizador queda EnStock hasta que
// la venta se confirma; el índice único UX_VentaDetalles_ProductoUnidadId impide que otra línea vigente la tome. Carreras contra SQL Server real
// con servicios reales: dos conversiones con la misma unidad, una conversión contra una venta directa y confirmar contra cancelar la venta
// convertida (regla vigente y venta convertida con la regla anterior). Las DOS operaciones se detienen después de leer y validar el estado previo
// y antes de su primera escritura; después se liberan en un orden fijo o a la vez. Mismo gate que los demás harness: QA_RELEASE_TURNO=1 +
// QA_FIN_CONC_SQL («qa_fin_conc*»). Las reglas de un solo hilo están en Integration/UnidadSerieCotizacionTests.cs (SQLite).
// ---------------------------------------------------------------------------------------------

public sealed class UnidadSerieCotizacionSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_usc";
}

public class UnidadSerieCotizacionSqlServerTests(UnidadSerieCotizacionSqlHostFixture fx, ITestOutputHelper output)
    : IClassFixture<UnidadSerieCotizacionSqlHostFixture>
{
    private const decimal Precio = 10_000m;
    private const string Ok = "OK";

    private enum Orden { PrimeroA, PrimeroB, ALaVez }

    private static Func<string, bool> Escribe(params string[] comandos) => sql => comandos.Any(c => sql.Contains(c, StringComparison.Ordinal));

    /// <summary>
    /// La conversión relee la cotización (con su cliente) al abrir su transacción: se detiene ahí, ya validada y antes de pedir el número de
    /// venta. Más adelante no se puede: el contador de números serializa las conversiones hasta que termina la transacción de la primera.
    /// </summary>
    private static bool RecargaLaCotizacion(string sql) =>
        sql.Contains("FROM [Cotizaciones]", StringComparison.Ordinal) && sql.Contains("[Clientes]", StringComparison.Ordinal);

    /// <summary>Cancelar toma el lock de la venta con un UPDATE (ExecuteUpdate) antes de leerla.</summary>
    private static bool TomaElLockDeLaVenta(string sql) =>
        sql.Contains("UPDATE [v]", StringComparison.Ordinal) && sql.Contains("FROM [Ventas] AS [v]", StringComparison.Ordinal);

    /// <summary>
    /// Confirmar se detiene al pedir el lock de la venta, antes de leerla y de tocar el stock (cierre residual 2026-12-15). Sin ese lock (código
    /// anterior) no lo pide y se detiene en su primer guardado.
    /// </summary>
    private static bool ConfirmarTomaLaVenta(string sql) =>
        sql.Contains("FROM [Ventas] WITH (UPDLOCK", StringComparison.Ordinal) || sql.Contains("UPDATE [Ventas]", StringComparison.Ordinal);

    [SqlServerConcFact(DisplayName = "[USC-01] dos conversiones con la misma unidad: una sola venta, la otra recibe un mensaje claro y la unidad sigue EnStock")]
    public async Task DosConversiones_MismaUnidad_UnaSolaVenta()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var (productoId, unidadId) = await SembrarUnidadAsync();
            var cotizacionA = await SembrarCotizacionAsync(productoId, unidadId);
            var cotizacionB = await SembrarCotizacionAsync(productoId, unidadId);

            var (a, b) = await EnCarreraAsync(orden, RecargaLaCotizacion, s => ConvertirAsync(s, cotizacionA),
                RecargaLaCotizacion, s => ConvertirAsync(s, cotizacionB));

            Assert.Single(new[] { a, b }, r => r == Ok);
            var (ganadora, perdedora) = a == Ok ? (cotizacionA, cotizacionB) : (cotizacionB, cotizacionA);
            Assert.Contains($"La unidad '{await CodigoAsync(unidadId)}' ya está en otra venta", a == Ok ? b : a);
            Assert.DoesNotContain("TÉCNICO", a + b);
            Assert.Equal((EstadoCotizacion.ConvertidaAVenta, 1), await FotoCotizacionAsync(ganadora));
            Assert.Equal((EstadoCotizacion.Emitida, 0), await FotoCotizacionAsync(perdedora));
            var ventaId = await VentaDeAsync(ganadora);
            Assert.Equal(new Foto(EstadoVenta.Cotizacion, EstadoUnidad.EnStock, 1, 0, 0, 10m, 0), await FotoAsync(ventaId, productoId, unidadId));
        }
    }

    [SqlServerConcFact(DisplayName = "[USC-02] una conversión y una venta directa con la misma unidad: queda en una sola y la otra recibe un mensaje de negocio")]
    public async Task ConversionYVentaDirecta_MismaUnidad_QuedaEnUnaSola()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var (productoId, unidadId) = await SembrarUnidadAsync();
            var cotizacionId = await SembrarCotizacionAsync(productoId, unidadId);
            var clienteDirecto = await SembrarClienteAsync();

            // Las dos ya validaron la unidad (libre) y se detienen al guardar la venta; los números salen de contadores distintos (VTA y COT).
            var guarda = Escribe("INSERT INTO [Ventas]");
            var (convertir, vender) = await EnCarreraAsync(orden, guarda, s => ConvertirAsync(s, cotizacionId),
                guarda, s => VenderUnidadAsync(s, clienteDirecto, productoId, unidadId));

            Assert.Single(new[] { convertir, vender }, r => r == Ok);
            Assert.Contains($"La unidad '{await CodigoAsync(unidadId)}' ya está en otra venta", convertir == Ok ? vender : convertir);
            Assert.DoesNotContain("TÉCNICO", convertir + vender);
            Assert.Equal(convertir == Ok ? (EstadoCotizacion.ConvertidaAVenta, 1) : (EstadoCotizacion.Emitida, 0), await FotoCotizacionAsync(cotizacionId));
            var ventaId = convertir == Ok
                ? await VentaDeAsync(cotizacionId)
                : await ConContextoAsync(c => c.Ventas.Where(v => v.ClienteId == clienteDirecto).Select(v => v.Id).SingleAsync());
            Assert.Equal(new Foto(EstadoVenta.Cotizacion, EstadoUnidad.EnStock, 1, 0, 0, 10m, 0), await FotoAsync(ventaId, productoId, unidadId));
        }
    }

    [SqlServerConcFact(DisplayName = "[USC-03] confirmar y cancelar a la vez la venta convertida (regla vigente y anterior): unidad, stock y caja de acuerdo, sin movimientos duplicados")]
    public async Task ConfirmarYCancelarVentaConvertida_UnSoloDesenlace()
    {
        foreach (var legada in new[] { false, true })
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var (productoId, unidadId) = await SembrarUnidadAsync();
            var cotizacionId = await SembrarCotizacionAsync(productoId, unidadId);
            Assert.Equal(Ok, await EjecutarAsync(s => ConvertirAsync(s, cotizacionId), null));
            var ventaId = await VentaDeAsync(cotizacionId);
            if (legada)
                await DejarComoLaReglaAnteriorAsync(ventaId, unidadId);

            // Las dos se detienen al tomar el lock de la venta (confirmar, antes de leerla y de tocar el stock).
            var (cancelar, confirmar) = await EnCarreraAsync(orden, TomaElLockDeLaVenta, s => CancelarAsync(s, ventaId),
                ConfirmarTomaLaVenta, s => ConfirmarAsync(s, ventaId));

            output.WriteLine($"  legada={legada}");
            // Cierre residual 2026-12-15: confirmar y cancelar toman la venta en el mismo orden (venta y después productos), así que nunca se
            // interbloquean, tampoco sin RCSI; la que pierde recibe un mensaje de negocio, nunca un error técnico ni de concurrencia.
            Assert.DoesNotContain("TÉCNICO", cancelar + confirmar);
            Assert.DoesNotContain("INTERBLOQUEO", cancelar + confirmar);
            Assert.DoesNotContain("CONCURRENCIA", cancelar + confirmar);
            Assert.True(cancelar == Ok || confirmar == Ok, "Ninguna de las dos terminó.");
            if (orden == Orden.PrimeroA)
                Assert.NotEqual(Ok, confirmar); // la venta ya estaba cancelada: confirmar la lee bajo el lock y la rechaza
            if (orden == Orden.PrimeroB)
                Assert.Equal((Ok, Ok), (cancelar, confirmar)); // se cancela la venta ya confirmada

            var (canceloOk, confirmoOk) = (cancelar == Ok, confirmar == Ok);
            var marcas = (legada ? 1 : 0) + (confirmoOk && !legada ? 1 : 0);
            Assert.Equal(canceloOk
                    ? new Foto(EstadoVenta.Cancelada, EstadoUnidad.EnStock, 0, marcas, marcas, 10m, confirmoOk ? 1 : 0)
                    : new Foto(EstadoVenta.Confirmada, EstadoUnidad.Vendida, 1, marcas, 0, 9m, 1),
                await FotoAsync(ventaId, productoId, unidadId));
            Assert.Equal(confirmoOk ? (canceloOk ? 2 : 1) : 0, await MovimientosDeCajaAsync(ventaId));
        }
    }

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

    /// <summary>
    /// Resultado de una operación: OK, el mensaje de un rechazo de dominio, o una categoría técnica. «CONCURRENCIA» es el control optimista de
    /// la venta (otra operación la cambió entre la lectura y el guardado: no escribe nada); «INTERBLOQUEO», la víctima que SQL Server elige y
    /// revierte entera; cualquier otra excepción es «ERROR TÉCNICO».
    /// </summary>
    private Task<string> EjecutarAsync(Func<IServiceProvider, Task<string>> operacion, GatePlan? plan) => Task.Run(async () =>
    {
        ConcGateInterceptor.Plan.Value = plan;
        using var scope = fx.Services.CreateScope();
        try { return await operacion(scope.ServiceProvider); }
        catch (InvalidOperationException ex) when (ex.GetType() == typeof(InvalidOperationException) && ex.InnerException is null) { return ex.Message; }
        catch (DbUpdateConcurrencyException ex) { return "CONCURRENCIA: " + ex.Message; }
        catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 1205 }) { return "INTERBLOQUEO: " + ex.GetBaseException().Message; }
        catch (Exception ex) { return $"ERROR TÉCNICO {ex.GetType().Name}: {ex.Message} <- {ex.GetBaseException().Message}"; }
    });

    // ------------------------------------------------------------------ operaciones

    private static async Task<string> ConvertirAsync(IServiceProvider s, int cotizacionId)
    {
        var r = await s.GetRequiredService<ICotizacionConversionService>().ConvertirAVentaAsync(
            cotizacionId, new CotizacionConversionRequest { UsarPrecioCotizado = true, ConfirmarAdvertencias = true }, ConcCurrentUser.Usuario);
        return r.Exitoso ? Ok : string.Join(" | ", r.Errores);
    }

    private static async Task<string> VenderUnidadAsync(IServiceProvider s, int clienteId, int productoId, int unidadId)
    {
        await s.GetRequiredService<IVentaService>().CreateAsync(new VentaViewModel
        {
            ClienteId = clienteId, FechaVenta = DateTime.UtcNow, TipoPago = TipoPago.Efectivo, IdempotencyKey = Guid.NewGuid(),
            Detalles = [new() { ProductoId = productoId, ProductoUnidadId = unidadId, Cantidad = 1, PrecioUnitario = Precio, Subtotal = Precio }]
        });
        return Ok;
    }

    private static async Task<string> ConfirmarAsync(IServiceProvider s, int ventaId) =>
        await s.GetRequiredService<IVentaService>().ConfirmarVentaAsync(ventaId) ? Ok : "no encontrada";

    private static async Task<string> CancelarAsync(IServiceProvider s, int ventaId) =>
        await s.GetRequiredService<IVentaService>().CancelarVentaAsync(ventaId, "QA USC") ? Ok : "no encontrada";

    /// <summary>
    /// Estado que dejaba la conversión antes de la corrección: la unidad Vendida, ligada a la línea de la venta convertida y con su movimiento.
    /// Si la conversión todavía la marca (código sin corregir), ya está así.
    /// </summary>
    private async Task DejarComoLaReglaAnteriorAsync(int ventaId, int unidadId)
    {
        using var scope = fx.Services.CreateScope();
        var c = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (await c.ProductoUnidades.Where(u => u.Id == unidadId).Select(u => u.Estado).SingleAsync() != EstadoUnidad.EnStock)
            return;
        var linea = await c.VentaDetalles.Include(d => d.Venta).SingleAsync(d => d.VentaId == ventaId && !d.IsDeleted && d.ProductoUnidadId == unidadId);
        await scope.ServiceProvider.GetRequiredService<IProductoUnidadService>().MarcarVendidaAsync(unidadId, linea.Id, linea.Venta.ClienteId, "regla anterior");
    }

    // ------------------------------------------------------------------ datos

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = fx.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<int> MovimientosDeCajaAsync(int ventaId) => ConContextoAsync(c => c.MovimientosCaja.CountAsync(m => m.VentaId == ventaId));

    private Task<int> VentaDeAsync(int cotizacionId) =>
        ConContextoAsync(c => c.Ventas.Where(v => v.CotizacionOrigenId == cotizacionId).Select(v => v.Id).SingleAsync());

    private Task<string> CodigoAsync(int unidadId) =>
        ConContextoAsync(c => c.ProductoUnidades.Where(u => u.Id == unidadId).Select(u => u.CodigoInternoUnidad).SingleAsync());

    private Task<(EstadoCotizacion, int)> FotoCotizacionAsync(int id) => ConContextoAsync(async c =>
        (await c.Cotizaciones.Where(x => x.Id == id).Select(x => x.Estado).SingleAsync(), await c.Ventas.CountAsync(v => v.CotizacionOrigenId == id)));

    /// <summary>
    /// Estado de la venta y de la unidad; en cuántas líneas vigentes (de cualquier venta) figura la unidad; cuántas veces se marcó Vendida y
    /// cuántas volvió de Vendida a stock; stock del producto y salidas de stock registradas.
    /// </summary>
    private sealed record Foto(EstadoVenta Venta, EstadoUnidad Unidad, int LineasVigentes, int MarcasVendida, int Reversiones, decimal Stock, int Salidas);

    private Task<Foto> FotoAsync(int ventaId, int productoId, int unidadId) => ConContextoAsync(async c =>
    {
        var movimientos = await c.ProductoUnidadMovimientos.AsNoTracking().Where(m => m.ProductoUnidadId == unidadId).ToListAsync();
        return new Foto(
            await c.Ventas.Where(v => v.Id == ventaId).Select(v => v.Estado).SingleAsync(),
            await c.ProductoUnidades.Where(u => u.Id == unidadId).Select(u => u.Estado).SingleAsync(),
            await c.VentaDetalles.CountAsync(d => !d.IsDeleted && d.ProductoUnidadId == unidadId),
            movimientos.Count(m => m.EstadoNuevo == EstadoUnidad.Vendida),
            movimientos.Count(m => m.EstadoAnterior == EstadoUnidad.Vendida && m.EstadoNuevo == EstadoUnidad.EnStock),
            await c.Productos.Where(p => p.Id == productoId).Select(p => p.StockActual).SingleAsync(),
            await c.MovimientosStock.CountAsync(m => m.ProductoId == productoId && m.Tipo == TipoMovimiento.Salida));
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
            TipoDocumento = "DNI", NumeroDocumento = sufijo, Nombre = "Unidad", Apellido = "QA" + sufijo, Telefono = "0000000000",
            Domicilio = "QA 123", PuntajeCliente = 5, NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
        };
        c.Clientes.Add(cliente);
        await c.SaveChangesAsync();
        return cliente.Id;
    });

    /// <summary>Producto con número de serie (stock 10) y una unidad EnStock.</summary>
    private Task<(int ProductoId, int UnidadId)> SembrarUnidadAsync() => ConContextoAsync(async c =>
    {
        var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var producto = new Producto
        {
            Codigo = sufijo, Nombre = "Serie-" + sufijo, PrecioCompra = 10m, PrecioVenta = Precio, PorcentajeIVA = 21m, StockActual = 10m, Activo = true,
            RequiereNumeroSerie = true,
            Categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true },
            Marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true }
        };
        var unidad = new ProductoUnidad { Producto = producto, CodigoInternoUnidad = "U-" + sufijo, NumeroSerie = "S-" + sufijo, Estado = EstadoUnidad.EnStock };
        c.ProductoUnidades.Add(unidad);
        await c.SaveChangesAsync();
        return (producto.Id, unidad.Id);
    });

    /// <summary>Cotización emitida en efectivo, de un cliente propio, con la unidad elegida.</summary>
    private async Task<int> SembrarCotizacionAsync(int productoId, int unidadId)
    {
        var clienteId = await SembrarClienteAsync();
        return await ConContextoAsync(async c =>
        {
            var cotizacion = new Cotizacion
            {
                Numero = "COT-USC-" + Guid.NewGuid().ToString("N")[..10], Fecha = DateTime.UtcNow, FechaVencimiento = DateTime.UtcNow.AddDays(5),
                Estado = EstadoCotizacion.Emitida, ClienteId = clienteId, Subtotal = Precio, TotalBase = Precio, MedioPagoSeleccionado = CotizacionMedioPagoTipo.Efectivo,
                Detalles =
                {
                    new CotizacionDetalle
                    {
                        ProductoId = productoId, ProductoUnidadId = unidadId, CodigoProductoSnapshot = "USC", NombreProductoSnapshot = "USC",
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
