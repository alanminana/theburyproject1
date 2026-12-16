using System.Text.Json.Serialization;

namespace TheBuryProject.Models.DTOs
{
    /// <summary>
    /// Pregunta preventa devuelta por GET /questions/{id} o /questions/search.
    /// Mapea solo lo que el ERP necesita; el resto del payload vive en RawJson.
    /// </summary>
    public class MeliQuestionDto
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("item_id")]
        public string? ItemId { get; set; }

        /// <summary>Vendedor dueño de la publicación: con él se comprueba que la pregunta sea de la cuenta notificada.</summary>
        [JsonPropertyName("seller_id")]
        public long? SellerId { get; set; }

        [JsonPropertyName("text")]
        public string? Text { get; set; }

        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("from")]
        public MeliQuestionFromDto? From { get; set; }

        [JsonPropertyName("date_created")]
        public DateTimeOffset? DateCreated { get; set; }

        [JsonPropertyName("answer")]
        public MeliQuestionAnswerDto? Answer { get; set; }
    }

    public class MeliQuestionFromDto
    {
        [JsonPropertyName("id")]
        public long? Id { get; set; }
    }

    public class MeliQuestionAnswerDto
    {
        [JsonPropertyName("text")]
        public string? Text { get; set; }

        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("date_created")]
        public DateTimeOffset? DateCreated { get; set; }
    }

    /// <summary>Página de GET /questions/search.</summary>
    public class MeliQuestionSearchPageDto
    {
        [JsonPropertyName("questions")]
        public List<MeliQuestionDto> Questions { get; set; } = new();
    }

    /// <summary>
    /// Mensaje postventa devuelto por GET /messages/packs/{packId}/sellers/{sellerId}.
    /// </summary>
    public class MeliMessageDto
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("text")]
        public string? Text { get; set; }

        [JsonPropertyName("from")]
        public MeliMessageUserDto? From { get; set; }

        [JsonPropertyName("to")]
        public MeliMessageUserDto? To { get; set; }

        [JsonPropertyName("message_date")]
        public MeliMessageDateDto? MessageDate { get; set; }
    }

    public class MeliMessageUserDto
    {
        [JsonPropertyName("user_id")]
        public long? UserId { get; set; }
    }

    public class MeliMessageDateDto
    {
        [JsonPropertyName("created")]
        public DateTimeOffset? Created { get; set; }
    }

    /// <summary>Respuesta de GET /messages/packs/{packId}/sellers/{sellerId}.</summary>
    public class MeliMessagesResponseDto
    {
        [JsonPropertyName("messages")]
        public List<MeliMessageDto> Messages { get; set; } = new();
    }

    /// <summary>
    /// Mensaje postventa leído por id (GET /messages/{id}?tag=post_sale). Mercado Libre documenta dos formatos de respuesta
    /// (el objeto suelto con <c>message_id</c> y <c>text.plain</c>, y el actualizado con una lista <c>messages</c>);
    /// el cliente de la API los normaliza a este DTO.
    /// </summary>
    public sealed class MeliMessageDetalleDto
    {
        public string? Id { get; init; }
        public string? Text { get; init; }
        public long? FromUserId { get; init; }
        public long? ToUserId { get; init; }
        public DateTimeOffset? Fecha { get; init; }

        /// <summary>Recursos del mensaje: <c>packs</c>, <c>orders</c> o <c>sellers</c> con su id.</summary>
        public List<MeliMessageRecursoDto> Recursos { get; init; } = new();

        public string? RawJson { get; init; }
    }

    public sealed record MeliMessageRecursoDto(string Name, string Id);

    /// <summary>
    /// Paquete de compra (GET /packs/{id}): agrupa una o varias órdenes, una por ítem. Un mensaje postventa se refiere al pack.
    /// </summary>
    public class MeliPackDto
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("orders")]
        public List<MeliPackOrderDto> Orders { get; set; } = new();
    }

    public class MeliPackOrderDto
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }
    }
}
