using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Unit;

/// <summary>Fase 4: nadie puede otorgar ni cobrar créditos en dólares sin habilitación, ni mezclar monedas.</summary>
public sealed class CreditosDolaresCompuertaTests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");

    public CreditosDolaresCompuertaTests() => _conn.Open();
    public void Dispose() => _conn.Dispose();

    private AppDbContext Ctx()
    {
        var ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        ctx.Database.EnsureCreated();
        ctx.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF");
        return ctx;
    }

    // ===== Regla de la compuerta =====

    [Theory]
    [InlineData(false, true, EstadoCotizacionDolar.Vigente, CompuertaCreditosDolarizados.MotivoFueraDelLaboratorio)]
    [InlineData(false, false, EstadoCotizacionDolar.SinCotizacion, CompuertaCreditosDolarizados.MotivoFueraDelLaboratorio)]
    [InlineData(true, false, EstadoCotizacionDolar.Vigente, CompuertaCreditosDolarizados.MotivoNoHabilitados)]
    [InlineData(true, true, EstadoCotizacionDolar.Desactualizada, CompuertaCreditosDolarizados.MotivoSinCotizacionVigente)]
    [InlineData(true, true, EstadoCotizacionDolar.SinCotizacion, CompuertaCreditosDolarizados.MotivoSinCotizacionVigente)]
    public void Compuerta_CerradaSalvoLaboratorioHabilitadoYCotizacionVigente(
        bool laboratorio, bool habilitado, EstadoCotizacionDolar estado, string motivo) =>
        Assert.Equal(motivo, CompuertaCreditosDolarizados.Evaluar(laboratorio, habilitado, estado));

    [Fact]
    public void Compuerta_AbreSoloConLasTresCondiciones() =>
        Assert.Null(CompuertaCreditosDolarizados.Evaluar(true, true, EstadoCotizacionDolar.Vigente));

    [Theory]
    [InlineData("Development", true, @"Server=(localdb)\MSSQLLocalDB;Database=TheBuryDolar_f4;Trusted_Connection=True", true)]
    [InlineData("Production", true, @"Server=(localdb)\MSSQLLocalDB;Database=TheBuryDolar_f4;Trusted_Connection=True", false)]
    [InlineData("Development", false, @"Server=(localdb)\MSSQLLocalDB;Database=TheBuryDolar_f4;Trusted_Connection=True", false)]
    [InlineData("Development", true, @"Server=(localdb)\MSSQLLocalDB;Database=TheBuryDolar_dev;Trusted_Connection=True", false)]
    [InlineData("Development", true, @"Server=(localdb)\MSSQLLocalDB;Database=TheBuryProjectDb;Trusted_Connection=True", false)]
    [InlineData("Development", true, @"Server=otro;Database=TheBuryDolar_f4;Trusted_Connection=True", false)]
    [InlineData("Development", true, "", false)]
    [InlineData("Development", true, "basura;;", false)]
    public void Laboratorio_SoloDevelopmentEnLaBaseExclusivaDeLaFase4(string entorno, bool sqlServer, string cadena, bool esperado) =>
        Assert.Equal(esperado, CompuertaCreditosDolarizados.EsLaboratorioFase4(entorno, sqlServer, cadena));

    // ===== Barrera de guardado =====

    private static Credito CreditoUsd(string numero) => new()
    {
        ClienteId = 1, Numero = numero, Modalidad = ModalidadCredito.Dolares, MontoFinanciadoUsd = 500m, TipoCambioOrigen = 1_600m
    };

    [Fact]
    public async Task OtorgarCreditoEnDolares_SinAutorizacion_SeRechaza_YNoSeGuardaNada()
    {
        await using var ctx = Ctx();
        ctx.Creditos.Add(CreditoUsd("U-1"));

        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => ctx.SaveChangesAsync());
        Assert.Throws<CreditoDolarizadoNoHabilitadoException>(() => ctx.SaveChanges());
        ctx.ChangeTracker.Clear();
        Assert.Empty(ctx.Creditos);
    }

    [Fact]
    public async Task OtorgarCreditoEnDolares_ConLaCompuertaAbierta_Guarda()
    {
        await using var ctx = Ctx();
        ctx.CreditosEnDolaresAutorizados = true;
        ctx.Creditos.Add(CreditoUsd("U-2"));
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        Assert.Equal(ModalidadCredito.Dolares, ctx.Creditos.Single().Modalidad);
    }

    [Fact]
    public async Task ModificarDatosEnDolaresDeUnCredito_SinAutorizacion_SeRechaza()
    {
        await using var ctx = Ctx();
        ctx.CreditosEnDolaresAutorizados = true;
        ctx.Creditos.Add(CreditoUsd("U-3"));
        await ctx.SaveChangesAsync();

        ctx.CreditosEnDolaresAutorizados = false;
        var c = ctx.Creditos.Single();
        c.SaldoPendienteUsd = 10m;
        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => ctx.SaveChangesAsync());
    }

    [Fact]
    public async Task LaModalidad_NoSePuedeCambiar_NiConAutorizacion()
    {
        await using var ctx = Ctx();
        ctx.Creditos.Add(new Credito { ClienteId = 1, Numero = "P-1" });
        await ctx.SaveChangesAsync();
        ctx.CreditosEnDolaresAutorizados = true;

        var c = ctx.Creditos.Single();
        c.Modalidad = ModalidadCredito.Dolares;
        c.MontoFinanciadoUsd = 1m;
        c.TipoCambioOrigen = 1_000m;

        await Assert.ThrowsAsync<MezclaDeMonedasException>(() => ctx.SaveChangesAsync());
    }

    [Fact]
    public async Task CreditoEnPesos_ConDatosEnDolares_EsMezclaDeMonedas()
    {
        await using var ctx = Ctx();
        ctx.CreditosEnDolaresAutorizados = true;
        ctx.Creditos.Add(new Credito { ClienteId = 1, Numero = "P-2", MontoFinanciadoUsd = 10m });

        await Assert.ThrowsAsync<MezclaDeMonedasException>(() => ctx.SaveChangesAsync());
    }

    [Fact]
    public async Task CuotaEnDolaresEnUnCreditoEnPesos_EsMezclaDeMonedas()
    {
        await using var ctx = Ctx();
        ctx.CreditosEnDolaresAutorizados = true;
        var credito = new Credito { ClienteId = 1, Numero = "P-3" };
        credito.Cuotas.Add(new Cuota
        {
            NumeroCuota = 1, FechaVencimiento = DateTime.UtcNow, MontoCapitalUsd = 7m, MontoInteresUsd = 3m, MontoTotalUsd = 10m, MontoPagadoUsd = 0m
        });
        ctx.Creditos.Add(credito);

        await Assert.ThrowsAsync<MezclaDeMonedasException>(() => ctx.SaveChangesAsync());
    }

    [Fact]
    public async Task CuotaSinImportesEnDolares_EnUnCreditoEnDolares_EsMezclaDeMonedas()
    {
        await using var ctx = Ctx();
        ctx.CreditosEnDolaresAutorizados = true;
        var credito = CreditoUsd("U-4");
        credito.Cuotas.Add(new Cuota { NumeroCuota = 1, FechaVencimiento = DateTime.UtcNow, MontoTotal = 800_000m });
        ctx.Creditos.Add(credito);

        await Assert.ThrowsAsync<MezclaDeMonedasException>(() => ctx.SaveChangesAsync());
    }

    [Fact]
    public async Task CobroEnDolares_SinAutorizacion_SeRechaza_ConAutorizacionGuarda_YExigeSusDosDatos()
    {
        await using var ctx = Ctx();
        ctx.CreditosEnDolaresAutorizados = true;
        var credito = CreditoUsd("U-5");
        credito.Cuotas.Add(new Cuota
        {
            NumeroCuota = 1, FechaVencimiento = DateTime.UtcNow, MontoCapitalUsd = 7m, MontoInteresUsd = 3m, MontoTotalUsd = 10m, MontoPagadoUsd = 0m
        });
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();
        var cuotaId = credito.Cuotas.Single().Id;

        ctx.CreditosEnDolaresAutorizados = false;
        ctx.PagosCuota.Add(new PagoCuota { CuotaId = cuotaId, ImporteTotal = 16_000m, TipoCambioCobro = 1_600m, ImporteUsdAcreditado = 10m });
        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => ctx.SaveChangesAsync());
        ctx.ChangeTracker.Clear();

        ctx.CreditosEnDolaresAutorizados = true;
        ctx.PagosCuota.Add(new PagoCuota { CuotaId = cuotaId, ImporteTotal = 16_000m, TipoCambioCobro = 1_600m });
        await Assert.ThrowsAsync<MezclaDeMonedasException>(() => ctx.SaveChangesAsync());
        ctx.ChangeTracker.Clear();

        ctx.PagosCuota.Add(new PagoCuota { CuotaId = cuotaId, ImporteTotal = 16_000m, TipoCambioCobro = 1_600m, ImporteUsdAcreditado = 10m });
        await ctx.SaveChangesAsync();
    }

    [Fact]
    public async Task CreditosEnPesos_GuardanYSeActualizanComoSiempre_SinAutorizacion()
    {
        await using var ctx = Ctx();
        var credito = new Credito { ClienteId = 1, Numero = "P-4", MontoAprobado = 1_000m };
        credito.Cuotas.Add(new Cuota { NumeroCuota = 1, FechaVencimiento = DateTime.UtcNow, MontoCapital = 900m, MontoInteres = 100m, MontoTotal = 1_000m });
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();

        var cuota = credito.Cuotas.Single();
        cuota.MontoPagado = 1_000m;
        cuota.Estado = EstadoCuota.Pagada;
        ctx.PagosCuota.Add(new PagoCuota { CuotaId = cuota.Id, ImporteTotal = 1_000m });
        credito.SaldoPendiente = 0m;
        await ctx.SaveChangesAsync();

        ctx.ChangeTracker.Clear();
        Assert.Equal(ModalidadCredito.PesosFijos, ctx.Creditos.Single().Modalidad);
        Assert.Null(ctx.Cuotas.Single().MontoTotalUsd);
        Assert.Null(ctx.PagosCuota.Single().TipoCambioCobro);
    }
}
