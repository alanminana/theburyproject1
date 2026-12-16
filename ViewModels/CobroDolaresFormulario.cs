using TheBuryProject.Services.Moneda;

namespace TheBuryProject.ViewModels;

/// <summary>
/// Fase 4.8: «Moneda de cobro» elegida antes de confirmar una venta en efectivo (pesos o dólares billete). Con dólares, la recepción va en la misma
/// transacción que la confirmación. La cotización y la clave se fijan al mostrar el formulario.
/// </summary>
public sealed class CobroDolaresFormulario
{
    public const string Prefijo = "CobroDolares";
    public const string Pesos = "ARS";
    public const string Dolares = "USD";

    /// <summary>Etapa 2 (decisión 4): pago mixto, una parte en dólares billete y el resto en pesos en efectivo.</summary>
    public const string PesosYDolares = "MIX";

    public string? Moneda { get; set; }

    [TheBuryProject.Validation.MontoSinAmbiguedad]
    public decimal? MontoUsd { get; set; }

    /// <summary>Cotización que vio el cajero: si cambió al confirmar, se rechaza y no se confirma nada.</summary>
    public int? CotizacionId { get; set; }

    /// <summary>Clave de la recepción (idempotencia), generada al mostrar el formulario.</summary>
    public Guid? Clave { get; set; }

    /// <summary>Recibe dólares billete: todo en dólares o una parte con el resto en pesos.</summary>
    public bool EligioDolares => EligioMixto || string.Equals(Moneda, Dolares, StringComparison.OrdinalIgnoreCase);

    public bool EligioMixto => string.Equals(Moneda, PesosYDolares, StringComparison.OrdinalIgnoreCase);

    /// <summary>Null si se cobra en pesos. Lanza InvalidOperationException si eligió dólares y faltan datos.</summary>
    public CobroDolaresConfirmacion? ACobro()
    {
        if (Moneda is not null && !EligioDolares && !string.Equals(Moneda, Pesos, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("La moneda de cobro no es válida.");
        if (!EligioDolares)
            return null;
        if (MontoUsd is not { } usd || usd <= 0m)
            throw new InvalidOperationException("Ingresá los dólares billete que entrega el cliente.");
        if (CotizacionId is not { } cotizacion || cotizacion <= 0)
            throw new InvalidOperationException("Falta la cotización del dólar: recargá la pantalla y volvé a confirmar.");
        if (Clave is not { } clave || clave == Guid.Empty)
            throw new InvalidOperationException("La clave de la operación no es válida: recargá la pantalla y volvé a confirmar.");
        return new CobroDolaresConfirmacion(usd, cotizacion, clave, RestoEnPesos: EligioMixto);
    }
}
