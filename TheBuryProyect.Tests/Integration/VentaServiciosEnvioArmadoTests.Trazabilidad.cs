using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

// Trazabilidad en USD de lo que se congela al operar: informativa, y vacía en modo pesos.
public partial class VentaServiciosEnvioArmadoTests
{
    [Fact]
    public async Task Trazabilidad_EnModoPesos_NoGuardaCotizacionNiDolares()
    {
        var (cliente, producto) = await SeedBaseAsync();

        var venta = await CargarVentaAsync((await _service.CreateAsync(Vm(cliente.Id, producto.Id))).Id);

        Assert.Null(venta.CotizacionAplicada);
        var linea = Assert.Single(venta.Detalles);
        Assert.Equal(((decimal?)null, (decimal?)null), (linea.PrecioUnitarioUsd, linea.CostoUnitarioUsd));
    }

    [Fact]
    public async Task Trazabilidad_Dolarizado_GuardaCotizacionYEquivalentes_SinCambiarLosPesos()
    {
        var (cliente, producto) = await SeedBaseAsync();
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_600m);

        var venta = await CargarVentaAsync((await _service.CreateAsync(Vm(cliente.Id, producto.Id, cantidad: 2))).Id);

        Assert.Equal(1_600m, venta.CotizacionAplicada);
        var linea = Assert.Single(venta.Detalles);
        Assert.Equal((PrecioProducto, 2_000m), (linea.PrecioUnitario, venta.Total));
        Assert.Equal(((decimal?)0.625m, (decimal?)0.3125m), (linea.PrecioUnitarioUsd, linea.CostoUnitarioUsd));
    }
}
