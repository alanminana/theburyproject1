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
/// Tanda de permisos de dólares (2026-12-19): sin la autorización general de la instalación (A10), las operaciones en dólares las gobiernan los permisos
/// del usuario (caja.dolares, ventas.pactardolares) y los criterios fiscales, contables y legales pendientes siguen cerrando fuera del laboratorio
/// sin que ningún permiso los abra. Cancelar un crédito en dólares («anular») nunca depende de C-12, de la habilitación ni de la cotización.
/// </summary>
public sealed class CriteriosYPermisosDolaresTests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private readonly AppDbContext _ctx;

    public CriteriosYPermisosDolaresTests()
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

    private static readonly CriterioPendienteDolares[] Criterios = Enum.GetValues<CriterioPendienteDolares>();

    // ===== Criterios pendientes =====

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

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    [InlineData("Staging")]
    public void Criterios_FueraDelLaboratorio_SiguenCerrados_EnCualquierEntorno(string entorno)
    {
        // SQLite nunca es laboratorio (el laboratorio exige SQL Server LocalDB con una base de la lista cerrada).
        var criterios = new CriteriosDolares(new EntornoDePrueba(entorno), _ctx);

        Assert.False(criterios.EsLaboratorio());
        Assert.All(Criterios, c => Assert.NotNull(criterios.MotivoCriterioPendiente(c)));
    }

    [Fact]
    public void Criterios_NingunPermisoLosAbre_ElMotivoLoDice()
    {
        var motivo = new CriteriosDolares(new EntornoDePrueba("Production"), _ctx)
            .MotivoCriterioPendiente(CriterioPendienteDolares.FacturacionDeVentasEnDolares);

        Assert.NotNull(motivo);
        Assert.Contains("Ningún permiso de usuario lo habilita", motivo);
    }

    // ===== Permisos del usuario =====

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void PermisosDelUsuario_CadaPermisoDecideSoloLoSuyo(bool caja, bool pactar)
    {
        var permisos = new PermisosDolaresUsuario(new UsuarioConPermisos(
            caja ? "caja.dolares" : null, pactar ? "ventas.pactardolares" : null));

        Assert.Equal(caja ? null : PermisosDolares.MotivoSinCajaDolares, permisos.MotivoSinCajaDolares());
        Assert.Equal(pactar ? null : PermisosDolares.MotivoSinPactarDolares, permisos.MotivoSinPactarDolares());
    }

    [Fact]
    public void PermisosDelUsuario_PermisosVecinosNoAlcanzan()
    {
        // caja.movements o ventas.confirm no habilitan operar ni pactar en dólares: hace falta el permiso propio.
        var permisos = new PermisosDolaresUsuario(new UsuarioConPermisos("caja.movements", "caja.open", "ventas.confirm", "ventas.create", "moneda.view"));

        Assert.NotNull(permisos.MotivoSinCajaDolares());
        Assert.NotNull(permisos.MotivoSinPactarDolares());
    }

    // ===== Compuerta de créditos =====

    [Fact]
    public async Task CompuertaDeCreditos_Otorgar_FueraDelLaboratorioSigueCerradaPorContratos_YCobrarNo()
    {
        var compuerta = new CompuertaCreditosDolarizados(new EntornoDePrueba("Production"), new CotizacionesQueNoSeConsultan(), _ctx);

        var otorgar = await compuerta.MotivoDeBloqueoAsync(OperacionCreditoDolares.Otorgar);
        Assert.NotNull(otorgar);
        Assert.Contains("C-12", otorgar);

        // Cobrar no depende del criterio de contratos: sigue hasta la regla de habilitación/cotización.
        Assert.Null(CompuertaCreditosDolarizados.Evaluar(true, EstadoCotizacionDolar.Vigente, 0, OperacionCreditoDolares.Cobrar, false,
            motivoCriterioContratos: "cerrado"));
        Assert.Equal("cerrado", CompuertaCreditosDolarizados.Evaluar(true, EstadoCotizacionDolar.Vigente, 0, OperacionCreditoDolares.Otorgar, false,
            motivoCriterioContratos: "cerrado"));
    }

    [Theory]
    [InlineData(false, EstadoCotizacionDolar.SinCotizacion)]
    [InlineData(false, EstadoCotizacionDolar.Desactualizada)]
    [InlineData(true, EstadoCotizacionDolar.Vigente)]
    public void CompuertaDeCreditos_Anular_NoDependeDeLaHabilitacionNiDeLaCotizacionNiDeContratos(bool habilitado, EstadoCotizacionDolar estado) =>
        Assert.Null(CompuertaCreditosDolarizados.Evaluar(habilitado, estado, 0, OperacionCreditoDolares.Anular, false, motivoCriterioContratos: "cerrado"));

    [Fact]
    public void CompuertaDeCreditos_Anular_SoloLaFrenanLosLectoresDeDeudaPendientes() =>
        Assert.Equal(CompuertaCreditosDolarizados.MotivoLectoresPendientes,
            CompuertaCreditosDolarizados.Evaluar(true, EstadoCotizacionDolar.Vigente, 1, OperacionCreditoDolares.Anular));

    [Fact]
    public async Task CompuertaDeCreditos_Anular_FueraDelLaboratorio_NoConsultaLaCotizacion_YQuedaAutorizada()
    {
        var compuerta = new CompuertaCreditosDolarizados(new EntornoDePrueba("Production"), new CotizacionesQueNoSeConsultan(), _ctx);

        Assert.Null(await compuerta.MotivoDeBloqueoAsync(OperacionCreditoDolares.Anular));
        await compuerta.AutorizarAsync(OperacionCreditoDolares.Anular);
        Assert.Equal(OperacionCreditoDolares.Anular, _ctx.OperacionAutorizada);
    }

    [Fact]
    public async Task CompuertaDeCreditos_PideUnaSolaOperacion()
    {
        var compuerta = new CompuertaCreditosDolarizados(new EntornoDePrueba("Production"), new CotizacionesQueNoSeConsultan(), _ctx);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            compuerta.MotivoDeBloqueoAsync(OperacionCreditoDolares.Anular | OperacionCreditoDolares.Otorgar));
    }

    [Fact]
    public async Task UnGuardadoDeLaConfiguracionMonetaria_NoDependeDeLaAutorizacionRetirada()
    {
        var config = await _ctx.ConfiguracionesMoneda.FirstAsync();
        config.FrecuenciaMinutos = 240;
        await _ctx.SaveChangesAsync();

        Assert.Equal(240, (await _ctx.ConfiguracionesMoneda.AsNoTracking().FirstAsync()).FrecuenciaMinutos);
    }

    // ===== dobles =====

    private sealed class EntornoDePrueba(string nombre) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = nombre;
        public string ApplicationName { get; set; } = "pruebas";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private sealed class UsuarioConPermisos(params string?[] permisos) : ICurrentUserService
    {
        public string GetUsername() => "usuario";
        public string GetUserId() => "usuario";
        public bool IsAuthenticated() => true;
        public string? GetEmail() => null;
        public bool IsInRole(string role) => false;
        public bool HasPermission(string modulo, string accion) => permisos.Contains($"{modulo}.{accion}");
        public string? GetIpAddress() => null;
    }

    /// <summary>Si la compuerta la consulta, la prueba falla.</summary>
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
