using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// Bloqueos de aplicación (<c>sp_getapplock</c>) del módulo de moneda. Viven en la base, así que excluyen también
    /// entre instancias. Se toman con una transacción abierta y ANTES de leer el estado que se valida: quien llega
    /// segundo espera y, al entrar, ve lo que confirmó el primero. En SQLite (tests) no hacen nada: hay un solo escritor.
    /// </summary>
    internal static class MonedaBloqueo
    {
        public const string CargaManual = "moneda:carga-manual";

        /// <summary>
        /// Compartido para toda escritura de precios; exclusivo para las conversiones. Así ninguna escritura se
        /// intercala con una activación, revaluación o reversión.
        /// </summary>
        public const string Precios = "moneda:precios";

        private const int EsperaMilisegundos = 20000;

        public static async Task TomarAsync(
            AppDbContext context, string recurso, bool exclusivo = true, CancellationToken cancellationToken = default)
        {
            if (!context.Database.IsSqlServer())
                return;
            // La operación comercial en curso ya tiene el compartido: pedirlo otra vez podría quedar encolado detrás de
            // una conversión que está esperando a esta misma operación.
            if (!exclusivo && recurso == Precios && context.PreciosAsegurados)
                return;
            if (context.Database.CurrentTransaction == null)
                throw new InvalidOperationException("El bloqueo de moneda exige una transacción abierta.");

            await PedirAsync(context, recurso, exclusivo, "Transaction", cancellationToken);
        }

        /// <summary>
        /// Para una operación comercial que lee precios o costos y mueve stock (venta, conversión de presupuesto, orden de
        /// Mercado Libre, devolución, recepción, ajuste): mantiene el compartido de punta a punta. Tiene que ser lo
        /// PRIMERO que hace la operación, antes de cualquier lectura o bloqueo. Así toda la operación usa una sola
        /// cotización y una conversión no le cambia la versión de fila de los productos a mitad de camino.
        /// Se libera al descartar lo devuelto, después de confirmar la transacción. Anidado no hace nada.
        /// </summary>
        public static async Task<IAsyncDisposable> AsegurarPreciosAsync(
            AppDbContext context, CancellationToken cancellationToken = default)
        {
            if (!context.Database.IsSqlServer() || context.PreciosAsegurados)
                return NadaQueLiberar.Instancia;

            // El bloqueo es de la sesión: la conexión queda abierta hasta liberarlo.
            await context.Database.OpenConnectionAsync(cancellationToken);
            try
            {
                await PedirAsync(context, Precios, exclusivo: false, "Session", cancellationToken);
            }
            catch
            {
                await context.Database.CloseConnectionAsync();
                throw;
            }

            context.PreciosAsegurados = true;
            return new Liberacion(context);
        }

        private static async Task PedirAsync(
            AppDbContext context, string recurso, bool exclusivo, string duenio, CancellationToken cancellationToken)
        {
            var resultado = new SqlParameter("@rc", SqlDbType.Int) { Direction = ParameterDirection.Output };
            await context.Database.ExecuteSqlRawAsync(
                "EXEC @rc = sp_getapplock @Resource = @recurso, @LockMode = @modo, @LockOwner = @duenio, @LockTimeout = @espera",
                new object[]
                {
                    resultado,
                    new SqlParameter("@recurso", recurso),
                    new SqlParameter("@modo", exclusivo ? "Exclusive" : "Shared"),
                    new SqlParameter("@duenio", duenio),
                    new SqlParameter("@espera", EsperaMilisegundos)
                },
                cancellationToken);

            if (resultado.Value is int codigo && codigo < 0)
                throw new MonedaOcupadaException();
        }

        private sealed class Liberacion(AppDbContext context) : IAsyncDisposable
        {
            public async ValueTask DisposeAsync()
            {
                context.PreciosAsegurados = false;
                try
                {
                    await context.Database.ExecuteSqlRawAsync(
                        "EXEC sp_releaseapplock @Resource = @recurso, @LockOwner = 'Session'",
                        new SqlParameter("@recurso", Precios));
                }
                catch (Exception ex) when (ex is SqlException or InvalidOperationException)
                {
                    // Conexión rota: SQL Server libera los bloqueos de sesión al cerrarla o reutilizarla.
                }
                finally
                {
                    await context.Database.CloseConnectionAsync();
                }
            }
        }

        private sealed class NadaQueLiberar : IAsyncDisposable
        {
            public static readonly NadaQueLiberar Instancia = new();

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    /// <summary>Otra operación de moneda retiene el bloqueo.</summary>
    public sealed class MonedaOcupadaException()
        : InvalidOperationException("Hay otra operación de moneda en curso. Esperá a que termine y volvé a intentar.");
}
