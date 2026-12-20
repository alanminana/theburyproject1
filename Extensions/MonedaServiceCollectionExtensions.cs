using System.Net.Http.Headers;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Extensions
{
    public static class MonedaServiceCollectionExtensions
    {
        public static IServiceCollection AddMonedaModule(this IServiceCollection services)
        {
            AgregarProveedor<DolarApiProveedor>(services, DolarApiProveedor.BaseUri);
            AgregarProveedor<BluelyticsProveedor>(services, BluelyticsProveedor.BaseUri);

            services.AddSingleton<DolarActualizacionCandado>();
            // Caché corto de las cotizaciones del encabezado (L3): lo descarta cada escritura de DolarCotizacionService.
            services.AddMemoryCache();
            services.AddScoped<IDolarCotizacionService, DolarCotizacionService>();
            // Las operaciones en dólares se habilitan por permiso de usuario (Seguridad → Roles); los criterios fiscales,
            // contables y legales pendientes siguen cerrando su superficie fuera del laboratorio.
            services.AddScoped<IPermisosDolares, PermisosDolaresUsuario>();
            services.AddScoped<ICriteriosDolares, CriteriosDolares>();
            services.AddScoped<ICompuertaCreditosDolarizados, CompuertaCreditosDolarizados>();
            services.AddScoped<ICotizacionDeudaProvider, CotizacionDeudaProvider>();
            // Fase 4.9: cotización con la que se pacta una venta en USD.
            services.AddScoped<ICotizacionPactoProvider, CotizacionPactoProvider>();
            services.AddScoped<IMonedaVisualizacion, MonedaVisualizacionService>();
            services.AddScoped<ICajaDolaresService, CajaDolaresService>();
            services.AddScoped<ITrasladoDolaresService, TrasladoDolaresService>();
            services.AddScoped<IVueltoDolaresConfiguracion, VueltoDolaresConfiguracion>();
            services.AddScoped<IOfertaCreditoDolaresService, OfertaCreditoDolaresService>();
            services.AddScoped<IHabilitacionCreditosDolares, HabilitacionCreditosDolares>();
            services.AddScoped<IDiferenciasCambioService, DiferenciasCambioService>();
            services.AddScoped<IConversionMonetariaService, ConversionMonetariaService>();
            services.AddScoped<IReferenciaPreciosService, ReferenciaPreciosService>();
            services.AddScoped<ICapacidadAuditoriaService, CapacidadAuditoriaService>();
            services.AddHostedService<DolarActualizacionBackgroundService>();
            return services;
        }

        private static void AgregarProveedor<TProveedor>(IServiceCollection services, Uri baseUri)
            where TProveedor : class, IProveedorDolar
        {
            services.AddHttpClient<TProveedor>(client =>
            {
                client.BaseAddress = baseUri;
                client.Timeout = TimeSpan.FromSeconds(8);
                client.MaxResponseContentBufferSize = 64 * 1024;
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                // Identificación genérica: no se envían datos de la instalación ni de sus usuarios.
                client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ERP-Cotizaciones", "1.0"));
            });
            services.AddTransient<IProveedorDolar>(sp => sp.GetRequiredService<TProveedor>());
        }
    }
}
