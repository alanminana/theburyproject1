using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace TheBuryProject.Data
{
    /// <summary>
    /// Cuenta las filas que se escribieron en la base mientras corre una operación (guardados de EF, <c>ExecuteUpdate</c>,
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

        /// <summary>Lo que guarda <c>SaveChanges</c>.</summary>
        internal sealed class GuardadoInterceptor : SaveChangesInterceptor
        {
            public static readonly GuardadoInterceptor Instancia = new();

            public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
            {
                Sumar(result);
                return result;
            }

            public override ValueTask<int> SavedChangesAsync(
                SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
            {
                Sumar(result);
                return ValueTask.FromResult(result);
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
