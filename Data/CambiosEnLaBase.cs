using System.Data.Common;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Data
{
    /// <summary>
    /// Cuenta los cambios que se escribieron en la base mientras corre una operación (guardados de EF, <c>ExecuteUpdate</c>,
    /// <c>ExecuteDelete</c> y SQL de escritura), con cualquier contexto: el de la petición o uno propio de un servicio. Lo usa la
    /// auditoría para no anotar como hecho algo que no cambió nada (una venta que no existe y responde «eliminada», un proceso sin
    /// pendientes). La medición viaja con el flujo asíncrono de la operación y no la ven otras peticiones.
    /// </summary>
    internal static class CambiosEnLaBase
    {
        private static readonly AsyncLocal<Medicion?> Actual = new();

        /// <summary>Empieza a contar; al desecharla vuelve la medición que hubiera antes.</summary>
        public static Medicion Medir()
        {
            var medicion = new Medicion(Actual.Value);
            Actual.Value = medicion;
            return medicion;
        }

        private static void Sumar(int filas)
        {
            if (filas > 0)
                Actual.Value?.Sumar(filas);
        }

        public sealed class Medicion : IDisposable
        {
            private readonly Medicion? _anterior;
            private int _filas;

            internal Medicion(Medicion? anterior) => _anterior = anterior;

            /// <summary>Filas escritas desde que empezó la medición.</summary>
            public int Filas => Volatile.Read(ref _filas);

            internal void Sumar(int filas)
            {
                Interlocked.Add(ref _filas, filas);
                _anterior?.Sumar(filas);
            }

            public void Dispose() => Actual.Value = _anterior;
        }

        /// <summary>
        /// Lo que guarda <c>SaveChanges</c>, sin las filas de la propia auditoría: un evento de «denegado» o de un intento no es un
        /// cambio de la persona. Se cuenta antes de guardar (después ya no se distingue qué era) y se suma si el guardado terminó bien.
        /// </summary>
        internal sealed class GuardadoInterceptor : SaveChangesInterceptor
        {
            public static readonly GuardadoInterceptor Instancia = new();

            private static readonly ConditionalWeakTable<DbContext, StrongBox<int>> PorGuardar = new();

            public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
            {
                Contar(eventData.Context);
                return result;
            }

            public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
                DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
            {
                Contar(eventData.Context);
                return ValueTask.FromResult(result);
            }

            public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
            {
                SumarLoContado(eventData.Context, result);
                return result;
            }

            public override ValueTask<int> SavedChangesAsync(
                SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
            {
                SumarLoContado(eventData.Context, result);
                return ValueTask.FromResult(result);
            }

            public override void SaveChangesFailed(DbContextErrorEventData eventData) => Descartar(eventData.Context);

            public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
            {
                Descartar(eventData.Context);
                return Task.CompletedTask;
            }

            public override void SaveChangesCanceled(DbContextEventData eventData) => Descartar(eventData.Context);

            public override Task SaveChangesCanceledAsync(DbContextEventData eventData, CancellationToken cancellationToken = default)
            {
                Descartar(eventData.Context);
                return Task.CompletedTask;
            }

            // Fuera de una medición (procesos automáticos, arranque) no se recorre nada.
            private static void Contar(DbContext? contexto)
            {
                if (contexto == null || Actual.Value == null)
                    return;
                var cambios = contexto.ChangeTracker.Entries().Count(e =>
                    e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted && e.Entity is not SeguridadEventoAuditoria);
                PorGuardar.AddOrUpdate(contexto, new StrongBox<int>(cambios));
            }

            private static void SumarLoContado(DbContext? contexto, int result)
            {
                if (contexto == null || !PorGuardar.TryGetValue(contexto, out var contado))
                    return;
                PorGuardar.Remove(contexto);
                if (result > 0)
                    Sumar(contado.Value);
            }

            private static void Descartar(DbContext? contexto)
            {
                if (contexto != null)
                    PorGuardar.Remove(contexto);
            }
        }

        /// <summary>Lo que escriben <c>ExecuteUpdate</c>, <c>ExecuteDelete</c> y el SQL directo (un bloqueo devuelve -1 y no cuenta).</summary>
        internal sealed class ComandoInterceptor : DbCommandInterceptor
        {
            public static readonly ComandoInterceptor Instancia = new();

            public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
            {
                SumarSiEscribe(eventData, result);
                return result;
            }

            public override ValueTask<int> NonQueryExecutedAsync(
                DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
            {
                SumarSiEscribe(eventData, result);
                return ValueTask.FromResult(result);
            }

            // Los comandos de SaveChanges ya los cuenta GuardadoInterceptor.
            private static void SumarSiEscribe(CommandExecutedEventData eventData, int result)
            {
                if (eventData.CommandSource is CommandSource.ExecuteUpdate or CommandSource.ExecuteDelete or CommandSource.ExecuteSqlRaw)
                    Sumar(result);
            }
        }
    }
}
