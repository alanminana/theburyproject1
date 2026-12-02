using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// Medición, no regresión: corre solo con QA_DOLAR_PERF=1 además del gate de los harness SQL Server.

public sealed class SqlServerRendimientoFactAttribute : FactAttribute
{
    public SqlServerRendimientoFactAttribute()
    {
        Skip = ConcEnv.SkipReason()
               ?? (Environment.GetEnvironmentVariable("QA_DOLAR_PERF") == "1" ? null : "Medición: requiere QA_DOLAR_PERF=1.");
    }
}

public sealed class DolarizacionRendimientoSqlHostFixture : DolarizacionSqlHostFixture
{
    protected override string SufijoCatalogo => "_dolarizacion_perf";
}

// Sin IClassFixture: xUnit crearía la base aunque la medición esté omitida.
public class DolarizacionRendimientoSqlServerTests
{
    private readonly DolarizacionRendimientoSqlHostFixture _fx = new();
    private readonly ITestOutputHelper _salida;
    private int _categoriaId;
    private int _marcaId;
    private int[] _listas = [];
    private decimal _compra = 1_000m;

    public DolarizacionRendimientoSqlServerTests(ITestOutputHelper salida) => _salida = salida;

    [SqlServerRendimientoFact]
    public async Task CrecimientoDeLaAuditoria_Con1000_5000Y20000Productos()
    {
        await _fx.InitializeAsync();
        try
        {
            await MedirCrecimientoAsync();
        }
        finally
        {
            await _fx.DisposeAsync();
        }
    }

    private async Task MedirCrecimientoAsync()
    {
        await SembrarBaseAsync();
        var sembrados = 0;
        var tipo = TipoConversionMonetaria.Activacion;

        foreach (var objetivo in new[] { 1_000, 5_000, 20_000 })
        {
            await SembrarProductosAsync(sembrados, objetivo - sembrados);
            sembrados = objetivo;
            if (tipo == TipoConversionMonetaria.Activacion)
            {
                await MedirAsync(objetivo, tipo);
                tipo = TipoConversionMonetaria.Revaluacion;
            }

            await MedirAsync(objetivo, tipo);
        }
    }

    private async Task MedirAsync(int productos, TipoConversionMonetaria tipo)
    {
        await NuevaCotizacionAsync();
        var antes = await TamanioAsync();
        var asignadoAntes = GC.GetTotalAllocatedBytes(precise: true);

        var reloj = Stopwatch.StartNew();
        VistaPreviaConversion vista;
        using (var scope = _fx.Services.CreateScope())
            vista = await scope.ServiceProvider.GetRequiredService<IConversionMonetariaService>().PrevisualizarAsync(tipo);
        var previa = reloj.Elapsed;
        Assert.True(vista.PuedeEjecutarse, string.Join(" ", vista.Bloqueos));

        reloj.Restart();
        ResultadoConversion resultado;
        using (var scope = _fx.Services.CreateScope())
            resultado = await scope.ServiceProvider.GetRequiredService<IConversionMonetariaService>().EjecutarAsync(
                new PedidoConversion(tipo, vista.Huella, Guid.NewGuid(), "Medición de rendimiento", false),
                new ActorConversion("qaconc", EsSuperAdmin: true));
        var ejecucion = reloj.Elapsed;
        Assert.True(resultado.Exitoso, resultado.Mensaje);

        var despues = await TamanioAsync();
        var filas = despues.Filas - antes.Filas;
        _salida.WriteLine(
            $"MEDICION|{tipo}|productos={productos}|filasAuditoria={filas}|MB={(despues.Kb - antes.Kb) / 1024.0:0.0}" +
            $"|bytesPorFila={(filas == 0 ? 0 : (despues.Kb - antes.Kb) * 1024 / filas)}" +
            $"|previaS={previa.TotalSeconds:0.0}|ejecucionS={ejecucion.TotalSeconds:0.0}" +
            $"|asignadoMB={(GC.GetTotalAllocatedBytes(precise: true) - asignadoAntes) / 1048576.0:0}" +
            $"|totalFilasAcumuladas={despues.Filas}");
    }

    private async Task<(long Filas, long Kb)> TamanioAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var filas = await contexto.ConversionesMonetariasItems.IgnoreQueryFilters().LongCountAsync();
        var kb = await contexto.Database.SqlQueryRaw<long>(
            "SELECT CAST(SUM(used_page_count) * 8 AS bigint) AS Value FROM sys.dm_db_partition_stats " +
            "WHERE object_id = OBJECT_ID('ConversionesMonetariasItems')").ToListAsync();
        return (filas, kb.Single());
    }

    private async Task NuevaCotizacionAsync()
    {
        _compra += 25m;
        using var scope = _fx.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ahora = _fx.Reloj.GetUtcNow().UtcDateTime;
        contexto.CotizacionesDolar.Add(new DolarCotizacion
        {
            Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
            Compra = _compra, Venta = _compra + 50m, FechaDatoUtc = ahora.AddHours(-2).AddSeconds((double)(_compra - 1_000m)),
            RegistradaUtc = ahora, UltimaVerificacionUtc = ahora
        });
        await contexto.SaveChangesAsync();
    }

    private async Task SembrarBaseAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var categoria = new Categoria { Codigo = "PERF", Nombre = "Rendimiento" };
        var marca = new Marca { Codigo = "PERF", Nombre = "Rendimiento" };
        var listas = new[]
        {
            new ListaPrecio { Codigo = "PERF1", Nombre = "Rendimiento 1", Activa = true },
            new ListaPrecio { Codigo = "PERF2", Nombre = "Rendimiento 2", Activa = true }
        };
        contexto.AddRange(categoria, marca);
        contexto.AddRange(listas.Cast<object>());
        await contexto.SaveChangesAsync();
        (_categoriaId, _marcaId, _listas) = (categoria.Id, marca.Id, listas.Select(l => l.Id).ToArray());
    }

    private async Task SembrarProductosAsync(int desde, int cantidad)
    {
        const int Tanda = 500;
        for (var inicio = desde; inicio < desde + cantidad; inicio += Tanda)
        {
            using var scope = _fx.Services.CreateScope();
            var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            contexto.IngresoEnPesosDeclarado = (await ReferenciaMonetaria.LeerAsync(contexto)).Token;
            foreach (var i in Enumerable.Range(inicio, Math.Min(Tanda, desde + cantidad - inicio)))
            {
                var compra = 1_000m + i % 900;
                var producto = new Producto
                {
                    Codigo = $"PERF-{i:D6}", Nombre = $"Producto de rendimiento {i}", CategoriaId = _categoriaId,
                    MarcaId = _marcaId, PrecioCompra = compra, PrecioVenta = compra * 1.6m, PorcentajeIVA = 21m
                };
                contexto.Productos.Add(producto);
                foreach (var lista in _listas)
                    contexto.ProductosPrecios.Add(new ProductoPrecioLista
                    {
                        Producto = producto, ListaId = lista, VigenciaDesde = DateTime.UtcNow.AddDays(-1),
                        Precio = compra * 1.5m, Costo = compra, MargenValor = compra * 0.5m, MargenPorcentaje = 50m,
                        EsVigente = true
                    });
            }

            await contexto.SaveChangesAsync();
        }
    }
}
