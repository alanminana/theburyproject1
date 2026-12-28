using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.CalidadDatos
{
    /// <summary>
    /// Consulta de Calidad de datos: qué registros tienen datos por completar o revisar, agrupados por registro, y la revisión
    /// integral a pedido. No corrige nada: cada dato se completa en la pantalla de edición de su maestro, y al guardarlo la
    /// revalidación de <see cref="AppDbContext"/> abre o resuelve sus inconsistencias.
    /// </summary>
    public sealed class CalidadDatosService
    {
        public const int TamanioPagina = 25;
        private const int LoteRevision = 500;

        private readonly AppDbContext _db;

        public CalidadDatosService(AppDbContext db) => _db = db;

        /// <summary>Registros (no inconsistencias) con al menos una inconsistencia en ese estado, por maestro.</summary>
        public async Task<IReadOnlyDictionary<EntidadMaestra, int>> ContarRegistrosAsync(
            EstadoInconsistencia estado, CancellationToken ct = default)
        {
            var conteos = await _db.InconsistenciasDatos.AsNoTracking()
                .Where(i => i.Estado == estado)
                .Select(i => new { i.EntidadTipo, i.EntidadId })
                .Distinct()
                .GroupBy(x => x.EntidadTipo)
                .Select(g => new { g.Key, Cantidad = g.Count() })
                .ToListAsync(ct);

            return Enum.GetValues<EntidadMaestra>()
                .ToDictionary(e => e, e => conteos.FirstOrDefault(c => c.Key == e)?.Cantidad ?? 0);
        }

        /// <summary>Registros de un maestro con inconsistencias abiertas (para el aviso de su listado).</summary>
        public Task<int> ContarAbiertosAsync(EntidadMaestra entidad, CancellationToken ct = default) =>
            _db.InconsistenciasDatos.AsNoTracking()
                .Where(i => i.EntidadTipo == entidad && i.Estado == EstadoInconsistencia.Abierta)
                .Select(i => i.EntidadId)
                .Distinct()
                .CountAsync(ct);

        /// <summary>Inconsistencias abiertas de un registro, de la más grave a la más leve.</summary>
        public async Task<IReadOnlyList<InconsistenciaCalidadVista>> AbiertasDeAsync(
            EntidadMaestra entidad, int id, CancellationToken ct = default)
        {
            var filas = await _db.InconsistenciasDatos.AsNoTracking()
                .Where(i => i.EntidadTipo == entidad && i.EntidadId == id && i.Estado == EstadoInconsistencia.Abierta)
                .ToListAsync(ct);
            return filas.Select(Vista).OrderBy(v => v.Gravedad).ThenBy(v => v.Regla, StringComparer.Ordinal).ToList();
        }

        public async Task<CalidadDatosListadoViewModel> ListarAsync(FiltroCalidadDatos filtro, CancellationToken ct = default)
        {
            var (regla, inconsistencias, registros) = Filtrar(filtro);

            var porRegla = await _db.InconsistenciasDatos.AsNoTracking()
                .Where(i => i.EntidadTipo == filtro.Entidad && i.Estado == filtro.Estado)
                .Select(i => new { i.Regla, i.EntidadId })
                .Distinct()
                .GroupBy(x => x.Regla)
                .Select(g => new { g.Key, Cantidad = g.Count() })
                .ToListAsync(ct);

            var total = await registros.CountAsync(ct);
            var paginas = Math.Max(1, (int)Math.Ceiling(total / (double)TamanioPagina));
            var pagina = Math.Clamp(filtro.Pagina, 1, paginas);
            var filas = await registros
                .OrderBy(m => m.Nombre).ThenBy(m => m.Id)
                .Skip((pagina - 1) * TamanioPagina)
                .Take(TamanioPagina)
                .ToListAsync(ct);

            return new CalidadDatosListadoViewModel
            {
                Filtro = filtro with { Regla = regla?.Codigo, Pagina = pagina },
                PorEntidad = await ContarRegistrosAsync(filtro.Estado, ct),
                Reglas = CatalogoReglasCalidad.De(filtro.Entidad)
                    .Select(r => new ReglaConCantidad(r, porRegla.FirstOrDefault(p => p.Key == r.Codigo)?.Cantidad ?? 0))
                    .Where(r => r.Cantidad > 0 || r.Regla.Codigo == regla?.Codigo)
                    .ToList(),
                Pagina = new PaginatedResult<RegistroCalidadVista>
                {
                    Items = await ConInconsistenciasAsync(filas, inconsistencias, ct),
                    TotalRecords = total,
                    PageNumber = pagina,
                    PageSize = TamanioPagina,
                },
            };
        }

        /// <summary>
        /// Todos los registros del filtro (sin paginar), con sus inconsistencias del filtro, para descargarlos. Si son más que
        /// <paramref name="maximo"/> devuelve solo el total, sin registros: la descarga se rechaza y se pide filtrar.
        /// </summary>
        public async Task<(int Total, IReadOnlyList<RegistroCalidadVista> Registros)> TodosAsync(
            FiltroCalidadDatos filtro, int maximo, CancellationToken ct = default)
        {
            var (_, inconsistencias, registros) = Filtrar(filtro);
            var total = await registros.CountAsync(ct);
            if (total > maximo)
                return (total, []);
            var filas = await registros.OrderBy(m => m.Nombre).ThenBy(m => m.Id).ToListAsync(ct);
            return (total, await ConInconsistenciasAsync(filas, inconsistencias, ct));
        }

        /// <summary>El filtro de la pantalla: la regla (si es del maestro), sus inconsistencias y los registros que las tienen.</summary>
        private (ReglaCalidad? Regla, IQueryable<InconsistenciaDato> Inconsistencias, IQueryable<MaestroFila> Registros) Filtrar(
            FiltroCalidadDatos filtro)
        {
            var regla = CatalogoReglasCalidad.Buscar(filtro.Regla);
            if (regla != null && regla.Entidad != filtro.Entidad)
                regla = null;

            var inconsistencias = _db.InconsistenciasDatos.AsNoTracking()
                .Where(i => i.EntidadTipo == filtro.Entidad && i.Estado == filtro.Estado);
            if (regla != null)
                inconsistencias = inconsistencias.Where(i => i.Regla == regla.Codigo);
            if (filtro.Gravedad is { } gravedad)
                inconsistencias = inconsistencias.Where(i => i.Gravedad == gravedad);

            var ids = inconsistencias.Select(i => i.EntidadId);
            var registros = Maestros(filtro.Entidad).Where(m => ids.Contains(m.Id));
            if (filtro.Activo is { } activo)
                registros = registros.Where(m => m.Activo == activo);
            if (!string.IsNullOrWhiteSpace(filtro.Buscar))
            {
                var texto = filtro.Buscar.Trim();
                registros = registros.Where(m =>
                    m.Nombre.Contains(texto)
                    || (m.Codigo != null && m.Codigo.Contains(texto))
                    || (m.Documento != null && m.Documento.Contains(texto)));
            }
            return (regla, inconsistencias, registros);
        }

        private static async Task<List<RegistroCalidadVista>> ConInconsistenciasAsync(
            IReadOnlyList<MaestroFila> filas, IQueryable<InconsistenciaDato> inconsistencias, CancellationToken ct)
        {
            var porRegistro = new Dictionary<int, List<InconsistenciaCalidadVista>>();
            // Por tandas: la lista de ids va como parámetros de la consulta.
            foreach (var tanda in filas.Select(f => f.Id).Chunk(1000))
            {
                var detalle = await inconsistencias.Where(i => tanda.Contains(i.EntidadId)).ToListAsync(ct);
                foreach (var i in detalle)
                {
                    if (!porRegistro.TryGetValue(i.EntidadId, out var lista))
                        porRegistro[i.EntidadId] = lista = new List<InconsistenciaCalidadVista>();
                    lista.Add(Vista(i));
                }
            }

            return filas.Select(f => new RegistroCalidadVista(
                f.Id, f.Codigo, f.Nombre, f.TipoDocumento, f.Documento, f.Activo,
                porRegistro.TryGetValue(f.Id, out var lista)
                    ? lista.OrderBy(v => v.Gravedad).ThenBy(v => v.Regla, StringComparer.Ordinal).ToList()
                    : [])).ToList();
        }

        /// <summary>
        /// Revisión integral de un maestro: vuelve a evaluar todos sus registros vigentes, en lotes. Abre lo que falte, resuelve lo
        /// corregido y nunca cambia los datos ni el estado activo del registro.
        /// </summary>
        public async Task<ResultadoRevalidacion> RevisarTodoAsync(EntidadMaestra entidad, string? usuario, CancellationToken ct = default)
        {
            var ids = await Maestros(entidad).Select(m => m.Id).OrderBy(id => id).ToListAsync(ct);
            // Los ya dados de baja con inconsistencias abiertas también se revisan: la revalidación las resuelve.
            var deBaja = await _db.InconsistenciasDatos.AsNoTracking()
                .Where(i => i.EntidadTipo == entidad && i.Estado == EstadoInconsistencia.Abierta)
                .Select(i => i.EntidadId)
                .Distinct()
                .ToListAsync(ct);
            var todos = ids.Union(deBaja).Order().ToList();

            var resultado = ResultadoRevalidacion.Vacio;
            foreach (var lote in todos.Chunk(LoteRevision))
            {
                resultado = resultado.Sumar(await RevalidadorCalidad.RevalidarAsync(
                    _db, entidad, lote, OrigenInconsistencia.RevisionIntegral, usuario, ct));
                _db.ChangeTracker.Clear();
            }
            return resultado;
        }

        private static InconsistenciaCalidadVista Vista(InconsistenciaDato i)
        {
            var regla = CatalogoReglasCalidad.Buscar(i.Regla);
            return new InconsistenciaCalidadVista(
                i.Regla, i.Campo, i.Gravedad,
                regla?.Descripcion ?? i.Detalle ?? i.Regla,
                regla?.AccionSugerida,
                regla?.Restringe,
                // El detalle guardado agrega información solo cuando difiere de la descripción de la regla; en un teléfono
                // del cliente dice cuál de los dos es (la misma regla puede estar en los dos).
                (string.Equals(i.Detalle, regla?.Descripcion, StringComparison.Ordinal) ? null : i.Detalle)
                    ?? Helpers.TelefonoCliente.Donde(i.Regla, i.Campo),
                i.DetectadaEn,
                i.ResueltaEn);
        }

        /// <summary>Registros vigentes del maestro con lo que se muestra y se busca.</summary>
        private IQueryable<MaestroFila> Maestros(EntidadMaestra entidad) => entidad switch
        {
            EntidadMaestra.Cliente => _db.Clientes.AsNoTracking().Where(c => !c.IsDeleted)
                .Select(c => new MaestroFila
                {
                    Id = c.Id, Codigo = null, Nombre = c.Apellido + ", " + c.Nombre,
                    TipoDocumento = c.TipoDocumento, Documento = c.NumeroDocumento, Activo = c.Activo
                }),
            EntidadMaestra.Proveedor => _db.Proveedores.AsNoTracking().Where(p => !p.IsDeleted)
                .Select(p => new MaestroFila
                {
                    Id = p.Id, Codigo = null, Nombre = p.RazonSocial,
                    TipoDocumento = "CUIT", Documento = p.Cuit, Activo = p.Activo
                }),
            EntidadMaestra.Producto => _db.Productos.AsNoTracking().Where(p => !p.IsDeleted)
                .Select(p => new MaestroFila { Id = p.Id, Codigo = p.Codigo, Nombre = p.Nombre, Documento = null, Activo = p.Activo }),
            EntidadMaestra.Categoria => _db.Categorias.AsNoTracking().Where(c => !c.IsDeleted)
                .Select(c => new MaestroFila { Id = c.Id, Codigo = c.Codigo, Nombre = c.Nombre, Documento = null, Activo = c.Activo }),
            EntidadMaestra.Marca => _db.Marcas.AsNoTracking().Where(m => !m.IsDeleted)
                .Select(m => new MaestroFila { Id = m.Id, Codigo = m.Codigo, Nombre = m.Nombre, Documento = null, Activo = m.Activo }),
            _ => throw new ArgumentOutOfRangeException(nameof(entidad), entidad, null)
        };

        private sealed class MaestroFila
        {
            public int Id { get; init; }
            public string? Codigo { get; init; }
            public string Nombre { get; init; } = string.Empty;
            public string? TipoDocumento { get; init; }
            public string? Documento { get; init; }
            public bool Activo { get; init; }
        }
    }
}
