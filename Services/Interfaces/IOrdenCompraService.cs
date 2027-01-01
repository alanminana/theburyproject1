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
        /// <summary>
        /// <paramref name="rowVersion"/>: la versión de la orden que tenía la pantalla. Si viene y la orden cambió desde entonces, se rechaza
        /// con «La orden fue modificada por otro usuario…». Sin ella no se controla versión.
        /// </summary>
        Task<bool> CambiarEstadoAsync(int id, EstadoOrdenCompra nuevoEstado, byte[]? rowVersion = null);
        Task<bool> NumeroOrdenExisteAsync(string numero, int? excludeId = null);
        Task<string> GenerarNumeroOrdenAsync();
        Task<decimal> CalcularTotalOrdenAsync(int ordenId);

        Task<OrdenCompra> RecepcionarAsync(int ordenId, byte[] rowVersion, List<RecepcionDetalleViewModel> detallesRecepcion);

        /// <summary>
        /// Solo lectura: los comprobantes vigentes de Cuentas por pagar (ni anulados ni borrados) vinculados a las órdenes
        /// <paramref name="ordenIds"/>, con su saldo. La ficha y el listado de la orden los muestran (S-05); quién los ve lo decide la pantalla.
        /// </summary>
        Task<IReadOnlyList<ComprobanteDeOrdenCompra>> ObtenerComprobantesAsync(IReadOnlyCollection<int> ordenIds);
    }
}