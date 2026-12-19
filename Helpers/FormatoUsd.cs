using System.Globalization;

namespace TheBuryProject.Helpers
{
    /// <summary>
    /// Presentación de las referencias en dólares (es-AR): centavos desde US$ 1 y hasta 4 decimales por debajo, para no
    /// mostrar US$ 0,00 donde hay un importe.
    /// </summary>
    public static class FormatoUsd
    {
        private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-AR");

        public static string Texto(decimal valor) =>
        "US$ " + valor.ToString(Math.Abs(valor) >= 1m ? "#,##0.00" : "0.00##", Cultura);

        public static string TextoOGuion(decimal? valor) => valor is { } v ? Texto(v) : "—";

        /// <summary>L4: equivalente informativo de un importe en pesos («≈ US$ 1,41») con la cotización de los equivalentes (D-5).</summary>
        public static string Equivalente(decimal pesos, TheBuryProject.Services.Moneda.CotizacionEquivalentes cotizacion) =>
            "≈ " + Texto(cotizacion.EquivalenteUsd(pesos));
    }
}
