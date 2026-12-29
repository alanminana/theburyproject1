using Microsoft.AspNetCore.Mvc.ModelBinding;
using TheBuryProject.Helpers;

namespace TheBuryProject.ViewModels
{
    public class ClienteFilterViewModel
    {
        private int _pageNumber = 1;
        private int _pageSize = 25;

        public string? SearchTerm { get; set; }
        public string? TipoDocumento { get; set; }

        /// <summary>«activos» (por defecto), «inactivos» o «todos». Ver <see cref="EstadoActividadListado"/>.</summary>
        public string? Estado { get; set; }

        public string EstadoEfectivo => EstadoActividadListado.Normalizar(Estado);

        /// <summary>Lo que recibe la búsqueda: true solo activos, false solo inactivos, null todos.</summary>
        public bool? SoloActivos => EstadoActividadListado.FiltroActivo(Estado);

        public bool? ConCreditosActivos { get; set; }
        public decimal? PuntajeMinimo { get; set; }

        /// <summary>Franja de riesgo a filtrar: "bajo" | "medio" | "alto". Ver ClienteHelper.</summary>
        public string? NivelRiesgoFiltro { get; set; }

        public string? OrderBy { get; set; }
        public string? OrderDirection { get; set; }

        /// <summary>Página actual (1-based). Valores menores a 1 se normalizan a 1.</summary>
        public int PageNumber
        {
            get => _pageNumber;
            set => _pageNumber = value < 1 ? 1 : value;
        }

        /// <summary>Cantidad de resultados por página. Acotado a [1, 100].</summary>
        public int PageSize
        {
            get => _pageSize;
            set => _pageSize = value < 1 ? 25 : Math.Min(value, 100);
        }

        // Resultados
        public IEnumerable<ClienteViewModel> Clientes { get; set; } = new List<ClienteViewModel>();
        public int TotalResultados { get; set; }

        /// <summary>
        /// Con el estado por defecto y ningún activo en el resultado: cuántos inactivos coinciden con los demás filtros, para
        /// que el listado vacío no diga «No hay clientes» cuando solo están ocultos. Lo arma el servidor.
        /// </summary>
        [BindNever]
        public int InactivosOcultos { get; set; }

        /// <summary>Cantidades de los filtros rápidos (Activos, Inactivos, Todos) con la misma búsqueda. Las arma el servidor.</summary>
        [BindNever]
        public int ConteoActivos { get; set; }

        [BindNever]
        public int ConteoTodos { get; set; }

        public int ConteoInactivos => Math.Max(0, ConteoTodos - ConteoActivos);

        /// <summary>Clientes de la página marcados como posible duplicado (lo arma el servidor; no viene del filtro).</summary>
        [BindNever]
        public IReadOnlySet<int> PosiblesDuplicados { get; set; } = new HashSet<int>();
    }
}
