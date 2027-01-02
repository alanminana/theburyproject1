using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.ViewModels
{
    public class OrdenCompraFilterViewModel
    {
        [Display(Name = "Buscar")]
        [StringLength(100, ErrorMessage = "La búsqueda no puede tener más de 100 caracteres")]
        public string? SearchTerm { get; set; }

        [Display(Name = "Proveedor")]
        public int? ProveedorId { get; set; }

        /// <summary>
        /// El listado es la pestaña «Órdenes de compra» de la ficha del proveedor (<c>_ProveedorContexto</c>): con
        /// <see cref="ProveedorId"/>, el proveedor es el contexto de la pantalla y no un filtro. Sin esto, <see cref="ProveedorId"/> es
        /// el filtro «Proveedor» del listado general, que conserva su barra, su selector y su «×» (descubrimiento, parte 1, §8.1).
        /// </summary>
        public bool FichaProveedor { get; set; }

        [Display(Name = "Marca")]
        public int? MarcaId { get; set; }

        [Display(Name = "Producto")]
        [StringLength(100, ErrorMessage = "El producto no puede tener más de 100 caracteres")]
        public string? ProductoTerm { get; set; }

        [Display(Name = "Estado")]
        public EstadoOrdenCompra? Estado { get; set; }

        [Display(Name = "Desde")]
        [DataType(DataType.Date)]
        public DateTime? FechaDesde { get; set; }

        [Display(Name = "Hasta")]
        [DataType(DataType.Date)]
        public DateTime? FechaHasta { get; set; }

        [Display(Name = "Ordenar por")]
        public string? OrderBy { get; set; }

        [Display(Name = "Dirección")]
        public string OrderDirection { get; set; } = "desc";

        /// <summary>Filtro rápido del listado (los enlaces de arriba de la tabla).</summary>
        public VistaOrdenesCompra Vista { get; set; } = VistaOrdenesCompra.Todas;

        /// <summary>Solo las que esperan mercadería y ya pasaron su fecha de entrega.</summary>
        [Display(Name = "Entrega vencida")]
        public bool SoloVencidas { get; set; }

        public int PageNumber { get; set; } = 1;
    }

    /// <summary>Filtros rápidos del listado de órdenes de compra.</summary>
    public enum VistaOrdenesCompra
    {
        Todas,
        /// <summary>Borrador: falta mandársela al proveedor.</summary>
        PorEnviar,
        /// <summary>Enviada, Confirmada o En tránsito: falta recibir la mercadería.</summary>
        Esperando,
        Recibidas,
        Canceladas,
        /// <summary>Llegó mercadería (toda o una parte) y no tiene comprobante vigente en Cuentas por pagar. Solo con cuentasporpagar.view.</summary>
        ParaFacturar
    }
}