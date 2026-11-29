using Microsoft.EntityFrameworkCore;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Unit.MercadoLibre;

public partial class MercadoLibreOrderServiceTests
{
    [Fact]
    public async Task Trazabilidad_Dolarizado_LaVentaDeLaOrdenConservaElPrecioDeMercadoLibre()
    {
        var (_, _, _, itemId) = await SembrarBaseAsync(stockInicial: 10m);
        var orderId = await SembrarOrdenAsync(itemId, 7001, cantidad: 2, precio: 1210m);
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_600m);

        Assert.True((await _servicio.CrearVentaInternaAsync(orderId, "tester")).VentaCreada);

        var venta = await _context.Ventas.AsNoTracking().Include(v => v.Detalles).SingleAsync();
        var linea = Assert.Single(venta.Detalles);
        Assert.Equal(((decimal?)1_600m, 1210m, 2420m), (venta.CotizacionAplicada, linea.PrecioUnitario, venta.Total));
        Assert.Equal(0.75625m, linea.PrecioUnitarioUsd);
        Assert.Equal(
            linea.CostoUnitarioAlMomento > 0m ? decimal.Round(linea.CostoUnitarioAlMomento / 1_600m, 8) : null,
            linea.CostoUnitarioUsd);
    }
}
