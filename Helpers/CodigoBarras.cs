namespace TheBuryProject.Helpers
{
    /// <summary>
    /// Código de barras de un producto (EAN-13, UPC-A o EAN-8). El ERP no tiene un campo propio: se guarda como la
    /// característica <see cref="NombreCaracteristica"/> del producto.
    /// </summary>
    public static class CodigoBarras
    {
        public const string NombreCaracteristica = "Código de barras";

        public static bool EsNombreCaracteristica(string? nombre) =>
            string.Equals(nombre?.Trim(), NombreCaracteristica, StringComparison.OrdinalIgnoreCase);

        /// <summary>Solo dígitos, largo 8, 12 o 13 y dígito verificador correcto (módulo 10, pesos 3 y 1).</summary>
        public static bool EsValido(string? codigo)
        {
            var c = codigo?.Trim();
            if (string.IsNullOrEmpty(c) || c.Length is not (8 or 12 or 13) || !c.All(char.IsAsciiDigit))
                return false;

            var suma = 0;
            for (var i = 0; i < c.Length - 1; i++)
            {
                var digito = c[c.Length - 2 - i] - '0';
                suma += i % 2 == 0 ? digito * 3 : digito;
            }
            return (10 - suma % 10) % 10 == c[^1] - '0';
        }
    }
}
