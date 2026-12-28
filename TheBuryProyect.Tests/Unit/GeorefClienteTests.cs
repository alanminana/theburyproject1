using System.Net;
using System.Text;
using TheBuryProject.Services.Geografia;

namespace TheBuryProject.Tests.Unit;

/// <summary>Q-44: lectura de la API Georef con respuestas falsas (formato copiado de las reales del 2026-12-27). Sin red.</summary>
public class GeorefClienteTests
{
    private const string Provincias = """
        {"cantidad":2,"inicio":0,"parametros":{"campos":["id","nombre"],"max":100,"orden":"id"},
         "provincias":[{"id":"02","nombre":"Ciudad Autónoma de Buenos Aires"},{"id":"06","nombre":" Buenos Aires "}],"total":2}
        """;

    private static string Localidades(int total, params (string Id, string Provincia, string Nombre)[] filas) =>
        "{\"cantidad\":" + filas.Length + ",\"inicio\":0,\"localidades\":["
        + string.Join(",", filas.Select(f =>
            $"{{\"categoria\":\"Entidad\",\"departamento_nombre\":\"Comuna 1\",\"id\":\"{f.Id}\",\"nombre\":\"{f.Nombre}\",\"provincia_id\":\"{f.Provincia}\"}}"))
        + "],\"parametros\":{},\"total\":" + total + "}";

    private sealed class HandlerFalso(params Func<HttpResponseMessage>[] respuestas) : HttpMessageHandler
    {
        public List<Uri> Pedidos { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Pedidos.Add(request.RequestUri!);
            return Task.FromResult(respuestas[Math.Min(Pedidos.Count, respuestas.Length) - 1]());
        }
    }

    private static HttpResponseMessage Json(string cuerpo, HttpStatusCode codigo = HttpStatusCode.OK) =>
        new(codigo) { Content = new StringContent(cuerpo, Encoding.UTF8, "application/json") };

    private static GeorefCliente Cliente(HandlerFalso handler) =>
        new(new HttpClient(handler) { BaseAddress = GeorefCliente.BaseUri }, TimeSpan.Zero);

    [Fact]
    public async Task Descargar_LeeProvinciasYLocalidades_YPaginaHastaElTotal()
    {
        var handler = new HandlerFalso(
            () => Json(Provincias),
            () => Json(Localidades(3, ("0200701001", "02", "Constitución"), ("0200701002", "02", "Monserrat"))),
            () => Json(Localidades(3, ("0200701003", "02", "Puerto Madero"))));

        var descarga = await Cliente(handler).DescargarAsync(CancellationToken.None);

        Assert.Equal(["02", "06"], descarga.Provincias.Select(p => p.Id).ToArray());
        Assert.Equal("Buenos Aires", descarga.Provincias[1].Nombre);
        Assert.Equal(["Constitución", "Monserrat", "Puerto Madero"], descarga.Localidades.Select(l => l.Nombre).ToArray());
        var primera = descarga.Localidades[0];
        Assert.Equal(("0200701001", "02", "Comuna 1", "Entidad"), (primera.Id, primera.ProvinciaId, primera.Departamento, primera.Categoria));

        Assert.Equal(3, handler.Pedidos.Count);
        Assert.StartsWith("https://apis.datos.gob.ar/georef/api/provincias?", handler.Pedidos[0].ToString());
        Assert.Contains("aplanar=true", handler.Pedidos[1].Query);
        Assert.Contains("inicio=0", handler.Pedidos[1].Query);
        Assert.Contains($"inicio={GeorefCliente.TamanoPagina}", handler.Pedidos[2].Query);
    }

    [Fact]
    public async Task UnaFallaDelServidor_SeReintentaUnaVez()
    {
        var handler = new HandlerFalso(
            () => Json("{}", HttpStatusCode.ServiceUnavailable),
            () => Json(Provincias),
            () => Json(Localidades(1, ("0200701001", "02", "Constitución"))));

        var descarga = await Cliente(handler).DescargarAsync(CancellationToken.None);

        Assert.Single(descarga.Localidades);
        Assert.Equal(3, handler.Pedidos.Count);
    }

    [Fact]
    public async Task DosFallasSeguidas_SonUnErrorTransitorio()
    {
        var handler = new HandlerFalso(() => Json("{}", HttpStatusCode.InternalServerError));

        var error = await Assert.ThrowsAsync<GeorefException>(() => Cliente(handler).DescargarAsync(CancellationToken.None));

        Assert.True(error.EsTransitorio);
        Assert.Equal(2, handler.Pedidos.Count);
    }

    [Fact]
    public async Task ElLimiteDeConsultas_NoSeReintenta()
    {
        var handler = new HandlerFalso(() => Json("{}", HttpStatusCode.TooManyRequests));

        var error = await Assert.ThrowsAsync<GeorefException>(() => Cliente(handler).DescargarAsync(CancellationToken.None));

        Assert.False(error.EsTransitorio);
        Assert.Contains("429", error.Message);
        Assert.Single(handler.Pedidos);
    }

    [Theory]
    [InlineData("""{"cantidad":0,"total":0}""")]
    [InlineData("""{"provincias":{"id":"02"}}""")]
    [InlineData("""[]""")]
    [InlineData("""<html>mantenimiento</html>""")]
    public async Task UnaRespuestaConOtroFormato_EsUnError(string cuerpo)
    {
        var handler = new HandlerFalso(() => Json(cuerpo));

        var error = await Assert.ThrowsAsync<GeorefException>(() => Cliente(handler).DescargarAsync(CancellationToken.None));

        Assert.False(error.EsTransitorio);
    }

    [Fact]
    public async Task LocalidadesSinTotal_EsUnError()
    {
        var handler = new HandlerFalso(
            () => Json(Provincias),
            () => Json("""{"localidades":[{"id":"0200701001","nombre":"Constitución","provincia_id":"02"}]}"""));

        var error = await Assert.ThrowsAsync<GeorefException>(() => Cliente(handler).DescargarAsync(CancellationToken.None));

        Assert.Contains("total", error.Message);
    }

    [Fact]
    public async Task SinConexion_EsUnErrorTransitorio()
    {
        var handler = new HandlerFalso(() => throw new HttpRequestException("sin red"));

        var error = await Assert.ThrowsAsync<GeorefException>(() => Cliente(handler).DescargarAsync(CancellationToken.None));

        Assert.True(error.EsTransitorio);
        Assert.IsType<HttpRequestException>(error.InnerException);
    }
}
