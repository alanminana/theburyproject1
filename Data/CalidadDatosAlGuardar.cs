using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;

namespace TheBuryProject.Data
{
    /// <summary>
    /// Detección continua de Calidad de datos: todo guardado que toca un maestro (por cualquier camino: formularios,
    /// «Completar datos», lotes de precios, importación) revalida esos registros. Es derivada: nunca bloquea ni hace fallar
    /// el guardado; si falla, se registra y la próxima revisión integral la corrige.
    /// </summary>
    internal static class CalidadDatosAlGuardar
    {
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
                    ProductoCaracteristica pc => (EntidadMaestra.Producto, (object?)(pc.Producto as object ?? pc)),
                    _ => (default(EntidadMaestra), null)
                };
                if (objeto is null)
                    continue;
                (tocados ??= new Tocados()).Entradas.Add((entidad, objeto));
            }
            return tocados;
        }

        public static async Task RevalidarAsync(AppDbContext db, Tocados tocados, CancellationToken ct)
        {
            try
            {
                foreach (var grupo in tocados.Entradas.GroupBy(e => e.Entidad))
                {
                    var ids = grupo.Select(e => Id(e.Objeto)).Where(id => id > 0).ToHashSet();
                    await RevalidadorCalidad.RevalidarAsync(db, grupo.Key, ids, OrigenInconsistencia.Edicion, db.UsuarioAuditoria, ct);
                }
            }
            catch (OperationCanceledException)
            {
                Descartar(db);
                throw;
            }
            catch (Exception ex)
            {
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
                if (entry.State == EntityState.Added)
                    entry.State = EntityState.Detached;
                else if (entry.State == EntityState.Modified)
                    entry.Reload();
            }
        }
    }
}
