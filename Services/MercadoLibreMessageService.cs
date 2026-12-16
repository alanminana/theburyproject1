using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Implementación de la gestión de mensajes postventa ML.
    /// Regla de oro: en simulación nunca se invoca <see cref="IMercadoLibreApiClient"/>.
    /// </summary>
    public class MercadoLibreMessageService : IMercadoLibreMessageService
    {
        private readonly AppDbContext _context;
        private readonly IMercadoLibreConfiguracionService _configuracionService;
        private readonly IMercadoLibreAuthService _authService;
        private readonly IMercadoLibreApiClient _apiClient;
        private readonly ILogger<MercadoLibreMessageService> _logger;

        public MercadoLibreMessageService(
            AppDbContext context,
            IMercadoLibreConfiguracionService configuracionService,
            IMercadoLibreAuthService authService,
            IMercadoLibreApiClient apiClient,
            ILogger<MercadoLibreMessageService> logger)
        {
            _context = context;
            _configuracionService = configuracionService;
            _authService = authService;
            _apiClient = apiClient;
            _logger = logger;
        }

        public async Task<List<MercadoLibreMessage>> GetMensajesAsync(string? filtro = null, CancellationToken ct = default)
        {
            var query = _context.MercadoLibreMessages
                .AsNoTracking()
                .Include(m => m.Order)
                .AsQueryable();

            query = filtro switch
            {
                MercadoLibreMessageFiltro.Recibidos => query.Where(m => m.Direccion == MercadoLibreMessageDireccion.Entrante),
                MercadoLibreMessageFiltro.Enviados => query.Where(m => m.Direccion == MercadoLibreMessageDireccion.Saliente),
                MercadoLibreMessageFiltro.Simulados => query.Where(m => m.EsSimulado),
                MercadoLibreMessageFiltro.ConError => query.Where(m => m.Estado == MercadoLibreMessageEstado.Error),
                MercadoLibreMessageFiltro.SinVincular => query.Where(m => m.OrderId == null),
                _ => query
            };

            return await query
                .OrderByDescending(m => m.FechaMensajeUtc)
                .Take(200)
                .ToListAsync(ct);
        }

        public Task<List<MercadoLibreMessage>> GetMensajesPorOrdenAsync(int orderId, CancellationToken ct = default)
            => _context.MercadoLibreMessages
                .AsNoTracking()
                .Where(m => m.OrderId == orderId)
                .OrderBy(m => m.FechaMensajeUtc)
                .Take(100)
                .ToListAsync(ct);

        public Task<MercadoLibreMessage?> GetMensajeAsync(int id, CancellationToken ct = default)
            => _context.MercadoLibreMessages
                .AsNoTracking()
                .Include(m => m.Order)
                .FirstOrDefaultAsync(m => m.Id == id, ct);

        public async Task<MercadoLibreMessageResult> SimularMensajeAsync(
            int orderId, string texto, string usuario, bool permitirPorDevelopment = false, CancellationToken ct = default)
        {
            var config = await _configuracionService.GetAsync(ct);

            if (!config.ModoSimulacion && !permitirPorDevelopment)
            {
                return new MercadoLibreMessageResult(false, null,
                    "La simulación de mensajes solo está habilitada en Development o con ModoSimulacion=true.");
            }

            if (string.IsNullOrWhiteSpace(texto))
                return new MercadoLibreMessageResult(false, null, "El texto del mensaje es obligatorio.");

            var orden = await _context.MercadoLibreOrders
                .FirstOrDefaultAsync(o => o.Id == orderId, ct);

            if (orden is null)
                return new MercadoLibreMessageResult(false, null, $"Orden {orderId} no encontrada.");

            var textoNormalizado = Truncar(texto.Trim(), 2000);

            var mensaje = new MercadoLibreMessage
            {
                AccountId = orden.AccountId,
                MessageId = GenerarIdSimulado(orden.MeliOrderId),
                OrderId = orden.Id,
                MeliOrderId = orden.MeliOrderId,
                Texto = textoNormalizado,
                Direccion = MercadoLibreMessageDireccion.Entrante,
                Estado = MercadoLibreMessageEstado.Recibido,
                MeliUserId = orden.BuyerId,
                FechaMensajeUtc = DateTime.UtcNow,
                EsSimulado = true,
                RawJson = JsonSerializer.Serialize(new
                {
                    simuladoLocal = true,
                    orderId = orden.MeliOrderId,
                    texto = textoNormalizado
                }),
                CreatedBy = usuario
            };

            _context.MercadoLibreMessages.Add(mensaje);

            RegistrarLog(orden.AccountId, "MensajeQASimulado", true,
                $"Mensaje entrante simulado local sobre orden {orden.MeliOrderId}. No se llamó a Mercado Libre.", usuario);

            await _context.SaveChangesAsync(ct);

            return new MercadoLibreMessageResult(true, mensaje.Id,
                "Mensaje simulado creado. Queda pendiente de respuesta manual.");
        }

        public async Task<MercadoLibreMessageResult> ResponderMensajeAsync(
            int orderId, string texto, bool confirmarReal, string usuario, CancellationToken ct = default)
        {
            var config = await _configuracionService.GetAsync(ct);

            if (string.IsNullOrWhiteSpace(texto))
                return new MercadoLibreMessageResult(false, null, "El texto del mensaje es obligatorio.");

            var orden = await _context.MercadoLibreOrders
                .Include(o => o.Account)
                .FirstOrDefaultAsync(o => o.Id == orderId, ct);

            if (orden is null)
                return new MercadoLibreMessageResult(false, null, $"Orden {orderId} no encontrada.");

            var textoNormalizado = Truncar(texto.Trim(), 2000);

            // Conversación real solo si la orden no es simulada local y el modo es real.
            var ordenEsSimuladaLocal = orden.MeliOrderId <= 0 ||
                await _context.MercadoLibreMessages.AnyAsync(
                    m => m.OrderId == orden.Id && m.EsSimulado, ct);

            var envioReal = !config.ModoSimulacion && !ordenEsSimuladaLocal;

            var mensaje = new MercadoLibreMessage
            {
                AccountId = orden.AccountId,
                MessageId = GenerarIdSimulado(orden.MeliOrderId),
                OrderId = orden.Id,
                MeliOrderId = orden.MeliOrderId,
                Texto = textoNormalizado,
                Direccion = MercadoLibreMessageDireccion.Saliente,
                Estado = MercadoLibreMessageEstado.Enviado,
                MeliUserId = orden.Account?.MeliUserId,
                FechaMensajeUtc = DateTime.UtcNow,
                FechaRespuestaUtc = DateTime.UtcNow,
                EsSimulado = !envioReal,
                UsuarioEnvio = usuario,
                CreatedBy = usuario
            };

            if (envioReal)
            {
                if (!confirmarReal)
                {
                    return new MercadoLibreMessageResult(false, orden.Id,
                        "Envío real a Mercado Libre requiere confirmación explícita.");
                }

                if (orden.Account is null || orden.BuyerId is null)
                {
                    return new MercadoLibreMessageResult(false, orden.Id,
                        "Faltan datos de la conversación (vendedor/comprador) para enviar a Mercado Libre.");
                }

                try
                {
                    var token = await _authService.GetValidAccessTokenAsync(orden.AccountId, ct);
                    await _apiClient.SendMessageAsync(
                        token, orden.MeliOrderId, orden.Account.MeliUserId, orden.BuyerId.Value, textoNormalizado, ct);

                    mensaje.RawJson = JsonSerializer.Serialize(new { enviadoReal = true, orderId = orden.MeliOrderId });
                }
                catch (Exception ex)
                {
                    mensaje.Estado = MercadoLibreMessageEstado.Error;
                    mensaje.ErrorProcesamiento = Truncar(ex.Message, 1000);
                    _context.MercadoLibreMessages.Add(mensaje);
                    RegistrarLog(orden.AccountId, "MensajeResponderReal", false,
                        $"Error enviando mensaje de orden {orden.MeliOrderId} a Mercado Libre.", usuario);
                    await _context.SaveChangesAsync(ct);
                    return new MercadoLibreMessageResult(false, orden.Id,
                        $"No se pudo enviar el mensaje a Mercado Libre: {ex.Message}");
                }
            }
            else
            {
                mensaje.RawJson = JsonSerializer.Serialize(new
                {
                    simuladoLocal = true,
                    orderId = orden.MeliOrderId,
                    texto = textoNormalizado
                });
            }

            _context.MercadoLibreMessages.Add(mensaje);

            var detalle = envioReal
                ? $"Mensaje enviado a Mercado Libre (orden {orden.MeliOrderId})."
                : $"Mensaje saliente simulado local en orden {orden.MeliOrderId}. No se llamó a Mercado Libre.";

            RegistrarLog(orden.AccountId,
                envioReal ? "MensajeResponderReal" : "MensajeResponderSimulado", true, detalle, usuario);

            await _context.SaveChangesAsync(ct);

            return new MercadoLibreMessageResult(true, mensaje.Id,
                envioReal ? "Mensaje enviado a Mercado Libre." : "Mensaje simulado guardado localmente.");
        }

        /// <summary>Texto con el que quedaba un mensaje notificado que no se había podido leer en Mercado Libre.</summary>
        internal const string TextoPendiente = "(mensaje recibido; texto pendiente de obtener desde Mercado Libre)";

        /// <summary>Id de mensaje aceptable para consultarlo: Mercado Libre usa ids hexadecimales de 32 caracteres.</summary>
        private static readonly Regex MessageIdValido = new("^[A-Za-z0-9_-]{1,80}$", RegexOptions.Compiled);

        public async Task<MercadoLibreWebhookRegistro> RegistrarDesdeWebhookAsync(
            string messageId, int accountId, MercadoLibreConfiguracion config, CancellationToken ct = default)
        {
            if (!MessageIdValido.IsMatch(messageId))
                return MercadoLibreWebhookRegistro.Descartado("Id de mensaje no válido; no se incorpora.");

            // Idempotencia por MessageId: un mensaje simulado o ya completo no se vuelve a pedir. Uno que quedó sin texto
            // (registrado antes de verificar las notificaciones) se completa cuando la notificación vuelve a llegar.
            var existente = await _context.MercadoLibreMessages
                .FirstOrDefaultAsync(m => m.MessageId == messageId, ct);

            if (existente is not null && (existente.EsSimulado || existente.Texto != TextoPendiente))
            {
                // Una repetición de la notificación vincula el mensaje si su orden se importó después.
                if (!existente.EsSimulado)
                    await VincularOrdenImportadaAsync(existente, ct);
                return MercadoLibreWebhookRegistro.Incorporado(existente.Id);
            }

            if (config.ModoSimulacion)
                return MercadoLibreWebhookRegistro.Descartado(MercadoLibreVerificacionWebhook.NotaModoSimulacion);

            var sellerId = await _context.MercadoLibreAccounts
                .Where(a => a.Id == accountId && a.Activa)
                .Select(a => (long?)a.MeliUserId)
                .FirstOrDefaultAsync(ct);

            if (sellerId is null)
                return MercadoLibreWebhookRegistro.Descartado($"La cuenta {accountId} no está activa; no se incorpora.");

            MeliMessageDetalleDto? dto;
            string token;
            try
            {
                token = await _authService.GetValidAccessTokenAsync(accountId, ct);
                dto = await _apiClient.GetMessageAsync(token, messageId, ct);
            }
            catch (MercadoLibreApiException ex) when (MercadoLibreVerificacionWebhook.EsRechazoDefinitivo(ex))
            {
                return MercadoLibreWebhookRegistro.Descartado(
                    $"Mercado Libre rechazó la lectura del mensaje {messageId} (status {(int)ex.StatusCode!.Value}); no se incorpora.");
            }

            if (dto is null || dto.Id != messageId)
                return MercadoLibreWebhookRegistro.Descartado($"Mercado Libre no tiene el mensaje {messageId}; no se incorpora.");

            var vendedor = sellerId.Value.ToString(CultureInfo.InvariantCulture);
            var participa = dto.FromUserId == sellerId
                || dto.ToUserId == sellerId
                || dto.Recursos.Any(r => r.Name == "sellers" && r.Id == vendedor);

            if (!participa)
                return MercadoLibreWebhookRegistro.Descartado(
                    $"El mensaje {messageId} no es de la cuenta notificada; no se incorpora.");

            var (meliOrderId, orderId) = await ResolverOrdenAsync(dto, accountId, token, ct);

            var saliente = dto.FromUserId == sellerId;

            var mensaje = existente ?? new MercadoLibreMessage
            {
                MessageId = messageId,
                EsSimulado = false,
                CreatedBy = "Sistema (webhook)"
            };

            mensaje.AccountId = accountId;
            mensaje.OrderId = orderId;
            mensaje.MeliOrderId = meliOrderId;
            mensaje.Texto = string.IsNullOrWhiteSpace(dto.Text) ? TextoPendiente : Truncar(dto.Text.Trim(), 2000);
            mensaje.Direccion = saliente ? MercadoLibreMessageDireccion.Saliente : MercadoLibreMessageDireccion.Entrante;
            mensaje.Estado = saliente ? MercadoLibreMessageEstado.Enviado : MercadoLibreMessageEstado.Recibido;
            mensaje.MeliUserId = dto.FromUserId;
            mensaje.FechaMensajeUtc = dto.Fecha?.UtcDateTime ?? mensaje.FechaMensajeUtc;
            mensaje.RawJson = dto.RawJson;

            if (existente is null)
                _context.MercadoLibreMessages.Add(mensaje);

            await _context.SaveChangesAsync(ct);

            // La orden pudo importarse entre la resolución y el guardado, cuando su importación ya había buscado mensajes.
            await VincularOrdenImportadaAsync(mensaje, ct);

            return MercadoLibreWebhookRegistro.Incorporado(mensaje.Id);
        }

        /// <summary>
        /// Orden del mensaje, solo desde sus recursos verificados (nunca desde la notificación). Un recurso <c>orders</c> es la
        /// orden. Un <c>packs</c> es el paquete de compra, que agrupa una o varias órdenes: siempre se pregunta a GET /packs/{id}
        /// con el token de la cuenta, porque un id de pack puede coincidir con el de otra orden importada. Un 404 significa que
        /// la compra no tiene pack y Mercado Libre usó el id de la orden en la ruta /packs. <c>MeliOrderId</c> guarda siempre un
        /// id de orden, nunca el de un pack: si la orden todavía no está importada, la importación vincula el mensaje.
        /// </summary>
        private async Task<(long? MeliOrderId, int? OrderId)> ResolverOrdenAsync(
            MeliMessageDetalleDto dto, int accountId, string token, CancellationToken ct)
        {
            var candidatas = new List<long>();
            foreach (var recurso in dto.Recursos.Where(r => r.Name == "orders"))
            {
                if (long.TryParse(recurso.Id, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
                    candidatas.Add(id);
            }

            foreach (var recurso in dto.Recursos.Where(r => r.Name == "packs"))
            {
                if (!long.TryParse(recurso.Id, NumberStyles.None, CultureInfo.InvariantCulture, out var packId))
                    continue;

                MeliPackDto? pack;
                try
                {
                    pack = await _apiClient.GetPackAsync(token, packId, ct);
                }
                catch (MercadoLibreApiException ex) when (MercadoLibreVerificacionWebhook.EsRechazoDefinitivo(ex))
                {
                    _logger.LogWarning("Mercado Libre rechazó la lectura del pack {PackId} (status {Status}); el mensaje queda sin orden.",
                        packId, (int)ex.StatusCode!.Value);
                    continue;
                }

                if (pack is null)
                    candidatas.Add(packId); // 404: compra sin pack, el id es el de la orden
                else
                    candidatas.AddRange(pack.Orders.Select(o => o.Id).Where(id => id > 0));
            }

            if (candidatas.Count == 0)
                return (null, null);

            var locales = await _context.MercadoLibreOrders
                .Where(o => candidatas.Contains(o.MeliOrderId) && o.AccountId == accountId)
                .Select(o => new { o.Id, o.MeliOrderId })
                .ToListAsync(ct);

            foreach (var candidata in candidatas)
            {
                var local = locales.FirstOrDefault(o => o.MeliOrderId == candidata);
                if (local is not null)
                    return (candidata, local.Id);
            }

            return (candidatas[0], null);
        }

        /// <summary>
        /// Vincula el mensaje con su orden si ya está importada en la misma cuenta. Cierra la carrera con la importación de la
        /// orden, que primero guarda la orden y después busca mensajes pendientes, mientras que este paso corre después de
        /// guardar el mensaje: siempre alguno de los dos ve lo que guardó el otro.
        /// </summary>
        private async Task VincularOrdenImportadaAsync(MercadoLibreMessage mensaje, CancellationToken ct)
        {
            if (mensaje.OrderId is not null || mensaje.MeliOrderId is not { } meliOrderId)
                return;

            var orderId = await _context.MercadoLibreOrders
                .Where(o => o.MeliOrderId == meliOrderId && o.AccountId == mensaje.AccountId)
                .Select(o => (int?)o.Id)
                .FirstOrDefaultAsync(ct);

            if (orderId is null)
                return;

            mensaje.OrderId = orderId;
            await _context.SaveChangesAsync(ct);
        }

        private void RegistrarLog(int accountId, string operacion, bool exito, string detalle, string usuario)
        {
            _context.MercadoLibreSyncLogs.Add(new MercadoLibreSyncLog
            {
                AccountId = accountId,
                Operacion = operacion,
                Exito = exito,
                Detalle = Truncar(detalle, 2000),
                CreatedBy = usuario
            });
        }

        private static string GenerarIdSimulado(long meliOrderId)
            => $"QA-{meliOrderId}-{DateTime.UtcNow:yyyyMMddHHmmssfffffff}";

        private static string Truncar(string valor, int max)
            => valor.Length > max ? valor[..max] : valor;
    }
}
