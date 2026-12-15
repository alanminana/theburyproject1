using System.Text.Json;
using TheBuryProject.Services.Models;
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

    // ---- cuerpo JSON de la conversión (no pasa por el binder de decimales): mismas opciones que usa MVC

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static CobroDolaresFormulario? Leer(string cobro) =>
        JsonSerializer.Deserialize<CotizacionConversionRequest>($$"""{"cobroDolares":{{cobro}}}""", Web)!.CobroDolares;

    [Theory]
    [InlineData("""{"moneda":"USD","montoUsd":"1.500"}""")]
    [InlineData("""{"montoUsd":"-1.500","moneda":"usd"}""")]
    [InlineData("""{"MONEDA":"USD","MONTOUSD":"12.345"}""")]
    [InlineData("""{"moneda":"USD","montoUsd":"1.500","montoUsd":2}""")]
    public void Json_EnDolares_TextoAmbiguo_SeRechaza(string cobro) =>
        Assert.Contains("es ambiguo", Assert.Throws<JsonException>(() => Leer(cobro)).Message);

    [Theory]
    [InlineData("1.500", 1.5)]
    [InlineData("1500", 1500)]
    [InlineData("\"1500\"", 1500)]
    [InlineData("\"0.500\"", 0.5)]
    [InlineData("\"15.5\"", 15.5)]
    public void Json_EnDolares_NumeroOTextoClaro_SeLeeIgualQueAntes(string monto, double esperado) =>
        Assert.Equal((decimal)esperado, Leer($$"""{"moneda":"USD","montoUsd":{{monto}}}""")!.MontoUsd);

    [Theory]
    [InlineData("""{"moneda":"ARS","montoUsd":"1.500"}""")]
    [InlineData("""{"montoUsd":"1.500"}""")]
    public void Json_EnPesos_ElImporteSinUsarNoMolesta(string cobro) => Assert.Null(Leer(cobro)!.ACobro());

    [Fact]
    public void Json_SinCobro_YIdaYVuelta()
    {
        Assert.Null(Leer("null"));
        var original = Formulario("USD", 1.5m);
        var json = JsonSerializer.Serialize(new CotizacionConversionRequest { CobroDolares = original }, Web);
        var leido = JsonSerializer.Deserialize<CotizacionConversionRequest>(json, Web)!.CobroDolares!;
        Assert.Equal((original.Moneda, original.MontoUsd, original.CotizacionId, original.Clave), (leido.Moneda, leido.MontoUsd, leido.CotizacionId, leido.Clave));
    }
}
