using Microsoft.AspNetCore.Mvc.Rendering;
using TheBuryProject.Helpers;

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

        public IEnumerable<ProveedorViewModel> Proveedores { get; set; } = new List<ProveedorViewModel>();
        /// <summary>Total del filtro aplicado (todas las páginas), no solo los de la página actual.</summary>
        public int TotalResultados { get; set; }
        public int TotalActivos { get; set; }

        /// <summary>Cuántos proveedores coinciden con la búsqueda en cada estado (filtros rápidos Activos, Inactivos y Todos).</summary>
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