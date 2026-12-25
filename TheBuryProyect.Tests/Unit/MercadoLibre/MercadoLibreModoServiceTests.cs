using Microsoft.AspNetCore.Identity;
using System.Data.Common;
using System.Reflection;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Tests.Infrastructure;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit.MercadoLibre;

/// <summary>
/// Control del modo real de Mercado Libre (docs/mercadolibre-control-modo-real-diseno.md): regla de prerrequisitos, activación estricta
/// con reautenticación, vuelta a simulación tolerante, auditoría, guard de SaveChanges y concurrencia de Guardar (D11). Todo con datos
/// sintéticos sobre SQLite en memoria (con rotación de RowVersion, como SQL Server); el servicio no recibe cliente de la API.
/// </summary>
public sealed class MercadoLibreModoServiceTests : IAsyncLifetime
{
    private const string Clave = "Clave-QA-sintetica-1";
    private const long MeliUserId = 990000123;

    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly AppDbContext _context;
    private readonly TestDbContextFactory _factory;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly UsuarioFalso _usuario = new();
    private readonly NotificacionesEspia _notificaciones = new();
    private readonly FallaInyectada _falla = new();
    private readonly MercadoLibreConfiguracionService _configuracion;
    private readonly Dictionary<string, string?> _ajustes = new() { ["MercadoLibre:Webhook:Enabled"] = "true" };
    private MercadoLibreOptions _opciones = OpcionesCompletas();
    private int _cuentaId;

    public MercadoLibreModoServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new SqliteRowVersionRotationInterceptor(), _falla)
            .Options;
        using (var init = new AppDbContext(_options))
            init.Database.EnsureCreated();

        _context = new AppDbContext(_options);
        _factory = new TestDbContextFactory(_options);
        _configuracion = new MercadoLibreConfiguracionService(_factory, NullLogger<MercadoLibreConfiguracionService>.Instance);

        var identidad = new IdentityOptions();
        identidad.Lockout.MaxFailedAccessAttempts = 5;
        identidad.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        identidad.Lockout.AllowedForNewUsers = true;
        _userManager = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser>(_context), Options.Create(identidad), new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(), Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
    }

    public async Task InitializeAsync()
    {
        var usuario = new ApplicationUser { UserName = "admin.qa", Email = "admin.qa@qa.invalid", EmailConfirmed = true, Activo = true };
        Assert.True((await _userManager.CreateAsync(usuario, Clave)).Succeeded);
        _usuario.Id = usuario.Id;

        await using var ctx = _factory.CreateDbContext();
        var cuenta = new MercadoLibreAccount
        {
            MeliUserId = MeliUserId, Nickname = "TIENDA_QA", SiteId = "MLA",
            AccessTokenEncrypted = "token-sintetico", RefreshTokenEncrypted = "refresh-sintetico",
            AccessTokenExpiresAtUtc = DateTime.UtcNow.AddHours(5), Activa = true,
            UltimaPruebaConexionUtc = DateTime.UtcNow.AddMinutes(-10), UltimaPruebaConexionOk = true
        };
        ctx.MercadoLibreAccounts.Add(cuenta);
        // Una notificación reciente de la cuenta: sin ella aparece A5.
        ctx.MercadoLibreWebhookEvents.Add(new MercadoLibreWebhookEvent
        {
            Topic = "orders_v2", Resource = "/orders/1", MeliUserId = MeliUserId, RawBody = "{}", RecibidoUtc = DateTime.UtcNow.AddDays(-1),
            Procesado = true
        });
        await ctx.SaveChangesAsync();
        _cuentaId = cuenta.Id;
        await _configuracion.GetAsync();   // nace en simulación y toma la única cuenta activa
    }

    public Task DisposeAsync()
    {
        _userManager.Dispose();
        _context.Dispose();
        _connection.Dispose();
        return Task.CompletedTask;
    }

    private MercadoLibreModoService Servicio(AppDbContext? contexto = null)
    {
        var ctx = contexto ?? _context;
        return new MercadoLibreModoService(
            ctx, _configuracion, _usuario, new SeguridadAuditoriaService(ctx, _usuario, NullLogger<SeguridadAuditoriaService>.Instance),
            _notificaciones, _userManager, Options.Create(_opciones),
            new ConfigurationBuilder().AddInMemoryCollection(_ajustes).Build(), NullLogger<MercadoLibreModoService>.Instance);
    }

    private static MercadoLibreOptions OpcionesCompletas() =>
        new() { ClientId = "cliente-qa", ClientSecret = "secreto-qa", RedirectUri = "https://qa.invalid/MercadoLibre/OAuthCallback" };

    private async Task<ActivarModoRealViewModel> SolicitudValidaAsync(string? contrasena = Clave)
    {
        var vista = await Servicio().ObtenerVistaPreviaAsync();
        return new ActivarModoRealViewModel
        {
            Motivo = "Habilitar el canal real (prueba sintética)",
            Confirmacion = "MODO REAL",
            Contrasena = contrasena,
            DeclaraRespaldo = true, DeclaraAutorizacion = true, DeclaraLectura = true, DeclaraWebhook = true,
            AdvertenciasLeidas = vista.Advertencias.Select(a => a.Codigo).ToList(),
            RowVersion = vista.RowVersion
        };
    }

    private async Task<MercadoLibreConfiguracion> ConfigAsync()
    {
        await using var ctx = _factory.CreateDbContext();
        return await ctx.MercadoLibreConfiguraciones.AsNoTracking().OrderBy(c => c.Id).FirstAsync();
    }

    private async Task<List<SeguridadEventoAuditoria>> EventosAsync()
    {
        await using var ctx = _factory.CreateDbContext();
        return await ctx.SeguridadEventosAuditoria.AsNoTracking().Where(e => e.Modulo == "mercadolibre").OrderBy(e => e.Id).ToListAsync();
    }

    private async Task<List<MercadoLibreSyncLog>> LineasCambioModoAsync()
    {
        await using var ctx = _factory.CreateDbContext();
        return await ctx.MercadoLibreSyncLogs.AsNoTracking().Where(l => l.Operacion == "CambioModo").ToListAsync();
    }

    private async Task AjustarAsync(Action<MercadoLibreConfiguracion> ajuste, bool cambiaModo = false)
    {
        await using var ctx = _factory.CreateDbContext();
        var config = await ctx.MercadoLibreConfiguraciones.OrderBy(c => c.Id).FirstAsync();
        ajuste(config);
        ctx.CambioModoMercadoLibrePermitido = cambiaModo;
        await ctx.SaveChangesAsync();
    }

    private async Task AjustarCuentaAsync(Action<MercadoLibreAccount> ajuste)
    {
        await using var ctx = _factory.CreateDbContext();
        ajuste(await ctx.MercadoLibreAccounts.SingleAsync(a => a.Id == _cuentaId));
        await ctx.SaveChangesAsync();
    }

    private async Task<ApplicationUser> UsuarioActualAsync()
    {
        await using var ctx = _factory.CreateDbContext();
        return await ctx.Users.AsNoTracking().SingleAsync(u => u.Id == _usuario.Id);
    }

    // ==================================================================
    // Regla pura (P1-P6, A1-A6)
    // ==================================================================

    private static EntradaModoReal EntradaOk(DateTime ahora) => new(
        AhoraUtc: ahora, ModoSimulacion: true, CredencialesConfiguradas: true, CuentaActiva: true, CuentaConTokens: true,
        UltimaPruebaConexionUtc: ahora.AddMinutes(-5), UltimaPruebaConexionOk: true, SyncAutomaticaStock: false, SyncAutomaticaPrecio: false,
        OrdenesOperativasConVentaSinLiquidar: 0, OrdenesOperativasSinVenta: 0, PermitirPublicacionDesdeErp: false, LotesSimulados: 0,
        WebhookHabilitado: true, NotificacionesUltimos7Dias: 3, CuentasActivas: 1);

    [Fact]
    public void Regla_TodoCumplido_NoBloqueaNiAdvierte()
    {
        var evaluacion = ReglaModoRealMercadoLibre.Evaluar(EntradaOk(DateTime.UtcNow));
        Assert.True(evaluacion.Cumple);
        Assert.Equal(new[] { "P1", "P2", "P3", "P4", "P5", "P6" }, evaluacion.Prerrequisitos.Select(p => p.Codigo));
        Assert.Empty(evaluacion.Advertencias);
    }

    public static IEnumerable<object[]> Bloqueos() => new[]
    {
        new object[] { "P1", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { CredencialesConfiguradas = false }) },
        new object[] { "P2", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { CuentaActiva = false }) },
        new object[] { "P2", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { CuentaConTokens = false }) },
        new object[] { "P3", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { UltimaPruebaConexionUtc = e.AhoraUtc.AddMinutes(-61) }) },
        new object[] { "P3", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { UltimaPruebaConexionOk = false }) },
        new object[] { "P3", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { UltimaPruebaConexionUtc = null, UltimaPruebaConexionOk = null }) },
        new object[] { "P4", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { SyncAutomaticaStock = true }) },
        new object[] { "P4", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { SyncAutomaticaPrecio = true }) },
        new object[] { "P5", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { ModoSimulacion = false }) },
        new object[] { "P6", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { OrdenesOperativasConVentaSinLiquidar = 2 }) },
    };

    [Theory]
    [MemberData(nameof(Bloqueos))]
    public void Regla_CadaPrerrequisito_Bloquea(string codigo, Func<EntradaModoReal, EntradaModoReal> romper)
    {
        var evaluacion = ReglaModoRealMercadoLibre.Evaluar(romper(EntradaOk(DateTime.UtcNow)));
        Assert.False(evaluacion.Cumple);
        Assert.Equal(new[] { codigo }, evaluacion.Bloqueos);
    }

    [Fact]
    public void Regla_PruebaDeConexion_VaLe60Minutos()
    {
        var ahora = DateTime.UtcNow;
        Assert.True(ReglaModoRealMercadoLibre.Evaluar(EntradaOk(ahora) with { UltimaPruebaConexionUtc = ahora.AddMinutes(-59) }).Cumple);
        Assert.False(ReglaModoRealMercadoLibre.Evaluar(EntradaOk(ahora) with { UltimaPruebaConexionUtc = ahora.AddMinutes(-61) }).Cumple);
    }

    public static IEnumerable<object[]> Avisos() => new[]
    {
        new object[] { "A1", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { PermitirPublicacionDesdeErp = true }) },
        new object[] { "A2", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { OrdenesOperativasSinVenta = 1 }) },
        new object[] { "A3", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { LotesSimulados = 2 }) },
        new object[] { "A4", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { WebhookHabilitado = false }) },
        new object[] { "A5", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { NotificacionesUltimos7Dias = 0 }) },
        new object[] { "A6", (Func<EntradaModoReal, EntradaModoReal>)(e => e with { CuentasActivas = 2 }) },
    };

    [Theory]
    [MemberData(nameof(Avisos))]
    public void Regla_CadaAdvertencia_AdvierteSinBloquear(string codigo, Func<EntradaModoReal, EntradaModoReal> provocar)
    {
        var evaluacion = ReglaModoRealMercadoLibre.Evaluar(provocar(EntradaOk(DateTime.UtcNow)));
        Assert.True(evaluacion.Cumple);
        Assert.Equal(new[] { codigo }, evaluacion.Advertencias.Select(a => a.Codigo));
    }

    // ==================================================================
    // Vista previa
    // ==================================================================

    [Fact]
    public async Task VistaPrevia_ResumeCuentaPrerrequisitosYVersion()
    {
        var vista = await Servicio().ObtenerVistaPreviaAsync();

        Assert.True(vista.ModoSimulacion);
        Assert.Equal("TIENDA_QA", vista.CuentaNickname);
        Assert.Equal(MeliUserId, vista.CuentaMeliUserId);
        Assert.False(vista.HayBloqueos);
        Assert.Empty(vista.Advertencias);
        Assert.Equal((await ConfigAsync()).RowVersion, Convert.FromBase64String(vista.RowVersion));
        Assert.Contains("TIENDA_QA", vista.TextoConfirmacion);
        Assert.Contains(MeliUserId.ToString(), vista.TextoConfirmacion);
    }

    [Fact]
    public async Task VistaPrevia_OrdenOperativaConVentaSinLiquidar_BloqueaConP6()
    {
        await using (var ctx = _factory.CreateDbContext())
        {
            // La venta no hace falta para contar: solo se apaga la verificación de claves foráneas de esta base efímera.
            await ctx.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = OFF");
            ctx.MercadoLibreOrders.Add(new MercadoLibreOrder
            {
                AccountId = _cuentaId, MeliOrderId = 77001, Status = "paid", VentaId = 999,
                EstadoInterno = MercadoLibreOrderEstadoInterno.VentaCreada,
                RawJson = "{\"simuladaOperativaLocal\":true}"
            });
            await ctx.SaveChangesAsync();
        }

        var vista = await Servicio().ObtenerVistaPreviaAsync();

        Assert.True(vista.HayBloqueos);
        Assert.False(vista.Prerrequisitos.Single(p => p.Codigo == "P6").Cumplida);
        Assert.Equal(1, vista.OrdenesOperativasSinLiquidar);
    }

    // ==================================================================
    // Activación
    // ==================================================================

    [Fact]
    public async Task Activar_ConTodoEnRegla_CambiaElModoYGuardaEventoLineaYAvisoJuntos()
    {
        var antes = await ConfigAsync();
        var resultado = await Servicio().ActivarModoRealAsync(await SolicitudValidaAsync());

        Assert.True(resultado.Exitoso, resultado.Mensaje);
        Assert.True(resultado.Cambio);
        var despues = await ConfigAsync();
        Assert.False(despues.ModoSimulacion);
        Assert.NotEqual(antes.RowVersion, despues.RowVersion);

        var evento = Assert.Single(await EventosAsync());
        Assert.Equal(MercadoLibreModoService.AccionActivar, evento.Accion);
        Assert.Equal(nameof(MercadoLibreConfiguracion), evento.Entidad);
        Assert.Equal(_usuario.Id, evento.UsuarioId);
        Assert.Equal("admin.qa", evento.UsuarioNombre);
        Assert.Equal("127.0.0.1", evento.DireccionIp);
        Assert.Contains("Simulación → Real", evento.Detalle);
        Assert.Contains("Habilitar el canal real (prueba sintética)", evento.Detalle);
        Assert.Contains($"TIENDA_QA (user_id {MeliUserId})", evento.Detalle);
        Assert.Contains("P1-P6 cumplidos", evento.Detalle);
        Assert.Contains("O1", evento.Detalle);
        Assert.Contains("O4", evento.Detalle);
        Assert.Contains("Navegador QA", evento.Detalle);
        Assert.DoesNotContain(Clave, evento.Detalle);
        Assert.True(evento.Detalle!.Length <= 1000);

        var linea = Assert.Single(await LineasCambioModoAsync());
        Assert.True(linea.Exito);
        Assert.Equal(_cuentaId, linea.AccountId);
        Assert.StartsWith("Simulación → Real por admin.qa", linea.Detalle);

        Assert.Equal(new[] { Roles.SuperAdmin }, _notificaciones.PorRol);
        Assert.Equal("Mercado Libre pasó a modo real", _notificaciones.Titulos.Single());
        var aviso = Assert.Single(_notificaciones.Mensajes);
        Assert.Contains("Habilitar el canal real (prueba sintética)", aviso);
        Assert.DoesNotContain(Clave, aviso);
    }

    [Fact]
    public async Task Activar_DosVeces_LaSegundaNoRepiteNiAudita()
    {
        var solicitud = await SolicitudValidaAsync();
        Assert.True((await Servicio().ActivarModoRealAsync(solicitud)).Cambio);

        var segunda = await Servicio().ActivarModoRealAsync(solicitud);

        Assert.True(segunda.Exitoso);
        Assert.False(segunda.Cambio);
        Assert.Single(await EventosAsync());
        Assert.Single(await LineasCambioModoAsync());
    }

    public static IEnumerable<object[]> SolicitudesIncompletas() => new[]
    {
        new object[] { "frase", (Action<ActivarModoRealViewModel>)(s => s.Confirmacion = "modo real") },
        new object[] { "frase", (Action<ActivarModoRealViewModel>)(s => s.Confirmacion = null) },
        new object[] { "motivo", (Action<ActivarModoRealViewModel>)(s => s.Motivo = "abc") },
        new object[] { "motivo", (Action<ActivarModoRealViewModel>)(s => s.Motivo = new string('x', 301)) },
        new object[] { "O1", (Action<ActivarModoRealViewModel>)(s => s.DeclaraRespaldo = false) },
        new object[] { "O2", (Action<ActivarModoRealViewModel>)(s => s.DeclaraAutorizacion = false) },
        new object[] { "O3", (Action<ActivarModoRealViewModel>)(s => s.DeclaraLectura = false) },
        new object[] { "O4", (Action<ActivarModoRealViewModel>)(s => s.DeclaraWebhook = false) },
        new object[] { "versión", (Action<ActivarModoRealViewModel>)(s => s.RowVersion = null) },
        new object[] { "versión", (Action<ActivarModoRealViewModel>)(s => s.RowVersion = "no-es-base64") },
        new object[] { "contraseña", (Action<ActivarModoRealViewModel>)(s => s.Contrasena = "") },
    };

    [Theory]
    [MemberData(nameof(SolicitudesIncompletas))]
    public async Task Activar_SinFraseMotivoDeclaracionVersionOContrasena_NoCambiaNadaYAuditaElRechazo(
        string falta, Action<ActivarModoRealViewModel> romper)
    {
        var solicitud = await SolicitudValidaAsync();
        romper(solicitud);

        var resultado = await Servicio().ActivarModoRealAsync(solicitud);

        Assert.False(resultado.Exitoso);
        Assert.Contains("No se activó nada", resultado.Mensaje);
        Assert.True((await ConfigAsync()).ModoSimulacion);
        var rechazo = Assert.Single(await EventosAsync());
        Assert.Equal(MercadoLibreModoService.AccionRechazo, rechazo.Accion);
        Assert.Contains(falta is "O1" or "O2" or "O3" or "O4" ? falta : "Rechazado", rechazo.Detalle);
        Assert.Empty(await LineasCambioModoAsync());   // los rechazos nunca van al registro de operaciones (el Panel los mostraría como error)
        Assert.Empty(_notificaciones.PorRol);
        Assert.Equal(0, (await UsuarioActualAsync()).AccessFailedCount);   // sin intento de contraseña, no cuenta para el bloqueo
    }

    [Fact]
    public async Task Activar_SinElPermisoRealmode_NoCambiaNadaAunqueTengaConfig()
    {
        _usuario.Permisos.Remove("mercadolibre.realmode");
        var solicitud = await SolicitudValidaAsync();

        var resultado = await Servicio().ActivarModoRealAsync(solicitud);

        Assert.False(resultado.Exitoso);
        Assert.True((await ConfigAsync()).ModoSimulacion);
        Assert.Contains("sin el permiso mercadolibre.realmode", Assert.Single(await EventosAsync()).Detalle);
    }

    [Fact]
    public async Task Activar_ConContrasenaIncorrecta_RechazaAuditaSinLaContrasenaYCuentaParaElBloqueo()
    {
        const string incorrecta = "Incorrecta-QA-999";
        var resultado = await Servicio().ActivarModoRealAsync(await SolicitudValidaAsync(incorrecta));

        Assert.False(resultado.Exitoso);
        Assert.Equal(MercadoLibreModoService.MensajeReautenticacion, resultado.Mensaje);
        Assert.True((await ConfigAsync()).ModoSimulacion);
        var rechazo = Assert.Single(await EventosAsync());
        Assert.Equal(MercadoLibreModoService.AccionRechazo, rechazo.Accion);
        Assert.Contains("contraseña incorrecta", rechazo.Detalle);
        Assert.DoesNotContain(incorrecta, rechazo.Detalle);
        Assert.Equal(1, (await UsuarioActualAsync()).AccessFailedCount);
    }

    [Fact]
    public async Task Activar_UsuarioBloqueado_NoActivaNiConLaContrasenaCorrecta()
    {
        for (var i = 0; i < 5; i++)
            Assert.False((await Servicio().ActivarModoRealAsync(await SolicitudValidaAsync("Incorrecta-QA-999"))).Exitoso);
        var usuario = await UsuarioActualAsync();
        Assert.True(usuario.LockoutEnd > DateTimeOffset.UtcNow);

        // Con la incorrecta, el mismo mensaje genérico; con la correcta se informa el bloqueo (como el ingreso, R-D4). Nada se activa.
        var conIncorrecta = await Servicio().ActivarModoRealAsync(await SolicitudValidaAsync("Incorrecta-QA-999"));
        var conCorrecta = await Servicio().ActivarModoRealAsync(await SolicitudValidaAsync());

        Assert.Equal(MercadoLibreModoService.MensajeReautenticacion, conIncorrecta.Mensaje);
        Assert.Equal(MercadoLibreModoService.MensajeBloqueado, conCorrecta.Mensaje);
        Assert.True((await ConfigAsync()).ModoSimulacion);
        Assert.Contains("bloqueado por intentos fallidos", (await EventosAsync()).Last().Detalle);
        Assert.DoesNotContain(await EventosAsync(), e => e.Accion == MercadoLibreModoService.AccionActivar);
    }

    // DEF-011: un bloqueo de un administrador (indefinido o con fecha lejana) no se informa como «por intentos fallidos».
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Activar_UsuarioBloqueadoPorUnAdministrador_LoInformaComoTal(bool conFecha)
    {
        // Por el mismo UserManager (y contexto) que usa el servicio, como lo hace Seguridad > Usuarios > Bloquear.
        var usuario = (await _userManager.FindByIdAsync(_usuario.Id))!;
        Assert.True((await _userManager.SetLockoutEnabledAsync(usuario, true)).Succeeded);
        Assert.True((await _userManager.SetLockoutEndDateAsync(usuario, conFecha ? DateTimeOffset.UtcNow.AddDays(2) : DateTimeOffset.MaxValue)).Succeeded);

        var conCorrecta = await Servicio().ActivarModoRealAsync(await SolicitudValidaAsync());
        var conIncorrecta = await Servicio().ActivarModoRealAsync(await SolicitudValidaAsync("Incorrecta-QA-999"));

        Assert.Equal(MercadoLibreModoService.MensajeBloqueadoAdministrativo, conCorrecta.Mensaje);
        Assert.Equal(MercadoLibreModoService.MensajeReautenticacion, conIncorrecta.Mensaje);
        Assert.True((await ConfigAsync()).ModoSimulacion);
        Assert.All(await EventosAsync(), e => Assert.Contains("usuario bloqueado por un administrador", e.Detalle));
        Assert.Equal(0, (await UsuarioActualAsync()).AccessFailedCount);
    }

    [Fact]
    public async Task Activar_ConLaContrasenaCorrecta_ReiniciaLosIntentosFallidos()
    {
        Assert.False((await Servicio().ActivarModoRealAsync(await SolicitudValidaAsync("Incorrecta-QA-999"))).Exitoso);
        Assert.Equal(1, (await UsuarioActualAsync()).AccessFailedCount);

        Assert.True((await Servicio().ActivarModoRealAsync(await SolicitudValidaAsync())).Cambio);

        Assert.Equal(0, (await UsuarioActualAsync()).AccessFailedCount);
    }

    [Fact]
    public async Task Activar_ConUnPrerrequisitoQueFallaAlConfirmar_NoCambiaNada()
    {
        var solicitud = await SolicitudValidaAsync();
        await AjustarCuentaAsync(c => c.UltimaPruebaConexionUtc = DateTime.UtcNow.AddHours(-2));   // P3 vence entre la vista previa y el envío

        var resultado = await Servicio().ActivarModoRealAsync(solicitud);

        Assert.False(resultado.Exitoso);
        Assert.Contains("P3", resultado.Mensaje);
        Assert.True((await ConfigAsync()).ModoSimulacion);
        Assert.Contains("prerrequisitos sin cumplir: P3", Assert.Single(await EventosAsync()).Detalle);
    }

    [Fact]
    public async Task Activar_ConUnaAdvertenciaSinLeer_NoCambiaNada()
    {
        _ajustes["MercadoLibre:Webhook:Enabled"] = "false";   // A4
        var solicitud = await SolicitudValidaAsync();
        Assert.Equal(new[] { "A4" }, solicitud.AdvertenciasLeidas);
        solicitud.AdvertenciasLeidas.Clear();

        var resultado = await Servicio().ActivarModoRealAsync(solicitud);

        Assert.False(resultado.Exitoso);
        Assert.Contains("A4", resultado.Mensaje);
        Assert.True((await ConfigAsync()).ModoSimulacion);

        solicitud.AdvertenciasLeidas.Add("A4");
        Assert.True((await Servicio().ActivarModoRealAsync(solicitud)).Cambio);
        Assert.Contains("Advertencias leídas: A4", (await EventosAsync()).Last().Detalle);
    }

    [Fact]
    public async Task Activar_SinCredencialesDeLaAplicacion_BloqueaConP1()
    {
        _opciones = new MercadoLibreOptions();
        var resultado = await Servicio().ActivarModoRealAsync(await SolicitudValidaAsync());

        Assert.False(resultado.Exitoso);
        Assert.Contains("P1", resultado.Mensaje);
        Assert.True((await ConfigAsync()).ModoSimulacion);
    }

    [Fact]
    public async Task Activar_ConLaConfiguracionCambiadaDesdeLaVistaPrevia_NoActivaYAvisa()
    {
        var solicitud = await SolicitudValidaAsync();
        var vm = await _configuracion.GetViewModelAsync();
        vm.MargenMinimoPorcentaje = 7m;
        await _configuracion.GuardarAsync(vm, "otro.usuario");   // otro usuario guarda mientras se confirmaba

        var resultado = await Servicio().ActivarModoRealAsync(solicitud);

        Assert.False(resultado.Exitoso);
        Assert.Equal(MercadoLibreModoService.MensajeConcurrencia, resultado.Mensaje);
        var config = await ConfigAsync();
        Assert.True(config.ModoSimulacion);
        Assert.Equal(7m, config.MargenMinimoPorcentaje);
        Assert.Equal(MercadoLibreModoService.AccionRechazo, Assert.Single(await EventosAsync()).Accion);
        Assert.Empty(await LineasCambioModoAsync());
    }

    [Fact]
    public async Task Activar_NoEnviaStockNiPrecio()
    {
        Assert.True((await Servicio().ActivarModoRealAsync(await SolicitudValidaAsync())).Cambio);

        await using var ctx = _factory.CreateDbContext();
        Assert.False(await ctx.MercadoLibreSyncLogs.AnyAsync(l => l.Operacion.StartsWith("Push")));
        var config = await ctx.MercadoLibreConfiguraciones.AsNoTracking().FirstAsync();
        Assert.False(config.SyncAutomaticaStock);
        Assert.False(config.SyncAutomaticaPrecio);
    }

    // ==================================================================
    // Volver a simulación
    // ==================================================================

    private async Task ActivarAsync() => Assert.True((await Servicio().ActivarModoRealAsync(await SolicitudValidaAsync())).Cambio);

    [Fact]
    public async Task Volver_ConCuentaInactivaYTokenVencido_FuncionaYAuditaJunto()
    {
        await ActivarAsync();
        await AjustarCuentaAsync(c =>
        {
            c.Activa = false;
            c.AccessTokenExpiresAtUtc = DateTime.UtcNow.AddDays(-3);
            c.UltimaPruebaConexionOk = false;
        });
        _opciones = new MercadoLibreOptions();   // ni siquiera hacen falta las credenciales de la aplicación

        var resultado = await Servicio().VolverASimulacionAsync("Falla en el canal real (prueba)");

        Assert.True(resultado.Cambio, resultado.Mensaje);
        Assert.True((await ConfigAsync()).ModoSimulacion);
        var evento = (await EventosAsync()).Last();
        Assert.Equal(MercadoLibreModoService.AccionVolver, evento.Accion);
        Assert.Contains("Real → Simulación", evento.Detalle);
        Assert.Contains("Falla en el canal real (prueba)", evento.Detalle);
        Assert.Contains("sin cuenta activa", evento.Detalle);
        Assert.Equal(2, (await LineasCambioModoAsync()).Count);
        Assert.Equal("Mercado Libre volvió a modo simulación", _notificaciones.Titulos.Last());
        Assert.Contains("Falla en el canal real (prueba)", _notificaciones.Mensajes.Last());
        Assert.All(_notificaciones.Mensajes, m => Assert.DoesNotContain(Clave, m));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    [InlineData("abcd")]
    public async Task Volver_SinMotivo_NoCambia(string? motivo)
    {
        await ActivarAsync();

        var resultado = await Servicio().VolverASimulacionAsync(motivo);

        Assert.False(resultado.Exitoso);
        Assert.Contains("al menos 5 caracteres", resultado.Mensaje);
        Assert.False((await ConfigAsync()).ModoSimulacion);
    }

    [Fact]
    public async Task Volver_ConSoloElPermisoDeConfiguracion_Funciona()
    {
        await ActivarAsync();
        _usuario.Permisos.Remove("mercadolibre.realmode");

        Assert.True((await Servicio().VolverASimulacionAsync("Lo pide el encargado")).Cambio);
        Assert.True((await ConfigAsync()).ModoSimulacion);
    }

    [Fact]
    public async Task Volver_SinRealmodeNiConfig_NoCambia()
    {
        await ActivarAsync();
        _usuario.Permisos.Clear();

        Assert.False((await Servicio().VolverASimulacionAsync("Sin permiso alguno")).Exitoso);
        Assert.False((await ConfigAsync()).ModoSimulacion);
    }

    [Fact]
    public async Task Volver_YaEnSimulacion_NoAuditaNiAvisa()
    {
        var resultado = await Servicio().VolverASimulacionAsync("Por las dudas");

        Assert.True(resultado.Exitoso);
        Assert.False(resultado.Cambio);
        Assert.Empty(await EventosAsync());
        Assert.Empty(_notificaciones.PorRol);
    }

    [Fact]
    public async Task Volver_NoNecesitaLaVersion_UnFormularioViejoNoTrabaElBotonDePanico()
    {
        await ActivarAsync();
        var vm = await _configuracion.GetViewModelAsync();
        vm.MargenMinimoPorcentaje = 9m;
        await _configuracion.GuardarAsync(vm, "otro.usuario");

        Assert.True((await Servicio().VolverASimulacionAsync("Formulario abierto hace rato")).Cambio);
        Assert.True((await ConfigAsync()).ModoSimulacion);
    }

    [Fact]
    public async Task Historial_ListaLosCambiosSinLosRechazos()
    {
        await ActivarAsync();
        Assert.True((await Servicio().VolverASimulacionAsync("Vuelta de prueba")).Cambio);
        Assert.False((await Servicio().ActivarModoRealAsync(new ActivarModoRealViewModel())).Exitoso);

        var historial = await Servicio().ListarHistorialAsync();
        Assert.Equal(new[] { MercadoLibreModoService.AccionVolver, MercadoLibreModoService.AccionActivar }, historial.Select(h => h.Accion));

        var estado = await Servicio().ObtenerEstadoAsync();
        Assert.True(estado.ModoSimulacion);
        Assert.Equal("admin.qa", estado.UltimoCambioPor);
        Assert.True(estado.PuedeActivar);
        Assert.True(estado.PuedeVolverASimulacion);
    }

    [Fact]
    public async Task Estado_EnRealSinEventoDeActivacion_NoAtribuyeElModoAlUltimoCambio()
    {
        // Base que quedó en real antes de este control: el último evento es una vuelta y no explica el modo vigente.
        await ActivarAsync();
        Assert.True((await Servicio().VolverASimulacionAsync("Vuelta de prueba")).Cambio);
        await AjustarAsync(c => c.ModoSimulacion = false, cambiaModo: true);

        var estado = await Servicio().ObtenerEstadoAsync();

        Assert.False(estado.ModoSimulacion);
        Assert.Null(estado.UltimoCambioUtc);
        Assert.Null(estado.UltimoCambioPor);
        Assert.Equal(2, estado.Historial.Count);
    }

    // ==================================================================
    // Guard único de SaveChanges y concurrencia de Guardar (D11)
    // ==================================================================

    [Fact]
    public async Task Guard_RechazaCambiarElModoSinLaLlave()
    {
        var error = await Assert.ThrowsAsync<CambioModoMercadoLibreNoPermitidoException>(() => AjustarAsync(c => c.ModoSimulacion = false));
        Assert.Equal(MercadoLibreModoSaveGuard.Mensaje, error.Message);
        Assert.True((await ConfigAsync()).ModoSimulacion);
    }

    [Fact]
    public async Task Guard_RechazaUnaAltaEnModoReal_YAceptaLaQueNaceEnSimulacion()
    {
        await using var ctx = _factory.CreateDbContext();
        ctx.MercadoLibreConfiguraciones.Add(new MercadoLibreConfiguracion { ModoSimulacion = false });
        Assert.Throws<CambioModoMercadoLibreNoPermitidoException>(() => ctx.SaveChanges());

        ctx.ChangeTracker.Clear();
        ctx.MercadoLibreConfiguraciones.Add(new MercadoLibreConfiguracion());
        await ctx.SaveChangesAsync();
    }

    [Fact]
    public async Task Guard_DejaPasarLosDemasCambiosDeLaConfiguracion()
    {
        await AjustarAsync(c => c.MargenMinimoPorcentaje = 3m);
        Assert.Equal(3m, (await ConfigAsync()).MargenMinimoPorcentaje);
    }

    [Fact]
    public async Task Guardar_NoEscribeElModoAunqueElFormularioLoTraiga()
    {
        var vm = await _configuracion.GetViewModelAsync();
        vm.ModoSimulacion = false;

        await _configuracion.GuardarAsync(vm, "tester");

        Assert.True((await ConfigAsync()).ModoSimulacion);
    }

    [Fact]
    public async Task Guardar_DespuesDeUnCambioDeModo_NoPisaYAvisaSin500()
    {
        var vm = await _configuracion.GetViewModelAsync();   // formulario abierto antes de activar
        await ActivarAsync();
        vm.MargenMinimoPorcentaje = 11m;

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _configuracion.GuardarAsync(vm, "tester"));

        Assert.Equal(MercadoLibreConfiguracionService.MensajeConcurrenciaGuardar, error.Message);
        var config = await ConfigAsync();
        Assert.False(config.ModoSimulacion);
        Assert.Null(config.MargenMinimoPorcentaje);
    }

    [Fact]
    public async Task Guardar_SinVersion_RechazaDespuesDeLasDemasValidaciones()
    {
        var vm = await _configuracion.GetViewModelAsync();
        vm.RowVersion = null;

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _configuracion.GuardarAsync(vm, "tester"));
        Assert.Contains("Recargá la página", error.Message);

        vm.OrigenStock = MercadoLibreOrigenStock.DepositoSucursal;   // una validación de negocio sigue informándose primero
        var negocio = await Assert.ThrowsAsync<InvalidOperationException>(() => _configuracion.GuardarAsync(vm, "tester"));
        Assert.Contains("depósito/sucursal", negocio.Message);
    }

    // ==================================================================
    // Operaciones en curso durante un cambio de modo
    // ==================================================================

    /// <summary>
    /// Cada operación lee el modo una vez al empezar (copia sin seguimiento): la que ya lo leyó termina con ese valor y la siguiente lee el
    /// nuevo. Acá, una notificación de pregunta procesada con la configuración leída antes de activar se sigue descartando como en
    /// simulación (sin llamar a la API); la siguiente, leída después, ya se verifica contra la API (simulada).
    /// </summary>
    [Fact]
    public async Task OperacionEnCurso_TerminaConElModoQueLeyo_YLaSiguienteLeeElNuevo()
    {
        var api = new FakeMercadoLibreApiClient();
        var preguntas = new MercadoLibreQuestionService(
            _context, _configuracion, new AuthFalso(), api, NullLogger<MercadoLibreQuestionService>.Instance);
        var leidaAntes = await _configuracion.GetAsync();

        await ActivarAsync();

        var enCurso = await preguntas.RegistrarDesdeWebhookAsync(5001, _cuentaId, leidaAntes);
        Assert.Equal(MercadoLibreVerificacionWebhook.NotaModoSimulacion, enCurso.Nota);
        Assert.Equal(0, api.GetQuestionCalls);

        var leidaDespues = await _configuracion.GetAsync();
        Assert.False(leidaDespues.ModoSimulacion);
        await preguntas.RegistrarDesdeWebhookAsync(5002, _cuentaId, leidaDespues);
        Assert.Equal(1, api.GetQuestionCalls);
    }

    // ==================================================================
    // ML-01: evaluación y guardado en una transacción; quien pierde una carrera recibe el aviso de concurrencia
    // ==================================================================

    [Theory]
    [InlineData("MovimientoCajaId")]                       // al contar P6, dentro de la transacción
    [InlineData("UPDATE \"MercadoLibreConfiguraciones\"")]  // al guardar el modo, su evento y su línea
    public async Task Activar_VictimaDeUnInterbloqueo_RechazaConElAvisoDeConcurrenciaYAuditaSin500(string comando)
    {
        var solicitud = await SolicitudValidaAsync();
        _falla.Armar(comando, () => CrearSqlException(1205, "Transaction was deadlocked on lock resources with another process."));

        var resultado = await Servicio().ActivarModoRealAsync(solicitud);

        Assert.True(_falla.Disparada);
        Assert.False(resultado.Exitoso);
        Assert.Equal(MercadoLibreModoService.MensajeConcurrencia, resultado.Mensaje);
        Assert.True((await ConfigAsync()).ModoSimulacion);
        var rechazo = Assert.Single(await EventosAsync());   // la activación se revirtió entera: solo queda el rechazo
        Assert.Equal(MercadoLibreModoService.AccionRechazo, rechazo.Accion);
        Assert.Contains("otra operación simultánea", rechazo.Detalle);
        Assert.Empty(await LineasCambioModoAsync());
        Assert.Empty(_notificaciones.PorRol);
    }

    [Fact]
    public async Task Activar_UnaFallaQueNoEsDeConcurrencia_NoSeDisfrazaYNoCambiaNada()
    {
        var solicitud = await SolicitudValidaAsync();
        _falla.Armar("MovimientoCajaId", () => CrearSqlException(4060, "Cannot open database."));

        await Assert.ThrowsAsync<SqlException>(() => Servicio().ActivarModoRealAsync(solicitud));

        Assert.True((await ConfigAsync()).ModoSimulacion);
        Assert.DoesNotContain(await EventosAsync(), e => e.Accion == MercadoLibreModoService.AccionActivar);
    }

    // ==================================================================
    // ML-01 (b): órdenes simuladas que quedan sin resolver en modo real
    // ==================================================================

    [Fact]
    public async Task Estado_EnRealConUnaOrdenSimuladaConVentaSinLiquidar_LaAvisa_YEnSimulacionNo()
    {
        await ActivarAsync();
        await AgregarOrdenSimuladaConVentaAsync();   // p. ej. «Crear venta» sobre una orden de A2 después de activar

        var enReal = await Servicio().ObtenerEstadoAsync();
        Assert.Equal(1, enReal.OrdenesSimuladasSinResolver);

        Assert.True((await Servicio().VolverASimulacionAsync("Liquidar las órdenes simuladas")).Cambio);
        var enSimulacion = await Servicio().ObtenerEstadoAsync();
        Assert.Equal(0, enSimulacion.OrdenesSimuladasSinResolver);   // en simulación se liquidan; P6 la muestra en la vista previa
        Assert.False((await Servicio().ObtenerVistaPreviaAsync()).Prerrequisitos.Single(p => p.Codigo == "P6").Cumplida);
    }

    private async Task AgregarOrdenSimuladaConVentaAsync()
    {
        await using var ctx = _factory.CreateDbContext();
        await ctx.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = OFF");   // la venta no hace falta para contar
        ctx.MercadoLibreOrders.Add(new MercadoLibreOrder
        {
            AccountId = _cuentaId, MeliOrderId = 77002, Status = "paid", VentaId = 998,
            EstadoInterno = MercadoLibreOrderEstadoInterno.VentaCreada,
            RawJson = "{\"simuladaOperativaLocal\":true}"
        });
        await ctx.SaveChangesAsync();
    }

    // ==================================================================
    // ML-02: el guard compara contra la base cuando la entidad llega desconectada
    // ==================================================================

    [Theory]
    [InlineData(true, "Update", false)]
    [InlineData(true, "Update", true)]
    [InlineData(true, "Attach", false)]
    [InlineData(true, "Attach", true)]
    [InlineData(false, "Update", false)]
    [InlineData(false, "Update", true)]
    [InlineData(false, "Attach", false)]
    [InlineData(false, "Attach", true)]
    public async Task Guard_EntidadDesconectadaQueCambiaElModo_SeRechazaEnLasDosDirecciones(bool haciaReal, string forma, bool asincronico)
    {
        if (!haciaReal)
            await ActivarAsync();   // la base queda en real y la entidad desconectada pide simulación
        var desconectada = await _configuracion.GetAsync();   // AsNoTracking
        desconectada.ModoSimulacion = !haciaReal;

        await using var ctx = _factory.CreateDbContext();
        Adjuntar(ctx, desconectada, forma);
        var entrada = ctx.Entry(desconectada).Property(c => c.ModoSimulacion);
        Assert.Equal(entrada.OriginalValue, entrada.CurrentValue);   // el change tracker solo no lo ve

        if (asincronico)
            await Assert.ThrowsAsync<CambioModoMercadoLibreNoPermitidoException>(() => ctx.SaveChangesAsync());
        else
            Assert.Throws<CambioModoMercadoLibreNoPermitidoException>(() => ctx.SaveChanges());

        Assert.Equal(haciaReal, (await ConfigAsync()).ModoSimulacion);
    }

    [Theory]
    [InlineData("Update", false)]
    [InlineData("Update", true)]
    [InlineData("Attach", false)]
    [InlineData("Attach", true)]
    public async Task Guard_EntidadDesconectadaQueNoCambiaElModo_SeGuarda(string forma, bool asincronico)
    {
        var desconectada = await _configuracion.GetAsync();
        desconectada.MargenMinimoPorcentaje = 7m;

        await using var ctx = _factory.CreateDbContext();
        Adjuntar(ctx, desconectada, forma);
        ctx.Entry(desconectada).Property(c => c.MargenMinimoPorcentaje).IsModified = true;
        if (asincronico) await ctx.SaveChangesAsync(); else ctx.SaveChanges();

        var config = await ConfigAsync();
        Assert.True(config.ModoSimulacion);
        Assert.Equal(7m, config.MargenMinimoPorcentaje);
    }

    [Fact]
    public async Task Guard_EntidadDesconectadaConLaLlave_CambiaElModo()
    {
        var desconectada = await _configuracion.GetAsync();
        desconectada.ModoSimulacion = false;

        await using var ctx = _factory.CreateDbContext();
        ctx.MercadoLibreConfiguraciones.Update(desconectada);
        ctx.CambioModoMercadoLibrePermitido = true;
        await ctx.SaveChangesAsync();

        Assert.False((await ConfigAsync()).ModoSimulacion);
    }

    private static void Adjuntar(AppDbContext ctx, MercadoLibreConfiguracion entidad, string forma)
    {
        if (forma == "Update")
        {
            ctx.MercadoLibreConfiguraciones.Update(entidad);
            return;
        }
        ctx.MercadoLibreConfiguraciones.Attach(entidad);
        ctx.Entry(entidad).Property(c => c.ModoSimulacion).IsModified = true;
    }

    // ==================================================================
    // Dobles
    // ==================================================================

    /// <summary>Lanza una vez, antes de ejecutar el primer comando cuyo texto contiene el fragmento armado (falla del motor simulada).</summary>
    private sealed class FallaInyectada : DbCommandInterceptor
    {
        private string? _fragmento;
        private Func<Exception>? _crear;
        public bool Disparada { get; private set; }

        public void Armar(string fragmento, Func<Exception> crear)
        {
            _fragmento = fragmento;
            _crear = crear;
            Disparada = false;
        }

        private void Revisar(DbCommand command)
        {
            if (_fragmento is null || _crear is null || !command.CommandText.Contains(_fragmento, StringComparison.Ordinal))
                return;
            var crear = _crear;
            _fragmento = null;
            _crear = null;
            Disparada = true;
            throw crear();
        }

        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            Revisar(command);
            return result;
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Revisar(command);
            return ValueTask.FromResult(result);
        }

        public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
        {
            Revisar(command);
            return result;
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Revisar(command);
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
        {
            Revisar(command);
            return ValueTask.FromResult(result);
        }
    }

    // SqlException no tiene constructor público: mismo armado por reflexión que TransientDbUnavailableMiddlewareTests.
    private static SqlException CrearSqlException(int numero, string mensaje)
    {
        var coleccion = typeof(SqlErrorCollection).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null)!
            .Invoke(null);
        var error = typeof(SqlError).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null,
                [typeof(int), typeof(byte), typeof(byte), typeof(string), typeof(string), typeof(string), typeof(int), typeof(Exception)], null)!
            .Invoke([numero, (byte)0, (byte)0, "qa", mensaje, "qa", 0, null]);
        typeof(SqlErrorCollection).GetMethod("Add", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(coleccion, [error]);
        return (SqlException)typeof(SqlException).GetMethod("CreateException", BindingFlags.NonPublic | BindingFlags.Static, null,
                [typeof(SqlErrorCollection), typeof(string)], null)!
            .Invoke(null, [coleccion, "7.0.0.0"])!;
    }

    private sealed class UsuarioFalso : ICurrentUserService
    {
        public string Id { get; set; } = string.Empty;
        public HashSet<string> Permisos { get; } = new(StringComparer.OrdinalIgnoreCase) { "mercadolibre.realmode", "mercadolibre.config" };
        public string GetUsername() => "admin.qa";
        public string GetUserId() => Id;
        public bool IsAuthenticated() => true;
        public string? GetEmail() => null;
        public bool IsInRole(string role) => false;
        public bool HasPermission(string modulo, string accion) => Permisos.Contains($"{modulo}.{accion}");
        public string? GetIpAddress() => "127.0.0.1";
        public string? GetUserAgent() => "Navegador QA";
    }

    private sealed class AuthFalso : IMercadoLibreAuthService
    {
        public bool EstaConfigurado => true;
        public string BuildAuthorizationUrl() => throw new NotSupportedException();
        public bool ValidarState(string? state) => throw new NotSupportedException();
        public Task<MercadoLibreAccount> HandleOAuthCallbackAsync(string code, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<string> GetValidAccessTokenAsync(int accountId, CancellationToken ct = default) => Task.FromResult("token-sintetico");
    }

    private sealed class NotificacionesEspia : INotificacionService
    {
        public List<string> PorRol { get; } = [];
        public List<string> Titulos { get; } = [];
        public List<string> Mensajes { get; } = [];

        // Solo registra: el servicio avisa dentro de un try/catch que se tragaría una aserción hecha acá (las pruebas afirman afuera).
        public Task CrearNotificacionParaRolAsync(string rol, TipoNotificacion tipo, string titulo, string mensaje,
            string? url = null, PrioridadNotificacion prioridad = PrioridadNotificacion.Media)
        {
            PorRol.Add(rol);
            Titulos.Add(titulo);
            Mensajes.Add(mensaje);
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
