using Microsoft.AspNetCore.Mvc.Rendering;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// Cuántas órdenes hay en cada filtro rápido, con los demás filtros aplicados. «Para facturar» no es un estado: se cuenta aparte
    /// (OrdenCompraService.SearchAsync).
    /// </summary>
    public sealed record ConteosOrdenesCompra(int Todas, int PorEnviar, int Esperando, int Recibidas, int Canceladas, int ParaFacturar = 0)
    {
        public int De(VistaOrdenesCompra vista) => vista switch
        {
            VistaOrdenesCompra.PorEnviar => PorEnviar,
            VistaOrdenesCompra.Esperando => Esperando,
            VistaOrdenesCompra.Recibidas => Recibidas,
            VistaOrdenesCompra.Canceladas => Canceladas,
            VistaOrdenesCompra.ParaFacturar => ParaFacturar,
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

        /// <summary>Razón social del proveedor elegido en el filtro «Proveedor» (su buscador y su «×»); null si no hay.</summary>
        public string? ProveedorFiltroNombre { get; init; }

        public IEnumerable<SelectListItem> Marcas { get; init; } = [];

        /// <summary>
        /// Lo que cada orden de la página tiene en Cuentas por pagar, por id de orden. Null para quien no ve Cuentas por pagar: la fila
        /// no ofrece «Cargar factura» ni «Pagar», y el filtro «Para facturar» no se muestra.
        /// </summary>
        public IReadOnlyDictionary<int, FacturacionOrdenCompra>? Facturacion { get; init; }
    }
}
