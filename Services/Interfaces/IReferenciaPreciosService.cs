using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Services.Interfaces
{
    public interface IReferenciaPreciosService
    {
        Task<PaginaProductosUsd> ListarProductosAsync(string? busqueda, int pagina, CancellationToken cancellationToken = default);

        Task<Producto?> ObtenerProductoAsync(int id, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<ProductoPrecioLista>> ObtenerPreciosDeListaAsync(int productoId, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<ServicioVentaPrecio>> ObtenerServiciosAsync(CancellationToken cancellationToken = default);

        Task<ResultadoOperacionDolar> GuardarProductoAsync(
            int id, ValoresProductoUsd valores, bool puedeEditarCostoEnvio, byte[] rowVersion, string token, string usuario,
            CancellationToken cancellationToken = default);

        Task<ResultadoOperacionDolar> GuardarPrecioListaAsync(
            int filaId, decimal precioUsd, decimal costoUsd, byte[] rowVersion, string token, string usuario,
            CancellationToken cancellationToken = default);

        Task<ResultadoOperacionDolar> GuardarServicioAsync(
            int id, decimal precioUsd, decimal costoUsd, byte[] rowVersion, string token,
            CancellationToken cancellationToken = default);
    }
}
