using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Models;

/// <summary>
/// Intención de cobro individual recibida por la capa de servicio. Los importes derivados,
/// la fecha, la distribución y las identidades se resuelven exclusivamente en el servidor.
/// </summary>
public sealed record PagoCuotaIndividualComando(
    int CuotaId,
    decimal MontoIngresado,
    string MedioPago,
    string? Comprobante,
    string? Observaciones,
    byte[] CuotaRowVersionEsperada,
    Guid? OperacionExternaId = null,
    string? MotivoCotizacionVencida = null,
    int? TipoCambioAceptadoId = null,
    decimal? DolaresBilleteUsd = null);

/// <summary>Lectura autoritativa necesaria para renderizar el pago de una cuota.</summary>
public sealed record PagoCuotaContextoResultado(
    int CuotaId,
    int CreditoId,
    int NumeroCuota,
    string NumeroCredito,
    string ClienteNombre,
    DateOnly FechaVencimiento,
    DateOnly FechaComercial,
    EstadoCuota Estado,
    int DiasAtraso,
    decimal CapitalPendiente,
    decimal? PunitorioCalculadoInformativo,
    EstadoCalculoPunitorioDetalle EstadoCalculoPunitorio,
    string? MotivoNoCalculoPunitorio,
    decimal? PunitorioAplicadoPendiente,
    decimal? TotalCobrableActual,
    bool HistorialCompleto,
    string? MotivoHistorialIncompleto,
    string CuotaRowVersionBase64)
{
    /// <summary>Fase 4: datos de la cuota en dólares (null en pesos fijos).</summary>
    public PagoCuotaDolaresInfo? Dolares { get; init; }
}

/// <summary>
/// Fase 4.3: lo que una cuota de un crédito en dólares agrega a las lecturas y resultados de cobro. Todos los importes en USD son la deuda; los pesos son
/// lo que se cobra HOY a <see cref="TipoCambio"/> (dólar oficial comprador) o lo que se cobró.
/// </summary>
/// <param name="TipoCambio">Cotización con la que se calcula o se cobró (la de origen si todavía no hay ninguna).</param>
/// <param name="TipoCambioId">Id de la cotización usada; null si no hay.</param>
/// <param name="EstadoCotizacion">Vigente: cobra sin más. Desactualizada: solo con autorización expresa de un SuperAdmin. SinCotizacion: no se cobra.</param>
/// <param name="SaldoUsd">Saldo de la cuota ANTES de este cobro.</param>
/// <param name="PesosParaCancelarSaldo">Pesos que cancelan todo el saldo a esta cotización (redondeo acumulado de la corrida).</param>
/// <param name="UsdAcreditados">Dólares que cancela (o canceló) el importe ingresado.</param>
/// <param name="PesosAplicados">Pesos que efectivamente se cobran (nunca más que los entregados).</param>
/// <param name="PesosNoAplicados">Entregados que no se cobran (menos de US$ 0,01).</param>
/// <param name="SaldoUsdRestante">Saldo después del cobro.</param>
public sealed record PagoCuotaDolaresInfo(
    decimal TipoCambio,
    int? TipoCambioId,
    DateTime? FechaCotizacionUtc,
    EstadoCotizacionDolar EstadoCotizacion,
    decimal TipoCambioOrigen,
    decimal MontoTotalUsd,
    decimal SaldoUsd,
    decimal PesosParaCancelarSaldo,
    decimal UsdAcreditados = 0m,
    decimal PesosAplicados = 0m,
    decimal PesosNoAplicados = 0m,
    bool CancelaSaldo = false,
    decimal SaldoUsdRestante = 0m,
    bool UsoCotizacionVencida = false)
{
    /// <summary>
    /// Verdadero cuando el resultado es el de un cobro YA registrado que se devuelve por idempotencia (reintento de la misma operación): todos los datos son los
    /// del cobro original, nunca los de hoy.
    /// </summary>
    public bool EsReintento { get; init; }

    // ---- Fase 4.7: desglose del cobro en dólares (informado antes de confirmar y devuelto después) ----
    /// <summary>Punitorio en US$ aplicado y pendiente de la cuota (se cancela antes que la cuota, C-04).</summary>
    public decimal PunitorioPendienteUsd { get; init; }
    /// <summary>Punitorio calculado hoy por el motor (informativo, US$): se cobra solo una vez aplicado.</summary>
    public decimal? PunitorioCalculadoUsd { get; init; }
    /// <summary>Gastos administrativos financiados incluidos en la cuota (US$).</summary>
    public decimal MontoGastosUsd { get; init; }
    public decimal UsdAPunitorio { get; init; }
    public decimal UsdACuota { get; init; }
    public decimal PesosAPunitorio { get; init; }
    public decimal PesosACuota { get; init; }
    public decimal PorcentajeAjusteMedioPago { get; init; }
    /// <summary>Recargo (+) o descuento (−) del medio de pago, sobre el equivalente en pesos de lo cancelado.</summary>
    public decimal AjusteMedioPago { get; init; }
    /// <summary>Pesos que entran a caja: deuda + ajuste.</summary>
    public decimal TotalACobrar { get; init; }
    /// <summary>Lo que valía la parte de cuota a la cotización de origen.</summary>
    public decimal CuotaAOrigen { get; init; }
    /// <summary>Diferencia de cambio de la parte de cuota (C-13 B, dato registrado sin tratamiento fiscal).</summary>
    public decimal DiferenciaCambio { get; init; }

    /// <summary>Solo en un reintento: el saldo en US$ de la cuota AL MOMENTO del reintento (puede haber cobros posteriores), aparte del que dejó el cobro original.</summary>
    public decimal? SaldoActualUsd { get; init; }

    /// <summary>Lo que costaba ese saldo a la cotización de origen: dato informativo (insumo de C-13), no define ningún tratamiento contable.</summary>
    public decimal SaldoEquivalenteAlOrigen => TheBuryProject.Services.Moneda.CreditoDolaresCalculador.ImporteEnPesos(SaldoUsd, TipoCambioOrigen);
}

/// <summary>
/// Preview read-only calculada por el mismo distribuidor y la misma política de recargo que la
/// confirmación. No crea ledger ni movimiento de caja.
/// </summary>
public sealed record PagoCuotaPreviewResultado(
    int CuotaId,
    decimal ImporteIngresado,
    decimal AplicadoPunitorio,
    decimal AplicadoCapital,
    decimal Excedente,
    decimal RecargoMedioPago,
    decimal TotalCaja,
    decimal PunitorioRestante,
    decimal CapitalRestante,
    EstadoCuota EstadoEstimado,
    DateOnly FechaComercial,
    string CuotaRowVersionBase64,
    decimal PorcentajeRecargoMedioPago = 0m)
{
    public PagoCuotaDolaresInfo? Dolares { get; init; }
}

/// <summary>Resultado persistido real del cobro individual.</summary>
public sealed record PagoCuotaResultado(
    int CuotaId,
    int CreditoId,
    int NumeroCuota,
    decimal ImporteRecibido,
    decimal AplicadoPunitorio,
    decimal AplicadoCapital,
    decimal RecargoMedioPago,
    decimal TotalCaja,
    decimal PunitorioRestante,
    decimal CapitalRestante,
    EstadoCuota EstadoFinal,
    DateOnly FechaComercial,
    int MovimientoCajaId,
    int PagoCuotaId,
    string MedioPago,
    string CuotaRowVersionBase64,
    decimal PorcentajeRecargoMedioPago = 0m)
{
    public PagoCuotaDolaresInfo? Dolares { get; init; }
}

/// <summary>
/// PUN-ML9-E: intención de adelanto recibida por la capa de servicio. A diferencia del pago
/// individual no lleva <c>CuotaId</c> ni importe: el servidor siempre resuelve la última cuota
/// pendiente del plan y cancela su saldo completo (capital + punitorio aplicado pendiente).
/// </summary>
public sealed record AdelantoCuotaComando(
    int CreditoId,
    string MedioPago,
    string? Comprobante,
    string? Observaciones,
    byte[] CuotaRowVersionEsperada,
    Guid? OperacionExternaId = null,
    string? MotivoCotizacionVencida = null,
    int? TipoCambioAceptadoId = null);

/// <summary>
/// PUN-ML9-E: composición autoritativa de una cuota dentro de un preview o confirmación de pago
/// múltiple. Reusa la misma prioridad punitorio→capital que el pago individual y el adelanto.
/// </summary>
public sealed record PagoMultiplePreviewCuotaResultado(
    int CuotaId,
    int CreditoId,
    string CreditoNumero,
    int NumeroCuota,
    decimal CapitalPendiente,
    decimal PunitorioAplicadoPendiente,
    decimal Total,
    decimal RecargoMedioPago,
    decimal TotalCaja,
    string CuotaRowVersionBase64);

/// <summary>Preview read-only del pago múltiple: composición por cuota + agregados.</summary>
public sealed record PagoMultiplePreviewResultado(
    int ClienteId,
    IReadOnlyList<PagoMultiplePreviewCuotaResultado> Cuotas,
    decimal CapitalTotal,
    decimal PunitorioTotal,
    decimal RecargoTotal,
    decimal TotalCaja,
    DateOnly FechaComercial,
    decimal PorcentajeRecargoMedioPago = 0m);
