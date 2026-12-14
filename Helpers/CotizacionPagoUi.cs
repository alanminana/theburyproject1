using System.Globalization;
using System.Text;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Helpers;

/// <summary>
/// Cómo se muestra la opción de pago de una cotización en el detalle, la impresión y el PDF. Solo presentación: lo guardado y
/// los cálculos no cambian.
/// </summary>
public static class CotizacionPagoUi
{
    public static string Nombre(CotizacionMedioPagoTipo tipo) => tipo switch
    {
        CotizacionMedioPagoTipo.TarjetaCredito => "Tarjeta de crédito",
        CotizacionMedioPagoTipo.TarjetaDebito => "Tarjeta de débito",
        CotizacionMedioPagoTipo.MercadoPago => "Mercado Pago",
        CotizacionMedioPagoTipo.CreditoPersonal => "Crédito personal",
        _ => tipo.ToString()
    };

    /// <summary>
    /// Nombre guardado en la cotización. El genérico se guardó sin tildes («Tarjeta debito», «Credito personal») y se muestra bien
    /// escrito; uno propio de la configuración se respeta tal cual.
    /// </summary>
    public static string Nombre(CotizacionMedioPagoTipo tipo, string? guardado)
    {
        var generico = Nombre(tipo);
        return string.IsNullOrWhiteSpace(guardado) || Clave(guardado) == Clave(generico) ? generico : guardado;
    }

    /// <summary>
    /// Interés a mostrar junto al recargo. En tarjeta, débito y medios digitales el mismo ajuste del plan queda guardado en los dos
    /// campos y el total lo aplica una sola vez: mostrar ambos se leía como el doble. 0 = no se muestra.
    /// </summary>
    public static decimal InteresAparte(CotizacionPagoSimuladoResultado opcion) =>
        opcion.InteresPorcentaje == opcion.RecargoPorcentaje ? 0m : opcion.InteresPorcentaje;

    // Minúsculas, sin tildes, sin espacios y sin el «de» de «Tarjeta de crédito».
    private static string Clave(string texto) => string.Concat(
        texto.ToLowerInvariant().Replace(" de ", " ").Normalize(NormalizationForm.FormD)
            .Where(c => !char.IsWhiteSpace(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
}
