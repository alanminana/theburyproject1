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
    /// <summary>
    /// Última defensa de la migración de la fase 4: bloquea el DDL que agrega sus columnas contra cualquier base que no sea su
    /// laboratorio, venga de donde venga (arranque, <c>--migrate</c>, <c>dotnet ef database update</c> o un script). Se evalúa sobre la
    /// conexión del propio comando, así que no depende de qué guarda se haya consultado antes.
    /// </summary>
    public sealed class GuardDdlFase4Interceptor(IConfiguration configuration) : Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor
    {
        private static readonly System.Text.RegularExpressions.Regex Ddl = new(
            @"TipoCambioOrigen|TipoCambioCobro|CreditosEnDolaresHabilitados|CK_Creditos_Modalidad_Dolares|Credito_Dolarizacion_Fase4_Modelo|PermiteDolares|Credito_Dolarizacion_Fase45_Habilitacion" +
            @"|Credito_Dolarizacion_Fase47_Complementos|TasaMensualUsd|GastosAdministrativosDolares|MontoGastosUsd|DiferenciaCambio|ComprobantesDiferenciaCambio" +
            @"|Moneda_Fase48_|PreferenciasMonedaUsuario|MovimientosCajaDolares|MontoInicialUsd|ArqueoDolares|MonedaCobro" +
            @"|CobrosDolaresPendientes|VueltoMaximoUsd|VueltoPesos|TrasladosDolares" +
            @"|Moneda_A10_|InstalacionDolares|Moneda_Fase49_|ClaveConfirmacion|MonedaComercial|TotalPactadoUsd|CotizacionPactada|CotizacionFactura|PactoUsd|PactadoUsd|CotizacionPacto",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

        public override Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> NonQueryExecuting(
            System.Data.Common.DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData eventData,
            Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result)
        {
            Verificar(command);
            return result;
        }

        public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int>> NonQueryExecutingAsync(
            System.Data.Common.DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData eventData,
            Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Verificar(command);
            return ValueTask.FromResult(result);
        }

        /// <summary>Una base con usuarios cargados es una instalación real; durante una migración desde cero todavía no hay ninguno.</summary>
        private static bool BaseConDatosReales(System.Data.Common.DbCommand origen)
        {
            if (origen.Connection is null)
                return true; // sin conexión no se puede comprobar: se falla cerrado
            using var consulta = origen.Connection.CreateCommand();
            consulta.Transaction = origen.Transaction;
            consulta.CommandText =
                "SELECT CASE WHEN OBJECT_ID(N'dbo.AspNetUsers', N'U') IS NOT NULL AND EXISTS (SELECT 1 FROM dbo.AspNetUsers) THEN 1 ELSE 0 END";
            return Convert.ToInt32(consulta.ExecuteScalar()) == 1;
        }

        private void Verificar(System.Data.Common.DbCommand command)
        {
            if (!Ddl.IsMatch(command.CommandText))
                return;
            if (MigracionesGuard.Fase4Habilitada(command.Connection?.ConnectionString, configuration))
                return;
            if (!BaseConDatosReales(command))
                return; // base nueva o vacía (CI, instalación nueva): el esquema completo se crea sin pedir nada

            throw new MigracionesNoAutorizadasException(
                $"La migración {MigracionesGuard.MigracionFase4} (créditos en dólares, fase 4) solo se aplica en el laboratorio " +
                $"({LaboratorioGuard.BaseFase4}) o con {MigracionesGuard.ClaveHabilitacionFase4}=true. No se modificó nada.");
        }
    }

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
                var cadena = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString);
                return string.Equals(cadena.DataSource, LaboratorioGuard.ServidorExclusivo, StringComparison.OrdinalIgnoreCase)
                    && LaboratorioGuard.BasesLaboratorioDolares.Contains(cadena.InitialCatalog, StringComparer.OrdinalIgnoreCase);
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
