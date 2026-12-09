using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using TheBuryProject.Data;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// A10 (T1, T2, T6, T7): la autorización explícita de la instalación para operar en dólares. Cerrada por defecto, solo la cambia un SuperAdmin con motivo
/// y auditoría, revocar no impide cobrar lo ya otorgado, y las superficies con criterio fiscal, contable o legal pendiente siguen cerradas aunque esté autorizada.
/// </summary>
public sealed class InstalacionDolaresTests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private readonly AppDbContext _ctx;
    private readonly UsuarioDePrueba _usuario = new("super.admin", superAdmin: true);
    private readonly AuditoriaEnMemoria _auditoria = new();

    public InstalacionDolaresTests()
    {
        _conn.Open();
        _ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _ctx.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _ctx.Dispose();
        _conn.Dispose();
    }

    private InstalacionDolares Servicio(string entorno = "Production", UsuarioDePrueba? usuario = null) =>
        new(new EntornoDePrueba(entorno), _ctx, usuario ?? _usuario, _auditoria);

    private static readonly CapacidadDolares[] Capacidades = Enum.GetValues<CapacidadDolares>();
    private static readonly CriterioPendienteDolares[] Criterios = Enum.GetValues<CriterioPendienteDolares>();

    private async Task<EstadoAutorizacionDolares> EstadoEnBaseAsync() =>
        await InstalacionDolares.LeerEstadoAsync(new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options));

    // ===== Regla pura =====

    [Fact]
    public void Regla_Laboratorio_AbreTodo_AunSinAutorizacion() =>
        Assert.All(Capacidades, c => Assert.Null(ReglaInstalacionDolares.Evaluar(true, EstadoAutorizacionDolares.Cerrada, c)));

    [Fact]
    public void Regla_InstalacionNuncaAutorizada_CierraTodo_TambienCobrar() =>
        Assert.All(Capacidades, c =>
            Assert.Equal(ReglaInstalacionDolares.MotivoNoAutorizada, ReglaInstalacionDolares.Evaluar(false, EstadoAutorizacionDolares.Cerrada, c)));

    [Fact]
    public void Regla_Autorizada_AbreTodo() =>
        Assert.All(Capacidades, c =>
            Assert.Null(ReglaInstalacionDolares.Evaluar(false, new EstadoAutorizacionDolares(true, "u", DateTime.UtcNow, DateTime.UtcNow), c)));

    [Fact]
    public void Regla_Revocada_CierraLoNuevo_PeroCobrarLoYaOtorgadoSigueAbierto()
    {
        var revocada = new EstadoAutorizacionDolares(false, "u", DateTime.UtcNow, DateTime.UtcNow.AddDays(-3));
        Assert.Equal(ReglaInstalacionDolares.MotivoRevocada, ReglaInstalacionDolares.Evaluar(false, revocada, CapacidadDolares.OperarEnDolares));
        Assert.Equal(ReglaInstalacionDolares.MotivoRevocada, ReglaInstalacionDolares.Evaluar(false, revocada, CapacidadDolares.OtorgarCredito));
        Assert.Null(ReglaInstalacionDolares.Evaluar(false, revocada, CapacidadDolares.CobrarCredito));
    }

    // ===== T7: criterios pendientes =====

    [Fact]
    public void Criterios_TodosNacenSinResolver_YCierranFueraDelLaboratorio()
    {
        // Resolver un criterio es una decisión del propietario, el contador o el asesor legal: cambia el registro en código (y esta prueba) en una PR que la cite.
        Assert.Equal(Criterios.Length, CriteriosPendientesDolares.Registro.Count);
        Assert.All(Criterios, c =>
        {
            Assert.False(CriteriosPendientesDolares.Registro[c].Resuelto);
            Assert.NotNull(CriteriosPendientesDolares.Motivo(c, laboratorio: false));
            Assert.Null(CriteriosPendientesDolares.Motivo(c, laboratorio: true));
        });
    }

    [Fact]
    public async Task Criterios_AutorizarLaInstalacion_NoAbreNingunaSuperficieConCriterioPendiente()
    {
        var servicio = Servicio();
        await servicio.AutorizarAsync("Activación aprobada por el propietario", declaraAprobaciones: true);

        Assert.Null(servicio.MotivoDeBloqueo(CapacidadDolares.OperarEnDolares));
        Assert.All(Criterios, c => Assert.NotNull(servicio.MotivoCriterioPendiente(c)));
    }

    [Fact]
    public async Task CompuertaDeCreditos_Otorgar_FueraDelLaboratorioSigueCerradaPorContratos_AunConLaInstalacionAutorizada_YCobrarNo()
    {
        await Servicio().AutorizarAsync("Activación aprobada por el propietario", declaraAprobaciones: true);
        var compuerta = new CompuertaCreditosDolarizados(new EntornoDePrueba("Production"), new CotizacionesQueNoSeConsultan(), _ctx);

        var otorgar = await compuerta.MotivoDeBloqueoAsync(OperacionCreditoDolares.Otorgar);
        Assert.NotNull(otorgar);
        Assert.Contains("C-12", otorgar);

        // Cobrar no depende del criterio de contratos: sigue hasta la regla de habilitación/cotización (que acá no se consulta para otorgar).
        Assert.Null(CompuertaCreditosDolarizados.Evaluar(null, true, TheBuryProject.Models.Enums.EstadoCotizacionDolar.Vigente, 0, OperacionCreditoDolares.Cobrar, false,
            motivoCriterioContratos: "cerrado"));
        Assert.Equal("cerrado", CompuertaCreditosDolarizados.Evaluar(null, true, TheBuryProject.Models.Enums.EstadoCotizacionDolar.Vigente, 0, OperacionCreditoDolares.Otorgar, false,
            motivoCriterioContratos: "cerrado"));
    }

    // ===== T1: autorización =====

    [Fact]
    public async Task PorDefecto_LaInstalacionEstaCerrada_ParaTodo()
    {
        var servicio = Servicio();
        Assert.False(servicio.EsLaboratorio());
        Assert.False((await servicio.ObtenerEstadoAsync()).Autorizada);
        Assert.All(Capacidades, c => Assert.Equal(ReglaInstalacionDolares.MotivoNoAutorizada, servicio.MotivoDeBloqueo(c)));
        Assert.Equal(ReglaInstalacionDolares.MotivoNoAutorizada, new CompuertaInstalacionDolares(new EntornoDePrueba("Production")).MotivoDeBloqueo(_ctx));
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void ElEntornoNoAbreNada_SinAutorizacionExplicita(string entorno) =>
        Assert.Equal(ReglaInstalacionDolares.MotivoNoAutorizada,
            new CompuertaInstalacionDolares(new EntornoDePrueba(entorno)).MotivoDeBloqueo(_ctx));

    [Fact]
    public async Task SoloUnSuperAdminAutoriza_YSinSuPermisoNoCambiaNada()
    {
        var sinRol = Servicio(usuario: new UsuarioDePrueba("vendedor", superAdmin: false));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sinRol.AutorizarAsync("Motivo válido", true));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sinRol.RevocarAsync("Motivo válido"));

        Assert.False((await EstadoEnBaseAsync()).Autorizada);
        Assert.Empty(_auditoria.Eventos);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    public async Task Autorizar_ExigeMotivo(string motivo)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Servicio().AutorizarAsync(motivo, true));
        Assert.False((await EstadoEnBaseAsync()).Autorizada);
    }

    [Fact]
    public async Task Autorizar_ExigeLaDeclaracionDeAprobaciones_YUnMotivoAcotado()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Servicio().AutorizarAsync("Motivo válido", declaraAprobaciones: false));
        await Assert.ThrowsAsync<ArgumentException>(() => Servicio().AutorizarAsync(new string('x', 301), true));
        Assert.False((await EstadoEnBaseAsync()).Autorizada);
        Assert.Empty(_auditoria.Eventos);
    }

    [Fact]
    public async Task Autorizar_GuardaQuienYCuando_Audita_YAbreLasOperacionesNuevas()
    {
        var antes = DateTime.UtcNow.AddSeconds(-1);
        await Servicio().AutorizarAsync("Activación aprobada por el propietario", true);

        var estado = await EstadoEnBaseAsync();
        Assert.True(estado.Autorizada);
        Assert.Equal("super.admin", estado.CambiadaPor);
        Assert.True(estado.CambiadaUtc >= antes);
        Assert.Equal(estado.CambiadaUtc, estado.PrimeraAutorizacionUtc);

        var evento = Assert.Single(_auditoria.Eventos);
        Assert.Equal((InstalacionDolares.ModuloAuditoria, InstalacionDolares.AccionAutorizar), (evento.Modulo, evento.Accion));
        Assert.Contains("Activación aprobada por el propietario", evento.Detalle);
        Assert.Contains("criterio fiscal, contable o legal pendiente", evento.Detalle);

        Assert.All(Capacidades, c => Assert.Null(Servicio().MotivoDeBloqueo(c)));
        Assert.Null(new CompuertaInstalacionDolares(new EntornoDePrueba("Production")).MotivoDeBloqueo(_ctx));
    }

    [Fact]
    public async Task Autorizar_DosVeces_NoDuplicaLaAuditoria_NiCambiaQuienLaDio()
    {
        await Servicio().AutorizarAsync("Primera autorización", true);
        var primera = await EstadoEnBaseAsync();
        await Servicio(usuario: new UsuarioDePrueba("otro.admin", true)).AutorizarAsync("Segunda autorización", true);

        Assert.Single(_auditoria.Eventos);
        Assert.Equal(primera, await EstadoEnBaseAsync());
    }

    [Fact]
    public async Task Revocar_CierraLoNuevo_ConservaLaPrimeraAutorizacion_YSigueCobrandoLoYaOtorgado()
    {
        await Servicio().AutorizarAsync("Activación aprobada", true);
        var autorizada = await EstadoEnBaseAsync();
        await Servicio().RevocarAsync("Se suspende hasta nueva decisión");

        var estado = await EstadoEnBaseAsync();
        Assert.False(estado.Autorizada);
        Assert.Equal(autorizada.PrimeraAutorizacionUtc, estado.PrimeraAutorizacionUtc);
        Assert.Equal(["AutorizacionInstalacionDolares", "RevocacionInstalacionDolares"], _auditoria.Eventos.Select(e => e.Accion).ToArray());

        var servicio = Servicio();
        Assert.Equal(ReglaInstalacionDolares.MotivoRevocada, servicio.MotivoDeBloqueo(CapacidadDolares.OperarEnDolares));
        Assert.Equal(ReglaInstalacionDolares.MotivoRevocada, servicio.MotivoDeBloqueo(CapacidadDolares.OtorgarCredito));
        Assert.Null(servicio.MotivoDeBloqueo(CapacidadDolares.CobrarCredito));
        Assert.NotNull(new CompuertaInstalacionDolares(new EntornoDePrueba("Production")).MotivoDeBloqueo(_ctx));
        Assert.Null(new CompuertaInstalacionDolares(new EntornoDePrueba("Production")).MotivoDeBloqueoCobroCredito(_ctx));
    }

    [Fact]
    public async Task Revocar_SiNuncaSeAutorizo_NoHaceNada()
    {
        await Servicio().RevocarAsync("Sin efecto");
        Assert.Empty(_auditoria.Eventos);
        Assert.Null((await EstadoEnBaseAsync()).PrimeraAutorizacionUtc);
    }

    [Fact]
    public async Task LaAutorizacionSoloSeEscribeDesdeElServicio_UnGuardadoDirectoSeRechaza()
    {
        var config = await _ctx.ConfiguracionesMoneda.FirstAsync();
        config.InstalacionDolaresAutorizada = true;

        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => _ctx.SaveChangesAsync());

        _ctx.ChangeTracker.Clear();
        Assert.False((await EstadoEnBaseAsync()).Autorizada);
    }

    [Fact]
    public async Task UnGuardadoComunDeLaConfiguracionMonetaria_NoSeVeAfectadoPorLaBarrera()
    {
        var config = await _ctx.ConfiguracionesMoneda.FirstAsync();
        config.FrecuenciaMinutos = 240;
        await _ctx.SaveChangesAsync();   // no toca la autorización

        Assert.Equal(240, (await _ctx.ConfiguracionesMoneda.AsNoTracking().FirstAsync()).FrecuenciaMinutos);
    }

    [Fact]
    public async Task SiLaBaseNoRespondeOFaltaLaFila_LaInstalacionQuedaCerrada()
    {
        _ctx.ConfiguracionesMoneda.RemoveRange(_ctx.ConfiguracionesMoneda);
        await _ctx.SaveChangesAsync();
        Assert.Equal(EstadoAutorizacionDolares.Cerrada, InstalacionDolares.LeerEstado(_ctx));

        using var rota = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite("DataSource=:memory:").Options);   // sin esquema
        Assert.Equal(EstadoAutorizacionDolares.Cerrada, InstalacionDolares.LeerEstado(rota));
        Assert.Equal(ReglaInstalacionDolares.MotivoNoAutorizada, new CompuertaInstalacionDolares(new EntornoDePrueba("Production")).MotivoDeBloqueo(rota));
    }

    // ===== dobles =====

    private sealed class EntornoDePrueba(string nombre) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = nombre;
        public string ApplicationName { get; set; } = "pruebas";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    internal sealed class UsuarioDePrueba(string nombre, bool superAdmin) : ICurrentUserService
    {
        public string GetUsername() => nombre;
        public string GetUserId() => nombre;
        public bool IsAuthenticated() => true;
        public string? GetEmail() => null;
        public bool IsInRole(string role) => superAdmin && role == Roles.SuperAdmin;
        public bool HasPermission(string modulo, string accion) => superAdmin;
        public string? GetIpAddress() => null;
    }

    private sealed class AuditoriaEnMemoria : ISeguridadAuditoriaService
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

    /// <summary>Si la compuerta la consulta, la prueba falla: el criterio de contratos se decide antes de leer cotizaciones.</summary>
    private sealed class CotizacionesQueNoSeConsultan : IDolarCotizacionService
    {
        private static NotSupportedException No() => new("No se debía consultar la cotización.");
        public Task<EstadoDolar> ObtenerEstadoAsync(CancellationToken cancellationToken = default) => throw No();
        public Task<PaginaHistorialDolar> ObtenerHistorialAsync(TipoDolar? tipo, int pagina, CancellationToken cancellationToken = default) => throw No();
        public Task<IReadOnlyList<DolarActualizacionIntento>> ObtenerIntentosAsync(int cantidad, CancellationToken cancellationToken = default) => throw No();
        public Task<ResultadoOperacionDolar> ActualizarAsync(DisparadorActualizacionDolar disparador, string usuario, CancellationToken cancellationToken = default) => throw No();
        public Task<ResultadoOperacionDolar?> ActualizarSiCorrespondeAsync(CancellationToken cancellationToken = default) => throw No();
        public Task<ResultadoOperacionDolar> CargarManualAsync(CargaManualDolar carga, string usuario, CancellationToken cancellationToken = default) => throw No();
        public Task<ResultadoOperacionDolar> FinalizarManualAsync(int cotizacionId, string usuario, CancellationToken cancellationToken = default) => throw No();
        public Task<ResultadoOperacionDolar> ConfirmarRechazadaAsync(int intentoId, string usuario, CancellationToken cancellationToken = default) => throw No();
        public Task<ResultadoOperacionDolar> GuardarConfiguracionAsync(ConfiguracionMonedaCambios cambios, CancellationToken cancellationToken = default) => throw No();
    }
}
