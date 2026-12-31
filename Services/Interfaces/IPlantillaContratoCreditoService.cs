using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Interfaces
{
    /// <summary>
    /// Único camino de escritura de las plantillas de contrato. Después de cada cambio lleva al motor documental el texto de la plantilla
    /// en uso, y solo de esa: guardar una programada o una que no se usa no altera lo que se imprime hoy. Los datos del vendedor tienen una
    /// sola fuente, «Datos de la empresa»: al crear, guardar, activar o aplicar al impreso, la plantilla los copia de ahí (nunca al revés);
    /// sin esos datos no se guarda ni se activa (<see cref="PlantillaContratoCreditoService.MensajeSinDatosDeEmpresa"/>).
    /// </summary>
    public interface IPlantillaContratoCreditoService
    {
        Task<PlantillaContratoListadoViewModel> ObtenerListadoAsync();
        Task<PlantillaContratoCreditoViewModel?> ObtenerAsync(int id);
        Task<PlantillaContratoCreditoViewModel> ObtenerParaEdicionAsync();

        /// <summary>
        /// Pone en el modelo los datos del vendedor de «Datos de la empresa», que el formulario muestra de solo lectura (vacíos si todavía
        /// no se cargaron). Devuelve <c>false</c> si no hay datos de la empresa.
        /// </summary>
        Task<bool> CompletarVendedorDesdeEmpresaAsync(PlantillaContratoCreditoViewModel model);

        /// <summary>Formulario único (Configuración de contrato): si la guardada rige hoy, las demás quedan inactivas.</summary>
        Task<PlantillaContratoCreditoViewModel> GuardarAsync(PlantillaContratoCreditoViewModel model);

        /// <summary>Alta o edición desde «Plantillas de contrato», que admite varias activas: no modifica las demás.</summary>
        Task<PlantillaContratoCreditoViewModel> GuardarEnListadoAsync(PlantillaContratoCreditoViewModel model);

        /// <summary>Activa o desactiva. Devuelve <c>null</c> si la plantilla no existe.</summary>
        Task<PlantillaContratoCreditoViewModel?> CambiarActivaAsync(int id);

        /// <summary>
        /// Lleva al impreso el texto de la plantilla en uso, y a esa plantilla los datos de la empresa, cuando difieren. Devuelve su nombre,
        /// o <c>null</c> si no hay nada para aplicar (no hay plantilla en uso, ya coinciden o el texto impreso sale de otra plantilla de Documentos).
        /// </summary>
        Task<string?> AplicarAlImpresoAsync();
    }
}
