using System.Reflection;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TheBuryProject.Data;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// Fase 4.2/4.3 — otorgamiento y cobranza de créditos en dólares con SERVICIOS REALES contra SQL Server real (migraciones completas, CHECK reales,
// aislamiento serializable, bloqueos de moneda). Solo se reemplaza la compuerta general (cerrada por los lectores pendientes y por el entorno de
// laboratorio) por una que aplica la MISMA regla de cotización y autorización, y la comprobación del contrato emitido (ver el fixture); todo lo
// demás es el código de producción.
// Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL con catálogo «qa_fin_conc*».
// ---------------------------------------------------------------------------------------------

/// <summary>Compuerta del laboratorio simulada: abierta y con la regla real de cotización (vigente; vencida solo para cobrar con autorización).</summary>
internal sealed class CompuertaLaboratorioSimulada(IDolarCotizacionService cotizaciones, AppDbContext contexto) : ICompuertaCreditosDolarizados
{
    public async Task<string?> MotivoDeBloqueoAsync(
        OperacionCreditoDolares operacion, AutorizacionCotizacionVencida? autorizacionVencida = null, CancellationToken cancellationToken = default)
    {
        var estado = (await cotizaciones.ObtenerEstadoAsync(cancellationToken)).Efectiva.Estado;
        return CompuertaCreditosDolarizados.Evaluar(null, true, estado, 0, operacion, autorizacionVencida?.EsValida == true);
    }

    public async Task AutorizarAsync(
        OperacionCreditoDolares operacion, AutorizacionCotizacionVencida? autorizacionVencida = null, CancellationToken cancellationToken = default)
    {
        var motivo = await MotivoDeBloqueoAsync(operacion, autorizacionVencida, cancellationToken);
        if (motivo != null) throw new CreditoDolarizadoNoHabilitadoException(motivo);
        contexto.OperacionAutorizada |= operacion;
    }
}

public sealed class CobranzaDolaresSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_cobusd";

    protected override void ConfigurarServicios(IServiceCollection services)
    {
        services.RemoveAll<ICompuertaCreditosDolarizados>();
        services.AddScoped<ICompuertaCreditosDolarizados, CompuertaLaboratorioSimulada>();
        // Etapa 2 (E-04): confirmar exige el contrato también en dólares. Emitirlo de verdad pide plantillas, el criterio C-12 abierto y un PDF en
        // disco, ajenos a lo que miden estas pruebas; igual que en ConfigurarVsConfirmar, «generado» = existe un contrato vigente de la venta.
        services.RemoveAll<IContratoVentaCreditoService>();
        services.AddScoped<IContratoVentaCreditoService>(sp =>
        {
            var proxy = DispatchProxy.Create<IContratoVentaCreditoService, ContratoVigenteEnBdProxy>();
            ((ContratoVigenteEnBdProxy)(object)proxy).Context = sp.GetRequiredService<AppDbContext>();
            return proxy;
        });
    }
}

public class CobranzaDolaresSqlServerTests : IClassFixture<CobranzaDolaresSqlHostFixture>
{
    private static readonly TimeSpan EsperaCompuerta = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EsperaObservacion = TimeSpan.FromSeconds(6);

    private readonly CobranzaDolaresSqlHostFixture _fx;
    private readonly ITestOutputHelper _out;

    public CobranzaDolaresSqlServerTests(CobranzaDolaresSqlHostFixture fx, ITestOutputHelper output)
    {
        _fx = fx;
        _out = output;
    }

    // ------------------------------------------------------------------ cotización y siembra

    /// <summary>Publica una cotización manual vigente por el servicio real (la que usan el otorgamiento y el cobro).</summary>
    private async Task PublicarAsync(decimal compra, GatePlan? plan = null)
    {
        ConcGateInterceptor.Plan.Value = plan;
        try
        {
            using var scope = _fx.Services.CreateScope();
            var servicio = ActivatorUtilities.CreateInstance<DolarCotizacionService>(scope.ServiceProvider, new DolarActualizacionCandado());
            var r = await servicio.CargarManualAsync(new CargaManualDolar(compra, null, null, "Cotización de la prueba", true), "qaconc");
            Assert.True(r.Exitoso, r.Mensaje);
        }
        finally
        {
            ConcGateInterceptor.Plan.Value = null;
        }
    }

    private async Task<int> CotizacionIdAsync()
    {
        using var scope = _fx.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<ICotizacionDeudaProvider>().ObtenerAsync())!.Id;
    }

    private sealed record CreditoUsd(int CreditoId, int ClienteId, int[] CuotaIds);

    /// <summary>Crédito en dólares Generado con <paramref name="cuotas"/> cuotas de <paramref name="usdPorCuota"/> sin interés, sembrado con las barreras y CHECK reales.</summary>
    private async Task<CreditoUsd> SembrarUsdAsync(int cuotas = 1, decimal usdPorCuota = 100m, decimal origen = 1_000m)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var cliente = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = sufijo, Nombre = "Usd", Apellido = "QA" + sufijo,
            Telefono = "0000000000", Domicilio = "QA 123", PuntajeCliente = 5, NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
        };
        ctx.Clientes.Add(cliente);
        await ctx.SaveChangesAsync();

        ctx.CreditosEnDolaresAutorizados = true; // solo para sembrar el escenario
        var credito = new Credito
        {
            ClienteId = cliente.Id, Numero = "CU" + sufijo, Estado = EstadoCredito.Generado, Modalidad = ModalidadCredito.Dolares,
            MontoFinanciadoUsd = cuotas * usdPorCuota, SaldoPendienteUsd = cuotas * usdPorCuota, TipoCambioOrigen = origen,
            MontoSolicitado = cuotas * usdPorCuota * origen, MontoAprobado = cuotas * usdPorCuota * origen, SaldoPendiente = cuotas * usdPorCuota * origen,
            CantidadCuotas = cuotas, FechaPrimeraCuota = DateTime.UtcNow.AddMonths(1)
        };
        for (var n = 1; n <= cuotas; n++)
            credito.Cuotas.Add(new Cuota
            {
                NumeroCuota = n, FechaVencimiento = DateTime.UtcNow.AddMonths(n), Estado = EstadoCuota.Pendiente,
                MontoCapitalUsd = usdPorCuota, MontoInteresUsd = 0m, MontoTotalUsd = usdPorCuota, MontoPagadoUsd = 0m,
                MontoCapital = usdPorCuota * origen, MontoInteres = 0m, MontoTotal = usdPorCuota * origen
            });
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();
        return new CreditoUsd(credito.Id, cliente.Id, credito.Cuotas.OrderBy(c => c.NumeroCuota).Select(c => c.Id).ToArray());
    }

    // ------------------------------------------------------------------ ejecución

    private async Task<string> EjecutarAsync(GatePlan? plan, Func<IServiceProvider, Task<string>> operacion)
    {
        try
        {
            ConcGateInterceptor.Plan.Value = plan;
            using var scope = _fx.Services.CreateScope();
            return await operacion(scope.ServiceProvider);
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
            if (e is SqlException sql && sql.Errors.Cast<SqlError>().Any(x => x.Number == 1205))
                return $"DEADLOCK_VICTIMA({ex.GetType().Name})";
        return $"{ex.GetType().Name}: {ex.Message}";
    }

    private Task<string> Cobrar(int cuotaId, decimal pesos, Guid? operacion = null, GatePlan? plan = null, string? motivoVencida = null, int? cotizacionMostrada = null) =>
        Task.Run(() => EjecutarAsync(plan, async sp =>
        {
            var ctx = sp.GetRequiredService<AppDbContext>();
            var rowVersion = await ctx.Cuotas.ConCreditosEnDolares().AsNoTracking().Where(c => c.Id == cuotaId).Select(c => c.RowVersion).FirstAsync();
            // El operador confirma la cotización que ve en ese momento (salvo que el test simule una vista desactualizada).
            var vigente = cotizacionMostrada ?? (await sp.GetRequiredService<ICotizacionDeudaProvider>().ObtenerAsync())?.Id;
            var r = await sp.GetRequiredService<ICreditoService>().RegistrarPagoCuotaIndividualAsync(
                new PagoCuotaIndividualComando(cuotaId, pesos, "Efectivo", null, null, rowVersion, operacion ?? Guid.NewGuid(), motivoVencida, vigente));
            return $"OK({r!.PagoCuotaId})";
        }));

    private static bool Ok(string resultado) => resultado.StartsWith("OK(", StringComparison.Ordinal);

    private async Task<Cuota> CuotaAsync(int id)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await ctx.Cuotas.ConCreditosEnDolares().AsNoTracking().Include(c => c.Pagos).Include(c => c.Credito).FirstAsync(c => c.Id == id);
    }

    private async Task<List<MovimientoCaja>> CajaDeLaCuotaAsync(int cuotaId)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await ctx.MovimientosCaja.AsNoTracking()
            .Where(m => m.Concepto == ConceptoMovimientoCaja.CobroCuota && m.ReferenciaId == cuotaId && !m.IsDeleted).ToListAsync();
    }

    /// <summary>Invariantes del libro: lo cobrado en pesos coincide en cuota, ledger y caja; los dólares cancelados coinciden en cuota y ledger.</summary>
    private async Task AssertConsistenciaAsync(int cuotaId)
    {
        var cuota = await CuotaAsync(cuotaId);
        var caja = await CajaDeLaCuotaAsync(cuotaId);
        var aplicados = cuota.Pagos.Where(p => p.Estado == EstadoPagoCuota.Aplicado).ToList();
        Assert.Equal(cuota.MontoPagado, aplicados.Sum(p => p.ImporteTotal));
        Assert.Equal(cuota.MontoPagado, caja.Sum(m => m.Monto));
        Assert.Equal(cuota.MontoPagadoUsd ?? 0m, aplicados.Sum(p => p.ImporteUsdAcreditado ?? 0m));
        Assert.Equal(aplicados.Count, caja.Count);
        Assert.True((cuota.MontoPagadoUsd ?? 0m) <= (cuota.MontoTotalUsd ?? 0m));
    }

    // ------------------------------------------------------------------ cobro

    [SqlServerConcFact]
    public async Task Cobro_ParcialDeUsd50_YLuegoExactoDelSaldo_CierranLaCuotaYElCredito_ConLosCheckReales()
    {
        await PublicarAsync(1_600m);
        var c = await SembrarUsdAsync();

        Assert.True(Ok(await Cobrar(c.CuotaIds[0], 80_000m)));
        var parcial = await CuotaAsync(c.CuotaIds[0]);
        Assert.Equal(50m, parcial.MontoPagadoUsd);
        Assert.Equal(EstadoCuota.Parcial, parcial.Estado);
        Assert.Equal(50m, parcial.Credito.SaldoPendienteUsd);

        Assert.True(Ok(await Cobrar(c.CuotaIds[0], 80_000m)));
        var final = await CuotaAsync(c.CuotaIds[0]);
        Assert.Equal(100m, final.MontoPagadoUsd);
        Assert.Equal(EstadoCuota.Pagada, final.Estado);
        Assert.Equal(EstadoCredito.Finalizado, final.Credito.Estado);
        Assert.Equal(0m, final.Credito.SaldoPendienteUsd);
        await AssertConsistenciaAsync(c.CuotaIds[0]);
    }

    [SqlServerConcFact]
    public async Task Cobro_SobrepagoYMenosDeUnCentavoDeDolar_SeRechazanSinEscribirNada()
    {
        await PublicarAsync(1_600m);
        var c = await SembrarUsdAsync();

        var sobre = await Cobrar(c.CuotaIds[0], 160_100m);
        var minimo = await Cobrar(c.CuotaIds[0], 15m);

        Assert.False(Ok(sobre));
        Assert.False(Ok(minimo));
        var cuota = await CuotaAsync(c.CuotaIds[0]);
        Assert.Empty(cuota.Pagos);
        Assert.Empty(await CajaDeLaCuotaAsync(c.CuotaIds[0]));
        Assert.Equal(0m, cuota.MontoPagadoUsd);
    }

    [SqlServerConcFact]
    public async Task Cobro_ParcialesConDistintasCotizaciones_ConservanLoCobradoYCierranElSaldo()
    {
        await PublicarAsync(1_600m);
        var c = await SembrarUsdAsync();
        Assert.True(Ok(await Cobrar(c.CuotaIds[0], 80_000m)));       // US$ 50 a 1.600
        await PublicarAsync(1_700m);
        Assert.True(Ok(await Cobrar(c.CuotaIds[0], 42_500m)));       // US$ 25 a 1.700
        await PublicarAsync(1_650m);
        var resto = CreditoDolaresCalculador.PesosDeLaCorrida(0m, 25m, 1_650m);
        Assert.True(Ok(await Cobrar(c.CuotaIds[0], resto)));         // US$ 25 a 1.650: cierra

        var cuota = await CuotaAsync(c.CuotaIds[0]);
        Assert.Equal(100m, cuota.MontoPagadoUsd);
        Assert.Equal(EstadoCuota.Pagada, cuota.Estado);
        Assert.Equal(new[] { 1_600m, 1_700m, 1_650m }, cuota.Pagos.OrderBy(p => p.Id).Select(p => p.TipoCambioCobro!.Value).ToArray());
        Assert.Equal(80_000m + 42_500m + resto, cuota.MontoPagado);
        await AssertConsistenciaAsync(c.CuotaIds[0]);
    }

    [SqlServerConcFact]
    public async Task Cobro_Simultaneo_SobreLaMismaCuota_SoloUnoSeAplica_YElLibroCierra()
    {
        await PublicarAsync(1_600m);
        var c = await SembrarUsdAsync();

        var a = Cobrar(c.CuotaIds[0], 160_000m);
        var b = Cobrar(c.CuotaIds[0], 160_000m);
        var resultados = await Task.WhenAll(a, b);
        _out.WriteLine(string.Join(" | ", resultados));

        Assert.Equal(1, resultados.Count(Ok));                         // el otro se rechaza (saldo, concurrencia o víctima de bloqueo), nunca se cobra dos veces
        var cuota = await CuotaAsync(c.CuotaIds[0]);
        Assert.Equal(100m, cuota.MontoPagadoUsd);
        Assert.Single(cuota.Pagos);
        Assert.Single(await CajaDeLaCuotaAsync(c.CuotaIds[0]));
        await AssertConsistenciaAsync(c.CuotaIds[0]);
    }

    [SqlServerConcFact]
    public async Task Cobro_DobleEnvio_DeLaMismaOperacion_RegistraUnSoloCobro()
    {
        await PublicarAsync(1_600m);
        var c = await SembrarUsdAsync();
        var operacion = Guid.NewGuid();

        var resultados = await Task.WhenAll(
            Cobrar(c.CuotaIds[0], 80_000m, operacion), Cobrar(c.CuotaIds[0], 80_000m, operacion));
        _out.WriteLine(string.Join(" | ", resultados));

        Assert.True(resultados.Any(Ok));
        var cuota = await CuotaAsync(c.CuotaIds[0]);
        Assert.Equal(50m, cuota.MontoPagadoUsd);
        Assert.Single(cuota.Pagos);
        Assert.Single(await CajaDeLaCuotaAsync(c.CuotaIds[0]));

        // Y un reintento posterior devuelve el mismo cobro sin duplicar nada.
        Assert.True(Ok(await Cobrar(c.CuotaIds[0], 80_000m, operacion)));
        Assert.Single((await CuotaAsync(c.CuotaIds[0])).Pagos);
        await AssertConsistenciaAsync(c.CuotaIds[0]);
    }

    [SqlServerConcFact]
    public async Task Cobro_Rollback_SiFallaDespuesDeAsentarLaCaja_NadaQuedaGuardado()
    {
        await PublicarAsync(1_600m);
        var c = await SembrarUsdAsync();
        var plan = new GatePlan("falla/antes-del-ledger", sql => sql.Contains("INSERT INTO [PagosCuota]", StringComparison.Ordinal)) { FallarAlDisparar = true };

        var resultado = await Cobrar(c.CuotaIds[0], 80_000m, plan: plan);

        Assert.False(Ok(resultado));
        Assert.True(plan.Fired);                                       // llegó hasta DESPUÉS de actualizar la cuota y asentar la caja
        var cuota = await CuotaAsync(c.CuotaIds[0]);
        Assert.Equal(0m, cuota.MontoPagadoUsd);
        Assert.Equal(0m, cuota.MontoPagado);
        Assert.Equal(EstadoCuota.Pendiente, cuota.Estado);
        Assert.Empty(cuota.Pagos);
        Assert.Empty(await CajaDeLaCuotaAsync(c.CuotaIds[0]));
        Assert.Equal(100m, cuota.Credito.SaldoPendienteUsd);

        // La operación se puede repetir y sale bien (no quedó nada trabado ni a medias).
        Assert.True(Ok(await Cobrar(c.CuotaIds[0], 80_000m)));
        await AssertConsistenciaAsync(c.CuotaIds[0]);
    }

    // ------------------------------------------------------------------ cotización

    [SqlServerConcFact]
    public async Task CambioDeCotizacionConcurrente_NoSeIntercalaConUnCobroEnCurso()
    {
        await PublicarAsync(1_600m);
        var c = await SembrarUsdAsync();
        var plan = new GatePlan("cobro/en-vuelo", sql => sql.Contains("INSERT INTO [PagosCuota]", StringComparison.Ordinal));

        var cobro = Cobrar(c.CuotaIds[0], 80_000m, plan: plan);
        var llego = await Task.WhenAny(plan.Reached.Task, cobro, Task.Delay(EsperaCompuerta)) == plan.Reached.Task;
        Assert.True(llego, "el cobro no llegó a la compuerta");

        // Con el cobro detenido (ya validó la cotización y retiene el bloqueo hasta su commit), publicar otra cotización queda en espera.
        var publicacion = Task.Run(() => PublicarAsync(1_700m));
        var bloqueada = await Task.WhenAny(publicacion, Task.Delay(EsperaObservacion)) != publicacion;
        Assert.True(bloqueada, "la publicación de otra cotización no debió avanzar mientras el cobro retiene el bloqueo");

        plan.Release.TrySetResult();
        Assert.True(Ok(await cobro));
        await publicacion;

        var pago = (await CuotaAsync(c.CuotaIds[0])).Pagos.Single();
        Assert.Equal(1_600m, pago.TipoCambioCobro);                    // se cobró con la cotización que se validó
        using var scope = _fx.Services.CreateScope();
        Assert.Equal(1_700m, (await scope.ServiceProvider.GetRequiredService<ICotizacionDeudaProvider>().ObtenerAsync())!.Compra); // y la nueva rige después
    }

    [SqlServerConcFact]
    public async Task Cobro_ConLaCotizacionDeUnaVistaDesactualizada_SeRechaza_YElAdelantoReintentadoDevuelveElOriginal()
    {
        await PublicarAsync(1_600m);
        var c = await SembrarUsdAsync(cuotas: 1);
        var vista = await CotizacionIdAsync();
        await PublicarAsync(1_700m);

        var rechazado = await Cobrar(c.CuotaIds[0], 80_000m, cotizacionMostrada: vista);
        Assert.False(Ok(rechazado));
        Assert.Contains("cambió", rechazado);
        Assert.Empty((await CuotaAsync(c.CuotaIds[0])).Pagos);

        // Adelanto (cancela la única cuota) y reintento de la misma operación: devuelve el cobro original sin duplicar.
        var operacion = Guid.NewGuid();
        async Task<string> Adelantar() => await Task.Run(() => EjecutarAsync(null, async sp =>
        {
            var ctx = sp.GetRequiredService<AppDbContext>();
            var rv = await ctx.Cuotas.ConCreditosEnDolares().AsNoTracking().Where(x => x.Id == c.CuotaIds[0]).Select(x => x.RowVersion).FirstAsync();
            var id = (await sp.GetRequiredService<ICotizacionDeudaProvider>().ObtenerAsync())!.Id;
            var r = await sp.GetRequiredService<ICreditoService>().RegistrarAdelantoAsync(
                new AdelantoCuotaComando(c.CreditoId, "Efectivo", null, null, rv, operacion, null, id));
            return $"OK({r!.PagoCuotaId})";
        }));
        var primero = await Adelantar();
        var reintento = await Adelantar();
        Assert.True(Ok(primero), primero);
        Assert.Equal(primero, reintento);
        var cuota = await CuotaAsync(c.CuotaIds[0]);
        Assert.Equal(EstadoCuota.Pagada, cuota.Estado);
        Assert.Single(cuota.Pagos);
        await AssertConsistenciaAsync(c.CuotaIds[0]);
    }

    [SqlServerConcFact]
    public async Task CotizacionVencida_SoloSeCobraConAutorizacionConMotivo_YQuedaRegistrada()
    {
        // Vigencia de 3 segundos: sin cotización automática la manual vencida queda como «desactualizada» (la última válida).
        {
            using var scope = _fx.Services.CreateScope();
            var servicio = ActivatorUtilities.CreateInstance<DolarCotizacionService>(scope.ServiceProvider, new DolarActualizacionCandado());
            var r = await servicio.CargarManualAsync(
                new CargaManualDolar(1_600m, null, DateTime.UtcNow.AddSeconds(3), "Vigencia corta de la prueba", true), "qaconc");
            Assert.True(r.Exitoso, r.Mensaje);
        }
        var c = await SembrarUsdAsync();
        await Task.Delay(TimeSpan.FromSeconds(4));
        using (var scope = _fx.Services.CreateScope())
            Assert.Equal(EstadoCotizacionDolar.Desactualizada, (await scope.ServiceProvider.GetRequiredService<ICotizacionDeudaProvider>().ObtenerAsync())!.Estado);

        var sin = await Cobrar(c.CuotaIds[0], 80_000m);
        var vacio = await Cobrar(c.CuotaIds[0], 80_000m, motivoVencida: "  ");
        Assert.False(Ok(sin));
        Assert.False(Ok(vacio));
        Assert.Empty((await CuotaAsync(c.CuotaIds[0])).Pagos);

        Assert.True(Ok(await Cobrar(c.CuotaIds[0], 80_000m, motivoVencida: "Falla del proveedor de cotización")));
        var pago = (await CuotaAsync(c.CuotaIds[0])).Pagos.Single();
        Assert.Equal(ConcCurrentUser.Usuario, pago.TipoCambioVencidoAutorizadoPor);
        Assert.Equal("Falla del proveedor de cotización", pago.TipoCambioVencidoMotivo);
        Assert.NotNull(pago.TipoCambioVencidoAutorizadoUtc);
        await AssertConsistenciaAsync(c.CuotaIds[0]);
    }

    // ------------------------------------------------------------------ pesos sin regresión

    [SqlServerConcFact]
    public async Task CreditoEnPesos_SigueCobrandoseIgual_SinTocarLasColumnasEnDolares()
    {
        await PublicarAsync(1_600m); // la cotización en dólares no influye en un crédito en pesos
        int aperturaId;
        EscenarioSembrado s;
        using (var scope = _fx.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            aperturaId = await ConcSeed.SembrarAperturaAsync(ctx);
            s = await ConcSeed.SembrarAsync(ctx, aperturaId);
        }

        var resultado = await EjecutarAsync(null, async sp =>
        {
            var ctx = sp.GetRequiredService<AppDbContext>();
            var rowVersion = await ctx.Cuotas.AsNoTracking().Where(x => x.Id == s.CuotaIds[0]).Select(x => x.RowVersion).FirstAsync();
            var r = await sp.GetRequiredService<ICreditoService>().RegistrarPagoCuotaIndividualAsync(
                new PagoCuotaIndividualComando(s.CuotaIds[0], 100m, "Efectivo", null, null, rowVersion));
            return $"OK({r!.PagoCuotaId})";
        });

        Assert.True(Ok(resultado), resultado);
        using var lectura = _fx.Services.CreateScope();
        var db = lectura.ServiceProvider.GetRequiredService<AppDbContext>();
        var cuota = await db.Cuotas.AsNoTracking().Include(x => x.Pagos).FirstAsync(x => x.Id == s.CuotaIds[0]);
        Assert.Equal(100m, cuota.MontoPagado);
        Assert.Null(cuota.MontoPagadoUsd);
        var pago = Assert.Single(cuota.Pagos);
        Assert.Null(pago.TipoCambioCobro);
        Assert.Null(pago.ImporteUsdAcreditado);
        Assert.Equal(100m, pago.ImporteTotal);
        Assert.Equal(100m, (await db.MovimientosCaja.AsNoTracking().Where(m => m.Concepto == ConceptoMovimientoCaja.CobroCuota && m.ReferenciaId == s.CuotaIds[0]).ToListAsync()).Sum(m => m.Monto));
    }

    // ------------------------------------------------------------------ otorgamiento

    private sealed record VentaSemilla(int VentaId, int CreditoId, int ProductoId, decimal Total);

    /// <summary>Venta a crédito recién creada por el asistente: crédito PendienteConfiguracion, producto con stock, cuotas habilitadas.</summary>
    private async Task<VentaSemilla> SembrarVentaAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true };
        var marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true };
        var cliente = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = sufijo, Nombre = "Ot", Apellido = "QA" + sufijo,
            Telefono = "0000000000", Domicilio = "QA 123", PuntajeCliente = 5, NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
        };
        ConcSeed.HacerClienteElegibleParaCredito(cliente);
        ctx.AddRange(categoria, marca, cliente);
        await ctx.SaveChangesAsync();

        const decimal total = 160_000m;
        var producto = new Producto
        {
            Codigo = sufijo, Nombre = "Prod-" + sufijo, CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 10m, PrecioVenta = total, PorcentajeIVA = 21m, StockActual = 10m, Activo = true
        };
        ctx.Productos.Add(producto);
        var plan4 = await ctx.ConfiguracionCreditoPersonalCuotas.FirstOrDefaultAsync(x => x.CantidadCuotas == 4 && x.Activo);
        if (plan4 is null)
            ctx.ConfiguracionCreditoPersonalCuotas.Add(new ConfiguracionCreditoPersonalCuota { CantidadCuotas = 4, TasaMensual = 10m, Activo = true, Orden = 4, PermiteDolares = true, TasaMensualUsd = 10m });
        else
        {
            plan4.PermiteDolares = true;                                    // C-15: el plan admite dólares
            plan4.TasaMensualUsd ??= 10m;                                   // 4.7: tasa propia de dólares
        }
        (await ctx.ConfiguracionesMoneda.SingleAsync(c => c.Id == ConfiguracionMoneda.IdUnico)).CreditosEnDolaresHabilitados = true;   // C-15: habilitación global

        var credito = new Credito
        {
            ClienteId = cliente.Id, Numero = "CRO" + sufijo, Estado = EstadoCredito.PendienteConfiguracion,
            MontoSolicitado = total, MontoAprobado = total, SaldoPendiente = total, FechaPrimeraCuota = DateTime.UtcNow.AddMonths(1)
        };
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();

        var venta = new Venta
        {
            ClienteId = cliente.Id, CreditoId = credito.Id, Numero = "VO" + sufijo, Estado = EstadoVenta.PendienteFinanciacion,
            TipoPago = TipoPago.CreditoPersonal, Total = total, Subtotal = total, FechaVenta = DateTime.UtcNow,
            Detalles = new List<VentaDetalle> { new() { ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = total, Subtotal = total } }
        };
        ctx.Ventas.Add(venta);
        await ctx.SaveChangesAsync();
        return new VentaSemilla(venta.Id, credito.Id, producto.Id, total);
    }

    private Task<string> Configurar(VentaSemilla s, int cotizacionId) =>
        Task.Run(() => EjecutarAsync(null, async sp =>
        {
            await sp.GetRequiredService<ICreditoService>().ConfigurarCreditoAsync(new ConfiguracionCreditoComando
            {
                CreditoId = s.CreditoId, VentaId = s.VentaId, Monto = s.Total, Anticipo = 32_000m, CantidadCuotas = 4, TasaMensual = 10m,
                FechaPrimeraCuota = DateTime.UtcNow.AddMonths(1), MetodoCalculo = MetodoCalculoCredito.Global,
                FuenteConfiguracion = FuenteConfiguracionCredito.Global, CuotasMinPermitidas = 1, CuotasMaxPermitidas = 24,
                Modalidad = ModalidadCredito.Dolares, AceptaDolares = true, TipoCambioAceptadoId = cotizacionId
            });
            return "OK(configurado)";
        }));

    /// <summary>Etapa 2 (E-04): el contrato emitido, después de configurar (configurar invalida uno previo), como en el flujo real.</summary>
    private async Task SembrarContratoEmitidoAsync(VentaSemilla s)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var clienteId = await ctx.Ventas.AsNoTracking().Where(v => v.Id == s.VentaId).Select(v => v.ClienteId).FirstAsync()
                        ?? throw new InvalidOperationException("La venta sembrada no tiene cliente.");
        var plantilla = new PlantillaContratoCredito
        {
            Nombre = "Plantilla " + sufijo, NombreVendedor = "QA", DomicilioVendedor = "QA", CiudadFirma = "QA",
            Jurisdiccion = "QA", TextoContrato = "x", TextoPagare = "x"
        };
        ctx.PlantillasContratoCredito.Add(plantilla);
        await ctx.SaveChangesAsync();
        ctx.ContratosVentaCredito.Add(new ContratoVentaCredito
        {
            VentaId = s.VentaId, CreditoId = s.CreditoId, ClienteId = clienteId, PlantillaContratoCreditoId = plantilla.Id,
            NumeroContrato = "CT" + sufijo, NumeroPagare = "PG" + sufijo, UsuarioGeneracion = "qa",
            TextoContratoSnapshot = "x", TextoPagareSnapshot = "x", DatosSnapshotJson = "{}"
        });
        await ctx.SaveChangesAsync();
    }

    private Task<string> Confirmar(int ventaId) =>
        Task.Run(() => EjecutarAsync(null, async sp => $"OK({await sp.GetRequiredService<IVentaService>().ConfirmarVentaCreditoAsync(ventaId)})"));

    [SqlServerConcFact]
    public async Task Otorgamiento_ConfiguraYConfirma_ConLosCheckRealesYElAnticipoEnPesos_YElDobleEnvioNoDuplica()
    {
        await PublicarAsync(1_600m);
        var s = await SembrarVentaAsync();
        var cotizacionId = await CotizacionIdAsync();

        var configurado = await Configurar(s, cotizacionId);
        Assert.True(Ok(configurado), configurado);
        await SembrarContratoEmitidoAsync(s);                          // E-04: sin el contrato emitido, confirmar se rechaza

        var confirmar = await Task.WhenAll(Confirmar(s.VentaId), Confirmar(s.VentaId));
        _out.WriteLine(string.Join(" | ", confirmar));
        Assert.Equal(1, confirmar.Count(Ok));                          // el segundo envío se rechaza: la venta ya está confirmada

        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var credito = await ctx.Creditos.ConCreditosEnDolares().AsNoTracking().Include(c => c.Cuotas).FirstAsync(c => c.Id == s.CreditoId);
        var financiadoPesos = s.Total - 32_000m;
        Assert.Equal(ModalidadCredito.Dolares, credito.Modalidad);
        Assert.Equal(EstadoCredito.Generado, credito.Estado);
        Assert.Equal(CreditoDolaresCalculador.ConvertirFinanciadoAUsd(financiadoPesos, 1_600m), credito.MontoFinanciadoUsd);   // 80 USD
        Assert.Equal(1_600m, credito.TipoCambioOrigen);
        Assert.Equal(4, credito.Cuotas.Count);
        Assert.Equal(credito.MontoFinanciadoUsd, credito.Cuotas.Sum(c => c.MontoCapitalUsd));
        Assert.All(credito.Cuotas, c => Assert.Equal(c.MontoCapitalUsd + c.MontoInteresUsd, c.MontoTotalUsd));
        var anticipos = await ctx.MovimientosCaja.AsNoTracking()
            .Where(m => m.Concepto == ConceptoMovimientoCaja.AnticipoCredito && m.ReferenciaId == s.CreditoId && !m.IsDeleted).ToListAsync();
        Assert.Equal(32_000m, Assert.Single(anticipos).Monto);        // el anticipo es en pesos y no se convierte
        Assert.Equal(9m, await ctx.Productos.AsNoTracking().Where(p => p.Id == s.ProductoId).Select(p => p.StockActual).FirstAsync());
    }

    [SqlServerConcFact]
    public async Task Otorgamiento_SiCambiaLaCotizacionAntesDeConfirmar_SeRechazaYNoPersisteNada()
    {
        await PublicarAsync(1_600m);
        var s = await SembrarVentaAsync();
        Assert.True(Ok(await Configurar(s, await CotizacionIdAsync())));
        await PublicarAsync(1_650m);                                    // el cliente aceptó 1.600: ya no es la vigente

        var resultado = await Confirmar(s.VentaId);

        Assert.Contains(nameof(CotizacionCambioDuranteOtorgamientoException), resultado);
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var credito = await ctx.Creditos.ConCreditosEnDolares().AsNoTracking().Include(c => c.Cuotas).FirstAsync(c => c.Id == s.CreditoId);
        Assert.Equal(EstadoCredito.Configurado, credito.Estado);
        Assert.Empty(credito.Cuotas);
        Assert.NotEqual(EstadoVenta.Confirmada, (await ctx.Ventas.AsNoTracking().FirstAsync(v => v.Id == s.VentaId)).Estado);
        Assert.Equal(10m, await ctx.Productos.AsNoTracking().Where(p => p.Id == s.ProductoId).Select(p => p.StockActual).FirstAsync());
        Assert.Empty(await ctx.MovimientosCaja.AsNoTracking().Where(m => m.VentaId == s.VentaId).ToListAsync());
    }

    [SqlServerConcFact]
    public async Task Otorgamiento_ConUnaCotizacionDistintaALaQueVioElCliente_SePideNuevaAceptacion()
    {
        await PublicarAsync(1_600m);
        var s = await SembrarVentaAsync();
        var vista = await CotizacionIdAsync();
        await PublicarAsync(1_620m);

        var resultado = await Configurar(s, vista);

        Assert.Contains(nameof(CotizacionCambioDuranteOtorgamientoException), resultado);
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var credito = await ctx.Creditos.ConCreditosEnDolares().AsNoTracking().FirstAsync(c => c.Id == s.CreditoId);
        Assert.Equal(ModalidadCredito.PesosFijos, credito.Modalidad);
        Assert.Equal(EstadoCredito.PendienteConfiguracion, credito.Estado);
    }

    // ------------------------------------------------------------------ etapa 4.4: lectores contra SQL Server real

    [SqlServerConcFact]
    public async Task Etapa44_MoraAptitudClientesYDashboard_LeenElCreditoEnDolares_ConLosCheckReales()
    {
        await PublicarAsync(1_600m);
        var c = await SembrarUsdAsync(cuotas: 1, usdPorCuota: 100m);
        using (var scope = _fx.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await ctx.Database.ExecuteSqlRawAsync("UPDATE Cuotas SET FechaVencimiento = {0}, Estado = {1} WHERE Id = {2}",
                DateTime.UtcNow.Date.AddDays(-10), (int)EstadoCuota.Vencida, c.CuotaIds[0]);
        }

        var resultado = await EjecutarAsync(null, async sp =>
        {
            var mora = sp.GetRequiredService<IMoraService>();
            await mora.ProcesarMoraAsync();
            var ctx = sp.GetRequiredService<AppDbContext>();
            var alerta = await ctx.AlertasCobranza.ConCreditosEnDolares().AsNoTracking().SingleAsync(a => a.CreditoId == c.CreditoId && !a.Resuelta);
            var ficha = await mora.GetFichaClienteAsync(c.ClienteId);
            var aptitud = await sp.GetRequiredService<IClienteAptitudService>().EvaluarMoraAsync(c.ClienteId);
            var dashboard = await sp.GetRequiredService<IDashboardService>().GetDashboardDataAsync();
            var (clientes, _, _) = await sp.GetRequiredService<IClienteService>().SearchPagedAsync(conCreditosActivos: null, searchTerm: c.ClienteId.ToString());
            return alerta.MontoVencido > 0m && ficha!.Resumen.MontoCapitalVencidoUsd == 100m && aptitud.MontoMoraCapitalUsd == 100m && aptitud.TieneMora
                   && dashboard.MontoVencidoUsd >= 100m
                ? "OK"
                : $"INESPERADO({alerta.MontoVencido}|{ficha?.Resumen.MontoCapitalVencidoUsd}|{aptitud.MontoMoraCapitalUsd}|{dashboard.MontoVencidoUsd})";
        });

        Assert.Equal("OK", resultado);
    }

    // ------------------------------------------------------------------ etapa 4.5: habilitación (C-15) contra SQL Server real

    [SqlServerConcFact]
    public async Task Etapa45_DeshabilitarElOtorgamiento_NoImpideCobrar_YElPlanSinDolaresRechazaOtorgar()
    {
        await PublicarAsync(1_600m);
        var c = await SembrarUsdAsync(cuotas: 1);
        var s = await SembrarVentaAsync();
        using (var scope = _fx.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await ctx.ConfiguracionesMoneda.SingleAsync(x => x.Id == ConfiguracionMoneda.IdUnico)).CreditosEnDolaresHabilitados = false;
            await ctx.SaveChangesAsync();
        }

        try
        {
            // Cobrar el crédito ya otorgado: sí (la columna nueva de la migración 4.5 existe en SQL Server y los CHECK reales siguen valiendo).
            Assert.True(Ok(await Cobrar(c.CuotaIds[0], 80_000m)));
            // Otorgar uno nuevo: no.
            var rechazo = await Configurar(s, await CotizacionIdAsync());
            Assert.Contains(PermisoCreditosDolares.MotivoGlobalDeshabilitado, rechazo);
        }
        finally
        {
            using var scope = _fx.Services.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await ctx.ConfiguracionesMoneda.SingleAsync(x => x.Id == ConfiguracionMoneda.IdUnico)).CreditosEnDolaresHabilitados = true;
            await ctx.SaveChangesAsync();
        }
    }
}
