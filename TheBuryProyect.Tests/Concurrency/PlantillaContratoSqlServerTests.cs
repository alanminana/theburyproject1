using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

public sealed class PlantillaContratoSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_plantilla";
}

/// <summary>
/// «Aplicar al impreso» contra otro guardado simultáneo, en SQL Server real (mismo gate que el resto: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL).
/// Aplicar se detiene con la plantilla en uso ya leída y, mientras tanto, otra persona la guarda: el impreso tiene que quedar con lo último
/// guardado. Sin la reserva, el segundo guardado se confirma y Aplicar vuelve a publicar encima el texto viejo, sin error.
/// El vendedor sale siempre de «Datos de la empresa» (B-8): guardar la plantilla no cambia la empresa, y la plantilla en uso termina con sus datos.
/// </summary>
public class PlantillaContratoSqlServerTests(PlantillaContratoSqlHostFixture fx) : IClassFixture<PlantillaContratoSqlHostFixture>
{
    [SqlServerConcFact]
    public Task AplicarAlImpreso_NoPisaLaPlantillaGuardadaAlMismoTiempo() => CarreraAsync(desdeDatosDeLaEmpresa: false);

    [SqlServerConcFact]
    public Task AplicarAlImpreso_NoPisaLosDatosDeLaEmpresaGuardadosAlMismoTiempo() => CarreraAsync(desdeDatosDeLaEmpresa: true);

    private async Task CarreraAsync(bool desdeDatosDeLaEmpresa)
    {
        var plantilla = await PrepararAsync();
        var plan = new GatePlan("plantilla-ya-leida", sql => sql.Contains("[ReglasDocumento]", StringComparison.Ordinal));

        var aplicar = Task.Run(async () =>
        {
            ConcGateInterceptor.Plan.Value = plan;
            return await ConAsync<IPlantillaContratoCreditoService, string?>(s => s.AplicarAlImpresoAsync());
        });
        Assert.Same(plan.Reached.Task, await Task.WhenAny(plan.Reached.Task, aplicar, Task.Delay(TimeSpan.FromSeconds(30))));

        var guardar = Task.Run(() => desdeDatosDeLaEmpresa
            ? ConAsync<IDocumentoConfiguracionService, bool>(async s =>
            {
                await s.GuardarEmpresaAsync(new EmpresaInput { Nombre = "Empresa nueva", Domicilio = "Calle 2", Ciudad = "Monte", Jurisdiccion = "La Plata" });
                return true;
            })
            : ConAsync<IPlantillaContratoCreditoService, bool>(async s =>
            {
                plantilla.TextoContrato = "CONTRATO NUEVO";
                plantilla.NombreVendedor = "Desde el formulario"; // no se usa: el vendedor sale de la empresa
                await s.GuardarEnListadoAsync(plantilla);
                return true;
            }));
        var espero = await EsperaLaReservaAsync(guardar);

        plan.Release.TrySetResult();
        await aplicar;
        await guardar;

        Assert.True(espero, "el segundo guardado debía esperar a que Aplicar terminara");
        using var scope = fx.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var empresa = (await context.EmpresasConfiguracion.AsNoTracking().SingleAsync()).Nombre;
        Assert.Equal(desdeDatosDeLaEmpresa ? "Empresa nueva" : "Empresa vieja", empresa);
        Assert.Equal(empresa, (await context.PlantillasContratoCredito.AsNoTracking().SingleAsync()).NombreVendedor);
        Assert.Equal(desdeDatosDeLaEmpresa ? "CONTRATO VIEJO" : "CONTRATO NUEVO", await context.PlantillasDocumentoVersion.AsNoTracking()
            .Where(v => v.PlantillaDocumento.Codigo == DocumentoSeeder.CodContratoEstandar && v.Numero == v.PlantillaDocumento.VersionActual)
            .Select(v => v.Contenido).SingleAsync());
        Assert.Equal(ImpresoPlantillaContrato.Coincide,
            (await scope.ServiceProvider.GetRequiredService<IPlantillaContratoCreditoService>().ObtenerListadoAsync()).Impreso);
    }

    /// <summary>Una única plantilla en uso y un impreso distinto: hay algo para aplicar.</summary>
    private async Task<PlantillaContratoCreditoViewModel> PrepararAsync()
    {
        using var scope = fx.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.PlantillasContratoCredito.IgnoreQueryFilters().ExecuteDeleteAsync();
        // La empresa se vuelve a crear desde esta plantilla («Empresa vieja»): sin esto quedaba la de la corrida anterior.
        await context.EmpresasConfiguracion.IgnoreQueryFilters().ExecuteDeleteAsync();
        var plantilla = new PlantillaContratoCredito
        {
            Nombre = "En uso", NombreVendedor = "Empresa vieja", DomicilioVendedor = "Calle 1", CiudadFirma = "Monte", Jurisdiccion = "La Plata",
            TextoContrato = "CONTRATO VIEJO", TextoPagare = "PAGARE", VigenteDesde = new DateTime(2025, 1, 1)
        };
        context.PlantillasContratoCredito.Add(plantilla);
        await context.SaveChangesAsync();
        await DocumentoSeeder.EnsureAsync(context, NullLogger.Instance);
        await context.PlantillasDocumentoVersion.Where(v => v.PlantillaDocumento.Codigo == DocumentoSeeder.CodContratoEstandar)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Contenido, "TEXTO EDITADO EN DOCUMENTOS"));
        return (await scope.ServiceProvider.GetRequiredService<IPlantillaContratoCreditoService>().ObtenerAsync(plantilla.Id))!;
    }

    private async Task<TResultado> ConAsync<TServicio, TResultado>(Func<TServicio, Task<TResultado>> operacion) where TServicio : notnull
    {
        using var scope = fx.Services.CreateScope();
        return await operacion(scope.ServiceProvider.GetRequiredService<TServicio>());
    }

    /// <summary>Observa en el motor que la operación quedó esperando el lock de aplicación; false si terminó sin esperar.</summary>
    private async Task<bool> EsperaLaReservaAsync(Task operacion)
    {
        await using var conexion = new SqlConnection(fx.ConnectionString);
        await conexion.OpenAsync();
        await using var consulta = new SqlCommand(
            "SELECT COUNT(*) FROM sys.dm_tran_locks WHERE resource_type = 'APPLICATION' AND request_status = 'WAIT' AND resource_database_id = DB_ID()", conexion);
        for (var limite = DateTime.UtcNow.AddSeconds(15); DateTime.UtcNow < limite && !operacion.IsCompleted; await Task.Delay(100))
            if ((int)(await consulta.ExecuteScalarAsync())! > 0)
                return true;
        return false;
    }
}
