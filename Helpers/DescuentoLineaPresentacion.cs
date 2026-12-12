namespace TheBuryProject.Helpers
{
    /// <summary>
    /// Cómo se muestra el descuento de una línea de venta ya persistida. No calcula precios: el importe descontado es
    /// <c>PrecioUnitario × Cantidad − Subtotal</c> (lo que efectivamente se descontó) y el porcentaje solo se informa si
    /// reproduce exactamente ese Subtotal. Las filas legacy con importe fijo (y las ambiguas) muestran solo el importe.
    /// </summary>
    public static class DescuentoLineaPresentacion
    {
        public readonly record struct Resultado(decimal? Porcentaje, decimal Importe)
        {
            public override string ToString() => Porcentaje is { } pct
                ? $"{pct:0.##} % (-{Importe:C2})"
                : $"-{Importe:C2}";
        }

        /// <summary>Null si la línea no tiene descuento o si el modelo no permite determinar el importe.</summary>
        public static Resultado? Resolver(decimal precioUnitario, int cantidad, decimal descuento, decimal subtotal)
        {
            if (descuento <= 0m) return null;

            var bruto = precioUnitario * cantidad;
            var importe = bruto - subtotal;
            if (subtotal < 0m || importe <= 0m) return null;

            var porcentual = descuento <= 100m
                && subtotal != 0m
                && subtotal == Math.Round(bruto - bruto * descuento / 100m, 2, MidpointRounding.AwayFromZero)
                && subtotal != Math.Max(0m, bruto - descuento);

            return new Resultado(porcentual ? descuento : null, importe);
        }
    }
}
