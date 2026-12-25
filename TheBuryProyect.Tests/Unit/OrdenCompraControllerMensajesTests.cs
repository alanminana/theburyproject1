using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Controllers;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

/// <summary>GLOB-05: mensajes de eliminación y recepción de órdenes de compra.</summary>
public class OrdenCompraControllerMensajesTests
{
    public class ServicioStub : DispatchProxy
    {
        public Func<string, object?> Respuesta { get; set; } = _ => null;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Respuesta(targetMethod!.Name);
    }

    private static OrdenCompraController Crear(Func<string, object?> respuesta)
    {
        var servicio = DispatchProxy.Create<IOrdenCompraService, ServicioStub>();
        ((ServicioStub)(object)servicio).Respuesta = respuesta;

        return new OrdenCompraController(servicio, null!, null!, null!, null!, NullLogger<OrdenCompraController>.Instance)
        {
            TempData = new TempDataDictionary(new DefaultHttpContext(), new TempDataStub())
        };
    }

    private sealed class TempDataStub : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    [Fact]
    public async Task DeleteConfirmed_Eliminada_InformaExitoYVuelveAlListado()
    {
        var controller = Crear(_ => Task.FromResult(true));

        var result = await controller.DeleteConfirmed(7);

        Assert.Equal("Orden de compra eliminada exitosamente", controller.TempData["Success"]);
        Assert.Null(controller.TempData["Error"]);
        Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(result).ActionName);
    }

    [Fact]
    public async Task DeleteConfirmed_ServicioDevuelveFalse_InformaErrorYVuelveAlListado()
    {
        var controller = Crear(_ => Task.FromResult(false));

        var result = await controller.DeleteConfirmed(7);

        Assert.Null(controller.TempData["Success"]);
        Assert.Equal("No se eliminó: la orden de compra no existe o ya había sido eliminada.", controller.TempData["Error"]);
        Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(result).ActionName);
    }

    [Theory]
    [InlineData(true, "No se puede eliminar una orden con cheques asociados")]
    [InlineData(false, "Error al eliminar la orden de compra")]
    public async Task DeleteConfirmed_ServicioLanza_InformaErrorYVuelveALaConfirmacion(bool esReglaDeNegocio, string esperado)
    {
        var controller = Crear(_ => Task.FromException<bool>(esReglaDeNegocio
            ? new InvalidOperationException(esperado)
            : new Exception("fallo interno")));

        var result = await controller.DeleteConfirmed(7);

        Assert.Null(controller.TempData["Success"]);
        Assert.Equal(esperado, controller.TempData["Error"]);
        Assert.Equal("Delete", Assert.IsType<RedirectToActionResult>(result).ActionName);
    }

    [Theory]
    [InlineData(false, "Success", "Mercadería recepcionada exitosamente")]
    [InlineData(true, "Error", "Error al recepcionar mercadería")]
    public async Task Recepcionar_Mensajes_SinCaracteresRotos(bool falla, string clave, string esperado)
    {
        var controller = Crear(_ => falla
            ? Task.FromException<TheBuryProject.Models.Entities.OrdenCompra>(new Exception("fallo interno"))
            : Task.FromResult<TheBuryProject.Models.Entities.OrdenCompra>(null!));

        await controller.Recepcionar(7, new byte[8], new List<RecepcionDetalleViewModel> { new() { CantidadARecepcionar = 1 } });

        Assert.Equal(esperado, controller.TempData[clave]);
    }

    [Theory]
    [InlineData(TheBuryProject.Models.Enums.EstadoOrdenCompra.EnTransito, "Estado cambiado a En tránsito exitosamente")]
    [InlineData(TheBuryProject.Models.Enums.EstadoOrdenCompra.Enviada, "Estado cambiado a Enviada exitosamente")]
    public async Task CambiarEstado_Exito_NombraElEstadoParaPersonas(TheBuryProject.Models.Enums.EstadoOrdenCompra nuevo, string esperado)
    {
        // H-18: antes decía «Estado cambiado a EnTransito», el nombre interno del enum.
        var controller = Crear(metodo => metodo == nameof(IOrdenCompraService.CambiarEstadoAsync) ? Task.FromResult(true) : null);

        var result = await controller.CambiarEstado(7, nuevo);

        Assert.Equal(esperado, controller.TempData["Success"]);
        Assert.Null(controller.TempData["Error"]);
        Assert.Equal("Details", Assert.IsType<RedirectToActionResult>(result).ActionName);
    }

    [Fact]
    public async Task Recepcionar_Get_EstadoNoPermitido_SinCaracteresRotos()
    {
        var controller = Crear(_ => Task.FromResult<TheBuryProject.Models.Entities.OrdenCompra?>(
            new TheBuryProject.Models.Entities.OrdenCompra
            {
                Estado = TheBuryProject.Models.Enums.EstadoOrdenCompra.Borrador
            }));

        await controller.Recepcionar(7);

        Assert.Equal("Solo se pueden recepcionar órdenes confirmadas o en tránsito", controller.TempData["Error"]);
    }
}
