using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Tests.Unit.MercadoLibre;

/// <summary>
/// Tests de Fase J: el procesador de webhooks consume eventos pendientes en
/// forma idempotente (dedup por topic+resource) con reintentos acotados.
/// </summary>
public partial class MercadoLibreWebhookProcessorTests : IDisposable
{
    private sealed class FakeAuthService : IMercadoLibreAuthService
    {
        public bool EstaConfigurado => true;
        public string BuildAuthorizationUrl() => throw new NotSupportedException();
        public bool ValidarState(string? state) => throw new NotSupportedException();
        public Task<MercadoLibreAccount> HandleOAuthCallbackAsync(string code, CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task<string> GetValidAccessTokenAsync(int accountId, CancellationToken ct = default)
            => Task.FromResult("token-test");
    }

    private sealed class FakeOrderService : IMercadoLibreOrderService
    {
        public List<(int AccountId, long MeliOrderId)> Importadas { get; } = new();
        public bool LanzarError { get; set; }

        public Task<MercadoLibreOrder> ImportarOrdenAsync(int accountId, long meliOrderId, CancellationToken ct = default)
        {
            if (LanzarError)
                throw new InvalidOperationException("Fallo simulado de importación");

            Importadas.Add((accountId, meliOrderId));
            return Task.FromResult(new MercadoLibreOrder { AccountId = accountId, MeliOrderId = meliOrderId });
        }

        public Task<int> ImportarOrdenesRecientesAsync(int accountId, DateTime? desdeUtc = null, CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task<MercadoLibreOrderSimulationResult> CrearOrdenSimuladaAsync(
            string usuario, bool permitirPorDevelopment = false, CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task<MercadoLibreOrderSimulationResult> CrearOrdenOperativaSimuladaAsync(
            string usuario, bool permitirPorDevelopment = false, CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task<MercadoLibreOrderProcessResult> CrearVentaInternaAsync(int orderId, string usuario, CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task RegistrarLiquidacionAsync(int orderId, decimal netoReal, string usuario, CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task DecidirDevolucionAsync(int orderId, MercadoLibreDevolucionEstado decision, string? nota, string usuario, CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task<MercadoLibreOrderSimulationResult> SimularClaimAsync(
            int orderId,
            MercadoLibreClaimTipo tipo,
            string? motivo,
            string usuario,
            bool permitirPorDevelopment = false,
            CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task ResolverClaimAsync(
            int claimId,
            MercadoLibreClaimAccionStock accionStock,
            MercadoLibreClaimAccionEconomica accionEconomica,
            string? resolucionManual,
            string? observaciones,
            string usuario,
            CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task AsignarUnidadesAsync(int orderId, int orderItemId, IReadOnlyCollection<int> unidadIds, string usuario, CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task MarcarIgnoradaAsync(int orderId, string usuario, CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task ActualizarEnvioAsync(int orderId, CancellationToken ct = default) => Task.CompletedTask;
        public Task<MercadoLibreOrderSimulationResult> SimularEnvioAsync(
            int orderId, string escenario, string usuario, bool permitirPorDevelopment = false, CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task<List<TheBuryProject.ViewModels.MercadoLibreOrderViewModel>> GetOrdenesAsync(string? filtro = null, CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task<TheBuryProject.ViewModels.MercadoLibreOrderDetalleViewModel?> GetOrdenAsync(int orderId, CancellationToken ct = default)
            => throw new NotSupportedException();
    }

    private sealed class FakePrecioVigenteResolver : IPrecioVigenteResolver
    {
        public Task<PrecioVigenteResultado?> ResolverAsync(int productoId, int? listaId = null, DateTime? fecha = null)
            => Task.FromResult<PrecioVigenteResultado?>(null);

        public Task<IReadOnlyDictionary<int, PrecioVigenteResultado>> ResolverBatchAsync(
            IEnumerable<int> productoIds, int? listaId = null, DateTime? fecha = null,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<int, PrecioVigenteResultado>>(
                new Dictionary<int, PrecioVigenteResultado>());
    }

    private readonly TestDbContextFactory _factory;
    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly FakeMercadoLibreApiClient _api;
    private readonly FakeOrderService _orderService;
    private readonly MercadoLibreWebhookProcessor _processor;
    private readonly MercadoLibreConfiguracionService _configService;

    public MercadoLibreWebhookProcessorTests()
    {
        (_factory, _connection) = MercadoLibreTestDb.Create();
        _context = _factory.CreateDbContext();
        _api = new FakeMercadoLibreApiClient();
        _orderService = new FakeOrderService();

        _configService = new MercadoLibreConfiguracionService(
            _factory, NullLogger<MercadoLibreConfiguracionService>.Instance);

        _processor = CrearProcesador(_context);
    }

    /// <summary>Un procesador completo sobre el contexto dado (mismo API simulado y misma configuración).</summary>
    private MercadoLibreWebhookProcessor CrearProcesador(AppDbContext context)
    {
        var pricing = new MercadoLibrePricingService(_configService, new FakePrecioVigenteResolver());

        var sync = new MercadoLibreSyncService(
            _factory, _api, new FakeAuthService(), _configService, pricing,
            NullLogger<MercadoLibreSyncService>.Instance);

        var questionService = new MercadoLibreQuestionService(
            context, _configService, new FakeAuthService(), _api,
            NullLogger<MercadoLibreQuestionService>.Instance);

        var messageService = new MercadoLibreMessageService(
            context, _configService, new FakeAuthService(), _api,
            NullLogger<MercadoLibreMessageService>.Instance);

        return new MercadoLibreWebhookProcessor(
            context, _orderService, sync, new FakeAuthService(), _api, _configService,
            questionService, messageService,
            NullLogger<MercadoLibreWebhookProcessor>.Instance);
    }

    public void Dispose() => _context.Dispose();

    private async Task<MercadoLibreAccount> SembrarCuentaAsync(long meliUserId)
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

    private async Task<int> SembrarEventoAsync(string topic, string resource, long? meliUserId = null, DateTime? recibidoUtc = null)
    {
        var evento = new MercadoLibreWebhookEvent
        {
            Topic = topic,
            Resource = resource,
            MeliUserId = meliUserId,
            RawBody = "{}",
            RecibidoUtc = recibidoUtc ?? DateTime.UtcNow.AddMinutes(-1)
        };
        _context.MercadoLibreWebhookEvents.Add(evento);
        await _context.SaveChangesAsync();
        return evento.Id;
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

    /// <summary>Corre hacia atrás el último intento fallido de cada evento, para que ya le toque el reintento.</summary>
    private Task EnvejecerReintentosAsync()
        => _context.MercadoLibreWebhookEvents
            .Where(e => !e.Procesado)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.UpdatedAt, DateTime.UtcNow.AddHours(-2)));

    private static MeliQuestionDto PreguntaMl(long id, long sellerId = 777)
        => new() { Id = id, SellerId = sellerId, ItemId = "MLA1", Text = "¿Tiene stock?", From = new MeliQuestionFromDto { Id = 888 } };

    private static MeliMessageDetalleDto MensajeMl(string id, long sellerId = 777)
        => new()
        {
            Id = id,
            Text = "¿Cuándo llega?",
            FromUserId = 888,
            ToUserId = sellerId,
            Recursos = { new MeliMessageRecursoDto("packs", "1"), new MeliMessageRecursoDto("sellers", sellerId.ToString()) }
        };

    [Fact]
    public async Task Orders_EventoValido_ImportaOrdenYMarcaProcesado()
    {
        var cuenta = await SembrarCuentaAsync(777);
        await SembrarEventoAsync("orders_v2", "/orders/123456789", 777);

        var procesados = await _processor.ProcesarPendientesAsync();

        Assert.Equal(1, procesados);
        Assert.Single(_orderService.Importadas);
        Assert.Equal((cuenta.Id, 123456789L), _orderService.Importadas[0]);

        var evento = await _context.MercadoLibreWebhookEvents.SingleAsync();
        Assert.True(evento.Procesado);
        Assert.NotNull(evento.ProcesadoUtc);
    }

    [Fact]
    public async Task Orders_EventosDuplicados_ImportaUnaVezYMarcaTodos()
    {
        await SembrarCuentaAsync(777);
        await SembrarEventoAsync("orders_v2", "/orders/555", 777);
        await SembrarEventoAsync("orders_v2", "/orders/555", 777);
        await SembrarEventoAsync("orders_v2", "/orders/555", 777);

        var procesados = await _processor.ProcesarPendientesAsync();

        Assert.Equal(3, procesados);
        Assert.Single(_orderService.Importadas); // UNA sola importación

        Assert.Equal(3, await _context.MercadoLibreWebhookEvents.CountAsync(e => e.Procesado));
    }

    [Fact]
    public async Task Orders_ImportacionAutomaticaDesactivada_MarcaProcesadoSinImportar()
    {
        await SembrarCuentaAsync(777);

        var config = await _configService.GetAsync();
        await using (var ctx = _factory.CreateDbContext())
        {
            var c = await ctx.MercadoLibreConfiguraciones.FirstAsync(x => x.Id == config.Id);
            c.ImportacionAutomaticaOrdenes = false;
            await ctx.SaveChangesAsync();
        }

        await SembrarEventoAsync("orders_v2", "/orders/999", 777);

        await _processor.ProcesarPendientesAsync();

        Assert.Empty(_orderService.Importadas);

        var evento = await _context.MercadoLibreWebhookEvents.SingleAsync();
        Assert.True(evento.Procesado);
        Assert.Contains("desactivada", evento.ErrorProcesamiento);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Items_SincronizacionAutomaticaDePrecio_NoPublicaConLaDolarizacionActiva(bool dolarizado, bool publica)
    {
        var cuenta = await SembrarCuentaAsync(777);
        var categoria = new Categoria { Codigo = "C", Nombre = "C" };
        var marca = new Marca { Codigo = "M", Nombre = "M" };
        _context.AddRange(categoria, marca);
        await _context.SaveChangesAsync();
        var producto = new Producto
        {
            Codigo = "P", Nombre = "P", CategoriaId = categoria.Id, MarcaId = marca.Id, PrecioVenta = 2000m
        };
        _context.Productos.Add(producto);
        await _context.SaveChangesAsync();
        _context.MercadoLibreListings.Add(new MercadoLibreListing
        {
            AccountId = cuenta.Id, ItemId = "MLA222", Titulo = "Vinculada", Precio = 1000m,
            AvailableQuantity = 5, Status = "active", ProductoId = producto.Id
        });
        await _context.SaveChangesAsync();

        await _configService.GetAsync();
        await using (var ctx = _factory.CreateDbContext())
        {
            var config = await ctx.MercadoLibreConfiguraciones.FirstAsync();
            config.SyncAutomaticaPrecio = true;
            if (dolarizado)
            {
                // Estado que deja una conversión, sin pasar por ella: acá solo importa lo que hace el webhook.
                var moneda = await ctx.ConfiguracionesMoneda.SingleAsync();
                moneda.Modo = ModoMonetario.Dolarizado;
                moneda.CompraAplicada = 1000m;
            }
            await ctx.SaveChangesAsync();
        }

        _api.Items.Add(new MeliItemDto { Id = "MLA222", Title = "Vinculada", Price = 1000m, AvailableQuantity = 5, Status = "active" });
        await SembrarEventoAsync("items", "/items/MLA222", 777);

        // Con el resolvedor real: el de las demás pruebas no devuelve precios y no habría nada que publicar.
        var sync = new MercadoLibreSyncService(
            _factory, _api, new FakeAuthService(), _configService,
            new MercadoLibrePricingService(_configService, new PrecioVigenteResolver(_factory.CreateDbContext())),
            NullLogger<MercadoLibreSyncService>.Instance);
        var processor = new MercadoLibreWebhookProcessor(
            _context, _orderService, sync, new FakeAuthService(), _api, _configService,
            new MercadoLibreQuestionService(_context, _configService, new FakeAuthService(), _api,
                NullLogger<MercadoLibreQuestionService>.Instance),
            new MercadoLibreMessageService(_context, _configService, new FakeAuthService(), _api,
                NullLogger<MercadoLibreMessageService>.Instance),
            NullLogger<MercadoLibreWebhookProcessor>.Instance);

        await processor.ProcesarPendientesAsync();

        await using var verificacion = _factory.CreateDbContext();
        Assert.Equal(publica, await verificacion.MercadoLibreSyncLogs.AnyAsync(l => l.ListingId != null));
    }

    [Fact]
    public async Task Configuracion_ConDolarizacionActiva_NoPermiteHabilitarElPrecioAutomatico()
    {
        await _configService.GetAsync();
        await using (var ctx = _factory.CreateDbContext())
        {
            var moneda = await ctx.ConfiguracionesMoneda.SingleAsync();
            moneda.Modo = ModoMonetario.Dolarizado;
            moneda.CompraAplicada = 1000m;
            await ctx.SaveChangesAsync();
        }

        var viewModel = await _configService.GetViewModelAsync();
        viewModel.SyncAutomaticaPrecio = true;

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _configService.GuardarAsync(viewModel, "t"));
        Assert.Contains("sincronización automática de precios", error.Message);
    }

    [Fact]
    public async Task Items_RefrescaListingDesdeMl()
    {
        var cuenta = await SembrarCuentaAsync(777);

        _context.MercadoLibreListings.Add(new MercadoLibreListing
        {
            AccountId = cuenta.Id,
            ItemId = "MLA111",
            Titulo = "Listing webhook",
            Precio = 1000m,
            AvailableQuantity = 5,
            Status = "active"
        });
        await _context.SaveChangesAsync();

        _api.Items.Add(new MeliItemDto
        {
            Id = "MLA111",
            Title = "Listing webhook",
            Price = 1500m,
            AvailableQuantity = 3,
            SoldQuantity = 7,
            Status = "paused"
        });

        await SembrarEventoAsync("items", "/items/MLA111", 777);

        await _processor.ProcesarPendientesAsync();

        var listing = await _context.MercadoLibreListings.SingleAsync();
        Assert.Equal(1500m, listing.Precio);
        Assert.Equal(3, listing.AvailableQuantity);
        Assert.Equal(7, listing.SoldQuantity);
        Assert.Equal("paused", listing.Status);
        Assert.NotNull(listing.LastSyncUtc);
    }

    [Fact]
    public async Task Questions_EventosDuplicados_SeVerificanUnaVezYCreanUnaSolaPregunta()
    {
        await SembrarCuentaAsync(777);
        await DesactivarSimulacionAsync();
        _api.Preguntas[4001] = PreguntaMl(4001);
        await SembrarEventoAsync("questions", "/questions/4001", 777);
        await SembrarEventoAsync("questions", "/questions/4001", 777);

        var procesados = await _processor.ProcesarPendientesAsync();

        Assert.Equal(2, procesados);
        Assert.Equal(1, _api.GetQuestionCalls);
        var pregunta = await _context.MercadoLibreQuestions.SingleAsync();
        Assert.Equal(4001L, pregunta.QuestionId);
        Assert.Equal("¿Tiene stock?", pregunta.TextoPregunta);
        Assert.Equal(MercadoLibreQuestionEstado.Pendiente, pregunta.Estado);
        Assert.Null(pregunta.ListingId); // sin publicación: queda pendiente controlada
        Assert.Empty(_api.AnswerQuestionCalls); // no se respondió
    }

    [Theory]
    [InlineData("3f6da1e35ac84f70a24af7360d24c7bc")] // formato oficial: el id solo
    [InlineData("/messages/3f6da1e35ac84f70a24af7360d24c7bc")]
    public async Task Messages_EventoValido_SeVerificaYCreaMensajeRecibido(string resource)
    {
        await SembrarCuentaAsync(777);
        await DesactivarSimulacionAsync();
        _api.MensajesPorId["3f6da1e35ac84f70a24af7360d24c7bc"] = MensajeMl("3f6da1e35ac84f70a24af7360d24c7bc");
        await SembrarEventoAsync("messages", resource, 777);

        var procesados = await _processor.ProcesarPendientesAsync();

        Assert.Equal(1, procesados);
        var mensaje = await _context.MercadoLibreMessages.SingleAsync();
        Assert.Equal("3f6da1e35ac84f70a24af7360d24c7bc", mensaje.MessageId);
        Assert.Equal("¿Cuándo llega?", mensaje.Texto);
        Assert.Equal(MercadoLibreMessageDireccion.Entrante, mensaje.Direccion);
        Assert.Null((await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync()).ErrorProcesamiento);
        Assert.Empty(_api.SendMessageCalls);
    }

    [Fact]
    public async Task Messages_ResourceDeUnaConversacion_NoSeTomaComoIdDeMensaje()
    {
        await SembrarCuentaAsync(777);
        await DesactivarSimulacionAsync();
        await SembrarEventoAsync("messages", "/messages/packs/1/sellers/777", 777);

        await _processor.ProcesarPendientesAsync();

        Assert.Equal(0, _api.GetMessageCalls);
        Assert.False(await _context.MercadoLibreMessages.AnyAsync());
        Assert.Contains("sin id de mensaje", (await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync()).ErrorProcesamiento);
    }

    // ── CONS-1: con el user_id público de la cuenta propia ya no alcanza para dejar algo en la bandeja. ──

    [Theory]
    [InlineData("questions", "/questions/4100")]
    [InlineData("messages", "4f6da1e35ac84f70a24af7360d24c7bc")]
    public async Task NotificacionFalsaConElUserIdPropio_NoCreaNada_NiBloqueaLaLegitimaPosterior(string topic, string resource)
    {
        await SembrarCuentaAsync(777);
        await DesactivarSimulacionAsync();
        await SembrarEventoAsync(topic, resource, 777);

        await _processor.ProcesarPendientesAsync();

        Assert.False(await _context.MercadoLibreQuestions.AnyAsync());
        Assert.False(await _context.MercadoLibreMessages.AnyAsync());
        var falsa = await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync();
        Assert.True(falsa.Procesado);
        Assert.Contains("no se incorpora", falsa.ErrorProcesamiento);

        // Después el recurso existe de verdad y Mercado Libre lo notifica: entra completo, con el mismo id.
        _api.Preguntas[4100] = PreguntaMl(4100);
        _api.MensajesPorId["4f6da1e35ac84f70a24af7360d24c7bc"] = MensajeMl("4f6da1e35ac84f70a24af7360d24c7bc");
        await SembrarEventoAsync(topic, resource, 777);

        await _processor.ProcesarPendientesAsync();

        var incorporados = topic == "questions"
            ? await _context.MercadoLibreQuestions.CountAsync(q => q.TextoPregunta == "¿Tiene stock?")
            : await _context.MercadoLibreMessages.CountAsync(m => m.Texto == "¿Cuándo llega?");
        Assert.Equal(1, incorporados);
    }

    [Fact]
    public async Task NotificacionDeUnaPreguntaDeOtroVendedorConElUserIdPropio_NoCreaNada()
    {
        await SembrarCuentaAsync(777);
        await DesactivarSimulacionAsync();
        _api.Preguntas[4101] = PreguntaMl(4101, sellerId: 999);
        await SembrarEventoAsync("questions", "/questions/4101", 777);

        await _processor.ProcesarPendientesAsync();

        Assert.False(await _context.MercadoLibreQuestions.AnyAsync());
        Assert.Contains("no es de la cuenta notificada",
            (await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync()).ErrorProcesamiento);
    }

    [Fact]
    public async Task Questions_ErrorTemporalDeLaApi_ReintentaYSeRecupera()
    {
        await SembrarCuentaAsync(777);
        await DesactivarSimulacionAsync();
        _api.Preguntas[4102] = PreguntaMl(4102);
        _api.ErroresLectura.Enqueue(new TheBuryProject.Services.Exceptions.MercadoLibreApiException(
            "caída", System.Net.HttpStatusCode.ServiceUnavailable));
        await SembrarEventoAsync("questions", "/questions/4102", 777);

        await _processor.ProcesarPendientesAsync();

        var evento = await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync();
        Assert.False(evento.Procesado);
        Assert.Equal(1, evento.IntentosProcesamiento);
        Assert.False(await _context.MercadoLibreQuestions.AnyAsync());

        await EnvejecerReintentosAsync();
        await _processor.ProcesarPendientesAsync();

        evento = await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync();
        Assert.True(evento.Procesado);
        Assert.Null(evento.ErrorProcesamiento);
        Assert.Equal("¿Tiene stock?", (await _context.MercadoLibreQuestions.SingleAsync()).TextoPregunta);
    }

    [Theory]
    [InlineData("questions", "/questions/4103")]
    [InlineData("messages", "5f6da1e35ac84f70a24af7360d24c7bc")]
    public async Task ConModoSimulacion_PreguntasYMensajes_NoLlamanALaApiNiCreanNada(string topic, string resource)
    {
        await SembrarCuentaAsync(777); // ModoSimulacion=true por defecto
        _api.Preguntas[4103] = PreguntaMl(4103);
        _api.MensajesPorId["5f6da1e35ac84f70a24af7360d24c7bc"] = MensajeMl("5f6da1e35ac84f70a24af7360d24c7bc");
        await SembrarEventoAsync(topic, resource, 777);

        await _processor.ProcesarPendientesAsync();

        Assert.Equal(0, _api.GetQuestionCalls + _api.GetMessageCalls);
        Assert.False(await _context.MercadoLibreQuestions.AnyAsync());
        Assert.False(await _context.MercadoLibreMessages.AnyAsync());
        var evento = await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync();
        Assert.True(evento.Procesado);
        Assert.Equal(MercadoLibreVerificacionWebhook.NotaModoSimulacion, evento.ErrorProcesamiento);
    }

    [Fact]
    public async Task TopicoDesconocido_MarcaProcesadoConNota()
    {
        await SembrarEventoAsync("payments", "/payments/1", null);

        var procesados = await _processor.ProcesarPendientesAsync();

        Assert.Equal(1, procesados);

        var evento = await _context.MercadoLibreWebhookEvents.SingleAsync();
        Assert.True(evento.Procesado);
        Assert.Contains("sin handler", evento.ErrorProcesamiento);
    }

    [Fact]
    public async Task Error_IncrementaIntentosYReintenta()
    {
        await SembrarCuentaAsync(777);
        _orderService.LanzarError = true;

        await SembrarEventoAsync("orders_v2", "/orders/321", 777);

        await _processor.ProcesarPendientesAsync();

        var evento = await _context.MercadoLibreWebhookEvents.SingleAsync();
        Assert.False(evento.Procesado); // sigue pendiente para reintento
        Assert.Equal(1, evento.IntentosProcesamiento);
        Assert.Contains("Fallo simulado", evento.ErrorProcesamiento);

        // Tras agotar los reintentos queda procesado con error (no bloquea la cola).
        for (var i = 1; i < MercadoLibreWebhookProcessor.MaxIntentos; i++)
        {
            await EnvejecerReintentosAsync();
            await _processor.ProcesarPendientesAsync();
        }

        evento = await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync();
        Assert.True(evento.Procesado);
        Assert.Equal(MercadoLibreWebhookProcessor.MaxIntentos, evento.IntentosProcesamiento);
        Assert.Empty(_orderService.Importadas);
    }
    [Fact]
    public async Task Error_ElReintentoEsperaSuTurno()
    {
        await SembrarCuentaAsync(777);
        _orderService.LanzarError = true;
        await SembrarEventoAsync("orders_v2", "/orders/322", 777);
        await _processor.ProcesarPendientesAsync();

        // Recién falló: en el ciclo siguiente (30 s después) todavía no le toca.
        Assert.Equal(0, await _processor.ProcesarPendientesAsync());
        Assert.Equal(1, (await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync()).IntentosProcesamiento);

        // Pasada la espera, se reintenta; un evento nuevo no espera aunque haya otro en espera.
        _orderService.LanzarError = false;
        await SembrarEventoAsync("orders_v2", "/orders/323", 777);
        Assert.Equal(1, await _processor.ProcesarPendientesAsync());
        await EnvejecerReintentosAsync();
        Assert.Equal(1, await _processor.ProcesarPendientesAsync());
        Assert.Equal(new long[] { 323, 322 }, _orderService.Importadas.Select(i => i.MeliOrderId));
    }

    // ── OP-11: Mercado Libre no firma sus notificaciones. Lo que las autentica es el user_id de una cuenta propia activa y que el
    // procesamiento vuelve a pedir el recurso con credenciales propias. ──

    private async Task ConfigurarCuentaPorDefectoAsync(int accountId)
    {
        var config = await _configService.GetAsync();
        await using var ctx = _factory.CreateDbContext();
        var c = await ctx.MercadoLibreConfiguraciones.FirstAsync(x => x.Id == config.Id);
        c.AccountId = accountId;
        await ctx.SaveChangesAsync();
    }

    [Theory]
    [InlineData("orders_v2", "/orders/4242", 999L)]
    [InlineData("orders_v2", "/orders/4242", null)]
    [InlineData("questions", "/questions/4242", 999L)]
    [InlineData("questions", "/questions/4242", null)]
    [InlineData("messages", "/messages/m-4242?pack_id=1", 999L)]
    [InlineData("messages", "/messages/m-4242?pack_id=1", null)]
    public async Task NotificacionDeOtroVendedorOSinUserId_NoSeTrataComoPropia_AunqueHayaCuentaConfigurada(
        string topic, string resource, long? meliUserId)
    {
        var cuenta = await SembrarCuentaAsync(777);
        await ConfigurarCuentaPorDefectoAsync(cuenta.Id);
        await SembrarEventoAsync(topic, resource, meliUserId);

        var procesados = await _processor.ProcesarPendientesAsync();

        // Se marca procesado (no bloquea la cola) sin ninguna acción: ni importación, ni pregunta, ni mensaje.
        Assert.Equal(1, procesados);
        Assert.Empty(_orderService.Importadas);
        Assert.False(await _context.MercadoLibreQuestions.AnyAsync());
        Assert.False(await _context.MercadoLibreMessages.AnyAsync());
        var evento = await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync();
        Assert.True(evento.Procesado);
        Assert.Contains("Sin cuenta ML activa", evento.ErrorProcesamiento);
    }

    [Theory]
    [InlineData("orders_v2", "/orders/4250", 999L)]
    [InlineData("orders_v2", "/orders/4250", null)]
    [InlineData("questions", "/questions/4250", 999L)]
    [InlineData("questions", "/questions/4250", null)]
    [InlineData("messages", "/messages/m-4250?pack_id=1", 999L)]
    [InlineData("messages", "/messages/m-4250?pack_id=1", null)]
    public async Task NotificacionAjenaOSinUserIdDelMismoRecurso_NoAnulaLaDeLaCuentaPropia(
        string topic, string resource, long? otroUserId)
    {
        // En el mismo lote llega primero la notificación propia y después otra del mismo recurso,
        // ajena o sin user_id. Solo se procesa el evento más reciente de cada grupo: si el user_id
        // no fuera parte de la clave, el rechazo de la segunda marcaba procesada la propia sin actuar.
        var cuenta = await SembrarCuentaAsync(777);
        await ConfigurarCuentaPorDefectoAsync(cuenta.Id);
        await DesactivarSimulacionAsync();
        _api.Preguntas[4250] = PreguntaMl(4250);
        _api.MensajesPorId["m-4250"] = MensajeMl("m-4250");
        var ahora = DateTime.UtcNow;
        var propia = await SembrarEventoAsync(topic, resource, 777, ahora.AddMinutes(-2));
        var otra = await SembrarEventoAsync(topic, resource, otroUserId, ahora.AddMinutes(-1));

        var procesados = await _processor.ProcesarPendientesAsync();

        Assert.Equal(2, procesados);
        var actuo = topic switch
        {
            "orders_v2" => _orderService.Importadas.Count == 1 && _orderService.Importadas[0].AccountId == cuenta.Id,
            "questions" => await _context.MercadoLibreQuestions.CountAsync() == 1,
            _ => await _context.MercadoLibreMessages.CountAsync() == 1,
        };
        Assert.True(actuo, "la notificación de la cuenta propia no se procesó");
        var eventos = await _context.MercadoLibreWebhookEvents.AsNoTracking().ToDictionaryAsync(e => e.Id);
        Assert.True(eventos[propia].Procesado);
        Assert.Null(eventos[propia].ErrorProcesamiento);
        Assert.True(eventos[otra].Procesado);
        Assert.Contains("Sin cuenta ML activa", eventos[otra].ErrorProcesamiento);
    }

    [Fact]
    public async Task NotificacionDeUnaCuentaPropiaDesactivada_NoSeProcesa()
    {
        var cuenta = await SembrarCuentaAsync(777);
        await ConfigurarCuentaPorDefectoAsync(cuenta.Id);
        cuenta.Activa = false;
        await _context.SaveChangesAsync();
        await SembrarEventoAsync("orders_v2", "/orders/4243", 777);

        await _processor.ProcesarPendientesAsync();

        Assert.Empty(_orderService.Importadas);
        Assert.Contains("Sin cuenta ML activa", (await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync()).ErrorProcesamiento);
    }

    [Fact]
    public async Task Questions_LaMismaNotificacionEnDosLotes_NoDuplicaLaPregunta()
    {
        await SembrarCuentaAsync(777);
        await DesactivarSimulacionAsync();
        _api.Preguntas[5001] = PreguntaMl(5001);
        await SembrarEventoAsync("questions", "/questions/5001", 777);
        await _processor.ProcesarPendientesAsync();

        // Mercado Libre reintenta o vuelve a notificar después de que el primer lote ya se procesó.
        await SembrarEventoAsync("questions", "/questions/5001", 777);
        var procesados = await _processor.ProcesarPendientesAsync();

        Assert.Equal(1, procesados);
        Assert.Equal(5001L, (await _context.MercadoLibreQuestions.SingleAsync()).QuestionId);
        Assert.Equal(2, await _context.MercadoLibreWebhookEvents.CountAsync(e => e.Procesado));
    }

    private async Task<int> SembrarEventoProcesadoAsync(DateTime procesadoUtc, bool procesado = true)
    {
        var evento = new MercadoLibreWebhookEvent
        {
            Topic = "orders_v2",
            Resource = "/orders/1",
            RawBody = "{}",
            RecibidoUtc = procesadoUtc.AddMinutes(-1),
            Procesado = procesado,
            ProcesadoUtc = procesado ? procesadoUtc : null
        };
        _context.MercadoLibreWebhookEvents.Add(evento);
        await _context.SaveChangesAsync();
        return evento.Id;
    }

    [Fact]
    public async Task Retencion_BorraSoloLosProcesadosMasViejosQueElPlazo()
    {
        var ahora = DateTime.UtcNow;
        var viejo = await SembrarEventoProcesadoAsync(ahora.AddDays(-91));
        var reciente = await SembrarEventoProcesadoAsync(ahora.AddDays(-89));
        // Un pendiente viejo (por ejemplo, sin procesar por una caída) no se borra nunca: todavía tiene que procesarse.
        var pendienteViejo = await SembrarEventoProcesadoAsync(ahora.AddDays(-200), procesado: false);
        // Un evento con los reintentos agotados quedó procesado y entra en la retención como cualquier otro.
        var conError = await SembrarEventoProcesadoAsync(ahora.AddDays(-120));

        var borrados = await _processor.PurgarProcesadosAsync(90);

        Assert.Equal(2, borrados);
        var quedan = await _context.MercadoLibreWebhookEvents.AsNoTracking().Select(e => e.Id).OrderBy(i => i).ToListAsync();
        Assert.Equal(new[] { reciente, pendienteViejo }.OrderBy(i => i), quedan);
        Assert.DoesNotContain(viejo, quedan);
        Assert.DoesNotContain(conError, quedan);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Retencion_EnCeroONegativa_NoBorraNada(int dias)
    {
        await SembrarEventoProcesadoAsync(DateTime.UtcNow.AddDays(-400));

        Assert.Equal(0, await _processor.PurgarProcesadosAsync(dias));
        Assert.Equal(1, await _context.MercadoLibreWebhookEvents.CountAsync());
    }

    [Fact]
    public async Task Retencion_BorraEnVariosLotes()
    {
        var hace = DateTime.UtcNow.AddDays(-100);
        _context.MercadoLibreWebhookEvents.AddRange(Enumerable.Range(0, MercadoLibreWebhookProcessor.LotePurga * 2 + 3)
            .Select(i => new MercadoLibreWebhookEvent
            {
                Topic = "items", Resource = $"/items/MLA{i}", RawBody = "{}", RecibidoUtc = hace, Procesado = true, ProcesadoUtc = hace
            }));
        await _context.SaveChangesAsync();
        await SembrarEventoProcesadoAsync(DateTime.UtcNow.AddDays(-1));

        var borrados = await _processor.PurgarProcesadosAsync(90);

        Assert.Equal(MercadoLibreWebhookProcessor.LotePurga * 2 + 3, borrados);
        Assert.Equal(1, await _context.MercadoLibreWebhookEvents.CountAsync());
    }
}
