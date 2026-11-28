using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

// Carga manual del dólar con DOS INSTANCIAS (cada una con su propio candado de proceso) sobre SQL Server efímero.
// Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL (catálogo "qa_fin_conc*").

public sealed class DolarCargaManualSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_dolar";
}

public class DolarCargaManualSqlServerTests : IClassFixture<DolarCargaManualSqlHostFixture>
{
    private readonly DolarCargaManualSqlHostFixture _fx;

    public DolarCargaManualSqlServerTests(DolarCargaManualSqlHostFixture fx) => _fx = fx;

    [SqlServerConcFact]
    public async Task DosInstancias_LaSegundaValidaContraLoQueConfirmoLaPrimera()
    {
        await SembrarAutomaticaAsync(1000m);

        // B ya validó contra 1000 y se detiene antes de buscar las cargas abiertas que va a reemplazar.
        var compuerta = new GatePlan("antes-de-buscar-cargas-abiertas",
            sql => sql.Contains("[ManualFinalizadaUtc] IS NULL", StringComparison.Ordinal));
        var b = CargarAsync(860m, compuerta);
        Assert.True(await Task.WhenAny(compuerta.Reached.Task, b, Task.Delay(TimeSpan.FromSeconds(30))) == compuerta.Reached.Task,
            "B no llegó a la compuerta");

        // A queda a 14 % de 1000, pero a más del 15 % de 860: sin confirmación solo una de las dos puede entrar.
        var a = CargarAsync(1140m, null);
        await Task.WhenAny(a, Task.Delay(TimeSpan.FromSeconds(5)));
        compuerta.Release.TrySetResult();
        var resultados = new[] { await a, await b };

        Assert.Single(resultados, r => r.Exitoso);
        Assert.Single(resultados, r => !r.Exitoso && r.Mensaje.Contains("varía"));

        using var scope = _fx.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await contexto.CotizacionesDolar.CountAsync(c => c.Origen == OrigenCotizacionDolar.Manual));
        var auditado = Assert.Single(await contexto.SeguridadEventosAuditoria
            .Where(e => e.Accion == "CargaManualDolar").ToListAsync());
        Assert.Contains("Anterior: $ 1.000,00", auditado.Detalle);
    }

    private async Task SembrarAutomaticaAsync(decimal compra)
    {
        using var scope = _fx.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ahora = _fx.Reloj.GetUtcNow().UtcDateTime;
        contexto.CotizacionesDolar.Add(new DolarCotizacion
        {
            Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
            Compra = compra, Venta = compra + 50m, FechaDatoUtc = ahora.AddMinutes(-5),
            RegistradaUtc = ahora, UltimaVerificacionUtc = ahora
        });
        await contexto.SaveChangesAsync();
    }

    private Task<ResultadoOperacionDolar> CargarAsync(decimal compra, GatePlan? compuerta) => Task.Run(async () =>
    {
        ConcGateInterceptor.Plan.Value = compuerta;
        try
        {
            using var scope = _fx.Services.CreateScope();
            // Candado propio: simula otra instancia de la aplicación, que no comparte el semáforo del proceso.
            var servicio = ActivatorUtilities.CreateInstance<DolarCotizacionService>(
                scope.ServiceProvider, new DolarActualizacionCandado());
            return await servicio.CargarManualAsync(
                new CargaManualDolar(compra, null, null, "Carga desde otra instancia", false), "qaconc");
        }
        finally
        {
            ConcGateInterceptor.Plan.Value = null;
        }
    });
}
