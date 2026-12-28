using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;

namespace TheBuryProject.Data
{
    /// <summary>
    /// Detección continua de Calidad de datos: todo guardado que cambia un dato que miran las reglas de un maestro (por
    /// cualquier camino: formularios, «Completar datos», lotes de precios) revalida esos registros. Es derivada: nunca bloquea
    /// ni hace fallar el guardado; si falla, se registra y la próxima revisión integral la corrige.
    /// <para>
    /// Nunca corre dentro de la transacción de quien guarda: lee maestros enteros (para los duplicados) y escribe
    /// <c>InconsistenciasDatos</c>, y dentro de un cobro (SERIALIZABLE) o una confirmación de venta eso tomaría bloqueos de
    /// tabla y podría provocar un deadlock en la operación del negocio. Con una transacción abierta, los registros se
    /// acumulan y se revalidan después de confirmarla, con un contexto propio (<see cref="Interceptor"/>); si se revierte,
    /// no se revalida nada.
    /// </para>
    /// </summary>
    internal static class CalidadDatosAlGuardar
    {
        /// <summary>
        /// Propiedades que leen las reglas (<see cref="EvaluadorCalidad"/> y los duplicados de <see cref="RevalidadorCalidad"/>).
        /// Un cambio en otra (stock, puntaje, saldos, estado crediticio) no puede abrir ni resolver una inconsistencia, así
        /// que no revalida: así un cobro, un movimiento de stock o la mora no pagan este costo. Al agregar una regla que mire
        /// otro campo, sumarlo acá.
        /// </summary>
        private static readonly Dictionary<EntidadMaestra, HashSet<string>> Relevantes = new()
        {
            [EntidadMaestra.Cliente] = new(StringComparer.Ordinal)
            {
                nameof(Cliente.Domicilio), nameof(Cliente.Localidad), nameof(Cliente.Provincia), nameof(Cliente.CodigoPostal),
                nameof(Cliente.CodigoArea), nameof(Cliente.Telefono), nameof(Cliente.CodigoAreaAlternativo),
                nameof(Cliente.TelefonoAlternativo), nameof(Cliente.Email), nameof(Cliente.CondicionIva),
                nameof(Cliente.TipoDocumento), nameof(Cliente.NumeroDocumento), nameof(Cliente.CuilCuit), nameof(Cliente.IsDeleted),
            },
            [EntidadMaestra.Proveedor] = new(StringComparer.Ordinal)
            {
                nameof(Proveedor.Cuit), nameof(Proveedor.RazonSocial), nameof(Proveedor.Direccion), nameof(Proveedor.Telefono),
                nameof(Proveedor.Email), nameof(Proveedor.IsDeleted),
            },
            [EntidadMaestra.Producto] = new(StringComparer.Ordinal)
            {
                nameof(Producto.PrecioCompra), nameof(Producto.PrecioVenta), nameof(Producto.SubcategoriaId), nameof(Producto.Nombre),
                nameof(Producto.IsDeleted),
            },
            [EntidadMaestra.Categoria] = new(StringComparer.Ordinal)
            {
                nameof(Categoria.Nombre), nameof(Categoria.ParentId), nameof(Categoria.Activo), nameof(Categoria.IsDeleted),
            },
            [EntidadMaestra.Marca] = new(StringComparer.Ordinal)
            {
                nameof(Marca.Nombre), nameof(Marca.ParentId), nameof(Marca.IsDeleted),
            },
        };

        internal sealed class Tocados
        {
            public List<(EntidadMaestra Entidad, object Objeto)> Entradas { get; } = new();
        }

        public static Tocados? Detectar(AppDbContext db)
        {
            Tocados? tocados = null;
            foreach (var entry in db.ChangeTracker.Entries())
            {
                if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                    continue;

                var (entidad, objeto) = entry.Entity switch
                {
                    Cliente c => (EntidadMaestra.Cliente, (object?)c),
                    Proveedor p => (EntidadMaestra.Proveedor, p),
                    Producto p => (EntidadMaestra.Producto, p),
                    Categoria c => (EntidadMaestra.Categoria, c),
                    Marca m => (EntidadMaestra.Marca, m),
                    // El código de barras es una característica: tocarla revalida el producto.
                    ProductoCaracteristica pc when EsCodigoBarras(entry, pc) => (EntidadMaestra.Producto, (object?)(pc.Producto as object ?? pc)),
                    _ => (default(EntidadMaestra), null)
                };
                if (objeto is null || !CambiaAlgoQueMiranLasReglas(entry, entidad))
                    continue;
                (tocados ??= new Tocados()).Entradas.Add((entidad, objeto));
            }
            return tocados;
        }

        private static bool EsCodigoBarras(EntityEntry entry, ProductoCaracteristica pc) =>
            CodigoBarras.EsNombreCaracteristica(pc.Nombre)
            || (entry.State == EntityState.Modified
                && CodigoBarras.EsNombreCaracteristica(entry.Property(nameof(ProductoCaracteristica.Nombre)).OriginalValue as string));

        private static bool CambiaAlgoQueMiranLasReglas(EntityEntry entry, EntidadMaestra entidad)
        {
            if (entry.State != EntityState.Modified || entry.Entity is ProductoCaracteristica)
                return true;
            var relevantes = Relevantes[entidad];
            return entry.Properties.Any(p => p.IsModified && relevantes.Contains(p.Metadata.Name));
        }

        /// <summary>Ids por entidad (después de guardar: las altas ya tienen Id).</summary>
        public static Dictionary<EntidadMaestra, HashSet<int>> Ids(Tocados tocados) =>
            tocados.Entradas.GroupBy(e => e.Entidad)
                .ToDictionary(g => g.Key, g => g.Select(e => Id(e.Objeto)).Where(id => id > 0).ToHashSet());

        public static async Task RevalidarAsync(AppDbContext db, IReadOnlyDictionary<EntidadMaestra, HashSet<int>> ids, string? usuario)
        {
            try
            {
                foreach (var (entidad, deEsa) in ids)
                    await RevalidadorCalidad.RevalidarAsync(db, entidad, deEsa, OrigenInconsistencia.Edicion, usuario, CancellationToken.None);
            }
            catch (Exception ex)
            {
                // El guardado del negocio ya quedó confirmado: nada de acá puede hacerlo fallar (ni una cancelación).
                // Lo pendiente de la revalidación no puede quedar para el próximo guardado del llamador.
                Descartar(db);
                var logger = db.GetInfrastructure().GetService(typeof(Microsoft.Extensions.Logging.ILoggerFactory))
                    as Microsoft.Extensions.Logging.ILoggerFactory;
                Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(
                    logger?.CreateLogger("TheBuryProject.CalidadDatos") ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance,
                    ex, "No se pudo revalidar Calidad de datos después de guardar; la próxima revisión integral lo corrige.");
            }
        }

        private static int Id(object entidad) => entidad switch
        {
            Cliente c => c.Id,
            Proveedor p => p.Id,
            Producto p => p.Id,
            Categoria c => c.Id,
            Marca m => m.Id,
            ProductoCaracteristica pc => pc.ProductoId,
            _ => 0
        };

        private static void Descartar(AppDbContext db)
        {
            foreach (var entry in db.ChangeTracker.Entries<InconsistenciaDato>().ToList())
            {
                if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                    entry.State = EntityState.Detached;
            }
        }

        /// <summary>Revalida lo acumulado cuando se confirma la transacción del llamador; lo descarta si se revierte.</summary>
        internal sealed class Interceptor : DbTransactionInterceptor
        {
            public static readonly Interceptor Instancia = new();

            public override void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData)
            {
                if (eventData.Context is AppDbContext db)
                    db.RevalidarCalidadTrasConfirmarAsync().GetAwaiter().GetResult();
            }

            public override async Task TransactionCommittedAsync(
                DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
            {
                if (eventData.Context is AppDbContext db)
                    await db.RevalidarCalidadTrasConfirmarAsync();
            }

            public override void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData) =>
                (eventData.Context as AppDbContext)?.DescartarCalidadTrasConfirmar();

            public override Task TransactionRolledBackAsync(
                DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
            {
                (eventData.Context as AppDbContext)?.DescartarCalidadTrasConfirmar();
                return Task.CompletedTask;
            }

            public override void TransactionFailed(DbTransaction transaction, TransactionErrorEventData eventData) =>
                (eventData.Context as AppDbContext)?.DescartarCalidadTrasConfirmar();

            public override Task TransactionFailedAsync(
                DbTransaction transaction, TransactionErrorEventData eventData, CancellationToken cancellationToken = default)
            {
                (eventData.Context as AppDbContext)?.DescartarCalidadTrasConfirmar();
                return Task.CompletedTask;
            }
        }
    }
}
