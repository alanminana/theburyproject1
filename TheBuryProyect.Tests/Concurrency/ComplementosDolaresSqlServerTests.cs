using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TheBuryProject.Data;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// Fase 4.7 — complementos financieros de los créditos en dólares contra SQL Server real: migración completa (incluida
// Credito_Dolarizacion_Fase47_Complementos), CHECK reales, servicios reales (punitorios, cobro, caja, configuración de pagos).
// Catálogo propio «<base>_f47»; mismo gate que el resto del harness (QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL «qa_fin_conc*»).
// ---------------------------------------------------------------------------------------------

public sealed class ComplementosDolaresSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_f47";

    protected override void ConfigurarServicios(IServiceCollection services)
    {
        services.RemoveAll<ICompuertaCreditosDolarizados>();
        services.AddScoped<ICompuertaCreditosDolarizados, CompuertaLaboratorioSimulada>();
    }
}

public class ComplementosDolaresSqlServerTests : IClassFixture<ComplementosDolaresSqlHostFixture>
{
    private readonly ComplementosDolaresSqlHostFixture _fx;
    private readonly ITestOutputHelper _out;

    public ComplementosDolaresSqlServerTests(ComplementosDolaresSqlHostFixture fx, ITestOutputHelper output)
    {
        _fx = fx;
        _out = output;
    }

    private async Task PublicarAsync(decimal compra)
    {
        using var scope = _fx.Services.CreateScope();
        var servicio = ActivatorUtilities.CreateInstance<DolarCotizacionService>(scope.ServiceProvider, new DolarActualizacionCandado());
        var r = await servicio.CargarManualAsync(new CargaManualDolar(compra, null, null, "Cotización de la prueba 4.7", true), "qaconc");
        Assert.True(r.Exitoso, r.Mensaje);
    }

    private sealed record CreditoUsd(int CreditoId, int CuotaId);

    /// <summary>Crédito en dólares de una cuota de US$ 100 (capital 90 + gastos 10), origen 1.000, vencida hace <paramref name="diasVencida"/> días.</summary>
    private async Task<CreditoUsd> SembrarAsync(int diasVencida = 0)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var cliente = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = sufijo, Nombre = "F47", Apellido = "QA" + sufijo,
            Telefono = "0000000000", Domicilio = "QA 123", PuntajeCliente = 5, NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
        };
        ctx.Clientes.Add(cliente);
        await ctx.SaveChangesAsync();
        ctx.CreditosEnDolaresAutorizados = true;
        var vence = RelojComercial.Sistema.HoyComercial.AddDays(-diasVencida).ToDateTime(TimeOnly.MinValue);
        var credito = new Credito
        {
            ClienteId = cliente.Id, Numero = "C47" + sufijo, Estado = EstadoCredito.Generado, Modalidad = ModalidadCredito.Dolares,
            MontoFinanciadoUsd = 90m, SaldoPendienteUsd = 90m, GastosAdministrativosUsd = 10m, TipoCambioOrigen = 1_000m,
            MontoSolicitado = 90_000m, MontoAprobado = 90_000m, SaldoPendiente = 90_000m, CantidadCuotas = 1, FechaPrimeraCuota = vence
        };
        credito.Cuotas.Add(new Cuota
        {
            NumeroCuota = 1, FechaVencimiento = vence, Estado = diasVencida > 0 ? EstadoCuota.Vencida : EstadoCuota.Pendiente,
            MontoCapitalUsd = 90m, MontoInteresUsd = 0m, MontoGastosUsd = 10m, MontoTotalUsd = 100m, MontoPagadoUsd = 0m,
            MontoCapital = 90_000m, MontoInteres = 10_000m, MontoTotal = 100_000m
        });
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();
        return new CreditoUsd(credito.Id, credito.Cuotas.Single().Id);
    }

    private static string Clasificar(Exception ex)
    {
        for (Exception? e = ex; e != null; e = e.InnerException)
        {
            if (e is SqlException sql && sql.Errors.Cast<SqlError>().Any(x => x.Number == 1205)) return "DEADLOCK";
            if (e is SqlException chk && chk.Errors.Cast<SqlError>().Any(x => x.Number == 547)) return "CHECK";
        }
        return $"{ex.GetType().Name}: {ex.Message}";
    }

    private Task<string> Cobrar(int cuotaId, decimal pesos, string medio = "Efectivo", Guid? operacion = null) =>
        Task.Run(async () =>
        {
            try
            {
                using var scope = _fx.Services.CreateScope();
                var sp = scope.ServiceProvider;
                var ctx = sp.GetRequiredService<AppDbContext>();
                var rv = await ctx.Cuotas.ConCreditosEnDolares().AsNoTracking().Where(c => c.Id == cuotaId).Select(c => c.RowVersion).FirstAsync();
                var vigente = (await sp.GetRequiredService<ICotizacionDeudaProvider>().ObtenerAsync())!.Id;
                var r = await sp.GetRequiredService<ICreditoService>().RegistrarPagoCuotaIndividualAsync(
                    new PagoCuotaIndividualComando(cuotaId, pesos, medio, null, null, rv, operacion ?? Guid.NewGuid(), null, vigente));
                return $"OK({r!.PagoCuotaId})";
            }
            catch (Exception ex)
            {
                return Clasificar(ex);
            }
        });

    private async Task ConfigurarPunitorioUsdAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (!await ctx.ConfiguracionesPunitorio.AnyAsync(c => c.Moneda == ModalidadCredito.Dolares))
        {
            ctx.ConfiguracionesPunitorio.Add(new ConfiguracionPunitorio
            {
                Moneda = ModalidadCredito.Dolares, Porcentaje = 5m, PeriodoDias = 30, DiasGracia = 0, VigenteDesde = new DateOnly(2000, 1, 1),
                Activa = true, AplicacionRetroactiva = true, MotivoCambio = "QA 4.7"
            });
            await ctx.SaveChangesAsync();
        }
    }

    private async Task<PunitorioAplicado> AplicarPunitorioAsync(int cuotaId)
    {
        using var scope = _fx.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IPunitorioService>()
            .AplicarAsync(cuotaId, new PunitorioAplicarComando { Motivo = "Mora QA 4.7" });
    }

    // ------------------------------------------------------------------ restricciones

    [SqlServerConcFact]
    public async Task Check_CuotaConGastos_ElTotalIncluyeLosGastos_YNoAdmiteGastosNegativosNiTotalesIncoherentes()
    {
        var c = await SembrarAsync();   // capital 90 + gastos 10 = 100: lo acepta el CHECK real
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var incoherente = await Assert.ThrowsAnyAsync<SqlException>(() =>
            ctx.Database.ExecuteSqlRawAsync("UPDATE Cuotas SET MontoGastosUsd = 11 WHERE Id = {0}", c.CuotaId));
        Assert.Contains(incoherente.Errors.Cast<SqlError>(), e => e.Number == 547);
        var negativo = await Assert.ThrowsAnyAsync<SqlException>(() =>
            ctx.Database.ExecuteSqlRawAsync("UPDATE Cuotas SET MontoGastosUsd = -1, MontoCapitalUsd = 101 WHERE Id = {0}", c.CuotaId));
        Assert.Contains(negativo.Errors.Cast<SqlError>(), e => e.Number == 547);
        var planNegativo = await Assert.ThrowsAnyAsync<SqlException>(() =>
            ctx.Database.ExecuteSqlRawAsync(
                "INSERT INTO ConfiguracionCreditoPersonalCuotas (CantidadCuotas, TasaMensual, Activo, PermiteDolares, Orden, FechaActualizacion, TasaMensualUsd, FinanciarGastosDolares) " +
                "VALUES (97, 0, 0, 0, 97, SYSUTCDATETIME(), -1, 0)"));
        Assert.Contains(planNegativo.Errors.Cast<SqlError>(), e => e.Number == 547);
    }

    [SqlServerConcFact]
    public async Task Check_ElCobroRegistraDeudaAjusteYCobradoCoherentes_YNoAdmiteUnCobradoDistinto()
    {
        await PublicarAsync(1_600m);
        var c = await SembrarAsync();
        Assert.StartsWith("OK(", await Cobrar(c.CuotaId, 80_000m));

        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var pago = await ctx.PagosCuota.ConCreditosEnDolares().AsNoTracking().SingleAsync(p => p.CuotaId == c.CuotaId);
        Assert.Equal(pago.ImporteTotal + (pago.ImporteAjusteMedioPago ?? 0m), pago.ImporteCobrado);
        Assert.Equal(80_000m - 50_000m, pago.DiferenciaCambio);
        var invalido = await Assert.ThrowsAnyAsync<SqlException>(() =>
            ctx.Database.ExecuteSqlRawAsync("UPDATE PagosCuota SET ImporteCobrado = ImporteCobrado + 1 WHERE Id = {0}", pago.Id));
        Assert.Contains(invalido.Errors.Cast<SqlError>(), e => e.Number == 547);
    }

    // ------------------------------------------------------------------ punitorio y ajuste con servicios reales

    [SqlServerConcFact]
    public async Task Cobro_ConPunitorioAplicadoYRecargoDelMedio_ImputaPrimeroElPunitorio_YLaCajaCobraBaseMasAjuste()
    {
        await PublicarAsync(1_600m);
        await ConfigurarPunitorioUsdAsync();
        using (var scope = _fx.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var medio = await ctx.ConfiguracionesPago.FirstOrDefaultAsync(p => p.TipoPago == TipoPago.TarjetaDebito);
            if (medio is null)
            {
                medio = new ConfiguracionPago { TipoPago = TipoPago.TarjetaDebito, Nombre = "Débito QA", Activo = true };
                ctx.ConfiguracionesPago.Add(medio);
                await ctx.SaveChangesAsync();
            }
            medio.Activo = true;
            medio.AplicaAjusteEnCobroCuotas = true;
            foreach (var p in ctx.ConfiguracionPagoPlanes.Where(p => p.TipoPago == TipoPago.TarjetaDebito && p.CantidadCuotas == 1 && p.ConfiguracionTarjetaId == null))
                p.IsDeleted = true;
            ctx.ConfiguracionPagoPlanes.Add(new ConfiguracionPagoPlan
            {
                ConfiguracionPagoId = medio.Id, TipoPago = TipoPago.TarjetaDebito, CantidadCuotas = 1, AjustePorcentaje = 10m, Activo = true, Orden = 1
            });
            await ctx.SaveChangesAsync();
        }
        var c = await SembrarAsync(diasVencida: 30);
        var aplicado = await AplicarPunitorioAsync(c.CuotaId);
        Assert.Equal(5m, aplicado.Importe);                                            // 5 % de US$ 100, en US$

        Assert.StartsWith("OK(", await Cobrar(c.CuotaId, 16_000m, "Tarjeta Débito"));   // US$ 10: 5 punitorio + 5 cuota

        using var lectura = _fx.Services.CreateScope();
        var db = lectura.ServiceProvider.GetRequiredService<AppDbContext>();
        var pago = await db.PagosCuota.ConCreditosEnDolares().AsNoTracking().SingleAsync(p => p.CuotaId == c.CuotaId);
        Assert.Equal(5m, pago.ImporteAplicadoPunitorioUsd);
        Assert.Equal(5m, pago.ImporteAplicadoCuotaUsd);
        Assert.Equal(1_600m, pago.ImporteAjusteMedioPago);
        Assert.Equal(17_600m, pago.ImporteCobrado);
        Assert.Equal(3_000m, pago.DiferenciaCambio);                                     // 8.000 − 5 × 1.000
        var caja = await db.MovimientosCaja.AsNoTracking().SingleAsync(m => m.Concepto == ConceptoMovimientoCaja.CobroCuota && m.ReferenciaId == c.CuotaId);
        Assert.Equal(17_600m, caja.Monto);
        Assert.Equal(16_000m, caja.ImporteBase);
        Assert.Equal(1_600m, caja.RecargoMedioPago);
        Assert.Equal(EstadoPunitorioAplicado.Pagado,
            (await db.PunitoriosAplicados.ConCreditosEnDolares().AsNoTracking().SingleAsync(p => p.Id == aplicado.Id)).Estado);
    }

    [SqlServerConcFact]
    public async Task Concurrencia_DosCobrosSimultaneosSobreUnaCuotaConPunitorio_SoloUnoSeAplica_YElLibroCierra()
    {
        await PublicarAsync(1_600m);
        await ConfigurarPunitorioUsdAsync();
        var c = await SembrarAsync(diasVencida: 30);
        await AplicarPunitorioAsync(c.CuotaId);

        // Cada uno cancela todo (punitorio US$ 5 + cuota US$ 100 = US$ 105 = $ 168.000): el segundo no puede aplicarse.
        var resultados = await Task.WhenAll(Cobrar(c.CuotaId, 168_000m), Cobrar(c.CuotaId, 168_000m));
        _out.WriteLine(string.Join(" | ", resultados));

        Assert.Equal(1, resultados.Count(r => r.StartsWith("OK(", StringComparison.Ordinal)));
        Assert.DoesNotContain(resultados, r => r == "CHECK");
        using var scope = _fx.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cuota = await db.Cuotas.ConCreditosEnDolares().AsNoTracking().Include(x => x.Pagos).SingleAsync(x => x.Id == c.CuotaId);
        var pago = Assert.Single(cuota.Pagos);
        Assert.Equal(EstadoCuota.Pagada, cuota.Estado);
        Assert.Equal(5m, pago.ImporteAplicadoPunitorioUsd);
        Assert.Equal(100m, cuota.MontoPagadoUsd);
        Assert.Equal(cuota.MontoPagadoUsd, pago.ImporteAplicadoCuotaUsd);
        Assert.Equal(cuota.MontoPagado, pago.ImporteAplicadoCuota);
        var caja = await db.MovimientosCaja.AsNoTracking().Where(m => m.Concepto == ConceptoMovimientoCaja.CobroCuota && m.ReferenciaId == c.CuotaId).ToListAsync();
        Assert.Equal(pago.ImporteCobrado, Assert.Single(caja).Monto);
    }
}
