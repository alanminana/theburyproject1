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
/// CFG-UX-01: un medio eliminado se vuelve a cargar recuperando la misma fila (índice único de TipoPago, sin migración), con
/// sus tarjetas y planes quitados; un tipo ya cargado se rechaza con un mensaje. Y el recargo general de crédito personal
/// sin configurar (NULL) ya no pasa a 0 al guardar la pantalla.
/// </summary>
[Trait("Category", "PagosAbm")]
[Trait("Category", "ConfiguracionPago")]
public sealed class ConfiguracionPagoMedioRecuperacionTests : IDisposable
{
    private readonly SqliteConnection _connection = new($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
    private readonly AppDbContext _context;
    private readonly AuditoriaEspia _auditoria = new();
    private readonly ConfiguracionPagoService _service;

    private sealed class AuditoriaEspia : ISeguridadAuditoriaService
    {
        public List<(string Accion, string? Detalle)> Eventos { get; } = new();
        public Task RegistrarEventoAsync(string modulo, string accion, string entidad, string? detalle = null)
        {
            Eventos.Add((accion, detalle));
            return Task.CompletedTask;
        }
        public void AgregarEvento(string modulo, string accion, string entidad, string? detalle = null) => Eventos.Add((accion, detalle));
        public Task<AuditoriaQueryResult> ConsultarEventosAsync(
            string? usuario = null, string? modulo = null, string? accion = null, DateOnly? desde = null, DateOnly? hasta = null, int skip = 0, int? take = null) =>
            Task.FromResult(new AuditoriaQueryResult());
    }

    public ConfiguracionPagoMedioRecuperacionTests()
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

    private async Task<(ConfiguracionPago Medio, ConfiguracionTarjeta Tarjeta, ConfiguracionPagoPlan PlanTarjeta, ConfiguracionPagoPlan PlanGeneral)> SembrarCreditoAsync()
    {
        var medio = new ConfiguracionPago
        {
            TipoPago = TipoPago.TarjetaCredito, Nombre = "Tarjeta de crédito", Activo = true,
            TieneRecargo = true, PorcentajeRecargo = 5m, AplicaAjusteEnCobroCuotas = true
        };
        _context.ConfiguracionesPago.Add(medio);
        await _context.SaveChangesAsync();
        var tarjeta = new ConfiguracionTarjeta
        {
            ConfiguracionPagoId = medio.Id, NombreTarjeta = "Visa", TipoTarjeta = TipoTarjeta.Credito, Activa = true, PermiteCuotas = true, CantidadMaximaCuotas = 6
        };
        _context.ConfiguracionesTarjeta.Add(tarjeta);
        await _context.SaveChangesAsync();
        var planTarjeta = new ConfiguracionPagoPlan
        {
            ConfiguracionPagoId = medio.Id, ConfiguracionTarjetaId = tarjeta.Id, TipoPago = medio.TipoPago, CantidadCuotas = 3, Activo = true, AjustePorcentaje = 12m
        };
        var planGeneral = new ConfiguracionPagoPlan
        {
            ConfiguracionPagoId = medio.Id, TipoPago = medio.TipoPago, CantidadCuotas = 1, Activo = true, AjustePorcentaje = -5m
        };
        _context.ConfiguracionPagoPlanes.AddRange(planTarjeta, planGeneral);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return (medio, tarjeta, planTarjeta, planGeneral);
    }

    private static MedioPagoGlobalCommandViewModel Alta(TipoPago tipo, string nombre = "Crédito con tarjeta", bool activo = true) =>
        new() { TipoPago = tipo, Nombre = nombre, Descripcion = "  Cuotas con bancos  ", Activo = activo };

    [Fact]
    public async Task EliminarYVolverACargar_RecuperaLaMismaFila_ConSuConfiguracion_YLasTarjetasYCuotasQuitadas()
    {
        var (medio, tarjeta, planTarjeta, planGeneral) = await SembrarCreditoAsync();

        Assert.True(await _service.EliminarMedioPagoAsync(medio.Id));
        _context.ChangeTracker.Clear();
        var resultado = await _service.AgregarMedioPagoAsync(Alta(TipoPago.TarjetaCredito));
        _context.ChangeTracker.Clear();

        Assert.Equal(new MedioPagoAltaResultado(medio.Id, Recuperado: true, TarjetasQuitadas: 1, PlanesQuitados: 2), resultado);
        var fila = Assert.Single(await _context.ConfiguracionesPago.Where(c => c.TipoPago == TipoPago.TarjetaCredito).ToListAsync());
        Assert.False(fila.IsDeleted);
        Assert.True(fila.Activo);
        Assert.Equal("Crédito con tarjeta", fila.Nombre);
        Assert.Equal("Cuotas con bancos", fila.Descripcion);
        // Lo que no está en el diálogo de alta se conserva.
        Assert.True(fila.TieneRecargo);
        Assert.Equal(5m, fila.PorcentajeRecargo);
        Assert.True(fila.AplicaAjusteEnCobroCuotas);

        var tarjetaDb = await _context.ConfiguracionesTarjeta.SingleAsync(t => t.Id == tarjeta.Id);
        Assert.False(tarjetaDb.IsDeleted);
        Assert.False(tarjetaDb.Activa);
        var planes = await _context.ConfiguracionPagoPlanes.Where(p => p.ConfiguracionPagoId == medio.Id).ToListAsync();
        Assert.Equal(2, planes.Count);
        Assert.All(planes, p => Assert.False(p.Activo));
        Assert.Equal(12m, planes.Single(p => p.Id == planTarjeta.Id).AjustePorcentaje);

        // La pantalla los muestra quitados y «Volver a usar» funciona con las reglas de siempre.
        var admin = await _service.ObtenerAdminGlobalAsync();
        var enPantalla = admin.Medios.Single(m => m.Id == medio.Id);
        Assert.Equal(tarjeta.Id, Assert.Single(MediosPagoUi.TarjetasQuitadas(enPantalla)).Id);
        Assert.Equal(planGeneral.Id, Assert.Single(MediosPagoUi.PlanesQuitados(enPantalla)).Id);
        Assert.True(await _service.CambiarEstadoTarjetaGlobalAsync(tarjeta.Id, activa: true));
        Assert.True(await _service.CambiarEstadoPlanGlobalAsync(planTarjeta.Id, activo: true));
        Assert.True(await _service.CambiarEstadoPlanGlobalAsync(planGeneral.Id, activo: true));

        Assert.Contains(_auditoria.Eventos, e => e.Accion == ConfiguracionPagoService.AccionAuditoriaMedio && e.Detalle!.StartsWith("Eliminó el medio Tarjeta de crédito"));
        Assert.Contains(_auditoria.Eventos, e => e.Accion == ConfiguracionPagoService.AccionAuditoriaMedio
            && e.Detalle!.StartsWith("Volvió a cargar el medio eliminado Crédito con tarjeta") && e.Detalle.Contains("1 tarjeta(s) y 2 plan(es) vuelven quitados"));
    }

    [Fact]
    public async Task VolverACargar_PuedeQuedarInactivo()
    {
        var (medio, _, _, _) = await SembrarCreditoAsync();
        await _service.EliminarMedioPagoAsync(medio.Id);
        _context.ChangeTracker.Clear();

        var resultado = await _service.AgregarMedioPagoAsync(Alta(TipoPago.TarjetaCredito, activo: false));

        Assert.True(resultado.Recuperado);
        Assert.False((await _context.ConfiguracionesPago.AsNoTracking().SingleAsync(c => c.Id == medio.Id)).Activo);
    }

    [Fact]
    public async Task AgregarUnTipoYaCargado_SeRechazaConMensaje_YNoDuplica()
    {
        await SembrarCreditoAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.AgregarMedioPagoAsync(Alta(TipoPago.TarjetaCredito)));

        Assert.Equal("Ya hay un medio de pago de este tipo: «Tarjeta de crédito». Elegilo en la lista para cambiarlo.", ex.Message);
        Assert.Equal(1, await _context.ConfiguracionesPago.CountAsync(c => c.TipoPago == TipoPago.TarjetaCredito));
        Assert.Empty(_auditoria.Eventos);
    }

    [Fact]
    public async Task AgregarUnTipoNuevo_LoCreaYQuedaAuditado()
    {
        var resultado = await _service.AgregarMedioPagoAsync(Alta(TipoPago.Transferencia, "Transferencia"));

        Assert.False(resultado.Recuperado);
        var fila = await _context.ConfiguracionesPago.AsNoTracking().SingleAsync(c => c.Id == resultado.Id);
        Assert.Equal(TipoPago.Transferencia, fila.TipoPago);
        Assert.Equal("Cuotas con bancos", fila.Descripcion);
        Assert.Contains(_auditoria.Eventos, e => e.Detalle == "Agregó el medio Transferencia (Transferencia), activo.");
    }

    [Fact]
    public async Task CreateAsync_ConElTipoEliminado_TambienRecuperaLaFila()
    {
        var (medio, _, _, _) = await SembrarCreditoAsync();
        await _service.EliminarMedioPagoAsync(medio.Id);
        _context.ChangeTracker.Clear();

        var vm = await _service.CreateAsync(new ConfiguracionPagoViewModel { TipoPago = TipoPago.TarjetaCredito, Nombre = "Crédito", Activo = true });

        Assert.Equal(medio.Id, vm.Id);
        Assert.Equal(1, await _context.ConfiguracionesPago.CountAsync(c => c.TipoPago == TipoPago.TarjetaCredito));
    }

    // ── Crédito personal: recargo general sin configurar (A) y medio eliminado ──

    private async Task<ConfiguracionPago> SembrarCreditoPersonalAsync(decimal? tasa, bool eliminado = false)
    {
        var medio = new ConfiguracionPago
        {
            TipoPago = TipoPago.CreditoPersonal, Nombre = "Crédito personal", Activo = !eliminado, IsDeleted = eliminado,
            TasaInteresMensualCreditoPersonal = tasa, GastosAdministrativosDefaultCreditoPersonal = 100m
        };
        _context.ConfiguracionesPago.Add(medio);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return medio;
    }

    private static CreditoPersonalConfigViewModel Defaults(decimal? tasa, decimal gastos = 250m) => new()
    {
        DefaultsGlobales = new DefaultsGlobalesViewModel { TasaMensual = tasa, GastosAdministrativos = gastos, MinCuotas = 1, MaxCuotas = 24 }
    };

    private async Task<ConfiguracionPago> CreditoPersonalAsync() =>
        await _context.ConfiguracionesPago.AsNoTracking().SingleAsync(c => c.TipoPago == TipoPago.CreditoPersonal);

    [Fact]
    public async Task RecargoGeneralSinConfigurar_GuardarOtraCosaLoDejaSinConfigurar_YNoHabilitaElCredito()
    {
        await SembrarCreditoPersonalAsync(tasa: null);

        await _service.GuardarCreditoPersonalAsync(Defaults(tasa: null));

        var fila = await CreditoPersonalAsync();
        Assert.Null(fila.TasaInteresMensualCreditoPersonal);
        Assert.Equal(250m, fila.GastosAdministrativosDefaultCreditoPersonal);
        Assert.Null(await _service.ObtenerTasaInteresMensualCreditoPersonalAsync());
    }

    [Theory]
    [InlineData(null, 0d, 0d)]
    [InlineData(null, 3.5d, 3.5d)]
    [InlineData(4d, 0d, 0d)]
    public async Task RecargoGeneral_UnValorEscritoSeGuarda_IncluidoElCero(double? antes, double escrito, double queda)
    {
        await SembrarCreditoPersonalAsync(tasa: (decimal?)antes);

        await _service.GuardarCreditoPersonalAsync(Defaults(tasa: (decimal)escrito));

        Assert.Equal((decimal)queda, (await CreditoPersonalAsync()).TasaInteresMensualCreditoPersonal);
    }

    [Fact]
    public async Task RecargoGeneral_VacioConUnValorGuardado_LoConserva()
    {
        await SembrarCreditoPersonalAsync(tasa: 4m);

        await _service.GuardarCreditoPersonalAsync(Defaults(tasa: null));

        Assert.Equal(4m, (await CreditoPersonalAsync()).TasaInteresMensualCreditoPersonal);
    }

    // ── B-4 (DF-5): la baja del crédito personal con planes activos ──

    private async Task SembrarPlanesCreditoPersonalAsync(params (int Cuotas, bool Activo)[] planes)
    {
        _context.ConfiguracionCreditoPersonalCuotas.AddRange(planes.Select(p =>
            new ConfiguracionCreditoPersonalCuota { CantidadCuotas = p.Cuotas, TasaMensual = 10m, Activo = p.Activo }));
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }

    [Fact]
    public async Task EliminarCreditoPersonal_ConPlanesActivos_SeRechazaConLaCantidadYDondeDesactivarlos_YNoCambiaNada()
    {
        var medio = await SembrarCreditoPersonalAsync(tasa: 4m);
        await SembrarPlanesCreditoPersonalAsync((6, true), (12, true), (18, false));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.EliminarMedioPagoAsync(medio.Id));

        Assert.Equal(
            "No se puede eliminar el crédito personal: tiene 2 planes activos. Primero desactivalos en Configuración › Créditos y mora › " +
            "Crédito personal (desmarcá «Se ofrece» en cada plan y guardá).", ex.Message);
        _context.ChangeTracker.Clear();
        var fila = await CreditoPersonalAsync();
        Assert.False(fila.IsDeleted);
        Assert.True(fila.Activo);
        Assert.Equal(2, await _context.ConfiguracionCreditoPersonalCuotas.CountAsync(c => c.Activo));
        Assert.Empty(_auditoria.Eventos);
    }

    [Fact]
    public async Task EliminarCreditoPersonal_ConUnSoloPlanActivo_LoDiceEnSingular()
    {
        var medio = await SembrarCreditoPersonalAsync(tasa: 4m);
        await SembrarPlanesCreditoPersonalAsync((6, true));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.EliminarMedioPagoAsync(medio.Id));

        Assert.StartsWith("No se puede eliminar el crédito personal: tiene 1 plan activo. Primero desactivalo en Configuración", ex.Message);
    }

    [Fact]
    public async Task EliminarCreditoPersonal_SinPlanesActivos_SeElimina_YLosPlanesQuedanComoEstaban()
    {
        var medio = await SembrarCreditoPersonalAsync(tasa: 4m);
        await SembrarPlanesCreditoPersonalAsync((6, false), (12, false));

        Assert.True(await _service.EliminarMedioPagoAsync(medio.Id));

        _context.ChangeTracker.Clear();
        var fila = await CreditoPersonalAsync();
        Assert.True(fila.IsDeleted);
        Assert.False(fila.Activo);
        Assert.Equal(4m, fila.TasaInteresMensualCreditoPersonal);
        Assert.Equal(2, await _context.ConfiguracionCreditoPersonalCuotas.CountAsync());
        Assert.Contains(_auditoria.Eventos, e => e.Accion == ConfiguracionPagoService.AccionAuditoriaMedio && e.Detalle!.StartsWith("Eliminó el medio Crédito personal"));
    }

    [Fact]
    public async Task EliminarOtroMedio_NoMiraLosPlanesDelCreditoPersonal()
    {
        var (medio, _, _, _) = await SembrarCreditoAsync();
        await SembrarPlanesCreditoPersonalAsync((6, true));

        Assert.True(await _service.EliminarMedioPagoAsync(medio.Id));
    }

    [Fact]
    public async Task ConElMedioCreditoPersonalEliminado_GuardarSeRechaza_SinEscribirNada()
    {
        await SembrarCreditoPersonalAsync(tasa: 2m, eliminado: true);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.GuardarCreditoPersonalAsync(Defaults(tasa: 9m)));

        Assert.Contains("Crédito personal está eliminado", ex.Message);
        var fila = await CreditoPersonalAsync();
        Assert.Equal(2m, fila.TasaInteresMensualCreditoPersonal);
        Assert.Equal(100m, fila.GastosAdministrativosDefaultCreditoPersonal);
    }
}
