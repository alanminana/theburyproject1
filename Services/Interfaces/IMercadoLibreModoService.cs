using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Interfaces
{
    /// <summary>
    /// Control administrativo del modo de operación de Mercado Libre (<c>MercadoLibreConfiguracion.ModoSimulacion</c>): único camino para
    /// pasar a modo real o volver a simulación (ver <c>docs/mercadolibre-control-modo-real-diseno.md</c>). Ninguna operación llama a la API
    /// de Mercado Libre.
    /// </summary>
    public interface IMercadoLibreModoService
    {
        /// <summary>Modo vigente sin crear la configuración: sin fila, simulación.</summary>
        Task<bool> EsModoSimulacionAsync(CancellationToken ct = default);

        /// <summary>Estado, último cambio e historial para la tarjeta «Modo de operación».</summary>
        Task<MercadoLibreModoEstadoViewModel> ObtenerEstadoAsync(CancellationToken ct = default);

        /// <summary>Vista previa del paso a modo real: prerrequisitos, advertencias, resumen y <c>RowVersion</c> de la configuración.</summary>
        Task<MercadoLibreModoRealViewModel> ObtenerVistaPreviaAsync(CancellationToken ct = default);

        /// <summary>
        /// Pasa a modo real: permiso <c>mercadolibre.realmode</c>, frase, motivo, declaraciones, contraseña, advertencias leídas, prerrequisitos
        /// y el <c>RowVersion</c> de la vista previa. El cambio, su auditoría y la línea del registro se guardan juntos; un rechazo se audita aparte.
        /// </summary>
        Task<ResultadoCambioModo> ActivarModoRealAsync(ActivarModoRealViewModel solicitud, CancellationToken ct = default);

        /// <summary>Vuelve a simulación: siempre permitido con permiso y motivo, sin prerrequisitos ni llamadas a Mercado Libre.</summary>
        Task<ResultadoCambioModo> VolverASimulacionAsync(string? motivo, CancellationToken ct = default);

        Task<IReadOnlyList<MercadoLibreModoEventoViewModel>> ListarHistorialAsync(int cantidad = 10, CancellationToken ct = default);
    }
}
