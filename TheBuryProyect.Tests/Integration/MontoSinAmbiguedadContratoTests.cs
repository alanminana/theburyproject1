using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Controllers;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Validation;
using TheBuryProject.ViewModels;
using Conversor = TheBuryProject.Helpers.ImporteJsonConverter;
using Req = TheBuryProject.ViewModels.Requests;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// FIN-S-017 (revisión adversarial de #113): la regla de montos ambiguos también cubre los importes que no llevan
/// [MontoArgentino] (cobro de cuotas, precios de servicios, gastos administrativos, descuento de la orden de compra y los
/// importes de la simulación de plan), marcados con [MontoSinAmbiguedad].
/// </summary>
public class MontoSinAmbiguedadContratoTests
{
    public static IEnumerable<object[]> PropiedadesDeDinero() => new[]
    {
        new object[] { typeof(TheBuryProject.ViewModels.PagoCuota.PagarCuotaInputModel), nameof(TheBuryProject.ViewModels.PagoCuota.PagarCuotaInputModel.MontoIngresado) },
        new object[] { typeof(TheBuryProject.ViewModels.PagoCuota.PagarCuotaInputModel), nameof(TheBuryProject.ViewModels.PagoCuota.PagarCuotaInputModel.DolaresBilleteUsd) },
        new object[] { typeof(ServicioVentaPrecioItemViewModel), nameof(ServicioVentaPrecioItemViewModel.Precio) },
        new object[] { typeof(ConfiguracionCreditoVentaViewModel), nameof(ConfiguracionCreditoVentaViewModel.GastosAdministrativos) },
        new object[] { typeof(OrdenCompraViewModel), nameof(OrdenCompraViewModel.Descuento) },
        // I-13: importes que llegan de <input type="number"> y no tenían el marcador.
        new object[] { typeof(ComprobanteProveedorRequest), nameof(ComprobanteProveedorRequest.ImporteNeto) },
        new object[] { typeof(ComprobanteProveedorRequest), nameof(ComprobanteProveedorRequest.ImporteIva) },
        new object[] { typeof(ComprobanteProveedorRequest), nameof(ComprobanteProveedorRequest.ImporteTotal) },
        new object[] { typeof(ImputacionRequest), nameof(ImputacionRequest.Monto) },
        new object[] { typeof(PagoProveedorRequest), nameof(PagoProveedorRequest.Monto) },
        new object[] { typeof(AnticipoProveedorRequest), nameof(AnticipoProveedorRequest.Monto) },
        new object[] { typeof(NotaCreditoFiscalExternaRequest), nameof(NotaCreditoFiscalExternaRequest.Importe) },
        new object[] { typeof(AbrirCajaViewModel), nameof(AbrirCajaViewModel.MontoInicialUsd) },
        new object[] { typeof(CerrarCajaViewModel), nameof(CerrarCajaViewModel.DolaresContados) },
        new object[] { typeof(RecepcionDolaresViewModel), nameof(RecepcionDolaresViewModel.MontoUsd) },
        new object[] { typeof(MovimientoCajaDolaresViewModel), nameof(MovimientoCajaDolaresViewModel.MontoUsd) },
        new object[] { typeof(TrasladoDolaresViewModel), nameof(TrasladoDolaresViewModel.MontoUsd) },
        new object[] { typeof(CobroDolaresFormulario), nameof(CobroDolaresFormulario.MontoUsd) },
        new object[] { typeof(CargaManualDolarViewModel), nameof(CargaManualDolarViewModel.Compra) },
        new object[] { typeof(CargaManualDolarViewModel), nameof(CargaManualDolarViewModel.Venta) },
        new object[] { typeof(ConfiguracionCreditoVentaViewModel), nameof(ConfiguracionCreditoVentaViewModel.AnticipoBilleteUsd) },
        new object[] { typeof(MercadoLibreConfiguracionViewModel), nameof(MercadoLibreConfiguracionViewModel.CostoEnvioEstimado) },
        new object[] { typeof(DefaultsGlobalesViewModel), nameof(DefaultsGlobalesViewModel.GastosAdministrativos) },
        new object[] { typeof(PerfilCreditoViewModel), nameof(PerfilCreditoViewModel.GastosAdministrativos) },
        new object[] { typeof(SimularCambioMasivoViewModel), nameof(SimularCambioMasivoViewModel.ValorCambio) },
    };

    [Theory]
    [MemberData(nameof(PropiedadesDeDinero))]
    public void ImportesEnDinero_SinMontoArgentino_DeclaranElMarcador(Type tipo, string propiedad)
    {
        var p = tipo.GetProperty(propiedad)!;

        Assert.True(p.IsDefined(typeof(MontoSinAmbiguedadAttribute), inherit: true),
            $"{tipo.Name}.{propiedad} es un importe y debe declarar [MontoSinAmbiguedad].");
    }

    [Theory]
    [InlineData(typeof(ListaPrecioController), "FijarPrecio", "precio")]
    [InlineData(typeof(MercadoLibreController), "ListingEditar", "precio")]
    [InlineData(typeof(MercadoLibreController), "OrdenLiquidar", "netoReal")]
    [InlineData(typeof(ConfiguracionMonedaController), "GuardarVueltoDolares", "vueltoMaximoUsd")]
    [InlineData(typeof(ConfiguracionPagoController), "AgregarPerfilCreditoPersonal", "nuevoPerfilGastosAdministrativos")]
    public void ParametrosDeAccionConImportes_DeclaranElMarcador(Type controlador, string accion, string parametro)
    {
        var p = controlador.GetMethods().Where(m => m.Name == accion).SelectMany(m => m.GetParameters()).Single(x => x.Name == parametro);

        Assert.True(p.IsDefined(typeof(MontoSinAmbiguedadAttribute), inherit: true));
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("1500.50", "1500.50")]
    [InlineData("0.500", "0.500")]
    public void CostoRealDeServicios_AceptaElImporteClaro(string texto, string? esperado)
        => Assert.Equal(esperado is null ? null : decimal.Parse(esperado, System.Globalization.CultureInfo.InvariantCulture),
            VentaCostoServiciosController.Parsear(texto, "costo"));

    [Theory]
    [InlineData("1.500")]
    [InlineData("1,500")]
    public void CostoRealDeServicios_RechazaElAmbiguo(string texto)
        => Assert.Contains("es ambiguo", Assert.Throws<InvalidOperationException>(() => VentaCostoServiciosController.Parsear(texto, "costo")).Message);

    [Theory]
    [InlineData("totalVenta")]
    [InlineData("anticipo")]
    [InlineData("gastosAdministrativos")]
    public void SimularPlanVenta_ImportesDeLaQuery_DeclaranElMarcador(string parametro)
    {
        var metodo = typeof(CreditoController).GetMethod(nameof(CreditoController.SimularPlanVenta))!;
        var p = metodo.GetParameters().Single(x => x.Name == parametro);

        Assert.True(p.IsDefined(typeof(MontoSinAmbiguedadAttribute), inherit: true));
    }
}

[Collection("HttpIntegration.3")]
public class ServiciosVentaPrecioAmbiguoHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ServiciosVentaPrecioAmbiguoHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    private async Task<string> TokenAsync(HttpClient client)
    {
        var response = await client.GetAsync("/ServiciosVenta");
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var m = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(m.Success, "No se encontró el token antiforgery.");
        return WebUtility.HtmlDecode(m.Groups[1].Value);
    }

    private static Task<HttpResponseMessage> GuardarAsync(HttpClient client, string token, string precio) =>
        client.PostAsync("/ServiciosVenta/Guardar", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Envios[0].Tipo"] = ((int)TipoServicioVenta.EnvioCiudad).ToString(),
            ["Envios[0].Precio"] = precio,
            ["Envios[0].Activo"] = "true"
        }));

    private async Task<decimal?> PrecioEnvioCiudadAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await ctx.ServiciosVentaPrecios.AsNoTracking()
            .Where(s => s.Tipo == TipoServicioVenta.EnvioCiudad && !s.IsDeleted)
            .Select(s => (decimal?)s.Precio).FirstOrDefaultAsync();
    }

    [Theory]
    [InlineData("1.500")]
    [InlineData("1,500")]
    public async Task Guardar_PrecioAmbiguo_ConservaElPrecioVigente_NoLoPisaPorCeroNiPor1con5(string ambiguo)
    {
        await _factory.SeedUserWithConfiguracionActualizaAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ConfiguracionActualizaUserId);
        var token = await TokenAsync(client);
        await GuardarAsync(client, token, "2500");
        Assert.Equal(2500m, await PrecioEnvioCiudadAsync());

        var response = await GuardarAsync(client, token, ambiguo);

        Assert.True(response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found);
        Assert.Equal(2500m, await PrecioEnvioCiudadAsync());
    }

    [Fact]
    public async Task Guardar_PrecioNoAmbiguo_SigueGuardando()
    {
        await _factory.SeedUserWithConfiguracionActualizaAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ConfiguracionActualizaUserId);
        var token = await TokenAsync(client);

        await GuardarAsync(client, token, "3.500,00");

        Assert.Equal(3500m, await PrecioEnvioCiudadAsync());
    }
}

/// <summary>
/// A4: los cuerpos JSON no pasan por el binder de formularios. Cada importe o porcentaje que llega en un cuerpo JSON ([FromBody], o inferido
/// en un [ApiController]) declara <c>[JsonConverter(typeof(ImporteJsonConverter))]</c>, que rechaza el texto ambiguo ("1.500"). Los
/// decimales que quedan fuera lo hacen con su motivo; un decimal nuevo en un cuerpo JSON sin la marca ni motivo hace fallar la revisión.
/// </summary>
public class ImporteJsonContratoTests
{
    public static IEnumerable<object[]> PropiedadesJsonDeDinero() => new[]
    {
        new object[] { typeof(Req.CalcularTotalesVentaRequest), nameof(Req.CalcularTotalesVentaRequest.DescuentoGeneral) },
        new object[] { typeof(Req.DetalleCalculoVentaRequest), nameof(Req.DetalleCalculoVentaRequest.PrecioUnitario) },
        new object[] { typeof(Req.DetalleCalculoVentaRequest), nameof(Req.DetalleCalculoVentaRequest.Descuento) },
        new object[] { typeof(SimularCambioRapidoRequest), nameof(SimularCambioRapidoRequest.Porcentaje) },
        new object[] { typeof(AplicarRapidoRequest), nameof(AplicarRapidoRequest.Porcentaje) },
        new object[] { typeof(SolicitudSimulacionPrecios), nameof(SolicitudSimulacionPrecios.Valor) },
        new object[] { typeof(AplicarCambioPrecioDirectoViewModel), nameof(AplicarCambioPrecioDirectoViewModel.ValorPorcentaje) },
        new object[] { typeof(CotizacionSimulacionRequest), nameof(CotizacionSimulacionRequest.Anticipo) },
        new object[] { typeof(CotizacionSimulacionRequest), nameof(CotizacionSimulacionRequest.DescuentoGeneralPorcentaje) },
        new object[] { typeof(CotizacionSimulacionRequest), nameof(CotizacionSimulacionRequest.DescuentoGeneralImporte) },
        new object[] { typeof(CotizacionProductoRequest), nameof(CotizacionProductoRequest.DescuentoPorcentaje) },
        new object[] { typeof(CotizacionProductoRequest), nameof(CotizacionProductoRequest.DescuentoImporte) },
        new object[] { typeof(CotizacionCrearRequest), nameof(CotizacionCrearRequest.TotalMostrado) },
        new object[] { typeof(CotizacionConversionRequest), nameof(CotizacionConversionRequest.EnvioCostoEnvio) },
    };

    /// <summary>Decimales de cuerpos JSON que no llevan el conversor, con el motivo (ver el inventario de A4).</summary>
    private static readonly Dictionary<(Type Tipo, string Propiedad), string> FueraDelConversor = new()
    {
        [(typeof(Req.DetalleCalculoVentaRequest), nameof(Req.DetalleCalculoVentaRequest.Cantidad))] = "cantidad, no importe",
        [(typeof(CotizacionProductoRequest), nameof(CotizacionProductoRequest.PrecioManual))] =
            "el servidor no lo usa: solo advierte que no está soportado y cotiza con el precio vigente",
        [(typeof(CobroDolaresFormulario), nameof(CobroDolaresFormulario.MontoUsd))] =
            "dólares billete: lo controla CobroDolaresJsonConverter, y solo si se eligió cobrar en dólares",
    };

    [Theory]
    [MemberData(nameof(PropiedadesJsonDeDinero))]
    public void ImporteOPorcentajeDeCuerpoJson_DeclaraElConversor(Type tipo, string propiedad) =>
        Assert.True(TieneElConversor(tipo.GetProperty(propiedad)!),
            $"{tipo.Name}.{propiedad} llega en un cuerpo JSON y debe declarar [JsonConverter(typeof(ImporteJsonConverter))].");

    [Fact]
    public void CadaDecimalDeLosCuerposJson_TieneElConversorOUnMotivo()
    {
        var sinRevisar = DecimalesSinRevisar(ControladoresDelErp());

        Assert.True(sinRevisar.Count == 0,
            "Decimales de cuerpos JSON sin [JsonConverter(typeof(ImporteJsonConverter))] ni motivo en FueraDelConversor: " + string.Join(", ", sinRevisar));
    }

    [Fact]
    public void ElInventarioCoincideConLosCuerposJsonReales()
    {
        var encontrados = DecimalesDeCuerposJson(ControladoresDelErp()).Select(p => (p.DeclaringType!, p.Name)).ToHashSet();

        foreach (var fila in PropiedadesJsonDeDinero())
            Assert.Contains(((Type)fila[0], (string)fila[1]), encontrados);
        foreach (var fuera in FueraDelConversor.Keys)
        {
            Assert.Contains(fuera, encontrados);
            Assert.False(TieneElConversor(fuera.Tipo.GetProperty(fuera.Propiedad)!), $"{fuera.Tipo.Name}.{fuera.Propiedad}: {FueraDelConversor[fuera]}.");
        }
    }

    [Fact]
    public void UnImporteNuevoSinMarca_HaceFallarLaRevision()
    {
        Assert.Equal(new[] { "LineaDePrueba.PrecioNuevo", "PedidoDePrueba.ImporteNuevo" },
            DecimalesSinRevisar(new[] { typeof(ControladorDePrueba) }));
        Assert.Equal(new[] { "PedidoDePrueba.ImporteNuevo" }, DecimalesSinRevisar(new[] { typeof(ControladorApiDePrueba) }));
    }

    private sealed class PedidoDePrueba
    {
        [System.Text.Json.Serialization.JsonConverter(typeof(Conversor))]
        public decimal Marcado { get; set; }

        public decimal ImporteNuevo { get; set; }

        public int Cantidad { get; set; }
    }

    private sealed class PedidoConLineas
    {
        public List<LineaDePrueba> Lineas { get; set; } = new();

        public PedidoDePrueba? Pedido { get; set; }
    }

    private sealed class LineaDePrueba
    {
        public decimal? PrecioNuevo { get; set; }

        public decimal Calculado => PrecioNuevo ?? 0m;
    }

    private sealed class ControladorDePrueba : Microsoft.AspNetCore.Mvc.ControllerBase
    {
        public void Accion([Microsoft.AspNetCore.Mvc.FromBody] PedidoConLineas pedido) { }

        public void DeFormulario(PedidoDePrueba pedido) { }
    }

    [Microsoft.AspNetCore.Mvc.ApiController]
    private sealed class ControladorApiDePrueba : Microsoft.AspNetCore.Mvc.ControllerBase
    {
        public void CuerpoInferido(PedidoDePrueba pedido) { }

        public void DeLaQuery([Microsoft.AspNetCore.Mvc.FromQuery] LineaDePrueba linea) { }
    }

    private static IEnumerable<Type> ControladoresDelErp() =>
        typeof(VentaCostoServiciosController).Assembly.GetTypes()
            .Where(t => typeof(Microsoft.AspNetCore.Mvc.ControllerBase).IsAssignableFrom(t) && !t.IsAbstract);

    private static bool TieneElConversor(PropertyInfo propiedad) =>
        propiedad.GetCustomAttribute<System.Text.Json.Serialization.JsonConverterAttribute>(inherit: true)?.ConverterType == typeof(Conversor);

    private static List<string> DecimalesSinRevisar(IEnumerable<Type> controladores) =>
        DecimalesDeCuerposJson(controladores)
            .Where(p => !TieneElConversor(p) && !FueraDelConversor.ContainsKey((p.DeclaringType!, p.Name)))
            .Select(p => $"{p.DeclaringType!.Name}.{p.Name}")
            .Distinct()
            .OrderBy(nombre => nombre, StringComparer.Ordinal)
            .ToList();

    /// <summary>Los decimales que se leen de cuerpos JSON: parámetros [FromBody] y, en un [ApiController], los complejos sin origen declarado.</summary>
    private static List<PropertyInfo> DecimalesDeCuerposJson(IEnumerable<Type> controladores)
    {
        var vistos = new HashSet<Type>();
        var decimales = new List<PropertyInfo>();
        foreach (var controlador in controladores)
        {
            var esApi = controlador.IsDefined(typeof(Microsoft.AspNetCore.Mvc.ApiControllerAttribute), inherit: true);
            foreach (var accion in controlador.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                foreach (var parametro in accion.GetParameters().Where(p => EsCuerpoJson(p, esApi)))
                    Recorrer(parametro.ParameterType, vistos, decimales);
        }
        return decimales;
    }

    private static bool EsCuerpoJson(ParameterInfo parametro, bool esApi) =>
        parametro.IsDefined(typeof(Microsoft.AspNetCore.Mvc.FromBodyAttribute), inherit: true)
        || (esApi && EsDelErp(parametro.ParameterType)
            && !parametro.GetCustomAttributes(inherit: true).OfType<Microsoft.AspNetCore.Mvc.ModelBinding.IBindingSourceMetadata>().Any());

    private static bool EsDelErp(Type tipo) =>
        tipo.IsClass && tipo != typeof(string) && tipo.Namespace?.StartsWith("TheBuryProject", StringComparison.Ordinal) == true;

    private static void Recorrer(Type tipo, HashSet<Type> vistos, List<PropertyInfo> decimales)
    {
        tipo = Nullable.GetUnderlyingType(tipo) ?? tipo;
        if (tipo.IsArray)
        {
            Recorrer(tipo.GetElementType()!, vistos, decimales);
            return;
        }
        if (tipo.IsGenericType && !EsDelErp(tipo))
        {
            foreach (var argumento in tipo.GetGenericArguments())
                Recorrer(argumento, vistos, decimales);
            return;
        }
        if (!EsDelErp(tipo) || !vistos.Add(tipo))
            return;

        var parametrosDeConstructor = tipo.GetConstructors().SelectMany(c => c.GetParameters())
            .Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var propiedad in tipo.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if ((!propiedad.CanWrite && !parametrosDeConstructor.Contains(propiedad.Name))
                || propiedad.IsDefined(typeof(System.Text.Json.Serialization.JsonIgnoreAttribute), inherit: true))
                continue;
            if (propiedad.PropertyType == typeof(decimal) || propiedad.PropertyType == typeof(decimal?))
                decimales.Add(propiedad);
            else
                Recorrer(propiedad.PropertyType, vistos, decimales);
        }
    }
}
