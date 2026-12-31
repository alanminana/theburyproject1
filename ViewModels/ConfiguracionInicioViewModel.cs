using TheBuryProject.Helpers;

namespace TheBuryProject.ViewModels
{
    /// <summary>Algo que una venta va a rechazar mientras no se configure.</summary>
    /// <param name="Texto">Qué falta, en palabras.</param>
    /// <param name="Destino">Dónde se configura.</param>
    /// <param name="Fragmento">Sección de la pantalla de destino (ancla), si corresponde.</param>
    /// <param name="PuedeArreglar">false si el usuario lo ve pero no tiene el permiso para cambiarlo.</param>
    public sealed record FaltanteConfiguracion(string Texto, DestinoNav Destino, string? Fragmento, bool PuedeArreglar);

    /// <param name="Nota">Dato breve junto al nombre (p. ej. «2 se ofrecen sin precio»); null si no hay nada que decir.</param>
    public sealed record SeccionInicio(string Titulo, DestinoNav Destino, string? Nota);

    public sealed record GrupoInicio(string Clave, string Titulo, string Icono, IReadOnlyList<SeccionInicio> Secciones);

    /// <param name="Valor">Oficial comprador en uso, o null si todavía no hay ninguno.</param>
    public sealed record DolarInicio(string? Valor, string Insignia, string ClaseInsignia, string? Aviso);

    public sealed record ConfiguracionInicioViewModel(
        IReadOnlyList<FaltanteConfiguracion> Faltantes,
        DolarInicio? Dolar,
        IReadOnlyList<GrupoInicio> Grupos);
}
