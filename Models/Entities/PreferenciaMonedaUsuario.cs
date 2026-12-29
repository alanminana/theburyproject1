using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.Entities
{
    /// <summary>
    /// Fase 4.8: moneda en la que cada usuario prefería VER los importes. SIN USO desde el 2026-12-29: el selector «Ver en ARS / USD» se
    /// retiró por decisión del propietario (no cambiaba ninguna operación). La entidad sigue en el modelo para no cambiarlo sin migración;
    /// la tabla se retira con una migración cuando se autorice.
    /// </summary>
    public class PreferenciaMonedaUsuario
    {
        public string UsuarioId { get; set; } = string.Empty;

        public CodigoMoneda MonedaVisualizacion { get; set; } = CodigoMoneda.ARS;

        public DateTime ActualizadoUtc { get; set; } = DateTime.UtcNow;
    }
}
