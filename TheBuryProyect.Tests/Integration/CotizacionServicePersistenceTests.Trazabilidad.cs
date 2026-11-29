using Microsoft.EntityFrameworkCore;
using TheBuryProject.Services.Models;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

public sealed partial class CotizacionServicePersistenceTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(-1)]
    public async Task CotizacionDelDolar_SiElTotalYaNoEsElMostrado_NoSeGuardaElPresupuesto(int? diferencia)
    {
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_600m);
        var pedido = await ConTotalMostradoAsync(Request(clienteId: _cliente.Id));
        var atrasado = Copiar(pedido, diferencia is null ? null : pedido.TotalMostrado + diferencia);

        var rechazo = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearAsync(atrasado, "carlos"));

        Assert.Contains("volvé a simular", rechazo.Message);
        Assert.Equal(0, await _context.Cotizaciones.CountAsync());
    }

    private async Task<CotizacionCrearRequest> ConTotalMostradoAsync(CotizacionCrearRequest pedido) =>
        Copiar(pedido, (await _calculator.SimularAsync(pedido.Simulacion)).TotalBase);

    private static CotizacionCrearRequest Copiar(CotizacionCrearRequest origen, decimal? totalMostrado) => new()
    {
        Simulacion = origen.Simulacion, OpcionSeleccionada = origen.OpcionSeleccionada, TieneEnvio = origen.TieneEnvio,
        FechaVencimiento = origen.FechaVencimiento, TotalMostrado = totalMostrado
    };

    [Fact]
    public async Task Trazabilidad_Dolarizado_LaCotizacionGuardaCotizacionDelDolarYEquivalentes()
    {
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_600m);

        var resultado = await _service.CrearAsync(await ConTotalMostradoAsync(Request(clienteId: _cliente.Id)), "carlos");

        var guardada = await _context.Cotizaciones.AsNoTracking().Include(c => c.Detalles)
            .SingleAsync(c => c.Id == resultado.Id);
        Assert.Equal(1_600m, guardada.CotizacionAplicada);
        Assert.All(guardada.Detalles,
            d => Assert.Equal(decimal.Round(d.PrecioUnitarioSnapshot / 1_600m, 8), d.PrecioUnitarioUsd));
    }
}
