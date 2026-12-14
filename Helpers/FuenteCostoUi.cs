namespace TheBuryProject.Helpers;

/// <summary>
/// Nombre visible del origen del costo de un movimiento de stock. El valor guardado no cambia (los filtros y otros procesos
/// lo usan); solo su presentación.
/// </summary>
public static class FuenteCostoUi
{
    public static readonly string[] Todas =
    [
        "VentaDetalleSnapshot", "CostoParcialRegistrado", "SinCostoRegistrado", "OrdenCompraDetalle",
        "ProductoActual", "AjusteManual", "Legacy", "NoInformado"
    ];

    public static string Legible(string? fuente) => fuente switch
    {
        "VentaDetalleSnapshot" => "Venta",
        "SinCostoRegistrado" => "Sin costo registrado",
        "CostoParcialRegistrado" => "Costo parcial",
        "OrdenCompraDetalle" => "Orden de compra",
        "ProductoActual" => "Costo actual",
        "AjusteManual" => "Ajuste manual",
        "Legacy" => "Histórico migrado",
        _ => "Sin informar"
    };
}
