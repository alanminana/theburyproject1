using System.Globalization;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// El filtro de cada listado tal como llega en su dirección (Clientes, Proveedores, Catálogo): «Importar / Exportar» lo pasa
    /// sin cambios, así la planilla trae exactamente lo que muestra el listado.
    /// </summary>
    public sealed class FiltroPlanilla
    {
        public string? SearchTerm { get; set; }
        public string? OrderBy { get; set; }
        public string? OrderDirection { get; set; }

        /// <summary>Clientes, proveedores y productos: «activos» (por defecto), «inactivos» o «todos», como el listado.</summary>
        public string? Estado { get; set; }

        // Clientes.
        public string? TipoDocumento { get; set; }
        public bool? ConCreditosActivos { get; set; }
        public decimal? PuntajeMinimo { get; set; }
        public string? NivelRiesgoFiltro { get; set; }

        // Proveedores: los filtros rápidos del listado (S-15). Cada uno exige su permiso, como en el listado: sin él, PlanillasController
        // lo borra antes de usar el filtro y la deuda o las órdenes ni se consultan.
        /// <summary>Solo los proveedores con facturas vencidas sin pagar (<c>cuentasporpagar.view</c>).</summary>
        public bool? ConDeudaVencida { get; set; }

        /// <summary>Solo los proveedores con órdenes ya mandadas que todavía no llegaron (<c>ordenescompra.view</c>).</summary>
        public bool? ConOrdenesEsperando { get; set; }

        // Catálogo (productos y listas de precios).
        public int? CategoriaId { get; set; }
        public int? MarcaId { get; set; }
        public bool StockBajo { get; set; }
        public bool Agotados { get; set; }
        public int? ListaPrecioId { get; set; }

        /// <summary>Clientes, proveedores y productos: true solo activos, false solo inactivos, null todos.</summary>
        public bool? Activo => EstadoActividadListado.FiltroActivo(Estado);

        /// <summary>El filtro en palabras, para la pantalla y la auditoría (sin el texto buscado: puede ser un nombre o un documento).</summary>
        public IReadOnlyList<string> Descripcion(EntidadMaestra entidad)
        {
            var partes = new List<string>();
            if (!string.IsNullOrWhiteSpace(SearchTerm))
                partes.Add("con una búsqueda");
            if (FiltraPorEstado(entidad))
                partes.Add(Activo switch { true => "solo activos", false => "solo inactivos", null => "activos e inactivos" });
            if (entidad == EntidadMaestra.Cliente)
            {
                if (!string.IsNullOrWhiteSpace(TipoDocumento)) partes.Add("por tipo de documento");
                if (ConCreditosActivos == true) partes.Add("con créditos activos");
                if (PuntajeMinimo.HasValue || !string.IsNullOrWhiteSpace(NivelRiesgoFiltro)) partes.Add("por calificación");
            }
            if (entidad == EntidadMaestra.Proveedor)
            {
                if (ConDeudaVencida == true) partes.Add("con deuda vencida");
                if (ConOrdenesEsperando == true) partes.Add("con órdenes esperando");
            }
            if (entidad == EntidadMaestra.Producto)
            {
                if (CategoriaId.HasValue) partes.Add("de una categoría");
                if (MarcaId.HasValue) partes.Add("de una marca");
                if (StockBajo) partes.Add("con stock bajo");
                if (Agotados) partes.Add("agotados");
            }
            return partes;
        }

        /// <summary>
        /// El filtro como parámetros de dirección (solo lo que no es el valor por defecto), con los mismos nombres que el listado:
        /// sirve para las descargas y para volver al listado tal como estaba.
        /// </summary>
        public Dictionary<string, string?> Ruta(EntidadMaestra entidad)
        {
            var ruta = new Dictionary<string, string?>();
            void Poner(string clave, string? valor)
            {
                if (!string.IsNullOrWhiteSpace(valor))
                    ruta[clave] = valor.Trim();
            }
            static string Si(bool valor) => valor ? "true" : string.Empty;
            static string? Numero(decimal? valor) => valor?.ToString(CultureInfo.InvariantCulture);
            static string? Entero(int? valor) => valor?.ToString(CultureInfo.InvariantCulture);

            Poner(nameof(SearchTerm), SearchTerm);
            Poner(nameof(OrderBy), OrderBy);
            Poner(nameof(OrderDirection), OrderDirection);
            if (FiltraPorEstado(entidad) && !EstadoActividadListado.EsPorDefecto(Estado))
                Poner(nameof(Estado), EstadoActividadListado.Normalizar(Estado));
            if (entidad == EntidadMaestra.Cliente)
            {
                Poner(nameof(TipoDocumento), TipoDocumento);
                Poner(nameof(ConCreditosActivos), ConCreditosActivos?.ToString().ToLowerInvariant());
                Poner(nameof(PuntajeMinimo), Numero(PuntajeMinimo));
                Poner(nameof(NivelRiesgoFiltro), NivelRiesgoFiltro);
            }
            if (entidad == EntidadMaestra.Proveedor)
            {
                Poner(nameof(ConDeudaVencida), Si(ConDeudaVencida == true));
                Poner(nameof(ConOrdenesEsperando), Si(ConOrdenesEsperando == true));
            }
            if (entidad == EntidadMaestra.Producto)
            {
                Poner(nameof(CategoriaId), Entero(CategoriaId));
                Poner(nameof(MarcaId), Entero(MarcaId));
                Poner(nameof(StockBajo), Si(StockBajo));
                Poner(nameof(Agotados), Si(Agotados));
                Poner(nameof(ListaPrecioId), Entero(ListaPrecioId));
            }
            return ruta;
        }

        /// <summary>Los listados con el filtro «Estado»: Clientes, Proveedores y el Catálogo de productos.</summary>
        private static bool FiltraPorEstado(EntidadMaestra entidad) =>
            entidad is EntidadMaestra.Cliente or EntidadMaestra.Proveedor or EntidadMaestra.Producto;
    }

    /// <summary>
    /// Los registros de cada listado con su filtro, sin paginar, con los mismos métodos de búsqueda que usa el listado (no hay
    /// una segunda consulta que pueda traer otra cosa): para «Bajar lo filtrado» (solo lectura) y para la planilla «Cambiar datos».
    /// </summary>
    public sealed class ListadosPlanillaService
    {
        /// <summary>«Bajar lo filtrado» es de solo lectura: el tope solo evita una descarga desmedida.</summary>
        public const int MaximoListado = 50_000;

        private static readonly CultureInfo EsAr = CultureInfo.GetCultureInfo("es-AR");

        private readonly IClienteService _clientes;
        private readonly IProveedorService _proveedores;
        private readonly ICuentaPorPagarService _cuentas;
        private readonly ICatalogoService _catalogo;
        private readonly ICatalogLookupService _lookup;

        public ListadosPlanillaService(
            IClienteService clientes, IProveedorService proveedores, ICuentaPorPagarService cuentas, ICatalogoService catalogo,
            ICatalogLookupService lookup)
        {
            _clientes = clientes;
            _proveedores = proveedores;
            _cuentas = cuentas;
            _catalogo = catalogo;
            _lookup = lookup;
        }

        /// <summary>Los Id de lo filtrado, en el orden del listado, y el total. Sin Id si pasan de <paramref name="maximo"/>.</summary>
        public async Task<(IReadOnlyList<int> Ids, int Total)> IdsAsync(EntidadMaestra entidad, FiltroPlanilla filtro, int maximo)
        {
            switch (entidad)
            {
                case EntidadMaestra.Cliente:
                    var total = await ContarClientesAsync(filtro);
                    return total > maximo ? ([], total) : ((await ClientesAsync(filtro)).Select(c => c.Id).ToList(), total);
                case EntidadMaestra.Proveedor:
                    var proveedores = await ProveedoresAsync(filtro);
                    return proveedores.Count > maximo ? ([], proveedores.Count) : (proveedores.Select(p => p.Id).ToList(), proveedores.Count);
                case EntidadMaestra.Producto:
                    var filas = (await _catalogo.ObtenerCatalogoAsync(Catalogo(filtro))).Filas.ToList();
                    return filas.Count > maximo ? ([], filas.Count) : (filas.Select(f => f.ProductoId).ToList(), filas.Count);
                case EntidadMaestra.Categoria:
                case EntidadMaestra.Marca:
                    // Su listado no filtra: van todas, las mismas que cuenta ContarAsync (la tarjeta ofrece «Descargar» con ese número).
                    var (categorias, marcas) = await _lookup.GetCategoriasYMarcasAsync();
                    var todas = (entidad == EntidadMaestra.Categoria
                        ? categorias.Where(c => !c.IsDeleted).Select(c => c.Id)
                        : marcas.Where(m => !m.IsDeleted).Select(m => m.Id)).ToList();
                    return todas.Count > maximo ? ([], todas.Count) : (todas, todas.Count);
                default:
                    throw new ArgumentOutOfRangeException(nameof(entidad), entidad, null);
            }
        }

        /// <summary>Cuántos registros trae lo filtrado (lo que muestra el listado, sin paginar).</summary>
        public async Task<int> ContarAsync(EntidadMaestra entidad, FiltroPlanilla filtro)
        {
            switch (entidad)
            {
                case EntidadMaestra.Cliente:
                    return await ContarClientesAsync(filtro);
                case EntidadMaestra.Proveedor:
                    return (await ProveedoresAsync(filtro)).Count;
                case EntidadMaestra.Producto:
                    return (await _catalogo.ObtenerCatalogoAsync(Catalogo(filtro))).Filas.Count();
                case EntidadMaestra.Categoria:
                case EntidadMaestra.Marca:
                    var (categorias, marcas) = await _lookup.GetCategoriasYMarcasAsync();
                    return entidad == EntidadMaestra.Categoria ? categorias.Count(c => !c.IsDeleted) : marcas.Count(m => !m.IsDeleted);
                default:
                    throw new ArgumentOutOfRangeException(nameof(entidad), entidad, null);
            }
        }

        // ---- Bajar lo filtrado ------------------------------------------------------------------------------------------

        /// <summary>
        /// Lo filtrado del listado con sus columnas, para descargar (no se vuelve a subir: no lleva firma ni bloqueo). Null si pasa
        /// de <see cref="MaximoListado"/>. <paramref name="verCosto"/>: el costo y el margen, con el mismo permiso que la tabla
        /// del catálogo.
        /// </summary>
        public async Task<(ContenidoPlanilla? Contenido, int Total)> ListadoAsync(EntidadMaestra entidad, FiltroPlanilla filtro, bool verCosto)
        {
            switch (entidad)
            {
                case EntidadMaestra.Cliente:
                    var total = await ContarClientesAsync(filtro);
                    return total > MaximoListado ? (null, total) : (Clientes(await ClientesAsync(filtro)), total);
                case EntidadMaestra.Proveedor:
                    var proveedores = await ProveedoresAsync(filtro);
                    return proveedores.Count > MaximoListado ? (null, proveedores.Count) : (Proveedores(proveedores), proveedores.Count);
                case EntidadMaestra.Producto:
                    var catalogo = await _catalogo.ObtenerCatalogoAsync(Catalogo(filtro));
                    var filas = catalogo.Filas.ToList();
                    return filas.Count > MaximoListado ? (null, filas.Count) : (Productos(filas, catalogo, filtro.ListaPrecioId.HasValue, verCosto), filas.Count);
                case EntidadMaestra.Categoria:
                case EntidadMaestra.Marca:
                    var (categorias, marcas) = await _lookup.GetCategoriasYMarcasAsync();
                    var contenido = entidad == EntidadMaestra.Categoria
                        ? Arbol("Categorías", categorias.Where(c => !c.IsDeleted).Select(c => (c.Id, c.Codigo, c.Nombre, c.Descripcion, c.ParentId, c.Activo)).ToList(), "Categoría principal")
                        : Arbol("Marcas", marcas.Where(m => !m.IsDeleted).Select(m => (m.Id, m.Codigo, m.Nombre, m.Descripcion, m.ParentId, m.Activo)).ToList(), "Marca principal");
                    return (contenido, contenido.Filas.Count);
                default:
                    throw new ArgumentOutOfRangeException(nameof(entidad), entidad, null);
            }
        }

        private static readonly IReadOnlyList<string> PasosListado =
        [
            "Esta planilla es solo para consultar: trae lo que mostraba el listado con sus filtros.",
            "No se puede volver a subir. Para cambiar datos con una planilla hace falta el permiso de importar: con él, «Exportar» baja la que se sube.",
        ];

        private static ContenidoPlanilla Lectura(string titulo, IReadOnlyList<ColumnaPlanilla> columnas, IReadOnlyList<IReadOnlyList<string>> filas) =>
            new(titulo, columnas, filas, PasosListado, new Dictionary<string, IReadOnlyList<ValorLista>>(), Proteger: false);

        private static ColumnaPlanilla Col(string encabezado, TipoColumnaPlanilla tipo = TipoColumnaPlanilla.Texto) => new(encabezado, tipo);

        private static string Id(int id) => id.ToString(CultureInfo.InvariantCulture);

        private static string Fecha(DateTime? fecha) => fecha?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? string.Empty;

        /// <summary>
        /// La lista de consulta de los clientes indicados (los marcados del listado), activos o no, en el orden del listado. Los dados de
        /// baja no vienen. Lee todos los clientes y se queda con los marcados: es una exportación ocasional y así usa la misma consulta.
        /// </summary>
        public async Task<ContenidoPlanilla> ListadoClientesAsync(IReadOnlyCollection<int> ids)
        {
            var marcados = ids.ToHashSet();
            var clientes = await ClientesAsync(new FiltroPlanilla { Estado = EstadoActividadListado.Todos });
            return Clientes(clientes.Where(c => marcados.Contains(c.Id)).ToList());
        }

        private static ContenidoPlanilla Clientes(IReadOnlyList<Cliente> clientes) => Lectura("Clientes",
            [
                Col("Id", TipoColumnaPlanilla.Entero), Col("Apellido"), Col("Nombre"), Col("Tipo de documento"), Col("Número de documento"),
                Col("CUIL/CUIT"), Col("Condición frente al IVA"), Col("Código de área"), Col("Teléfono"), Col("Código de área alternativo"),
                Col("Teléfono alternativo"), Col("Email"),
                Col("Domicilio"), Col("Localidad"), Col("Provincia"), Col("Código postal"), Col("Fecha de nacimiento", TipoColumnaPlanilla.Fecha),
                Col("Empleador"), Col("Teléfono laboral"), Col("Calificación"), Col("Créditos activos", TipoColumnaPlanilla.Entero),
                Col("Activo"), Col("Alta", TipoColumnaPlanilla.Fecha),
            ],
            clientes.Select(c => (IReadOnlyList<string>)
            [
                Id(c.Id), c.Apellido, c.Nombre, TiposDocumentoIdentidad.Buscar(c.TipoDocumento)?.Abreviatura ?? c.TipoDocumento,
                c.NumeroDocumento, c.CuilCuit ?? string.Empty, CondicionesIva.Texto(c.CondicionIva), c.CodigoArea ?? string.Empty,
                c.Telefono ?? string.Empty, c.CodigoAreaAlternativo ?? string.Empty, c.TelefonoAlternativo ?? string.Empty,
                c.Email ?? string.Empty, c.Domicilio ?? string.Empty, c.Localidad ?? string.Empty,
                c.Provincia ?? string.Empty, c.CodigoPostal ?? string.Empty, Fecha(c.FechaNacimiento), c.Empleador ?? string.Empty,
                c.TelefonoLaboral ?? string.Empty, ClienteHelper.ClasificarRiesgo(c.NivelRiesgo),
                Id(c.Creditos.Count(cr => !cr.IsDeleted && cr.Estado == EstadoCredito.Activo)),
                PlantillaCorreccion.SiNo(c.Activo), Fecha(c.CreatedAt.AHoraComercial()),
            ]).ToList());

        private static ContenidoPlanilla Proveedores(IReadOnlyList<Proveedor> proveedores) => Lectura("Proveedores",
            [
                Col("Id", TipoColumnaPlanilla.Entero), Col("CUIT"), Col("Razón social"), Col("Nombre de fantasía"), Col("Teléfono"),
                Col("Email"), Col("Dirección"), Col("Ciudad"), Col("Provincia"), Col("Código postal"), Col("Contacto"),
                Col("Aclaraciones"), Col("Productos asociados", TipoColumnaPlanilla.Entero), Col("Marcas"), Col("Categorías"), Col("Activo"),
            ],
            proveedores.Select(p => (IReadOnlyList<string>)
            [
                Id(p.Id), ValoresProvisionales.CuitParaMostrar(p.Cuit), p.RazonSocial, p.NombreFantasia ?? string.Empty,
                p.Telefono ?? string.Empty, p.Email ?? string.Empty, p.Direccion ?? string.Empty, p.Ciudad ?? string.Empty,
                p.Provincia ?? string.Empty, p.CodigoPostal ?? string.Empty, p.Contacto ?? string.Empty, p.Aclaraciones ?? string.Empty,
                Id(p.ProveedorProductos.Count(pp => !pp.IsDeleted)),
                string.Join(", ", p.ProveedorMarcas.Where(m => !m.IsDeleted && m.Marca != null).Select(m => m.Marca!.Nombre).Order()),
                string.Join(", ", p.ProveedorCategorias.Where(c => !c.IsDeleted && c.Categoria != null).Select(c => c.Categoria!.Nombre).Order()),
                PlantillaCorreccion.SiNo(p.Activo),
            ]).ToList());

        private static ContenidoPlanilla Productos(IReadOnlyList<FilaCatalogo> filas, ResultadoCatalogo catalogo, bool conLista, bool verCosto)
        {
            var conUsd = filas.Any(f => f.PrecioBaseUsd.HasValue);
            var columnas = new List<ColumnaPlanilla>
            {
                Col("Id", TipoColumnaPlanilla.Entero), Col("Código"), Col("Nombre"), Col("Descripción"), Col("Categoría"), Col("Marca"),
                Col("Stock", TipoColumnaPlanilla.Numero), Col("Stock mínimo", TipoColumnaPlanilla.Numero),
            };
            if (verCosto)
                columnas.Add(Col("Costo", TipoColumnaPlanilla.Numero));
            columnas.Add(Col("Precio de venta", TipoColumnaPlanilla.Numero));
            if (conLista)
            {
                columnas.Add(Col($"Precio en {catalogo.ListaPrecioNombre}", TipoColumnaPlanilla.Numero));
                columnas.Add(Col("Tiene precio en la lista"));
            }
            if (verCosto)
                columnas.Add(Col("Margen (%)", TipoColumnaPlanilla.Numero));
            if (conUsd)
            {
                if (verCosto)
                    columnas.Add(Col("Costo US$", TipoColumnaPlanilla.Numero));
                columnas.Add(Col("Precio de venta US$", TipoColumnaPlanilla.Numero));
            }
            columnas.Add(Col("Comisión del vendedor (%)", TipoColumnaPlanilla.Numero));
            columnas.Add(Col("Activo"));

            var datos = filas.Select(f =>
            {
                var celdas = new List<string>
                {
                    Id(f.ProductoId), f.Codigo, f.Nombre, f.Descripcion ?? string.Empty, f.CategoriaNombre ?? string.Empty,
                    f.MarcaNombre ?? string.Empty, Numero(f.StockActual), Numero(f.StockMinimo),
                };
                if (verCosto)
                    celdas.Add(Numero(f.Costo));
                celdas.Add(Numero(f.PrecioBase));
                if (conLista)
                {
                    celdas.Add(Numero(f.PrecioActual));
                    celdas.Add(PlantillaCorreccion.SiNo(f.TienePrecioLista));
                }
                if (verCosto)
                    celdas.Add(Numero(f.MargenPorcentaje));
                if (conUsd)
                {
                    if (verCosto)
                        celdas.Add(f.CostoUsd is { } costoUsd ? Numero(costoUsd) : string.Empty);
                    celdas.Add(f.PrecioBaseUsd is { } precioUsd ? Numero(precioUsd) : string.Empty);
                }
                celdas.Add(Numero(f.ComisionPorcentaje));
                celdas.Add(PlantillaCorreccion.SiNo(f.Activo));
                return (IReadOnlyList<string>)celdas;
            }).ToList();
            return Lectura(conLista ? $"Productos con la lista {catalogo.ListaPrecioNombre}" : "Productos", columnas, datos);
        }

        private static ContenidoPlanilla Arbol(
            string titulo, IReadOnlyList<(int Id, string Codigo, string Nombre, string? Descripcion, int? ParentId, bool Activo)> registros,
            string principal)
        {
            var porId = registros.ToDictionary(r => r.Id);
            return Lectura(titulo,
                [Col("Id", TipoColumnaPlanilla.Entero), Col("Código"), Col("Nombre"), Col("Descripción"), Col($"Pertenece a ({principal.ToLowerInvariant()})"), Col("Activo")],
                registros.OrderBy(r => r.ParentId.HasValue ? porId.GetValueOrDefault(r.ParentId.Value).Codigo : r.Codigo, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(r => r.ParentId.HasValue).ThenBy(r => r.Codigo, StringComparer.OrdinalIgnoreCase)
                    .Select(r => (IReadOnlyList<string>)
                    [
                        Id(r.Id), r.Codigo, r.Nombre, r.Descripcion ?? string.Empty,
                        r.ParentId is { } padre && porId.TryGetValue(padre, out var p) ? $"{p.Codigo} {p.Nombre}" : string.Empty,
                        PlantillaCorreccion.SiNo(r.Activo),
                    ]).ToList());
        }

        /// <summary>Número con coma decimal y sin separador de miles (en Excel se escribe como número).</summary>
        private static string Numero(decimal valor) => valor.ToString("0.00", EsAr);

        // ---- Consultas: las del listado, sin paginar ----------------------------------------------------------------------

        private async Task<int> ContarClientesAsync(FiltroPlanilla f) =>
            (await _clientes.SearchPagedAsync(f.SearchTerm, f.TipoDocumento, f.Activo, f.ConCreditosActivos, f.PuntajeMinimo,
                f.NivelRiesgoFiltro, f.OrderBy, f.OrderDirection, page: 1, pageSize: 1)).Total;

        private async Task<IReadOnlyList<Cliente>> ClientesAsync(FiltroPlanilla f) =>
            (await _clientes.SearchAsync(f.SearchTerm, f.TipoDocumento, f.Activo, f.ConCreditosActivos, f.PuntajeMinimo,
                f.OrderBy, f.OrderDirection, f.NivelRiesgoFiltro)).ToList();

        private async Task<IReadOnlyList<Proveedor>> ProveedoresAsync(FiltroPlanilla f)
        {
            // SearchAsync filtra «solo activos» o nada (el listado pagina con el mismo filtro); «inactivos» se completa acá.
            var proveedores = await _proveedores.SearchAsync(f.SearchTerm, f.Activo == true, f.OrderBy, f.OrderDirection ?? "asc",
                await ProveedoresDeLosFiltrosRapidosAsync(f));
            return f.Activo == false ? proveedores.Where(p => !p.Activo).ToList() : proveedores.ToList();
        }

        /// <summary>
        /// Los proveedores que pasan los filtros rápidos del listado (los dos juntos, si vienen los dos); null sin filtro rápido. La
        /// misma regla que el listado (ProveedorController.Index): deuda vencida es <c>Vencido &gt; 0</c> y esperando es alguna orden
        /// ya mandada sin recibir. Cada dato se lee solo si su filtro viene (sin el permiso, PlanillasController ya lo borró).
        /// </summary>
        private async Task<IReadOnlyCollection<int>?> ProveedoresDeLosFiltrosRapidosAsync(FiltroPlanilla f)
        {
            var conVencido = f.ConDeudaVencida == true
                ? (await _cuentas.ObtenerDeudaPorProveedorAsync(null)).Where(d => d.Value.Vencido > 0m).Select(d => d.Key).ToHashSet()
                : null;
            var esperando = f.ConOrdenesEsperando == true
                ? (await _proveedores.ObtenerOrdenesAbiertasAsync(null)).Where(o => o.Value.EsperandoMercaderia > 0).Select(o => o.Key).ToHashSet()
                : null;
            if (conVencido is null)
                return esperando;
            if (esperando is not null)
                conVencido.IntersectWith(esperando);
            return conVencido;
        }

        private static FiltrosCatalogo Catalogo(FiltroPlanilla f) => new()
        {
            TextoBusqueda = f.SearchTerm,
            CategoriaId = f.CategoriaId,
            MarcaId = f.MarcaId,
            SoloStockBajo = f.StockBajo,
            SoloAgotados = f.Agotados,
            SoloActivos = f.Activo == true,
            SoloInactivos = f.Activo == false,
            OrdenarPor = f.OrderBy,
            DireccionOrden = f.OrderDirection ?? "asc",
            ListaPrecioId = f.ListaPrecioId,
        };
    }
}
