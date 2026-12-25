using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.ImportacionMaestros;
using TheBuryProject.Services.Planillas;
using TheBuryProject.Tests.Helpers;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// T6 (PLA-003, N-11): las altas de maestros contra SQL Server real.
//  - [PLA-C-01] El importador de maestros (--importar-maestros) toma un bloqueo de aplicación de sesión: una segunda corrida sobre
//    la misma base, mientras la primera está creando, se rechaza sin escribir nada; la primera termina y nada queda repetido.
//  - [PLA-C-02] Dos «Aplicar» simultáneos de la misma planilla de altas: el segundo espera la vista previa que tomó el primero y,
//    cuando este confirma, ya no la encuentra pendiente. Cada registro se crea una sola vez.
//  - [PLA-C-03] Dos planillas con el mismo archivo, aplicadas a la vez: una crea y la otra no crea nada (el índice único del
//    código frena la segunda en SQL Server, con o sin RCSI).
//
// Mismo gate que los demas harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL con catalogo "qa_fin_conc*".
// ---------------------------------------------------------------------------------------------

public sealed class PlanillaAltasSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_alt";
}

public class PlanillaAltasConcurrenciaSqlServerTests : IClassFixture<PlanillaAltasSqlHostFixture>
{
    private const string Usuario = "qaconc";

    private readonly PlanillaAltasSqlHostFixture _fx;

    public PlanillaAltasConcurrenciaSqlServerTests(PlanillaAltasSqlHostFixture fx) => _fx = fx;

    private static GatePlan AlCrearCategoria(string nombre) =>
        // Una fila se inserta con INSERT; varias, con MERGE.
        new(nombre, sql => sql.Contains("INSERT INTO [Categorias]") || sql.Contains("MERGE [Categorias]"));

    /// <summary>La planilla de altas de categorías con esos códigos, subida: devuelve el Id de la vista previa.</summary>
    private async Task<int> PrepararCategoriasAsync(params string[] codigos)
    {
        var encabezado = AltasPlanilla.Encabezados(EntidadMaestra.Categoria);
        var texto = new StringBuilder(string.Join(CsvErp.Separador, encabezado) + "\r\n");
        foreach (var codigo in codigos)
            texto.Append(string.Join(CsvErp.Separador, encabezado.Select(e => e switch { "Código" => codigo, "Nombre" => "Cat " + codigo, _ => "" }))).Append("\r\n");
        using var scope = _fx.Services.CreateScope();
        using var archivo = new MemoryStream(CsvErp.ConBom(texto.ToString()));
        var (loteId, error) = await scope.ServiceProvider.GetRequiredService<PlanillaService>()
            .PrepararAltaAsync(EntidadMaestra.Categoria, "categorias.csv", archivo, Usuario);
        Assert.True(loteId != null, error);
        return loteId!.Value;
    }

    private async Task<(ImportacionLote? Lote, string? Error)> AplicarAsync(int loteId, GatePlan? compuerta = null)
    {
        ConcGateInterceptor.Plan.Value = compuerta;
        try
        {
            using var scope = _fx.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<PlanillaService>().AplicarAltaAsync(loteId, Usuario);
        }
        finally
        {
            ConcGateInterceptor.Plan.Value = null;
        }
    }

    private async Task<T> LeerAsync<T>(Func<AppDbContext, Task<T>> consulta)
    {
        using var scope = _fx.Services.CreateScope();
        return await consulta(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<int> CategoriasAsync(params string[] codigos) =>
        LeerAsync(db => db.Categorias.IgnoreQueryFilters().CountAsync(c => codigos.Contains(c.Codigo)));

    private Task<EstadoImportacionLote> EstadoAsync(int loteId) =>
        LeerAsync(db => db.ImportacionLotes.AsNoTracking().Where(l => l.Id == loteId).Select(l => l.Estado).SingleAsync());

    private static string Codigo() => "Q" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

    [SqlServerConcFact(DisplayName = "T6 [PLA-C-01] dos corridas del importador de maestros a la vez: la segunda se rechaza y nada se repite")]
    public async Task Dos_Corridas_Del_Importador_La_Segunda_Se_Rechaza()
    {
        using var paquete = PaqueteMaestrosSintetico.Basico();
        var carpeta = paquete.Escribir();
        var baseConectada = await LeerAsync(db => Task.FromResult(db.Database.GetDbConnection().Database));
        var opciones = new OpcionesImportacionMaestros(carpeta, ModoImportacion.Aplicar, baseConectada, paquete.HashManifiesto(),
            TamanioLote: 2, Entidades: ["categorias", "subcategorias"]);
        async Task<InformeImportacionMaestros> CorrerAsync(GatePlan? compuerta)
        {
            ConcGateInterceptor.Plan.Value = compuerta;
            try
            {
                using var scope = _fx.Services.CreateScope();
                return await scope.ServiceProvider.GetRequiredService<ImportadorMaestrosService>().EjecutarAsync(opciones);
            }
            finally
            {
                ConcGateInterceptor.Plan.Value = null;
            }
        }

        // La primera se detiene, con el bloqueo tomado, justo antes de crear la primera categoría.
        var compuerta = AlCrearCategoria("pla-c-importador");
        var primera = Task.Run(() => CorrerAsync(compuerta));
        await compuerta.Reached.Task.WaitAsync(TimeSpan.FromSeconds(60));

        var segunda = await Task.Run(() => CorrerAsync(null)).WaitAsync(TimeSpan.FromSeconds(60));
        Assert.False(segunda.Exito);
        Assert.Contains("Otra importación de maestros está en curso sobre esta base.", segunda.Errores);
        Assert.False(primera.IsCompleted);

        compuerta.Release.TrySetResult();
        var informe = await primera.WaitAsync(TimeSpan.FromSeconds(90));
        Assert.True(informe.Exito, string.Join(" | ", informe.Errores.Concat(informe.Detalle)));
        Assert.Equal(1, await CategoriasAsync("CAT0001"));
        Assert.Equal(1, await CategoriasAsync("CAT0002"));

        // Liberado el bloqueo, otra corrida entra y reconoce lo importado sin repetirlo.
        var tercera = await CorrerAsync(null);
        Assert.True(tercera.Exito, string.Join(" | ", tercera.Errores));
        Assert.Equal(1, await CategoriasAsync("CAT0001"));
    }

    [SqlServerConcFact(DisplayName = "T6 [PLA-C-02] dos «Aplicar» simultaneos de la misma planilla de altas: se crea una sola vez")]
    public async Task Dos_Aplicar_Simultaneos_Crean_Una_Sola_Vez()
    {
        var (a, b) = (Codigo(), Codigo());
        var loteId = await PrepararCategoriasAsync(a, b);
        Assert.Equal(0, await CategoriasAsync(a, b)); // la vista previa no crea nada

        // El primero se detiene con la vista previa ya tomada, dentro de su transacción, antes de crear la primera categoría.
        var compuerta = AlCrearCategoria("pla-c-aplicar");
        var primero = Task.Run(() => AplicarAsync(loteId, compuerta));
        await compuerta.Reached.Task.WaitAsync(TimeSpan.FromSeconds(60));

        var segundo = Task.Run(() => AplicarAsync(loteId));
        await Task.Delay(TimeSpan.FromSeconds(2));
        Assert.False(segundo.IsCompleted, "El segundo «Aplicar» tenía que esperar la vista previa tomada por el primero.");

        compuerta.Release.TrySetResult();
        var resultados = await Task.WhenAll(primero, segundo).WaitAsync(TimeSpan.FromSeconds(90));

        Assert.True(resultados[0].Lote != null, resultados[0].Error);
        Assert.Null(resultados[1].Lote);
        Assert.Equal(PrecioService.MensajePlanillaYaUsada, resultados[1].Error);
        Assert.Equal(1, await CategoriasAsync(a));
        Assert.Equal(1, await CategoriasAsync(b));
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoAsync(loteId));
    }

    [SqlServerConcFact(DisplayName = "T6 [PLA-C-03] dos planillas con el mismo archivo aplicadas a la vez: una crea y la otra no crea nada")]
    public async Task Dos_Planillas_Del_Mismo_Archivo_Crean_Una_Sola_Vez()
    {
        var (a, b) = (Codigo(), Codigo());
        var primeraPlanilla = await PrepararCategoriasAsync(a, b);
        var segundaPlanilla = await PrepararCategoriasAsync(a, b);

        // La primera se detiene antes de crear; la segunda crea y confirma mientras tanto.
        var compuerta = AlCrearCategoria("pla-c-mismo-archivo");
        var primera = Task.Run(() => AplicarAsync(primeraPlanilla, compuerta));
        await compuerta.Reached.Task.WaitAsync(TimeSpan.FromSeconds(60));
        var segunda = await Task.Run(() => AplicarAsync(segundaPlanilla)).WaitAsync(TimeSpan.FromSeconds(60));
        Assert.True(segunda.Lote != null, segunda.Error);

        // Al seguir, la primera choca con lo creado (mismo código) y no crea nada: su transacción se deshace entera.
        compuerta.Release.TrySetResult();
        var resultado = await primera.WaitAsync(TimeSpan.FromSeconds(90));
        Assert.Null(resultado.Lote);
        Assert.False(string.IsNullOrEmpty(resultado.Error));
        Assert.Equal(1, await CategoriasAsync(a));
        Assert.Equal(1, await CategoriasAsync(b));
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoAsync(segundaPlanilla));
        Assert.Equal(EstadoImportacionLote.Simulado, await EstadoAsync(primeraPlanilla));
        Assert.Equal(0, await LeerAsync(db => db.ImportacionLoteItems.CountAsync(i => i.ImportacionLoteId == primeraPlanilla && i.Aplicado)));

        // Aplicada otra vez, ahora con los datos de hoy, cada fila es un conflicto y sigue sin crear nada.
        var (lote, error) = await AplicarAsync(primeraPlanilla);
        Assert.Null(lote);
        Assert.False(string.IsNullOrEmpty(error));
        Assert.Equal(1, await CategoriasAsync(a));
        Assert.Equal(1, await CategoriasAsync(b));
        Assert.Equal(2, await LeerAsync(db => db.ImportacionLoteItems.CountAsync(i => i.ImportacionLoteId == primeraPlanilla
            && (i.Accion == AccionImportacionItem.Conflicto || i.Accion == AccionImportacionItem.Error))));
        Assert.Equal(EstadoImportacionLote.Simulado, await EstadoAsync(primeraPlanilla));
    }
}
