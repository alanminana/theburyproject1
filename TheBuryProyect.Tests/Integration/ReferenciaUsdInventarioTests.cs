using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

/// <summary>§11 y §19: las referencias en USD de Inventario y los reportes actuales, y D-15 en la rentabilidad estimada.</summary>
public sealed class ReferenciaUsdInventarioTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;

    public ReferenciaUsdInventarioTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private async Task<Producto> ProductoAsync(decimal compra, decimal? compraUsd, decimal venta = 2_000m, decimal? ventaUsd = 2m)
    {
        var codigo = Guid.NewGuid().ToString("N")[..8];
        var producto = new Producto
        {
            Codigo = codigo, Nombre = "P-" + codigo, PrecioCompra = compra, PrecioVenta = venta, PorcentajeIVA = 21m,
            StockActual = 10m, Activo = true,
            Categoria = new Categoria { Codigo = codigo, Nombre = "C-" + codigo, Activo = true },
            Marca = new Marca { Codigo = codigo, Nombre = "M-" + codigo, Activo = true }
        };
        _context.Productos.Add(producto);
        await _context.SaveChangesAsync();
        // Las referencias en USD solo se escriben con el modo dolarizado: se siembran sin pasar por la proyección.
        await _context.Productos.Where(p => p.Id == producto.Id).ExecuteUpdateAsync(p => p
            .SetProperty(x => x.PrecioCompraUsd, compraUsd).SetProperty(x => x.PrecioVentaUsd, ventaUsd));
        return producto;
    }

    [Fact]
    public async Task Margenes_UnCostoEnCeroEsDesconocido_NoEntraEnElPromedioNiEnLaGananciaPotencial()
    {
        await ProductoAsync(compra: 1_000m, compraUsd: null, venta: 1_210m, ventaUsd: null);
        var sinCosto = await ProductoAsync(compra: 0m, compraUsd: null, venta: 1_210m, ventaUsd: null);
        var reporte = new ReporteService(_context, NullLogger<ReporteService>.Instance);

        var resultado = await reporte.GenerarReporteMargenesAsync();

        Assert.Equal(1, resultado.ProductosSinCosto);
        Assert.Equal(0m, resultado.Productos.Single(p => p.Id == sinCosto.Id).GananciaPotencial);
        Assert.Equal("Sin costo registrado", resultado.Productos.Single(p => p.Id == sinCosto.Id).MargenCategoria);
        // Solo el producto con costo: neto 1.000, costo 1.000 → margen 0 y ganancia potencial 0 (no 1.000 por unidad extra).
        Assert.Equal(0m, resultado.MargenPromedioGeneral);
        Assert.Equal(0m, resultado.GananciaTotalPotencial);
    }

    [Fact]
    public async Task Margenes_EnDolares_MuestraLaReferenciaYElExcelLasColumnasUsd()
    {
        await ProductoAsync(compra: 1_000m, compraUsd: 1m, venta: 2_000m, ventaUsd: 2m);
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_000m);
        var reporte = new ReporteService(_context, NullLogger<ReporteService>.Instance);

        var resultado = await reporte.GenerarReporteMargenesAsync();

        var fila = Assert.Single(resultado.Productos);
        Assert.Equal((1m, 2m, 1_000m), (fila.PrecioCompraUsd, fila.PrecioVentaUsd, resultado.CotizacionActual));
        using var excel = new XLWorkbook(new MemoryStream(await reporte.ExportarMargenesExcelAsync()));
        var hoja = excel.Worksheet("Margenes");
        Assert.Equal(("P. Compra (US$ ref.)", 1m, 2m),
            (hoja.Cell(1, 11).GetString(), hoja.Cell(2, 11).GetValue<decimal>(), hoja.Cell(2, 12).GetValue<decimal>()));
    }

    [Fact]
    public async Task Margenes_EnPesos_NoAgregaColumnasNiReferencias()
    {
        await ProductoAsync(compra: 1_000m, compraUsd: null, ventaUsd: null);
        var reporte = new ReporteService(_context, NullLogger<ReporteService>.Instance);

        var resultado = await reporte.GenerarReporteMargenesAsync();

        Assert.Null(resultado.CotizacionActual);
        Assert.Null(Assert.Single(resultado.Productos).PrecioVentaUsd);
        using var excel = new XLWorkbook(new MemoryStream(await reporte.ExportarMargenesExcelAsync()));
        Assert.True(excel.Worksheet("Margenes").Cell(1, 11).IsEmpty());
    }

    [Fact]
    public async Task Valuacion_EnDolares_ValuaElStockAlCostoDeFichaSinTocarLoHistorico()
    {
        await ProductoAsync(compra: 1_000m, compraUsd: 1m);            // 10 u → US$ 10 = $ 10.000
        await ProductoAsync(compra: 0m, compraUsd: null);              // costo desconocido: queda fuera
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_000m);
        var servicio = new ValoracionStockGerencialService(_context);

        var resultado = await servicio.CalcularAsync();

        var actual = resultado.ValuacionActual!;
        Assert.Equal((1_000m, 10m, 10_000m, 1, 1),
            (actual.CotizacionAplicada, actual.TotalUsd, actual.TotalPesos, actual.Productos, actual.ProductosSinCosto));
        using var excel = new XLWorkbook(new MemoryStream(await servicio.ExportarAsync()));
        Assert.Equal("Costo de ficha (US$ ref.)", excel.Worksheet(1).Cell(5, 17).GetString());
    }

    [Fact]
    public async Task Valuacion_EnPesos_NoTieneReferenciaActual()
    {
        await ProductoAsync(compra: 1_000m, compraUsd: null);

        var resultado = await new ValoracionStockGerencialService(_context).CalcularAsync();

        Assert.Null(resultado.ValuacionActual);
    }

    [Fact]
    public async Task PrecioVigente_DevuelveLaReferenciaUsdDelPrecioDeLista()
    {
        var producto = await ProductoAsync(compra: 1_000m, compraUsd: 1m);
        var lista = new ListaPrecio { Codigo = "L1", Nombre = "Lista", Activa = true, EsPredeterminada = true };
        _context.ListasPrecios.Add(lista);
        await _context.SaveChangesAsync();
        _context.ProductosPrecios.Add(new ProductoPrecioLista
        {
            ProductoId = producto.Id, ListaId = lista.Id, VigenciaDesde = DateTime.UtcNow.AddDays(-1), Precio = 3_000m,
            Costo = 1_000m, EsVigente = true
        });
        await _context.SaveChangesAsync();
        await _context.ProductosPrecios.Where(p => p.ProductoId == producto.Id)
            .ExecuteUpdateAsync(p => p.SetProperty(x => x.PrecioUsd, 3m).SetProperty(x => x.CostoUsd, 1m));

        var precio = await new PrecioVigenteResolver(_context).ResolverAsync(producto.Id);

        Assert.Equal((3_000m, 3m, 1m), (precio!.PrecioFinalConIva, precio.PrecioListaUsd, precio.CostoListaUsd));
    }

    [Fact]
    public void PdfDePresupuesto_LaNotaDeLaCotizacionEsInformativa()
    {
        var nota = CotizacionPdfService.NotaDolar(1_234.5m);

        Assert.Contains("1.234,50", nota);
        Assert.Contains("informativa", nota);
        Assert.Contains("en pesos", nota);
        Assert.Contains("vigencia", nota);
    }

    [Fact]
    public void PdfDePresupuesto_ConCotizacionAplicada_SeGeneraYSinEllaTambien()
    {
        CotizacionResultado Resultado(decimal? dolar) => new()
        {
            Id = 1, Numero = "COT-1", Fecha = DateTime.UtcNow, Estado = TheBuryProject.Models.Enums.EstadoCotizacion.Emitida,
            Subtotal = 1_000m, TotalBase = 1_000m, TotalACobrar = 1_000m, CotizacionAplicada = dolar
        };
        var servicio = new CotizacionPdfService();

        foreach (var dolar in new decimal?[] { 1_234.5m, null })
        {
            var pdf = servicio.Generar(Resultado(dolar), incluirDescuentos: true);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
        }
    }

    [Fact]
    public void Capacidad_ExpressPre2025_LimitaA10GB_YEstimaLasAplicaciones()
    {
        // 20.000 productos, 6 importes cada uno; sin auditoría propia para medir → 151 bytes por importe.
        var datos = new DatosCapacidad(
            Productos: 20_000, ImportesPorAplicacion: 120_000, FilasAuditoria: 0, AuditoriaKb: null,
            Express: true, VersionMayor: 16, AsignadoKb: 6_000_000, UsadoKb: 5_000_000, MaximoArchivoKb: null, DiscoLibreKb: 200_000_000);

        var capacidad = CapacidadAuditoria.Calcular(datos);

        Assert.Equal(10L * 1024 * 1024, capacidad.LimiteEdicionKb);
        Assert.Equal(10L * 1024 * 1024 - 5_000_000, capacidad.MargenKb);
        Assert.Contains("Express", capacidad.LimitaPor);
        Assert.False(capacidad.BytesMedidosEnEstaBase);
        // 120.000 × 151 B ≈ 17,3 MB por aplicación.
        Assert.InRange(capacidad.MbPorAplicacion, 17.2, 17.4);
        Assert.InRange(capacidad.AplicacionesQueEntran!.Value, 290, 310);
    }

    [Fact]
    public void Capacidad_Express2025_Limita50GB_ConAuditoriaPropiaMide_YSinLimiteNoEstima()
    {
        var medida = CapacidadAuditoria.Calcular(new DatosCapacidad(
            100, 600, FilasAuditoria: 10_000, AuditoriaKb: 2_000, Express: true, VersionMayor: 17,
            AsignadoKb: 100_000, UsadoKb: 50_000, MaximoArchivoKb: null, DiscoLibreKb: null));
        Assert.Equal(50L * 1024 * 1024, medida.LimiteEdicionKb);
        Assert.True(medida.BytesMedidosEnEstaBase);
        Assert.InRange(medida.BytesPorImporte, 204, 205);

        var sinDatos = CapacidadAuditoria.Calcular(new DatosCapacidad(
            100, 600, 0, null, Express: false, VersionMayor: 16, AsignadoKb: 100_000, UsadoKb: 50_000, null, null));
        Assert.Null(sinDatos.MargenKb);
        Assert.Null(sinDatos.AplicacionesQueEntran);
    }

    [Fact]
    public void Capacidad_LaLimitaElDiscoCuandoEsMenorQueElLimiteDeLaEdicion()
    {
        var capacidad = CapacidadAuditoria.Calcular(new DatosCapacidad(
            100, 600, 0, null, Express: true, VersionMayor: 16, AsignadoKb: 1_000_000, UsadoKb: 900_000, null, DiscoLibreKb: 50_000));

        Assert.Equal(150_000, capacidad.MargenKb);
        Assert.Contains("disco", capacidad.LimitaPor);
    }
}
