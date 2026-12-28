namespace TheBuryProject.ViewModels.Shared
{
    /// <summary>
    /// Modelo del parcial <c>Shared/_ProvinciaOpciones</c>: las opciones de un selector de provincia (lista oficial), con la
    /// provincia guardada y el texto de la opción vacía.
    /// </summary>
    public sealed record ProvinciaOpcionesViewModel(string? Seleccionado, string TextoVacio = "Seleccionar...");
}
