using Microsoft.AspNetCore.Mvc.Rendering;
using TheBuryProject.Helpers;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// ViewModel para búsqueda y filtros de proveedores
    /// </summary>
    public class ProveedorFilterViewModel
    {
        public string? SearchTerm { get; set; }

        /// <summary>«activos» (por defecto), «inactivos» o «todos». Ver <see cref="EstadoActividadListado"/>.</summary>
        public string? Estado { get; set; }

        public string EstadoEfectivo => EstadoActividadListado.Normalizar(Estado);
        public string? OrderBy { get; set; }
        public string? OrderDirection { get; set; }

        /// <summary>
        /// S-15: con <c>cuentasporpagar.view</c> el listado muestra «Le debés» y el filtro rápido «Con deuda vencida». Sin el permiso,
        /// false: ni la columna ni el filtro, y el servidor no consulta la deuda.
        /// </summary>
        public bool VeDeuda { get; set; }

        /// <summary>Con <c>ordenescompra.view</c>: la columna «Órdenes abiertas» y el filtro rápido «Con órdenes esperando».</summary>
        public bool VeOrdenes { get; set; }

        /// <summary>
        /// Filtro rápido (parámetro <c>conDeudaVencida</c>): solo los proveedores con facturas vencidas sin pagar. Ya viene en false
        /// sin <see cref="VeDeuda"/>: sin el permiso, el parámetro se ignora.
        /// </summary>
        public bool ConDeudaVencida { get; set; }

        /// <summary>
        /// Filtro rápido (parámetro <c>conOrdenesEsperando</c>): solo los proveedores con órdenes ya mandadas que todavía no llegaron.
        /// Ya viene en false sin <see cref="VeOrdenes"/>.
        /// </summary>
        public bool ConOrdenesEsperando { get; set; }

        /// <summary>Cuántos proveedores de la búsqueda y el estado elegido tiene cada filtro rápido (no depende del filtro rápido elegido).</summary>
        public int ConteoDeudaVencida { get; set; }
        public int ConteoOrdenesEsperando { get; set; }

        /// <summary>
        /// «Le debés» por proveedor (<c>ICuentaPorPagarService.ObtenerDeudaPorProveedorAsync</c>): el que no está no debe nada. Vacío
        /// sin <see cref="VeDeuda"/>.
        /// </summary>
        public IReadOnlyDictionary<int, DeudaConProveedor> Deudas { get; set; } = new Dictionary<int, DeudaConProveedor>();

        /// <summary>Las órdenes abiertas por proveedor: el que no está no tiene ninguna. Vacío sin <see cref="VeOrdenes"/>.</summary>
        public IReadOnlyDictionary<int, OrdenesAbiertasProveedor> OrdenesAbiertas { get; set; } = new Dictionary<int, OrdenesAbiertasProveedor>();

        public IEnumerable<ProveedorViewModel> Proveedores { get; set; } = new List<ProveedorViewModel>();
        /// <summary>Total del filtro aplicado (todas las páginas), no solo los de la página actual.</summary>
        public int TotalResultados { get; set; }
        public int TotalActivos { get; set; }

        /// <summary>
        /// Cuántos proveedores coinciden con la búsqueda y el filtro rápido elegido en cada estado («Mostrar», en «Más filtros»:
        /// Activos, Inactivos y Todos).
        /// </summary>
        public int ConteoTodos { get; set; }
        public int ConteoActivos { get; set; }
        public int ConteoInactivos => ConteoTodos - ConteoActivos;

        /// <summary>
        /// Con el estado por defecto y ningún activo en el resultado: cuántos inactivos coinciden con la búsqueda, para que el
        /// listado vacío no diga «Todavía no cargaste proveedores» cuando solo están ocultos.
        /// </summary>
        public int InactivosOcultos { get; set; }
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 25;

        /// <summary>
        /// La consulta del listado falló: la vista muestra un error persistente con «Reintentar», no el estado vacío
        /// («Todavía no cargaste proveedores»), que haría creer que no hay datos.
        /// </summary>
        public bool ErrorCarga { get; set; }

        // Asociaciones para el modal de creación
        public List<SelectListItem> CategoriasDisponibles { get; set; } = new();
        public List<SelectListItem> MarcasDisponibles { get; set; } = new();
        public List<SelectListItem> ProductosDisponibles { get; set; } = new();

        // JSON enriquecido para el product picker (incluye marca y categoría)
        public string ProductosPickerJson { get; set; } = "[]";
    }
}