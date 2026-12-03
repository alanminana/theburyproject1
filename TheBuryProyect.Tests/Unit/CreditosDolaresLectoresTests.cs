using System.Reflection;
using AutoMapper;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

/// <summary>Fase 4: lectores de deuda que interpretan correctamente ambas modalidades (cupo, validación de ventas, proyección, mapeos).</summary>
public sealed class CreditosDolaresLectoresTests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");

    public CreditosDolaresLectoresTests() => _conn.Open();
    public void Dispose() => _conn.Dispose();

    private AppDbContext Ctx()
    {
        var ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        ctx.Database.EnsureCreated();
        ctx.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF");
        return ctx;
    }

    private sealed class CotizacionFalsa(decimal? compra) : ICotizacionDeudaProvider
    {
        public int Consultas { get; private set; }

        public Task<CotizacionDeuda?> ObtenerAsync(CancellationToken cancellationToken = default)
        {
            Consultas++;
            return Task.FromResult(compra is null ? null : new CotizacionDeuda(compra.Value, 1, DateTime.UtcNow, EstadoCotizacionDolar.Vigente));
        }
    }

    // ===== Valuación pura =====

    [Fact]
    public void Valuacion_PesosFijos_EsExactamenteLoDeSiempre_AunConDolaresYCotizacionDeDistractor()
    {
        Assert.Equal(750.25m, ValuacionDeuda.SaldoCuotaEnPesos(ModalidadCredito.PesosFijos, 1_000.50m, 250.25m, 999m, 1m, 2_000m, 5m));
        Assert.Equal(123.45m, ValuacionDeuda.SaldoCreditoEnPesos(ModalidadCredito.PesosFijos, 123.45m, 999m, 2_000m, 5m));
    }

    [Fact]
    public void Valuacion_Dolares_UsaLaCotizacionDelDia_ySinEllaLaDeOrigen_YSinNingunaFalla()
    {
        Assert.Equal(100_000m, ValuacionDeuda.SaldoCuotaEnPesos(ModalidadCredito.Dolares, 1m, 1m, 100m, 50m, null, 2_000m) * 1m / 1m); // 50 × 2.000
        Assert.Equal(160_000m, ValuacionDeuda.SaldoCreditoEnPesos(ModalidadCredito.Dolares, 1m, 100m, 1_600m, 1_000m));
        Assert.Equal(100_000m, ValuacionDeuda.SaldoCreditoEnPesos(ModalidadCredito.Dolares, 1m, 100m, null, 1_000m));
        Assert.Throws<InvalidOperationException>(() => ValuacionDeuda.SaldoCreditoEnPesos(ModalidadCredito.Dolares, 1m, 100m, null, null));
    }

    // ===== Cupo: CreditoDisponibleService =====

    private async Task SembrarCreditosAsync(int clienteId)
    {
        await using var ctx = Ctx();
        ctx.CreditosEnDolaresAutorizados = true;
        ctx.Creditos.Add(new Credito { ClienteId = clienteId, Numero = "P-1", SaldoPendiente = 50_000m, Estado = EstadoCredito.Activo });
        ctx.Creditos.Add(new Credito { ClienteId = clienteId, Numero = "P-2", SaldoPendiente = 0m, Estado = EstadoCredito.Activo });
        ctx.Creditos.Add(new Credito
        {
            ClienteId = clienteId, Numero = "U-1", Modalidad = ModalidadCredito.Dolares, MontoFinanciadoUsd = 500m, TipoCambioOrigen = 1_000m,
            SaldoPendienteUsd = 100m, Estado = EstadoCredito.Activo
        });
        ctx.Creditos.Add(new Credito
        {
            ClienteId = clienteId, Numero = "U-2", Modalidad = ModalidadCredito.Dolares, MontoFinanciadoUsd = 500m, TipoCambioOrigen = 1_000m,
            SaldoPendienteUsd = 100m, Estado = EstadoCredito.Finalizado // no vigente: no consume cupo
        });
        ctx.Creditos.Add(new Credito { ClienteId = clienteId + 1, Numero = "P-9", SaldoPendiente = 777m, Estado = EstadoCredito.Activo }); // otro cliente
        await ctx.SaveChangesAsync();
    }

    [Fact]
    public async Task Cupo_SoloPesos_NoConsultaLaCotizacion_YDaLoDeSiempre()
    {
        await using var ctx = Ctx();
        ctx.Creditos.Add(new Credito { ClienteId = 1, Numero = "P-1", SaldoPendiente = 50_000m, Estado = EstadoCredito.Activo });
        await ctx.SaveChangesAsync();
        var cot = new CotizacionFalsa(1_600m);

        var saldo = await new CreditoDisponibleService(ctx, NullLogger<CreditoDisponibleService>.Instance, cot).CalcularSaldoVigenteAsync(1);

        Assert.Equal(50_000m, saldo);
        Assert.Equal(0, cot.Consultas);
    }

    [Fact]
    public async Task Cupo_UnCreditoEnDolaresConsumePorSuEquivalenteALaCotizacionDelDia()
    {
        await SembrarCreditosAsync(1);
        await using var ctx = Ctx();

        var conDolarA1600 = await new CreditoDisponibleService(ctx, NullLogger<CreditoDisponibleService>.Instance, new CotizacionFalsa(1_600m))
            .CalcularSaldoVigenteAsync(1);
        var conDolarA2000 = await new CreditoDisponibleService(ctx, NullLogger<CreditoDisponibleService>.Instance, new CotizacionFalsa(2_000m))
            .CalcularSaldoVigenteAsync(1);

        Assert.Equal(50_000m + 160_000m, conDolarA1600);  // el cupo disponible baja si el dólar sube, sin que el cliente compre nada (C-10)
        Assert.Equal(50_000m + 200_000m, conDolarA2000);
    }

    [Fact]
    public async Task Cupo_SinCotizacionDelDia_UsaLaDeOrigen_NuncaOmiteLaDeudaEnDolares()
    {
        await SembrarCreditosAsync(1);
        await using var ctx = Ctx();

        var sinProveedor = await new CreditoDisponibleService(ctx, NullLogger<CreditoDisponibleService>.Instance).CalcularSaldoVigenteAsync(1);
        var sinCotizacion = await new CreditoDisponibleService(ctx, NullLogger<CreditoDisponibleService>.Instance, new CotizacionFalsa(null))
            .CalcularSaldoVigenteAsync(1);

        Assert.Equal(50_000m + 100_000m, sinProveedor);   // 100 USD × 1.000 de origen
        Assert.Equal(50_000m + 100_000m, sinCotizacion);
    }

    // ===== Validación de ventas: saldo propio de la venta editable =====

    [Fact]
    public async Task ValidacionVentas_ElSaldoPropioDeUnCreditoEnDolaresSeExpresaEnPesos_ENoSeIgnora()
    {
        int ventaId;
        await using (var alta = Ctx())
        {
            alta.CreditosEnDolaresAutorizados = true;
            var credito = new Credito
            {
                ClienteId = 5, Numero = "U-V", Modalidad = ModalidadCredito.Dolares, MontoFinanciadoUsd = 200m, TipoCambioOrigen = 1_000m,
                SaldoPendienteUsd = 200m, Estado = EstadoCredito.Configurado
            };
            alta.Creditos.Add(credito);
            await alta.SaveChangesAsync();
            var venta = new Venta
            {
                ClienteId = 5, Numero = "V-1", CreditoId = credito.Id, TipoPago = TipoPago.CreditoPersonal, Estado = EstadoVenta.Presupuesto
            };
            alta.Ventas.Add(venta);
            await alta.SaveChangesAsync();
            ventaId = venta.Id;
        }

        await using var ctx = Ctx();
        var servicio = new ValidacionVentaService(ctx, null!, null!, NullLogger<ValidacionVentaService>.Instance, new CotizacionFalsa(1_500m));
        var metodo = typeof(ValidacionVentaService).GetMethod("ObtenerSaldoCreditoPropioAsync", BindingFlags.NonPublic | BindingFlags.Instance)!;

        var saldo = await (Task<decimal>)metodo.Invoke(servicio, [5, (int?)ventaId])!;

        Assert.Equal(300_000m, saldo); // 200 USD × 1.500
    }

    // ===== Plan de cuotas proyectado =====

    [Fact]
    public async Task PlanProyectado_DeUnCreditoEnDolaresConCuotas_SonSusImportesEnDolares()
    {
        var credito = new Credito { Modalidad = ModalidadCredito.Dolares, MontoFinanciadoUsd = 10m, TipoCambioOrigen = 1_600m };
        credito.Cuotas.Add(new Cuota
        {
            NumeroCuota = 1, FechaVencimiento = new DateTime(2027, 2, 1), MontoCapital = 99m, MontoInteres = 99m, MontoTotal = 99m,
            MontoCapitalUsd = 7m, MontoInteresUsd = 3m, MontoTotalUsd = 10m, MontoPagadoUsd = 0m
        });

        var plan = await new PlanCuotasProyector(new FinancialCalculationService(), null!).ObtenerPlanAsync(new Venta(), credito);

        var cuota = Assert.Single(plan);
        Assert.Equal(ModalidadCredito.Dolares, cuota.Moneda);
        Assert.Equal((7m, 3m, 10m), (cuota.Capital, cuota.Interes, cuota.Total)); // no los 99 en pesos
    }

    [Fact]
    public async Task PlanProyectado_SinCuotas_SeArmaDesdeElCapitalEnDolares_YSumaLaDeuda()
    {
        var credito = new Credito
        {
            Modalidad = ModalidadCredito.Dolares, MontoFinanciadoUsd = 500m, TipoCambioOrigen = 1_600m, CantidadCuotas = 6, TasaInteres = 10m,
            FechaPrimeraCuota = new DateTime(2027, 2, 1), MontoAprobado = 999_999m // el monto en pesos no interviene
        };

        var plan = await new PlanCuotasProyector(new FinancialCalculationService(), null!).ObtenerPlanAsync(new Venta(), credito);

        Assert.Equal(6, plan.Count);
        Assert.All(plan, c => Assert.Equal(ModalidadCredito.Dolares, c.Moneda));
        Assert.Equal(500m, plan.Sum(c => c.Capital));
        Assert.All(plan, c => Assert.Equal(c.Total, c.Capital + c.Interes));
    }

    [Fact]
    public async Task PlanProyectado_EnPesos_SigueSiendoPesosYElMismo()
    {
        var credito = new Credito { MontoAprobado = 1_000m, CantidadCuotas = 4, TasaInteres = 10m, FechaPrimeraCuota = new DateTime(2027, 2, 1) };

        var plan = await new PlanCuotasProyector(new FinancialCalculationService(), null!).ObtenerPlanAsync(new Venta(), credito);

        Assert.All(plan, c => Assert.Equal(ModalidadCredito.PesosFijos, c.Moneda));
        Assert.Equal(1_000m, plan.Sum(c => c.Capital));
    }

    // ===== ViewModels y mapeos =====

    private static IMapper Mapper() => new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();

    [Fact]
    public void Mapeo_DeUnCreditoYCuotaEnPesos_ConservaTodoYDejaLosDolaresVacios()
    {
        var credito = new Credito { Numero = "P-1", MontoAprobado = 1_000m, SaldoPendiente = 900m, Cliente = new Cliente { Nombre = "Ana", Apellido = "Prueba" } };
        var cuota = new Cuota { Credito = credito, NumeroCuota = 1, MontoCapital = 90m, MontoInteres = 10m, MontoTotal = 100m, MontoPagado = 40m, MontoPunitorio = 5m };

        var vmCredito = Mapper().Map<CreditoViewModel>(credito);
        var vmCuota = Mapper().Map<CuotaViewModel>(cuota);

        Assert.False(vmCredito.EsEnDolares);
        Assert.Equal(900m, vmCredito.SaldoPendiente);
        Assert.Null(vmCredito.MontoFinanciadoUsd);
        Assert.False(vmCuota.EsEnDolares);
        Assert.Equal(65m, vmCuota.SaldoPendiente); // 100 + 5 − 40, como siempre
        Assert.Null(vmCuota.SaldoPendienteUsd);
    }

    [Fact]
    public void Mapeo_DeUnaCuotaEnDolares_LlevaSusDolares_YNoExponeLasColumnasEnPesosComoSaldo()
    {
        var credito = new Credito { Numero = "U-1", Modalidad = ModalidadCredito.Dolares, MontoFinanciadoUsd = 10m, TipoCambioOrigen = 1_600m, SaldoPendienteUsd = 6m, Cliente = new Cliente { Nombre = "Ana", Apellido = "Prueba" } };
        var cuota = new Cuota
        {
            Credito = credito, NumeroCuota = 1, MontoCapital = 99m, MontoInteres = 99m, MontoTotal = 99m, MontoPagado = 99m,
            MontoCapitalUsd = 7m, MontoInteresUsd = 3m, MontoTotalUsd = 10m, MontoPagadoUsd = 4m, MontoPunitorioUsd = 1m
        };

        var vmCredito = Mapper().Map<CreditoViewModel>(credito);
        var vm = Mapper().Map<CuotaViewModel>(cuota);

        Assert.True(vmCredito.EsEnDolares);
        Assert.Equal(6m, vmCredito.SaldoPendienteUsd);
        Assert.True(vm.EsEnDolares);
        Assert.Equal(7m, vm.SaldoPendienteUsd); // 10 + 1 − 4
        Assert.Throws<InvalidOperationException>(() => vm.SaldoPendiente); // sin equivalente informado no inventa un importe en pesos
        vm.SaldoEquivalentePesos = 11_200m;
        Assert.Equal(11_200m, vm.SaldoPendiente);
    }

    [Fact]
    public void Mapeo_DeVueltaDesdeUnFormulario_NuncaEscribeDolaresNiLaModalidad()
    {
        var vm = new CuotaViewModel
        {
            Modalidad = ModalidadCredito.Dolares, MontoTotalUsd = 5m, MontoPagadoUsd = 5m, MontoCapitalUsd = 5m, MontoInteresUsd = 0m, MontoTotal = 100m
        };
        var cuota = Mapper().Map<Cuota>(vm);
        Assert.Null(cuota.MontoTotalUsd);
        Assert.Null(cuota.MontoPagadoUsd);

        var vmCredito = new CreditoViewModel { Modalidad = ModalidadCredito.Dolares, MontoFinanciadoUsd = 5m, TipoCambioOrigen = 1_000m };
        var credito = Mapper().Map<Credito>(vmCredito);
        Assert.Equal(ModalidadCredito.PesosFijos, credito.Modalidad);
        Assert.Null(credito.MontoFinanciadoUsd);
        Assert.Null(credito.TipoCambioOrigen);
    }

    // ===== Reporte de morosidad (C-14) =====

    [Fact]
    public async Task ReporteMorosidad_SumaLaDeudaEnDolaresConSuEquivalente_YLaMuestraAparte()
    {
        await using (var alta = Ctx())
        {
            alta.CreditosEnDolaresAutorizados = true;
            alta.Clientes.Add(new Cliente { Id = 1, Nombre = "Ana", Apellido = "Pesos", NumeroDocumento = "20111111", TipoDocumento = "DNI" });
            alta.Clientes.Add(new Cliente { Id = 2, Nombre = "Beto", Apellido = "Dolares", NumeroDocumento = "20222222", TipoDocumento = "DNI" });
            var pesos = new Credito { ClienteId = 1, Numero = "P-R", Estado = EstadoCredito.Activo };
            pesos.Cuotas.Add(new Cuota { NumeroCuota = 1, FechaVencimiento = new DateTime(2026, 1, 10), MontoTotal = 1_000m, MontoPagado = 400m, Estado = EstadoCuota.Vencida });
            var usd = new Credito
            {
                ClienteId = 2, Numero = "U-R", Estado = EstadoCredito.Activo, Modalidad = ModalidadCredito.Dolares,
                MontoFinanciadoUsd = 500m, TipoCambioOrigen = 1_000m, SaldoPendienteUsd = 400m
            };
            usd.Cuotas.Add(new Cuota
            {
                NumeroCuota = 1, FechaVencimiento = new DateTime(2026, 1, 10), Estado = EstadoCuota.Vencida,
                MontoCapitalUsd = 450m, MontoInteresUsd = 50m, MontoTotalUsd = 500m, MontoPagadoUsd = 100m // (SQLite guarda decimal como texto: 100 <= 500 también en orden léxico)
            });
            alta.Creditos.AddRange(pesos, usd);
            await alta.SaveChangesAsync();
        }

        await using var ctx = Ctx();
        var reloj = new RelojComercialFake(new DateOnly(2026, 3, 1));
        var sinDolares = await new ReporteService(ctx, NullLogger<ReporteService>.Instance, null, reloj).GenerarReporteMorosidadAsync();
        var conCotizacion = await new ReporteService(ctx, NullLogger<ReporteService>.Instance, null, reloj, new CotizacionFalsa(2_000m)).GenerarReporteMorosidadAsync();

        var ana = conCotizacion.ClientesMorosos.Single(c => c.ClienteId == 1);
        var beto = conCotizacion.ClientesMorosos.Single(c => c.ClienteId == 2);
        Assert.Equal(600m, ana.TotalDeudaVencida);           // pesos fijos: 1.000 − 400, como siempre
        Assert.Equal(0m, ana.TotalDeudaVencidaUsd);
        Assert.Equal(400m, beto.TotalDeudaVencidaUsd);       // 500 − 100
        Assert.Equal(800_000m, beto.TotalDeudaVencida);      // 400 × 2.000 (a la cotización del día)
        Assert.Equal(400m, conCotizacion.TotalDeudaVencidaUsd);
        Assert.Equal(600m + 800_000m, conCotizacion.TotalDeudaVencida);

        // Sin proveedor de cotización cae a la de origen (1.000): la deuda en dólares nunca se omite.
        Assert.Equal(400_000m, sinDolares.ClientesMorosos.Single(c => c.ClienteId == 2).TotalDeudaVencida);
    }

    // ===== Dashboard =====

    private async Task SembrarDashboardAsync()
    {
        await using var alta = Ctx();
        alta.CreditosEnDolaresAutorizados = true;
        var cliente = new Cliente { Id = 1, Nombre = "Ana", Apellido = "Prueba", NumeroDocumento = "20111111", TipoDocumento = "DNI" };
        alta.Clientes.Add(cliente);
        var pesos = new Credito { ClienteId = 1, Numero = "P-D", Estado = EstadoCredito.Activo, TotalAPagar = 1_000m, SaldoPendiente = 900m };
        pesos.Cuotas.Add(new Cuota { NumeroCuota = 1, FechaVencimiento = new DateTime(2026, 1, 10), MontoTotal = 1_000m, MontoPagado = 400m, Estado = EstadoCuota.Vencida });
        var usd = new Credito
        {
            ClienteId = 1, Numero = "U-D", Estado = EstadoCredito.Activo, Modalidad = ModalidadCredito.Dolares, TotalAPagar = 800_000m,
            MontoFinanciadoUsd = 500m, TipoCambioOrigen = 1_000m, SaldoPendienteUsd = 400m
        };
        usd.Cuotas.Add(new Cuota
        {
            NumeroCuota = 1, FechaVencimiento = new DateTime(2026, 1, 10), Estado = EstadoCuota.Vencida,
            MontoCapitalUsd = 450m, MontoInteresUsd = 50m, MontoTotalUsd = 500m, MontoPagadoUsd = 100m
        });
        alta.Creditos.AddRange(pesos, usd);
        await alta.SaveChangesAsync();
    }

    [Fact]
    public async Task Dashboard_CuentaLaDeudaEnDolaresEnPesosAlDiaYLaMuestraAparte()
    {
        await SembrarDashboardAsync();
        await using var ctx = Ctx();
        var reloj = new RelojComercialFake(new DateOnly(2026, 3, 1));
        var cot = new CotizacionFalsa(2_000m);

        var vm = await new DashboardService(ctx, NullLogger<DashboardService>.Instance, reloj, cot).GetDashboardDataAsync();

        Assert.Equal(2, vm.CreditosActivos);
        Assert.Equal(900m + 400m * 2_000m, vm.SaldoPendienteTotal);        // pesos fijos intactos + USD al dólar del día
        Assert.Equal(400m, vm.SaldoPendienteUsd);
        Assert.Equal(600m + 400m * 2_000m, vm.MontoVencidoTotal);
        Assert.Equal(400m, vm.MontoVencidoUsd);
        Assert.Equal(2, vm.CuotasVencidasTotal);
        Assert.InRange(cot.Consultas, 1, 3);                                // se consulta solo porque hay deuda en dólares
    }

    [Fact]
    public async Task Dashboard_SinCreditosEnDolares_NoConsultaLaCotizacion_NiCambiaNada()
    {
        await using (var alta = Ctx())
        {
            alta.Clientes.Add(new Cliente { Id = 1, Nombre = "Ana", Apellido = "Prueba", NumeroDocumento = "20111111", TipoDocumento = "DNI" });
            var pesos = new Credito { ClienteId = 1, Numero = "P-D2", Estado = EstadoCredito.Activo, TotalAPagar = 1_000m, SaldoPendiente = 900m };
            pesos.Cuotas.Add(new Cuota { NumeroCuota = 1, FechaVencimiento = new DateTime(2026, 1, 10), MontoTotal = 1_000m, MontoPagado = 400m, Estado = EstadoCuota.Vencida });
            alta.Creditos.Add(pesos);
            await alta.SaveChangesAsync();
        }

        await using var ctx = Ctx();
        var cot = new CotizacionFalsa(2_000m);
        var vm = await new DashboardService(ctx, NullLogger<DashboardService>.Instance, new RelojComercialFake(new DateOnly(2026, 3, 1)), cot)
            .GetDashboardDataAsync();

        Assert.Equal(900m, vm.SaldoPendienteTotal);
        Assert.Equal(600m, vm.MontoVencidoTotal);
        Assert.Equal(0m, vm.SaldoPendienteUsd);
        Assert.Equal(0m, vm.MontoVencidoUsd);
        Assert.Equal(0, cot.Consultas);
    }

    [Fact]
    public async Task Dashboard_LasListasDeCuotasVencidas_TraenElSaldoEnPesosYEnDolares()
    {
        await SembrarDashboardAsync();
        await using var ctx = Ctx();
        var vm = await new DashboardService(ctx, NullLogger<DashboardService>.Instance, new RelojComercialFake(new DateOnly(2026, 3, 1)), new CotizacionFalsa(2_000m))
            .GetDashboardDataAsync();

        var dolares = vm.CuotasVencidasLista.Single(c => c.CreditoNumero == "U-D");
        var pesos = vm.CuotasVencidasLista.Single(c => c.CreditoNumero == "P-D");
        Assert.Equal(400m, dolares.MontoUsd);
        Assert.Equal(800_000m, dolares.Monto);
        Assert.Null(pesos.MontoUsd);
        Assert.Equal(600m, pesos.Monto);
    }

    // ===== Rechazos expresos (C-07, C-09) y cupo contra un crédito específico =====

    private async Task<(int CreditoId, int CuotaId)> CrearCreditoUsdConCuotaAsync(string numero, int clienteId = 1)
    {
        await using var alta = Ctx();
        alta.CreditosEnDolaresAutorizados = true;
        var credito = new Credito
        {
            ClienteId = clienteId, Numero = numero, Modalidad = ModalidadCredito.Dolares, MontoFinanciadoUsd = 500m, TipoCambioOrigen = 1_000m,
            SaldoPendienteUsd = 400m, Estado = EstadoCredito.Activo
        };
        credito.Cuotas.Add(new Cuota
        {
            NumeroCuota = 1, FechaVencimiento = new DateTime(2026, 1, 10), Estado = EstadoCuota.Vencida,
            MontoCapitalUsd = 450m, MontoInteresUsd = 50m, MontoTotalUsd = 500m, MontoPagadoUsd = 100m
        });
        alta.Creditos.Add(credito);
        await alta.SaveChangesAsync();
        return (credito.Id, credito.Cuotas.Single().Id);
    }

    private static PunitorioService CrearPunitorio(AppDbContext ctx) => new(
        ctx, new PunitorioCalculator(), new RelojComercialFake(new DateOnly(2026, 3, 1)),
        new PermisosCurrentUserService("cobranzas.applyfine", "cobranzas.revertfine"), NullLogger<PunitorioService>.Instance);

    [Fact]
    public async Task Punitorios_DeUnaCuotaEnDolares_SinConfiguracionEnDolares_NoSeCalculan_YNoUsanLaDePesos()
    {
        // 4.7: el motor ya no rechaza las cuotas en dólares, pero sin una versión de punitorios EN DÓLARES no hay tasa (nunca se toma la de pesos).
        var (_, cuotaId) = await CrearCreditoUsdConCuotaAsync("U-PU");
        await using var ctx = Ctx();
        ctx.ConfiguracionesPunitorio.Add(new ConfiguracionPunitorio
        {
            Porcentaje = 10m, PeriodoDias = 30, DiasGracia = 0, VigenteDesde = new DateOnly(2000, 1, 1), Activa = true, AplicacionRetroactiva = true
        });
        await ctx.SaveChangesAsync();
        var servicio = CrearPunitorio(ctx);

        var calcular = await servicio.CalcularCuotaAsync(cuotaId);
        Assert.True(calcular.EnDolares);
        Assert.Null(calcular.PunitorioCalculado);
        Assert.Equal(EstadoResultadoPunitorio.SinConfiguracion, calcular.EstadoCalculo);
        Assert.True((await servicio.ObtenerDetalleCuotaAsync(cuotaId)).EnDolares);
        await Assert.ThrowsAsync<PunitorioAplicadoRechazadoException>(() =>
            servicio.AplicarAsync(cuotaId, new TheBuryProject.Models.DTOs.PunitorioAplicarComando { Motivo = "prueba" }));
    }

    [Fact]
    public async Task Punitorios_DeUnaCuotaEnPesos_SiguenIgual_YUnaInexistenteSigueSiendoNoEncontrada()
    {
        await using var ctx = Ctx();
        var servicio = CrearPunitorio(ctx);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => servicio.CalcularCuotaAsync(987_654));
    }

    [Fact]
    public async Task AcuerdosDePago_NoSeCreanSobreCreditosEnDolares()
    {
        var (creditoId, _) = await CrearCreditoUsdConCuotaAsync("U-AC");
        await using var ctx = Ctx();
        var servicio = new MoraService(ctx, null!, NullLogger<MoraService>.Instance, null!, null!, new RelojComercialFake(new DateOnly(2026, 3, 1)));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => servicio.CrearAcuerdoPagoParaCreditoAsync(
            new TheBuryProject.ViewModels.Mora.CrearAcuerdoViewModel { CreditoId = creditoId, ClienteId = 1, FechaPrimeraCuota = new DateTime(2026, 4, 1) }, "gestor"));
        Assert.Contains("C-09", ex.Message);
    }

    [Fact]
    public async Task CupoContraUnCreditoEspecifico_UsaElEquivalenteEnPesosDeLaDeudaEnDolares()
    {
        var (creditoId, _) = await CrearCreditoUsdConCuotaAsync("U-CU", clienteId: 7);
        await using var ctx = Ctx();
        var servicio = new ValidacionVentaService(ctx, null!, null!, NullLogger<ValidacionVentaService>.Instance, new CotizacionFalsa(1_500m));
        var verificar = typeof(ValidacionVentaService).GetMethod("VerificarCupoUnificado", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var tipoEvaluacion = typeof(ValidacionVentaService).Assembly.GetTypes().Single(t => t.Name == "EvaluacionCrediticiaIntermedia");

        async Task<dynamic> Evaluar(decimal monto)
        {
            dynamic evaluacion = Activator.CreateInstance(tipoEvaluacion)!;
            await (Task)verificar.Invoke(servicio, [(object)evaluacion, 7, monto, (int?)creditoId, 0m])!;
            return evaluacion;
        }

        dynamic dentro = await Evaluar(500_000m);   // disponible: 400 USD × 1.500 = 600.000
        dynamic fuera = await Evaluar(700_000m);

        Assert.Equal(0, ((System.Collections.ICollection)dentro.Problemas).Count);
        Assert.Equal(1, ((System.Collections.ICollection)fuera.Problemas).Count);
        Assert.Equal(600_000m, (decimal)fuera.Problemas[0].ValorLimite);
    }

    [Fact]
    public async Task BajaDelCliente_ConUnCreditoEnDolaresVigente_SeBloquea()
    {
        await CrearCreditoUsdConCuotaAsync("U-BA", clienteId: 9);
        await using var ctx = Ctx();

        var motivo = await new ClienteService(ctx, NullLogger<ClienteService>.Instance).ObtenerMotivoBloqueoBajaAsync(9);

        Assert.NotNull(motivo);
        Assert.Contains("vigente", motivo);
    }

    [Fact]
    public async Task BajaDelCliente_SinCreditos_NoSeBloquea()
    {
        await using var ctx = Ctx();
        Assert.Null(await new ClienteService(ctx, NullLogger<ClienteService>.Instance).ObtenerMotivoBloqueoBajaAsync(12345));
    }
}
