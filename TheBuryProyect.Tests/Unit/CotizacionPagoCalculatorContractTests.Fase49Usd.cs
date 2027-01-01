using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Services.Models;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Fase 4.9: presupuesto en USD en el simulador. Mismo motor en pesos de siempre; con el catálogo dolarizado manda el precio publicado en US$
/// (sus pesos son su equivalente a la cotización vigente) y cada opción trae su equivalente en US$. Sin caja en dólares o sin cotización vigente
/// no se calcula en dólares. En pesos solo se agrega el equivalente informativo.
/// </summary>
public sealed partial class CotizacionPagoCalculatorContractTests
{
    private sealed class CompuertaUsd(bool abierta) : IPermisosDolares
    {
        public string? MotivoSinCajaDolares() => abierta ? null : "cerrada por la prueba";
        public string? MotivoSinPactarDolares() => abierta ? null : "cerrada por la prueba";
    }

    private sealed class CotizacionUsd(decimal compra, int id) : ICotizacionDeudaProvider
    {
        public Task<CotizacionDeuda?> ObtenerAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<CotizacionDeuda?>(new CotizacionDeuda(compra, id, DateTime.UtcNow, EstadoCotizacionDolar.Vigente));
    }

    private static (CotizacionPagoCalculator Calculator, SqliteConnection Conexion) CalculadorUsd(
        decimal? usdPublicado, bool dolarizado = true, bool cajaAbierta = true, decimal cotizacion = 1_000m, decimal? precioPesos = null,
        bool laboratorio = true)
    {
        var conexion = new SqliteConnection("DataSource=:memory:");
        conexion.Open();
        var ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conexion).Options);
        ctx.Database.EnsureCreated();
        var config = ctx.ConfiguracionesMoneda.Single(c => c.Id == ConfiguracionMoneda.IdUnico);
        if (dolarizado)
        {
            config.Modo = ModoMonetario.Dolarizado;
            config.CompraAplicada = cotizacion;
        }
        ctx.CotizacionesDolar.Add(new DolarCotizacion
        {
            Id = 7, Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
            Compra = cotizacion, Venta = cotizacion + 40m, FechaDatoUtc = DateTime.UtcNow, RegistradaUtc = DateTime.UtcNow, UltimaVerificacionUtc = DateTime.UtcNow
        });
        ctx.SaveChanges();

        var precios = DefaultPrecios();
        var p = precios[1]!;
        precios[1] = new ProductoPrecioVentaResultado
        {
            ProductoId = p.ProductoId, Codigo = p.Codigo, Nombre = p.Nombre, PrecioVenta = precioPesos ?? p.PrecioVenta, FuentePrecio = p.FuentePrecio,
            StockActual = p.StockActual, PrecioUsdPublicado = usdPublicado
        };
        var cotizaciones = new CotizacionUsd(cotizacion, 7);
        var calculator = new CotizacionPagoCalculator(
            new FakeProductoService(precios),
            new FakeConfiguracionPagoGlobalQueryService(DefaultConfiguracion()),
            new FakeCreditoSimulacionVentaService(),
            new FakeProductoCreditoRestriccionService(),
            new FakeConfiguracionPagoService(),
            new FakeServicioVentaPrecioService(),
            new FakeProductoUnidadService(),
            ctx, new CotizacionPactoProvider(ctx, cotizaciones), new CompuertaUsd(cajaAbierta), new CriteriosDolaresDePrueba(laboratorio));
        return (calculator, conexion);
    }

    private static CotizacionSimulacionRequest RequestUsd(CodigoMoneda moneda) => new()
    {
        MonedaComercial = moneda,
        Productos = { new CotizacionProductoRequest { ProductoId = 1, Cantidad = 2 } }
    };

    [Fact]
    public async Task Usd_ConPrecioPublicado_CotizaPorEsePrecio_YSusPesosSonElEquivalente()
    {
        // Publicado US$ 95,50; a $ 1.000 son $ 95.500 (el precio en pesos del catálogo, $ 100.000, no manda).
        var (calculator, conexion) = CalculadorUsd(usdPublicado: 95.50m);
        using var _ = conexion;

        var r = await calculator.SimularAsync(RequestUsd(CodigoMoneda.USD));

        Assert.True(r.Exitoso, string.Join(" ", r.Errores));
        var linea = Assert.Single(r.Productos);
        Assert.Equal((95_500m, (decimal?)95.50m), (linea.PrecioUnitario, linea.PrecioUnitarioUsd));
        Assert.Equal(191_000m, r.TotalBase);
        Assert.Equal((CodigoMoneda.USD, true, (decimal?)1_000m, (int?)7), (r.Moneda!.Moneda, r.Moneda.Disponible, r.Moneda.Cotizacion, r.Moneda.CotizacionId));
        Assert.Equal(191m, r.Moneda.TotalBaseUsd);
        Assert.All(r.OpcionesPago.SelectMany(o => o.Planes), plan => Assert.Equal(PactoVentaUsd.TotalUsd(plan.Total, 1_000m), plan.TotalUsd));
    }

    [Fact]
    public async Task Usd_SinPrecioPublicado_ConvierteElPrecioEnPesos()
    {
        var (calculator, conexion) = CalculadorUsd(usdPublicado: null, cotizacion: 1_234.56m);
        using var _ = conexion;

        var r = await calculator.SimularAsync(RequestUsd(CodigoMoneda.USD));

        // US$ 81,00 al centavo (100.000 / 1.234,56 = 81,0005); sus pesos salen de ese US$: 81,00 x 1.234,56 = 99.999,36.
        var linea = Assert.Single(r.Productos);
        Assert.Equal((99_999.36m, (decimal?)81.00m), (linea.PrecioUnitario, linea.PrecioUnitarioUsd));
        Assert.Equal(199_998.72m, r.TotalBase);
        Assert.Equal(162.00m, r.Moneda!.TotalBaseUsd);
    }

    [Fact]
    public async Task Usd_SinPrecioPublicado_ElTotalEsLaSumaDeLosPreciosAlCentavo_NoDelPrecioEnPesos()
    {
        // Codex N2 (F2): $ 1.004 a $ 1.000 es US$ 1,00 por unidad; 100 unidades son US$ 100,00 = $ 100.000 (no $ 100.400), que es lo mismo
        // que da convertir con el precio cotizado y la misma cotización.
        var (calculator, conexion) = CalculadorUsd(usdPublicado: null, cotizacion: 1_000m, precioPesos: 1_004m);
        using var _ = conexion;

        var r = await calculator.SimularAsync(new CotizacionSimulacionRequest
        {
            MonedaComercial = CodigoMoneda.USD,
            Productos = { new CotizacionProductoRequest { ProductoId = 1, Cantidad = 100 } }
        });

        var linea = Assert.Single(r.Productos);
        Assert.Equal((1_000m, (decimal?)1.00m), (linea.PrecioUnitario, linea.PrecioUnitarioUsd));
        Assert.Equal(100_000m, r.TotalBase);
        Assert.Equal(100.00m, r.Moneda!.TotalBaseUsd);
    }

    [Fact]
    public async Task Usd_ConLaCajaEnDolaresCerrada_NoSeCalculaEnDolares()
    {
        var (calculator, conexion) = CalculadorUsd(usdPublicado: 95.50m, cajaAbierta: false);
        using var _ = conexion;

        var r = await calculator.SimularAsync(RequestUsd(CodigoMoneda.USD));

        Assert.False(r.Exitoso);
        Assert.Contains(r.Errores, e => e.Contains("dólares", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Usd_ConElPermiso_PeroConVp05Pendiente_NoSeCalculaEnDolares()
    {
        // Tanda de permisos de dólares (hallazgo de la revisión): fuera del laboratorio el criterio VP-05 cierra el presupuesto en dólares,
        // igual que la venta y la conversión; el permiso ventas.pactardolares solo no alcanza.
        var (calculator, conexion) = CalculadorUsd(usdPublicado: 95.50m, laboratorio: false);
        using var _ = conexion;

        var r = await calculator.SimularAsync(RequestUsd(CodigoMoneda.USD));

        Assert.False(r.Exitoso);
        Assert.Contains(r.Errores, e => e.Contains("No se puede calcular el presupuesto en dólares", StringComparison.Ordinal));
        Assert.False(r.Moneda?.Disponible ?? false);
        // B-9: no es algo que se arregle en Configuración → Dólar.
        Assert.Null(r.Falta);
    }

    private sealed class SinCotizacionVigente : ICotizacionPactoProvider
    {
        public Task<CotizacionPacto?> ObtenerVigenteAsync(CancellationToken cancellationToken = default) => Task.FromResult<CotizacionPacto?>(null);
    }

    // B-9: sin dólar de hoy el rechazo dice qué falta configurar (el controller lo traduce a «Configurar el dólar de hoy» según el permiso).
    [Fact]
    public async Task Usd_SinCotizacionVigente_NoSeCalcula_YDiceQueFaltaElDolarDeHoy()
    {
        var (_, conexion) = CalculadorUsd(usdPublicado: 95.50m);
        using var _ = conexion;
        using var ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conexion).Options);
        var calculator = new CotizacionPagoCalculator(
            new FakeProductoService(DefaultPrecios()),
            new FakeConfiguracionPagoGlobalQueryService(DefaultConfiguracion()),
            new FakeCreditoSimulacionVentaService(),
            new FakeProductoCreditoRestriccionService(),
            new FakeConfiguracionPagoService(),
            new FakeServicioVentaPrecioService(),
            new FakeProductoUnidadService(),
            ctx, new SinCotizacionVigente(), new CompuertaUsd(true), new CriteriosDolaresDePrueba(true));

        var r = await calculator.SimularAsync(RequestUsd(CodigoMoneda.USD));

        Assert.False(r.Exitoso);
        Assert.Contains("No se puede calcular el presupuesto en dólares: no hay una cotización del dólar vigente.", r.Errores);
        Assert.Equal(FaltaConfiguracion.CotizacionDolar, r.Falta);

        // En pesos no hay rechazo: falta solo el equivalente informativo.
        var enPesos = await calculator.SimularAsync(RequestUsd(CodigoMoneda.ARS));
        Assert.Null(enPesos.Falta);
    }

    [Fact]
    public async Task Usd_SinElServicioDeCriterios_FallaCerrado()
    {
        var (_, conexion) = CalculadorUsd(usdPublicado: 95.50m);
        using var _ = conexion;
        using var ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conexion).Options);
        var sinCriterios = new CotizacionPagoCalculator(
            new FakeProductoService(DefaultPrecios()),
            new FakeConfiguracionPagoGlobalQueryService(DefaultConfiguracion()),
            new FakeCreditoSimulacionVentaService(),
            new FakeProductoCreditoRestriccionService(),
            new FakeConfiguracionPagoService(),
            new FakeServicioVentaPrecioService(),
            new FakeProductoUnidadService(),
            ctx, new CotizacionPactoProvider(ctx, new CotizacionUsd(1_000m, 7)), new CompuertaUsd(true));

        var r = await sinCriterios.SimularAsync(RequestUsd(CodigoMoneda.USD));

        Assert.False(r.Exitoso);
        Assert.Contains(r.Errores, e => e.Contains("dólares", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Pesos_NoCambiaNingunImporte_YSoloAgregaElEquivalenteInformativo()
    {
        var (calculator, conexion) = CalculadorUsd(usdPublicado: 95.50m);
        using var _ = conexion;

        var r = await calculator.SimularAsync(RequestUsd(CodigoMoneda.ARS));

        var linea = Assert.Single(r.Productos);
        Assert.Equal((100_000m, (decimal?)null), (linea.PrecioUnitario, linea.PrecioUnitarioUsd));
        Assert.Equal(200_000m, r.TotalBase);
        Assert.Equal((CodigoMoneda.ARS, (decimal?)200m), (r.Moneda!.Moneda, r.Moneda.TotalBaseUsd));
    }
}
