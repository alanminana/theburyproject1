using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// Fase 4.6 — cobro de un crédito en dólares vs. cierre de caja, con SERVICIOS REALES contra SQL Server real.
//
// Hallazgo de la revisión de Codex en 4.6: el cobro en dólares leía «la apertura activa del usuario» DENTRO de su transacción
// serializable (RangeS-S retenido sobre AperturasCaja) y después pedía el UPDLOCK de la apertura; el cierre ya tenía U y necesitaba X
// para marcarla cerrada: ciclo U/X vs. RangeS-S/U, el mismo deadlock que H-CAJA-4 en pesos. Corrección: la apertura candidata se
// resuelve ANTES de la transacción y CajaService.RegistrarMovimientoCuotaAsync la revalida bajo su propio bloqueo.
//
// Arnés aislado: catálogo propio «<base>_usdcaja» (creado y borrado por el fixture), aperturas propias de cada prueba, compuerta
// determinista (ConcGateInterceptor) y la compuerta de dólares del laboratorio simulada con la regla real de cotización. Mismo gate
// que el resto del harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL con catálogo «qa_fin_conc*». Un deadlock, un timeout o una operación
// colgada nunca cuentan como rechazo ni como PASS.
// ---------------------------------------------------------------------------------------------

public sealed class CobranzaDolaresVsCierreCajaSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_usdcaja";

    protected override void ConfigurarServicios(IServiceCollection services)
    {
        services.RemoveAll<ICompuertaCreditosDolarizados>();
        services.AddScoped<ICompuertaCreditosDolarizados, CompuertaLaboratorioSimulada>();
    }
}

public class CobranzaDolaresVsCierreCajaSqlServerTests : IClassFixture<CobranzaDolaresVsCierreCajaSqlHostFixture>
{
    private const decimal Cotizacion = 1_600m;
    private const decimal UsdCuota = 100m;
    private const decimal PesosCuota = UsdCuota * Cotizacion;   // 160.000

    private static readonly TimeSpan EsperaCompuerta = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EsperaObservacion = TimeSpan.FromSeconds(7);
    private static readonly TimeSpan EsperaResultado = TimeSpan.FromSeconds(60);

    private readonly CobranzaDolaresVsCierreCajaSqlHostFixture _fx;
    private readonly ITestOutputHelper _out;

    public CobranzaDolaresVsCierreCajaSqlServerTests(CobranzaDolaresVsCierreCajaSqlHostFixture fx, ITestOutputHelper output)
    {
        _fx = fx;
        _out = output;
        if (ConcEnv.SkipReason() == null)
            _out.WriteLine($"[modo SQL] READ_COMMITTED_SNAPSHOT={(_fx.RcsiActivo ? "ON" : "OFF")} (verificado en sys.databases)");
    }

    // ------------------------------------------------------------------ compuertas

    private static GatePlan Compuerta(string nombre, string fragmentoSql) =>
        new(nombre, sql => sql.Contains(fragmentoSql, StringComparison.Ordinal));

    /// <summary>Cierre detenido justo antes de insertar CierreCaja: ya tomó el bloqueo de la apertura y leyó los movimientos.</summary>
    private static GatePlan CierreAntesDeInsertar() => Compuerta("cierre/antes-de-insertar-cierre", "INSERT INTO [CierresCaja]");

    /// <summary>Cobro detenido justo antes de insertar el PagoCuota: cuota y movimiento de caja ya escritos bajo el bloqueo, sin commit.</summary>
    private static GatePlan CobroEnVuelo() => Compuerta("cobro-usd/en-vuelo", "INSERT INTO [PagosCuota]");

    // ------------------------------------------------------------------ siembra

    private async Task PublicarCotizacionAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var servicio = ActivatorUtilities.CreateInstance<DolarCotizacionService>(scope.ServiceProvider, new DolarActualizacionCandado());
        var r = await servicio.CargarManualAsync(new CargaManualDolar(Cotizacion, null, null, "Cotización de la prueba", true), "qaconc");
        Assert.True(r.Exitoso, r.Mensaje);
    }

    /// <summary>Apertura PROPIA de la prueba: es la más reciente del usuario, así que el cobro la elige; el cierre no afecta a otras pruebas.</summary>
    private async Task<int> NuevaAperturaAsync()
    {
        using var scope = _fx.Services.CreateScope();
        return await ConcSeed.SembrarAperturaAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private sealed record CreditoUsd(int CreditoId, int CuotaId);

    /// <summary>Crédito en dólares Generado con una cuota de US$ 100 sin interés (CHECK reales).</summary>
    private async Task<CreditoUsd> SembrarCreditoUsdAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var cliente = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = sufijo, Nombre = "UsdCaja", Apellido = "QA" + sufijo,
            Telefono = "0000000000", Domicilio = "QA 123", PuntajeCliente = 5, NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
        };
        ctx.Clientes.Add(cliente);
        await ctx.SaveChangesAsync();

        ctx.CreditosEnDolaresAutorizados = true; // solo para sembrar el escenario
        var credito = new Credito
        {
            ClienteId = cliente.Id, Numero = "CUC" + sufijo, Estado = EstadoCredito.Generado, Modalidad = ModalidadCredito.Dolares,
            MontoFinanciadoUsd = UsdCuota, SaldoPendienteUsd = UsdCuota, TipoCambioOrigen = 1_000m,
            MontoSolicitado = UsdCuota * 1_000m, MontoAprobado = UsdCuota * 1_000m, SaldoPendiente = UsdCuota * 1_000m,
            CantidadCuotas = 1, FechaPrimeraCuota = DateTime.UtcNow.AddMonths(1)
        };
        credito.Cuotas.Add(new Cuota
        {
            NumeroCuota = 1, FechaVencimiento = DateTime.UtcNow.AddMonths(1), Estado = EstadoCuota.Pendiente,
            MontoCapitalUsd = UsdCuota, MontoInteresUsd = 0m, MontoTotalUsd = UsdCuota, MontoPagadoUsd = 0m,
            MontoCapital = UsdCuota * 1_000m, MontoInteres = 0m, MontoTotal = UsdCuota * 1_000m
        });
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();
        return new CreditoUsd(credito.Id, credito.Cuotas.Single().Id);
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
            return Clasificar(ex);
        }
        finally
        {
            ConcGateInterceptor.Plan.Value = null;
        }
    }

    private static string Clasificar(Exception ex)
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

    private Task<string> CobrarUsdAsync(CreditoUsd c, GatePlan? plan = null) =>
        Task.Run(() => EjecutarAsync(plan, async sp =>
        {
            var ctx = sp.GetRequiredService<AppDbContext>();
            var rowVersion = await ctx.Cuotas.ConCreditosEnDolares().AsNoTracking().Where(x => x.Id == c.CuotaId).Select(x => x.RowVersion).FirstAsync();
            var vigente = (await sp.GetRequiredService<ICotizacionDeudaProvider>().ObtenerAsync())!.Id;
            var r = await sp.GetRequiredService<ICreditoService>().RegistrarPagoCuotaIndividualAsync(
                new PagoCuotaIndividualComando(c.CuotaId, PesosCuota, "Efectivo", null, null, rowVersion, Guid.NewGuid(), null, vigente));
            return r!.PagoCuotaId;
        }));

    private Task<string> CerrarAsync(int aperturaId, decimal efectivo, GatePlan? plan = null) =>
        Task.Run(() => EjecutarAsync(plan, async sp =>
        {
            var cierre = await sp.GetRequiredService<ICajaService>().CerrarCajaAsync(
                new CerrarCajaViewModel
                {
                    AperturaCajaId = aperturaId, EfectivoContado = efectivo,
                    JustificacionDiferencia = "QA conc (diferencia esperada por la carrera)"
                }, ConcCurrentUser.Usuario);
            return cierre.Id;
        }));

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

    /// <summary>true si la operación NO terminó dentro de la ventana de observación (= quedó esperando un bloqueo).</summary>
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

    // ------------------------------------------------------------------ fotos e invariantes

    private sealed record Foto(EstadoCuota Estado, decimal PagadoUsd, decimal PagadoPesos, int Pagos, int CobrosEnCaja, decimal SaldoUsd, decimal PesosEnCaja);

    private async Task<Foto> FotoAsync(CreditoUsd c, int aperturaId)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cuota = await ctx.Cuotas.ConCreditosEnDolares().AsNoTracking().Include(x => x.Credito).FirstAsync(x => x.Id == c.CuotaId);
        var pagos = await ctx.PagosCuota.ConCreditosEnDolares().AsNoTracking().CountAsync(p => p.CuotaId == c.CuotaId && !p.IsDeleted);
        // Todas las cajas: un cobro rechazado tampoco puede caer en otra apertura.
        var cobros = await ctx.MovimientosCaja.AsNoTracking()
            .Where(m => m.Concepto == ConceptoMovimientoCaja.CobroCuota && m.ReferenciaId == c.CuotaId && !m.IsDeleted).ToListAsync();
        _ = aperturaId;
        return new Foto(cuota.Estado, cuota.MontoPagadoUsd ?? 0m, cuota.MontoPagado, pagos, cobros.Count,
            cuota.Credito.SaldoPendienteUsd ?? 0m, cobros.Sum(m => m.Monto));
    }

    private async Task<(bool Cerrada, int Cierres, CierreCaja? Cierre)> FotoAperturaAsync(int aperturaId)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ap = await ctx.AperturasCaja.AsNoTracking().FirstAsync(a => a.Id == aperturaId);
        var cierres = await ctx.CierresCaja.AsNoTracking().Where(x => x.AperturaCajaId == aperturaId).ToListAsync();
        return (ap.Cerrada, cierres.Count, cierres.SingleOrDefault());
    }

    /// <summary>I-CAJA: el libro en efectivo de una apertura cerrada coincide con su CierreCaja (nada entra después del cierre).</summary>
    private async Task<List<string>> ViolacionesCierreAsync(int aperturaId)
    {
        var v = new List<string>();
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ap = await ctx.AperturasCaja.AsNoTracking().Include(a => a.Cierre).FirstAsync(a => a.Id == aperturaId);
        var movs = await ctx.MovimientosCaja.AsNoTracking()
            .Where(m => m.AperturaCajaId == aperturaId && !m.IsDeleted && m.TipoPago == TipoPago.Efectivo).ToListAsync();
        var ingresos = movs.Where(m => m.Tipo == TipoMovimientoCaja.Ingreso).Sum(m => m.Monto);
        if (ap.Cerrada && ap.Cierre == null) v.Add("Apertura cerrada sin CierreCaja.");
        if (ap.Cierre != null && ap.Cierre.TotalIngresosSistema != ingresos)
            v.Add($"Ingresos en efectivo del libro ({ingresos}) ≠ CierreCaja.TotalIngresosSistema ({ap.Cierre.TotalIngresosSistema}): movimiento posterior al cierre.");
        return v;
    }

    private void Informe(string escenario, params string[] lineas)
    {
        _out.WriteLine($"[{escenario}]");
        foreach (var l in lineas) _out.WriteLine("  " + l);
    }

    // ------------------------------------------------------------------ pruebas

    /// <summary>
    /// El cierre gana: tomó el bloqueo de la apertura y está detenido antes de insertar CierreCaja. El cobro en dólares debe QUEDAR
    /// ESPERANDO (si confirmara quedaría fuera del arqueo) y, al liberar el cierre, rechazarse sin efectos: ni pago, ni movimiento de
    /// caja (en ninguna apertura), ni dólares acreditados. Es el orden que con la apertura leída dentro de la transacción terminaba en deadlock.
    /// </summary>
    [SqlServerConcFact(DisplayName = "SQL SERVER EFIMERO [USD-CAJA-01]: CobroEnDolares_CierrePrimero_EsperaYSeRechazaSinDeadlock")]
    [Trait("Categoria", "SqlServerRegresion")]
    [Trait("Hallazgo", "F4.6-Codex-deadlock-cobro-usd-cierre")]
    public async Task CobroEnDolares_ConElCierreEnCurso_QuedaEsperandoYSeRechazaSinEfectos()
    {
        await PublicarCotizacionAsync();
        var aperturaId = await NuevaAperturaAsync();
        var c = await SembrarCreditoUsdAsync();
        var antes = await FotoAsync(c, aperturaId);
        var plan = CierreAntesDeInsertar();

        Task<string>? cierre = null, cobro = null;
        bool bloqueado;
        try
        {
            cierre = CerrarAsync(aperturaId, efectivo: 0m, plan);
            Assert.True(await LlegoALaCompuertaAsync(plan, cierre), "El cierre no llegó a la compuerta.");
            cobro = CobrarUsdAsync(c);
            bloqueado = await QuedaBloqueadaAsync(cobro);
        }
        finally
        {
            plan.Release.TrySetResult();
        }

        var resCierre = await ResultadoAsync("cierre", cierre!, plan);
        var resCobro = await ResultadoAsync("cobro", cobro!, plan);
        var despues = await FotoAsync(c, aperturaId);
        var apertura = await FotoAperturaAsync(aperturaId);
        var viol = await ViolacionesCierreAsync(aperturaId);

        Informe("USD-CAJA-01", $"cobro bloqueado por el cierre = {bloqueado}", $"cierre={resCierre}", $"cobro={resCobro}",
            $"antes={antes}", $"despues={despues}", $"apertura cerrada={apertura.Cerrada} cierres={apertura.Cierres}",
            "invariante I-CAJA: " + (viol.Count == 0 ? "OK" : string.Join(" | ", viol)));

        Assert.True(bloqueado, "El cobro en dólares no esperó el bloqueo de la apertura tomado por el cierre.");
        NoEsFalloDeInfraestructura("cobro", resCobro);
        NoEsFalloDeInfraestructura("cierre", resCierre);
        Assert.StartsWith("OK(", resCierre);
        Assert.False(resCobro.StartsWith("OK(", StringComparison.Ordinal), $"El cobro en dólares confirmó sobre una caja cerrada: {resCobro}");
        Assert.True(apertura.Cerrada && apertura.Cierres == 1);
        Assert.Empty(viol);
        Assert.Equal(antes, despues);                                    // rollback completo
        Assert.Equal(0, despues.Pagos);
        Assert.Equal(0, despues.CobrosEnCaja);
        Assert.Equal(0m, despues.PagadoUsd);
        Assert.Equal(0m, apertura.Cierre!.TotalIngresosSistema);
        Assert.Equal(0m, apertura.Cierre.Diferencia);
    }

    /// <summary>
    /// El cobro gana: está en vuelo (cuota y movimiento de caja escritos bajo el bloqueo de la apertura, sin commit). El cierre debe esperar
    /// y, al confirmarse el cobro, incorporarlo: ingresos del arqueo = pesos cobrados, diferencia cero, dólares acreditados exactos.
    /// </summary>
    [SqlServerConcFact(DisplayName = "SQL SERVER EFIMERO [USD-CAJA-02]: CobroEnDolares_CobroPrimero_ElCierreEsperaEIncorpora")]
    [Trait("Categoria", "SqlServerRegresion")]
    [Trait("Hallazgo", "F4.6-Codex-deadlock-cobro-usd-cierre")]
    public async Task CierreDuranteUnCobroEnDolaresEnVuelo_EsperaEIncorporaLosPesosCobrados()
    {
        await PublicarCotizacionAsync();
        var aperturaId = await NuevaAperturaAsync();
        var c = await SembrarCreditoUsdAsync();
        var plan = CobroEnVuelo();

        Task<string>? cobro = null, cierre = null;
        bool bloqueado;
        try
        {
            cobro = CobrarUsdAsync(c, plan);
            Assert.True(await LlegoALaCompuertaAsync(plan, cobro), "El cobro no llegó a la compuerta.");
            cierre = CerrarAsync(aperturaId, efectivo: PesosCuota);
            bloqueado = await QuedaBloqueadaAsync(cierre);
        }
        finally
        {
            plan.Release.TrySetResult();
        }

        var resCobro = await ResultadoAsync("cobro", cobro!, plan);
        var resCierre = await ResultadoAsync("cierre", cierre!, plan);
        var despues = await FotoAsync(c, aperturaId);
        var apertura = await FotoAperturaAsync(aperturaId);
        var viol = await ViolacionesCierreAsync(aperturaId);

        Informe("USD-CAJA-02", $"cierre bloqueado por el cobro en vuelo = {bloqueado}", $"cobro={resCobro}", $"cierre={resCierre}",
            $"despues={despues}",
            $"cierre: ingresos={apertura.Cierre?.TotalIngresosSistema} esperado={apertura.Cierre?.MontoEsperadoSistema} diferencia={apertura.Cierre?.Diferencia}",
            "invariante I-CAJA: " + (viol.Count == 0 ? "OK" : string.Join(" | ", viol)));

        Assert.True(bloqueado, "El cierre no esperó el bloqueo de la apertura tomado por el cobro en vuelo.");
        NoEsFalloDeInfraestructura("cobro", resCobro);
        NoEsFalloDeInfraestructura("cierre", resCierre);
        Assert.StartsWith("OK(", resCobro);
        Assert.StartsWith("OK(", resCierre);
        Assert.Empty(viol);
        Assert.True(apertura.Cerrada && apertura.Cierres == 1);
        Assert.Equal(PesosCuota, apertura.Cierre!.TotalIngresosSistema);  // el arqueo incorporó el cobro
        Assert.Equal(PesosCuota, apertura.Cierre.MontoEsperadoSistema);
        Assert.Equal(0m, apertura.Cierre.Diferencia);
        Assert.Equal(new Foto(EstadoCuota.Pagada, UsdCuota, PesosCuota, 1, 1, 0m, PesosCuota), despues);
    }

    /// <summary>
    /// La apertura se cierra DESPUÉS de que el cobro la eligió como candidata (fuera de la transacción) y ANTES de que tome sus bloqueos.
    /// Al reanudarse, el cobro revalida la apertura bajo bloqueo y se rechaza sin efectos; no usa otra caja.
    /// </summary>
    [SqlServerConcFact(DisplayName = "SQL SERVER EFIMERO [USD-CAJA-03]: CobroEnDolares_AperturaCerradaTrasLaSeleccionPrevia_SeRechaza")]
    [Trait("Categoria", "SqlServerRegresion")]
    [Trait("Hallazgo", "F4.6-Codex-deadlock-cobro-usd-cierre")]
    public async Task CobroEnDolares_SiLaAperturaCandidataSeCierraAntesDelBloqueo_SeRechazaSinEfectos()
    {
        await PublicarCotizacionAsync();
        var aperturaId = await NuevaAperturaAsync();
        var c = await SembrarCreditoUsdAsync();
        var antes = await FotoAsync(c, aperturaId);
        var plan = Compuerta("cobro-usd/antes-del-bloqueo-del-credito", "FROM [Creditos] WITH (UPDLOCK");

        Task<string>? cobro = null;
        string resCierre;
        try
        {
            cobro = CobrarUsdAsync(c, plan);
            Assert.True(await LlegoALaCompuertaAsync(plan, cobro), "El cobro no llegó a la compuerta previa a sus bloqueos.");
            resCierre = await ResultadoAsync("cierre", CerrarAsync(aperturaId, efectivo: 0m));
        }
        finally
        {
            plan.Release.TrySetResult();
        }

        var resCobro = await ResultadoAsync("cobro", cobro!, plan);
        var despues = await FotoAsync(c, aperturaId);
        var apertura = await FotoAperturaAsync(aperturaId);
        var viol = await ViolacionesCierreAsync(aperturaId);

        Informe("USD-CAJA-03", $"cierre={resCierre}", $"cobro={resCobro}", $"antes={antes}", $"despues={despues}",
            $"apertura cerrada={apertura.Cerrada} cierres={apertura.Cierres}");

        NoEsFalloDeInfraestructura("cobro", resCobro);
        NoEsFalloDeInfraestructura("cierre", resCierre);
        Assert.StartsWith("OK(", resCierre);
        Assert.False(resCobro.StartsWith("OK(", StringComparison.Ordinal), $"El cobro en dólares confirmó sobre una caja cerrada: {resCobro}");
        Assert.True(apertura.Cerrada && apertura.Cierres == 1);
        Assert.Empty(viol);
        Assert.Equal(antes, despues);
        Assert.Equal(0, despues.CobrosEnCaja);
    }
}
