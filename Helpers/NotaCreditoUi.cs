using TheBuryProject.Models.Entities;

namespace TheBuryProject.Helpers;

/// <summary>Una nota de crédito en palabras (Devolución/Detalles y Devolución/NotasCredito). Solo presentación.</summary>
public static class NotaCreditoUi
{
    public static string EstadoNCClass(EstadoNotaCredito estado) => estado switch
    {
        EstadoNotaCredito.Vigente => "badge-erp-success",
        EstadoNotaCredito.UtilizadaParcialmente => "badge-erp-warning",
        EstadoNotaCredito.Vencida => "badge-erp-danger",
        _ => "badge-erp-neutral"
    };

    /// <summary>
    /// El vencimiento no cambia el estado guardado: una vencida deja de poder usarse (y de sumar al saldo del cliente) aunque siga como
    /// vigente. Se decide con el mismo criterio que el canje.
    /// </summary>
    public static bool Vencida(NotaCredito nota, DateTime ahoraUtc) =>
        nota.Estado == EstadoNotaCredito.Vencida
        || (nota.Estado is EstadoNotaCredito.Vigente or EstadoNotaCredito.UtilizadaParcialmente && nota.FechaVencimiento < ahoraUtc);

    /// <summary>El estado que se muestra: el guardado, salvo que ya haya vencido.</summary>
    public static EstadoNotaCredito Estado(NotaCredito nota, DateTime ahoraUtc) =>
        Vencida(nota, ahoraUtc) ? EstadoNotaCredito.Vencida : nota.Estado;

    public static string Texto(EstadoNotaCredito estado) => estado switch
    {
        EstadoNotaCredito.Vigente => "Sin usar",
        EstadoNotaCredito.UtilizadaParcialmente => "Usada en parte",
        EstadoNotaCredito.UtilizadaTotalmente => "Usada",
        EstadoNotaCredito.Vencida => "Vencida",
        _ => "Cancelada"
    };

    /// <summary>Qué queda y hasta cuándo, en una línea.</summary>
    public static string Resumen(NotaCredito nota, DateTime ahoraUtc)
    {
        var fecha = nota.FechaVencimiento is { } vence ? FechaComercial(vence) : null;
        return Estado(nota, ahoraUtc) switch
        {
            EstadoNotaCredito.Vencida => $"Venció{(fecha is null ? "" : $" el {fecha}")} con {nota.MontoDisponible:C2} sin usar",
            EstadoNotaCredito.UtilizadaTotalmente => "Usada por completo",
            EstadoNotaCredito.Cancelada => "Cancelada",
            _ => $"Quedan {nota.MontoDisponible:C2}{(fecha is null ? "" : $" hasta el {fecha}")}"
        };
    }

    private static string FechaComercial(DateTime utc) => utc.AHoraComercial().ToString("dd/MM/yyyy");
}
