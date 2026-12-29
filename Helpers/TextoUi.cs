namespace TheBuryProject.Helpers;

/// <summary>Textos de pantalla que no son de un módulo en particular.</summary>
public static class TextoUi
{
    /// <summary>
    /// La cantidad con su palabra en singular o en plural: «1 día», «3 días», «2 planes». Sin <paramref name="plural"/>,
    /// el plural es el singular con «s».
    /// </summary>
    public static string Cantidad(int cantidad, string singular, string? plural = null) =>
        $"{cantidad} {(cantidad == 1 ? singular : plural ?? singular + "s")}";
}
