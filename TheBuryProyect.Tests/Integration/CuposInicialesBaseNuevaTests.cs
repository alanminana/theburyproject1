using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Services;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// DF-1: la semilla de las migraciones deja el puntaje 0 en $200.000 y los puntajes 1 a 5 en $0, una grilla que la regla de
/// límites crecientes rechaza (el primer guardado de Crédito personal fallaba en una base nueva). El arranque de una base nueva
/// lleva el puntaje 0 a $0 (decisión del propietario, docs/cierre-credito-cupos-cero-20261122.md §1), sin tocar lo editado.
/// </summary>
public class CuposInicialesBaseNuevaTests
{
    private static (AppDbContext ctx, SqliteConnection conn) CreateContext()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options);
        ctx.Database.EnsureCreated();
        return (ctx, conn);
    }

    private static CreditoDisponibleService Servicio(AppDbContext ctx) =>
        new(ctx, NullLogger<CreditoDisponibleService>.Instance);

    private static async Task<List<(int Puntaje, decimal LimiteMonto, bool Activo)>> GrillaAsync(AppDbContext ctx) =>
        (await ctx.PuntajesCreditoLimite.AsNoTracking().OrderBy(p => p.Puntaje).ToListAsync())
            .Select(p => (p.Puntaje, p.LimiteMonto, p.Activo))
            .ToList();

    [Fact]
    public async Task BaseNueva_LosSeisCuposQuedanEnCeroYLaGrillaSeAcepta()
    {
        var (ctx, conn) = CreateContext();
        await using (ctx) using (conn)
        {
            var cambio = await DbInitializer.PonerCuposInicialesEnCeroAsync(ctx, NullLogger.Instance);
            ctx.ChangeTracker.Clear();

            Assert.True(cambio);
            var grilla = await GrillaAsync(ctx);
            Assert.Equal([0, 1, 2, 3, 4, 5], grilla.Select(g => g.Puntaje));
            Assert.All(grilla, g => Assert.Equal(0m, g.LimiteMonto));

            var (ok, errores) = await Servicio(ctx).GuardarLimitesPorPuntajeAsync(grilla, "prueba");
            Assert.True(ok, string.Join(" | ", errores));
        }
    }

    [Fact]
    public async Task Contraprueba_SinElPasoLaSemillaSeRechaza()
    {
        var (ctx, conn) = CreateContext();
        await using (ctx) using (conn)
        {
            var (ok, errores) = await Servicio(ctx).GuardarLimitesPorPuntajeAsync(await GrillaAsync(ctx), "prueba");

            Assert.False(ok);
            Assert.Contains(errores, e => e.Contains("puntaje 1 no puede ser menor que el del puntaje 0"));
        }
    }

    [Theory]
    [InlineData(200000, "javo")]   // mismo importe, pero lo guardó una persona
    [InlineData(150000, "System")] // lo escribió el sistema, pero ya no es el de la semilla
    public async Task FilaEditada_NoSeToca(int monto, string usuario)
    {
        var (ctx, conn) = CreateContext();
        await using (ctx) using (conn)
        {
            var fila = await ctx.PuntajesCreditoLimite.SingleAsync(p => p.Puntaje == 0);
            fila.LimiteMonto = monto;
            fila.UsuarioActualizacion = usuario;
            await ctx.SaveChangesAsync();
            var fecha = fila.FechaActualizacion;
            ctx.ChangeTracker.Clear();

            var cambio = await DbInitializer.PonerCuposInicialesEnCeroAsync(ctx, NullLogger.Instance);
            ctx.ChangeTracker.Clear();

            Assert.False(cambio);
            var despues = await ctx.PuntajesCreditoLimite.AsNoTracking().SingleAsync(p => p.Puntaje == 0);
            Assert.Equal((decimal)monto, despues.LimiteMonto);
            Assert.Equal(usuario, despues.UsuarioActualizacion);
            Assert.Equal(fecha, despues.FechaActualizacion);
        }
    }

    [Fact]
    public async Task CorrerloDosVeces_LaSegundaNoCambiaNada()
    {
        var (ctx, conn) = CreateContext();
        await using (ctx) using (conn)
        {
            Assert.True(await DbInitializer.PonerCuposInicialesEnCeroAsync(ctx, NullLogger.Instance));
            ctx.ChangeTracker.Clear();
            var antes = await ctx.PuntajesCreditoLimite.AsNoTracking().OrderBy(p => p.Puntaje)
                .Select(p => new { p.Puntaje, p.LimiteMonto, p.FechaActualizacion, p.UsuarioActualizacion }).ToListAsync();

            Assert.False(await DbInitializer.PonerCuposInicialesEnCeroAsync(ctx, NullLogger.Instance));
            ctx.ChangeTracker.Clear();
            var despues = await ctx.PuntajesCreditoLimite.AsNoTracking().OrderBy(p => p.Puntaje)
                .Select(p => new { p.Puntaje, p.LimiteMonto, p.FechaActualizacion, p.UsuarioActualizacion }).ToListAsync();

            Assert.Equal(antes, despues);
        }
    }
}
