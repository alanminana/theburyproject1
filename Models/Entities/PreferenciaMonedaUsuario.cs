using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.Entities
{
    /// <summary>
    /// Fase 4.8: moneda en la que cada usuario prefiere VER los importes. Es solo visualización: no cambia la moneda comercial de
    /// ninguna operación, ni la moneda cobrada, ni ningún importe guardado. Una fila por usuario; sin fila = pesos.
    /// </summary>
    public class PreferenciaMonedaUsuario
    {
        public string UsuarioId { get; set; } = string.Empty;

        public CodigoMoneda MonedaVisualizacion { get; set; } = CodigoMoneda.ARS;

        public DateTime ActualizadoUtc { get; set; } = DateTime.UtcNow;
    }
}
