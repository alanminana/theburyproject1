using System.Globalization;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Helpers.Ayuda
{
    public sealed record SimulacionConversion(string Pesos, string Cotizacion, string Usd, string PesosDeNuevo, bool SeReconstruye);

    public sealed record SimulacionVariacion(string Anterior, string Nueva, string Variacion, string Maxima, bool Retenida);

    /// <summary>
    /// Simuladores de la ayuda de Moneda: llaman a las mismas reglas que el ERP (<see cref="ConversionPrecios"/> y
    /// <see cref="DolarReglas.VariacionPorcentaje"/>) con datos que escribe el usuario. No leen ni guardan nada.
    /// </summary>
    public static class AyudaMonedaSimulador
    {
        private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-AR");

        public static string Pesos(decimal valor) => "$ " + valor.ToString("#,##0.00", Cultura);

        public static SimulacionConversion Conversion(decimal pesos, decimal cotizacion)
        {
            var usd = ConversionPrecios.AUsd(pesos, cotizacion);
            var pesosDeNuevo = ConversionPrecios.APesos(usd, cotizacion);
            return new SimulacionConversion(Pesos(pesos), Pesos(cotizacion), FormatoUsd.Texto(usd), Pesos(pesosDeNuevo), pesosDeNuevo == pesos);
        }

        /// <summary>La misma comparación que <c>DolarCotizacionService</c>: se retiene si la variación supera la máxima.</summary>
        public static SimulacionVariacion Variacion(decimal anterior, decimal nueva, decimal maximaPorcentaje)
        {
            var variacion = DolarReglas.VariacionPorcentaje(anterior, nueva);
            return new SimulacionVariacion(Pesos(anterior), Pesos(nueva), variacion.ToString("0.##", Cultura) + " %",
                maximaPorcentaje.ToString("0.##", Cultura) + " %", variacion > maximaPorcentaje);
        }
    }
}
