namespace TheBuryProject.Services.Models;

public sealed class ProductoPrecioVentaResultado
{
    public int ProductoId { get; init; }
    public decimal PrecioVenta { get; init; }
    public FuentePrecioVigente FuentePrecio { get; init; }
    public int? ListaId { get; init; }
    public string Codigo { get; init; } = string.Empty;
    public string Nombre { get; init; } = string.Empty;
    public decimal StockActual { get; init; }
    public bool RequiereNumeroSerie { get; init; }
    public int UnidadesEnStock { get; init; }
    public decimal StockNoTrazado { get; init; }
    /// <summary>Fase 4.9: precio publicado en USD (lista vigente o producto), null si no tiene. Solo cuenta con el catálogo dolarizado.</summary>
    public decimal? PrecioUsdPublicado { get; init; }
}
