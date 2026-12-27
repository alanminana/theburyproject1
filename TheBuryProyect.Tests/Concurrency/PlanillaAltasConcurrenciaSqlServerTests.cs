using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.ImportacionMaestros;
using TheBuryProject.Services.Interfaces;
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
// PLA-C-02/03 prueban el camino de «Dar de alta», que sigue para las planillas de altas que ya se subieron. La pantalla usa la
// planilla única («Subir planilla», Q-43), que crea y modifica en la misma transacción:
//  - [PLA-U-01] Dos «Aplicar» simultáneos de la misma planilla (una fila que crea y una que modifica): se aplica una sola vez.
//  - [PLA-U-02] Dos planillas que crean el mismo código a la vez: una crea; la otra no aplica nada y, subida otra vez, queda en
//    conflicto (el índice único del código frena su alta en SQL Server).
//  - [PLA-U-03] Lo mismo con el CUIT real de un proveedor (índice único filtrado: el provisional queda fuera).
//  - [PLA-U-04] «Aplicar» mientras otro usuario edita uno de sus registros: espera, ve el cambio, queda en conflicto y no aplica
//    nada (ni las otras filas que modificaban ni las que creaban).
//  - [PLA-U-05] «Deshacer» mientras alguien usa lo que la planilla creó (un producto nuevo en la categoría creada): no deshace nada.
//  - [PLA-U-06] «Aplicar» víctima de un deadlock al guardar una fila: no aplica nada, ni las filas que siguen (no se guardan fuera
//    de la transacción revertida).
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

    // ---- Planilla única («Subir planilla», Q-43) --------------------------------------------------------------------------

    private const string MensajeUnicaFallida = "No se pudo aplicar la planilla y no se cambió nada. Intentá de nuevo en unos minutos.";
    private const string CambioUnaFila = "Desde la vista previa cambió algo: una fila ya no se puede aplicar.";

    private PlanillaUnicaPrueba Unica => new(() => _fx.Services);

    /// <summary>Sube la planilla única con esas filas (desde la fila 2) y devuelve el Id de su vista previa, lista para aplicar.</summary>
    private async Task<int> SubirUnicaAsync(EntidadMaestra entidad, params IReadOnlyList<string>[] filas)
    {
        var p = Unica;
        var (loteId, error) = await p.SubirAsync(entidad, PlanillaUnicaPrueba.Csv(entidad, filas));
        Assert.True(loteId != null, error);
        var vista = await p.VerAsync(loteId!.Value);
        Assert.True(vista.SePuedeAplicar, string.Join(" | ", vista.Altas.SelectMany(a => a.Errores).Select(e => e.Texto)
            .Concat(vista.Modificaciones.Select(m => m.Mensaje ?? string.Empty))));
        return loteId.Value;
    }

    private async Task<(ImportacionLote? Lote, string? Error)> AplicarUnicaAsync(int loteId, GatePlan? compuerta = null)
    {
        ConcGateInterceptor.Plan.Value = compuerta;
        try
        {
            return await Unica.AplicarAsync(loteId);
        }
        finally
        {
            ConcGateInterceptor.Plan.Value = null;
        }
    }

    private Task<string> NombreCategoriaAsync(int id) =>
        LeerAsync(db => db.Categorias.IgnoreQueryFilters().Where(c => c.Id == id).Select(c => c.Nombre).SingleAsync());

    private Task<int> AplicadasAsync(int loteId) =>
        LeerAsync(db => db.ImportacionLoteItems.CountAsync(i => i.ImportacionLoteId == loteId && i.Aplicado));

    [SqlServerConcFact(DisplayName = "T6 [PLA-U-01] planilla unica: dos «Aplicar» simultaneos de la misma planilla: se aplica una sola vez")]
    public async Task Unica_Dos_Aplicar_Simultaneos_Se_Aplica_Una_Sola_Vez()
    {
        var p = Unica;
        var existente = await p.CategoriaAsync();
        var nueva = Codigo();
        var bajada = (await p.BajarAsync(EntidadMaestra.Categoria, existente.Id)).Single();
        var loteId = await SubirUnicaAsync(EntidadMaestra.Categoria,
            PlanillaUnicaPrueba.Con(EntidadMaestra.Categoria, bajada, ("Nombre", "Cambiada " + nueva)),
            PlanillaUnicaPrueba.Fila(EntidadMaestra.Categoria, ("Codigo", nueva), ("Nombre", "Cat " + nueva)));

        // El primero se detiene con la planilla tomada y la modificación hecha, dentro de su transacción, antes de crear la categoría.
        var compuerta = AlCrearCategoria("pla-u-aplicar");
        var primero = Task.Run(() => AplicarUnicaAsync(loteId, compuerta));
        await compuerta.Reached.Task.WaitAsync(TimeSpan.FromSeconds(60));

        var segundo = Task.Run(() => AplicarUnicaAsync(loteId));
        await Task.Delay(TimeSpan.FromSeconds(2));
        Assert.False(segundo.IsCompleted, "El segundo «Aplicar» tenía que esperar la planilla tomada por el primero.");

        compuerta.Release.TrySetResult();
        var resultados = await Task.WhenAll(primero, segundo).WaitAsync(TimeSpan.FromSeconds(90));

        Assert.True(resultados[0].Lote is { Creados: 1, Modificados: 1 }, resultados[0].Error);
        Assert.Null(resultados[1].Lote);
        Assert.Equal(PrecioService.MensajePlanillaYaUsada, resultados[1].Error);
        Assert.Equal(1, await CategoriasAsync(nueva));
        Assert.Equal("Cambiada " + nueva, await NombreCategoriaAsync(existente.Id));
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoAsync(loteId));
        Assert.Equal(2, await AplicadasAsync(loteId));
    }

    /// <summary>
    /// Dos planillas que crean el mismo registro, aplicadas a la vez. La primera se detiene justo antes de crearlo (ya controló que su
    /// clave no existía) y la segunda lo crea y confirma mientras tanto. Al seguir, la primera choca con el índice único de SQL Server:
    /// no aplica nada (tampoco su otra fila) y la planilla sigue sin aplicar. Aplicada otra vez, con los datos de hoy, la fila repetida
    /// queda en conflicto («cambió desde la vista previa») y sigue sin aplicar nada.
    /// </summary>
    private async Task DosPlanillasConLaMismaClaveAsync(
        EntidadMaestra entidad, string tabla, IReadOnlyList<string> repetida, IReadOnlyList<string> propia,
        Func<AppDbContext, Task<int>> cuantasRepetida, Func<AppDbContext, Task<int>> cuantasPropia)
    {
        var primera = await SubirUnicaAsync(entidad, repetida, propia); // fila 2: la repetida; fila 3: la que es solo suya
        var segunda = await SubirUnicaAsync(entidad, repetida);

        var compuerta = new GatePlan("pla-u-" + tabla, sql => sql.Contains($"INSERT INTO [{tabla}]") || sql.Contains($"MERGE [{tabla}]"));
        var aplicarPrimera = Task.Run(() => AplicarUnicaAsync(primera, compuerta));
        await compuerta.Reached.Task.WaitAsync(TimeSpan.FromSeconds(60));
        var (lote, error) = await Task.Run(() => AplicarUnicaAsync(segunda)).WaitAsync(TimeSpan.FromSeconds(60));
        Assert.True(lote is { Creados: 1 }, error);

        compuerta.Release.TrySetResult();
        var resultado = await aplicarPrimera.WaitAsync(TimeSpan.FromSeconds(90));
        Assert.Null(resultado.Lote);
        Assert.Equal(MensajeUnicaFallida, resultado.Error);
        Assert.Equal(1, await LeerAsync(cuantasRepetida));
        Assert.Equal(0, await LeerAsync(cuantasPropia));
        Assert.Equal(EstadoImportacionLote.Simulado, await EstadoAsync(primera));
        Assert.Equal(0, await AplicadasAsync(primera));

        (lote, error) = await AplicarUnicaAsync(primera);
        Assert.Null(lote);
        Assert.StartsWith(CambioUnaFila, error);
        var fila = Assert.Single((await Unica.VerAsync(primera)).Altas, a => a.Fila == 2);
        Assert.Equal(AccionImportacionItem.Conflicto, fila.Accion);
        Assert.Contains(fila.Errores, e => e.Mensaje == PlanillaService.MensajeCambioDesdeVistaPrevia);
        Assert.Equal(1, await LeerAsync(cuantasRepetida));
        Assert.Equal(0, await LeerAsync(cuantasPropia));
        Assert.Equal(EstadoImportacionLote.Simulado, await EstadoAsync(primera));
        Assert.Equal(0, await AplicadasAsync(primera));
    }

    [SqlServerConcFact(DisplayName = "T6 [PLA-U-02] planilla unica: dos planillas que crean el mismo codigo a la vez: una crea y la otra queda en conflicto sin aplicar nada")]
    public async Task Unica_Dos_Planillas_Con_El_Mismo_Codigo_Una_Sola_Entra()
    {
        var (repetido, propio) = (Codigo(), Codigo());
        await DosPlanillasConLaMismaClaveAsync(EntidadMaestra.Categoria, "Categorias",
            PlanillaUnicaPrueba.Fila(EntidadMaestra.Categoria, ("Codigo", repetido), ("Nombre", "Cat " + repetido)),
            PlanillaUnicaPrueba.Fila(EntidadMaestra.Categoria, ("Codigo", propio), ("Nombre", "Cat " + propio)),
            db => db.Categorias.CountAsync(c => c.Codigo == repetido && !c.IsDeleted),
            db => db.Categorias.IgnoreQueryFilters().CountAsync(c => c.Codigo == propio));
    }

    [SqlServerConcFact(DisplayName = "T6 [PLA-U-03] planilla unica: dos planillas que crean el mismo CUIT real a la vez: una crea y la otra queda en conflicto sin aplicar nada")]
    public async Task Unica_Dos_Planillas_Con_El_Mismo_Cuit_Real_Una_Sola_Entra()
    {
        var (repetido, propio) = ("Repetido " + Codigo() + " SA", "Propio " + Codigo() + " SA");
        await DosPlanillasConLaMismaClaveAsync(EntidadMaestra.Proveedor, "Proveedores",
            PlanillaUnicaPrueba.Fila(EntidadMaestra.Proveedor, ("Cuit", PlanillaUnicaPrueba.CuitValido()), ("RazonSocial", repetido)),
            PlanillaUnicaPrueba.Fila(EntidadMaestra.Proveedor, ("Cuit", PlanillaUnicaPrueba.CuitValido()), ("RazonSocial", propio)),
            db => db.Proveedores.CountAsync(x => x.RazonSocial == repetido && !x.IsDeleted),
            db => db.Proveedores.IgnoreQueryFilters().CountAsync(x => x.RazonSocial == propio));
    }

    [SqlServerConcFact(DisplayName = "T6 [PLA-U-04] planilla unica: «Aplicar» mientras otro usuario edita el mismo registro: conflicto y no se aplica nada")]
    public async Task Unica_Aplicar_Mientras_Otro_Edita_El_Mismo_Registro_No_Aplica_Nada()
    {
        var p = Unica;
        var (porClave, editada) = (await p.CategoriaAsync(), await p.CategoriaAsync());
        var nombreAntes = porClave.Nombre;
        var nueva = Codigo();
        var bajada = (await p.BajarAsync(EntidadMaestra.Categoria, editada.Id)).Single();
        var loteId = await SubirUnicaAsync(EntidadMaestra.Categoria,
            PlanillaUnicaPrueba.Fila(EntidadMaestra.Categoria, ("Codigo", porClave.Codigo), ("Nombre", "Por clave " + nueva)),
            PlanillaUnicaPrueba.Con(EntidadMaestra.Categoria, bajada, ("Nombre", "Por la planilla " + nueva)),
            PlanillaUnicaPrueba.Fila(EntidadMaestra.Categoria, ("Codigo", nueva), ("Nombre", "Cat " + nueva)));

        // Otro usuario guarda la categoría desde su pantalla (el servicio de siempre) y su transacción sigue abierta.
        using var edicion = _fx.Services.CreateScope();
        var db = edicion.ServiceProvider.GetRequiredService<AppDbContext>();
        var tx = await db.Database.BeginTransactionAsync();
        var cambio = await db.Categorias.AsNoTracking().SingleAsync(c => c.Id == editada.Id);
        cambio.Nombre = "Editada a mano " + nueva;
        await edicion.ServiceProvider.GetRequiredService<ICategoriaService>().UpdateAsync(cambio);

        var aplicar = Task.Run(() => AplicarUnicaAsync(loteId));
        await Task.Delay(TimeSpan.FromSeconds(2));
        Assert.False(aplicar.IsCompleted, "«Aplicar» tenía que esperar la edición en curso del mismo registro.");

        // Al confirmar, Calidad de datos revalida la categoría editada: puede esperar a que «Aplicar» termine (no al revés).
        var confirmar = tx.CommitAsync();
        var (lote, error) = await aplicar.WaitAsync(TimeSpan.FromSeconds(90));
        await confirmar.WaitAsync(TimeSpan.FromSeconds(90));
        await tx.DisposeAsync();

        Assert.Null(lote);
        Assert.Equal(CambioUnaFila + " No se aplicó nada: abajo está el motivo de cada una.", error);
        Assert.Equal("Editada a mano " + nueva, await NombreCategoriaAsync(editada.Id));
        Assert.Equal(nombreAntes, await NombreCategoriaAsync(porClave.Id));
        Assert.Equal(0, await CategoriasAsync(nueva));
        Assert.Equal(EstadoImportacionLote.Simulado, await EstadoAsync(loteId));
        Assert.Equal(0, await AplicadasAsync(loteId));
        var vista = await p.VerAsync(loteId);
        var enConflicto = Assert.Single(vista.Modificaciones, m => m.Fila == 3);
        // Sin RCSI, «Aplicar» espera para leerla y ve la versión nueva; con RCSI la lee de antes y lo frena la versión al guardar.
        Assert.True(enConflicto.Accion is AccionImportacionItem.ConflictoVersion or AccionImportacionItem.Error,
            $"{enConflicto.Accion}: {enConflicto.Mensaje}");
        Assert.Contains("modific", enConflicto.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [SqlServerConcFact(DisplayName = "T6 [PLA-U-05] planilla unica: «Deshacer» mientras se usa lo que creo: no se deshace nada")]
    public async Task Unica_Deshacer_Mientras_Se_Usa_Lo_Creado_No_Deshace_Nada()
    {
        var p = Unica;
        var modificada = await p.CategoriaAsync();
        var marca = await p.MarcaAsync();
        var nueva = Codigo();
        var bajada = (await p.BajarAsync(EntidadMaestra.Categoria, modificada.Id)).Single();
        var loteId = await SubirUnicaAsync(EntidadMaestra.Categoria,
            PlanillaUnicaPrueba.Con(EntidadMaestra.Categoria, bajada, ("Nombre", "Por la planilla " + nueva)),
            PlanillaUnicaPrueba.Fila(EntidadMaestra.Categoria, ("Codigo", nueva), ("Nombre", "Cat " + nueva)));
        var (aplicado, error) = await AplicarUnicaAsync(loteId);
        Assert.True(aplicado is { Creados: 1, Modificados: 1 }, error);
        var creada = await LeerAsync(db => db.Categorias.AsNoTracking().SingleAsync(c => c.Codigo == nueva));

        // «Deshacer» se detiene con todo controlado (lo creado todavía sin usar) y lo modificado ya vuelto atrás, justo antes de dar de
        // baja la categoría creada.
        var compuerta = new GatePlan("pla-u-deshacer", sql => sql.Contains("UPDATE [Categorias]") && sql.Contains("[IsDeleted]"));
        var deshacer = Task.Run(async () =>
        {
            ConcGateInterceptor.Plan.Value = compuerta;
            try
            {
                return await p.DeshacerAsync(loteId);
            }
            finally
            {
                ConcGateInterceptor.Plan.Value = null;
            }
        });
        await compuerta.Reached.Task.WaitAsync(TimeSpan.FromSeconds(60));

        // Mientras tanto, otro usuario da de alta un producto en la categoría nueva. El producto queda guardado enseguida; la
        // revalidación de Calidad de datos que sigue al guardado puede esperar a que «Deshacer» termine.
        var producto = Codigo();
        var uso = Task.Run(() => p.ProductoAsync(creada, marca, x => x.Codigo = producto));
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        while (!await LeerAsync(db => db.Productos.AnyAsync(x => x.Codigo == producto)))
        {
            Assert.True(reloj.Elapsed < TimeSpan.FromSeconds(60) && !uso.IsFaulted, "El producto nuevo no se llegó a guardar.");
            await Task.Delay(200);
        }

        compuerta.Release.TrySetResult();
        var (exitoso, mensaje) = await deshacer.WaitAsync(TimeSpan.FromSeconds(90));
        await uso.WaitAsync(TimeSpan.FromSeconds(90));

        Assert.False(exitoso, mensaje);
        Assert.StartsWith("No se deshizo: una fila no se puede deshacer", mensaje);
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoAsync(loteId));
        Assert.False(await LeerAsync(db => db.Categorias.IgnoreQueryFilters().Where(c => c.Id == creada.Id).Select(c => c.IsDeleted).SingleAsync()));
        Assert.Equal("Por la planilla " + nueva, await NombreCategoriaAsync(modificada.Id));
        var bloqueo = Assert.Single((await p.VerAsync(loteId)).Deshacer!.Bloqueos);
        Assert.Equal((3, "Ya se usó: tiene productos."), (bloqueo.Fila, bloqueo.Motivo));
    }

    /// <summary>
    /// La base elige a «Aplicar» como víctima de un deadlock al guardar una fila y revierte su transacción. Lo que sigue (otra fila que
    /// modifica y una que crea) no se guarda fuera de ella: no queda nada aplicado y la planilla sigue sin aplicar.
    /// </summary>
    [SqlServerConcFact(DisplayName = "T6 [PLA-U-06] planilla unica: «Aplicar» victima de un deadlock: no se aplica nada, tampoco las filas que siguen")]
    public async Task Unica_Aplicar_Victima_De_Un_Deadlock_No_Aplica_Nada()
    {
        var p = Unica;
        var (disputada, siguiente) = (await p.CategoriaAsync(), await p.CategoriaAsync());
        var nueva = Codigo();
        var bajadas = await p.BajarAsync(EntidadMaestra.Categoria, disputada.Id, siguiente.Id);
        IReadOnlyList<string> Bajada(int id) => bajadas.Single(f => PlanillaUnicaPrueba.Celda(EntidadMaestra.Categoria, f, PlanillaUnica.ClaveId) == id.ToString());
        var loteId = await SubirUnicaAsync(EntidadMaestra.Categoria,
            PlanillaUnicaPrueba.Con(EntidadMaestra.Categoria, Bajada(disputada.Id), ("Nombre", "Disputada " + nueva)),
            PlanillaUnicaPrueba.Con(EntidadMaestra.Categoria, Bajada(siguiente.Id), ("Nombre", "Siguiente " + nueva)),
            PlanillaUnicaPrueba.Fila(EntidadMaestra.Categoria, ("Codigo", nueva), ("Nombre", "Cat " + nueva)));

        // «Aplicar» toma la planilla (queda bloqueada su fila en ImportacionLotes) y se detiene justo antes de guardar la primera categoría.
        var compuerta = new GatePlan("pla-u-deadlock", sql => sql.Contains("UPDATE [Categorias]"));
        var aplicar = Task.Run(() => AplicarUnicaAsync(loteId, compuerta));
        await compuerta.Reached.Task.WaitAsync(TimeSpan.FromSeconds(60));

        // Otra sesión, con más prioridad ante un deadlock, toma esa categoría y pide la fila de la planilla: queda esperando a «Aplicar».
        using var otra = _fx.Services.CreateScope();
        var db = otra.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SET DEADLOCK_PRIORITY HIGH");
        await db.Categorias.Where(c => c.Id == disputada.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Descripcion, "Tomada por otro"));
        var cruce = db.ImportacionLotes.Where(l => l.Id == loteId).ExecuteUpdateAsync(s => s.SetProperty(l => l.UpdatedBy, "otro"));
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        while (await LeerAsync(c => c.Database.SqlQuery<int>(
                   $"SELECT COUNT(*) AS [Value] FROM sys.dm_exec_requests WHERE blocking_session_id = {compuerta.Spid}").SingleAsync()) == 0)
        {
            Assert.True(reloj.Elapsed < TimeSpan.FromSeconds(60) && !cruce.IsCompleted,
                $"La otra sesión tenía que esperar a «Aplicar». {cruce.Exception?.GetBaseException().Message}");
            await Task.Delay(200);
        }

        // Al seguir, «Aplicar» pide la categoría: deadlock, y la base revierte la transacción de «Aplicar». La otra sesión sigue y
        // termina enseguida: nada frena lo que «Aplicar» intente después.
        compuerta.Release.TrySetResult();
        await cruce.WaitAsync(TimeSpan.FromSeconds(90));
        await tx.RollbackAsync();
        var (lote, error) = await aplicar.WaitAsync(TimeSpan.FromSeconds(90));

        // Todo junto, para que una falla muestre qué quedó guardado y qué dijo cada fila.
        Assert.Null(lote);
        var real = (error, await NombreCategoriaAsync(disputada.Id), await NombreCategoriaAsync(siguiente.Id), await CategoriasAsync(nueva),
            await EstadoAsync(loteId), await AplicadasAsync(loteId));
        var filas = (await p.VerAsync(loteId)).Modificaciones.Select(m => $"{m.Fila}:{m.Accion}:{m.Mensaje}");
        Assert.True(real == (MensajeUnicaFallida, disputada.Nombre, siguiente.Nombre, 0, EstadoImportacionLote.Simulado, 0),
            $"{real} || {string.Join(" || ", filas)}");
    }
}
