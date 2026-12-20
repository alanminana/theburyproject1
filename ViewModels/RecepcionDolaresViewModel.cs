using System.ComponentModel.DataAnnotations;

namespace TheBuryProject.ViewModels;

/// <summary>
/// Fase 4.8, lote 3: recibir DÓLARES BILLETE por una venta en efectivo o el cobro en efectivo de una cuota. La operación sigue en su
/// moneda comercial; la caja registra un cambio: entran dólares y sale su equivalente en pesos (con el vuelto, si lo hay).
/// </summary>
public class RecepcionDolaresViewModel
{
    [Required]
    public int AperturaCajaId { get; set; }

    public int? VentaId { get; set; }
    public int? PagoCuotaId { get; set; }

    /// <summary>Cotización que vio el cajero: si cambió al confirmar, se rechaza y se vuelve a mostrar.</summary>
    [Required]
    public int CotizacionAceptadaId { get; set; }

    [Required(ErrorMessage = "Ingresá los dólares recibidos")]
    [Range(typeof(decimal), "0.01", "1000000", ParseLimitsInInvariantCulture = true, ErrorMessage = "El importe debe estar entre US$ 0,01 y US$ 1.000.000")]
    [Display(Name = "Dólares recibidos (US$)")]
    [TheBuryProject.Validation.MontoSinAmbiguedad]
    public decimal? MontoUsd { get; set; }

    public Guid IdempotencyKey { get; set; }

    // Solo lectura
    public string? CajaNombre { get; set; }
    public string Operacion { get; set; } = string.Empty;
    public decimal TotalPesos { get; set; }
    public decimal RecibidoPesos { get; set; }
    public decimal PendientePesos { get; set; }
    public decimal TipoCambio { get; set; }
    public string OrigenCotizacion { get; set; } = string.Empty;
    /// <summary>D48-02: el vuelto en pesos debe ser menor al equivalente de este importe en dólares (configurable, hasta US$ 100).</summary>
    public decimal VueltoMaximoUsd { get; set; }

    /// <summary>D48-04: declaración abierta del cobro en dólares (bloquea el cierre de la caja), si la hay.</summary>
    public int? DeclaracionId { get; set; }
    public string? DeclaradoPor { get; set; }
    public decimal SaldoUsd { get; set; }

    /// <summary>Fase 4.9: venta pactada en USD; los dólares se recibieron (o no) al confirmarla y la pantalla no ofrece recibirlos después.</summary>
    public bool VentaPactadaEnDolares { get; set; }

    /// <summary>Dólares que cubren exactamente lo pendiente (redondeado hacia arriba a centavos).</summary>
    public decimal SugeridoUsd => TipoCambio <= 0m ? 0m : Math.Ceiling(PendientePesos / TipoCambio * 100m) / 100m;
}
