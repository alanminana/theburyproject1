using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.Tests.Unit;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// axe landmark-unique con las tablas POBLADAS: las siete vistas de Reportes se dibujan completas (layout incluido) con datos
/// sintéticos, porque la duplicación solo aparece cuando la tabla y su región de scroll existen. En la ronda de CI, Ventas,
/// Morosidad, Movimientos y Diferencias de cambio se recorrieron vacías. Los datos salen de un IReporteService de prueba y
/// del servicio de filas fijas de DEF-15; no se toca ninguna base real ni se habilitan dólares fuera del proceso de prueba.
/// Con BURY_A11Y_HTML_OUT=&lt;carpeta&gt; deja el HTML de cada página para pasarlo por axe en un navegador.
/// </summary>
[Collection("HttpIntegration.4")]
public class ReportesLandmarksPobladosHttpTests : IClassFixture<ReportesLandmarksPobladosHttpTests.FabricaReportesPoblados>, IAsyncLifetime
{
    private const string Marca = "A11Y-SINTETICO";
    private readonly FabricaReportesPoblados _factory;

    public ReportesLandmarksPobladosHttpTests(FabricaReportesPoblados factory) => _factory = factory;

    public async Task InitializeAsync() => await _factory.SeedTestUserAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    public sealed class FabricaReportesPoblados : CustomWebApplicationFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(s =>
            {
                s.AddSingleton<IReporteService>(new ReportesPoblados());
                s.AddSingleton<IInstalacionDolares>(new InstalacionDolaresDePrueba(laboratorio: true));
                s.AddSingleton<IDiferenciasCambioService>(new DiferenciasCambioHttpTests.DiferenciasCambioFijas());
            });
        }
    }

    public static TheoryData<string, string, string[]> Paginas => new()
    {
        { "Margenes", "GET /Reporte/Margenes", ["Tabla de productos"] },
        { "Iva", "GET /Reporte/Iva?FechaDesde=2026-12-01&FechaHasta=2026-12-15", ["Tabla de compras por alícuota", "Tabla de ventas por alícuota", "Tabla de notas de crédito fiscales por alícuota"] },
        { "ComisionesVendedores", "GET /Reporte/ComisionesVendedores?FechaDesde=2026-12-01&FechaHasta=2026-12-15", ["Tabla de resumen por vendedor"] },
        { "Morosidad", "GET /Reporte/Morosidad", ["Tabla de clientes en mora"] },
        { "MovimientosValorizados", "POST /Reporte/MovimientosValorizados", ["Tabla de detalle de movimientos"] },
        { "Ventas", "POST /Reporte/Ventas", ["Tabla de ventas del período"] },
        { "DiferenciasCambio", "GET /Reporte/DiferenciasCambio", ["Tabla de detalle por cobro"] },
    };

    [Theory]
    [MemberData(nameof(Paginas))]
    public async Task Reporte_ConTablaPoblada_NoRepiteNombresDeLandmark(string nombre, string pedido, string[] regiones)
    {
        var html = await DibujarAsync(pedido);
        // Antes de las aserciones: el HTML queda como evidencia aunque la prueba falle.
        var salida = Environment.GetEnvironmentVariable("BURY_A11Y_HTML_OUT");
        if (!string.IsNullOrWhiteSpace(salida))
        {
            Directory.CreateDirectory(salida);
            await File.WriteAllTextAsync(Path.Combine(salida, $"{nombre}.html"), html);
        }

        // La tabla está poblada: hay filas de datos sintéticos dentro de cada región de scroll.
        Assert.True(Regex.Matches(html, @"<tbody[^>]*>\s*<tr", RegexOptions.IgnoreCase).Count >= regiones.Length, $"{nombre}: menos tablas pobladas que regiones");
        Assert.Contains(nombre switch { "DiferenciasCambio" => "CRE-USD-0001", "Iva" => "176.250", _ => Marca }, WebUtility.HtmlDecode(html));
        foreach (var region in regiones)
            Assert.Matches(new Regex($@"<div\b(?=[^>]*\brole=""region"")(?=[^>]*\baria-label=""{Regex.Escape(WebUtility.HtmlEncode(region))}""|[^>]*\baria-label=""{Regex.Escape(region)}"")[^>]*>"), html);
        Assert.Empty(LandmarksNombreUnicoContractTests.NombresRepetidos(html));
    }

    private async Task<string> DibujarAsync(string pedido)
    {
        var client = _factory.CreateAuthenticatedClient();
        var (metodo, url) = (pedido[..pedido.IndexOf(' ')], pedido[(pedido.IndexOf(' ') + 1)..]);
        HttpResponseMessage resp;
        if (metodo == "GET")
        {
            resp = await client.GetAsync(url);
        }
        else
        {
            var token = Regex.Match(await client.GetStringAsync(url), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
            Assert.True(token.Success, "Sin token antiforgery en " + url);
            resp = await client.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value),
                ["FechaDesde"] = "2026-12-01",
                ["FechaHasta"] = "2026-12-15",
            }));
        }
        var html = await resp.Content.ReadAsStringAsync();
        Assert.True(resp.StatusCode == HttpStatusCode.OK, $"{pedido}: {(int)resp.StatusCode} {resp.Headers.Location}");
        return html;
    }

    /// <summary>Reportes con dos filas sintéticas por tabla. Lo que no dibuja una de las siete vistas no se usa.</summary>
    private sealed class ReportesPoblados : IReporteService
    {
        private static readonly DateTime Fecha = new(2026, 12, 10, 15, 0, 0, DateTimeKind.Utc);

        public Task<ReporteVentasResultadoViewModel> GenerarReporteVentasAsync(ReporteVentasFiltroViewModel filtro) => Task.FromResult(new ReporteVentasResultadoViewModel
        {
            Ventas =
            [
                new() { Id = 1, NumeroVenta = $"VTA-{Marca}-1", FechaVenta = Fecha, ClienteNombre = "Cliente sintético", VendedorNombre = "Vendedor sintético", TipoPago = TipoPago.Efectivo, Subtotal = 100_000m, IVA = 21_000m, Total = 121_000m, IngresoNeto = 100_000m, Costo = 60_000m, Ganancia = 40_000m, MargenPorcentaje = 40m, CantidadProductos = 1 },
                new() { Id = 2, NumeroVenta = $"VTA-{Marca}-2", FechaVenta = Fecha, ClienteNombre = "Cliente sintético 2", VendedorNombre = "Vendedor sintético", TipoPago = TipoPago.Transferencia, Subtotal = 50_000m, IVA = 10_500m, Total = 60_500m, IngresoNeto = 50_000m, Costo = 30_000m, Ganancia = 20_000m, MargenPorcentaje = 40m, CantidadProductos = 1 },
            ],
            TotalVentas = 181_500m, CantidadVentas = 2, TotalIngresoNeto = 150_000m, TotalCosto = 90_000m, TotalGanancia = 60_000m, MargenPromedio = 40m,
            VentasPorTipoPago = new() { ["Efectivo"] = 121_000m, ["Transferencia"] = 60_500m },
        });

        public Task<ReporteIvaResultadoViewModel> GenerarReporteIvaAsync(ReporteIvaFiltroViewModel filtro)
        {
            List<ReporteIvaAlicuotaItemViewModel> Alicuotas() => [new() { Porcentaje = 21m, Operaciones = 2, Neto = 100_000m, Iva = 21_000m, Total = 121_000m }, new() { Porcentaje = 10.5m, Operaciones = 1, Neto = 50_000m, Iva = 5_250m, Total = 55_250m }];
            return Task.FromResult(new ReporteIvaResultadoViewModel
            {
                Filtro = filtro,
                ComprasCantidad = 3, ComprasNeto = 150_000m, ComprasIva = 26_250m, ComprasTotal = 176_250m, ComprasPorAlicuota = Alicuotas(),
                VentasCantidad = 3, VentasNeto = 150_000m, VentasIva = 26_250m, VentasTotal = 176_250m, VentasPorAlicuota = Alicuotas(),
                NotasCreditoCantidad = 3, NotasCreditoNeto = 150_000m, NotasCreditoIva = 26_250m, NotasCreditoTotal = 176_250m, NotasCreditoPorAlicuota = Alicuotas(),
            });
        }

        public Task<ReporteMargenesViewModel> GenerarReporteMargenesAsync(int? categoriaId = null, int? marcaId = null) => Task.FromResult(new ReporteMargenesViewModel
        {
            Productos =
            [
                new() { Id = 1, Codigo = "A11Y-1", Nombre = $"Producto {Marca} 1", CategoriaNombre = "Categoría", PrecioCompra = 100m, PrecioVenta = 181.5m, PrecioVentaNeto = 150m, Ganancia = 50m, MargenPorcentaje = 33.33m, StockActual = 4m },
                new() { Id = 2, Codigo = "A11Y-2", Nombre = $"Producto {Marca} 2", CategoriaNombre = "Categoría", PrecioCompra = 200m, PrecioVenta = 290.4m, PrecioVentaNeto = 240m, Ganancia = 40m, MargenPorcentaje = 16.67m, StockActual = 2m },
            ],
            MargenPromedioGeneral = 25m, ProductosConMargenBajo = 1, ProductosConMargenAlto = 0,
        });

        public Task<ReporteMorosidadViewModel> GenerarReporteMorosidadAsync() => Task.FromResult(new ReporteMorosidadViewModel
        {
            ClientesMorosos =
            [
                new() { ClienteId = 1, ClienteNombre = $"Moroso {Marca} 1", ClienteDocumento = "11111111", CantidadCreditosVencidos = 1, TotalDeudaVencida = 36_300m, DeudaEnMora = 36_300m, FechaPrimerVencimiento = Fecha.AddDays(-40), DiasMaximoAtraso = 40, MontoCuotaVencidaMasAntigua = 36_300m, CreditoIdMasAntiguo = 1 },
                new() { ClienteId = 2, ClienteNombre = $"Moroso {Marca} 2", ClienteDocumento = "22222222", CantidadCreditosVencidos = 1, TotalDeudaVencida = 18_150m, DeudaEnGracia = 18_150m, FechaPrimerVencimiento = Fecha.AddDays(-3), DiasMaximoAtraso = 3, MontoCuotaVencidaMasAntigua = 18_150m, CreditoIdMasAntiguo = 2 },
            ],
            TotalDeudaVencida = 54_450m, TotalDeudaEnMora = 36_300m, TotalDeudaEnGracia = 18_150m, CantidadClientesMorosos = 2, CantidadClientesEnMora = 1, CantidadCreditosVencidos = 2, PromedioDeudaPorCliente = 27_225m, DeudaMayor30Dias = 36_300m,
        });

        public Task<ComisionVendedorReporteViewModel> GenerarReporteComisionesVendedoresAsync(ComisionVendedorFilterViewModel filtro)
        {
            ComisionVendedorItemViewModel Item(int id) => new() { FechaVenta = Fecha, NumeroVenta = $"VTA-{Marca}-{id}", VentaId = id, VendedorNombre = $"Vendedor {Marca}", ClienteNombre = "Cliente sintético", ProductoId = id, ProductoNombre = "Producto sintético", Cantidad = 1, PrecioUnitario = 100_000m, PrecioFinalItem = 100_000m, TipoPago = TipoPago.Efectivo, TipoPagoDescripcion = "Efectivo", EstadoVenta = EstadoVenta.Facturada, EstadoVentaDescripcion = "Facturada", ComisionPorcentajeAplicada = 2m, ComisionMonto = 2_000m };
            var items = new List<ComisionVendedorItemViewModel> { Item(1), Item(2) };
            return Task.FromResult(new ComisionVendedorReporteViewModel
            {
                Filtros = filtro,
                Items = items,
                ResumenPorVendedor =
                [
                    new() { VendedorUserId = "v1", VendedorNombre = $"Vendedor {Marca}", TotalVendido = 200_000m, TotalComision = 4_000m, CantidadVentas = 2, CantidadProductosVendidos = 2, PromedioComisionPorcentaje = 2m, Items = items },
                    new() { VendedorUserId = "v2", VendedorNombre = $"Vendedora {Marca}", TotalVendido = 100_000m, TotalComision = 2_000m, CantidadVentas = 1, CantidadProductosVendidos = 1, PromedioComisionPorcentaje = 2m, Items = [Item(3)] },
                ],
                TotalVendido = 300_000m, TotalComision = 6_000m, CantidadVentas = 3, CantidadProductosVendidos = 3, PromedioComisionPorcentaje = 2m,
            });
        }

        public Task<ReporteMovimientosValorizadosViewModel> GenerarReporteMovimientosValorizadosAsync(ReporteMovimientosValorizadosFiltroViewModel filtro) => Task.FromResult(new ReporteMovimientosValorizadosViewModel
        {
            Filtros = filtro,
            Items =
            [
                new() { Id = 1, Fecha = Fecha, Tipo = TipoMovimiento.Entrada, ProductoId = 1, ProductoCodigo = "A11Y-1", ProductoNombre = $"Producto {Marca} 1", Cantidad = 2m, CostoUnitarioAlMomento = 100m, CostoTotalAlMomento = 200m, ImpactoValorizado = 200m, Referencia = "Compra" },
                new() { Id = 2, Fecha = Fecha, Tipo = TipoMovimiento.Salida, ProductoId = 2, ProductoCodigo = "A11Y-2", ProductoNombre = $"Producto {Marca} 2", Cantidad = 1m, CostoUnitarioAlMomento = 200m, CostoTotalAlMomento = 200m, ImpactoValorizado = -200m, Referencia = "Venta" },
            ],
            CantidadMovimientos = 2, EntradasValorizadas = 200m, SalidasValorizadas = 200m,
        });

        public Task<List<VentasAgrupadasViewModel>> ObtenerVentasAgrupadasAsync(DateTime fechaDesde, DateTime fechaHasta, string agruparPor) => throw new NotSupportedException();
        public Task<byte[]> ExportarVentasExcelAsync(ReporteVentasFiltroViewModel filtro, bool incluirDescuentos) => throw new NotSupportedException();
        public Task<byte[]> ExportarMargenesExcelAsync(int? categoriaId = null, int? marcaId = null) => throw new NotSupportedException();
        public Task<byte[]> ExportarMorosidadExcelAsync() => throw new NotSupportedException();
        public Task<byte[]> ExportarMovimientosValorizadosExcelAsync(ReporteMovimientosValorizadosFiltroViewModel filtro) => throw new NotSupportedException();
        public Task<byte[]> GenerarVentasPdfAsync(ReporteVentasFiltroViewModel filtro) => throw new NotSupportedException();
        public Task<byte[]> GenerarMorosidadPdfAsync() => throw new NotSupportedException();
    }
}
