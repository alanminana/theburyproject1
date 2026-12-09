using System.Globalization;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>De dónde sale la cotización con la que se expresó en pesos una deuda en dólares (fase 4.5).</summary>
    public enum OrigenCotizacionEquivalente
    {
        /// <summary>Dólar oficial comprador vigente: es un equivalente ACTUAL.</summary>
        Vigente = 1,

        /// <summary>La última cotización válida, pero vencida: es un valor desactualizado, no actual.</summary>
        Vencida = 2,

        /// <summary>Nunca hubo cotización: se usó la de origen del crédito. Es un valor HISTÓRICO, no actual.</summary>
        Origen = 3
    }

    /// <summary>
    /// Fase 4.5: identifica claramente la cotización de un equivalente en pesos. Nunca se presenta como «actual» una cotización vencida ni la de origen.
    /// </summary>
    public static class ReferenciaCotizacion
    {
        private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-AR");

        public static OrigenCotizacionEquivalente De(CotizacionDeuda? cotizacion) =>
            cotizacion is null ? OrigenCotizacionEquivalente.Origen
            : cotizacion.Estado == EstadoCotizacionDolar.Vigente ? OrigenCotizacionEquivalente.Vigente
            : OrigenCotizacionEquivalente.Vencida;

        public static bool EsActual(OrigenCotizacionEquivalente? origen) => origen == OrigenCotizacionEquivalente.Vigente;

        /// <summary>
        /// 4.6: fecha (dd/MM/yyyy) de un instante guardado en UTC, en el día comercial de Argentina. Entre las 21 y las 24 h la fecha UTC ya es
        /// el día siguiente: en el laboratorio una cotización cargada el 02/12 a las 22:15 se mostraba «del 03/12».
        /// </summary>
        public static string FechaComercial(DateTime utc) =>
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), RelojComercial.Sistema.ZonaComercial).ToString("dd/MM/yyyy", Cultura);

        /// <summary>Texto para acompañar un equivalente: «a la cotización vigente …», «a la última cotización, vencida …» o «a la cotización de origen …».</summary>
        public static string Etiqueta(OrigenCotizacionEquivalente? origen, decimal? valor, DateTime? fechaDatoUtc)
        {
            var v = valor is { } x ? "$ " + x.ToString("N4", Cultura) : "—";
            var f = fechaDatoUtc is { } d ? FechaComercial(d) : null;
            return origen switch
            {
                OrigenCotizacionEquivalente.Vigente => $"a la cotización vigente ({v})",
                OrigenCotizacionEquivalente.Vencida => $"a la última cotización ({v}{(f is null ? "" : $", dato del {f}")}), VENCIDA: no es un valor actual",
                OrigenCotizacionEquivalente.Origen => $"a la cotización de origen del crédito ({v}): no hay cotización del día, es un valor histórico",
                _ => "sin cotización"
            };
        }

        /// <summary>Etiqueta para un total que mezcla créditos: con cotización del día (vigente o vencida) o, sin ninguna, con la de origen de cada crédito.</summary>
        public static string EtiquetaDeTotal(CotizacionDeuda? cotizacion) =>
            cotizacion is null
                ? "a la cotización de origen de cada crédito (no hay cotización del día): valores históricos, no actuales"
                : Etiqueta(De(cotizacion), cotizacion.Compra, cotizacion.FechaDatoUtc);
    }
}
