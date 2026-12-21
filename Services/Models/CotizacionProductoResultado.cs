namespace TheBuryProject.Services.Models;

public sealed class CotizacionProductoResultado
{
    public int ProductoId { get; init; }
    public string Codigo { get; init; } = string.Empty;
    public string Nombre { get; init; } = string.Empty;
    public int Cantidad { get; init; }
    public decimal PrecioUnitario { get; init; }
    /// <summary>Fase 4.9: en un presupuesto en USD, precio contractual en US$ (publicado o equivalente del precio en pesos).</summary>
    public decimal? PrecioUnitarioUsd { get; init; }
    public decimal Subtotal { get; init; }
    /// <summary>En un presupuesto en USD, el subtotal de la línea en US$ a la misma cotización (solo para mostrar).</summary>
    public decimal? SubtotalUsd { get; init; }
    public TheBuryProject.Models.Enums.TipoServicioVenta? TipoArmado { get; init; }
    public bool EntregaCajaCerrada { get; init; }
    public decimal ArmadoPrecioUnitario { get; init; }
    public decimal ArmadoSubtotal { get; init; }
    public int? ProductoUnidadId { get; init; }
    public string? ProductoUnidadEtiqueta { get; init; }
    public bool TieneRestricciones { get; init; }
    public List<string> Advertencias { get; init; } = new();
}
