using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;

namespace TheBuryProject.Data.Esquema
{
    /// <summary>
    /// Resultado de comparar el historial <c>__EFMigrationsHistory</c> de la base con las migraciones del ensamblado.
    /// La garantía se limita al HISTORIAL: no detecta cambios físicos hechos a mano (columnas borradas, DDL parcial sin registro).
    /// </summary>
    public sealed record ResultadoEsquema(
        bool Verificado,
        bool TieneHistorial,
        IReadOnlyList<string> Pendientes,
        IReadOnlyList<string> Desconocidas,
        IReadOnlyList<string> Toleradas,
        Exception? Error = null)
    {
        /// <summary>Solo es compatible si se pudo leer el historial y no falta ni sobra nada (salvo lo tolerado de forma explícita).</summary>
        public bool EsCompatible => Verificado && TieneHistorial && Pendientes.Count == 0 && Desconocidas.Count == 0;

        public static ResultadoEsquema NoVerificable(Exception error) => new(false, false, [], [], [], error);

        /// <summary>Detalle SOLO para el log: nunca se devuelve por HTTP.</summary>
        public string Describir()
        {
            if (!Verificado)
                return "no se pudo verificar (base inaccesible o historial ilegible): " + Error?.Message;
            var partes = new List<string>();
            if (!TieneHistorial)
                partes.Add("la base no tiene historial de migraciones (__EFMigrationsHistory)");
            if (Pendientes.Count > 0)
                partes.Add($"{Pendientes.Count} pendiente(s): {string.Join(", ", Pendientes)}");
            if (Desconocidas.Count > 0)
                partes.Add($"{Desconocidas.Count} en la base que este código no conoce: {string.Join(", ", Desconocidas)}");
            if (Toleradas.Count > 0)
                partes.Add($"{Toleradas.Count} posterior(es) tolerada(s) por configuración: {string.Join(", ", Toleradas)}");
            return partes.Count == 0 ? "historial al día" : string.Join("; ", partes);
        }
    }

    /// <summary>Comprobación de solo lectura (SELECT): funciona con el usuario de la aplicación, sin DDL, y nunca migra.</summary>
    public static class VerificadorEsquema
    {
        /// <summary>
        /// Lista EXACTA (separada por coma o punto y coma) de migraciones más nuevas que el operador decidió tolerar, para poder volver a
        /// una imagen anterior sobre una base ya migrada (docs/compatibilidad-esquema.md). No tolera nunca migraciones pendientes.
        /// </summary>
        public const string ClaveToleradas = "Database:MigracionesPosterioresToleradas";

        public static IReadOnlyCollection<string> LeerToleradas(IConfiguration configuration) =>
            (configuration[ClaveToleradas] ?? string.Empty)
                .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        /// <summary>
        /// Comprobación previa a cualquier DDL: sin una lectura verificada no se migra, porque no se sabe si la base tiene migraciones
        /// desconocidas. Una base que no existe se crea vacía y se vuelve a verificar. Si existe pero no se puede leer, lanza.
        /// </summary>
        public static async Task<ResultadoEsquema> VerificarAntesDeMigrarAsync(
            AppDbContext context, IReadOnlyCollection<string> toleradas, CancellationToken cancellationToken = default)
        {
            var resultado = await VerificarAsync(context, toleradas, cancellationToken);
            if (resultado.Verificado)
                return resultado;

            var creador = context.GetService<IRelationalDatabaseCreator>();
            if (!await creador.ExistsAsync(cancellationToken))
            {
                await creador.CreateAsync(cancellationToken);
                resultado = await VerificarAsync(context, toleradas, cancellationToken);
            }

            return resultado.Verificado
                ? resultado
                : throw new InvalidOperationException(
                    "No se migra: no se pudo leer el historial de migraciones de una base existente.", resultado.Error);
        }

        public static async Task<ResultadoEsquema> VerificarAsync(
            AppDbContext context, IReadOnlyCollection<string> toleradas, CancellationToken cancellationToken = default)
        {
            try
            {
                // Abrir primero: sin conexión EF informaría "no hay historial" y se confundiría una caída con una base vacía.
                await context.Database.OpenConnectionAsync(cancellationToken);
                try
                {
                    var conocidas = context.Database.GetMigrations().ToList();
                    var tieneHistorial = await context.GetService<IHistoryRepository>().ExistsAsync(cancellationToken);
                    var aplicadas = tieneHistorial
                        ? (await context.Database.GetAppliedMigrationsAsync(cancellationToken)).ToList()
                        : [];

                    // Las dos diferencias se calculan por separado: una base puede tener a la vez pendientes y desconocidas.
                    var pendientes = conocidas.Except(aplicadas, StringComparer.OrdinalIgnoreCase).ToList();
                    var sobrantes = aplicadas.Except(conocidas, StringComparer.OrdinalIgnoreCase).ToList();
                    var aceptadas = sobrantes.Where(m => toleradas.Contains(m, StringComparer.OrdinalIgnoreCase)).ToList();

                    return new ResultadoEsquema(true, tieneHistorial, pendientes, sobrantes.Except(aceptadas).ToList(), aceptadas);
                }
                finally
                {
                    await context.Database.CloseConnectionAsync();
                }
            }
            catch (Exception ex)
            {
                return ResultadoEsquema.NoVerificable(ex);
            }
        }
    }
}
