using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.Tests.Integration;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// Medición, no regresión: corre solo con QA_PLANILLA_UNICA_PERF=1 y el gate de los harness de SQL Server (QA_RELEASE_TURNO=1 +
// QA_FIN_CONC_SQL con catálogo "qa_fin_conc*"; crea y borra su propio catálogo "<base>_uperf"). Ningún workflow la corre.

public sealed class PlanillaUnicaRendimientoSqlServerFactAttribute : FactAttribute
{
    public PlanillaUnicaRendimientoSqlServerFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("QA_PLANILLA_UNICA_PERF") != "1")
            Skip = "Medición: requiere QA_PLANILLA_UNICA_PERF=1.";
        else if (ConcEnv.SkipReason() is { } motivo)
            Skip = motivo;
    }
}

public sealed class PlanillaUnicaRendimientoSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_uperf";
}

/// <summary>
/// Q-38 y Q-43: cuánto tarda la planilla única en SQL Server con 3.334 clientes sintéticos (el tamaño de la carga real) y qué le pasa,
/// mientras tanto, al listado de clientes que alguien abre desde otra conexión. Por paso: el tiempo; cuántas lecturas del listado
/// (<see cref="IClienteService.SearchPagedAsync"/>, la primera página, como <c>Clientes/Index</c>) se hicieron y cuánto esperó la más
/// lenta; los bloqueos que la transacción tuvo sobre la tabla Clientes (<c>sys.dm_tran_locks</c>, muestreado) y si alguno se escaló a
/// bloqueo de tabla (<c>index_lock_promotion_count</c>); y, si una lectura espera, qué espera y la sentencia de quién la bloquea
/// (<c>sys.dm_exec_requests</c>). Los pasos «Deshacer» también se miden: dan de baja o vuelven atrás los 3.334.
/// Con o sin RCSI, según <c>QA_FIN_CONC_RCSI</c>.
/// </summary>
/// <remarks>
/// <c>$env:QA_PLANILLA_UNICA_PERF='1'; $env:QA_RELEASE_TURNO='1'; $env:QA_FIN_CONC_RCSI='0'; $env:QA_FIN_CONC_SQL='Server=(localdb)\MSSQLLocalDB;Database=qa_fin_conc_perf;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true';
/// dotnet test --filter "FullyQualifiedName~PlanillaUnicaRendimientoSqlServerTests" --logger "console;verbosity=detailed"</c>
/// </remarks>
public class PlanillaUnicaRendimientoSqlServerTests
{
    private const int Clientes = 3_334;
    private readonly ITestOutputHelper _salida;

    public PlanillaUnicaRendimientoSqlServerTests(ITestOutputHelper salida) => _salida = salida;

    private sealed record Medicion(
        string Paso, TimeSpan Tiempo, int Lecturas, double LecturaMasLenta, int LecturasDeMasDeUnSegundo, IReadOnlyList<string> ErroresDeLectura,
        int MaxBloqueosDeFila, string BloqueoDeTabla, long Escalados, string Esperas);

    [PlanillaUnicaRendimientoSqlServerFact]
    public async Task TresMilClientes_EnSqlServer_TiemposYBloqueosDelListado()
    {
        // Sin IClassFixture: xUnit crearía la base aunque la medición esté omitida.
        var fx = new PlanillaUnicaRendimientoSqlHostFixture();
        await fx.InitializeAsync();
        try
        {
            await MedirAsync(fx);
        }
        finally
        {
            await fx.DisposeAsync();
        }
    }

    private async Task MedirAsync(PlanillaUnicaRendimientoSqlHostFixture fx)
    {
        var p = new PlanillaUnicaPrueba(() => fx.Services);
        var inicial = PlanillaUnicaRendimientoTests.PlanillaDeClientes(Clientes, "Ciudad");
        var cambio = PlanillaUnicaRendimientoTests.PlanillaDeClientes(Clientes, "Otra ciudad");
        _salida.WriteLine($"SQL Server, RCSI {(fx.RcsiActivo ? "ON" : "OFF")}. Archivo: {Clientes:N0} filas, {inicial.Length / 1024:N0} KB.");
        // Unos clientes de antes, para que el listado tenga qué mostrar mientras la planilla corre.
        for (var i = 0; i < 30; i++)
            await p.ClienteAsync();

        var mediciones = new List<Medicion>();
        mediciones.Add(await MedirPasoAsync(fx, "Listado solo (referencia)", () => Task.Delay(TimeSpan.FromSeconds(3)).ContinueWith(_ => 0)));

        async Task<int> SubirAsync(string paso, byte[] archivo)
        {
            int? lote = null;
            string? error = null;
            mediciones.Add(await MedirPasoAsync(fx, paso, async () => { (lote, error) = await p.SubirAsync(EntidadMaestra.Cliente, archivo); return 0; }));
            Assert.True(lote != null, error);
            return lote!.Value;
        }

        var altas = await SubirAsync("Vista previa de la carga inicial (3.334 altas)", inicial);
        var vista = await p.VerAsync(altas);
        Assert.True(vista.SePuedeAplicar, string.Join(" | ", vista.AltasRechazadas.Take(3).SelectMany(f => f.Errores).Select(e => e.Texto)));
        Assert.Equal(Clientes, vista.ParaCrear.Count);

        mediciones.Add(await MedirPasoAsync(fx, "Aplicar la carga inicial", async () =>
        {
            var (aplicada, error) = await p.AplicarAsync(altas);
            Assert.True(aplicada != null, error);
            Assert.Equal(Clientes, aplicada!.Creados);
            return 0;
        }));

        var otraVez = await SubirAsync("Vista previa de la misma planilla otra vez (3.334 sin cambios)", inicial);
        Assert.Equal(Clientes, (await p.VerAsync(otraVez)).SinCambios.Count);

        var cambios = await SubirAsync("Vista previa de un cambio en todos (3.334 por documento)", cambio);
        Assert.Equal(Clientes, (await p.VerAsync(cambios)).ACambiar.Count);
        mediciones.Add(await MedirPasoAsync(fx, "Aplicar el cambio en todos", async () =>
        {
            var (modificada, error) = await p.AplicarAsync(cambios);
            Assert.True(modificada != null, error);
            Assert.Equal(Clientes, modificada!.Modificados);
            return 0;
        }));
        Assert.Equal(Clientes, await p.LeerAsync(db => db.Clientes.CountAsync(c => c.Localidad == "Otra ciudad")));

        mediciones.Add(await MedirPasoAsync(fx, "Deshacer el cambio (3.334 vuelven a sus datos de antes)", async () =>
        {
            var (exitoso, mensaje) = await p.DeshacerAsync(cambios);
            Assert.True(exitoso, mensaje);
            return 0;
        }));
        mediciones.Add(await MedirPasoAsync(fx, "Deshacer la carga inicial (3.334 dados de baja)", async () =>
        {
            var (exitoso, mensaje) = await p.DeshacerAsync(altas);
            Assert.True(exitoso, mensaje);
            return 0;
        }));
        Assert.Equal(0, await p.LeerAsync(db => db.Clientes.CountAsync(c => !c.IsDeleted && c.Nombre == "Persona")));

        _salida.WriteLine("");
        _salida.WriteLine("Paso | Tiempo | Lecturas del listado | La más lenta | > 1 s | Errores de lectura | Máx. bloqueos de fila en Clientes | Bloqueo de tabla | Escalados");
        foreach (var m in mediciones)
            _salida.WriteLine($"{m.Paso} | {m.Tiempo.TotalSeconds:N1} s | {m.Lecturas} | {m.LecturaMasLenta:N1} s | {m.LecturasDeMasDeUnSegundo} | "
                              + $"{(m.ErroresDeLectura.Count == 0 ? "-" : string.Join("; ", m.ErroresDeLectura.Distinct()))} | {m.MaxBloqueosDeFila:N0} | {m.BloqueoDeTabla} | {m.Escalados}");

        Assert.All(mediciones, m => Assert.Empty(m.ErroresDeLectura));
        Assert.All(mediciones, m => Assert.True(m.Tiempo < TimeSpan.FromSeconds(60), $"{m.Paso}: {m.Tiempo.TotalSeconds:N1} s"));
    }

    /// <summary>
    /// Corre el paso mientras, desde otras conexiones, se lee el listado de clientes cada 250 ms y se muestrean los bloqueos sobre la
    /// tabla Clientes cada 200 ms.
    /// </summary>
    private async Task<Medicion> MedirPasoAsync(PlanillaUnicaRendimientoSqlHostFixture fx, string paso, Func<Task<int>> accion)
    {
        using var fin = new CancellationTokenSource();
        var latencias = new List<double>();
        var errores = new List<string>();
        var lector = Task.Run(async () =>
        {
            while (!fin.IsCancellationRequested)
            {
                var reloj = Stopwatch.StartNew();
                try
                {
                    using var scope = fx.Services.CreateScope();
                    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.SetCommandTimeout(TimeSpan.FromSeconds(180));
                    await scope.ServiceProvider.GetRequiredService<IClienteService>().SearchPagedAsync(soloActivos: true, page: 1, pageSize: 25);
                    lock (latencias)
                        latencias.Add(reloj.Elapsed.TotalSeconds);
                }
                catch (Exception ex)
                {
                    lock (errores)
                        errores.Add($"{ex.GetType().Name} tras {reloj.Elapsed.TotalSeconds:N1} s: {(ex.Message.Length > 160 ? ex.Message[..160] : ex.Message)}");
                }
                try
                {
                    await Task.Delay(250, fin.Token);
                }
                catch (OperationCanceledException)
                {
                }
            }
        });

        var maxFilas = 0;
        var tabla = new SortedSet<string>(StringComparer.Ordinal);
        var bloqueadas = new SortedSet<string>(StringComparer.Ordinal);
        var muestreo = Task.Run(async () =>
        {
            await using var c = new SqlConnection(fx.ConnectionString);
            await c.OpenAsync();
            await using var cmd = new SqlCommand("""
                SELECT l.resource_type, l.request_mode, l.request_status, COUNT(*)
                FROM sys.dm_tran_locks l
                WHERE l.resource_database_id = DB_ID() AND l.request_session_id <> @@SPID
                  AND (l.resource_associated_entity_id = OBJECT_ID(N'Clientes')
                       OR l.resource_associated_entity_id IN (SELECT p.hobt_id FROM sys.partitions p WHERE p.object_id = OBJECT_ID(N'Clientes')))
                GROUP BY l.resource_type, l.request_mode, l.request_status
                """, c);
            // Quién tiene un bloqueo de tabla (no de intención) y con qué sentencia.
            await using var quien = new SqlCommand("""
                SELECT l.request_mode, l.request_status, ISNULL(LEFT(LTRIM(t.text), 90), '?')
                FROM sys.dm_tran_locks l
                LEFT JOIN sys.dm_exec_connections c ON c.session_id = l.request_session_id
                OUTER APPLY sys.dm_exec_sql_text(c.most_recent_sql_handle) t
                WHERE l.resource_database_id = DB_ID() AND l.resource_type = 'OBJECT' AND l.request_session_id <> @@SPID
                  AND l.resource_associated_entity_id = OBJECT_ID(N'Clientes') AND l.request_mode NOT IN ('IS', 'IX', 'Sch-S')
                """, c);
            // Quién espera un bloqueo en esta base, y la última sentencia de quien lo bloquea.
            await using var esperas = new SqlCommand("""
                SELECT DISTINCT r.wait_type, ISNULL(LEFT(LTRIM(t.text), 90), '?')
                FROM sys.dm_exec_requests r
                LEFT JOIN sys.dm_exec_connections c ON c.session_id = r.blocking_session_id
                OUTER APPLY sys.dm_exec_sql_text(c.most_recent_sql_handle) t
                WHERE r.database_id = DB_ID() AND r.blocking_session_id > 0 AND r.session_id <> @@SPID
                """, c);
            while (!fin.IsCancellationRequested)
            {
                var filas = 0;
                var deTabla = false;
                await using (var r = await cmd.ExecuteReaderAsync())
                    while (await r.ReadAsync())
                    {
                        var (tipo, modo, estado, cantidad) = (r.GetString(0).Trim(), r.GetString(1), r.GetString(2), r.GetInt32(3));
                        if (tipo == "KEY" && estado == "GRANT" && modo is "X" or "U")
                            filas += cantidad;
                        deTabla |= tipo == "OBJECT" && modo is not ("IS" or "IX" or "Sch-S");
                    }
                if (deTabla)
                    await using (var r = await quien.ExecuteReaderAsync())
                        while (await r.ReadAsync())
                            tabla.Add($"{r.GetString(0)} {r.GetString(1)} («{string.Join(' ', r.GetString(2).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))}…»)");
                await using (var r = await esperas.ExecuteReaderAsync())
                    while (await r.ReadAsync())
                        bloqueadas.Add($"{r.GetString(0)} por «{string.Join(' ', r.GetString(1).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))}…»");
                maxFilas = Math.Max(maxFilas, filas);
                try
                {
                    await Task.Delay(200, fin.Token);
                }
                catch (OperationCanceledException)
                {
                }
            }
        });

        var escaladosAntes = await EscaladosAsync(fx);
        var tiempo = Stopwatch.StartNew();
        await accion();
        tiempo.Stop();
        fin.Cancel();
        await Task.WhenAll(lector, muestreo).WaitAsync(TimeSpan.FromSeconds(240));
        var escalados = await EscaladosAsync(fx) - escaladosAntes;

        var medicion = new Medicion(paso, tiempo.Elapsed, latencias.Count, latencias.DefaultIfEmpty(0).Max(), latencias.Count(l => l > 1),
            errores, maxFilas, tabla.Count == 0 ? "no" : string.Join(", ", tabla), escalados, bloqueadas.Count == 0 ? "-" : string.Join("; ", bloqueadas));
        _salida.WriteLine($"{paso}: {tiempo.Elapsed.TotalSeconds:N1} s; listado: {medicion.Lecturas} lecturas, la más lenta {medicion.LecturaMasLenta:N1} s, "
                          + $"{medicion.LecturasDeMasDeUnSegundo} de más de 1 s; bloqueos de fila (X/U) en Clientes: hasta {maxFilas:N0}; "
                          + $"bloqueo de tabla: {medicion.BloqueoDeTabla}; escalados: {escalados}; esperas: {medicion.Esperas}");
        return medicion;
    }

    /// <summary>Cuántas veces SQL Server escaló a bloqueo de tabla en Clientes (acumulado desde que cargó sus metadatos).</summary>
    private static async Task<long> EscaladosAsync(PlanillaUnicaRendimientoSqlHostFixture fx)
    {
        await using var c = new SqlConnection(fx.ConnectionString);
        await c.OpenAsync();
        await using var cmd = new SqlCommand(
            "SELECT ISNULL(SUM(CAST(index_lock_promotion_count AS bigint)), 0) FROM sys.dm_db_index_operational_stats(DB_ID(), OBJECT_ID(N'Clientes'), NULL, NULL)", c);
        return (long)(await cmd.ExecuteScalarAsync())!;
    }
}
