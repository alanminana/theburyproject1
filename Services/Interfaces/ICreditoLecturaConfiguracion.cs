using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Interfaces
{
    /// <summary>
    /// Lectura de un crédito para el asistente de ventas (fase 4): a diferencia de <see cref="ICreditoService.GetByIdAsync"/>, que todavía no ve
    /// créditos en dólares hasta que se adapten las pantallas de crédito (4.3), esta también devuelve el crédito en dólares de la venta que se
    /// está otorgando, para poder configurarlo, confirmarlo o mostrarlo.
    /// </summary>
    public interface ICreditoLecturaConfiguracion
    {
        Task<CreditoViewModel?> ObtenerParaConfiguracionAsync(int id);
    }
}
