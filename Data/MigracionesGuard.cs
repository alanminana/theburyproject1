using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace TheBuryProject.Data
{
    /// <summary>La base ya tiene historial de migraciones y hay pendientes sin habilitación explícita.</summary>
    public sealed class MigracionesNoAutorizadasException(string mensaje) : InvalidOperationException(mensaje);

    /// <summary>
    /// D-04 / protección de bases reales: el arranque normal de la app (y <c>--configurar-documentos</c>) NUNCA aplica migraciones
    /// pendientes sobre una base que ya tiene historial, salvo habilitación explícita: <c>Database:AllowMigrations=true</c>
    /// (env <c>Database__AllowMigrations</c>) o el modo <c>--migrate</c> (servicio one-shot de docker-compose, que es explícito por definición).
    /// Una base nueva o vacía (sin historial) se sigue creando sin pedir nada. Si no está autorizado se corta ANTES de migrar y de sembrar.
    /// </summary>
    public static class MigracionesGuard
    {
        public const string ClaveConfiguracion = "Database:AllowMigrations";

        /// <summary>Migración de la fase 4 (créditos en dólares). Mientras C-00 y C-13 estén pendientes solo corre en el laboratorio.</summary>
        public const string MigracionFase4 = "Credito_Dolarizacion_Fase4_Modelo";

        public const string ClaveHabilitacionFase4 = "Database:AllowDolarizacionFase4";

        /// <summary>
        /// Las migraciones de la fase 4 NO se aplican a una base con historial salvo en su laboratorio (<see cref="LaboratorioGuard.BaseFase4"/>)
        /// o con <c>Database:AllowDolarizacionFase4=true</c>. A diferencia de <c>AllowMigrations</c> y de <c>--migrate</c>, esta
        /// protección no la levanta una habilitación genérica: hace falta nombrar la fase 4 de forma explícita.
        /// </summary>
        public static bool Fase4Habilitada(string? connectionString, IConfiguration configuration)
        {
            if (configuration.GetValue(ClaveHabilitacionFase4, false))
                return true;
            if (string.IsNullOrWhiteSpace(connectionString))
                return false;
            try
            {
                return string.Equals(new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString).InitialCatalog,
                    LaboratorioGuard.BaseFase4, StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public static async Task AsegurarAutorizadoAsync(AppDbContext context, IConfiguration configuration, bool explicitoPorComando = false)
        {
            await ExigirHabilitacionFase4Async(context, configuration);

            if (explicitoPorComando || configuration.GetValue(ClaveConfiguracion, false))
                return;

            try
            {
                // La base todavía no existe: no hay nada real que proteger. Una base inaccesible NO es "no existe": ExistsAsync lanza
                // y se falla cerrado más abajo (antes CanConnectAsync devolvía false ante un fallo transitorio y dejaba migrar).
                if (!await context.GetService<Microsoft.EntityFrameworkCore.Storage.IRelationalDatabaseCreator>().ExistsAsync())
                    return;

                var pendientes = (await context.Database.GetPendingMigrationsAsync()).ToList();
                if (pendientes.Count == 0)
                    return;

                var aplicadas = (await context.Database.GetAppliedMigrationsAsync()).Any();
                if (!aplicadas && !await TieneTablasDeUsuarioAsync(context))
                    return; // base realmente vacía: crear el esquema inicial no es tocar una base real

                var detalle = aplicadas
                    ? $"tiene {pendientes.Count} migración(es) pendiente(s) ({string.Join(", ", pendientes.Take(5))}{(pendientes.Count > 5 ? ", …" : "")})"
                    : "tiene tablas pero NO tiene historial de migraciones";
                throw new MigracionesNoAutorizadasException(
                    $"La base {detalle} y la migración NO está habilitada. El arranque no modificó el esquema ni sembró datos. " +
                    $"Para aplicarla: hacer respaldo y habilitar explícitamente con {ClaveConfiguracion}=true (env Database__AllowMigrations=true) " +
                    "o ejecutar TheBuryProyect.dll --migrate.");
            }
            catch (MigracionesNoAutorizadasException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Si no se puede verificar el estado del esquema tampoco se arranca (falla cerrada).
                throw new MigracionesNoAutorizadasException(
                    "No se pudo verificar el estado de las migraciones de la base; el arranque se detiene sin modificar nada: " + ex.Message);
            }
        }

        private static async Task ExigirHabilitacionFase4Async(AppDbContext context, IConfiguration configuration)
        {
            try
            {
                if (Fase4Habilitada(context.Database.GetConnectionString(), configuration))
                    return;

                if (!await context.GetService<Microsoft.EntityFrameworkCore.Storage.IRelationalDatabaseCreator>().ExistsAsync())
                    return; // base nueva: se crea el esquema completo (CI, instalaciones nuevas), no se modifica una base real

                if (!(await context.Database.GetAppliedMigrationsAsync()).Any())
                    return;

                var pendientes = await context.Database.GetPendingMigrationsAsync();
                if (!pendientes.Any(m => m.EndsWith("_" + MigracionFase4, StringComparison.Ordinal)))
                    return;
            }
            catch (Exception ex)
            {
                throw new MigracionesNoAutorizadasException(
                    "No se pudo verificar si hay migraciones de la fase 4 pendientes; el arranque se detiene sin modificar nada: " + ex.Message);
            }

            throw new MigracionesNoAutorizadasException(
                $"La base tiene pendiente la migración {MigracionFase4} (créditos en dólares, fase 4), que solo se aplica en el laboratorio " +
                $"({LaboratorioGuard.BaseFase4}) hasta que el propietario la autorice. Ni {ClaveConfiguracion} ni --migrate la habilitan; " +
                $"hace falta {ClaveHabilitacionFase4}=true. No se modificó nada.");
        }

        /// <summary>Diseño (CLI de EF): apuntar a la base real exige la misma habilitación explícita que el arranque.</summary>
        public static void ValidarDestinoDeDiseno(string? connectionString, IConfiguration configuration)
        {
            if (EsBaseRealOIndeterminada(connectionString) && !configuration.GetValue(ClaveConfiguracion, false))
            {
                throw new MigracionesNoAutorizadasException(
                    "El CLI de EF apunta a la base real 'TheBuryProjectDb' (o a una conexión sin base explícita) sin habilitación explícita. " +
                    $"Para operar contra ella usar un respaldo/clon o habilitar {ClaveConfiguracion}=true (env Database__AllowMigrations=true) " +
                    "con autorización del propietario.");
            }
        }

        /// <summary>Catálogo = TheBuryProjectDb, o vacío (el login podría caer en su base predeterminada): se trata como real.</summary>
        public static bool EsBaseRealOIndeterminada(string? connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString)) return true;
            var catalogo = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString).InitialCatalog;
            return string.IsNullOrWhiteSpace(catalogo)
                || string.Equals(catalogo, "TheBuryProjectDb", StringComparison.OrdinalIgnoreCase);
        }

        private static async Task<bool> TieneTablasDeUsuarioAsync(AppDbContext context)
        {
            var sql = context.Database.IsSqlServer()
                ? "SELECT COUNT(*) FROM sys.tables WHERE name <> '__EFMigrationsHistory'"
                : "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name <> '__EFMigrationsHistory' AND name NOT LIKE 'sqlite_%'";
            var conn = context.Database.GetDbConnection();
            var abierta = conn.State == System.Data.ConnectionState.Open;
            if (!abierta) await conn.OpenAsync();
            try
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
            }
            finally
            {
                if (!abierta) await conn.CloseAsync();
            }
        }
    }


    /// <summary>
    /// Solo en tiempo de diseño (lo agrega AppDbContextFactory): bloquea ABRIR una conexión a la base real sin habilitación, aunque el destino
    /// se haya cambiado después de crear el contexto (<c>dotnet ef database update --connection …</c>).
    /// </summary>
    public sealed class GuardConexionRealInterceptor(IConfiguration configuration) : Microsoft.EntityFrameworkCore.Diagnostics.DbConnectionInterceptor
    {
        public override Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult ConnectionOpening(
            System.Data.Common.DbConnection connection, Microsoft.EntityFrameworkCore.Diagnostics.ConnectionEventData eventData,
            Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult result)
        {
            MigracionesGuard.ValidarDestinoDeDiseno(connection.ConnectionString, configuration);
            return result;
        }

        public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult> ConnectionOpeningAsync(
            System.Data.Common.DbConnection connection, Microsoft.EntityFrameworkCore.Diagnostics.ConnectionEventData eventData,
            Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult result, CancellationToken cancellationToken = default)
        {
            MigracionesGuard.ValidarDestinoDeDiseno(connection.ConnectionString, configuration);
            return ValueTask.FromResult(result);
        }
    }
}
