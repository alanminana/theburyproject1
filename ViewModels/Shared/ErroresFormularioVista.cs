namespace TheBuryProject.ViewModels.Shared
{
    /// <summary>
    /// Un dato para revisar del resumen de errores: el mensaje y el id del campo al que lleva su enlace (sin «#»). Sin campo, o si
    /// el campo no está en la página, el mensaje va sin enlace.
    /// </summary>
    public sealed record ErrorFormulario(string? CampoId, string Mensaje);

    /// <summary>
    /// Modelo del parcial <c>Shared/_ErroresFormulario</c> (P-47): todos los datos para revisar de un formulario juntos, arriba, con
    /// un enlace a cada campo, y el foco al abrir la página. <paramref name="Id"/> es el id del resumen, que usan las pruebas y los
    /// scripts de cada pantalla. El armado en el navegador antes de enviar es <c>erp-errores.js</c> (<c>form[data-erp-errores]</c>).
    /// </summary>
    public sealed record ErroresFormularioVista(string Id, IReadOnlyList<ErrorFormulario> Errores);
}
