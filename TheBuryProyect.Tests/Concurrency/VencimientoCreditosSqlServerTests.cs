using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// CRE-UX-01 contra SQL Server real (servicios reales): el vencimiento de las ventas a crédito sin confirmar compite con otra operación
// sobre la MISMA venta y su crédito. Las DOS operaciones se detienen en su primer lock o su primera escritura (ya leyeron, todavía no
// tocaron nada) y después se liberan en un orden fijo o a la vez. Estados finales válidos: o la venta venció (cancelada, crédito
// cancelado, cupo libre, sin cuotas ni anticipo) o ganó la otra operación y el vencimiento la omitió con motivo, sin error técnico.
// Nunca una mezcla. [CRE-05] compara scripts/sql/creditos-vencimiento-simulacion.sql con la simulación del servicio.
// Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL («qa_fin_conc*»); se corre con QA_FIN_CONC_RCSI=0 y =1.
// ---------------------------------------------------------------------------------------------

/// <summary>
/// El contrato «generado» según el servicio (confirmar lo exige) sin fila en la base: la regla del vencimiento lee la base y no lo ve. Así
/// confirmar y vencer llegan los dos a sus locks sobre la misma venta, que es la carrera que se quiere forzar en [CRE-03].
/// </summary>
public class ContratoGeneradoSoloSegunElServicioProxy : DispatchProxy
{
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        targetMethod?.Name == nameof(IContratoVentaCreditoService.ExisteContratoGeneradoAsync)
            ? Task.FromResult(true)
            : throw new NotSupportedException($"{targetMethod?.Name} no está soportado por el stub de contrato de CRE-UX-01.");
}

public sealed class VencimientoCreditosSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_vcre";

    /// <summary>Los errores que la corrida registra al reintentar más tarde (la corrida los cuenta, no los propaga).</summary>
    public FallosDeLaCorrida Fallos { get; } = new();

    protected override void ConfigurarServicios(IServiceCollection services)
    {
        services.RemoveAll<IContratoVentaCreditoService>();
        services.AddScoped<IContratoVentaCreditoService>(_ =>
            DispatchProxy.Create<IContratoVentaCreditoService, ContratoGeneradoSoloSegunElServicioProxy>());
        services.AddSingleton<ILoggerProvider>(Fallos);
    }
}

/// <summary>Guarda la excepción de cada advertencia del servicio de vencimiento: así el test distingue una carrera de un error.</summary>
public sealed class FallosDeLaCorrida : ILoggerProvider
{
    public ConcurrentQueue<Exception> Excepciones { get; } = new();

    public ILogger CreateLogger(string categoryName) =>
        categoryName == typeof(BorradorCreditoVencimientoService).FullName ? new Registro(this) : NullLogger.Instance;

    public void Dispose() { }

    private sealed class Registro(FallosDeLaCorrida destino) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (exception != null && logLevel >= LogLevel.Warning)
                destino.Excepciones.Enqueue(exception);
        }
    }
}

public class VencimientoCreditosSqlServerTests(VencimientoCreditosSqlHostFixture fx, ITestOutputHelper output)
    : IClassFixture<VencimientoCreditosSqlHostFixture>
{
    private const decimal Total = 10_000m;
    private const int CuotasA = 12;
    private const decimal FinanciadoA = 8_000m;
    private const int CuotasB = 6;
    private const decimal FinanciadoB = 5_000m;
    private const int Plazo = 7;
    private const string Ok = "OK";

    private enum Orden { PrimeroA, PrimeroB, ALaVez }

    /// <summary>Primer lock o primera escritura: hasta ese comando la operación solo leyó.</summary>
    private static bool BloqueaOEscribe(string sql) =>
        sql.Contains("WITH (UPDLOCK", StringComparison.Ordinal) || sql.Contains("UPDATE [", StringComparison.Ordinal)
        || sql.Contains("INSERT INTO [", StringComparison.Ordinal) || sql.Contains("DELETE FROM [", StringComparison.Ordinal)
        || sql.Contains("MERGE [", StringComparison.Ordinal);

    private DateTime Ahora => fx.Reloj.GetUtcNow().UtcDateTime;

    // ------------------------------------------------------------------ casos

    [SqlServerConcFact(DisplayName = "[CRE-01] dos corridas de vencimiento a la vez: la venta vence una sola vez y la otra corrida la omite con motivo")]
    public async Task DosCorridasALaVez_VenceUnaSolaVez()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            await PrepararAsync();
            var e = await SembrarAsync(conPlan: false, Ahora.AddDays(-30));

            BorradorCreditoVencimientoResultado? a = null, b = null;
            var (ra, rb) = await EnCarreraAsync(orden,
                s => VencerAsync(s, r => a = r),
                s => VencerAsync(s, r => b = r));

            Assert.Equal((Ok, Ok), (ra, rb));
            var (ganadora, perdedora) = a!.CreditosLiberadosIds.Contains(e.CreditoId) ? (a, b!) : (b!, a);
            Assert.Equal(new[] { e.CreditoId }, ganadora.CreditosLiberadosIds);
            Assert.Equal(new[] { e.VentaId }, ganadora.VentasVencidasIds);
            Assert.Empty(perdedora.CreditosLiberadosIds);
            Assert.Equal((1, 0), (perdedora.Omitidos, perdedora.Fallidos));
            Assert.Equal(e.CreditoId, Assert.Single(perdedora.OmitidosConMotivo).CreditoId);
            await AssertVencidaAsync(e);
        }
    }

    [SqlServerConcFact(DisplayName = "[CRE-02] corrida contra configurar el plan: o vence o queda el plan elegido, nunca las dos cosas")]
    public async Task CorridaContraConfigurar_GanaUnaSola()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            await PrepararAsync();
            var e = await SembrarAsync(conPlan: false, Ahora.AddDays(-30));

            BorradorCreditoVencimientoResultado? corrida = null;
            var (rv, rc) = await EnCarreraAsync(orden,
                s => VencerAsync(s, r => corrida = r),
                s => ConfigurarAsync(s, e));

            Assert.DoesNotContain("TÉCNICO", rv + rc);
            Assert.Equal(Ok, rv);
            if (corrida!.CreditosLiberadosIds.Contains(e.CreditoId))
            {
                Assert.StartsWith("RECHAZO", rc);
                await AssertVencidaAsync(e);
            }
            else
            {
                Assert.Equal(Ok, rc);
                Assert.Equal((1, 0), (corrida.Omitidos, corrida.Fallidos));
                var f = await FotoAsync(e);
                Assert.Equal((EstadoVenta.Presupuesto, (int?)e.CreditoId, EstadoCredito.Configurado, CuotasB, FinanciadoB),
                    (f.Venta.Estado, f.Venta.CreditoId, f.Credito.Estado, f.Credito.CantidadCuotas, f.Credito.MontoAprobado));
                Assert.Equal(0, f.EventosVencimiento);
            }
        }
    }

    [SqlServerConcFact(DisplayName = "[CRE-03] corrida contra confirmar con anticipo: o vence sin cobros o queda confirmada con su anticipo, nunca una mezcla")]
    public async Task CorridaContraConfirmarConAnticipo_GanaUnaSola()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            await PrepararAsync();
            var e = await SembrarAsync(conPlan: true, Ahora.AddDays(-30));

            BorradorCreditoVencimientoResultado? corrida = null;
            var (rv, rc) = await EnCarreraAsync(orden,
                s => VencerAsync(s, r => corrida = r),
                s => ConfirmarAsync(s, e));

            Assert.DoesNotContain("TÉCNICO", rv + rc);
            Assert.Equal(Ok, rv);
            if (corrida!.CreditosLiberadosIds.Contains(e.CreditoId))
            {
                Assert.StartsWith("RECHAZO", rc);
                await AssertVencidaAsync(e);
            }
            else
            {
                Assert.Equal(Ok, rc);
                Assert.Equal((1, 0), (corrida.Omitidos, corrida.Fallidos));
                var f = await FotoAsync(e);
                Assert.Equal((EstadoVenta.Confirmada, EstadoCredito.Generado, CuotasA, 1),
                    (f.Venta.Estado, f.Credito.Estado, f.Cuotas, f.Anticipos.Count));
                Assert.Equal(Total - FinanciadoA, f.Anticipos.Single());
                Assert.Equal(0, f.EventosVencimiento);
            }
        }
    }

    [SqlServerConcFact(DisplayName = "[CRE-04] corrida contra la edición de la venta: la venta editada no vence y la vencida no se edita")]
    public async Task CorridaContraEdicion_GanaUnaSola()
    {
        foreach (var orden in Enum.GetValues<Orden>())
        {
            await PrepararAsync();
            var e = await SembrarAsync(conPlan: false, Ahora.AddDays(-30));

            BorradorCreditoVencimientoResultado? corrida = null;
            var (rv, re) = await EnCarreraAsync(orden,
                s => VencerAsync(s, r => corrida = r),
                s => EditarAsync(s, e, Editada));

            Assert.DoesNotContain("TÉCNICO", rv + re);
            var f = await FotoAsync(e);

            // A la vez, la edición (que guarda sin bloquear antes la venta) y la cancelación pueden interbloquearse: SQL Server deshace
            // una de las dos entera. Si cae la corrida, la deja para reintentar y la venta queda editada; si cae la edición, venció.
            if (orden == Orden.ALaVez && (rv.StartsWith("CARRERA", StringComparison.Ordinal) || re.StartsWith("INTERBLOQUEO", StringComparison.Ordinal)))
            {
                output.WriteLine($"interbloqueo resuelto por SQL Server (RCSI={(fx.RcsiActivo ? 1 : 0)}): corrida={rv} edición={re}");
                if (rv.StartsWith("CARRERA", StringComparison.Ordinal))
                {
                    Assert.Equal(Ok, re);
                    AssertEditadaSinVencer(f);
                }
                else
                {
                    Assert.Equal(Ok, rv);
                    Assert.NotEqual(Editada, f.Venta.Observaciones);
                    await AssertVencidaAsync(e);
                }
                continue;
            }

            Assert.Equal(Ok, rv);
            if (corrida!.CreditosLiberadosIds.Contains(e.CreditoId))
            {
                Assert.StartsWith("RECHAZO", re);
                Assert.NotEqual(Editada, f.Venta.Observaciones);
                await AssertVencidaAsync(e);
            }
            else
            {
                Assert.Equal(Ok, re);
                Assert.Equal((1, 0), (corrida.Omitidos, corrida.Fallidos));
                AssertEditadaSinVencer(f);
            }
        }

        void AssertEditadaSinVencer(Foto f)
        {
            Assert.Equal((EstadoVenta.PendienteFinanciacion, EstadoCredito.PendienteConfiguracion, Editada),
                (f.Venta.Estado, f.Credito.Estado, f.Venta.Observaciones));
            Assert.Equal((0, 0), (f.EventosVencimiento, f.EventosCancelacion));
        }
    }

    private const string Editada = "Editada durante la corrida";

    [SqlServerConcFact(DisplayName = "[CRE-05] el script de solo lectura da la misma lista que la simulación del servicio y ninguno escribe")]
    public async Task ScriptDeSimulacion_CoincideConElServicio()
    {
        await PrepararAsync();
        var viejo = DateTime.UtcNow.AddDays(-30);
        var borrador = await SembrarAsync(conPlan: false, viejo);
        var plan = await SembrarAsync(conPlan: true, viejo);
        var reciente = await SembrarAsync(conPlan: false, DateTime.UtcNow.AddDays(-1));
        var autorizacionReciente = await SembrarAsync(conPlan: false, viejo);
        var conCuotas = await SembrarAsync(conPlan: true, viejo);
        var conAnticipo = await SembrarAsync(conPlan: true, viejo);
        var conContrato = await SembrarAsync(conPlan: true, viejo);
        var cancelada = await SembrarAsync(conPlan: false, viejo);
        var eliminada = await SembrarAsync(conPlan: true, viejo);
        var otroMedio = await SembrarAsync(conPlan: false, viejo);
        var requisitos = await SembrarAsync(conPlan: false, viejo);
        var enDolares = await SembrarAsync(conPlan: true, viejo, enDolares: true);
        var sinVenta = await SembrarCreditoSinVentaAsync(viejo);

        await ConContextoAsync(async c =>
        {
            await c.Database.ExecuteSqlAsync(
                $"UPDATE [Ventas] SET [EstadoAutorizacion] = 1, [RequiereAutorizacion] = 1, [FechaSolicitudAutorizacion] = {DateTime.UtcNow.AddDays(-2)} WHERE [Id] = {autorizacionReciente.VentaId}");
            await c.Database.ExecuteSqlAsync($"UPDATE [Ventas] SET [Estado] = {(int)EstadoVenta.Cancelada} WHERE [Id] = {cancelada.VentaId}");
            await c.Database.ExecuteSqlAsync($"UPDATE [Ventas] SET [IsDeleted] = 1 WHERE [Id] = {eliminada.VentaId}");
            await c.Database.ExecuteSqlAsync(
                $"UPDATE [Ventas] SET [TipoPago] = {(int)TipoPago.Efectivo}, [Estado] = {(int)EstadoVenta.Cotizacion} WHERE [Id] = {otroMedio.VentaId}");
            await c.Database.ExecuteSqlAsync($"UPDATE [Ventas] SET [Estado] = {(int)EstadoVenta.PendienteRequisitos} WHERE [Id] = {requisitos.VentaId}");
            c.Cuotas.Add(new Cuota
            {
                CreditoId = conCuotas.CreditoId, NumeroCuota = 1, MontoCapital = 100m, MontoInteres = 0m, MontoTotal = 100m,
                FechaVencimiento = DateTime.UtcNow.AddDays(30), Estado = EstadoCuota.Pendiente
            });
            c.MovimientosCaja.Add(new MovimientoCaja
            {
                AperturaCajaId = fx.AperturaCajaId, Tipo = TipoMovimientoCaja.Ingreso, Concepto = ConceptoMovimientoCaja.AnticipoCredito,
                Monto = 200m, ReferenciaId = conAnticipo.CreditoId, VentaId = conAnticipo.VentaId, Descripcion = "Anticipo", Usuario = ConcCurrentUser.Usuario,
                FechaMovimiento = DateTime.UtcNow
            });
            var plantilla = new PlantillaContratoCredito
            {
                Nombre = "Plantilla CRE-05 " + conContrato.Numero, NombreVendedor = "QA", DomicilioVendedor = "QA", CiudadFirma = "QA",
                Jurisdiccion = "QA", TextoContrato = "x", TextoPagare = "x"
            };
            c.PlantillasContratoCredito.Add(plantilla);
            await c.SaveChangesAsync();
            c.ContratosVentaCredito.Add(new ContratoVentaCredito
            {
                VentaId = conContrato.VentaId, CreditoId = conContrato.CreditoId, ClienteId = conContrato.ClienteId,
                PlantillaContratoCreditoId = plantilla.Id, NumeroContrato = "CT" + conContrato.Numero, NumeroPagare = "PG" + conContrato.Numero,
                UsuarioGeneracion = "qa", TextoContratoSnapshot = "x", TextoPagareSnapshot = "x", DatosSnapshotJson = "{}"
            });
            await c.SaveChangesAsync();
            return 0;
        });

        string[] tablas = ["Ventas", "Creditos", "Cuotas", "MovimientosCaja", "ContratosVentaCredito", "SeguridadEventosAuditoria"];
        var antes = await ScriptDiagnosticoSql.HuellaAsync(fx.ConnectionString, tablas);

        SimulacionVencimientoCreditos simulacion;
        using (var scope = fx.Services.CreateScope())
            simulacion = await scope.ServiceProvider.GetRequiredService<IBorradorCreditoVencimientoService>().SimularAsync(DateTime.UtcNow);
        Assert.Equal(antes, await ScriptDiagnosticoSql.HuellaAsync(fx.ConnectionString, tablas));
        var script = await ScriptDiagnosticoSql.EjecutarAsync(fx.ConnectionString, "creditos-vencimiento-simulacion.sql");
        Assert.Equal(antes, await ScriptDiagnosticoSql.HuellaAsync(fx.ConnectionString, tablas));
        output.WriteLine(script.Mensajes);

        Assert.Equal(Plazo, simulacion.PlazoDias);
        var delServicio = simulacion.Filas
            .Select(f => $"{f.CreditoId}|{f.VentaId}|{f.Caso}|{f.Codigo}|{Texto(f.Resultado)}|{f.DiasSinActividad}|{(f.CierraAutorizacion ? 1 : 0)}|{f.CupoPesos:0.00}|{f.CupoDolares:0.00}")
            .Order().ToList();
        var delScript = script.Detalle
            .Select(r => $"{r[0]}|{r[3]}|{r[15]}|{r[16]}|{r[17]}|{r[13]}|{((bool)r[14]! ? 1 : 0)}|{(decimal)r[10]!:0.00}|{(r[11] is decimal usd ? usd.ToString("0.00") : "")}")
            .Order().ToList();
        output.WriteLine("servicio:\n" + string.Join("\n", delServicio));
        output.WriteLine("script:\n" + string.Join("\n", delScript));
        Assert.Equal(delServicio, delScript);

        // Cada caso sembrado cae donde la regla dice.
        string Codigo(int creditoId) => Assert.Single(simulacion.Filas, f => f.CreditoId == creditoId).Codigo;
        Assert.Equal(
            ["VENCE", "VENCE", "RECIENTE", "RECIENTE", "CUOTAS", "ANTICIPO", "CONTRATO", "VENCE", "VENCE", "VENCE", "ESTADO", "VENCE", "SIN_VENTA"],
            new[] { borrador, plan, reciente, autorizacionReciente, conCuotas, conAnticipo, conContrato, cancelada, eliminada, otroMedio, requisitos, enDolares }
                .Select(s => Codigo(s.CreditoId)).Append(Codigo(sinVenta)));
        Assert.Equal(
            ["Venceria=6", "Revisar a mano=3", "No vence=4"],
            script.Resumen.Select(r => $"{r.Control}={r.Hallazgos}"));
        Assert.Equal(
            simulacion.Filas.GroupBy(f => Texto(f.Resultado)).Select(g => $"{g.Key}={g.Count()}").Order(),
            script.Resumen.Where(r => r.Hallazgos > 0).Select(r => $"{r.Control}={r.Hallazgos}").Order());
    }

    private static string Texto(ResultadoVencimientoCredito r) => r switch
    {
        ResultadoVencimientoCredito.Venceria => "Venceria",
        ResultadoVencimientoCredito.NoVence => "No vence",
        _ => "Revisar a mano"
    };

    // ------------------------------------------------------------------ comprobaciones

    private sealed record Foto(Venta Venta, Credito Credito, int Cuotas, List<decimal> Anticipos, int EventosVencimiento, int EventosCancelacion);

    private Task<Foto> FotoAsync(Semilla e) => ConContextoAsync(async c => new Foto(
        await c.Ventas.AsNoTracking().SingleAsync(v => v.Id == e.VentaId),
        await c.Creditos.ConCreditosEnDolares().AsNoTracking().SingleAsync(x => x.Id == e.CreditoId),
        await c.Cuotas.ConEliminadosYCreditosEnDolares().AsNoTracking().CountAsync(x => x.CreditoId == e.CreditoId && !x.IsDeleted),
        await c.MovimientosCaja.AsNoTracking()
            .Where(m => m.Concepto == ConceptoMovimientoCaja.AnticipoCredito && m.ReferenciaId == e.CreditoId && !m.IsDeleted)
            .Select(m => m.Monto).ToListAsync(),
        await c.SeguridadEventosAuditoria.AsNoTracking()
            .CountAsync(x => x.Accion == "VencimientoSinActividad" && x.Detalle!.Contains($"Credito={e.CreditoId};")),
        await c.SeguridadEventosAuditoria.AsNoTracking().CountAsync(x => x.Accion == "CancelarVenta" && x.Entidad == $"Venta:{e.VentaId}")));

    /// <summary>La venta venció UNA vez: cancelada con el motivo del vencimiento, crédito cancelado, sin cuotas ni anticipo.</summary>
    private async Task AssertVencidaAsync(Semilla e)
    {
        var f = await FotoAsync(e);
        Assert.Equal((EstadoVenta.Cancelada, (int?)null), (f.Venta.Estado, f.Venta.CreditoId));
        Assert.StartsWith("Venció sin actividad (7 días)", f.Venta.MotivoCancelacion);
        Assert.Equal((EstadoCredito.Cancelado, 0m), (f.Credito.Estado, f.Credito.SaldoPendiente));
        Assert.Equal((0, 0), (f.Cuotas, f.Anticipos.Count));
        Assert.Equal((1, 1), (f.EventosVencimiento, f.EventosCancelacion));
    }

    // ------------------------------------------------------------------ carrera

    private async Task<(string A, string B)> EnCarreraAsync(
        Orden orden, Func<IServiceProvider, Task<string>> a, Func<IServiceProvider, Task<string>> b)
    {
        var (pa, pb) = (new GatePlan("A", BloqueaOEscribe), new GatePlan("B", BloqueaOEscribe));
        var (ta, tb) = (EjecutarAsync(a, pa), EjecutarAsync(b, pb));
        try
        {
            // Las dos quedan detenidas a la vez: cada una ya leyó el estado previo y ninguna tomó un lock ni escribió.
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
            Assert.Fail($"«{plan.Nombre}» no llegó a su primer lock ({await operacion}). Comandos:\n" + string.Join("\n", plan.Trace));
    }

    private Task<string> EjecutarAsync(Func<IServiceProvider, Task<string>> operacion, GatePlan? plan) => Task.Run(async () =>
    {
        ConcGateInterceptor.Plan.Value = plan;
        using var scope = fx.Services.CreateScope();
        try { return await operacion(scope.ServiceProvider); }
        catch (ConfiguracionCreditoRechazadaException ex) { return "RECHAZO: " + ex.Message; }
        catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 1205 }) { return "INTERBLOQUEO: " + ex.GetBaseException().Message; }
        // Un rechazo de dominio es una InvalidOperationException sin causa; EF también la usa para envolver un interbloqueo.
        catch (InvalidOperationException ex) when (ex.GetType() == typeof(InvalidOperationException) && ex.InnerException is null)
        {
            return "RECHAZO: " + ex.Message;
        }
        catch (Exception ex) { return $"ERROR TÉCNICO {ex.GetType().Name}: {ex.Message} <- {ex.GetBaseException().Message}"; }
        finally { ConcGateInterceptor.Plan.Value = null; }
    });

    // ------------------------------------------------------------------ operaciones

    /// <summary>
    /// La corrida diaria. Lo omitido con motivo es un final válido. Lo que la corrida deja para reintentar se clasifica por su causa:
    /// «CARRERA» si fue la otra operación al mismo tiempo (interbloqueo o fila cambiada), «TÉCNICO» cualquier otra cosa.
    /// </summary>
    private async Task<string> VencerAsync(IServiceProvider s, Action<BorradorCreditoVencimientoResultado> anotar)
    {
        var r = await s.GetRequiredService<IBorradorCreditoVencimientoService>().VencerBorradoresAsync(Ahora);
        anotar(r);
        if (r.Fallidos == 0) return Ok;
        var causas = fx.Fallos.Excepciones.ToArray();
        return causas.Length > 0 && causas.All(EsCarrera)
            ? $"CARRERA: {r.Fallidos} para reintentar"
            : $"TÉCNICO: {r.Fallidos} con error <- {string.Join(" | ", causas.Select(c => c.GetBaseException().Message))}";
    }

    private static bool EsCarrera(Exception ex) =>
        ex.Message == VentaConcurrencia.MensajeOperacionSimultanea || VentaConcurrencia.EsCarreraConOtraOperacion(ex);

    private static async Task<string> ConfigurarAsync(IServiceProvider s, Semilla e)
    {
        await s.GetRequiredService<ICreditoService>().ConfigurarCreditoAsync(new ConfiguracionCreditoComando
        {
            CreditoId = e.CreditoId,
            VentaId = e.VentaId,
            Monto = Total,
            Anticipo = Total - FinanciadoB,
            CantidadCuotas = CuotasB,
            TasaMensual = 3m,
            FechaPrimeraCuota = DateTime.UtcNow.AddMonths(1),
            MetodoCalculo = MetodoCalculoCredito.Global,
            FuenteConfiguracion = FuenteConfiguracionCredito.Global,
            CuotasMinPermitidas = 1,
            CuotasMaxPermitidas = 24
        });
        return Ok;
    }

    private static async Task<string> ConfirmarAsync(IServiceProvider s, Semilla e) =>
        await s.GetRequiredService<IVentaService>().ConfirmarVentaCreditoAsync(e.VentaId) ? Ok : "RECHAZO: devolvió false";

    /// <summary>La edición del asistente: guarda la venta con las mismas líneas y otra observación.</summary>
    private static async Task<string> EditarAsync(IServiceProvider s, Semilla e, string observaciones)
    {
        var ventas = s.GetRequiredService<IVentaService>();
        var vm = (await ventas.GetByIdAsync(e.VentaId))!;
        vm.Observaciones = observaciones;
        return await ventas.UpdateAsync(e.VentaId, vm) is null ? "RECHAZO: no encontrada" : Ok;
    }

    // ------------------------------------------------------------------ datos

    private sealed record Semilla(int VentaId, int CreditoId, int ClienteId, int ProductoId, string Numero);

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = fx.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>
    /// Plazo de 7 días y nada más para vencer: da de baja los créditos sin confirmar que dejó una vuelta anterior (el catálogo es propio y
    /// descartable), así la corrida evalúa solo lo sembrado por esta vuelta. El vendedor del harness tiene que existir (FK de la venta).
    /// </summary>
    private Task PrepararAsync() => ConContextoAsync(async c =>
    {
        fx.Fallos.Excepciones.Clear();
        await c.Database.ExecuteSqlAsync($"UPDATE [ConfiguracionesCredito] SET [DiasVencimientoBorradorCredito] = {Plazo}");
        await c.Database.ExecuteSqlAsync(
            $"UPDATE [Creditos] SET [IsDeleted] = 1 WHERE [IsDeleted] = 0 AND [Estado] IN ({(int)EstadoCredito.Solicitado}, {(int)EstadoCredito.PendienteConfiguracion}, {(int)EstadoCredito.Configurado})");
        var usuarioId = new ConcCurrentUser().GetUserId();
        if (!await c.Users.AnyAsync(u => u.Id == usuarioId))
        {
            c.Users.Add(new ApplicationUser
            {
                Id = usuarioId, UserName = ConcCurrentUser.Usuario, NormalizedUserName = ConcCurrentUser.Usuario.ToUpperInvariant(),
                Email = "qaconc@example.invalid", NormalizedEmail = "QACONC@EXAMPLE.INVALID", Activo = true, RowVersion = new byte[8]
            });
            await c.SaveChangesAsync();
        }
        return 0;
    });

    /// <summary>
    /// Venta a crédito sin confirmar como la deja el camino real: preparada en la caja abierta, con su crédito reservando cupo, sin plan
    /// (venta esperando el crédito) o con el plan A elegido y sin contrato. La última actividad se fija con UPDATE (SaveChanges la sella).
    /// </summary>
    private Task<Semilla> SembrarAsync(bool conPlan, DateTime actividadUtc, bool enDolares = false) => ConContextoAsync(async ctx =>
    {
        var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true };
        var marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true };
        var cliente = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = sufijo, Nombre = "Vto", Apellido = "QA" + sufijo,
            Telefono = "0000000000", Domicilio = "QA 123", PuntajeCliente = 5, NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
        };
        ConcSeed.HacerClienteElegibleParaCredito(cliente);
        ctx.AddRange(categoria, marca, cliente);
        await ctx.SaveChangesAsync();

        var producto = new Producto
        {
            Codigo = sufijo, Nombre = "Prod-" + sufijo, CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 10m, PrecioVenta = Total, PorcentajeIVA = 21m, StockActual = 10m, Activo = true
        };
        ctx.Productos.Add(producto);
        foreach (var cuotas in new[] { CuotasA, CuotasB })
            if (!await ctx.ConfiguracionCreditoPersonalCuotas.AnyAsync(c => c.CantidadCuotas == cuotas && c.Activo))
                ctx.ConfiguracionCreditoPersonalCuotas.Add(new ConfiguracionCreditoPersonalCuota
                {
                    CantidadCuotas = cuotas, TasaMensual = 3m, Activo = true, Orden = cuotas
                });

        // Un crédito en dólares solo se guarda con la operación autorizada (CreditosDolaresSaveGuard).
        ctx.OperacionAutorizada = enDolares ? OperacionCreditoDolares.Otorgar : default;
        var credito = new Credito
        {
            ClienteId = cliente.Id, Numero = "CRVT" + sufijo,
            Estado = conPlan ? EstadoCredito.Configurado : EstadoCredito.PendienteConfiguracion,
            TasaInteres = 3m, MontoSolicitado = conPlan ? FinanciadoA : Total, MontoAprobado = conPlan ? FinanciadoA : Total,
            SaldoPendiente = conPlan ? FinanciadoA : Total, CantidadCuotas = conPlan ? CuotasA : 0, MontoCuota = 0m, TotalAPagar = 0m,
            FechaPrimeraCuota = DateTime.UtcNow.AddMonths(1),
            Modalidad = enDolares ? ModalidadCredito.Dolares : ModalidadCredito.PesosFijos,
            MontoFinanciadoUsd = enDolares ? 5m : null, TipoCambioOrigen = enDolares ? 1_600m : null, SaldoPendienteUsd = enDolares ? 5m : null
        };
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();
        ctx.OperacionAutorizada = default;

        var venta = new Venta
        {
            ClienteId = cliente.Id, CreditoId = credito.Id, Numero = "VVT" + sufijo,
            Estado = conPlan ? EstadoVenta.Presupuesto : EstadoVenta.PendienteFinanciacion,
            TipoPago = TipoPago.CreditoPersonal, Total = Total, Subtotal = Total, FechaVenta = DateTime.UtcNow,
            FechaConfiguracionCredito = conPlan ? actividadUtc : null,
            AperturaCajaId = fx.AperturaCajaId,
            Detalles = new List<VentaDetalle>
            {
                new() { ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = Total, Subtotal = Total }
            }
        };
        ctx.Ventas.Add(venta);
        await ctx.SaveChangesAsync();

        await ctx.Database.ExecuteSqlAsync($"UPDATE [Ventas] SET [CreatedAt] = {actividadUtc}, [UpdatedAt] = NULL WHERE [Id] = {venta.Id}");
        await ctx.Database.ExecuteSqlAsync($"UPDATE [Creditos] SET [CreatedAt] = {actividadUtc}, [UpdatedAt] = NULL WHERE [Id] = {credito.Id}");
        return new Semilla(venta.Id, credito.Id, cliente.Id, producto.Id, sufijo);
    });

    /// <summary>Crédito sin confirmar que nunca tuvo venta (se cargó aparte): no vence, se revisa a mano.</summary>
    private Task<int> SembrarCreditoSinVentaAsync(DateTime actividadUtc) => ConContextoAsync(async ctx =>
    {
        var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var cliente = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = sufijo, Nombre = "Vto", Apellido = "QA" + sufijo,
            Telefono = "0000000000", Domicilio = "QA 123", PuntajeCliente = 5, NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
        };
        ctx.Clientes.Add(cliente);
        await ctx.SaveChangesAsync();
        var credito = new Credito
        {
            ClienteId = cliente.Id, Numero = "CRSV" + sufijo, Estado = EstadoCredito.PendienteConfiguracion,
            MontoSolicitado = 3_000m, MontoAprobado = 3_000m, SaldoPendiente = 3_000m, TasaInteres = 0m
        };
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();
        await ctx.Database.ExecuteSqlAsync($"UPDATE [Creditos] SET [CreatedAt] = {actividadUtc}, [UpdatedAt] = NULL WHERE [Id] = {credito.Id}");
        return credito.Id;
    });
}
