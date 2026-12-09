namespace TheBuryProject.Services.Models;

/// <summary>
/// Fase 4.3: comprobante INFORMATIVO de laboratorio de un cobro en dólares, con ambos importes. No es un recibo legal ni fiscal: los textos
/// (C-12) y el tratamiento contable de la diferencia de cambio (C-13) están pendientes de aprobación.
/// </summary>
public sealed record ReciboInformativoDolares(
    int PagoCuotaId,
    int CuotaId,
    int CreditoId,
    string NumeroCredito,
    string ClienteNombre,
    int NumeroCuota,
    DateOnly FechaComercial,
    string MedioPago,
    decimal PesosCobrados,
    decimal UsdCancelados,
    decimal TipoCambioCobro,
    decimal TipoCambioOrigen,
    decimal SaldoUsdRestanteCuota,
    int? MovimientoCajaId,
    string? CotizacionVencidaAutorizadaPor,
    string? CotizacionVencidaMotivo)
{
    // ---- Fase 4.7: desglose registrado en el cobro (cobros anteriores a 4.7: solo parte de cuota, sin ajuste) ----
    public decimal UsdACuota { get; init; }
    public decimal UsdAPunitorio { get; init; }
    public decimal PesosACuota { get; init; }
    public decimal PesosAPunitorio { get; init; }
    public decimal PorcentajeAjusteMedioPago { get; init; }
    public decimal AjusteMedioPago { get; init; }
    public decimal TotalCobrado { get; init; }
    public decimal? CuotaAOrigenRegistrado { get; init; }
    public decimal? DiferenciaCambioRegistrada { get; init; }

    /// <summary>Lo que valía la parte de cuota a la cotización de origen: dato registrado (C-13 B), sin tratamiento contable asignado.</summary>
    public decimal PesosAlOrigen => CuotaAOrigenRegistrado ?? TheBuryProject.Services.Moneda.CreditoDolaresCalculador.ImporteEnPesos(UsdACuota, TipoCambioOrigen);
    public decimal DiferenciaRespectoDelOrigen => DiferenciaCambioRegistrada ?? PesosACuota - PesosAlOrigen;
}
