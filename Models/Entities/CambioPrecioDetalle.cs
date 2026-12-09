using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Base;

namespace TheBuryProject.Models.Entities;

/// <summary>
/// Detalle por producto de un evento de cambio directo de precio.
/// </summary>
public class CambioPrecioDetalle : AuditableEntity
{
    [Required]
    public int EventoId { get; set; }

    [Required]
    public int ProductoId { get; set; }

    [Required]
    public decimal PrecioAnterior { get; set; }

    [Required]
    public decimal PrecioNuevo { get; set; }

    // Referencias en USD (modo dolarizado). Anterior/Nuevo son el precio que cambió (el de la lista o el base).
    public decimal? PrecioAnteriorUsd { get; set; }
    public decimal? PrecioNuevoUsd { get; set; }

    /// <summary>Precio base del producto antes del cambio (difiere del anterior cuando se aplicó sobre una lista).</summary>
    public decimal? PrecioBaseAnteriorUsd { get; set; }

    /// <summary>Precio de lista que el cambio reemplazó; null si el producto no tenía precio en esa lista.</summary>
    public decimal? ListaPrecioAnteriorUsd { get; set; }
    public decimal? ListaCostoAnteriorUsd { get; set; }

    public virtual CambioPrecioEvento Evento { get; set; } = null!;
    public virtual Producto Producto { get; set; } = null!;
}
