using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Controllers;
using TheBuryProject.Filters;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// PUN-ML10-G: contrato de permisos/antiforgery y comportamiento de
/// MantenimientoController (recálculo global de scoring). Operación de máximo privilegio: sólo
/// SuperAdmin (permiso configuracion.recalcularscoringglobal, excluido del grant en bloque de Admin
/// en RolesPermisosSeeder — ver ese archivo).
/// </summary>
public class MantenimientoControllerTests
{
    [Fact]
    public void Controller_RequierePermisoDeMaximoPrivilegio()
    {
        var permiso = Assert.Single(
            typeof(MantenimientoController).GetCustomAttributes<PermisoRequeridoAttribute>());

        Assert.Equal("configuracion", permiso.Modulo);
        Assert.Equal("recalcularscoringglobal", permiso.Accion);
    }

    [Fact]
    public void RecalcularScoringGlobal_EsPostConAntiforgery()
    {
        var endpoint = typeof(MantenimientoController).GetMethod(nameof(MantenimientoController.RecalcularScoringGlobal));

        Assert.NotNull(endpoint);
        Assert.NotNull(endpoint!.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(endpoint.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }

    [Fact]
    public void ScoringGlobal_EsGet()
    {
        var endpoint = typeof(MantenimientoController).GetMethod(nameof(MantenimientoController.ScoringGlobal));

        Assert.NotNull(endpoint);
        Assert.NotNull(endpoint!.GetCustomAttribute<HttpGetAttribute>());
    }

    private static MantenimientoController CrearController(RecordingScoringService servicio)
    {
        var controller = new MantenimientoController(
            servicio, new StubCurrentUserService("admin.superadmin"), NullLogger<MantenimientoController>.Instance);
        var httpContext = new DefaultHttpContext();
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        controller.TempData = new TempDataDictionary(httpContext, new InMemoryTempDataProvider());
        return controller;
    }

    [Fact]
    public async Task RecalcularScoringGlobal_Preview_InvocaServicioConPreviewTrueYNoAuditaOrigenManual()
    {
        var servicio = new RecordingScoringService();
        var controller = CrearController(servicio);

        var result = await controller.RecalcularScoringGlobal(preview: true, cancellationToken: default);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.NotNull(servicio.UltimasOpciones);
        Assert.True(servicio.UltimasOpciones!.Preview);
        Assert.Equal("admin.superadmin", servicio.UltimasOpciones.RegistradoPor);
        // «Aplicar» se habilita con lo que encontró la vista previa.
        Assert.Equal(1, controller.TempData["RecalculoGlobalPorAplicar"]);
    }

    [Fact]
    public async Task RecalcularScoringGlobal_Ejecucion_InvocaServicioConPreviewFalse()
    {
        var servicio = new RecordingScoringService();
        var controller = CrearController(servicio);

        var result = await controller.RecalcularScoringGlobal(preview: false, cancellationToken: default);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.False(servicio.UltimasOpciones!.Preview);
        // Después de aplicar, «Aplicar» vuelve a pedir una vista previa.
        Assert.False(controller.TempData.ContainsKey("RecalculoGlobalPorAplicar"));
    }

    [Fact]
    public async Task RecalcularScoringGlobal_PropagaCancellationTokenAlServicio()
    {
        var servicio = new RecordingScoringService();
        var controller = CrearController(servicio);
        using var cts = new CancellationTokenSource();

        await controller.RecalcularScoringGlobal(preview: false, cancellationToken: cts.Token);

        Assert.Equal(cts.Token, servicio.UltimoToken);
    }

    // DEF-25: el tono sale de las cifras que devuelve el servicio.
    [Theory]
    [InlineData(3, 2, 1, 0, false, "success")]
    [InlineData(0, 0, 0, 0, false, "success")]
    [InlineData(3, 1, 1, 1, false, "warning")]
    [InlineData(2, 2, 0, 0, true, "warning")]
    [InlineData(3, 0, 0, 3, false, "error")]
    [InlineData(1, 0, 0, 1, true, "error")]
    public void DescribirResultado_DistingueExitoParcialYFalloTotal(
        int examinados, int recalculados, int sinCambios, int fallidos, bool interrumpido, string tono)
    {
        var (tonoReal, mensaje) = MantenimientoController.DescribirResultado(new RecalculoGlobalScoringResultado
        {
            Examinados = examinados,
            Recalculados = recalculados,
            SinCambios = sinCambios,
            Fallidos = fallidos,
            Interrumpido = interrumpido
        });

        Assert.Equal(tono, tonoReal);
        Assert.Contains($"{examinados} cliente", mensaje);
        Assert.Contains($"{recalculados} cambi", mensaje);
        Assert.Contains($"{sinCambios} qued", mensaje);
        Assert.Equal(fallidos > 0, mensaje.Contains($"{fallidos} no se pud"));
        // Solo un resultado sin fallos dice que quedó al día.
        Assert.Equal(tono == "success", mensaje.StartsWith("Listo"));
    }

    // Mirar no guarda: el resultado lo dice siempre, y nunca se lee como si los puntajes ya hubieran cambiado.
    [Theory]
    [InlineData(2, 1, 1, 0, "success", "Así quedaría. 2 clientes revisados: 1 cambiaría de puntaje, 1 quedaría igual. Todavía no se guardó nada.")]
    [InlineData(2, 0, 2, 0, "success", "No hay puntajes para cambiar. 2 clientes revisados: 0 cambiarían de puntaje, 2 quedarían igual. Todavía no se guardó nada.")]
    [InlineData(4, 2, 1, 1, "warning", "Faltaron clientes. 4 clientes revisados: 2 cambiarían de puntaje, 1 quedaría igual, 1 no se pudo calcular. Todavía no se guardó nada.")]
    public void DescribirResultado_VistaPrevia_AclaraQueNoSeGuardoNada(
        int examinados, int recalculados, int sinCambios, int fallidos, string tono, string esperado)
    {
        var (tonoReal, mensaje) = MantenimientoController.DescribirResultado(new RecalculoGlobalScoringResultado
        {
            Preview = true,
            Examinados = examinados,
            Recalculados = recalculados,
            SinCambios = sinCambios,
            Fallidos = fallidos
        });

        Assert.Equal(tono, tonoReal);
        Assert.Equal(esperado, mensaje);
    }

    // DF-9: al aplicar es todo o nada. Si se deshizo, el mensaje no muestra cifras como si hubieran quedado guardadas.
    [Theory]
    [InlineData(3, 1, 0, 1, true)]  // un cliente falló a mitad
    [InlineData(2, 2, 0, 0, true)]  // se canceló a mitad
    [InlineData(5, 4, 1, 0, false)] // falló la confirmación al final
    public void DescribirResultado_Revertido_DiceQueNoSeGuardoNingunPuntaje(
        int examinados, int recalculados, int sinCambios, int fallidos, bool interrumpido)
    {
        var (tono, mensaje) = MantenimientoController.DescribirResultado(new RecalculoGlobalScoringResultado
        {
            Examinados = examinados,
            Recalculados = recalculados,
            SinCambios = sinCambios,
            Fallidos = fallidos,
            Interrumpido = interrumpido,
            Revertido = true
        });

        Assert.Equal("error", tono);
        Assert.Equal("No se guardó ningún puntaje: el recálculo no pudo terminar y se deshizo todo. Probá de nuevo.", mensaje);
    }

    private sealed class RecordingScoringService : IClienteScoringService
    {
        public RecalculoGlobalScoringOpciones? UltimasOpciones { get; private set; }
        public CancellationToken UltimoToken { get; private set; }

        public Task<ConfiguracionScoringCliente> GetConfiguracionAsync(CancellationToken ct = default) =>
            throw new System.NotImplementedException();

        public Task<ClienteScoringResultado?> RecalcularAsync(int clienteId, CancellationToken ct = default) =>
            throw new System.NotImplementedException();

        public Task<ClienteScoringResultado?> RecalcularYAuditarAsync(
            int clienteId, string origen, string? observacion = null, string? registradoPor = null, CancellationToken ct = default) =>
            throw new System.NotImplementedException();

        public Task<RecalculoGlobalScoringResultado> RecalcularTodosAsync(
            RecalculoGlobalScoringOpciones opciones, CancellationToken ct = default)
        {
            UltimasOpciones = opciones;
            UltimoToken = ct;
            return Task.FromResult(new RecalculoGlobalScoringResultado
            {
                Examinados = 2,
                Recalculados = 1,
                SinCambios = 1,
                Fallidos = 0,
                Preview = opciones.Preview
            });
        }
    }

    private sealed class StubCurrentUserService : ICurrentUserService
    {
        private readonly string _username;
        public StubCurrentUserService(string username) => _username = username;

        public string GetUsername() => _username;
        public string GetUserId() => "1";
        public bool IsAuthenticated() => true;
        public string? GetEmail() => null;
        public bool IsInRole(string role) => role == "SuperAdmin";
        public bool HasPermission(string modulo, string accion) => true;
        public string? GetIpAddress() => null;
    }

    private sealed class InMemoryTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values)
        {
        }
    }
}
