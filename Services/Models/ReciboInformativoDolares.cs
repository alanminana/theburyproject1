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
    /// <summary>Lo que costaban esos dólares a la cotización de origen: dato informativo (insumo de C-13), sin tratamiento contable asignado.</summary>
    public decimal PesosAlOrigen => TheBuryProject.Services.Moneda.CreditoDolaresCalculador.ImporteEnPesos(UsdCancelados, TipoCambioOrigen);
    public decimal DiferenciaRespectoDelOrigen => PesosCobrados - PesosAlOrigen;
}
