using System.Globalization;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Helpers;

public enum SituacionDolar
{
    SinCotizacion,
    PorRevisar,
    ConsultaFallida,
    DatoViejo,
    AlDia
}

/// <summary>
/// Cómo se cuenta el dólar en Configuración → Dólar. <see cref="EstadoDolar"/> puede traer a la vez una cotización vigente, una
/// consulta fallida y un valor retenido: la pantalla dice <b>uno</b> solo, el que pide hacer algo, en este orden: sin
/// cotización, valor por revisar, falló la consulta, dato viejo, al día. Solo presentación: qué cotización rige lo decide
/// <see cref="DolarReglas.ResolverEfectiva"/>.
/// </summary>
/// <param name="Insignia">Estado en dos o tres palabras, al lado del valor.</param>
/// <param name="ClaseInsignia">Variante de <c>badge-erp</c>.</param>
/// <param name="Aviso">Qué pasó y qué valor se sigue usando; null si está al día.</param>
public sealed record DolarHoyUi(SituacionDolar Situacion, string Insignia, string ClaseInsignia, string? Aviso)
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-AR");

    public static DolarHoyUi Resolver(EstadoDolar estado)
    {
        var efectiva = estado.Efectiva;
        if (efectiva.Cotizacion is not { } enUso)
            return new(SituacionDolar.SinCotizacion, "Sin cotización", "badge-erp-danger", estado.UltimoIntentoFallido
                ? $"El sistema todavía no tiene un valor del dólar. {Detalle(estado.UltimoIntento!)}"
                : "El sistema todavía no tiene un valor del dólar. Actualizalo o cargalo a mano.");

        var manualVigente = efectiva.EsManual && efectiva.Estado == EstadoCotizacionDolar.Vigente;
        var viejo = efectiva.Estado != EstadoCotizacionDolar.Desactualizada ? null
            : efectiva.EsManual ? "El valor cargado a mano ya venció."
            : $"El valor en uso tiene más de {Horas(estado.Configuracion.HorasVigenciaDato)}.";

        if (estado.RechazoConfirmable is { } retenida)
            return new(SituacionDolar.PorRevisar, "Hay un valor por revisar", "badge-erp-warning", Unir(
                $"Llegó {Pesos(retenida.CompraRecibida)}, un {Diferencia(retenida, estado.Oficial)}. No se usa hasta que alguien lo revise.",
                manualVigente ? "Mientras tanto sigue el valor cargado a mano." : viejo));

        if (estado.UltimoIntentoFallido)
            return new(SituacionDolar.ConsultaFallida, "No se pudo actualizar", "badge-erp-warning", Unir(
                Detalle(estado.UltimoIntento!), manualVigente ? "Sigue el valor cargado a mano." : viejo));

        if (viejo is not null)
            return new(SituacionDolar.DatoViejo, "Dato viejo", "badge-erp-warning",
                $"{viejo} Actualizalo o cargá el valor de hoy a mano.");

        return new(SituacionDolar.AlDia, "Al día", "badge-erp-success", null);
    }

    /// <summary>
    /// El dólar con que se calcularon los precios, si no es el que usa hoy el sistema: lo que dice «Los precios usan otro dólar» en
    /// Dólar de hoy y «Distinto del que usan los precios» en Precios en dólares. Null con los precios en pesos o sin cotización.
    /// </summary>
    public static decimal? DolarDeLosPreciosSiEsOtro(EstadoDolar estado) =>
        estado.Configuracion.Modo == ModoMonetario.Dolarizado
        && estado.Efectiva.Cotizacion is { } enUso && enUso.Compra != estado.Configuracion.CompraAplicada
            ? estado.Configuracion.CompraAplicada
            : null;

    public static string Porcentaje(decimal? valor) => $"{valor?.ToString("0.##", Cultura) ?? "—"} %";

    public static string Pesos(decimal? valor) => valor is { } v ? "$ " + v.ToString("#,##0.00##", Cultura) : "—";

    /// <summary>Fecha y hora de Argentina.</summary>
    public static string FechaHora(DateTime utc) => RelojComercial.Sistema.UtcAComercial(utc).ToString("dd/MM/yyyy HH:mm", Cultura);

    public static string Fuente(FuenteCotizacionDolar fuente) => fuente switch
    {
        FuenteCotizacionDolar.DolarApi => "DolarApi",
        FuenteCotizacionDolar.Bluelytics => "Bluelytics",
        _ => "Carga manual"
    };

    /// <summary>«cada 3 horas», «una vez por día», «cada 90 minutos».</summary>
    public static string Frecuencia(int minutos) => minutos switch
    {
        60 => "cada hora",
        1440 => "una vez por día",
        _ when minutos % 60 == 0 => $"cada {minutos / 60} horas",
        _ => $"cada {minutos} minutos"
    };

    /// <summary>«96 horas (4 días)»: el campo se carga en horas, pero cuatro días se entienden mejor.</summary>
    public static string Horas(int horas) => horas switch
    {
        1 => "1 hora",
        24 => "24 horas (1 día)",
        _ when horas % 24 == 0 => $"{horas} horas ({horas / 24} días)",
        _ => $"{horas} horas"
    };

    // Un valor retenido que ya no se puede aceptar (pasaron 24 horas) dice «requiere confirmación»: esa salida ya no existe.
    private static string Detalle(DolarActualizacionIntento intento) => intento.Resultado == ResultadoActualizacionDolar.Rechazada
        ? $"El valor que llegó el {FechaHora(intento.FechaUtc)} ({Pesos(intento.CompraRecibida)}) no se revisó a tiempo y se descartó. Volvé a actualizar."
        : intento.Mensaje;

    // El sentido sale de comparar con el último valor automático, que es contra el que se midió la variación.
    private static string Diferencia(DolarActualizacionIntento retenida, DolarCotizacion? ultima) =>
        $"{Porcentaje(retenida.VariacionPorcentaje)} " + (ultima is null || retenida.CompraRecibida is not { } recibida
            ? "distinto del último"
            : $"{(recibida >= ultima.Compra ? "más" : "menos")} que el último ({Pesos(ultima.Compra)})");

    private static string Unir(string primero, string? segundo) => segundo is null ? primero : $"{primero} {segundo}";
}
