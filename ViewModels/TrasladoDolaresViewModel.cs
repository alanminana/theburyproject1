using System.ComponentModel.DataAnnotations;

namespace TheBuryProject.ViewModels;

/// <summary>Fase 4.8: enviar dólares billete del turno abierto a otra caja (quedan en tránsito hasta que la caja destino los recibe).</summary>
public class TrasladoDolaresViewModel
{
    [Required]
    public int AperturaOrigenId { get; set; }

    [Required(ErrorMessage = "Elegí la caja destino")]
    [Range(1, int.MaxValue, ErrorMessage = "Elegí la caja destino")]
    [Display(Name = "Caja destino")]
    public int CajaDestinoId { get; set; }

    [Required(ErrorMessage = "Ingresá los dólares a trasladar")]
    [Range(typeof(decimal), "0.01", "1000000", ParseLimitsInInvariantCulture = true, ErrorMessage = "El importe debe estar entre US$ 0,01 y US$ 1.000.000")]
    [Display(Name = "Dólares a trasladar (US$)")]
    [TheBuryProject.Validation.MontoSinAmbiguedad]
    public decimal? MontoUsd { get; set; }

    [Required(ErrorMessage = "Indicá el motivo del traslado")]
    [StringLength(300, MinimumLength = 5, ErrorMessage = "El motivo debe tener entre 5 y 300 caracteres")]
    [Display(Name = "Motivo")]
    public string Motivo { get; set; } = string.Empty;

    public Guid IdempotencyKey { get; set; }

    // Solo lectura
    public string? CajaNombre { get; set; }
    public decimal SaldoUsd { get; set; }
    public IReadOnlyList<(int Id, string Nombre)> CajasDestino { get; set; } = Array.Empty<(int, string)>();
}
