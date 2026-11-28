using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace TheBuryProject.Data
{
    /// <summary>La instancia es un laboratorio y apunta a algo que no es su base exclusiva.</summary>
    public sealed class LaboratorioBaseNoPermitidaException(string mensaje) : InvalidOperationException(mensaje);

    /// <summary>
    /// Garantía del laboratorio de dolarización: una copia de trabajo marcada como laboratorio solo puede usar la base
    /// <see cref="BaseExclusiva"/> de LocalDB. Hace falta porque comparte los user-secrets con la instalación real.
    /// <para>
    /// Es laboratorio si existe el archivo local <see cref="ArchivoMarcador"/> (ignorado por Git) en el directorio de la
    /// aplicación, en el de ejecución o en alguno de sus superiores, o si <c>Laboratorio:Dolarizacion=true</c>.
    /// Sin ninguna de las dos señales no cambia nada.
    /// </para>
    /// <para>
    /// Se verifica la cadena ya resuelta (venga de donde venga) al arrancar y, con <see cref="Interceptor"/>, cada
    /// conexión que se abre, incluidas las de <c>dotnet ef … --connection</c>.
    /// </para>
    /// </summary>
    public static class LaboratorioGuard
    {
        public const string BaseExclusiva = "TheBuryDolar_dev";
        public const string ServidorExclusivo = @"(localdb)\MSSQLLocalDB";
        public const string ArchivoMarcador = ".laboratorio-dolarizacion";
        public const string ClaveConfiguracion = "Laboratorio:Dolarizacion";

        public static DbConnectionInterceptor Interceptor { get; } = new ConexionDeLaboratorio();

        public static bool EsLaboratorio(IConfiguration configuration, params string?[] directorios) =>
            configuration.GetValue(ClaveConfiguracion, false) || TieneMarcador(directorios);

        internal static bool TieneMarcador(params string?[] directorios)
        {
            foreach (var inicio in directorios)
            {
                if (string.IsNullOrWhiteSpace(inicio))
                    continue;

                for (var actual = new DirectoryInfo(inicio); actual != null; actual = actual.Parent)
                {
                    if (File.Exists(Path.Combine(actual.FullName, ArchivoMarcador)))
                        return true;
                }
            }

            return false;
        }

        /// <summary>Control de arranque: además de la base, el laboratorio solo corre en Development.</summary>
        public static void VerificarArranque(string entorno, string? connectionString)
        {
            if (!string.Equals(entorno, "Development", StringComparison.OrdinalIgnoreCase))
                throw new LaboratorioBaseNoPermitidaException(
                    $"Esta copia es un laboratorio y solo arranca en Development (entorno recibido: {entorno}).");

            if (!EsBaseDeLaboratorio(connectionString))
                throw Rechazo(connectionString);
        }

        public static bool EsBaseDeLaboratorio(string? connectionString)
        {
            if (!TryLeer(connectionString, out var cadena))
                return false;

            return EsServidorExclusivo(cadena)
                && string.Equals(cadena.InitialCatalog, BaseExclusiva, StringComparison.OrdinalIgnoreCase);
        }

        private static bool EsServidorExclusivo(SqlConnectionStringBuilder cadena) =>
            string.Equals(cadena.DataSource, ServidorExclusivo, StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrEmpty(cadena.AttachDBFilename)
            && string.IsNullOrEmpty(cadena.FailoverPartner)
            && !cadena.UserInstance;

        private static bool TryLeer(string? connectionString, out SqlConnectionStringBuilder cadena)
        {
            cadena = new SqlConnectionStringBuilder();
            if (string.IsNullOrWhiteSpace(connectionString))
                return false;

            try
            {
                cadena.ConnectionString = connectionString;
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private static LaboratorioBaseNoPermitidaException Rechazo(string? connectionString)
        {
            // Solo servidor y base: la cadena completa puede tener credenciales.
            var destino = TryLeer(connectionString, out var cadena)
                ? $"servidor «{cadena.DataSource}», base «{cadena.InitialCatalog}»"
                : "una cadena vacía o inválida";

            return new LaboratorioBaseNoPermitidaException(
                $"Laboratorio de dolarización: solo se permite la base {BaseExclusiva} en {ServidorExclusivo}; " +
                $"se recibió {destino}. No se abrió la conexión. Definí ConnectionStrings__DefaultConnection para el laboratorio.");
        }

        private sealed class ConexionDeLaboratorio : DbConnectionInterceptor
        {
            public override InterceptionResult ConnectionOpening(
                DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
            {
                Verificar(connection);
                return result;
            }

            public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
                DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
                CancellationToken cancellationToken = default)
            {
                Verificar(connection);
                return ValueTask.FromResult(result);
            }

            private static void Verificar(DbConnection connection)
            {
                var cadena = connection.ConnectionString;
                if (EsBaseDeLaboratorio(cadena))
                    return;

                // EF abre «master» solo para crear la base del laboratorio cuando todavía no existe.
                if (TryLeer(cadena, out var leida) && EsServidorExclusivo(leida)
                    && string.Equals(leida.InitialCatalog, "master", StringComparison.OrdinalIgnoreCase))
                    return;

                throw Rechazo(cadena);
            }
        }
    }
}
