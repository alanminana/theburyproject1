using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

/// <summary>
/// Fase 4: barreras de guardado y restricciones de integridad de los créditos en dólares sobre SQL Server real (migraciones completas desde
/// una base vacía, incluida la de la fase 4). Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL con catálogo «qa_fin_conc*».
/// Local: <c>QA_RELEASE_TURNO=1</c> y <c>QA_FIN_CONC_SQL="Server=(localdb)\MSSQLLocalDB;Database=qa_fin_conc_f4;Trusted_Connection=True;TrustServerCertificate=True"</c>.
/// </summary>
public sealed class CreditosDolaresSqlServerFixture : IAsyncLifetime
{
    public string? Cadena { get; private set; }

    public async Task InitializeAsync()
    {
        if (ConcEnv.SkipReason() != null) return;
        var b = new SqlConnectionStringBuilder(ConcEnv.ConnectionString!);
        b.InitialCatalog += "_creditosusd";
        Cadena = b.ConnectionString;
        await using var ctx = Nuevo();
        await ctx.Database.EnsureDeletedAsync();
        await ctx.Database.MigrateAsync(); // el esquema real, migración por migración
    }

    public async Task DisposeAsync()
    {
        if (Cadena is null) return;
        await using var ctx = Nuevo();
        await ctx.Database.EnsureDeletedAsync();
    }

    public AppDbContext Nuevo() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Cadena!).Options);
}

public sealed class CreditosDolaresSqlServerTests(CreditosDolaresSqlServerFixture fx) : IClassFixture<CreditosDolaresSqlServerFixture>
{
    private static string Numero(string prefijo) => $"{prefijo}-{Guid.NewGuid():N}"[..24];

    private async Task<(int CreditoId, int CuotaId)> CrearUsdAsync()
    {
        await using var ctx = fx.Nuevo();
        ctx.CreditosEnDolaresAutorizados = true;
        var credito = new Credito
        {
            ClienteId = await ClienteAsync(ctx), Numero = Numero("U"), Modalidad = ModalidadCredito.Dolares,
            MontoFinanciadoUsd = 10m, TipoCambioOrigen = 1_600m
        };
        credito.Cuotas.Add(new Cuota
        {
            NumeroCuota = 1, FechaVencimiento = DateTime.UtcNow, MontoCapitalUsd = 7m, MontoInteresUsd = 3m, MontoTotalUsd = 10m, MontoPagadoUsd = 0m
        });
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();
        return (credito.Id, credito.Cuotas.Single().Id);
    }

    private static async Task<int> ClienteAsync(AppDbContext ctx)
    {
        var existente = await ctx.Clientes.Select(c => (int?)c.Id).FirstOrDefaultAsync();
        if (existente != null) return existente.Value;
        // Cliente mínimo: las restricciones de la fase 4 no dependen de él, solo la clave foránea.
        var doc = Random.Shared.Next(20_000_000, 99_999_999).ToString();
        ctx.Clientes.Add(new Cliente { NumeroDocumento = doc, Nombre = "Cliente", Apellido = "Prueba", TipoDocumento = "DNI", Email = $"{doc}@prueba.local", Telefono = "1100000000" });
        await ctx.SaveChangesAsync();
        return await ctx.Clientes.Select(c => c.Id).FirstAsync();
    }

    [SqlServerConcFact]
    public async Task LasRestriccionesDeLaMigracion_EstanEnLaBase()
    {
        await using var ctx = fx.Nuevo();
        var nombres = await ctx.Database.SqlQueryRaw<string>(
            "SELECT name AS [Value] FROM sys.check_constraints WHERE name IN ('CK_Creditos_Modalidad_Dolares','CK_Cuotas_Usd_Coherente','CK_PagosCuota_Usd_Coherente')")
            .ToListAsync();
        Assert.Equal(3, nombres.Count);
    }

    [SqlServerConcFact]
    public async Task SinAutorizacion_NadaEnDolaresSeGuarda_YLaBaseQuedaIntacta()
    {
        await using var ctx = fx.Nuevo();
        ctx.Creditos.Add(new Credito
        {
            ClienteId = await ClienteAsync(ctx), Numero = Numero("X"), Modalidad = ModalidadCredito.Dolares, MontoFinanciadoUsd = 5m, TipoCambioOrigen = 1_000m
        });
        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => ctx.SaveChangesAsync());
    }

    [SqlServerConcFact]
    public async Task CobroSinCamposUsd_SobreUnaCuotaEnDolares_SeRechaza()
    {
        var (_, cuotaId) = await CrearUsdAsync();
        await using var ctx = fx.Nuevo();
        ctx.PagosCuota.Add(new PagoCuota { CuotaId = cuotaId, ImporteTotal = 100m });
        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => ctx.SaveChangesAsync());
        ctx.CreditosEnDolaresAutorizados = true;
        await Assert.ThrowsAsync<MezclaDeMonedasException>(() => ctx.SaveChangesAsync());
    }

    [SqlServerConcFact]
    public async Task ModificarUnaCuotaEnDolares_SinAutorizacion_SeRechaza()
    {
        var (_, cuotaId) = await CrearUsdAsync();
        await using var ctx = fx.Nuevo();
        var cuota = await ctx.Cuotas.ConCreditosEnDolares().SingleAsync(c => c.Id == cuotaId);
        cuota.Estado = EstadoCuota.Vencida;
        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => ctx.SaveChangesAsync());
    }

    [SqlServerConcFact]
    public async Task LaBase_RechazaPorSiSolaLaMezclaYLaIncoherencia()
    {
        var (creditoId, cuotaId) = await CrearUsdAsync();
        await using var ctx = fx.Nuevo();

        // SQL directo: se saltea el guardado de EF y prueba solo los CHECK.
        await Assert.ThrowsAnyAsync<Exception>(() => ctx.Database.ExecuteSqlRawAsync("UPDATE Creditos SET MontoFinanciadoUsd = NULL WHERE Id = {0}", creditoId));
        await Assert.ThrowsAnyAsync<Exception>(() => ctx.Database.ExecuteSqlRawAsync("UPDATE Creditos SET TipoCambioOrigen = 0 WHERE Id = {0}", creditoId));
        await Assert.ThrowsAnyAsync<Exception>(() => ctx.Database.ExecuteSqlRawAsync("UPDATE Cuotas SET MontoTotalUsd = 11 WHERE Id = {0}", cuotaId)); // 7 + 3 ≠ 11
        await Assert.ThrowsAnyAsync<Exception>(() => ctx.Database.ExecuteSqlRawAsync("UPDATE Cuotas SET MontoPagadoUsd = 12 WHERE Id = {0}", cuotaId)); // pagado > total
        await Assert.ThrowsAnyAsync<Exception>(() => ctx.Database.ExecuteSqlRawAsync("UPDATE Cuotas SET MontoCapitalUsd = NULL WHERE Id = {0}", cuotaId));
    }

    [SqlServerConcFact]
    public async Task LosLectoresQueNoPidenDolares_NoVenElCredito_NiSusCuotasNiLasCubiertasPorAcuerdos()
    {
        var (creditoId, cuotaId) = await CrearUsdAsync();
        await using var ctx = fx.Nuevo();

        Assert.False(await ctx.Creditos.AnyAsync(c => c.Id == creditoId));
        Assert.False(await ctx.Cuotas.AnyAsync(c => c.Id == cuotaId));
        Assert.False(await ctx.AcuerdoPagoCuotasCubiertas.AnyAsync(c => c.CuotaId == cuotaId));
        Assert.True(await ctx.Creditos.ConCreditosEnDolares().AnyAsync(c => c.Id == creditoId));
        Assert.True(await ctx.Cuotas.ConCreditosEnDolares().AnyAsync(c => c.Id == cuotaId));
    }

    [SqlServerConcFact]
    public async Task DosGuardadosSimultaneos_DeLaMismaCuotaEnDolares_NoCorrompenElEstado()
    {
        var (_, cuotaId) = await CrearUsdAsync();

        async Task Cobrar(decimal usd)
        {
            await using var ctx = fx.Nuevo();
            ctx.CreditosEnDolaresAutorizados = true;
            var cuota = await ctx.Cuotas.ConCreditosEnDolares().SingleAsync(c => c.Id == cuotaId);
            cuota.MontoPagadoUsd += usd;
            await ctx.SaveChangesAsync();
        }

        var resultados = await Task.WhenAll(
            Cobrar(4m).ContinueWith(t => t.Exception is null),
            Cobrar(4m).ContinueWith(t => t.Exception is null));

        await using var lectura = fx.Nuevo();
        var pagado = (await lectura.Cuotas.ConCreditosEnDolares().SingleAsync(c => c.Id == cuotaId)).MontoPagadoUsd!.Value;
        // Sin control optimista en Cuota ambos pueden aplicarse (8) o uno perder (4): lo que nunca puede pasar es superar el total (el CHECK lo impide).
        Assert.InRange(pagado, 4m, 10m);
        Assert.Contains(true, resultados);
    }
}
