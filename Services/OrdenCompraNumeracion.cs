using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Número de una orden de compra: «{prefijo}-{año}-{NNNN}» (<see cref="OrdenCompraService"/>).
    /// <list type="bullet">
    /// <item>B-10 (P-45): el año es el de la fecha comercial de Argentina, no el de la hora UTC; con UTC, el 31/12 después de las 21 h las
    /// órdenes salían con el año siguiente.</item>
    /// <item>B-10 (P-45): la secuencia es el mayor sufijo NUMÉRICO del prefijo y el año. Ordenados como texto, «…-10000» quedaba antes que
    /// «…-9999» y el número siguiente se repetía.</item>
    /// <item>B-5 (P-43): el alta lo asigna al guardar, serializada con <see cref="ReservarAsync"/>.</item>
    /// </list>
    /// </summary>
    internal static class OrdenCompraNumeracion
    {
        /// <summary>Lo que va antes de la secuencia, por ejemplo «OC-2027-».</summary>
        public static string Raiz(string prefijo, DateOnly fechaComercial) =>
            $"{prefijo}-{fechaComercial.Year.ToString(CultureInfo.InvariantCulture)}-";

        /// <summary>
        /// El número que sigue a los que empiezan con <paramref name="raiz"/>: el mayor sufijo numérico más uno, con al menos cuatro
        /// dígitos. Los que no terminan en un número de hasta nueve dígitos (otro formato, un número cargado a mano) no cuentan.
        /// </summary>
        public static string Siguiente(string raiz, IEnumerable<string> numerosExistentes)
        {
            var mayor = 0;
            foreach (var numero in numerosExistentes)
            {
                // Como la comparación de la base (collation sin distinción de mayúsculas) que usa el índice único del número.
                if (!numero.StartsWith(raiz, StringComparison.OrdinalIgnoreCase))
                    continue;

                var sufijo = numero.AsSpan(raiz.Length);
                if (sufijo.Length is > 0 and <= 9
                    && int.TryParse(sufijo, NumberStyles.None, CultureInfo.InvariantCulture, out var secuencia)
                    && secuencia > mayor)
                {
                    mayor = secuencia;
                }
            }

            return $"{raiz}{(mayor + 1).ToString("D4", CultureInfo.InvariantCulture)}";
        }

        /// <summary>
        /// Serializa el «calcular el número siguiente + guardar la orden» de las altas sin número: dos a la vez calcularían el mismo. Toma
        /// un lock de aplicación (<c>sp_getapplock</c>, dueño = transacción, un único recurso para toda la numeración), así que quien llega
        /// segundo espera a que el primero confirme y al entrar ya ve su número. Va con la transacción abierta, después del candado del
        /// proveedor: es una hoja de la cadena de locks (quien lo retiene solo lee los números e inserta su orden). Otros proveedores
        /// (SQLite de tests, un único escritor): no hace nada.
        /// </summary>
        public static async Task ReservarAsync(AppDbContext context)
        {
            if (!context.Database.IsSqlServer())
                return;

            var resultado = new SqlParameter("@rc", System.Data.SqlDbType.Int) { Direction = System.Data.ParameterDirection.Output };
            await context.Database.ExecuteSqlRawAsync(
                "EXEC @rc = sp_getapplock @Resource = 'ordencompra:numeracion', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 20000",
                resultado);

            if (resultado.Value is int rc && rc < 0)
                throw new InvalidOperationException("Otra persona está guardando una orden de compra. Esperá un momento y volvé a intentar.");
        }
    }
}
