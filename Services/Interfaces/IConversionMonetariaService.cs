using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Services.Interfaces
{
    public interface IConversionMonetariaService
    {
        /// <summary>Calcula, sin modificar nada, qué haría la operación y qué la impide.</summary>
        Task<VistaPreviaConversion> PrevisualizarAsync(TipoConversionMonetaria tipo, CancellationToken cancellationToken = default);

        Task<ResultadoConversion> EjecutarAsync(PedidoConversion pedido, ActorConversion actor, CancellationToken cancellationToken = default);

        /// <summary>Qué restauraría recuperar una conversión y qué lo impide. Null si no existe.</summary>
        Task<VistaPreviaRecuperacion?> PrevisualizarRecuperacionAsync(int conversionId, CancellationToken cancellationToken = default);

        /// <summary>Devuelve exactamente el estado anterior a la última conversión, si nada cambió después.</summary>
        Task<ResultadoConversion> RecuperarAsync(PedidoRecuperacion pedido, ActorConversion actor, CancellationToken cancellationToken = default);

        /// <summary>Aplica la cotización vigente si la revaluación automática está habilitada. Null si no correspondía.</summary>
        Task<ResultadoConversion?> RevaluarSiCorrespondeAsync(CancellationToken cancellationToken = default);

        /// <summary>Elige si cada cotización vigente se aplica sola a los precios o la aplica un usuario.</summary>
        Task<ResultadoConversion> GuardarModoRevaluacionAsync(bool automatica, byte[] rowVersion, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<ConversionMonetaria>> ObtenerHistorialAsync(int cantidad, CancellationToken cancellationToken = default);

        Task<(ConversionMonetaria? Conversion, IReadOnlyList<ConversionMonetariaItem> Items, int Total)> ObtenerDetalleAsync(
            int id, int pagina, int tamano, CancellationToken cancellationToken = default);
    }
}
