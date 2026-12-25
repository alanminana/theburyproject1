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
        // Una venta que se canceló sola por falta de movimiento lo dice: «Venció sin actividad (7 días)».
        { Estado: EstadoVenta.Cancelada } => venta.VencioSinActividad ?? "Cancelada",
        { EstadoAutorizacion: EstadoAutorizacionVenta.PendienteAutorizacion } => "Falta autorizar",
        { EstadoAutorizacion: EstadoAutorizacionVenta.Rechazada } => "No autorizada",
        // Los dos estados guardados son lo mismo para quien vende: ya se puede confirmar.
        { Estado: EstadoVenta.Cotizacion or EstadoVenta.Presupuesto } => "Por confirmar",
        _ => venta.EstadoDisplay
    };

    /// <summary>El nombre de un estado suelto (filtros): el mismo que muestra la fila.</summary>
    public static string Texto(EstadoVenta estado) => Texto(new VentaViewModel { Estado = estado });

    /// <summary>Estados que se ofrecen para filtrar. Las ventas por confirmar (dos estados guardados) tienen su filtro rápido.</summary>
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

/// <summary>
/// Texto único del vencimiento por falta de movimiento. Lo escribe quien vence (motivo de la venta y observación del crédito). Qué
/// venta venció no se decide por este texto sino por el evento de auditoría (DEF-007, <see cref="Services.VencimientoSinActividadConsulta"/>);
/// del motivo solo se toma el plazo para la etiqueta.
/// </summary>
public static class VencimientoSinActividadTexto
{
    public const string Prefijo = "Venció sin actividad";

    public static string Plazo(int dias) => dias == 1 ? "1 día" : $"{dias} días";

    /// <summary>«Venció sin actividad (7 días)».</summary>
    public static string Titulo(int dias) => $"{Prefijo} ({Plazo(dias)})";

    /// <summary>Motivo de cancelación de la venta.</summary>
    public static string MotivoVenta(int dias) =>
        $"{Titulo(dias)}: nadie la retomó en ese tiempo y se canceló sola. El cupo de crédito del cliente quedó libre.";

    /// <summary>Observación del crédito que se cancela; <paramref name="causa"/> dice qué pasó con su venta.</summary>
    public static string MotivoCredito(int dias, string causa) =>
        $"{Titulo(dias)}: {causa}. Se canceló solo y el cupo del cliente quedó libre.";

    /// <summary>«Venció sin actividad (N días)» leído del motivo; null si no tiene esa forma. No dice por sí solo que la venta venció.</summary>
    public static string? Etiqueta(string? motivo)
    {
        if (motivo is null || !motivo.StartsWith(Prefijo + " (", StringComparison.Ordinal))
            return null;
        var cierre = motivo.IndexOf(')', Prefijo.Length);
        return cierre < 0 ? null : motivo[..(cierre + 1)];
    }
}
