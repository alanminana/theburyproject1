using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using TheBuryProject.Helpers;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// S-11 de Proveedores: la vuelta al lugar de origen acepta solo una dirección local y nombra el destino en «‹ Volver a …».
/// </summary>
public class VueltaAlLugarTests
{
    /// <summary>IsLocalUrl real (UrlHelperBase).</summary>
    private sealed class UrlDePrueba() : UrlHelperBase(new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()))
    {
        public override string? Action(UrlActionContext c) => null;
        public override string? RouteUrl(UrlRouteContext routeContext) => null;
    }

    private static readonly IUrlHelper Url = new UrlDePrueba();

    [Theory]
    [InlineData("/Proveedor?searchTerm=gomez&pagina=2", "Volver a Proveedores")]
    [InlineData("/Proveedor/Index?estado=inactivos", "Volver a Proveedores")]
    [InlineData("/Proveedor/Details/12", "Volver al proveedor")]
    [InlineData("/OrdenCompra?Estado=Enviada&ProveedorId=3", "Volver a las órdenes de compra")]
    [InlineData("/ordencompra/details/7", "Volver a la orden")]
    [InlineData("/CuentaPorPagar?SoloVencidos=true", "Volver a Cuentas por pagar")]
    [InlineData("/CuentaPorPagar/EstadoCuenta?proveedorId=3", "Volver a la cuenta corriente")]
    [InlineData("/CuentaPorPagar/Detalle/4#pagos", "Volver al comprobante")]
    [InlineData("/Tesoreria?desde=2026-12-01", "Volver a Tesorería")]
    [InlineData("/Catalogo?buscar=lampara", "Volver")]
    [InlineData("/", "Volver")]
    public void Texto_NombraElDestino(string url, string esperado) => Assert.Equal(esperado, VueltaAlLugar.Texto(url));

    [Theory]
    [InlineData("https://otro.sitio/Proveedor")]
    [InlineData("//otro.sitio/Proveedor")]
    [InlineData("/\\otro.sitio")]
    [InlineData("javascript:alert(1)")]
    [InlineData("")]
    [InlineData(null)]
    public void Vuelta_SinDireccionLocal_NoDaEnlace(string? returnUrl) => Assert.Null(Url.Vuelta(returnUrl));

    [Fact]
    public void Vuelta_ConDireccionLocal_LaConservaConSusFiltros_YAceptaOtroTexto()
    {
        var vuelta = Url.Vuelta("/OrdenCompra?Estado=Enviada&searchTerm=sur&page=2");
        Assert.NotNull(vuelta);
        Assert.Equal("/OrdenCompra?Estado=Enviada&searchTerm=sur&page=2", vuelta!.Url);
        Assert.Equal("Volver a las órdenes de compra", vuelta.Texto);

        Assert.Equal("Volver a la orden OC-2026-0903", Url.Vuelta("/OrdenCompra/Details/7", "Volver a la orden OC-2026-0903")!.Texto);
    }
}
