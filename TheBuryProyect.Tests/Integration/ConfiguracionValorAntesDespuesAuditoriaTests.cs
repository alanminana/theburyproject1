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
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;
using TheBuryProject.ViewModels.Mora;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// B-6 (R10): cada cambio de configuración deja en la auditoría el valor de antes y el de después, con el rótulo de su pantalla,
/// en el mismo guardado que el cambio. Guardar sin cambiar nada no deja evento (lo anota, si escribió, el registro automático).
/// Con la auditoría real sobre SQLite: el evento se ve en la base solo si el cambio quedó guardado.
/// </summary>
[Trait("Category", "ConfiguracionPago")]
public sealed class ConfiguracionValorAntesDespuesAuditoriaTests : IDisposable
{
    private readonly SqliteConnection _connection = new($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
    private readonly AppDbContext _context;
    private readonly SeguridadAuditoriaService _auditoria;
    private readonly ConfiguracionPagoService _pago;

    public ConfiguracionValorAntesDespuesAuditoriaTests()
    {
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection)
            .AddInterceptors(new TheBuryProject.Tests.Infrastructure.SqliteRowVersionRotationInterceptor()).Options);
        _context.Database.EnsureCreated();
        _auditoria = new SeguridadAuditoriaService(_context, new PermisosCurrentUserService(), NullLogger<SeguridadAuditoriaService>.Instance);
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        _pago = new ConfiguracionPagoService(_context, mapper, NullLogger<ConfiguracionPagoService>.Instance, _auditoria);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private async Task<List<SeguridadEventoAuditoria>> EventosAsync()
    {
        _context.ChangeTracker.Clear();
        return await _context.SeguridadEventosAuditoria.AsNoTracking().OrderBy(e => e.Id).ToListAsync();
    }

    private async Task<T> SembrarAsync<T>(T entidad) where T : class
    {
        _context.Add(entidad);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return entidad;
    }

    // ── Medios de pago y tarjetas ──

    [Fact]
    public async Task Tarjeta_GuardarIgual_NoDejaEvento_YQuitarlaDejaAntesYDespues()
    {
        var medio = await SembrarAsync(new ConfiguracionPago { TipoPago = TipoPago.TarjetaCredito, Nombre = "Tarjeta Crédito", Activo = true });
        var tarjeta = await SembrarAsync(new ConfiguracionTarjeta
        {
            ConfiguracionPagoId = medio.Id, NombreTarjeta = "Visa", TipoTarjeta = TipoTarjeta.Credito, Activa = true
        });

        await _pago.ActualizarTarjetaGlobalAsync(tarjeta.Id, new TarjetaGlobalCommandViewModel
        {
            ConfiguracionPagoId = medio.Id, NombreTarjeta = "Visa", TipoTarjeta = TipoTarjeta.Credito, Activa = true
        });
        Assert.Empty(await EventosAsync());

        await _pago.ActualizarTarjetaGlobalAsync(tarjeta.Id, new TarjetaGlobalCommandViewModel
        {
            ConfiguracionPagoId = medio.Id, NombreTarjeta = "Visa Oro", TipoTarjeta = TipoTarjeta.Credito, Activa = true, Observaciones = "Bancos"
        });
        Assert.True(await _pago.CambiarEstadoTarjetaGlobalAsync(tarjeta.Id, activa: false));

        var eventos = await EventosAsync();
        Assert.Collection(eventos,
            e => Assert.Equal("Modificó la tarjeta «Visa Oro» del medio Tarjeta Crédito: Nombre: «Visa» → «Visa Oro»; Observaciones: — → «Bancos».", e.Detalle),
            e => Assert.Equal("Quitó la tarjeta «Visa Oro»: Se ofrece: sí → no.", e.Detalle));
        Assert.All(eventos, e =>
        {
            Assert.Equal(ConfiguracionPagoService.AccionAuditoriaTarjeta, e.Accion);
            Assert.Equal($"ConfiguracionTarjeta:{tarjeta.Id}", e.Entidad);
            Assert.Equal("Configuración", RotulosAuditoria.Modulo(e.Modulo));
        });
    }

    [Fact]
    public async Task Tarjeta_Nueva_DejaSusValores()
    {
        var medio = await SembrarAsync(new ConfiguracionPago { TipoPago = TipoPago.TarjetaDebito, Nombre = "Tarjeta Débito", Activo = true });

        await _pago.CrearTarjetaGlobalAsync(new TarjetaGlobalCommandViewModel
        {
            ConfiguracionPagoId = medio.Id, NombreTarjeta = "Maestro", TipoTarjeta = TipoTarjeta.Debito, Activa = true
        });

        var evento = Assert.Single(await EventosAsync());
        Assert.Equal("Agregó la tarjeta «Maestro» al medio Tarjeta Débito: Tipo: débito; Se ofrece: sí.", evento.Detalle);
        Assert.Equal("ConfiguracionTarjeta", evento.Entidad);
    }

    [Fact]
    public async Task Medio_GuardarIgual_NoDejaEvento_YUnCambioDejaAntesYDespues()
    {
        var medio = await SembrarAsync(new ConfiguracionPago
        {
            TipoPago = TipoPago.Transferencia, Nombre = "Transferencia", Activo = true, AplicaAjusteEnCobroCuotas = false
        });

        await _pago.EditarMedioPagoAsync(medio.Id, new MedioPagoGlobalEditViewModel { Nombre = "Transferencia", Activo = true });
        Assert.Empty(await EventosAsync());

        await _pago.EditarMedioPagoAsync(medio.Id, new MedioPagoGlobalEditViewModel { Nombre = "Transferencia bancaria", Activo = false });

        var evento = Assert.Single(await EventosAsync());
        Assert.Equal(ConfiguracionPagoService.AccionAuditoriaMedio, evento.Accion);
        Assert.Equal($"ConfiguracionPago:{medio.Id}", evento.Entidad);
        Assert.Equal("Modificó el medio Transferencia bancaria: Nombre: «Transferencia» → «Transferencia bancaria»; Se ofrece en las ventas: sí → no.",
            evento.Detalle);
    }

    // ── Crédito personal ──

    private Task<ConfiguracionPago> SembrarCreditoPersonalAsync(decimal? tasa = 4m, decimal gastos = 100m) =>
        SembrarAsync(new ConfiguracionPago
        {
            TipoPago = TipoPago.CreditoPersonal, Nombre = "Crédito personal", Activo = true,
            TasaInteresMensualCreditoPersonal = tasa, GastosAdministrativosDefaultCreditoPersonal = gastos
        });

    private static CreditoPersonalConfigViewModel Generales(decimal? tasa, decimal gastos) => new()
    {
        DefaultsGlobales = new DefaultsGlobalesViewModel { TasaMensual = tasa, GastosAdministrativos = gastos, MinCuotas = 1, MaxCuotas = 24 }
    };

    [Fact]
    public async Task RecargoGeneral_GuardarIgual_NoDejaEvento_YUnCambioDejaAntesYDespues()
    {
        await SembrarCreditoPersonalAsync(tasa: 4m, gastos: 100m);

        await _pago.GuardarCreditoPersonalAsync(Generales(4m, 100m));
        Assert.Empty(await EventosAsync());

        await _pago.GuardarCreditoPersonalAsync(Generales(6.5m, 1250m));

        var evento = Assert.Single(await EventosAsync());
        Assert.Equal(ConfiguracionPagoService.AccionAuditoriaRecargoGeneral, evento.Accion);
        Assert.Equal("Cambió el recargo general y los gastos del crédito personal: Recargo general: 4 % → 6,5 %; " +
                     "Gastos administrativos: $ 100,00 → $ 1.250,00.", evento.Detalle);
    }

    [Fact]
    public async Task RecargoGeneral_SinConfigurar_SeLeeAsi()
    {
        await SembrarCreditoPersonalAsync(tasa: null, gastos: 0m);

        await _pago.GuardarCreditoPersonalAsync(Generales(0m, 0m));

        Assert.Equal("Cambió el recargo general y los gastos del crédito personal: Recargo general: sin configurar → 0 %.",
            Assert.Single(await EventosAsync()).Detalle);
    }

    [Fact]
    public async Task Perfil_GuardarIgual_NoDejaEvento_UnCambioYUnAltaDejanCadaUnoElSuyo()
    {
        var perfil = await SembrarAsync(new PerfilCredito { Nombre = "Comerciante", TasaMensual = 3m, GastosAdministrativos = 0m, MinCuotas = 1, MaxCuotas = 12 });
        PerfilCreditoViewModel Igual() => new() { Id = perfil.Id, Nombre = "Comerciante", TasaMensual = 3m, MinCuotas = 1, MaxCuotas = 12, Activo = true };

        await _pago.GuardarCreditoPersonalAsync(new CreditoPersonalConfigViewModel { Perfiles = [Igual()] });
        Assert.Empty(await EventosAsync());

        var cambiado = Igual();
        cambiado.MaxCuotas = 18;
        cambiado.Activo = false;
        await _pago.GuardarCreditoPersonalAsync(new CreditoPersonalConfigViewModel
        {
            Perfiles = [cambiado, new PerfilCreditoViewModel { Nombre = "Jubilado", TasaMensual = 2m, MinCuotas = 1, MaxCuotas = 6 }]
        });

        var eventos = await EventosAsync();
        Assert.Collection(eventos,
            e =>
            {
                Assert.Equal($"PerfilCredito:{perfil.Id}", e.Entidad);
                Assert.Equal("Cambió el perfil «Comerciante»: Hasta cuántas cuotas: 12 → 18; Se puede elegir en los clientes: sí → no.", e.Detalle);
            },
            e => Assert.StartsWith("Agregó el perfil «Jubilado»: Desde cuántas cuotas: 1; Hasta cuántas cuotas: 6;", e.Detalle));
        Assert.All(eventos, e => Assert.Equal(ConfiguracionPagoService.AccionAuditoriaPerfil, e.Accion));
    }

    [Fact]
    public async Task Planes_GuardarIgual_NoDejaEvento_YUnCambioDejaAntesYDespues()
    {
        var plan = await SembrarAsync(new ConfiguracionCreditoPersonalCuota { CantidadCuotas = 6, TasaMensual = null, Activo = true, Orden = 1 });
        CuotaCreditoPersonalViewModel Igual() => new() { Id = plan.Id, CantidadCuotas = 6, TasaMensual = null, Activo = true, Orden = 1 };

        Assert.True((await _pago.GuardarCuotasCreditoPersonalAsync([Igual()], "ana")).Ok);
        Assert.Empty(await EventosAsync());

        var cambiado = Igual();
        cambiado.TasaMensual = 12m;
        cambiado.Activo = false;
        Assert.True((await _pago.GuardarCuotasCreditoPersonalAsync([cambiado, new CuotaCreditoPersonalViewModel { CantidadCuotas = 9, TasaMensual = 15m, Activo = true }], "ana")).Ok);

        var eventos = await EventosAsync();
        Assert.Collection(eventos,
            e =>
            {
                Assert.Equal($"ConfiguracionCreditoPersonalCuota:{plan.Id}", e.Entidad);
                Assert.Equal("Cambió el plan de 6 cuotas: Recargo: el general → 12 %; Se ofrece: sí → no.", e.Detalle);
            },
            e => Assert.Equal("Agregó el plan de 9 cuotas: Recargo: 15 %; Se ofrece: sí.", e.Detalle));
        Assert.All(eventos, e => Assert.Equal(ConfiguracionPagoService.AccionAuditoriaPlanCreditoPersonal, e.Accion));
    }

    [Fact]
    public async Task CuotasSinRecargo_GuardarIgual_NoDejaEvento_YUnCambioDejaAntesYDespues()
    {
        var plan = await SembrarAsync(new ConfiguracionCreditoPersonalCuota { CantidadCuotas = 6, TasaMensual = 10m, Activo = true });

        Assert.True((await _pago.GuardarCuotasSinRecargoCreditoPersonalAsync(plan.Id, [], "ana")).Ok);
        Assert.Empty(await EventosAsync());

        Assert.True((await _pago.GuardarCuotasSinRecargoCreditoPersonalAsync(plan.Id, [2, 1], "ana")).Ok);
        Assert.True((await _pago.GuardarCuotasSinRecargoCreditoPersonalAsync(plan.Id, [1, 2], "ana")).Ok);

        var evento = Assert.Single(await EventosAsync());
        Assert.Equal(ConfiguracionPagoService.AccionAuditoriaCuotasSinRecargo, evento.Accion);
        Assert.Equal("Cambió las cuotas sin recargo del plan de 6 cuotas: ninguna → 1, 2.", evento.Detalle);
    }

    [Fact]
    public async Task MontosPorPuntaje_GuardarIgual_NoDejaEvento_YUnCambioDejaElRenglon()
    {
        MontoPorPuntajeCreditoViewModel Fila(decimal monto, bool analisis = false) =>
            new() { Puntaje = 3, MontoMaximoFinanciable = monto, RequiereAnalisis = analisis, Activo = true, Orden = 3 };
        // La base puede nacer con el puntaje 3 cargado: primero se deja en un valor conocido.
        Assert.True((await _pago.GuardarMontosPorPuntajeAsync([Fila(1000m)], "ana")).Ok);
        await _context.SeguridadEventosAuditoria.ExecuteDeleteAsync();

        Assert.True((await _pago.GuardarMontosPorPuntajeAsync([Fila(1000m)], "ana")).Ok);
        Assert.Empty(await EventosAsync());

        Assert.True((await _pago.GuardarMontosPorPuntajeAsync([Fila(2500m, analisis: true)], "ana")).Ok);

        var evento = Assert.Single(await EventosAsync());
        Assert.Equal(ConfiguracionPagoService.AccionAuditoriaMontosPorPuntaje, evento.Accion);
        Assert.Equal("Cambió los montos por puntaje: Puntaje 3 (Monto máximo financiable: $ 1.000,00 → $ 2.500,00; Requiere análisis: no → sí).",
            evento.Detalle);
    }

    // ── Semáforo, límites por puntaje ──

    private ClienteAptitudService Aptitud() =>
        new(_context, NullLogger<ClienteAptitudService>.Instance, creditoDisponibleService: null!, garanteService: null!, auditoria: _auditoria);

    [Fact]
    public async Task Semaforo_GuardarIgual_NoDejaEvento_YUnCambioDejaAntesYDespues()
    {
        var aptitud = Aptitud();
        var actual = await aptitud.GetSemaforoFinancieroAsync();

        await aptitud.UpdateSemaforoFinancieroAsync(new SemaforoFinancieroViewModel { RatioVerdeMax = actual.RatioVerdeMax, RatioAmarilloMax = actual.RatioAmarilloMax });
        Assert.Empty(await EventosAsync());

        await aptitud.UpdateSemaforoFinancieroAsync(new SemaforoFinancieroViewModel { RatioVerdeMax = 0.1m, RatioAmarilloMax = actual.RatioAmarilloMax });

        var evento = Assert.Single(await EventosAsync());
        Assert.Equal(ClienteAptitudService.AccionAuditoriaSemaforo, evento.Accion);
        Assert.Equal("Configuración", RotulosAuditoria.Modulo(evento.Modulo));
        Assert.Equal($"Cambió los colores de la cuota al simular: Verde si la cuota es hasta el: {actual.RatioVerdeMax * 100m:0.##} % → 10 %.",
            evento.Detalle);
    }

    private static List<(int Puntaje, decimal LimiteMonto, bool Activo)> Limites(decimal tres) =>
        [(0, 0m, true), (1, 100m, true), (2, 200m, true), (3, tres, true), (4, 5000m, true), (5, 6000m, true)];

    [Fact]
    public async Task LimitesPorPuntaje_GuardarIgual_NoDejaEvento_YUnCambioDejaElRenglon()
    {
        var servicio = new CreditoDisponibleService(_context, NullLogger<CreditoDisponibleService>.Instance, auditoria: _auditoria);
        // La base nace con límites cargados: primero se dejan en valores conocidos.
        Assert.True((await servicio.GuardarLimitesPorPuntajeAsync(Limites(300m), "ana")).Ok);
        var antes = (await EventosAsync()).Count;

        Assert.True((await servicio.GuardarLimitesPorPuntajeAsync(Limites(300m), "ana")).Ok);
        Assert.Equal(antes, (await EventosAsync()).Count);

        Assert.True((await servicio.GuardarLimitesPorPuntajeAsync(Limites(450m), "ana")).Ok);

        var eventos = await EventosAsync();
        Assert.Equal(antes + 1, eventos.Count);
        var evento = eventos.Last();
        Assert.Equal(CreditoDisponibleService.AccionAuditoriaLimites, evento.Accion);
        Assert.Equal("Cambió los límites de crédito por puntaje: Puntaje 3 (Límite: $ 300,00 → $ 450,00).", evento.Detalle);
    }

    // ── Servicios, rentabilidad, prefijos, aviso de datos y mora ──

    [Fact]
    public async Task PreciosDeServicios_GuardarIgual_NoDejaEvento_YUnCambioDejaAntesYDespues()
    {
        var servicio = new ServicioVentaPrecioService(_context, _auditoria);
        await servicio.GuardarAsync([new ServicioVentaPrecioComando(TipoServicioVenta.EnvioCiudad, 0m, true)]);
        Assert.Empty(await EventosAsync());

        await servicio.GuardarAsync([new ServicioVentaPrecioComando(TipoServicioVenta.EnvioCiudad, 1500m, true, 900m)]);
        await servicio.GuardarAsync([new ServicioVentaPrecioComando(TipoServicioVenta.EnvioCiudad, 1500m, false, 900m)]);

        var eventos = await EventosAsync();
        Assert.Collection(eventos,
            e => Assert.Equal("Cambió los precios de los servicios: Envío Ciudad (Precio al cliente: $ 0,00 → $ 1.500,00; Costo: $ 0,00 → $ 900,00).", e.Detalle),
            e => Assert.Equal("Cambió los precios de los servicios: Envío Ciudad (Se ofrece: sí → no).", e.Detalle));
        Assert.All(eventos, e => Assert.Equal(ServicioVentaPrecioService.AccionAuditoria, e.Accion));
    }

    [Fact]
    public async Task Rentabilidad_GuardarIgual_NoDejaEvento_YUnCambioDejaAntesYDespues()
    {
        var servicio = new ConfiguracionRentabilidadService(_context, _auditoria);
        var porDefecto = new ConfiguracionRentabilidad();

        await servicio.SaveConfiguracionAsync(porDefecto.MargenBajoMax, porDefecto.MargenAltoMin);
        Assert.Empty(await EventosAsync());

        await servicio.SaveConfiguracionAsync(15m, porDefecto.MargenAltoMin);

        var evento = Assert.Single(await EventosAsync());
        Assert.Equal(ConfiguracionRentabilidadService.AccionAuditoria, evento.Accion);
        Assert.Equal($"Cambió los márgenes de rentabilidad: Margen bajo: menos de: {porDefecto.MargenBajoMax:0.##} % → 15 %.", evento.Detalle);
    }

    [Fact]
    public async Task Prefijos_GuardarIgual_NoDejaEvento_YUnCambioDejaAntesYDespues()
    {
        var servicio = new PrefijoNumeracionService(_context, _auditoria);
        await servicio.GuardarAsync([new PrefijoNumeracionComando(TipoPrefijoNumeracion.Venta, "VTA")]);
        Assert.Empty(await EventosAsync());

        await servicio.GuardarAsync([new PrefijoNumeracionComando(TipoPrefijoNumeracion.Venta, "vt")]);
        await servicio.GuardarAsync([new PrefijoNumeracionComando(TipoPrefijoNumeracion.Venta, "VT")]);

        var evento = Assert.Single(await EventosAsync());
        Assert.Equal(PrefijoNumeracionService.AccionAuditoria, evento.Accion);
        Assert.Equal("Cambió los prefijos de numeración: Venta: «VTA» → «VT».", evento.Detalle);
    }

    [Fact]
    public async Task AvisoDeDatosDelCliente_GuardarIgual_NoDejaEvento_YUnCambioDejaAntesYDespues()
    {
        var servicio = new ConfiguracionActualizacionDatosClienteService(_context, _auditoria);
        var porDefecto = ConfiguracionActualizacionDatosCliente.CrearDefault();

        await servicio.SaveConfiguracionAsync(porDefecto.Activa, porDefecto.DiasRevision);
        Assert.Empty(await EventosAsync());

        await servicio.SaveConfiguracionAsync(activa: true, diasRevision: 90);

        var evento = Assert.Single(await EventosAsync());
        Assert.Equal(ConfiguracionActualizacionDatosClienteService.AccionAuditoria, evento.Accion);
        Assert.Equal("Cambió el aviso de datos desactualizados: Avisar cuando los datos de un cliente llevan mucho tiempo sin revisarse: no → sí; " +
                     $"Avisar cada (días): {porDefecto.DiasRevision} → 90.", evento.Detalle);
    }

    [Fact]
    public async Task Mora_GuardarIgual_NoDejaEvento_YUnCambioDejaAntesYDespues()
    {
        var config = await SembrarAsync(new ConfiguracionMora { DiasGracia = 5, ProcesoAutomaticoActivo = true, HoraEjecucionDiaria = new TimeSpan(8, 0, 0) });
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        var mora = new MoraService(_context, mapper, NullLogger<MoraService>.Instance,
            creditoService: null!, clienteScoringService: null!, RelojComercial.Sistema, _auditoria);
        string[] enviados = ["Id", "RowVersion", nameof(ConfiguracionMoraExpandidaViewModel.DiasGracia), nameof(ConfiguracionMoraExpandidaViewModel.HoraEjecucionDiaria)];

        var guardada = await _context.ConfiguracionesMora.AsNoTracking().SingleAsync(c => c.Id == config.Id);
        await mora.UpdateConfiguracionExpandidaAsync(new ConfiguracionMoraExpandidaViewModel
        {
            Id = config.Id, RowVersion = guardada.RowVersion, DiasGracia = 5, HoraEjecucionDiaria = new TimeSpan(8, 0, 0)
        }, enviados);
        Assert.Empty(await EventosAsync());

        guardada = await _context.ConfiguracionesMora.AsNoTracking().SingleAsync(c => c.Id == config.Id);
        await mora.UpdateConfiguracionExpandidaAsync(new ConfiguracionMoraExpandidaViewModel
        {
            Id = config.Id, RowVersion = guardada.RowVersion, DiasGracia = 3, HoraEjecucionDiaria = new TimeSpan(9, 30, 0)
        }, enviados);

        var evento = Assert.Single(await EventosAsync());
        Assert.Equal(MoraService.AccionAuditoriaConfiguracion, evento.Accion);
        Assert.Equal("Cobranza y mora", RotulosAuditoria.Modulo(evento.Modulo));
        Assert.Equal($"ConfiguracionMora:{config.Id}", evento.Entidad);
        Assert.Equal("Cambió la configuración de mora: Contar una cuota en mora después de (días de vencida): 5 → 3; A las: 08:00 → 09:30.", evento.Detalle);
    }

    // ── El guardado de Crédito personal es todo o nada: si se revierte, sus eventos tampoco quedan ──

    [Fact]
    public async Task CreditoPersonal_SiUnPasoSeRechaza_NoQuedaNingunEvento_YSiTodoSeGuardaQuedaUnoPorPaso()
    {
        await SembrarCreditoPersonalAsync(tasa: 4m, gastos: 100m);
        var plan = await SembrarAsync(new ConfiguracionCreditoPersonalCuota { CantidadCuotas = 6, TasaMensual = 10m, Activo = true });
        var aptitud = Aptitud();
        var guardado = new CreditoPersonalConfiguracionGuardado(_context, _pago, aptitud,
            new CreditoDisponibleService(_context, NullLogger<CreditoDisponibleService>.Instance, auditoria: _auditoria));
        var semaforo = await aptitud.GetSemaforoFinancieroAsync();
        _context.ChangeTracker.Clear();

        CreditoPersonalConfigViewModel Pantalla(int cuotasDelPlan) => new()
        {
            DefaultsGlobales = new DefaultsGlobalesViewModel { TasaMensual = 6m, GastosAdministrativos = 100m, MinCuotas = 1, MaxCuotas = 24 },
            CuotasCreditoPersonal = [new CuotaCreditoPersonalViewModel { Id = plan.Id, CantidadCuotas = cuotasDelPlan, TasaMensual = 10m, Activo = true }],
            SemaforoFinanciero = new SemaforoFinancieroViewModel { RatioVerdeMax = semaforo.RatioVerdeMax + 0.01m, RatioAmarilloMax = semaforo.RatioAmarilloMax + 0.01m },
        };

        // El recargo general se guarda primero y los planes después: 0 cuotas se rechaza y se revierte todo.
        var rechazo = await guardado.GuardarAsync(Pantalla(cuotasDelPlan: 0), "ana");
        Assert.NotNull(rechazo);
        Assert.Empty(await EventosAsync());
        Assert.Equal(4m, (await _context.ConfiguracionesPago.AsNoTracking().SingleAsync(c => c.TipoPago == TipoPago.CreditoPersonal)).TasaInteresMensualCreditoPersonal);

        Assert.Null(await guardado.GuardarAsync(Pantalla(cuotasDelPlan: 6), "ana"));

        var acciones = (await EventosAsync()).Select(e => e.Accion).ToList();
        Assert.Equal([ConfiguracionPagoService.AccionAuditoriaRecargoGeneral, ClienteAptitudService.AccionAuditoriaSemaforo], acciones);
        Assert.True(await _auditoria.RegistroEventoDelModuloAsync("Configuración"));
    }
}
