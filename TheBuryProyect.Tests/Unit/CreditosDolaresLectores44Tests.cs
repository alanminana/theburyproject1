using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Controllers;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;
using TheBuryProject.ViewModels.Mora;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Fase 4.4: mora y alertas (C-08), punitorios (C-07, soporte sin habilitar), aptitud, scoring, clientes y dashboard (C-14) con créditos en las dos monedas.
/// Regla de fondo: la mora de una cuota en dólares se decide por días y por saldo EN DÓLARES; el equivalente en pesos solo compara umbrales monetarios,
/// así que una suba del dólar nunca vuelve moroso a quien está al día.
/// </summary>
public sealed class CreditosDolaresLectores44Tests : IDisposable
{
    private static readonly DateOnly Hoy = new(2026, 3, 1);
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private readonly RelojComercialFake _reloj = new(Hoy);

    public CreditosDolaresLectores44Tests() => _conn.Open();
    public void Dispose() => _conn.Dispose();

    private AppDbContext Ctx()
    {
        var ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        ctx.Database.EnsureCreated();
        ctx.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF");
        ctx.Database.ExecuteSqlRaw("PRAGMA ignore_check_constraints = ON");   // SQLite compara los decimales como texto: los CHECK reales se prueban en SQL Server
        return ctx;
    }

    private sealed class Cotizacion(decimal? compra) : ICotizacionDeudaProvider
    {
        public Task<CotizacionDeuda?> ObtenerAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(compra is null ? null : new CotizacionDeuda(compra.Value, 1, DateTime.UtcNow, EstadoCotizacionDolar.Vigente));
    }

    private static Cliente NuevoCliente(int id) => new()
    {
        Id = id, Nombre = "Ana", Apellido = "Prueba" + id, NumeroDocumento = "2000000" + id, TipoDocumento = "DNI", NivelRiesgo = NivelRiesgoCredito.AprobadoTotal,
        IsDeleted = false, RowVersion = new byte[8], CuilCuit = "20123456786", SituacionCrediticiaBcra = 1, SituacionCrediticiaConsultaOk = true,
        SituacionCrediticiaUltimaConsultaUtc = DateTime.UtcNow.AddDays(-1)
    };

    private static int _numero = 1;

    /// <summary>Crédito en dólares con una cuota de US$ <paramref name="totalUsd"/> (pagado <paramref name="pagadoUsd"/>) que vence <paramref name="diasAtraso"/> días antes de hoy (negativo = futuro).</summary>
    private static async Task<(int CreditoId, int CuotaId)> SembrarUsdAsync(
        AppDbContext ctx, int clienteId, decimal totalUsd, int diasAtraso, decimal pagadoUsd = 0m, decimal tipoCambioOrigen = 1_600m,
        EstadoCuota? estado = null)
    {
        ctx.CreditosEnDolaresAutorizados = true;
        var credito = new Credito
        {
            ClienteId = clienteId, Numero = "U44-" + _numero++, Estado = EstadoCredito.Activo, Modalidad = ModalidadCredito.Dolares,
            MontoFinanciadoUsd = totalUsd, SaldoPendienteUsd = totalUsd - pagadoUsd, TipoCambioOrigen = tipoCambioOrigen,
            // Equivalente congelado en pesos: NO es deuda.
            TotalAPagar = totalUsd * tipoCambioOrigen, SaldoPendiente = (totalUsd - pagadoUsd) * tipoCambioOrigen
        };
        var vence = Hoy.AddDays(-diasAtraso).ToDateTime(TimeOnly.MinValue);
        credito.Cuotas.Add(new Cuota
        {
            NumeroCuota = 1, FechaVencimiento = vence,
            MontoCapital = totalUsd * tipoCambioOrigen, MontoInteres = 0m, MontoTotal = totalUsd * tipoCambioOrigen, MontoPagado = 0m,   // pesos congelados / cobrados
            MontoCapitalUsd = totalUsd, MontoInteresUsd = 0m, MontoTotalUsd = totalUsd, MontoPagadoUsd = pagadoUsd,
            Estado = estado ?? (diasAtraso > 0 ? EstadoCuota.Vencida : EstadoCuota.Pendiente)
        });
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();
        return (credito.Id, credito.Cuotas.Single().Id);
    }

    private static async Task<(int CreditoId, int CuotaId)> SembrarPesosAsync(
        AppDbContext ctx, int clienteId, decimal total, int diasAtraso, decimal pagado = 0m)
    {
        var credito = new Credito
        {
            ClienteId = clienteId, Numero = "P44-" + _numero++, Estado = EstadoCredito.Activo, TotalAPagar = total, SaldoPendiente = total - pagado
        };
        credito.Cuotas.Add(new Cuota
        {
            NumeroCuota = 1, FechaVencimiento = Hoy.AddDays(-diasAtraso).ToDateTime(TimeOnly.MinValue),
            MontoCapital = total, MontoTotal = total, MontoPagado = pagado, Estado = diasAtraso > 0 ? EstadoCuota.Vencida : EstadoCuota.Pendiente
        });
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();
        return (credito.Id, credito.Cuotas.Single().Id);
    }

    private static IMapper Mapper() => new MapperConfiguration(c => c.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();

    private sealed class ScoringEspia(AppDbContext ctx) : IClienteScoringService
    {
        public List<int> Recalculados { get; } = [];
        public Task<ConfiguracionScoringCliente> GetConfiguracionAsync(CancellationToken ct = default) => Task.FromResult(ConfiguracionScoringCliente.CrearDefault());
        public Task<ClienteScoringResultado?> RecalcularAsync(int clienteId, CancellationToken ct = default) => Task.FromResult<ClienteScoringResultado?>(null);
        public Task<ClienteScoringResultado?> RecalcularYAuditarAsync(int clienteId, string origen, string? observacion = null, string? registradoPor = null, CancellationToken ct = default)
        {
            Recalculados.Add(clienteId);
            return Task.FromResult<ClienteScoringResultado?>(null);
        }
        public Task<RecalculoGlobalScoringResultado> RecalcularTodosAsync(RecalculoGlobalScoringOpciones opciones, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private ScoringEspia? _espia;

    private MoraService Mora(AppDbContext ctx, decimal? cotizacion) => new(
        ctx, Mapper(), NullLogger<MoraService>.Instance, null!,
        _espia = new ScoringEspia(ctx), _reloj, null, new Cotizacion(cotizacion));

    private ClienteAptitudService Aptitud(AppDbContext ctx, decimal? cotizacion) => new(
        ctx, NullLogger<ClienteAptitudService>.Instance, new CreditoDisponibleService(ctx, NullLogger<CreditoDisponibleService>.Instance),
        new GaranteService(ctx, NullLogger<GaranteService>.Instance), _reloj, null, null, new Cotizacion(cotizacion));

    private static ConfiguracionCredito ConfigSoloMora(int? diasAutorizacion = 1, decimal? montoNoApto = null, decimal? montoAutorizacion = null) => new()
    {
        ReferenciasVerificadasMinimas = 0, ValidarDocumentacion = false, ValidarLimiteCredito = false, ValidarMora = true,
        DiasParaRequerirAutorizacion = diasAutorizacion, MontoMoraParaNoApto = montoNoApto, MontoMoraParaRequerirAutorizacion = montoAutorizacion
    };

    // ===================================================================== Mora y alertas (C-08)

    [Fact]
    public async Task Mora_UnaCuotaEnDolaresVencida_GeneraLaAlertaConElEquivalenteAlDolarDeHoy_YElSaldoEnDolaresEnElMensaje()
    {
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        await SembrarUsdAsync(ctx, 1, 100m, diasAtraso: 10);

        await Mora(ctx, 1_700m).ProcesarMoraAsync();

        var alerta = await ctx.AlertasCobranza.ConCreditosEnDolares().AsNoTracking().SingleAsync();
        Assert.Equal(170_000m, alerta.MontoVencido);          // 100 USD × 1.700 (equivalente, para ordenar y comparar umbrales)
        Assert.Equal(1, alerta.CuotasVencidas);
        Assert.Equal(10, alerta.DiasAtraso);
        Assert.Contains("US$ 100", alerta.Mensaje);
    }

    [Fact]
    public async Task Mora_ElReprocesoConOtraCotizacion_ActualizaElEquivalenteSinDuplicarLaAlerta()
    {
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        await SembrarUsdAsync(ctx, 1, 100m, diasAtraso: 10);

        await Mora(ctx, 1_700m).ProcesarMoraAsync();
        await Mora(ctx, 2_000m).ProcesarMoraAsync();

        var alertas = await ctx.AlertasCobranza.ConCreditosEnDolares().AsNoTracking().ToListAsync();
        Assert.Single(alertas);
        Assert.Equal(200_000m, alertas[0].MontoVencido);
    }

    [Fact]
    public async Task Mora_UnClienteAlDia_NoGeneraAlerta_AunqueElDolarSubaMuchisimo()
    {
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        await SembrarUsdAsync(ctx, 1, 100m, diasAtraso: -20);   // vence dentro de 20 días

        await Mora(ctx, 100_000m).ProcesarMoraAsync();

        Assert.Empty(await ctx.AlertasCobranza.ConCreditosEnDolares().AsNoTracking().Where(a => a.Tipo != TipoAlertaCobranza.ProximoVencimiento).ToListAsync());
    }

    [Fact]
    public async Task Mora_UnaCuotaEnDolaresYaPagada_NoEsMora_AunqueSusPesosCongeladosParezcanImpagos()
    {
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        // Vencida hace rato pero cancelada en dólares; MontoPagado (pesos cobrados) es menor que el equivalente congelado y no es deuda.
        await SembrarUsdAsync(ctx, 1, 100m, diasAtraso: 30, pagadoUsd: 100m, estado: EstadoCuota.Parcial);

        await Mora(ctx, 2_000m).ProcesarMoraAsync();

        Assert.Empty(await ctx.AlertasCobranza.ConCreditosEnDolares().AsNoTracking().ToListAsync());
    }

    [Theory]
    [InlineData(1_000, PrioridadAlerta.Media)]    // 100 USD × 1.000 = 100.000: no supera 100.000 (Alta) pero sí 50.000 (Media)
    [InlineData(1_600, PrioridadAlerta.Alta)]     // 160.000 > 100.000
    [InlineData(6_000, PrioridadAlerta.Critica)]  // 600.000 > 500.000
    public async Task Mora_LosUmbralesMonetariosDeLaPrioridadSeEvaluanConElEquivalenteEnPesos(int cotizacion, PrioridadAlerta esperada)
    {
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        ctx.ConfiguracionesMora.Add(new ConfiguracionMora
        {
            DiasGracia = 3, DiasParaPrioridadMedia = 999, DiasParaPrioridadAlta = 999, DiasParaPrioridadCritica = 999,
            MontoParaPrioridadMedia = 50_000m, MontoParaPrioridadAlta = 100_000m, MontoParaPrioridadCritica = 500_000m
        });
        await ctx.SaveChangesAsync();
        await SembrarUsdAsync(ctx, 1, 100m, diasAtraso: 10);

        await Mora(ctx, cotizacion).ProcesarMoraAsync();

        Assert.Equal(esperada, (await ctx.AlertasCobranza.ConCreditosEnDolares().AsNoTracking().SingleAsync()).Prioridad);
    }

    [Fact]
    public async Task Mora_ClienteConCreditosEnAmbasMonedas_FichaYBandejaSeparanPesosDolaresYEquivalente()
    {
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        await SembrarPesosAsync(ctx, 1, 5_000m, diasAtraso: 10, pagado: 1_000m);          // debe 4.000 en pesos
        await SembrarUsdAsync(ctx, 1, 50m, diasAtraso: 10, pagadoUsd: 10m);               // debe US$ 40
        var mora = Mora(ctx, 2_000m);
        await mora.ProcesarMoraAsync();

        var ficha = (await mora.GetFichaClienteAsync(1))!;
        var bandeja = await mora.GetClientesEnMoraAsync(new FiltrosBandejaClientes());

        Assert.Equal(2, ficha.Resumen.TotalCreditosConMora);
        Assert.Equal(40m, ficha.Resumen.MontoCapitalVencidoUsd);
        Assert.Equal(4_000m + 40m * 2_000m, ficha.Resumen.MontoCapitalVencido);            // pesos fijos + dólares al dólar de hoy
        Assert.Equal(40m, ficha.Resumen.MontoEnMoraUsd);
        var credito = ficha.Creditos.Single(c => c.EsEnDolares);
        Assert.Equal(40m, credito.MontoCuotasVencidasUsd);
        Assert.Equal(80_000m, credito.MontoCuotasVencidas);
        Assert.Equal(40m, credito.CuotasDetalle.Single().Saldo);                            // el saldo de la cuota es en dólares
        Assert.False(ficha.Creditos.Single(c => !c.EsEnDolares).EsEnDolares);
        Assert.Equal(4_000m, ficha.Creditos.Single(c => !c.EsEnDolares).MontoCuotasVencidas);

        var cliente = Assert.Single(bandeja.Clientes);
        Assert.Equal(40m, cliente.MontoVencidoUsd);
        Assert.Equal(40m, bandeja.MontoTotalVencidoUsd);
    }

    [Fact]
    public async Task Mora_ElPunitorioDeUnaCuotaEnDolaresEnMoraNoPuedeCalcularseTodavia_NoEsCero()
    {
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        await SembrarUsdAsync(ctx, 1, 100m, diasAtraso: 10);
        var mora = Mora(ctx, 1_600m);
        await mora.ProcesarMoraAsync();

        var cuota = (await mora.GetFichaClienteAsync(1))!.Creditos.Single().CuotasDetalle.Single();

        // 4.7: sin una versión de punitorios en dólares cargada sigue sin poder calcularse (no hay tasa predeterminada); no es cero.
        Assert.Equal(SituacionPunitorioDolares.NoCalculableTasaPendiente, cuota.SituacionPunitorio);
        Assert.Contains("configuración de punitorios en dólares", cuota.MotivoPunitorio);
    }

    [Fact]
    public async Task Mora_ElScoreSeImpactaPorLaMoraEnDolares_YNoPorUnCreditoEnDolaresAlDia()
    {
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        ctx.Clientes.Add(NuevoCliente(2));
        ctx.ConfiguracionesMora.Add(new ConfiguracionMora { DiasGracia = 3, ActualizarMoraAutomaticamente = true, ImpactarScorePorMora = true });
        await ctx.SaveChangesAsync();
        await SembrarUsdAsync(ctx, 1, 100m, diasAtraso: 10);
        await SembrarUsdAsync(ctx, 2, 100m, diasAtraso: -10);

        await Mora(ctx, 5_000m).ProcesarMoraAsync();

        Assert.Contains(1, _espia!.Recalculados);
        Assert.DoesNotContain(2, _espia.Recalculados);
    }

    // ===================================================================== Punitorios (C-07): soporte sin habilitar

    [Fact]
    public void Punitorio_SinMoraNoExiste_ConMoraNoPuedeCalcularse_ElDePesosNoEsDeDolares()
    {
        var cuotaAlDia = new Cuota { NumeroCuota = 1, FechaVencimiento = Hoy.AddDays(5).ToDateTime(TimeOnly.MinValue), MontoTotalUsd = 100m, MontoPagadoUsd = 0m, Estado = EstadoCuota.Pendiente };
        var cuotaEnMora = new Cuota { NumeroCuota = 1, FechaVencimiento = Hoy.AddDays(-10).ToDateTime(TimeOnly.MinValue), MontoTotalUsd = 100m, MontoPagadoUsd = 0m, Estado = EstadoCuota.Vencida };
        var calculador = new PunitorioCalculator();

        var sinMora = PunitorioDolares.Evaluar(cuotaAlDia, ModalidadCredito.Dolares, Hoy, calculador);
        var conMora = PunitorioDolares.Evaluar(cuotaEnMora, ModalidadCredito.Dolares, Hoy, calculador);
        var pesos = PunitorioDolares.Evaluar(cuotaEnMora, ModalidadCredito.PesosFijos, Hoy, calculador);

        Assert.Equal(SituacionPunitorioDolares.Inexistente, sinMora.Situacion);
        Assert.Equal(0m, sinMora.PunitorioUsd);                                 // no existe: vale cero
        Assert.Equal(SituacionPunitorioDolares.NoCalculableTasaPendiente, conMora.Situacion);
        Assert.Null(conMora.PunitorioUsd);                                      // desconocido: no es cero
        Assert.Equal(100m, conMora.SaldoImpagoUsd);
        Assert.Equal(SituacionPunitorioDolares.NoEsDeDolares, pesos.Situacion);
    }

    [Fact]
    public void Punitorio_ConUnaTasaExplicitaYLaBanderaHabilitada_ElMotorExistenteCalculaSobreLosDolares_PeroLaBanderaOficialSigueApagada()
    {
        Assert.True(PunitorioDolares.TasaAprobada);    // 4.7: C-07 aprobada; la tasa la carga un usuario (no hay predeterminada)

        var cuota = new Cuota { NumeroCuota = 1, FechaVencimiento = Hoy.AddDays(-30).ToDateTime(TimeOnly.MinValue), MontoTotalUsd = 100m, MontoPagadoUsd = 0m, Estado = EstadoCuota.Vencida };
        // Tasa de PRUEBA del motor (no aprobada ni usada por el sistema): 10% por 30 días, sin gracia, desde mucho antes.
        var config = new[]
        {
            new ConfiguracionPunitorioEntrada { Id = 1, VigenteDesde = new DateOnly(2000, 1, 1), Porcentaje = 10m, PeriodoDias = 30, DiasGracia = 0, ProrrateoDiario = true, Activa = true, AplicacionRetroactiva = true }
        };

        var evaluacion = PunitorioDolares.Evaluar(cuota, ModalidadCredito.Dolares, Hoy, new PunitorioCalculator(), config, tasaAprobada: true);

        Assert.True(evaluacion.Situacion == SituacionPunitorioDolares.Calculado, evaluacion.Motivo);
        Assert.Equal(10m, evaluacion.PunitorioUsd);                               // 10% de US$ 100, en dólares
        // 4.7: con la bandera oficial (C-07 aprobada) la configuración cargada calcula; sin configuraciones en dólares, no (no hay tasa predeterminada).
        Assert.Equal(SituacionPunitorioDolares.Calculado,
            PunitorioDolares.Evaluar(cuota, ModalidadCredito.Dolares, Hoy, new PunitorioCalculator(), config).Situacion);
        Assert.Equal(SituacionPunitorioDolares.NoCalculableTasaPendiente,
            PunitorioDolares.Evaluar(cuota, ModalidadCredito.Dolares, Hoy, new PunitorioCalculator()).Situacion);
    }

    // ===================================================================== Aptitud crediticia

    [Fact]
    public async Task Aptitud_ClienteConCreditosEnAmbasMonedas_LaMoraSumaPesosYEquivalente_YMuestraLosDolaresAparte()
    {
        await using var ctx = Ctx();
        ctx.Set<ConfiguracionCredito>().Add(ConfigSoloMora());
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        await SembrarPesosAsync(ctx, 1, 5_000m, diasAtraso: 10, pagado: 1_000m);
        await SembrarUsdAsync(ctx, 1, 50m, diasAtraso: 10, pagadoUsd: 10m);

        var mora = await Aptitud(ctx, 2_000m).EvaluarMoraAsync(1);

        Assert.True(mora.TieneMora);
        Assert.Equal(2, mora.CuotasConMoraCapital);
        Assert.Equal(4_000m + 80_000m, mora.MontoMoraCapital);
        Assert.Equal(40m, mora.MontoMoraCapitalUsd);
    }

    [Fact]
    public async Task Aptitud_UnClienteAlDia_NoQuedaEnMora_AunqueElDolarSuba()
    {
        await using var ctx = Ctx();
        ctx.Set<ConfiguracionCredito>().Add(ConfigSoloMora(diasAutorizacion: 1, montoNoApto: 1m, montoAutorizacion: 1m));
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        await SembrarUsdAsync(ctx, 1, 100m, diasAtraso: -5);

        var mora = await Aptitud(ctx, 1_000_000m).EvaluarMoraAsync(1);

        Assert.False(mora.TieneMora);
        Assert.False(mora.EsBloqueante);
        Assert.Equal(0m, mora.MontoMoraCapital);
    }

    [Fact]
    public async Task Aptitud_ElUmbralMonetarioDeNoAptoSeComparaConElEquivalente_SoloParaQuienYaEstaEnMora()
    {
        await using var ctx = Ctx();
        ctx.Set<ConfiguracionCredito>().Add(ConfigSoloMora(diasAutorizacion: null, montoNoApto: 15_000m));
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        await SembrarUsdAsync(ctx, 1, 10m, diasAtraso: 10);

        var aDolar1000 = await Aptitud(ctx, 1_000m).EvaluarMoraAsync(1);    // US$ 10 = $ 10.000 < 15.000
        var aDolar1600 = await Aptitud(ctx, 1_600m).EvaluarMoraAsync(1);    // US$ 10 = $ 16.000 ≥ 15.000

        Assert.True(aDolar1000.TieneMora);
        Assert.False(aDolar1000.EsBloqueante);
        Assert.True(aDolar1600.EsBloqueante);
    }

    [Fact]
    public async Task Aptitud_ElCreditoUtilizadoIncluyeLaDeudaEnDolaresAlDolarDeHoy()
    {
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        await SembrarPesosAsync(ctx, 1, 5_000m, diasAtraso: -3);
        await SembrarUsdAsync(ctx, 1, 100m, diasAtraso: -3, pagadoUsd: 20m);

        Assert.Equal(5_000m + 80m * 1_800m, await Aptitud(ctx, 1_800m).GetCreditoUtilizadoAsync(1));
    }

    // ===================================================================== Scoring

    [Fact]
    public void Scoring_LaCuotaEnDolaresVencidaConSaldoEnDolaresEsAtraso_YLaSaldadaEnDolaresNo()
    {
        var vencida = new Cuota { Estado = EstadoCuota.Vencida, FechaVencimiento = Hoy.AddDays(-10).ToDateTime(TimeOnly.MinValue), MontoTotal = 160_000m, MontoPagado = 0m, MontoTotalUsd = 100m, MontoPagadoUsd = 50m };
        // Capital saldado en dólares aunque el estado siga Parcial (p. ej. por un punitorio): sin atraso de capital. Sus pesos cobrados (80.000) son menores al equivalente congelado.
        var saldada = new Cuota { Estado = EstadoCuota.Parcial, FechaVencimiento = Hoy.AddDays(-10).ToDateTime(TimeOnly.MinValue), MontoTotal = 160_000m, MontoPagado = 80_000m, MontoTotalUsd = 100m, MontoPagadoUsd = 100m, FechaPago = Hoy.AddDays(-20).ToDateTime(TimeOnly.MinValue) };
        var ahora = Hoy.ToDateTime(TimeOnly.MinValue);

        var conAtraso = ClienteScoringCalculator.CalcularSnapshot(ahora.AddYears(-1), [], [UsdCon(vencida)], ahora);
        var sinAtraso = ClienteScoringCalculator.CalcularSnapshot(ahora.AddYears(-1), [], [UsdCon(saldada)], ahora);

        Assert.Equal(1, conAtraso.CreditosConAtraso);
        Assert.Equal(0, sinAtraso.CreditosConAtraso);
        Assert.Equal(1, sinAtraso.CreditosEnTermino);

        static Credito UsdCon(Cuota cuota)
        {
            var credito = new Credito { Modalidad = ModalidadCredito.Dolares };
            credito.Cuotas.Add(cuota);
            return credito;
        }
    }

    [Fact]
    public async Task Scoring_RecalcularVeLosCreditosEnDolaresDelCliente()
    {
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        await SembrarUsdAsync(ctx, 1, 100m, diasAtraso: 10);

        var resultado = await new ClienteScoringService(ctx, NullLogger<ClienteScoringService>.Instance).RecalcularAsync(1);

        Assert.Equal(1, resultado!.Snapshot.CreditosConAtraso);
    }

    // ===================================================================== Clientes: listado, ficha y monto adeudado

    [Fact]
    public async Task Clientes_ElListadoSeparaLaDeudaFijaEnPesosDeLaDeudaEnDolares()
    {
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        await SembrarPesosAsync(ctx, 1, 5_000m, diasAtraso: -3, pagado: 1_000m);
        await SembrarUsdAsync(ctx, 1, 100m, diasAtraso: -3, pagadoUsd: 20m);
        var mapper = Mapper();
        var servicio = new ClienteService(ctx, NullLogger<ClienteService>.Instance);

        var (items, total, _) = await servicio.SearchPagedAsync();
        var vm = mapper.Map<List<ClienteViewModel>>(items).Single();
        var ficha = mapper.Map<ClienteViewModel>(await servicio.GetByIdAsync(1));

        Assert.Equal(1, total);
        Assert.Equal(2, vm.CreditosActivos);                 // cuenta el crédito en dólares
        Assert.Equal(4_000m, vm.MontoAdeudado);              // solo pesos fijos: el equivalente congelado de un crédito en dólares no es deuda
        Assert.Equal(80m, vm.MontoAdeudadoUsd);
        Assert.Equal(4_000m, ficha.MontoAdeudado);
        Assert.Equal(80m, ficha.MontoAdeudadoUsd);
    }

    [Fact]
    public async Task Clientes_ConCreditosActivos_FiltraTambienPorLosCreditosEnDolares()
    {
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        await SembrarUsdAsync(ctx, 1, 100m, diasAtraso: -3);

        var (items, total, _) = await new ClienteService(ctx, NullLogger<ClienteService>.Instance)
            .SearchPagedAsync(conCreditosActivos: true);

        Assert.Equal(1, total);
        Assert.Single(items);
    }

    // ===================================================================== Dashboard y reportes (C-14)

    [Fact]
    public async Task Dashboard_LaEfectividadYLaCobranzaMensualSeparanPesosYDolares_SinRevaluarLoCobrado()
    {
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        var inicioMes = new DateTime(Hoy.Year, Hoy.Month, 1);

        // Crédito en dólares: una cuota vencida el día 1 del mes y pagada (US$ 100, cobrada a 1.500 = $ 150.000) y otra vencida sin pagar (US$ 100).
        ctx.CreditosEnDolaresAutorizados = true;
        var usd = new Credito
        {
            ClienteId = 1, Numero = "U-DASH", Estado = EstadoCredito.Activo, Modalidad = ModalidadCredito.Dolares, MontoFinanciadoUsd = 200m,
            TipoCambioOrigen = 1_000m, SaldoPendienteUsd = 100m, TotalAPagar = 200_000m
        };
        usd.Cuotas.Add(new Cuota
        {
            NumeroCuota = 1, FechaVencimiento = inicioMes, FechaPago = inicioMes, Estado = EstadoCuota.Pagada,
            MontoTotal = 100_000m, MontoPagado = 150_000m,                      // pesos efectivamente cobrados (historia)
            MontoCapitalUsd = 100m, MontoInteresUsd = 0m, MontoTotalUsd = 100m, MontoPagadoUsd = 100m
        });
        usd.Cuotas.Add(new Cuota
        {
            NumeroCuota = 2, FechaVencimiento = inicioMes, Estado = EstadoCuota.Vencida,
            MontoTotal = 100_000m, MontoPagado = 0m, MontoCapitalUsd = 100m, MontoInteresUsd = 0m, MontoTotalUsd = 100m, MontoPagadoUsd = 0m
        });
        ctx.Creditos.Add(usd);
        await ctx.SaveChangesAsync();
        ctx.PagosCuota.Add(new PagoCuota
        {
            CuotaId = usd.Cuotas.First().Id, FechaPagoComercial = DateOnly.FromDateTime(inicioMes), ImporteTotal = 150_000m, ImporteAplicadoCuota = 150_000m, ImporteAplicadoPunitorio = 0m,
            ImporteUsdAcreditado = 100m, TipoCambioCobro = 1_500m, TipoCambioCobroId = 1, Estado = EstadoPagoCuota.Aplicado, MedioPago = "Efectivo", HistorialCompleto = true
        });
        await SembrarPesosAsync(ctx, 1, 1_000m, diasAtraso: -3, pagado: 0m);   // vence el 4 del mes: con hoy = 10, ya vencida
        await ctx.SaveChangesAsync();
        _reloj.HoyComercial = new DateOnly(Hoy.Year, Hoy.Month, 10);

        var dashboard = new DashboardService(ctx, NullLogger<DashboardService>.Instance, _reloj, new Cotizacion(9_999m));
        var vm = await dashboard.GetDashboardDataAsync();

        Assert.Equal(50m, vm.EfectividadCobranzaUsd);                           // dólares recaudados / dólares esperados: 100 / 200
        Assert.Equal(0m, vm.EfectividadCobranza);                               // pesos fijos: la única cuota en pesos no está paga
        Assert.Equal(150_000m, vm.CobranzaMes);                                 // lo efectivamente cobrado en pesos, sin revaluar a 9.999
        var mes = Assert.Single(vm.CobranzaUltimos6Meses, m => m.Mes == Hoy.Month && m.Anio == Hoy.Year);
        Assert.Equal(200m, mes.MontoEsperadoUsd);
        Assert.Equal(100m, mes.MontoRecaudadoUsd);
        Assert.Equal(50m, mes.PorcentajeEfectividadUsd);
        Assert.Equal(150_000m, mes.PesosCobradosEnDolares);
        Assert.Equal(1_000m, mes.MontoEsperado);                                // solo pesos fijos, sin los 200.000 del crédito en dólares
        var activo = vm.CreditosPorEstado.Single(e => e.Estado == EstadoCredito.Activo.ToString());
        Assert.Equal(2, activo.Cantidad);
        Assert.Equal(1_000m, activo.Monto);                                     // deuda fija en pesos, sin mezclar
        Assert.Equal(200m, activo.MontoFinanciadoUsd);
        Assert.Equal(1, activo.CantidadEnDolares);
    }

    [Fact]
    public async Task Dashboard_SinCuotasEnDolaresVencidasEnElMes_LaEfectividadEnDolaresEsSinDatos_NoCeroPorCiento()
    {
        // 4.6 (laboratorio): un mes con cobros adelantados de cuotas que vencen más adelante mostraba 0 %. Sin base esperada no hay efectividad.
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        _reloj.HoyComercial = new DateOnly(2026, 3, 10);
        await SembrarUsdAsync(ctx, 1, 100m, diasAtraso: -40);                  // vence el mes que viene

        var vm = await new DashboardService(ctx, NullLogger<DashboardService>.Instance, _reloj, new Cotizacion(1_000m)).GetDashboardDataAsync();

        Assert.Null(vm.EfectividadCobranzaUsd);
    }

    [Fact]
    public async Task Dashboard_UnCobroDeHoyDeUnaCuotaVencidaHaceOchoMeses_CuentaEnLaCobranzaMensualEnDolares()
    {
        // 4.6 (revisión de Codex): la cobranza mensual filtraba los cobros también por vencimiento y dejaba afuera lo cobrado hoy de deudas viejas.
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        _reloj.HoyComercial = Hoy;
        var (_, cuotaId) = await SembrarUsdAsync(ctx, 1, 100m, diasAtraso: 240, pagadoUsd: 100m, estado: EstadoCuota.Pagada);
        ctx.PagosCuota.Add(new PagoCuota
        {
            CuotaId = cuotaId, FechaPagoComercial = Hoy, ImporteTotal = 160_000m, ImporteAplicadoCuota = 160_000m, ImporteAplicadoPunitorio = 0m,
            ImporteUsdAcreditado = 100m, TipoCambioCobro = 1_600m, TipoCambioCobroId = 1, Estado = EstadoPagoCuota.Aplicado, MedioPago = "Efectivo", HistorialCompleto = true
        });
        await ctx.SaveChangesAsync();

        var vm = await new DashboardService(ctx, NullLogger<DashboardService>.Instance, _reloj, new Cotizacion(1_600m)).GetDashboardDataAsync();

        var mes = Assert.Single(vm.CobranzaUltimos6Meses, m => m.Mes == Hoy.Month && m.Anio == Hoy.Year);
        Assert.Equal(100m, mes.MontoRecaudadoUsd);
        Assert.Equal(160_000m, mes.PesosCobradosEnDolares);
    }

    [Fact]
    public async Task Cobranza_UnCobroParcialEnDolares_CuentaEnElDiaYElMesEnQueSeHizo_NoEnLaFechaDeCancelacion()
    {
        await using var ctx = Ctx();
        ctx.Clientes.Add(NuevoCliente(1));
        await ctx.SaveChangesAsync();
        _reloj.HoyComercial = new DateOnly(2026, 3, 10);
        var (_, cuotaId) = await SembrarUsdAsync(ctx, 1, 100m, diasAtraso: -20, pagadoUsd: 100m, estado: EstadoCuota.Pagada);
        var ayer = new DateOnly(2026, 3, 9);
        var hoyD = new DateOnly(2026, 3, 10);
        var mesAnterior = new DateOnly(2026, 2, 20);
        // Tres pagos aplicados: uno de febrero, uno de ayer y uno de hoy (la cuota se canceló hoy; su FechaPago queda vacía en este escenario).
        foreach (var (fecha, usd, pesos) in new[] { (mesAnterior, 10m, 15_000m), (ayer, 30m, 48_000m), (hoyD, 60m, 100_000m) })
            ctx.PagosCuota.Add(new PagoCuota
            {
                CuotaId = cuotaId, FechaPagoComercial = fecha, ImporteTotal = pesos, ImporteAplicadoCuota = pesos, ImporteAplicadoPunitorio = 0m,
                ImporteUsdAcreditado = usd, TipoCambioCobro = 1_600m, TipoCambioCobroId = 1, Estado = EstadoPagoCuota.Aplicado, MedioPago = "Efectivo", HistorialCompleto = true
            });
        await ctx.SaveChangesAsync();

        var dashboard = await new DashboardService(ctx, NullLogger<DashboardService>.Instance, _reloj, new Cotizacion(9_999m)).GetDashboardDataAsync();
        var kpis = await Mora(ctx, 9_999m).GetDashboardKPIsAsync();

        Assert.Equal(100_000m, dashboard.CobranzaHoy);                      // solo lo cobrado hoy, en pesos efectivos
        Assert.Equal(148_000m, dashboard.CobranzaMes);                      // ayer + hoy (marzo); febrero no entra
        Assert.Equal(1, kpis.CobrosHoy);
        Assert.Equal(100_000m, kpis.MontoCobradoHoy);
    }

    // ===================================================================== VentaController: primera cuota que vence hoy

    private sealed class LecturaCredito(CreditoViewModel? credito) : ICreditoLecturaConfiguracion
    {
        public Task<CreditoViewModel?> ObtenerParaConfiguracionAsync(int id) => Task.FromResult(credito);
        public Task<ReciboInformativoDolares?> ObtenerReciboInformativoAsync(int pagoCuotaId) => Task.FromResult<ReciboInformativoDolares?>(null);
    }

    private VentaController Controlador(CreditoViewModel? credito) => new(
        null!, NullLogger<VentaController>.Instance, null!, null!, null!, null!, null!, null!, null!, null!, null!, _reloj, null!,
        lecturaConfiguracion: new LecturaCredito(credito));

    private static CreditoViewModel CreditoEnDolaresConPrimeraCuotaHoy() => new()
    {
        Id = 7, Modalidad = ModalidadCredito.Dolares, FechaPrimeraCuota = Hoy.ToDateTime(TimeOnly.MinValue), CobrarPrimeraCuotaSolicitada = true,
        Cuotas = [new CuotaViewModel { Id = 70, NumeroCuota = 1, Estado = EstadoCuota.Pendiente, FechaVencimiento = Hoy.ToDateTime(TimeOnly.MinValue) }]
    };

    [Fact]
    public async Task Venta_UnCreditoEnDolaresConfirmadoConLaPrimeraCuotaHoy_OfreceCobrarlaDesdeElDetalle()
    {
        var controlador = Controlador(CreditoEnDolaresConPrimeraCuotaHoy());

        await controlador.AplicarAvisoPrimeraCuotaHoyAsync(new VentaViewModel { TipoPago = TipoPago.CreditoPersonal, CreditoId = 7, Estado = EstadoVenta.Confirmada });

        Assert.Equal(7, controlador.ViewBag.PrimeraCuotaHoyCreditoId);
        Assert.Equal(70, controlador.ViewBag.PrimeraCuotaHoyCuotaId);
    }

    [Fact]
    public async Task Venta_UnCreditoEnDolaresSinConfirmar_NoOfreceCobrarLaPrimeraCuotaAlConfirmar()
    {
        var controlador = Controlador(CreditoEnDolaresConPrimeraCuotaHoy());

        await controlador.AplicarAvisoPrimeraCuotaHoyAsync(new VentaViewModel { TipoPago = TipoPago.CreditoPersonal, CreditoId = 7, Estado = EstadoVenta.Presupuesto });

        Assert.Null(controlador.ViewBag.PrimeraCuotaVenceHoy);
        Assert.Null(controlador.ViewBag.PrimeraCuotaHoyCuotaId);
    }

    [Fact]
    public async Task Venta_UnCreditoEnPesosConLaPrimeraCuotaHoy_ConservaElAvisoDeSiempre()
    {
        var credito = new CreditoViewModel
        {
            Id = 8, Modalidad = ModalidadCredito.PesosFijos, FechaPrimeraCuota = Hoy.ToDateTime(TimeOnly.MinValue), CobrarPrimeraCuotaSolicitada = true, MedioPagoPrimeraCuota = "Efectivo",
            Cuotas = []
        };
        var controlador = Controlador(credito);
        var venta = new VentaViewModel { TipoPago = TipoPago.CreditoPersonal, CreditoId = 8, Estado = EstadoVenta.Presupuesto };

        await controlador.AplicarAvisoPrimeraCuotaHoyAsync(venta);

        if (venta.PuedeConfirmar)
        {
            Assert.Equal(true, controlador.ViewBag.PrimeraCuotaVenceHoy);
            Assert.Equal("Efectivo", controlador.ViewBag.PrimeraCuotaDecisionMedio);
        }
        else
        {
            Assert.Null(controlador.ViewBag.PrimeraCuotaVenceHoy);   // el aviso depende de PuedeConfirmar, igual que antes
        }
    }
}
