using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Unit;

/// <summary>Dolarización fase 4 (4.1): aritmética pura de créditos referenciados en dólares, guardas y restricciones del modelo.</summary>
[Trait("Category", "Dolarizacion")]
public sealed class CreditoDolaresCalculadorTests
{
    [Fact]
    public void ConvertirFinanciadoAUsd_EjemploDelPropietario()
    {
        // Venta 1.000.000, anticipo 200.000, financiado 800.000 a 1.600 → US$ 500.
        Assert.Equal(500.00m, CreditoDolaresCalculador.ConvertirFinanciadoAUsd(800_000m, 1_600m));
    }

    [Fact]
    public void PlanEnUsd_ConLasFormulasActuales_SumaExactamenteLaDeuda()
    {
        var servicio = new FinancialCalculationService();
        var financiadoUsd = CreditoDolaresCalculador.ConvertirFinanciadoAUsd(777_777.77m, 1_234.5678m);

        var plan = servicio.SimularPlanCredito(financiadoUsd, 0m, 7, 12.5m, 0m, new DateTime(2027, 1, 10));

        Assert.Equal(plan.Cuotas.Sum(c => c.Total), plan.TotalAPagar);
        Assert.Equal(financiadoUsd, plan.Cuotas.Sum(c => c.Capital));
    }

    [Fact]
    public void Parcial_EjemploDelPropietario_Cancela50Dolares()
    {
        var r = CreditoDolaresCalculador.AcreditarPago(80_000m, 1_600m, 100m);

        Assert.True(r.Valido);
        Assert.Equal(50.00m, r.UsdAcreditados);
        Assert.Equal(80_000m, r.PesosAplicados);
        Assert.Equal(0m, r.PesosNoAplicados);
        Assert.False(r.CancelaSaldo);
    }

    [Fact]
    public void PagoExacto_DelSaldoMinimo_CancelaYNoDejaResto()
    {
        // Contraejemplo de la revisión de Codex: saldo US$ 0,02 a 1.234,56 → exigible $ 24,69.
        var exacto = CreditoDolaresCalculador.AcreditarPago(24.69m, 1_234.56m, 0.02m);
        Assert.True(exacto.Valido);
        Assert.True(exacto.CancelaSaldo);
        Assert.Equal(0.02m, exacto.UsdAcreditados);
        Assert.Equal(24.69m, exacto.PesosAplicados);
    }

    [Fact]
    public void PagoDentroDeLaToleranciaDeUnCentavoDePeso_CancelaElSaldoExacto()
    {
        var r = CreditoDolaresCalculador.AcreditarPago(24.68m, 1_234.56m, 0.02m);

        Assert.True(r.CancelaSaldo);
        Assert.Equal(0.02m, r.UsdAcreditados);
        Assert.Equal(24.69m, r.PesosAplicados); // se registra el saldo exacto, como el cobro en pesos
    }

    [Fact]
    public void Sobrepago_SeRechaza()
    {
        var r = CreditoDolaresCalculador.AcreditarPago(160_000.50m, 1_600m, 100m);
        Assert.False(r.Valido);
        Assert.Contains("supera", r.Motivo);
    }

    [Fact]
    public void ImporteMenorAUnCentavoDeDolar_SeRechaza_YNoSeCobra()
    {
        var r = CreditoDolaresCalculador.AcreditarPago(10m, 1_500m, 100m);
        Assert.False(r.Valido);
    }

    [Fact]
    public void PagoQueAlcanzaExactoParaUnCentavo_SeAcredita()
    {
        // Contraejemplo de Codex: ImporteEnPesos(0,01 a 1.234,40) = 12,34; el truncado daba 0.
        var r = CreditoDolaresCalculador.AcreditarPago(12.34m, 1_234.40m, 0.02m);
        Assert.True(r.Valido);
        Assert.Equal(0.01m, r.UsdAcreditados);
        Assert.Equal(12.34m, r.PesosAplicados);
    }

    [Fact]
    public void PagosFraccionados_NoCuestanMasDeMedioCentavoDePesoPorPago()
    {
        // 0,02 juntos a 1.234,50 = 24,69; dos pagos de 0,01 = 12,35 + 12,35: diferencia acotada y documentada.
        var junto = CreditoDolaresCalculador.ImporteEnPesos(0.02m, 1_234.50m);
        var uno = CreditoDolaresCalculador.AcreditarPago(12.35m, 1_234.50m, 0.02m);
        Assert.True(uno.Valido);
        Assert.Equal(0.01m, uno.UsdAcreditados);
        Assert.True(2 * uno.PesosAplicados - junto <= 2 * 0.005m);
    }

    [Fact]
    public void ParcialConResto_SoloCobraLoQueAcredita()
    {
        // 1.000 / 1.500 = 0,6666… → US$ 0,66 (= $ 990); los $ 10 restantes no se cobran.
        var r = CreditoDolaresCalculador.AcreditarPago(1_000m, 1_500m, 100m);

        Assert.True(r.Valido);
        Assert.Equal(0.66m, r.UsdAcreditados);
        Assert.Equal(990m, r.PesosAplicados);
        Assert.Equal(10m, r.PesosNoAplicados);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void CotizacionInvalida_SeRechaza(double cotizacion)
    {
        Assert.False(CreditoDolaresCalculador.AcreditarPago(100m, (decimal)cotizacion, 10m).Valido);
        Assert.Throws<ArgumentOutOfRangeException>(() => CreditoDolaresCalculador.ConvertirFinanciadoAUsd(100m, (decimal)cotizacion));
    }

    [Fact]
    public void Propiedades_PagosEnCuotasSucesivas_NuncaAcreditanDeMasNiDejanRestoArtificial()
    {
        var azar = new Random(20261202);
        for (var i = 0; i < 4_000; i++)
        {
            var saldo = Math.Round((decimal)azar.Next(1, 2_000_000) / 100m, 2);
            var original = saldo;
            var cotizacion = Math.Round(100m + (decimal)azar.NextDouble() * 4_000m, 2);
            decimal pesosCobrados = 0m, usdAcreditados = 0m;
            var vueltas = 0;

            while (saldo > 0m && vueltas++ < 200)
            {
                var exigible = CreditoDolaresCalculador.ImporteEnPesos(saldo, cotizacion);
                // Pago de una fracción al azar del exigible; cada tanto, el exacto.
                var entregado = azar.Next(0, 4) == 0
                    ? exigible
                    : Math.Max(0.01m, Math.Round(exigible * (decimal)(0.05 + azar.NextDouble() * 0.9), 2));

                var r = CreditoDolaresCalculador.AcreditarPago(entregado, cotizacion, saldo);
                if (!r.Valido)
                {
                    // Solo puede rechazarse un pago que no alcanza a comprar un centavo de dólar.
                    Assert.True(entregado < CreditoDolaresCalculador.ImporteEnPesos(0.01m, cotizacion) || entregado < exigible - 0.01m && CreditoDolaresCalculador.ImporteEnPesos(0.01m, cotizacion) > entregado,
                        $"rechazo indebido: saldo {saldo} cot {cotizacion} entregado {entregado}: {r.Motivo}");
                    entregado = exigible;
                    r = CreditoDolaresCalculador.AcreditarPago(entregado, cotizacion, saldo);
                }

                Assert.True(r.Valido, $"saldo {saldo} cot {cotizacion} entregado {entregado}");
                Assert.True(r.UsdAcreditados > 0m && r.UsdAcreditados <= saldo);
                // Nunca se acredita más valor del entregado (salvo la tolerancia de $ 0,01 de la cancelación total).
                Assert.True(CreditoDolaresCalculador.ImporteEnPesos(r.UsdAcreditados, cotizacion) - entregado <= CreditoDolaresCalculador.ToleranciaPesos + 0.005m);
                Assert.True(r.PesosAplicados <= entregado + CreditoDolaresCalculador.ToleranciaPesos);

                saldo -= r.UsdAcreditados;
                usdAcreditados += r.UsdAcreditados;
                pesosCobrados += r.PesosAplicados;
                Assert.True(saldo >= 0m);
                if (r.CancelaSaldo) Assert.Equal(0m, saldo);
            }

            Assert.Equal(0m, saldo);                       // la deuda se cancela, sin resto artificial
            Assert.Equal(original, usdAcreditados);         // Σ acreditado = deuda original
            Assert.True(pesosCobrados > 0m);
        }
    }

    [Fact]
    public void DeudaCuota_PesosFijos_EsExactamenteLoDeSiempre_YNoMiraDolares()
    {
        var cuota = new Cuota { MontoTotal = 1_000.50m, MontoPagado = 250.25m, MontoTotalUsd = 999m, MontoPagadoUsd = 1m };

        var deuda = DeudaCreditoCalculador.ObtenerDeudaCuota(cuota, ModalidadCredito.PesosFijos, cotizacion: 2_000m);

        Assert.Equal(750.25m, deuda.SaldoPesos);
        Assert.Null(deuda.SaldoUsd);
        Assert.Null(deuda.Cotizacion);
    }

    [Fact]
    public void DeudaCuota_Dolares_ConvierteUnaSolaVez_YExigeCotizacion()
    {
        var cuota = new Cuota { NumeroCuota = 3, MontoTotal = 1m, MontoPagado = 1m, MontoTotalUsd = 100m, MontoPagadoUsd = 50m };

        var deuda = DeudaCreditoCalculador.ObtenerDeudaCuota(cuota, ModalidadCredito.Dolares, 2_000m);

        Assert.Equal(50m, deuda.SaldoUsd);
        Assert.Equal(100_000m, deuda.SaldoPesos);
        Assert.Throws<InvalidOperationException>(() => DeudaCreditoCalculador.ObtenerDeudaCuota(cuota, ModalidadCredito.Dolares));
    }

    [Fact]
    public void Guarda_RechazaCreditosEnDolares_YDejaPasarLosDePesos()
    {
        CreditoModalidadGuard.ExigirPesosFijos(new Credito(), "El acuerdo de pago");
        Assert.Throws<InvalidOperationException>(() =>
            CreditoModalidadGuard.ExigirPesosFijos(new Credito { Modalidad = ModalidadCredito.Dolares }, "El acuerdo de pago"));
    }

    [Fact]
    public void DiferenciaRespectoDelOrigen_RegistraElDato_SinTratamientoFiscal()
    {
        // Origen 1.000, cobro de US$ 50 a 1.600: se cobraron $ 80.000 y esos dólares valían $ 50.000 al origen.
        Assert.Equal(30_000m, CreditoDolaresCalculador.DiferenciaRespectoDelOrigen(80_000m, 50m, 1_000m));
    }

    // ===== Restricciones del modelo (SQLite en memoria) =====

    private static (AppDbContext ctx, SqliteConnection conn) Contexto()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options);
        ctx.Database.EnsureCreated();
        ctx.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF");
        return (ctx, conn);
    }

    [Fact]
    public void Modelo_UnCreditoNuevoEsPesosFijosSinColumnasUsd()
    {
        var (ctx, conn) = Contexto();
        using var _ = conn; using var __ = ctx;

        ctx.Creditos.Add(new Credito { ClienteId = 1, Numero = "CRE-1" });
        ctx.SaveChanges();
        ctx.ChangeTracker.Clear();

        var c = ctx.Creditos.Single();
        Assert.Equal(ModalidadCredito.PesosFijos, c.Modalidad);
        Assert.Null(c.MontoFinanciadoUsd);
        Assert.Null(c.TipoCambioOrigen);
    }

    [Fact]
    public void Modelo_RechazaCreditoEnDolaresSinCapitalOCotizacion_YAceptaElCompleto()
    {
        var (ctx, conn) = Contexto();
        using var _ = conn; using var __ = ctx;

        ctx.Creditos.Add(new Credito { ClienteId = 1, Numero = "CRE-2", Modalidad = ModalidadCredito.Dolares });
        Assert.Throws<DbUpdateException>(() => ctx.SaveChanges());
        ctx.ChangeTracker.Clear();

        ctx.Creditos.Add(new Credito { ClienteId = 1, Numero = "CRE-3", Modalidad = ModalidadCredito.Dolares, MontoFinanciadoUsd = 500m, TipoCambioOrigen = 1_600m });
        ctx.SaveChanges();
        ctx.ChangeTracker.Clear();

        ctx.Creditos.Add(new Credito { ClienteId = 1, Numero = "CRE-4", Modalidad = ModalidadCredito.PesosFijos, MontoFinanciadoUsd = 5m });
        Assert.Throws<DbUpdateException>(() => ctx.SaveChanges());
    }

    [Fact]
    public void Modelo_CuotaConUsdIncompletoOIncoherente_SeRechaza()
    {
        var (ctx, conn) = Contexto();
        using var _ = conn; using var __ = ctx;
        ctx.Creditos.Add(new Credito { ClienteId = 1, Numero = "CRE-5" });
        ctx.SaveChanges();
        var creditoId = ctx.Creditos.Single().Id;
        ctx.ChangeTracker.Clear();

        ctx.Cuotas.Add(new Cuota { CreditoId = creditoId, NumeroCuota = 1, FechaVencimiento = DateTime.UtcNow, MontoTotalUsd = 10m });
        Assert.Throws<DbUpdateException>(() => ctx.SaveChanges());
        ctx.ChangeTracker.Clear();

        ctx.Cuotas.Add(new Cuota
        {
            CreditoId = creditoId, NumeroCuota = 2, FechaVencimiento = DateTime.UtcNow,
            MontoCapitalUsd = 6m, MontoInteresUsd = 3m, MontoTotalUsd = 10m, MontoPagadoUsd = 0m
        });
        Assert.Throws<DbUpdateException>(() => ctx.SaveChanges()); // 6 + 3 ≠ 10
        ctx.ChangeTracker.Clear();

        ctx.Cuotas.Add(new Cuota
        {
            CreditoId = creditoId, NumeroCuota = 3, FechaVencimiento = DateTime.UtcNow,
            MontoCapitalUsd = 7m, MontoInteresUsd = 3m, MontoTotalUsd = 10m, MontoPagadoUsd = 0m
        });
        ctx.SaveChanges();
    }
}
