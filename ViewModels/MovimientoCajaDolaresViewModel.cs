using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.ViewModels;

/// <summary>Fase 4.8: formulario de un movimiento manual de dólares billete.</summary>
public class MovimientoCajaDolaresViewModel
{
    [Required]
    public int AperturaCajaId { get; set; }

    [Required(ErrorMessage = "Elegí si entra o sale dinero")]
    public TipoMovimientoCaja Tipo { get; set; } = TipoMovimientoCaja.Ingreso;

    [Required(ErrorMessage = "Elegí el concepto")]
    public ConceptoMovimientoCaja Concepto { get; set; } = ConceptoMovimientoCaja.DepositoEfectivo;

    [Required(ErrorMessage = "Ingresá el importe en dólares")]
    [Range(typeof(decimal), "0.01", "1000000", ParseLimitsInInvariantCulture = true, ErrorMessage = "El importe debe estar entre US$ 0,01 y US$ 1.000.000")]
    [Display(Name = "Importe (US$)")]
    [TheBuryProject.Validation.MontoSinAmbiguedad]
    public decimal MontoUsd { get; set; }

    [Required(ErrorMessage = "La descripción es obligatoria")]
    [StringLength(500)]
    public string Descripcion { get; set; } = string.Empty;

    [StringLength(100)]
    public string? Referencia { get; set; }

    [StringLength(500)]
    public string? Observaciones { get; set; }

    public Guid IdempotencyKey { get; set; }

    // Solo lectura
    public string? CajaNombre { get; set; }
    public decimal SaldoUsd { get; set; }
}
