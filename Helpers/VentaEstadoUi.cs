using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Helpers;

/// <summary>
/// El estado de una venta en una sola pastilla: lo que falta (autorización, requisitos, plan de crédito) manda sobre el estado
/// guardado, porque es lo que hay que resolver.
/// </summary>
public static class VentaEstadoUi
{
    public static string Texto(VentaViewModel venta) => venta switch
    {
        { Estado: EstadoVenta.Cancelada } => "Cancelada",
        { EstadoAutorizacion: EstadoAutorizacionVenta.PendienteAutorizacion } => "Falta autorizar",
        { EstadoAutorizacion: EstadoAutorizacionVenta.Rechazada } => "No autorizada",
        { Estado: EstadoVenta.PendienteRequisitos } => "Faltan requisitos",
        { Estado: EstadoVenta.PendienteFinanciacion } => "Falta el plan de crédito",
        _ => venta.EstadoDisplay
    };

    /// <summary>Clases del componente canónico badge-erp.</summary>
    public static string Clase(VentaViewModel venta) => "badge-erp " + (venta switch
    {
        { Estado: EstadoVenta.Cancelada } => "badge-erp-danger",
        { EstadoAutorizacion: EstadoAutorizacionVenta.PendienteAutorizacion } => "badge-erp-warning",
        { EstadoAutorizacion: EstadoAutorizacionVenta.Rechazada } => "badge-erp-danger",
        { Estado: EstadoVenta.PendienteRequisitos or EstadoVenta.PendienteFinanciacion } => "badge-erp-warning",
        { Estado: EstadoVenta.Confirmada } => "badge-erp-info",
        { Estado: EstadoVenta.Facturada or EstadoVenta.Entregada } => "badge-erp-success",
        _ => "badge-erp-neutral"
    });
}
