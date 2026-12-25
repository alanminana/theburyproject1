namespace TheBuryProject.Services
{
    /// <summary>En qué quedó una notificación de Mercado Libre, para contarla (DEF-009 / N-28).</summary>
    public enum MercadoLibreWebhookEstado
    {
        /// <summary>Se procesó y actuó (orden importada, envío o publicación actualizados, pregunta o mensaje incorporados).</summary>
        Procesado,
        /// <summary>Retenida a propósito en modo simulación; vuelve a la cola al pasar a modo real.</summary>
        RetenidoSimulacion,
        /// <summary>Todavía en la cola: sin procesar, reencolada o esperando un reintento después de un fallo temporal.</summary>
        PendienteOReintento,
        /// <summary>Error real: falló en todos los reintentos y ya no se vuelve a intentar.</summary>
        Error,
        /// <summary>Procesada sin acción, con una nota (configuración apagada, recurso ajeno o desconocido, tópico sin handler…).</summary>
        Informativo
    }

    /// <summary>
    /// DEF-009 / N-28: clasificación única de las notificaciones, sin migración, a partir de lo que deja
    /// <see cref="MercadoLibreWebhookProcessor"/>: con éxito marca procesado y guarda la nota del resultado (o nada si actuó); ante
    /// un fallo suma un intento, guarda el mensaje y solo la da por procesada al agotar <see cref="MercadoLibreWebhookProcessor.MaxIntentos"/>.
    /// Una nota sin acción no es un error, y un evento que espera su reintento tampoco (todavía puede salir bien).
    /// </summary>
    public static class MercadoLibreWebhookClasificacion
    {
        public static bool AgotoReintentos(int intentos) => intentos >= MercadoLibreWebhookProcessor.MaxIntentos;

        public static MercadoLibreWebhookEstado Clasificar(bool procesado, string? errorProcesamiento, int intentos)
        {
            if (!procesado)
                return MercadoLibreWebhookEstado.PendienteOReintento;
            if (AgotoReintentos(intentos))
                return MercadoLibreWebhookEstado.Error;
            if (string.IsNullOrEmpty(errorProcesamiento))
                return MercadoLibreWebhookEstado.Procesado;
            return errorProcesamiento == MercadoLibreVerificacionWebhook.NotaModoSimulacion
                ? MercadoLibreWebhookEstado.RetenidoSimulacion
                : MercadoLibreWebhookEstado.Informativo;
        }
    }
}
