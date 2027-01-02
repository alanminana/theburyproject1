namespace TheBuryProject.Helpers
{
    /// <summary>
    /// El CUIT y la dirección de un proveedor en un papel que se imprime: la orden de compra (OC-19), el estado de cuenta y la orden de
    /// pago (tanda 7 de Proveedores). Los muestra como la ficha del proveedor.
    /// </summary>
    public static class ProveedorParaImprimir
    {
        /// <summary>El CUIT, o «pendiente» si es el provisional de la importación; null si no tiene.</summary>
        public static string? Cuit(string? cuit) =>
            string.IsNullOrWhiteSpace(cuit) ? null : ValoresProvisionales.CuitParaMostrar(cuit);

        /// <summary>Dirección, ciudad, provincia y código postal en un renglón, sin los que faltan; null si no hay ninguno.</summary>
        public static string? Direccion(string? direccion, string? ciudad, string? provincia, string? codigoPostal)
        {
            var renglon = string.Join(", ", new[] { direccion, ciudad, provincia, codigoPostal }
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p!.Trim()));
            return renglon.Length == 0 ? null : renglon;
        }
    }
}
