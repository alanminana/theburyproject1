using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Planillas;
using TheBuryProject.ViewModels;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// T5 (PLA-001): la planilla de precios contra SQL Server real.
//  - Dos «Aplicar» simultáneos de la misma planilla: el segundo espera la fila de la vista previa que tomó el primero y, cuando
//    este confirma, ya no la encuentra pendiente. Los precios cambian una sola vez y queda un solo evento.
//  - Una falla a mitad de la aplicación (inyectada antes de escribir el historial) deshace la transacción entera: la vista previa
//    vuelve a quedar pendiente, ningún producto cambia y no queda evento. Después se aplica bien.
//
// Mismo gate que los demas harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL con catalogo "qa_fin_conc*".
// ---------------------------------------------------------------------------------------------

public sealed class PlanillaPreciosSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_plab";
}

public class PlanillaPreciosConcurrenciaSqlServerTests : IClassFixture<PlanillaPreciosSqlHostFixture>
{
    private const string Usuario = "qaconc";

    private readonly PlanillaPreciosSqlHostFixture _fx;

    public PlanillaPreciosConcurrenciaSqlServerTests(PlanillaPreciosSqlHostFixture fx) => _fx = fx;

    private async Task<List<int>> SembrarProductosAsync(int cantidad)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

        var categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true };
        var marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true };
        ctx.AddRange(categoria, marca);
        await ctx.SaveChangesAsync();

        var productos = Enumerable.Range(1, cantidad).Select(i => new Producto
        {
            Codigo = $"{sufijo}-{i}", Nombre = $"Prod-{sufijo}-{i}", CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 50m, PrecioVenta = 100m, PorcentajeIVA = 21m, StockActual = 0m, Activo = true
        }).ToList();
        ctx.Productos.AddRange(productos);
        await ctx.SaveChangesAsync();
        return productos.Select(p => p.Id).ToList();
    }

    /// <summary>Baja la planilla de esos productos, les pone «Precio nuevo» y la sube: devuelve el Id de la vista previa.</summary>
    private async Task<int> PrepararPlanillaAsync(IReadOnlyList<int> ids, decimal precioNuevo)
    {
        using var scope = _fx.Services.CreateScope();
        var planillas = scope.ServiceProvider.GetRequiredService<PlanillaService>();
        var contenido = await planillas.ArmarPreciosAsync(ids);
        var columna = PlanillaService.EncabezadosPrecios.ToList().IndexOf(PlanillaService.EncabezadoPrecioNuevo);
        var filas = contenido.Filas
            .Select(f => (IReadOnlyList<string>)f.Select((celda, i) => i == columna ? precioNuevo.ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("es-AR")) : celda).ToList())
            .ToList();
        using var archivo = new MemoryStream(EscritorPlanilla.Csv(contenido with { Filas = filas }));
        var (loteId, error) = await planillas.PrepararPreciosAsync("precios.csv", archivo, Usuario);
        Assert.True(loteId != null, error);
        return loteId!.Value;
    }

    private async Task<List<CambioPrecioPlanilla>> CambiosAsync(IReadOnlyList<int> ids, decimal precioNuevo)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await ctx.Productos.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync())
            .Select(p => new CambioPrecioPlanilla(p.Id, p.Codigo, p.PrecioCompra, PrecioService.GastosDeCompra(p), p.PrecioVenta, null, precioNuevo))
            .ToList();
    }

    private async Task<(List<decimal> Precios, EstadoImportacionLote Estado, int Eventos, int Historial)> LeerAsync(IReadOnlyList<int> ids, int loteId)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var filtros = PrecioService.FiltrosPlanilla(loteId);
        var motivo = $"Planilla de precios #{loteId}";
        return (
            await ctx.Productos.AsNoTracking().Where(p => ids.Contains(p.Id)).OrderBy(p => p.Id).Select(p => p.PrecioVenta).ToListAsync(),
            await ctx.ImportacionLotes.AsNoTracking().Where(l => l.Id == loteId).Select(l => l.Estado).SingleAsync(),
            await ctx.CambioPrecioEventos.AsNoTracking().CountAsync(e => e.Alcance == PrecioService.AlcancePlanilla && e.FiltrosJson == filtros),
            await ctx.PreciosHistoricos.AsNoTracking().CountAsync(h => h.MotivoCambio == motivo));
    }

    [SqlServerConcFact(DisplayName = "T5 [PLA-B-01] dos «Aplicar» simultaneos de la misma planilla de precios: se aplica una sola vez")]
    public async Task Dos_Aplicar_Simultaneos_Se_Aplica_Una_Sola_Vez()
    {
        var ids = await SembrarProductosAsync(2);
        var loteId = await PrepararPlanillaAsync(ids, 120m);
        var cambios = await CambiosAsync(ids, 120m);

        // El primero se detiene con la vista previa ya tomada (antes de escribir el evento), dentro de su transacción.
        var compuerta = new GatePlan("pla-b-aplicar", sql => sql.Contains("INSERT INTO [CambioPrecioEventos]"));
        var primero = Task.Run(async () =>
        {
            ConcGateInterceptor.Plan.Value = compuerta;
            using var scope = _fx.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IPrecioService>().AplicarPreciosPorPlanillaAsync(loteId, cambios);
        });
        await compuerta.Reached.Task.WaitAsync(TimeSpan.FromSeconds(60));

        var segundo = Task.Run(async () =>
        {
            using var scope = _fx.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IPrecioService>().AplicarPreciosPorPlanillaAsync(loteId, cambios);
        });
        await Task.Delay(TimeSpan.FromSeconds(2));
        Assert.False(segundo.IsCompleted, "El segundo «Aplicar» tenía que esperar la vista previa tomada por el primero.");

        compuerta.Release.TrySetResult();
        var resultados = await Task.WhenAll(primero, segundo).WaitAsync(TimeSpan.FromSeconds(90));

        Assert.True(resultados[0].Exitoso, resultados[0].Mensaje);
        Assert.False(resultados[1].Exitoso);
        Assert.Equal(PrecioService.MensajePlanillaYaUsada, resultados[1].Mensaje);
        var (precios, estado, eventos, historial) = await LeerAsync(ids, loteId);
        Assert.Equal([120m, 120m], precios);
        Assert.Equal(EstadoImportacionLote.Aplicado, estado);
        Assert.Equal(1, eventos);
        Assert.Equal(2, historial);
    }

    [SqlServerConcFact(DisplayName = "T5 [PLA-B-02] una falla a mitad de la planilla de precios deshace la transaccion entera")]
    public async Task Una_Falla_A_Mitad_Deshace_Todo()
    {
        var ids = await SembrarProductosAsync(3);
        var loteId = await PrepararPlanillaAsync(ids, 130m);

        var falla = new GatePlan("pla-b-falla",
            // Varias filas se insertan con MERGE; una sola, con INSERT.
            sql => sql.Contains("INSERT INTO [PreciosHistoricos]") || sql.Contains("MERGE [PreciosHistoricos]")) { FallarAlDisparar = true };
        (ResultadoAplicacionPrecios? Resultado, string? Error) aplicado;
        ConcGateInterceptor.Plan.Value = falla;
        try
        {
            using var scope = _fx.Services.CreateScope();
            aplicado = await scope.ServiceProvider.GetRequiredService<PlanillaService>().AplicarPreciosAsync(loteId, Usuario);
        }
        finally
        {
            ConcGateInterceptor.Plan.Value = null;
        }

        Assert.True(falla.Fired, "La falla inyectada no llegó a dispararse.");
        Assert.Null(aplicado.Resultado);
        Assert.Equal("No se pudo aplicar la planilla y no se cambió nada. Intentá de nuevo en unos minutos.", aplicado.Error);
        var (precios, estado, eventos, historial) = await LeerAsync(ids, loteId);
        Assert.Equal([100m, 100m, 100m], precios);
        Assert.Equal(EstadoImportacionLote.Simulado, estado); // la vista previa tomada volvió a quedar pendiente
        Assert.Equal(0, eventos);
        Assert.Equal(0, historial);

        // Sin la falla, la misma planilla se aplica entera.
        using (var scope = _fx.Services.CreateScope())
        {
            var (resultado, error) = await scope.ServiceProvider.GetRequiredService<PlanillaService>().AplicarPreciosAsync(loteId, Usuario);
            Assert.True(resultado is { Exitoso: true }, error);
        }
        (precios, estado, eventos, historial) = await LeerAsync(ids, loteId);
        Assert.Equal([130m, 130m, 130m], precios);
        Assert.Equal(EstadoImportacionLote.Aplicado, estado);
        Assert.Equal(1, eventos);
        Assert.Equal(3, historial);
    }
}
