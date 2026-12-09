using System.Linq.Expressions;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// Lectura común de la deuda de capital de una cuota en cualquiera de las dos modalidades (fase 4.4: mora, scoring, aptitud, clientes y dashboard).
    /// La mora de una cuota en dólares se decide por sus DÍAS de atraso y por su saldo en dólares: nunca por su equivalente en pesos, así que una suba del
    /// dólar no vuelve moroso a un cliente que está al día (C-08). El equivalente en pesos solo sirve para comparar umbrales monetarios.
    /// </summary>
    public static class SaldoCuotaDolares
    {
        /// <summary>Predicado EF: la cuota tiene capital pendiente en SU moneda (pesos: MontoPagado &lt; MontoTotal; dólares: MontoPagadoUsd &lt; MontoTotalUsd). Requiere <c>Credito</c> navegable.</summary>
        public static readonly Expression<Func<Cuota, bool>> ConSaldoDeCapital = c =>
            (c.Credito!.Modalidad == ModalidadCredito.PesosFijos && c.MontoPagado < c.MontoTotal)
            || (c.Credito!.Modalidad == ModalidadCredito.Dolares && c.MontoPagadoUsd < c.MontoTotalUsd);

        /// <summary>Capital pagado y total de la cuota EN SU MONEDA (dólares para un crédito en dólares; nunca los pesos cobrados, que son historia).</summary>
        public static (decimal Pagado, decimal Total) CapitalEnSuMoneda(Cuota cuota, ModalidadCredito modalidad) =>
            modalidad == ModalidadCredito.Dolares
                ? (cuota.MontoPagadoUsd ?? 0m, cuota.MontoTotalUsd ?? 0m)
                : (cuota.MontoPagado, cuota.MontoTotal);

        /// <summary>Saldo de capital de la cuota en su moneda (nunca negativo).</summary>
        public static decimal SaldoEnSuMoneda(Cuota cuota, ModalidadCredito modalidad)
        {
            var (pagado, total) = CapitalEnSuMoneda(cuota, modalidad);
            return Math.Max(0m, total - pagado);
        }

        /// <summary>Saldo en dólares de la cuota (0 para pesos fijos).</summary>
        public static decimal SaldoUsd(Cuota cuota, ModalidadCredito modalidad) =>
            modalidad == ModalidadCredito.Dolares ? SaldoEnSuMoneda(cuota, modalidad) : 0m;

        /// <summary>
        /// Saldo en pesos: pesos fijos exactamente lo de siempre; dólares convertido una sola vez con la cotización dada (la del día, o la de origen del crédito si nunca hubo una).
        /// </summary>
        public static decimal SaldoEnPesos(Cuota cuota, ModalidadCredito modalidad, decimal? cotizacionDelDia, decimal? tipoCambioOrigen) =>
            Math.Max(0m, ValuacionDeuda.SaldoCuotaEnPesos(
                modalidad, cuota.MontoTotal, cuota.MontoPagado, cuota.MontoTotalUsd, cuota.MontoPagadoUsd, cotizacionDelDia, tipoCambioOrigen));

        /// <summary>Variante para proyecciones sin la entidad: mismos criterios con los importes sueltos.</summary>
        public static bool EstaEnMoraCapital(
            EstadoCuota estado, ModalidadCredito modalidad, decimal montoPagado, decimal montoTotal,
            decimal? montoPagadoUsd, decimal? montoTotalUsd, DateTime fechaVencimiento, DateOnly hoy)
        {
            var (pagado, total) = modalidad == ModalidadCredito.Dolares
                ? (montoPagadoUsd ?? 0m, montoTotalUsd ?? 0m)
                : (montoPagado, montoTotal);
            return EstadoCuotaResolver.EstaEnMoraCapitalDerivado(estado, pagado, total, fechaVencimiento, hoy);
        }

        /// <summary>Variante para proyecciones: saldo en pesos (pesos fijos exactamente MontoTotal − MontoPagado; dólares valuado una vez).</summary>
        public static decimal SaldoEnPesos(
            ModalidadCredito modalidad, decimal montoPagado, decimal montoTotal, decimal? montoPagadoUsd, decimal? montoTotalUsd,
            decimal? cotizacionDelDia, decimal? tipoCambioOrigen) =>
            modalidad == ModalidadCredito.PesosFijos
                ? montoTotal - montoPagado
                : Math.Max(0m, ValuacionDeuda.SaldoCuotaEnPesos(modalidad, montoTotal, montoPagado, montoTotalUsd, montoPagadoUsd, cotizacionDelDia, tipoCambioOrigen));

        /// <summary>Saldo en dólares (0 para pesos fijos).</summary>
        public static decimal SaldoUsd(ModalidadCredito modalidad, decimal? montoPagadoUsd, decimal? montoTotalUsd) =>
            modalidad == ModalidadCredito.Dolares ? Math.Max(0m, (montoTotalUsd ?? 0m) - (montoPagadoUsd ?? 0m)) : 0m;

        /// <summary>Misma regla que <see cref="EstadoCuotaResolver.EstaEnMoraCapitalDerivado"/> pero leyendo el capital en la moneda de la cuota.</summary>
        public static bool EstaEnMoraCapital(Cuota cuota, ModalidadCredito modalidad, DateOnly hoy)
        {
            var (pagado, total) = CapitalEnSuMoneda(cuota, modalidad);
            return EstadoCuotaResolver.EstaEnMoraCapitalDerivado(cuota.Estado, pagado, total, cuota.FechaVencimiento, hoy);
        }
    }
}
