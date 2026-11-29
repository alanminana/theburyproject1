using Microsoft.EntityFrameworkCore;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

public sealed partial class CotizacionServicePersistenceTests
{
    [Fact]
    public async Task Trazabilidad_Dolarizado_LaCotizacionGuardaCotizacionDelDolarYEquivalentes()
    {
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_600m);

        var resultado = await _service.CrearAsync(Request(clienteId: _cliente.Id), "carlos");

        var guardada = await _context.Cotizaciones.AsNoTracking().Include(c => c.Detalles)
            .SingleAsync(c => c.Id == resultado.Id);
        Assert.Equal(1_600m, guardada.CotizacionAplicada);
        Assert.All(guardada.Detalles,
            d => Assert.Equal(decimal.Round(d.PrecioUnitarioSnapshot / 1_600m, 8), d.PrecioUnitarioUsd));
    }
}
