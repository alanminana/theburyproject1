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
        // Para quien vende es lo mismo que un presupuesto; «Cotizaciones» es otra pantalla.
        { Estado: EstadoVenta.Cotizacion } => "Presupuesto",
        _ => venta.EstadoDisplay
    };

    /// <summary>El nombre de un estado suelto (filtros): el mismo que muestra la fila.</summary>
    public static string Texto(EstadoVenta estado) => Texto(new VentaViewModel { Estado = estado });

    /// <summary>Estados que se ofrecen para filtrar. Los presupuestos (dos estados guardados) tienen su filtro rápido.</summary>
    public static IEnumerable<EstadoVenta> EstadosParaFiltrar(EstadoVenta? elegido) =>
        Enum.GetValues<EstadoVenta>().Where(e => e == elegido || e is not (EstadoVenta.Cotizacion or EstadoVenta.Presupuesto));

    public static string Autorizacion(EstadoAutorizacionVenta estado) => estado switch
    {
        EstadoAutorizacionVenta.PendienteAutorizacion => "Falta autorizar",
        EstadoAutorizacionVenta.Autorizada => "Autorizada",
        EstadoAutorizacionVenta.Rechazada => "No autorizada",
        _ => "No necesita autorización"
    };

    public static string FormaDePago(TipoPago tipo) => tipo switch
    {
        TipoPago.TarjetaDebito => "Tarjeta de débito",
        TipoPago.TarjetaCredito => "Tarjeta de crédito",
        TipoPago.CreditoPersonal => "Crédito personal",
        TipoPago.CuentaCorriente => "Cuenta corriente",
        _ => tipo.GetDisplayName()
    };

    /// <summary>Formas de pago en el orden en que se ofrecen para filtrar.</summary>
    public static readonly IReadOnlyList<TipoPago> FormasDePago =
    [
        TipoPago.Efectivo, TipoPago.Transferencia, TipoPago.TarjetaDebito, TipoPago.TarjetaCredito, TipoPago.Tarjeta, TipoPago.MercadoPago,
        TipoPago.CreditoPersonal, TipoPago.Cheque, TipoPago.CuentaCorriente, TipoPago.NotaCredito
    ];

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
