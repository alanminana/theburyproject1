using System.Net;
using TheBuryProject.Services.Exceptions;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Reglas comunes a la verificación de las notificaciones de preguntas y mensajes. Mercado Libre no firma sus
    /// notificaciones y el <c>user_id</c> de una cuenta es público: lo único que prueba que una pregunta o un mensaje
    /// existe y es de la cuenta es leerlo en la API con el token de esa cuenta antes de incorporarlo a la bandeja.
    /// </summary>
    internal static class MercadoLibreVerificacionWebhook
    {
        internal const string NotaModoSimulacion =
            "Modo simulación: la notificación no se verifica contra Mercado Libre y no se incorpora a la bandeja.";

        /// <summary>
        /// Un 4xx de la API es un rechazo definitivo: el recurso no existe, el token de la cuenta no lo ve o el id no es
        /// válido, y reintentar no lo cambia. 401, 408 y 429, los 5xx y los errores sin status (red, tiempo agotado) son
        /// temporales: se propagan para que el procesador reintente el evento.
        /// </summary>
        internal static bool EsRechazoDefinitivo(MercadoLibreApiException ex)
            => ex.StatusCode is { } status
               && (int)status is >= 400 and < 500
               && status is not (HttpStatusCode.Unauthorized or HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests);
    }
}
