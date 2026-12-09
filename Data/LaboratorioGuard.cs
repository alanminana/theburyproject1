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

        /// <summary>Base exclusiva del laboratorio de la fase 4 (créditos en dólares): independiente de la de las fases 1 a 3.</summary>
        public const string BaseFase4 = "TheBuryDolar_f4";

        /// <summary>Fase 4.7 (complementos financieros): base propia, para no alterar el laboratorio congelado de la fase 4 (<see cref="BaseFase4"/>).</summary>
        public const string BaseFase47 = "TheBuryDolar_f47";

        /// <summary>Fase 4.8 (operación multimoneda): base propia, para no alterar el laboratorio de la 4.7 (<see cref="BaseFase47"/>).</summary>
        public const string BaseFase48 = "TheBuryDolar_f48";

        /// <summary>Fase 4.9 (venta comercial en dólares): base propia, para no alterar el laboratorio congelado de la 4.8 (<see cref="BaseFase48"/>).</summary>
        public const string BaseFase49 = "TheBuryDolar_f49";

        /// <summary>Fase 5 (ensayo de integración F1..F4.9 sobre una base de <c>main</c>): base propia, independiente de los laboratorios de cada fase.</summary>
        public const string BaseFase5 = "TheBuryDolar_f5";

        /// <summary>Bases de laboratorio donde puede aplicarse el esquema de créditos en dólares (fase 4 y siguientes).</summary>
        public static readonly IReadOnlyList<string> BasesLaboratorioDolares = new[] { BaseFase4, BaseFase47, BaseFase48, BaseFase49, BaseFase5 };

        /// <summary>
        /// Base que admite ESTA copia. Por defecto <see cref="BaseExclusiva"/>; si el archivo marcador trae un nombre de base en
        /// su primera línea (p. ej. <see cref="BaseFase4"/>) se usa ese. Solo se admiten nombres de la lista cerrada
        /// <see cref="BasesConocidas"/>: un marcador no puede apuntar el laboratorio a una base arbitraria o real.
        /// </summary>
        public static string BaseActiva { get; private set; } = BaseExclusiva;

        public static readonly IReadOnlyList<string> BasesConocidas = new[] { BaseExclusiva, BaseFase4, BaseFase47, BaseFase48, BaseFase49, BaseFase5 };

        /// <summary>Interpreta el contenido del marcador: vacío = base por defecto; un nombre conocido = esa base; otro valor = error.</summary>
        public static string LeerBaseDeMarcador(string? contenido)
        {
            var nombre = (contenido ?? string.Empty)
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault();
            if (string.IsNullOrWhiteSpace(nombre))
                return BaseExclusiva;
            var conocida = BasesConocidas.FirstOrDefault(b => string.Equals(b, nombre, StringComparison.OrdinalIgnoreCase));
            return conocida ?? throw new LaboratorioBaseNoPermitidaException(
                $"El marcador de laboratorio nombra la base «{nombre}», que no es un laboratorio conocido ({string.Join(", ", BasesConocidas)}).");
        }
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
                    var marcador = Path.Combine(actual.FullName, ArchivoMarcador);
                    if (File.Exists(marcador))
                    {
                        BaseActiva = LeerBaseDeMarcador(File.ReadAllText(marcador));
                        return true;
                    }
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
                && string.Equals(cadena.InitialCatalog, BaseActiva, StringComparison.OrdinalIgnoreCase);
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
                $"Laboratorio de dolarización: solo se permite la base {BaseActiva} en {ServidorExclusivo}; " +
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

            // Sin excepciones, tampoco para «master»: el interceptor no distingue la conexión administrativa de EF de un
            // «--connection» que apunte a master. Por eso la base del laboratorio se crea una vez por fuera de la aplicación.
            private static void Verificar(DbConnection connection)
            {
                if (!EsBaseDeLaboratorio(connection.ConnectionString))
                    throw Rechazo(connection.ConnectionString);
            }
        }
    }
}
