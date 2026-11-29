using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Interfaces
{
    public sealed record MovimientoStockCostoLinea(
        int ProductoId,
        decimal Cantidad,
        string? Referencia,
        decimal CostoUnitario,
        string? FuenteCosto,
        decimal CostoTotal = 0m)
    {
        /// <summary>Costo congelado en la venta; en cero significa que la venta no lo registró.</summary>
        public const string FuenteSnapshotDeVenta = "VentaDetalleSnapshot";

        /// <summary>Costo de lo devuelto cuando parte de las unidades vendidas no tenía costo registrado.</summary>
        public const string FuenteCostoParcial = "CostoParcialRegistrado";

        public const string FuenteSinCostoRegistrado = "SinCostoRegistrado";
    };

    /// <summary>
    /// Servicio centralizado para gestión de movimientos y stock.
    /// </summary>
    public interface IMovimientoStockService
    {
        // Obtener movimientos
        Task<IEnumerable<MovimientoStock>> GetAllAsync();
        Task<MovimientoStock?> GetByIdAsync(int id);
        Task<IEnumerable<MovimientoStock>> GetByProductoIdAsync(int productoId);
        Task<IEnumerable<MovimientoStock>> GetByOrdenCompraIdAsync(int ordenCompraId);
        Task<IEnumerable<MovimientoStock>> GetByTipoAsync(TipoMovimiento tipo);
        Task<IEnumerable<MovimientoStock>> GetByFechaRangoAsync(DateTime fechaDesde, DateTime fechaHasta);
        Task<IEnumerable<MovimientoStock>> SearchAsync(
            int? productoId = null,
            TipoMovimiento? tipo = null,
            DateTime? fechaDesde = null,
            DateTime? fechaHasta = null,
            string? orderBy = null,
            string? orderDirection = "desc");

        /// <summary>
        /// Igual que <see cref="SearchAsync"/> pero paginado (Skip/Take) — devuelve además el
        /// total de registros y los agregados (entradas/salidas/ajustes) sobre el filtro
        /// completo, no solo la página.
        /// </summary>
        Task<(IEnumerable<MovimientoStock> Items, int Total, decimal TotalEntradas, decimal TotalSalidas, int TotalAjustes)> SearchPaginadoAsync(
            int? productoId = null,
            TipoMovimiento? tipo = null,
            DateTime? fechaDesde = null,
            DateTime? fechaHasta = null,
            string? orderBy = null,
            string? orderDirection = "desc",
            int pageNumber = 1,
            int pageSize = 20);

        // Crear movimiento (genérico)
        Task<MovimientoStock> CreateAsync(MovimientoStock movimiento);

        /// <summary>
        /// Registrar ajuste con transacción y usuario real.
        /// </summary>
        Task<MovimientoStock> RegistrarAjusteAsync(
            int productoId,
            TipoMovimiento tipo,
            decimal cantidad,
            string? referencia,
            string motivo,
            string? usuarioActual = null,
            int? ordenCompraId = null,
            Guid? requestId = null);

        /// <summary>
        /// Registrar múltiples entradas de stock en un solo SaveChanges.
        /// Útil para recepciones de orden de compra u operaciones batch donde
        /// se requiere crear un movimiento por ítem y actualizar stock por producto.
        /// </summary>
        Task<List<MovimientoStock>> RegistrarEntradasAsync(
            List<(int productoId, decimal cantidad, string? referencia)> entradas,
            string motivo,
            string? usuarioActual = null,
            int? ordenCompraId = null,
            IReadOnlyList<MovimientoStockCostoLinea>? costos = null);

        /// <summary>
        /// Registrar múltiples salidas de stock en un solo SaveChanges.
        /// Valida stock suficiente por producto considerando el total del batch.
        /// </summary>
        Task<List<MovimientoStock>> RegistrarSalidasAsync(
            List<(int productoId, decimal cantidad, string? referencia)> salidas,
            string motivo,
            string? usuarioActual = null,
            IReadOnlyList<MovimientoStockCostoLinea>? costos = null);

        /// <summary>
        /// Validar disponibilidad de stock.
        /// </summary>
        Task<bool> HayStockDisponibleAsync(int productoId, decimal cantidad);

        /// <summary>
        /// Validar cantidad sea positiva.
        /// </summary>
        Task<(bool Valido, string Mensaje)> ValidarCantidadAsync(decimal cantidad);
    }
}
