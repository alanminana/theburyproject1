using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// Fase 4.8 — traslados de dólares billete entre cajas, con SERVICIOS REALES contra SQL Server real.
//
// Enviar, recibir y anular toman el MISMO bloqueo de la apertura que el cierre; recibir y anular además bloquean la fila del traslado y la
// releen bajo ese bloqueo. Se verifica que:
//  * una recepción y una anulación simultáneas nunca resuelven dos veces el mismo traslado (en ambos órdenes);
//  * con el cierre de la caja de origen en curso, el envío espera y se rechaza sin dejar nada;
//  * con un envío en vuelo, el cierre de la caja de origen espera e incorpora el egreso en dólares.
// Mismo gate que el resto del harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL con catálogo «qa_fin_conc*». Catálogo propio «<base>_usdtras».
// Un deadlock, un timeout o una operación colgada nunca cuentan como rechazo ni como PASS.
// ---------------------------------------------------------------------------------------------

public sealed class TrasladosDolaresSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_usdtras";

    protected override void ConfigurarServicios(IServiceCollection services)
    {
        services.RemoveAll<ICompuertaDolarizacion>();
        services.AddSingleton<ICompuertaDolarizacion, CompuertaDolarizacionAbierta>();
    }
}

public class TrasladosDolaresSqlServerTests : IClassFixture<TrasladosDolaresSqlHostFixture>
{
    private const decimal FondoUsd = 500m;
    private const decimal Traslado = 200m;
    private const string UsuarioDestino = "qaconc-destino";

    private static readonly TimeSpan EsperaCompuerta = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EsperaObservacion = TimeSpan.FromSeconds(7);
    private static readonly TimeSpan EsperaResultado = TimeSpan.FromSeconds(60);

    private readonly TrasladosDolaresSqlHostFixture _fx;
    private readonly ITestOutputHelper _out;

    public TrasladosDolaresSqlServerTests(TrasladosDolaresSqlHostFixture fx, ITestOutputHelper output)
    {
        _fx = fx;
        _out = output;
        if (ConcEnv.SkipReason() == null)
            _out.WriteLine($"[modo SQL] READ_COMMITTED_SNAPSHOT={(_fx.RcsiActivo ? "ON" : "OFF")} (verificado en sys.databases)");
    }

    private static GatePlan Compuerta(string nombre, string fragmentoSql) =>
        new(nombre, sql => sql.Contains(fragmentoSql, StringComparison.Ordinal));

    /// <summary>Recepción o anulación detenida con los bloqueos tomados, antes de insertar su movimiento en dólares.</summary>
    private static GatePlan ResolucionEnVuelo(string nombre) => Compuerta(nombre, "INSERT INTO [MovimientosCajaDolares]");

    private static GatePlan CierreAntesDeInsertar() => Compuerta("cierre/antes-de-insertar-cierre", "INSERT INTO [CierresCaja]");

    private static GatePlan EnvioEnVuelo() => Compuerta("envio/en-vuelo", "INSERT INTO [TrasladosDolares]");

    // ------------------------------------------------------------------ siembra

    private sealed record Escenario(int CajaDestinoId, int AperturaOrigenId, int AperturaDestinoId);

    private async Task<Escenario> SembrarAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var origen = await ConcSeed.SembrarAperturaAsync(ctx);
        var destino = await ConcSeed.SembrarAperturaAsync(ctx, UsuarioDestino);
        var aperturaOrigen = await ctx.AperturasCaja.FirstAsync(a => a.Id == origen);
        aperturaOrigen.MontoInicialUsd = FondoUsd;
        await ctx.SaveChangesAsync();
        var cajaDestino = (await ctx.AperturasCaja.AsNoTracking().FirstAsync(a => a.Id == destino)).CajaId;
        return new Escenario(cajaDestino, origen, destino);
    }

    private async Task<int> EnviarDirectoAsync(Escenario e)
    {
        using var scope = _fx.Services.CreateScope();
        var t = await scope.ServiceProvider.GetRequiredService<ITrasladoDolaresService>().EnviarAsync(
            new EnvioTrasladoDolares(e.AperturaOrigenId, e.CajaDestinoId, Traslado, "QA conc traslado", Guid.NewGuid()), ConcCurrentUser.Usuario);
        return t.Id;
    }

    // ------------------------------------------------------------------ operaciones

    private async Task<string> EjecutarAsync(GatePlan? plan, Func<IServiceProvider, Task<object?>> operacion)
    {
        try
        {
            ConcGateInterceptor.Plan.Value = plan;
            using var scope = _fx.Services.CreateScope();
            return $"OK({await operacion(scope.ServiceProvider)})";
        }
        catch (Exception ex)
        {
            for (Exception? e = ex; e != null; e = e.InnerException)
            {
                if (e is SqlException sql && sql.Errors.Cast<SqlError>().Any(x => x.Number == 1205))
                    return $"DEADLOCK_VICTIMA({ex.GetType().Name})";
                if (e is SqlException to && to.Errors.Cast<SqlError>().Any(x => x.Number == -2))
                    return $"TIMEOUT_SQL({ex.GetType().Name})";
            }
            return $"{ex.GetType().Name}: {ex.Message}";
        }
        finally
        {
            ConcGateInterceptor.Plan.Value = null;
        }
    }

    private Task<string> RecibirAsync(int trasladoId, Escenario e, GatePlan? plan = null) =>
        Task.Run(() => EjecutarAsync(plan, async sp =>
            (await sp.GetRequiredService<ITrasladoDolaresService>().RecibirAsync(trasladoId, e.AperturaDestinoId, UsuarioDestino)).Estado));

    private Task<string> AnularAsync(int trasladoId, GatePlan? plan = null) =>
        Task.Run(() => EjecutarAsync(plan, async sp =>
            (await sp.GetRequiredService<ITrasladoDolaresService>().AnularAsync(trasladoId, "QA conc anulación", ConcCurrentUser.Usuario, esSupervisor: false)).Estado));

    private Task<string> EnviarAsync(Escenario e, GatePlan? plan = null) =>
        Task.Run(() => EjecutarAsync(plan, async sp =>
            (await sp.GetRequiredService<ITrasladoDolaresService>().EnviarAsync(
                new EnvioTrasladoDolares(e.AperturaOrigenId, e.CajaDestinoId, Traslado, "QA conc traslado", Guid.NewGuid()), ConcCurrentUser.Usuario)).Id));

    private Task<string> CerrarOrigenAsync(Escenario e, decimal dolares, GatePlan? plan = null) =>
        Task.Run(() => EjecutarAsync(plan, async sp =>
            (await sp.GetRequiredService<ICajaService>().CerrarCajaAsync(new CerrarCajaViewModel
            {
                AperturaCajaId = e.AperturaOrigenId, EfectivoContado = 0m, DolaresContados = dolares,
                JustificacionDiferencia = "QA conc (diferencia esperada por la carrera)",
                JustificacionDiferenciaDolares = "QA conc (diferencia esperada por la carrera)"
            }, ConcCurrentUser.Usuario)).Id));

    private async Task<bool> LlegoALaCompuertaAsync(GatePlan plan, Task<string> operacion)
    {
        var llego = await Task.WhenAny(plan.Reached.Task, operacion, Task.Delay(EsperaCompuerta)) == plan.Reached.Task;
        if (!llego)
        {
            _out.WriteLine($"--- traza SQL: no llegó a la compuerta ({plan.Nombre}) ---");
            foreach (var l in plan.Trace) _out.WriteLine("  " + l);
        }
        return llego;
    }

    private static async Task<bool> QuedaBloqueadaAsync(Task<string> operacion) =>
        await Task.WhenAny(operacion, Task.Delay(EsperaObservacion)) != operacion;

    private static async Task<string> ResultadoAsync(string nombre, Task<string> operacion, GatePlan? plan = null)
    {
        if (await Task.WhenAny(operacion, Task.Delay(EsperaResultado)) != operacion)
        {
            plan?.Release.TrySetResult();
            Assert.Fail($"{nombre}: la operación no terminó dentro de {EsperaResultado.TotalSeconds:0}s (colgada).");
        }
        return await operacion;
    }

    private static void NoEsFalloDeInfraestructura(string nombre, string resultado)
    {
        Assert.False(resultado.StartsWith("DEADLOCK_VICTIMA", StringComparison.Ordinal), $"{nombre}: deadlock SQL real ({resultado}).");
        Assert.False(resultado.StartsWith("TIMEOUT_SQL", StringComparison.Ordinal), $"{nombre}: timeout del comando, no un rechazo de negocio ({resultado}).");
    }

    private sealed record Foto(int Traslados, EstadoTrasladoDolares? Estado, int MovimientosOrigen, int MovimientosDestino, decimal NetoOrigenUsd, bool OrigenCerrada, CierreCaja? CierreOrigen);

    private async Task<Foto> FotoAsync(Escenario e)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var traslados = await ctx.TrasladosDolares.AsNoTracking().Where(t => t.AperturaOrigenId == e.AperturaOrigenId).ToListAsync();
        var movimientos = await ctx.MovimientosCajaDolares.AsNoTracking()
            .Where(m => m.Concepto == ConceptoMovimientoCaja.TrasladoEntreCajas && (m.AperturaCajaId == e.AperturaOrigenId || m.AperturaCajaId == e.AperturaDestinoId))
            .ToListAsync();
        var origen = movimientos.Where(m => m.AperturaCajaId == e.AperturaOrigenId).ToList();
        var neto = origen.Sum(m => m.Tipo == TipoMovimientoCaja.Ingreso ? m.MontoUsd : -m.MontoUsd);
        var ap = await ctx.AperturasCaja.AsNoTracking().Include(a => a.Cierre).FirstAsync(a => a.Id == e.AperturaOrigenId);
        return new Foto(traslados.Count, traslados.SingleOrDefault()?.Estado, origen.Count,
            movimientos.Count(m => m.AperturaCajaId == e.AperturaDestinoId), neto, ap.Cerrada, ap.Cierre);
    }

    // ------------------------------------------------------------------ pruebas

    [SqlServerConcFact(DisplayName = "SQL SERVER EFIMERO [USD-TRAS-01]: AnulacionDuranteUnaRecepcionEnVuelo_EsperaYSeRechaza")]
    [Trait("Categoria", "SqlServerRegresion")]
    public async Task AnulacionDuranteUnaRecepcionEnVuelo_EsperaYSeRechaza()
    {
        var e = await SembrarAsync();
        var id = await EnviarDirectoAsync(e);
        var plan = ResolucionEnVuelo("recepcion/en-vuelo");
        Task<string>? recepcion = null, anulacion = null;
        bool bloqueada;
        try
        {
            recepcion = RecibirAsync(id, e, plan);
            Assert.True(await LlegoALaCompuertaAsync(plan, recepcion), "La recepción no llegó a la compuerta.");
            anulacion = AnularAsync(id);
            bloqueada = await QuedaBloqueadaAsync(anulacion);
        }
        finally
        {
            plan.Release.TrySetResult();
        }

        var resRecepcion = await ResultadoAsync("recepcion", recepcion!, plan);
        var resAnulacion = await ResultadoAsync("anulacion", anulacion!, plan);
        var foto = await FotoAsync(e);
        _out.WriteLine($"[USD-TRAS-01] bloqueada={bloqueada} recepcion={resRecepcion} anulacion={resAnulacion} foto={foto}");

        Assert.True(bloqueada, "La anulación no esperó el bloqueo del traslado tomado por la recepción.");
        NoEsFalloDeInfraestructura("recepcion", resRecepcion);
        NoEsFalloDeInfraestructura("anulacion", resAnulacion);
        Assert.Equal("OK(Recibido)", resRecepcion);
        Assert.Contains("recibido", resAnulacion);
        Assert.Equal((EstadoTrasladoDolares.Recibido, 1, 1, -Traslado), (foto.Estado, foto.MovimientosOrigen, foto.MovimientosDestino, foto.NetoOrigenUsd));
    }

    [SqlServerConcFact(DisplayName = "SQL SERVER EFIMERO [USD-TRAS-02]: RecepcionDuranteUnaAnulacionEnVuelo_EsperaYSeRechaza")]
    [Trait("Categoria", "SqlServerRegresion")]
    public async Task RecepcionDuranteUnaAnulacionEnVuelo_EsperaYSeRechaza()
    {
        var e = await SembrarAsync();
        var id = await EnviarDirectoAsync(e);
        var plan = ResolucionEnVuelo("anulacion/en-vuelo");
        Task<string>? recepcion = null, anulacion = null;
        bool bloqueada;
        try
        {
            anulacion = AnularAsync(id, plan);
            Assert.True(await LlegoALaCompuertaAsync(plan, anulacion), "La anulación no llegó a la compuerta.");
            recepcion = RecibirAsync(id, e);
            bloqueada = await QuedaBloqueadaAsync(recepcion);
        }
        finally
        {
            plan.Release.TrySetResult();
        }

        var resAnulacion = await ResultadoAsync("anulacion", anulacion!, plan);
        var resRecepcion = await ResultadoAsync("recepcion", recepcion!, plan);
        var foto = await FotoAsync(e);
        _out.WriteLine($"[USD-TRAS-02] bloqueada={bloqueada} anulacion={resAnulacion} recepcion={resRecepcion} foto={foto}");

        Assert.True(bloqueada, "La recepción no esperó el bloqueo del traslado tomado por la anulación.");
        NoEsFalloDeInfraestructura("anulacion", resAnulacion);
        NoEsFalloDeInfraestructura("recepcion", resRecepcion);
        Assert.Equal("OK(Anulado)", resAnulacion);
        Assert.Contains("anulado", resRecepcion);
        // Egreso del envío + reintegro de la anulación: la caja de origen queda como estaba; la destino no recibió nada.
        Assert.Equal((EstadoTrasladoDolares.Anulado, 2, 0, 0m), (foto.Estado, foto.MovimientosOrigen, foto.MovimientosDestino, foto.NetoOrigenUsd));
    }

    [SqlServerConcFact(DisplayName = "SQL SERVER EFIMERO [USD-TRAS-03]: EnvioConElCierreDeLaOrigenEnCurso_EsperaYSeRechazaSinEfectos")]
    [Trait("Categoria", "SqlServerRegresion")]
    public async Task EnvioConElCierreDeLaOrigenEnCurso_EsperaYSeRechazaSinEfectos()
    {
        var e = await SembrarAsync();
        var plan = CierreAntesDeInsertar();
        Task<string>? cierre = null, envio = null;
        bool bloqueado;
        try
        {
            cierre = CerrarOrigenAsync(e, dolares: FondoUsd, plan);
            Assert.True(await LlegoALaCompuertaAsync(plan, cierre), "El cierre no llegó a la compuerta.");
            envio = EnviarAsync(e);
            bloqueado = await QuedaBloqueadaAsync(envio);
        }
        finally
        {
            plan.Release.TrySetResult();
        }

        var resCierre = await ResultadoAsync("cierre", cierre!, plan);
        var resEnvio = await ResultadoAsync("envio", envio!, plan);
        var foto = await FotoAsync(e);
        _out.WriteLine($"[USD-TRAS-03] bloqueado={bloqueado} cierre={resCierre} envio={resEnvio} foto={foto}");

        Assert.True(bloqueado, "El envío no esperó el bloqueo de la apertura tomado por el cierre.");
        NoEsFalloDeInfraestructura("cierre", resCierre);
        NoEsFalloDeInfraestructura("envio", resEnvio);
        Assert.StartsWith("OK(", resCierre);
        Assert.Contains("caja cerrada", resEnvio);
        Assert.Equal((0, 0, true), (foto.Traslados, foto.MovimientosOrigen, foto.OrigenCerrada));
        Assert.Equal((FondoUsd, FondoUsd, 0m), (foto.CierreOrigen!.ArqueoDolaresEsperado, foto.CierreOrigen.ArqueoDolaresContado, foto.CierreOrigen.ArqueoDolaresDiferencia));
    }

    [SqlServerConcFact(DisplayName = "SQL SERVER EFIMERO [USD-TRAS-04]: CierreDeLaOrigenDuranteUnEnvioEnVuelo_EsperaEIncorporaElEgreso")]
    [Trait("Categoria", "SqlServerRegresion")]
    public async Task CierreDeLaOrigenDuranteUnEnvioEnVuelo_EsperaEIncorporaElEgreso()
    {
        var e = await SembrarAsync();
        var plan = EnvioEnVuelo();
        Task<string>? cierre = null, envio = null;
        bool bloqueado;
        try
        {
            envio = EnviarAsync(e, plan);
            Assert.True(await LlegoALaCompuertaAsync(plan, envio), "El envío no llegó a la compuerta.");
            cierre = CerrarOrigenAsync(e, dolares: FondoUsd - Traslado);
            bloqueado = await QuedaBloqueadaAsync(cierre);
        }
        finally
        {
            plan.Release.TrySetResult();
        }

        var resEnvio = await ResultadoAsync("envio", envio!, plan);
        var resCierre = await ResultadoAsync("cierre", cierre!, plan);
        var foto = await FotoAsync(e);
        _out.WriteLine($"[USD-TRAS-04] bloqueado={bloqueado} envio={resEnvio} cierre={resCierre} foto={foto}");

        Assert.True(bloqueado, "El cierre no esperó al envío en vuelo.");
        NoEsFalloDeInfraestructura("envio", resEnvio);
        NoEsFalloDeInfraestructura("cierre", resCierre);
        Assert.StartsWith("OK(", resEnvio);
        Assert.StartsWith("OK(", resCierre);
        // El traslado queda en tránsito (no bloquea el cierre) y el egreso entró en el arqueo en dólares de la origen.
        Assert.Equal((1, EstadoTrasladoDolares.EnTransito, true), (foto.Traslados, foto.Estado, foto.OrigenCerrada));
        Assert.Equal((FondoUsd - Traslado, FondoUsd - Traslado, 0m),
            (foto.CierreOrigen!.ArqueoDolaresEsperado, foto.CierreOrigen.ArqueoDolaresContado, foto.CierreOrigen.ArqueoDolaresDiferencia));
    }
}
