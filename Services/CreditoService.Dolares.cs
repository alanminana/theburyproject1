using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Fase 4.3: cobranza de cuotas de créditos referenciados en dólares (solo laboratorio; la compuerta general sigue cerrada).
    /// Reglas: la deuda vive en dólares; se cobra SOLO en pesos al dólar oficial comprador vigente al cobrar (C-01/C-03); el pago parcial
    /// cancela los dólares que esos pesos compran (redondeo acumulativo a igual cotización, sin quita ni cobro del sobrante); el sobrepago se
    /// rechaza; el adelanto cancela la última cuota completa sin quita; todo (cuota, ledger, crédito, caja) en una sola transacción serializable.
    /// Una cotización vencida solo se usa para cobrar con autorización expresa de un SuperAdmin (con motivo y auditoría); nunca para otorgar.
    /// </summary>
    public partial class CreditoService
    {
        private async Task<bool> EsCreditoEnDolaresAsync(int creditoId, CancellationToken cancellationToken = default) =>
            creditoId > 0 && await _context.Creditos.ConCreditosEnDolares().AsNoTracking()
                .AnyAsync(c => c.Id == creditoId && c.Modalidad == ModalidadCredito.Dolares, cancellationToken);

        private async Task<bool> EsCuotaEnDolaresAsync(int cuotaId, CancellationToken cancellationToken = default) =>
            cuotaId > 0 && await _context.Cuotas.ConCreditosEnDolares().AsNoTracking()
                .AnyAsync(c => c.Id == cuotaId && c.Credito.Modalidad == ModalidadCredito.Dolares, cancellationToken);

        /// <summary>El pago múltiple por varias cuotas no existe para créditos en dólares (cada cuota tiene su cotización y su corrida de redondeo): se cobra de a una.</summary>
        private async Task ExigirSinCuotasEnDolaresAsync(IReadOnlyCollection<int> cuotaIds, CancellationToken cancellationToken)
        {
            if (await _context.Cuotas.ConCreditosEnDolares().AsNoTracking()
                    .AnyAsync(c => cuotaIds.Contains(c.Id) && c.Credito.Modalidad == ModalidadCredito.Dolares, cancellationToken))
                throw new InvalidOperationException("El pago múltiple de cuotas todavía no está disponible para créditos en dólares: cobrá cada cuota por separado.");
        }

        /// <summary>
        /// Completa, en las cuotas en dólares de una lista, su equivalente en pesos con la cotización efectiva del día (la última válida; si nunca hubo una,
        /// la de origen del crédito). Las de pesos no se tocan.
        /// </summary>
        private async Task CompletarEquivalenteEnPesosAsync(CreditoViewModel credito)
        {
            if (credito.EsEnDolares)
                AplicarEquivalente(credito, await CotizacionEfectivaAsync());
        }

        /// <summary>Listados: una sola consulta de cotización para todos los créditos en dólares de la lista (los de pesos no se tocan).</summary>
        private async Task CompletarEquivalenteEnPesosDeCreditosAsync(IReadOnlyCollection<CreditoViewModel> creditos)
        {
            var enDolares = creditos.Where(c => c.EsEnDolares).ToList();
            if (enDolares.Count == 0)
                return;

            var cotizacion = await CotizacionEfectivaAsync();
            foreach (var credito in enDolares)
                AplicarEquivalente(credito, cotizacion);
        }

        private async Task CompletarEquivalenteEnPesosAsync(IEnumerable<CuotaViewModel> cuotas)
        {
            var enDolares = cuotas.Where(c => c.EsEnDolares).ToList();
            if (enDolares.Count == 0)
                return;

            var cotizacion = await CotizacionEfectivaAsync();
            foreach (var cuota in enDolares)
                AplicarEquivalente(cuota, cotizacion);
        }

        /// <summary>
        /// Fase 4.5: equivalente en pesos con la cotización del día (vigente o, si está vencida, la última válida) o, si nunca hubo una, la de origen del crédito.
        /// Siempre queda dicho de dónde salió (<see cref="OrigenCotizacionEquivalente"/>): una cotización vencida o la de origen nunca se presentan como actuales.
        /// </summary>
        private static void AplicarEquivalente(CreditoViewModel credito, CotizacionDeuda? cotizacion)
        {
            foreach (var cuota in (credito.Cuotas ?? new List<CuotaViewModel>()).Where(c => c.EsEnDolares))
                AplicarEquivalente(cuota, cotizacion, credito.TipoCambioOrigen, credito.FechaTipoCambioOrigenUtc);

            var tipoCambio = cotizacion?.Compra ?? credito.TipoCambioOrigen;
            if (tipoCambio is not > 0m)
                return;
            credito.CotizacionEquivalente = tipoCambio;
            credito.OrigenEquivalente = ReferenciaCotizacion.De(cotizacion);
            credito.FechaCotizacionEquivalenteUtc = cotizacion?.FechaDatoUtc ?? credito.FechaTipoCambioOrigenUtc;
            credito.SaldoEquivalentePesos = CreditoDolaresCalculador.ImporteEnPesos(Math.Max(0m, credito.SaldoPendienteUsd ?? 0m), tipoCambio.Value);
        }

        private static void AplicarEquivalente(CuotaViewModel cuota, CotizacionDeuda? cotizacion, decimal? origenCredito = null, DateTime? fechaOrigen = null)
        {
            var tipoCambio = cotizacion?.Compra ?? origenCredito ?? cuota.CotizacionEquivalente;
            if (tipoCambio is not > 0m)
                return;
            cuota.CotizacionEquivalente = tipoCambio;
            cuota.OrigenEquivalente = ReferenciaCotizacion.De(cotizacion);
            cuota.FechaCotizacionEquivalenteUtc = cotizacion?.FechaDatoUtc ?? fechaOrigen;
            cuota.SaldoEquivalentePesos = CreditoDolaresCalculador.ImporteEnPesos(Math.Max(0m, cuota.SaldoPendienteUsd ?? 0m), tipoCambio.Value);
        }

        // ------------------------------------------------------------------ lecturas

        public async Task<ReciboInformativoDolares?> ObtenerReciboInformativoAsync(int pagoCuotaId)
        {
            var pago = await _context.PagosCuota.ConCreditosEnDolares().AsNoTracking()
                .Include(p => p.Cuota).ThenInclude(c => c.Credito).ThenInclude(c => c.Cliente)
                .FirstOrDefaultAsync(p => p.Id == pagoCuotaId && !p.IsDeleted && p.TipoCambioCobro != null
                                          && p.Cuota.Credito.Modalidad == ModalidadCredito.Dolares);
            if (pago is null)
                return null;

            var cuota = pago.Cuota;
            var cliente = cuota.Credito.Cliente;
            var nombre = string.Join(' ', new[] { cliente?.Nombre, cliente?.Apellido }.Where(v => !string.IsNullOrWhiteSpace(v)));
            return new ReciboInformativoDolares(
                pago.Id, cuota.Id, cuota.CreditoId, cuota.Credito.Numero, nombre, cuota.NumeroCuota, pago.FechaPagoComercial, pago.MedioPago ?? string.Empty,
                pago.ImporteTotal, pago.ImporteUsdAcreditado ?? 0m, pago.TipoCambioCobro ?? 0m, cuota.Credito.TipoCambioOrigen ?? 0m,
                (cuota.MontoTotalUsd ?? 0m) - (cuota.MontoPagadoUsd ?? 0m), pago.MovimientoCajaId,
                pago.TipoCambioVencidoAutorizadoPor, pago.TipoCambioVencidoMotivo)
            {
                UsdACuota = pago.ImporteAplicadoCuotaUsd ?? pago.ImporteUsdAcreditado ?? 0m,
                UsdAPunitorio = pago.ImporteAplicadoPunitorioUsd ?? 0m,
                PesosACuota = pago.ImporteAplicadoCuota ?? pago.ImporteTotal,
                PesosAPunitorio = pago.ImporteAplicadoPunitorio ?? 0m,
                PorcentajeAjusteMedioPago = pago.PorcentajeAjusteMedioPago ?? 0m,
                AjusteMedioPago = pago.ImporteAjusteMedioPago ?? 0m,
                TotalCobrado = pago.ImporteCobrado ?? pago.ImporteTotal,
                CuotaAOrigenRegistrado = pago.ImporteCuotaAOrigen,
                DiferenciaCambioRegistrada = pago.DiferenciaCambio
            };
        }

        /// <summary>
        /// 4.7: el saldo a cancelar es el punitorio APLICADO pendiente (US$) más el saldo de la cuota (US$), en ese orden (C-04). Los pesos que lo cancelan
        /// siguen la corrida de redondeo de la cuota a esa cotización.
        /// </summary>
        private static PagoCuotaDolaresInfo InfoDeCuota(Cuota cuota, CotizacionDeuda? cotizacion, decimal punitorioPendienteUsd = 0m)
        {
            var origen = cuota.Credito.TipoCambioOrigen ?? 0m;
            var saldoUsd = (cuota.MontoTotalUsd ?? 0m) - (cuota.MontoPagadoUsd ?? 0m);
            var deudaUsd = saldoUsd + punitorioPendienteUsd;
            var tipoCambio = cotizacion?.Compra ?? origen;
            var previos = CreditoDolaresCalculador.UsdPreviosConMismoTipoCambio(cuota.Pagos, tipoCambio);
            var pesosCancelaSaldo = deudaUsd > 0m && tipoCambio > 0m
                ? CreditoDolaresCalculador.PesosDeLaCorrida(previos, deudaUsd, tipoCambio)
                : 0m;

            return new PagoCuotaDolaresInfo(
                tipoCambio, cotizacion?.Id, cotizacion?.FechaDatoUtc,
                cotizacion?.Estado ?? EstadoCotizacionDolar.SinCotizacion,
                origen, cuota.MontoTotalUsd ?? 0m, saldoUsd, pesosCancelaSaldo, SaldoUsdRestante: saldoUsd)
            {
                PunitorioPendienteUsd = punitorioPendienteUsd,
                MontoGastosUsd = cuota.MontoGastosUsd ?? 0m
            };
        }

        private async Task<Cuota?> CargarCuotaEnDolaresAsync(int cuotaId, bool seguir, CancellationToken cancellationToken = default)
        {
            var consulta = _context.Cuotas.ConCreditosEnDolares()
                .Include(c => c.Credito).ThenInclude(c => c.Cliente)
                .Include(c => c.Pagos)
                .Where(c => c.Id == cuotaId && !c.IsDeleted && !c.Credito.IsDeleted && c.Credito.Modalidad == ModalidadCredito.Dolares);
            if (!seguir)
                consulta = consulta.AsNoTracking();
            return await consulta.FirstOrDefaultAsync(cancellationToken);
        }

        private async Task<CotizacionDeuda?> CotizacionEfectivaAsync(CancellationToken cancellationToken = default) =>
            _cotizacionesDolares is null ? null : await _cotizacionesDolares.ObtenerAsync(cancellationToken);

        private async Task<PagoCuotaContextoResultado?> ObtenerContextoEnDolaresAsync(int cuotaId, CancellationToken cancellationToken)
        {
            var cuota = await CargarCuotaEnDolaresAsync(cuotaId, seguir: false, cancellationToken);
            if (cuota is null)
                return null;

            // 4.7: punitorio en dólares con el mismo motor (calculado informativo y aplicado pendiente), en US$.
            var detallePunitorio = await _punitorioService.ObtenerDetalleCuotaAsync(cuota.Id, cancellationToken);
            var pendientePunitorioUsd = detallePunitorio.CalculoActual.PunitorioAplicadoPendienteReal ?? 0m;
            var info = InfoDeCuota(cuota, await CotizacionEfectivaAsync(cancellationToken), pendientePunitorioUsd);
            var clienteNombre = string.Join(' ', new[] { cuota.Credito.Cliente.Nombre, cuota.Credito.Cliente.Apellido }
                .Where(valor => !string.IsNullOrWhiteSpace(valor)));
            var cobrable = info.TipoCambioId is null || info.SaldoUsd + pendientePunitorioUsd <= 0m ? (decimal?)null : info.PesosParaCancelarSaldo;
            decimal? EnPesos(decimal? usd) => usd is null || info.TipoCambio <= 0m ? null : CreditoDolaresCalculador.ImporteEnPesos(usd.Value, info.TipoCambio);

            return new PagoCuotaContextoResultado(
                cuota.Id, cuota.CreditoId, cuota.NumeroCuota, cuota.Credito.Numero, clienteNombre,
                DateOnly.FromDateTime(cuota.FechaVencimiento), _reloj.HoyComercial, cuota.Estado,
                EstadoCuotaResolver.DiasAtrasoDerivado(cuota.Estado, cuota.FechaVencimiento, _reloj.HoyComercial),
                // Los campos en pesos del contexto son equivalentes a la cotización del día; los importes en US$ van en Dolares.
                CapitalPendiente: EnPesos(info.SaldoUsd) ?? 0m,
                PunitorioCalculadoInformativo: EnPesos(detallePunitorio.CalculoActual.ImporteCalculado),
                EstadoCalculoPunitorio: detallePunitorio.CalculoActual.Estado,
                MotivoNoCalculoPunitorio: detallePunitorio.CalculoActual.MotivoNoCalculo,
                PunitorioAplicadoPendiente: EnPesos(pendientePunitorioUsd) ?? 0m,
                TotalCobrableActual: cobrable,
                HistorialCompleto: true,
                MotivoHistorialIncompleto: null,
                CuotaRowVersionBase64: Convert.ToBase64String(cuota.RowVersion))
            { Dolares = info with { PunitorioCalculadoUsd = detallePunitorio.CalculoActual.ImporteCalculado } };
        }

        private async Task<PagoCuotaPreviewResultado?> PrevisualizarCobroEnDolaresAsync(
            int cuotaId, decimal montoIngresado, string medioPagoSolicitado, byte[] rowVersionEsperada, bool adelanto, CancellationToken cancellationToken)
        {
            var cuota = await CargarCuotaEnDolaresAsync(cuotaId, seguir: false, cancellationToken);
            if (cuota is null)
                return null;

            VerificarRowVersion(cuota.RowVersion, rowVersionEsperada);
            var medioPago = NormalizarMedioPago(medioPagoSolicitado);
            await ValidarMedioPagoHabilitadoAsync(medioPago);
            var (porcentajeAjuste, _) = await ObtenerAjusteMedioPagoAsync(medioPago);

            var cotizacion = await CotizacionEfectivaAsync(cancellationToken)
                ?? throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.Conflicto, CompuertaCreditosDolarizados.MotivoSinCotizacion);
            var punitorioPendienteUsd = await PunitorioPendienteUsdAsync(cuota.Id, cancellationToken);
            ExigirCuotaCobrable(cuota, punitorioPendienteUsd);

            var calculo = CalcularCobroEnDolares(cuota, cotizacion.Compra, montoIngresado, adelanto, punitorioPendienteUsd);
            var ajuste = CalcularRecargoMedioPago(calculo.Acreditacion.PesosAplicados, porcentajeAjuste);
            var info = InfoDeCuota(cuota, cotizacion, punitorioPendienteUsd) with
            {
                UsdAcreditados = calculo.Acreditacion.UsdAcreditados,
                PesosAplicados = calculo.Acreditacion.PesosAplicados,
                PesosNoAplicados = calculo.Acreditacion.PesosNoAplicados,
                CancelaSaldo = calculo.Acreditacion.CancelaSaldo,
                SaldoUsdRestante = calculo.SaldoCuotaUsd - calculo.UsdCuota,
                UsoCotizacionVencida = cotizacion.Estado != EstadoCotizacionDolar.Vigente
            };
            info = ConDesglose(info, calculo, porcentajeAjuste, ajuste, CuotaAOrigen(cuota, calculo.UsdCuota, cuota.Credito.TipoCambioOrigen ?? 0m));
            var restantePesos = info.SaldoUsdRestante <= 0m
                ? 0m
                : CreditoDolaresCalculador.ImporteEnPesos(info.SaldoUsdRestante, cotizacion.Compra);
            var estado = EstadoCuotaResolver.Resolver(
                cuota.Estado, cuota.FechaVencimiento, _reloj.HoyComercial,
                (cuota.MontoPagadoUsd ?? 0m) + calculo.UsdCuota, cuota.MontoTotalUsd ?? 0m, punitorioPendienteUsd - calculo.UsdPunitorio);

            return new PagoCuotaPreviewResultado(
                cuota.Id, calculo.PesosEntregados, calculo.PesosPunitorio, calculo.PesosCuota, calculo.Acreditacion.PesosNoAplicados, ajuste,
                calculo.Acreditacion.PesosAplicados + ajuste,
                CreditoDolaresCalculador.ImporteEnPesos(Math.Max(0m, punitorioPendienteUsd - calculo.UsdPunitorio), cotizacion.Compra),
                restantePesos, estado, _reloj.HoyComercial,
                Convert.ToBase64String(cuota.RowVersion), porcentajeAjuste)
            { Dolares = info };
        }

        /// <summary>Punitorio en US$ aplicado y todavía no cobrado (una sola aplicación activa por cuota, PUN-ML6).</summary>
        private async Task<decimal> PunitorioPendienteUsdAsync(int cuotaId, CancellationToken cancellationToken = default) =>
            (await _punitorioService.ObtenerAplicacionActivaConProgresoAsync(cuotaId, cancellationToken))?.MontoPendiente ?? 0m;

        /// <summary>
        /// Valor a la cotización de origen de los dólares de cuota que cancela este cobro, como CORRIDA ACUMULADA de la cuota (revisión de Codex, 4.7): la
        /// cotización de origen es una sola, así que la suma de lo registrado en varios cobros es exactamente R(total · origen) y no aparece una diferencia de
        /// cambio ficticia por redondear cada cobro por separado.
        /// </summary>
        private static decimal CuotaAOrigen(Cuota cuota, decimal usdCuota, decimal origen)
        {
            if (usdCuota <= 0m || origen <= 0m)
                return 0m;
            var previosCuotaUsd = cuota.Pagos
                .Where(p => !p.IsDeleted && p.Estado == EstadoPagoCuota.Aplicado)
                .Sum(p => p.ImporteAplicadoCuotaUsd ?? p.ImporteUsdAcreditado ?? 0m);   // cobros sin desglose (anteriores a 4.7): todo era cuota
            return CreditoDolaresCalculador.PesosDeLaCorrida(previosCuotaUsd, usdCuota, origen);
        }

        /// <summary>4.7: desglose informado ANTES de confirmar y guardado en el cobro: dólares a punitorio y a cuota, ajuste, total a cobrar y diferencia de cambio.</summary>
        private static PagoCuotaDolaresInfo ConDesglose(PagoCuotaDolaresInfo info, CobroDolaresCalculado calculo, decimal porcentajeAjuste, decimal ajuste, decimal aOrigen)
        {
            return info with
            {
                UsdAPunitorio = calculo.UsdPunitorio,
                UsdACuota = calculo.UsdCuota,
                PesosAPunitorio = calculo.PesosPunitorio,
                PesosACuota = calculo.PesosCuota,
                PorcentajeAjusteMedioPago = porcentajeAjuste,
                AjusteMedioPago = ajuste,
                TotalACobrar = calculo.Acreditacion.PesosAplicados + ajuste,
                CuotaAOrigen = aOrigen,
                DiferenciaCambio = calculo.UsdCuota > 0m ? calculo.PesosCuota - aOrigen : 0m
            };
        }

        // ------------------------------------------------------------------ reglas puras

        private sealed record CobroDolaresCalculado(
            AcreditacionPagoUsd Acreditacion, decimal SaldoCuotaUsd, decimal PesosEntregados,
            decimal UsdPunitorio, decimal UsdCuota, decimal PesosPunitorio, decimal PesosCuota);

        /// <summary>
        /// Acredita el cobro (C-03). El adelanto no negocia importe: el servidor fija los pesos que cancelan el saldo de la última cuota
        /// completa, sin quita (el costo exacto del saldo a la cotización del día, con el redondeo acumulado de la corrida).
        /// </summary>
        /// <summary>
        /// 4.7 (C-04): el cobro cancela primero el punitorio aplicado pendiente y después el saldo de la cuota, todo en US$ y en una sola corrida de redondeo.
        /// Los pesos de la parte de punitorio son su equivalente a la cotización del cobro; el resto es de la cuota (sobre esa parte se mide la diferencia de cambio).
        /// </summary>
        /// <summary>Pesos que cancelan hoy toda la deuda de la cuota (punitorio aplicado incluido), con la misma corrida acumulada que el cobro.</summary>
        private static decimal PesosParaCancelarDeuda(Cuota cuota, decimal cotizacion, decimal punitorioPendienteUsd)
        {
            var deudaUsd = (cuota.MontoTotalUsd ?? 0m) - (cuota.MontoPagadoUsd ?? 0m) + Math.Max(0m, punitorioPendienteUsd);
            return deudaUsd <= 0m
                ? 0m
                : CreditoDolaresCalculador.PesosDeLaCorrida(CreditoDolaresCalculador.UsdPreviosConMismoTipoCambio(cuota.Pagos, cotizacion), deudaUsd, cotizacion);
        }

        private static CobroDolaresCalculado CalcularCobroEnDolares(Cuota cuota, decimal cotizacion, decimal montoIngresado, bool adelanto, decimal punitorioPendienteUsd = 0m)
        {
            var saldoCuotaUsd = (cuota.MontoTotalUsd ?? 0m) - (cuota.MontoPagadoUsd ?? 0m);
            var deudaUsd = saldoCuotaUsd + Math.Max(0m, punitorioPendienteUsd);
            if (deudaUsd <= 0m)
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.Conflicto, "La cuota no tiene saldo pendiente.");

            var previos = CreditoDolaresCalculador.UsdPreviosConMismoTipoCambio(cuota.Pagos, cotizacion);
            var pesos = adelanto
                ? CreditoDolaresCalculador.PesosDeLaCorrida(previos, deudaUsd, cotizacion)
                : RedondearImporte(montoIngresado);

            var acreditacion = CreditoDolaresCalculador.AcreditarPago(pesos, cotizacion, deudaUsd, previos);
            if (!acreditacion.Valido)
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.SolicitudInvalida, acreditacion.Motivo!);
            if (adelanto && !acreditacion.CancelaSaldo)
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.SolicitudInvalida, "El adelanto cancela la cuota completa.");

            var usdPunitorio = Math.Min(acreditacion.UsdAcreditados, Math.Max(0m, punitorioPendienteUsd));
            var usdCuota = acreditacion.UsdAcreditados - usdPunitorio;
            // Revisión de Codex (4.7): la parte de punitorio sigue la MISMA corrida acumulada que el cobro (va primero), así la suma de las partes
            // de punitorio de varios cobros a una misma cotización es exactamente R(total · c) y la cuota recibe el resto sin desplazamientos de centavos.
            var pesosPunitorio = usdPunitorio <= 0m
                ? 0m
                : usdCuota <= 0m
                    ? acreditacion.PesosAplicados
                    : Math.Min(acreditacion.PesosAplicados, CreditoDolaresCalculador.PesosDeLaCorrida(previos, usdPunitorio, cotizacion));
            return new CobroDolaresCalculado(acreditacion, saldoCuotaUsd, pesos, usdPunitorio, usdCuota, pesosPunitorio,
                acreditacion.PesosAplicados - pesosPunitorio);
        }

        private static void ExigirCuotaCobrable(Cuota cuota, decimal punitorioPendienteUsd = 0m)
        {
            // Una cuota con el capital saldado sigue cobrable mientras tenga punitorio aplicado pendiente (PUN-ML7).
            if (cuota.Estado == EstadoCuota.Pagada && punitorioPendienteUsd <= 0m)
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.Conflicto, "La cuota ya está pagada");
            if (cuota.Estado == EstadoCuota.Cancelada)
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.Conflicto, "La cuota está cancelada y no admite cobros.");
        }

        // ------------------------------------------------------------------ cotización de cobro

        /// <summary>
        /// Cotización con la que se cobra: la vigente, o la última válida SOLO si está vencida y un SuperAdmin (rol verificado acá, en el servidor) la
        /// autoriza con motivo. Pasa por la compuerta, que además autoriza la escritura de este contexto.
        /// </summary>
        private async Task<(CotizacionDeuda Cotizacion, AutorizacionCotizacionVencida? Autorizacion)> AutorizarCobroEnDolaresAsync(string? motivoCotizacionVencida)
        {
            if (_compuertaDolares is null || _cotizacionesDolares is null)
                throw new CreditoDolarizadoNoHabilitadoException(PermisosDolares.MotivoNoDisponible);

            // Ninguna publicación de cotización se intercala hasta el commit del cobro (el bloqueo vive toda la transacción).
            await MonedaBloqueo.TomarAsync(_context, MonedaBloqueo.CargaManual);

            var cotizacion = await _cotizacionesDolares.ObtenerAsync();
            if (cotizacion is null)
                throw new CreditoDolarizadoNoHabilitadoException(CompuertaCreditosDolarizados.MotivoSinCotizacion);

            AutorizacionCotizacionVencida? autorizacion = null;
            if (cotizacion.Estado != EstadoCotizacionDolar.Vigente)
            {
                autorizacion = new AutorizacionCotizacionVencida(motivoCotizacionVencida ?? string.Empty, _currentUserService.IsInRole("SuperAdmin"));
                if (!autorizacion.EsValida)
                    throw new CreditoDolarizadoNoHabilitadoException(
                        "La cotización del dólar está vencida: cobrar con la última válida exige la autorización expresa de un SuperAdmin, con motivo.");
            }

            await _compuertaDolares.AutorizarAsync(OperacionCreditoDolares.Cobrar, autorizacion);
            return (cotizacion, autorizacion);
        }

        // ------------------------------------------------------------------ cobro

        /// <summary>Fase 4.8: dólares billete al cobrar: permiso de operar dólares billete (caja.dolares) y de movimientos de caja, efectivo y sin recargo ni descuento del medio.</summary>
        private void ExigirCobroEnDolaresBillete(string medioPago, decimal porcentajeAjuste)
        {
            if (_cajaDolares is null)
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.SolicitudInvalida, "La caja en dólares no está disponible: cobrá en pesos.");
            if (_cajaDolares.MotivoNoDisponible() is { } sinPermiso)
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.SolicitudInvalida, sinPermiso + " Cobrá en pesos.");
            if (!_currentUserService.HasPermission("caja", "movements"))
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.SolicitudInvalida, "Para recibir dólares billete hace falta el permiso de movimientos de caja (caja.movements).");
            if (!MediosPagoCredito.TipoPorMedio.TryGetValue(medioPago, out var tipoMedio) || tipoMedio != TipoPago.Efectivo)
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.SolicitudInvalida, "Los dólares billete se reciben solo con el medio «Efectivo».");
            if (porcentajeAjuste != 0m)
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.SolicitudInvalida,
                    "El medio de pago tiene recargo o descuento: cobrá en pesos y recibí los dólares desde el comprobante del cobro.");
        }

        private async Task<PagoCuotaAplicado?> RegistrarCobroEnDolaresAsync(
            PagarCuotaViewModel pago, ModoCobroCuota modo, byte[]? cuotaRowVersionEsperada, string? motivoCotizacionVencida)
        {
            var adelanto = modo == ModoCobroCuota.AdelantoUltimaCuota;

            // Fase 4.4: todo cobro en dólares se identifica. Sin identificador no hay forma de reconocer un reintento ni un doble envío, así que ningún circuito
            // (formulario, comando individual ni adelanto) puede omitirlo.
            if (pago.OperacionExternaId is null || pago.OperacionExternaId == Guid.Empty)
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.SolicitudInvalida, "El cobro en dólares necesita identificar la operación (OperacionExternaId) para evitar duplicados.");

            // 4.6 (revisión de Codex): la apertura candidata se resuelve FUERA de la transacción serializable, como en pesos. Leída adentro, sus bloqueos
            // compartidos podían cruzarse con el UPDLOCK del cierre de caja (deadlock). RegistrarMovimientoCuotaAsync la revalida bajo su propio bloqueo.
            // No se rechaza acá: un reintento (misma OperacionExternaId) se reconoce aunque la caja ya esté cerrada.
            var cajaCandidata = await _cajaService.ObtenerAperturaActivaParaUsuarioAsync(_currentUserService.GetUsername());

            await using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            try
            {
                await CreditoConcurrencia.BloquearAsync(_context, pago.CreditoId);
                await AsegurarCreditoAdmiteCobrosAsync(pago.CreditoId, permitirDolares: true);

                // Idempotencia: la misma intención (OperacionExternaId) devuelve el cobro ya registrado, sin escribir nada nuevo. Se resuelve ANTES de elegir la
                // cuota: el reintento de un adelanto debe devolver el cobro original aunque la «última cuota pendiente» de hoy ya sea otra (o no quede ninguna).
                {
                    var previo = await _context.PagosCuota.ConCreditosEnDolares().AsNoTracking()
                        .FirstOrDefaultAsync(p => p.OperacionExternaId == pago.OperacionExternaId.Value);
                    if (previo is not null)
                    {
                        var cuotaPrevia = await CargarCuotaDelCreditoEnDolaresAsync(pago.CreditoId, previo.CuotaId);
                        if (cuotaPrevia is null || (!adelanto && pago.CuotaId != previo.CuotaId))
                            throw new PagoCuotaRechazadoException(
                                MotivoRechazoPagoCuota.Conflicto, "La operación ya se registró sobre otra cuota.");
                        await transaction.RollbackAsync(CancellationToken.None);
                        return await AplicadoDesdePagoExistenteAsync(cuotaPrevia, previo);
                    }
                }

                // Recién acá, con una operación NUEVA, se exige el medio de pago y la caja: un reintento no escribe nada y debe poder reconocerse aunque entre tanto
                // se haya cerrado la caja o deshabilitado el medio.
                var medioPago = NormalizarMedioPago(pago.MedioPago);
                await ValidarMedioPagoHabilitadoAsync(medioPago);
                // 4.7: recargo o descuento del medio, como en pesos, sobre el equivalente en pesos de lo que se cancela.
                var (porcentajeAjuste, tipoPagoMedio) = await ObtenerAjusteMedioPagoAsync(medioPago);
                if (pago.DolaresBilleteUsd is not null)
                    ExigirCobroEnDolaresBillete(medioPago, porcentajeAjuste);
                var cajaActiva = cajaCandidata;
                if (cajaActiva == null)
                    throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.Conflicto, "Debe existir una caja abierta para registrar el pago.");

                var cuota = adelanto
                    ? await ResolverCuotaAdelantableEnDolaresAsync(pago.CreditoId, pago.CuotaId)
                    : await CargarCuotaDelCreditoEnDolaresAsync(pago.CreditoId, pago.CuotaId);
                if (cuota == null)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    return null;
                }

                if (cuotaRowVersionEsperada is not null)
                    VerificarRowVersion(cuota.RowVersion, cuotaRowVersionEsperada);
                // 4.7: punitorio aplicado (US$) que este cobro cancela antes que la cuota (C-04); tracked para actualizar su estado.
                var infoPunitorio = await _punitorioService.ObtenerAplicacionActivaConProgresoAsync(cuota.Id);
                var punitorioPendienteUsd = infoPunitorio?.MontoPendiente ?? 0m;
                ExigirCuotaCobrable(cuota, punitorioPendienteUsd);

                var (cotizacion, autorizacionVencida) = await AutorizarCobroEnDolaresAsync(motivoCotizacionVencida);

                // Si la cotización cambió desde que se le mostró al operador, no se cobra: hay que ver la vista previa nueva y volver a confirmar.
                if (pago.TipoCambioAceptadoId != cotizacion.Id)
                    throw new PagoCuotaRechazadoException(
                        MotivoRechazoPagoCuota.Conflicto,
                        pago.TipoCambioAceptadoId is null
                            ? "Falta la cotización que se le mostró al operador: recargá la pantalla y confirmá con la vista previa."
                            : $"La cotización del dólar cambió: ahora es $ {cotizacion.Compra:N4}. Revisá la nueva vista previa y volvé a confirmar.");
                // Fase 4.8: con dólares billete, lo que se cobra en pesos es su equivalente a la cotización del cobro, hasta lo que cancela la deuda
                // hoy: el excedente no es un cobro sino el vuelto en pesos, que entrega (y topea) la recepción de los billetes en la caja.
                if (pago.DolaresBilleteUsd is { } billeteUsd)
                    pago.MontoPagado = Math.Min(
                        Math.Round(billeteUsd * cotizacion.Compra, 2, MidpointRounding.AwayFromZero),
                        PesosParaCancelarDeuda(cuota, cotizacion.Compra, punitorioPendienteUsd));
                var calculo = CalcularCobroEnDolares(cuota, cotizacion.Compra, pago.MontoPagado, adelanto, punitorioPendienteUsd);
                var acreditacion = calculo.Acreditacion;
                var ajuste = CalcularRecargoMedioPago(acreditacion.PesosAplicados, porcentajeAjuste);
                var origen = cuota.Credito.TipoCambioOrigen ?? 0m;
                var cuotaAOrigen = CuotaAOrigen(cuota, calculo.UsdCuota, origen);   // antes de agregar este cobro a la cuota
                var punitorioPendienteDespues = Math.Max(0m, punitorioPendienteUsd - calculo.UsdPunitorio);

                cuota.MontoPagadoUsd = (cuota.MontoPagadoUsd ?? 0m) + calculo.UsdCuota;
                // MontoPagado (pesos) es historia: pesos cobrados por la parte de cuota; nunca se compara con MontoTotal (equivalente congelado).
                cuota.MontoPagado += calculo.PesosCuota;
                cuota.RecargoMedioPago += ajuste;
                cuota.MedioPago = medioPago;
                cuota.ComprobantePago = pago.ComprobantePago;
                var observaciones = adelanto ? ComponerObservacionAdelanto(pago.Observaciones, _reloj.HoyComercial) : pago.Observaciones;
                if (!string.IsNullOrWhiteSpace(observaciones))
                    cuota.Observaciones = observaciones;

                cuota.Estado = EstadoCuotaResolver.Resolver(
                    cuota.Estado, cuota.FechaVencimiento, _reloj.HoyComercial, cuota.MontoPagadoUsd ?? 0m, cuota.MontoTotalUsd ?? 0m, punitorioPendienteDespues);
                if (cuota.Estado == EstadoCuota.Pagada)
                    cuota.FechaPago = FechaComercialComoDateTime();
                await _context.SaveChangesAsync();

                var saldoRestanteUsd = (cuota.MontoTotalUsd ?? 0m) - (cuota.MontoPagadoUsd ?? 0m);
                // Con dólares billete el medio ya se validó como efectivo: el movimiento lo dice aunque no haya configuración de medios,
                // porque la recepción de los billetes exige un cobro en efectivo.
                var tipoPagoCaja = pago.DolaresBilleteUsd is not null ? TipoPago.Efectivo : tipoPagoMedio;
                var movimientoCaja = await _cajaService.RegistrarMovimientoCuotaAsync(
                    cuota.Id, cuota.Credito.Numero, cuota.NumeroCuota, acreditacion.PesosAplicados, ajuste, tipoPagoCaja, medioPago,
                    _currentUserService.GetUsername(), cajaActiva.Id);
                if (movimientoCaja == null)
                    throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.Conflicto, "Debe existir una caja abierta para registrar el pago.");

                // La caja sigue en pesos; el detalle deja constancia de los dólares cancelados y la cotización aplicada.
                movimientoCaja.Descripcion = $"{movimientoCaja.Descripcion} | US$ {acreditacion.UsdAcreditados:N2} a $ {cotizacion.Compra:N4}";
                movimientoCaja.Observaciones = $"{movimientoCaja.Observaciones} | Cobro en dólares: cancela US$ {acreditacion.UsdAcreditados:N2} (saldo US$ {saldoRestanteUsd:N2}) a la cotización {cotizacion.Compra:N4}";
                await _context.SaveChangesAsync();

                var ahora = DateTime.UtcNow;
                var pagoCuota = new PagoCuota
                {
                    CuotaId = cuota.Id,
                    FechaPagoComercial = _reloj.HoyComercial,
                    // Deuda cancelada en pesos (cuota + punitorio); el ajuste del medio y lo cobrado van aparte.
                    ImporteTotal = acreditacion.PesosAplicados,
                    ImporteAplicadoCuota = calculo.PesosCuota,
                    ImporteAplicadoPunitorio = calculo.PesosPunitorio,
                    PunitorioAplicadoId = calculo.UsdPunitorio > 0m ? infoPunitorio?.Aplicacion.Id : null,
                    MovimientoCajaId = movimientoCaja.Id,
                    MedioPago = medioPago,
                    Origen = OrigenPagoCuota.RegistradoPorSistema,
                    Estado = EstadoPagoCuota.Aplicado,
                    HistorialCompleto = true,
                    OperacionExternaId = pago.OperacionExternaId,
                    TipoCambioCobro = cotizacion.Compra,
                    TipoCambioCobroId = cotizacion.Id,
                    ImporteUsdAcreditado = acreditacion.UsdAcreditados,
                    ImporteAplicadoCuotaUsd = calculo.UsdCuota,
                    ImporteAplicadoPunitorioUsd = calculo.UsdPunitorio,
                    PorcentajeAjusteMedioPago = porcentajeAjuste,
                    ImporteAjusteMedioPago = ajuste,
                    ImporteCobrado = acreditacion.PesosAplicados + ajuste,
                    ImporteCuotaAOrigen = cuotaAOrigen,
                    // C-13 B: diferencia de cambio de la parte de cuota (pesos cobrados por ella menos su valor a la cotización de origen).
                    DiferenciaCambio = calculo.PesosCuota - cuotaAOrigen,
                    TipoCambioVencidoAutorizadoPor = autorizacionVencida is null ? null : _currentUserService.GetUsername(),
                    TipoCambioVencidoMotivo = autorizacionVencida?.Motivo.Trim(),
                    TipoCambioVencidoAutorizadoUtc = autorizacionVencida is null ? null : ahora
                };
                _context.PagosCuota.Add(pagoCuota);
                await _context.SaveChangesAsync();

                if (calculo.UsdPunitorio > 0m && infoPunitorio is not null)
                {
                    infoPunitorio.Aplicacion.Estado = PunitorioService.ResolverEstadoAplicado(
                        infoPunitorio.Aplicacion.Importe, infoPunitorio.MontoPagado + calculo.UsdPunitorio);
                    await _context.SaveChangesAsync();
                }

                await RecalcularSaldoCreditoAsync(cuota.CreditoId);
                await RecalcularPuntajeClientePorPagoAsync(cuota.Credito.ClienteId);

                if (autorizacionVencida is not null && _auditoria is not null)
                    await _auditoria.RegistrarEventoAsync(
                        "creditos", "CobroConCotizacionVencida", nameof(PagoCuota),
                        $"PagoCuota {pagoCuota.Id}, cuota {cuota.Id}, cotización {cotizacion.Compra:N4} (id {cotizacion.Id}, dato del {cotizacion.FechaDatoUtc:u}) vencida. Autorizó {_currentUserService.GetUsername()}: {autorizacionVencida.Motivo.Trim()}");

                // Fase 4.8: moneda de cobro elegida antes de confirmar. Los billetes se reciben en ESTA transacción (cambio en pesos + ingreso en dólares):
                // si la recepción se rechaza, no queda el cobro. Clave de la recepción = la de la intención del cobro.
                if (pago.DolaresBilleteUsd is { } usdRecibidos)
                {
                    try
                    {
                        await _cajaDolares!.RecibirAsync(
                            new RecepcionDolares(movimientoCaja.AperturaCajaId, usdRecibidos, null, pagoCuota.Id, cotizacion.Id,
                                pago.OperacionExternaId!.Value, ExigeCubrirTodo: true),
                            _currentUserService.GetUsername());
                    }
                    catch (InvalidOperationException ex)
                    {
                        throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.SolicitudInvalida, ex.Message);
                    }
                }

                // C-12: sin textos aprobados no se emiten documentos de un crédito en dólares; el comprobante informativo se arma al consultarlo.
                await transaction.CommitAsync();

                return new PagoCuotaAplicado(
                    cuota.Id, cuota.CreditoId, cuota.NumeroCuota, acreditacion.PesosAplicados, calculo.PesosPunitorio, calculo.PesosCuota, ajuste, medioPago,
                    cuota.Estado, CreditoDolaresCalculador.ImporteEnPesos(punitorioPendienteDespues, cotizacion.Compra),
                    saldoRestanteUsd <= 0m ? 0m : CreditoDolaresCalculador.ImporteEnPesos(saldoRestanteUsd, cotizacion.Compra),
                    _reloj.HoyComercial, movimientoCaja.Id, pagoCuota.Id, Convert.ToBase64String(cuota.RowVersion), porcentajeAjuste)
                {
                    Dolares = ConDesglose(InfoDeCuota(cuota, cotizacion, punitorioPendienteDespues) with
                    {
                        UsdAcreditados = acreditacion.UsdAcreditados,
                        PesosAplicados = acreditacion.PesosAplicados,
                        PesosNoAplicados = acreditacion.PesosNoAplicados,
                        CancelaSaldo = acreditacion.CancelaSaldo,
                        SaldoUsdRestante = saldoRestanteUsd,
                        UsoCotizacionVencida = autorizacionVencida is not null
                    }, calculo, porcentajeAjuste, ajuste, cuotaAOrigen)
                };
            }
            catch (PagoCuotaRechazadoException ex)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _logger.LogWarning("Cobro en dólares de cuota {CuotaId} (crédito {CreditoId}) rechazado: {Motivo}", pago.CuotaId, pago.CreditoId, ex.Message);
                throw;
            }
            catch (CreditoDolarizadoNoHabilitadoException)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                throw;
            }
            catch (DbUpdateConcurrencyException ex)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _logger.LogWarning(ex, "Conflicto de concurrencia al cobrar en dólares la cuota {CuotaId}.", pago.CuotaId);
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.Conflicto, "La cuota fue modificada por otro usuario. Recargá el crédito e intentá nuevamente.");
            }
            catch (Exception ex) when (EsConflictoTransitorioDeBase(ex))
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _logger.LogWarning(ex, "Conflicto de concurrencia en base al cobrar en dólares la cuota {CuotaId}.", pago.CuotaId);
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.Conflicto, "El cobro se cruzó con otra operación sobre la misma cuota. Recargá el crédito e intentá nuevamente.");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _logger.LogError(ex, "Error al cobrar en dólares la cuota: {CuotaId}", pago.CuotaId);
                throw;
            }
        }

        private async Task<PagoCuotaAplicado> AplicadoDesdePagoExistenteAsync(Cuota cuota, PagoCuota previo)
        {
            var fechaDatoCotizacion = previo.TipoCambioCobroId is { } cid
                ? await _context.CotizacionesDolar.AsNoTracking().Where(x => x.Id == cid).Select(x => (DateTime?)x.FechaDatoUtc).FirstOrDefaultAsync()
                : null;
            // Datos HISTÓRICOS del cobro original: el saldo que dejó ese cobro es el total menos lo acreditado hasta él (los cobros posteriores no cuentan);
            // el saldo de hoy va aparte (SaldoActualUsd). La cotización fue vencida si y solo si el cobro original la usó con autorización.
            var total = cuota.MontoTotalUsd ?? 0m;
            // Revisión de Codex (4.7): el resultado histórico también reconstruye el punitorio que quedó pendiente tras ESE cobro; si no, un cobro que
            // solo canceló parte del punitorio se informaría en el reintento como saldado.
            decimal punitorioRestanteUsd = 0m;
            if (previo.PunitorioAplicadoId is { } aplicacionId)
            {
                var importeAplicacion = await _context.PunitoriosAplicados.ConCreditosEnDolares().AsNoTracking()
                    .Where(a => a.Id == aplicacionId).Select(a => (decimal?)a.Importe).FirstOrDefaultAsync() ?? 0m;
                var punitorioPagadoHastaEseCobro = cuota.Pagos
                    .Where(p => p.Estado == EstadoPagoCuota.Aplicado && p.PunitorioAplicadoId == aplicacionId && p.Id <= previo.Id)
                    .Sum(p => p.ImporteAplicadoPunitorioUsd ?? 0m);
                punitorioRestanteUsd = Math.Max(0m, importeAplicacion - punitorioPagadoHastaEseCobro);
            }
            var acreditadoHastaEseCobro = cuota.Pagos
                .Where(p => p.Estado == EstadoPagoCuota.Aplicado && p.Id <= previo.Id)
                .Sum(p => p.ImporteAplicadoCuotaUsd ?? p.ImporteUsdAcreditado ?? 0m);
            var saldoTrasElCobro = Math.Max(0m, total - acreditadoHastaEseCobro);
            var saldoActual = Math.Max(0m, total - (cuota.MontoPagadoUsd ?? 0m));
            var tipoCambio = previo.TipoCambioCobro ?? 0m;
            var usoVencida = previo.TipoCambioVencidoAutorizadoPor is not null;
            return new PagoCuotaAplicado(
                cuota.Id, cuota.CreditoId, cuota.NumeroCuota, previo.ImporteTotal, previo.ImporteAplicadoPunitorio ?? 0m,
                previo.ImporteAplicadoCuota ?? previo.ImporteTotal, previo.ImporteAjusteMedioPago ?? 0m,
                previo.MedioPago ?? string.Empty,
                saldoTrasElCobro <= 0m && punitorioRestanteUsd <= 0m ? EstadoCuota.Pagada : EstadoCuota.Parcial,   // estado que dejó ESE cobro; el actual puede ser otro
                punitorioRestanteUsd <= 0m || tipoCambio <= 0m ? 0m : CreditoDolaresCalculador.ImporteEnPesos(punitorioRestanteUsd, tipoCambio),
                saldoTrasElCobro <= 0m || tipoCambio <= 0m ? 0m : CreditoDolaresCalculador.ImporteEnPesos(saldoTrasElCobro, tipoCambio),
                previo.FechaPagoComercial, previo.MovimientoCajaId ?? 0, previo.Id, Convert.ToBase64String(cuota.RowVersion), previo.PorcentajeAjusteMedioPago ?? 0m)
            {
                Dolares = new PagoCuotaDolaresInfo(
                    tipoCambio, previo.TipoCambioCobroId, fechaDatoCotizacion,
                    usoVencida ? EstadoCotizacionDolar.Desactualizada : EstadoCotizacionDolar.Vigente, cuota.Credito.TipoCambioOrigen ?? 0m,
                    total, saldoTrasElCobro, 0m, previo.ImporteUsdAcreditado ?? 0m, previo.ImporteTotal, 0m,
                    saldoTrasElCobro <= 0m && punitorioRestanteUsd <= 0m, saldoTrasElCobro, usoVencida)
                {
                    EsReintento = true,
                    SaldoActualUsd = saldoActual,
                    PunitorioPendienteUsd = punitorioRestanteUsd,
                    UsdAPunitorio = previo.ImporteAplicadoPunitorioUsd ?? 0m,
                    UsdACuota = previo.ImporteAplicadoCuotaUsd ?? previo.ImporteUsdAcreditado ?? 0m,
                    PesosAPunitorio = previo.ImporteAplicadoPunitorio ?? 0m,
                    PesosACuota = previo.ImporteAplicadoCuota ?? previo.ImporteTotal,
                    PorcentajeAjusteMedioPago = previo.PorcentajeAjusteMedioPago ?? 0m,
                    AjusteMedioPago = previo.ImporteAjusteMedioPago ?? 0m,
                    TotalACobrar = previo.ImporteCobrado ?? previo.ImporteTotal,
                    CuotaAOrigen = previo.ImporteCuotaAOrigen ?? 0m,
                    DiferenciaCambio = previo.DiferenciaCambio ?? 0m
                }
            };
        }

        private async Task<Cuota?> CargarCuotaDelCreditoEnDolaresAsync(int creditoId, int cuotaId)
        {
            if (creditoId <= 0 || cuotaId <= 0)
                return null;

            return await _context.Cuotas.ConCreditosEnDolares()
                .Include(c => c.Credito)
                .Include(c => c.Pagos)
                .FirstOrDefaultAsync(c => c.Id == cuotaId && c.CreditoId == creditoId && !c.IsDeleted && !c.Credito.IsDeleted
                                          && c.Credito.Modalidad == ModalidadCredito.Dolares);
        }

        /// <summary>La última cuota impaga del plan (Pendiente, Vencida o Parcial), igual que en pesos.</summary>
        private async Task<Cuota?> ResolverCuotaAdelantableEnDolaresAsync(int creditoId, int cuotaIdSolicitada)
        {
            if (creditoId <= 0)
                return null;

            var adelantable = await _context.Cuotas.ConCreditosEnDolares()
                .Include(c => c.Credito)
                .Include(c => c.Pagos)
                .Where(c => c.CreditoId == creditoId && !c.IsDeleted && !c.Credito.IsDeleted && c.Credito.Modalidad == ModalidadCredito.Dolares
                            && (c.Estado == EstadoCuota.Pendiente || c.Estado == EstadoCuota.Vencida || c.Estado == EstadoCuota.Parcial))
                .OrderByDescending(c => c.NumeroCuota)
                .FirstOrDefaultAsync();
            if (adelantable == null)
                return null;

            if (cuotaIdSolicitada <= 0 || cuotaIdSolicitada == adelantable.Id)
                return adelantable;

            if (await CargarCuotaDelCreditoEnDolaresAsync(creditoId, cuotaIdSolicitada) == null)
                return null;

            throw new PagoCuotaRechazadoException(
                MotivoRechazoPagoCuota.Conflicto,
                $"Solo puede adelantarse la última cuota pendiente del plan (cuota #{adelantable.NumeroCuota}).");
        }

        // ------------------------------------------------------------------ saldo del crédito

        /// <summary>Capital en dólares todavía pendiente de la cuota (proporcional a lo pagado; igual criterio que en pesos).</summary>
        internal static decimal CalcularCapitalPendienteCuotaUsd(Cuota cuota)
        {
            var capital = cuota.MontoCapitalUsd ?? 0m;
            var total = cuota.MontoTotalUsd ?? 0m;
            if (capital <= 0m)
                return 0m;
            if (total <= 0m)
                return cuota.Estado == EstadoCuota.Pagada ? 0m : capital;

            var pagado = Math.Max(0m, cuota.MontoPagadoUsd ?? 0m);
            var capitalPagado = Math.Round(Math.Min(capital, pagado * capital / total), 2, MidpointRounding.AwayFromZero);
            return Math.Max(0m, Math.Round(capital - capitalPagado, 2, MidpointRounding.AwayFromZero));
        }

        private async Task<bool> RecalcularSaldoCreditoEnDolaresAsync(Credito credito)
        {
            var vigentes = credito.Cuotas.Where(c => !c.IsDeleted && c.Estado != EstadoCuota.Cancelada).ToList();
            credito.SaldoPendienteUsd = vigentes.Sum(CalcularCapitalPendienteCuotaUsd);
            // La columna en pesos queda como equivalente congelado al origen del capital que resta (informativa; la deuda es SaldoPendienteUsd).
            credito.SaldoPendiente = credito.TipoCambioOrigen is { } origen
                ? CreditoDolaresCalculador.ImporteEnPesos(credito.SaldoPendienteUsd.Value, origen)
                : credito.SaldoPendiente;

            if (credito.Cuotas.Where(c => !c.IsDeleted).All(c => c.Estado == EstadoCuota.Pagada || c.Estado == EstadoCuota.Cancelada))
            {
                credito.Estado = EstadoCredito.Finalizado;
                credito.FechaFinalizacion = DateTime.UtcNow;
            }
            else if (credito.Estado == EstadoCredito.Aprobado && credito.Cuotas.Any(c => c.Estado == EstadoCuota.Pagada))
            {
                credito.Estado = EstadoCredito.Activo;
            }

            await _context.SaveChangesAsync();
            return true;
        }
    }
}
