using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Tests.Integration;

public sealed class CotizacionVencimientoServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly CotizacionService _service;

    private static readonly DateTime Referencia = new DateTime(2026, 5, 16, 12, 0, 0, DateTimeKind.Utc);

    public CotizacionVencimientoServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        _service = new CotizacionService(_context, new StubCalculator(), PermisosCurrentUserService.SinDescuentos(), NullLogger<CotizacionService>.Instance);
    }

    // ── TRANSICIONES CORRECTAS ────────────────────────────────────────────

    [Fact]
    public async Task VencerEmitidasAsync_CotizacionEmitidaVencida_CambiaAVencida()
    {
        var cotizacion = CotizacionEmitidaConFecha(Referencia.AddDays(-1));
        _context.Cotizaciones.Add(cotizacion);
        await _context.SaveChangesAsync();

        var resultado = await _service.VencerEmitidasAsync(Referencia, "sistema");

        Assert.True(resultado.Exitoso);
        var entity = await _context.Cotizaciones.FindAsync(cotizacion.Id);
        Assert.Equal(EstadoCotizacion.Vencida, entity!.Estado);
    }

    [Fact]
    public async Task VencerEmitidasAsync_CotizacionEmitidaNoVencida_NoCambia()
    {
        var cotizacion = CotizacionEmitidaConFecha(Referencia.AddDays(1));
        _context.Cotizaciones.Add(cotizacion);
        await _context.SaveChangesAsync();

        var resultado = await _service.VencerEmitidasAsync(Referencia, "sistema");

        Assert.True(resultado.Exitoso);
        var entity = await _context.Cotizaciones.FindAsync(cotizacion.Id);
        Assert.Equal(EstadoCotizacion.Emitida, entity!.Estado);
    }

    // ── ESTADOS NO VENCIBLES ──────────────────────────────────────────────

    [Fact]
    public async Task VencerEmitidasAsync_CotizacionCanceladaVencida_NoCambia()
    {
        var cotizacion = CotizacionEmitidaConFecha(Referencia.AddDays(-1));
        cotizacion.Estado = EstadoCotizacion.Cancelada;
        cotizacion.MotivoCancelacion = "Motivo original";
        _context.Cotizaciones.Add(cotizacion);
        await _context.SaveChangesAsync();

        await _service.VencerEmitidasAsync(Referencia, "sistema");

        var entity = await _context.Cotizaciones.FindAsync(cotizacion.Id);
        Assert.Equal(EstadoCotizacion.Cancelada, entity!.Estado);
    }

    [Fact]
    public async Task VencerEmitidasAsync_CotizacionConvertidaVencida_NoCambia()
    {
        var cotizacion = CotizacionEmitidaConFecha(Referencia.AddDays(-1));
        cotizacion.Estado = EstadoCotizacion.ConvertidaAVenta;
        _context.Cotizaciones.Add(cotizacion);
        await _context.SaveChangesAsync();

        await _service.VencerEmitidasAsync(Referencia, "sistema");

        var entity = await _context.Cotizaciones.FindAsync(cotizacion.Id);
        Assert.Equal(EstadoCotizacion.ConvertidaAVenta, entity!.Estado);
    }

    [Fact]
    public async Task VencerEmitidasAsync_CotizacionBorradorVencida_NoCambia()
    {
        var cotizacion = CotizacionEmitidaConFecha(Referencia.AddDays(-1));
        cotizacion.Estado = EstadoCotizacion.Borrador;
        _context.Cotizaciones.Add(cotizacion);
        await _context.SaveChangesAsync();

        await _service.VencerEmitidasAsync(Referencia, "sistema");

        var entity = await _context.Cotizaciones.FindAsync(cotizacion.Id);
        Assert.Equal(EstadoCotizacion.Borrador, entity!.Estado);
    }

    [Fact]
    public async Task VencerEmitidasAsync_CotizacionYaVencida_NoCambia()
    {
        var cotizacion = CotizacionEmitidaConFecha(Referencia.AddDays(-1));
        cotizacion.Estado = EstadoCotizacion.Vencida;
        _context.Cotizaciones.Add(cotizacion);
        await _context.SaveChangesAsync();

        var resultado = await _service.VencerEmitidasAsync(Referencia, "sistema");

        Assert.Equal(0, resultado.CantidadVencidas);
        var entity = await _context.Cotizaciones.FindAsync(cotizacion.Id);
        Assert.Equal(EstadoCotizacion.Vencida, entity!.Estado);
    }

    [Fact]
    public async Task VencerEmitidasAsync_SinFechaVencimiento_NoCambia()
    {
        var cotizacion = CotizacionSinFecha();
        _context.Cotizaciones.Add(cotizacion);
        await _context.SaveChangesAsync();

        var resultado = await _service.VencerEmitidasAsync(Referencia, "sistema");

        Assert.Equal(0, resultado.CantidadVencidas);
        var entity = await _context.Cotizaciones.FindAsync(cotizacion.Id);
        Assert.Equal(EstadoCotizacion.Emitida, entity!.Estado);
    }

    // ── RESULTADO Y CONTEO ────────────────────────────────────────────────

    [Fact]
    public async Task VencerEmitidasAsync_DevuelveCantidadVencidas()
    {
        _context.Cotizaciones.AddRange(
            CotizacionEmitidaConFecha(Referencia.AddDays(-2)),
            CotizacionEmitidaConFecha(Referencia.AddDays(-1)),
            CotizacionEmitidaConFecha(Referencia.AddDays(1))  // no vence
        );
        await _context.SaveChangesAsync();

        var resultado = await _service.VencerEmitidasAsync(Referencia, "sistema");

        Assert.True(resultado.Exitoso);
        Assert.Equal(2, resultado.CantidadVencidas);
        Assert.Equal(2, resultado.CotizacionesVencidasIds.Count);
    }

    [Fact]
    public async Task VencerEmitidasAsync_DevuelveCantidadEvaluadas_SoloEmitidas()
    {
        _context.Cotizaciones.AddRange(
            CotizacionEmitidaConFecha(Referencia.AddDays(-1)),    // emitida vencida → vence
            CotizacionEmitidaConFecha(Referencia.AddDays(-1)),    // emitida vencida → vence
            CotizacionCanceladaConFecha(Referencia.AddDays(-1))   // cancelada → no se evalúa
        );
        await _context.SaveChangesAsync();

        var resultado = await _service.VencerEmitidasAsync(Referencia, "sistema");

        Assert.Equal(2, resultado.CantidadEvaluadas);
        Assert.Equal(2, resultado.CantidadVencidas);
    }

    // ── INVARIANTES ───────────────────────────────────────────────────────

    [Fact]
    public async Task VencerEmitidasAsync_NoTocaMotivoCancelacion()
    {
        var cotizacion = CotizacionEmitidaConFecha(Referencia.AddDays(-1));
        cotizacion.MotivoCancelacion = null;
        _context.Cotizaciones.Add(cotizacion);
        await _context.SaveChangesAsync();

        await _service.VencerEmitidasAsync(Referencia, "sistema");

        var entity = await _context.Cotizaciones.FindAsync(cotizacion.Id);
        Assert.Null(entity!.MotivoCancelacion);
    }

    [Fact]
    public async Task VencerEmitidasAsync_RespetaIsDeleted()
    {
        var cotizacion = CotizacionEmitidaConFecha(Referencia.AddDays(-1));
        cotizacion.IsDeleted = true;
        _context.Cotizaciones.Add(cotizacion);
        await _context.SaveChangesAsync();

        var resultado = await _service.VencerEmitidasAsync(Referencia, "sistema");

        Assert.Equal(0, resultado.CantidadVencidas);
        var entity = await _context.Cotizaciones.FindAsync(cotizacion.Id);
        Assert.Equal(EstadoCotizacion.Emitida, entity!.Estado);
    }

    // ── CADA COTIZACIÓN POR SEPARADO (A7) ─────────────────────────────────

    [Fact]
    public async Task VencerEmitidasAsync_UnaSeConvierteMientrasSeVence_LasDemasVencenYEsaQuedaPendiente()
    {
        var (primera, disputada, ultima) = await SembrarTresVencidasAsync();
        // Otra operación (una conversión a venta) la toma justo antes de que el lote guarde su vencimiento: cambia el estado y la versión.
        var service = ServicioCon(new AntesDeGuardarCotizacion(disputada, (ctx, ct) => ctx.Database.ExecuteSqlAsync(
            $"UPDATE Cotizaciones SET Estado = {(int)EstadoCotizacion.ConvertidaAVenta}, RowVersion = randomblob(8) WHERE Id = {disputada}", ct)));

        var resultado = await service.VencerEmitidasAsync(Referencia, "sistema");

        Assert.Equal(
            (EstadoCotizacion.Vencida, EstadoCotizacion.ConvertidaAVenta, EstadoCotizacion.Vencida),
            (await EstadoAsync(primera), await EstadoAsync(disputada), await EstadoAsync(ultima)));
        Assert.False(resultado.Exitoso);
        Assert.Equal((3, 2, 1), (resultado.CantidadEvaluadas, resultado.CantidadVencidas, resultado.CantidadPendientes));
        Assert.Equal(new[] { primera, ultima }, resultado.CotizacionesVencidasIds);
        var pendiente = Assert.Single(resultado.Pendientes);
        Assert.Equal(disputada, pendiente.CotizacionId);
        Assert.StartsWith("COT-", pendiente.Numero);
        Assert.Contains("mientras se vencía", pendiente.Motivo);
        Assert.Contains("próxima corrida", Assert.Single(resultado.Errores));
        AssertSinDetalleTecnico(resultado);
    }

    [Fact]
    public async Task VencerEmitidasAsync_ErrorInesperadoEnUna_NoPierdeLasYaVencidasNiLasSiguientes()
    {
        var (primera, falla, ultima) = await SembrarTresVencidasAsync();
        var service = ServicioCon(new AntesDeGuardarCotizacion(falla, (_, _) => throw new InvalidOperationException("falla simulada de la base")));

        var resultado = await service.VencerEmitidasAsync(Referencia, "sistema");

        Assert.Equal(
            (EstadoCotizacion.Vencida, EstadoCotizacion.Emitida, EstadoCotizacion.Vencida),
            (await EstadoAsync(primera), await EstadoAsync(falla), await EstadoAsync(ultima)));
        Assert.False(resultado.Exitoso);
        Assert.Equal((3, 2, 1), (resultado.CantidadEvaluadas, resultado.CantidadVencidas, resultado.CantidadPendientes));
        Assert.Equal(falla, Assert.Single(resultado.Pendientes).CotizacionId);
        Assert.Contains("error interno", resultado.Pendientes[0].Motivo);
        AssertSinDetalleTecnico(resultado);
    }

    [Fact]
    public async Task VencerEmitidasAsync_CanceladaEntreCotizaciones_RespetaLaCancelacionYConservaLasYaVencidas()
    {
        var (primera, segunda, tercera) = await SembrarTresVencidasAsync();
        using var cts = new CancellationTokenSource();
        var service = ServicioCon(new DespuesDelPrimerGuardado(cts.Cancel));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.VencerEmitidasAsync(Referencia, "sistema", cts.Token));

        Assert.Equal(
            (EstadoCotizacion.Vencida, EstadoCotizacion.Emitida, EstadoCotizacion.Emitida),
            (await EstadoAsync(primera), await EstadoAsync(segunda), await EstadoAsync(tercera)));
    }

    // ── HELPERS ───────────────────────────────────────────────────────────

    public void Dispose()
    {
        foreach (var contexto in _otrosContextos)
            contexto.Dispose();
        _context.Dispose();
        _connection.Dispose();
    }

    private readonly List<AppDbContext> _otrosContextos = new();

    /// <summary>Mismo servicio sobre la misma base, con un contexto propio que pasa por los interceptores indicados.</summary>
    private CotizacionService ServicioCon(params IInterceptor[] interceptores)
    {
        var contexto = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(interceptores)
            .Options);
        _otrosContextos.Add(contexto);
        return new CotizacionService(contexto, new StubCalculator(), PermisosCurrentUserService.SinDescuentos(), NullLogger<CotizacionService>.Instance);
    }

    private async Task<(int, int, int)> SembrarTresVencidasAsync()
    {
        var cotizaciones = Enumerable.Range(0, 3).Select(_ => CotizacionEmitidaConFecha(Referencia.AddDays(-1))).ToList();
        _context.Cotizaciones.AddRange(cotizaciones);
        await _context.SaveChangesAsync();
        return (cotizaciones[0].Id, cotizaciones[1].Id, cotizaciones[2].Id);
    }

    private Task<EstadoCotizacion> EstadoAsync(int id) =>
        _context.Cotizaciones.AsNoTracking().Where(c => c.Id == id).Select(c => c.Estado).SingleAsync();

    private static void AssertSinDetalleTecnico(CotizacionVencimientoResultado resultado)
    {
        var textos = string.Join(" | ", resultado.Errores.Concat(resultado.Pendientes.Select(p => p.Motivo)));
        foreach (var tecnico in new[] { "Exception", "DbUpdate", "simulada", "RowVersion", "SQL" })
            Assert.DoesNotContain(tecnico, textos, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Justo antes del guardado que incluye a la cotización indicada, corre una vez la acción (fuera de ese guardado).</summary>
    private sealed class AntesDeGuardarCotizacion(int cotizacionId, Func<DbContext, CancellationToken, Task> accion) : SaveChangesInterceptor
    {
        private bool _disparado;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!_disparado && eventData.Context!.ChangeTracker.Entries<Cotizacion>()
                    .Any(e => e.State == EntityState.Modified && e.Entity.Id == cotizacionId))
            {
                _disparado = true;
                await accion(eventData.Context, cancellationToken);
            }
            return result;
        }
    }

    private sealed class DespuesDelPrimerGuardado(Action accion) : SaveChangesInterceptor
    {
        private bool _disparado;

        public override ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (!_disparado)
            {
                _disparado = true;
                accion();
            }
            return ValueTask.FromResult(result);
        }
    }

    private static Cotizacion CotizacionEmitidaConFecha(DateTime fechaVencimiento) => new()
    {
        Numero = $"COT-{Guid.NewGuid():N}",
        Fecha = DateTime.UtcNow,
        Estado = EstadoCotizacion.Emitida,
        Subtotal = 100m,
        DescuentoTotal = 0m,
        TotalBase = 100m,
        FechaVencimiento = fechaVencimiento
    };

    private static Cotizacion CotizacionSinFecha() => new()
    {
        Numero = $"COT-{Guid.NewGuid():N}",
        Fecha = DateTime.UtcNow,
        Estado = EstadoCotizacion.Emitida,
        Subtotal = 100m,
        DescuentoTotal = 0m,
        TotalBase = 100m,
        FechaVencimiento = null
    };

    private static Cotizacion CotizacionCanceladaConFecha(DateTime fechaVencimiento) => new()
    {
        Numero = $"COT-{Guid.NewGuid():N}",
        Fecha = DateTime.UtcNow,
        Estado = EstadoCotizacion.Cancelada,
        Subtotal = 100m,
        DescuentoTotal = 0m,
        TotalBase = 100m,
        FechaVencimiento = fechaVencimiento,
        MotivoCancelacion = "Cancelada previamente"
    };

    private sealed class StubCalculator : ICotizacionPagoCalculator
    {
        public Task<CotizacionSimulacionResultado> SimularAsync(
            CotizacionSimulacionRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new CotizacionSimulacionResultado { Exitoso = true });
    }
}
