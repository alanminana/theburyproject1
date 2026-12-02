using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Tests.Infrastructure;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

// §19: referencia en USD de las operaciones que guardaron su cotización, y rentabilidad estimada actual.
public sealed partial class ReporteVentasSinCostoTests
{
    // Cada línea: $ 121 con IVA ($ 100 netos). Con costo $ 40 la ganancia histórica es $ 60.
    private async Task<Venta> VentaConCotizacionAsync(decimal? cotizacion, decimal costo = 40m)
    {
        var producto = await ProductoAsync(costoActual: 60m);
        var venta = await VentaAsync((producto, costo));
        venta.CotizacionAplicada = cotizacion;
        await _context.SaveChangesAsync();
        return venta;
    }

    [Fact]
    public async Task ReferenciaUsd_UsaLaCotizacionDeCadaOperacion_YLaEstimadaActualLaCotizacionAplicadaHoy()
    {
        await VentaConCotizacionAsync(1_000m);
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_200m);

        var reporte = await ReporteAsync();

        var venta = Assert.Single(reporte.Ventas);
        Assert.Equal((1_000m, 0.121m, 0.06m), (venta.CotizacionAplicada, venta.TotalUsd, venta.GananciaUsd));
        Assert.Equal((145.2m, 72m), (venta.TotalEquivalenteActual, venta.GananciaEstimadaActual));
        // Lo histórico no se toca.
        Assert.Equal((121m, 60m), (venta.Total, venta.Ganancia));
        var resumen = reporte.ReferenciaUsd!;
        Assert.Equal((60m, 0.06m, 72m), (resumen.GananciaHistorica, resumen.GananciaUsd, resumen.GananciaEstimadaActual));
        Assert.Equal(1_200m, resumen.CotizacionActual);
    }

    [Fact]
    public async Task ReferenciaUsd_UnaOperacionSinCotizacion_NoSeCompleta_YSeCuentaAparte()
    {
        await VentaConCotizacionAsync(1_000m);
        await VentaConCotizacionAsync(null);
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_200m);

        var reporte = await ReporteAsync();

        var sin = Assert.Single(reporte.Ventas, v => v.CotizacionAplicada == null);
        Assert.Null(sin.TotalUsd);
        Assert.Null(sin.GananciaEstimadaActual);
        var resumen = reporte.ReferenciaUsd!;
        Assert.Equal((1, 1, 121m, 0.121m), (resumen.VentasConCotizacion, resumen.VentasSinCotizacion, resumen.TotalVentasHistorico, resumen.TotalVentasUsd));
        // El total histórico del reporte sigue incluyendo las dos.
        Assert.Equal(242m, reporte.TotalVentas);
    }

    [Fact]
    public async Task ReferenciaUsd_SinCostoRegistrado_NoInventaGananciaEnDolares()
    {
        await VentaConCotizacionAsync(1_000m, costo: 0m);
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_200m);

        var venta = Assert.Single((await ReporteAsync()).Ventas);

        Assert.Equal(0.121m, venta.TotalUsd);
        Assert.Null(venta.GananciaUsd);
        Assert.Null(venta.CostoUsd);
        Assert.Null(venta.GananciaEstimadaActual);
    }

    [Fact]
    public async Task ReferenciaUsd_LasDevolucionesRestanConLaCotizacionDeSuVenta()
    {
        var venta = await VentaConCotizacionAsync(1_000m);
        await DevolucionAsync(venta, (await _context.Productos.FirstAsync()), 1, 121m);
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_200m);

        var resumen = (await ReporteAsync()).ReferenciaUsd!;

        Assert.Equal((0m, 0m, 0m), (resumen.GananciaHistorica, resumen.GananciaUsd, resumen.GananciaEstimadaActual));
        // Las ventas se presentan brutas (rotuladas así); solo las ganancias son netas de devoluciones.
        Assert.Equal((121m, 0.121m), (resumen.TotalVentasHistorico, resumen.TotalVentasUsd));
    }

    [Fact]
    public async Task ReferenciaUsd_UnaDevolucionDeUnaVentaDeOtroPeriodo_RestaGananciaConLaCotizacionDeSuVenta()
    {
        // La venta es de un período anterior al del reporte; su devolución cae dentro.
        var venta = await VentaConCotizacionAsync(1_000m);
        venta.FechaVenta = Hoy.AddDays(-40);
        await _context.SaveChangesAsync();
        await DevolucionAsync(venta, await _context.Productos.FirstAsync(), 1, 121m);
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_200m);

        var resumen = (await ReporteAsync()).ReferenciaUsd!;

        // Sin ventas en el período, la ganancia neta es negativa: 40 de costo - 100 netos devueltos = -60 (US$ -0,06).
        Assert.Equal((0, 0m), (resumen.VentasConCotizacion, resumen.TotalVentasHistorico));
        Assert.Equal((-60m, -0.06m, -72m), (resumen.GananciaHistorica, resumen.GananciaUsd, resumen.GananciaEstimadaActual));
    }

    [Fact]
    public async Task ReferenciaUsd_EnPesosYSinOperacionesConCotizacion_ElReporteQuedaComoSiempre()
    {
        await VentaConCotizacionAsync(null);

        var reporte = await ReporteAsync();

        Assert.Null(reporte.ReferenciaUsd);
        using var excel = new XLWorkbook(new MemoryStream(await _reporte.ExportarVentasExcelAsync(
            new ReporteVentasFiltroViewModel { FechaDesde = Hoy, FechaHasta = Hoy }, incluirDescuentos: true)));
        Assert.DoesNotContain(excel.Worksheets, h => h.Name == "Referencia USD");
    }

    [Fact]
    public async Task ReferenciaUsd_EnPesos_ConUnaOperacionHistoricaConCotizacion_MuestraLaReferenciaSinEquivalenteActual()
    {
        await VentaConCotizacionAsync(1_000m);

        var resumen = (await ReporteAsync()).ReferenciaUsd!;

        Assert.Equal(0.06m, resumen.GananciaUsd);
        Assert.Null(resumen.CotizacionActual);
        Assert.Null(resumen.GananciaEstimadaActual);
    }

    [Fact]
    public async Task ReferenciaUsd_ExcelYPdf_IncluyenLaCotizacionPorOperacion()
    {
        var conCotizacion = await VentaConCotizacionAsync(1_000m);
        await VentaConCotizacionAsync(null);
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_200m);
        var filtro = new ReporteVentasFiltroViewModel { FechaDesde = Hoy, FechaHasta = Hoy };

        using var excel = new XLWorkbook(new MemoryStream(await _reporte.ExportarVentasExcelAsync(filtro, true)));
        var hoja = excel.Worksheet("Referencia USD");
        var filas = hoja.RowsUsed().Where(r => r.RowNumber() >= 5).ToList();

        var fila = filas.Single(f => f.Cell(1).GetString() == conCotizacion.Numero);
        Assert.Equal((1_000m, 0.121m, 145.2m, 0.06m, 72m),
            (fila.Cell(3).GetValue<decimal>(), fila.Cell(5).GetValue<decimal>(), fila.Cell(6).GetValue<decimal>(),
             fila.Cell(10).GetValue<decimal>(), fila.Cell(11).GetValue<decimal>()));
        Assert.Contains(filas, f => f.Cell(3).GetString() == "Sin cotización registrada" && f.Cell(5).IsEmpty());
        // La hoja principal conserva sus columnas históricas.
        Assert.Equal("Nº Venta", excel.Worksheet("Ventas").Cell(1, 1).GetString());

        var pdf = await _reporte.GenerarVentasPdfAsync(filtro);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
    }
}
