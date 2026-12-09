using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Services.Interfaces
{
    public interface IDolarCotizacionService
    {
        Task<EstadoDolar> ObtenerEstadoAsync(CancellationToken cancellationToken = default);

        Task<PaginaHistorialDolar> ObtenerHistorialAsync(TipoDolar? tipo, int pagina, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<DolarActualizacionIntento>> ObtenerIntentosAsync(int cantidad, CancellationToken cancellationToken = default);

        /// <summary>Consulta la fuente configurada. Nunca lanza por fallas del proveedor: las registra y devuelve el motivo.</summary>
        Task<ResultadoOperacionDolar> ActualizarAsync(
            DisparadorActualizacionDolar disparador, string usuario, CancellationToken cancellationToken = default);

        /// <summary>Ejecuta la actualización programada solo si está habilitada y ya pasó la frecuencia configurada.</summary>
        Task<ResultadoOperacionDolar?> ActualizarSiCorrespondeAsync(CancellationToken cancellationToken = default);

        Task<ResultadoOperacionDolar> CargarManualAsync(
            CargaManualDolar carga, string usuario, CancellationToken cancellationToken = default);

        Task<ResultadoOperacionDolar> FinalizarManualAsync(
            int cotizacionId, string usuario, CancellationToken cancellationToken = default);

        /// <summary>Acepta el oficial rechazado por variación en el último intento.</summary>
        Task<ResultadoOperacionDolar> ConfirmarRechazadaAsync(
            int intentoId, string usuario, CancellationToken cancellationToken = default);

        Task<ResultadoOperacionDolar> GuardarConfiguracionAsync(
            ConfiguracionMonedaCambios cambios, CancellationToken cancellationToken = default);
    }
}
