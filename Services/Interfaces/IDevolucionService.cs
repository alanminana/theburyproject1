using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Interfaces;

/// <summary>
/// Servicio para gestión de devoluciones, garantías y RMAs
/// </summary>
public interface IDevolucionService
{
    // ============================================
    // DEVOLUCIONES
    // ============================================

    Task<List<Devolucion>> ObtenerTodasDevolucionesAsync();
    Task<List<Devolucion>> ObtenerDevolucionesPorClienteAsync(int clienteId);
    Task<List<Devolucion>> ObtenerDevolucionesPorEstadoAsync(EstadoDevolucion estado);
    Task<Devolucion?> ObtenerDevolucionAsync(int id);
    Task<Devolucion?> ObtenerDevolucionPorNumeroAsync(string numeroDevolucion);
    Task<Devolucion> CrearDevolucionAsync(Devolucion devolucion, List<DevolucionDetalle> detalles);
    Task<Devolucion> ActualizarDevolucionAsync(Devolucion devolucion);
    Task<Devolucion> AprobarDevolucionAsync(int id, string aprobadoPor, byte[] rowVersion);
    Task<Devolucion> RechazarDevolucionAsync(int id, string motivo, byte[] rowVersion);
    Task<Devolucion> CancelarDevolucionAsync(int id, string motivo, byte[] rowVersion);

    /// <summary>
    /// Completa una devolución aprobada: reingresa lo devuelto, reembolsa si corresponde y, si es un cambio, saca del stock lo que el
    /// cliente se lleva. <paramref name="seLleva"/> solo se usa en los cambios: por otro producto dice cuál y cuántos; por el mismo, solo
    /// qué unidades. En el cambio por otro producto, <paramref name="diferencia"/> trae la diferencia de precio que se vio y cómo se resuelve:
    /// el servidor la recalcula con los precios de hoy y, si no coincide, rechaza para que se confirme de nuevo.
    /// </summary>
    Task<Devolucion> CompletarDevolucionAsync(
        int id, byte[] rowVersion, IReadOnlyList<CambioEntregaRenglon>? seLleva = null, CambioDiferenciaEleccion? diferencia = null);

    /// <summary>
    /// Diferencia de precio de un cambio por otro producto con lo cargado en <paramref name="seLleva"/>, con el mismo cálculo que usa completar.
    /// No escribe nada. Null si la devolución no es un cambio por otro producto.
    /// </summary>
    Task<CambioDiferencia?> ObtenerDiferenciaDeCambioAsync(Devolucion devolucion, IReadOnlyList<CambioEntregaRenglon>? seLleva);

    /// <summary>Qué pasó con el dinero en un cambio por otro producto ya completado, leído de la caja y de la nota de crédito.</summary>
    Task<CambioDinero?> ObtenerDineroDelCambioAsync(Devolucion devolucion);

    /// <summary>
    /// Lo que hay para entregar en un cambio, con su stock y sus unidades. Por el mismo producto sale de lo devuelto; por otro, de los
    /// códigos ya escritos en <paramref name="seLleva"/>. Vacío si la devolución no es un cambio.
    /// </summary>
    Task<IReadOnlyList<CambioEntregaProducto>> ObtenerEntregaDeCambioAsync(
        Devolucion devolucion, IReadOnlyList<CambioEntregaRenglon>? seLleva = null);

    /// <summary>Lo que el cliente se llevó en un cambio ya completado, según los movimientos de stock de la devolución.</summary>
    Task<IReadOnlyList<CambioEntregado>> ObtenerEntregadoEnCambioAsync(Devolucion devolucion);

    Task<string> GenerarNumeroDevolucionAsync();
    Task<bool> PuedeDevolverVentaAsync(int ventaId);
    Task<int> ObtenerDiasDesdeVentaAsync(int ventaId);

    /// <summary>
    /// Unidades ya devueltas (o comprometidas en devoluciones pendientes/aprobadas/completadas) por producto de una venta.
    /// Mismo criterio que la validación de <see cref="CrearDevolucionAsync"/>: excluye devoluciones rechazadas y canceladas.
    /// </summary>
    Task<Dictionary<int, int>> ObtenerCantidadesDevueltasPorProductoAsync(int ventaId);

    /// <summary>
    /// P-02: vista previa de lo reintegrable por producto (valor de lista, descuentos, ajuste del medio de pago e importe exacto por
    /// cantidad). Usa la misma valuación que <see cref="CrearDevolucionAsync"/>: lo que se muestra es lo que se persiste.
    /// </summary>
    Task<IReadOnlyList<TheBuryProject.Services.Models.DevolucionPreviewProducto>> ObtenerPreviewDevolucionAsync(int ventaId);

    /// <summary>
    /// Etapa 2 (decisión 5): parte en dólares billete del reembolso de una devolución. Completada: la registrada en la caja en dólares; pendiente,
    /// en revisión o aprobada: la que se registraría hoy con la misma regla que <see cref="CompletarDevolucionAsync"/>. Null si no corresponde.
    /// </summary>
    Task<TheBuryProject.Services.Moneda.ReembolsoEnDolares?> ObtenerReembolsoEnDolaresAsync(Devolucion devolucion);

    // ============================================
    // DETALLES DE DEVOLUCIÓN
    // ============================================

    Task<List<DevolucionDetalle>> ObtenerDetallesDevolucionAsync(int devolucionId);
    Task<DevolucionDetalle> AgregarDetalleAsync(DevolucionDetalle detalle);
    Task<DevolucionDetalle> ActualizarEstadoProductoAsync(int detalleId, EstadoProductoDevuelto estado, AccionProducto accion);
    Task<bool> VerificarAccesoriosAsync(int detalleId, bool completos, string? faltantes);

    // ============================================
    // GARANTÍAS
    // ============================================

    Task<List<Garantia>> ObtenerTodasGarantiasAsync();
    Task<List<Garantia>> ObtenerGarantiasVigentesAsync();
    Task<List<Garantia>> ObtenerGarantiasPorClienteAsync(int clienteId);
    Task<Garantia?> ObtenerGarantiaAsync(int id);
    Task<Garantia?> ObtenerGarantiaPorNumeroAsync(string numeroGarantia);
    Task<Garantia> CrearGarantiaAsync(Garantia garantia);
    Task<Garantia> ActualizarGarantiaAsync(Garantia garantia);
    Task<bool> ValidarGarantiaVigenteAsync(int garantiaId);
    Task<List<Garantia>> ObtenerGarantiasProximasVencerAsync(int dias = 30);
    Task<string> GenerarNumeroGarantiaAsync();

    // ============================================
    // RMA (Return Merchandise Authorization)
    // ============================================

    Task<List<RMA>> ObtenerTodosRMAsAsync();
    Task<List<RMA>> ObtenerRMAsPorEstadoAsync(EstadoRMA estado);
    Task<List<RMA>> ObtenerRMAsPorProveedorAsync(int proveedorId);
    Task<RMA?> ObtenerRMAAsync(int id);
    Task<RMA?> ObtenerRMAPorNumeroAsync(string numeroRMA);
    Task<RMA> CrearRMAAsync(RMA rma, byte[] devolucionRowVersion);
    Task<RMA> ActualizarRMAAsync(RMA rma);
    Task<RMA> AprobarRMAProveedorAsync(int rmaId, string numeroRMAProveedor);
    Task<RMA> RegistrarEnvioRMAAsync(int rmaId, string numeroGuia);
    Task<RMA> RegistrarRecepcionProveedorAsync(int rmaId);
    Task<RMA> ResolverRMAAsync(int rmaId, TipoResolucionRMA tipoResolucion, decimal? montoReembolso, string detalleResolucion);
    Task<string> GenerarNumeroRMAAsync();

    // ============================================
    // NOTAS DE CRÉDITO
    // ============================================

    Task<List<NotaCredito>> ObtenerTodasNotasCreditoAsync();
    Task<List<NotaCredito>> ObtenerNotasCreditoPorClienteAsync(int clienteId);
    Task<List<NotaCredito>> ObtenerNotasCreditoVigentesAsync(int clienteId);
    Task<NotaCredito?> ObtenerNotaCreditoAsync(int id);
    Task<NotaCredito?> ObtenerNotaCreditoPorNumeroAsync(string numeroNotaCredito);
    Task<NotaCredito> CrearNotaCreditoAsync(NotaCredito notaCredito);
    Task<decimal> ObtenerCreditoDisponibleClienteAsync(int clienteId);
    Task<string> GenerarNumeroNotaCreditoAsync();

    // ============================================
    // REPORTES Y ESTADÍSTICAS
    // ============================================

    Task<List<Producto>> ObtenerProductosMasDevueltosAsync(int top = 10);
    Task<decimal> ObtenerTotalDevolucionesPeriodoAsync(DateTime desde, DateTime hasta);

    // ============================================
    // Filtrado y exportación
    // ============================================

    List<Devolucion> FiltrarDevoluciones(IEnumerable<Devolucion> devoluciones, string search, string? estado, string? resolucion);
    List<Garantia> FiltrarGarantias(IEnumerable<Garantia> garantias, string search, string? garantiaEstado, string? garantiaVentana);
    byte[] GenerarCsvDevoluciones(IEnumerable<Devolucion> devoluciones);
    byte[] GenerarCsvGarantias(IEnumerable<Garantia> garantias);

    // ============================================
    // Reglas de negocio
    // ============================================

    /// <summary>
    /// Determina la acción recomendada para un producto devuelto según su estado.
    /// </summary>
    AccionProducto DeterminarAccionRecomendada(EstadoProductoDevuelto estado);

    /// <summary>
    /// Indica si el tipo de pago permite registrar impacto en caja al devolver.
    /// </summary>
    bool PermiteImpactoCaja(TipoPago tipoPago);

    /// <summary>
    /// Construye el texto de observaciones internas para una devolución.
    /// </summary>
    string ConstruirObservacionesInternas(TipoResolucionDevolucion tipoResolucion, bool registrarEgresoCaja, TipoPago tipoPagoOriginal);
}