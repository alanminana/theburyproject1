using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Fase 4.8: saldo de dólares billete de una apertura. Independiente del saldo en pesos.</summary>
    public sealed record ResumenCajaDolares(decimal Inicial, decimal Ingresos, decimal Egresos)
    {
        public static readonly ResumenCajaDolares Vacio = new(0m, 0m, 0m);

        public decimal Esperado => Inicial + Ingresos - Egresos;

        /// <summary>La apertura tuvo dólares (fondo o movimientos): el cierre exige el arqueo en dólares.</summary>
        public bool TieneDolares => Inicial > 0m || Ingresos > 0m || Egresos > 0m;
    }

    /// <summary>Cálculo compartido por el servicio de caja en dólares y por el cierre de caja (que corre dentro de su propia transacción).</summary>
    public static class CajaDolaresCalculo
    {
        public static async Task<ResumenCajaDolares> CalcularAsync(AppDbContext context, int aperturaId, CancellationToken cancellationToken = default)
        {
            var inicial = await context.AperturasCaja.AsNoTracking()
                .Where(a => a.Id == aperturaId)
                .Select(a => (decimal?)a.MontoInicialUsd)
                .FirstOrDefaultAsync(cancellationToken) ?? 0m;

            var totales = await context.MovimientosCajaDolares.AsNoTracking()
                .Where(m => m.AperturaCajaId == aperturaId && !m.IsDeleted)
                .GroupBy(m => m.Tipo)
                .Select(g => new { Tipo = g.Key, Total = g.Sum(m => m.MontoUsd) })
                .ToListAsync(cancellationToken);

            return new ResumenCajaDolares(
                inicial,
                totales.Where(t => t.Tipo == TipoMovimientoCaja.Ingreso).Sum(t => t.Total),
                totales.Where(t => t.Tipo == TipoMovimientoCaja.Egreso).Sum(t => t.Total));
        }
    }

    /// <summary>Pedido de un movimiento MANUAL de dólares billete (depósito, extracción, gasto, ajuste).</summary>
    public sealed record MovimientoDolaresManual(
        int AperturaCajaId,
        TipoMovimientoCaja Tipo,
        ConceptoMovimientoCaja Concepto,
        decimal MontoUsd,
        string Descripcion,
        string? Referencia,
        string? Observaciones,
        Guid IdempotencyKey);

    /// <summary>
    /// Fase 4.8: el cliente paga en DÓLARES BILLETE un importe en pesos ya registrado en caja: una venta en efectivo o el cobro de una
    /// cuota de un crédito en dólares. La operación no cambia (sigue en su moneda comercial); cambia la moneda cobrada.
    /// Exactamente uno de <paramref name="VentaId"/> o <paramref name="PagoCuotaId"/>.
    /// </summary>
    /// <param name="CotizacionAceptadaId">Cotización que se mostró al cajero: si ya no es la que corresponde, no se registra nada.</param>
    public sealed record RecepcionDolares(
        int AperturaCajaId,
        decimal MontoUsd,
        int? VentaId,
        int? PagoCuotaId,
        int CotizacionAceptadaId,
        Guid IdempotencyKey);

    /// <summary>Resultado de una recepción: pesos que cubrió y vuelto en pesos entregado.</summary>
    public sealed record ResultadoRecepcionDolares(
        MovimientoCajaDolares Movimiento,
        decimal TipoCambio,
        decimal EquivalentePesos,
        decimal AplicadoPesos,
        decimal VueltoPesos,
        bool EsReintento);

    /// <summary>Lo que falta cubrir de una operación y con qué cotización se reciben los dólares.</summary>
    public sealed record PendienteRecepcion(
        string Operacion,
        decimal TotalPesos,
        decimal RecibidoPesos,
        decimal PendientePesos,
        decimal TipoCambio,
        int CotizacionId,
        string OrigenCotizacion);

    public interface ICajaDolaresService
    {
        /// <summary>Null si la caja en dólares está disponible; si no, el motivo (compuerta de dolarización: hoy, solo el laboratorio).</summary>
        string? MotivoNoDisponible();

        Task<ResumenCajaDolares> ObtenerResumenAsync(int aperturaId, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<MovimientoCajaDolares>> ObtenerMovimientosAsync(int aperturaId, CancellationToken cancellationToken = default);

        Task<MovimientoCajaDolares> RegistrarManualAsync(MovimientoDolaresManual pedido, string usuario, CancellationToken cancellationToken = default);

        /// <summary>Pendiente en pesos de la operación y cotización a usar. Lanza InvalidOperationException si no admite dólares billete.</summary>
        Task<PendienteRecepcion> ObtenerPendienteAsync(int aperturaId, int? ventaId, int? pagoCuotaId, CancellationToken cancellationToken = default);

        /// <summary>Dólares billete recibidos por una venta o un cobro de cuota (moneda cobrada), del más viejo al más nuevo.</summary>
        Task<List<MovimientoCajaDolares>> ObtenerRecepcionesAsync(int? ventaId, int? pagoCuotaId, CancellationToken cancellationToken = default);

        /// <summary>Turno de caja donde se asentó el cobro en efectivo de la venta o de la cuota (null si no hay).</summary>
        Task<int?> ResolverAperturaAsync(int? ventaId, int? pagoCuotaId, CancellationToken cancellationToken = default);

        Task<ResultadoRecepcionDolares> RecibirAsync(RecepcionDolares pedido, string usuario, CancellationToken cancellationToken = default);
    }

    public sealed class CajaDolaresService(
        AppDbContext context,
        ICompuertaDolarizacion compuerta,
        IRelojComercial reloj,
        ILogger<CajaDolaresService> logger,
        ICotizacionDeudaProvider? cotizaciones = null) : ICajaDolaresService
    {
        /// <summary>
        /// D48-02: el vuelto se entrega en pesos y tiene que ser menor que el equivalente de este importe en dólares (el billete más grande):
        /// una entrega mayor no es un pago con vuelto sino una compra de dólares, que no se hace por acá.
        /// </summary>
        public const decimal BilleteMayorUsd = 100m;

        private static readonly EstadoVenta[] EstadosCobrados = { EstadoVenta.Confirmada, EstadoVenta.Facturada, EstadoVenta.Entregada };

        /// <summary>Conceptos admitidos para un movimiento manual de dólares, por sentido.</summary>
        public static readonly IReadOnlyDictionary<TipoMovimientoCaja, ConceptoMovimientoCaja[]> ConceptosManuales =
            new Dictionary<TipoMovimientoCaja, ConceptoMovimientoCaja[]>
            {
                [TipoMovimientoCaja.Ingreso] = new[] { ConceptoMovimientoCaja.DepositoEfectivo, ConceptoMovimientoCaja.AjusteCaja, ConceptoMovimientoCaja.Otro },
                [TipoMovimientoCaja.Egreso] = new[] { ConceptoMovimientoCaja.ExtraccionEfectivo, ConceptoMovimientoCaja.GastoOperativo, ConceptoMovimientoCaja.AjusteCaja, ConceptoMovimientoCaja.Otro }
            };

        public const decimal MaximoUsd = 1_000_000m;

        public static string NombreConcepto(ConceptoMovimientoCaja concepto) => concepto switch
        {
            ConceptoMovimientoCaja.DepositoEfectivo => "Depósito",
            ConceptoMovimientoCaja.ExtraccionEfectivo => "Extracción",
            ConceptoMovimientoCaja.GastoOperativo => "Gasto operativo",
            ConceptoMovimientoCaja.AjusteCaja => "Ajuste de caja",
            ConceptoMovimientoCaja.VentaEfectivo => "Cobro de venta",
            ConceptoMovimientoCaja.CobroCuota => "Cobro de cuota",
            ConceptoMovimientoCaja.AnticipoCredito => "Anticipo",
            ConceptoMovimientoCaja.DevolucionCliente => "Devolución",
            ConceptoMovimientoCaja.CambioMoneda => "Cambio de moneda",
            _ => "Otro"
        };

        public string? MotivoNoDisponible() => compuerta.MotivoDeBloqueo(context);

        public Task<ResumenCajaDolares> ObtenerResumenAsync(int aperturaId, CancellationToken cancellationToken = default) =>
            CajaDolaresCalculo.CalcularAsync(context, aperturaId, cancellationToken);

        public async Task<IReadOnlyList<MovimientoCajaDolares>> ObtenerMovimientosAsync(int aperturaId, CancellationToken cancellationToken = default) =>
            await context.MovimientosCajaDolares.AsNoTracking()
                .Where(m => m.AperturaCajaId == aperturaId && !m.IsDeleted)
                .OrderByDescending(m => m.FechaMovimiento).ThenByDescending(m => m.Id)
                .ToListAsync(cancellationToken);

        public async Task<PendienteRecepcion> ObtenerPendienteAsync(int aperturaId, int? ventaId, int? pagoCuotaId, CancellationToken cancellationToken = default)
        {
            if (MotivoNoDisponible() is { } motivo)
                throw new InvalidOperationException("La caja en dólares no está disponible: " + motivo);
            if (ventaId.HasValue == pagoCuotaId.HasValue)
                throw new InvalidOperationException("Indicá una venta o un cobro de cuota.");

            if (ventaId is { } idVenta)
            {
                var venta = await context.Ventas.AsNoTracking()
                    .Where(v => v.Id == idVenta && !v.IsDeleted)
                    .Select(v => new { v.Numero, v.Estado, v.TipoPago })
                    .FirstOrDefaultAsync(cancellationToken)
                    ?? throw new InvalidOperationException("La venta no existe.");
                if (!EstadosCobrados.Contains(venta.Estado) || venta.TipoPago != TipoPago.Efectivo)
                    throw new InvalidOperationException("Solo se reciben dólares billete en una venta en efectivo ya confirmada.");

                var ingreso = await context.MovimientosCaja.AsNoTracking()
                    .Where(IngresoVentaCaja.Directo(idVenta))
                    .Select(m => new { m.AperturaCajaId, m.Monto })
                    .FirstOrDefaultAsync(cancellationToken)
                    ?? throw new InvalidOperationException("La venta no tiene su cobro en efectivo registrado en caja.");
                if (ingreso.AperturaCajaId != aperturaId)
                    throw new InvalidOperationException("El cobro de esta venta se registró en otro turno de caja: los dólares se reciben en ese turno.");

                var cotizacion = cotizaciones is null ? null : await cotizaciones.ObtenerAsync(cancellationToken);
                if (cotizacion is null || cotizacion.Estado != EstadoCotizacionDolar.Vigente || cotizacion.Compra <= 0m)
                    throw new InvalidOperationException("No hay una cotización del dólar vigente: no se pueden recibir dólares billete.");

                // El equivalente de la recepción que completa la operación incluye el vuelto: lo cubierto nunca pasa del total.
                var recibido = Math.Min(ingreso.Monto, await RecibidoPesosAsync(m => m.VentaId == idVenta, cancellationToken));
                return new PendienteRecepcion($"Venta {venta.Numero}", ingreso.Monto, recibido, ingreso.Monto - recibido,
                    cotizacion.Compra, cotizacion.Id, "dólar oficial comprador vigente");
            }

            var idPago = pagoCuotaId!.Value;
            // Opt-in explícito: el cobro es de una cuota de un crédito en dólares (filtrados por defecto).
            var pago = await context.PagosCuota.ConCreditosEnDolares().AsNoTracking()
                .Where(p => p.Id == idPago && !p.IsDeleted && p.Estado == EstadoPagoCuota.Aplicado)
                .Select(p => new { p.MovimientoCajaId, p.TipoCambioCobro, p.TipoCambioCobroId, p.ImporteCobrado, p.MedioPago, Credito = p.Cuota.Credito.Numero, p.Cuota.NumeroCuota })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("El cobro de la cuota no existe o fue anulado.");
            if (pago.TipoCambioCobro is not { } tc || pago.TipoCambioCobroId is not { } tcId || pago.ImporteCobrado is not { } cobrado)
                throw new InvalidOperationException("Solo se reciben dólares billete en el cobro de una cuota de un crédito en dólares.");
            var movimientoPesos = await context.MovimientosCaja.AsNoTracking()
                .Where(m => m.Id == pago.MovimientoCajaId && !m.IsDeleted)
                .Select(m => new { m.AperturaCajaId, m.TipoPago })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("El cobro no tiene su movimiento de caja.");
            if (movimientoPesos.TipoPago != TipoPago.Efectivo)
                throw new InvalidOperationException("Solo se reciben dólares billete en un cobro en efectivo.");
            if (movimientoPesos.AperturaCajaId != aperturaId)
                throw new InvalidOperationException("El cobro se registró en otro turno de caja: los dólares se reciben en ese turno.");

            var recibidoCuota = Math.Min(cobrado, await RecibidoPesosAsync(m => m.PagoCuotaId == idPago, cancellationToken));
            // Misma cotización del cobro: la deuda en dólares ya se canceló con ella, así la caja en pesos queda exacta.
            return new PendienteRecepcion($"Crédito {pago.Credito}, cuota {pago.NumeroCuota}", cobrado, recibidoCuota, cobrado - recibidoCuota,
                tc, tcId, "cotización del cobro");
        }

        public async Task<List<MovimientoCajaDolares>> ObtenerRecepcionesAsync(int? ventaId, int? pagoCuotaId, CancellationToken cancellationToken = default)
        {
            if (ventaId.HasValue == pagoCuotaId.HasValue)
                return new List<MovimientoCajaDolares>();
            return await context.MovimientosCajaDolares.AsNoTracking()
                .Where(m => !m.IsDeleted && m.MovimientoCajaPesosId != null)
                .Where(m => ventaId.HasValue ? m.VentaId == ventaId : m.PagoCuotaId == pagoCuotaId)
                .OrderBy(m => m.FechaMovimiento).ThenBy(m => m.Id)
                .ToListAsync(cancellationToken);
        }

        public async Task<int?> ResolverAperturaAsync(int? ventaId, int? pagoCuotaId, CancellationToken cancellationToken = default)
        {
            if (ventaId is { } idVenta)
                return await context.MovimientosCaja.AsNoTracking()
                    .Where(IngresoVentaCaja.Directo(idVenta))
                    .Select(m => (int?)m.AperturaCajaId)
                    .FirstOrDefaultAsync(cancellationToken);
            if (pagoCuotaId is { } idPago)
                return await context.PagosCuota.ConCreditosEnDolares().AsNoTracking()
                    .Where(p => p.Id == idPago && !p.IsDeleted && p.MovimientoCajaId != null)
                    .Join(context.MovimientosCaja, p => p.MovimientoCajaId, m => (int?)m.Id, (p, m) => (int?)m.AperturaCajaId)
                    .FirstOrDefaultAsync(cancellationToken);
            return null;
        }

        private async Task<decimal> RecibidoPesosAsync(System.Linq.Expressions.Expression<Func<MovimientoCajaDolares, bool>> filtro, CancellationToken cancellationToken) =>
            await context.MovimientosCajaDolares.AsNoTracking()
                .Where(m => !m.IsDeleted && m.MovimientoCajaPesosId != null)
                .Where(filtro)
                .SumAsync(m => (decimal?)m.EquivalentePesos, cancellationToken) ?? 0m;

        public async Task<ResultadoRecepcionDolares> RecibirAsync(RecepcionDolares pedido, string usuario, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(pedido);
            ArgumentException.ThrowIfNullOrWhiteSpace(usuario);
            if (pedido.IdempotencyKey == Guid.Empty)
                throw new InvalidOperationException("La clave de la operación no es válida. Recargá el formulario.");
            if (pedido.MontoUsd <= 0m || pedido.MontoUsd > MaximoUsd || decimal.Round(pedido.MontoUsd, 2) != pedido.MontoUsd)
                throw new InvalidOperationException("Ingresá los dólares recibidos: mayor a cero, con hasta dos decimales.");

            var propia = context.Database.CurrentTransaction is null;
            await using var transaccion = propia ? await context.Database.BeginTransactionAsync(cancellationToken) : null;
            await AperturaCajaConcurrencia.BloquearAsync(context, pedido.AperturaCajaId, cancellationToken);

            var previo = await context.MovimientosCajaDolares.AsNoTracking()
                .FirstOrDefaultAsync(m => m.IdempotencyKey == pedido.IdempotencyKey, cancellationToken);
            if (previo is not null)
            {
                if (previo.AperturaCajaId != pedido.AperturaCajaId || previo.Usuario != usuario || previo.MovimientoCajaPesosId is null)
                    throw new InvalidOperationException("La clave de la operación ya se usó en otro movimiento. Recargá el formulario.");
                // Reintento: se devuelve lo ya registrado (el vuelto quedó en las observaciones del movimiento original).
                return new ResultadoRecepcionDolares(previo, previo.TipoCambio!.Value, previo.EquivalentePesos!.Value,
                    previo.EquivalentePesos!.Value, 0m, EsReintento: true);
            }

            var apertura = await AperturaCajaConcurrencia.LeerAsync(context, pedido.AperturaCajaId, cancellationToken)
                ?? throw new InvalidOperationException("Apertura de caja no encontrada.");
            if (apertura.Cerrada)
                throw new InvalidOperationException("No se pueden recibir dólares en una caja cerrada.");
            if (CajaService.EsAperturaVencida(apertura, reloj.HoyComercial, reloj.ZonaComercial))
                throw new InvalidOperationException("La caja quedó abierta desde el día anterior. Debés cerrarla antes de poder operar.");

            // Bajo el lock de la apertura: el pendiente y la cotización se leen ya serializados con otras recepciones del turno.
            var pendiente = await ObtenerPendienteAsync(pedido.AperturaCajaId, pedido.VentaId, pedido.PagoCuotaId, cancellationToken);
            if (pendiente.CotizacionId != pedido.CotizacionAceptadaId)
                throw new InvalidOperationException("La cotización del dólar cambió desde que se mostró. Revisá el nuevo equivalente y confirmá otra vez.");
            if (pendiente.PendientePesos <= 0m)
                throw new InvalidOperationException("Esta operación ya está cubierta: no queda importe en pesos por recibir en dólares.");

            var equivalente = Math.Round(pedido.MontoUsd * pendiente.TipoCambio, 2, MidpointRounding.AwayFromZero);
            var vuelto = Math.Max(0m, equivalente - pendiente.PendientePesos);
            var aplicado = equivalente - vuelto;
            if (vuelto >= Math.Round(BilleteMayorUsd * pendiente.TipoCambio, 2, MidpointRounding.AwayFromZero))
                throw new InvalidOperationException(
                    $"Los dólares entregados superan lo que falta cubrir (${pendiente.PendientePesos:N2}) por US$ {BilleteMayorUsd:N0} o más: el vuelto sería ${vuelto:N2}. Recibí menos dólares.");

            // La caja en pesos entrega el equivalente: lo que la operación había ingresado en pesos (y el vuelto) sale en efectivo.
            var fisico = CajaService.CalcularResumenFisico(await context.AperturasCaja.AsNoTracking()
                .Include(a => a.Movimientos).FirstAsync(a => a.Id == pedido.AperturaCajaId, cancellationToken));
            if (equivalente > fisico.CajaFisicaEsperada)
                throw new InvalidOperationException(
                    $"No hay pesos suficientes en la caja para el cambio (${equivalente:N2}; disponibles ${Math.Max(0m, fisico.CajaFisicaEsperada):N2}).");

            var ahora = DateTime.UtcNow;
            var detalle = $"{pendiente.Operacion}: US$ {pedido.MontoUsd:N2} a $ {pendiente.TipoCambio:N2} ({pendiente.OrigenCotizacion})";
            var egresoPesos = new MovimientoCaja
            {
                AperturaCajaId = pedido.AperturaCajaId,
                FechaMovimiento = ahora,
                Tipo = TipoMovimientoCaja.Egreso,
                Concepto = ConceptoMovimientoCaja.CambioMoneda,
                Monto = equivalente,
                TipoPago = TipoPago.Efectivo,
                Descripcion = $"Cambio por dólares billete · {detalle}",
                Referencia = pendiente.Operacion,
                Observaciones = vuelto > 0m ? $"Incluye vuelto en pesos ${vuelto:N2}" : null,
                Usuario = usuario,
                CreatedAt = ahora
            };
            context.MovimientosCaja.Add(egresoPesos);
            await context.SaveChangesAsync(cancellationToken);

            var ingresoUsd = new MovimientoCajaDolares
            {
                AperturaCajaId = pedido.AperturaCajaId,
                FechaMovimiento = ahora,
                Tipo = TipoMovimientoCaja.Ingreso,
                Concepto = pedido.VentaId.HasValue ? ConceptoMovimientoCaja.VentaEfectivo : ConceptoMovimientoCaja.CobroCuota,
                MontoUsd = pedido.MontoUsd,
                TipoCambio = pendiente.TipoCambio,
                EquivalentePesos = equivalente,
                TipoCambioCotizacionId = pendiente.CotizacionId,
                Descripcion = detalle,
                Referencia = pendiente.Operacion,
                Observaciones = vuelto > 0m ? $"Vuelto en pesos ${vuelto:N2}" : null,
                VentaId = pedido.VentaId,
                PagoCuotaId = pedido.PagoCuotaId,
                MovimientoCajaPesosId = egresoPesos.Id,
                Usuario = usuario,
                IdempotencyKey = pedido.IdempotencyKey,
                CreatedAt = ahora
            };
            context.MovimientosCajaDolares.Add(ingresoUsd);
            await context.SaveChangesAsync(cancellationToken);
            if (transaccion is not null)
                await transaccion.CommitAsync(cancellationToken);

            logger.LogInformation("Recepción de dólares billete: {Operacion} US$ {Usd:N2} a {Tc} = ${Pesos:N2} (vuelto ${Vuelto:N2}) por {Usuario}",
                pendiente.Operacion, pedido.MontoUsd, pendiente.TipoCambio, equivalente, vuelto, usuario);
            return new ResultadoRecepcionDolares(ingresoUsd, pendiente.TipoCambio, equivalente, aplicado, vuelto, EsReintento: false);
        }

        public async Task<MovimientoCajaDolares> RegistrarManualAsync(MovimientoDolaresManual pedido, string usuario, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(pedido);
            ArgumentException.ThrowIfNullOrWhiteSpace(usuario);
            if (MotivoNoDisponible() is { } motivo)
                throw new InvalidOperationException("La caja en dólares no está disponible: " + motivo);
            if (pedido.IdempotencyKey == Guid.Empty)
                throw new InvalidOperationException("La clave de la operación no es válida. Recargá el formulario.");
            if (!ConceptosManuales.TryGetValue(pedido.Tipo, out var conceptos) || !conceptos.Contains(pedido.Concepto))
                throw new InvalidOperationException("El concepto no corresponde a un movimiento manual de dólares.");
            if (pedido.MontoUsd <= 0m || pedido.MontoUsd > MaximoUsd || decimal.Round(pedido.MontoUsd, 2) != pedido.MontoUsd)
                throw new InvalidOperationException("Ingresá un importe en dólares mayor a cero, con hasta dos decimales.");
            if (string.IsNullOrWhiteSpace(pedido.Descripcion))
                throw new InvalidOperationException("La descripción es obligatoria.");

            var propia = context.Database.CurrentTransaction is null;
            await using var transaccion = propia ? await context.Database.BeginTransactionAsync(cancellationToken) : null;

            // Mismo lock que los movimientos en pesos y el cierre: un cierre en curso ve este movimiento o lo rechaza.
            await AperturaCajaConcurrencia.BloquearAsync(context, pedido.AperturaCajaId, cancellationToken);

            var previo = await context.MovimientosCajaDolares.AsNoTracking()
                .FirstOrDefaultAsync(m => m.IdempotencyKey == pedido.IdempotencyKey, cancellationToken);
            if (previo is not null)
            {
                if (previo.AperturaCajaId != pedido.AperturaCajaId || previo.Usuario != usuario)
                    throw new InvalidOperationException("La clave de la operación ya se usó en otro movimiento. Recargá el formulario.");
                return previo;
            }

            var apertura = await AperturaCajaConcurrencia.LeerAsync(context, pedido.AperturaCajaId, cancellationToken)
                ?? throw new InvalidOperationException("Apertura de caja no encontrada.");
            if (apertura.Cerrada)
                throw new InvalidOperationException("No se pueden registrar movimientos en una caja cerrada.");
            if (CajaService.EsAperturaVencida(apertura, reloj.HoyComercial, reloj.ZonaComercial))
                throw new InvalidOperationException("La caja quedó abierta desde el día anterior. Debés cerrarla antes de poder operar.");

            if (pedido.Tipo == TipoMovimientoCaja.Egreso)
            {
                // Los dólares billete no pueden quedar en negativo: no hay supervisor que lo habilite.
                var saldo = (await CajaDolaresCalculo.CalcularAsync(context, pedido.AperturaCajaId, cancellationToken)).Esperado;
                if (pedido.MontoUsd > saldo)
                    throw new InvalidOperationException(
                        $"El egreso (US$ {pedido.MontoUsd:N2}) supera los dólares disponibles en la caja (US$ {saldo:N2}).");
            }

            var movimiento = new MovimientoCajaDolares
            {
                AperturaCajaId = pedido.AperturaCajaId,
                FechaMovimiento = DateTime.UtcNow,
                Tipo = pedido.Tipo,
                Concepto = pedido.Concepto,
                MontoUsd = pedido.MontoUsd,
                Descripcion = pedido.Descripcion.Trim(),
                Referencia = string.IsNullOrWhiteSpace(pedido.Referencia) ? null : pedido.Referencia.Trim(),
                Observaciones = string.IsNullOrWhiteSpace(pedido.Observaciones) ? null : pedido.Observaciones.Trim(),
                Usuario = usuario,
                IdempotencyKey = pedido.IdempotencyKey,
                CreatedAt = DateTime.UtcNow
            };
            context.MovimientosCajaDolares.Add(movimiento);
            await context.SaveChangesAsync(cancellationToken);
            if (transaccion is not null)
                await transaccion.CommitAsync(cancellationToken);

            logger.LogInformation("Movimiento de dólares: {Tipo} US$ {Monto:N2} en la apertura {Apertura} por {Usuario}",
                pedido.Tipo, pedido.MontoUsd, pedido.AperturaCajaId, usuario);
            return movimiento;
        }
    }
}
