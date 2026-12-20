using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Infrastructure;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>Historial, actualización, política manual y configuración de cotizaciones sobre SQLite en memoria.</summary>
public sealed class DolarCotizacionServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _opciones;
    private readonly AppDbContext _context;
    private readonly RelojFijo _tiempo = new(new DateTime(2026, 11, 27, 19, 0, 0, DateTimeKind.Utc));
    private readonly ProveedorFalso _dolarApi = new(FuenteCotizacionDolar.DolarApi);
    private readonly ProveedorFalso _bluelytics = new(FuenteCotizacionDolar.Bluelytics);
    private readonly NotificacionesEspia _notificaciones = new();
    private readonly DolarActualizacionCandado _candado = new();
    private readonly DolarCotizacionService _servicio;

    public DolarCotizacionServiceTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _opciones = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new SqliteRowVersionRotationInterceptor())
            .Options;
        _context = new AppDbContext(_opciones);
        _context.Database.EnsureCreated();
        _servicio = Crear(_context);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private DolarCotizacionService Crear(AppDbContext context) => new(
        context, new IProveedorDolar[] { _dolarApi, _bluelytics }, new RelojComercial(_tiempo),
        new AuditoriaEnContexto(context), _notificaciones, _candado, NullLogger<DolarCotizacionService>.Instance);

    private DateTime Ahora => _tiempo.Ahora;

    private void Publicar(decimal compra, decimal venta, DateTime? fecha = null, decimal blue = 1675m)
    {
        var dato = fecha ?? Ahora.AddMinutes(-5);
        _dolarApi.Respuesta = () =>
        [
            new LecturaDolar(TipoDolar.Oficial, compra, venta, dato),
            new LecturaDolar(TipoDolar.Blue, blue, blue + 20m, dato)
        ];
    }

    private async Task<ResultadoOperacionDolar> ActualizarAsync()
    {
        _tiempo.Avanzar(TimeSpan.FromMinutes(2));
        return await _servicio.ActualizarAsync(DisparadorActualizacionDolar.Usuario, "tester");
    }

    private Task<ResultadoOperacionDolar> CargarManualAsync(decimal compra, DateTime? hasta = null, bool confirma = false) =>
        _servicio.CargarManualAsync(new CargaManualDolar(compra, null, hasta, "Valor publicado por el banco", confirma), "tester");

    [Fact]
    public async Task EstadoInicial_ModoPesosSinAutomaticaNiCotizacion()
    {
        var estado = await _servicio.ObtenerEstadoAsync();

        Assert.Equal(ModoMonetario.Pesos, estado.Configuracion.Modo);
        Assert.False(estado.Configuracion.ActualizacionAutomatica);
        Assert.Equal(180, estado.Configuracion.FrecuenciaMinutos);
        Assert.Equal(EstadoCotizacionDolar.SinCotizacion, estado.Efectiva.Estado);
        Assert.Equal(0, _dolarApi.Consultas);
    }

    [Fact]
    public async Task Actualizar_RegistraOficialYBlue_YElBlueNuncaEsLaEfectiva()
    {
        Publicar(1575m, 1625m, blue: 1900m);

        var resultado = await ActualizarAsync();

        Assert.True(resultado.Exitoso, resultado.Mensaje);
        var estado = await _servicio.ObtenerEstadoAsync();
        Assert.Equal(1575m, estado.Efectiva.Cotizacion!.Compra);
        Assert.Equal(TipoDolar.Oficial, estado.Efectiva.Cotizacion.Tipo);
        Assert.Equal(1900m, estado.Blue!.Compra);
        Assert.Equal(2, await _context.CotizacionesDolar.CountAsync());
    }

    [Fact]
    public async Task Actualizar_MismoDato_NoDuplicaHistorialYRegistraVerificacion()
    {
        var dato = Ahora.AddMinutes(-5);
        Publicar(1575m, 1625m, dato);
        await ActualizarAsync();
        _tiempo.Avanzar(TimeSpan.FromHours(3));

        var resultado = await ActualizarAsync();

        Assert.True(resultado.Exitoso);
        Assert.Equal(2, await _context.CotizacionesDolar.CountAsync());
        var oficial = (await _servicio.ObtenerEstadoAsync()).Oficial!;
        Assert.Equal(Ahora, oficial.UltimaVerificacionUtc);
        Assert.Equal(ResultadoActualizacionDolar.SinCambios,
            (await _servicio.ObtenerIntentosAsync(1)).Single().Resultado);
    }

    [Fact]
    public async Task Actualizar_AumentoYBajaDentroDelLimite_SeAplicanSinAcumular()
    {
        Publicar(1000m, 1050m);
        await ActualizarAsync();
        Publicar(1100m, 1150m);
        await ActualizarAsync();
        Assert.Equal(1100m, (await _servicio.ObtenerEstadoAsync()).Efectiva.Cotizacion!.Compra);

        Publicar(990m, 1040m);
        await ActualizarAsync();

        Assert.Equal(990m, (await _servicio.ObtenerEstadoAsync()).Efectiva.Cotizacion!.Compra);
        Assert.Equal(3, await _context.CotizacionesDolar.CountAsync(c => c.Tipo == TipoDolar.Oficial));
    }

    [Fact]
    public async Task Actualizar_ProveedorCaido_ConservaUltimaValidaYNotificaSoloElCambioDeEstado()
    {
        Publicar(1575m, 1625m);
        await ActualizarAsync();
        _dolarApi.Respuesta = () => throw new ProveedorDolarException("No se pudo conectar con el proveedor.", true);

        var primera = await ActualizarAsync();
        var segunda = await ActualizarAsync();

        Assert.False(primera.Exitoso);
        Assert.False(segunda.Exitoso);
        var estado = await _servicio.ObtenerEstadoAsync();
        Assert.Equal(1575m, estado.Efectiva.Cotizacion!.Compra);
        Assert.True(estado.UltimoIntentoFallido);
        Assert.Equal(2, _notificaciones.PorRol.Count); // SuperAdmin y Administrador, una sola vez
        Assert.Equal(0, _bluelytics.Consultas); // nunca cambia de fuente por su cuenta
    }

    [Theory]
    [InlineData(0, 1625)]
    [InlineData(-1, 1625)]
    [InlineData(1625, 1575)]
    public async Task Actualizar_CotizacionInvalida_NoSeGuarda(int compra, int venta)
    {
        Publicar(1575m, 1625m);
        await ActualizarAsync();
        Publicar(compra, venta);

        var resultado = await ActualizarAsync();

        Assert.False(resultado.Exitoso);
        Assert.Equal(1575m, (await _servicio.ObtenerEstadoAsync()).Efectiva.Cotizacion!.Compra);
    }

    [Fact]
    public async Task Actualizar_DatoMasViejoQueElRegistrado_SeDescarta()
    {
        Publicar(1575m, 1625m, Ahora.AddHours(-1));
        await ActualizarAsync();
        Publicar(1500m, 1550m, Ahora.AddHours(-30));

        var resultado = await ActualizarAsync();

        Assert.False(resultado.Exitoso);
        Assert.Equal(1575m, (await _servicio.ObtenerEstadoAsync()).Efectiva.Cotizacion!.Compra);
    }

    [Fact]
    public async Task VariacionAnomala_QuedaRetenidaHastaConfirmarla()
    {
        Publicar(1000m, 1050m);
        await ActualizarAsync();
        Publicar(1500m, 1550m);

        var resultado = await ActualizarAsync();

        Assert.False(resultado.Exitoso);
        var estado = await _servicio.ObtenerEstadoAsync();
        Assert.Equal(1000m, estado.Efectiva.Cotizacion!.Compra);
        var rechazo = Assert.IsType<DolarActualizacionIntento>(estado.RechazoConfirmable);
        Assert.Equal(50m, rechazo.VariacionPorcentaje);

        var confirmacion = await _servicio.ConfirmarRechazadaAsync(rechazo.Id, "supervisor");

        Assert.True(confirmacion.Exitoso, confirmacion.Mensaje);
        var despues = await _servicio.ObtenerEstadoAsync();
        Assert.Equal(1500m, despues.Efectiva.Cotizacion!.Compra);
        Assert.False(despues.UltimoIntentoFallido);
        Assert.False((await _servicio.ConfirmarRechazadaAsync(rechazo.Id, "supervisor")).Exitoso);
        Assert.Contains(await _context.SeguridadEventosAuditoria.ToListAsync(), e => e.Accion == "ConfirmarVariacionDolar");
    }

    [Fact]
    public async Task VariacionAnomala_NoSePuedeConfirmarSiYaHuboOtraConsultaOPasaron24Horas()
    {
        Publicar(1000m, 1050m);
        await ActualizarAsync();
        Publicar(1500m, 1550m);
        await ActualizarAsync();
        var viejo = (await _servicio.ObtenerEstadoAsync()).RechazoConfirmable!.Id;
        await ActualizarAsync();
        Assert.False((await _servicio.ConfirmarRechazadaAsync(viejo, "supervisor")).Exitoso);

        var vigente = (await _servicio.ObtenerEstadoAsync()).RechazoConfirmable!.Id;
        _tiempo.Avanzar(TimeSpan.FromHours(25));
        Assert.False((await _servicio.ConfirmarRechazadaAsync(vigente, "supervisor")).Exitoso);
    }

    [Fact]
    public async Task Manual_TienePrioridadSobreAutomaticaPosterior_HastaVencer()
    {
        Publicar(1575m, 1625m);
        await ActualizarAsync();
        var manual = await CargarManualAsync(1600m, Ahora.AddHours(24));
        Assert.True(manual.Exitoso, manual.Mensaje);

        Publicar(1580m, 1630m);
        await ActualizarAsync();

        var durante = await _servicio.ObtenerEstadoAsync();
        Assert.Equal(1600m, durante.Efectiva.Cotizacion!.Compra);
        Assert.True(durante.Efectiva.EsManual);
        Assert.Equal(1580m, durante.Oficial!.Compra); // la automática se registra, no pisa

        _tiempo.Avanzar(TimeSpan.FromHours(25));
        var despues = await _servicio.ObtenerEstadoAsync();
        Assert.Equal(1580m, despues.Efectiva.Cotizacion!.Compra);
        Assert.False(despues.Efectiva.EsManual);
    }

    [Fact]
    public async Task Manual_SinFecha_SeQuitaExplicitamente_YUnaNuevaReemplazaALaAnterior()
    {
        await CargarManualAsync(1600m);
        await CargarManualAsync(1610m);

        Assert.Equal(1, await _context.CotizacionesDolar.CountAsync(c => c.ManualFinalizadaUtc == null));
        var vigente = (await _servicio.ObtenerEstadoAsync()).Efectiva.Cotizacion!;
        Assert.Equal(1610m, vigente.Compra);

        var quitar = await _servicio.FinalizarManualAsync(vigente.Id, "tester");

        Assert.True(quitar.Exitoso, quitar.Mensaje);
        Assert.False((await _servicio.FinalizarManualAsync(vigente.Id, "tester")).Exitoso);
        Assert.Equal(2, await _context.CotizacionesDolar.CountAsync()); // el historial no se borra
    }

    [Fact]
    public async Task Manual_ValorMuyDistinto_ExigeConfirmacionExplicita()
    {
        Publicar(1575m, 1625m);
        await ActualizarAsync();

        var errorDeTipeo = await CargarManualAsync(15750m);

        Assert.False(errorDeTipeo.Exitoso);
        Assert.True(errorDeTipeo.RequiereConfirmarVariacion);
        Assert.Equal(1575m, (await _servicio.ObtenerEstadoAsync()).Efectiva.Cotizacion!.Compra);
        Assert.True((await CargarManualAsync(15750m, confirma: true)).Exitoso);
    }

    [Fact]
    public async Task Manual_ValidaRangoMotivoVigenciaYVendedor()
    {
        Assert.False((await CargarManualAsync(0m)).Exitoso);
        Assert.False((await CargarManualAsync(1600m, Ahora.AddMinutes(-1))).Exitoso);
        Assert.False((await _servicio.CargarManualAsync(new CargaManualDolar(1600m, 1500m, null, "motivo válido", false), "t")).Exitoso);
        Assert.False((await _servicio.CargarManualAsync(new CargaManualDolar(1600m, null, null, "  ", false), "t")).Exitoso);
        Assert.Equal(0, await _context.CotizacionesDolar.CountAsync());
        Assert.Equal(0, await _context.SeguridadEventosAuditoria.CountAsync());
    }

    [Fact]
    public async Task Manual_CargasSimultaneas_SeSerializan_YLaSegundaValidaContraLaPrimera()
    {
        Publicar(1000m, 1050m);
        await ActualizarAsync();
        await using var contextoA = new AppDbContext(_opciones);
        await using var contextoB = new AppDbContext(_opciones);
        await _candado.EsperarCargaManualAsync(CancellationToken.None);

        // Cada una está dentro del 15 % respecto de 1000, pero entre sí difieren mucho más.
        var cargas = new[] { Cargar(contextoA, 1140m), Cargar(contextoB, 860m) };
        Assert.All(cargas, c => Assert.False(c.IsCompleted));
        _candado.LiberarCargaManual();
        var resultados = await Task.WhenAll(cargas);

        Assert.Single(resultados, r => r.Exitoso);
        Assert.Single(resultados, r => !r.Exitoso && r.Mensaje.Contains("varía"));
        Assert.Equal(1, await _context.CotizacionesDolar.CountAsync(
            c => c.Origen == OrigenCotizacionDolar.Manual && c.ManualFinalizadaUtc == null));

        Task<ResultadoOperacionDolar> Cargar(AppDbContext contexto, decimal compra) => Crear(contexto).CargarManualAsync(
            new CargaManualDolar(compra, null, null, "Carga simultánea", false), "tester");
    }

    [Fact]
    public async Task Manual_LaBaseNoAdmiteDosCargasAbiertas()
    {
        Assert.True((await CargarManualAsync(1600m)).Exitoso);

        _context.CotizacionesDolar.Add(new DolarCotizacion
        {
            Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.Manual, Origen = OrigenCotizacionDolar.Manual,
            Compra = 1610m, FechaDatoUtc = Ahora, RegistradaUtc = Ahora, UltimaVerificacionUtc = Ahora
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => _context.SaveChangesAsync());
    }

    [Fact]
    public async Task VariacionAnomala_DespuesDeConfirmarUna_LaSiguienteVuelveANotificar()
    {
        Publicar(1000m, 1050m);
        await ActualizarAsync();
        Publicar(1500m, 1550m);
        await ActualizarAsync();
        var rechazo = (await _servicio.ObtenerEstadoAsync()).RechazoConfirmable!;
        Assert.True((await _servicio.ConfirmarRechazadaAsync(rechazo.Id, "supervisor")).Exitoso);
        _context.ChangeTracker.Clear();
        Publicar(2300m, 2400m);

        await ActualizarAsync();

        Assert.Equal(4, _notificaciones.PorRol.Count); // dos roles por cada una de las dos anomalías
    }

    [Fact]
    public async Task Programada_NoConsultaSiEstaDesactivada()
    {
        Publicar(1575m, 1625m);

        Assert.Null(await _servicio.ActualizarSiCorrespondeAsync());
        Assert.Equal(0, _dolarApi.Consultas);
    }

    [Fact]
    public async Task Programada_RespetaFrecuencia_YReintentaAntesTrasError()
    {
        await ActivarAutomaticaAsync(FuenteCotizacionDolar.DolarApi);
        Publicar(1575m, 1625m);
        Assert.NotNull(await _servicio.ActualizarSiCorrespondeAsync());

        _tiempo.Avanzar(TimeSpan.FromMinutes(179));
        Assert.Null(await _servicio.ActualizarSiCorrespondeAsync());
        _tiempo.Avanzar(TimeSpan.FromMinutes(1));
        _dolarApi.Respuesta = () => throw new ProveedorDolarException("caído", true);
        Assert.False((await _servicio.ActualizarSiCorrespondeAsync())!.Exitoso);

        _tiempo.Avanzar(TimeSpan.FromMinutes(29));
        Assert.Null(await _servicio.ActualizarSiCorrespondeAsync());
        _tiempo.Avanzar(TimeSpan.FromMinutes(1));
        Assert.NotNull(await _servicio.ActualizarSiCorrespondeAsync());
        Assert.Equal(3, _dolarApi.Consultas);
    }

    [Fact]
    public async Task CambiarDeFuente_UsaSoloLaConfigurada()
    {
        Publicar(1575m, 1625m);
        await ActualizarAsync();
        await ActivarAutomaticaAsync(FuenteCotizacionDolar.Bluelytics);
        _bluelytics.Respuesta = () => [new LecturaDolar(TipoDolar.Oficial, 1570m, 1620m, Ahora)];

        Assert.Equal(EstadoCotizacionDolar.SinCotizacion, (await _servicio.ObtenerEstadoAsync()).Efectiva.Estado);
        Assert.NotNull(await _servicio.ActualizarSiCorrespondeAsync());

        var estado = await _servicio.ObtenerEstadoAsync();
        Assert.Equal(1570m, estado.Efectiva.Cotizacion!.Compra);
        Assert.Equal(FuenteCotizacionDolar.Bluelytics, estado.Efectiva.Cotizacion.Fuente);
    }

    [Fact]
    public async Task Actualizar_EjecucionSimultanea_SeRechazaSinConsultar()
    {
        Publicar(1575m, 1625m);
        Assert.True(_candado.IntentarTomar());
        try
        {
            var resultado = await ActualizarAsync();

            Assert.False(resultado.Exitoso);
            Assert.Equal(0, _dolarApi.Consultas);
        }
        finally
        {
            _candado.Liberar();
        }

        Assert.True((await ActualizarAsync()).Exitoso);
    }

    [Fact]
    public async Task Actualizar_PedidaPorUsuario_TieneEsperaMinima()
    {
        Publicar(1575m, 1625m);
        await ActualizarAsync();

        var inmediata = await _servicio.ActualizarAsync(DisparadorActualizacionDolar.Usuario, "tester");

        Assert.False(inmediata.Exitoso);
        Assert.Equal(1, _dolarApi.Consultas);
    }

    [Fact]
    public async Task Configuracion_ValidaLimites_AuditaYDetectaConcurrencia()
    {
        var version = (await _servicio.ObtenerEstadoAsync()).Configuracion.RowVersion;
        Assert.False((await Guardar(30, version)).Exitoso);

        Assert.True((await Guardar(360, version)).Exitoso);
        var conVersionVieja = await Guardar(720, version);

        Assert.False(conVersionVieja.Exitoso);
        await using var otro = new AppDbContext(_opciones);
        Assert.Equal(360, (await otro.ConfiguracionesMoneda.SingleAsync()).FrecuenciaMinutos);
        var evento = Assert.Single(await otro.SeguridadEventosAuditoria.ToListAsync());
        Assert.Contains("cada 180 min", evento.Detalle);
        Assert.Contains("cada 360 min", evento.Detalle);
        Assert.Equal(ModoMonetario.Pesos, (await otro.ConfiguracionesMoneda.SingleAsync()).Modo);

        Task<ResultadoOperacionDolar> Guardar(int minutos, byte[] rowVersion) => Crear(new AppDbContext(_opciones))
            .GuardarConfiguracionAsync(new ConfiguracionMonedaCambios(
                false, FuenteCotizacionDolar.DolarApi, minutos, 96, 15m, rowVersion));
    }

    [Fact]
    public async Task Historial_PaginaYFiltraPorSerie()
    {
        for (var i = 0; i < 10; i++)
        {
            Publicar(1500m + i, 1550m + i);
            await ActualizarAsync();
        }

        var todas = await _servicio.ObtenerHistorialAsync(null, 99);
        var oficiales = await _servicio.ObtenerHistorialAsync(TipoDolar.Oficial, 1);

        Assert.Equal(20, todas.Total);
        Assert.Equal(2, todas.Pagina);
        Assert.Equal(10, oficiales.Total);
        Assert.Equal(1509m, oficiales.Cotizaciones[0].Compra);
    }

    /// <summary>
    /// El simulador de la ayuda de Moneda («¿Se retiene esta cotización?») responde lo mismo que la actualización real con la variación máxima
    /// por defecto (15 %): los ejemplos de la ayuda no pueden contradecir al servicio.
    /// </summary>
    [Theory]
    [InlineData(1000, 1200, true)]
    [InlineData(1000, 1150, false)]
    [InlineData(1000, 900, false)]
    [InlineData(1000, 1500, true)]
    public async Task SimuladorDeLaAyuda_CoincideConLaRetencionReal(int anterior, int nueva, bool retenida)
    {
        var maxima = (await _servicio.ObtenerEstadoAsync()).Configuracion.VariacionMaximaPorcentaje;
        Publicar(anterior, anterior + 50m);
        await ActualizarAsync();
        Publicar(nueva, nueva + 50m);

        var resultado = await ActualizarAsync();
        var simulacion = TheBuryProject.Helpers.Ayuda.AyudaMonedaSimulador.Variacion(anterior, nueva, maxima);

        Assert.Equal(retenida, simulacion.Retenida);
        Assert.Equal(retenida, (await _servicio.ObtenerEstadoAsync()).RechazoConfirmable is not null);
        Assert.Equal(!retenida, resultado.Exitoso);
    }

    private async Task ActivarAutomaticaAsync(FuenteCotizacionDolar fuente)
    {
        var configuracion = await _context.ConfiguracionesMoneda.SingleAsync();
        configuracion.ActualizacionAutomatica = true;
        configuracion.FuenteAutomatica = fuente;
        await _context.SaveChangesAsync();
    }

    private sealed class RelojFijo(DateTime inicio) : TimeProvider
    {
        public DateTime Ahora { get; private set; } = inicio;
        public void Avanzar(TimeSpan lapso) => Ahora += lapso;
        public override DateTimeOffset GetUtcNow() => new(Ahora, TimeSpan.Zero);
    }

    private sealed class ProveedorFalso(FuenteCotizacionDolar fuente) : IProveedorDolar
    {
        public FuenteCotizacionDolar Fuente => fuente;
        public int Consultas { get; private set; }
        public Func<IReadOnlyList<LecturaDolar>> Respuesta { get; set; } = () => [];

        public Task<IReadOnlyList<LecturaDolar>> ObtenerAsync(CancellationToken cancellationToken)
        {
            Consultas++;
            return Task.FromResult(Respuesta());
        }
    }

    private sealed class AuditoriaEnContexto(AppDbContext context) : ISeguridadAuditoriaService
    {
        public void AgregarEvento(string modulo, string accion, string entidad, string? detalle = null) =>
            context.SeguridadEventosAuditoria.Add(new SeguridadEventoAuditoria
            {
                Modulo = modulo, Accion = accion, Entidad = entidad, Detalle = detalle, UsuarioNombre = "tester"
            });

        public Task RegistrarEventoAsync(string modulo, string accion, string entidad, string? detalle = null) =>
            throw new NotSupportedException();

        public Task<AuditoriaQueryResult> ConsultarEventosAsync(string? usuario = null, string? modulo = null,
            string? accion = null, DateOnly? desde = null, DateOnly? hasta = null, int skip = 0, int? take = null) =>
            throw new NotSupportedException();
    }

    private sealed class NotificacionesEspia : INotificacionService
    {
        public List<string> PorRol { get; } = [];

        public Task CrearNotificacionParaRolAsync(string rol, TipoNotificacion tipo, string titulo, string mensaje,
            string? url = null, PrioridadNotificacion prioridad = PrioridadNotificacion.Media)
        {
            PorRol.Add(rol);
            return Task.CompletedTask;
        }

        public Task<Notificacion> CrearNotificacionAsync(CrearNotificacionViewModel model) => throw new NotSupportedException();
        public Task CrearNotificacionParaUsuarioAsync(string usuario, TipoNotificacion tipo, string titulo, string mensaje, string? url = null, PrioridadNotificacion prioridad = PrioridadNotificacion.Media) => throw new NotSupportedException();
        public Task<List<NotificacionViewModel>> ObtenerNotificacionesUsuarioAsync(string usuario, bool soloNoLeidas = false, int limite = 50) => throw new NotSupportedException();
        public Task<int> ObtenerCantidadNoLeidasAsync(string usuario) => throw new NotSupportedException();
        public Task<Notificacion?> ObtenerNotificacionPorIdAsync(int id) => throw new NotSupportedException();
        public Task MarcarComoLeidaAsync(int notificacionId, string usuario, byte[]? rowVersion = null) => throw new NotSupportedException();
        public Task MarcarTodasComoLeidasAsync(string usuario) => throw new NotSupportedException();
        public Task EliminarNotificacionAsync(int id, string usuario, byte[]? rowVersion = null) => throw new NotSupportedException();
        public Task LimpiarNotificacionesAntiguasAsync(int diasAntiguedad = 30) => throw new NotSupportedException();
        public Task<ListaNotificacionesViewModel> ObtenerResumenNotificacionesAsync(string usuario) => throw new NotSupportedException();
    }
}
