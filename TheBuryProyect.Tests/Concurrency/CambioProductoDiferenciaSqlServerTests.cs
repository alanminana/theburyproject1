using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// VTA-UX-01: la diferencia de precio de un cambio por otro producto contra SQL Server real (servicios reales). El cobro de la diferencia, el
// saldo que se devuelve y la salida de stock pasan una sola vez, aunque el mismo cambio se envíe dos veces, se cancele la venta, dos cambios
// compitan por el mismo efectivo o cambie el precio mientras se completa. Cada carrera se corre en tres órdenes (primero una, primero la otra
// y a la vez). Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL («qa_fin_conc*»).
// ---------------------------------------------------------------------------------------------

public sealed class CambioProductoDiferenciaSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_cambiodif";
}

public class CambioProductoDiferenciaSqlServerTests : IClassFixture<CambioProductoDiferenciaSqlHostFixture>
{
    private const string Ok = "OK";
    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(60);

    private readonly CambioProductoDiferenciaSqlHostFixture fx;
    private readonly ITestOutputHelper output;

    public CambioProductoDiferenciaSqlServerTests(CambioProductoDiferenciaSqlHostFixture fx, ITestOutputHelper output)
    {
        this.fx = fx;
        this.output = output;
        if (ConcEnv.SkipReason() == null)
            output.WriteLine($"[modo SQL] READ_COMMITTED_SNAPSHOT={(fx.RcsiActivo ? "ON" : "OFF")} (verificado en sys.databases)");
    }

    private enum Orden { PrimeroA, PrimeroB, ALaVez }

    private static Func<string, bool> Escribe(params string[] comandos) => sql => comandos.Any(c => sql.Contains(c, StringComparison.Ordinal));

    /// <summary>Completar toma el lock de la venta antes de leer nada que valide (estado de la devolución ya leído, ninguna escritura).</summary>
    private static readonly Func<string, bool> TomaLaVenta = Escribe("FROM [Ventas] WITH (UPDLOCK");

    /// <summary>Cancelar toma el lock de la venta con un UPDATE (ExecuteUpdate) antes de leerla.</summary>
    private static bool CancelarTomaLaVenta(string sql) =>
        sql.Contains("UPDATE [v]", StringComparison.Ordinal) && sql.Contains("FROM [Ventas] AS [v]", StringComparison.Ordinal);

    [SqlServerConcFact(DisplayName = "[VTA-01] el mismo cambio que cuesta más se completa dos veces a la vez: un solo cobro de la diferencia y una sola salida de stock")]
    public async Task MismoCambio_DosEnvios_UnSoloCobro()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var c = await SembrarCambioAsync(devueltoHoy: 100m, seLlevaHoy: 150m);

            var (a, b) = await EnCarreraAsync(orden,
                TomaLaVenta, s => CompletarAsync(s, c, 5_000, medio: TipoPago.Efectivo),
                TomaLaVenta, s => CompletarAsync(s, c, 5_000, medio: TipoPago.Efectivo));

            Assert.DoesNotContain("TÉCNICO", a + b);
            Assert.Single(new[] { a, b }, r => r == Ok);
            Assert.Contains(a == Ok ? b : a, new[]
            {
                "Solo se pueden completar devoluciones aprobadas", "La devolución fue modificada por otro usuario. Recargá los datos e intentá nuevamente."
            });
            Assert.Equal(new Foto(EstadoDevolucion.Completada, 1, 50m, 0, 0m, 0, 1, 9m, 11m, 1), await FotoAsync(c));
        }
    }

    [SqlServerConcFact(DisplayName = "[VTA-02] se completa un cambio que cuesta más mientras se cancela su venta: el cambio se completa una vez y la cancelación se rechaza sin contramovimientos")]
    public async Task CompletarMientrasSeCancelaLaVenta()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var c = await SembrarCambioAsync(devueltoHoy: 100m, seLlevaHoy: 150m);

            var (completar, cancelar) = await EnCarreraAsync(orden,
                TomaLaVenta, s => CompletarAsync(s, c, 5_000, medio: TipoPago.Efectivo),
                CancelarTomaLaVenta, s => CancelarAsync(s, c.VentaId));

            Assert.DoesNotContain("TÉCNICO", completar + cancelar);
            // La devolución aprobada (antes) o completada (después) ya impide cancelar la venta: gane quien gane, el cambio sigue.
            Assert.Equal(Ok, completar);
            Assert.Contains("tiene devoluciones registradas", cancelar);
            Assert.Equal(new Foto(EstadoDevolucion.Completada, 1, 50m, 0, 0m, 0, 1, 9m, 11m, 1), await FotoAsync(c));
            // El cobro de la diferencia no es de la venta: la venta conserva solo su ingreso, sin contramovimiento.
            Assert.Equal((EstadoVenta.Confirmada, 1), await ConContextoAsync(async ctx => (
                await ctx.Ventas.Where(v => v.Id == c.VentaId).Select(v => v.Estado).SingleAsync(),
                await ctx.MovimientosCaja.CountAsync(m => m.VentaId == c.VentaId && !m.IsDeleted))));
        }
    }

    [SqlServerConcFact(DisplayName = "[VTA-03] dos cambios que cuestan menos devuelven su saldo en efectivo con plata en la caja para uno solo: se paga uno, el otro no mueve nada y el efectivo nunca queda negativo")]
    public async Task DosSaldos_ElMismoEfectivo_SoloUnoSePaga()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            // Hoy lo devuelto vale $ 150 y lo que se lleva $ 100: cada uno devuelve $ 50. La caja solo tiene esos $ 50.
            var aperturaId = await NuevaAperturaAsync(fondo: 50m);
            var x = await SembrarCambioAsync(devueltoHoy: 150m, seLlevaHoy: 100m, aperturaId, conIngreso: false);
            var y = await SembrarCambioAsync(devueltoHoy: 150m, seLlevaHoy: 100m, aperturaId, conIngreso: false);

            var (a, b, espero) = await ConLaCajaTomadaAsync(orden,
                s => CompletarAsync(s, x, -5_000, SaldoDeCambio.Reembolso), s => CompletarAsync(s, y, -5_000, SaldoDeCambio.Reembolso));

            Assert.DoesNotContain("TÉCNICO", a + b);
            Assert.True(espero, "La segunda no esperó a la que ya tenía tomada la caja.");
            Assert.Single(new[] { a, b }, r => r == Ok);
            if (orden != Orden.ALaVez)
                Assert.Equal(Ok, orden == Orden.PrimeroA ? a : b);
            Assert.Contains("Efectivo insuficiente", a == Ok ? b : a);
            var (pagado, rechazado) = a == Ok ? (x, y) : (y, x);
            Assert.Equal(new Foto(EstadoDevolucion.Completada, 0, 0m, 1, 50m, 0, 1, 9m, 11m, 1), await FotoAsync(pagado));
            // La rechazada vuelve atrás entera: sigue aprobada, sin salida ni reingreso de stock y sin constancia.
            Assert.Equal(new Foto(EstadoDevolucion.Aprobada, 0, 0m, 0, 0m, 0, 0, 10m, 10m, 0), await FotoAsync(rechazado));
            Assert.Equal(0m, await EfectivoAsync(aperturaId));
        }
    }

    /// <summary>
    /// Sin «a la vez»: si el cambio de precio lee el producto y otra operación le mueve el stock antes de que lo guarde, el cambio de precio falla
    /// con un error técnico de concurrencia (pasa igual con una venta; es de PrecioService, fuera de este alcance). Acá se prueban los dos órdenes
    /// que deciden el desenlace del cambio.
    /// </summary>
    [SqlServerConcFact(DisplayName = "[VTA-04] cambia el precio de lo que se lleva mientras se completa el cambio: se cobra la diferencia que se vio o se rechaza sin mover nada, y con el precio nuevo se pide confirmar de nuevo")]
    public async Task CambiaElPrecio_MientrasSeCompleta()
    {
        foreach (var orden in new[] { Orden.PrimeroA, Orden.PrimeroB })
        {
            var c = await SembrarCambioAsync(devueltoHoy: 100m, seLlevaHoy: 150m);

            // El cambio ya validó la diferencia de $ 50 y se detiene al sacar del stock lo que se lleva; el cambio de precio, antes de leer el producto.
            var (completar, precio) = await EnCarreraAsync(orden,
                Escribe("UPDATE [Productos]"), s => CompletarAsync(s, c, 5_000, medio: TipoPago.Efectivo),
                Escribe("FROM [Productos]"), s => SubirDiezPorCientoAsync(s, c.SeLlevaId));

            Assert.DoesNotContain("TÉCNICO", completar + precio);
            Assert.Equal(Ok, precio);
            Assert.Equal(165m, await ConContextoAsync(ctx => ctx.Productos.Where(p => p.Id == c.SeLlevaId).Select(p => p.PrecioVenta).SingleAsync()));
            if (orden == Orden.PrimeroA)
            {
                // Se completó antes del cambio de precio: se cobró la diferencia que se vio.
                Assert.Equal(Ok, completar);
                Assert.Equal(new Foto(EstadoDevolucion.Completada, 1, 50m, 0, 0m, 0, 1, 9m, 11m, 1), await FotoAsync(c));
                continue;
            }

            // El precio cambió entre la validación y la salida de stock: el cambio se rechaza entero.
            Assert.Contains("fue modificado por otro usuario", completar);
            var nada = new Foto(EstadoDevolucion.Aprobada, 0, 0m, 0, 0m, 0, 0, 10m, 10m, 0);
            Assert.Equal(nada, await FotoAsync(c));
            // Al reintentar con la diferencia que se había visto, se pide revisarla; con la nueva ($ 65), se cobra esa.
            Assert.Equal("El precio cambió: revisá la diferencia y confirmá de nuevo.",
                await EjecutarAsync(s => CompletarAsync(s, c, 5_000, medio: TipoPago.Efectivo), null));
            Assert.Equal(nada, await FotoAsync(c));
            Assert.Equal(Ok, await EjecutarAsync(s => CompletarAsync(s, c, 6_500, medio: TipoPago.Efectivo), null));
            Assert.Equal(new Foto(EstadoDevolucion.Completada, 1, 65m, 0, 0m, 0, 1, 9m, 11m, 1), await FotoAsync(c));
        }
    }

    // ------------------------------------------------------------------ carreras

    /// <summary>
    /// Las dos operaciones se detienen antes de su compuerta (las dos ya leyeron, ninguna retiene un lock que la otra necesite) y se liberan en un
    /// orden fijo o a la vez. A diferencia de CarrerasResidualesSqlServerTests, la primera que se libera puede ser rechazada: lo decide la prueba.
    /// </summary>
    private async Task<(string A, string B)> EnCarreraAsync(
        Orden orden, Func<string, bool> paraA, Func<IServiceProvider, Task<string>> a, Func<string, bool> paraB, Func<IServiceProvider, Task<string>> b)
    {
        var (pa, pb) = (new GatePlan("A", paraA), new GatePlan("B", paraB));
        var (ta, tb) = (EjecutarAsync(a, pa), EjecutarAsync(b, pb));
        try
        {
            await LlegarAsync(pa, ta);
            await LlegarAsync(pb, tb);
            Assert.False(ta.IsCompleted || tb.IsCompleted, "Una operación terminó antes de que la otra llegara a su compuerta.");
            if (orden != Orden.ALaVez)
            {
                var (plan, tarea) = orden == Orden.PrimeroA ? (pa, ta) : (pb, tb);
                plan.Release.TrySetResult();
                await tarea.WaitAsync(Espera);
            }
        }
        finally
        {
            pa.Release.TrySetResult();
            pb.Release.TrySetResult();
        }
        var r = (await ta.WaitAsync(Espera), await tb.WaitAsync(Espera));
        output.WriteLine($"{orden} — A: {r.Item1} | B: {r.Item2}");
        return r;
    }

    /// <summary>
    /// La primera se detiene con la caja ya tomada, justo antes de asentar su egreso; recién entonces se lanza la otra, que tiene que esperarla.
    /// «A la vez»: las dos sin compuerta. Devuelve los resultados de A y B y si la segunda esperó.
    /// </summary>
    private async Task<(string A, string B, bool Espero)> ConLaCajaTomadaAsync(
        Orden orden, Func<IServiceProvider, Task<string>> a, Func<IServiceProvider, Task<string>> b)
    {
        if (orden == Orden.ALaVez)
        {
            var (ta, tb) = (EjecutarAsync(a, null), EjecutarAsync(b, null));
            var juntas = (await ta.WaitAsync(Espera), await tb.WaitAsync(Espera));
            output.WriteLine($"{orden} — A: {juntas.Item1} | B: {juntas.Item2}");
            return (juntas.Item1, juntas.Item2, true);
        }

        var plan = new GatePlan("con la caja tomada", Escribe("INSERT INTO [MovimientosCaja]"));
        var (primera, segunda) = orden == Orden.PrimeroA ? (a, b) : (b, a);
        var tp = EjecutarAsync(primera, plan);
        Task<string>? ts = null;
        bool espero;
        try
        {
            await LlegarAsync(plan, tp);
            ts = EjecutarAsync(segunda, null);
            espero = await Task.WhenAny(ts, Task.Delay(TimeSpan.FromSeconds(7))) != ts;
        }
        finally
        {
            plan.Release.TrySetResult();
        }
        var (rp, rs) = (await tp.WaitAsync(Espera), await ts!.WaitAsync(Espera));
        output.WriteLine($"{orden} — primera: {rp} | segunda: {rs} | la segunda esperó: {espero}");
        return orden == Orden.PrimeroA ? (rp, rs, espero) : (rs, rp, espero);
    }

    private static async Task LlegarAsync(GatePlan plan, Task<string> operacion)
    {
        if (await Task.WhenAny(plan.Reached.Task, operacion).WaitAsync(Espera) != plan.Reached.Task)
            Assert.Fail($"«{plan.Nombre}» no llegó a su compuerta ({await operacion}). Comandos:\n" + string.Join("\n", plan.Trace));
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

    private static async Task<string> CompletarAsync(IServiceProvider s, Cambio c, long vistaCentavos, SaldoDeCambio? saldo = null, TipoPago? medio = null)
    {
        var rowVersion = await s.GetRequiredService<AppDbContext>().Devoluciones
            .Where(d => d.Id == c.DevolucionId).Select(d => d.RowVersion).SingleAsync();
        await s.GetRequiredService<IDevolucionService>().CompletarDevolucionAsync(c.DevolucionId, rowVersion,
            [new CambioEntregaRenglon { Codigo = c.SeLlevaCodigo, Cantidad = 1 }],
            new CambioDiferenciaEleccion { VistaCentavos = vistaCentavos, Saldo = saldo, Medio = medio });
        return Ok;
    }

    private static async Task<string> CancelarAsync(IServiceProvider s, int ventaId) =>
        await s.GetRequiredService<IVentaService>().CancelarVentaAsync(ventaId, "QA VTA-02") ? Ok : "no encontrada";

    private static async Task<string> SubirDiezPorCientoAsync(IServiceProvider s, int productoId)
    {
        var r = await s.GetRequiredService<IPrecioService>().AplicarCambioPrecioDirectoAsync(new AplicarCambioPrecioDirectoViewModel
        {
            Alcance = "seleccionados", ProductoIdsText = productoId.ToString(), ValorPorcentaje = 10m, TipoCambio = "porcentaje", Motivo = "QA VTA-04"
        });
        return r.Exitoso ? Ok : "RECHAZADO: " + r.Mensaje;
    }

    // ------------------------------------------------------------------ fotos

    /// <summary>Estado del cambio: cobro de la diferencia, saldo devuelto en efectivo, notas de crédito, salidas de stock, stock y constancia.</summary>
    private sealed record Foto(
        EstadoDevolucion Estado, int Cobros, decimal Cobrado, int Egresos, decimal Devuelto, int Notas, int Salidas,
        decimal StockSeLleva, decimal StockDevuelto, int Constancias);

    private Task<Foto> FotoAsync(Cambio c) => ConContextoAsync(async ctx =>
    {
        var movimientos = await ctx.MovimientosCaja.AsNoTracking()
            .Where(m => m.ReferenciaId == c.DevolucionId && !m.IsDeleted
                && (m.Concepto == ConceptoMovimientoCaja.CobroCambioProducto || m.Concepto == ConceptoMovimientoCaja.DevolucionCliente))
            .ToListAsync();
        var cobros = movimientos.Where(m => m.Concepto == ConceptoMovimientoCaja.CobroCambioProducto).ToList();
        var egresos = movimientos.Where(m => m.Concepto == ConceptoMovimientoCaja.DevolucionCliente).ToList();
        Task<decimal> Stock(int id) => ctx.Productos.AsNoTracking().Where(p => p.Id == id).Select(p => p.StockActual).SingleAsync();
        return new Foto(
            await ctx.Devoluciones.AsNoTracking().Where(d => d.Id == c.DevolucionId).Select(d => d.Estado).SingleAsync(),
            cobros.Count, cobros.Sum(m => m.Monto), egresos.Count, egresos.Sum(m => m.Monto),
            await ctx.NotasCredito.CountAsync(n => n.DevolucionId == c.DevolucionId),
            await ctx.MovimientosStock.CountAsync(m => m.Referencia == c.Numero && m.Tipo == TipoMovimiento.Salida),
            await Stock(c.SeLlevaId), await Stock(c.DevueltoId),
            await ctx.SeguridadEventosAuditoria.CountAsync(e =>
                e.Modulo == "Devoluciones" && e.Accion == "CompletarCambio" && e.Entidad == "Devolucion:" + c.DevolucionId));
    });

    /// <summary>Efectivo esperado de la caja: el inicial más los ingresos en efectivo menos los egresos en efectivo.</summary>
    private Task<decimal> EfectivoAsync(int aperturaId) => ConContextoAsync(async ctx =>
    {
        var inicial = await ctx.AperturasCaja.AsNoTracking().Where(a => a.Id == aperturaId).Select(a => a.MontoInicial).SingleAsync();
        var efectivo = await ctx.MovimientosCaja.AsNoTracking()
            .Where(m => m.AperturaCajaId == aperturaId && !m.IsDeleted && m.TipoPago == TipoPago.Efectivo)
            .Select(m => new { m.Tipo, m.Monto })
            .ToListAsync();
        return inicial + efectivo.Where(m => m.Tipo == TipoMovimientoCaja.Ingreso).Sum(m => m.Monto)
            - efectivo.Where(m => m.Tipo == TipoMovimientoCaja.Egreso).Sum(m => m.Monto);
    });

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = fx.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    // ------------------------------------------------------------------ datos

    private sealed record Cambio(int DevolucionId, string Numero, int VentaId, int DevueltoId, int SeLlevaId, string SeLlevaCodigo);

    /// <summary>Caja propia de la prueba (la más reciente del usuario es la que usa el cambio); <paramref name="fondo"/> en efectivo.</summary>
    private Task<int> NuevaAperturaAsync(decimal fondo = 0m) => ConContextoAsync(async ctx =>
    {
        var aperturaId = await ConcSeed.SembrarAperturaAsync(ctx);
        if (fondo > 0m)
        {
            ctx.MovimientosCaja.Add(new MovimientoCaja
            {
                AperturaCajaId = aperturaId, Tipo = TipoMovimientoCaja.Ingreso, Concepto = ConceptoMovimientoCaja.AjusteCaja,
                EstadoAcreditacion = EstadoAcreditacionMovimientoCaja.NoAplica, TipoPago = TipoPago.Efectivo, Monto = fondo,
                Descripcion = "Fondo QA", Usuario = ConcCurrentUser.Usuario, FechaMovimiento = DateTime.UtcNow
            });
            await ctx.SaveChangesAsync();
        }
        return aperturaId;
    });

    /// <summary>
    /// Venta de contado confirmada de una unidad (pagada a lo que hoy vale lo devuelto) y su cambio por otro producto, aprobado con los servicios
    /// reales. Los dos productos tienen 10 en stock y el precio de hoy indicado.
    /// </summary>
    private async Task<Cambio> SembrarCambioAsync(decimal devueltoHoy, decimal seLlevaHoy, int? aperturaId = null, bool conIngreso = true)
    {
        var apertura = aperturaId ?? await NuevaAperturaAsync();
        var (ventaId, devueltoId, seLlevaId, seLlevaCodigo, clienteId) = await ConContextoAsync(async ctx =>
        {
            var s = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
            var cliente = new Cliente
            {
                Nombre = "Cambio", Apellido = "QA" + s, TipoDocumento = "DNI", NumeroDocumento = s, Email = $"{s}@t.com", Activo = true,
                Telefono = "0", Domicilio = "QA 1"
            };
            var (categoria, marca) = (new Categoria { Codigo = s, Nombre = "C" + s, Activo = true }, new Marca { Codigo = s, Nombre = "M" + s, Activo = true });
            ctx.AddRange(cliente, categoria, marca);
            await ctx.SaveChangesAsync();
            Producto Producto(string codigo, decimal precio) => new()
            {
                Codigo = codigo, Nombre = "P" + codigo, CategoriaId = categoria.Id, MarcaId = marca.Id, PrecioCompra = 10m, PrecioVenta = precio,
                PorcentajeIVA = 21m, StockActual = 10m, Activo = true
            };
            var (devuelto, seLleva) = (Producto("D" + s, devueltoHoy), Producto("L" + s, seLlevaHoy));
            ctx.Productos.AddRange(devuelto, seLleva);
            await ctx.SaveChangesAsync();
            var venta = new Venta
            {
                Numero = "VCD" + s, ClienteId = cliente.Id, Estado = EstadoVenta.Confirmada, TipoPago = TipoPago.Efectivo, FechaVenta = DateTime.UtcNow,
                AperturaCajaId = apertura, Subtotal = devueltoHoy, Total = devueltoHoy,
                Detalles = new List<VentaDetalle>
                {
                    new()
                    {
                        ProductoId = devuelto.Id, Cantidad = 1, PrecioUnitario = devueltoHoy, Subtotal = devueltoHoy, CostoUnitarioAlMomento = 10m,
                        CostoTotalAlMomento = 10m
                    }
                }
            };
            ctx.Ventas.Add(venta);
            await ctx.SaveChangesAsync();
            if (conIngreso)
            {
                ctx.MovimientosCaja.Add(new MovimientoCaja
                {
                    AperturaCajaId = apertura, Tipo = TipoMovimientoCaja.Ingreso, Concepto = ConceptoMovimientoCaja.VentaEfectivo,
                    EstadoAcreditacion = EstadoAcreditacionMovimientoCaja.Acreditado, TipoPago = TipoPago.Efectivo, Monto = devueltoHoy,
                    Descripcion = "Venta " + venta.Numero, Referencia = venta.Numero, VentaId = venta.Id, Usuario = ConcCurrentUser.Usuario,
                    FechaMovimiento = DateTime.UtcNow
                });
                await ctx.SaveChangesAsync();
            }
            return (venta.Id, devuelto.Id, seLleva.Id, seLleva.Codigo, cliente.Id);
        });

        using var scope = fx.Services.CreateScope();
        var devoluciones = scope.ServiceProvider.GetRequiredService<IDevolucionService>();
        var creada = await devoluciones.CrearDevolucionAsync(
            new Devolucion
            {
                VentaId = ventaId, ClienteId = clienteId, Motivo = MotivoDevolucion.DefectoFabrica, Descripcion = "QA VTA",
                TipoResolucion = TipoResolucionDevolucion.CambioOtroProducto
            },
            [new DevolucionDetalle { ProductoId = devueltoId, Cantidad = 1, AccionRecomendada = AccionProducto.ReintegrarStock }]);
        var aprobada = await devoluciones.AprobarDevolucionAsync(creada.Id, ConcCurrentUser.Usuario, creada.RowVersion);
        Assert.Equal((EstadoDevolucion.Aprobada, devueltoHoy), (aprobada.Estado, aprobada.TotalDevolucion));
        return new Cambio(aprobada.Id, aprobada.NumeroDevolucion, ventaId, devueltoId, seLlevaId, seLlevaCodigo);
    }
}
