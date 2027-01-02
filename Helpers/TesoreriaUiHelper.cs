using System.Globalization;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Helpers
{
    /// <summary>
    /// «Pagos hechos» (Tesoreria/Index, tanda 7 de Proveedores): cómo se nombra el período y el tipo de una cuenta de pago. Solo textos.
    /// </summary>
    public static class TesoreriaUiHelper
    {
        private static readonly CultureInfo Ar = CultureInfo.GetCultureInfo("es-AR");

        /// <summary>
        /// El período en una frase que sigue a «Salió» o «No hubo pagos ni adelantos»: «en diciembre» (un mes entero, o el mes de hoy
        /// hasta hoy), «en diciembre de 2025» (de otro año), «el 15/12/2026» (un día) o «del 01/12/2026 al 15/12/2026».
        /// </summary>
        public static string Periodo(DateTime desde, DateTime hasta, DateTime hoy)
        {
            var d = desde.Date;
            var h = hasta.Date;
            var inicioMes = new DateTime(d.Year, d.Month, 1);
            var finMes = inicioMes.AddMonths(1).AddDays(-1);
            var mesDeHoy = d.Year == hoy.Year && d.Month == hoy.Month;
            if (d == inicioMes && (h == finMes || (mesDeHoy && h == hoy.Date)))
            {
                var mes = Ar.DateTimeFormat.GetMonthName(d.Month);
                return d.Year == hoy.Year ? $"en {mes}" : $"en {mes} de {d.Year}";
            }
            if (d == h)
                return $"el {d.ToString("dd/MM/yyyy", Ar)}";
            return $"del {d.ToString("dd/MM/yyyy", Ar)} al {h.ToString("dd/MM/yyyy", Ar)}";
        }

        /// <summary>El tipo de una cuenta de pago, como en su ventana.</summary>
        public static string NombreTipo(TipoOrigenFondos tipo) => tipo switch
        {
            TipoOrigenFondos.Efectivo => "Efectivo",
            TipoOrigenFondos.CuentaBancaria => "Cuenta bancaria",
            _ => "Otro"
        };
    }
}
