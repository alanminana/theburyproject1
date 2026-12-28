using Microsoft.AspNetCore.Mvc.Rendering;

namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// ViewModel unificado para la vista de Catálogo con productos y precios.
    /// Se construye a partir de ResultadoCatalogo del servicio.
    /// </summary>
    public class CatalogoUnificadoViewModel
    {
        // ============================================
        // FILTROS (para binding del formulario)
        // ============================================

        /// <summary>
        /// Búsqueda por texto en código, nombre o descripción
        /// </summary>
        public string? SearchTerm { get; set; }

        /// <summary>
        /// Filtrar por categoría específica
        /// </summary>
        public int? CategoriaId { get; set; }

        /// <summary>
        /// Filtrar por marca específica
        /// </summary>
        public int? MarcaId { get; set; }

        /// <summary>
        /// Mostrar solo productos con stock bajo
        /// </summary>
        public bool StockBajo { get; set; }

        /// <summary>Mostrar solo productos sin stock.</summary>
        public bool Agotados { get; set; }

        /// <summary>Cantidades de los filtros rápidos.</summary>
        public ConteosCatalogo Conteos { get; set; } = new();

        /// <summary>
        /// Mostrar solo productos activos
        /// </summary>
        public bool SoloActivos { get; set; }

        /// <summary>«activos» (por defecto), «inactivos» o «todos». Ver <see cref="TheBuryProject.Helpers.EstadoActividadListado"/>.</summary>
        public string Estado { get; set; } = TheBuryProject.Helpers.EstadoActividadListado.Activos;

        /// <summary>Con «solo activos»: cuántos inactivos coinciden con los demás filtros y quedaron ocultos.</summary>
        public int InactivosOcultos { get; set; }

        /// <summary>
        /// Campo por el cual ordenar
        /// </summary>
        public string? OrderBy { get; set; }

        /// <summary>
        /// Dirección del ordenamiento (asc/desc)
        /// </summary>
        public string? OrderDirection { get; set; }

        /// <summary>
        /// Lista de precios seleccionada (null = predeterminada)
        /// </summary>
        public int? ListaPrecioId { get; set; }

        /// <summary>Lista predeterminada activa (la que usan Venta y Cotización); null si no hay ninguna.</summary>
        public int? ListaPredeterminadaId { get; set; }
        public string? ListaPredeterminadaNombre { get; set; }

        // ============================================
        // DATOS (del servicio)
        // ============================================

        /// <summary>
        /// Lista de productos filtrados con precios (usando FilaCatalogo del servicio)
        /// </summary>
        public IEnumerable<FilaCatalogo> Productos { get; set; } = new List<FilaCatalogo>();

        // ============================================
        // PAGINACIÓN DEL LISTADO DE PRODUCTOS
        // ============================================

        public const int ProductosPorPagina = 25;

        public int Pagina { get; private set; } = 1;
        public int TotalPaginas { get; private set; } = 1;

        /// <summary>Ids de todos los productos que cumplen los filtros (para «seleccionar los N resultados»).</summary>
        public IReadOnlyList<int> IdsFiltrados { get; private set; } = Array.Empty<int>();

        /// <summary>
        /// Ordena (precio vigente y comisión se resuelven después de la consulta) y deja en <see cref="Productos"/> solo la
        /// página pedida. Una página fuera de rango se ajusta al límite válido.
        /// </summary>
        public void Paginar(int pagina)
        {
            var filas = Productos.ToList();
            var ascendente = !string.Equals(OrderDirection, "desc", StringComparison.OrdinalIgnoreCase);
            Func<FilaCatalogo, decimal>? clave = OrderBy?.ToLowerInvariant() switch
            {
                // Las columnas en dólares ordenan igual que su par en pesos (el equivalente sigue al importe), cada una con su propia
                // clave para que solo el encabezado elegido lleve aria-sort.
                "precio" or "precio-usd" => f => f.PrecioActual,
                "base-usd" => f => f.PrecioBase,
                "costo-usd" => f => f.Costo,
                "comision" => f => f.ComisionPorcentaje,
                "margen" => f => f.MargenPorcentaje,
                _ => null
            };
            if (clave is not null)
                filas = (ascendente ? filas.OrderBy(clave) : filas.OrderByDescending(clave)).ThenBy(f => f.Nombre).ToList();

            IdsFiltrados = filas.Select(f => f.ProductoId).ToList();
            TotalPaginas = Math.Max(1, (int)Math.Ceiling(filas.Count / (double)ProductosPorPagina));
            Pagina = Math.Clamp(pagina, 1, TotalPaginas);
            Productos = filas.Skip((Pagina - 1) * ProductosPorPagina).Take(ProductosPorPagina).ToList();
        }

        /// <summary>Cotización con la que se muestran los equivalentes en US$ (L4, D-5); null sin cotización publicada.</summary>
        public TheBuryProject.Services.Moneda.CotizacionEquivalentes? CotizacionEquivalentes { get; private set; }

        /// <summary>
        /// Completa los equivalentes en US$ de las filas de la página (después de <see cref="Paginar"/>): precio vigente, precio base y
        /// costo (sin costo registrado no hay equivalente). No cambia ningún precio.
        /// </summary>
        public void CompletarEquivalentesUsd(TheBuryProject.Services.Moneda.CotizacionEquivalentes? cotizacion)
        {
            CotizacionEquivalentes = cotizacion;
            foreach (var fila in Productos)
            {
                fila.EquivalenteUsd = cotizacion?.EquivalenteUsd(fila.PrecioActual, fila.PrecioActualUsd);
                fila.PrecioBaseEquivalenteUsd = cotizacion?.EquivalenteUsd(fila.PrecioBase, fila.PrecioBaseUsd);
                fila.CostoEquivalenteUsd = fila.Costo > 0m ? cotizacion?.EquivalenteUsd(fila.Costo, fila.CostoUsd) : null;
            }
        }

        /// <summary>
        /// La moneda visible del usuario es USD y hay equivalentes: en la tabla, cada importe en dólares va antes que su par en pesos.
        /// </summary>
        public bool UsdPrimero { get; set; }

        /// <summary>Columnas configurables de la tabla, en su orden por defecto (ver <see cref="ColumnasCatalogo.Para"/>).</summary>
        public IReadOnlyList<ColumnaTabla> ColumnasTabla(bool puedeVerCosto) =>
            ColumnasCatalogo.Para(CotizacionEquivalentes is not null, UsdPrimero, puedeVerCosto);

        /// <summary>Alertas de stock pendientes (contador de la pestaña).</summary>
        public int AlertasPendientes { get; set; }

        /// <summary>
        /// Total de resultados encontrados
        /// </summary>
        public int TotalResultados { get; set; }

        // ============================================
        // DROPDOWNS (SelectList para la vista)
        // ============================================

        /// <summary>
        /// Lista de categorías para el filtro
        /// </summary>
        public SelectList? CategoriasFiltro { get; set; }

        /// <summary>
        /// Lista de marcas para el filtro
        /// </summary>
        public SelectList? MarcasFiltro { get; set; }

        /// <summary>
        /// Listas de precios disponibles
        /// </summary>
        public SelectList? ListasPreciosFiltro { get; set; }

        /// <summary>
        /// Nombre de la lista de precios actual
        /// </summary>
        public string ListaPrecioActualNombre { get; set; } = "Predeterminada";

        // ============================================
        // LISTAS PARA JS (acciones masivas)
        // ============================================

        /// <summary>
        /// Categorías disponibles para el JS de acciones masivas
        /// </summary>
        public IEnumerable<OpcionDropdown> Categorias { get; set; } = Enumerable.Empty<OpcionDropdown>();

        /// <summary>
        /// Categorías raíz (sin padre), para el combo "Categoría" de alta/edición de producto:
        /// no debe mezclarse con subcategorías, que se cargan aparte según la categoría elegida.
        /// </summary>
        public IEnumerable<OpcionDropdown> CategoriasRaiz { get; set; } = Enumerable.Empty<OpcionDropdown>();

        /// <summary>
        /// Marcas disponibles para el JS de acciones masivas
        /// </summary>
        public IEnumerable<OpcionDropdown> Marcas { get; set; } = Enumerable.Empty<OpcionDropdown>();

        /// <summary>
        /// Marcas raíz (sin padre), para el combo "Marca" de alta/edición de producto:
        /// no debe mezclarse con submarcas, que se cargan aparte según la marca elegida.
        /// </summary>
        public IEnumerable<OpcionDropdown> MarcasRaiz { get; set; } = Enumerable.Empty<OpcionDropdown>();

        /// <summary>
        /// Listas de precios disponibles para el JS de acciones masivas
        /// </summary>
        public IEnumerable<OpcionDropdown> ListasPrecios { get; set; } = Enumerable.Empty<OpcionDropdown>();

        // ============================================
        // MÉTRICAS
        // ============================================

        /// <summary>
        /// Total de categorías en el sistema
        /// </summary>
        public int TotalCategorias { get; set; }

        /// <summary>
        /// Total de marcas en el sistema
        /// </summary>
        public int TotalMarcas { get; set; }

        // ============================================
        // LISTADOS PARA TABS
        // ============================================

        /// <summary>
        /// Categorías completas para la pestaña de categorías
        /// </summary>
        public IEnumerable<CategoriaViewModel> CategoriasListado { get; set; } = Enumerable.Empty<CategoriaViewModel>();

        /// <summary>
        /// Marcas completas para la pestaña de marcas
        /// </summary>
        public IEnumerable<MarcaViewModel> MarcasListado { get; set; } = Enumerable.Empty<MarcaViewModel>();

        /// <summary>
        /// Productos activos
        /// </summary>
        public int ProductosActivos => Productos.Count(p => p.Activo);

        /// <summary>
        /// Productos con stock bajo o sin stock
        /// </summary>
        public int ProductosStockBajo => Productos.Count(p => p.StockCritico);

        /// <summary>
        /// Indica si hay filtros activos
        /// </summary>
        public bool TieneFiltrosActivos =>
            !string.IsNullOrEmpty(SearchTerm) ||
            CategoriaId.HasValue ||
            MarcaId.HasValue ||
            StockBajo ||
            Agotados ||
            Estado != TheBuryProject.Helpers.EstadoActividadListado.Activos;

        // ============================================
        // TABS: ALERTAS DE STOCK / MOVIMIENTOS (Fase 7)
        // ============================================

        /// <summary>
        /// Pestaña activa al renderizar (productos|categorias|marcas|alertas|movimientos).
        /// Refleja el parámetro `tab` de la querystring para que un submit de filtro dentro
        /// de Alertas/Movimientos no vuelva siempre a la pestaña Productos.
        /// </summary>
        public string TabActiva { get; set; } = "productos";

        /// <summary>
        /// True si el usuario tiene permiso (stock.viewalerts) para ver la pestaña Alertas.
        /// La pestaña y sus datos no se arman si es false.
        /// </summary>
        public bool MostrarTabAlertas { get; set; }

        /// <summary>
        /// True si el usuario tiene permiso (movimientos.view) para ver la pestaña Movimientos.
        /// La pestaña y sus datos no se arman si es false.
        /// </summary>
        public bool MostrarTabMovimientos { get; set; }

        /// <summary>
        /// Datos de la pestaña Alertas (null si <see cref="MostrarTabAlertas"/> es false o si
        /// falló su carga — ver CatalogoController.Index).
        /// </summary>
        public AlertaStockListadoPartialViewModel? AlertasPartial { get; set; }

        /// <summary>
        /// Datos de la pestaña Movimientos (null si <see cref="MostrarTabMovimientos"/> es
        /// false o si falló su carga — ver CatalogoController.Index).
        /// </summary>
        public MovimientoStockListadoPartialViewModel? MovimientosPartial { get; set; }

        // ============================================
        // FACTORY METHOD
        // ============================================

        /// <summary>
        /// Crea un ViewModel a partir del resultado del servicio y los filtros originales
        /// </summary>
        public static CatalogoUnificadoViewModel Desde(ResultadoCatalogo resultado, FiltrosCatalogo filtros)
        {
            return new CatalogoUnificadoViewModel
            {
                // Filtros (para mantener estado en formulario)
                SearchTerm = filtros.TextoBusqueda,
                CategoriaId = filtros.CategoriaId,
                MarcaId = filtros.MarcaId,
                StockBajo = filtros.SoloStockBajo,
                Agotados = filtros.SoloAgotados,
                Conteos = resultado.Conteos,
                SoloActivos = filtros.SoloActivos,
                Estado = filtros.SoloActivos ? TheBuryProject.Helpers.EstadoActividadListado.Activos
                    : filtros.SoloInactivos ? TheBuryProject.Helpers.EstadoActividadListado.Inactivos
                    : TheBuryProject.Helpers.EstadoActividadListado.Todos,
                InactivosOcultos = resultado.InactivosOcultos,
                OrderBy = filtros.OrdenarPor,
                OrderDirection = filtros.DireccionOrden,
                ListaPrecioId = resultado.ListaPrecioId,

                // Datos
                Productos = resultado.Filas,
                TotalResultados = resultado.TotalResultados,

                // Dropdowns (convertir a SelectList)
                CategoriasFiltro = new SelectList(resultado.Categorias, "Id", "Nombre", filtros.CategoriaId),
                MarcasFiltro = new SelectList(resultado.Marcas, "Id", "Nombre", filtros.MarcaId),
                ListasPreciosFiltro = new SelectList(resultado.ListasPrecios, "Id", "Nombre", resultado.ListaPrecioId),
                ListaPrecioActualNombre = resultado.ListaPrecioNombre,
                ListaPredeterminadaId = resultado.ListaPredeterminadaId,
                ListaPredeterminadaNombre = resultado.ListaPredeterminadaNombre,

                // Listas para JS de acciones masivas
                Categorias = resultado.Categorias,
                CategoriasRaiz = resultado.CategoriasRaiz,
                Marcas = resultado.Marcas,
                MarcasRaiz = resultado.MarcasRaiz,
                ListasPrecios = resultado.ListasPrecios,

                // Métricas
                TotalCategorias = resultado.TotalCategorias,
                TotalMarcas = resultado.TotalMarcas
            };
        }
    }

}
