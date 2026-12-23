using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TheBuryProject.Data;
using TheBuryProject.Data.Esquema;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.E2ESeeding
{
    /// <summary>
    /// Punto de entrada de <see cref="CierreFuncionalPreviewSeeder"/>. Exige <c>E2E_SEED_CONNECTION</c> explícita y, además, que la
    /// base termine en <c>_Preview</c> (la de <c>scripts/previsualizacion-erp.ps1</c>): nunca la de desarrollo ni una real.
    /// <code>
    /// $env:E2E_SEED_CONNECTION = "Server=(localdb)\MSSQLLocalDB;Database=TheBuryCierreFuncional_Preview;Trusted_Connection=True;TrustServerCertificate=True"
    /// dotnet test TheBuryProyect.Tests --filter "FullyQualifiedName~CierreFuncionalPreviewSeedRunner.Sembrar"
    /// </code>
    /// </summary>
    public class CierreFuncionalPreviewSeedRunner
    {
        private const string ConnectionEnvVar = "E2E_SEED_CONNECTION";

        [RequiresEnvVarFact(ConnectionEnvVar)]
        public async Task Sembrar()
        {
            await using var db = AbrirContexto();
            await CierreFuncionalPreviewSeeder.SembrarAsync(db);
            Console.WriteLine("[cierre funcional] datos de la previsualización sembrados.");
        }

        [RequiresEnvVarFact(ConnectionEnvVar)]
        public async Task RecargoGeneralSinConfigurar()
        {
            await using var db = AbrirContexto();
            await CierreFuncionalPreviewSeeder.RecargoGeneralSinConfigurarAsync(db);
        }

        [RequiresEnvVarFact(ConnectionEnvVar)]
        public async Task RestaurarRecargoGeneral()
        {
            await using var db = AbrirContexto();
            await CierreFuncionalPreviewSeeder.RestaurarRecargoGeneralAsync(db);
        }

        /// <summary>
        /// Usuario SuperAdmin de QA (<see cref="CierreFuncionalPreviewSeeder.UsuarioQa"/>) para las pantallas que solo edita un SuperAdmin
        /// (Medios de pago). La clave de <c>admin</c> sale de los secretos locales y no se usa; esta cuenta existe solo en la base <c>_Preview</c> y su
        /// clave llega por <c>CF_PREVIEW_QA_CLAVE</c>.
        /// </summary>
        [RequiresEnvVarFact(ConnectionEnvVar)]
        public async Task UsuarioQa()
        {
            var clave = Environment.GetEnvironmentVariable("CF_PREVIEW_QA_CLAVE")
                ?? throw new InvalidOperationException("CF_PREVIEW_QA_CLAVE no configurada: la clave de la cuenta de QA no se versiona.");
            await using var db = AbrirContexto();
            await CierreFuncionalPreviewSeeder.SembrarUsuarioQaAsync(db, clave);
        }

        /// <summary>
        /// CRE-UX-01: vence <see cref="CierreFuncionalPreviewSeeder.VentaCreditoAVencer"/> con el servicio real
        /// (<see cref="IVentaService.VencerCreditoSinActividadAsync"/>), como lo haría la corrida diaria, para ver en pantalla una venta y un
        /// crédito que vencieron. Solo ese crédito: la corrida no se enciende y las demás ventas sembradas no se tocan. Arranca la app con la
        /// base de la previsualización y sin sus tareas de fondo; sin usuario de la web, la auditoría queda a nombre de «Sistema».
        /// </summary>
        [RequiresEnvVarFact(ConnectionEnvVar)]
        public async Task VencerConElServicioReal()
        {
            var cs = CadenaPreview();
            int creditoId;
            int plazo;
            await using (var db = AbrirContexto())
            {
                creditoId = await CierreFuncionalPreviewSeeder.CreditoAVencerIdAsync(db);
                plazo = await db.ConfiguracionesCredito.Select(c => c.DiasVencimientoBorradorCredito).FirstOrDefaultAsync() ?? 0;
            }
            if (plazo < 1)
                throw new InvalidOperationException("La previsualización no tiene plazo de vencimiento: no hay nada que vencer.");

            using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.UseSetting("ConnectionStrings:DefaultConnection", cs);
                builder.ConfigureServices(services =>
                {
                    foreach (var d in services.Where(d =>
                                 d.ServiceType == typeof(IDbContextFactory<AppDbContext>) || d.ServiceType == typeof(AppDbContext) ||
                                 d.ServiceType == typeof(DbContextOptions<AppDbContext>) ||
                                 d.ServiceType == typeof(IDbContextOptionsConfiguration<AppDbContext>) ||
                                 d.ServiceType == typeof(DbContextOptions)).ToList())
                        services.Remove(d);
                    services.AddDbContext<AppDbContext>(o => o.UseSqlServer(cs));
                    services.AddDbContextFactory<AppDbContext>(o => o.UseSqlServer(cs), ServiceLifetime.Scoped);

                    // Ninguna tarea de fondo de la app (vencimientos, mora, Mercado Libre): solo se llama al servicio.
                    foreach (var d in services.Where(d => d.ServiceType == typeof(IHostedService)
                                                          && HostedServiceCondicionadoExtensions.TipoCondicionado(d.ImplementationType)?.Assembly
                                                          == typeof(Program).Assembly).ToList())
                        services.Remove(d);
                });
            });

            using var scope = app.Services.CreateScope();
            var resultado = await scope.ServiceProvider.GetRequiredService<IVentaService>()
                .VencerCreditoSinActividadAsync(creditoId, DateTime.UtcNow, plazo);
            Console.WriteLine($"[cierre funcional] crédito {creditoId}: vencido={resultado.Vencido}, motivo={resultado.MotivoOmision ?? "-"}.");
        }

        private static string CadenaPreview()
        {
            var cs = Environment.GetEnvironmentVariable(ConnectionEnvVar)
                ?? throw new InvalidOperationException($"{ConnectionEnvVar} no configurada.");
            var basesDatos = new SqlConnectionStringBuilder(cs).InitialCatalog;
            if (!basesDatos.EndsWith("_Preview", StringComparison.Ordinal))
                throw new InvalidOperationException($"La base '{basesDatos}' no termina en _Preview: este sembrado es solo para la previsualización.");
            return cs;
        }

        private static AppDbContext AbrirContexto() =>
            new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(CadenaPreview()).Options);
    }
}
