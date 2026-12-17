using Microsoft.Extensions.Configuration;
using TheBuryProject.Services;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// La dirección de la Central de Deudores: siempre la API real, salvo el simulador de las regresiones (scripts/qa/bcra-sim)
/// nombrado exactamente. Cualquier otro valor de E2E:BcraBaseUrl impide el arranque: nadie puede desviar los CUIL a otro destino.
/// </summary>
public sealed class BcraEndpointTests
{
    private static IConfiguration Config(string? valor) => new ConfigurationBuilder()
        .AddInMemoryCollection(valor is null ? [] : [new KeyValuePair<string, string?>(BcraEndpoint.ClaveConfiguracion, valor)])
        .Build();

    [Fact]
    public void LaApiReal_EsLaCentralDeDeudoresDelBcra()
    {
        Assert.Equal("https://api.bcra.gob.ar/CentralDeDeudores/v1.0/Deudas/", BcraEndpoint.ApiReal.OriginalString);
        Assert.Same(BcraEndpoint.ApiReal, BcraEndpoint.Produccion.BaseUri);
        Assert.False(BcraEndpoint.Produccion.EsSimulador);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void SinLaClave_ConsultaLaApiReal(string? valor)
    {
        var endpoint = BcraEndpoint.Resolver(Config(valor));

        Assert.Same(BcraEndpoint.Produccion, endpoint);
        Assert.Equal(BcraEndpoint.ApiReal, endpoint.BaseUri);
    }

    [Fact]
    public void ConElSimuladorDeLasRegresiones_LoConsulta()
    {
        var endpoint = BcraEndpoint.Resolver(Config("http://bcra-sim:8080/CentralDeDeudores/v1.0/Deudas/"));

        Assert.True(endpoint.EsSimulador);
        Assert.Equal(new Uri("http://bcra-sim:8080/CentralDeDeudores/v1.0/Deudas/20111222339"), new Uri(endpoint.BaseUri, "20111222339"));
    }

    [Theory]
    [InlineData("https://otro.example/CentralDeDeudores/v1.0/Deudas/")]
    [InlineData("http://bcra-sim:8081/CentralDeDeudores/v1.0/Deudas/")]
    [InlineData("https://bcra-sim:8080/CentralDeDeudores/v1.0/Deudas/")]
    [InlineData("http://bcra-sim:8080/")]
    [InlineData("http://bcra-sim:8080/CentralDeDeudores/v1.0/Deudas")]
    [InlineData("HTTP://BCRA-SIM:8080/CentralDeDeudores/v1.0/Deudas/")]
    [InlineData("http://bcra-sim.otro.example:8080/CentralDeDeudores/v1.0/Deudas/")]
    [InlineData("https://api.bcra.gob.ar/CentralDeDeudores/v1.0/Deudas/")]
    [InlineData("no es una url")]
    public void CualquierOtroValor_ImpideElArranque(string valor)
    {
        var error = Assert.Throws<InvalidOperationException>(() => BcraEndpoint.Resolver(Config(valor)));

        Assert.Contains(BcraEndpoint.ClaveConfiguracion, error.Message);
        Assert.Contains(BcraEndpoint.SimuladorRegresion.OriginalString, error.Message);
    }
}
