using TheBuryProject.Models.Entities;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Interfaces
{
    /// <summary>Una página de proveedores con los totales del filtro aplicado (no de la página).</summary>
    public sealed record ProveedorPaginaResultado(
        IReadOnlyList<Proveedor> Items,
        int Total,
        int TotalActivos,
        int PageNumber);

    /// <summary>Si el proveedor está activo y la versión que vio la persona: «Desactivar» o «Reactivar» la mandan de vuelta.</summary>
    public sealed record ProveedorActividad(bool Activo, byte[] RowVersion);

    /// <summary>Resultado de desactivar o reactivar: el nombre para el aviso y si cambió algo (false: ya estaba así).</summary>
    public sealed record ProveedorCambioActividad(string RazonSocial, bool Cambio);

    public interface IProveedorService
    {
        Task<IEnumerable<Proveedor>> GetAllAsync();
        Task<Proveedor?> GetByIdAsync(int id);
        Task CreateAsync(Proveedor proveedor);
        Task UpdateAsync(Proveedor proveedor);
        Task<bool> DeleteAsync(int id);

        /// <summary>El estado y la versión de un proveedor no eliminado; null si no existe. Sin asociaciones ni órdenes.</summary>
        Task<ProveedorActividad?> GetActividadAsync(int id);

        /// <summary>
        /// Desactivar o Reactivar: cambia solo <see cref="Proveedor.Activo"/>, sin tocar los productos, marcas ni categorías asociados.
        /// Rechaza una <paramref name="rowVersion"/> vieja con <see cref="InvalidOperationException"/>. null si el proveedor no existe.
        /// </summary>
        Task<ProveedorCambioActividad?> CambiarActividadAsync(int id, bool activo, byte[] rowVersion);

        Task<bool> ExistsCuitAsync(string cuit, int? excludeId = null);
        Task<IEnumerable<Proveedor>> SearchAsync(
            string? searchTerm = null,
            bool soloActivos = false,
            string? orderBy = null,
            string? orderDirection = "asc");

        /// <summary>
        /// Misma búsqueda que <see cref="SearchAsync"/>, pero devuelve una sola página y los totales del filtro completo.
        /// <paramref name="activo"/>: true solo activos, false solo inactivos, null todos.
        /// </summary>
        Task<ProveedorPaginaResultado> SearchPagedAsync(
            string? searchTerm,
            bool? activo,
            string? orderBy,
            string? orderDirection,
            int pageNumber,
            int pageSize);

        /// <summary>
        /// Obtiene los productos asociados a un proveedor (relaciones activas, no eliminadas).
        /// </summary>
        Task<List<ProveedorProducto>> GetProductosProveedorAsync(int proveedorId);

        /// <summary>
        /// Obtiene los productos activos y no eliminados de un proveedor, proyectados como DTOs.
        /// </summary>
        Task<List<ProductoProveedorDto>> GetProductosActivosProveedorAsync(int proveedorId);
    }
}