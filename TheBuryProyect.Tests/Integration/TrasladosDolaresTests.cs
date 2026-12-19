using AutoMapper;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.8: traslados de dólares billete entre cajas en dos fases (envío → en tránsito → recepción o anulación). Cada fase deja su
/// movimiento en la caja que corresponde, con auditoría; un traslado en tránsito no bloquea cierres y cada caja concilia lo que tiene.
/// </summary>
public sealed class TrasladosDolaresTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly CajaService _caja;
    private readonly Compuerta _compuerta = new();
    private readonly Auditoria _auditoria = new();

    public TrasladosDolaresTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        _caja = new CajaService(_context, mapper, NullLogger<CajaService>.Instance, new StubNotificacionService());
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private sealed class Compuerta : IPermisosDolares
    {
        public bool Abierta { get; set; } = true;
        public string? MotivoSinCajaDolares() => Abierta ? null : "cerrada por la prueba";
        public string? MotivoSinPactarDolares() => Abierta ? null : "cerrada por la prueba";
    }

    private sealed class Auditoria : ISeguridadAuditoriaService
    {
        public List<(string Modulo, string Accion, string? Detalle)> Eventos { get; } = new();
        public Task RegistrarEventoAsync(string modulo, string accion, string entidad, string? detalle = null)
        {
            Eventos.Add((modulo, accion, detalle));
            return Task.CompletedTask;
        }
        public void AgregarEvento(string modulo, string accion, string entidad, string? detalle = null) => Eventos.Add((modulo, accion, detalle));
        public Task<AuditoriaQueryResult> ConsultarEventosAsync(string? usuario = null, string? modulo = null, string? accion = null,
            DateOnly? desde = null, DateOnly? hasta = null, int skip = 0, int? take = null) => Task.FromResult(new AuditoriaQueryResult());
    }

    private TrasladoDolaresService Traslados() =>
        new(_context, _compuerta, new RelojComercialFake(), NullLogger<TrasladoDolaresService>.Instance, _auditoria);

    private CajaDolaresService Dolares() =>
        new(_context, _compuerta, new RelojComercialFake(), NullLogger<CajaDolaresService>.Instance);

    private async Task<Caja> CajaAsync(string nombre)
    {
        var caja = new Caja { Codigo = "C" + Guid.NewGuid().ToString("N")[..6], Nombre = nombre, Activa = true };
        _context.Cajas.Add(caja);
        await _context.SaveChangesAsync();
        return caja;
    }

    private Task<AperturaCaja> AbrirAsync(Caja caja, string usuario, decimal usd = 0m) =>
        _caja.AbrirCajaAsync(new AbrirCajaViewModel { CajaId = caja.Id, MontoInicial = 1_000m, MontoInicialUsd = usd }, usuario);

    private async Task<decimal> DolaresAsync(int aperturaId)
    {
        _context.ChangeTracker.Clear();
        return (await Dolares().ObtenerResumenAsync(aperturaId)).Esperado;
    }

    private static EnvioTrasladoDolares Envio(int aperturaOrigenId, int cajaDestinoId, decimal usd, Guid? clave = null) =>
        new(aperturaOrigenId, cajaDestinoId, usd, "Refuerzo de cambio", clave ?? Guid.NewGuid());

    /// <summary>Caja A con US$ 500 (usuario «a») y caja B vacía (usuario «b»), ambas abiertas.</summary>
    private async Task<(Caja A, AperturaCaja TurnoA, Caja B, AperturaCaja TurnoB)> DosCajasAsync()
    {
        var a = await CajaAsync("Caja A");
        var b = await CajaAsync("Caja B");
        return (a, await AbrirAsync(a, "a", usd: 500m), b, await AbrirAsync(b, "b"));
    }

    // ------------------------------------------------------------------ ciclo completo

    [Fact]
    public async Task Enviar_SacaDeLaOrigen_YRecibir_IngresaEnLaDestino()
    {
        var (a, turnoA, b, turnoB) = await DosCajasAsync();

        var t = await Traslados().EnviarAsync(Envio(turnoA.Id, b.Id, 200m), "a");
        Assert.Equal(EstadoTrasladoDolares.EnTransito, t.Estado);
        Assert.Equal(300m, await DolaresAsync(turnoA.Id));
        Assert.Equal(0m, await DolaresAsync(turnoB.Id));
        // En tránsito: lo ven las dos cajas, como saliente y entrante.
        Assert.True((await Traslados().ObtenerEnTransitoAsync(a.Id)).Single().Saliente);
        Assert.False((await Traslados().ObtenerEnTransitoAsync(b.Id)).Single().Saliente);

        var recibido = await Traslados().RecibirAsync(t.Id, turnoB.Id, "b");
        Assert.Equal((EstadoTrasladoDolares.Recibido, (int?)turnoB.Id, "b"), (recibido.Estado, recibido.AperturaResolucionId, recibido.UsuarioResolucion));
        Assert.Equal(300m, await DolaresAsync(turnoA.Id));
        Assert.Equal(200m, await DolaresAsync(turnoB.Id));
        Assert.Empty(await Traslados().ObtenerEnTransitoAsync(a.Id));

        var movimientos = await _context.MovimientosCajaDolares.AsNoTracking().Where(m => m.Concepto == ConceptoMovimientoCaja.TrasladoEntreCajas).ToListAsync();
        Assert.Equal(2, movimientos.Count);
        Assert.Contains(movimientos, m => m.AperturaCajaId == turnoA.Id && m.Tipo == TipoMovimientoCaja.Egreso && m.MontoUsd == 200m);
        Assert.Contains(movimientos, m => m.AperturaCajaId == turnoB.Id && m.Tipo == TipoMovimientoCaja.Ingreso && m.MontoUsd == 200m);
        Assert.Equal(new[] { TrasladoDolaresService.AccionEnvio, TrasladoDolaresService.AccionRecepcion },
            _auditoria.Eventos.Select(e => e.Accion).ToArray());
        // Los pesos no se mueven.
        Assert.Equal(1_000m, await _caja.CalcularSaldoActualAsync(turnoA.Id));
        Assert.Equal(1_000m, await _caja.CalcularSaldoActualAsync(turnoB.Id));
    }

    [Fact]
    public async Task RecibirDosVeces_NoDuplicaElIngreso()
    {
        var (_, turnoA, b, turnoB) = await DosCajasAsync();
        var t = await Traslados().EnviarAsync(Envio(turnoA.Id, b.Id, 200m), "a");

        await Traslados().RecibirAsync(t.Id, turnoB.Id, "b");
        var otra = await Traslados().RecibirAsync(t.Id, turnoB.Id, "b");

        Assert.Equal(EstadoTrasladoDolares.Recibido, otra.Estado);
        Assert.Equal(200m, await DolaresAsync(turnoB.Id));
        Assert.Single(await _context.MovimientosCajaDolares.AsNoTracking()
            .Where(m => m.AperturaCajaId == turnoB.Id && m.Concepto == ConceptoMovimientoCaja.TrasladoEntreCajas).ToListAsync());
    }

    [Fact]
    public async Task Anular_DevuelveALaOrigen_YYaNoSePuedeRecibir()
    {
        var (_, turnoA, b, turnoB) = await DosCajasAsync();
        var t = await Traslados().EnviarAsync(Envio(turnoA.Id, b.Id, 200m), "a");

        var anulado = await Traslados().AnularAsync(t.Id, "Se envió por error", "a", esSupervisor: false);
        Assert.Equal((EstadoTrasladoDolares.Anulado, "Se envió por error"), (anulado.Estado, anulado.MotivoAnulacion));
        Assert.Equal(500m, await DolaresAsync(turnoA.Id));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Traslados().RecibirAsync(t.Id, turnoB.Id, "b"));
        Assert.Equal(0m, await DolaresAsync(turnoB.Id));
    }

    [Fact]
    public async Task UnTrasladoRecibido_NoSePuedeAnular()
    {
        var (_, turnoA, b, turnoB) = await DosCajasAsync();
        var t = await Traslados().EnviarAsync(Envio(turnoA.Id, b.Id, 200m), "a");
        await Traslados().RecibirAsync(t.Id, turnoB.Id, "b");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Traslados().AnularAsync(t.Id, "Se envió por error", "a", esSupervisor: false));
        Assert.Equal(300m, await DolaresAsync(turnoA.Id));
        Assert.Equal(200m, await DolaresAsync(turnoB.Id));
    }

    [Fact]
    public async Task Anular_SoloQuienEnvioOUnSupervisor()
    {
        var (_, turnoA, b, _) = await DosCajasAsync();
        var t = await Traslados().EnviarAsync(Envio(turnoA.Id, b.Id, 200m), "a");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Traslados().AnularAsync(t.Id, "No corresponde", "b", esSupervisor: false));
        Assert.Equal(300m, await DolaresAsync(turnoA.Id));

        var anulado = await Traslados().AnularAsync(t.Id, "No corresponde", "supervisor", esSupervisor: true);
        Assert.Equal(("supervisor", EstadoTrasladoDolares.Anulado), (anulado.UsuarioResolucion, anulado.Estado));
        Assert.Equal(500m, await DolaresAsync(turnoA.Id));
    }

    // ------------------------------------------------------------------ validaciones del envío

    [Fact]
    public async Task Envio_MismaClave_DevuelveElMismoTraslado_YConOtrosDatosSeRechaza()
    {
        var (_, turnoA, b, _) = await DosCajasAsync();
        var clave = Guid.NewGuid();

        var t1 = await Traslados().EnviarAsync(Envio(turnoA.Id, b.Id, 200m, clave), "a");
        var t2 = await Traslados().EnviarAsync(Envio(turnoA.Id, b.Id, 200m, clave), "a");
        Assert.Equal(t1.Id, t2.Id);
        Assert.Equal(300m, await DolaresAsync(turnoA.Id));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Traslados().EnviarAsync(Envio(turnoA.Id, b.Id, 100m, clave), "a"));
        Assert.Equal(1, await _context.TrasladosDolares.CountAsync());
    }

    [Fact]
    public async Task Envio_MasDolaresQueLosDisponibles_SeRechaza()
    {
        var (_, turnoA, b, _) = await DosCajasAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Traslados().EnviarAsync(Envio(turnoA.Id, b.Id, 500.01m), "a"));
        Assert.Equal(500m, await DolaresAsync(turnoA.Id));
        Assert.False(await _context.TrasladosDolares.AnyAsync());
    }

    [Fact]
    public async Task Envio_ALaMismaCaja_OAUnaCajaInactiva_SeRechaza()
    {
        var (a, turnoA, _, _) = await DosCajasAsync();
        var inactiva = await CajaAsync("Caja inactiva");
        inactiva.Activa = false;
        await _context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Traslados().EnviarAsync(Envio(turnoA.Id, a.Id, 10m), "a"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Traslados().EnviarAsync(Envio(turnoA.Id, inactiva.Id, 10m), "a"));
        Assert.DoesNotContain(await Traslados().ObtenerCajasDestinoAsync(a.Id), c => c.Id == a.Id || c.Id == inactiva.Id);
    }

    [Fact]
    public async Task Envio_ConLaCompuertaCerrada_SeRechaza()
    {
        var (_, turnoA, b, _) = await DosCajasAsync();
        _compuerta.Abierta = false;

        await Assert.ThrowsAsync<InvalidOperationException>(() => Traslados().EnviarAsync(Envio(turnoA.Id, b.Id, 10m), "a"));
        Assert.False(await _context.TrasladosDolares.AnyAsync());
    }

    [Fact]
    public async Task Recibir_EnUnTurnoDeOtraCaja_SeRechaza()
    {
        var (_, turnoA, b, _) = await DosCajasAsync();
        var c = await CajaAsync("Caja C");
        var turnoC = await AbrirAsync(c, "c");
        var t = await Traslados().EnviarAsync(Envio(turnoA.Id, b.Id, 200m), "a");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Traslados().RecibirAsync(t.Id, turnoC.Id, "c"));
        Assert.Equal(0m, await DolaresAsync(turnoC.Id));
        Assert.Equal(EstadoTrasladoDolares.EnTransito, (await _context.TrasladosDolares.AsNoTracking().SingleAsync()).Estado);
    }

    // ------------------------------------------------------------------ conciliación con el cierre

    [Fact]
    public async Task EnTransito_NoBloqueaLosCierres_YCadaCajaConciliaLoQueTiene()
    {
        var (a, turnoA, b, turnoB) = await DosCajasAsync();
        var t = await Traslados().EnviarAsync(Envio(turnoA.Id, b.Id, 200m), "a");

        _context.ChangeTracker.Clear();
        var cierreA = await _caja.CerrarCajaAsync(new CerrarCajaViewModel { AperturaCajaId = turnoA.Id, EfectivoContado = 1_000m, DolaresContados = 300m }, "a");
        Assert.Equal((300m, (decimal?)0m), (cierreA.ArqueoDolaresEsperado, cierreA.ArqueoDolaresDiferencia));

        _context.ChangeTracker.Clear();
        var cierreB = await _caja.CerrarCajaAsync(new CerrarCajaViewModel { AperturaCajaId = turnoB.Id, EfectivoContado = 1_000m, DolaresContados = 0m }, "b");
        Assert.False(cierreB.TieneDiferencia);

        // Sigue en tránsito; la caja B lo recibe en su turno siguiente.
        _context.ChangeTracker.Clear();
        var turnoB2 = await AbrirAsync(await _context.Cajas.SingleAsync(x => x.Id == b.Id), "b");
        await Traslados().RecibirAsync(t.Id, turnoB2.Id, "b");
        Assert.Equal(200m, await DolaresAsync(turnoB2.Id));
    }

    [Fact]
    public async Task Anular_ConElTurnoDeOrigenCerrado_ReintegraEnElTurnoActualDeLaOrigen()
    {
        var (a, turnoA, b, _) = await DosCajasAsync();
        var t = await Traslados().EnviarAsync(Envio(turnoA.Id, b.Id, 200m), "a");
        _context.ChangeTracker.Clear();
        await _caja.CerrarCajaAsync(new CerrarCajaViewModel { AperturaCajaId = turnoA.Id, EfectivoContado = 1_000m, DolaresContados = 300m }, "a");

        // Sin turno abierto en la caja de origen no hay dónde reintegrar.
        await Assert.ThrowsAsync<InvalidOperationException>(() => Traslados().AnularAsync(t.Id, "Se envió por error", "a", esSupervisor: false));

        _context.ChangeTracker.Clear();
        var turnoA2 = await AbrirAsync(await _context.Cajas.SingleAsync(x => x.Id == a.Id), "a", usd: 300m);
        var anulado = await Traslados().AnularAsync(t.Id, "Se envió por error", "a", esSupervisor: false);
        Assert.Equal((int?)turnoA2.Id, anulado.AperturaResolucionId);
        Assert.Equal(500m, await DolaresAsync(turnoA2.Id));
        Assert.Equal(300m, (await _context.CierresCaja.AsNoTracking().SingleAsync(c => c.AperturaCajaId == turnoA.Id)).ArqueoDolaresContado);
    }
}
