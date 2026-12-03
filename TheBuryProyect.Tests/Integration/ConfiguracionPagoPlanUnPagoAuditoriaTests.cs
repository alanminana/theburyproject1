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
/// Cierre de la 4.7: el recargo o descuento EN UN PAGO de un medio con tarjetas se configura desde la pantalla de medios de pago con el plan general de
/// 1 cuota (ConfiguracionPagoPlanes, sin tarjeta), con las validaciones existentes, sin SQL y auditado; los demás planes no cambian.
/// </summary>
[Trait("Category", "PagosAbm")]
public sealed class ConfiguracionPagoPlanUnPagoAuditoriaTests : IDisposable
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

    public ConfiguracionPagoPlanUnPagoAuditoriaTests()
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

    private async Task<(ConfiguracionPago Medio, ConfiguracionPagoPlan PlanTarjeta)> SembrarDebitoConPlanDeTarjetaAsync()
    {
        var medio = new ConfiguracionPago { TipoPago = TipoPago.TarjetaDebito, Nombre = "Tarjeta Débito", Activo = true };
        _context.ConfiguracionesPago.Add(medio);
        await _context.SaveChangesAsync();
        var tarjeta = new ConfiguracionTarjeta
        {
            ConfiguracionPagoId = medio.Id, NombreTarjeta = "Visa Débito", TipoTarjeta = TipoTarjeta.Debito, Activa = true, PermiteCuotas = true, CantidadMaximaCuotas = 3
        };
        _context.ConfiguracionesTarjeta.Add(tarjeta);
        await _context.SaveChangesAsync();
        var planTarjeta = new ConfiguracionPagoPlan
        {
            ConfiguracionPagoId = medio.Id, ConfiguracionTarjetaId = tarjeta.Id, TipoPago = medio.TipoPago, CantidadCuotas = 3, Activo = true, AjustePorcentaje = 7m
        };
        _context.ConfiguracionPagoPlanes.Add(planTarjeta);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return (medio, planTarjeta);
    }

    [Fact]
    public async Task UnPago_SeCreaModificaYDesactivaDesdeElServicio_LoUsaElCobro_QuedaAuditado_YNoTocaLosOtrosPlanes()
    {
        var (medio, planTarjeta) = await SembrarDebitoConPlanDeTarjetaAsync();
        Assert.Equal(0m, await _service.ObtenerPorcentajeAjusteUnPagoAsync(TipoPago.TarjetaDebito));

        // Recargo del 10 % en un pago (formulario «Configurar recargo o descuento en un pago»: 1 cuota, sin tarjeta).
        var creado = await _service.CrearPlanGlobalAsync(new PlanPagoGlobalCommandViewModel
        {
            ConfiguracionPagoId = medio.Id, CantidadCuotas = 1, AjustePorcentaje = 10m, TipoAjuste = TipoAjustePagoPlan.Porcentaje, Activo = true, Etiqueta = "1 pago"
        });
        Assert.Null(creado.ConfiguracionTarjetaId);
        Assert.Equal(10m, await _service.ObtenerPorcentajeAjusteUnPagoAsync(TipoPago.TarjetaDebito));

        // Pasa a descuento del 5 %.
        await _service.ActualizarPlanGlobalAsync(creado.Id, new PlanPagoGlobalCommandViewModel
        {
            ConfiguracionPagoId = medio.Id, CantidadCuotas = 1, AjustePorcentaje = -5m, TipoAjuste = TipoAjustePagoPlan.Porcentaje, Activo = true, Etiqueta = "1 pago"
        });
        Assert.Equal(-5m, await _service.ObtenerPorcentajeAjusteUnPagoAsync(TipoPago.TarjetaDebito));

        Assert.True(await _service.CambiarEstadoPlanGlobalAsync(creado.Id, false));
        Assert.Equal(0m, await _service.ObtenerPorcentajeAjusteUnPagoAsync(TipoPago.TarjetaDebito));

        Assert.Collection(_auditoria.Eventos,
            e => Assert.Contains("Creó", e.Detalle),
            e => { Assert.Contains("Modificó", e.Detalle); Assert.Contains("+10 %", e.Detalle); Assert.Contains("-5 %", e.Detalle); },
            e => Assert.Contains("Desactivó", e.Detalle));
        Assert.All(_auditoria.Eventos, e =>
        {
            Assert.Equal(ConfiguracionPagoService.ModuloAuditoriaPlanes, e.Modulo);
            Assert.Equal(ConfiguracionPagoService.AccionAuditoriaPlan, e.Accion);
            Assert.Contains("Tarjeta Débito", e.Detalle);
        });

        _context.ChangeTracker.Clear();
        var otro = await _context.ConfiguracionPagoPlanes.AsNoTracking().SingleAsync(p => p.Id == planTarjeta.Id);
        Assert.Equal(7m, otro.AjustePorcentaje);                         // el plan de la tarjeta sigue igual
        Assert.True(otro.Activo);
        Assert.Equal(3, otro.CantidadCuotas);
    }

    [Fact]
    public async Task UnPago_DuplicadoActivo_LoRechazaElValidadorExistente_SinAuditarNiGuardar()
    {
        var (medio, _) = await SembrarDebitoConPlanDeTarjetaAsync();
        var comando = new PlanPagoGlobalCommandViewModel
        {
            ConfiguracionPagoId = medio.Id, CantidadCuotas = 1, AjustePorcentaje = 10m, TipoAjuste = TipoAjustePagoPlan.Porcentaje, Activo = true
        };
        await _service.CrearPlanGlobalAsync(comando);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearPlanGlobalAsync(comando));

        Assert.Single(_auditoria.Eventos);
        Assert.Equal(2, await _context.ConfiguracionPagoPlanes.CountAsync());
    }
}
