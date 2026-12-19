using TheBuryProject.Models.Enums;

namespace TheBuryProject.Helpers;

/// <summary>Presentación de las alertas de cobranza en las vistas de Mora (clase del badge y textos).</summary>
public static class MoraUi
{
    public static string ClasePrioridad(PrioridadAlerta prioridad) => prioridad switch
    {
        PrioridadAlerta.Critica => "badge-erp-danger",
        PrioridadAlerta.Alta => "badge-erp-warning",
        PrioridadAlerta.Media => "badge-erp-info",
        _ => "badge-erp-neutral"
    };

    public static string NombrePrioridad(PrioridadAlerta prioridad) => prioridad switch
    {
        PrioridadAlerta.Critica => "Crítica",
        PrioridadAlerta.Alta => "Alta",
        PrioridadAlerta.Media => "Media",
        PrioridadAlerta.Baja => "Baja",
        _ => prioridad.ToString()
    };

    public static string NombreTipo(TipoAlertaCobranza tipo) => tipo switch
    {
        TipoAlertaCobranza.CuotaVencida => "Cuota vencida",
        TipoAlertaCobranza.ProximoVencimiento => "Próximo vencimiento",
        TipoAlertaCobranza.MoraElevada => "Mora elevada",
        TipoAlertaCobranza.ClienteRiesgo => "Cliente en riesgo",
        _ => tipo.ToString()
    };
}
