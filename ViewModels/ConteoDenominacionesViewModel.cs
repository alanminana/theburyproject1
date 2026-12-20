namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// Calculadora de conteo de efectivo por denominación (Views/Caja/_ConteoDenominaciones.cshtml y
    /// wwwroot/js/caja-conteo-denominaciones.js). Es una ayuda del navegador: sus campos no se envían ni se guardan.
    /// </summary>
    /// <param name="Esperada">Caja física esperada: con valor, la calculadora muestra la diferencia (detalle de la caja).</param>
    /// <param name="DestinoId">Id del campo que recibe el total con «Usar como efectivo contado» (Cerrar caja).</param>
    /// <param name="DetalleId">Id del texto libre donde se deja el desglose al usar el total, si está vacío (Cerrar caja).</param>
    /// <param name="FormId">
    /// Id de un formulario vacío, fuera del que contiene a la calculadora, al que se asocian sus campos (atributo form):
    /// así no se envían, no los valida jQuery Validate ni input-rules.js, y Enter no envía el formulario de cierre.
    /// </param>
    public sealed record ConteoDenominacionesViewModel(
        decimal? Esperada,
        string? DestinoId = null,
        string? DetalleId = null,
        string? FormId = null);
}
