using System;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;

namespace TheBuryProject.Tests.E2ESeeding
{
    /// <summary>
    /// Siembra o limpia los datos de <see cref="AyudaCapturasE2ESeeder"/> (capturas del centro de ayuda). Misma convención que
    /// <see cref="GenericE2ESeedRunner"/>: exige <c>E2E_SEED_CONNECTION</c> y, además, se niega fuera de una base <c>*_Preview</c> o del CI.
    /// <code>
    /// $env:E2E_SEED_CONNECTION = "Server=(localdb)\MSSQLLocalDB;Database=TheBuryAyuda_Preview;Trusted_Connection=True;TrustServerCertificate=True"
    /// dotnet test TheBuryProyect.Tests --filter "FullyQualifiedName~AyudaCapturasE2ESeedRunner.Sembrar"
    /// </code>
    /// </summary>
    public class AyudaCapturasE2ESeedRunner
    {
        private const string ConnectionEnvVar = "E2E_SEED_CONNECTION";

        [RequiresEnvVarFact(ConnectionEnvVar)]
        public async System.Threading.Tasks.Task Sembrar()
        {
            await using var db = AbrirContexto();
            await AyudaCapturasE2ESeeder.SembrarAsync(db);
            Console.WriteLine("[E2E ayuda] cotizaciones sintéticas sembradas.");
        }

        [RequiresEnvVarFact(ConnectionEnvVar)]
        public async System.Threading.Tasks.Task Limpiar()
        {
            await using var db = AbrirContexto();
            await AyudaCapturasE2ESeeder.LimpiarAsync(db);
            Console.WriteLine("[E2E ayuda] limpieza completada.");
        }

        private static AppDbContext AbrirContexto()
        {
            var connectionString = Environment.GetEnvironmentVariable(ConnectionEnvVar)
                ?? throw new InvalidOperationException($"{ConnectionEnvVar} no configurada.");
            var enCi = string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase);
            if (AyudaCapturasE2ESeeder.MotivoParaNoSembrar(connectionString, enCi) is { } motivo)
                throw new InvalidOperationException("No se siembra: " + motivo);

            return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connectionString).Options);
        }
    }
}
