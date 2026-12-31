using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Interfaces
{
    /// <summary>Por qué no se guardó, y en qué campo de la pantalla se muestra (la clave de ModelState).</summary>
    public sealed record RechazoCreditoPersonal(string Campo, IReadOnlyList<string> Errores);

    /// <summary>
    /// Guardado de Configuración → Crédito personal. «Guardar cambios» guarda la página entera o nada; las ventanas
    /// «Agregar un plan» y «Agregar un perfil» guardan solo lo suyo. Las validaciones de formato las hace el controlador antes.
    /// </summary>
    public interface ICreditoPersonalConfiguracionGuardado
    {
        /// <summary>
        /// Valores generales y perfiles, planes de cuotas con sus cuotas sin recargo, cupos por puntaje, semáforo y referencias,
        /// en una sola transacción: si un paso se rechaza, no queda guardado ninguno. Devuelve null si se guardó todo.
        /// </summary>
        Task<RechazoCreditoPersonal?> GuardarAsync(CreditoPersonalConfigViewModel config, string usuario);

        /// <summary>Agrega un plan de cuotas. Rechaza una cantidad que ya tiene plan y el medio Crédito personal eliminado.</summary>
        Task<RechazoCreditoPersonal?> AgregarPlanAsync(CuotaCreditoPersonalViewModel plan, string usuario);

        /// <summary>Agrega un perfil de clientes. Rechaza un nombre que ya existe y el medio Crédito personal eliminado.</summary>
        Task<RechazoCreditoPersonal?> AgregarPerfilAsync(PerfilCreditoViewModel perfil);
    }
}
