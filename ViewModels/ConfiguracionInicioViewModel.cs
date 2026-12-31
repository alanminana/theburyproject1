using TheBuryProject.Helpers;

namespace TheBuryProject.ViewModels
{
    /// <summary>Algo que una venta va a rechazar mientras no se configure.</summary>
    /// <param name="Texto">Qué falta, en palabras.</param>
    /// <param name="Destino">Dónde se configura.</param>
    /// <param name="Fragmento">Sección de la pantalla de destino (ancla), si corresponde.</param>
    /// <param name="PuedeArreglar">false si el usuario lo ve pero no tiene el permiso para cambiarlo.</param>
    public sealed record FaltanteConfiguracion(string Texto, DestinoNav Destino, string? Fragmento, bool PuedeArreglar);

    /// <param name="Nota">Dato breve junto al nombre (p. ej. «2 se ofrecen sin precio» o el dólar en uso); null si no hay nada que decir.</param>
    /// <param name="Insignia">Estado junto a la nota (p. ej. «Al día» en el dólar), con su clase de color; null si no tiene.</param>
    public sealed record SeccionInicio(string Titulo, DestinoNav Destino, string? Nota, string? Insignia = null, string? ClaseInsignia = null);

    public sealed record GrupoInicio(string Clave, string Titulo, string Icono, IReadOnlyList<SeccionInicio> Secciones);

    public sealed record ConfiguracionInicioViewModel(
        IReadOnlyList<FaltanteConfiguracion> Faltantes,
        IReadOnlyList<GrupoInicio> Grupos);
}
