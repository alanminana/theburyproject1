using System.Text.Json;
using System.Text.Json.Serialization;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Helpers;

/// <summary>
/// Cobro en dólares billete que llega por JSON: el cuerpo no pasa por <see cref="DecimalModelBinder"/>, y el texto "1.500" se leería como 1,5
/// sin avisar. Si se eligieron dólares y <c>montoUsd</c> vino como texto ambiguo, el cuerpo no es válido (400). Un número JSON no es ambiguo, y
/// cobrando en pesos ese importe no se usa. Se declara en la propiedad, no en el tipo: así se puede delegar en la lectura estándar.
/// </summary>
public sealed class CobroDolaresJsonConverter : JsonConverter<CobroDolaresFormulario>
{
    public override CobroDolaresFormulario? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var documento = JsonDocument.ParseValue(ref reader);
        var formulario = documento.RootElement.Deserialize<CobroDolaresFormulario>(options);
        if (formulario?.EligioDolares != true)
            return formulario;

        foreach (var campo in documento.RootElement.EnumerateObject())
        {
            if (campo.Value.ValueKind == JsonValueKind.String
                && string.Equals(campo.Name, nameof(CobroDolaresFormulario.MontoUsd), StringComparison.OrdinalIgnoreCase)
                && campo.Value.GetString() is { } texto && DecimalParsingHelper.EsMontoAmbiguo(texto))
                throw new JsonException($"El valor \"{texto}\" es ambiguo: los dólares que entrega el cliente van como número (1500 o 1.5).");
        }
        return formulario;
    }

    public override void Write(Utf8JsonWriter writer, CobroDolaresFormulario value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, options);
}
