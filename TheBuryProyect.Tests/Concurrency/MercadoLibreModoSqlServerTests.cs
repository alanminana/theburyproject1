using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

/// <summary>
/// Control del modo real de Mercado Libre sobre SQL Server real (rowversion que rota en cada UPDATE, transacciones y ExecuteUpdate
/// verdaderos). Cada «usuario» trabaja con su propio contexto, su propio UserManager y su propio servicio, como dos peticiones
/// simultáneas. Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL con catálogo «qa_fin_conc*», y la matriz
/// QA_FIN_CONC_RCSI (0/1) del workflow. Datos sintéticos; nada llama a Mercado Libre.
/// </summary>
public sealed class MercadoLibreModoSqlServerFixture : IAsyncLifetime
{
    private static readonly ConcGateInterceptor Compuerta = new();
    private string _master = string.Empty;
    private string _catalogo = string.Empty;

    public string? Cadena { get; private set; }

    /// <summary>true si el catálogo quedó con READ_COMMITTED_SNAPSHOT ON (leído de sys.databases).</summary>
    public bool RcsiActivo { get; private set; }

    public async Task InitializeAsync()
    {
        if (ConcEnv.SkipReason() != null) return;
        var b = new SqlConnectionStringBuilder(ConcEnv.ConnectionString!);
        _catalogo = b.InitialCatalog + "_mlmodo";
        if (!_catalogo.StartsWith("qa_fin_conc", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Catálogo fuera de la zona autorizada: " + _catalogo);
        b.InitialCatalog = _catalogo;
        Cadena = b.ConnectionString;
        b.InitialCatalog = "master";
        _master = b.ConnectionString;

        // Como ConcSqlHostFixture: el catálogo se crea en master y hereda el modo de aislamiento que pidió el runner, antes de migrar.
        await EnMasterAsync($"IF DB_ID(N'{_catalogo}') IS NOT NULL BEGIN ALTER DATABASE [{_catalogo}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_catalogo}]; END; CREATE DATABASE [{_catalogo}];");
        var rcsiPedido = Environment.GetEnvironmentVariable("QA_FIN_CONC_RCSI") == "1";
        if (rcsiPedido)
            await EnMasterAsync($"ALTER DATABASE [{_catalogo}] SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;");
        await using (var c = new SqlConnection(_master))
        {
            await c.OpenAsync();
            await using var cmd = new SqlCommand("SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = @n", c);
            cmd.Parameters.AddWithValue("@n", _catalogo);
            RcsiActivo = (bool)(await cmd.ExecuteScalarAsync())!;
        }
        if (RcsiActivo != rcsiPedido)
            throw new InvalidOperationException($"READ_COMMITTED_SNAPSHOT de {_catalogo} es {(RcsiActivo ? "ON" : "OFF")} y se pidió {(rcsiPedido ? "ON" : "OFF")}.");

        await using var ctx = Nuevo();
        await ctx.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (Cadena is null) return;
        SqlConnection.ClearAllPools();
        await EnMasterAsync($"IF DB_ID(N'{_catalogo}') IS NOT NULL BEGIN ALTER DATABASE [{_catalogo}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_catalogo}]; END;");
    }

    public AppDbContext Nuevo() => new(Opciones());

    /// <summary>Con la compuerta del harness (<see cref="ConcGateInterceptor"/>): solo detiene la operación que fijó su plan.</summary>
    public DbContextOptions<AppDbContext> Opciones() =>
        new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Cadena!).AddInterceptors(Compuerta).Options;

    private async Task EnMasterAsync(string sql)
    {
        await using var c = new SqlConnection(_master);
        await c.OpenAsync();
        await using var cmd = new SqlCommand(sql, c) { CommandTimeout = 120 };
        await cmd.ExecuteNonQueryAsync();
    }
}

public sealed class MercadoLibreModoSqlServerTests(MercadoLibreModoSqlServerFixture fx) : IClassFixture<MercadoLibreModoSqlServerFixture>
{
    private const string Clave = "Clave-QA-sintetica-1";
    private const long MeliUserId = 990000789;

    private sealed class Fabrica(DbContextOptions<AppDbContext> opciones) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(opciones);
    }

    private sealed class Usuario(string id, string nombre) : ICurrentUserService
    {
        public string GetUsername() => nombre;
        public string GetUserId() => id;
        public bool IsAuthenticated() => true;
        public string? GetEmail() => null;
        public bool IsInRole(string role) => false;
        public bool HasPermission(string modulo, string accion) => modulo == "mercadolibre" && accion is "realmode" or "config";
        public string? GetIpAddress() => "127.0.0.1";
    }

    private sealed class SinNotificaciones : INotificacionService
    {
        public Task CrearNotificacionParaRolAsync(string rol, TipoNotificacion tipo, string titulo, string mensaje,
            string? url = null, PrioridadNotificacion prioridad = PrioridadNotificacion.Media) => Task.CompletedTask;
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

    private sealed record Sesion(AppDbContext Ctx, MercadoLibreModoService Servicio, UserManager<ApplicationUser> Usuarios) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Usuarios.Dispose();
            await Ctx.DisposeAsync();
        }
    }

    private static UserManager<ApplicationUser> Usuarios(AppDbContext ctx)
    {
        var identidad = new IdentityOptions();
        identidad.Lockout.MaxFailedAccessAttempts = 5;
        identidad.Lockout.AllowedForNewUsers = true;
        return new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser>(ctx), Options.Create(identidad), new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(), Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
    }

    private MercadoLibreConfiguracionService Configuracion() =>
        new(new Fabrica(fx.Opciones()), NullLogger<MercadoLibreConfiguracionService>.Instance);

    private Sesion Abrir(string userId, string nombre)
    {
        var ctx = fx.Nuevo();
        var usuario = new Usuario(userId, nombre);
        var usuarios = Usuarios(ctx);
        var servicio = new MercadoLibreModoService(
            ctx, Configuracion(), usuario, new SeguridadAuditoriaService(ctx, usuario, NullLogger<SeguridadAuditoriaService>.Instance),
            new SinNotificaciones(), usuarios,
            Options.Create(new MercadoLibreOptions { ClientId = "cliente-qa", ClientSecret = "secreto-qa", RedirectUri = "https://qa.invalid/cb" }),
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["MercadoLibre:Webhook:Enabled"] = "true" }).Build(),
            NullLogger<MercadoLibreModoService>.Instance);
        return new Sesion(ctx, servicio, usuarios);
    }

    /// <summary>Base limpia: una cuenta sintética lista para activar, la configuración en simulación y dos usuarios con contraseña.</summary>
    private async Task<(string A, string B)> RestablecerAsync()
    {
        await using (var ctx = fx.Nuevo())
        {
            await ctx.MercadoLibreSyncLogs.ExecuteDeleteAsync();
            await ctx.SeguridadEventosAuditoria.Where(e => e.Modulo == "mercadolibre").ExecuteDeleteAsync();
            await ctx.MercadoLibreConfiguraciones.ExecuteDeleteAsync();
            await ctx.MercadoLibreWebhookEvents.ExecuteDeleteAsync();
            await ctx.MercadoLibreOrders.IgnoreQueryFilters().ExecuteDeleteAsync();
            await ctx.MercadoLibreAccounts.IgnoreQueryFilters().ExecuteDeleteAsync();
            ctx.MercadoLibreAccounts.Add(new MercadoLibreAccount
            {
                MeliUserId = MeliUserId, Nickname = "TIENDA_QA_SQL", SiteId = "MLA",
                AccessTokenEncrypted = "token-sintetico", RefreshTokenEncrypted = "refresh-sintetico",
                AccessTokenExpiresAtUtc = DateTime.UtcNow.AddHours(5), Activa = true,
                UltimaPruebaConexionUtc = DateTime.UtcNow.AddMinutes(-5), UltimaPruebaConexionOk = true
            });
            ctx.MercadoLibreWebhookEvents.Add(new MercadoLibreWebhookEvent
            {
                Topic = "orders_v2", Resource = "/orders/1", MeliUserId = MeliUserId, RawBody = "{}", RecibidoUtc = DateTime.UtcNow.AddDays(-1), Procesado = true
            });
            await ctx.SaveChangesAsync();
        }
        await Configuracion().GetAsync();

        return (await UsuarioAsync("modo.a"), await UsuarioAsync("modo.b"));
    }

    private async Task<string> UsuarioAsync(string nombre)
    {
        await using var ctx = fx.Nuevo();
        using var usuarios = Usuarios(ctx);
        var existente = await usuarios.FindByNameAsync(nombre);
        if (existente is not null)
        {
            await usuarios.SetLockoutEndDateAsync(existente, null);
            await usuarios.ResetAccessFailedCountAsync(existente);
            return existente.Id;
        }
        var usuario = new ApplicationUser { UserName = nombre, Email = $"{nombre}@qa.invalid", EmailConfirmed = true, Activo = true };
        Assert.True((await usuarios.CreateAsync(usuario, Clave)).Succeeded);
        return usuario.Id;
    }

    private static ActivarModoRealViewModel Solicitud(MercadoLibreModoRealViewModel vista) => new()
    {
        Motivo = "Prueba de concurrencia sintética",
        Confirmacion = "MODO REAL",
        Contrasena = Clave,
        DeclaraRespaldo = true, DeclaraAutorizacion = true, DeclaraLectura = true, DeclaraWebhook = true,
        AdvertenciasLeidas = vista.Advertencias.Select(a => a.Codigo).ToList(),
        RowVersion = vista.RowVersion
    };

    private async Task<(bool ModoSimulacion, decimal? Margen, List<string> Eventos, int Lineas)> EstadoAsync()
    {
        await using var ctx = fx.Nuevo();
        var config = await ctx.MercadoLibreConfiguraciones.AsNoTracking().OrderBy(c => c.Id).FirstAsync();
        var eventos = await ctx.SeguridadEventosAuditoria.AsNoTracking()
            .Where(e => e.Modulo == "mercadolibre" && (e.Accion == MercadoLibreModoService.AccionActivar || e.Accion == MercadoLibreModoService.AccionVolver))
            .OrderBy(e => e.Id).Select(e => e.Accion).ToListAsync();
        var lineas = await ctx.MercadoLibreSyncLogs.AsNoTracking().CountAsync(l => l.Operacion == MercadoLibreModoService.OperacionCambioModo);
        return (config.ModoSimulacion, config.MargenMinimoPorcentaje, eventos, lineas);
    }

    private static async Task<T[]> EnParaleloAsync<T>(params Func<Task<T>>[] operaciones)
    {
        var inicio = new TaskCompletionSource();
        var tareas = operaciones.Select(async op => { await inicio.Task; return await op(); }).ToList();
        inicio.SetResult();
        return await Task.WhenAll(tareas);
    }

    [SqlServerConcFact]
    public async Task DosActivacionesConLaMismaVistaPrevia_SoloUnaCambiaElModoYSeAuditaUnaVez()
    {
        var (a, b) = await RestablecerAsync();
        await using var sa = Abrir(a, "modo.a");
        await using var sb = Abrir(b, "modo.b");
        var vista = await sa.Servicio.ObtenerVistaPreviaAsync();

        var resultados = await EnParaleloAsync(
            () => sa.Servicio.ActivarModoRealAsync(Solicitud(vista)),
            () => sb.Servicio.ActivarModoRealAsync(Solicitud(vista)));

        Assert.Single(resultados, r => r.Cambio);
        var estado = await EstadoAsync();
        Assert.False(estado.ModoSimulacion);
        Assert.Equal(new[] { MercadoLibreModoService.AccionActivar }, estado.Eventos);
        Assert.Equal(1, estado.Lineas);
    }

    [SqlServerConcFact]
    public async Task DosVueltasASimulacionALaVez_SoloUnaSeAplicaYSeAuditaUnaVez()
    {
        var (a, b) = await RestablecerAsync();
        await using (var activar = Abrir(a, "modo.a"))
            Assert.True((await activar.Servicio.ActivarModoRealAsync(Solicitud(await activar.Servicio.ObtenerVistaPreviaAsync()))).Cambio);

        await using var sa = Abrir(a, "modo.a");
        await using var sb = Abrir(b, "modo.b");
        var resultados = await EnParaleloAsync(
            () => sa.Servicio.VolverASimulacionAsync("Botón de pánico A"),
            () => sb.Servicio.VolverASimulacionAsync("Botón de pánico B"));

        Assert.All(resultados, r => Assert.True(r.Exitoso));
        Assert.Single(resultados, r => r.Cambio);
        var estado = await EstadoAsync();
        Assert.True(estado.ModoSimulacion);
        Assert.Equal(new[] { MercadoLibreModoService.AccionActivar, MercadoLibreModoService.AccionVolver }, estado.Eventos);
        Assert.Equal(2, estado.Lineas);
    }

    [SqlServerConcFact]
    public async Task ActivarYVolverALaVez_ElModoFinalCoincideConElUltimoEventoAuditado()
    {
        var (a, b) = await RestablecerAsync();
        await using var sa = Abrir(a, "modo.a");
        await using var sb = Abrir(b, "modo.b");
        var vista = await sa.Servicio.ObtenerVistaPreviaAsync();

        var resultados = await EnParaleloAsync(
            () => sa.Servicio.ActivarModoRealAsync(Solicitud(vista)),
            () => sb.Servicio.VolverASimulacionAsync("Vuelta simultánea"));

        Assert.True(resultados[0].Cambio, resultados[0].Mensaje);   // nadie más tocó la versión: activar siempre entra
        var estado = await EstadoAsync();
        // Volver entra solo si llegó después de la activación; si llegó antes, no había nada que revertir. Sin estados intermedios.
        var esperado = resultados[1].Cambio
            ? new[] { MercadoLibreModoService.AccionActivar, MercadoLibreModoService.AccionVolver }
            : new[] { MercadoLibreModoService.AccionActivar };
        Assert.Equal(esperado, estado.Eventos);
        Assert.Equal(resultados[1].Cambio, estado.ModoSimulacion);
        Assert.Equal(esperado.Length, estado.Lineas);
    }

    [SqlServerConcFact]
    public async Task ActivarYGuardarConLaMismaVersion_GanaUnoYElOtroNoPisaNada()
    {
        var (a, _) = await RestablecerAsync();
        var configuracion = Configuracion();
        var formulario = await configuracion.GetViewModelAsync();
        formulario.MargenMinimoPorcentaje = 12m;
        await using var sa = Abrir(a, "modo.a");
        var vista = await sa.Servicio.ObtenerVistaPreviaAsync();
        Assert.Equal(formulario.RowVersion, vista.RowVersion);

        var resultados = await EnParaleloAsync(
            async () => (await sa.Servicio.ActivarModoRealAsync(Solicitud(vista))).Cambio,
            async () =>
            {
                try { await configuracion.GuardarAsync(formulario, "otro.usuario"); return true; }
                catch (InvalidOperationException ex) when (ex.Message == MercadoLibreConfiguracionService.MensajeConcurrenciaGuardar) { return false; }
            });

        Assert.Single(resultados, r => r);
        var estado = await EstadoAsync();
        if (resultados[0])
        {
            Assert.False(estado.ModoSimulacion);
            Assert.Null(estado.Margen);
            Assert.Equal(new[] { MercadoLibreModoService.AccionActivar }, estado.Eventos);
        }
        else
        {
            Assert.True(estado.ModoSimulacion);
            Assert.Equal(12m, estado.Margen);
            Assert.Empty(estado.Eventos);
        }
    }

    [SqlServerConcFact]
    public async Task VolverYGuardarConUnFormularioViejo_VolverSiempreEntraYGuardarNoRestituyeElModoReal()
    {
        var (a, b) = await RestablecerAsync();
        await using (var activar = Abrir(a, "modo.a"))
            Assert.True((await activar.Servicio.ActivarModoRealAsync(Solicitud(await activar.Servicio.ObtenerVistaPreviaAsync()))).Cambio);
        var configuracion = Configuracion();
        var formulario = await configuracion.GetViewModelAsync();   // abierto en modo real
        formulario.MargenMinimoPorcentaje = 8m;
        await using var sb = Abrir(b, "modo.b");

        var resultados = await EnParaleloAsync(
            async () => (await sb.Servicio.VolverASimulacionAsync("Pánico con un formulario abierto")).Cambio,
            async () =>
            {
                try { await configuracion.GuardarAsync(formulario, "otro.usuario"); return true; }
                catch (InvalidOperationException ex) when (ex.Message == MercadoLibreConfiguracionService.MensajeConcurrenciaGuardar) { return false; }
            });

        Assert.True(resultados[0]);
        var estado = await EstadoAsync();
        Assert.True(estado.ModoSimulacion);
        Assert.Equal(resultados[1] ? 8m : null, estado.Margen);
        Assert.Equal(new[] { MercadoLibreModoService.AccionActivar, MercadoLibreModoService.AccionVolver }, estado.Eventos);
    }

    [SqlServerConcFact]
    public void ElCatalogoCorreConElModoDeAislamientoPedido() =>
        Assert.Equal(Environment.GetEnvironmentVariable("QA_FIN_CONC_RCSI") == "1", fx.RcsiActivo);

    /// <summary>ML-03: en SQL Server la vuelta a simulación (ExecuteUpdate) rota el rowversion; un Guardar abierto antes no pisa nada.</summary>
    [SqlServerConcFact]
    public async Task GuardarConUnFormularioAbiertoAntesDeVolver_SeRechazaConElAvisoDeConcurrencia()
    {
        var (a, b) = await RestablecerAsync();
        await using (var activar = Abrir(a, "modo.a"))
            Assert.True((await activar.Servicio.ActivarModoRealAsync(Solicitud(await activar.Servicio.ObtenerVistaPreviaAsync()))).Cambio);
        var configuracion = Configuracion();
        var formulario = await configuracion.GetViewModelAsync();   // abierto en modo real
        formulario.MargenMinimoPorcentaje = 9m;
        await using (var sb = Abrir(b, "modo.b"))
            Assert.True((await sb.Servicio.VolverASimulacionAsync("Vuelta antes de que el otro guarde")).Cambio);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => configuracion.GuardarAsync(formulario, "otro.usuario"));

        Assert.Equal(MercadoLibreConfiguracionService.MensajeConcurrenciaGuardar, error.Message);
        var estado = await EstadoAsync();
        Assert.True(estado.ModoSimulacion);
        Assert.Null(estado.Margen);
    }

    /// <summary>
    /// ML-01, orden 1: la venta se asigna a la orden operativa simulada (sin confirmar) antes de que la activación cuente P6. La activación
    /// espera ese lock, ve la venta y se rechaza por P6: nunca «activado con P6 violado».
    /// </summary>
    [SqlServerConcFact]
    public async Task VentaAsignadaSinConfirmarAntesDeContarP6_LaActivacionEsperaYSeRechazaPorP6()
    {
        var (a, _) = await RestablecerAsync();
        var (ordenId, ventaId) = await SembrarOrdenSimuladaYVentaAsync();
        await using var sa = Abrir(a, "modo.a");
        var vista = await sa.Servicio.ObtenerVistaPreviaAsync();
        Assert.Contains(vista.Advertencias, w => w.Codigo == "A2");   // la orden todavía no tiene venta

        await using var ctxVenta = fx.Nuevo();
        await using var txVenta = await ctxVenta.Database.BeginTransactionAsync();   // READ COMMITTED, como CrearVentaInternaAsync
        var orden = await ctxVenta.MercadoLibreOrders.SingleAsync(o => o.Id == ordenId);
        orden.VentaId = ventaId;
        orden.EstadoInterno = MercadoLibreOrderEstadoInterno.VentaCreada;
        await ctxVenta.SaveChangesAsync();
        var sesionVenta = await ctxVenta.Database.SqlQuery<int>($"SELECT CAST(@@SPID AS int) AS [Value]").SingleAsync();

        var activacion = Task.Run(() => sa.Servicio.ActivarModoRealAsync(Solicitud(vista)));
        var espero = await QuedaBloqueadaPorAsync(activacion, sesionVenta);
        await txVenta.CommitAsync();
        var resultado = await activacion;

        Assert.True(espero, "la activación debía esperar la venta sin confirmar");
        Assert.False(resultado.Exitoso);
        Assert.Contains("P6", resultado.Mensaje);
        var estado = await EstadoAsync();
        Assert.True(estado.ModoSimulacion);
        Assert.Empty(estado.Eventos);
        Assert.Equal(0, estado.Lineas);
        Assert.Contains("prerrequisitos sin cumplir: P6", await UltimoRechazoAsync());
    }

    /// <summary>
    /// ML-01, orden 2: la activación ya contó P6 (sin ventas) y está por guardar. La asignación de la venta espera el commit de la activación,
    /// así que ocurre ya en modo real: la activación auditó «P1-P6 cumplidos» con razón y la orden varada queda a la vista en Configuración y en
    /// el Panel. Con READ COMMITTED, la venta se confirmaba en el medio y la activación guardaba igual.
    /// </summary>
    [SqlServerConcFact]
    public async Task ActivacionDetenidaTrasContarP6_LaVentaEsperaYQuedaAvisadaEnModoReal()
    {
        var (a, _) = await RestablecerAsync();
        var (ordenId, ventaId) = await SembrarOrdenSimuladaYVentaAsync();
        await using var sa = Abrir(a, "modo.a");
        var vista = await sa.Servicio.ObtenerVistaPreviaAsync();

        var plan = new GatePlan("antes-de-guardar-el-modo", sql => sql.Contains("UPDATE [MercadoLibreConfiguraciones]", StringComparison.Ordinal));
        var activacion = Task.Run(async () =>
        {
            ConcGateInterceptor.Plan.Value = plan;
            try { return await sa.Servicio.ActivarModoRealAsync(Solicitud(vista)); }
            finally { ConcGateInterceptor.Plan.Value = null; }
        });
        var llego = await Task.WhenAny(plan.Reached.Task, activacion, Task.Delay(TimeSpan.FromSeconds(30))) == plan.Reached.Task;
        Assert.True(llego, "la activación debía llegar a guardar: " + string.Join(" | ", plan.Trace));

        var venta = Task.Run(async () =>
        {
            await using var ctx = fx.Nuevo();
            await using var tx = await ctx.Database.BeginTransactionAsync();
            var orden = await ctx.MercadoLibreOrders.SingleAsync(o => o.Id == ordenId);
            orden.VentaId = ventaId;
            orden.EstadoInterno = MercadoLibreOrderEstadoInterno.VentaCreada;
            await ctx.SaveChangesAsync();
            await tx.CommitAsync();
        });
        var espero = await QuedaBloqueadaPorAsync(venta, plan.Spid);
        plan.Release.TrySetResult();
        var resultado = await activacion;
        await venta;

        Assert.True(espero, "la venta debía esperar el commit de la activación");
        Assert.True(resultado.Cambio, resultado.Mensaje);
        var estado = await EstadoAsync();
        Assert.False(estado.ModoSimulacion);
        Assert.Equal(new[] { MercadoLibreModoService.AccionActivar }, estado.Eventos);

        await using (var lectura = Abrir(a, "modo.a"))
            Assert.Equal(1, (await lectura.Servicio.ObtenerEstadoAsync()).OrdenesSimuladasSinResolver);
        var panel = await new MercadoLibreDashboardService(new Fabrica(fx.Opciones()), Configuracion(),
            NullLogger<MercadoLibreDashboardService>.Instance).GetDashboardAsync();
        Assert.Contains(panel.Alertas, x => x.Titulo == "Órdenes simuladas sin resolver" && x.Contador == 1);
    }

    /// <summary>Una orden operativa simulada SIN venta (A2) y una venta ya confirmada, lista para asignársela.</summary>
    private async Task<(int OrdenId, int VentaId)> SembrarOrdenSimuladaYVentaAsync()
    {
        await using var ctx = fx.Nuevo();
        var sufijo = Guid.NewGuid().ToString("N")[..8];
        var cliente = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = "ML" + sufijo, Nombre = "Mercado", Apellido = "Libre QA", Telefono = "0", Domicilio = "QA 123"
        };
        ctx.Clientes.Add(cliente);
        await ctx.SaveChangesAsync();
        var venta = new Venta
        {
            ClienteId = cliente.Id, Numero = "VML" + sufijo, Estado = EstadoVenta.Confirmada, TipoPago = TipoPago.Efectivo,
            Total = 1210m, Subtotal = 1210m, FechaVenta = DateTime.UtcNow
        };
        ctx.Ventas.Add(venta);
        var cuentaId = await ctx.MercadoLibreAccounts.Where(x => x.MeliUserId == MeliUserId).Select(x => x.Id).SingleAsync();
        var orden = new MercadoLibreOrder
        {
            AccountId = cuentaId, MeliOrderId = Random.Shared.NextInt64(1_000_000, long.MaxValue), Status = "paid", TotalAmount = 1210m,
            FechaCreacionUtc = DateTime.UtcNow.AddHours(-1), EstadoInterno = MercadoLibreOrderEstadoInterno.Importada,
            RawJson = "{\"simuladaOperativaLocal\":true}"
        };
        ctx.MercadoLibreOrders.Add(orden);
        await ctx.SaveChangesAsync();
        return (orden.Id, venta.Id);
    }

    /// <summary>true si la operación quedó esperando un lock de la sesión indicada (se observa en el motor, no con una espera fija).</summary>
    private async Task<bool> QuedaBloqueadaPorAsync(Task operacion, int sesion)
    {
        var limite = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < limite)
        {
            if (operacion.IsCompleted) return false;
            await using var cn = new SqlConnection(fx.Cadena);
            await cn.OpenAsync();
            await using var cmd = new SqlCommand(
                "SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id = @s AND database_id = DB_ID()", cn);
            cmd.Parameters.AddWithValue("@s", sesion);
            if ((int)(await cmd.ExecuteScalarAsync())! > 0) return true;
            await Task.Delay(100);
        }
        return false;
    }

    private async Task<string?> UltimoRechazoAsync()
    {
        await using var ctx = fx.Nuevo();
        return await ctx.SeguridadEventosAuditoria.AsNoTracking()
            .Where(e => e.Modulo == "mercadolibre" && e.Accion == MercadoLibreModoService.AccionRechazo)
            .OrderByDescending(e => e.Id).Select(e => e.Detalle).FirstOrDefaultAsync();
    }
}
