using Microsoft.EntityFrameworkCore;

namespace TheBuryProject.Data.Esquema
{
    /// <summary>Verifica una vez (acotado en el tiempo) y actualiza <see cref="EstadoEsquema"/>.</summary>
    public static class ComprobacionEsquema
    {
        private static readonly TimeSpan Limite = TimeSpan.FromSeconds(20);

        public static async Task EjecutarAsync(IServiceProvider services, CancellationToken cancellationToken = default)
        {
            using var scope = services.CreateScope();
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limite.CancelAfter(Limite);

            await using var context = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>()
                .CreateDbContextAsync(limite.Token);
            var resultado = await VerificadorEsquema.VerificarAsync(
                context, VerificadorEsquema.LeerToleradas(scope.ServiceProvider.GetRequiredService<IConfiguration>()), limite.Token);
            cancellationToken.ThrowIfCancellationRequested();

            scope.ServiceProvider.GetRequiredService<EstadoEsquema>()
                .Registrar(resultado, scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("CompatibilidadEsquema"));
        }
    }

    /// <summary>
    /// Mientras el esquema no sea compatible vuelve a verificar: recupera sin reiniciar una base que arrancó caída o un <c>migrate</c>
    /// posterior. No migra ni escribe.
    /// </summary>
    public sealed class MonitorEsquemaHostedService(IServiceProvider services, EstadoEsquema estado, ILogger<MonitorEsquemaHostedService> logger)
        : BackgroundService
    {
        private static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(10);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                while (!estado.EsCompatible)
                {
                    await Task.Delay(Intervalo, stoppingToken);
                    try
                    {
                        await ComprobacionEsquema.EjecutarAsync(services, stoppingToken);
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        logger.LogError(ex, "No se pudo comprobar la compatibilidad del esquema; se reintenta");
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Apagado normal.
            }
        }
    }
}
