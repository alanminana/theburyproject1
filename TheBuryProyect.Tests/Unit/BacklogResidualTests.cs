using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Controllers;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Backlog residual: los errores inesperados de Documentos no llegan al usuario con su texto técnico
/// (DEF-08) y los formularios opcionales de Devolución son desplegables (DEF-10).
/// </summary>
public class BacklogResidualTests
{
    private const string Tecnico = "SqlException: Cannot open database 'TheBury' on server srv-01";

    /// <summary>Stub de cualquier interfaz: cada llamada devuelve el valor por defecto o lanza la excepción dada.</summary>
    public class Stub<T> : DispatchProxy where T : class
    {
        private Func<MethodInfo, object?> _responder = _ => null;

        public static T Con(Func<MethodInfo, object?> responder)
        {
            var proxy = Create<T, Stub<T>>();
            ((Stub<T>)(object)proxy)._responder = responder;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => _responder(targetMethod!);
    }

    private static DocumentoClienteController Controller(Exception error)
    {
        var servicio = Stub<IDocumentoClienteService>.Con(metodo =>
            metodo.Name is nameof(IDocumentoClienteService.UploadAsync)
                or nameof(IDocumentoClienteService.VerificarBatchAsync)
                or nameof(IDocumentoClienteService.RechazarBatchAsync)
                ? throw error
                : null);
        var controller = new DocumentoClienteController(
            servicio,
            Stub<IVentaService>.Con(_ => null),
            Stub<ICurrentUserService>.Con(_ => "qa"),
            NullLogger<DocumentoClienteController>.Instance,
            Stub<IDocumentacionService>.Con(_ => null),
            Stub<IClienteLookupService>.Con(_ => null));
        var http = new DefaultHttpContext();
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        controller.TempData = new TempDataDictionary(http, Stub<ITempDataProvider>.Con(_ => null));
        controller.Url = Stub<IUrlHelper>.Con(metodo => metodo.ReturnType == typeof(bool) ? false : null);
        return controller;
    }

    private static async Task<string> MensajeAlSubir(Exception error)
    {
        var controller = Controller(error);
        var archivo = new FormFile(new MemoryStream(new byte[] { 1 }), 0, 1, "Archivo", "a.pdf");
        await controller.Upload(new DocumentoClienteViewModel { ClienteId = 1, Archivo = archivo }, returnToDetails: true);
        return Assert.IsType<string>(controller.TempData["Error"]);
    }

    [Fact]
    public async Task Upload_ErrorInesperado_NoExponeElDetalleTecnico()
    {
        var mensaje = await MensajeAlSubir(new InvalidOperationException(Tecnico));

        Assert.DoesNotContain("Sql", mensaje);
        Assert.StartsWith("No se pudo subir el documento", mensaje);
    }

    [Fact]
    public async Task Upload_MensajeDelServicioParaElUsuario_SeConserva()
    {
        var error = new InvalidOperationException("El documento a reemplazar no existe o pertenece a otro cliente");
        error.Data[DocumentoClienteService.MensajeParaUsuario] = true;

        Assert.Equal(error.Message, await MensajeAlSubir(error));
    }

    [Fact]
    public async Task Upload_ObservacionesDemasiadoLargas_InformaElLimite()
    {
        // La validación es lo primero que hace el servicio: no llega a usar ninguna dependencia.
        var servicio = new DocumentoClienteService(null!, null!, NullLogger<DocumentoClienteService>.Instance, null!);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            servicio.UploadAsync(new DocumentoClienteViewModel { Observaciones = new string('a', 1001) }));

        Assert.Equal("Las observaciones no pueden superar los 1000 caracteres.", await MensajeAlSubir(error));
    }

    [Fact]
    public async Task AccionesPorLote_ErrorInesperado_NoExponenElDetalleTecnico()
    {
        var controller = Controller(new InvalidOperationException(Tecnico));
        var pedido = new BatchDocumentosRequest { Ids = new List<int> { 1 }, Motivo = "ilegible" };

        foreach (var resultado in new[] { await controller.VerificarBatch(pedido), await controller.RechazarBatch(pedido) })
        {
            var respuesta = Assert.IsType<ObjectResult>(resultado);
            Assert.Equal(StatusCodes.Status500InternalServerError, respuesta.StatusCode);
            Assert.DoesNotContain("Sql", Assert.IsType<BatchDocumentosResponse>(respuesta.Value).Message);
        }
    }

    [Theory]
    [InlineData("<details data-devolucion-rma-desplegable open=\"@dev.RequiereRMA\">", "asp-action=\"CrearRMA\"")]
    [InlineData("<details data-devolucion-ncf-desplegable>", "asp-action=\"VincularNcFiscal\"")]
    public void Devolucion_FormularioOpcional_QuedaDentroDeUnDesplegable(string apertura, string formulario)
    {
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(raiz.FullName, "TheBuryProyect.csproj"))) raiz = raiz.Parent!;
        var vista = File.ReadAllText(Path.Combine(raiz.FullName, "Views", "Devolucion", "Detalles.cshtml"));

        var inicio = vista.IndexOf(apertura, StringComparison.Ordinal);
        Assert.True(inicio >= 0);
        var desplegable = vista[inicio..vista.IndexOf("</details>", inicio, StringComparison.Ordinal)];
        Assert.Contains(formulario, desplegable);
    }
}
