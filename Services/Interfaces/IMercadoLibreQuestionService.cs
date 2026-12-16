using TheBuryProject.Models.Entities;

namespace TheBuryProject.Services.Interfaces
{
    /// <summary>
    /// Gestión de preguntas preventa de Mercado Libre dentro del ERP.
    /// Toda respuesta es manual. En ModoSimulacion (o fuera de Development real)
    /// nunca se llama a la API de Mercado Libre: la respuesta se guarda local.
    /// </summary>
    public interface IMercadoLibreQuestionService
    {
        /// <summary>Lista de preguntas con filtro opcional (ver <see cref="MercadoLibreQuestionFiltro"/>).</summary>
        Task<List<MercadoLibreQuestion>> GetPreguntasAsync(string? filtro = null, CancellationToken ct = default);

        /// <summary>Preguntas de una publicación local (bloque del detalle de publicación).</summary>
        Task<List<MercadoLibreQuestion>> GetPreguntasPorListingAsync(int listingId, CancellationToken ct = default);

        Task<MercadoLibreQuestion?> GetPreguntaAsync(int id, CancellationToken ct = default);

        /// <summary>
        /// Crea una pregunta simulada local sobre una publicación. Solo habilitado
        /// en Development o con ModoSimulacion=true. Nunca llama a Mercado Libre.
        /// </summary>
        Task<MercadoLibreQuestionResult> SimularPreguntaAsync(
            int listingId, string texto, string usuario, bool permitirPorDevelopment = false, CancellationToken ct = default);

        /// <summary>
        /// Responde una pregunta. En simulación guarda la respuesta local y loguea.
        /// El envío real exige ModoSimulacion=false Y confirmarReal=true; de lo
        /// contrario se bloquea sin tocar Mercado Libre.
        /// </summary>
        Task<MercadoLibreQuestionResult> ResponderPreguntaAsync(
            int id, string respuesta, bool confirmarReal, string usuario, CancellationToken ct = default);

        /// <summary>
        /// Incorpora a la bandeja una pregunta notificada por webhook solo después de leerla en Mercado Libre con el token
        /// de la cuenta y comprobar que su <c>seller_id</c> es esa cuenta. Idempotente por QuestionId: una pregunta ya
        /// completa no se vuelve a pedir; una que quedó sin texto se completa. Una pregunta inexistente o ajena no crea
        /// nada y devuelve la nota; un error temporal de la API se propaga para que el procesador reintente. Con
        /// ModoSimulacion activo no se llama a la API y la notificación no se incorpora.
        /// </summary>
        Task<MercadoLibreWebhookRegistro> RegistrarDesdeWebhookAsync(
            long questionId, int accountId, MercadoLibreConfiguracion config, CancellationToken ct = default);
    }

    /// <summary>Filtros canónicos del listado de preguntas.</summary>
    public static class MercadoLibreQuestionFiltro
    {
        public const string Pendientes = "pendientes";
        public const string Respondidas = "respondidas";
        public const string Simuladas = "simuladas";
        public const string ConError = "con-error";
        public const string SinVincular = "sin-vincular";
    }

    /// <summary>Resultado de una operación sobre preguntas (no excepción para flujos esperados).</summary>
    public sealed record MercadoLibreQuestionResult(bool Ok, int? Id, string Mensaje);

    /// <summary>
    /// Resultado de incorporar una notificación de pregunta o mensaje: el id local si quedó en la bandeja, o la nota que
    /// explica por qué no (el procesador la guarda en el evento, que queda procesado sin acción).
    /// </summary>
    public sealed record MercadoLibreWebhookRegistro(int? Id, string? Nota)
    {
        public static MercadoLibreWebhookRegistro Incorporado(int id) => new(id, null);
        public static MercadoLibreWebhookRegistro Descartado(string nota) => new(null, nota);
    }
}
