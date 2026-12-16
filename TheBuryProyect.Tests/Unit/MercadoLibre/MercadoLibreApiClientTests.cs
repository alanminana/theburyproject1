using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Helpers;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Services;

namespace TheBuryProject.Tests.Unit.MercadoLibre;

/// <summary>
/// Tests del cliente REST: forma de las requests (sin SDK, Bearer, form-encoded)
/// y parseo de respuestas reales de la API.
/// </summary>
public class MercadoLibreApiClientTests
{
    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = new();
        public List<string> RequestBodies { get; } = new();
        public Func<HttpRequestMessage, HttpResponseMessage> Responder { get; set; } =
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            RequestBodies.Add(request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken));

            return Responder(request);
        }
    }

    private static (MercadoLibreApiClient Cliente, FakeHttpMessageHandler Handler) BuildCliente()
    {
        var handler = new FakeHttpMessageHandler();
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.mercadolibre.com") };

        var opciones = Microsoft.Extensions.Options.Options.Create(new MercadoLibreOptions
        {
            ClientId = "cid",
            ClientSecret = "csecret",
            RedirectUri = "https://test/MercadoLibre/OAuthCallback"
        });

        return (new MercadoLibreApiClient(http, opciones, NullLogger<MercadoLibreApiClient>.Instance), handler);
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task ExchangeAuthorizationCode_PosteaFormCorrectoYParseaRespuesta()
    {
        var (cliente, handler) = BuildCliente();

        handler.Responder = _ => Json("""
            {
              "access_token": "APP_USR-token",
              "token_type": "Bearer",
              "expires_in": 21600,
              "scope": "offline_access read write",
              "user_id": 123,
              "refresh_token": "TG-refresh"
            }
            """);

        var token = await cliente.ExchangeAuthorizationCodeAsync("el-code");

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/oauth/token", request.RequestUri!.AbsolutePath);

        var body = handler.RequestBodies[0];
        Assert.Contains("grant_type=authorization_code", body);
        Assert.Contains("client_id=cid", body);
        Assert.Contains("code=el-code", body);
        Assert.Contains("redirect_uri=", body);

        Assert.Equal("APP_USR-token", token.AccessToken);
        Assert.Equal("TG-refresh", token.RefreshToken);
        Assert.Equal(21600, token.ExpiresIn);
        Assert.Equal(123, token.UserId);
    }

    [Fact]
    public async Task RefreshAccessToken_UsaGrantTypeRefreshToken()
    {
        var (cliente, handler) = BuildCliente();

        handler.Responder = _ => Json("""
            {"access_token":"nuevo","token_type":"Bearer","expires_in":21600,"user_id":1,"refresh_token":"rotado"}
            """);

        var token = await cliente.RefreshAccessTokenAsync("viejo");

        Assert.Contains("grant_type=refresh_token", handler.RequestBodies[0]);
        Assert.Contains("refresh_token=viejo", handler.RequestBodies[0]);
        Assert.Equal("rotado", token.RefreshToken);
    }

    [Fact]
    public async Task TokenEndpoint_Error_LanzaSinFiltrarElBody()
    {
        var (cliente, handler) = BuildCliente();

        handler.Responder = _ => Json("""{"error":"invalid_grant"}""", HttpStatusCode.BadRequest);

        var ex = await Assert.ThrowsAsync<MercadoLibreApiException>(
            () => cliente.ExchangeAuthorizationCodeAsync("code-vencido"));

        Assert.Equal(HttpStatusCode.BadRequest, ex.StatusCode);
        // El mensaje del token endpoint no incluye el body (podría contener tokens).
        Assert.DoesNotContain("invalid_grant", ex.Message);
    }

    [Fact]
    public async Task GetCurrentUser_MandaBearerYParsea()
    {
        var (cliente, handler) = BuildCliente();

        handler.Responder = _ => Json("""{"id":456,"nickname":"NICK","site_id":"MLA"}""");

        var usuario = await cliente.GetCurrentUserAsync("mi-access-token");

        var request = Assert.Single(handler.Requests);
        Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
        Assert.Equal("mi-access-token", request.Headers.Authorization.Parameter);
        Assert.Equal("/users/me", request.RequestUri!.AbsolutePath);

        Assert.Equal(456, usuario.Id);
        Assert.Equal("NICK", usuario.Nickname);
    }

    [Fact]
    public async Task GetItems_TroceaEnLotesDe20YDescartaErrores()
    {
        var (cliente, handler) = BuildCliente();

        var ids = Enumerable.Range(1, 25).Select(i => $"MLA{i}").ToList();

        handler.Responder = request =>
        {
            var idsEnQuery = request.RequestUri!.Query.Split("ids=")[1].Split('&')[0];
            var entradas = Uri.UnescapeDataString(idsEnQuery)
                .Split(',')
                .Select(id => id == "MLA3"
                    ? "{\"code\":404,\"body\":{\"id\":\"" + id + "\"}}"
                    : "{\"code\":200,\"body\":{\"id\":\"" + id + "\",\"title\":\"Item " + id + "\",\"price\":100.5,\"available_quantity\":3}}");

            return Json("[" + string.Join(',', entradas) + "]");
        };

        var items = await cliente.GetItemsAsync("token", ids);

        Assert.Equal(2, handler.Requests.Count); // 25 ids → lotes de 20 + 5
        Assert.Equal(24, items.Count);           // MLA3 vino con code 404 → descartado
        Assert.DoesNotContain(items, i => i.Id == "MLA3");
        Assert.Equal(100.5m, items[0].Price);
    }

    [Theory]
    [InlineData("{\"access_token\":\"sensitive-value\"}")]
    [InlineData("{\"message\":\"csecret\"}")]
    public async Task ApiError_DiscardsSensitiveResponse(string body)
    {
        var (cliente, handler) = BuildCliente();
        handler.Responder = _ => Json(body, HttpStatusCode.BadRequest);
        var error = await Assert.ThrowsAsync<MercadoLibreApiException>(() => cliente.GetCurrentUserAsync("temporary-token"));
        Assert.True(string.IsNullOrEmpty(error.ResponseExcerpt));
        Assert.DoesNotContain(body, error.ToString());
    }

    [Fact]
    public async Task ApiError_PreservesValidationReferences()
    {
        var (cliente, handler) = BuildCliente();
        const string body = "{\"cause\":[{\"code\":\"item.category_id.invalid\",\"references\":[\"category_id\"]}]}";
        handler.Responder = _ => Json(body, HttpStatusCode.BadRequest);
        var error = await Assert.ThrowsAsync<MercadoLibreApiException>(() => cliente.GetCurrentUserAsync("temporary-token"));
        Assert.Equal(body, error.ResponseExcerpt);
    }

    [Fact]
    public async Task SearchItemIds_ScanConScrollId()
    {
        var (cliente, handler) = BuildCliente();

        handler.Responder = _ => Json("""
            {"results":["MLA1","MLA2"],"scroll_id":"abc==","paging":{"total":2,"limit":100,"offset":0}}
            """);

        var pagina = await cliente.SearchItemIdsAsync("token", 123, scrollId: null);

        var request = Assert.Single(handler.Requests);
        Assert.Contains("/users/123/items/search", request.RequestUri!.ToString());
        Assert.Contains("search_type=scan", request.RequestUri.Query);

        Assert.Equal(new[] { "MLA1", "MLA2" }, pagina.Results);
        Assert.Equal("abc==", pagina.ScrollId);
    }

    [Fact]
    public async Task UpdateItemVariation_UsaEndpointDeVariacionYPayloadMinimo()
    {
        var (cliente, handler) = BuildCliente();

        handler.Responder = _ => Json("""
            {"id":196332252298,"price":500000,"available_quantity":1}
            """);

        var payload = new Dictionary<string, object>
        {
            ["available_quantity"] = 2,
            ["price"] = 510000m
        };

        var variacion = await cliente.UpdateItemVariationAsync(
            "token-seguro", "MLA1833540601", 196332252298, payload);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal("/items/MLA1833540601/variations/196332252298", request.RequestUri!.AbsolutePath);
        Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
        Assert.Equal("token-seguro", request.Headers.Authorization.Parameter);

        var body = Assert.Single(handler.RequestBodies);
        Assert.Contains("\"available_quantity\":2", body);
        Assert.Contains("\"price\":510000", body);
        Assert.DoesNotContain("variations", body);

        Assert.Equal(196332252298, variacion.Id);
        Assert.Equal(500000m, variacion.Price);
        Assert.Equal(1, variacion.AvailableQuantity);
    }

    // ── CONS-1: lecturas por id con las que se verifican las notificaciones de preguntas y mensajes. Los cuerpos son los
    // ejemplos de la documentación oficial (developers.mercadolibre.com.ar, «Gestión de mensajes», «Preguntas y
    // respuestas» y «Packs», consultada el 2026-12-16). ──

    [Fact]
    public async Task GetQuestion_LeeElVendedorDeLaPregunta()
    {
        var (cliente, handler) = BuildCliente();
        handler.Responder = _ => Json("""
            {"id":3957150025,"answer":null,"date_created":"2016-02-29T11:19:42.957-04:00","item_id":"MLA608007087",
             "seller_id":202593498,"status":"UNANSWERED","text":"Test question.","from":{"id":207119838}}
            """);

        var pregunta = await cliente.GetQuestionAsync("tk", 3957150025);

        Assert.Equal("/questions/3957150025", Assert.Single(handler.Requests).RequestUri!.AbsolutePath);
        Assert.Equal(202593498L, pregunta!.SellerId);
        Assert.Equal("Test question.", pregunta.Text);
    }

    [Fact]
    public async Task GetMessage_PideConTagPostSaleYBearer_YLeeElFormatoActualizado()
    {
        var (cliente, handler) = BuildCliente();
        handler.Responder = _ => Json("""
            {"paging":null,"conversation_status":null,"messages":[{"id":"fd1d2e37ad004ede9e0bf25d1215002d","site_id":"MLB",
             "client_id":123456789,"from":{"user_id":123456789000},"to":{"user_id":2332423234},"status":"available",
             "subject":null,"text":"Mensaje de prueba","message_date":{"received":"2020-12-05T20:01:46.000Z",
             "available":"2020-12-05T20:01:46.000Z","notified":"2020-12-05T20:01:46.000Z","created":"2020-12-05T20:01:46.000Z",
             "read":null},"message_moderation":{"status":"clean","reason":null,"source":"online",
             "moderation_date":"2020-12-05T20:01:46.000Z"},"message_attachments":null,
             "message_resources":[{"id":"000011122344","name":"packs"},{"id":"475684066","name":"sellers"}],
             "conversation_first_message":false}]}
            """);

        var mensaje = await cliente.GetMessageAsync("tk", "fd1d2e37ad004ede9e0bf25d1215002d");

        var request = Assert.Single(handler.Requests);
        Assert.Equal("/messages/fd1d2e37ad004ede9e0bf25d1215002d", request.RequestUri!.AbsolutePath);
        Assert.Equal("?tag=post_sale", request.RequestUri.Query);
        Assert.Equal("tk", request.Headers.Authorization!.Parameter);
        Assert.NotNull(mensaje);
        Assert.Equal("Mensaje de prueba", mensaje.Text);
        Assert.Equal(123456789000L, mensaje.FromUserId);
        Assert.Equal(2332423234L, mensaje.ToUserId);
        Assert.Equal(new DateTimeOffset(2020, 12, 5, 20, 1, 46, TimeSpan.Zero), mensaje.Fecha);
        Assert.Equal(
            new[] { new MeliMessageRecursoDto("packs", "000011122344"), new MeliMessageRecursoDto("sellers", "475684066") },
            mensaje.Recursos);
    }

    [Fact]
    public void LeerMensaje_FormatoSinHeader_LeeTextoPlanoYRecursoDeLaOrden()
    {
        var mensaje = MercadoLibreApiClient.LeerMensaje("""
            {"message_id":"0033b582a1474fa98c02d229abcec43c","date_received":"2016-09-01T05:15:25.821Z",
             "date":"2016-09-01T05:15:25.821Z","from":{"user_id":123456789},"to":{"user_id":123456780},
             "subject":"Test Item subject","text":{"plain":"Ejemplo de texto"},"site_id":"MLB","resource":"orders",
             "resource_id":"1234567871","status":"available","moderation":{"status":"clean"}}
            """, "0033b582a1474fa98c02d229abcec43c");

        Assert.NotNull(mensaje);
        Assert.Equal("Ejemplo de texto", mensaje.Text);
        Assert.Equal(123456789L, mensaje.FromUserId);
        Assert.Equal(123456780L, mensaje.ToUserId);
        Assert.Equal(new[] { new MeliMessageRecursoDto("orders", "1234567871") }, mensaje.Recursos);
    }

    [Theory]
    [InlineData("""{"messages":[{"id":"otro","text":"x"}]}""")]
    [InlineData("""{"message_id":"otro","text":{"plain":"x"}}""")]
    [InlineData("""{"messages":[]}""")]
    public void LeerMensaje_RespuestaSinElMensajePedido_DevuelveNull(string cuerpo)
        => Assert.Null(MercadoLibreApiClient.LeerMensaje(cuerpo, "pedido"));

    [Fact]
    public async Task GetPack_LeeLasOrdenesDelPaquete_Y404EsNull()
    {
        var (cliente, handler) = BuildCliente();
        handler.Responder = r => r.RequestUri!.AbsolutePath == "/packs/2000006181551917"
            ? Json("""
                {"shipment":{"id":43729529445},"orders":[{"id":2000009047722568},{"id":2000009047707726}],
                 "id":2000006181551917,"status":"released","status_detail":null,"buyer":{"id":1944693439},
                 "date_created":"2024-08-15T17:38:30.000-0400","last_updated":"2024-08-15T17:42:52.000-0400"}
                """)
            : Json("""{"message":"Order do not exists"}""", HttpStatusCode.NotFound);

        var pack = await cliente.GetPackAsync("tk", 2000006181551917);

        Assert.Equal(new[] { 2000009047722568L, 2000009047707726L }, pack!.Orders.Select(o => o.Id));
        Assert.Null(await cliente.GetPackAsync("tk", 5001)); // compra sin pack
    }

    [Fact]
    public async Task GetMessage_404_DevuelveNull()
    {
        var (cliente, handler) = BuildCliente();
        handler.Responder = _ => Json("""{"message":"not found"}""", HttpStatusCode.NotFound);

        Assert.Null(await cliente.GetMessageAsync("tk", "abc"));
    }

    [Fact]
    public async Task GetMessage_403_LanzaConElStatus()
    {
        var (cliente, handler) = BuildCliente();
        handler.Responder = _ => Json("""{"message":"forbidden"}""", HttpStatusCode.Forbidden);

        var error = await Assert.ThrowsAsync<MercadoLibreApiException>(() => cliente.GetMessageAsync("tk", "abc"));
        Assert.Equal(HttpStatusCode.Forbidden, error.StatusCode);
    }
}
