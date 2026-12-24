using System.Text.Json;
using System.Text.Json.Serialization;

namespace TheBuryProject.Services.CalidadDatos
{
    /// <summary>
    /// Contenido de <c>RegistroOrigen.DatosOrigen</c>: los valores originales usados, los valores que se importaron (para
    /// saber si el campo sigue igual) y las reglas de origen que marcó el paquete.
    /// </summary>
    public sealed class DatosOrigenRegistro
    {
        private static readonly JsonSerializerOptions Opciones = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        /// <summary>Columnas origen_* del paquete, tal como vinieron.</summary>
        public SortedDictionary<string, string?> Origen { get; set; } = new(StringComparer.Ordinal);

        /// <summary>Valores normalizados que se cargaron en el ERP, por columna del paquete (precio_venta, ...).</summary>
        public SortedDictionary<string, string?> Importado { get; set; } = new(StringComparer.Ordinal);

        /// <summary>Reglas de origen (<see cref="ReglaCalidad.DeOrigen"/>) que el paquete marcó para el registro.</summary>
        public List<string> Reglas { get; set; } = new();

        public string Serializar() => JsonSerializer.Serialize(this, Opciones);

        public static DatosOrigenRegistro? Leer(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;
            try
            {
                return JsonSerializer.Deserialize<DatosOrigenRegistro>(json, Opciones);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
