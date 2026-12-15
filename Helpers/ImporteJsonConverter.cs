using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace TheBuryProject.Helpers;

/// <summary>
/// A4: importe o porcentaje que llega en un cuerpo JSON. Esos cuerpos no pasan por <see cref="DecimalModelBinder"/>, y las opciones JSON
/// web leen números escritos como texto con cultura invariante: "1.500" se leía como 1,5 sin avisar, cuando quien lo escribió pudo querer
/// 1500. Con este conversor un texto ambiguo (<see cref="DecimalParsingHelper.EsMontoAmbiguo"/>) hace inválido el cuerpo (400) con un
/// mensaje claro; un número JSON y cualquier otro texto se leen exactamente como sin él (se delega en la lectura estándar, con las mismas
/// opciones), sin ampliar los formatos aceptados.
/// </summary>
/// <remarks>
/// Se declara POR PROPIEDAD, en <c>decimal</c> o <c>decimal?</c>: <c>[JsonConverter(typeof(ImporteJsonConverter))]</c>. Nunca en las
/// opciones globales: la lectura estándar de <c>decimal</c> en la que delega dejaría de serlo. No se usa en cantidades, cotizaciones del
/// dólar ni en el cobro en dólares, que tiene su propia regla (<see cref="CobroDolaresJsonConverter"/>).
/// </remarks>
public sealed class ImporteJsonConverter : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert == typeof(decimal) || typeToConvert == typeof(decimal?);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        typeToConvert == typeof(decimal) ? new Importe() : new ImporteOpcional();

    /// <summary>Mensaje para un texto ambiguo: las dos lecturas posibles y cómo enviarlo sin ambigüedad.</summary>
    public static string MensajeAmbiguo(string texto)
    {
        var limpio = texto.Trim();
        var comoDecimal = Formatear(limpio.Replace(',', '.'));
        var comoMiles = Formatear(limpio.Replace(".", string.Empty).Replace(",", string.Empty));
        return $"El valor \"{limpio}\" es ambiguo: puede leerse como {comoDecimal} o como {comoMiles}. " +
               $"Envialo como número, sin separador de miles (por ejemplo {comoMiles} o {comoDecimal}).";

        static string Formatear(string valor) =>
            decimal.Parse(valor, NumberStyles.Number, CultureInfo.InvariantCulture).ToString("0.############", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Para los controladores sin <c>[ApiController]</c>, que reciben el pedido nulo cuando el cuerpo no se pudo leer: el mensaje del importe
    /// ambiguo que dejó la lectura, o null si el cuerpo falló por otra causa (esas conservan su respuesta genérica).
    /// </summary>
    public static string? MensajeAmbiguo(ModelStateDictionary modelState) =>
        modelState.Values
            .SelectMany(entrada => entrada.Errors)
            .Select(error => error.ErrorMessage)
            .FirstOrDefault(mensaje => mensaje.StartsWith("El valor \"", StringComparison.Ordinal)
                                       && mensaje.Contains("\" es ambiguo:", StringComparison.Ordinal));

    private static T Leer<T>(ref Utf8JsonReader reader, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String && reader.GetString() is { } texto && DecimalParsingHelper.EsMontoAmbiguo(texto))
            throw new JsonException(MensajeAmbiguo(texto));

        try
        {
            return JsonSerializer.Deserialize<T>(ref reader, options)!;
        }
        catch (JsonException ex)
        {
            // Sin mensaje propio: el serializador completa el mismo texto, ruta y posición que sin este conversor.
            throw new JsonException(null, ex);
        }
    }

    private sealed class Importe : JsonConverter<decimal>
    {
        public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            Leer<decimal>(ref reader, options);

        public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, value, options);
    }

    private sealed class ImporteOpcional : JsonConverter<decimal?>
    {
        public override decimal? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            Leer<decimal?>(ref reader, options);

        public override void Write(Utf8JsonWriter writer, decimal? value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, value, options);
    }
}
