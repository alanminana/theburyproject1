using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Filters;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Reglas de <see cref="RegistroAccionesFilter"/> que no se ven desde una pantalla (revisión de seguridad 2026-12-31): un cambio que
/// escribió se anota aunque la acción termine mal (nadie lo oculta mandando un dato inválido); las filas de la propia auditoría no
/// cuentan como cambio; el id es el que devuelve el servidor; y un evento de otro módulo no reemplaza al de la acción.
/// </summary>
public sealed class RegistroAccionesFilterTests : IDisposable
{
    private readonly SqliteConnection _conexion = new("DataSource=:memory:");
    private readonly DbContextOptions<AppDbContext> _opciones;
    private readonly AuditoriaFalsa _auditoria = new();

    public RegistroAccionesFilterTests()
    {
        _conexion.Open();
        _opciones = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options;
        using var db = new AppDbContext(_opciones);
        db.Database.EnsureCreated();
    }

    public void Dispose() => _conexion.Dispose();

    private async Task<ActionExecutedContext> EjecutarAsync(
        Func<AppDbContext, Task<IActionResult>> accion, Action<ActionContext>? preparar = null,
        IDictionary<string, object?>? argumentos = null, string controlador = "Marca", string nombre = "CreateAjax",
        RouteData? ruta = null)
    {
        var servicios = new ServiceCollection().AddSingleton<ISeguridadAuditoriaService>(_auditoria).BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = servicios };
        http.Request.Method = HttpMethods.Post;
        http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "cajero1")], "Prueba"));
        var descriptor = new ControllerActionDescriptor { ControllerName = controlador, ActionName = nombre };
        var actionContext = new ActionContext(http, ruta ?? new RouteData(), descriptor);
        preparar?.Invoke(actionContext);

        var antes = new ActionExecutingContext(actionContext, [], argumentos ?? new Dictionary<string, object?>(), new object());
        var filtro = new RegistroAccionesFilter(_auditoria, servicios.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<RegistroAccionesFilter>.Instance);

        ActionExecutedContext? despues = null;
        await filtro.OnActionExecutionAsync(antes, async () =>
        {
            await using var db = new AppDbContext(_opciones);
            despues = new ActionExecutedContext(actionContext, [], antes.Controller) { Result = await accion(db) };
            return despues;
        });
        return despues!;
    }

    private static async Task GuardarMarcaAsync(AppDbContext db)
    {
        var codigo = "M" + Guid.NewGuid().ToString("N")[..8];
        db.Marcas.Add(new Marca { Codigo = codigo, Nombre = "Marca " + codigo });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task SiEscribioYLaValidacionFallo_IgualQueda_YElDetalleLoDice()
    {
        await EjecutarAsync(async db =>
        {
            await GuardarMarcaAsync(db);
            return new JsonResult(new { success = true });
        }, contexto => contexto.ModelState.AddModelError("extra", "valor inválido"));

        var evento = Assert.Single(_auditoria.Registrados);
        Assert.Equal("Inventario", evento.Modulo);
        Assert.StartsWith("Terminó con un error", evento.Detalle);
    }

    [Fact]
    public async Task SiSoloEscribioLaPropiaAuditoria_NoEsUnCambio()
    {
        await EjecutarAsync(async db =>
        {
            db.SeguridadEventosAuditoria.Add(new SeguridadEventoAuditoria
            {
                UsuarioId = "u-0001", UsuarioNombre = "cajero1", Modulo = "Seguridad", Accion = "Denegado", Entidad = "Marca"
            });
            await db.SaveChangesAsync();
            return new ForbidResult();
        });

        Assert.Empty(_auditoria.Registrados);
    }

    [Fact]
    public async Task SiNoEscribioNada_NoQueda_AunqueDigaQueSalioBien()
    {
        await EjecutarAsync(_ => Task.FromResult<IActionResult>(new JsonResult(new { success = true, message = "Eliminada" })));

        Assert.Empty(_auditoria.Registrados);
    }

    [Fact]
    public async Task EnUnAlta_ElIdEsElQueDevuelveElServidor_NuncaElDelFormulario()
    {
        var modeloMandado = new { Id = 999 };
        await EjecutarAsync(async db =>
        {
            await GuardarMarcaAsync(db);
            return new RedirectToActionResult("Details", null, new { id = 5 });
        }, argumentos: new Dictionary<string, object?> { ["modelo"] = modeloMandado }, nombre: "Create");
        Assert.Equal("Marca 5", Assert.Single(_auditoria.Registrados).Entidad);

        // Vuelve al listado sin id: queda sin id, no con el que mandó el formulario.
        _auditoria.Registrados.Clear();
        await EjecutarAsync(async db =>
        {
            await GuardarMarcaAsync(db);
            return new RedirectToActionResult("Index", null, null);
        }, argumentos: new Dictionary<string, object?> { ["modelo"] = modeloMandado }, nombre: "Create");
        Assert.Equal("Marca", Assert.Single(_auditoria.Registrados).Entidad);
    }

    [Fact]
    public async Task ElIdDeLaDireccion_NoSeUsaSiLaAccionNoLoRecibe()
    {
        // POST /Marca/EditAjax/999 con un formulario que trae Id = 5: la acción solo usa el formulario y devuelve el 5.
        var ruta = new RouteData();
        ruta.Values["id"] = "999";
        await EjecutarAsync(async db =>
        {
            await GuardarMarcaAsync(db);
            return new JsonResult(new { success = true, id = 5 });
        }, argumentos: new Dictionary<string, object?> { ["modelo"] = new { Id = 5 } }, nombre: "EditAjax", ruta: ruta);

        Assert.Equal("Marca 5", Assert.Single(_auditoria.Registrados).Entidad);
    }

    [Fact]
    public async Task ElIdQueRecibioLaAccion_GanaALaRedireccion_YUnaReferenciaVaConSuNombre()
    {
        await EjecutarAsync(async db =>
        {
            await GuardarMarcaAsync(db);
            return new RedirectToActionResult("Details", null, new { id = 9 });
        }, argumentos: new Dictionary<string, object?> { ["id"] = 5 }, nombre: "Edit");
        Assert.Equal("Marca 5", Assert.Single(_auditoria.Registrados).Entidad);

        _auditoria.Registrados.Clear();
        await EjecutarAsync(async db =>
        {
            await GuardarMarcaAsync(db);
            return new RedirectToActionResult("Details", null, new { id = 12 });
        }, argumentos: new Dictionary<string, object?> { ["alertaId"] = 7 }, controlador: "Mora", nombre: "ResolverAlerta");
        Assert.Equal("Cobranza 12 (alerta 7)", Assert.Single(_auditoria.Registrados).Entidad);
    }

    [Fact]
    public async Task UnEventoDeOtroModulo_NoReemplazaAlDeLaAccion()
    {
        _auditoria.ModulosConEvento.Add("Documentos");
        await EjecutarAsync(async db =>
        {
            await GuardarMarcaAsync(db);
            return new JsonResult(new { success = true });
        });
        Assert.Single(_auditoria.Registrados);

        _auditoria.Registrados.Clear();
        _auditoria.ModulosConEvento.Add("Inventario");
        await EjecutarAsync(async db =>
        {
            await GuardarMarcaAsync(db);
            return new JsonResult(new { success = true });
        });
        Assert.Empty(_auditoria.Registrados);
    }

    private sealed class AuditoriaFalsa : ISeguridadAuditoriaService
    {
        public List<SeguridadEventoAuditoria> Registrados { get; } = [];
        public HashSet<string> ModulosConEvento { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Task<bool> RegistroEventoDelModuloAsync(string modulo) => Task.FromResult(ModulosConEvento.Contains(modulo));

        public Task RegistrarEventoAsync(string modulo, string accion, string entidad, string? detalle = null)
        {
            Registrados.Add(new SeguridadEventoAuditoria { Modulo = modulo, Accion = accion, Entidad = entidad, Detalle = detalle });
            return Task.CompletedTask;
        }

        public void AgregarEvento(string modulo, string accion, string entidad, string? detalle = null) =>
            throw new NotSupportedException();

        public Task<AuditoriaQueryResult> ConsultarEventosAsync(string? usuario = null, string? modulo = null, string? accion = null,
            DateOnly? desde = null, DateOnly? hasta = null, int skip = 0, int? take = null) => throw new NotSupportedException();
    }
}
