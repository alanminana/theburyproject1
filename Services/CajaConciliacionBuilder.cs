using System.Globalization;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services;

/// <summary>
/// Arma el <see cref="CajaConciliacionViewModel"/> a partir de un
/// <see cref="DetallesAperturaViewModel"/> ya poblado por <see cref="CajaService"/>.
///
/// Es un cálculo PURO (sin DB, sin estado): reutiliza los totales físico/digital y la
/// separación de medios que ya resuelve el service, y SOLO deriva los agregados nuevos de
/// presentación (Vendido/Cobrado/Pendiente por venta y por medio, y el libro mayor con saldo
/// esperado acumulado). No cambia reglas de negocio.
///
/// El criterio "impacta caja física" (<see cref="EsMovimientoFisico"/>) replica el de
/// <c>CajaService.EsMovimientoFisico</c>; se mantiene acá para no tocar el service (entangled)
/// y queda cubierto por <c>CajaConciliacionBuilderTests</c>. Deuda: unificar en una sola fuente.
/// </summary>
public static class CajaConciliacionBuilder
{
    public static CajaConciliacionViewModel Build(
        DetallesAperturaViewModel detalle,
        CierreCaja? cierre,
        bool puedeOperar,
        IReadOnlyDictionary<int, int>? cuotaToCreditoId = null,
        IReadOnlyDictionary<int, string>? cuotaToCliente = null)
    {
        ArgumentNullException.ThrowIfNull(detalle);
        var apertura = detalle.Apertura;
        var movimientos = (detalle.Movimientos ?? new List<MovimientoCaja>())
            .Where(m => !m.IsDeleted)
            .ToList();
        var ventas = (detalle.VentasDelTurno ?? new List<Venta>())
            .Where(v => !v.IsDeleted)
            .ToList();

        var estaCerrada = apertura.Cerrada;

        // Cobrado real por venta = ingresos − egresos de movimientos ligados a esa venta.
        // (los egresos cubren reversiones por cancelación). Crédito personal / cuenta corriente
        // no generan movimiento ⇒ cobrado 0 ⇒ todo queda pendiente.
        var cobradoPorVenta = movimientos
            .Where(m => m.VentaId.HasValue)
            .GroupBy(m => m.VentaId!.Value)
            .ToDictionary(
                g => g.Key,
                g => g.Where(m => m.Tipo == TipoMovimientoCaja.Ingreso).Sum(m => m.Monto)
                   - g.Where(m => m.Tipo == TipoMovimientoCaja.Egreso).Sum(m => m.Monto));

        // V-02: un cheque recibido pendiente es un pago registrado (la venta no queda "por cobrar") pero NO es dinero acreditado ni
        // efectivo: se informa aparte para no inflar "Cobrado". Cobrado + cheque recibido + pendiente = total de la venta.
        var chequePendienteMovs = movimientos
            .Where(EsChequeRecibidoPendiente)
            .ToList();
        var chequePorVenta = chequePendienteMovs
            .Where(m => m.VentaId.HasValue)
            .GroupBy(m => m.VentaId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Monto));
        var totalChequesRecibidos = chequePendienteMovs.Sum(m => m.Monto);

        // Un ingreso Anulado (p. ej. cheque pendiente de una venta cancelada) nunca fue dinero cobrado: su egreso de reversión queda
        // como historial, pero el ingreso tampoco debe figurar como "Cobrado". Solo aplica a medios no físicos (el efectivo no se anula).
        var anulados = movimientos
            .Where(m => m.Tipo == TipoMovimientoCaja.Ingreso
                     && m.EstadoAcreditacion == EstadoAcreditacionMovimientoCaja.Anulado
                     && !EsMovimientoFisico(m))
            .ToList();
        var totalAnulados = anulados.Sum(m => m.Monto);
        var anuladosPorMedio = anulados
            .GroupBy(m => m.TipoPago.HasValue ? MedioKey(m.TipoPago.Value) : MedioKey(MedioLabelMovimiento(m)))
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Monto));

        var lineasVenta = ventas.Select(v => MapVenta(v, cobradoPorVenta, chequePorVenta)).ToList();

        var ventasEfectivas = lineasVenta.Where(v => v.Categoria == VentaTurnoCategoria.Efectiva).ToList();
        var totalVendido = ventasEfectivas.Sum(v => v.TotalVenta);
        var totalPendiente = ventasEfectivas.Sum(v => v.Pendiente);
        var totalIvaFacturado = ventasEfectivas.Where(v => v.DiscriminaIva).Sum(v => v.Iva);

        var vm = new CajaConciliacionViewModel
        {
            AperturaId = apertura.Id,
            CierreId = cierre?.Id,
            NombreCaja = apertura.Caja?.Nombre ?? "Caja",
            CodigoCaja = apertura.Caja?.Codigo,
            Ubicacion = apertura.Caja?.Ubicacion,
            Sucursal = apertura.Caja?.Sucursal,
            EstaCerrada = estaCerrada,
            PuedeOperar = puedeOperar && !estaCerrada,
            FechaApertura = apertura.FechaApertura.AHoraComercial(),
            FechaCierre = cierre?.FechaCierre.AHoraComercial(),
            Responsable = apertura.UsuarioApertura,
            UsuarioCierre = cierre?.UsuarioCierre,
            ObservacionesApertura = apertura.ObservacionesApertura,
            ObservacionesCierre = cierre?.ObservacionesCierre,
            UltimaActividad = movimientos.Count == 0
                ? null
                : movimientos.Max(m => m.FechaMovimiento).AHoraComercial(),

            FondoInicial = apertura.MontoInicial,
            TotalVendido = totalVendido,
            TotalCobrado = detalle.TotalIngresosFisicos + detalle.TotalIngresosDigitales - totalChequesRecibidos - totalAnulados,
            TotalCobradoEfectivo = detalle.TotalIngresosFisicos,
            TotalCobradoDigital = detalle.TotalIngresosDigitales - totalChequesRecibidos - totalAnulados,
            TotalChequesRecibidos = totalChequesRecibidos,
            TotalPendiente = totalPendiente,
            TotalIvaFacturado = totalIvaFacturado,
            IngresosEfectivo = detalle.TotalIngresosFisicos,
            EgresosEfectivo = detalle.TotalEgresosFisicos,
            CajaFisicaEsperada = detalle.CajaFisicaEsperada,

            Ventas = lineasVenta,
            Movimientos = movimientos
                .OrderByDescending(m => m.FechaMovimiento)
                .Select(m => MapMovimiento(m, cuotaToCreditoId, cuotaToCliente))
                .ToList(),
            LibroMayor = BuildLibroMayor(apertura.MontoInicial, movimientos, cuotaToCreditoId),
            ResumenPorMedio = BuildResumenPorMedio(ventasEfectivas, detalle.ResumenRealPorMedioPago, totalChequesRecibidos, anuladosPorMedio),
            Auditoria = BuildAuditoria(apertura, movimientos, cierre, lineasVenta),
        };

        if (apertura.FechaApertura != default && vm.FechaCierre.HasValue)
        {
            vm.Duracion = vm.FechaCierre.Value - vm.FechaApertura;
        }

        // Ventas que generan deuda o cobranza no física (evita pensar que falta plata en caja).
        vm.VentasSinImpacto = lineasVenta
            .Where(v => v.Categoria != VentaTurnoCategoria.Registro && !v.ImpactaCajaFisica)
            .ToList();

        if (cierre != null)
        {
            vm.EfectivoContado = cierre.EfectivoContado;
            vm.ChequesContados = cierre.ChequesContados;
            vm.ValesContados = cierre.ValesContados;
            vm.MontoEsperadoSistema = cierre.MontoEsperadoSistema;
            vm.MontoTotalReal = cierre.MontoTotalReal;
            vm.DiferenciaCaja = cierre.Diferencia;
            vm.TieneDiferencia = cierre.TieneDiferencia;
            vm.JustificacionDiferencia = cierre.JustificacionDiferencia;
            vm.DetalleArqueo = cierre.DetalleArqueo;
            vm.DiferenciaDolares = cierre.ArqueoDolaresDiferencia;
        }

        return vm;
    }

    // ──────────────────────────────────────────────────────────────────────
    // Mapeos de venta
    // ──────────────────────────────────────────────────────────────────────

    /// <summary>Ingreso de un cheque recibido (de venta) que sigue como pago pendiente. No incluye anulados ni rechazados.</summary>
    private static bool EsChequeRecibidoPendiente(MovimientoCaja m) =>
        m.Tipo == TipoMovimientoCaja.Ingreso
        && m.EstadoAcreditacion == EstadoAcreditacionMovimientoCaja.Pendiente
        && (m.Concepto == ConceptoMovimientoCaja.VentaCheque
            || (m.Concepto == ConceptoMovimientoCaja.CobroCuota && m.TipoPago == TipoPago.Cheque));

    private static VentaTurnoLineaViewModel MapVenta(
        Venta v,
        IReadOnlyDictionary<int, decimal> cobradoPorVenta,
        IReadOnlyDictionary<int, decimal> chequePorVenta)
    {
        var categoria = CategoriaVenta(v.Estado);
        var impacta = v.TipoPago == TipoPago.Efectivo;

        // Crédito personal y cuenta corriente nunca generan movimiento inmediato ⇒ cobrado 0.
        decimal cobrado = GeneraIngresoInmediato(v.TipoPago) && cobradoPorVenta.TryGetValue(v.Id, out var c)
            ? c
            : 0m;
        if (cobrado < 0m) cobrado = 0m;

        // Base de lo cobrable = productos + envío (Venta.TotalACobrar; requiere Envio cargado). El
        // cobrado real sale de los movimientos de caja, que ya incluyen el envío.
        var totalACobrar = v.TotalACobrar;
        if (cobrado > totalACobrar) cobrado = totalACobrar;

        // Se descuenta el cheque pendiente de "cobrado" (no es dinero acreditado) sin tocar lo pendiente: el pago está registrado.
        var chequeRecibido = chequePorVenta.TryGetValue(v.Id, out var chq) ? Math.Min(Math.Max(chq, 0m), cobrado) : 0m;
        var pendiente = totalACobrar - cobrado;
        cobrado -= chequeRecibido;

        // Presentación desde los importes históricos: nunca consultar las tarifas actuales
        // ni volver a sumar servicios al total que ya registra caja.
        var detalles = v.Detalles.Where(d => !d.IsDeleted).ToList();
        var totalArmados = detalles.Sum(d => d.ArmadoSubtotal);
        var tieneArmados = detalles.Any(d => d.TipoArmado.HasValue || d.ArmadoSubtotal != 0m);
        var serviciosIncluidos = tieneArmados || v.Envio is { IncluidoEnTotal: true };
        var totalProductos = serviciosIncluidos && detalles.Count > 0
            ? detalles.Sum(d => d.SubtotalFinal)
            : v.Total - totalArmados - (v.Envio is { IncluidoEnTotal: true } ? v.ImporteEnvio : 0m);

        string? motivo = null;
        if (!impacta && categoria != VentaTurnoCategoria.Registro)
        {
            motivo = v.TipoPago switch
            {
                TipoPago.CreditoPersonal => "Crédito personal pendiente de cobro",
                TipoPago.CuentaCorriente => "Cuenta corriente pendiente de cobro",
                TipoPago.Cheque => "Cheque recibido como pago pendiente (no es efectivo)",
                _ => "Cobro digital (no es efectivo en caja)"
            };
        }

        return new VentaTurnoLineaViewModel
        {
            VentaId = v.Id,
            Numero = v.Numero,
            Fecha = FechaComercial.AComercial(v.FechaVenta),
            Cliente = ClienteLabel(v),
            Estado = v.Estado,
            EstadoLabel = EstadoLabel(v.Estado),
            EstadoChipClass = EstadoChipClass(v.Estado),
            MedioPago = TipoPagoLabel(v.TipoPago),
            MedioKey = MedioKey(v.TipoPago),
            TotalVenta = totalACobrar,
            TotalProductos = totalProductos,
            TotalArmados = totalArmados,
            TieneArmados = tieneArmados,
            TieneEnvio = v.Envio != null,
            ImporteEnvio = v.ImporteEnvio,
            AjusteTotal = totalACobrar - totalProductos - totalArmados - v.ImporteEnvio,
            CobradoAhora = cobrado,
            ChequeRecibido = chequeRecibido,
            Pendiente = pendiente,
            ImpactaCajaFisica = impacta,
            Referencia = v.Numero,
            MotivoNoImpacta = motivo,
            Categoria = categoria,
            DiscriminaIva = DiscriminaIva(v.Estado),
            Neto = v.Subtotal,
            Iva = v.IVA
        };
    }

    private static VentaTurnoCategoria CategoriaVenta(EstadoVenta estado) => estado switch
    {
        EstadoVenta.Confirmada or EstadoVenta.Facturada or EstadoVenta.Entregada => VentaTurnoCategoria.Efectiva,
        EstadoVenta.PendienteRequisitos or EstadoVenta.PendienteFinanciacion => VentaTurnoCategoria.Pendiente,
        _ => VentaTurnoCategoria.Registro
    };

    /// <summary>
    /// Una venta discrimina IVA solo cuando hay factura real detrás (Facturada/Entregada — el
    /// flujo de negocio exige pasar por <c>VentaController.Facturar</c> para llegar a esos
    /// estados). Una Confirmada sin facturar es una venta informal ("en negro"): se cobra el
    /// total tal cual y no hace falta discriminar ni declarar el IVA de esa operación.
    /// </summary>
    private static bool DiscriminaIva(EstadoVenta estado) =>
        estado is EstadoVenta.Facturada or EstadoVenta.Entregada;

    // ──────────────────────────────────────────────────────────────────────
    // Movimientos
    // ──────────────────────────────────────────────────────────────────────

    private static MovimientoCajaLineaViewModel MapMovimiento(
        MovimientoCaja m,
        IReadOnlyDictionary<int, int>? cuotaToCreditoId,
        IReadOnlyDictionary<int, string>? cuotaToCliente)
    {
        // Cobro de cuota: ReferenciaId es la cuota; el cliente es el titular del crédito.
        string? cliente = null;
        if (m.Concepto == ConceptoMovimientoCaja.CobroCuota && m.ReferenciaId.HasValue
            && cuotaToCliente != null && cuotaToCliente.TryGetValue(m.ReferenciaId.Value, out var c))
            cliente = c;

        var esIngreso = m.Tipo == TipoMovimientoCaja.Ingreso;
        var medio = MedioLabelMovimiento(m);
        return new MovimientoCajaLineaViewModel
        {
            MovimientoId = m.Id,
            FechaHora = m.FechaMovimiento.AHoraComercial(),
            EsIngreso = esIngreso,
            TipoLabel = esIngreso ? "Ingreso" : "Egreso",
            Concepto = ConceptoLabel(m.Concepto),
            MedioPago = medio,
            MedioKey = MedioKey(medio),
            Referencia = m.Referencia,
            ReferenciaUrl = ResolverReferenciaUrl(m, cuotaToCreditoId),
            Descripcion = m.Descripcion,
            Cliente = cliente,
            Entra = esIngreso ? m.Monto : 0m,
            Sale = esIngreso ? 0m : m.Monto,
            Usuario = m.Usuario,
            Observacion = m.Observaciones,
            ImpactaCajaFisica = EsMovimientoFisico(m),
            ImporteBase = m.ImporteBase,
            RecargoMedioPago = m.RecargoMedioPago,
            DescuentoMedioPago = m.DescuentoMedioPago,
            CategoriaImpacto = CategoriaImpactoMovimiento(m, medio),
            EstadoAcreditacion = m.EstadoAcreditacion,
            AperturaId = m.AperturaCajaId
        };
    }

    /// <summary>
    /// URL de navegación de la referencia del movimiento según su concepto: los cobros/reversiones
    /// de venta apuntan al detalle de la venta; anticipos y cuotas, al detalle del crédito. Para
    /// cobros de cuota la <c>ReferenciaId</c> es el id de la cuota, así que se resuelve al crédito
    /// con el mapa precargado por el controller (cuotaId ⇒ creditoId). Devuelve null si no navega.
    /// </summary>
    private static string? ResolverReferenciaUrl(MovimientoCaja m, IReadOnlyDictionary<int, int>? cuotaToCreditoId)
    {
        switch (m.Concepto)
        {
            case ConceptoMovimientoCaja.VentaEfectivo:
            case ConceptoMovimientoCaja.VentaTarjeta:
            case ConceptoMovimientoCaja.VentaCheque:
            case ConceptoMovimientoCaja.VentaTransferencia:
            case ConceptoMovimientoCaja.VentaMercadoPago:
            case ConceptoMovimientoCaja.VentaNotaCredito:
            case ConceptoMovimientoCaja.LiquidacionMercadoLibre:
            case ConceptoMovimientoCaja.ReversionVenta:
            case ConceptoMovimientoCaja.AcreditacionCheque:
            case ConceptoMovimientoCaja.RechazoCheque:
                var ventaId = m.VentaId ?? m.ReferenciaId;
                return ventaId.HasValue ? $"/Venta/Details/{ventaId.Value}" : null;

            case ConceptoMovimientoCaja.AnticipoCredito:
                return m.ReferenciaId.HasValue ? $"/Credito/Details/{m.ReferenciaId.Value}" : null;

            case ConceptoMovimientoCaja.CobroCuota:
                if (m.ReferenciaId.HasValue && cuotaToCreditoId != null
                    && cuotaToCreditoId.TryGetValue(m.ReferenciaId.Value, out var creditoId))
                    return $"/Credito/Details/{creditoId}";
                return null;

            default:
                return null;
        }
    }

    /// <summary>
    /// Clasifica el impacto financiero del movimiento por medio de pago (spec 5.2), sin cambiar
    /// reglas de negocio: solo separa dinero real, saldo bancario, valores a acreditar y
    /// operaciones sin ingreso inmediato. Consistente con <see cref="EsMovimientoFisico"/>.
    /// </summary>
    private static CategoriaImpactoCaja CategoriaImpactoMovimiento(MovimientoCaja m, string medioLabel)
    {
        // Acreditación y rechazo de un cheque ya son movimientos bancarios (no "a acreditar"): saldo en cuenta, no caja física.
        if (m.Concepto is ConceptoMovimientoCaja.AcreditacionCheque or ConceptoMovimientoCaja.RechazoCheque)
            return CategoriaImpactoCaja.CuentaBancaria;

        // B13: reversión de un cheque ya acreditado asentada en la caja vigente (lleva el ingreso original en MovimientoOrigenId).
        if (m.Concepto == ConceptoMovimientoCaja.ReversionVenta && m.MovimientoOrigenId.HasValue)
            return CategoriaImpactoCaja.CuentaBancaria;

        var key = m.TipoPago.HasValue ? MedioKey(m.TipoPago.Value) : MedioKey(medioLabel);
        return key switch
        {
            "efectivo" => CategoriaImpactoCaja.CajaFisica,
            "transferencia" or "mercadopago" => CategoriaImpactoCaja.CuentaBancaria,
            "tarjeta" => CategoriaImpactoCaja.AAcreditar,
            // V-02: el cheque recibido es un pago pendiente informativo, no un valor "a acreditar" dentro del ERP.
            "cheque" => CategoriaImpactoCaja.ChequeRecibido,
            "credito" or "cuentacorriente" => CategoriaImpactoCaja.SinIngresoInmediato,
            // Ajustes/gastos/extracciones/depósitos de efectivo caen en "otro" pero mueven caja física.
            _ => EsMovimientoFisico(m) ? CategoriaImpactoCaja.CajaFisica : CategoriaImpactoCaja.SinIngresoInmediato
        };
    }

    // ──────────────────────────────────────────────────────────────────────
    // Libro mayor de caja: saldo esperado acumulado fila por fila.
    // La apertura es el primer registro; solo las filas que impactan caja física
    // modifican el saldo; las que no, quedan marcadas y mantienen el saldo.
    // ──────────────────────────────────────────────────────────────────────

    private static List<ConciliacionLineaViewModel> BuildLibroMayor(
        decimal fondoInicial,
        List<MovimientoCaja> movimientos,
        IReadOnlyDictionary<int, int>? cuotaToCreditoId)
    {
        var filas = new List<ConciliacionLineaViewModel>();
        var saldo = fondoInicial;
        var orden = 1;

        filas.Add(new ConciliacionLineaViewModel
        {
            Orden = orden++,
            FechaHora = movimientos.Count > 0
                ? movimientos.Min(m => m.FechaMovimiento).AHoraComercial()
                : RelojComercial.Sistema.AhoraComercial,
            TipoLabel = "Apertura",
            Concepto = "Fondo inicial",
            MedioPago = "Efectivo",
            Referencia = "Apertura de caja",
            Entra = fondoInicial,
            Sale = 0m,
            SaldoEsperado = saldo,
            ImpactaCajaFisica = true,
            EsApertura = true
        });

        foreach (var m in movimientos.OrderBy(x => x.FechaMovimiento).ThenBy(x => x.Id))
        {
            var esIngreso = m.Tipo == TipoMovimientoCaja.Ingreso;
            var fisico = EsMovimientoFisico(m);
            var entra = esIngreso ? m.Monto : 0m;
            var sale = esIngreso ? 0m : m.Monto;

            if (fisico)
            {
                saldo += entra - sale;
            }

            filas.Add(new ConciliacionLineaViewModel
            {
                Orden = orden++,
                FechaHora = m.FechaMovimiento.AHoraComercial(),
                TipoLabel = esIngreso ? "Ingreso" : "Egreso",
                Concepto = ConceptoLabel(m.Concepto),
                MedioPago = MedioLabelMovimiento(m),
                Referencia = m.Referencia,
                Entra = entra,
                Sale = sale,
                SaldoEsperado = saldo,
                ImpactaCajaFisica = fisico,
                EsApertura = false,
                ImporteBase = m.ImporteBase,
                RecargoMedioPago = m.RecargoMedioPago,
                DescuentoMedioPago = m.DescuentoMedioPago,
                ReferenciaUrl = ResolverReferenciaUrl(m, cuotaToCreditoId)
            });
        }

        return filas;
    }

    // ──────────────────────────────────────────────────────────────────────
    // Resumen por medio: Vendido (ventas por TipoPago) vs Cobrado (movimientos reales).
    // ──────────────────────────────────────────────────────────────────────

    private static List<ResumenMedioConciliacionViewModel> BuildResumenPorMedio(
        List<VentaTurnoLineaViewModel> ventasEfectivas,
        List<ResumenMedioPagoCajaViewModel> resumenReal,
        decimal totalChequesRecibidos = 0m,
        IReadOnlyDictionary<string, decimal>? anuladosPorMedio = null)
    {
        var acc = new Dictionary<string, ResumenMedioConciliacionViewModel>();

        ResumenMedioConciliacionViewModel Get(string key) =>
            acc.TryGetValue(key, out var r)
                ? r
                : acc[key] = new ResumenMedioConciliacionViewModel
                {
                    MedioKey = key,
                    MedioPago = MedioLabelFromKey(key),
                    ImpactaCajaFisica = key == "efectivo"
                };

        foreach (var v in ventasEfectivas)
        {
            var r = Get(v.MedioKey);
            r.TotalVendido += v.TotalVenta;
            r.TotalPendiente += v.Pendiente;
        }

        foreach (var medio in resumenReal ?? new List<ResumenMedioPagoCajaViewModel>())
        {
            var key = MedioKey(medio.MedioPago);
            var r = Get(key);
            r.TotalCobrado += medio.TotalIngresos;
        }

        foreach (var (key, monto) in anuladosPorMedio ?? new Dictionary<string, decimal>())
        {
            var r = Get(key);
            r.TotalCobrado = Math.Max(0m, r.TotalCobrado - monto);
        }

        // V-02: el cheque recibido pendiente se informa aparte, no como dinero cobrado.
        if (totalChequesRecibidos > 0m)
        {
            var cheque = Get("cheque");
            cheque.TotalChequeRecibido = totalChequesRecibidos;
            cheque.TotalCobrado = Math.Max(0m, cheque.TotalCobrado - totalChequesRecibidos);
        }

        return acc.Values
            .OrderByDescending(r => r.ImpactaCajaFisica)
            .ThenByDescending(r => r.TotalVendido + r.TotalCobrado)
            .ToList();
    }

    // ──────────────────────────────────────────────────────────────────────
    // Auditoría del turno (apertura + movimientos + cierre + anulaciones).
    // ──────────────────────────────────────────────────────────────────────

    private static List<AuditoriaCajaLineaViewModel> BuildAuditoria(
        AperturaCaja apertura,
        List<MovimientoCaja> movimientos,
        CierreCaja? cierre,
        List<VentaTurnoLineaViewModel> ventas)
    {
        var eventos = new List<AuditoriaCajaLineaViewModel>
        {
            new()
            {
                FechaHora = apertura.FechaApertura.AHoraComercial(),
                Usuario = apertura.UsuarioApertura,
                Accion = "Apertura de caja",
                Entidad = "Caja",
                Referencia = apertura.Caja?.Codigo,
                Detalle = string.IsNullOrWhiteSpace(apertura.ObservacionesApertura)
                    ? "Apertura del turno"
                    : apertura.ObservacionesApertura,
                Monto = apertura.MontoInicial
            }
        };

        eventos.AddRange(movimientos.Select(m => new AuditoriaCajaLineaViewModel
        {
            FechaHora = m.FechaMovimiento.AHoraComercial(),
            Usuario = m.Usuario,
            Accion = m.Concepto == ConceptoMovimientoCaja.ReversionVenta
                ? "Reversión de venta"
                : $"Movimiento · {(m.Tipo == TipoMovimientoCaja.Ingreso ? "Ingreso" : "Egreso")}",
            Entidad = "Movimiento de caja",
            Referencia = m.Referencia,
            Detalle = m.Descripcion,
            Monto = m.Monto
        }));

        eventos.AddRange(ventas
            .Where(v => v.Cancelada)
            .Select(v => new AuditoriaCajaLineaViewModel
            {
                FechaHora = v.Fecha,
                Usuario = "—",
                Accion = "Venta anulada",
                Entidad = "Venta",
                Referencia = v.Numero,
                Detalle = ClienteCorto(v.Cliente),
                Monto = v.TotalVenta
            }));

        if (cierre != null)
        {
            eventos.Add(new AuditoriaCajaLineaViewModel
            {
                FechaHora = cierre.FechaCierre.AHoraComercial(),
                Usuario = cierre.UsuarioCierre,
                Accion = "Cierre de caja",
                Entidad = "Caja",
                Referencia = apertura.Caja?.Codigo,
                Detalle = cierre.TieneDiferencia
                    ? $"Diferencia ${cierre.Diferencia.ToString("N2", CultureInfo.GetCultureInfo("es-AR"))}"
                    : "Cierre sin diferencias",
                Monto = cierre.MontoTotalReal
            });
        }

        return eventos.OrderBy(e => e.FechaHora).ToList();
    }

    // ──────────────────────────────────────────────────────────────────────
    // Helpers de clasificación / etiquetas (portados de las vistas / CajaService)
    // ──────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Replica de <c>CajaService.EsMovimientoFisico</c>: solo el efectivo modifica la caja física.
    /// </summary>
    public static bool EsMovimientoFisico(MovimientoCaja mov)
    {
        if (mov.TipoPago.HasValue)
            return mov.TipoPago.Value == TipoPago.Efectivo;

        if (MedioLabelMovimiento(mov).Equals("Efectivo", StringComparison.OrdinalIgnoreCase))
            return true;

        return mov.Concepto is ConceptoMovimientoCaja.GastoOperativo
            or ConceptoMovimientoCaja.ExtraccionEfectivo
            or ConceptoMovimientoCaja.DepositoEfectivo
            or ConceptoMovimientoCaja.DevolucionCliente
            or ConceptoMovimientoCaja.AjusteCaja;
    }

    private static bool GeneraIngresoInmediato(TipoPago tipoPago) =>
        tipoPago != TipoPago.CreditoPersonal && tipoPago != TipoPago.CuentaCorriente;

    private static string MedioLabelMovimiento(MovimientoCaja mov)
    {
        if (mov.TipoPago.HasValue)
            return TipoPagoLabel(mov.TipoPago.Value);

        return mov.Concepto switch
        {
            ConceptoMovimientoCaja.VentaEfectivo => "Efectivo",
            ConceptoMovimientoCaja.VentaTarjeta => "Tarjeta",
            ConceptoMovimientoCaja.VentaCheque => "Cheque",
            ConceptoMovimientoCaja.VentaTransferencia => "Transferencia",
            ConceptoMovimientoCaja.VentaMercadoPago => "Mercado Pago",
            ConceptoMovimientoCaja.VentaNotaCredito => "Nota de crédito",
            ConceptoMovimientoCaja.DepositoEfectivo => "Efectivo",
            ConceptoMovimientoCaja.ExtraccionEfectivo => "Efectivo",
            ConceptoMovimientoCaja.GastoOperativo => "Efectivo",
            ConceptoMovimientoCaja.AjusteCaja => "Ajuste",
            _ => InferirMedioPorObservaciones(mov.Observaciones)
        };
    }

    private static string InferirMedioPorObservaciones(string? observaciones)
    {
        if (string.IsNullOrWhiteSpace(observaciones)) return "Efectivo";
        var obs = observaciones.ToLowerInvariant();
        if (obs.Contains("transferencia")) return "Transferencia";
        if (obs.Contains("mercadopago") || obs.Contains("mercado pago")) return "Mercado Pago";
        if (obs.Contains("débito") || obs.Contains("debito")) return "Tarjeta Débito";
        if (obs.Contains("crédito") || obs.Contains("credito") || obs.Contains("tarjeta")) return "Tarjeta";
        if (obs.Contains("cheque")) return "Cheque";
        return "Efectivo";
    }

    private static string MedioKey(TipoPago tipoPago) => tipoPago switch
    {
        TipoPago.Efectivo => "efectivo",
        TipoPago.Tarjeta or TipoPago.TarjetaDebito or TipoPago.TarjetaCredito => "tarjeta",
        TipoPago.MercadoPago => "mercadopago",
        TipoPago.NotaCredito => "notacredito",
        TipoPago.Transferencia => "transferencia",
        TipoPago.Cheque => "cheque",
        TipoPago.CreditoPersonal => "credito",
        TipoPago.CuentaCorriente => "cuentacorriente",
        _ => "otro"
    };

    private static string MedioKey(string medioPago)
    {
        var medio = (medioPago ?? string.Empty).ToLowerInvariant();
        if (medio.Contains("efectivo")) return "efectivo";
        if (medio.Contains("tarjeta")) return "tarjeta";
        if (medio.Contains("mercado")) return "mercadopago";
        if (medio.Contains("transferencia")) return "transferencia";
        if (medio.Contains("cheque")) return "cheque";
        if (medio.Contains("nota de cr")) return "notacredito";
        if (medio.Contains("crédito") || medio.Contains("credito")) return "credito";
        if (medio.Contains("cuenta")) return "cuentacorriente";
        return "otro";
    }

    private static string MedioLabelFromKey(string key) => key switch
    {
        "efectivo" => "Efectivo",
        "tarjeta" => "Tarjeta",
        "mercadopago" => "Mercado Pago",
        "transferencia" => "Transferencia",
        "cheque" => "Cheque",
        "credito" => "Crédito personal",
        "cuentacorriente" => "Cuenta corriente",
        "notacredito" => "Nota de crédito",
        _ => "Otro"
    };

    private static string TipoPagoLabel(TipoPago tipoPago) => tipoPago switch
    {
        TipoPago.Efectivo => "Efectivo",
        TipoPago.Transferencia => "Transferencia",
        TipoPago.TarjetaDebito => "Tarjeta débito",
        TipoPago.TarjetaCredito => "Tarjeta crédito",
        TipoPago.Tarjeta => "Tarjeta",
        TipoPago.Cheque => "Cheque",
        TipoPago.CreditoPersonal => "Crédito personal",
        TipoPago.CuentaCorriente => "Cuenta corriente",
        TipoPago.MercadoPago => "Mercado Pago",
        TipoPago.NotaCredito => "Nota de crédito",
        _ => tipoPago.ToString()
    };

    private static string EstadoLabel(EstadoVenta estado) => estado switch
    {
        EstadoVenta.Cotizacion => "Cotización",
        EstadoVenta.Presupuesto => "Presupuesto",
        EstadoVenta.Confirmada => "Confirmada",
        EstadoVenta.Facturada => "Facturada",
        EstadoVenta.Entregada => "Entregada",
        EstadoVenta.Cancelada => "Cancelada",
        EstadoVenta.PendienteRequisitos => "Pendiente requisitos",
        EstadoVenta.PendienteFinanciacion => "Pendiente financiación",
        _ => estado.ToString()
    };

    private static string EstadoChipClass(EstadoVenta estado) => estado switch
    {
        EstadoVenta.Confirmada => "chip chip-info",
        EstadoVenta.Facturada or EstadoVenta.Entregada => "chip chip-ok",
        EstadoVenta.PendienteRequisitos or EstadoVenta.PendienteFinanciacion => "chip chip-warn",
        EstadoVenta.Cancelada => "chip chip-bad",
        _ => "chip chip-neutral"
    };

    private static string ConceptoLabel(ConceptoMovimientoCaja concepto) => concepto switch
    {
        ConceptoMovimientoCaja.VentaEfectivo => "Venta efectivo",
        ConceptoMovimientoCaja.VentaTarjeta => "Venta tarjeta",
        ConceptoMovimientoCaja.VentaCheque => "Venta cheque",
        ConceptoMovimientoCaja.VentaTransferencia => "Venta transferencia",
        ConceptoMovimientoCaja.VentaMercadoPago => "Venta Mercado Pago",
        ConceptoMovimientoCaja.VentaNotaCredito => "Venta con nota de crédito",
        ConceptoMovimientoCaja.LiquidacionMercadoLibre => "Liquidación Mercado Libre",
        ConceptoMovimientoCaja.CobroCuota => "Cobro cuota",
        ConceptoMovimientoCaja.CancelacionCredito => "Cancelación crédito",
        ConceptoMovimientoCaja.AnticipoCredito => "Anticipo crédito",
        ConceptoMovimientoCaja.GastoOperativo => "Gasto operativo",
        ConceptoMovimientoCaja.ExtraccionEfectivo => "Extracción efectivo",
        ConceptoMovimientoCaja.DepositoEfectivo => "Depósito efectivo",
        ConceptoMovimientoCaja.DevolucionCliente => "Devolución cliente",
        ConceptoMovimientoCaja.CobroCambioProducto => "Cobro de diferencia de un cambio",
        ConceptoMovimientoCaja.ReversionVenta => "Reversión venta",
        ConceptoMovimientoCaja.AcreditacionCheque => "Acreditación de cheque",
        ConceptoMovimientoCaja.RechazoCheque => "Rechazo de cheque",
        ConceptoMovimientoCaja.AjusteCaja => "Ajuste caja",
        ConceptoMovimientoCaja.CambioMoneda => "Cambio por dólares billete",
        ConceptoMovimientoCaja.Otro => "Otro",
        _ => concepto.ToString()
    };

    private static string ClienteLabel(Venta venta)
    {
        if (venta.Cliente == null) return venta.NombreClienteLibre ?? "Sin cliente";
        if (!string.IsNullOrWhiteSpace(venta.Cliente.NombreCompleto)) return venta.Cliente.NombreCompleto!;
        var nombre = $"{venta.Cliente.Apellido}, {venta.Cliente.Nombre}".Trim(' ', ',');
        return string.IsNullOrWhiteSpace(nombre) ? "Sin cliente" : nombre;
    }

    private static string ClienteCorto(string cliente) =>
        string.IsNullOrWhiteSpace(cliente) ? "Sin cliente" : cliente;
}
