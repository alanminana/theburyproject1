using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// Fase 4.8 — recepción de dólares billete y cobro en dólares declarado vs. cierre de caja, con SERVICIOS REALES contra SQL Server real.
//
// La recepción, la declaración del cobro en dólares (D48-04) y el cierre toman el MISMO bloqueo de la apertura. Se verifica que:
//  * con el cierre en curso, la recepción espera y se rechaza sin dejar nada (ni egreso en pesos ni dólares);
//  * con la recepción en vuelo, el cierre espera e incorpora el cambio en pesos y los dólares;
//  * con una declaración en vuelo, el cierre espera y se rechaza: no se cierra con un cobro en dólares pendiente;
//  * con un movimiento manual en dólares en vuelo, el cierre espera e incorpora esos dólares al arqueo (L6);
//  * un sobrante de dólares sin dólares esperados cierra con el arqueo completo (CK_CierresCaja_ArqueoDolares en SQL Server real, L6).
// Mismo gate que el resto del harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL con catálogo «qa_fin_conc*». Catálogo propio «<base>_usdrec».
// Un deadlock, un timeout o una operación colgada nunca cuentan como rechazo ni como PASS.
// ---------------------------------------------------------------------------------------------

/// <summary>Caja en dólares abierta en el arnés (fuera del laboratorio la compuerta real la cierra por código).</summary>
internal sealed class CompuertaDolarizacionAbierta : IPermisosDolares
{
    public string? MotivoSinCajaDolares() => null;
    public string? MotivoSinPactarDolares() => null;
}

public sealed class CajaDolaresRecepcionSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_usdrec";

    protected override void ConfigurarServicios(IServiceCollection services)
    {
        services.RemoveAll<IPermisosDolares>();
        services.AddSingleton<IPermisosDolares, CompuertaDolarizacionAbierta>();
    }
}

public class CajaDolaresRecepcionVsCierreSqlServerTests : IClassFixture<CajaDolaresRecepcionSqlHostFixture>
{
    private const decimal Cotizacion = 1_000m;
    private const decimal TotalVenta = 145_500m;
    private const decimal Usd = 150m;              // = $ 150.000: vuelto $ 4.500
    private const decimal Fondo = 10_000m;

    private static readonly TimeSpan EsperaCompuerta = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EsperaObservacion = TimeSpan.FromSeconds(7);
    private static readonly TimeSpan EsperaResultado = TimeSpan.FromSeconds(60);

    private readonly CajaDolaresRecepcionSqlHostFixture _fx;
    private readonly ITestOutputHelper _out;

    public CajaDolaresRecepcionVsCierreSqlServerTests(CajaDolaresRecepcionSqlHostFixture fx, ITestOutputHelper output)
    {
        _fx = fx;
        _out = output;
        if (ConcEnv.SkipReason() == null)
            _out.WriteLine($"[modo SQL] READ_COMMITTED_SNAPSHOT={(_fx.RcsiActivo ? "ON" : "OFF")} (verificado en sys.databases)");
    }

    private static GatePlan Compuerta(string nombre, string fragmentoSql) =>
        new(nombre, sql => sql.Contains(fragmentoSql, StringComparison.Ordinal));

    private static GatePlan CierreAntesDeInsertar() => Compuerta("cierre/antes-de-insertar-cierre", "INSERT INTO [CierresCaja]");

    /// <summary>Recepción detenida antes de insertar el ingreso en dólares: el egreso en pesos ya está escrito bajo el bloqueo, sin commit.</summary>
    private static GatePlan RecepcionEnVuelo() => Compuerta("recepcion/en-vuelo", "INSERT INTO [MovimientosCajaDolares]");

    private static GatePlan DeclaracionEnVuelo() => Compuerta("declaracion/en-vuelo", "INSERT INTO [CobrosDolaresPendientes]");

    // ------------------------------------------------------------------ siembra

    private sealed record Escenario(int AperturaId, int VentaId, int CotizacionId);

    private async Task<Escenario> SembrarAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var servicio = ActivatorUtilities.CreateInstance<DolarCotizacionService>(sp, new DolarActualizacionCandado());
        var r = await servicio.CargarManualAsync(new CargaManualDolar(Cotizacion, null, null, "Cotización de la prueba", true), "qaconc");
        Assert.True(r.Exitoso, r.Mensaje);
        var cotizacionId = (await sp.GetRequiredService<ICotizacionDeudaProvider>().ObtenerAsync())!.Id;

        var ctx = sp.GetRequiredService<AppDbContext>();
        var aperturaId = await ConcSeed.SembrarAperturaAsync(ctx);
        // Fondo en pesos para el vuelto (el cambio sale en efectivo).
        var apertura = await ctx.AperturasCaja.FirstAsync(a => a.Id == aperturaId);
        apertura.MontoInicial = Fondo;
        await ctx.SaveChangesAsync();
        var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var cliente = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = sufijo, Nombre = "UsdRec", Apellido = "QA" + sufijo,
            Telefono = "0000000000", Domicilio = "QA 123", PuntajeCliente = 5, NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
        };
        ctx.Clientes.Add(cliente);
        await ctx.SaveChangesAsync();
        var venta = new Venta
        {
            Numero = "VUR" + sufijo, ClienteId = cliente.Id, Estado = EstadoVenta.Confirmada, TipoPago = TipoPago.Efectivo,
            Total = TotalVenta, Subtotal = TotalVenta, FechaVenta = DateTime.UtcNow, AperturaCajaId = aperturaId
        };
        ctx.Ventas.Add(venta);
        await ctx.SaveChangesAsync();
        ctx.MovimientosCaja.Add(new MovimientoCaja
        {
            AperturaCajaId = aperturaId, Tipo = TipoMovimientoCaja.Ingreso, Concepto = ConceptoMovimientoCaja.VentaEfectivo, Monto = TotalVenta,
            TipoPago = TipoPago.Efectivo, Descripcion = "Venta QA", Referencia = venta.Numero, VentaId = venta.Id, ReferenciaId = venta.Id,
            Usuario = ConcCurrentUser.Usuario, FechaMovimiento = DateTime.UtcNow
        });
        await ctx.SaveChangesAsync();
        return new Escenario(aperturaId, venta.Id, cotizacionId);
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

    private Task<string> RecibirAsync(Escenario e, GatePlan? plan = null) =>
        Task.Run(() => EjecutarAsync(plan, async sp =>
        {
            var r = await sp.GetRequiredService<ICajaDolaresService>().RecibirAsync(
                new RecepcionDolares(e.AperturaId, Usd, e.VentaId, null, e.CotizacionId, Guid.NewGuid()), ConcCurrentUser.Usuario);
            return r.Movimiento.Id;
        }));

    private Task<string> DeclararAsync(Escenario e, GatePlan? plan = null) =>
        Task.Run(() => EjecutarAsync(plan, async sp =>
            (await sp.GetRequiredService<ICajaDolaresService>().DeclararAsync(e.AperturaId, e.VentaId, null, ConcCurrentUser.Usuario)).Id));

    private Task<string> CerrarAsync(int aperturaId, decimal efectivo, decimal? dolares, GatePlan? plan = null) =>
        Task.Run(() => EjecutarAsync(plan, async sp =>
            (await sp.GetRequiredService<ICajaService>().CerrarCajaAsync(new CerrarCajaViewModel
            {
                AperturaCajaId = aperturaId, EfectivoContado = efectivo, DolaresContados = dolares,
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

    private sealed record Foto(bool Cerrada, int Cambios, int IngresosUsd, int Declaraciones, CierreCaja? Cierre);

    private async Task<Foto> FotoAsync(Escenario e)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ap = await ctx.AperturasCaja.AsNoTracking().Include(a => a.Cierre).FirstAsync(a => a.Id == e.AperturaId);
        // Todas las aperturas: nada rechazado puede caer en otra caja.
        var cambios = await ctx.MovimientosCaja.AsNoTracking().CountAsync(m => m.Concepto == ConceptoMovimientoCaja.CambioMoneda && m.Referencia != null
            && m.Referencia.Contains("VUR") && m.AperturaCajaId == e.AperturaId);
        var usd = await ctx.MovimientosCajaDolares.AsNoTracking().CountAsync(m => m.VentaId == e.VentaId);
        var declaraciones = await ctx.CobrosDolaresPendientes.AsNoTracking().CountAsync(p => p.VentaId == e.VentaId);
        return new Foto(ap.Cerrada, cambios, usd, declaraciones, ap.Cierre);
    }

    // ------------------------------------------------------------------ pruebas

    [SqlServerConcFact(DisplayName = "SQL SERVER EFIMERO [USD-REC-01]: Recepcion_ConElCierreEnCurso_EsperaYSeRechazaSinEfectos")]
    [Trait("Categoria", "SqlServerRegresion")]
    public async Task Recepcion_ConElCierreEnCurso_EsperaYSeRechazaSinEfectos()
    {
        var e = await SembrarAsync();
        var plan = CierreAntesDeInsertar();
        Task<string>? cierre = null, recepcion = null;
        bool bloqueada;
        try
        {
            cierre = CerrarAsync(e.AperturaId, efectivo: Fondo + TotalVenta, dolares: null, plan);
            Assert.True(await LlegoALaCompuertaAsync(plan, cierre), "El cierre no llegó a la compuerta.");
            recepcion = RecibirAsync(e);
            bloqueada = await QuedaBloqueadaAsync(recepcion);
        }
        finally
        {
            plan.Release.TrySetResult();
        }

        var resCierre = await ResultadoAsync("cierre", cierre!, plan);
        var resRecepcion = await ResultadoAsync("recepcion", recepcion!, plan);
        var foto = await FotoAsync(e);
        _out.WriteLine($"[USD-REC-01] bloqueada={bloqueada} cierre={resCierre} recepcion={resRecepcion} foto={foto}");

        Assert.True(bloqueada, "La recepción no esperó el bloqueo de la apertura tomado por el cierre.");
        NoEsFalloDeInfraestructura("cierre", resCierre);
        NoEsFalloDeInfraestructura("recepcion", resRecepcion);
        Assert.StartsWith("OK(", resCierre);
        Assert.Contains("caja cerrada", resRecepcion);
        Assert.True(foto.Cerrada);
        Assert.Equal((0, 0, 0), (foto.Cambios, foto.IngresosUsd, foto.Declaraciones));
        Assert.Equal(0m, foto.Cierre!.TotalEgresosSistema);
        Assert.Null(foto.Cierre.ArqueoDolaresEsperado);
    }

    [SqlServerConcFact(DisplayName = "SQL SERVER EFIMERO [USD-REC-02]: CierreDuranteUnaRecepcionEnVuelo_EsperaEIncorporaAmbasMonedas")]
    [Trait("Categoria", "SqlServerRegresion")]
    public async Task CierreDuranteUnaRecepcionEnVuelo_EsperaEIncorporaAmbasMonedas()
    {
        var e = await SembrarAsync();
        var plan = RecepcionEnVuelo();
        Task<string>? cierre = null, recepcion = null;
        bool bloqueado;
        try
        {
            recepcion = RecibirAsync(e, plan);
            Assert.True(await LlegoALaCompuertaAsync(plan, recepcion), "La recepción no llegó a la compuerta.");
            // Pesos esperados tras la recepción: 10.000 + 145.500 − 150.000 = 5.500 (el vuelto salió del fondo).
            cierre = CerrarAsync(e.AperturaId, efectivo: Fondo + TotalVenta - Usd * Cotizacion, dolares: Usd);
            bloqueado = await QuedaBloqueadaAsync(cierre);
        }
        finally
        {
            plan.Release.TrySetResult();
        }

        var resRecepcion = await ResultadoAsync("recepcion", recepcion!, plan);
        var resCierre = await ResultadoAsync("cierre", cierre!, plan);
        var foto = await FotoAsync(e);
        _out.WriteLine($"[USD-REC-02] bloqueado={bloqueado} recepcion={resRecepcion} cierre={resCierre} foto={foto}");

        Assert.True(bloqueado, "El cierre no esperó a la recepción en vuelo.");
        NoEsFalloDeInfraestructura("recepcion", resRecepcion);
        NoEsFalloDeInfraestructura("cierre", resCierre);
        Assert.StartsWith("OK(", resRecepcion);
        Assert.StartsWith("OK(", resCierre);
        Assert.Equal((true, 1, 1), (foto.Cerrada, foto.Cambios, foto.IngresosUsd));
        Assert.Equal(150_000m, foto.Cierre!.TotalEgresosSistema);         // el cambio (con el vuelto) entró en el arqueo en pesos
        Assert.Equal((Usd, Usd, 0m), (foto.Cierre.ArqueoDolaresEsperado, foto.Cierre.ArqueoDolaresContado, foto.Cierre.ArqueoDolaresDiferencia));
    }

    [SqlServerConcFact(DisplayName = "SQL SERVER EFIMERO [USD-REC-03]: CierreDuranteUnaDeclaracionEnVuelo_EsperaYSeRechaza")]
    [Trait("Categoria", "SqlServerRegresion")]
    public async Task CierreDuranteUnaDeclaracionEnVuelo_EsperaYSeRechaza()
    {
        var e = await SembrarAsync();
        var plan = DeclaracionEnVuelo();
        Task<string>? cierre = null, declaracion = null;
        bool bloqueado;
        try
        {
            declaracion = DeclararAsync(e, plan);
            Assert.True(await LlegoALaCompuertaAsync(plan, declaracion), "La declaración no llegó a la compuerta.");
            cierre = CerrarAsync(e.AperturaId, efectivo: Fondo + TotalVenta, dolares: null);
            bloqueado = await QuedaBloqueadaAsync(cierre);
        }
        finally
        {
            plan.Release.TrySetResult();
        }

        var resDeclaracion = await ResultadoAsync("declaracion", declaracion!, plan);
        var resCierre = await ResultadoAsync("cierre", cierre!, plan);
        var foto = await FotoAsync(e);
        _out.WriteLine($"[USD-REC-03] bloqueado={bloqueado} declaracion={resDeclaracion} cierre={resCierre} foto={foto}");

        Assert.True(bloqueado, "El cierre no esperó a la declaración en vuelo.");
        NoEsFalloDeInfraestructura("declaracion", resDeclaracion);
        NoEsFalloDeInfraestructura("cierre", resCierre);
        Assert.StartsWith("OK(", resDeclaracion);
        Assert.Contains("cobros en dólares billete sin completar", resCierre);
        Assert.False(foto.Cerrada);
        Assert.Equal(1, foto.Declaraciones);
    }

    [SqlServerConcFact(DisplayName = "SQL SERVER EFIMERO [USD-REC-04]: CierreDuranteUnMovimientoManualEnDolaresEnVuelo_EsperaEIncorporaLosDolares")]
    [Trait("Categoria", "SqlServerRegresion")]
    public async Task CierreDuranteUnMovimientoManualEnDolaresEnVuelo_EsperaEIncorporaLosDolares()
    {
        var e = await SembrarAsync();
        var plan = Compuerta("manual-usd/en-vuelo", "INSERT INTO [MovimientosCajaDolares]");
        Task<string>? cierre = null, manual = null;
        bool bloqueado;
        try
        {
            manual = Task.Run(() => EjecutarAsync(plan, async sp =>
                (await sp.GetRequiredService<ICajaDolaresService>().RegistrarManualAsync(new MovimientoDolaresManual(e.AperturaId,
                    TipoMovimientoCaja.Ingreso, ConceptoMovimientoCaja.DepositoEfectivo, 20m, "QA conc", null, null, Guid.NewGuid()),
                    ConcCurrentUser.Usuario)).Id));
            Assert.True(await LlegoALaCompuertaAsync(plan, manual), "El movimiento manual en dólares no llegó a la compuerta.");
            cierre = CerrarAsync(e.AperturaId, efectivo: Fondo + TotalVenta, dolares: 20m);
            bloqueado = await QuedaBloqueadaAsync(cierre);
        }
        finally
        {
            plan.Release.TrySetResult();
        }

        var resManual = await ResultadoAsync("manual", manual!, plan);
        var resCierre = await ResultadoAsync("cierre", cierre!, plan);
        var foto = await FotoAsync(e);
        _out.WriteLine($"[USD-REC-04] bloqueado={bloqueado} manual={resManual} cierre={resCierre} foto={foto}");

        Assert.True(bloqueado, "El cierre no esperó al movimiento manual en dólares en vuelo.");
        NoEsFalloDeInfraestructura("manual", resManual);
        NoEsFalloDeInfraestructura("cierre", resCierre);
        Assert.StartsWith("OK(", resManual);
        Assert.StartsWith("OK(", resCierre);
        Assert.True(foto.Cerrada);
        Assert.Equal((0m, 20m, 0m, 20m, 20m, 0m), (foto.Cierre!.ArqueoDolaresInicial, foto.Cierre.ArqueoDolaresIngresos, foto.Cierre.ArqueoDolaresEgresos,
            foto.Cierre.ArqueoDolaresEsperado, foto.Cierre.ArqueoDolaresContado, foto.Cierre.ArqueoDolaresDiferencia));
        Assert.Null(foto.Cierre.ArqueoDolaresJustificacion);
    }

    [SqlServerConcFact(DisplayName = "SQL SERVER EFIMERO [USD-REC-05]: Cierre_SobranteDeDolaresSinDolaresEsperados_CumpleElCheckDelArqueo")]
    [Trait("Categoria", "SqlServerRegresion")]
    public async Task Cierre_SobranteDeDolaresSinDolaresEsperados_CumpleElCheckDelArqueo()
    {
        var e = await SembrarAsync();

        var resCierre = await ResultadoAsync("cierre", CerrarAsync(e.AperturaId, efectivo: Fondo + TotalVenta, dolares: 50m));
        var foto = await FotoAsync(e);
        _out.WriteLine($"[USD-REC-05] cierre={resCierre} foto={foto}");

        NoEsFalloDeInfraestructura("cierre", resCierre);
        Assert.StartsWith("OK(", resCierre);
        Assert.True(foto.Cerrada);
        Assert.Equal((0m, 0m, 0m, 0m, 50m, 50m), (foto.Cierre!.ArqueoDolaresInicial, foto.Cierre.ArqueoDolaresIngresos, foto.Cierre.ArqueoDolaresEgresos,
            foto.Cierre.ArqueoDolaresEsperado, foto.Cierre.ArqueoDolaresContado, foto.Cierre.ArqueoDolaresDiferencia));
        Assert.Equal("QA conc (diferencia esperada por la carrera)", foto.Cierre.ArqueoDolaresJustificacion);
        Assert.False(foto.Cierre.TieneDiferencia);
    }
}
