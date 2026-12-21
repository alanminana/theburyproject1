using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// A7 contra SQL Server real (servicios reales): un lote de tres cotizaciones emitidas y expiradas vence mientras otra operación toma una
// de ellas (la convierte, la cancela o la vence otra corrida). Decisión del propietario (2026-12-15): cada cotización vence por
// separado; la que choca se saltea, queda pendiente con su motivo y entra en la corrida siguiente; las demás vencen igual. Nunca queda una
// cotización convertida (o cancelada) y vencida a la vez: lo impide la versión de la fila, la misma protección de antes.
// Las DOS operaciones se detienen después de leer y antes de su primera escritura; después se liberan en un orden fijo o a la vez.
// Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL («qa_fin_conc*»).
// ---------------------------------------------------------------------------------------------

public sealed class VencimientoCotizacionesLoteSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_venc";
}

public class VencimientoCotizacionesLoteSqlServerTests(VencimientoCotizacionesLoteSqlHostFixture fx, ITestOutputHelper output)
    : IClassFixture<VencimientoCotizacionesLoteSqlHostFixture>
{
    private const decimal Precio = 10_000m;
    private const string Ok = "OK";

    private enum Orden { PrimeroA, PrimeroB, ALaVez }

    private static Func<string, bool> Escribe(params string[] comandos) => sql => comandos.Any(c => sql.Contains(c, StringComparison.Ordinal));

    /// <summary>Primera escritura del lote (y de la cancelación): el UPDATE de una cotización.</summary>
    private static readonly Func<string, bool> EscribeCotizacion = Escribe("UPDATE [Cotizaciones]");

    [SqlServerConcFact(DisplayName = "[VENC-01] lote de tres expiradas mientras se convierte una: las otras dos vencen igual y la convertida nunca queda vencida")]
    public async Task LoteDeTres_UnaSeConvierte_LasDemasVencenIgual()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var vencimiento = DateTime.UtcNow.AddHours(1); // todavía convertible; el lote corre con su día ya terminado en Argentina
            var (primera, disputada, ultima) = await SembrarLoteAsync(vencimiento);

            CotizacionVencimientoResultado? lote = null;
            var (conversion, vencer) = await EnCarreraAsync(orden,
                Escribe("INSERT INTO [Ventas]", "UPDATE [Cotizaciones]"), s => ConvertirAsync(s, disputada),
                EscribeCotizacion, async s => Resumir(lote = await VencerAsync(s, vencimiento.AddDays(2))));

            Assert.Single(new[] { conversion, vencer }, r => r == Ok);
            Assert.DoesNotContain("TÉCNICO", conversion + vencer);
            var convertida = conversion == Ok;
            Assert.Equal(convertida ? (EstadoCotizacion.ConvertidaAVenta, 1) : (EstadoCotizacion.Vencida, 0), await FotoAsync(disputada));
            Assert.Equal((EstadoCotizacion.Vencida, 0), await FotoAsync(primera));
            Assert.Equal((EstadoCotizacion.Vencida, 0), await FotoAsync(ultima));
            AssertLote(lote!, vencidas: convertida ? [primera, ultima] : [primera, disputada, ultima], pendientes: convertida ? [disputada] : []);

            // La corrida siguiente no vence a la convertida; la conversión que perdió explica que está vencida.
            if (convertida)
                AssertLote(await VencerFueraDeCarreraAsync(vencimiento.AddDays(2)), vencidas: [], pendientes: []);
            else
                Assert.Contains("vencida", await EjecutarAsync(s => ConvertirAsync(s, disputada), null));
            Assert.Equal(convertida ? (EstadoCotizacion.ConvertidaAVenta, 1) : (EstadoCotizacion.Vencida, 0), await FotoAsync(disputada));
        }
    }

    [SqlServerConcFact(DisplayName = "[VENC-02] lote de tres expiradas mientras se cancela una: las otras dos vencen igual y la cancelada conserva su motivo")]
    public async Task LoteDeTres_UnaSeCancela_LasDemasVencenIgual()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var vencimiento = DateTime.UtcNow.AddHours(1);
            var (primera, disputada, ultima) = await SembrarLoteAsync(vencimiento);

            CotizacionVencimientoResultado? lote = null;
            var (cancelacion, vencer) = await EnCarreraAsync(orden,
                EscribeCotizacion, s => CancelarAsync(s, disputada),
                EscribeCotizacion, async s => Resumir(lote = await VencerAsync(s, vencimiento.AddDays(2))));

            Assert.Single(new[] { cancelacion, vencer }, r => r == Ok);
            Assert.DoesNotContain("TÉCNICO", cancelacion + vencer);
            var cancelada = cancelacion == Ok;
            var final = await ConContextoAsync(c => c.Cotizaciones.AsNoTracking().SingleAsync(x => x.Id == disputada));
            Assert.Equal(cancelada ? (EstadoCotizacion.Cancelada, "El cliente desistió") : (EstadoCotizacion.Vencida, (string?)null),
                (final.Estado, final.MotivoCancelacion));
            Assert.Equal((EstadoCotizacion.Vencida, 0), await FotoAsync(primera));
            Assert.Equal((EstadoCotizacion.Vencida, 0), await FotoAsync(ultima));
            AssertLote(lote!, vencidas: cancelada ? [primera, ultima] : [primera, disputada, ultima], pendientes: cancelada ? [disputada] : []);
        }
    }

    [SqlServerConcFact(DisplayName = "[VENC-03] dos corridas de vencimiento a la vez: cada cotización vence una sola vez y la que perdió lo informa sin error técnico")]
    public async Task DosCorridasALaVez_CadaCotizacionVenceUnaSolaVez()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            var vencimiento = DateTime.UtcNow.AddHours(1);
            var (primera, segunda, tercera) = await SembrarLoteAsync(vencimiento);
            int[] todas = [primera, segunda, tercera];

            CotizacionVencimientoResultado? manual = null, nocturna = null;
            var (a, b) = await EnCarreraAsync(orden,
                EscribeCotizacion, async s => Resumir(manual = await VencerAsync(s, vencimiento.AddDays(2))),
                EscribeCotizacion, async s => Resumir(nocturna = await VencerAsync(s, vencimiento.AddDays(2))));

            Assert.DoesNotContain("TÉCNICO", a + b);
            foreach (var id in todas)
                Assert.Equal((EstadoCotizacion.Vencida, 0), await FotoAsync(id));
            // Cada una la venció exactamente una de las dos corridas; para la otra quedó pendiente.
            Assert.Empty(manual!.CotizacionesVencidasIds.Intersect(nocturna!.CotizacionesVencidasIds));
            Assert.Equal(todas, manual.CotizacionesVencidasIds.Concat(nocturna.CotizacionesVencidasIds).Order());
            AssertLote(manual, vencidas: [.. manual.CotizacionesVencidasIds], pendientes: [.. todas.Except(manual.CotizacionesVencidasIds)]);
            AssertLote(nocturna, vencidas: [.. nocturna.CotizacionesVencidasIds], pendientes: [.. todas.Except(nocturna.CotizacionesVencidasIds)]);
            if (orden != Orden.ALaVez)
                Assert.Equal(3, (orden == Orden.PrimeroA ? nocturna : manual).CantidadPendientes); // la que esperó chocó con las tres
        }
    }

    // ------------------------------------------------------------------ comprobaciones

    private static void AssertLote(CotizacionVencimientoResultado r, int[] vencidas, int[] pendientes)
    {
        Assert.Equal(vencidas.Order(), r.CotizacionesVencidasIds.Order());
        Assert.Equal(pendientes.Order(), r.Pendientes.Select(p => p.CotizacionId).Order());
        Assert.Equal((vencidas.Length, pendientes.Length, vencidas.Length + pendientes.Length),
            (r.CantidadVencidas, r.CantidadPendientes, r.CantidadEvaluadas));
        Assert.Equal(pendientes.Length == 0, r.Exitoso);
        if (pendientes.Length > 0)
        {
            Assert.All(r.Pendientes, p => Assert.Contains("mientras se vencía", p.Motivo));
            Assert.Contains("próxima corrida", Assert.Single(r.Errores));
        }
        else
            Assert.Empty(r.Errores);
        Assert.DoesNotContain("Exception", string.Join(" ", r.Errores.Concat(r.Pendientes.Select(p => p.Motivo))));
    }

    private static string Resumir(CotizacionVencimientoResultado r) =>
        r.Exitoso ? Ok : string.Join(" | ", r.Errores.Concat(r.Pendientes.Select(p => $"{p.Numero}: {p.Motivo}")));

    // ------------------------------------------------------------------ carrera

    private async Task<(string A, string B)> EnCarreraAsync(
        Orden orden, Func<string, bool> escribeA, Func<IServiceProvider, Task<string>> a, Func<string, bool> escribeB, Func<IServiceProvider, Task<string>> b)
    {
        var (pa, pb) = (new GatePlan("A", escribeA), new GatePlan("B", escribeB));
        var (ta, tb) = (EjecutarAsync(a, pa), EjecutarAsync(b, pb));
        try
        {
            // Las dos quedan detenidas a la vez: cada una ya leyó el estado previo y ninguna escribió. Así el choque ocurre siempre.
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

    private static async Task<string> ConvertirAsync(IServiceProvider s, int cotizacionId)
    {
        var r = await s.GetRequiredService<ICotizacionConversionService>().ConvertirAVentaAsync(
            cotizacionId, new CotizacionConversionRequest { UsarPrecioCotizado = true, ConfirmarAdvertencias = true }, ConcCurrentUser.Usuario);
        return r.Exitoso ? Ok : string.Join(" | ", r.Errores);
    }

    private static async Task<string> CancelarAsync(IServiceProvider s, int cotizacionId)
    {
        var r = await s.GetRequiredService<ICotizacionService>().CancelarAsync(
            cotizacionId, new CotizacionCancelacionRequest { Motivo = "El cliente desistió" }, ConcCurrentUser.Usuario);
        return r.Exitoso ? Ok : string.Join(" | ", r.Errores);
    }

    private static Task<CotizacionVencimientoResultado> VencerAsync(IServiceProvider s, DateTime referencia) =>
        s.GetRequiredService<ICotizacionService>().VencerEmitidasAsync(referencia, "proceso nocturno");

    private async Task<CotizacionVencimientoResultado> VencerFueraDeCarreraAsync(DateTime referencia)
    {
        using var scope = fx.Services.CreateScope();
        return await VencerAsync(scope.ServiceProvider, referencia);
    }

    // ------------------------------------------------------------------ datos

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = fx.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<(EstadoCotizacion, int)> FotoAsync(int id) => ConContextoAsync(async c =>
        (await c.Cotizaciones.Where(x => x.Id == id).Select(x => x.Estado).SingleAsync(), await c.Ventas.CountAsync(v => v.CotizacionOrigenId == id)));

    /// <summary>
    /// Tres emitidas con el mismo vencimiento, en orden de id: la del medio es la que se disputa. Antes da de baja las emitidas que haya
    /// dejado una vuelta anterior que falló, para que el lote evalúe solo estas tres (el catálogo es propio y descartable).
    /// </summary>
    private async Task<(int, int, int)> SembrarLoteAsync(DateTime vencimiento)
    {
        await ConContextoAsync(c => c.Database.ExecuteSqlAsync(
            $"UPDATE [Cotizaciones] SET [IsDeleted] = 1 WHERE [Estado] = {(int)EstadoCotizacion.Emitida} AND [IsDeleted] = 0"));
        return (await SembrarCotizacionAsync(vencimiento), await SembrarCotizacionAsync(vencimiento), await SembrarCotizacionAsync(vencimiento));
    }

    private Task<int> SembrarCotizacionAsync(DateTime vencimiento) => ConContextoAsync(async c =>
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
            TipoDocumento = "DNI", NumeroDocumento = sufijo, Nombre = "Vencimiento", Apellido = "QA" + sufijo, Telefono = "0000000000",
            Domicilio = "QA 123", PuntajeCliente = 5, NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
        };
        var producto = new Producto
        {
            Codigo = sufijo, Nombre = "Prod-" + sufijo, PrecioCompra = 10m, PrecioVenta = Precio, PorcentajeIVA = 21m, StockActual = 10m, Activo = true,
            Categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true },
            Marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true }
        };
        var cotizacion = new Cotizacion
        {
            Numero = "COT-VENC-" + sufijo, Fecha = DateTime.UtcNow, FechaVencimiento = vencimiento, Estado = EstadoCotizacion.Emitida,
            Cliente = cliente, Subtotal = Precio, TotalBase = Precio, MedioPagoSeleccionado = CotizacionMedioPagoTipo.Efectivo,
            Detalles =
            {
                new CotizacionDetalle
                {
                    Producto = producto, CodigoProductoSnapshot = "VENC", NombreProductoSnapshot = "VENC",
                    Cantidad = 1, PrecioUnitarioSnapshot = Precio, Subtotal = Precio
                }
            }
        };
        c.Cotizaciones.Add(cotizacion);
        await c.SaveChangesAsync();
        return cotizacion.Id;
    });
}
