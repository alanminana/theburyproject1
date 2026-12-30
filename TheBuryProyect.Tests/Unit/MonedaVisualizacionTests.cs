using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// L4 (D-5): cotización de los equivalentes en US$ que se muestran junto a los importes en pesos. El selector «Ver en ARS / USD» de la
/// fase 4.8 se retiró el 2026-12-29; el servicio solo da esta cotización.
/// </summary>
public sealed class MonedaVisualizacionTests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");

    public MonedaVisualizacionTests() => _conn.Open();
    public void Dispose() => _conn.Dispose();

    private AppDbContext Ctx()
    {
        var ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        ctx.Database.EnsureCreated();
        ctx.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF");
        return ctx;
    }

    private sealed class Cotizacion(decimal? compra, EstadoCotizacionDolar estado = EstadoCotizacionDolar.Vigente) : ICotizacionDeudaProvider
    {
        public int Consultas { get; private set; }

        public Task<CotizacionDeuda?> ObtenerAsync(CancellationToken cancellationToken = default)
        {
            Consultas++;
            return Task.FromResult(compra is null ? null : new CotizacionDeuda(compra.Value, 7, DateTime.UtcNow, estado));
        }
    }

    private static MonedaVisualizacionService Servicio(AppDbContext ctx, ICotizacionDeudaProvider cot) => new(ctx, cot);

    [Fact]
    public async Task Equivalentes_ConPreciosEnPesos_UsanElOficialEfectivo()
    {
        using var ctx = Ctx();
        var cot = new Cotizacion(1_415.5m, EstadoCotizacionDolar.Desactualizada);

        var equivalentes = await Servicio(ctx, cot).ObtenerCotizacionEquivalentesAsync();

        Assert.NotNull(equivalentes);
        Assert.Equal((1_415.5m, EstadoCotizacionDolar.Desactualizada, false), (equivalentes!.Compra, equivalentes.Estado, equivalentes.Aplicada));
        Assert.Equal(ConversionPrecios.AUsd(2_831m, 1_415.5m), equivalentes.EquivalenteUsd(2_831m, referenciaUsd: 9m));
    }

    [Fact]
    public async Task Equivalentes_SinCotizacionPublicada_SonNull()
    {
        using var ctx = Ctx();

        Assert.Null(await Servicio(ctx, new Cotizacion(null)).ObtenerCotizacionEquivalentesAsync());
    }

    [Fact]
    public async Task Equivalentes_ConPreciosDolarizados_UsanLaCotizacionAplicada_YLaReferenciaDeCadaPrecio()
    {
        using var ctx = Ctx();
        var configuracion = await ctx.ConfiguracionesMoneda.FindAsync(ConfiguracionMoneda.IdUnico);
        if (configuracion is null)
        {
            configuracion = new ConfiguracionMoneda { Id = ConfiguracionMoneda.IdUnico };
            ctx.ConfiguracionesMoneda.Add(configuracion);
        }
        configuracion.Modo = ModoMonetario.Dolarizado;
        configuracion.CompraAplicada = 1_200m;
        configuracion.AplicadaUtc = DateTime.UtcNow.AddDays(-1);
        await ctx.SaveChangesAsync();
        var cot = new Cotizacion(1_415.5m);

        var equivalentes = await Servicio(ctx, cot).ObtenerCotizacionEquivalentesAsync();

        Assert.NotNull(equivalentes);
        Assert.True(equivalentes!.Aplicada);
        Assert.Equal(1_200m, equivalentes.Compra);
        Assert.Equal(0, cot.Consultas);
        Assert.Equal(12.5m, equivalentes.EquivalenteUsd(15_000m, referenciaUsd: 12.5m));
        Assert.Equal(ConversionPrecios.AUsd(15_000m, 1_200m), equivalentes.EquivalenteUsd(15_000m));
    }
}
