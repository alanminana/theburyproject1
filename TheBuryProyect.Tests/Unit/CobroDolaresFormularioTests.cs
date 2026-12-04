using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Fase 4.8: la moneda de cobro elegida antes de confirmar una venta. Elegir dólares sin informarlos, o una moneda desconocida, nunca se
/// interpreta como cobro en pesos (sería un ingreso ficticio en pesos).
/// </summary>
public sealed class CobroDolaresFormularioTests
{
    private static CobroDolaresFormulario Formulario(string? moneda, decimal? usd = 10m) =>
        new() { Moneda = moneda, MontoUsd = usd, CotizacionId = 77, Clave = Guid.NewGuid() };

    [Theory]
    [InlineData(null)]
    [InlineData("ARS")]
    [InlineData("ars")]
    public void EnPesos_NoHayCobroEnDolares(string? moneda) => Assert.Null(Formulario(moneda, usd: null).ACobro());

    [Fact]
    public void EnDolares_DevuelveElCobro() => Assert.Equal(10m, Formulario("USD").ACobro()!.MontoUsd);

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public void EnDolares_SinImporte_SeRechaza(int? usd) =>
        Assert.Throws<InvalidOperationException>(() => Formulario("USD", usd).ACobro());

    [Theory]
    [InlineData("EUR")]
    [InlineData("")]
    public void MonedaDesconocida_SeRechaza(string moneda) =>
        Assert.Throws<InvalidOperationException>(() => Formulario(moneda).ACobro());
}
