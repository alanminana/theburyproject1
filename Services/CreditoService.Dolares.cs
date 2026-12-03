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
                pago.TipoCambioVencidoAutorizadoPor, pago.TipoCambioVencidoMotivo);
        }

        private static PagoCuotaDolaresInfo InfoDeCuota(Cuota cuota, CotizacionDeuda? cotizacion)
        {
            var origen = cuota.Credito.TipoCambioOrigen ?? 0m;
            var saldoUsd = (cuota.MontoTotalUsd ?? 0m) - (cuota.MontoPagadoUsd ?? 0m);
            var tipoCambio = cotizacion?.Compra ?? origen;
            var previos = CreditoDolaresCalculador.UsdPreviosConMismoTipoCambio(cuota.Pagos, tipoCambio);
            var pesosCancelaSaldo = saldoUsd > 0m && tipoCambio > 0m
                ? CreditoDolaresCalculador.PesosDeLaCorrida(previos, saldoUsd, tipoCambio)
                : 0m;

            return new PagoCuotaDolaresInfo(
                tipoCambio, cotizacion?.Id, cotizacion?.FechaDatoUtc,
                cotizacion?.Estado ?? EstadoCotizacionDolar.SinCotizacion,
                origen, cuota.MontoTotalUsd ?? 0m, saldoUsd, pesosCancelaSaldo, SaldoUsdRestante: saldoUsd);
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

            var info = InfoDeCuota(cuota, await CotizacionEfectivaAsync(cancellationToken));
            var clienteNombre = string.Join(' ', new[] { cuota.Credito.Cliente.Nombre, cuota.Credito.Cliente.Apellido }
                .Where(valor => !string.IsNullOrWhiteSpace(valor)));
            var cobrable = info.TipoCambioId is null || info.SaldoUsd <= 0m ? (decimal?)null : info.PesosParaCancelarSaldo;

            return new PagoCuotaContextoResultado(
                cuota.Id, cuota.CreditoId, cuota.NumeroCuota, cuota.Credito.Numero, clienteNombre,
                DateOnly.FromDateTime(cuota.FechaVencimiento), _reloj.HoyComercial, cuota.Estado,
                EstadoCuotaResolver.DiasAtrasoDerivado(cuota.Estado, cuota.FechaVencimiento, _reloj.HoyComercial),
                CapitalPendiente: info.PesosParaCancelarSaldo,
                PunitorioCalculadoInformativo: null,
                EstadoCalculoPunitorio: EstadoCalculoPunitorioDetalle.SinConfiguracion, // C-07: no hay punitorio en dólares
                MotivoNoCalculoPunitorio: "Los créditos en dólares no tienen punitorio hasta definir la tasa (C-07).",
                PunitorioAplicadoPendiente: 0m,
                TotalCobrableActual: cobrable,
                HistorialCompleto: true,
                MotivoHistorialIncompleto: null,
                CuotaRowVersionBase64: Convert.ToBase64String(cuota.RowVersion))
            { Dolares = info };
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
            await ExigirMedioSinAjusteEnDolaresAsync(medioPago);

            var cotizacion = await CotizacionEfectivaAsync(cancellationToken)
                ?? throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.Conflicto, CompuertaCreditosDolarizados.MotivoSinCotizacion);
            ExigirCuotaCobrable(cuota);

            var calculo = CalcularCobroEnDolares(cuota, cotizacion.Compra, montoIngresado, adelanto);
            var info = InfoDeCuota(cuota, cotizacion) with
            {
                UsdAcreditados = calculo.Acreditacion.UsdAcreditados,
                PesosAplicados = calculo.Acreditacion.PesosAplicados,
                PesosNoAplicados = calculo.Acreditacion.PesosNoAplicados,
                CancelaSaldo = calculo.Acreditacion.CancelaSaldo,
                SaldoUsdRestante = calculo.SaldoUsd - calculo.Acreditacion.UsdAcreditados,
                UsoCotizacionVencida = cotizacion.Estado != EstadoCotizacionDolar.Vigente
            };
            var restantePesos = info.SaldoUsdRestante <= 0m
                ? 0m
                : CreditoDolaresCalculador.ImporteEnPesos(info.SaldoUsdRestante, cotizacion.Compra);
            var estado = EstadoCuotaResolver.Resolver(
                cuota.Estado, cuota.FechaVencimiento, _reloj.HoyComercial,
                (cuota.MontoPagadoUsd ?? 0m) + calculo.Acreditacion.UsdAcreditados, cuota.MontoTotalUsd ?? 0m, 0m);

            return new PagoCuotaPreviewResultado(
                cuota.Id, calculo.PesosEntregados, 0m, calculo.Acreditacion.PesosAplicados, calculo.Acreditacion.PesosNoAplicados, 0m,
                calculo.Acreditacion.PesosAplicados, 0m, restantePesos, estado, _reloj.HoyComercial,
                Convert.ToBase64String(cuota.RowVersion), 0m)
            { Dolares = info };
        }

        // ------------------------------------------------------------------ reglas puras

        private sealed record CobroDolaresCalculado(AcreditacionPagoUsd Acreditacion, decimal SaldoUsd, decimal PesosEntregados);

        /// <summary>
        /// Acredita el cobro (C-03). El adelanto no negocia importe: el servidor fija los pesos que cancelan el saldo de la última cuota
        /// completa, sin quita (el costo exacto del saldo a la cotización del día, con el redondeo acumulado de la corrida).
        /// </summary>
        private static CobroDolaresCalculado CalcularCobroEnDolares(Cuota cuota, decimal cotizacion, decimal montoIngresado, bool adelanto)
        {
            var saldoUsd = (cuota.MontoTotalUsd ?? 0m) - (cuota.MontoPagadoUsd ?? 0m);
            if (saldoUsd <= 0m)
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.Conflicto, "La cuota no tiene saldo pendiente.");

            var previos = CreditoDolaresCalculador.UsdPreviosConMismoTipoCambio(cuota.Pagos, cotizacion);
            var pesos = adelanto
                ? CreditoDolaresCalculador.PesosDeLaCorrida(previos, saldoUsd, cotizacion)
                : RedondearImporte(montoIngresado);

            var acreditacion = CreditoDolaresCalculador.AcreditarPago(pesos, cotizacion, saldoUsd, previos);
            if (!acreditacion.Valido)
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.SolicitudInvalida, acreditacion.Motivo!);
            if (adelanto && !acreditacion.CancelaSaldo)
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.SolicitudInvalida, "El adelanto cancela la cuota completa.");

            return new CobroDolaresCalculado(acreditacion, saldoUsd, pesos);
        }

        private static void ExigirCuotaCobrable(Cuota cuota)
        {
            if (cuota.Estado == EstadoCuota.Pagada)
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.Conflicto, "La cuota ya está pagada");
            if (cuota.Estado == EstadoCuota.Cancelada)
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.Conflicto, "La cuota está cancelada y no admite cobros.");
        }

        /// <summary>
        /// El recargo o descuento por medio de pago sobre un cobro en dólares no está definido (pendiente del contador, C-13): no se inventa su
        /// efecto sobre los dólares cancelados. Un medio sin ajuste (0 %) funciona normalmente.
        /// </summary>
        private async Task<TipoPago?> ExigirMedioSinAjusteEnDolaresAsync(string medioPago)
        {
            var (porcentaje, tipoPago) = await ObtenerAjusteMedioPagoAsync(medioPago);
            if (porcentaje != 0m)
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.Conflicto,
                    $"El medio de pago {medioPago} tiene un ajuste del {porcentaje:0.##}%: el efecto de un recargo o descuento sobre un cobro en dólares todavía no está definido.");
            return tipoPago;
        }

        // ------------------------------------------------------------------ cotización de cobro

        /// <summary>
        /// Cotización con la que se cobra: la vigente, o la última válida SOLO si está vencida y un SuperAdmin (rol verificado acá, en el servidor) la
        /// autoriza con motivo. Pasa por la compuerta, que además autoriza la escritura de este contexto.
        /// </summary>
        private async Task<(CotizacionDeuda Cotizacion, AutorizacionCotizacionVencida? Autorizacion)> AutorizarCobroEnDolaresAsync(string? motivoCotizacionVencida)
        {
            if (_compuertaDolares is null || _cotizacionesDolares is null)
                throw new CreditoDolarizadoNoHabilitadoException(CompuertaCreditosDolarizados.MotivoFueraDelLaboratorio);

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
                var tipoPagoMedio = await ExigirMedioSinAjusteEnDolaresAsync(medioPago);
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
                ExigirCuotaCobrable(cuota);

                var (cotizacion, autorizacionVencida) = await AutorizarCobroEnDolaresAsync(motivoCotizacionVencida);

                // Si la cotización cambió desde que se le mostró al operador, no se cobra: hay que ver la vista previa nueva y volver a confirmar.
                if (pago.TipoCambioAceptadoId != cotizacion.Id)
                    throw new PagoCuotaRechazadoException(
                        MotivoRechazoPagoCuota.Conflicto,
                        pago.TipoCambioAceptadoId is null
                            ? "Falta la cotización que se le mostró al operador: recargá la pantalla y confirmá con la vista previa."
                            : $"La cotización del dólar cambió: ahora es $ {cotizacion.Compra:N4}. Revisá la nueva vista previa y volvé a confirmar.");
                var calculo = CalcularCobroEnDolares(cuota, cotizacion.Compra, pago.MontoPagado, adelanto);
                var acreditacion = calculo.Acreditacion;

                cuota.MontoPagadoUsd = (cuota.MontoPagadoUsd ?? 0m) + acreditacion.UsdAcreditados;
                // MontoPagado (pesos) es historia: pesos efectivamente cobrados; nunca se compara con MontoTotal (equivalente congelado).
                cuota.MontoPagado += acreditacion.PesosAplicados;
                cuota.MedioPago = medioPago;
                cuota.ComprobantePago = pago.ComprobantePago;
                var observaciones = adelanto ? ComponerObservacionAdelanto(pago.Observaciones, _reloj.HoyComercial) : pago.Observaciones;
                if (!string.IsNullOrWhiteSpace(observaciones))
                    cuota.Observaciones = observaciones;

                cuota.Estado = EstadoCuotaResolver.Resolver(
                    cuota.Estado, cuota.FechaVencimiento, _reloj.HoyComercial, cuota.MontoPagadoUsd ?? 0m, cuota.MontoTotalUsd ?? 0m, 0m);
                if (cuota.Estado == EstadoCuota.Pagada)
                    cuota.FechaPago = FechaComercialComoDateTime();
                await _context.SaveChangesAsync();

                var saldoRestanteUsd = (cuota.MontoTotalUsd ?? 0m) - (cuota.MontoPagadoUsd ?? 0m);
                var movimientoCaja = await _cajaService.RegistrarMovimientoCuotaAsync(
                    cuota.Id, cuota.Credito.Numero, cuota.NumeroCuota, acreditacion.PesosAplicados, 0m, tipoPagoMedio, medioPago,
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
                    ImporteTotal = acreditacion.PesosAplicados,
                    ImporteAplicadoCuota = acreditacion.PesosAplicados,
                    ImporteAplicadoPunitorio = 0m,
                    MovimientoCajaId = movimientoCaja.Id,
                    MedioPago = medioPago,
                    Origen = OrigenPagoCuota.RegistradoPorSistema,
                    Estado = EstadoPagoCuota.Aplicado,
                    HistorialCompleto = true,
                    OperacionExternaId = pago.OperacionExternaId,
                    TipoCambioCobro = cotizacion.Compra,
                    TipoCambioCobroId = cotizacion.Id,
                    ImporteUsdAcreditado = acreditacion.UsdAcreditados,
                    ImporteAplicadoCuotaUsd = acreditacion.UsdAcreditados,
                    ImporteAplicadoPunitorioUsd = 0m,
                    TipoCambioVencidoAutorizadoPor = autorizacionVencida is null ? null : _currentUserService.GetUsername(),
                    TipoCambioVencidoMotivo = autorizacionVencida?.Motivo.Trim(),
                    TipoCambioVencidoAutorizadoUtc = autorizacionVencida is null ? null : ahora
                };
                _context.PagosCuota.Add(pagoCuota);
                await _context.SaveChangesAsync();

                await RecalcularSaldoCreditoAsync(cuota.CreditoId);
                await RecalcularPuntajeClientePorPagoAsync(cuota.Credito.ClienteId);

                if (autorizacionVencida is not null && _auditoria is not null)
                    await _auditoria.RegistrarEventoAsync(
                        "creditos", "CobroConCotizacionVencida", nameof(PagoCuota),
                        $"PagoCuota {pagoCuota.Id}, cuota {cuota.Id}, cotización {cotizacion.Compra:N4} (id {cotizacion.Id}, dato del {cotizacion.FechaDatoUtc:u}) vencida. Autorizó {_currentUserService.GetUsername()}: {autorizacionVencida.Motivo.Trim()}");

                // C-12: sin textos aprobados no se emiten documentos de un crédito en dólares; el comprobante informativo se arma al consultarlo.
                await transaction.CommitAsync();

                return new PagoCuotaAplicado(
                    cuota.Id, cuota.CreditoId, cuota.NumeroCuota, acreditacion.PesosAplicados, 0m, acreditacion.PesosAplicados, 0m, medioPago,
                    cuota.Estado, 0m,
                    saldoRestanteUsd <= 0m ? 0m : CreditoDolaresCalculador.ImporteEnPesos(saldoRestanteUsd, cotizacion.Compra),
                    _reloj.HoyComercial, movimientoCaja.Id, pagoCuota.Id, Convert.ToBase64String(cuota.RowVersion), 0m)
                {
                    Dolares = InfoDeCuota(cuota, cotizacion) with
                    {
                        UsdAcreditados = acreditacion.UsdAcreditados,
                        PesosAplicados = acreditacion.PesosAplicados,
                        PesosNoAplicados = acreditacion.PesosNoAplicados,
                        CancelaSaldo = acreditacion.CancelaSaldo,
                        SaldoUsdRestante = saldoRestanteUsd,
                        UsoCotizacionVencida = autorizacionVencida is not null
                    }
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
            var acreditadoHastaEseCobro = cuota.Pagos
                .Where(p => p.Estado == EstadoPagoCuota.Aplicado && p.Id <= previo.Id)
                .Sum(p => p.ImporteUsdAcreditado ?? 0m);
            var saldoTrasElCobro = Math.Max(0m, total - acreditadoHastaEseCobro);
            var saldoActual = Math.Max(0m, total - (cuota.MontoPagadoUsd ?? 0m));
            var tipoCambio = previo.TipoCambioCobro ?? 0m;
            var usoVencida = previo.TipoCambioVencidoAutorizadoPor is not null;
            return new PagoCuotaAplicado(
                cuota.Id, cuota.CreditoId, cuota.NumeroCuota, previo.ImporteTotal, 0m, previo.ImporteAplicadoCuota ?? previo.ImporteTotal, 0m,
                previo.MedioPago ?? string.Empty,
                saldoTrasElCobro <= 0m ? EstadoCuota.Pagada : EstadoCuota.Parcial,   // estado que dejó ESE cobro; el actual de la cuota puede ser otro
                0m,
                saldoTrasElCobro <= 0m || tipoCambio <= 0m ? 0m : CreditoDolaresCalculador.ImporteEnPesos(saldoTrasElCobro, tipoCambio),
                previo.FechaPagoComercial, previo.MovimientoCajaId ?? 0, previo.Id, Convert.ToBase64String(cuota.RowVersion), 0m)
            {
                Dolares = new PagoCuotaDolaresInfo(
                    tipoCambio, previo.TipoCambioCobroId, fechaDatoCotizacion,
                    usoVencida ? EstadoCotizacionDolar.Desactualizada : EstadoCotizacionDolar.Vigente, cuota.Credito.TipoCambioOrigen ?? 0m,
                    total, saldoTrasElCobro, 0m, previo.ImporteUsdAcreditado ?? 0m, previo.ImporteTotal, 0m,
                    saldoTrasElCobro <= 0m, saldoTrasElCobro, usoVencida)
                {
                    EsReintento = true,
                    SaldoActualUsd = saldoActual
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
