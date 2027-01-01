namespace TheBuryProject.ViewModels.Shared
{
    /// <summary>
    /// Modelo del parcial <c>Shared/_BuscadorProveedor</c> (S-04): el buscador de proveedor que reemplaza al desplegable con todos.
    /// <paramref name="Id"/> es el id del campo oculto que se envía (el texto visible es <c>{Id}-buscar</c>) y <paramref name="Name"/>
    /// su <c>name</c>, el del modelo de la pantalla. <paramref name="ProveedorId"/> y <paramref name="ProveedorNombre"/> lo dejan ya
    /// elegido. <paramref name="SoloActivos"/> deja afuera a los inactivos (si no, salen marcados). <paramref name="ProductoId"/> pone
    /// primero a los que tienen ese producto asociado; el formulario lo puede cambiar en <c>data-proveedor-producto</c>.
    /// <paramref name="Ayuda"/> va debajo del campo; <paramref name="Error"/>, el mensaje del servidor para ese campo.
    /// </summary>
    public sealed record BuscadorProveedorVista(
        string Id,
        string Name,
        int? ProveedorId = null,
        string? ProveedorNombre = null,
        string Etiqueta = "Proveedor",
        bool Requerido = true,
        bool SoloActivos = false,
        int? ProductoId = null,
        string? Ayuda = null,
        string? Error = null);
}
