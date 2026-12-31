using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// FUN-D-001 / FE-D-001: acciones GET que devolvían una vista inexistente respondían HTTP 500. Cheque (sin vistas) y las
/// acciones legacy de ConfiguracionPago se retiraron (404); Mora/Configuracion redirige a la pantalla vigente.
/// </summary>
[Collection("HttpIntegration.2")]
public class RutasSinVistaRetiradasHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public RutasSinVistaRetiradasHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    private async Task<HttpClient> ClienteAsync()
    {
        await _factory.SeedTestUserAsync();
        return _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    [Theory]
    [InlineData("/Cheque")]
    [InlineData("/Cheque/Create")]
    [InlineData("/Cheque/Details/1")]
    [InlineData("/ConfiguracionPago/Create")]
    [InlineData("/ConfiguracionPago/Details/1")]
    [InlineData("/ConfiguracionPago/Edit/1")]
    [InlineData("/ConfiguracionPago/Delete/1")]
    [InlineData("/ConfiguracionPago/ConfigurarTarjeta?configuracionPagoId=1")]
    // CFG-UX-01: endpoints sin consumidores (ninguna vista ni script los llamaba).
    [InlineData("/ConfiguracionPago/ListarTarjetasGlobales")]
    [InlineData("/ConfiguracionPago/ObtenerTarjetaGlobal/1")]
    [InlineData("/ConfiguracionPago/GetTarjetaConfig?tarjetaId=1")]
    [InlineData("/ConfiguracionPago/CalcularCuotas?tarjetaId=1&monto=1000&cuotas=3")]
    // Reevaluación de Configuración (B-5): JSON de configuración de mora sin llamadores.
    [InlineData("/ConfiguracionMora/GetConfiguracion")]
    public async Task RutaRetirada_Responde404_NoUn500(string url)
    {
        var respuesta = await (await ClienteAsync()).GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    /// <summary>CFG-UX-01: la pantalla quita tarjetas (CambiarEstadoTarjetaGlobal) desde 98951a0c; borrarlas ya no existe.</summary>
    [Fact]
    public async Task EliminarTarjetaGlobal_Retirada_Responde404()
    {
        var respuesta = await (await ClienteAsync()).PostAsync("/ConfiguracionPago/EliminarTarjetaGlobal/1?medioId=1",
            new FormUrlEncodedContent(new Dictionary<string, string>()));

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    /// <summary>B-5: el formulario legado de configuración de mora no tenía pantalla; se guarda con GuardarConfiguracionExpandida.</summary>
    [Fact]
    public async Task MoraGuardarConfiguracionLegada_Retirada_Responde404()
    {
        var respuesta = await (await ClienteAsync()).PostAsync("/Mora/GuardarConfiguracion",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["DiasGracia"] = "3" }));

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("/Mora/RegistrarContacto?clienteId=1")]
    [InlineData("/Mora/RegistrarPromesa?alertaId=1&clienteId=1")]
    [InlineData("/Mora/CrearAcuerdo?alertaId=1&clienteId=1&creditoId=1")]
    public async Task MoraGestionSinPantalla_RedirigeALaFicha_NoUn500(string url)
    {
        var respuesta = await (await ClienteAsync()).GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("/Mora", respuesta.Headers.Location?.ToString());
    }

    [Fact]
    public async Task MoraConfiguracion_RedirigeALaPantallaVigente()
    {
        var respuesta = await (await ClienteAsync()).GetAsync("/Mora/Configuracion");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("/Mora/ConfiguracionExpandida", respuesta.Headers.Location?.ToString());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1_000_000)]
    public async Task NotificacionesLimiteFueraDeRango_NoRompe(int limite)
    {
        var respuesta = await (await ClienteAsync()).GetAsync($"/api/Notificacion?limite={limite}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }
}
