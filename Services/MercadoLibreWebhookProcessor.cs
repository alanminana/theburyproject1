using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Services
{
    public class MercadoLibreWebhookProcessor : IMercadoLibreWebhookProcessor
    {
        /// <summary>Reintentos máximos por evento antes de dejar de intentar.</summary>
        public const int MaxIntentos = 5;

        /// <summary>
        /// Espera antes de cada reintento, según los intentos fallidos (1, 2, 3, 4 o más): un error temporal de Mercado Libre
        /// (caída, límite de llamadas, token que no se pudo renovar) se recupera en una ventana de ~1 h 20 min sin perder la
        /// notificación. Se mide desde <c>UpdatedAt</c>, que el contexto pone al guardar el intento fallido.
        /// </summary>
        internal static readonly TimeSpan[] EsperaReintento =
        [
            TimeSpan.FromMinutes(1),
            TimeSpan.FromMinutes(5),
            TimeSpan.FromMinutes(15),
            TimeSpan.FromHours(1)
        ];

        private static readonly Regex OrderIdRegex = new(@"/orders/(\d+)", RegexOptions.Compiled);
        private static readonly Regex ItemIdRegex = new(@"(MLA\d+)", RegexOptions.Compiled);
        private static readonly Regex ShipmentIdRegex = new(@"/shipments/(\d+)", RegexOptions.Compiled);
        private static readonly Regex QuestionIdRegex = new(@"/questions/(\d+)", RegexOptions.Compiled);

        // Mercado Libre manda el id del mensaje solo («3f6da1e35ac84f70a24af7360d24c7bc»); se acepta también «/messages/{id}».
        // Un segmento más («/messages/packs/...») no es un id de mensaje.
        private static readonly Regex MessageIdRegex = new(@"^/?(?:messages/)?([A-Za-z0-9_-]{1,80})(?:\?.*)?$", RegexOptions.Compiled);

        private readonly AppDbContext _context;
        private readonly IMercadoLibreOrderService _orderService;
        private readonly IMercadoLibreSyncService _syncService;
        private readonly IMercadoLibreAuthService _authService;
        private readonly IMercadoLibreApiClient _apiClient;
        private readonly IMercadoLibreConfiguracionService _configuracionService;
        private readonly IMercadoLibreQuestionService _questionService;
        private readonly IMercadoLibreMessageService _messageService;
        private readonly ILogger<MercadoLibreWebhookProcessor> _logger;

        public MercadoLibreWebhookProcessor(
            AppDbContext context,
            IMercadoLibreOrderService orderService,
            IMercadoLibreSyncService syncService,
            IMercadoLibreAuthService authService,
            IMercadoLibreApiClient apiClient,
            IMercadoLibreConfiguracionService configuracionService,
            IMercadoLibreQuestionService questionService,
            IMercadoLibreMessageService messageService,
            ILogger<MercadoLibreWebhookProcessor> logger)
        {
            _context = context;
            _orderService = orderService;
            _syncService = syncService;
            _authService = authService;
            _apiClient = apiClient;
            _configuracionService = configuracionService;
            _questionService = questionService;
            _messageService = messageService;
            _logger = logger;
        }

        public async Task<int> ProcesarPendientesAsync(int max = 50, CancellationToken ct = default)
        {
            var ahora = DateTime.UtcNow;
            var tras1 = ahora - EsperaReintento[0];
            var tras2 = ahora - EsperaReintento[1];
            var tras3 = ahora - EsperaReintento[2];
            var tras4 = ahora - EsperaReintento[3];

            // Un evento que falló espera su turno de reintento; el filtro va en la consulta para que no ocupe el lote.
            var pendientes = await _context.MercadoLibreWebhookEvents
                .Where(e => !e.Procesado && e.IntentosProcesamiento < MaxIntentos)
                .Where(e => e.IntentosProcesamiento == 0
                    || e.UpdatedAt == null
                    || (e.IntentosProcesamiento == 1 && e.UpdatedAt <= tras1)
                    || (e.IntentosProcesamiento == 2 && e.UpdatedAt <= tras2)
                    || (e.IntentosProcesamiento == 3 && e.UpdatedAt <= tras3)
                    || (e.IntentosProcesamiento >= 4 && e.UpdatedAt <= tras4))
                .OrderBy(e => e.RecibidoUtc)
                .Take(max)
                .ToListAsync(ct);

            if (pendientes.Count == 0)
                return 0;

            var config = await _configuracionService.GetAsync(ct);
            var procesados = 0;

            // Idempotencia por (topic, resource, user_id): N notificaciones repetidas del
            // mismo recurso se procesan UNA vez y se marcan todas. El user_id es parte de la
            // clave porque solo se procesa el más reciente del grupo: una notificación ajena
            // o sin user_id del mismo recurso no debe arrastrar al rechazo a la de la cuenta propia.
            foreach (var grupo in pendientes.GroupBy(e => (e.Topic, e.Resource, e.MeliUserId)))
            {
                var eventos = grupo.OrderBy(e => e.RecibidoUtc).ToList();
                var representante = eventos[^1]; // el más reciente manda

                try
                {
                    var resultado = await ProcesarEventoAsync(representante, config, ct);

                    foreach (var evento in eventos)
                    {
                        evento.Procesado = true;
                        evento.ProcesadoUtc = DateTime.UtcNow;
                        evento.ErrorProcesamiento = resultado;
                        procesados++;
                    }
                }
                catch (Exception ex)
                {
                    foreach (var evento in eventos)
                    {
                        evento.IntentosProcesamiento++;
                        evento.ErrorProcesamiento = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message;

                        // Tras agotar reintentos, marcar procesado con error para
                        // no bloquear la cola (queda auditado).
                        if (evento.IntentosProcesamiento >= MaxIntentos)
                        {
                            evento.Procesado = true;
                            evento.ProcesadoUtc = DateTime.UtcNow;
                        }
                    }

                    _logger.LogError(ex,
                        "Error procesando webhook ML {Topic} {Resource} (intento {Intento}/{Max})",
                        grupo.Key.Topic, grupo.Key.Resource, eventos[0].IntentosProcesamiento, MaxIntentos);
                }

                await _context.SaveChangesAsync(ct);
            }

            return procesados;
        }

        /// <summary>
        /// Devuelve null si el evento se procesó con acción, o una nota si se
        /// marcó procesado sin acción (config apagada, tópico fuera del MVP, etc.).
        /// </summary>
        private async Task<string?> ProcesarEventoAsync(
            MercadoLibreWebhookEvent evento, MercadoLibreConfiguracion config, CancellationToken ct)
        {
            switch (evento.Topic.ToLowerInvariant())
            {
                case "orders_v2":
                case "orders":
                {
                    if (!config.ImportacionAutomaticaOrdenes)
                        return "Importación automática de órdenes desactivada en configuración.";

                    var match = OrderIdRegex.Match(evento.Resource);
                    if (!match.Success)
                        return $"Resource sin id de orden reconocible: {evento.Resource}";

                    var accountId = await ResolverAccountIdAsync(evento.MeliUserId, ct);
                    if (accountId is null)
                        return "Sin cuenta ML activa que coincida con el user_id del evento.";

                    await _orderService.ImportarOrdenAsync(accountId.Value, long.Parse(match.Groups[1].Value), ct);
                    return null;
                }

                case "items":
                {
                    var match = ItemIdRegex.Match(evento.Resource);
                    if (!match.Success)
                        return $"Resource sin item id reconocible: {evento.Resource}";

                    return await RefrescarListingAsync(match.Groups[1].Value, config, ct);
                }

                case "shipments":
                {
                    var match = ShipmentIdRegex.Match(evento.Resource);
                    if (!match.Success)
                        return $"Resource sin shipment id reconocible: {evento.Resource}";

                    var shipmentId = long.Parse(match.Groups[1].Value);

                    var orden = await _context.MercadoLibreOrders
                        .AsNoTracking()
                        .FirstOrDefaultAsync(o => o.ShipmentId == shipmentId, ct);

                    if (orden is null)
                        return $"Shipment {shipmentId} sin orden conocida (se procesará cuando llegue la orden).";

                    await _orderService.ActualizarEnvioAsync(orden.Id, ct);
                    return null;
                }

                case "claims":
                {
                    // Fase H parcial: marcar la orden asociada como pendiente de revisión
                    // si se puede deducir; la gestión completa de claims es deuda declarada.
                    return "Claim almacenado. Gestión de claims/reclamos: revisar manualmente en Mercado Libre.";
                }

                case "questions":
                {
                    var match = QuestionIdRegex.Match(evento.Resource);
                    if (!match.Success || !long.TryParse(match.Groups[1].Value, out var questionId))
                        return $"Resource sin id de pregunta reconocible: {evento.Resource}";

                    var accountId = await ResolverAccountIdAsync(evento.MeliUserId, ct);
                    if (accountId is null)
                        return "Sin cuenta ML activa que coincida con el user_id del evento.";

                    // Solo entra a la bandeja lo que la API confirma con el token de la cuenta (ver MercadoLibreVerificacionWebhook).
                    var registro = await _questionService.RegistrarDesdeWebhookAsync(questionId, accountId.Value, config, ct);
                    return registro.Nota;
                }

                case "messages":
                {
                    var match = MessageIdRegex.Match(evento.Resource);
                    if (!match.Success)
                        return $"Resource sin id de mensaje reconocible: {evento.Resource}";

                    var accountId = await ResolverAccountIdAsync(evento.MeliUserId, ct);
                    if (accountId is null)
                        return "Sin cuenta ML activa que coincida con el user_id del evento.";

                    var registro = await _messageService.RegistrarDesdeWebhookAsync(
                        match.Groups[1].Value, accountId.Value, config, ct);
                    return registro.Nota;
                }

                default:
                    return $"Tópico '{evento.Topic}' sin handler; evento almacenado.";
            }
        }

        /// <summary>
        /// items webhook: refresca el espejo local desde ML y, si la publicación
        /// está vinculada y la config lo permite, re-empuja los valores del ERP
        /// (el ERP es la fuente de verdad). El push respeta ModoSimulacion.
        /// </summary>
        private async Task<string?> RefrescarListingAsync(
            string itemId, MercadoLibreConfiguracion config, CancellationToken ct)
        {
            var listing = await _context.MercadoLibreListings
                .Include(l => l.Variaciones)
                .FirstOrDefaultAsync(l => l.ItemId == itemId, ct);

            if (listing is null)
                return $"Publicación {itemId} no importada en el ERP; usar Importar publicaciones.";

            var token = await _authService.GetValidAccessTokenAsync(listing.AccountId, ct);
            var items = await _apiClient.GetItemsAsync(token, new[] { itemId }, ct);
            var dto = items.FirstOrDefault();

            if (dto is null)
                return $"ML no devolvió datos para {itemId}.";

            listing.Precio = dto.Price ?? listing.Precio;
            listing.AvailableQuantity = dto.AvailableQuantity ?? listing.AvailableQuantity;
            listing.SoldQuantity = dto.SoldQuantity ?? listing.SoldQuantity;
            listing.Status = dto.Status ?? listing.Status;
            listing.SubStatus = dto.SubStatus.Count > 0 ? string.Join(",", dto.SubStatus) : null;
            listing.LastSyncUtc = DateTime.UtcNow;

            foreach (var variacionDto in dto.Variations)
            {
                var variacion = listing.Variaciones.FirstOrDefault(v => v.VariationId == variacionDto.Id && !v.IsDeleted);
                if (variacion is not null)
                {
                    variacion.Precio = variacionDto.Price ?? variacion.Precio;
                    variacion.AvailableQuantity = variacionDto.AvailableQuantity ?? variacion.AvailableQuantity;
                    variacion.SoldQuantity = variacionDto.SoldQuantity ?? variacion.SoldQuantity;
                }
            }

            await _context.SaveChangesAsync(ct);

            // ERP fuente de verdad: si la sync automática está habilitada y la
            // publicación está vinculada, re-alinear ML con el ERP.
            // Con precios dolarizados no se publica ningún precio automáticamente: un cambio de cotización no puede
            // llegar a Mercado Libre sin que una persona lo revise.
            var sincronizarPrecio = config.SyncAutomaticaPrecio
                && !(await ReferenciaMonetaria.LeerAsync(_context, ct)).Dolarizado;

            if (listing.ProductoId.HasValue && (config.SyncAutomaticaStock || sincronizarPrecio))
            {
                var tipo = config.SyncAutomaticaStock && sincronizarPrecio
                    ? MercadoLibreSyncTipo.StockYPrecio
                    : config.SyncAutomaticaStock ? MercadoLibreSyncTipo.Stock : MercadoLibreSyncTipo.Precio;

                // confirmarReal=true: la decisión humana ya se tomó al habilitar la
                // automatización en la configuración. ModoSimulacion sigue mandando.
                await _syncService.AplicarAsync(
                    new[] { listing.Id }, tipo, confirmarReal: true, usuario: "Sistema (auto-ML)", ct);
            }

            return null;
        }

        /// <summary>
        /// OP-11: la cuenta sale solo del <c>user_id</c> del evento, y debe ser una cuenta propia activa. Mercado Libre no firma sus
        /// notificaciones y siempre manda el <c>user_id</c> del vendedor notificado: un evento sin él, o con el de otro vendedor, no es
        /// de esta instalación y no se procesa. Antes se caía en la cuenta de la configuración, y una notificación ajena o fabricada
        /// se trataba como propia. El <c>user_id</c> es público, así que no alcanza: órdenes, preguntas y mensajes se vuelven a
        /// leer con el token de la cuenta antes de actuar.
        /// </summary>
        private async Task<int?> ResolverAccountIdAsync(long? meliUserId, CancellationToken ct)
        {
            if (!meliUserId.HasValue)
                return null;

            return await _context.MercadoLibreAccounts
                .AsNoTracking()
                .Where(a => a.MeliUserId == meliUserId.Value && a.Activa)
                .Select(a => (int?)a.Id)
                .FirstOrDefaultAsync(ct);
        }

        /// <summary>Notificaciones descartadas en modo simulación que vuelven a la cola por cuenta y por pasada.</summary>
        internal const int LoteReencoladoPorCuenta = 50;

        internal const string OperacionReencolado = "ReencolarWebhooksSimulacion";
        internal const string UsuarioReencolado = "Sistema (webhooks ML)";
        internal const string NotaReencolado =
            "Reencolada al pasar a modo real: se verifica contra Mercado Libre como una notificación nueva.";

        /// <summary>
        /// Las preguntas y los mensajes que llegaron en modo simulación se guardaron sin verificar y quedaron procesados con
        /// <see cref="MercadoLibreVerificacionWebhook.NotaModoSimulacion"/>. Con el modo real activo vuelven a la cola, una vez cada
        /// uno, para que se verifiquen con el token de la cuenta como cualquier notificación nueva (la verificación no cambia):
        /// solo los de una cuenta propia activa (el <c>user_id</c> del evento), en lotes de <see cref="LoteReencoladoPorCuenta"/>
        /// por cuenta, y solo los que la retención todavía conserva. El reencolado es condicional y atómico: si otro proceso ya
        /// lo hizo, o el evento cambió, la fila no cumple el filtro y no se toca. Un evento reencolado empieza sus reintentos de
        /// cero con la espera escalonada de siempre. Cada cuenta deja una línea en el registro de operaciones de Mercado Libre.
        /// </summary>
        public async Task<int> ReencolarDescartadosEnSimulacionAsync(CancellationToken ct = default)
        {
            var nota = MercadoLibreVerificacionWebhook.NotaModoSimulacion;

            // Sin descartados no se lee la configuración (GetAsync la crea si todavía no existe).
            if (!await _context.MercadoLibreWebhookEvents.AnyAsync(e => e.Procesado && e.ErrorProcesamiento == nota, ct))
                return 0;

            var config = await _configuracionService.GetAsync(ct);
            if (config.ModoSimulacion)
                return 0;

            var cuentas = await _context.MercadoLibreAccounts
                .AsNoTracking()
                .Where(a => a.Activa)
                .OrderBy(a => a.Id)
                .Select(a => new { a.Id, a.MeliUserId })
                .ToListAsync(ct);

            var total = 0;
            foreach (var cuenta in cuentas)
            {
                var ids = await _context.MercadoLibreWebhookEvents
                    .Where(e => e.Procesado && e.ErrorProcesamiento == nota && e.MeliUserId == cuenta.MeliUserId)
                    .OrderBy(e => e.RecibidoUtc)
                    .Select(e => e.Id)
                    .Take(LoteReencoladoPorCuenta)
                    .ToListAsync(ct);

                if (ids.Count == 0)
                    continue;

                var ahora = DateTime.UtcNow;
                var reencolados = await _context.MercadoLibreWebhookEvents
                    .Where(e => ids.Contains(e.Id) && e.Procesado && e.ErrorProcesamiento == nota && e.MeliUserId == cuenta.MeliUserId)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(e => e.Procesado, false)
                        .SetProperty(e => e.ProcesadoUtc, (DateTime?)null)
                        .SetProperty(e => e.IntentosProcesamiento, 0)
                        .SetProperty(e => e.ErrorProcesamiento, NotaReencolado)
                        .SetProperty(e => e.UpdatedAt, ahora)
                        .SetProperty(e => e.UpdatedBy, UsuarioReencolado), ct);

                if (reencolados == 0)
                    continue;

                total += reencolados;
                _context.MercadoLibreSyncLogs.Add(new MercadoLibreSyncLog
                {
                    AccountId = cuenta.Id,
                    Operacion = OperacionReencolado,
                    Exito = true,
                    Detalle = $"{reencolados} notificaciones de preguntas o mensajes recibidas en modo simulación vuelven a la cola " +
                              $"para verificarse en modo real (eventos {string.Join(", ", ids)})."
                });
                await _context.SaveChangesAsync(ct);

                _logger.LogInformation(
                    "Webhooks ML descartados en modo simulación reencolados para la cuenta {AccountId}: {Cantidad}",
                    cuenta.Id, reencolados);
            }

            return total;
        }

        /// <summary>Lote de borrado de la retención: acota la transacción y los bloqueos de cada sentencia.</summary>
        internal const int LotePurga = 500;

        public async Task<int> PurgarProcesadosAsync(int retencionDias, CancellationToken ct = default)
        {
            if (retencionDias <= 0)
                return 0;

            var limite = DateTime.UtcNow.AddDays(-retencionDias);
            var borrados = 0;
            while (true)
            {
                // Solo eventos ya procesados (con acción, sin acción o con los reintentos agotados): un pendiente nunca se borra.
                var ids = await _context.MercadoLibreWebhookEvents
                    .Where(e => e.Procesado && (e.ProcesadoUtc ?? e.RecibidoUtc) < limite)
                    .OrderBy(e => e.Id)
                    .Select(e => e.Id)
                    .Take(LotePurga)
                    .ToListAsync(ct);

                if (ids.Count == 0)
                    break;

                borrados += await _context.MercadoLibreWebhookEvents
                    .Where(e => ids.Contains(e.Id) && e.Procesado)
                    .ExecuteDeleteAsync(ct);

                if (ids.Count < LotePurga)
                    break;
            }

            return borrados;
        }
    }
}
