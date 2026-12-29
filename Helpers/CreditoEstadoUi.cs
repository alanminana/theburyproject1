using TheBuryProject.Models.Enums;

namespace TheBuryProject.Helpers;

/// <summary>
/// El nombre de cada estado del crédito para mostrar en pantalla, en un solo lugar: el filtro de la cartera,
/// la ficha del cliente y el detalle del crédito decían los nombres del código («PendienteConfiguracion») o
/// tenían cada uno su propia traducción.
/// </summary>
public static class CreditoEstadoUi
{
    public static string Nombre(EstadoCredito estado) => estado switch
    {
        EstadoCredito.Solicitado => "Solicitado",
        EstadoCredito.Aprobado => "Aprobado",
        EstadoCredito.Activo => "Activo",
        EstadoCredito.Finalizado => "Pagado",
        EstadoCredito.Rechazado => "Rechazado",
        EstadoCredito.Cancelado => "Cancelado",
        EstadoCredito.PendienteConfiguracion => "Falta configurar",
        EstadoCredito.Configurado => "Configurado",
        EstadoCredito.Generado => "Generado",
        _ => estado.ToString()
    };
}
