using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Interfaces
{
    public interface IOrdenCompraService
    {
        Task<IEnumerable<OrdenCompra>> GetAllAsync();
        Task<OrdenCompra?> GetByIdAsync(int id);
        Task<OrdenCompra> CreateAsync(OrdenCompra ordenCompra);
        Task<OrdenCompra> UpdateAsync(OrdenCompra ordenCompra);
        Task<bool> DeleteAsync(int id);
        /// <summary>
        /// Una página del listado (<see cref="OrdenCompraService.TamanoPaginaListado"/> órdenes), con los conteos de los filtros
        /// rápidos y el total sin canceladas de todo lo filtrado.
        /// </summary>
        Task<OrdenesCompraPagina> SearchAsync(OrdenCompraFilterViewModel? filtro = null);
        Task<IEnumerable<OrdenCompra>> GetByProveedorIdAsync(int proveedorId);
        Task<bool> CambiarEstadoAsync(int id, EstadoOrdenCompra nuevoEstado);
        Task<bool> NumeroOrdenExisteAsync(string numero, int? excludeId = null);
        Task<string> GenerarNumeroOrdenAsync();
        Task<decimal> CalcularTotalOrdenAsync(int ordenId);

        Task<OrdenCompra> RecepcionarAsync(int ordenId, byte[] rowVersion, List<RecepcionDetalleViewModel> detallesRecepcion);
    }
}