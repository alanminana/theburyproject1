using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Resultado de acreditar un cobro en pesos a una cuota expresada en dólares.</summary>
    /// <param name="Valido">false si el cobro se rechaza (sobrepago, importe insuficiente o cotización inválida).</param>
    /// <param name="Motivo">Motivo del rechazo, null si es válido.</param>
    /// <param name="UsdAcreditados">Dólares que cancela el cobro (centavos exactos).</param>
    /// <param name="PesosAplicados">Pesos que se registran como cobrados: nunca más que los entregados.</param>
    /// <param name="PesosNoAplicados">Pesos entregados que no se aplican (menos de un centavo de dólar): se devuelven, no se cobran.</param>
    /// <param name="CancelaSaldo">true si el cobro deja la cuota en cero.</param>
    public sealed record AcreditacionPagoUsd(
        bool Valido,
        string? Motivo,
        decimal UsdAcreditados,
        decimal PesosAplicados,
        decimal PesosNoAplicados,
        bool CancelaSaldo)
    {
        public static AcreditacionPagoUsd Rechazo(string motivo) => new(false, motivo, 0m, 0m, 0m, false);
    }

    /// <summary>
    /// Aritmética pura (sin base de datos, sin reloj) de los créditos referenciados en dólares (fase 4, C-02/C-03).
    /// Solo hay dos conversiones y cada una redondea una vez: ARS→USD al otorgar y USD→ARS al cobrar. Todo lo demás es
    /// suma y resta exacta de centavos de dólar, así que no se acumulan diferencias.
    /// </summary>
    public static class CreditoDolaresCalculador
    {
        /// <summary>Tolerancia en pesos para considerar que un cobro cubre el saldo completo (la misma que usan los cobros en pesos).</summary>
        public const decimal ToleranciaPesos = 0.01m;

        public const int DecimalesUsd = 2;
        public const int DecimalesPesos = 2;

        /// <summary>Convierte el monto financiado en pesos al capital en USD. Se usa una sola vez, al confirmar el crédito (C-02).</summary>
        public static decimal ConvertirFinanciadoAUsd(decimal montoArs, decimal cotizacion)
        {
            ExigirCotizacion(cotizacion);
            if (montoArs < 0m) throw new ArgumentOutOfRangeException(nameof(montoArs), "El monto financiado no puede ser negativo.");
            return Math.Round(montoArs / cotizacion, DecimalesUsd, MidpointRounding.AwayFromZero);
        }

        /// <summary>Equivalente en pesos de un importe en USD a una cotización. Un único redondeo.</summary>
        public static decimal ImporteEnPesos(decimal usd, decimal cotizacion)
        {
            ExigirCotizacion(cotizacion);
            return Math.Round(usd * cotizacion, DecimalesPesos, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Acredita un cobro en pesos contra el saldo en dólares de una cuota (C-03).
        /// <list type="bullet">
        /// <item>Cubre el saldo: si los pesos llegan al equivalente del saldo menos la tolerancia, se cancela el saldo
        /// exacto (nunca queda un resto artificial) y se registra el equivalente exacto en pesos.</item>
        /// <item>Pasa del saldo (más la tolerancia): se rechaza, no se admite sobrepago.</item>
        /// <item>Parcial: dólares = pesos / cotización truncados al centavo. Nunca se acredita más de lo entregado;
        /// los pesos aplicados son el equivalente exacto de esos dólares y lo que sobra no se cobra.</item>
        /// </list>
        /// </summary>
        public static AcreditacionPagoUsd AcreditarPago(decimal pesosEntregados, decimal cotizacion, decimal saldoUsd)
        {
            if (cotizacion <= 0m) return AcreditacionPagoUsd.Rechazo("La cotización del cobro no es válida.");
            if (pesosEntregados <= 0m) return AcreditacionPagoUsd.Rechazo("El importe a cobrar debe ser mayor que cero.");
            if (saldoUsd <= 0m) return AcreditacionPagoUsd.Rechazo("La cuota no tiene saldo pendiente.");

            var pesosSaldoCompleto = ImporteEnPesos(saldoUsd, cotizacion);

            if (pesosEntregados - pesosSaldoCompleto > ToleranciaPesos)
                return AcreditacionPagoUsd.Rechazo("El importe supera el saldo pendiente de la cuota a la cotización del cobro.");

            if (pesosSaldoCompleto - pesosEntregados <= ToleranciaPesos)
                return new AcreditacionPagoUsd(true, null, saldoUsd, pesosSaldoCompleto, 0m, CancelaSaldo: true);

            var usd = Math.Floor(pesosEntregados / cotizacion * 100m) / 100m;
            // Si lo entregado alcanza exactamente para un centavo más (por el redondeo de ImporteEnPesos), se acredita.
            while (usd + 0.01m <= saldoUsd && ImporteEnPesos(usd + 0.01m, cotizacion) <= pesosEntregados)
                usd += 0.01m;
            if (usd < 0.01m)
                return AcreditacionPagoUsd.Rechazo("El importe no alcanza a cancelar un centavo de dólar a la cotización del cobro.");

            var pesosAplicados = ImporteEnPesos(usd, cotizacion);
            if (pesosAplicados > pesosEntregados) pesosAplicados = pesosEntregados;

            return new AcreditacionPagoUsd(true, null, usd, pesosAplicados, pesosEntregados - pesosAplicados, CancelaSaldo: false);
        }

        /// <summary>
        /// Diferencia entre los pesos cobrados y lo que esos dólares valían a la cotización de origen. Es solo un dato
        /// registrado (insumo de C-13): no define ningún tratamiento fiscal ni contable.
        /// </summary>
        public static decimal DiferenciaRespectoDelOrigen(decimal pesosCobrados, decimal usdAcreditados, decimal cotizacionOrigen) =>
            pesosCobrados - ImporteEnPesos(usdAcreditados, cotizacionOrigen);

        private static void ExigirCotizacion(decimal cotizacion)
        {
            if (cotizacion < DolarReglas.ValorMinimo || cotizacion > DolarReglas.ValorMaximo)
                throw new ArgumentOutOfRangeException(nameof(cotizacion), "La cotización está fuera de rango.");
        }
    }

    /// <summary>Deuda de una cuota expresada en pesos y, si corresponde, en dólares.</summary>
    public sealed record DeudaCuota(ModalidadCredito Modalidad, decimal SaldoPesos, decimal? SaldoUsd, decimal? Cotizacion);

    /// <summary>
    /// Punto único para leer cuánto se debe de una cuota (fase 4). En pesos fijos devuelve exactamente lo de siempre
    /// (<c>MontoTotal - MontoPagado</c>) y no mira ninguna columna ni cotización de dólares.
    /// </summary>
    public static class DeudaCreditoCalculador
    {
        public static DeudaCuota ObtenerDeudaCuota(Cuota cuota, ModalidadCredito modalidad, decimal? cotizacion = null)
        {
            ArgumentNullException.ThrowIfNull(cuota);

            if (modalidad == ModalidadCredito.PesosFijos)
                return new DeudaCuota(modalidad, cuota.MontoTotal - cuota.MontoPagado, null, null);

            if (cotizacion is null)
                throw new InvalidOperationException("Un crédito en dólares necesita una cotización para expresar su deuda en pesos.");
            if (cuota.MontoTotalUsd is null)
                throw new InvalidOperationException($"La cuota {cuota.NumeroCuota} de un crédito en dólares no tiene importe en dólares.");

            var saldoUsd = cuota.MontoTotalUsd.Value - (cuota.MontoPagadoUsd ?? 0m);
            return new DeudaCuota(modalidad, CreditoDolaresCalculador.ImporteEnPesos(saldoUsd, cotizacion.Value), saldoUsd, cotizacion);
        }
    }

    /// <summary>Rechazo por modalidad: las operaciones sin criterio aprobado para créditos en dólares (C-06, C-09, C-11).</summary>
    public static class CreditoModalidadGuard
    {
        public static void ExigirPesosFijos(Credito credito, string operacion)
        {
            ArgumentNullException.ThrowIfNull(credito);
            if (credito.Modalidad != ModalidadCredito.PesosFijos)
                throw new InvalidOperationException(
                    $"{operacion} no está disponible para créditos en dólares: no tiene un criterio aprobado todavía.");
        }
    }
}
