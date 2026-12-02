using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// Lo que se leyó de la base para estimar el crecimiento de la auditoría. Los tamaños van en KB y son solo de los
    /// archivos de datos (el límite de la edición no cuenta el registro de transacciones). Null = no se pudo saber.
    /// </summary>
    public sealed record DatosCapacidad(
        int Productos, long ImportesPorAplicacion, long FilasAuditoria, long? AuditoriaKb,
        bool Express, int VersionMayor, long AsignadoKb, long UsadoKb, long? MaximoArchivoKb, long? DiscoLibreKb);

    /// <summary>Estimación orientativa: no considera el crecimiento del resto de la base ni bloquea nada.</summary>
    public sealed record CapacidadAuditoria(
        DatosCapacidad Datos, double BytesPorImporte, bool BytesMedidosEnEstaBase, double MbPorAplicacion,
        long? LimiteEdicionKb, long? MargenKb, string? LimitaPor, long? AplicacionesQueEntran)
    {
        /// <summary>Medido en LocalDB (docs/dolarizacion/fase-3.md): se usa mientras esta base tenga poca auditoría.</summary>
        public const double BytesPorImporteDeReferencia = 151;

        /// <summary>Con menos filas que estas, el tamaño de página distorsiona el promedio propio.</summary>
        public const long FilasMinimasParaMedir = 5_000;

        private const long KbPorGb = 1024 * 1024;

        public double GbPorAnio(int aplicacionesPorAnio) => MbPorAplicacion * aplicacionesPorAnio / 1024d;

        public static CapacidadAuditoria Calcular(DatosCapacidad datos)
        {
            var medido = datos.AuditoriaKb is > 0 && datos.FilasAuditoria >= FilasMinimasParaMedir;
            var bytes = medido ? datos.AuditoriaKb!.Value * 1024d / datos.FilasAuditoria : BytesPorImporteDeReferencia;
            var bytesPorAplicacion = bytes * datos.ImportesPorAplicacion;

            // Express limita cada base: 10 GB hasta SQL Server 2022 y 50 GB desde SQL Server 2025 (versión 17).
            long? limiteEdicion = datos.Express ? (datos.VersionMayor >= 17 ? 50 : 10) * KbPorGb : null;

            var margenes = new List<(long Kb, string Motivo)>();
            if (limiteEdicion.HasValue)
                margenes.Add((limiteEdicion.Value - datos.UsadoKb, "el límite por base de SQL Server Express"));
            if (datos.MaximoArchivoKb.HasValue)
                margenes.Add((datos.MaximoArchivoKb.Value - datos.UsadoKb, "el tamaño máximo de los archivos de la base"));
            if (datos.DiscoLibreKb.HasValue)
                margenes.Add((datos.AsignadoKb - datos.UsadoKb + datos.DiscoLibreKb.Value, "el espacio libre del disco"));

            long? margen = null;
            string? limitaPor = null;
            if (margenes.Count > 0)
            {
                var menor = margenes.MinBy(m => m.Kb);
                margen = Math.Max(0, menor.Kb);
                limitaPor = menor.Motivo;
            }

            long? aplicaciones = margen.HasValue && bytesPorAplicacion > 0
                ? (long)Math.Floor(margen.Value * 1024d / bytesPorAplicacion)
                : null;

            return new CapacidadAuditoria(
                datos, bytes, medido, bytesPorAplicacion / (1024d * 1024d), limiteEdicion, margen, limitaPor, aplicaciones);
        }
    }

    public interface ICapacidadAuditoriaService
    {
        /// <summary>Solo lectura. Null cuando la base no es SQL Server o no se pudo consultar.</summary>
        Task<CapacidadAuditoria?> ComprobarAsync(CancellationToken cancellationToken = default);
    }

    public sealed class CapacidadAuditoriaService : ICapacidadAuditoriaService
    {
        private readonly AppDbContext _context;
        private readonly ILogger<CapacidadAuditoriaService> _logger;

        public CapacidadAuditoriaService(AppDbContext context, ILogger<CapacidadAuditoriaService> logger)
        {
            _context = context;
            _logger = logger;
        }

        private sealed record Archivos(int Edicion, int Version, long AsignadoKb, long UsadoKb, long? MaximoKb);

        public async Task<CapacidadAuditoria?> ComprobarAsync(CancellationToken cancellationToken = default)
        {
            if (!_context.Database.IsSqlServer())
                return null;

            try
            {
                var productos = await _context.Productos.AsNoTracking().CountAsync(p => !p.IsDeleted, cancellationToken);
                var importes = await ContarImportesAsync(cancellationToken);
                var filas = await _context.ConversionesMonetariasItems.IgnoreQueryFilters().LongCountAsync(cancellationToken);

                var archivos = (await _context.Database.SqlQueryRaw<Archivos>(
                    """
                    SELECT CAST(SERVERPROPERTY('EngineEdition') AS int) AS Edicion,
                           CAST(SERVERPROPERTY('ProductMajorVersion') AS int) AS Version,
                           CAST(SUM(CAST(size AS bigint)) * 8 AS bigint) AS AsignadoKb,
                           CAST(SUM(CAST(FILEPROPERTY(name, 'SpaceUsed') AS bigint)) * 8 AS bigint) AS UsadoKb,
                           CAST(CASE WHEN MIN(max_size) < 0 THEN NULL
                                     ELSE SUM(CAST(CASE WHEN max_size = 0 THEN size ELSE max_size END AS bigint)) * 8
                                END AS bigint) AS MaximoKb
                    FROM sys.database_files
                    WHERE type = 0
                    """).ToListAsync(cancellationToken)).Single();

                var auditoriaKb = await EscalarOpcionalAsync(
                    "SELECT CAST(SUM(used_page_count) * 8 AS bigint) AS Value FROM sys.dm_db_partition_stats " +
                    "WHERE object_id = OBJECT_ID('ConversionesMonetariasItems')", cancellationToken);
                // Los volúmenes distintos se cuentan una vez; pide permiso de servidor y puede no estar disponible.
                var discoKb = await EscalarOpcionalAsync(
                    "SELECT CAST(SUM(libre) / 1024 AS bigint) AS Value FROM (" +
                    "SELECT DISTINCT s.volume_mount_point AS punto, s.available_bytes AS libre FROM sys.database_files f " +
                    "CROSS APPLY sys.dm_os_volume_stats(DB_ID(), f.file_id) s WHERE f.type = 0) v", cancellationToken);

                return CapacidadAuditoria.Calcular(new DatosCapacidad(
                    productos, importes, filas, auditoriaKb,
                    Express: archivos.Edicion == 4, archivos.Version,
                    archivos.AsignadoKb, archivos.UsadoKb, archivos.MaximoKb, discoKb));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "No se pudo comprobar la capacidad para la auditoría de conversiones");
                return null;
            }
        }

        /// <summary>
        /// Importes distintos de cero que alcanza una conversión (el mismo alcance que la conversión): cada uno que
        /// cambia deja una fila de auditoría, así que es el máximo por aplicación.
        /// </summary>
        private async Task<long> ContarImportesAsync(CancellationToken cancellationToken)
        {
            var productos = _context.Productos.AsNoTracking().IgnoreQueryFilters().Where(p => !p.IsDeleted);
            long total = await productos.CountAsync(p => p.PrecioVenta != 0, cancellationToken);
            total += await productos.CountAsync(p => p.PrecioCompra != 0, cancellationToken);
            total += await productos.CountAsync(p => p.CostoEnvio != 0, cancellationToken);
            total += await productos.CountAsync(p => p.PercepcionesCompra != 0, cancellationToken);
            total += await productos.CountAsync(p => p.OtrosCostosCompra != 0, cancellationToken);

            var listas = _context.ProductosPrecios.AsNoTracking().IgnoreQueryFilters().Where(p => !p.IsDeleted && p.EsVigente);
            total += await listas.CountAsync(p => p.Precio != 0, cancellationToken);
            total += await listas.CountAsync(p => p.Costo != 0, cancellationToken);

            var servicios = _context.ServiciosVentaPrecios.AsNoTracking().IgnoreQueryFilters().Where(s => !s.IsDeleted);
            total += await servicios.CountAsync(s => s.Precio != 0, cancellationToken);
            total += await servicios.CountAsync(s => s.Costo != 0, cancellationToken);
            return total;
        }

        private async Task<long?> EscalarOpcionalAsync(string sql, CancellationToken cancellationToken)
        {
            try
            {
                return (await _context.Database.SqlQueryRaw<long?>(sql).ToListAsync(cancellationToken)).SingleOrDefault();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogInformation(ex, "Dato de capacidad no disponible");
                return null;
            }
        }
    }
}
