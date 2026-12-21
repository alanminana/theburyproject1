using TheBuryProject.Models.Enums;

namespace TheBuryProject.Helpers;

/// <summary>
/// Estado y vencimiento de una cotización en palabras, para el listado y el detalle. Solo presentación: la regla es la que ya
/// aplican la conversión a venta (<c>CotizacionConversionService</c>) y la corrida diaria (<c>VencerEmitidasAsync</c>): una emitida
/// vence al terminar su día en Argentina. <c>hoy</c> es siempre el inicio del día comercial (<c>IRelojComercial.InicioDiaComercial</c>;
/// en las vistas, <c>Reloj.HoyComercial()</c>), nunca la hora UTC.
/// </summary>
public static class CotizacionEstadoUi
{
    /// <summary>Con esta cantidad de días o menos se avisa que está por vencer.</summary>
    public const int DiasPorVencer = 3;

    /// <summary>Primer vencimiento que todavía no se avisa: la medianoche siguiente a los días de <see cref="DiasPorVencer"/>.</summary>
    public static DateTime LimitePorVencer(DateTime hoy) => hoy.AddDays(DiasPorVencer + 1);

    /// <summary>También la emitida que ya pasó su fecha y todavía no procesó la corrida diaria: no se puede pasar a venta.</summary>
    public static bool EstaVencida(EstadoCotizacion estado, DateTime? vence, DateTime hoy) =>
        estado == EstadoCotizacion.Vencida || (estado == EstadoCotizacion.Emitida && vence < hoy);

    public static bool PorVencer(EstadoCotizacion estado, DateTime? vence, DateTime hoy) =>
        estado == EstadoCotizacion.Emitida && vence >= hoy && vence < LimitePorVencer(hoy);

    public static string Texto(EstadoCotizacion estado, DateTime? vence, DateTime hoy) => estado switch
    {
        _ when EstaVencida(estado, vence, hoy) => "Vencida",
        _ when PorVencer(estado, vence, hoy) => "Por vencer",
        EstadoCotizacion.Emitida => "Vigente",
        EstadoCotizacion.ConvertidaAVenta => "Pasada a venta",
        _ => estado.ToString()
    };

    public static string Clase(EstadoCotizacion estado, DateTime? vence, DateTime hoy) => "badge-erp " + estado switch
    {
        _ when EstaVencida(estado, vence, hoy) => "badge-erp-danger",
        _ when PorVencer(estado, vence, hoy) => "badge-erp-warning",
        EstadoCotizacion.Emitida => "badge-erp-info",
        EstadoCotizacion.ConvertidaAVenta => "badge-erp-success",
        _ => "badge-erp-neutral"
    };

    /// <summary>
    /// «Vence mañana», «Venció el 20/12/2026», «Vence el 31/12/2026». Null si ya no importa (pasada a venta o cancelada) o si se
    /// guardó sin vencimiento.
    /// </summary>
    public static string? Vencimiento(EstadoCotizacion estado, DateTime? vence, DateTime hoy)
    {
        if (vence is not { } fecha || estado is EstadoCotizacion.ConvertidaAVenta or EstadoCotizacion.Cancelada)
            return null;

        if (EstaVencida(estado, vence, hoy))
            return $"Venció el {fecha:dd/MM/yyyy}";

        return (fecha.Date - hoy.Date).Days switch
        {
            <= 0 => "Vence hoy",
            1 => "Vence mañana",
            <= DiasPorVencer and var dias => $"Vence en {dias} días",
            _ => $"Vence el {fecha:dd/MM/yyyy}"
        };
    }
}
