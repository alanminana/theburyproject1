using System.Net.Http.Headers;
using TheBuryProject.Services.Geografia;

namespace TheBuryProject.Extensions
{
    public static class GeografiaServiceCollectionExtensions
    {
        public static IServiceCollection AddGeografiaModule(this IServiceCollection services)
        {
            services.AddHttpClient<IGeorefCliente, GeorefCliente>(client =>
            {
                client.BaseAddress = GeorefCliente.BaseUri;
                client.Timeout = TimeSpan.FromSeconds(30);
                // La página de 5.000 localidades pesa unos 520 KB.
                client.MaxResponseContentBufferSize = 4 * 1024 * 1024;
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                // Identificación genérica: no se envían datos de la instalación ni de sus usuarios.
                client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ERP-Localidades", "1.0"));
            });

            services.AddSingleton<CatalogoGeograficoCandado>();
            services.AddScoped<ICatalogoGeograficoService, CatalogoGeograficoService>();
            services.AddHostedService<CatalogoGeograficoBackgroundService>();
            return services;
        }
    }
}
