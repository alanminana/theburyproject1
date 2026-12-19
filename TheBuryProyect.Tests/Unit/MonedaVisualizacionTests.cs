using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Fase 4.8, lote 1: la moneda de VISUALIZACIÓN es una preferencia por usuario que nunca toca importes ni operaciones,
/// existe solo con la compuerta de dolarización abierta y cae a pesos si no hay cotización publicada.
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

    private static IHttpContextAccessor Usuario(string? id)
    {
        var http = new DefaultHttpContext();
        if (id is not null)
            http.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id) }, "prueba"));
        return new HttpContextAccessor { HttpContext = http };
    }

    private static MonedaVisualizacionService Servicio(AppDbContext ctx, ICotizacionDeudaProvider cot, string? usuario = "u1") =>
        new(ctx, cot, Usuario(usuario));

    [Fact]
    public async Task LaVisualizacion_NoDependeDeNingunPermisoNiDeLaInstalacion_YSiempreGuardaLaPreferencia()
    {
        // Tanda de permisos de dólares: ver importes en dólares es informativo; no usa caja.dolares ni ventas.pactardolares.
        using var ctx = Ctx();
        var s = Servicio(ctx, new Cotizacion(1_900m));

        Assert.True((await s.ObtenerAsync()).Disponible);
        Assert.True(await s.GuardarAsync("u1", CodigoMoneda.USD));
        Assert.Equal(CodigoMoneda.USD, (await s.ObtenerAsync()).Efectiva);
    }

    [Fact]
    public async Task SinPreferencia_Pesos_YNoConsultaLaCotizacion()
    {
        using var ctx = Ctx();
        var cot = new Cotizacion(1_900m);
        var contexto = await Servicio(ctx, cot).ObtenerAsync();

        Assert.True(contexto.Disponible);
        Assert.Equal(CodigoMoneda.ARS, contexto.Preferida);
        Assert.Equal(CodigoMoneda.ARS, contexto.Efectiva);
        Assert.Equal(0, cot.Consultas);
    }

    [Fact]
    public async Task PreferenciaUsd_EsPorUsuario_YUsaLaCotizacionEfectiva()
    {
        using var ctx = Ctx();
        Assert.True(await Servicio(ctx, new Cotizacion(1_900m)).GuardarAsync("u1", CodigoMoneda.USD));

        var u1 = await Servicio(ctx, new Cotizacion(1_900m), "u1").ObtenerAsync();
        var u2 = await Servicio(ctx, new Cotizacion(1_900m), "u2").ObtenerAsync();

        Assert.Equal(CodigoMoneda.USD, u1.Efectiva);
        Assert.Equal(1_900m, u1.Cotizacion!.Compra);
        Assert.Null(u1.Aviso);
        Assert.Equal(CodigoMoneda.ARS, u2.Efectiva); // la preferencia de otro vendedor no se comparte
    }

    [Fact]
    public async Task PreferenciaUsd_SinCotizacion_SeMuestraEnPesosConAviso()
    {
        using var ctx = Ctx();
        await Servicio(ctx, new Cotizacion(null)).GuardarAsync("u1", CodigoMoneda.USD);

        var contexto = await Servicio(ctx, new Cotizacion(null)).ObtenerAsync();
        Assert.Equal(CodigoMoneda.USD, contexto.Preferida);
        Assert.Equal(CodigoMoneda.ARS, contexto.Efectiva);
        Assert.Equal(MonedaVisualizacionService.AvisoSinCotizacion, contexto.Aviso);
    }

    [Fact]
    public async Task PreferenciaUsd_ConCotizacionDesactualizada_LoAvisa()
    {
        using var ctx = Ctx();
        await Servicio(ctx, new Cotizacion(1_900m)).GuardarAsync("u1", CodigoMoneda.USD);

        var contexto = await Servicio(ctx, new Cotizacion(1_900m, EstadoCotizacionDolar.Desactualizada)).ObtenerAsync();
        Assert.Equal(CodigoMoneda.USD, contexto.Efectiva);
        Assert.False(contexto.CotizacionVigente);
        Assert.Equal(MonedaVisualizacionService.AvisoDesactualizada, contexto.Aviso);
    }

    [Fact]
    public async Task CambiarPreferencia_ActualizaLaMismaFila_YNoTocaOtrasTablas()
    {
        using var ctx = Ctx();
        var s = Servicio(ctx, new Cotizacion(1_900m));
        await s.GuardarAsync("u1", CodigoMoneda.USD);
        await s.GuardarAsync("u1", CodigoMoneda.ARS);

        var fila = Assert.Single(ctx.PreferenciasMonedaUsuario);
        Assert.Equal(CodigoMoneda.ARS, fila.MonedaVisualizacion);
        Assert.Equal(CodigoMoneda.ARS, (await s.ObtenerAsync()).Efectiva);
        Assert.Empty(ctx.Ventas);
        Assert.Empty(ctx.MovimientosCaja);
    }
}
