using TheBuryProject.Models.Enums;

namespace TheBuryProject.Helpers;

/// <summary>Badge del estado de una cotización en el listado y el detalle (clase, texto e ícono).</summary>
public static class CotizacionEstadoUi
{
    public static string QuoteBadgeClass(EstadoCotizacion estado) => estado switch
    {
        EstadoCotizacion.Emitida => "quote-state-badge quote-state-badge--emitida",
        EstadoCotizacion.ConvertidaAVenta => "quote-state-badge quote-state-badge--convertida",
        EstadoCotizacion.Cancelada => "quote-state-badge quote-state-badge--cancelada",
        EstadoCotizacion.Vencida => "quote-state-badge quote-state-badge--vencida",
        _ => "quote-state-badge"
    };

    public static string QuoteBadgeLabel(EstadoCotizacion estado) => estado switch
    {
        EstadoCotizacion.ConvertidaAVenta => "Convertida",
        _ => estado.ToString()
    };

    public static string QuoteBadgeIcon(EstadoCotizacion estado) => estado switch
    {
        EstadoCotizacion.Emitida => "pending",
        EstadoCotizacion.ConvertidaAVenta => "check_circle",
        EstadoCotizacion.Cancelada => "cancel",
        EstadoCotizacion.Vencida => "schedule",
        _ => "fiber_manual_record"
    };
}
