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
    [InlineData("/CuentaPorPagar?SoloVencidos=true", "Volver a Facturas")]
    [InlineData("/CuentaPorPagar/EstadoCuenta?proveedorId=3", "Volver a la cuenta corriente")]
    [InlineData("/CuentaPorPagar/Detalle/4#pagos", "Volver al comprobante")]
    [InlineData("/Tesoreria?desde=2026-12-01", "Volver a Pagos hechos")]
    [InlineData("/Catalogo?buscar=lampara", "Volver a Inventario")]
    [InlineData("/Catalogo?buscar=lampara&tab=Alertas", "Volver a Alertas")]
    [InlineData("/Seguridad?tab=usuarios", "Volver a Usuarios")]
    [InlineData("/Seguridad/Index?tab=roles#lista", "Volver a Roles")]
    [InlineData("/Seguridad?tab=otra", "Volver a Seguridad")]
    [InlineData("/Credito/CuotasVencidas", "Volver a Cuotas vencidas")]
    [InlineData("/Devolucion/NotasCredito?clienteId=3", "Volver a Notas de crédito")]
    [InlineData("/Cliente?SearchTerm=perez", "Volver a Clientes")]
    [InlineData("/Cliente/Details/5", "Volver al cliente")]
    [InlineData("/Credito", "Volver a Créditos")]
    [InlineData("/Cotizacion/Listado?page=2", "Volver a Cotizaciones")]
    [InlineData("/Mora/ClientesMora", "Volver a Clientes en mora")]
    [InlineData("/ConfiguracionPago/MediosPago", "Volver a Medios de pago")]
    [InlineData("/Configuracion", "Volver a Configuración")]
    [InlineData("/Otra/Cosa", "Volver")]
    [InlineData("/", "Volver")]
    public void Texto_NombraElDestino(string url, string esperado) => Assert.Equal(esperado, VueltaAlLugar.Texto(url));

    [Theory]
    [InlineData("Cliente", "Index", true)]
    [InlineData("Cliente", null, true)]
    [InlineData("Cotizacion", "Listado", true)]
    [InlineData("Mora", "Alertas", true)]
    [InlineData("Caja", "Index", true)]
    [InlineData("Catalogo", "Index", true)]
    [InlineData("AlertaStock", "Index", true)]
    [InlineData("MercadoLibre", "Dashboard", true)]
    [InlineData("MercadoLibre", "Ordenes", true)]
    [InlineData("Ticket", "Index", true)]
    [InlineData("Cliente", "Details", false)]
    [InlineData("Venta", "Create", false)]
    [InlineData("MercadoLibre", "Orden", false)]
    [InlineData("Mora", "FichaCliente", false)]
    [InlineData(null, "Index", false)]
    public void EsPantallaPrincipal_LasDelMenuYLasPestanas(string? controlador, string? accion, bool esperado) =>
        Assert.Equal(esperado, NavegacionModulos.EsPantallaPrincipal(controlador, accion));

    [Theory]
    [InlineData("ConfiguracionPago", "MediosPago", true)]
    [InlineData("ConfiguracionMoneda", "Index", true)]
    [InlineData("CalidadDatos", "Index", true)]
    [InlineData("Configuracion", "Index", true)]
    [InlineData("DocumentosConfig", "PlantillaEdit", false)]
    [InlineData("CalidadDatos", "Corregir", false)]
    public void EsSeccion_LasDeConfiguracion(string controlador, string accion, bool esperado) =>
        Assert.Equal(esperado, NavegacionConfiguracion.EsSeccion(controlador, accion));

    [Fact]
    public void Madre_EsLaPestanaDelModuloQueElUsuarioVe()
    {
        var todo = Usuario("SuperAdmin");
        Assert.Equal(("Credito", "Créditos"), Nombre(NavegacionModulos.Madre(todo, "Credito")));
        Assert.Equal(("Cliente", "Clientes"), Nombre(NavegacionModulos.Madre(todo, "Cliente")));
        // Sin pestaña propia: la primera del módulo, con el nombre del módulo.
        Assert.Equal(("Catalogo", "Inventario"), Nombre(NavegacionModulos.Madre(todo, "Producto")));
        Assert.Null(NavegacionModulos.Madre(todo, "Seguridad"));
        // Sin permisos no hay adónde volver.
        Assert.Null(NavegacionModulos.Madre(Usuario(), "Credito"));
    }

    [Fact]
    public void Madre_DeConfiguracion_EsLaSeccionDelControlador()
    {
        Assert.Equal(("DocumentosConfig", "Documentos"), Nombre(NavegacionConfiguracion.Madre(Usuario("SuperAdmin"), "DocumentosConfig")));
        Assert.Null(NavegacionConfiguracion.Madre(Usuario("SuperAdmin"), "Cliente"));
    }

    private static (string, string)? Nombre((DestinoNav Destino, string Titulo)? madre) =>
        madre is { } m ? (m.Destino.Controlador, m.Titulo) : null;

    private static System.Security.Claims.ClaimsPrincipal Usuario(params string[] roles) =>
        new(new System.Security.Claims.ClaimsIdentity(
            roles.Select(r => new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, r))
                .Append(new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, "qa")),
            "Prueba"));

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
