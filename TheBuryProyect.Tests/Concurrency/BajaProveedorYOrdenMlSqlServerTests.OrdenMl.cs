using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

/// <summary>
/// DEF-28: dos «Crear venta» simultáneas de la misma orden de Mercado Libre dejan UNA venta, un descuento de stock y la orden en «Venta creada». La que
/// pierde recibe el mismo resultado que si hubiera llegado después, sin pisar la orden ni dejar registrado un fracaso que no existió.
/// </summary>
public partial class BajaProveedorYOrdenMlSqlServerTests
{
    private const string AltaDeVenta = "INSERT INTO [Ventas]";
    private const string EscrituraDeOrdenMl = "UPDATE [MercadoLibreOrders]";
    private const string YaTieneVenta = "La orden ya tiene una venta interna asociada.";

    [SqlServerConcFact(DisplayName = "[CAR-07] la misma orden de Mercado Libre procesada dos veces a la vez: una venta, y la orden queda VentaCreada")]
    public Task MismaOrdenMl_DosProcesos() => DosProcesosDejanUnaVentaAsync(AltaDeVenta, MercadoLibreOrderEstadoInterno.Importada);

    [SqlServerConcFact(DisplayName = "[CAR-20] la misma orden de Mercado Libre, con la primera venta y su stock ya escritos y sin confirmar: una venta, y la orden queda VentaCreada")]
    public Task MismaOrdenMl_PrimeraPorConfirmar() => DosProcesosDejanUnaVentaAsync(Commit, MercadoLibreOrderEstadoInterno.Importada);

    [SqlServerConcFact(DisplayName = "[CAR-21] dos reintentos simultáneos de una orden de Mercado Libre en Error: una venta, y la orden queda VentaCreada sin el error anterior")]
    public Task OrdenMlEnError_DosReintentos() => DosProcesosDejanUnaVentaAsync(EscrituraDeOrdenMl, MercadoLibreOrderEstadoInterno.Error);

    [SqlServerConcFact(DisplayName = "[CAR-22] última unidad con número de serie: el que ya había leído la orden sin venta recibe «ya tiene una venta», no un error técnico")]
    public async Task OrdenMlConSerie_LaVentaSeConfirmaMientrasSeBuscaLaUnidad()
    {
        var (ordenId, productoId) = await SembrarOrdenMlAsync(stock: 1m, conSerie: true);

        // Acá el detenido es el que pierde: leyó la orden sin venta y todavía no buscó la unidad.
        var r = await EnCarreraAsync("[ProductoUnidades]", s => CrearVentaMlAsync(s, ordenId), s => CrearVentaMlAsync(s, ordenId));

        Assert.Equal((YaTieneVenta, "OK", false), r);
        await AsegurarUnaVentaAsync(ordenId, productoId, stockFinal: 0m);
    }

    [SqlServerConcFact(DisplayName = "[CAR-23] orden de Mercado Libre ignorada mientras se creaba su venta: sigue ignorada, sin venta, sin stock descontado y sin error")]
    public async Task OrdenMl_IgnoradaMientrasSeCreaLaVenta()
    {
        var (ordenId, productoId) = await SembrarOrdenMlAsync();

        var r = await EnCarreraAsync(AltaDeVenta, s => CrearVentaMlAsync(s, ordenId), async s =>
        {
            await s.GetRequiredService<IMercadoLibreOrderService>().MarcarIgnoradaAsync(ordenId, ConcCurrentUser.Usuario);
            return "OK";
        });

        Assert.Equal(("Orden marcada como ignorada.", "OK", false), r);
        Assert.Equal((false, MercadoLibreOrderEstadoInterno.Ignorada, null, 10m, 0, 0), await FotoOrdenMlAsync(ordenId, productoId));
    }

    // Cierre final, B7 R7 (B-H7): el orden inverso de CAR-23. Quien ignora ya leyó la orden sin venta y se detiene antes de guardar; la venta se
    // crea mientras tanto. Al guardar, la orden ya cambió: recibe el mismo mensaje que los demás caminos de la orden, no un error técnico (500).
    [SqlServerConcFact(DisplayName = "[MLIGN-01] ignorar una orden de Mercado Libre cuya venta se creó mientras tanto: conserva su venta y quien ignoraba recibe un mensaje, no un error técnico")]
    public async Task OrdenMl_VentaCreadaMientrasSeIgnora()
    {
        var (ordenId, productoId) = await SembrarOrdenMlAsync();

        var r = await EnCarreraAsync(EscrituraDeOrdenMl, async s =>
        {
            await s.GetRequiredService<IMercadoLibreOrderService>().MarcarIgnoradaAsync(ordenId, ConcCurrentUser.Usuario);
            return "OK";
        }, s => CrearVentaMlAsync(s, ordenId));

        Assert.Equal(("La orden fue modificada por otro usuario. Recargá la página y volvé a intentar.", "OK", false), r);
        await AsegurarUnaVentaAsync(ordenId, productoId, stockFinal: 9m);
    }

    private async Task DosProcesosDejanUnaVentaAsync(string compuerta, MercadoLibreOrderEstadoInterno estadoInicial)
    {
        var (ordenId, productoId) = await SembrarOrdenMlAsync(estadoInicial: estadoInicial);

        var r = await EnCarreraAsync(compuerta, s => CrearVentaMlAsync(s, ordenId), s => CrearVentaMlAsync(s, ordenId));

        Assert.Equal(("OK", YaTieneVenta, true), r);
        await AsegurarUnaVentaAsync(ordenId, productoId, stockFinal: 9m);
        // Un tercer intento, ya sin carrera, responde lo mismo que el que perdió.
        Assert.Equal(YaTieneVenta, await EjecutarAsync(s => CrearVentaMlAsync(s, ordenId)));
    }

    private async Task AsegurarUnaVentaAsync(int ordenId, int productoId, decimal stockFinal)
    {
        Assert.Equal((true, MercadoLibreOrderEstadoInterno.VentaCreada, null, stockFinal, 1, 0), await FotoOrdenMlAsync(ordenId, productoId));
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await ctx.VentaDetalles.IgnoreQueryFilters().CountAsync(d => d.ProductoId == productoId));
    }

    private static async Task<string> CrearVentaMlAsync(IServiceProvider s, int ordenId)
    {
        var r = await s.GetRequiredService<IMercadoLibreOrderService>().CrearVentaInternaAsync(ordenId, ConcCurrentUser.Usuario);
        if (r.VentaCreada) return "OK";
        // El que pierde informa la venta que ganó, igual que una segunda llamada.
        if (r.Mensaje == YaTieneVenta && (r.VentaId is null || r.EstadoInterno != MercadoLibreOrderEstadoInterno.VentaCreada))
            return $"resultado incoherente: {r}";
        return r.Mensaje ?? "sin mensaje";
    }

    /// <summary>Estado confirmado de la orden: venta, estado, error, stock del producto, movimientos de stock y fracasos registrados.</summary>
    private async Task<(bool ConVenta, MercadoLibreOrderEstadoInterno Estado, string? Error, decimal Stock, int Movimientos, int Fracasos)> FotoOrdenMlAsync(
        int ordenId, int productoId)
    {
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var orden = await ctx.MercadoLibreOrders.AsNoTracking().SingleAsync(o => o.Id == ordenId);
        return (orden.VentaId.HasValue, orden.EstadoInterno, orden.ErrorProcesamiento,
            await ctx.Productos.Where(p => p.Id == productoId).Select(p => p.StockActual).SingleAsync(),
            await ctx.MovimientosStock.CountAsync(m => m.ProductoId == productoId),
            await ctx.MercadoLibreSyncLogs.CountAsync(l => !l.Exito && l.Detalle!.StartsWith("Orden interna " + ordenId + ":")));
    }

    private async Task<(int OrdenId, int ProductoId)> SembrarOrdenMlAsync(
        decimal stock = 10m, bool conSerie = false, MercadoLibreOrderEstadoInterno estadoInicial = MercadoLibreOrderEstadoInterno.Importada)
    {
        var (_, productoId) = await SembrarAsync(stock, conSerie);
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cuenta = new MercadoLibreAccount
        {
            MeliUserId = Random.Shared.NextInt64(1, long.MaxValue), Nickname = "QA", AccessTokenEncrypted = "x", RefreshTokenEncrypted = "x", Activa = true
        };
        var cliente = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = "ML" + productoId, Nombre = "Mercado", Apellido = "Libre", Telefono = "0", Domicilio = "QA"
        };
        ctx.AddRange(cuenta, cliente);
        await ctx.SaveChangesAsync();
        var config = await scope.ServiceProvider.GetRequiredService<IMercadoLibreConfiguracionService>().GetAsync();
        await ctx.MercadoLibreConfiguraciones.Where(c => c.Id == config.Id).ExecuteUpdateAsync(s => s
            .SetProperty(c => c.ClienteMercadoLibreId, cliente.Id).SetProperty(c => c.AccountId, cuenta.Id));

        var orden = new MercadoLibreOrder
        {
            AccountId = cuenta.Id, MeliOrderId = 900_000 + productoId, Status = "paid", TotalAmount = 1210m, FechaCreacionUtc = DateTime.UtcNow.AddHours(-1),
            EstadoInterno = estadoInicial, ErrorProcesamiento = estadoInicial == MercadoLibreOrderEstadoInterno.Error ? "Stock insuficiente" : null
        };
        orden.Items.Add(new MercadoLibreOrderItem { ItemId = "MLA" + productoId, Titulo = "QA", Cantidad = 1, PrecioUnitario = 1210m });
        ctx.AddRange(orden, new MercadoLibreListing
        {
            AccountId = cuenta.Id, ItemId = "MLA" + productoId, Titulo = "QA", Precio = 1210m, Status = "active", ProductoId = productoId
        });
        if (conSerie)
            ctx.ProductoUnidades.Add(new ProductoUnidad { ProductoId = productoId, CodigoInternoUnidad = "U-" + productoId, NumeroSerie = "S-" + productoId });
        await ctx.SaveChangesAsync();
        return (orden.Id, productoId);
    }
}
