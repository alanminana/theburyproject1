using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

// Movimientos de stock contra revaluaciones sobre SQL Server efímero. Mismo gate que los demás harness.

public sealed class DolarizacionOperacionesSqlHostFixture : DolarizacionSqlHostFixture
{
    protected override string SufijoCatalogo => "_dolarizacion_op";
}

public class DolarizacionOperacionesSqlServerTests
    : DolarizacionOperacionesBase, IClassFixture<DolarizacionOperacionesSqlHostFixture>
{
    public DolarizacionOperacionesSqlServerTests(DolarizacionOperacionesSqlHostFixture fx) : base(fx) { }

    /// <summary>
    /// La comprobación de capacidad lee tamaños reales de SQL Server (archivos de datos, edición, versión) y no escribe.
    /// </summary>
    [SqlServerConcFact]
    public async Task ComprobacionDeCapacidad_LeeLaBaseReal_YNoEscribe()
    {
        using var scope = _fx.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var antes = await contexto.ConversionesMonetarias.IgnoreQueryFilters().CountAsync();

        var capacidad = await scope.ServiceProvider.GetRequiredService<ICapacidadAuditoriaService>().ComprobarAsync();

        Assert.NotNull(capacidad);
        Assert.True(capacidad!.Datos.UsadoKb > 0 && capacidad.Datos.AsignadoKb >= capacidad.Datos.UsadoKb);
        Assert.True(capacidad.Datos.VersionMayor >= 14);
        Assert.True(capacidad.MbPorAplicacion >= 0);
        Assert.Equal(antes, await contexto.ConversionesMonetarias.IgnoreQueryFilters().CountAsync());
    }

    /// <summary>
    /// La revaluación cambia la versión de fila de todos los productos y la salida de stock actualiza el producto. Sin
    /// coordinación, la que confirma segunda falla. Con el bloqueo, quien llega después espera y las dos terminan bien.
    /// </summary>
    [SqlServerConcFact]
    public async Task SalidaDeStockYRevaluacion_NoSeIntercalan_YTerminanLasDos()
    {
        var productoId = await SembrarProductoAsync();
        await ActivarSiHaceFaltaAsync();

        // 1) La venta va primero: leyó el producto y está por actualizar el stock.
        await NuevaCotizacionAsync(1_100m);
        var antesDeActualizar = new GatePlan("antes-de-actualizar-stock",
            sql => sql.Contains("UPDATE [Productos]", StringComparison.Ordinal));
        var salida = SalidaAsync(productoId, antesDeActualizar);
        await AlcanzarAsync(antesDeActualizar, salida);
        var revaluacion = RevaluarAsync(null);
        Assert.False(await Task.WhenAny(revaluacion, Task.Delay(Intercalado)) == revaluacion,
            "La revaluación se intercaló con un movimiento de stock en curso");
        antesDeActualizar.Release.TrySetResult();
        Assert.Null(await salida);
        var primera = await revaluacion;
        Assert.True(primera.Exitoso, primera.Mensaje);

        // 2) La revaluación va primero: está por confirmar y llega otra venta.
        await NuevaCotizacionAsync(1_200m);
        var antesDeConfirmar = new GatePlan("antes-de-registrar-la-conversion",
            sql => sql.Contains("INSERT INTO [ConversionesMonetarias]", StringComparison.Ordinal));
        var segunda = RevaluarAsync(antesDeConfirmar);
        await AlcanzarAsync(antesDeConfirmar, segunda);
        var otraSalida = SalidaAsync(productoId, null);
        Assert.False(await Task.WhenAny(otraSalida, Task.Delay(Intercalado)) == otraSalida,
            "El movimiento de stock no esperó a la revaluación");
        antesDeConfirmar.Release.TrySetResult();
        var resultado = await segunda;
        Assert.True(resultado.Exitoso, resultado.Mensaje);
        Assert.Null(await otraSalida);

        using var scope = _fx.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var producto = await contexto.Productos.AsNoTracking().SingleAsync(p => p.Id == productoId);
        Assert.Equal((8m, 240m), (producto.StockActual, producto.PrecioVenta));
        // El segundo movimiento se valorizó con el costo ya revaluado.
        var costos = await contexto.MovimientosStock.AsNoTracking().Where(m => m.ProductoId == productoId)
            .OrderBy(m => m.Id).Select(m => m.CostoUnitarioAlMomento).ToListAsync();
        Assert.Equal([100m, 120m], costos);
    }

    private Task<Exception?> SalidaAsync(int productoId, GatePlan? compuerta) => Task.Run(async () =>
    {
        ConcGateInterceptor.Plan.Value = compuerta;
        try
        {
            using var scope = _fx.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IMovimientoStockService>()
                .RegistrarSalidasAsync([(productoId, 1m, "QA concurrencia")], "Venta de prueba", "qaconc");
            return (Exception?)null;
        }
        catch (Exception ex)
        {
            return ex;
        }
        finally
        {
            ConcGateInterceptor.Plan.Value = null;
        }
    });
}

/// <summary>Cotizaciones, revaluaciones y compuertas comunes a las pruebas de operaciones contra conversiones.</summary>
public abstract class DolarizacionOperacionesBase
{
    protected static readonly TimeSpan Espera = TimeSpan.FromSeconds(30);
    protected static readonly TimeSpan Intercalado = TimeSpan.FromSeconds(4);
    protected readonly DolarizacionSqlHostFixture _fx;

    protected DolarizacionOperacionesBase(DolarizacionSqlHostFixture fx) => _fx = fx;

    private protected static async Task AlcanzarAsync(GatePlan compuerta, Task operacion) =>
        Assert.True(await Task.WhenAny(compuerta.Reached.Task, operacion, Task.Delay(Espera)) == compuerta.Reached.Task,
            $"No se llegó a la compuerta {compuerta.Nombre}");

    private protected Task<ResultadoConversion> RevaluarAsync(GatePlan? compuerta) => Task.Run(async () =>
    {
        using var previo = _fx.Services.CreateScope();
        var motor = previo.ServiceProvider.GetRequiredService<IConversionMonetariaService>();
        var vista = await motor.PrevisualizarAsync(TipoConversionMonetaria.Revaluacion);
        ConcGateInterceptor.Plan.Value = compuerta;
        try
        {
            using var scope = _fx.Services.CreateScope();
            // Como la automática: recalcula bajo el bloqueo, sin atarse a la vista previa tomada antes de esperar.
            return await scope.ServiceProvider.GetRequiredService<IConversionMonetariaService>().EjecutarAsync(
                new PedidoConversion(vista.Tipo, string.Empty, Guid.NewGuid(), "Prueba de concurrencia", false),
                ActorConversion.Sistema);
        }
        finally
        {
            ConcGateInterceptor.Plan.Value = null;
        }
    });

    protected async Task ActivarSiHaceFaltaAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var modo = await contexto.ConfiguracionesMoneda.AsNoTracking().Select(c => c.Modo).SingleAsync();
        if (modo == ModoMonetario.Dolarizado)
            return;

        await NuevaCotizacionAsync(1_000m);
        var motor = scope.ServiceProvider.GetRequiredService<IConversionMonetariaService>();
        var vista = await motor.PrevisualizarAsync(TipoConversionMonetaria.Activacion);
        var resultado = await motor.EjecutarAsync(
            new PedidoConversion(vista.Tipo, vista.Huella, Guid.NewGuid(), "Prueba de concurrencia", false),
            new ActorConversion("qaconc", EsSuperAdmin: true));
        Assert.True(resultado.Exitoso, resultado.Mensaje);
    }

    protected async Task NuevaCotizacionAsync(decimal compra)
    {
        using var scope = _fx.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ahora = _fx.Reloj.GetUtcNow().UtcDateTime;
        contexto.CotizacionesDolar.Add(new DolarCotizacion
        {
            Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
            // La cotización efectiva es la del dato más nuevo: cada una es posterior a la anterior.
            Compra = compra, Venta = compra + 50m, FechaDatoUtc = ahora.AddHours(-1).AddSeconds((double)(compra - 1_000m)),
            RegistradaUtc = ahora, UltimaVerificacionUtc = ahora
        });
        await contexto.SaveChangesAsync();
    }

    protected async Task<int> SembrarProductoAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sufijo = Guid.NewGuid().ToString("N")[..8];
        var producto = new Producto
        {
            Codigo = "QA-STK-" + sufijo, Nombre = "Producto de stock",
            Categoria = new Categoria { Codigo = "QC" + sufijo, Nombre = "Categoría " + sufijo },
            Marca = new Marca { Codigo = "QM" + sufijo, Nombre = "Marca " + sufijo },
            PrecioCompra = 100m, PrecioVenta = 200m, PorcentajeIVA = 21m, StockActual = 10m
        };
        contexto.Productos.Add(producto);
        contexto.IngresoEnPesosDeclarado = (await ReferenciaMonetaria.LeerAsync(contexto)).Token;
        await contexto.SaveChangesAsync();
        return producto.Id;
    }
}
