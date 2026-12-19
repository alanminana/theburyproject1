using TheBuryProject.Models.Entities;

namespace TheBuryProject.Helpers;

/// <summary>Presentación del estado de una nota de crédito (Devolución/Detalles y Devolución/NotasCredito).</summary>
public static class NotaCreditoUi
{
    public static string EstadoNCClass(EstadoNotaCredito estado) => estado switch
    {
        EstadoNotaCredito.Vigente => "badge-erp-success",
        EstadoNotaCredito.UtilizadaParcialmente => "badge-erp-warning",
        EstadoNotaCredito.Vencida => "badge-erp-danger",
        _ => "badge-erp-neutral"
    };
}
