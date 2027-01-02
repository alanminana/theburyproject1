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

    /// <summary>
    /// Un proveedor del buscador (S-04): nombre, CUIT sin formato, contacto, si está activo y si tiene asociado el producto pedido.
    /// </summary>
    public sealed record ProveedorSugerido(int Id, string Nombre, string Cuit, string? Contacto, bool Activo, bool TieneProducto);

    /// <summary>
    /// Las órdenes de compra abiertas de un proveedor (S-01, S-15): las que no están recibidas ni canceladas. «Esperando mercadería»
    /// son las ya mandadas (Enviada, Confirmada y En tránsito, también las recibidas en parte); un borrador está abierto pero no espera nada.
    /// </summary>
    public sealed record OrdenesAbiertasProveedor(int Abiertas, int EsperandoMercaderia);

    /// <summary>Resultado de desactivar o reactivar: el nombre para el aviso y si cambió algo (false: ya estaba así).</summary>
    public sealed record ProveedorCambioActividad(string RazonSocial, bool Cambio);

    /// <summary>
    /// Por qué no se puede eliminar un proveedor (S-13), en el orden en que lo controla la baja: si hay varios, cuenta el primero.
    /// </summary>
    public enum MotivoNoEliminarProveedor
    {
        /// <summary>Tiene órdenes de compra no eliminadas, de cualquier estado.</summary>
        OrdenesDeCompra,
        /// <summary>Tiene cheques sin cobrar, rechazar ni anular.</summary>
        ChequesVigentes,
        /// <summary>Tiene comprobantes no anulados con saldo: facturas sin pagar o notas de crédito sin aplicar.</summary>
        SaldoEnComprobantes,
        /// <summary>Tiene anticipos no anulados con algo sin aplicar.</summary>
        AnticiposSinAplicar,
        /// <summary>B-10 (P-45): tiene reclamos al proveedor (RMA) sin resolver ni rechazar.</summary>
        ReclamosSinResolver
    }

    /// <summary>Resultado de eliminar un proveedor: el nombre para el aviso y, si no se eliminó, por qué.</summary>
    public sealed record ProveedorBaja(string RazonSocial, MotivoNoEliminarProveedor? Motivo)
    {
        public bool Eliminado => Motivo is null;

        /// <summary>
        /// El rechazo, con el motivo. Sin <paramref name="nombre"/>, el texto de siempre de <see cref="IProveedorService.DeleteAsync"/>
        /// («No se puede eliminar el proveedor porque …»); con él, el aviso de la pantalla, que nombra al proveedor.
        /// </summary>
        public static string Rechazo(MotivoNoEliminarProveedor motivo, string? nombre = null)
        {
            var quien = nombre is null ? "el proveedor" : $"a «{nombre}»";
            var texto = motivo switch
            {
                MotivoNoEliminarProveedor.OrdenesDeCompra => $"No se puede eliminar {quien} porque tiene órdenes de compra asociadas",
                MotivoNoEliminarProveedor.ChequesVigentes => $"No se puede eliminar {quien} porque tiene cheques vigentes asociados",
                MotivoNoEliminarProveedor.SaldoEnComprobantes =>
                    $"No se puede eliminar {quien} porque tiene comprobantes con saldo pendiente o notas de crédito sin aplicar. Cancelá o aplicá esos saldos primero.",
                MotivoNoEliminarProveedor.AnticiposSinAplicar =>
                    $"No se puede eliminar {quien} porque tiene anticipos con saldo a favor sin aplicar. Aplicalos o anulalos primero.",
                MotivoNoEliminarProveedor.ReclamosSinResolver =>
                    $"No se puede eliminar {quien} porque tiene reclamos al proveedor sin resolver. Cerralos desde la devolución que los originó.",
                _ => throw new ArgumentOutOfRangeException(nameof(motivo), motivo, null)
            };
            // Los dos primeros textos de siempre no terminan en punto (las pruebas de concurrencia los comparan tal cual); el aviso, sí.
            return nombre is not null && !texto.EndsWith('.') ? texto + "." : texto;
        }
    }

    public interface IProveedorService
    {
        Task<IEnumerable<Proveedor>> GetAllAsync();
        Task<Proveedor?> GetByIdAsync(int id);
        Task CreateAsync(Proveedor proveedor);
        Task UpdateAsync(Proveedor proveedor);

        /// <summary>
        /// Baja lógica. false si el proveedor no existe; si no se puede (<see cref="MotivosParaNoEliminarAsync"/>), lanza
        /// <see cref="InvalidOperationException"/> con el motivo (<see cref="ProveedorBaja.Rechazo"/>). Lo mismo que
        /// <see cref="EliminarAsync"/>, con el rechazo como excepción.
        /// </summary>
        Task<bool> DeleteAsync(int id);

        /// <summary>
        /// La baja lógica de «Eliminar proveedor» (S-13): null si el proveedor no existe; si no, su nombre y, si no se pudo, el motivo,
        /// que se decide con las mismas condiciones que <see cref="MotivosParaNoEliminarAsync"/> y bajo el lock del proveedor.
        /// </summary>
        Task<ProveedorBaja?> EliminarAsync(int id);

        /// <summary>
        /// Por qué no se puede eliminar cada proveedor de <paramref name="ids"/> (S-13: el listado no ofrece «Eliminar» a esos). Solo
        /// trae los que no se pueden; una sola fuente con la baja, que rechaza con el mismo motivo. No controla si existen.
        /// </summary>
        Task<IReadOnlyDictionary<int, MotivoNoEliminarProveedor>> MotivosParaNoEliminarAsync(IReadOnlyCollection<int> ids);

        /// <summary>El estado y la versión de un proveedor no eliminado; null si no existe. Sin asociaciones ni órdenes.</summary>
        Task<ProveedorActividad?> GetActividadAsync(int id);

        /// <summary>
        /// Desactivar o Reactivar: cambia solo <see cref="Proveedor.Activo"/>, sin tocar los productos, marcas ni categorías asociados.
        /// Rechaza una <paramref name="rowVersion"/> vieja con <see cref="InvalidOperationException"/>. null si el proveedor no existe.
        /// </summary>
        Task<ProveedorCambioActividad?> CambiarActividadAsync(int id, bool activo, byte[] rowVersion);

        Task<bool> ExistsCuitAsync(string cuit, int? excludeId = null);

        /// <summary>
        /// La búsqueda del listado sin paginar (la usa Exportar). <paramref name="searchTerm"/> busca por razón social, nombre de
        /// fantasía, CUIT, email, contacto y teléfono; el CUIT y el teléfono, también escritos con guiones, puntos, espacios o
        /// paréntesis. <paramref name="idsPermitidos"/>: si viene, solo esos proveedores (los filtros rápidos del listado).
        /// </summary>
        Task<IEnumerable<Proveedor>> SearchAsync(
            string? searchTerm = null,
            bool soloActivos = false,
            string? orderBy = null,
            string? orderDirection = "asc",
            IReadOnlyCollection<int>? idsPermitidos = null);

        /// <summary>
        /// Misma búsqueda que <see cref="SearchAsync"/>, pero devuelve una sola página y los totales del filtro completo.
        /// <paramref name="activo"/>: true solo activos, false solo inactivos, null todos. <paramref name="idsPermitidos"/>: si
        /// viene, solo esos proveedores, y los totales cuentan solo a ellos (S-15: «Con deuda vencida» y «Con órdenes esperando»
        /// filtran sobre todas las páginas).
        /// </summary>
        Task<ProveedorPaginaResultado> SearchPagedAsync(
            string? searchTerm,
            bool? activo,
            string? orderBy,
            string? orderDirection,
            int pageNumber,
            int pageSize,
            IReadOnlyCollection<int>? idsPermitidos = null);

        /// <summary>
        /// S-04: los proveedores del buscador que reemplaza al desplegable. Busca por razón social, nombre de fantasía, contacto y CUIT
        /// (con o sin guiones, puntos o espacios). Primero los que tienen asociado <paramref name="productoId"/> (si viene), después
        /// los activos y por nombre. Con <paramref name="soloActivos"/> deja afuera a los inactivos. Menos de 2 letras o números no
        /// busca. <paramref name="cantidad"/> va de 1 a 20.
        /// </summary>
        Task<IReadOnlyList<ProveedorSugerido>> BuscarParaElegirAsync(
            string? texto, bool soloActivos, int? productoId, int cantidad, CancellationToken cancellationToken = default);

        /// <summary>
        /// Obtiene los productos asociados a un proveedor (relaciones activas, no eliminadas).
        /// </summary>
        Task<List<ProveedorProducto>> GetProductosProveedorAsync(int proveedorId);

        /// <summary>
        /// Las órdenes abiertas de varios proveedores en una lectura (S-01, S-15). Solo trae a los que tienen alguna;
        /// <paramref name="proveedorIds"/> nulo = todos.
        /// </summary>
        Task<IReadOnlyDictionary<int, OrdenesAbiertasProveedor>> ObtenerOrdenesAbiertasAsync(IReadOnlyCollection<int>? proveedorIds = null);

        /// <summary>
        /// Obtiene los productos activos y no eliminados de un proveedor, proyectados como DTOs.
        /// </summary>
        Task<List<ProductoProveedorDto>> GetProductosActivosProveedorAsync(int proveedorId);

        /// <summary>
        /// S-07: suma un producto a los del proveedor («Agregarlo a sus productos» en el formulario de la orden de compra), sin tocar sus
        /// demás productos, marcas ni categorías (no pasa por <see cref="UpdateAsync"/>). Idempotente: si ya estaba, no cambia nada
        /// (<see cref="ProveedorProductoAsociado.Cambio"/> en false). null si el proveedor o el producto no existen; un producto
        /// inactivo se rechaza con <see cref="InvalidOperationException"/>.
        /// </summary>
        Task<ProveedorProductoAsociado?> AsociarProductoAsync(int proveedorId, int productoId);
    }

    /// <summary>Resultado de asociar un producto a un proveedor: los nombres para el aviso y si cambió algo (false: ya estaba).</summary>
    public sealed record ProveedorProductoAsociado(string Proveedor, string Producto, bool Cambio);
}