namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// Modelo del parcial <c>Shared/_TipoDocumentoOpciones</c>: las opciones de un selector de tipo de documento de
    /// identidad, con el tipo elegido y, si el campo es opcional, el texto de la opción vacía.
    /// </summary>
    public sealed record TipoDocumentoOpcionesViewModel(string? Seleccionado, string? TextoVacio = null);
}
