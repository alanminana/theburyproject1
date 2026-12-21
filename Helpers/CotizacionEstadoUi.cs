using TheBuryProject.Models.Enums;
using TheBuryProject.Services;

namespace TheBuryProject.Helpers;

/// <summary>
/// Estado y vencimiento de una cotización en palabras, para el listado y el detalle. Solo presentación: la regla es la que ya
/// aplican la conversión a venta (<c>CotizacionConversionService</c>) y la corrida diaria (<c>VencerEmitidasAsync</c>): una emitida
/// vence cuando su fecha de vencimiento es anterior a este momento (UTC).
/// </summary>
public static class CotizacionEstadoUi
{
    /// <summary>Con esta cantidad de días o menos se avisa que está por vencer.</summary>
    public const int DiasPorVencer = 3;

    /// <summary>Primer vencimiento que todavía no se avisa: la medianoche siguiente a los días de <see cref="DiasPorVencer"/>.</summary>
    public static DateTime LimitePorVencer(DateTime ahoraUtc) => ahoraUtc.AHoraComercial().Date.AddDays(DiasPorVencer + 1);

    /// <summary>También la emitida que ya pasó su fecha y todavía no procesó la corrida diaria: no se puede pasar a venta.</summary>
    public static bool EstaVencida(EstadoCotizacion estado, DateTime? vence, DateTime ahoraUtc) =>
        estado == EstadoCotizacion.Vencida || (estado == EstadoCotizacion.Emitida && vence < ahoraUtc);

    public static bool PorVencer(EstadoCotizacion estado, DateTime? vence, DateTime ahoraUtc) =>
        estado == EstadoCotizacion.Emitida && vence >= ahoraUtc && vence < LimitePorVencer(ahoraUtc);

    public static string Texto(EstadoCotizacion estado, DateTime? vence, DateTime ahoraUtc) => estado switch
    {
        _ when EstaVencida(estado, vence, ahoraUtc) => "Vencida",
        _ when PorVencer(estado, vence, ahoraUtc) => "Por vencer",
        EstadoCotizacion.Emitida => "Vigente",
        EstadoCotizacion.ConvertidaAVenta => "Pasada a venta",
        _ => estado.ToString()
    };

    public static string Clase(EstadoCotizacion estado, DateTime? vence, DateTime ahoraUtc) => "badge-erp " + estado switch
    {
        _ when EstaVencida(estado, vence, ahoraUtc) => "badge-erp-danger",
        _ when PorVencer(estado, vence, ahoraUtc) => "badge-erp-warning",
        EstadoCotizacion.Emitida => "badge-erp-info",
        EstadoCotizacion.ConvertidaAVenta => "badge-erp-success",
        _ => "badge-erp-neutral"
    };

    /// <summary>
    /// «Vence mañana», «Venció el 20/12/2026», «Vence el 31/12/2026». Null si ya no importa (pasada a venta o cancelada) o si se
    /// guardó sin vencimiento.
    /// </summary>
    public static string? Vencimiento(EstadoCotizacion estado, DateTime? vence, DateTime ahoraUtc)
    {
        if (vence is not { } fecha || estado is EstadoCotizacion.ConvertidaAVenta or EstadoCotizacion.Cancelada)
            return null;

        var dias = (fecha.Date - ahoraUtc.AHoraComercial().Date).Days;
        if (EstaVencida(estado, vence, ahoraUtc))
            // La regla compara en UTC: la noche anterior ya está vencida y «venció el» nombraría un día que no llegó.
            return $"{(dias < 0 ? "Venció" : "Vencía")} el {fecha:dd/MM/yyyy}";

        return dias switch
        {
            <= 0 => "Vence hoy",
            1 => "Vence mañana",
            <= DiasPorVencer => $"Vence en {dias} días",
            _ => $"Vence el {fecha:dd/MM/yyyy}"
        };
    }
}
