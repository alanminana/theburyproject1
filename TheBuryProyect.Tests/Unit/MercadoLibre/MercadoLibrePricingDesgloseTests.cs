using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Tests.Unit.MercadoLibre;

/// <summary>Desglose de la publicación: sin costo cargado (0 = «Sin costo», D-15 y DEC-02) el neto no se muestra como ganancia.</summary>
public class MercadoLibrePricingDesgloseTests
{
    private sealed class PreciosFijos(Dictionary<int, (decimal Precio, decimal Costo)> precios) : IPrecioVigenteResolver
    {
        public async Task<PrecioVigenteResultado?> ResolverAsync(int productoId, int? listaId = null, DateTime? fecha = null)
            => (await ResolverBatchAsync(new[] { productoId }, listaId, fecha)).GetValueOrDefault(productoId);

        public Task<IReadOnlyDictionary<int, PrecioVigenteResultado>> ResolverBatchAsync(
            IEnumerable<int> productoIds, int? listaId = null, DateTime? fecha = null, CancellationToken cancellationToken = default)
        {
            IReadOnlyDictionary<int, PrecioVigenteResultado> resultado = productoIds.Where(precios.ContainsKey).ToDictionary(id => id,
                id => new PrecioVigenteResultado
                {
                    ProductoId = id,
                    PrecioFinalConIva = precios[id].Precio,
                    CostoSnapshot = precios[id].Costo,
                    PrecioBaseProducto = precios[id].Precio
                });
            return Task.FromResult(resultado);
        }
    }

    [Fact]
    public async Task SinCosto_LaGananciaYLaRentabilidadNoSeConocen_ConCostoSeCalculan()
    {
        var (factory, conexion) = MercadoLibreTestDb.Create();
        await using var _ = conexion;
        var config = new MercadoLibreConfiguracionService(factory, NullLogger<MercadoLibreConfiguracionService>.Instance);
        var servicio = new MercadoLibrePricingService(config, new PreciosFijos(new()
        {
            [1] = (10000m, 0m),
            [2] = (10000m, 5000m),
        }));

        var sinCosto = await servicio.CalcularDesgloseAsync(1);
        var conCosto = await servicio.CalcularDesgloseAsync(2);

        Assert.NotNull(sinCosto);
        Assert.True(sinCosto.NetoEstimado > 0);
        Assert.Null(sinCosto.GananciaEstimada);
        Assert.Null(sinCosto.RentabilidadPorcentaje);

        Assert.NotNull(conCosto);
        Assert.Equal(conCosto.NetoEstimado - 5000m, conCosto.GananciaEstimada);
        Assert.Equal(Math.Round((conCosto.NetoEstimado - 5000m) / 5000m * 100m, 2), conCosto.RentabilidadPorcentaje);
    }
}
