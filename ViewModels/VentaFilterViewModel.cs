using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.ViewModels
{
    /// <summary>Filtros rápidos del listado de ventas (Helpers/ListadoVentas).</summary>
    public enum VistaVentas
    {
        Todas = 0,
        PorAutorizar = 1,
        Presupuestos = 2,
        PorEntregar = 3
    }

    // VENTA-UI-04B: hereda PageNumber/PageSize de PaginationViewModel para la
    // paginación server-rendered de la pestaña Operaciones de Venta/Index. No afecta
    // AplicarFiltros (VentaService.cs) ni a ClienteController.Details, que solo leen
    // los campos de filtro propios de esta clase.
    public class VentaFilterViewModel : PaginationViewModel
    {
        /// <summary>Número de venta, o nombre, apellido o documento del cliente. Con varias palabras, tienen que estar todas.</summary>
        [Display(Name = "Buscar")]
        public string? Buscar { get; set; }

        /// <summary>Filtro rápido elegido. Lo aplica el listado sobre lo que devuelve el servicio, no la consulta.</summary>
        public VistaVentas Vista { get; set; }

        [Display(Name = "Cliente")]
        public int? ClienteId { get; set; }

        [Display(Name = "Número")]
        public string? Numero { get; set; }

        [Display(Name = "Desde")]
        [DataType(DataType.Date)]
        public DateTime? FechaDesde { get; set; }

        [Display(Name = "Hasta")]
        [DataType(DataType.Date)]
        public DateTime? FechaHasta { get; set; }

        [Display(Name = "Estado")]
        public EstadoVenta? Estado { get; set; }

        [Display(Name = "Tipo de Pago")]
        public TipoPago? TipoPago { get; set; }

        [Display(Name = "Estado de Autorización")]
        public EstadoAutorizacionVenta? EstadoAutorizacion { get; set; }

        [Display(Name = "Estado de envío")]
        public EstadoEnvio? EstadoEnvio { get; set; }
    }
}