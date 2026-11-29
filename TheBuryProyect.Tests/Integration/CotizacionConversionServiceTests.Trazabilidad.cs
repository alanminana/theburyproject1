using Microsoft.EntityFrameworkCore;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

public sealed partial class CotizacionConversionServiceTests
{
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
