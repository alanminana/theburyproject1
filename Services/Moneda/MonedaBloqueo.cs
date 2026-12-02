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
            if (context.Database.CurrentTransaction == null)
                throw new InvalidOperationException("El bloqueo de moneda exige una transacción abierta.");

            var resultado = new SqlParameter("@rc", SqlDbType.Int) { Direction = ParameterDirection.Output };
            await context.Database.ExecuteSqlRawAsync(
                "EXEC @rc = sp_getapplock @Resource = @recurso, @LockMode = @modo, @LockOwner = 'Transaction', @LockTimeout = @espera",
                new object[]
                {
                    resultado,
                    new SqlParameter("@recurso", recurso),
                    new SqlParameter("@modo", exclusivo ? "Exclusive" : "Shared"),
                    new SqlParameter("@espera", EsperaMilisegundos)
                },
                cancellationToken);

            if (resultado.Value is int codigo && codigo < 0)
                throw new MonedaOcupadaException();
        }
    }

    /// <summary>Otra operación de moneda retiene el bloqueo.</summary>
    public sealed class MonedaOcupadaException()
        : InvalidOperationException("Hay otra operación de moneda en curso. Esperá a que termine y volvé a intentar.");
}
