using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Unit.MercadoLibre;

/// <summary>
/// Tests de Fase 16 (preguntas y mensajes). Validan el gating de simulación:
/// en ModoSimulacion=true nunca se llama a la API real, las respuestas reales
/// exigen confirmación explícita, y los registros son idempotentes.
/// </summary>
public class MercadoLibreQuestionMessageServiceTests : IDisposable
{
    private sealed class FakeAuthService : IMercadoLibreAuthService
    {
        public bool EstaConfigurado => true;
        public string BuildAuthorizationUrl() => throw new NotSupportedException();
        public bool ValidarState(string? state) => throw new NotSupportedException();
        public Task<MercadoLibreAccount> HandleOAuthCallbackAsync(string code, CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task<string> GetValidAccessTokenAsync(int accountId, CancellationToken ct = default)
            => Task.FromResult("token-secreto-no-debe-loguearse");
    }

    private readonly TestDbContextFactory _factory;
    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly FakeMercadoLibreApiClient _api;
    private readonly MercadoLibreConfiguracionService _configService;
    private readonly MercadoLibreQuestionService _questionService;
    private readonly MercadoLibreMessageService _messageService;

    public MercadoLibreQuestionMessageServiceTests()
    {
        (_factory, _connection) = MercadoLibreTestDb.Create();
        _context = _factory.CreateDbContext();
        _api = new FakeMercadoLibreApiClient();

        _configService = new MercadoLibreConfiguracionService(
            _factory, NullLogger<MercadoLibreConfiguracionService>.Instance);

        _questionService = new MercadoLibreQuestionService(
            _context, _configService, new FakeAuthService(), _api,
            NullLogger<MercadoLibreQuestionService>.Instance);

        _messageService = new MercadoLibreMessageService(
            _context, _configService, new FakeAuthService(), _api,
            NullLogger<MercadoLibreMessageService>.Instance);
    }

    public void Dispose() => _context.Dispose();

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    private async Task<MercadoLibreAccount> SembrarCuentaAsync(long meliUserId = 777)
    {
        var cuenta = new MercadoLibreAccount
        {
            MeliUserId = meliUserId,
            Nickname = "TEST",
            AccessTokenEncrypted = "x",
            RefreshTokenEncrypted = "x",
            Activa = true
        };
        _context.MercadoLibreAccounts.Add(cuenta);
        await _context.SaveChangesAsync();
        return cuenta;
    }

    private async Task<MercadoLibreListing> SembrarListingAsync(int accountId, string itemId = "MLA111", int? productoId = null)
    {
        var listing = new MercadoLibreListing
        {
            AccountId = accountId,
            ItemId = itemId,
            Titulo = "Listing test",
            Precio = 1000m,
            AvailableQuantity = 5,
            Status = "active",
            ProductoId = productoId
        };
        _context.MercadoLibreListings.Add(listing);
        await _context.SaveChangesAsync();
        return listing;
    }

    private async Task<MercadoLibreOrder> SembrarOrdenAsync(int accountId, long meliOrderId = 5001, long? buyerId = 888)
    {
        var orden = new MercadoLibreOrder
        {
            AccountId = accountId,
            MeliOrderId = meliOrderId,
            Status = "paid",
            TotalAmount = 1000m,
            FechaCreacionUtc = DateTime.UtcNow,
            BuyerId = buyerId
        };
        _context.MercadoLibreOrders.Add(orden);
        await _context.SaveChangesAsync();
        return orden;
    }

    private async Task DesactivarSimulacionAsync()
    {
        var config = await _configService.GetAsync();
        await using var ctx = _factory.CreateDbContext();
        var c = await ctx.MercadoLibreConfiguraciones.FirstAsync(x => x.Id == config.Id);
        c.ModoSimulacion = false;
        ctx.CambioModoMercadoLibrePermitido = true; // El modo solo lo cambia MercadoLibreModoService (MercadoLibreModoSaveGuard): la preparación del escenario lo habilita explícitamente.
        await ctx.SaveChangesAsync();
    }

    // ==================================================================
    // Preguntas
    // ==================================================================

    [Fact]
    public async Task SimularPregunta_CreaPreguntaPendienteSimulada()
    {
        var cuenta = await SembrarCuentaAsync();
        var listing = await SembrarListingAsync(cuenta.Id);

        var r = await _questionService.SimularPreguntaAsync(listing.Id, "¿Tiene stock?", "tester");

        Assert.True(r.Ok);
        var pregunta = await _context.MercadoLibreQuestions.SingleAsync();
        Assert.Equal(MercadoLibreQuestionEstado.Pendiente, pregunta.Estado);
        Assert.True(pregunta.EsSimulada);
        Assert.Equal(listing.Id, pregunta.ListingId);
        Assert.Equal("MLA111", pregunta.ItemId);
    }

    [Fact]
    public async Task ResponderPreguntaSimulada_NoLlamaMl_GuardaLocal()
    {
        var cuenta = await SembrarCuentaAsync();
        var listing = await SembrarListingAsync(cuenta.Id);
        var sim = await _questionService.SimularPreguntaAsync(listing.Id, "¿Color?", "tester");

        var r = await _questionService.ResponderPreguntaAsync(sim.Id!.Value, "Negro", confirmarReal: true, "tester");

        Assert.True(r.Ok);
        Assert.Empty(_api.AnswerQuestionCalls); // nunca llamó a Mercado Libre
        var pregunta = await _context.MercadoLibreQuestions.SingleAsync();
        Assert.Equal(MercadoLibreQuestionEstado.Respondida, pregunta.Estado);
        Assert.True(pregunta.EsSimulada);
        Assert.Equal("Negro", pregunta.RespuestaTexto);
    }

    [Fact]
    public async Task ResponderPreguntaReal_BloqueadaConModoSimulacion_NoLlamaMl()
    {
        var cuenta = await SembrarCuentaAsync();
        var listing = await SembrarListingAsync(cuenta.Id);
        // Pregunta "real" (no simulada) que llegó por webhook, con ModoSimulacion=true.
        _context.MercadoLibreQuestions.Add(new MercadoLibreQuestion
        {
            AccountId = cuenta.Id,
            QuestionId = 6001,
            ListingId = listing.Id,
            ItemId = listing.ItemId,
            TextoPregunta = "Pregunta real",
            Estado = MercadoLibreQuestionEstado.Pendiente,
            EsSimulada = false
        });
        await _context.SaveChangesAsync();
        var id = await _context.MercadoLibreQuestions.Select(q => q.Id).SingleAsync();

        var r = await _questionService.ResponderPreguntaAsync(id, "respuesta", confirmarReal: true, "tester");

        Assert.True(r.Ok);
        Assert.Empty(_api.AnswerQuestionCalls); // simulación: NO se envió a ML
        var pregunta = await _context.MercadoLibreQuestions.SingleAsync();
        Assert.True(pregunta.EsSimulada); // quedó marcada como respuesta local
    }

    [Fact]
    public async Task ResponderPreguntaReal_SinConfirmacion_SeBloquea()
    {
        var cuenta = await SembrarCuentaAsync();
        var listing = await SembrarListingAsync(cuenta.Id);
        await DesactivarSimulacionAsync();

        _context.MercadoLibreQuestions.Add(new MercadoLibreQuestion
        {
            AccountId = cuenta.Id,
            QuestionId = 6002,
            ListingId = listing.Id,
            ItemId = listing.ItemId,
            TextoPregunta = "Pregunta real",
            Estado = MercadoLibreQuestionEstado.Pendiente,
            EsSimulada = false
        });
        await _context.SaveChangesAsync();
        var id = await _context.MercadoLibreQuestions.Select(q => q.Id).SingleAsync();

        var r = await _questionService.ResponderPreguntaAsync(id, "respuesta", confirmarReal: false, "tester");

        Assert.False(r.Ok);
        Assert.Contains("confirmación", r.Mensaje);
        Assert.Empty(_api.AnswerQuestionCalls);
    }

    [Fact]
    public async Task ResponderPreguntaReal_ConfirmadaYModoReal_LlamaMl()
    {
        var cuenta = await SembrarCuentaAsync();
        var listing = await SembrarListingAsync(cuenta.Id);
        await DesactivarSimulacionAsync();

        _context.MercadoLibreQuestions.Add(new MercadoLibreQuestion
        {
            AccountId = cuenta.Id,
            QuestionId = 6003,
            ListingId = listing.Id,
            ItemId = listing.ItemId,
            TextoPregunta = "Pregunta real",
            Estado = MercadoLibreQuestionEstado.Pendiente,
            EsSimulada = false
        });
        await _context.SaveChangesAsync();
        var id = await _context.MercadoLibreQuestions.Select(q => q.Id).SingleAsync();

        var r = await _questionService.ResponderPreguntaAsync(id, "Sí, hay stock", confirmarReal: true, "tester");

        Assert.True(r.Ok);
        Assert.Single(_api.AnswerQuestionCalls);
        Assert.Equal((6003L, "Sí, hay stock"), _api.AnswerQuestionCalls[0]);
        var pregunta = await _context.MercadoLibreQuestions.SingleAsync();
        Assert.Equal(MercadoLibreQuestionEstado.Respondida, pregunta.Estado);
        Assert.False(pregunta.EsSimulada);
    }

    // ── Notificaciones de preguntas (CONS-1). Mercado Libre no firma sus notificaciones y el user_id de la cuenta es
    // público: una pregunta entra a la bandeja solo si la API, con el token de la cuenta, confirma que existe y es suya. ──

    private static MeliQuestionDto PreguntaMl(long id, long sellerId = 777, string itemId = "MLA111", string texto = "¿Tiene stock?")
        => new()
        {
            Id = id,
            SellerId = sellerId,
            ItemId = itemId,
            Text = texto,
            Status = "UNANSWERED",
            From = new MeliQuestionFromDto { Id = 888 },
            DateCreated = new DateTimeOffset(2026, 12, 16, 15, 0, 0, TimeSpan.Zero)
        };

    private async Task<MercadoLibreConfiguracion> ConfigRealAsync()
    {
        await DesactivarSimulacionAsync();
        return await _configService.GetAsync();
    }

    [Fact]
    public async Task RegistrarDesdeWebhook_PreguntaPropiaVerificada_SeIncorporaConTextoYPublicacion()
    {
        var cuenta = await SembrarCuentaAsync();
        var listing = await SembrarListingAsync(cuenta.Id, productoId: null);
        var config = await ConfigRealAsync();
        _api.Preguntas[7001] = PreguntaMl(7001);

        var registro = await _questionService.RegistrarDesdeWebhookAsync(7001, cuenta.Id, config);

        Assert.Null(registro.Nota);
        var pregunta = await _context.MercadoLibreQuestions.SingleAsync();
        Assert.Equal(registro.Id, pregunta.Id);
        Assert.Equal("¿Tiene stock?", pregunta.TextoPregunta);
        Assert.Equal(listing.Id, pregunta.ListingId);
        Assert.Equal(888L, pregunta.MeliUserId);
        Assert.Equal(MercadoLibreQuestionEstado.Pendiente, pregunta.Estado);
        Assert.False(pregunta.EsSimulada);
        Assert.Equal("token-secreto-no-debe-loguearse", _api.UltimoAccessTokenUsado); // token de la cuenta notificada
    }

    [Fact]
    public async Task RegistrarDesdeWebhook_MismoQuestionId_NoDuplicaNiVuelveAPedirla()
    {
        var cuenta = await SembrarCuentaAsync();
        var config = await ConfigRealAsync();
        _api.Preguntas[7001] = PreguntaMl(7001);

        var primero = await _questionService.RegistrarDesdeWebhookAsync(7001, cuenta.Id, config);
        var segundo = await _questionService.RegistrarDesdeWebhookAsync(7001, cuenta.Id, config);

        Assert.Equal(primero.Id, segundo.Id);
        Assert.Equal(1, await _context.MercadoLibreQuestions.CountAsync());
        Assert.Equal(1, _api.GetQuestionCalls);
    }

    [Fact]
    public async Task RegistrarDesdeWebhook_PreguntaQueNoExisteEnMl_NoCreaNada()
    {
        var cuenta = await SembrarCuentaAsync();
        var config = await ConfigRealAsync();

        var registro = await _questionService.RegistrarDesdeWebhookAsync(7002, cuenta.Id, config);

        Assert.Null(registro.Id);
        Assert.Contains("no tiene la pregunta", registro.Nota);
        Assert.False(await _context.MercadoLibreQuestions.AnyAsync());
    }

    [Fact]
    public async Task RegistrarDesdeWebhook_PreguntaDeOtroVendedor_NoCreaNada()
    {
        var cuenta = await SembrarCuentaAsync();
        var config = await ConfigRealAsync();
        _api.Preguntas[7003] = PreguntaMl(7003, sellerId: 999);

        var registro = await _questionService.RegistrarDesdeWebhookAsync(7003, cuenta.Id, config);

        Assert.Null(registro.Id);
        Assert.Contains("no es de la cuenta notificada", registro.Nota);
        Assert.False(await _context.MercadoLibreQuestions.AnyAsync());
    }

    [Fact]
    public async Task RegistrarDesdeWebhook_ConModoSimulacion_NoLlamaALaApiNiIncorpora()
    {
        var cuenta = await SembrarCuentaAsync();
        var config = await _configService.GetAsync(); // ModoSimulacion=true
        _api.Preguntas[7004] = PreguntaMl(7004);

        var registro = await _questionService.RegistrarDesdeWebhookAsync(7004, cuenta.Id, config);

        Assert.Equal(MercadoLibreVerificacionWebhook.NotaModoSimulacion, registro.Nota);
        Assert.Equal(0, _api.GetQuestionCalls);
        Assert.False(await _context.MercadoLibreQuestions.AnyAsync());
    }

    public static TheoryData<Exception> ErroresTemporales() => new()
    {
        new MercadoLibreApiException("caída", HttpStatusCode.ServiceUnavailable),
        new MercadoLibreApiException("límite", HttpStatusCode.TooManyRequests),
        new MercadoLibreApiException("token", HttpStatusCode.Unauthorized),
        new MercadoLibreApiException("sin status"),
        new HttpRequestException("red"),
        new TaskCanceledException("tiempo agotado"),
    };

    [Theory]
    [MemberData(nameof(ErroresTemporales))]
    public async Task RegistrarDesdeWebhook_ErrorTemporalDeLaApi_SePropagaParaReintentar_YNoCreaNada(Exception error)
    {
        var cuenta = await SembrarCuentaAsync();
        var config = await ConfigRealAsync();
        _api.Preguntas[7005] = PreguntaMl(7005);
        _api.ErroresLectura.Enqueue(error);

        await Assert.ThrowsAsync(error.GetType(),
            () => _questionService.RegistrarDesdeWebhookAsync(7005, cuenta.Id, config));

        Assert.False(await _context.MercadoLibreQuestions.AnyAsync());
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task RegistrarDesdeWebhook_RechazoDefinitivoDeLaApi_NoCreaNadaNiReintenta(HttpStatusCode status)
    {
        var cuenta = await SembrarCuentaAsync();
        var config = await ConfigRealAsync();
        _api.ErroresLectura.Enqueue(new MercadoLibreApiException("rechazo", status));

        var registro = await _questionService.RegistrarDesdeWebhookAsync(7006, cuenta.Id, config);

        Assert.Contains($"status {(int)status}", registro.Nota);
        Assert.False(await _context.MercadoLibreQuestions.AnyAsync());
    }

    [Fact]
    public async Task RegistrarDesdeWebhook_PreguntaQueQuedoSinTexto_SeCompletaAlVerificar()
    {
        // Fila que dejaba la versión anterior, que registraba la notificación sin leerla en Mercado Libre.
        var cuenta = await SembrarCuentaAsync();
        _context.MercadoLibreQuestions.Add(new MercadoLibreQuestion
        {
            AccountId = cuenta.Id,
            QuestionId = 7007,
            TextoPregunta = MercadoLibreQuestionService.TextoPendiente,
            Estado = MercadoLibreQuestionEstado.Pendiente,
            EsSimulada = false
        });
        await _context.SaveChangesAsync();
        var config = await ConfigRealAsync();
        _api.Preguntas[7007] = PreguntaMl(7007);

        var registro = await _questionService.RegistrarDesdeWebhookAsync(7007, cuenta.Id, config);

        var pregunta = await _context.MercadoLibreQuestions.SingleAsync();
        Assert.Equal(registro.Id, pregunta.Id);
        Assert.Equal("¿Tiene stock?", pregunta.TextoPregunta);
        Assert.Equal("MLA111", pregunta.ItemId);
    }

    [Fact]
    public async Task RegistrarDesdeWebhook_PreguntaQueQuedoSinTexto_NoSeTocaSiLaApiNoLaConfirma()
    {
        var cuenta = await SembrarCuentaAsync();
        _context.MercadoLibreQuestions.Add(new MercadoLibreQuestion
        {
            AccountId = cuenta.Id,
            QuestionId = 7008,
            TextoPregunta = MercadoLibreQuestionService.TextoPendiente,
            Estado = MercadoLibreQuestionEstado.Pendiente,
            EsSimulada = false
        });
        await _context.SaveChangesAsync();
        var config = await ConfigRealAsync();
        _api.Preguntas[7008] = PreguntaMl(7008, sellerId: 999);

        var registro = await _questionService.RegistrarDesdeWebhookAsync(7008, cuenta.Id, config);

        Assert.Null(registro.Id);
        Assert.Equal(MercadoLibreQuestionService.TextoPendiente, (await _context.MercadoLibreQuestions.SingleAsync()).TextoPregunta);
    }

    [Fact]
    public async Task PreguntaSimularYResponder_NoEscribeTokenEnLogs()
    {
        var cuenta = await SembrarCuentaAsync();
        var listing = await SembrarListingAsync(cuenta.Id);
        var sim = await _questionService.SimularPreguntaAsync(listing.Id, "¿stock?", "tester");
        await _questionService.ResponderPreguntaAsync(sim.Id!.Value, "sí", confirmarReal: false, "tester");

        var logs = await _context.MercadoLibreSyncLogs.AsNoTracking().ToListAsync();
        Assert.NotEmpty(logs);
        Assert.DoesNotContain(logs, l => (l.Detalle ?? "").Contains("token", StringComparison.OrdinalIgnoreCase));
    }

    // ==================================================================
    // Mensajes
    // ==================================================================

    [Fact]
    public async Task SimularMensaje_CreaMensajeEntranteSimulado()
    {
        var cuenta = await SembrarCuentaAsync();
        var orden = await SembrarOrdenAsync(cuenta.Id);

        var r = await _messageService.SimularMensajeAsync(orden.Id, "Hola, ¿cuándo llega?", "tester");

        Assert.True(r.Ok);
        var mensaje = await _context.MercadoLibreMessages.SingleAsync();
        Assert.Equal(MercadoLibreMessageDireccion.Entrante, mensaje.Direccion);
        Assert.True(mensaje.EsSimulado);
        Assert.Equal(orden.Id, mensaje.OrderId);
    }

    [Fact]
    public async Task ResponderMensajeSimulado_NoLlamaMl_GuardaLocal()
    {
        var cuenta = await SembrarCuentaAsync();
        var orden = await SembrarOrdenAsync(cuenta.Id);

        var r = await _messageService.ResponderMensajeAsync(orden.Id, "Llega mañana", confirmarReal: true, "tester");

        Assert.True(r.Ok);
        Assert.Empty(_api.SendMessageCalls);
        var mensaje = await _context.MercadoLibreMessages.SingleAsync();
        Assert.Equal(MercadoLibreMessageDireccion.Saliente, mensaje.Direccion);
        Assert.True(mensaje.EsSimulado);
    }

    [Fact]
    public async Task ResponderMensajeReal_SinConfirmacion_SeBloquea()
    {
        var cuenta = await SembrarCuentaAsync();
        var orden = await SembrarOrdenAsync(cuenta.Id);
        await DesactivarSimulacionAsync();

        var r = await _messageService.ResponderMensajeAsync(orden.Id, "hola", confirmarReal: false, "tester");

        Assert.False(r.Ok);
        Assert.Contains("confirmación", r.Mensaje);
        Assert.Empty(_api.SendMessageCalls);
    }

    [Fact]
    public async Task ResponderMensajeReal_ConfirmadaYModoReal_LlamaMl()
    {
        var cuenta = await SembrarCuentaAsync();
        var orden = await SembrarOrdenAsync(cuenta.Id);
        await DesactivarSimulacionAsync();

        var r = await _messageService.ResponderMensajeAsync(orden.Id, "Llega mañana", confirmarReal: true, "tester");

        Assert.True(r.Ok);
        Assert.Single(_api.SendMessageCalls);
        var call = _api.SendMessageCalls[0];
        Assert.Equal(orden.MeliOrderId, call.PackId);
        Assert.Equal(cuenta.MeliUserId, call.SellerId);
        Assert.Equal(orden.BuyerId!.Value, call.BuyerUserId);
        var mensaje = await _context.MercadoLibreMessages.SingleAsync();
        Assert.False(mensaje.EsSimulado);
        Assert.Equal(MercadoLibreMessageEstado.Enviado, mensaje.Estado);
    }

    [Fact]
    public async Task ResponderMensajeReal_OrdenConMensajeSimulado_NoLlamaMl()
    {
        var cuenta = await SembrarCuentaAsync();
        var orden = await SembrarOrdenAsync(cuenta.Id);
        await _messageService.SimularMensajeAsync(orden.Id, "consulta QA", "tester");
        await DesactivarSimulacionAsync();

        var r = await _messageService.ResponderMensajeAsync(orden.Id, "respuesta", confirmarReal: true, "tester");

        Assert.True(r.Ok);
        Assert.Empty(_api.SendMessageCalls); // conversación simulada local: nunca toca ML
    }

    // ── Notificaciones de mensajes (CONS-1): entran solo si GET /messages/{id} con el token de la cuenta confirma que la
    // cuenta participa. La orden sale del mensaje verificado, nunca de la notificación. ──

    private static MeliMessageDetalleDto MensajeMl(string id, long from = 888, long to = 777, long packId = 5001, long sellerId = 777)
        => new()
        {
            Id = id,
            Text = "¿Cuándo llega?",
            FromUserId = from,
            ToUserId = to,
            Fecha = new DateTimeOffset(2026, 12, 16, 16, 0, 0, TimeSpan.Zero),
            Recursos = { new MeliMessageRecursoDto("packs", packId.ToString()), new MeliMessageRecursoDto("sellers", sellerId.ToString()) },
            RawJson = "{}"
        };

    private async Task<MercadoLibreConfiguracion> ConfigRealParaMensajesAsync()
    {
        await DesactivarSimulacionAsync();
        return await _configService.GetAsync();
    }

    [Fact]
    public async Task RegistrarMensajeDesdeWebhook_MensajeDelCompradorVerificado_SeIncorporaConSuOrden()
    {
        var cuenta = await SembrarCuentaAsync();
        var orden = await SembrarOrdenAsync(cuenta.Id, meliOrderId: 5001);
        var config = await ConfigRealParaMensajesAsync();
        _api.MensajesPorId["3f6da1e35ac84f70a24af7360d24c7bc"] = MensajeMl("3f6da1e35ac84f70a24af7360d24c7bc");

        var registro = await _messageService.RegistrarDesdeWebhookAsync("3f6da1e35ac84f70a24af7360d24c7bc", cuenta.Id, config);

        Assert.Null(registro.Nota);
        var mensaje = await _context.MercadoLibreMessages.SingleAsync();
        Assert.Equal("¿Cuándo llega?", mensaje.Texto);
        Assert.Equal(orden.Id, mensaje.OrderId);
        Assert.Equal(5001L, mensaje.MeliOrderId);
        Assert.Equal(888L, mensaje.MeliUserId);
        Assert.Equal(MercadoLibreMessageDireccion.Entrante, mensaje.Direccion);
        Assert.Equal(MercadoLibreMessageEstado.Recibido, mensaje.Estado);
        Assert.False(mensaje.EsSimulado);
        Assert.Equal(1, _api.GetPackCalls); // compra sin pack: GET /packs da 404 y el id es el de la orden
    }

    [Fact]
    public async Task RegistrarMensajeDesdeWebhook_PackConVariasOrdenes_SeVinculaALaOrdenImportadaDelPack()
    {
        // Hallazgo de Codex sobre el delta: un pack agrupa varias órdenes y su id no es el de ninguna.
        var cuenta = await SembrarCuentaAsync();
        var orden = await SembrarOrdenAsync(cuenta.Id, meliOrderId: 5002);
        var config = await ConfigRealParaMensajesAsync();
        _api.MensajesPorId["m-pack"] = MensajeMl("m-pack", packId: 9001);
        _api.Packs[9001] = new MeliPackDto
        {
            Id = 9001,
            Orders = { new MeliPackOrderDto { Id = 5001 }, new MeliPackOrderDto { Id = 5002 } }
        };

        await _messageService.RegistrarDesdeWebhookAsync("m-pack", cuenta.Id, config);

        var mensaje = await _context.MercadoLibreMessages.SingleAsync();
        Assert.Equal(orden.Id, mensaje.OrderId);
        Assert.Equal(5002L, mensaje.MeliOrderId);
        Assert.Equal(1, _api.GetPackCalls);
    }

    [Fact]
    public async Task RegistrarMensajeDesdeWebhook_PackQueCoincideConOtraOrdenImportada_NoSeVinculaAEsaOrden()
    {
        // Revisión de Codex del delta de packs (alta): el id de un pack puede coincidir con el de otra orden de la cuenta.
        var cuenta = await SembrarCuentaAsync();
        await SembrarOrdenAsync(cuenta.Id, meliOrderId: 9001);
        var delPack = await SembrarOrdenAsync(cuenta.Id, meliOrderId: 5002);
        var config = await ConfigRealParaMensajesAsync();
        _api.MensajesPorId["m-pack"] = MensajeMl("m-pack", packId: 9001);
        _api.Packs[9001] = new MeliPackDto { Id = 9001, Orders = { new MeliPackOrderDto { Id = 5002 } } };

        await _messageService.RegistrarDesdeWebhookAsync("m-pack", cuenta.Id, config);

        var mensaje = await _context.MercadoLibreMessages.SingleAsync();
        Assert.Equal(delPack.Id, mensaje.OrderId);
        Assert.Equal(5002L, mensaje.MeliOrderId);
    }

    [Fact]
    public async Task RegistrarMensajeDesdeWebhook_RepeticionDeLaNotificacion_VinculaLaOrdenImportadaDespues()
    {
        var cuenta = await SembrarCuentaAsync();
        var config = await ConfigRealParaMensajesAsync();
        _api.MensajesPorId["m-1"] = MensajeMl("m-1", packId: 5001);
        await _messageService.RegistrarDesdeWebhookAsync("m-1", cuenta.Id, config);
        Assert.Null((await _context.MercadoLibreMessages.AsNoTracking().SingleAsync()).OrderId);

        var orden = await SembrarOrdenAsync(cuenta.Id, meliOrderId: 5001);
        await _messageService.RegistrarDesdeWebhookAsync("m-1", cuenta.Id, config);

        Assert.Equal(orden.Id, (await _context.MercadoLibreMessages.AsNoTracking().SingleAsync()).OrderId);
        Assert.Equal(1, _api.GetMessageCalls); // la repetición no vuelve a consultar el mensaje
    }

    /// <summary>Guarda la orden justo antes de que se guarde el primer mensaje, como una importación concurrente.</summary>
    private sealed class OrdenImportadaAntesDeGuardarElMensaje(Func<Task> importar) : Microsoft.EntityFrameworkCore.Diagnostics.SaveChangesInterceptor
    {
        private bool _hecho;

        public override async ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int>> SavingChangesAsync(
            Microsoft.EntityFrameworkCore.Diagnostics.DbContextEventData eventData,
            Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (!_hecho && eventData.Context!.ChangeTracker.Entries<MercadoLibreMessage>().Any(e => e.State == EntityState.Added))
            {
                _hecho = true;
                await importar();
            }

            return result;
        }
    }

    [Fact]
    public async Task RegistrarMensajeDesdeWebhook_OrdenImportadaEntreLaResolucionYElGuardado_QuedaVinculada()
    {
        // Revisión de Codex del delta de packs (media): la importación guarda la orden y busca mensajes pendientes antes de
        // que el webhook guarde el mensaje, que ya había resuelto que la orden no estaba.
        var cuenta = await SembrarCuentaAsync();
        var config = await ConfigRealParaMensajesAsync();
        _api.MensajesPorId["m-carrera"] = MensajeMl("m-carrera", packId: 5001);

        var ordenId = 0;
        var interceptor = new OrdenImportadaAntesDeGuardarElMensaje(async () =>
        {
            await using var importacion = _factory.CreateDbContext();
            var orden = new MercadoLibreOrder
            {
                AccountId = cuenta.Id,
                MeliOrderId = 5001,
                Status = "paid",
                TotalAmount = 1000m,
                FechaCreacionUtc = DateTime.UtcNow
            };
            importacion.MercadoLibreOrders.Add(orden);
            await importacion.SaveChangesAsync();
            ordenId = orden.Id;
            // La importación busca mensajes pendientes ahora y no encuentra ninguno: el mensaje todavía no se guardó.
            Assert.False(await importacion.MercadoLibreMessages.AnyAsync());
        });
        var opciones = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).AddInterceptors(interceptor).Options;
        await using var contexto = new AppDbContext(opciones);
        var servicio = new MercadoLibreMessageService(
            contexto, _configService, new FakeAuthService(), _api, NullLogger<MercadoLibreMessageService>.Instance);

        await servicio.RegistrarDesdeWebhookAsync("m-carrera", cuenta.Id, config);

        Assert.NotEqual(0, ordenId);
        Assert.Equal(ordenId, (await _context.MercadoLibreMessages.AsNoTracking().SingleAsync()).OrderId);
    }

    [Fact]
    public async Task RegistrarMensajeDesdeWebhook_PackSinOrdenesImportadas_GuardaElIdDeUnaOrdenYNoElDelPack()
    {
        var cuenta = await SembrarCuentaAsync();
        var config = await ConfigRealParaMensajesAsync();
        _api.MensajesPorId["m-pack"] = MensajeMl("m-pack", packId: 9001);
        _api.Packs[9001] = new MeliPackDto { Id = 9001, Orders = { new MeliPackOrderDto { Id = 5001 } } };

        await _messageService.RegistrarDesdeWebhookAsync("m-pack", cuenta.Id, config);

        var mensaje = await _context.MercadoLibreMessages.SingleAsync();
        Assert.Null(mensaje.OrderId);
        Assert.Equal(5001L, mensaje.MeliOrderId); // la importación de la orden 5001 lo vincula
    }

    [Fact]
    public async Task RegistrarMensajeDesdeWebhook_RecursoOrders_SeVinculaSinConsultarElPack()
    {
        var cuenta = await SembrarCuentaAsync();
        var orden = await SembrarOrdenAsync(cuenta.Id, meliOrderId: 5003);
        var config = await ConfigRealParaMensajesAsync();
        _api.MensajesPorId["m-orden"] = new MeliMessageDetalleDto
        {
            Id = "m-orden",
            Text = "Hola",
            FromUserId = 888,
            ToUserId = 777,
            Recursos = { new MeliMessageRecursoDto("orders", "5003") }
        };

        await _messageService.RegistrarDesdeWebhookAsync("m-orden", cuenta.Id, config);

        Assert.Equal(orden.Id, (await _context.MercadoLibreMessages.SingleAsync()).OrderId);
        Assert.Equal(0, _api.GetPackCalls);
    }

    [Fact]
    public async Task RegistrarMensajeDesdeWebhook_MensajeDelVendedor_QuedaComoSaliente()
    {
        var cuenta = await SembrarCuentaAsync();
        var config = await ConfigRealParaMensajesAsync();
        _api.MensajesPorId["m-out"] = MensajeMl("m-out", from: 777, to: 3037674934);

        await _messageService.RegistrarDesdeWebhookAsync("m-out", cuenta.Id, config);

        var mensaje = await _context.MercadoLibreMessages.SingleAsync();
        Assert.Equal(MercadoLibreMessageDireccion.Saliente, mensaje.Direccion);
        Assert.Equal(MercadoLibreMessageEstado.Enviado, mensaje.Estado);
    }

    [Fact]
    public async Task RegistrarMensajeDesdeWebhook_OrdenDeOtraCuenta_NoSeVincula()
    {
        var cuenta = await SembrarCuentaAsync();
        var otra = await SembrarCuentaAsync(meliUserId: 999);
        await SembrarOrdenAsync(otra.Id, meliOrderId: 5001);
        var config = await ConfigRealParaMensajesAsync();
        _api.MensajesPorId["m-1"] = MensajeMl("m-1");

        await _messageService.RegistrarDesdeWebhookAsync("m-1", cuenta.Id, config);

        Assert.Null((await _context.MercadoLibreMessages.SingleAsync()).OrderId);
    }

    [Fact]
    public async Task RegistrarMensajeDesdeWebhook_MismoMessageId_NoDuplicaNiVuelveAPedirlo()
    {
        var cuenta = await SembrarCuentaAsync();
        var config = await ConfigRealParaMensajesAsync();
        _api.MensajesPorId["m-1"] = MensajeMl("m-1");

        await _messageService.RegistrarDesdeWebhookAsync("m-1", cuenta.Id, config);
        await _messageService.RegistrarDesdeWebhookAsync("m-1", cuenta.Id, config);

        Assert.Equal(1, await _context.MercadoLibreMessages.CountAsync());
        Assert.Equal(1, _api.GetMessageCalls);
    }

    [Fact]
    public async Task RegistrarMensajeDesdeWebhook_MensajeQueNoExisteEnMl_NoCreaNada()
    {
        var cuenta = await SembrarCuentaAsync();
        var config = await ConfigRealParaMensajesAsync();

        var registro = await _messageService.RegistrarDesdeWebhookAsync("m-falso", cuenta.Id, config);

        Assert.Contains("no tiene el mensaje", registro.Nota);
        Assert.False(await _context.MercadoLibreMessages.AnyAsync());
    }

    [Fact]
    public async Task RegistrarMensajeDesdeWebhook_MensajeEnElQueLaCuentaNoParticipa_NoCreaNada()
    {
        var cuenta = await SembrarCuentaAsync();
        var config = await ConfigRealParaMensajesAsync();
        _api.MensajesPorId["m-ajeno"] = MensajeMl("m-ajeno", from: 1, to: 2, sellerId: 3);

        var registro = await _messageService.RegistrarDesdeWebhookAsync("m-ajeno", cuenta.Id, config);

        Assert.Contains("no es de la cuenta notificada", registro.Nota);
        Assert.False(await _context.MercadoLibreMessages.AnyAsync());
    }

    [Fact]
    public async Task RegistrarMensajeDesdeWebhook_ConModoSimulacion_NoLlamaALaApiNiIncorpora()
    {
        var cuenta = await SembrarCuentaAsync();
        var config = await _configService.GetAsync(); // ModoSimulacion=true
        _api.MensajesPorId["m-1"] = MensajeMl("m-1");

        var registro = await _messageService.RegistrarDesdeWebhookAsync("m-1", cuenta.Id, config);

        Assert.Equal(MercadoLibreVerificacionWebhook.NotaModoSimulacion, registro.Nota);
        Assert.Equal(0, _api.GetMessageCalls);
        Assert.False(await _context.MercadoLibreMessages.AnyAsync());
    }

    [Theory]
    [MemberData(nameof(ErroresTemporales))]
    public async Task RegistrarMensajeDesdeWebhook_ErrorTemporalDeLaApi_SePropagaParaReintentar(Exception error)
    {
        var cuenta = await SembrarCuentaAsync();
        var config = await ConfigRealParaMensajesAsync();
        _api.MensajesPorId["m-1"] = MensajeMl("m-1");
        _api.ErroresLectura.Enqueue(error);

        await Assert.ThrowsAsync(error.GetType(),
            () => _messageService.RegistrarDesdeWebhookAsync("m-1", cuenta.Id, config));

        Assert.False(await _context.MercadoLibreMessages.AnyAsync());
    }

    [Theory]
    [InlineData("../users/me")]
    [InlineData("a b")]
    [InlineData("")]
    public async Task RegistrarMensajeDesdeWebhook_IdNoValido_NoLlamaALaApiNiCreaNada(string messageId)
    {
        var cuenta = await SembrarCuentaAsync();
        var config = await ConfigRealParaMensajesAsync();

        var registro = await _messageService.RegistrarDesdeWebhookAsync(messageId, cuenta.Id, config);

        Assert.Contains("no válido", registro.Nota);
        Assert.Equal(0, _api.GetMessageCalls);
        Assert.False(await _context.MercadoLibreMessages.AnyAsync());
    }

    [Fact]
    public async Task RegistrarMensajeDesdeWebhook_MensajeQueQuedoSinTexto_SeCompletaAlVerificar()
    {
        var cuenta = await SembrarCuentaAsync();
        _context.MercadoLibreMessages.Add(new MercadoLibreMessage
        {
            AccountId = cuenta.Id,
            MessageId = "m-viejo",
            Texto = MercadoLibreMessageService.TextoPendiente,
            Direccion = MercadoLibreMessageDireccion.Entrante,
            Estado = MercadoLibreMessageEstado.Recibido,
            EsSimulado = false
        });
        await _context.SaveChangesAsync();
        var config = await ConfigRealParaMensajesAsync();
        _api.MensajesPorId["m-viejo"] = MensajeMl("m-viejo");

        var registro = await _messageService.RegistrarDesdeWebhookAsync("m-viejo", cuenta.Id, config);

        var mensaje = await _context.MercadoLibreMessages.SingleAsync();
        Assert.Equal(registro.Id, mensaje.Id);
        Assert.Equal("¿Cuándo llega?", mensaje.Texto);
    }
}
