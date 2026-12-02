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
    public void PagosFraccionados_ALaMismaCotizacion_CuestanExactamenteLoMismoQueUnoSolo()
    {
        // Antes: 0,02 juntos a 1.234,50 = 24,69 pero dos de 0,01 = 12,35 + 12,35 = 24,70.
        var junto = CreditoDolaresCalculador.ImporteEnPesos(0.02m, 1_234.50m);

        var primero = CreditoDolaresCalculador.AcreditarPago(12.35m, 1_234.50m, 0.02m, usdPreviosMismoTipoCambio: 0m);
        Assert.True(primero.Valido);
        Assert.Equal(0.01m, primero.UsdAcreditados);
        Assert.Equal(12.35m, primero.PesosAplicados);

        var segundo = CreditoDolaresCalculador.AcreditarPago(12.34m, 1_234.50m, 0.01m, usdPreviosMismoTipoCambio: 0.01m);
        Assert.True(segundo.Valido);
        Assert.True(segundo.CancelaSaldo);
        Assert.Equal(12.34m, segundo.PesosAplicados);

        Assert.Equal(junto, primero.PesosAplicados + segundo.PesosAplicados);
    }

    [Fact]
    public void Propiedad_DividirUnPago_ALaMismaCotizacion_NuncaCuestaMasQueElPagoUnico()
    {
        var azar = new Random(77);
        for (var i = 0; i < 3_000; i++)
        {
            var total = Math.Round((decimal)azar.Next(1, 500_000) / 100m, 2);
            var cot = Math.Round(1m + (decimal)azar.NextDouble() * 5_000m, azar.Next(0, 3) == 0 ? 4 : 2);
            var unico = CreditoDolaresCalculador.ImporteEnPesos(total, cot);

            decimal saldo = total, previos = 0m, pesos = 0m;
            var vueltas = 0;
            while (saldo > 0m && vueltas++ < 500)
            {
                // Pago de una fracción del costo de lo que falta (o el exacto), siempre exacto en pesos.
                var falta = CreditoDolaresCalculador.PesosDeLaCorrida(previos, saldo, cot);
                var entregado = azar.Next(0, 3) == 0 ? falta : Math.Max(0.01m, Math.Round(falta * (decimal)(0.1 + azar.NextDouble() * 0.8), 2));
                var r = CreditoDolaresCalculador.AcreditarPago(entregado, cot, saldo, previos);
                if (!r.Valido) { r = CreditoDolaresCalculador.AcreditarPago(falta, cot, saldo, previos); }

                Assert.True(r.Valido, $"total {total} cot {cot} saldo {saldo} previos {previos}");
                Assert.True(r.PesosAplicados > 0m);
                pesos += r.PesosAplicados;
                previos += r.UsdAcreditados;
                saldo -= r.UsdAcreditados;
            }

            Assert.Equal(0m, saldo);
            Assert.Equal(total, previos);
            Assert.Equal(unico, pesos); // ni más ni menos que el pago único
        }
    }

    [Fact]
    public void CotizacionesDistintas_CadaCorridaSeRedondeaPorSeparado_YLoHistoricoNoCambia()
    {
        var pagos = new List<PagoCuota>();

        // Primer pago a 1.000,005 (importe histórico: queda como está).
        var a = CreditoDolaresCalculador.AcreditarPago(5_000.03m, 1_000.005m, 10m,
            CreditoDolaresCalculador.UsdPreviosConMismoTipoCambio(pagos, 1_000.005m));
        pagos.Add(new PagoCuota { Estado = EstadoPagoCuota.Aplicado, TipoCambioCobro = 1_000.005m, ImporteUsdAcreditado = a.UsdAcreditados, ImporteTotal = a.PesosAplicados });
        var historico = a.PesosAplicados;

        // Segundo pago a otra cotización: no arrastra nada de la primera corrida.
        Assert.Equal(0m, CreditoDolaresCalculador.UsdPreviosConMismoTipoCambio(pagos, 1_100m));
        var b = CreditoDolaresCalculador.AcreditarPago(2_200m, 1_100m, 10m - a.UsdAcreditados, 0m);
        pagos.Add(new PagoCuota { Estado = EstadoPagoCuota.Aplicado, TipoCambioCobro = 1_100m, ImporteUsdAcreditado = b.UsdAcreditados, ImporteTotal = b.PesosAplicados });

        // Un tercero otra vez a la primera cotización continúa SU corrida (cuenta solo lo acreditado a ella).
        Assert.Equal(a.UsdAcreditados, CreditoDolaresCalculador.UsdPreviosConMismoTipoCambio(pagos, 1_000.005m));
        Assert.Equal(historico, pagos[0].ImporteTotal);

        // Un pago anulado no cuenta.
        pagos[0].Estado = EstadoPagoCuota.Anulado;
        Assert.Equal(0m, CreditoDolaresCalculador.UsdPreviosConMismoTipoCambio(pagos, 1_000.005m));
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
        ctx.CreditosEnDolaresAutorizados = true; // estas pruebas verifican los CHECK de la base, no la compuerta (ver CreditosDolaresCompuertaTests)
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
    public void Modelo_LaBaseRechazaCreditoEnDolaresSinCapitalOCotizacion_AunSaltandoseLaBarreraDeGuardado()
    {
        var (ctx, conn) = Contexto();
        using var _ = conn; using var __ = ctx;
        ctx.Creditos.Add(new Credito { ClienteId = 1, Numero = "CRE-2" });
        ctx.SaveChanges();

        // SQL directo: no pasa por CreditosDolaresSaveGuard, así que prueba el CHECK de la base por sí solo.
        Assert.ThrowsAny<Exception>(() => ctx.Database.ExecuteSqlRaw("UPDATE \"Creditos\" SET \"Modalidad\" = 1"));
        Assert.ThrowsAny<Exception>(() => ctx.Database.ExecuteSqlRaw("UPDATE \"Creditos\" SET \"MontoFinanciadoUsd\" = 5"));
        Assert.ThrowsAny<Exception>(() => ctx.Database.ExecuteSqlRaw(
            "UPDATE \"Creditos\" SET \"Modalidad\" = 1, \"MontoFinanciadoUsd\" = 0, \"TipoCambioOrigen\" = 1600"));
        ctx.Database.ExecuteSqlRaw(
            "UPDATE \"Creditos\" SET \"Modalidad\" = 1, \"MontoFinanciadoUsd\" = 500, \"TipoCambioOrigen\" = 1600");
    }

    [Fact]
    public void Modelo_LaBaseRechazaCuotaConUsdIncompletoOIncoherente_AunSaltandoseLaBarreraDeGuardado()
    {
        var (ctx, conn) = Contexto();
        using var _ = conn; using var __ = ctx;
        ctx.Creditos.Add(new Credito { ClienteId = 1, Numero = "CRE-5" });
        ctx.SaveChanges();
        ctx.Cuotas.Add(new Cuota { CreditoId = ctx.Creditos.Single().Id, NumeroCuota = 1, FechaVencimiento = DateTime.UtcNow });
        ctx.SaveChanges();

        // SQL directo: prueba el CHECK de la tabla por sí solo.
        Assert.ThrowsAny<Exception>(() => ctx.Database.ExecuteSqlRaw("UPDATE \"Cuotas\" SET \"MontoTotalUsd\" = 10"));
        Assert.ThrowsAny<Exception>(() => ctx.Database.ExecuteSqlRaw(
            "UPDATE \"Cuotas\" SET \"MontoCapitalUsd\" = 6, \"MontoInteresUsd\" = 3, \"MontoTotalUsd\" = 10, \"MontoPagadoUsd\" = 0")); // 6 + 3 ≠ 10
        Assert.ThrowsAny<Exception>(() => ctx.Database.ExecuteSqlRaw(
            "UPDATE \"Cuotas\" SET \"MontoCapitalUsd\" = 7, \"MontoInteresUsd\" = 3, \"MontoTotalUsd\" = 10, \"MontoPagadoUsd\" = 11")); // pagado > total
        ctx.Database.ExecuteSqlRaw(
            "UPDATE \"Cuotas\" SET \"MontoCapitalUsd\" = 7, \"MontoInteresUsd\" = 3, \"MontoTotalUsd\" = 10, \"MontoPagadoUsd\" = 0");
    }

    // ===== Precisión monetaria =====

    [Theory]
    [InlineData("0.01", "1")]
    [InlineData("0.01", "1.0001")]
    [InlineData("9999999.99", "1500.1234")]
    [InlineData("123456.78", "9999999.9999")]
    [InlineData("1", "0.9999")] // por debajo del mínimo: cotización inválida
    public void ImporteEnPesos_Y_Conversion_NoDesbordanNiPierdenPrecision(string usd, string cotizacion)
    {
        var u = decimal.Parse(usd, System.Globalization.CultureInfo.InvariantCulture);
        var c = decimal.Parse(cotizacion, System.Globalization.CultureInfo.InvariantCulture);

        if (c < DolarReglas.ValorMinimo)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => CreditoDolaresCalculador.ImporteEnPesos(u, c));
            return;
        }

        var pesos = CreditoDolaresCalculador.ImporteEnPesos(u, c);
        Assert.Equal(pesos, Math.Round(pesos, 2));                    // centavos exactos
        Assert.True(Math.Abs(pesos - u * c) <= 0.005m);                // un solo redondeo
        Assert.True(pesos < 9_999_999_999_999_999m);                   // cabe en decimal(18,2)

        var ida = CreditoDolaresCalculador.ConvertirFinanciadoAUsd(pesos, c);
        Assert.True(Math.Abs(ida * c - pesos) <= 0.005m * c / 1m + 0.005m); // ida y vuelta dentro de un centavo de dólar
    }

    [Fact]
    public void Propiedad_ElPlanEnUsd_SumaExactamenteLaDeudaParaCualquierMontoYCantidadDeCuotas()
    {
        var servicio = new FinancialCalculationService();
        var azar = new Random(31);
        for (var i = 0; i < 1_500; i++)
        {
            var ars = Math.Round((decimal)azar.Next(100, 2_000_000_000) / 100m, 2);
            var cot = Math.Round(100m + (decimal)azar.NextDouble() * 4_000m, azar.Next(0, 2) == 0 ? 2 : 4);
            var cuotas = azar.Next(1, 61);
            var recargo = Math.Round((decimal)azar.NextDouble() * 80m, 2);
            var financiadoUsd = CreditoDolaresCalculador.ConvertirFinanciadoAUsd(ars, cot);
            if (financiadoUsd <= 0m) continue;

            var plan = servicio.SimularPlanCredito(financiadoUsd, 0m, cuotas, recargo, 0m, new DateTime(2027, 1, 10));

            Assert.Equal(financiadoUsd, plan.Cuotas.Sum(c => c.Capital));
            Assert.Equal(plan.TotalAPagar, plan.Cuotas.Sum(c => c.Total));
            Assert.All(plan.Cuotas, c => { Assert.True(c.Capital >= 0m && c.Interes >= 0m); Assert.Equal(c.Total, c.Capital + c.Interes); });
        }
    }
}
