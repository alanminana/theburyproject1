namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// Única definición de la matemática de dolarización: USD con 8 decimales, pesos al centavo. Los pesos se calculan
    /// SIEMPRE desde la referencia en USD, nunca desde otro importe en pesos ya convertido: no hay acumulación.
    /// </summary>
    public static class ConversionPrecios
    {
        public const int DecimalesUsd = 8;
        public const int DecimalesPesos = 2;

        public static decimal AUsd(decimal pesos, decimal compra)
        {
            Exigir(compra);
            return decimal.Round(pesos / compra, DecimalesUsd, MidpointRounding.AwayFromZero);
        }

        public static decimal APesos(decimal usd, decimal compra)
        {
            Exigir(compra);
            return decimal.Round(usd * compra, DecimalesPesos, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// true si el importe vuelve idéntico después de pasarlo a USD con esa cotización. Con cotizaciones muy altas
        /// los 8 decimales no alcanzan para conservar el centavo: en ese caso no se puede activar.
        /// </summary>
        public static bool SeReconstruye(decimal pesos, decimal compra) => APesos(AUsd(pesos, compra), compra) == pesos;

        private static void Exigir(decimal compra)
        {
            if (compra <= 0m)
                throw new ArgumentOutOfRangeException(nameof(compra), "La cotización debe ser mayor que cero.");
        }
    }
}
