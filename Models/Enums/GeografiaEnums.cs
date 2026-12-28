namespace TheBuryProject.Models.Enums
{
    /// <summary>Resultado del último intento de descargar la lista oficial de provincias y localidades.</summary>
    public enum ResultadoActualizacionCatalogo
    {
        Ninguno = 0,
        Correcto = 1,
        SinCambios = 2,
        Error = 3
    }

    public enum DisparadorActualizacionCatalogo
    {
        Programada = 1,
        Usuario = 2
    }
}
