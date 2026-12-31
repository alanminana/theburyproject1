using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;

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
    /// <param name="ExigeCubrirTodo">
    /// Cobro elegido en dólares al confirmar la operación: los dólares tienen que cubrir todo lo que ingresó en pesos (con vuelto en pesos).
    /// Un pago mixto no se registra así: sin registro de qué parte se cobró en pesos, otra recepción podría volver a convertirla.
    /// </param>
    public sealed record RecepcionDolares(
        int AperturaCajaId,
        decimal MontoUsd,
        int? VentaId,
        int? PagoCuotaId,
        int CotizacionAceptadaId,
        Guid IdempotencyKey,
        bool ExigeCubrirTodo = false,
        // Fase 4.9: venta pactada en USD cobrada al confirmar. Los billetes cubren el total PACTADO en dólares (no su equivalente redondeado
        // en pesos) y el excedente en dólares vuelve en pesos a la misma cotización.
        decimal? TotalPactadoUsd = null,
        // Etapa 2 (decisión 4, pagos mixtos): «Pesos y dólares» al confirmar una venta. Los billetes cubren una parte (sin vuelto) y el resto se cobró
        // en pesos en la misma confirmación: no queda un cobro en dólares pendiente. Solo como primera recepción de la venta.
        bool RestoEnPesos = false);

    /// <summary>
    /// Moneda de cobro elegida ANTES de confirmar una venta en efectivo: los dólares billete se reciben en la misma transacción que la confirmación
    /// (ingreso en pesos, cambio y dólares), así nunca queda un ingreso en pesos que no ocurrió.
    /// </summary>
    /// <param name="RestoEnPesos">Etapa 2 (decisión 4): pago mixto; los dólares cubren una parte y el resto se cobra en pesos en efectivo.</param>
    public sealed record CobroDolaresConfirmacion(decimal MontoUsd, int CotizacionAceptadaId, Guid IdempotencyKey, bool RestoEnPesos = false);

    /// <summary>
    /// Fase 4.9 (D49-P1): anticipo de una venta pactada en USD financiada con crédito, pagado en dólares billete al confirmar la venta. Se recibe en
    /// la MISMA transacción que la confirmación, contra el ingreso del anticipo en pesos ya asentado (<paramref name="MovimientoAnticipoId"/>), a la
    /// cotización del pacto. Los importes salen de la venta y del crédito persistidos; el pedido solo los identifica.
    /// </summary>
    public sealed record AnticipoBilletePacto(int AperturaCajaId, int VentaId, int CreditoId, int MovimientoAnticipoId, decimal MontoUsd);

    /// <summary>Lo que la pantalla necesita para ofrecer el cobro en dólares al confirmar: cotización a usar y tope del vuelto.</summary>
    public sealed record CondicionesCobroDolares(int CotizacionId, decimal TipoCambio, decimal VueltoMaximoUsd, string OrigenCotizacion);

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
        string OrigenCotizacion,
        // Fase 4.9: una venta pactada en USD solo recibe dólares al confirmarse; después no se ofrece ni se declara (MotivoVentaPactadaUsd).
        bool VentaPactadaEnDolares = false);

    /// <summary>
    /// Fase 4.8 (D48-04): cobros en dólares declarados y no completados. El cierre de caja los verifica bajo su propio lock y en su transacción.
    /// </summary>
    public static class CobrosDolaresPendientesCierre
    {
        /// <summary>
        /// Resuelve como <see cref="EstadoCobroDolaresPendiente.OperacionAnulada"/> los de operaciones que ya no admiten dólares (venta cancelada,
        /// cobro anulado) y lanza si queda alguno pendiente: la caja no puede cerrar con un ingreso en pesos que en realidad fueron dólares.
        /// </summary>
        public static async Task VerificarAsync(AppDbContext context, int aperturaId, string usuario, CancellationToken cancellationToken = default)
        {
            var pendientes = await context.CobrosDolaresPendientes
                .Where(p => p.AperturaCajaId == aperturaId && p.Estado == EstadoCobroDolaresPendiente.Pendiente && !p.IsDeleted)
                .ToListAsync(cancellationToken);
            if (pendientes.Count == 0)
                return;

            var bloquean = new List<string>();
            foreach (var p in pendientes)
            {
                if (await OperacionVigenteAsync(context, p, cancellationToken))
                {
                    bloquean.Add(p.Operacion);
                    continue;
                }
                p.Estado = EstadoCobroDolaresPendiente.OperacionAnulada;
                p.ResueltoPor = usuario;
                p.FechaResolucion = DateTime.UtcNow;
            }

            if (bloquean.Count > 0)
                throw new InvalidOperationException(
                    $"Hay cobros en dólares billete sin completar: {string.Join(", ", bloquean)}. Registrá los dólares recibidos o, si se cobró en pesos, " +
                    "descartá el cobro en dólares indicando el motivo. Recién entonces se puede cerrar la caja.");
            await context.SaveChangesAsync(cancellationToken);
        }

        internal static async Task<bool> OperacionVigenteAsync(AppDbContext context, CobroDolaresPendiente p, CancellationToken cancellationToken)
        {
            if (p.VentaId is { } ventaId)
                return await context.Ventas.AsNoTracking()
                    .AnyAsync(v => v.Id == ventaId && !v.IsDeleted && CajaDolaresService.EstadosCobrados.Contains(v.Estado), cancellationToken);
            // Opt-in explícito: puede ser la cuota de un crédito en dólares (filtrados por defecto).
            return await context.PagosCuota.ConCreditosEnDolares().AsNoTracking()
                .AnyAsync(x => x.Id == p.PagoCuotaId && !x.IsDeleted && x.Estado == EstadoPagoCuota.Aplicado, cancellationToken);
        }
    }

    public interface ICajaDolaresService
    {
        /// <summary>
        /// Null si el usuario actual puede operar dólares billete en la caja (permiso <c>caja.dolares</c>); si no, el motivo. Abrir con fondo en dólares,
        /// recibir, declarar, movimientos y traslados lo exigen; el arqueo del cierre, descartar un cobro pendiente y devolver dólares ya recibidos no.
        /// </summary>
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

        /// <summary>Fase 4.9 (D49-P1): recibe en dólares billete el anticipo de una venta en USD financiada. Exige la transacción de la confirmación.</summary>
        Task<MovimientoCajaDolares> RecibirAnticipoPactoAsync(AnticipoBilletePacto pedido, string usuario, CancellationToken cancellationToken = default);

        /// <summary>Condiciones para cobrar una venta en dólares billete al confirmarla; null si la caja en dólares no está disponible o no hay cotización vigente.</summary>
        Task<CondicionesCobroDolares?> ObtenerCondicionesVentaAsync(CancellationToken cancellationToken = default);

        /// <summary>D48-02: tope del vuelto en dólares (configurable, nunca más de US$ 100).</summary>
        Task<decimal> ObtenerVueltoMaximoUsdAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// D48-04: el cajero declara que la operación se cobra en dólares billete. Queda pendiente (y bloquea el cierre) hasta que la recepción
        /// la cubra o alguien la descarte con motivo. Si ya hay una declaración abierta para la operación, la devuelve.
        /// </summary>
        Task<CobroDolaresPendiente> DeclararAsync(int aperturaId, int? ventaId, int? pagoCuotaId, string usuario, CancellationToken cancellationToken = default);

        /// <summary>Cobros en dólares declarados y no completados de la apertura.</summary>
        Task<IReadOnlyList<CobroDolaresPendiente>> ObtenerPendientesAsync(int aperturaId, CancellationToken cancellationToken = default);

        /// <summary>Declaración abierta de la operación, o null.</summary>
        Task<CobroDolaresPendiente?> ObtenerDeclaracionAbiertaAsync(int? ventaId, int? pagoCuotaId, CancellationToken cancellationToken = default);

        /// <summary>Lo que falta de la operación se cobró en pesos: cierra la declaración con motivo (auditado). La caja debe estar abierta.</summary>
        Task DescartarAsync(int pendienteId, string motivo, string usuario, CancellationToken cancellationToken = default);

        /// <summary>
        /// Etapa 2 (decisión 5): egreso en dólares billete de la parte de una devolución que la venta cobró en dólares (<see cref="ReembolsoDolares"/>).
        /// Corre en la transacción de la devolución, en el turno abierto <paramref name="aperturaId"/>, y no puede dejar los dólares en negativo.
        /// </summary>
        Task<MovimientoCajaDolares> ReembolsarDevolucionAsync(int aperturaId, int devolucionId, string numeroDevolucion, int ventaId, string ventaNumero,
            ReembolsoEnDolares reembolso, string usuario, CancellationToken cancellationToken = default);
    }

    public sealed class CajaDolaresService(
        AppDbContext context,
        IPermisosDolares permisos,
        IRelojComercial reloj,
        ILogger<CajaDolaresService> logger,
        ICotizacionDeudaProvider? cotizaciones = null,
        ISeguridadAuditoriaService? auditoria = null) : ICajaDolaresService
    {
        /// <summary>
        /// D48-02: el vuelto se entrega en pesos y tiene que ser menor que el equivalente de un tope en dólares: una entrega mayor no es un pago
        /// con vuelto sino una compra de dólares, que no se hace por acá. El tope es configurable (<see cref="ConfiguracionMoneda.VueltoMaximoUsd"/>)
        /// y nunca supera el billete más grande.
        /// </summary>
        public const decimal BilleteMayorUsd = 100m;

        public const string ModuloAuditoria = "caja";
        public const string AccionDescarte = "DescarteCobroDolares";

        /// <summary>Fase 4.9: por qué una venta pactada en USD no recibe dólares billete después de confirmarse.</summary>
        public const string MotivoVentaPactadaUsd =
            "Esta venta está pactada en dólares: los dólares billete se reciben al confirmarla, todos o una parte con «Pesos y dólares». Recibirlos después usaría otra cotización que la del pacto.";

        internal static readonly EstadoVenta[] EstadosCobrados = { EstadoVenta.Confirmada, EstadoVenta.Facturada, EstadoVenta.Entregada };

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
            ConceptoMovimientoCaja.TrasladoEntreCajas => "Traslado entre cajas",
            _ => "Otro"
        };

        public string? MotivoNoDisponible() => permisos.MotivoSinCajaDolares();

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
                    .Select(v => new { v.Numero, v.Estado, v.TipoPago, v.MonedaComercial })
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
                    throw new ConfiguracionFaltanteException(FaltaConfiguracion.CotizacionDolar,
                        "No hay una cotización del dólar vigente: no se pueden recibir dólares billete.");

                // El equivalente de la recepción que completa la operación incluye el vuelto: lo cubierto nunca pasa del total.
                var recibido = Math.Min(ingreso.Monto, await RecibidoPesosAsync(m => m.VentaId == idVenta, cancellationToken));
                return new PendienteRecepcion($"Venta {venta.Numero}", ingreso.Monto, recibido, ingreso.Monto - recibido,
                    cotizacion.Compra, cotizacion.Id, "dólar oficial comprador vigente", venta.MonedaComercial == CodigoMoneda.USD);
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
            // Defensa en profundidad: recibir dólares billete exige caja.dolares también en el servicio (no solo en el controlador).
            if (MotivoNoDisponible() is { } sinPermiso)
                throw new InvalidOperationException(sinPermiso);
            if (pedido.IdempotencyKey == Guid.Empty)
                throw new InvalidOperationException("La clave de la operación no es válida. Recargá el formulario.");
            if (pedido.MontoUsd <= 0m || pedido.MontoUsd > MaximoUsd || decimal.Round(pedido.MontoUsd, 2) != pedido.MontoUsd)
                throw new InvalidOperationException("Ingresá los dólares recibidos: mayor a cero, con hasta dos decimales.");

            var propia = context.Database.CurrentTransaction is null;
            await using var transaccion = propia ? await context.Database.BeginTransactionAsync(cancellationToken) : null;
            // Etapa 2: la recepción de una venta toma primero el lock de la venta (mismo orden venta → apertura que confirmar, cancelar y devolver):
            // un reembolso en dólares de la misma venta no puede repartirse con recepciones a medio registrar.
            if (pedido.VentaId is { } ventaBloqueada)
                await VentaConcurrencia.BloquearYObtenerEstadoAsync(context, ventaBloqueada, cancellationToken);
            await AperturaCajaConcurrencia.BloquearAsync(context, pedido.AperturaCajaId, cancellationToken);

            var previo = await context.MovimientosCajaDolares.AsNoTracking()
                .FirstOrDefaultAsync(m => m.IdempotencyKey == pedido.IdempotencyKey, cancellationToken);
            if (previo is not null)
            {
                // Reintento: solo con los MISMOS datos; devuelve exactamente el resultado original (vuelto y aplicado guardados).
                if (previo.AperturaCajaId != pedido.AperturaCajaId || previo.Usuario != usuario || previo.MovimientoCajaPesosId is null
                    || previo.MontoUsd != pedido.MontoUsd || previo.VentaId != pedido.VentaId || previo.PagoCuotaId != pedido.PagoCuotaId
                    || previo.TipoCambioCotizacionId != pedido.CotizacionAceptadaId
                    || previo.TipoCambio is not { } tcPrevio || previo.EquivalentePesos is not { } equivalentePrevio)
                    throw new InvalidOperationException("La clave de la operación ya se usó con otros datos. Recargá el formulario.");
                // Recepción anterior a la columna con vuelto (la migración solo completa las que no tuvieron): no se inventa el resultado.
                if (previo.VueltoPesos is not { } vueltoPrevio)
                    throw new InvalidOperationException(
                        $"Esta recepción ya estaba registrada (movimiento #{previo.Id}) y no guarda su vuelto: revisala en el detalle de la caja. No se registró nada nuevo.");
                return new ResultadoRecepcionDolares(previo, tcPrevio, equivalentePrevio, equivalentePrevio - vueltoPrevio, vueltoPrevio, EsReintento: true);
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

            // Etapa 2: el pago mixto se registra al confirmar la venta (es su primera recepción): así lo cobrado en pesos queda fijo y otra recepción
            // no puede volver a convertirlo.
            if (pedido.RestoEnPesos)
            {
                if (pedido.ExigeCubrirTodo || pedido.VentaId is not { } ventaMixta)
                    throw new InvalidOperationException("El pago en pesos y dólares se registra al confirmar una venta.");
                if (await context.MovimientosCajaDolares.AsNoTracking()
                        .AnyAsync(m => m.VentaId == ventaMixta && !m.IsDeleted && m.MovimientoCajaPesosId != null, cancellationToken))
                    throw new InvalidOperationException("El pago en pesos y dólares se registra al confirmar la venta: esta venta ya recibió dólares.");
            }

            // Fase 4.9: una venta pactada en USD solo recibe dólares al confirmarse (por su total pactado o, desde la etapa 2, una parte con el resto en
            // pesos, a la cotización del pacto). Recibirlos después tendría otra cotización que la del pacto.
            if (pedido.TotalPactadoUsd is null && pendiente.VentaPactadaEnDolares)
                throw new InvalidOperationException(MotivoVentaPactadaUsd);

            decimal equivalente, vuelto, aplicado;
            if (pedido.TotalPactadoUsd is { } pactadoUsdMixto && pedido.RestoEnPesos)
            {
                // Pago mixto de una venta en USD: los billetes cubren su equivalente a la cotización del pacto y el resto se cobró en pesos.
                aplicado = Math.Round(pedido.MontoUsd * pendiente.TipoCambio, 2, MidpointRounding.AwayFromZero);
                if (pedido.MontoUsd >= pactadoUsdMixto || aplicado >= pendiente.PendientePesos)
                    throw new InvalidOperationException(
                        $"Los dólares (US$ {pedido.MontoUsd:N2}) cubren todo el total pactado (US$ {pactadoUsdMixto:N2}): elegí «Dólares billete».");
                vuelto = 0m;
                equivalente = aplicado;
            }
            else if (pedido.TotalPactadoUsd is { } pactadoUsd)
            {
                if (pedido.MontoUsd < pactadoUsd)
                    throw new InvalidOperationException(
                        $"Los dólares (US$ {pedido.MontoUsd:N2}) no cubren el total pactado de la venta (US$ {pactadoUsd:N2}).");
                vuelto = Math.Round((pedido.MontoUsd - pactadoUsd) * pendiente.TipoCambio, 2, MidpointRounding.AwayFromZero);
                aplicado = pendiente.PendientePesos;
                equivalente = aplicado + vuelto;
            }
            else
            {
                equivalente = Math.Round(pedido.MontoUsd * pendiente.TipoCambio, 2, MidpointRounding.AwayFromZero);
                if (pedido.RestoEnPesos && equivalente >= pendiente.PendientePesos)
                    throw new InvalidOperationException(
                        $"Los dólares (US$ {pedido.MontoUsd:N2} = ${equivalente:N2}) cubren todo el total (${pendiente.PendientePesos:N2}): elegí «Dólares billete».");
                vuelto = Math.Max(0m, equivalente - pendiente.PendientePesos);
                aplicado = equivalente - vuelto;
            }
            var tope = await ObtenerVueltoMaximoUsdAsync(cancellationToken);
            if (vuelto >= Math.Round(tope * pendiente.TipoCambio, 2, MidpointRounding.AwayFromZero))
                throw new InvalidOperationException(
                    $"Los dólares entregados superan lo que falta cubrir (${pendiente.PendientePesos:N2}) por US$ {tope:N2} o más: el vuelto sería ${vuelto:N2}. Recibí menos dólares.");

            if (pedido.ExigeCubrirTodo && aplicado < pendiente.PendientePesos)
                throw new InvalidOperationException(
                    $"Los dólares (US$ {pedido.MontoUsd:N2} = ${equivalente:N2}) no cubren el total a cobrar (${pendiente.PendientePesos:N2}). " +
                    "Con «Dólares billete» se cobra todo en dólares; para un pago mixto confirmá en pesos y recibí los dólares desde el detalle.");

            var ingresoUsd = await RegistrarCambioAsync(pedido.AperturaCajaId, pendiente.Operacion, pedido.MontoUsd, pendiente.TipoCambio,
                pendiente.CotizacionId, pendiente.OrigenCotizacion, equivalente, vuelto,
                pedido.VentaId.HasValue ? ConceptoMovimientoCaja.VentaEfectivo : ConceptoMovimientoCaja.CobroCuota,
                pedido.VentaId, pedido.PagoCuotaId, usuario, pedido.IdempotencyKey, cancellationToken);
            var ahora = ingresoUsd.FechaMovimiento;

            // D48-04: si la operación quedó cubierta, la declaración se completa; si quedó a medias, queda (o se crea) pendiente y bloquea el cierre.
            var declaracion = await context.CobrosDolaresPendientes
                .FirstOrDefaultAsync(p => p.Estado == EstadoCobroDolaresPendiente.Pendiente && !p.IsDeleted
                    && (pedido.VentaId.HasValue ? p.VentaId == pedido.VentaId : p.PagoCuotaId == pedido.PagoCuotaId), cancellationToken);
            if (aplicado >= pendiente.PendientePesos)
            {
                if (declaracion is not null)
                {
                    declaracion.Estado = EstadoCobroDolaresPendiente.Completado;
                    declaracion.ResueltoPor = usuario;
                    declaracion.FechaResolucion = ahora;
                }
            }
            else if (declaracion is null && !pedido.RestoEnPesos)
            {
                context.CobrosDolaresPendientes.Add(NuevaDeclaracion(pedido.AperturaCajaId, pedido.VentaId, pedido.PagoCuotaId, pendiente.Operacion, usuario, ahora));
            }
            await context.SaveChangesAsync(cancellationToken);
            if (transaccion is not null)
                await transaccion.CommitAsync(cancellationToken);

            logger.LogInformation("Recepción de dólares billete: {Operacion} US$ {Usd:N2} a {Tc} = ${Pesos:N2} (vuelto ${Vuelto:N2}) por {Usuario}",
                pendiente.Operacion, pedido.MontoUsd, pendiente.TipoCambio, equivalente, vuelto, usuario);
            return new ResultadoRecepcionDolares(ingresoUsd, pendiente.TipoCambio, equivalente, aplicado, vuelto, EsReintento: false);
        }

        /// <summary>
        /// Asiento de una recepción de dólares billete (fase 4.8): la caja en pesos entrega el equivalente (egreso «cambio de moneda», con el vuelto
        /// si lo hay) y la caja en dólares recibe los billetes vinculados a la operación. Lo usan el cobro de ventas y cuotas y el anticipo de una
        /// venta en USD financiada. El llamador ya tomó el lock de la apertura y guarda el ingreso en dólares.
        /// </summary>
        private async Task<MovimientoCajaDolares> RegistrarCambioAsync(
            int aperturaId, string operacion, decimal montoUsd, decimal tipoCambio, int cotizacionId, string origenCotizacion,
            decimal equivalente, decimal vuelto, ConceptoMovimientoCaja conceptoUsd, int? ventaId, int? pagoCuotaId, string usuario,
            Guid idempotencyKey, CancellationToken cancellationToken)
        {
            // La caja en pesos entrega el equivalente: lo que la operación había ingresado en pesos (y el vuelto) sale en efectivo.
            var fisico = CajaService.CalcularResumenFisico(await context.AperturasCaja.AsNoTracking()
                .Include(a => a.Movimientos).FirstAsync(a => a.Id == aperturaId, cancellationToken));
            if (equivalente > fisico.CajaFisicaEsperada)
                throw new InvalidOperationException(
                    $"No hay pesos suficientes en la caja para el cambio (${equivalente:N2}; disponibles ${Math.Max(0m, fisico.CajaFisicaEsperada):N2}).");

            var ahora = DateTime.UtcNow;
            var detalle = $"{operacion}: US$ {montoUsd:N2} a $ {tipoCambio:N2} ({origenCotizacion})";
            var egresoPesos = new MovimientoCaja
            {
                AperturaCajaId = aperturaId,
                FechaMovimiento = ahora,
                Tipo = TipoMovimientoCaja.Egreso,
                Concepto = ConceptoMovimientoCaja.CambioMoneda,
                Monto = equivalente,
                TipoPago = TipoPago.Efectivo,
                Descripcion = $"Cambio por dólares billete · {detalle}",
                Referencia = operacion,
                Observaciones = vuelto > 0m ? $"Incluye vuelto en pesos ${vuelto:N2}" : null,
                Usuario = usuario,
                CreatedAt = ahora
            };
            context.MovimientosCaja.Add(egresoPesos);
            await context.SaveChangesAsync(cancellationToken);

            var ingresoUsd = new MovimientoCajaDolares
            {
                AperturaCajaId = aperturaId,
                FechaMovimiento = ahora,
                Tipo = TipoMovimientoCaja.Ingreso,
                Concepto = conceptoUsd,
                MontoUsd = montoUsd,
                TipoCambio = tipoCambio,
                EquivalentePesos = equivalente,
                TipoCambioCotizacionId = cotizacionId,
                Descripcion = detalle,
                Referencia = operacion,
                Observaciones = vuelto > 0m ? $"Vuelto en pesos ${vuelto:N2}" : null,
                VentaId = ventaId,
                PagoCuotaId = pagoCuotaId,
                MovimientoCajaPesosId = egresoPesos.Id,
                VueltoPesos = vuelto,
                Usuario = usuario,
                IdempotencyKey = idempotencyKey,
                CreatedAt = ahora
            };
            context.MovimientosCajaDolares.Add(ingresoUsd);
            return ingresoUsd;
        }

        /// <inheritdoc />
        public async Task<MovimientoCajaDolares> RecibirAnticipoPactoAsync(AnticipoBilletePacto pedido, string usuario, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(pedido);
            ArgumentException.ThrowIfNullOrWhiteSpace(usuario);
            if (MotivoNoDisponible() is { } motivo)
                throw new InvalidOperationException("La caja en dólares no está disponible: " + motivo);
            // Solo dentro de la confirmación: si el anticipo en pesos o la confirmación no se guardan, los dólares tampoco.
            if (context.Database.CurrentTransaction is null)
                throw new InvalidOperationException("El anticipo en dólares se recibe dentro de la confirmación de la venta.");
            if (pedido.MontoUsd <= 0m || pedido.MontoUsd > MaximoUsd || decimal.Round(pedido.MontoUsd, 2) != pedido.MontoUsd)
                throw new InvalidOperationException("Los dólares billete del anticipo deben ser mayores a cero, con hasta dos decimales.");

            await AperturaCajaConcurrencia.BloquearAsync(context, pedido.AperturaCajaId, cancellationToken);
            var apertura = await AperturaCajaConcurrencia.LeerAsync(context, pedido.AperturaCajaId, cancellationToken)
                ?? throw new InvalidOperationException("Apertura de caja no encontrada.");
            if (apertura.Cerrada)
                throw new InvalidOperationException("No se pueden recibir dólares en una caja cerrada.");

            // Lo persistido manda: venta en USD con su pacto, crédito de ESA venta con el anticipo en billetes y el ingreso del anticipo en pesos.
            var venta = await context.Ventas.AsNoTracking()
                .Where(v => v.Id == pedido.VentaId && !v.IsDeleted)
                .Select(v => new { v.Numero, v.MonedaComercial, v.CreditoId, v.CotizacionPactada, v.CotizacionPactadaId })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("La venta no existe.");
            if (venta.MonedaComercial != CodigoMoneda.USD || venta.CotizacionPactada is not { } q || venta.CotizacionPactadaId is not { } qId
                || venta.CreditoId != pedido.CreditoId)
                throw new InvalidOperationException("El anticipo en dólares billete solo se recibe en una venta pactada en dólares, con su crédito.");
            var credito = await context.Creditos.ConCreditosEnDolares().AsNoTracking()
                .Where(c => c.Id == pedido.CreditoId && !c.IsDeleted)
                .Select(c => new { c.Numero, c.AnticipoBilletePactoUsd, c.AnticipoPactoUsd, c.CotizacionPactoVentaId })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("El crédito de la venta no existe.");
            if (credito.AnticipoBilletePactoUsd != pedido.MontoUsd || credito.CotizacionPactoVentaId != qId)
                throw new InvalidOperationException("Los dólares billete no coinciden con el anticipo configurado en el crédito: volvé a configurarlo.");
            var equivalente = decimal.Round(pedido.MontoUsd * q, 2, MidpointRounding.AwayFromZero);
            var ingresoAnticipo = await context.MovimientosCaja.AsNoTracking()
                .Where(m => m.Id == pedido.MovimientoAnticipoId && !m.IsDeleted)
                .Select(m => new { m.AperturaCajaId, m.Concepto, m.Tipo, m.ReferenciaId, m.Monto, m.TipoPago })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("El anticipo en pesos no está asentado en la caja.");
            if (ingresoAnticipo.AperturaCajaId != pedido.AperturaCajaId || ingresoAnticipo.Concepto != ConceptoMovimientoCaja.AnticipoCredito
                || ingresoAnticipo.Tipo != TipoMovimientoCaja.Ingreso || ingresoAnticipo.ReferenciaId != pedido.CreditoId
                || ingresoAnticipo.TipoPago is not (null or TipoPago.Efectivo) || !AnticipoAsentadoCoincide(ingresoAnticipo.Monto))
                throw new InvalidOperationException("El anticipo en pesos asentado no coincide con los dólares billete a la cotización del pacto.");

            // Solo billetes: el ingreso en pesos es su equivalente. Etapa 2 (decisión 4), anticipo mixto: es la parte en pesos más ese equivalente, y
            // las dos partes reconstruyen el anticipo en US$ guardado en el crédito. El cambio de abajo convierte solo la parte en billetes.
            bool AnticipoAsentadoCoincide(decimal monto)
            {
                if (credito.AnticipoPactoUsd is not { } anticipoUsd || anticipoUsd <= pedido.MontoUsd)
                    return monto == equivalente;
                try
                {
                    var mixto = PactoVentaUsd.ReconstruirAnticipo(monto, pedido.MontoUsd, anticipoUsd, q);
                    return mixto.Pesos == monto && mixto.Usd == anticipoUsd;
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            }
            if (await context.MovimientosCajaDolares.AsNoTracking().AnyAsync(m => m.VentaId == pedido.VentaId && !m.IsDeleted
                    && m.Concepto == ConceptoMovimientoCaja.AnticipoCredito, cancellationToken))
                throw new InvalidOperationException("El anticipo en dólares de esta venta ya está registrado.");

            var operacion = $"Venta {venta.Numero}, anticipo del crédito {credito.Numero}";
            var ingresoUsd = await RegistrarCambioAsync(pedido.AperturaCajaId, operacion, pedido.MontoUsd, q, qId, "cotización del pacto",
                equivalente, 0m, ConceptoMovimientoCaja.AnticipoCredito, pedido.VentaId, null, usuario, Guid.NewGuid(), cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Anticipo en dólares billete: {Operacion} US$ {Usd:N2} a {Tc} = ${Pesos:N2} por {Usuario}",
                operacion, pedido.MontoUsd, q, equivalente, usuario);
            return ingresoUsd;
        }

        public async Task<CondicionesCobroDolares?> ObtenerCondicionesVentaAsync(CancellationToken cancellationToken = default)
        {
            if (MotivoNoDisponible() is not null || cotizaciones is null)
                return null;
            var cotizacion = await cotizaciones.ObtenerAsync(cancellationToken);
            if (cotizacion is null || cotizacion.Estado != EstadoCotizacionDolar.Vigente || cotizacion.Compra <= 0m)
                return null;
            return new CondicionesCobroDolares(cotizacion.Id, cotizacion.Compra, await ObtenerVueltoMaximoUsdAsync(cancellationToken),
                "dólar oficial comprador vigente");
        }

        public async Task<decimal> ObtenerVueltoMaximoUsdAsync(CancellationToken cancellationToken = default)
        {
            var tope = await context.ConfiguracionesMoneda.AsNoTracking()
                .Where(c => c.Id == ConfiguracionMoneda.IdUnico)
                .Select(c => (decimal?)c.VueltoMaximoUsd)
                .FirstOrDefaultAsync(cancellationToken);
            // Sin fila (no debería pasar: la siembra la migración) o con un valor fuera de rango: el máximo permitido, nunca más.
            return tope is > 0m and <= BilleteMayorUsd ? tope.Value : BilleteMayorUsd;
        }

        private static CobroDolaresPendiente NuevaDeclaracion(int aperturaId, int? ventaId, int? pagoCuotaId, string operacion, string usuario, DateTime ahora) => new()
        {
            AperturaCajaId = aperturaId,
            VentaId = ventaId,
            PagoCuotaId = pagoCuotaId,
            Operacion = operacion.Length > 100 ? operacion[..100] : operacion,
            Estado = EstadoCobroDolaresPendiente.Pendiente,
            Usuario = usuario,
            FechaDeclaracion = ahora,
            CreatedAt = ahora
        };

        public async Task<CobroDolaresPendiente> DeclararAsync(int aperturaId, int? ventaId, int? pagoCuotaId, string usuario, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(usuario);
            if (MotivoNoDisponible() is { } sinPermiso)
                throw new InvalidOperationException(sinPermiso);
            var propia = context.Database.CurrentTransaction is null;
            await using var transaccion = propia ? await context.Database.BeginTransactionAsync(cancellationToken) : null;
            // Mismo lock que la recepción y el cierre: un cierre en curso ve la declaración o la rechaza.
            await AperturaCajaConcurrencia.BloquearAsync(context, aperturaId, cancellationToken);

            var apertura = await AperturaCajaConcurrencia.LeerAsync(context, aperturaId, cancellationToken)
                ?? throw new InvalidOperationException("Apertura de caja no encontrada.");
            if (apertura.Cerrada)
                throw new InvalidOperationException("No se pueden recibir dólares en una caja cerrada.");
            if (CajaService.EsAperturaVencida(apertura, reloj.HoyComercial, reloj.ZonaComercial))
                throw new InvalidOperationException("La caja quedó abierta desde el día anterior. Debés cerrarla antes de poder operar.");

            var existente = await ObtenerDeclaracionAbiertaAsync(ventaId, pagoCuotaId, cancellationToken);
            if (existente is not null)
            {
                if (existente.AperturaCajaId != aperturaId)
                    throw new InvalidOperationException("El cobro en dólares de esta operación se declaró en otro turno de caja.");
                return existente;
            }

            var pendiente = await ObtenerPendienteAsync(aperturaId, ventaId, pagoCuotaId, cancellationToken);
            // Fase 4.9: la recepción posterior se rechaza; declararla solo dejaría un pendiente que bloquea el cierre sin poder completarse.
            if (pendiente.VentaPactadaEnDolares)
                throw new InvalidOperationException(MotivoVentaPactadaUsd);
            if (pendiente.PendientePesos <= 0m)
                throw new InvalidOperationException("Esta operación ya está cubierta: no queda importe en pesos por recibir en dólares.");

            var declaracion = NuevaDeclaracion(aperturaId, ventaId, pagoCuotaId, pendiente.Operacion, usuario, DateTime.UtcNow);
            context.CobrosDolaresPendientes.Add(declaracion);
            await context.SaveChangesAsync(cancellationToken);
            if (transaccion is not null)
                await transaccion.CommitAsync(cancellationToken);
            logger.LogInformation("Cobro en dólares declarado: {Operacion} en la apertura {Apertura} por {Usuario}", pendiente.Operacion, aperturaId, usuario);
            return declaracion;
        }

        public async Task<IReadOnlyList<CobroDolaresPendiente>> ObtenerPendientesAsync(int aperturaId, CancellationToken cancellationToken = default) =>
            await context.CobrosDolaresPendientes.AsNoTracking()
                .Where(p => p.AperturaCajaId == aperturaId && p.Estado == EstadoCobroDolaresPendiente.Pendiente && !p.IsDeleted)
                .OrderBy(p => p.FechaDeclaracion).ThenBy(p => p.Id)
                .ToListAsync(cancellationToken);

        public async Task<CobroDolaresPendiente?> ObtenerDeclaracionAbiertaAsync(int? ventaId, int? pagoCuotaId, CancellationToken cancellationToken = default)
        {
            if (ventaId.HasValue == pagoCuotaId.HasValue)
                return null;
            return await context.CobrosDolaresPendientes.AsNoTracking()
                .Where(p => p.Estado == EstadoCobroDolaresPendiente.Pendiente && !p.IsDeleted)
                .Where(p => ventaId.HasValue ? p.VentaId == ventaId : p.PagoCuotaId == pagoCuotaId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task DescartarAsync(int pendienteId, string motivo, string usuario, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(usuario);
            var texto = motivo?.Trim() ?? string.Empty;
            if (texto.Length < 5)
                throw new InvalidOperationException("Indicá el motivo (al menos 5 caracteres): por ejemplo, que el cliente terminó pagando en pesos.");
            if (texto.Length > 300)
                throw new InvalidOperationException("El motivo no puede superar los 300 caracteres.");

            var aperturaId = await context.CobrosDolaresPendientes.AsNoTracking()
                .Where(p => p.Id == pendienteId && !p.IsDeleted)
                .Select(p => (int?)p.AperturaCajaId)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("El cobro en dólares no existe.");

            var propia = context.Database.CurrentTransaction is null;
            await using var transaccion = propia ? await context.Database.BeginTransactionAsync(cancellationToken) : null;
            await AperturaCajaConcurrencia.BloquearAsync(context, aperturaId, cancellationToken);

            var apertura = await AperturaCajaConcurrencia.LeerAsync(context, aperturaId, cancellationToken)
                ?? throw new InvalidOperationException("Apertura de caja no encontrada.");
            if (apertura.Cerrada)
                throw new InvalidOperationException("La caja ya está cerrada.");
            var declaracion = await context.CobrosDolaresPendientes.FirstAsync(p => p.Id == pendienteId, cancellationToken);
            await context.Entry(declaracion).ReloadAsync(cancellationToken);
            if (declaracion.Estado != EstadoCobroDolaresPendiente.Pendiente)
                throw new InvalidOperationException("Este cobro en dólares ya se resolvió.");

            declaracion.Estado = EstadoCobroDolaresPendiente.Descartado;
            declaracion.MotivoDescarte = texto;
            declaracion.ResueltoPor = usuario;
            declaracion.FechaResolucion = DateTime.UtcNow;
            auditoria?.AgregarEvento(ModuloAuditoria, AccionDescarte, nameof(CobroDolaresPendiente),
                $"{declaracion.Operacion} (apertura {aperturaId}): se descartó el cobro en dólares billete; lo que faltaba se cobró en pesos. Motivo: {texto}");
            await context.SaveChangesAsync(cancellationToken);   // el descarte y su auditoría se guardan juntos
            if (transaccion is not null)
                await transaccion.CommitAsync(cancellationToken);
            logger.LogInformation("Cobro en dólares descartado: {Operacion} por {Usuario}. Motivo: {Motivo}", declaracion.Operacion, usuario, texto);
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

        /// <inheritdoc />
        public async Task<MovimientoCajaDolares> ReembolsarDevolucionAsync(int aperturaId, int devolucionId, string numeroDevolucion, int ventaId,
            string ventaNumero, ReembolsoEnDolares reembolso, string usuario, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(reembolso);
            ArgumentException.ThrowIfNullOrWhiteSpace(usuario);
            if (context.Database.CurrentTransaction is null)
                throw new InvalidOperationException("El reembolso en dólares de una devolución va en la transacción de la devolución.");
            // Devolver dólares ya recibidos no exige el permiso de operar dólares billete: es la consecuencia de una operación ya hecha
            // y lo autoriza el permiso de completar la devolución. La caja sigue sin poder quedar en negativo.
            if (reembolso.MontoUsd <= 0m || decimal.Round(reembolso.MontoUsd, 2) != reembolso.MontoUsd || reembolso.TipoCambio <= 0m
                || reembolso.EquivalentePesos < 0m)
                throw new InvalidOperationException("El reembolso en dólares no es válido.");

            await AperturaCajaConcurrencia.BloquearAsync(context, aperturaId, cancellationToken);
            var clave = ReembolsoDolares.Clave(devolucionId);
            if (await context.MovimientosCajaDolares.AsNoTracking().AnyAsync(m => m.IdempotencyKey == clave, cancellationToken))
                throw new InvalidOperationException($"La devolución {numeroDevolucion} ya tiene su reembolso en dólares registrado.");

            var apertura = await AperturaCajaConcurrencia.LeerAsync(context, aperturaId, cancellationToken)
                ?? throw new InvalidOperationException("Apertura de caja no encontrada.");
            if (apertura.Cerrada)
                throw new InvalidOperationException("No se pueden devolver dólares desde una caja cerrada.");
            if (CajaService.EsAperturaVencida(apertura, reloj.HoyComercial, reloj.ZonaComercial))
                throw new InvalidOperationException("La caja quedó abierta desde el día anterior. Debés cerrarla antes de poder operar.");

            var disponibles = (await CajaDolaresCalculo.CalcularAsync(context, aperturaId, cancellationToken)).Esperado;
            if (reembolso.MontoUsd > disponibles)
                throw new InvalidOperationException(
                    $"Lo que el cliente pagó en dólares se devuelve en dólares: hacen falta US$ {reembolso.MontoUsd:N2} y la caja tiene US$ {Math.Max(0m, disponibles):N2}. " +
                    "Ingresá los dólares en la caja (traslado o ingreso) y volvé a completar la devolución.");

            var ahora = DateTime.UtcNow;
            var movimiento = new MovimientoCajaDolares
            {
                AperturaCajaId = aperturaId,
                FechaMovimiento = ahora,
                Tipo = TipoMovimientoCaja.Egreso,
                Concepto = ConceptoMovimientoCaja.DevolucionCliente,
                MontoUsd = reembolso.MontoUsd,
                TipoCambio = reembolso.TipoCambio,
                EquivalentePesos = reembolso.EquivalentePesos,
                Descripcion = $"Reembolso devolución {numeroDevolucion} (venta {ventaNumero}): US$ {reembolso.MontoUsd:N2} a $ {reembolso.TipoCambio:N2}, la cotización con que se cobraron",
                Referencia = numeroDevolucion,
                VentaId = ventaId,
                Usuario = usuario,
                IdempotencyKey = clave,
                CreatedAt = ahora
            };
            context.MovimientosCajaDolares.Add(movimiento);
            await context.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Reembolso en dólares: devolución {Devolucion} US$ {Usd:N2} (= ${Pesos:N2}) en la apertura {Apertura} por {Usuario}",
                numeroDevolucion, reembolso.MontoUsd, reembolso.EquivalentePesos, aperturaId, usuario);
            return movimiento;
        }
    }
}
