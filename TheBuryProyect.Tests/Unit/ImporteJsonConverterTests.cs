using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using TheBuryProject.Helpers;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// A4: un importe o porcentaje que llega como texto en un cuerpo JSON. Sin el conversor, "1.500" se lee 1,5 sin aviso. Con él, el texto
/// ambiguo es un cuerpo inválido con mensaje claro, y todo lo demás (número JSON, texto claro, texto que hoy ya no se lee, nulo) queda
/// EXACTAMENTE como sin él: mismo valor, o la misma excepción con el mismo mensaje y la misma ruta.
/// </summary>
public class ImporteJsonConverterTests
{
    // Las opciones con que MVC lee los cuerpos JSON: web (números como texto permitidos, cultura invariante).
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private sealed class ConConversor
    {
        [JsonConverter(typeof(ImporteJsonConverter))]
        public decimal Importe { get; set; }

        [JsonConverter(typeof(ImporteJsonConverter))]
        public decimal? Opcional { get; set; }
    }

    private sealed class SinConversor
    {
        public decimal Importe { get; set; }

        public decimal? Opcional { get; set; }
    }

    private static string Leer<T>(string campo, string valorJson, Func<T, decimal?> leer)
    {
        try
        {
            var valor = leer(JsonSerializer.Deserialize<T>($"{{\"{campo}\":{valorJson}}}", Web)!);
            return valor is null ? "null" : valor.Value.ToString(CultureInfo.InvariantCulture);
        }
        catch (JsonException ex)
        {
            return $"JsonException | {ex.Path} | {ex.Message}";
        }
    }

    private static string ConImporte(string valorJson) => Leer<ConConversor>("importe", valorJson, x => x.Importe);
    private static string SinImporte(string valorJson) => Leer<SinConversor>("importe", valorJson, x => x.Importe);
    private static string ConOpcional(string valorJson) => Leer<ConConversor>("opcional", valorJson, x => x.Opcional);
    private static string SinOpcional(string valorJson) => Leer<SinConversor>("opcional", valorJson, x => x.Opcional);

    // ------------------------------------------------------------------ el defecto

    [Theory]
    [InlineData("\"1.500\"", "1.500")]
    [InlineData("\"-1.500\"", "-1.500")]
    [InlineData("\"12.345\"", "12.345")]
    public void SinConversor_ElTextoAmbiguoSeLeeComoDecimalSinAviso(string valorJson, string leido)
    {
        Assert.Equal(leido, SinImporte(valorJson));
        Assert.Equal(leido, SinOpcional(valorJson));
    }

    // ------------------------------------------------------------------ texto ambiguo: cuerpo inválido

    [Theory]
    [InlineData("1.500", "1.5", "1500")]
    [InlineData("1,500", "1.5", "1500")]
    [InlineData("-1.500", "-1.5", "-1500")]
    [InlineData("12,345", "12.345", "12345")]
    [InlineData(" 1.500 ", "1.5", "1500")]
    public void TextoAmbiguo_EsCuerpoInvalidoConMensajeClaro_EnDecimalYDecimalOpcional(string texto, string comoDecimal, string comoMiles)
    {
        var esperado = $"JsonException | $.importe | El valor \"{texto.Trim()}\" es ambiguo: puede leerse como {comoDecimal} o como {comoMiles}. " +
                       $"Envialo como número, sin separador de miles (por ejemplo {comoMiles} o {comoDecimal}).";

        Assert.Equal(esperado, ConImporte($"\"{texto}\""));
        Assert.Equal(esperado.Replace("$.importe", "$.opcional"), ConOpcional($"\"{texto}\""));
    }

    // ------------------------------------------------------------------ todo lo demás, exactamente como sin el conversor

    public static TheoryData<string> NoAmbiguos() => new()
    {
        // número JSON: nunca es ambiguo, aunque se escriba 1.500
        "1500", "1.5", "1.500", "-1.500", "0", "0.5", "12345.67", "1e3", "-0", "79228162514264337593543950335",
        // texto claro
        "\"1500\"", "\"1.5\"", "\"1.50\"", "\"0.500\"", "\"15.5\"", "\"-1.5\"", "\"1500.00\"", "\"1e3\"", "\"1234.5678\"",
        // texto que hoy tampoco se lee (formato local, miles repetidos, vacío, basura): sigue fallando igual
        "\"1.500,00\"", "\"1,5\"", "\"1.500.000\"", "\"1,500,000\"", "\"\"", "\" \"", "\"abc\"", "\"1500 \"", "\"$1500\"",
        // fuera de rango, otro tipo, nulo
        "1e40", "\"1e40\"", "true", "{}", "[]", "null",
    };

    [Theory]
    [MemberData(nameof(NoAmbiguos))]
    public void NoAmbiguo_SeLeeExactamenteComoSinElConversor_EnDecimal(string valorJson) =>
        Assert.Equal(SinImporte(valorJson), ConImporte(valorJson));

    [Theory]
    [MemberData(nameof(NoAmbiguos))]
    public void NoAmbiguo_SeLeeExactamenteComoSinElConversor_EnDecimalOpcional(string valorJson) =>
        Assert.Equal(SinOpcional(valorJson), ConOpcional(valorJson));

    [Theory]
    [InlineData("1500", "1500")]
    [InlineData("1.500", "1.500")]
    [InlineData("\"1500\"", "1500")]
    [InlineData("\"0.500\"", "0.500")]
    [InlineData("\"1.50\"", "1.50")]
    public void NumeroOTextoClaro_DaElValorEsperado(string valorJson, string esperado)
    {
        Assert.Equal(esperado, ConImporte(valorJson));
        Assert.Equal(esperado, ConOpcional(valorJson));
    }

    [Fact]
    public void Nulo_EnDecimalOpcional_EsNulo_YEnDecimal_FallaComoSiempre()
    {
        Assert.Equal("null", ConOpcional("null"));
        Assert.StartsWith("JsonException | $.importe | The JSON value could not be converted to System.Decimal.", ConImporte("null"));
    }

    [Fact]
    public void Vacio_FallaIgualQueSinElConversor()
    {
        Assert.StartsWith("JsonException | $.importe |", ConImporte("\"\""));
        Assert.Equal(SinImporte("\"\""), ConImporte("\"\""));
        Assert.Equal(SinOpcional("\"\""), ConOpcional("\"\""));
    }

    [Fact]
    public void ElCuerpoSinElCampo_DejaElValorPorDefecto()
    {
        var leido = JsonSerializer.Deserialize<ConConversor>("{}", Web)!;

        Assert.Equal((0m, (decimal?)null), (leido.Importe, leido.Opcional));
    }

    [Theory]
    [InlineData(1500.0, null)]
    [InlineData(1.5, 2.25)]
    [InlineData(-0.01, 0.0)]
    public void Escritura_IgualQueSinElConversor(double importe, double? opcional)
    {
        var con = new ConConversor { Importe = (decimal)importe, Opcional = (decimal?)opcional };
        var sin = new SinConversor { Importe = (decimal)importe, Opcional = (decimal?)opcional };

        Assert.Equal(JsonSerializer.Serialize(sin, Web), JsonSerializer.Serialize(con, Web));
    }

    [Fact]
    public void SoloConvierteDecimalYDecimalOpcional()
    {
        var conversor = new ImporteJsonConverter();

        Assert.True(conversor.CanConvert(typeof(decimal)));
        Assert.True(conversor.CanConvert(typeof(decimal?)));
        Assert.False(conversor.CanConvert(typeof(double)));
        Assert.False(conversor.CanConvert(typeof(int)));
        Assert.False(conversor.CanConvert(typeof(string)));
    }

    // ------------------------------------------------------------------ mensaje para los controladores sin [ApiController]

    [Fact]
    public void MensajeAmbiguo_DeModelState_DevuelveSoloElDeImporteAmbiguo()
    {
        var conAmbiguo = new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary();
        conAmbiguo.AddModelError("$.valor", ImporteJsonConverter.MensajeAmbiguo("1.500"));
        var otraCausa = new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary();
        otraCausa.AddModelError("$", "'x' is an invalid start of a value. Path: $ | LineNumber: 0 | BytePositionInLine: 0.");

        Assert.StartsWith("El valor \"1.500\" es ambiguo:", ImporteJsonConverter.MensajeAmbiguo(conAmbiguo));
        Assert.Null(ImporteJsonConverter.MensajeAmbiguo(otraCausa));
        Assert.Null(ImporteJsonConverter.MensajeAmbiguo(new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary()));
    }
}
