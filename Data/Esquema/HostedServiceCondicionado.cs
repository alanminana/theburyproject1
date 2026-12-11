namespace TheBuryProject.Data.Esquema
{
    /// <summary>
    /// Envuelve un servicio de fondo de la aplicación: no lo construye ni lo arranca hasta que el esquema sea compatible. La espera ocurre
    /// en la ejecución de fondo (no en <c>StartAsync</c>), así Kestrel levanta igual y responde liveness/503.
    /// </summary>
    public sealed class HostedServiceCondicionado<T>(IServiceProvider services, EstadoEsquema estado) : BackgroundService
        where T : class, IHostedService
    {
        private T? _interno;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await estado.EsperarCompatibleAsync(stoppingToken);
            _interno = ActivatorUtilities.CreateInstance<T>(services);
            await _interno.StartAsync(stoppingToken);

            // Esperar la ejecución real para que una excepción no capturada siga llegando al host (BackgroundServiceExceptionBehavior).
            if (_interno is BackgroundService { ExecuteTask: { } ejecucion })
                await ejecucion;
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            await base.StopAsync(cancellationToken);
            if (_interno is not null)
                await _interno.StopAsync(cancellationToken);
        }

        public override void Dispose()
        {
            (_interno as IDisposable)?.Dispose();
            base.Dispose();
        }
    }

    public static class HostedServiceCondicionadoExtensions
    {
        /// <summary>
        /// Condiciona al esquema TODOS los <c>IHostedService</c> propios ya registrados. Llamar después del último registro.
        /// </summary>
        public static IServiceCollection CondicionarHostedServicesAlEsquema(this IServiceCollection services)
        {
            for (var i = 0; i < services.Count; i++)
            {
                var d = services[i];
                if (d.ServiceType != typeof(IHostedService) || d.IsKeyedService)
                    continue;
                var tipo = d.ImplementationType ?? d.ImplementationInstance?.GetType();
                var propio = tipo?.Assembly == typeof(HostedServiceCondicionadoExtensions).Assembly
                    || d.ImplementationFactory?.Method.Module.Assembly == typeof(HostedServiceCondicionadoExtensions).Assembly;
                if (!propio || tipo == typeof(MonitorEsquemaHostedService))
                    continue;
                // Un registro propio por factory o instancia quedaría sin condicionar: se falla al arrancar en vez de ignorarlo.
                if (d.ImplementationType is null)
                    throw new InvalidOperationException("Registrar los servicios de fondo propios con AddHostedService<T>() para condicionarlos al esquema.");

                services[i] = ServiceDescriptor.Singleton(
                    typeof(IHostedService), typeof(HostedServiceCondicionado<>).MakeGenericType(d.ImplementationType));
            }
            return services;
        }

        /// <summary>Tipo del servicio de fondo detrás del envoltorio (para fábricas de test que quitan servicios concretos).</summary>
        public static Type? TipoCondicionado(Type? implementationType) =>
            implementationType is { IsGenericType: true } && implementationType.GetGenericTypeDefinition() == typeof(HostedServiceCondicionado<>)
                ? implementationType.GetGenericArguments()[0]
                : implementationType;
    }
}
