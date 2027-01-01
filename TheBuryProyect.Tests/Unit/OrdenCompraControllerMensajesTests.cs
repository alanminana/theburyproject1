using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Controllers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

/// <summary>GLOB-05: mensajes de eliminación, recepción y cambio de estado de órdenes de compra (sin caracteres rotos, con el número).</summary>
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

    // P-32 (tanda 2 de Proveedores): los mensajes nombran la orden, en voseo y sin «exitosamente». Para el número, el controlador lee
    // la orden antes de actuar: el stub la devuelve en GetByIdAsync y responde el resto según el método.
    private const string Numero = "OC-2026-0903";

    private static Task<OrdenCompra?> LaOrden(EstadoOrdenCompra estado = EstadoOrdenCompra.Borrador) =>
        Task.FromResult<OrdenCompra?>(new OrdenCompra { Id = 7, Numero = Numero, Estado = estado });

    private static Func<string, object?> ConLaOrden(string metodo, object? respuesta, EstadoOrdenCompra estado = EstadoOrdenCompra.Borrador) =>
        nombre => nombre == nameof(IOrdenCompraService.GetByIdAsync) ? LaOrden(estado) : nombre == metodo ? respuesta : null;

    [Fact]
    public async Task DeleteConfirmed_Eliminada_NombraLaOrdenYVuelveAlListado()
    {
        var controller = Crear(ConLaOrden(nameof(IOrdenCompraService.DeleteAsync), Task.FromResult(true)));

        var result = await controller.DeleteConfirmed(7);

        Assert.Equal($"Se eliminó la orden {Numero}.", controller.TempData["Success"]);
        Assert.Null(controller.TempData["Error"]);
        Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(result).ActionName);
    }

    [Fact]
    public async Task DeleteConfirmed_ServicioDevuelveFalse_InformaErrorYVuelveAlListado()
    {
        var controller = Crear(ConLaOrden(nameof(IOrdenCompraService.DeleteAsync), Task.FromResult(false)));

        var result = await controller.DeleteConfirmed(7);

        Assert.Null(controller.TempData["Success"]);
        Assert.Equal("No se eliminó: la orden de compra no existe o ya había sido eliminada.", controller.TempData["Error"]);
        Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(result).ActionName);
    }

    [Theory]
    [InlineData(true, "No se puede eliminar una orden con cheques asociados")]
    [InlineData(false, "No se pudo eliminar la orden. Probá de nuevo en un momento.")]
    public async Task DeleteConfirmed_ServicioLanza_InformaErrorYVuelveALaConfirmacion(bool esReglaDeNegocio, string esperado)
    {
        var controller = Crear(ConLaOrden(nameof(IOrdenCompraService.DeleteAsync), Task.FromException<bool>(esReglaDeNegocio
            ? new InvalidOperationException(esperado)
            : new Exception("fallo interno"))));

        var result = await controller.DeleteConfirmed(7);

        Assert.Null(controller.TempData["Success"]);
        Assert.Equal(esperado, controller.TempData["Error"]);
        Assert.Equal("Delete", Assert.IsType<RedirectToActionResult>(result).ActionName);
    }

    // S-06: el aviso dice qué entró al stock.
    [Theory]
    [InlineData(false, EstadoOrdenCompra.Recibida, "Success", "Recibiste la mercadería de la orden OC-2026-0903: entró 1 unidad al stock y ya llegó todo.")]
    [InlineData(false, EstadoOrdenCompra.EnTransito, "Success", "Recibiste mercadería de la orden OC-2026-0903: entró 1 unidad al stock. Falta recibir el resto.")]
    [InlineData(true, EstadoOrdenCompra.EnTransito, "Error", "No se pudo registrar la recepción. Probá de nuevo en un momento.")]
    public async Task Recepcionar_Mensajes_NombranLaOrdenSinCaracteresRotos(bool falla, EstadoOrdenCompra queda, string clave, string esperado)
    {
        var controller = Crear(_ => falla
            ? Task.FromException<OrdenCompra>(new Exception("fallo interno"))
            : Task.FromResult(new OrdenCompra { Id = 7, Numero = Numero, Estado = queda }));

        await controller.Recepcionar(7, new byte[8], new List<RecepcionDetalleViewModel> { new() { CantidadARecepcionar = 1 } });

        Assert.Equal(esperado, controller.TempData[clave]);
        // Después de recibir, la ficha ofrece cargar la factura (si la orden no tiene y el usuario puede).
        Assert.Equal(falla ? null : true, controller.TempData["OfrecerFactura"]);
    }

    [Fact]
    public async Task Recepcionar_VariasUnidades_DiceCuantasEntraronAlStock()
    {
        var controller = Crear(_ => Task.FromResult(new OrdenCompra { Id = 7, Numero = Numero, Estado = EstadoOrdenCompra.EnTransito }));

        await controller.Recepcionar(7, new byte[8], new List<RecepcionDetalleViewModel>
        {
            new() { CantidadARecepcionar = 3 }, new() { CantidadARecepcionar = 0 }, new() { CantidadARecepcionar = 2 }
        });

        Assert.Equal("Recibiste mercadería de la orden OC-2026-0903: entraron 5 unidades al stock. Falta recibir el resto.", controller.TempData["Success"]);
    }

    [Theory]
    [InlineData(EstadoOrdenCompra.Confirmada, EstadoOrdenCompra.EnTransito, "La orden OC-2026-0903 quedó En tránsito.")]
    [InlineData(EstadoOrdenCompra.Borrador, EstadoOrdenCompra.Enviada, "La orden OC-2026-0903 quedó Enviada.")]
    public async Task CambiarEstado_Exito_NombraLaOrdenYElEstadoParaPersonas(EstadoOrdenCompra actual, EstadoOrdenCompra nuevo, string esperado)
    {
        // H-18: antes decía «Estado cambiado a EnTransito», el nombre interno del enum; P-32: ahora nombra la orden.
        var controller = Crear(ConLaOrden(nameof(IOrdenCompraService.CambiarEstadoAsync), Task.FromResult(true), actual));

        var result = await controller.CambiarEstado(7, nuevo);

        Assert.Equal(esperado, controller.TempData["Success"]);
        Assert.Null(controller.TempData["Error"]);
        Assert.Equal("Details", Assert.IsType<RedirectToActionResult>(result).ActionName);
    }

    [Fact]
    public async Task Recepcionar_Get_EstadoNoPermitido_SinCaracteresRotos()
    {
        var controller = Crear(_ => Task.FromResult<OrdenCompra?>(new OrdenCompra { Estado = EstadoOrdenCompra.Borrador }));

        await controller.Recepcionar(7);

        // A-2: también se reciben las enviadas.
        Assert.Equal("Solo se reciben órdenes enviadas, confirmadas o en tránsito.", controller.TempData["Error"]);
    }

    [Theory]
    [InlineData(EstadoOrdenCompra.Enviada)]
    [InlineData(EstadoOrdenCompra.Confirmada)]
    [InlineData(EstadoOrdenCompra.EnTransito)]
    public async Task Recepcionar_Get_DesdeEnviadaConfirmadaOEnTransito_AbreLaFichaSinError(EstadoOrdenCompra estado)
    {
        var controller = Crear(_ => Task.FromResult<OrdenCompra?>(new OrdenCompra { Estado = estado }));

        var result = await controller.Recepcionar(7);

        Assert.Null(controller.TempData["Error"]);
        Assert.Equal("Details", Assert.IsType<RedirectToActionResult>(result).ActionName);
    }
}
