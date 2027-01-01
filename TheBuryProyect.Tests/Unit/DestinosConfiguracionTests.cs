using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// B-9: «Configurar…» junto a un rechazo por configuración faltante. El enlace existe solo si el usuario puede guardar en el destino, lleva al
/// lugar exacto (pantalla y ancla) y vuelve solo a una dirección local. La nota en TempData queda atada al mensaje que acompaña.
/// </summary>
public class DestinosConfiguracionTests
{
    private static ClaimsPrincipal Con(params string[] permisos) =>
        new(new ClaimsIdentity(permisos.Select(p => new Claim("Permission", p)), "test"));

    private static readonly ClaimsPrincipal SuperAdmin = new(new ClaimsIdentity([new Claim(ClaimTypes.Role, "SuperAdmin")], "test"));

    /// <summary>IsLocalUrl real (UrlHelperBase); la dirección se arma como la ruta convencional /Controlador/Accion?valores#ancla.</summary>
    private sealed class UrlDePrueba() : UrlHelperBase(new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()))
    {
        public override string? Action(UrlActionContext c)
        {
            var consulta = new RouteValueDictionary(c.Values).Select(v => $"{v.Key}={Uri.EscapeDataString(v.Value?.ToString() ?? "")}").ToList();
            var accion = c.Action == "Index" ? "" : "/" + c.Action;
            return $"/{c.Controller}{accion}{(consulta.Count > 0 ? "?" + string.Join("&", consulta) : "")}{(string.IsNullOrEmpty(c.Fragment) ? "" : "#" + c.Fragment)}";
        }

        public override string? RouteUrl(UrlRouteContext routeContext) => null;
    }

    private static readonly IUrlHelper Url = new UrlDePrueba();

    [Fact]
    public void CadaFalta_TieneDestinoRotuloYPermiso()
    {
        foreach (var falta in Enum.GetValues<FaltaConfiguracion>())
        {
            var destino = DestinosConfiguracion.De(falta);
            Assert.StartsWith("Configurar ", destino.Rotulo);
            Assert.True(destino.PuedeArreglar(SuperAdmin), $"{falta}: SuperAdmin puede todo.");
            Assert.False(destino.PuedeArreglar(Con()), $"{falta}: sin permisos no hay enlace.");
        }
    }

    [Theory]
    [InlineData(FaltaConfiguracion.RecargoGeneral, "/ConfiguracionPago/CreditoPersonal?returnUrl=%2FVenta%2FDetails%2F5#recargo-general", "Configurar el recargo general")]
    [InlineData(FaltaConfiguracion.PlanesCreditoPersonal, "/ConfiguracionPago/CreditoPersonal?returnUrl=%2FVenta%2FDetails%2F5#s2", "Configurar los planes de cuotas")]
    [InlineData(FaltaConfiguracion.RecargoAtraso, "/ConfiguracionPago/CreditoPersonal?returnUrl=%2FVenta%2FDetails%2F5#s7", "Configurar el recargo por atraso")]
    [InlineData(FaltaConfiguracion.CreditosDolares, "/ConfiguracionPago/CreditoPersonal?returnUrl=%2FVenta%2FDetails%2F5#s8", "Configurar los créditos en dólares")]
    [InlineData(FaltaConfiguracion.PlantillaContrato, "/ConfiguracionContratoCredito?returnUrl=%2FVenta%2FDetails%2F5", "Configurar la plantilla del contrato")]
    [InlineData(FaltaConfiguracion.CotizacionDolar, "/ConfiguracionMoneda?tab=hoy&returnUrl=%2FVenta%2FDetails%2F5", "Configurar el dólar de hoy")]
    [InlineData(FaltaConfiguracion.DatosEmpresa, "/DocumentosConfig/Empresa?returnUrl=%2FVenta%2FDetails%2F5", "Configurar los datos de la empresa")]
    public void ConPermiso_LlevaAlLugarExacto_YVuelve(FaltaConfiguracion falta, string direccion, string texto)
    {
        var enlace = DestinosConfiguracion.Enlace(Url, SuperAdmin, falta, "/Venta/Details/5");

        Assert.NotNull(enlace);
        Assert.Equal((falta, texto, direccion), (enlace!.Falta, enlace.Texto, enlace.Url));
    }

    // Cada destino pide los permisos de su pantalla: el de entrar y el de guardar. Con uno solo el enlace terminaría en un rechazo.
    [Theory]
    [InlineData(FaltaConfiguracion.RecargoGeneral, "configuracion.view", "configuracion.update")]
    [InlineData(FaltaConfiguracion.PlanesCreditoPersonal, "configuracion.view", "configuracion.update")]
    [InlineData(FaltaConfiguracion.CreditosDolares, "configuracion.view", "configuracion.update")]
    [InlineData(FaltaConfiguracion.PlantillaContrato, "configuracion.view", "configuracion.update")]
    [InlineData(FaltaConfiguracion.RecargoAtraso, "configuracion.view", "configuracion.viewpunitorio", "configuracion.managepunitorio")]
    [InlineData(FaltaConfiguracion.CotizacionDolar, "moneda.view", "moneda.updaterate")]
    [InlineData(FaltaConfiguracion.DatosEmpresa, "documentos.managetemplates")]
    public void SinElPermisoDeEscrituraDelDestino_NoHayEnlace(FaltaConfiguracion falta, params string[] permisos)
    {
        Assert.NotNull(DestinosConfiguracion.Enlace(Url, Con(permisos), falta));
        foreach (var faltante in permisos)
            Assert.Null(DestinosConfiguracion.Enlace(Url, Con(permisos.Where(p => p != faltante).ToArray()), falta));
        // El Vendedor sembrado no configura nada: su rechazo queda como siempre.
        Assert.Null(DestinosConfiguracion.Enlace(Url, Con("ventas.view", "ventas.create", "ventas.update", "creditos.configure"), falta));
    }

    [Theory]
    [InlineData("https://otro.sitio/robar")]
    [InlineData("//otro.sitio/robar")]
    [InlineData("/\\otro.sitio")]
    [InlineData("javascript:alert(1)")]
    [InlineData("")]
    [InlineData(null)]
    public void LaVuelta_SoloEsUnaDireccionLocal(string? volverA)
    {
        var enlace = DestinosConfiguracion.Enlace(Url, SuperAdmin, FaltaConfiguracion.RecargoGeneral, volverA);

        Assert.Equal("/ConfiguracionPago/CreditoPersonal#recargo-general", enlace!.Url);
    }

    [Fact]
    public void TempData_LaNotaVaAtadaAlMensajeQueAcompana()
    {
        var tempData = new TempDataDictionary(new DefaultHttpContext(), new SinGuardar());
        tempData["Error"] = "Falta cargar el recargo general.";
        DestinosConfiguracion.Anotar(tempData, FaltaConfiguracion.RecargoGeneral);

        Assert.Equal(FaltaConfiguracion.RecargoGeneral, DestinosConfiguracion.Leer(tempData, "Falta cargar el recargo general."));
        // Otro error que consume la nota más tarde no hereda el enlace.
        Assert.Null(DestinosConfiguracion.Leer(tempData, "Venta no encontrada"));
        Assert.Null(DestinosConfiguracion.Leer(tempData, null));
        // Anotar no consume el error: sigue para la pantalla a la que se redirige.
        Assert.True(tempData.ContainsKey("Error"));

        DestinosConfiguracion.Anotar(tempData, (FaltaConfiguracion?)null);
        Assert.False(tempData.ContainsKey(DestinosConfiguracion.ClaveTempData));

        var sinError = new TempDataDictionary(new DefaultHttpContext(), new SinGuardar());
        DestinosConfiguracion.Anotar(sinError, FaltaConfiguracion.PlantillaContrato);
        Assert.False(sinError.ContainsKey(DestinosConfiguracion.ClaveTempData));

        // Una nota manipulada (cookie de TempData) no produce un destino inexistente.
        sinError[DestinosConfiguracion.ClaveTempData] = "99|x";
        Assert.Null(DestinosConfiguracion.Leer(sinError, "x"));
    }

    [Fact]
    public void LasExcepcionesDeRechazo_DicenQueFalta_SinCambiarElMensaje()
    {
        var recargo = new ConfiguracionFaltanteException(FaltaConfiguracion.RecargoGeneral, "Falta cargar el recargo general.");
        Assert.IsAssignableFrom<InvalidOperationException>(recargo);
        Assert.Equal("Falta cargar el recargo general.", recargo.Message);
        Assert.Equal(FaltaConfiguracion.RecargoGeneral, ConfiguracionFaltanteException.De(recargo));

        Assert.Equal(FaltaConfiguracion.PlanesCreditoPersonal,
            ConfiguracionFaltanteException.De(new CondicionesPagoVentaException("Sin planes.", FaltaConfiguracion.PlanesCreditoPersonal)));
        Assert.Null(ConfiguracionFaltanteException.De(new CondicionesPagoVentaException("Sin cuotas en común.")));
        Assert.Equal(FaltaConfiguracion.PlantillaContrato, ConfiguracionFaltanteException.De(new ContratoVentaCreditoValidacionException(
            ["El cliente debe tener localidad.", "No existe una plantilla activa."], [FaltaConfiguracion.PlantillaContrato])));
        Assert.Null(ConfiguracionFaltanteException.De(new ContratoVentaCreditoValidacionException(["El cliente debe tener localidad."])));
        Assert.Null(ConfiguracionFaltanteException.De(new InvalidOperationException("otra cosa")));

        // Venta en dólares: sin cotización vigente falta el dólar de hoy; si la cotización solo cambió, no falta configurar nada.
        Assert.Equal(FaltaConfiguracion.CotizacionDolar,
            ConfiguracionFaltanteException.De(new CotizacionPactoCambiadaException("No hay una cotización del dólar vigente.", null)));
        Assert.Null(ConfiguracionFaltanteException.De(
            new CotizacionPactoCambiadaException("La cotización del dólar cambió.", new CotizacionPacto(1_000m, 7, "BCRA", DateTime.UtcNow))));
    }

    [Fact]
    public void ViewData_ElRechazoQueVuelveAlFormulario_LlevaLaFalta()
    {
        var viewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary());
        DestinosConfiguracion.Anotar(viewData, new ConfiguracionFaltanteException(FaltaConfiguracion.CotizacionDolar, "Sin dólar."));
        Assert.Equal(FaltaConfiguracion.CotizacionDolar, DestinosConfiguracion.Leer(viewData));

        DestinosConfiguracion.Anotar(viewData, new InvalidOperationException("otra cosa"));
        Assert.Null(DestinosConfiguracion.Leer(viewData));
    }

    private sealed class SinGuardar : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values)
        {
        }
    }
}
