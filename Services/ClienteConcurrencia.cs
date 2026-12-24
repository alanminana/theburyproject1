using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TheBuryProject.Data;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services
{
    /// <summary>
    /// H-24: serializa la BAJA de un cliente contra el ALTA de sus créditos. El recurso compartido es la fila de
    /// <c>Clientes</c>: ambos flujos toman el lock de actualización antes de leer/escribir, de modo que
    /// "no tiene créditos vigentes" (baja) y "el cliente está activo" (alta de crédito) no se evalúan sobre estados
    /// intermedios: o el crédito se crea y la baja se rechaza, o la baja se confirma y el crédito se rechaza.
    ///
    /// Orden de locks (global): Crédito -> Cliente -> Venta. El cobro y los punitorios toman el Crédito y después ACTUALIZAN el
    /// Cliente (scoring), así que ningún flujo puede pedir el lock del Cliente y luego el de un Crédito. El alta de crédito toma
    /// solo el Cliente (el crédito aún no existe). Debe invocarse con una transacción abierta.
    /// SQL Server: <c>UPDLOCK, HOLDLOCK, ROWLOCK</c> sobre la PK; otros proveedores (SQLite de tests): no-op.
    /// </summary>
    internal static class ClienteConcurrencia
    {
        public static async Task BloquearAsync(AppDbContext context, int clienteId, CancellationToken cancellationToken = default)
        {
            if (!context.Database.IsSqlServer())
                return;

            await context.Database
                .SqlQuery<int>($"SELECT [Id] AS [Value] FROM [Clientes] WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE [Id] = {clienteId}")
                .ToListAsync(cancellationToken);
        }

        /// <summary>
        /// Serializa el «control del mismo CUIL + guardado» de un mismo CUIL, CUIT o CDI: dos altas o ediciones a la vez con el mismo
        /// número verían las dos que no hay otro cliente y se guardarían las dos. Toma un lock de aplicación (<c>sp_getapplock</c>, dueño =
        /// transacción, recurso = hash del CUIL), así que quien llega segundo espera y al entrar ve al primero. Si no hay una transacción
        /// abierta abre una propia y la devuelve para que el llamador la confirme después de guardar; si ya hay una, el lock vive hasta que
        /// esa termine. Se llama antes del control. Es una hoja de la cadena de locks: quien lo retiene solo lee y escribe su cliente.
        /// Sin CUIL cargado (null) o con otro proveedor (SQLite de tests, un único escritor): no hace nada y devuelve null.
        /// </summary>
        public static async Task<IDbContextTransaction?> SerializarPorCuilAsync(AppDbContext context, string? cuil, CancellationToken cancellationToken = default)
        {
            if (cuil == null || !context.Database.IsSqlServer())
                return null;

            var propia = context.Database.CurrentTransaction == null
                ? await context.Database.BeginTransactionAsync(cancellationToken)
                : null;
            try
            {
                var recurso = "cliente:cuil:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(cuil)));
                var resultado = new SqlParameter("@rc", System.Data.SqlDbType.Int) { Direction = System.Data.ParameterDirection.Output };
                await context.Database.ExecuteSqlRawAsync(
                    "EXEC @rc = sp_getapplock @Resource = @r, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 20000",
                    new object[] { resultado, new SqlParameter("@r", recurso) }, cancellationToken);
                if (resultado.Value is int rc && rc < 0)
                    throw new InvalidOperationException("Otro usuario está guardando un cliente con el mismo CUIL o CUIT. Esperá un momento y volvé a intentar.");
                return propia;
            }
            catch
            {
                if (propia != null)
                    await propia.DisposeAsync();
                throw;
            }
        }

        /// <summary>Estados de crédito que ya no tienen deuda ni gestión pendiente: permiten dar de baja al cliente.</summary>
        public static bool EsCreditoCerrado(EstadoCredito estado) =>
            estado is EstadoCredito.Finalizado or EstadoCredito.Rechazado or EstadoCredito.Cancelado;

        /// <summary>Lee de la base (no del tracker) si el cliente sigue activo (existe y no está dado de baja).</summary>
        public static Task<bool> EstaActivoAsync(AppDbContext context, int clienteId, CancellationToken cancellationToken = default) =>
            context.Clientes.AsNoTracking().AnyAsync(c => c.Id == clienteId && !c.IsDeleted, cancellationToken);
    }
}
