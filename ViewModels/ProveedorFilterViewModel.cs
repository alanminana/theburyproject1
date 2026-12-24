using Microsoft.AspNetCore.Mvc.Rendering;

namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// ViewModel para búsqueda y filtros de proveedores
    /// </summary>
    public class ProveedorFilterViewModel
    {
        public string? SearchTerm { get; set; }
        /// <summary>Los proveedores inactivos no se listan salvo que se pidan.</summary>
        public bool MostrarInactivos { get; set; }

        /// <summary>Lista solo los inactivos.</summary>
        public bool SoloInactivos { get; set; }
        public string? OrderBy { get; set; }
        public string? OrderDirection { get; set; }

        public IEnumerable<ProveedorViewModel> Proveedores { get; set; } = new List<ProveedorViewModel>();
        /// <summary>Total del filtro aplicado (todas las páginas), no solo los de la página actual.</summary>
        public int TotalResultados { get; set; }
        public int TotalActivos { get; set; }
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