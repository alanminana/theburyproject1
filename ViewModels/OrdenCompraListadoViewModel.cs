using Microsoft.AspNetCore.Mvc.Rendering;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.ViewModels
{
    /// <summary>Cuántas órdenes hay en cada filtro rápido, con los demás filtros aplicados.</summary>
    public sealed record ConteosOrdenesCompra(int Todas, int PorEnviar, int Esperando, int Recibidas, int Canceladas)
    {
        public int De(VistaOrdenesCompra vista) => vista switch
        {
            VistaOrdenesCompra.PorEnviar => PorEnviar,
            VistaOrdenesCompra.Esperando => Esperando,
            VistaOrdenesCompra.Recibidas => Recibidas,
            VistaOrdenesCompra.Canceladas => Canceladas,
            _ => Todas
        };
    }

    /// <summary>
    /// Una página del listado de órdenes de compra (IOrdenCompraService.SearchAsync). <see cref="TotalSinCanceladas"/> suma todo lo
    /// filtrado, no solo la página, y deja afuera las canceladas: el mismo criterio que el total de órdenes de la ficha del proveedor.
    /// </summary>
    public sealed record OrdenesCompraPagina(
        IReadOnlyList<OrdenCompra> Items,
        int Total,
        int Pagina,
        int TamanoPagina,
        decimal TotalSinCanceladas,
        ConteosOrdenesCompra Conteos);

    /// <summary>Modelo de la pantalla del listado y de su región de resultados (_OrdenesResultados).</summary>
    public sealed class OrdenCompraListadoViewModel
    {
        public OrdenCompraFilterViewModel Filtro { get; init; } = new();
        public PaginatedResult<OrdenCompraViewModel> Pagina { get; init; } = new() { PageNumber = 1, PageSize = 25 };
        public ConteosOrdenesCompra Conteos { get; init; } = new(0, 0, 0, 0, 0);
        public decimal TotalSinCanceladas { get; init; }

        /// <summary>Razón social del proveedor cuando el listado es la pestaña «Órdenes» de su ficha.</summary>
        public string? ProveedorEnContexto { get; init; }

        public IEnumerable<SelectListItem> Proveedores { get; init; } = [];
        public IEnumerable<SelectListItem> Marcas { get; init; } = [];
    }
}
