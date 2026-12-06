using TheBuryProject.Models.Enums;

namespace TheBuryProject.ViewModels;

/// <summary>
/// Fase 4.9 (circuito de permisos): pantalla de confirmación de solo lectura (<c>Venta/Confirmacion</c>). Quien confirma (cajero, con
/// <c>ventas.confirm</c> y turno propio) ve la venta y el crédito tal como quedaron, sin poder modificarlos, y elige solo cómo cobra y si factura.
/// </summary>
public sealed class VentaConfirmacionViewModel
{
    public required VentaViewModel Venta { get; init; }

    /// <summary>Huella de la venta mostrada (<c>VentaHuellaCondiciones</c>); vuelve con el envío y se verifica dentro de la transacción.</summary>
    public required string Huella { get; init; }

    public Guid ClaveConfirmacion { get; init; } = Guid.NewGuid();

    public bool PuedeFacturar { get; init; }

    public bool EsEfectivo => Venta.TipoPago == TipoPago.Efectivo;

    public bool EsCredito => Venta.TipoPago == TipoPago.CreditoPersonal;

    public CreditoConfirmacionResumen? Credito { get; init; }

    /// <summary>Motivos por los que todavía no se puede confirmar (se muestran; el servidor los vuelve a exigir al confirmar).</summary>
    public IReadOnlyList<string> Bloqueos { get; init; } = [];

    public bool PuedeConfirmar => Bloqueos.Count == 0;
}

/// <summary>Condiciones del crédito configurado, solo lectura, con quién configuró y autorizó.</summary>
public sealed record CreditoConfirmacionResumen(
    string Numero,
    ModalidadCredito Modalidad,
    EstadoCredito Estado,
    int CantidadCuotas,
    decimal TasaPorcentaje,
    decimal MontoFinanciadoPesos,
    decimal GastosPesos,
    decimal? MontoFinanciadoUsd,
    decimal? InteresUsd,
    decimal? GastosUsd,
    decimal? TotalUsd,
    decimal? AnticipoUsd,
    decimal? AnticipoBilleteUsd,
    decimal? TipoCambioOrigen,
    DateTime? FechaPrimeraCuota,
    string? ConfiguradoPor,
    string? AutorizadoPor,
    DateTime? AutorizadoUtc,
    string? AceptacionClientePor,
    bool ContratoGenerado)
{
    public bool EnDolares => Modalidad == ModalidadCredito.Dolares;
}
