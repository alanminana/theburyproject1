using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

/// <summary>
/// P10: una orden de Mercado Libre se liquida una sola vez y su stock vuelve una sola vez, aunque dos personas lo hagan en el mismo instante, por la misma
/// pantalla o una por la devolución y otra por el reclamo. El ingreso (o el reingreso) y la orden se confirman juntos: si algo falla no queda la mitad.
/// </summary>
public partial class BajaProveedorYOrdenMlSqlServerTests
{
    private const decimal Neto = 987.65m;
    private const string YaLiquidada = "La orden ya tiene una liquidación registrada.";
    private const string YaReingresado = "El stock de esta devolución ya fue reingresado.";
    private const string ReclamoResuelto = "El reclamo/devolucion ya fue resuelto.";
    private const string OrdenModificada = "La orden fue modificada por otro usuario. Recargá la página y volvé a intentar.";
    private const string VentaCancelada = "La venta de esta orden está cancelada: su stock ya fue reingresado.";

    [SqlServerConcFact(DisplayName = "[CAR-24] dos liquidaciones simultáneas de la misma orden de Mercado Libre: un solo ingreso en caja, por el importe exacto")]
    public Task LiquidacionSimultanea() => LiquidacionSimultaneaAsync(EscrituraDeOrdenMl);

    [SqlServerConcFact(DisplayName = "[CAR-25] dos liquidaciones simultáneas, con la primera escrita y sin confirmar: un solo ingreso en caja, por el importe exacto")]
    public Task LiquidacionSimultanea_PrimeraPorConfirmar() => LiquidacionSimultaneaAsync(Commit);

    [SqlServerConcFact(DisplayName = "[CAR-26] dos devoluciones simultáneas de la misma orden de Mercado Libre: el stock vuelve una sola vez")]
    public Task DevolucionSimultanea() => DevolucionSimultaneaAsync(EscrituraDeOrdenMl);

    [SqlServerConcFact(DisplayName = "[CAR-27] dos devoluciones simultáneas, con la primera escrita y sin confirmar: el stock vuelve una sola vez")]
    public Task DevolucionSimultanea_PrimeraPorConfirmar() => DevolucionSimultaneaAsync(Commit);

    [SqlServerConcFact(DisplayName = "[CAR-28] la devolución y el reclamo de la misma orden reingresan el stock a la vez, gana la devolución: el stock vuelve una sola vez")]
    public Task DevolucionYReclamoSimultaneos_GanaLaDevolucion() => DevolucionYReclamoAsync(ganaLaDevolucion: true);

    [SqlServerConcFact(DisplayName = "[CAR-29] la devolución y el reclamo de la misma orden reingresan el stock a la vez, gana el reclamo: el stock vuelve una sola vez")]
    public Task DevolucionYReclamoSimultaneos_GanaElReclamo() => DevolucionYReclamoAsync(ganaLaDevolucion: false);

    [SqlServerConcFact(DisplayName = "[CAR-30] el mismo reclamo resuelto dos veces a la vez con reingreso: el stock vuelve una sola vez")]
    public Task ReclamoSimultaneo() => ReclamosSimultaneosAsync(elMismo: true);

    [SqlServerConcFact(DisplayName = "[CAR-31] dos reclamos distintos de la misma orden resueltos a la vez con reingreso: el stock vuelve una sola vez")]
    public Task ReclamosDistintosSimultaneos() => ReclamosSimultaneosAsync(elMismo: false);

    [SqlServerConcFact(DisplayName = "[CAR-32] la liquidación falla después de escribir el ingreso: no queda nada, y el reintento deja un solo ingreso")]
    public async Task LiquidacionInterrumpida()
    {
        var (ordenId, _) = await SembrarOrdenMlVendidaAsync();

        Assert.Contains("Falla inyectada", await InterrumpidaAsync(s => LiquidarAsync(s, ordenId)));

        Assert.Equal((MercadoLibreOrderEstadoInterno.VentaCreada, null, false, 0, 0m, 0), await FotoLiquidacionAsync(ordenId));
        Assert.Equal("OK", await EjecutarAsync(s => LiquidarAsync(s, ordenId)));
        await AsegurarUnaLiquidacionAsync(ordenId);
    }

    [SqlServerConcFact(DisplayName = "[CAR-33] la devolución falla después de sumar el stock: no queda nada, y el reintento suma una sola vez")]
    public Task DevolucionInterrumpida() => ReingresoInterrumpidoAsync(porDevolucion: true);

    [SqlServerConcFact(DisplayName = "[CAR-34] el reclamo falla después de sumar el stock: no queda nada, y el reintento suma una sola vez")]
    public Task ReclamoInterrumpido() => ReingresoInterrumpidoAsync(porDevolucion: false);

    [SqlServerConcFact(DisplayName = "[CAR-35] liquidación y devolución simultáneas de la misma orden: ninguna pisa a la otra y, repetida la que perdió, cada una queda una vez")]
    public async Task LiquidacionYDevolucionSimultaneas()
    {
        var (ordenId, productoId) = await SembrarOrdenMlVendidaAsync();

        var r = await EnCarreraAsync(Commit, s => LiquidarAsync(s, ordenId), s => DevolverAsync(s, ordenId));

        // Con RCSI 0 la devolución espera ya al leer la orden y termina bien; con RCSI 1 leyó antes y pierde entera, sin sumar stock.
        Assert.Equal("OK", r.Primera);
        Assert.Contains(r.Segunda, new[] { "OK", OrdenModificada });
        if (r.Segunda != "OK")
        {
            Assert.Equal((MercadoLibreDevolucionEstado.Ninguna, 9m, 0, 0), await FotoDevolucionAsync(ordenId, productoId));
            Assert.Equal("OK", await EjecutarAsync(s => DevolverAsync(s, ordenId)));
        }
        await AsegurarUnaLiquidacionAsync(ordenId);
        await AsegurarUnReingresoAsync(ordenId, productoId);
    }

    [SqlServerConcFact(DisplayName = "[CAR-36] se cancela la venta de una orden mientras se reingresa su stock por la devolución: el stock vuelve una sola vez")]
    public Task CancelacionDeVentaYDevolucionSimultaneas() => CancelacionYReingresoAsync(porDevolucion: true);

    [SqlServerConcFact(DisplayName = "[CAR-37] se cancela la venta de una orden mientras se reingresa su stock por un reclamo: el stock vuelve una sola vez")]
    public Task CancelacionDeVentaYReclamoSimultaneos() => CancelacionYReingresoAsync(porDevolucion: false);

    [SqlServerConcFact(DisplayName = "[CAR-38] se reingresa el stock por la devolución mientras se cancela la venta: la venta se cancela y el stock vuelve una sola vez")]
    public Task DevolucionYCancelacionDeVentaSimultaneas() => ReingresoYCancelacionAsync(porDevolucion: true);

    [SqlServerConcFact(DisplayName = "[CAR-39] se reingresa el stock por un reclamo mientras se cancela la venta: la venta se cancela y el stock vuelve una sola vez")]
    public Task ReclamoYCancelacionDeVentaSimultaneos() => ReingresoYCancelacionAsync(porDevolucion: false);

    [SqlServerConcFact(DisplayName = "[CAR-40] dos cancelaciones simultáneas de una venta cuyo stock ya volvió desde Mercado Libre: se cancela una vez y el stock no cambia")]
    public async Task DosCancelacionesConElStockYaReingresado()
    {
        var (ordenId, productoId) = await SembrarOrdenMlVendidaAsync();
        var ventaId = await VentaDeAsync(ordenId);
        Assert.Equal("OK", await EjecutarAsync(s => DevolverAsync(s, ordenId)));

        var r = await EnCarreraAsync(Commit, s => CancelarAsync(s, ventaId), s => CancelarAsync(s, ventaId));

        Assert.Equal("OK", r.Primera);
        Assert.Contains("cancelada", r.Segunda);
        Assert.DoesNotContain("ERROR TÉCNICO", r.Segunda);
        await AsegurarCanceladaSinSumarAsync(ordenId, productoId, ventaId);
    }

    [SqlServerConcFact(DisplayName = "[CAR-41] la cancelación falla con el stock ya reingresado desde Mercado Libre: no queda nada, y el reintento cancela sin sumar")]
    public async Task CancelacionInterrumpidaConElStockYaReingresado()
    {
        var (ordenId, productoId) = await SembrarOrdenMlVendidaAsync();
        var ventaId = await VentaDeAsync(ordenId);
        Assert.Equal("OK", await EjecutarAsync(s => DevolverAsync(s, ordenId)));

        Assert.Contains("Falla inyectada", await EjecutarAsync(s => CancelarAsync(s, ventaId),
            new GatePlan("cancelación interrumpida", sql => sql.Contains("[MotivoCancelacion] =", StringComparison.Ordinal)) { FallarAlDisparar = true }));
        Assert.Equal(EstadoVenta.Confirmada, await EstadoDeVentaAsync(ventaId));
        await AsegurarUnReingresoAsync(ordenId, productoId);

        Assert.Equal("OK", await EjecutarAsync(s => CancelarAsync(s, ventaId)));
        await AsegurarCanceladaSinSumarAsync(ordenId, productoId, ventaId);
    }

    [SqlServerConcFact(DisplayName = "[CAR-42] se cancela la venta de una orden mientras se registra su liquidación: se esperan, sin interbloqueo")]
    public async Task LiquidacionYCancelacionDeVentaSimultaneas()
    {
        var (ordenId, productoId) = await SembrarOrdenMlVendidaAsync();
        var ventaId = await VentaDeAsync(ordenId);

        // La liquidación se detiene con el ingreso ya escrito y la orden sin tocar: ahí retiene la caja y todavía le falta la venta.
        var r = await EnCarreraAsync(EscrituraDeOrdenMl, s => LiquidarAsync(s, ordenId), s => CancelarAsync(s, ventaId));

        Assert.Equal(("OK", "OK"), (r.Primera, r.Segunda));
        await AsegurarUnaLiquidacionAsync(ordenId);
        Assert.Equal(EstadoVenta.Cancelada, await EstadoDeVentaAsync(ventaId));
        Assert.Equal((MercadoLibreDevolucionEstado.Ninguna, 10m, 1, 0), await FotoDevolucionAsync(ordenId, productoId));
    }

    [SqlServerConcFact(DisplayName = "[CAR-43] se registra la liquidación de una orden mientras se cancela su venta: se esperan, sin interbloqueo")]
    public async Task CancelacionDeVentaYLiquidacionSimultaneas()
    {
        var (ordenId, productoId) = await SembrarOrdenMlVendidaAsync();
        var ventaId = await VentaDeAsync(ordenId);

        // La cancelación se detiene con la venta bloqueada y antes de mirar la caja.
        var r = await EnCarreraAsync("INSERT INTO [MovimientosStock]", s => CancelarAsync(s, ventaId), s => LiquidarAsync(s, ordenId));

        Assert.Equal(("OK", "OK"), (r.Primera, r.Segunda));
        await AsegurarUnaLiquidacionAsync(ordenId);
        Assert.Equal(EstadoVenta.Cancelada, await EstadoDeVentaAsync(ventaId));
        Assert.Equal((MercadoLibreDevolucionEstado.Ninguna, 10m, 1, 0), await FotoDevolucionAsync(ordenId, productoId));
    }

    // ------------------------------------------------------------------ escenarios

    private async Task LiquidacionSimultaneaAsync(string compuerta)
    {
        var (ordenId, _) = await SembrarOrdenMlVendidaAsync();

        var r = await EnCarreraAsync(compuerta, s => LiquidarAsync(s, ordenId), s => LiquidarAsync(s, ordenId));

        Assert.Equal("OK", r.Primera);
        Assert.Contains(r.Segunda, new[] { YaLiquidada, OrdenModificada });
        await AsegurarUnaLiquidacionAsync(ordenId);
        Assert.Equal(YaLiquidada, await EjecutarAsync(s => LiquidarAsync(s, ordenId)));
        await AsegurarUnaLiquidacionAsync(ordenId);
    }

    private async Task DevolucionSimultaneaAsync(string compuerta)
    {
        var (ordenId, productoId) = await SembrarOrdenMlVendidaAsync();

        var r = await EnCarreraAsync(compuerta, s => DevolverAsync(s, ordenId), s => DevolverAsync(s, ordenId));

        await AsegurarUnSoloGanadorAsync(r.Primera, r.Segunda, ordenId, productoId);
        Assert.Equal(YaReingresado, await EjecutarAsync(s => DevolverAsync(s, ordenId)));
        await AsegurarUnReingresoAsync(ordenId, productoId);
    }

    private async Task DevolucionYReclamoAsync(bool ganaLaDevolucion)
    {
        var (ordenId, productoId) = await SembrarOrdenMlVendidaAsync();
        var reclamo = await SembrarReclamoAsync(ordenId);
        Func<IServiceProvider, Task<string>> devolucion = s => DevolverAsync(s, ordenId), porReclamo = s => ResolverAsync(s, reclamo);
        var (gana, pierde) = ganaLaDevolucion ? (devolucion, porReclamo) : (porReclamo, devolucion);

        var r = await EnCarreraAsync(Commit, gana, pierde);

        await AsegurarUnSoloGanadorAsync(r.Primera, r.Segunda, ordenId, productoId);
        // El que perdió, repetido ya sin carrera, recibe la regla y no vuelve a sumar.
        Assert.Equal(YaReingresado, await EjecutarAsync(pierde));
        await AsegurarUnReingresoAsync(ordenId, productoId);
    }

    private async Task ReclamosSimultaneosAsync(bool elMismo)
    {
        var (ordenId, productoId) = await SembrarOrdenMlVendidaAsync();
        var uno = await SembrarReclamoAsync(ordenId);
        var otro = elMismo ? uno : await SembrarReclamoAsync(ordenId);

        var r = await EnCarreraAsync(Commit, s => ResolverAsync(s, uno), s => ResolverAsync(s, otro));

        await AsegurarUnSoloGanadorAsync(r.Primera, r.Segunda, ordenId, productoId);
        Assert.Equal(elMismo ? ReclamoResuelto : YaReingresado, await EjecutarAsync(s => ResolverAsync(s, otro)));
        await AsegurarUnReingresoAsync(ordenId, productoId);
    }

    private async Task CancelacionYReingresoAsync(bool porDevolucion)
    {
        var (ordenId, productoId) = await SembrarOrdenMlVendidaAsync();
        var reclamo = await SembrarReclamoAsync(ordenId);
        var ventaId = await VentaDeAsync(ordenId);

        var r = await EnCarreraAsync(Commit,
            s => CancelarAsync(s, ventaId),
            porDevolucion ? s => DevolverAsync(s, ordenId) : s => ResolverAsync(s, reclamo));

        Assert.Equal(("OK", VentaCancelada), (r.Primera, r.Segunda));
        Assert.Equal((MercadoLibreDevolucionEstado.PendienteRevision, 10m, 1, 1), await FotoDevolucionAsync(ordenId, productoId));
    }

    private async Task ReingresoYCancelacionAsync(bool porDevolucion)
    {
        var (ordenId, productoId) = await SembrarOrdenMlVendidaAsync();
        var reclamo = await SembrarReclamoAsync(ordenId);
        var ventaId = await VentaDeAsync(ordenId);

        var r = await EnCarreraAsync(Commit,
            porDevolucion ? s => DevolverAsync(s, ordenId) : s => ResolverAsync(s, reclamo),
            s => CancelarAsync(s, ventaId));

        Assert.Equal(("OK", "OK", true), r);
        await AsegurarCanceladaSinSumarAsync(ordenId, productoId, ventaId);
    }

    private async Task ReingresoInterrumpidoAsync(bool porDevolucion)
    {
        var (ordenId, productoId) = await SembrarOrdenMlVendidaAsync();
        var reclamo = await SembrarReclamoAsync(ordenId);
        Func<IServiceProvider, Task<string>> reingresar = porDevolucion ? s => DevolverAsync(s, ordenId) : s => ResolverAsync(s, reclamo);

        Assert.Contains("Falla inyectada", await InterrumpidaAsync(reingresar));

        Assert.Equal((MercadoLibreDevolucionEstado.PendienteRevision, 9m, 0, 1), await FotoDevolucionAsync(ordenId, productoId));
        Assert.Equal("OK", await EjecutarAsync(reingresar));
        await AsegurarUnReingresoAsync(ordenId, productoId);
    }

    // ------------------------------------------------------------------ operaciones y fotos

    /// <summary>El segundo espera al primero y recibe la misma regla que si hubiera llegado después. Nunca un error técnico.</summary>
    private async Task AsegurarUnSoloGanadorAsync(string primera, string segunda, int ordenId, int productoId)
    {
        Assert.Equal("OK", primera);
        Assert.Contains(segunda, new[] { YaReingresado, ReclamoResuelto });
        await AsegurarUnReingresoAsync(ordenId, productoId);
    }

    private static async Task<string> LiquidarAsync(IServiceProvider s, int ordenId)
    {
        await s.GetRequiredService<IMercadoLibreOrderService>().RegistrarLiquidacionAsync(ordenId, Neto, ConcCurrentUser.Usuario);
        return "OK";
    }

    private static async Task<string> DevolverAsync(IServiceProvider s, int ordenId)
    {
        await s.GetRequiredService<IMercadoLibreOrderService>().DecidirDevolucionAsync(
            ordenId, MercadoLibreDevolucionEstado.StockReingresado, null, ConcCurrentUser.Usuario);
        return "OK";
    }

    private static async Task<string> CancelarAsync(IServiceProvider s, int ventaId) =>
        await s.GetRequiredService<IVentaService>().CancelarVentaAsync(ventaId, "QA: cancelación") ? "OK" : "no encontrada";

    private static async Task<string> ResolverAsync(IServiceProvider s, int reclamoId)
    {
        await s.GetRequiredService<IMercadoLibreOrderService>().ResolverClaimAsync(
            reclamoId, MercadoLibreClaimAccionStock.ReingresarStock, MercadoLibreClaimAccionEconomica.SinImpacto, "OK", null, ConcCurrentUser.Usuario);
        return "OK";
    }

    /// <summary>Corta la operación justo antes de escribir la orden: el ingreso o el stock ya se enviaron a la base.</summary>
    private Task<string> InterrumpidaAsync(Func<IServiceProvider, Task<string>> operacion) =>
        EjecutarAsync(operacion, new GatePlan("interrumpida", sql => sql.Contains(EscrituraDeOrdenMl, StringComparison.Ordinal)) { FallarAlDisparar = true });

    private async Task<(int OrdenId, int ProductoId)> SembrarOrdenMlVendidaAsync()
    {
        var (ordenId, productoId) = await SembrarOrdenMlAsync();
        Assert.Equal("OK", await EjecutarAsync(s => CrearVentaMlAsync(s, ordenId)));
        return (ordenId, productoId);
    }

    private async Task<int> SembrarReclamoAsync(int ordenId)
    {
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var orden = await ctx.MercadoLibreOrders.SingleAsync(o => o.Id == ordenId);
        orden.DevolucionEstado = MercadoLibreDevolucionEstado.PendienteRevision;
        var reclamo = new MercadoLibreClaim
        {
            MercadoLibreOrderId = ordenId, MercadoLibreClaimId = "QA-" + Guid.NewGuid().ToString("N"), Tipo = MercadoLibreClaimTipo.Devolucion,
            Estado = MercadoLibreClaimEstado.PendienteRevision, Motivo = "QA", FechaCreacionUtc = DateTime.UtcNow
        };
        ctx.Add(reclamo);
        await ctx.SaveChangesAsync();
        return reclamo.Id;
    }

    private async Task<int> VentaDeAsync(int ordenId)
    {
        using var scope = fx.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<AppDbContext>().MercadoLibreOrders
            .Where(o => o.Id == ordenId).Select(o => o.VentaId).SingleAsync())!.Value;
    }

    private async Task<EstadoVenta> EstadoDeVentaAsync(int ventaId)
    {
        using var scope = fx.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Ventas.Where(v => v.Id == ventaId).Select(v => v.Estado).SingleAsync();
    }

    /// <summary>La venta quedó cancelada y la única entrada de stock sigue siendo la de Mercado Libre.</summary>
    private async Task AsegurarCanceladaSinSumarAsync(int ordenId, int productoId, int ventaId)
    {
        Assert.Equal(EstadoVenta.Cancelada, await EstadoDeVentaAsync(ventaId));
        await AsegurarUnReingresoAsync(ordenId, productoId);
    }

    private async Task AsegurarUnaLiquidacionAsync(int ordenId)
    {
        Assert.Equal((MercadoLibreOrderEstadoInterno.Liquidada, Neto, true, 1, Neto, 1), await FotoLiquidacionAsync(ordenId));
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var orden = await ctx.MercadoLibreOrders.AsNoTracking().SingleAsync(o => o.Id == ordenId);
        var m = await ctx.MovimientosCaja.AsNoTracking().SingleAsync(x => x.Id == orden.MovimientoCajaId);
        // Reglas contables sin cambios: ingreso en pesos, acreditado, por Mercado Pago, atado a la venta y a la orden.
        Assert.Equal(
            (TipoMovimientoCaja.Ingreso, ConceptoMovimientoCaja.LiquidacionMercadoLibre, Neto, (TipoPago?)TipoPago.MercadoPago,
             EstadoAcreditacionMovimientoCaja.Acreditado, orden.VentaId, (int?)ordenId, "ML-" + orden.MeliOrderId),
            (m.Tipo, m.Concepto, m.Monto, m.TipoPago, m.EstadoAcreditacion, m.VentaId, m.ReferenciaId, m.Referencia));
    }

    private async Task AsegurarUnReingresoAsync(int ordenId, int productoId)
    {
        var foto = await FotoDevolucionAsync(ordenId, productoId);
        Assert.Equal((MercadoLibreDevolucionEstado.StockReingresado, 10m, 1), (foto.Estado, foto.Stock, foto.Reingresos));
        using var scope = fx.Services.CreateScope();
        var entrada = await scope.ServiceProvider.GetRequiredService<AppDbContext>().MovimientosStock.AsNoTracking()
            .SingleAsync(m => m.ProductoId == productoId && m.Tipo == TipoMovimiento.Entrada);
        Assert.Equal((1m, 9m, 10m), (entrada.Cantidad, entrada.StockAnterior, entrada.StockNuevo));
    }

    private async Task<(MercadoLibreOrderEstadoInterno Estado, decimal? Neto, bool ConMovimiento, int Ingresos, decimal Total, int Registros)> FotoLiquidacionAsync(int ordenId)
    {
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var orden = await ctx.MercadoLibreOrders.AsNoTracking().SingleAsync(o => o.Id == ordenId);
        var ingresos = await ctx.MovimientosCaja.Where(m => m.Referencia == "ML-" + orden.MeliOrderId).Select(m => m.Monto).ToListAsync();
        var registros = await ctx.MercadoLibreSyncLogs.CountAsync(l => l.Operacion == "Liquidacion" && l.AccountId == orden.AccountId);
        return (orden.EstadoInterno, orden.NetoReal, orden.MovimientoCajaId.HasValue, ingresos.Count, ingresos.Sum(), registros);
    }

    private async Task<(MercadoLibreDevolucionEstado Estado, decimal Stock, int Reingresos, int ReclamosPendientes)> FotoDevolucionAsync(int ordenId, int productoId)
    {
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (
            await ctx.MercadoLibreOrders.Where(o => o.Id == ordenId).Select(o => o.DevolucionEstado).SingleAsync(),
            await ctx.Productos.Where(p => p.Id == productoId).Select(p => p.StockActual).SingleAsync(),
            await ctx.MovimientosStock.CountAsync(m => m.ProductoId == productoId && m.Tipo == TipoMovimiento.Entrada),
            await ctx.MercadoLibreClaims.CountAsync(c => c.MercadoLibreOrderId == ordenId && c.Estado == MercadoLibreClaimEstado.PendienteRevision));
    }
}
