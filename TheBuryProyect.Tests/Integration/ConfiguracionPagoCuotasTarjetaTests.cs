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
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// D7, «Editar cuotas»: todas las cuotas de una tarjeta (o de un medio sin tarjetas) en una sola operación. El servidor pone el signo,
/// guarda solo las filas que cambiaron, conserva el resto del plan, audita cada cambio y, si una fila no pasa, no guarda ninguna.
/// </summary>
[Trait("Category", "PagosAbm")]
public sealed class ConfiguracionPagoCuotasTarjetaTests : IDisposable
{
    private readonly SqliteConnection _connection = new($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
    private readonly AppDbContext _context;
    private readonly AuditoriaEspia _auditoria = new();
    private readonly ConfiguracionPagoService _service;

    private sealed class AuditoriaEspia : ISeguridadAuditoriaService
    {
        public List<(string Modulo, string Accion, string Entidad, string? Detalle)> Eventos { get; } = new();
        public Task RegistrarEventoAsync(string modulo, string accion, string entidad, string? detalle = null)
        {
            Eventos.Add((modulo, accion, entidad, detalle));
            return Task.CompletedTask;
        }
        public void AgregarEvento(string modulo, string accion, string entidad, string? detalle = null) => Eventos.Add((modulo, accion, entidad, detalle));
        public Task<AuditoriaQueryResult> ConsultarEventosAsync(
            string? usuario = null, string? modulo = null, string? accion = null, DateOnly? desde = null, DateOnly? hasta = null, int skip = 0, int? take = null) =>
            Task.FromResult(new AuditoriaQueryResult());
    }

    private sealed record Sembrado(int MedioId, int TarjetaId, int OtraTarjetaId, int UnPago, int Tres, int Seis, int OtraTarjetaTres);

    public ConfiguracionPagoCuotasTarjetaTests()
    {
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        _service = new ConfiguracionPagoService(_context, mapper, NullLogger<ConfiguracionPagoService>.Instance, _auditoria);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    /// <summary>Tarjeta de crédito con Visa (1 pago sin recargo, 3 cuotas +10 %, 6 cuotas +20 % con más datos) y Master (3 cuotas +5 %).</summary>
    private async Task<Sembrado> SembrarAsync()
    {
        var medio = new ConfiguracionPago { TipoPago = TipoPago.TarjetaCredito, Nombre = "Tarjeta de crédito", Activo = true };
        _context.ConfiguracionesPago.Add(medio);
        await _context.SaveChangesAsync();
        var visa = new ConfiguracionTarjeta { ConfiguracionPagoId = medio.Id, NombreTarjeta = "Visa", TipoTarjeta = TipoTarjeta.Credito, Activa = true, PermiteCuotas = true };
        var master = new ConfiguracionTarjeta { ConfiguracionPagoId = medio.Id, NombreTarjeta = "Master", TipoTarjeta = TipoTarjeta.Credito, Activa = true, PermiteCuotas = true };
        _context.ConfiguracionesTarjeta.AddRange(visa, master);
        await _context.SaveChangesAsync();

        ConfiguracionPagoPlan Plan(ConfiguracionTarjeta tarjeta, int cuotas, decimal ajuste) => new()
        {
            ConfiguracionPagoId = medio.Id, ConfiguracionTarjetaId = tarjeta.Id, TipoPago = medio.TipoPago, CantidadCuotas = cuotas,
            Activo = true, TipoAjuste = TipoAjustePagoPlan.Porcentaje, AjustePorcentaje = ajuste, Orden = cuotas
        };
        var unPago = Plan(visa, 1, 0m);
        var tres = Plan(visa, 3, 10m);
        var seis = Plan(visa, 6, 20m);
        seis.Etiqueta = "Plan Z";
        seis.Observaciones = "Solo con DNI";
        seis.Orden = 9;
        var masterTres = Plan(master, 3, 5m);
        _context.ConfiguracionPagoPlanes.AddRange(unPago, tres, seis, masterTres);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return new Sembrado(medio.Id, visa.Id, master.Id, unPago.Id, tres.Id, seis.Id, masterTres.Id);
    }

    private static CuotasTarjetaCommandViewModel Comando(int medioId, int? tarjetaId, params (int PlanId, SentidoAjusteCuota? Sentido, decimal? Porcentaje)[] filas) => new()
    {
        ConfiguracionPagoId = medioId,
        ConfiguracionTarjetaId = tarjetaId,
        Filas = filas.Select(f => new CuotaTarjetaFilaViewModel { PlanId = f.PlanId, Sentido = f.Sentido, Porcentaje = f.Porcentaje }).ToList()
    };

    private async Task<Dictionary<int, ConfiguracionPagoPlan>> PlanesAsync()
    {
        _context.ChangeTracker.Clear();
        return await _context.ConfiguracionPagoPlanes.AsNoTracking().ToDictionaryAsync(p => p.Id);
    }

    [Fact]
    public async Task SoloGuardaLasCuotasQueCambiaron_ConservaElRestoDelPlan_YAuditaCadaCambio()
    {
        var s = await SembrarAsync();

        var resultado = await _service.ActualizarCuotasTarjetaAsync(Comando(s.MedioId, s.TarjetaId,
            (s.UnPago, SentidoAjusteCuota.Ninguno, null),
            (s.Tres, SentidoAjusteCuota.Recargo, 10m),
            (s.Seis, SentidoAjusteCuota.Descuento, 5m)));

        Assert.True(resultado.Ok, resultado.Error);
        Assert.Equal(1, resultado.Cambiadas);
        Assert.Equal("de Visa", resultado.Alcance);

        var planes = await PlanesAsync();
        Assert.Equal(-5m, planes[s.Seis].AjustePorcentaje);
        Assert.NotNull(planes[s.Seis].UpdatedAt);
        // Lo que la ventana no muestra queda como estaba.
        Assert.Equal("Plan Z", planes[s.Seis].Etiqueta);
        Assert.Equal("Solo con DNI", planes[s.Seis].Observaciones);
        Assert.Equal(9, planes[s.Seis].Orden);
        Assert.Equal(6, planes[s.Seis].CantidadCuotas);
        Assert.True(planes[s.Seis].Activo);
        // Las que no cambiaron no se tocan.
        Assert.Null(planes[s.UnPago].UpdatedAt);
        Assert.Null(planes[s.Tres].UpdatedAt);
        Assert.Equal(10m, planes[s.Tres].AjustePorcentaje);
        Assert.Equal(5m, planes[s.OtraTarjetaTres].AjustePorcentaje);

        var evento = Assert.Single(_auditoria.Eventos);
        Assert.Equal(ConfiguracionPagoService.ModuloAuditoriaPlanes, evento.Modulo);
        Assert.Equal(ConfiguracionPagoService.AccionAuditoriaPlan, evento.Accion);
        Assert.Contains("Modificó", evento.Detalle);
        Assert.Contains("+20 %", evento.Detalle);
        Assert.Contains("-5 %", evento.Detalle);
    }

    [Fact]
    public async Task ElSignoLoPoneElServidor_SegunLoQueSeCobra()
    {
        var s = await SembrarAsync();

        var resultado = await _service.ActualizarCuotasTarjetaAsync(Comando(s.MedioId, s.TarjetaId,
            (s.UnPago, SentidoAjusteCuota.Recargo, 12.5m),
            (s.Tres, SentidoAjusteCuota.Descuento, 7m),
            // «Nada» deja el plan sin ajuste aunque llegue un porcentaje.
            (s.Seis, SentidoAjusteCuota.Ninguno, 30m)));

        Assert.True(resultado.Ok, resultado.Error);
        Assert.Equal(3, resultado.Cambiadas);
        var planes = await PlanesAsync();
        Assert.Equal(12.5m, planes[s.UnPago].AjustePorcentaje);
        Assert.Equal(-7m, planes[s.Tres].AjustePorcentaje);
        Assert.Equal(0m, planes[s.Seis].AjustePorcentaje);
        Assert.Equal(3, _auditoria.Eventos.Count);
    }

    [Theory]
    [InlineData(SentidoAjusteCuota.Recargo, -5, "mayor que cero")]       // un signo escrito a mano no da vuelta el sentido
    [InlineData(SentidoAjusteCuota.Recargo, 0, "mayor que cero")]
    [InlineData(SentidoAjusteCuota.Descuento, 100, "menor que 100")]
    [InlineData(SentidoAjusteCuota.Recargo, 1000, "999,9999")]
    [InlineData(SentidoAjusteCuota.Recargo, 1.23456, "4 decimales")]
    [InlineData(null, 10, "elegí qué se cobra")]
    [InlineData((SentidoAjusteCuota)7, 10, "elegí qué se cobra")]
    public async Task UnaCuotaQueNoPasa_NoGuardaNingunaNiAudita_YDiceCual(SentidoAjusteCuota? sentido, double porcentaje, string motivo)
    {
        var s = await SembrarAsync();
        var antes = await PlanesAsync();

        var resultado = await _service.ActualizarCuotasTarjetaAsync(Comando(s.MedioId, s.TarjetaId,
            (s.UnPago, SentidoAjusteCuota.Recargo, 15m),     // válida, y viene antes: tampoco se guarda
            (s.Tres, sentido, (decimal)porcentaje),
            (s.Seis, SentidoAjusteCuota.Recargo, 20m)));

        Assert.False(resultado.Ok);
        Assert.Equal(0, resultado.Cambiadas);
        Assert.Equal(s.Tres, resultado.PlanIdConError);
        Assert.StartsWith("3 cuotas: ", resultado.Error);
        Assert.Contains(motivo, resultado.Error);
        Assert.Empty(_auditoria.Eventos);
        var despues = await PlanesAsync();
        Assert.All(antes, p => Assert.Equal(p.Value.AjustePorcentaje, despues[p.Key].AjustePorcentaje));
        Assert.All(despues.Values, p => Assert.Null(p.UpdatedAt));
    }

    [Fact]
    public async Task UnaCuotaQuitadaMientrasTanto_NoSeCambia_YNoSeGuardaNinguna()
    {
        var s = await SembrarAsync();
        var plan = new ConfiguracionPagoPlan
        {
            ConfiguracionPagoId = s.MedioId, ConfiguracionTarjetaId = s.TarjetaId, TipoPago = TipoPago.TarjetaCredito, CantidadCuotas = 12,
            Activo = false, TipoAjuste = TipoAjustePagoPlan.Porcentaje, AjustePorcentaje = 1m
        };
        _context.ConfiguracionPagoPlanes.Add(plan);
        await _context.SaveChangesAsync();
        var quitado = plan.Id;

        // Se quitó mientras la ventana estaba abierta: no se cambia sin que se vea.
        var resultado = await _service.ActualizarCuotasTarjetaAsync(Comando(s.MedioId, s.TarjetaId,
            (s.UnPago, SentidoAjusteCuota.Recargo, 15m),
            (quitado, SentidoAjusteCuota.Recargo, 2m)));

        Assert.False(resultado.Ok);
        Assert.Contains("cambió la lista de cuotas", resultado.Error);
        Assert.Equal(0m, (await PlanesAsync())[s.UnPago].AjustePorcentaje);
        Assert.Empty(_auditoria.Eventos);
    }

    [Fact]
    public async Task UnaCuotaDeOtraTarjeta_OUnaRepetida_SeRechazan()
    {
        var s = await SembrarAsync();

        var deOtra = await _service.ActualizarCuotasTarjetaAsync(Comando(s.MedioId, s.TarjetaId,
            (s.UnPago, SentidoAjusteCuota.Recargo, 15m),
            (s.OtraTarjetaTres, SentidoAjusteCuota.Recargo, 50m)));
        var repetida = await _service.ActualizarCuotasTarjetaAsync(Comando(s.MedioId, s.TarjetaId,
            (s.Tres, SentidoAjusteCuota.Recargo, 15m),
            (s.Tres, SentidoAjusteCuota.Descuento, 15m)));

        Assert.False(deOtra.Ok);
        Assert.False(repetida.Ok);
        var planes = await PlanesAsync();
        Assert.Equal(0m, planes[s.UnPago].AjustePorcentaje);
        Assert.Equal(10m, planes[s.Tres].AjustePorcentaje);
        Assert.Equal(5m, planes[s.OtraTarjetaTres].AjustePorcentaje);
        Assert.Empty(_auditoria.Eventos);
    }

    [Fact]
    public async Task UnaTarjetaDeOtroMedio_SeRechazaSinTocarNada()
    {
        var s = await SembrarAsync();
        var efectivo = new ConfiguracionPago { TipoPago = TipoPago.Efectivo, Nombre = "Efectivo", Activo = true };
        _context.ConfiguracionesPago.Add(efectivo);
        await _context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ActualizarCuotasTarjetaAsync(Comando(efectivo.Id, s.TarjetaId,
            (s.Tres, SentidoAjusteCuota.Recargo, 15m))));

        Assert.Equal(10m, (await PlanesAsync())[s.Tres].AjustePorcentaje);
        Assert.Empty(_auditoria.Eventos);
    }

    [Fact]
    public async Task UnMedioSinTarjetas_CambiaSusCuotasJuntas()
    {
        var efectivo = new ConfiguracionPago { TipoPago = TipoPago.Efectivo, Nombre = "Efectivo", Activo = true };
        _context.ConfiguracionesPago.Add(efectivo);
        await _context.SaveChangesAsync();
        var unPago = new ConfiguracionPagoPlan
        {
            ConfiguracionPagoId = efectivo.Id, TipoPago = TipoPago.Efectivo, CantidadCuotas = 1, Activo = true,
            TipoAjuste = TipoAjustePagoPlan.Porcentaje, AjustePorcentaje = -10m
        };
        _context.ConfiguracionPagoPlanes.Add(unPago);
        await _context.SaveChangesAsync();

        var resultado = await _service.ActualizarCuotasTarjetaAsync(Comando(efectivo.Id, null, (unPago.Id, SentidoAjusteCuota.Descuento, 15m)));

        Assert.True(resultado.Ok, resultado.Error);
        Assert.Equal("de Efectivo", resultado.Alcance);
        Assert.Equal(-15m, (await PlanesAsync())[unPago.Id].AjustePorcentaje);
        Assert.Contains("Efectivo", Assert.Single(_auditoria.Eventos).Detalle);
    }

    [Fact]
    public async Task SinCambios_NoGuardaNiAudita()
    {
        var s = await SembrarAsync();

        var resultado = await _service.ActualizarCuotasTarjetaAsync(Comando(s.MedioId, s.TarjetaId,
            (s.UnPago, SentidoAjusteCuota.Ninguno, null), (s.Tres, SentidoAjusteCuota.Recargo, 10.0000m)));

        Assert.True(resultado.Ok);
        Assert.Equal(0, resultado.Cambiadas);
        Assert.Empty(_auditoria.Eventos);
        Assert.All((await PlanesAsync()).Values, p => Assert.Null(p.UpdatedAt));
    }

    [Fact]
    public void ElMotivo_NombraLaCuota()
    {
        Assert.Equal("3 cuotas: ingresá un monto válido.", CuotasTarjetaUi.Motivo("Ingresá un monto válido.", 3));
        Assert.Equal("1 pago: elegí qué se cobra.", CuotasTarjetaUi.Motivo("1 pago: elegí qué se cobra.", 1));
        Assert.Equal("No se pudieron guardar las cuotas.", CuotasTarjetaUi.Motivo("No se pudieron guardar las cuotas.", null));
        Assert.Equal("para todas las tarjetas", CuotasTarjetaUi.Alcance(TipoPago.TarjetaDebito, "Tarjeta de débito", null));
        Assert.Equal("de Visa", CuotasTarjetaUi.Alcance(TipoPago.TarjetaCredito, "Tarjeta de crédito", "Visa"));
        Assert.Equal("de Transferencia", CuotasTarjetaUi.Alcance(TipoPago.Transferencia, "Transferencia", null));
    }

    [Fact]
    public void LoEscrito_SeLeePorPlan()
    {
        var escrito = CuotasTarjetaUi.Escrito(new Dictionary<string, string?>
        {
            ["Filas[0].PlanId"] = "12", ["Filas[0].Sentido"] = "Recargo", ["Filas[0].Porcentaje"] = "7.5",
            ["Filas[1].PlanId"] = "15", ["Filas[1].Sentido"] = "Ninguno",
            ["Filas[3].PlanId"] = "99"   // sin la fila 2, se corta: el formulario las numera seguidas
        });

        Assert.Equal(2, escrito.Count);
        Assert.Equal(new CuotaEscrita("Recargo", "7.5"), escrito[12]);
        Assert.Equal(new CuotaEscrita("Ninguno", null), escrito[15]);
    }
}
