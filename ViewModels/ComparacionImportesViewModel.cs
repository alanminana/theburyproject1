namespace TheBuryProject.ViewModels;

/// <summary>
/// Importes que se tenían (los guardados de una venta pendiente, D-06, o los mostrados mientras se prepara) frente a
/// los que quedarían al guardar ahora. <c>TotalAnterior</c> es null cuando la venta todavía no se guardó nunca.
/// </summary>
public sealed record ComparacionImportesViewModel(
    string Huella,
    decimal? TotalAnterior,
    decimal TotalNuevo,
    IReadOnlyList<CambioImporteViewModel> Cambios)
{
    public decimal? Diferencia => TotalNuevo - TotalAnterior;
}

/// <summary>Un precio unitario del catálogo (producto, armado o envío) distinto del guardado.</summary>
public sealed record CambioImporteViewModel(string Concepto, string Detalle, decimal Anterior, decimal Nuevo)
{
    public decimal Diferencia => Nuevo - Anterior;
}
