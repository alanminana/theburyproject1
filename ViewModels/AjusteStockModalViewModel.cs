namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// Datos para renderizar el diálogo «Ajustar stock» (_AjusteStockModal.cshtml), reusado en la lista de productos y la
    /// pestaña Movimientos de Inventario, en MovimientoStock/Index_tw, MovimientoStock/Kardex_tw y Producto/FichaInventario.
    /// </summary>
    public class AjusteStockModalViewModel
    {
        public required AjusteStockViewModel Ajuste { get; set; }

        /// <summary>
        /// true cuando el producto ya está determinado por la pantalla que abre el diálogo (Kardex, ficha de inventario):
        /// se muestra fijo. false en las listas: el producto se busca por nombre o código, o lo fija el script al abrir.
        /// </summary>
        public bool ProductoBloqueado { get; set; }
    }
}
