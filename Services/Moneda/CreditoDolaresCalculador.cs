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

        /// <summary>
        /// Fase 4.7: reparte los gastos administrativos financiados (US$) entre las cuotas en centavos enteros, el resto en la última. Σ = gastos exacto.
        /// </summary>
        public static decimal[] DistribuirGastos(decimal gastosUsd, int cuotas)
        {
            if (cuotas < 1) throw new ArgumentOutOfRangeException(nameof(cuotas));
            if (gastosUsd < 0m) throw new ArgumentOutOfRangeException(nameof(gastosUsd), "Los gastos no pueden ser negativos.");
            var centavos = (long)Math.Round(gastosUsd * 100m, 0, MidpointRounding.AwayFromZero);
            var baseCentavos = centavos / cuotas;
            var resultado = new decimal[cuotas];
            for (var i = 0; i < cuotas; i++)
                resultado[i] = baseCentavos / 100m;
            resultado[cuotas - 1] = (centavos - baseCentavos * (cuotas - 1)) / 100m;
            return resultado;
        }

        /// <summary>Fase 4.7: una cuota del plan en dólares con sus tres componentes separados. Total = capital + interés + gastos.</summary>
        public sealed record CuotaPlanUsd(int NumeroCuota, decimal Capital, decimal Interes, decimal Gastos)
        {
            public decimal Total => Capital + Interes + Gastos;
        }

        /// <summary>
        /// Fase 4.7: plan en dólares = el vector capital/interés del motor de siempre (<c>SimularPlanCredito</c>, que no se toca) más los gastos
        /// financiados repartidos aparte. Los gastos no generan interés y ya vienen convertidos una sola vez a la cotización de origen.
        /// </summary>
        public static IReadOnlyList<CuotaPlanUsd> PlanConGastos(IEnumerable<(int NumeroCuota, decimal Capital, decimal Interes)> vector, decimal gastosUsd)
        {
            var cuotas = vector.OrderBy(c => c.NumeroCuota).ToList();
            if (cuotas.Count == 0) return Array.Empty<CuotaPlanUsd>();
            var gastos = DistribuirGastos(gastosUsd, cuotas.Count);
            return cuotas.Select((c, i) => new CuotaPlanUsd(c.NumeroCuota, c.Capital, c.Interes, gastos[i])).ToList();
        }

        /// <summary>Equivalente en pesos de un importe en USD a una cotización. Un único redondeo.</summary>
        public static decimal ImporteEnPesos(decimal usd, decimal cotizacion)
        {
            ExigirCotizacion(cotizacion);
            return Math.Round(usd * cotizacion, DecimalesPesos, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Pesos que cuesta acreditar <paramref name="usd"/> dólares MÁS, cuando ya se acreditaron <paramref name="usdPreviosMismoTipoCambio"/>
        /// a esta misma cotización: el incremento del redondeo acumulado, <c>R((previos+usd)·c) − R(previos·c)</c>.
        /// <para>
        /// Criterio de redondeo de pagos fraccionados (sujeto a validación contable): a igualdad de cotización, la suma de lo cobrado
        /// en varios pagos es EXACTAMENTE <c>R(total·c)</c>, es decir, lo mismo que un pago único; dividir nunca encarece. Con
        /// cotizaciones distintas cada «corrida» (conjunto de pagos a una misma cotización) se redondea por separado y los importes
        /// históricos ya cobrados no se modifican: <paramref name="usdPreviosMismoTipoCambio"/> solo cuenta los pagos aplicados a la
        /// cotización idéntica (ver <see cref="UsdPreviosConMismoTipoCambio"/>).
        /// </para>
        /// </summary>
        public static decimal PesosDeLaCorrida(decimal usdPreviosMismoTipoCambio, decimal usd, decimal cotizacion) =>
            ImporteEnPesos(usdPreviosMismoTipoCambio + usd, cotizacion) - ImporteEnPesos(usdPreviosMismoTipoCambio, cotizacion);

        /// <summary>Dólares ya acreditados en pagos aplicados con exactamente esta cotización (la «corrida» que continúa el pago nuevo).</summary>
        public static decimal UsdPreviosConMismoTipoCambio(IEnumerable<PagoCuota> pagosDeLaCuota, decimal cotizacion) =>
            pagosDeLaCuota
                .Where(p => p.Estado == EstadoPagoCuota.Aplicado && p.TipoCambioCobro == cotizacion)
                .Sum(p => p.ImporteUsdAcreditado ?? 0m);

        /// <summary>
        /// Acredita un cobro en pesos contra el saldo en dólares de una cuota (C-03).
        /// <list type="bullet">
        /// <item>Cubre el saldo: si los pesos llegan al costo del saldo menos la tolerancia, se cancela el saldo exacto (nunca queda un
        /// resto artificial) y se registra el costo exacto en pesos.</item>
        /// <item>Pasa del saldo (más la tolerancia): se rechaza, no se admite sobrepago.</item>
        /// <item>Parcial: se acreditan los máximos centavos de dólar cuyo costo (<see cref="PesosDeLaCorrida"/>) no supera lo entregado.
        /// Se cobra solo ese costo; lo que sobra no se cobra.</item>
        /// </list>
        /// </summary>
        /// <param name="usdPreviosMismoTipoCambio">Dólares ya acreditados a esta misma cotización (0 si es el primer pago a ella).</param>
        public static AcreditacionPagoUsd AcreditarPago(
            decimal pesosEntregados, decimal cotizacion, decimal saldoUsd, decimal usdPreviosMismoTipoCambio = 0m)
        {
            if (cotizacion <= 0m) return AcreditacionPagoUsd.Rechazo("La cotización del cobro no es válida.");
            if (pesosEntregados <= 0m) return AcreditacionPagoUsd.Rechazo("El importe a cobrar debe ser mayor que cero.");
            if (saldoUsd <= 0m) return AcreditacionPagoUsd.Rechazo("La cuota no tiene saldo pendiente.");
            if (usdPreviosMismoTipoCambio < 0m) return AcreditacionPagoUsd.Rechazo("Los dólares previos no pueden ser negativos.");

            var pesosSaldoCompleto = PesosDeLaCorrida(usdPreviosMismoTipoCambio, saldoUsd, cotizacion);

            if (pesosEntregados - pesosSaldoCompleto > ToleranciaPesos)
                return AcreditacionPagoUsd.Rechazo("El importe supera el saldo pendiente de la cuota a la cotización del cobro.");

            if (pesosSaldoCompleto - pesosEntregados <= ToleranciaPesos)
                return new AcreditacionPagoUsd(true, null, saldoUsd, pesosSaldoCompleto, 0m, CancelaSaldo: true);

            // Estimación por truncado y ajuste fino (el redondeo acumulado mueve el resultado, como mucho, uno o dos centavos).
            var usd = Math.Min(saldoUsd, Math.Floor(pesosEntregados / cotizacion * 100m) / 100m);
            while (usd > 0m && PesosDeLaCorrida(usdPreviosMismoTipoCambio, usd, cotizacion) > pesosEntregados)
                usd -= 0.01m;
            while (usd + 0.01m <= saldoUsd && PesosDeLaCorrida(usdPreviosMismoTipoCambio, usd + 0.01m, cotizacion) <= pesosEntregados)
                usd += 0.01m;

            if (usd < 0.01m)
                return AcreditacionPagoUsd.Rechazo("El importe no alcanza a cancelar un centavo de dólar a la cotización del cobro.");

            var pesosAplicados = PesosDeLaCorrida(usdPreviosMismoTipoCambio, usd, cotizacion);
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

    /// <summary>
    /// Valuación en pesos de deudas expresadas en cualquiera de las dos modalidades (cupo, mora, reportes). Para pesos fijos devuelve EXACTAMENTE
    /// lo de siempre; para dólares convierte una sola vez (con la cotización del día o, si nunca hubo una, la de origen del crédito).
    /// </summary>
    public static class ValuacionDeuda
    {
        /// <summary>Cotización con la que se valúa un crédito en dólares: la del día, y si no existe, la de su origen.</summary>
        public static decimal CotizacionParaValuar(decimal? cotizacionDelDia, decimal? tipoCambioOrigen) =>
            cotizacionDelDia ?? tipoCambioOrigen
            ?? throw new InvalidOperationException("No hay cotización para expresar en pesos la deuda de un crédito en dólares.");

        /// <summary>Saldo de una cuota en pesos: pesos fijos = <c>MontoTotal − MontoPagado</c>; dólares = (total − pagado en USD) a la cotización de valuación.</summary>
        public static decimal SaldoCuotaEnPesos(
            ModalidadCredito modalidad, decimal montoTotal, decimal montoPagado, decimal? totalUsd, decimal? pagadoUsd,
            decimal? cotizacionDelDia, decimal? tipoCambioOrigen)
        {
            if (modalidad == ModalidadCredito.PesosFijos)
                return montoTotal - montoPagado;

            var saldoUsd = (totalUsd ?? 0m) - (pagadoUsd ?? 0m);
            return CreditoDolaresCalculador.ImporteEnPesos(saldoUsd, CotizacionParaValuar(cotizacionDelDia, tipoCambioOrigen));
        }

        /// <summary>Capital pendiente del crédito en pesos (lo que consume cupo, C-10).</summary>
        public static decimal SaldoCreditoEnPesos(
            ModalidadCredito modalidad, decimal saldoPendiente, decimal? saldoPendienteUsd,
            decimal? cotizacionDelDia, decimal? tipoCambioOrigen)
        {
            if (modalidad == ModalidadCredito.PesosFijos)
                return saldoPendiente;

            return CreditoDolaresCalculador.ImporteEnPesos(
                saldoPendienteUsd ?? 0m, CotizacionParaValuar(cotizacionDelDia, tipoCambioOrigen));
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
