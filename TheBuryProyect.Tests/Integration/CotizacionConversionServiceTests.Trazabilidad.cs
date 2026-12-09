using Microsoft.EntityFrameworkCore;
using TheBuryProject.Services.Models;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

public sealed partial class CotizacionConversionServiceTests
{
    // Requisito §12: con precio actual, la conversión vale para la cotización del dólar que mostró la vista previa.
    [Fact]
    public async Task CotizacionDelDolar_QueCambiaTrasLaVistaPrevia_FrenaLaConversionConPrecioActual()
    {
        var cotizacion = CotizacionEmitida(conCliente: true);
        _context.Cotizaciones.Add(cotizacion);
        await _context.SaveChangesAsync();
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_000m);
        var vista = await _service.PreviewConversionAsync(cotizacion.Id);
        // Revaluación entre la vista previa y la confirmación.
        await _context.ConfiguracionesMoneda.ExecuteUpdateAsync(c => c.SetProperty(x => x.EpocaMonetaria, 2));
        _context.ChangeTracker.Clear();

        var rechazada = await _service.ConvertirAVentaAsync(cotizacion.Id, PrecioActual(vista.ReferenciaMonetaria), "carlos");

        Assert.False(rechazada.Exitoso);
        Assert.Contains(rechazada.Errores, e => e.Contains("cotización del dólar cambió"));
        Assert.Equal(0, await _context.Ventas.CountAsync());

        var nueva = await _service.PreviewConversionAsync(cotizacion.Id);
        var aceptada = await _service.ConvertirAVentaAsync(cotizacion.Id, PrecioActual(nueva.ReferenciaMonetaria), "carlos");
        Assert.True(aceptada.Exitoso, string.Join(" ", aceptada.Errores));
    }

    private static CotizacionConversionRequest PrecioActual(string referencia) =>
        new() { UsarPrecioCotizado = false, ConfirmarAdvertencias = true, ReferenciaVista = referencia };

    [Fact]
    public async Task Trazabilidad_Dolarizado_LaVentaConvertidaUsaLaCotizacionDelMomentoDeConvertir()
    {
        var cotizacion = CotizacionEmitida(conCliente: true);
        cotizacion.CotizacionAplicada = 1_000m;
        cotizacion.Detalles.Single().PrecioUnitarioUsd = 0.1m;
        _context.Cotizaciones.Add(cotizacion);
        await _context.SaveChangesAsync();
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_600m);

        var resultado = await _service.ConvertirAVentaAsync(cotizacion.Id, RequestDefault(), "carlos");

        Assert.True(resultado.Exitoso, string.Join(" ", resultado.Errores));
        var venta = await _context.Ventas.AsNoTracking().Include(v => v.Detalles)
            .SingleAsync(v => v.Id == resultado.VentaId);
        var linea = Assert.Single(venta.Detalles);
        Assert.Equal(1_600m, venta.CotizacionAplicada);
        // El equivalente sale de los pesos que quedaron en la venta; la cotización guardada conserva los suyos.
        Assert.Equal(decimal.Round(linea.PrecioUnitario / 1_600m, 8), linea.PrecioUnitarioUsd);
        var origen = await _context.Cotizaciones.AsNoTracking().Include(c => c.Detalles).SingleAsync(c => c.Id == cotizacion.Id);
        Assert.Equal(((decimal?)1_000m, (decimal?)0.1m), (origen.CotizacionAplicada, origen.Detalles.Single().PrecioUnitarioUsd));
    }
}
