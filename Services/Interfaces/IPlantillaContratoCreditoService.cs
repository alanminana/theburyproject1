using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Interfaces
{
    /// <summary>
    /// Único camino de escritura de las plantillas de contrato. Después de cada cambio lleva al motor documental el texto y los datos de
    /// empresa de la plantilla en uso, y solo de esa: guardar una programada o una que no se usa no altera lo que se imprime hoy.
    /// </summary>
    public interface IPlantillaContratoCreditoService
    {
        Task<PlantillaContratoListadoViewModel> ObtenerListadoAsync();
        Task<PlantillaContratoCreditoViewModel?> ObtenerAsync(int id);
        Task<PlantillaContratoCreditoViewModel> ObtenerParaEdicionAsync();

        /// <summary>Formulario único (Configuración de contrato): si la guardada rige hoy, las demás quedan inactivas.</summary>
        Task<PlantillaContratoCreditoViewModel> GuardarAsync(PlantillaContratoCreditoViewModel model);

        /// <summary>Alta o edición desde «Plantillas de contrato», que admite varias activas: no modifica las demás.</summary>
        Task<PlantillaContratoCreditoViewModel> GuardarEnListadoAsync(PlantillaContratoCreditoViewModel model);

        /// <summary>Activa o desactiva. Devuelve <c>null</c> si la plantilla no existe.</summary>
        Task<PlantillaContratoCreditoViewModel?> CambiarActivaAsync(int id);

        /// <summary>
        /// Lleva al impreso el texto y los datos de empresa de la plantilla en uso, cuando difieren. Devuelve su nombre, o <c>null</c> si no
        /// hay nada para aplicar (no hay plantilla en uso, ya coinciden o el texto impreso sale de otra plantilla de Documentos).
        /// </summary>
        Task<string?> AplicarAlImpresoAsync();
    }
}
