using Microsoft.EntityFrameworkCore;
using TheBuryProject.Helpers;
using System.Globalization;
using TheBuryProject.Data;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    public class DashboardService : IDashboardService
    {
        /// <summary>
        /// Ventas que cuentan como ventas en KPIs y gráficos: mismo criterio que <c>ReporteService</c>.
        /// Cotizaciones, presupuestos, ventas canceladas y pendientes de requisitos/financiación no son ventas concretadas.
        /// </summary>
        private static readonly EstadoVenta[] EstadosVentaComerciales =
        {
            EstadoVenta.Confirmada,
            EstadoVenta.Facturada,
            EstadoVenta.Entregada
        };

        /// <summary>Cuotas con deuda: el job diario pasa Pendiente a Vencida y un pago parcial deja Parcial.</summary>
        private static readonly EstadoCuota[] EstadosCuotaConDeuda =
        {
            EstadoCuota.Pendiente,
            EstadoCuota.Vencida,
            EstadoCuota.Parcial
        };

        #region Constructor y dependencias

        private readonly AppDbContext _context;
        private readonly ILogger<DashboardService> _logger;
        private readonly IRelojComercial _reloj;
        private readonly ICotizacionDeudaProvider? _cotizaciones;

        public DashboardService(
            AppDbContext context, ILogger<DashboardService> logger, IRelojComercial? reloj = null, ICotizacionDeudaProvider? cotizaciones = null)
        {
            _cotizaciones = cotizaciones;
            _context = context;
            _logger = logger;
            // PUN-ML7: fuente única de "hoy" para vencimiento/cobranza. La inyección obligatoria sería
            // preferible, pero DashboardServiceTests (fuera del alcance de esta corrección) construye
            // este servicio sin pasar reloj — el fallback es inerte en producción (Program.cs registra
            // IRelojComercial como Singleton; DI siempre lo resuelve) y solo se alcanza ahí.
            _reloj = reloj ?? RelojComercial.Sistema;
        }

        #endregion

        // P-02 / C15: FechaDevolucion es un instante UTC; el dashboard agrupa por día/mes comercial argentino.
        private static VentasNetas.DevolucionNeta DevolucionEnHoraComercial(VentasNetas.DevolucionNeta d) =>
            d with { Fecha = FechaComercial.AComercial(d.Fecha) };

        #region Dashboard principal

        public async Task<DashboardViewModel> GetDashboardDataAsync()
        {
            // PUN-ML7: fecha comercial única (antes DateTime.Today) para todo el dashboard —
            // vencimiento de cuotas y ventanas "hoy/mes/año" de ventas y cobranza.
            var hoy = _reloj.InicioDiaComercial;
            var manana = hoy.AddDays(1);
            var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
            var inicioAnio = new DateTime(hoy.Year, 1, 1);
            // P-02 / C15: FechaVenta (y FechaDevolucion) son instantes UTC; las ventanas son días comerciales argentinos.
            var inicioAnioUtc = FechaComercial.InicioDiaUtc(inicioAnio);

            // DbContext no es thread-safe: ejecutar queries secuencialmente
            var totalClientes     = await _context.Clientes.CountAsync(c => !c.IsDeleted);
            var clientesActivos   = await _context.Clientes.CountAsync(c => !c.IsDeleted && c.Activo);
            var clientesNuevosMes = await _context.Clientes.CountAsync(c => !c.IsDeleted && c.CreatedAt >= inicioMes);

            // Ventas: fetch raw para evitar expresiones no traducibles (.Date, decimal cast)
            var ventasRaw = await _context.Ventas.Comerciales()
                .Where(v => v.FechaVenta >= inicioAnioUtc)
                .Select(v => new { v.Id, v.FechaVenta, v.Total, v.MonedaComercial, v.TotalPactadoUsd })
                .ToListAsync();
            ventasRaw = ventasRaw.Select(v => new { v.Id, FechaVenta = FechaComercial.AComercial(v.FechaVenta), v.Total, v.MonedaComercial, v.TotalPactadoUsd }).ToList();
            // Fase 4.9: las ventas pactadas en dólares se informan aparte en US$ (su total en pesos, el facturado, ya está en los totales en
            // pesos). Nunca se suman pesos y dólares.
            var ventasUsdMes = ventasRaw.Where(v => v.FechaVenta >= inicioMes && v.MonedaComercial == CodigoMoneda.USD).ToList();
            // H10/D3: las ventas del período se informan netas de devoluciones Aprobadas/Completadas, por FECHA DE
            // DEVOLUCIÓN (misma definición que ReporteService.GenerarReporteVentasAsync).
            var devolucionesAnio = (await VentasNetas.ObtenerDevolucionesAsync(_context, inicioAnioUtc, null)).Select(DevolucionEnHoraComercial).ToList();
            var ventasHoy     = ventasRaw.Where(v => v.FechaVenta >= hoy && v.FechaVenta < manana).Sum(v => v.Total)
                                - devolucionesAnio.Where(d => d.Fecha >= hoy && d.Fecha < manana).Sum(d => d.Bruto);
            var ventasBrutasMes = ventasRaw.Where(v => v.FechaVenta >= inicioMes).Sum(v => v.Total);
            var devolucionesMes = devolucionesAnio.Where(d => d.Fecha >= inicioMes).ToList();
            var devolucionesMesTotal = devolucionesMes.Sum(d => d.Bruto);
            var ventasMes     = ventasBrutasMes - devolucionesMesTotal;
            var cantVentasMes = ventasRaw.Count(v => v.FechaVenta >= inicioMes);
            var ventasAnio    = ventasRaw.Sum(v => v.Total) - devolucionesAnio.Sum(d => d.Bruto);
            // H11: ticket promedio = (ventas brutas del mes − devoluciones de esas mismas ventas) ÷ cantidad de ventas del mes.
            var ventaIdsMes = ventasRaw.Where(v => v.FechaVenta >= inicioMes).Select(v => v.Id).ToHashSet();
            var ticketPromedio = VentasNetas.CalcularTicketPromedio(ventasBrutasMes, cantVentasMes, devolucionesMes, ventaIdsMes);

            // Créditos: fetch raw para sumas — incluye todos los estados operativos
            var estadosOperativos = new[]
            {
                EstadoCredito.Activo,
                EstadoCredito.Generado,
                EstadoCredito.Configurado,
                EstadoCredito.Aprobado,
                EstadoCredito.PendienteConfiguracion
            };
            // Fase 4: los créditos en dólares cuentan (su saldo en pesos es el equivalente a la cotización del día) y su deuda en dólares se informa aparte.
            var creditosRaw = await _context.Creditos
                .ConCreditosEnDolares()
                .Where(c => !c.IsDeleted && c.Cliente != null && estadosOperativos.Contains(c.Estado))
                .Select(c => new { c.TotalAPagar, c.SaldoPendiente, c.Modalidad, c.SaldoPendienteUsd, c.TipoCambioOrigen })
                .ToListAsync();

            // La cotización solo se consulta si hay deuda en dólares (los créditos en pesos no pagan ninguna consulta de más).
            decimal? cotizacionDelDia = null;
            var cotizacionCargada = false;
            async Task CargarCotizacionSiHaceFaltaAsync(bool hayDolares)
            {
                if (hayDolares && !cotizacionCargada)
                {
                    cotizacionDelDia = await CotizacionDelDiaAsync();
                    cotizacionCargada = true;
                }
            }
            await CargarCotizacionSiHaceFaltaAsync(creditosRaw.Any(c => c.Modalidad == ModalidadCredito.Dolares));

            var creditosActivos    = creditosRaw.Count;
            // Monto total contratado: solo créditos en pesos fijos. El total de un crédito en dólares se informa en dólares (C-14), no se mezcla.
            var montoTotalCreditos = creditosRaw.Where(c => c.Modalidad == ModalidadCredito.PesosFijos).Sum(c => c.TotalAPagar);
            var saldoPendiente     = creditosRaw.Sum(c => ValuacionDeuda.SaldoCreditoEnPesos(
                c.Modalidad, c.SaldoPendiente, c.SaldoPendienteUsd, cotizacionDelDia, c.TipoCambioOrigen));
            var saldoPendienteUsd  = creditosRaw.Where(c => c.Modalidad == ModalidadCredito.Dolares).Sum(c => c.SaldoPendienteUsd ?? 0m);

            // Cuotas pendientes
            var cuotasPendientesRaw = await _context.Cuotas
                .ConCreditosEnDolares()
                .Where(c => !c.IsDeleted && c.Credito != null && !c.Credito.IsDeleted &&
                            c.Credito.Cliente != null &&
                            EstadosCuotaConDeuda.Contains(c.Estado))
                .Select(c => new
                {
                    c.FechaVencimiento, c.MontoTotal, c.MontoPagado, c.MontoTotalUsd, c.MontoPagadoUsd,
                    Modalidad = c.Credito.Modalidad, c.Credito.TipoCambioOrigen
                })
                .ToListAsync();
            await CargarCotizacionSiHaceFaltaAsync(cuotasPendientesRaw.Any(c => c.Modalidad == ModalidadCredito.Dolares));
            var cuotasVencidasCount = cuotasPendientesRaw.Count(c => c.FechaVencimiento < hoy);
            var montoVencido        = cuotasPendientesRaw.Where(c => c.FechaVencimiento < hoy).Sum(c => ValuacionDeuda.SaldoCuotaEnPesos(
                c.Modalidad, c.MontoTotal, c.MontoPagado, c.MontoTotalUsd, c.MontoPagadoUsd, cotizacionDelDia, c.TipoCambioOrigen));
            var montoVencidoUsd     = cuotasPendientesRaw
                .Where(c => c.FechaVencimiento < hoy && c.Modalidad == ModalidadCredito.Dolares)
                .Sum(c => (c.MontoTotalUsd ?? 0m) - (c.MontoPagadoUsd ?? 0m));

            // Cuotas pagadas: fetch raw para evitar .Value.Date
            // Pesos fijos: cuotas pagadas, como siempre. Dólares: los pagos aplicados del ledger por su fecha de pago (una cuota en dólares con cobros parciales
            // tiene FechaPago vacía y MontoPagado acumulado: tomarla de la cuota atribuiría los cobros a la fecha de cancelación).
            var cuotasPagadasRaw = await _context.Cuotas
                .Where(c => !c.IsDeleted && c.Credito != null && !c.Credito.IsDeleted &&
                            c.Credito.Cliente != null &&
                            c.Estado == EstadoCuota.Pagada && c.FechaPago.HasValue &&
                            c.FechaPago >= inicioAnio)
                .Select(c => new { c.FechaPago, c.MontoPagado })
                .ToListAsync();
            var pagosUsd = await PagosEnDolaresAsync(DateOnly.FromDateTime(inicioAnio), null);
            var hoyComercial = DateOnly.FromDateTime(hoy);
            var cobranzaHoy  = cuotasPagadasRaw.Where(c => c.FechaPago!.Value >= hoy && c.FechaPago.Value < manana).Sum(c => c.MontoPagado)
                               + pagosUsd.Where(p => p.Fecha == hoyComercial).Sum(p => p.Pesos);
            var cobranzaMes  = cuotasPagadasRaw.Where(c => c.FechaPago!.Value >= inicioMes).Sum(c => c.MontoPagado)
                               + pagosUsd.Where(p => p.Fecha >= DateOnly.FromDateTime(inicioMes)).Sum(p => p.Pesos);
            var cobranzaAnio = cuotasPagadasRaw.Sum(c => c.MontoPagado) + pagosUsd.Sum(p => p.Pesos);

            var tasaMorosidad       = await CalcularTasaMorosidadAsync();
            var efectividadCobranza = await CalcularEfectividadCobranzaAsync();
            var efectividadCobranzaUsd = await CalcularEfectividadCobranzaUsdAsync();

            // Productos: fetch raw para evitar multiplicación no traducible
            var productosRaw = await _context.Productos
                .Where(p => !p.IsDeleted)
                .Select(p => new { p.StockActual, p.PrecioVenta, p.PrecioCompra, p.StockMinimo, p.Activo })
                .ToListAsync();
            var productosTotales   = productosRaw.Count;
            // Mismo criterio que el panel "Alertas de stock" (GetAlertasStockRecientesAsync): activos en o bajo el mínimo.
            var productosStockBajo = productosRaw.Count(p => p.Activo && p.StockActual <= p.StockMinimo);
            var valorStockPrecioVenta = productosRaw.Sum(p => p.StockActual * p.PrecioVenta);
            var valorStockCostoActual = productosRaw.Sum(p => p.StockActual * p.PrecioCompra);

            var ventasUlt7      = await GetVentasUltimos7DiasAsync();
            var ventasUlt12     = await GetVentasUltimos12MesesAsync();
            var prodMasVendidos = await GetProductosMasVendidosAsync();
            var creditosEstado  = await GetCreditosPorEstadoAsync();
            var cobranzaUlt6    = await GetCobranzaUltimos6MesesAsync();
            var cuotasProximas  = await GetCuotasProximasVencerAsync();
            var cuotasVencLista = await GetCuotasVencidasListaAsync();
            var ordenes         = await GetOrdenesCompraPendientesAsync();
            var alertasStock    = await GetAlertasStockRecientesAsync();
            var destacados      = await GetProductosDestacadosAsync();
            var actividad       = await GetActividadRecienteAsync();

            return new DashboardViewModel
            {
                TotalClientes        = totalClientes,
                ClientesActivos      = clientesActivos,
                ClientesNuevosMes    = clientesNuevosMes,

                VentasTotalesHoy     = ventasHoy,
                VentasTotalesMes     = ventasMes,
                CantidadVentasMes    = cantVentasMes,
                CantidadVentasUsdMes = ventasUsdMes.Count,
                VentasUsdPactadoMes  = ventasUsdMes.Sum(v => v.TotalPactadoUsd ?? 0m),
                VentasUsdPesosMes    = ventasUsdMes.Sum(v => v.Total),
                VentasTotalesAnio    = ventasAnio,
                VentasBrutasMes      = ventasBrutasMes,
                DevolucionesMes      = devolucionesMesTotal,
                CantidadDevolucionesMes = devolucionesMes.Count,
                TicketPromedio       = ticketPromedio,

                CreditosActivos      = creditosActivos,
                MontoTotalCreditos   = montoTotalCreditos,
                SaldoPendienteTotal  = saldoPendiente,
                SaldoPendienteUsd    = saldoPendienteUsd,

                CuotasVencidasTotal  = cuotasVencidasCount,
                MontoVencidoTotal    = montoVencido,
                MontoVencidoUsd      = montoVencidoUsd,
                EtiquetaCotizacionEquivalente = saldoPendienteUsd > 0m || montoVencidoUsd > 0m
                    ? ReferenciaCotizacion.EtiquetaDeTotal(_cotizacionUsada) : null,

                CobranzaHoy          = cobranzaHoy,
                CobranzaMes          = cobranzaMes,
                CobranzaAnio         = cobranzaAnio,

                TasaMorosidad        = tasaMorosidad,
                EfectividadCobranza  = efectividadCobranza,
                EfectividadCobranzaUsd = efectividadCobranzaUsd,

                ProductosTotales     = productosTotales,
                ProductosStockBajo   = productosStockBajo,
                ValorStockPrecioVenta = valorStockPrecioVenta,
                ValorStockCostoActual = valorStockCostoActual,
                ValorTotalStock       = valorStockPrecioVenta,

                VentasUltimos7Dias      = ventasUlt7,
                VentasUltimos12Meses    = ventasUlt12,
                ProductosMasVendidos    = prodMasVendidos,
                CreditosPorEstado       = creditosEstado,
                CobranzaUltimos6Meses   = cobranzaUlt6,

                CuotasProximasVencer    = cuotasProximas,
                CuotasVencidasLista     = cuotasVencLista,
                OrdenesCompraPendientes = ordenes,

                CuotasProximasVencerCount      = cuotasProximas.Count,
                MontoCuotasProximasVencer       = cuotasProximas.Sum(c => c.Monto),
                OrdenesCompraPendientesCount    = ordenes.Count,
                MontoOrdenesCompraPendientes    = ordenes.Sum(o => o.Total),

                AlertasStockRecientes  = alertasStock,
                ProductosDestacados    = destacados,
                ActividadReciente      = actividad
            };
        }

        #endregion

        #region KPIs

        /// <summary>Cotización del día para valuar deuda en dólares; solo se consulta si el llamador la necesita y existe el proveedor.</summary>
        private CotizacionDeuda? _cotizacionUsada;

        private async Task<decimal?> CotizacionDelDiaAsync()
        {
            if (_cotizaciones is null)
                return null;
            _cotizacionUsada = await _cotizaciones.ObtenerAsync();
            return _cotizacionUsada?.Compra;
        }

        private async Task<decimal> CalcularTasaMorosidadAsync()
        {
            var totalCuotas = await _context.Cuotas
                .ConCreditosEnDolares()
                .Where(c => !c.IsDeleted &&
                            c.Credito != null &&
                            !c.Credito.IsDeleted &&
                            c.Credito.Cliente != null &&
                            EstadosCuotaConDeuda.Contains(c.Estado))
                .CountAsync();

            if (totalCuotas == 0) return 0;

            var cuotasVencidas = await _context.Cuotas
                .ConCreditosEnDolares()
                .CountAsync(c => !c.IsDeleted &&
                           c.Credito != null &&
                           !c.Credito.IsDeleted &&
                           c.Credito.Cliente != null &&
                           EstadosCuotaConDeuda.Contains(c.Estado) &&
                           c.FechaVencimiento < _reloj.InicioDiaComercial);

            return ((decimal)cuotasVencidas / totalCuotas) * 100;
        }

        // Solo pesos fijos: el filtro SoloPesosFijos deja afuera los créditos en dólares, que se miden aparte y en dólares (CalcularEfectividadCobranzaUsdAsync).
        private async Task<decimal> CalcularEfectividadCobranzaAsync()
        {
            var hoy = _reloj.InicioDiaComercial;
            var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);

            var cuotasRaw = await _context.Cuotas
                .Where(c => !c.IsDeleted &&
                            c.Credito != null &&
                            !c.Credito.IsDeleted &&
                            c.Credito.Cliente != null &&
                            c.FechaVencimiento >= inicioMes)
                .Select(c => new { c.FechaVencimiento, c.MontoTotal, c.Estado, c.FechaPago, c.MontoPagado })
                .ToListAsync();

            var montoEsperado = cuotasRaw
                .Where(c => c.FechaVencimiento < hoy)
                .Sum(c => c.MontoTotal);

            if (montoEsperado == 0) return 0;

            var montoRecaudado = cuotasRaw
                .Where(c => c.Estado == EstadoCuota.Pagada && c.FechaPago.HasValue && c.FechaPago.Value >= inicioMes)
                .Sum(c => c.MontoPagado);

            return (montoRecaudado / montoEsperado) * 100;
        }

        private sealed record PagoUsdLedger(DateOnly Fecha, int CuotaId, DateTime VencimientoCuota, decimal Usd, decimal Pesos);

        /// <summary>
        /// Pagos aplicados de créditos en dólares por su fecha comercial de pago: dólares y pesos de CUOTA cancelados (sin revaluar). Cierre de la 4.7: un cobro puede
        /// cancelar además punitorio y llevar recargo o descuento del medio; la cobranza mide la deuda de cuota cancelada, igual que en pesos (Cuota.MontoPagado), así
        /// que se toma la parte de cuota (ImporteAplicadoCuota / ImporteAplicadoCuotaUsd). El dinero ingresado (con punitorio y ajuste) es el de caja
        /// (PagoCuota.ImporteCobrado). Los cobros anteriores a la 4.7 no tienen la parte en dólares: ahí todo lo acreditado fue cuota (no había punitorio en dólares).
        /// </summary>
        private async Task<List<PagoUsdLedger>> PagosEnDolaresAsync(DateOnly desde, DateTime? vencimientoDesde)
        {
            var consulta = _context.PagosCuota
                .ConCreditosEnDolares()
                .AsNoTracking()
                .Where(p => !p.IsDeleted && p.Estado == EstadoPagoCuota.Aplicado
                            && p.Cuota.Credito.Modalidad == ModalidadCredito.Dolares
                            && !p.Cuota.IsDeleted && !p.Cuota.Credito.IsDeleted
                            && p.FechaPagoComercial >= desde);
            if (vencimientoDesde.HasValue)
                consulta = consulta.Where(p => p.Cuota.FechaVencimiento >= vencimientoDesde.Value);
            return await consulta
                .Select(p => new PagoUsdLedger(p.FechaPagoComercial, p.CuotaId, p.Cuota.FechaVencimiento,
                    p.ImporteAplicadoCuotaUsd ?? p.ImporteUsdAcreditado ?? 0m, p.ImporteAplicadoCuota ?? p.ImporteTotal))
                .ToListAsync();
        }

        /// <summary>
        /// Fase 4.4 (C-14): efectividad de cobranza de los créditos en dólares, en dólares: dólares recaudados por cuotas pagadas este mes / dólares de las cuotas vencidas
        /// del mes. Nunca se compara un importe en pesos con uno en dólares ni se revalúa con la cotización de hoy.
        /// </summary>
        private async Task<decimal?> CalcularEfectividadCobranzaUsdAsync()
        {
            var hoy = _reloj.InicioDiaComercial;
            var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);

            var cuotasRaw = await _context.Cuotas
                .ConCreditosEnDolares()
                .Where(c => !c.IsDeleted &&
                            c.Credito != null &&
                            !c.Credito.IsDeleted &&
                            c.Credito.Cliente != null &&
                            c.Credito.Modalidad == ModalidadCredito.Dolares &&
                            c.FechaVencimiento >= inicioMes)
                .Select(c => new { c.FechaVencimiento, c.MontoTotalUsd })
                .ToListAsync();

            var esperado = cuotasRaw.Where(c => c.FechaVencimiento < hoy).Sum(c => c.MontoTotalUsd ?? 0m);
            // 4.6: sin cuotas en dólares vencidas en el mes no hay base para medir la efectividad; se informa «sin datos», no 0 %
            // (en el laboratorio se veía 0 % en un mes con cobros adelantados).
            if (esperado == 0) return null;

            // Recaudado = dólares acreditados por pagos aplicados DEL MES (ledger), de las cuotas de ese mismo grupo (vencidas desde el inicio del mes). Un cobro parcial cuenta
            // en el mes en que se hizo; los pagos de otros meses no entran.
            var recaudado = (await PagosEnDolaresAsync(DateOnly.FromDateTime(inicioMes), inicioMes)).Sum(p => p.Usd);

            return (recaudado / esperado) * 100;
        }

        #endregion

        #region Datos para gráficos

        private async Task<List<VentasPorDiaDto>> GetVentasUltimos7DiasAsync()
        {
            var hoy = _reloj.InicioDiaComercial;
            var hace7Dias = hoy.AddDays(-7);

            var raw = (await _context.Ventas.Comerciales()
                .Where(v => v.FechaVenta >= FechaComercial.InicioDiaUtc(hace7Dias))
                .Select(v => new { v.FechaVenta, v.Total })
                .ToListAsync())
                .Select(v => new { FechaVenta = FechaComercial.AComercial(v.FechaVenta), v.Total })
                .ToList();

            // H10/D3: cada día resta las devoluciones con esa fecha de devolución (puede quedar negativo).
            var devoluciones = (await VentasNetas.ObtenerDevolucionesAsync(_context, FechaComercial.InicioDiaUtc(hace7Dias), null)).Select(DevolucionEnHoraComercial).ToList();
            var devueltoPorDia = devoluciones.GroupBy(d => d.Fecha.Date).ToDictionary(g => g.Key, g => g.Sum(d => d.Bruto));

            var agrupado = raw
                .GroupBy(v => v.FechaVenta.Date)
                .Select(g => new VentasPorDiaDto
                {
                    Fecha = g.Key,
                    Total = g.Sum(v => v.Total) - devueltoPorDia.GetValueOrDefault(g.Key, 0m),
                    Cantidad = g.Count()
                })
                .ToDictionary(v => v.Fecha);

            // Rellenar días faltantes
            var resultado = new List<VentasPorDiaDto>();
            for (var fecha = hace7Dias.Date; fecha <= hoy; fecha = fecha.AddDays(1))
            {
                resultado.Add(agrupado.TryGetValue(fecha, out var d)
                    ? d
                    : new VentasPorDiaDto { Fecha = fecha, Total = -devueltoPorDia.GetValueOrDefault(fecha, 0m), Cantidad = 0 });
            }

            return resultado;
        }

        private async Task<List<VentasPorMesDto>> GetVentasUltimos12MesesAsync()
        {
            var hace12Meses = _reloj.InicioDiaComercial.AddMonths(-12);
            var cultura = CultureInfo.GetCultureInfo("es-AR");

            var raw = (await _context.Ventas.Comerciales()
                .Where(v => v.FechaVenta >= FechaComercial.InicioDiaUtc(hace12Meses))
                .Select(v => new { v.FechaVenta, v.Total })
                .ToListAsync())
                .Select(v => new { FechaVenta = FechaComercial.AComercial(v.FechaVenta), v.Total })
                .ToList();

            // H10/D3: cada mes resta las devoluciones con fecha de devolución en ese mes.
            var devoluciones = (await VentasNetas.ObtenerDevolucionesAsync(_context, FechaComercial.InicioDiaUtc(hace12Meses), null)).Select(DevolucionEnHoraComercial).ToList();
            var devueltoPorMes = devoluciones
                .GroupBy(d => (d.Fecha.Year, d.Fecha.Month))
                .ToDictionary(g => g.Key, g => g.Sum(d => d.Bruto));

            var ventasPorMes = raw
                .GroupBy(v => (v.FechaVenta.Year, v.FechaVenta.Month))
                .ToDictionary(g => g.Key, g => (Total: g.Sum(v => v.Total), Cantidad: g.Count()));

            return ventasPorMes.Keys.Union(devueltoPorMes.Keys)
                .Select(k => new VentasPorMesDto
                {
                    Anio = k.Year,
                    Mes = k.Month,
                    MesNombre = cultura.DateTimeFormat.GetMonthName(k.Month),
                    Total = ventasPorMes.GetValueOrDefault(k).Total - devueltoPorMes.GetValueOrDefault(k, 0m),
                    Cantidad = ventasPorMes.GetValueOrDefault(k).Cantidad
                })
                .OrderBy(v => v.Anio).ThenBy(v => v.Mes)
                .ToList();
        }

        private async Task<List<ProductoMasVendidoDto>> GetProductosMasVendidosAsync()
        {
            var hoy = _reloj.InicioDiaComercial;
            var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
            var inicioMesUtc = FechaComercial.InicioDiaUtc(inicioMes);

            var raw = await _context.VentaDetalles
                .Where(vd => !vd.IsDeleted &&
                             vd.Producto != null &&
                             !vd.Producto.IsDeleted &&
                             vd.Venta != null &&
                             !vd.Venta.IsDeleted &&
                             EstadosVentaComerciales.Contains(vd.Venta.Estado) &&
                             vd.Venta.FechaVenta >= inicioMesUtc)
                .Select(vd => new { vd.ProductoId, vd.Producto!.Nombre, vd.Cantidad, vd.Subtotal, vd.SubtotalFinal })
                .ToListAsync();

            return raw
                .GroupBy(vd => new { vd.ProductoId, vd.Nombre })
                .Select(g => new ProductoMasVendidoDto
                {
                    ProductoId = g.Key.ProductoId,
                    ProductoNombre = g.Key.Nombre,
                    Cantidad = g.Sum(vd => vd.Cantidad),
                    TotalVendido = g.Sum(vd => vd.SubtotalFinal > 0m ? vd.SubtotalFinal : vd.Subtotal)
                })
                .OrderByDescending(p => p.Cantidad)
                .Take(10)
                .ToList();
        }

        private async Task<List<EstadoCreditoDto>> GetCreditosPorEstadoAsync()
        {
            var raw = await _context.Creditos
                .ConCreditosEnDolares()
                .Where(c => !c.IsDeleted && c.Cliente != null)
                .Select(c => new { c.Estado, c.TotalAPagar, c.Modalidad, c.MontoFinanciadoUsd })
                .ToListAsync();

            return raw
                .GroupBy(c => c.Estado)
                .Select(g => new EstadoCreditoDto
                {
                    Estado = g.Key.ToString(),
                    Cantidad = g.Count(),
                    // Solo pesos fijos (ver MontoTotalCreditos); la cantidad sí cuenta los créditos en dólares.
                    Monto = g.Where(c => c.Modalidad == ModalidadCredito.PesosFijos).Sum(c => c.TotalAPagar),
                    // Fase 4.4 (C-14): lo financiado en dólares va aparte, en dólares (no se suma a Monto).
                    MontoFinanciadoUsd = g.Where(c => c.Modalidad == ModalidadCredito.Dolares).Sum(c => c.MontoFinanciadoUsd ?? 0m),
                    CantidadEnDolares = g.Count(c => c.Modalidad == ModalidadCredito.Dolares)
                })
                .ToList();
        }

        private async Task<List<CobranzaPorMesDto>> GetCobranzaUltimos6MesesAsync()
        {
            var hace6Meses = _reloj.InicioDiaComercial.AddMonths(-6);
            var inicioMes = new DateTime(hace6Meses.Year, hace6Meses.Month, 1);
            var cultura = CultureInfo.GetCultureInfo("es-AR");

            var raw = await _context.Cuotas
                .Where(c => !c.IsDeleted &&
                            c.Credito != null &&
                            !c.Credito.IsDeleted &&
                            c.Credito.Cliente != null &&
                            c.FechaVencimiento >= inicioMes)
                .Select(c => new { c.FechaVencimiento, c.MontoTotal, c.Estado, c.MontoPagado })
                .ToListAsync();

            // Fase 4.4 (C-14): las cuotas de créditos en dólares se agregan aparte y en su moneda. Lo cobrado en pesos por ellas es historia (Cuota.MontoPagado), sin revaluar.
            // 4.6 (revisión de Codex): lo cobrado en el período cuenta aunque la cuota haya vencido antes (deuda vieja cobrada hoy); el filtro por vencimiento
            // es solo para lo esperado.
            var pagosUsdLedger = await PagosEnDolaresAsync(DateOnly.FromDateTime(inicioMes), null);
            var rawUsd = await _context.Cuotas
                .ConCreditosEnDolares()
                .Where(c => !c.IsDeleted &&
                            c.Credito != null &&
                            !c.Credito.IsDeleted &&
                            c.Credito.Cliente != null &&
                            c.Credito.Modalidad == ModalidadCredito.Dolares &&
                            c.FechaVencimiento >= inicioMes)
                .Select(c => new { c.FechaVencimiento, c.MontoTotalUsd })
                .ToListAsync();

            var pesosPorMes = raw
                .GroupBy(c => (c.FechaVencimiento.Year, c.FechaVencimiento.Month))
                .ToDictionary(g => g.Key, g => (Esperado: g.Sum(c => c.MontoTotal), Recaudado: g.Where(c => c.Estado == EstadoCuota.Pagada).Sum(c => c.MontoPagado)));
            var esperadoUsdPorMes = rawUsd
                .GroupBy(c => (c.FechaVencimiento.Year, c.FechaVencimiento.Month))
                .ToDictionary(g => g.Key, g => g.Sum(c => c.MontoTotalUsd ?? 0m));
            // Lo recaudado va al mes en que se COBRÓ (ledger por fecha de pago), no al mes de vencimiento de la cuota.
            var recaudadoUsdPorMes = pagosUsdLedger
                .GroupBy(p => (p.Fecha.Year, p.Fecha.Month))
                .ToDictionary(g => g.Key, g => (Usd: g.Sum(p => p.Usd), Pesos: g.Sum(p => p.Pesos)));
            var usdPorMes = esperadoUsdPorMes.Keys.Union(recaudadoUsdPorMes.Keys)
                .ToDictionary(k => k, k => (
                    Esperado: esperadoUsdPorMes.GetValueOrDefault(k),
                    Recaudado: recaudadoUsdPorMes.TryGetValue(k, out var r) ? r.Usd : 0m,
                    Pesos: recaudadoUsdPorMes.TryGetValue(k, out var r2) ? r2.Pesos : 0m));

            return pesosPorMes.Keys.Union(usdPorMes.Keys)
                .Select(k =>
                {
                    pesosPorMes.TryGetValue(k, out var p);
                    usdPorMes.TryGetValue(k, out var d);
                    return new CobranzaPorMesDto
                    {
                        Anio = k.Item1,
                        Mes = k.Item2,
                        MesNombre = cultura.DateTimeFormat.GetMonthName(k.Item2),
                        MontoEsperado = p.Esperado,
                        MontoRecaudado = p.Recaudado,
                        PorcentajeEfectividad = p.Esperado > 0 ? (p.Recaudado / p.Esperado) * 100 : 0,
                        MontoEsperadoUsd = d.Esperado,
                        MontoRecaudadoUsd = d.Recaudado,
                        PorcentajeEfectividadUsd = d.Esperado > 0 ? (d.Recaudado / d.Esperado) * 100 : 0,
                        PesosCobradosEnDolares = d.Pesos
                    };
                })
                .OrderBy(c => c.Anio).ThenBy(c => c.Mes)
                .ToList();
        }

        #endregion

        #region Listas de detalle

        /// <summary>
        /// Obtiene las cuotas que vencen en los próximos 7 días
        /// </summary>
        private async Task<List<CuotaProximaVencerDto>> GetCuotasProximasVencerAsync()
        {
            var hoy = _reloj.InicioDiaComercial;
            var en7Dias = hoy.AddDays(7);

            // Consulta a la base de datos sin cálculos de fechas complejos
            var cuotasDb = await _context.Cuotas
                .ConCreditosEnDolares()
                .AsNoTracking()
                .Include(c => c.Credito)
                    .ThenInclude(cr => cr.Cliente)
                .Where(c => !c.IsDeleted &&
                            c.Credito != null &&
                            !c.Credito.IsDeleted &&
                            c.Credito.Cliente != null &&
                            (c.Estado == EstadoCuota.Pendiente || c.Estado == EstadoCuota.Parcial) &&
                            c.FechaVencimiento >= hoy &&
                            c.FechaVencimiento <= en7Dias)
                .OrderBy(c => c.FechaVencimiento)
                .Take(20)
                .Select(c => new 
                {
                    c.Id,
                    c.CreditoId,
                    CreditoNumero = c.Credito.Numero,
                    c.NumeroCuota,
                    ClienteNombre = c.Credito.Cliente.Apellido + ", " + c.Credito.Cliente.Nombre,
                    ClienteDocumento = c.Credito.Cliente.NumeroDocumento,
                    ClienteTipoDocumento = c.Credito.Cliente.TipoDocumento,
                    ClienteId = c.Credito.ClienteId,
                    c.FechaVencimiento,
                    c.MontoTotal,
                    c.MontoPagado,
                    c.MontoTotalUsd,
                    c.MontoPagadoUsd,
                    Modalidad = c.Credito.Modalidad,
                    c.Credito.TipoCambioOrigen
                })
                .ToListAsync();

            decimal? cotizacionDelDia = cuotasDb.Any(c => c.Modalidad == ModalidadCredito.Dolares) ? await CotizacionDelDiaAsync() : null;

            // Calcular días en memoria
            var cuotas = cuotasDb.Select(c => new CuotaProximaVencerDto
            {
                CuotaId = c.Id,
                CreditoId = c.CreditoId,
                CreditoNumero = c.CreditoNumero,
                NumeroCuota = c.NumeroCuota,
                ClienteNombre = c.ClienteNombre,
                ClienteDocumento = c.ClienteDocumento ?? string.Empty,
                ClienteTipoDocumento = c.ClienteTipoDocumento,
                ClienteId = c.ClienteId,
                FechaVencimiento = c.FechaVencimiento,
                Monto = ValuacionDeuda.SaldoCuotaEnPesos(
                    c.Modalidad, c.MontoTotal, c.MontoPagado, c.MontoTotalUsd, c.MontoPagadoUsd, cotizacionDelDia, c.TipoCambioOrigen),
                MontoUsd = c.Modalidad == ModalidadCredito.Dolares ? (c.MontoTotalUsd ?? 0m) - (c.MontoPagadoUsd ?? 0m) : null,
                DiasParaVencer = (c.FechaVencimiento - hoy).Days
            }).ToList();

            var productosPorCredito = await ObtenerProductosAsociadosPorCreditoAsync(cuotas.Select(c => c.CreditoId));
            foreach (var cuota in cuotas)
            {
                cuota.ProductosAsociados = productosPorCredito.TryGetValue(cuota.CreditoId, out var productos)
                    ? productos
                    : new List<CreditoProductoAsociadoViewModel>();
            }

            return cuotas;
        }

        /// <summary>
        /// Obtiene las cuotas vencidas sin pagar (ordenadas por más días vencidas)
        /// </summary>
        private async Task<List<CuotaVencidaDto>> GetCuotasVencidasListaAsync()
        {
            var hoy = _reloj.InicioDiaComercial;

            // Consulta a la base de datos sin cálculos de fechas complejos
            var cuotasDb = await _context.Cuotas
                .ConCreditosEnDolares()
                .AsNoTracking()
                .Include(c => c.Credito)
                    .ThenInclude(cr => cr.Cliente)
                .Where(c => !c.IsDeleted &&
                            c.Credito != null &&
                            !c.Credito.IsDeleted &&
                            c.Credito.Cliente != null &&
                            (c.Estado == EstadoCuota.Pendiente || c.Estado == EstadoCuota.Vencida || c.Estado == EstadoCuota.Parcial) &&
                            c.FechaVencimiento < hoy)
                .OrderBy(c => c.FechaVencimiento) // Más antiguas primero
                .Take(20)
                .Select(c => new 
                {
                    c.Id,
                    c.CreditoId,
                    CreditoNumero = c.Credito.Numero,
                    c.NumeroCuota,
                    ClienteNombre = c.Credito.Cliente.Apellido + ", " + c.Credito.Cliente.Nombre,
                    ClienteDocumento = c.Credito.Cliente.NumeroDocumento,
                    ClienteTipoDocumento = c.Credito.Cliente.TipoDocumento,
                    ClienteId = c.Credito.ClienteId,
                    c.FechaVencimiento,
                    c.MontoTotal,
                    c.MontoPagado,
                    c.MontoPunitorio,
                    c.MontoTotalUsd,
                    c.MontoPagadoUsd,
                    c.MontoPunitorioUsd,
                    Modalidad = c.Credito.Modalidad,
                    c.Credito.TipoCambioOrigen
                })
                .ToListAsync();

            decimal? cotizacionDelDia = cuotasDb.Any(c => c.Modalidad == ModalidadCredito.Dolares) ? await CotizacionDelDiaAsync() : null;

            // Calcular días en memoria
            var cuotas = cuotasDb.Select(c => new CuotaVencidaDto
            {
                CuotaId = c.Id,
                CreditoId = c.CreditoId,
                CreditoNumero = c.CreditoNumero,
                NumeroCuota = c.NumeroCuota,
                ClienteNombre = c.ClienteNombre,
                ClienteDocumento = c.ClienteDocumento ?? string.Empty,
                ClienteTipoDocumento = c.ClienteTipoDocumento,
                ClienteId = c.ClienteId,
                FechaVencimiento = c.FechaVencimiento,
                Monto = ValuacionDeuda.SaldoCuotaEnPesos(
                    c.Modalidad, c.MontoTotal, c.MontoPagado, c.MontoTotalUsd, c.MontoPagadoUsd, cotizacionDelDia, c.TipoCambioOrigen),
                MontoUsd = c.Modalidad == ModalidadCredito.Dolares ? (c.MontoTotalUsd ?? 0m) - (c.MontoPagadoUsd ?? 0m) : null,
                DiasVencidos = (hoy - c.FechaVencimiento).Days,
                // El punitorio de un crédito en dólares espera la tasa y la cláusula (C-07): se muestra su equivalente solo si ya hubiera uno aplicado.
                MontoPunitorio = c.Modalidad == ModalidadCredito.Dolares
                    ? (c.MontoPunitorioUsd is { } pu && cotizacionDelDia is { } cot ? CreditoDolaresCalculador.ImporteEnPesos(pu, cot) : 0m)
                    : c.MontoPunitorio
            }).ToList();

            var productosPorCredito = await ObtenerProductosAsociadosPorCreditoAsync(cuotas.Select(c => c.CreditoId));
            foreach (var cuota in cuotas)
            {
                cuota.ProductosAsociados = productosPorCredito.TryGetValue(cuota.CreditoId, out var productos)
                    ? productos
                    : new List<CreditoProductoAsociadoViewModel>();
            }

            return cuotas;
        }

        private async Task<Dictionary<int, List<CreditoProductoAsociadoViewModel>>> ObtenerProductosAsociadosPorCreditoAsync(
            IEnumerable<int> creditoIds)
        {
            var ids = creditoIds
                .Where(id => id > 0)
                .Distinct()
                .ToList();

            if (ids.Count == 0)
                return new Dictionary<int, List<CreditoProductoAsociadoViewModel>>();

            var detalles = await _context.Ventas
                .AsNoTracking()
                .Where(v => !v.IsDeleted &&
                            v.CreditoId.HasValue &&
                            ids.Contains(v.CreditoId.Value))
                .SelectMany(
                    v => v.Detalles.Where(d => !d.IsDeleted),
                    (venta, detalle) => new
                    {
                        CreditoId = venta.CreditoId!.Value,
                        detalle.ProductoId,
                        ProductoNombre = detalle.Producto != null ? detalle.Producto.Nombre : null,
                        ProductoCodigo = detalle.Producto != null ? detalle.Producto.Codigo : null,
                        detalle.Cantidad,
                        Total = detalle.SubtotalFinal != 0 ? detalle.SubtotalFinal : detalle.Subtotal
                    })
                .ToListAsync();

            return detalles
                .GroupBy(d => d.CreditoId)
                .ToDictionary(
                    grupo => grupo.Key,
                    grupo => grupo
                        .GroupBy(d => new
                        {
                            d.ProductoId,
                            d.ProductoNombre,
                            d.ProductoCodigo
                        })
                        .Select(producto => new CreditoProductoAsociadoViewModel
                        {
                            ProductoId = producto.Key.ProductoId,
                            ProductoNombre = string.IsNullOrWhiteSpace(producto.Key.ProductoNombre)
                                ? $"Producto #{producto.Key.ProductoId}"
                                : producto.Key.ProductoNombre,
                            ProductoCodigo = producto.Key.ProductoCodigo,
                            Cantidad = producto.Sum(x => x.Cantidad),
                            Total = producto.Sum(x => x.Total)
                        })
                        .OrderBy(p => p.ProductoNombre)
                        .ToList());
        }

        /// <summary>
        /// Obtiene las órdenes de compra pendientes (no recibidas ni canceladas)
        /// para el panel "Pagos Proveedores"
        /// </summary>
        private async Task<List<OrdenCompraPendienteDto>> GetOrdenesCompraPendientesAsync()
        {
            var estadosActivos = new[]
            {
                EstadoOrdenCompra.Enviada,
                EstadoOrdenCompra.Confirmada,
                EstadoOrdenCompra.EnTransito
            };

            var ordenes = await _context.OrdenesCompra
                .AsNoTracking()
                .Include(oc => oc.Proveedor)
                .Where(oc => !oc.IsDeleted &&
                             oc.Proveedor != null &&
                             !oc.Proveedor.IsDeleted &&
                             estadosActivos.Contains(oc.Estado))
                .OrderByDescending(oc => oc.FechaEmision)
                .Take(10)
                .Select(oc => new OrdenCompraPendienteDto
                {
                    OrdenCompraId = oc.Id,
                    Numero = oc.Numero,
                    ProveedorNombre = oc.Proveedor!.RazonSocial,
                    ProveedorId = oc.ProveedorId,
                    FechaEmision = oc.FechaEmision,
                    FechaEntregaEstimada = oc.FechaEntregaEstimada,
                    Total = oc.Total,
                    Estado = oc.Estado.ToString(),
                    EstadoColor = oc.Estado == EstadoOrdenCompra.EnTransito ? "info"
                                : oc.Estado == EstadoOrdenCompra.Confirmada ? "success"
                                : oc.Estado == EstadoOrdenCompra.Enviada ? "warning"
                                : "neutral"
                })
                .ToListAsync();

            return ordenes;
        }

        /// <summary>Factor sobre StockMinimo para clasificar stock como crítico (alineado con AlertaStockService).</summary>
        private const decimal FactorStockCritico = 0.3m;

        /// <summary>
        /// Productos activos por debajo (o en) el mínimo, clasificados por severidad,
        /// para el panel "Alertas de stock" del dashboard.
        /// </summary>
        private async Task<List<StockAlertaDto>> GetAlertasStockRecientesAsync()
        {
            // Filtro traducible en SQL; la clasificación por factor se hace en memoria.
            var productosRaw = await _context.Productos
                .AsNoTracking()
                .Where(p => !p.IsDeleted && p.Activo && p.StockActual <= p.StockMinimo)
                .Select(p => new { p.Id, p.Codigo, p.Nombre, p.StockActual, p.StockMinimo })
                .ToListAsync();

            return productosRaw
                .Select(p =>
                {
                    string severidad;
                    string severidadTexto;
                    if (p.StockActual <= 0)
                    {
                        severidad = "agotado";
                        severidadTexto = "Agotado";
                    }
                    else if (p.StockActual <= p.StockMinimo * FactorStockCritico)
                    {
                        severidad = "critico";
                        severidadTexto = "Stock crítico";
                    }
                    else
                    {
                        severidad = "bajo";
                        severidadTexto = "Reponer pronto";
                    }

                    var sugerida = (int)Math.Ceiling((p.StockMinimo * 3) - p.StockActual);
                    if (sugerida < 1) sugerida = 1;

                    return new StockAlertaDto
                    {
                        ProductoId = p.Id,
                        Codigo = p.Codigo,
                        Nombre = p.Nombre,
                        StockActual = p.StockActual,
                        StockMinimo = p.StockMinimo,
                        Severidad = severidad,
                        SeveridadTexto = severidadTexto,
                        CantidadSugerida = sugerida
                    };
                })
                .OrderBy(p => p.Severidad == "agotado" ? 0 : p.Severidad == "critico" ? 1 : 2)
                .ThenBy(p => p.StockActual)
                .Take(6)
                .ToList();
        }

        /// <summary>
        /// Productos activos marcados como destacados (EsDestacado) para el panel
        /// "Productos destacados" del dashboard.
        /// </summary>
        private async Task<List<ProductoDestacadoDto>> GetProductosDestacadosAsync()
        {
            return await _context.Productos
                .AsNoTracking()
                .Where(p => !p.IsDeleted && p.Activo && p.EsDestacado)
                .OrderBy(p => p.Nombre)
                .Take(6)
                .Select(p => new ProductoDestacadoDto
                {
                    ProductoId = p.Id,
                    Codigo = p.Codigo,
                    Nombre = p.Nombre,
                    PrecioVenta = p.PrecioVenta,
                    StockActual = p.StockActual,
                    StockMinimo = p.StockMinimo
                })
                .ToListAsync();
        }

        /// <summary>
        /// Feed de actividad reciente combinando últimas ventas, altas de cliente y alertas de stock pendientes. Todas las fechas son
        /// instantes UTC tal como se guardan (<c>FechaVenta</c>, <c>CreatedAt</c>, <c>FechaAlerta</c>): así se ordenan entre sí y se
        /// comparan con el reloj UTC para «Hace …». Solo lo que se muestra como fecha pasa a hora comercial (en <see cref="FormatHace"/>).
        /// </summary>
        private async Task<List<ActividadRecienteDto>> GetActividadRecienteAsync()
        {
            var cultura = CultureInfo.GetCultureInfo("es-AR");

            var ventas = await _context.Ventas
                .AsNoTracking()
                .Where(v => !v.IsDeleted && EstadosVentaComerciales.Contains(v.Estado))
                .OrderByDescending(v => v.FechaVenta)
                .Take(6)
                .Select(v => new { v.Numero, v.Total, v.FechaVenta })
                .ToListAsync();

            var clientes = await _context.Clientes
                .AsNoTracking()
                .Where(c => !c.IsDeleted)
                .OrderByDescending(c => c.CreatedAt)
                .Take(6)
                .Select(c => new { c.Apellido, c.Nombre, c.CreatedAt })
                .ToListAsync();

            var alertas = await _context.AlertasStock
                .AsNoTracking()
                .Where(a => !a.IsDeleted && a.Estado == EstadoAlerta.Pendiente &&
                            a.Producto != null && !a.Producto.IsDeleted)
                .OrderByDescending(a => a.FechaAlerta)
                .Take(6)
                .Select(a => new { a.Producto.Nombre, a.Producto.Codigo, a.FechaAlerta })
                .ToListAsync();

            var eventos = new List<ActividadRecienteDto>();

            eventos.AddRange(ventas.Select(v => new ActividadRecienteDto
            {
                Tipo = "venta",
                Titulo = "Venta registrada",
                Detalle = $"#{v.Numero} por {v.Total.ToString("C", cultura)}",
                // B1: instante UTC. Pasarlo antes a hora comercial lo atrasaba 3 h frente al reloj UTC y frente a clientes y alertas.
                Fecha = v.FechaVenta,
                Color = "emerald"
            }));

            eventos.AddRange(clientes.Select(c => new ActividadRecienteDto
            {
                Tipo = "cliente",
                Titulo = "Cliente nuevo",
                Detalle = $"{c.Apellido}, {c.Nombre}".Trim(' ', ','),
                Fecha = c.CreatedAt,
                Color = "primary"
            }));

            eventos.AddRange(alertas.Select(a => new ActividadRecienteDto
            {
                Tipo = "stock",
                Titulo = "Stock bajo",
                Detalle = $"{a.Nombre} ({a.Codigo})",
                Fecha = a.FechaAlerta,
                Color = "orange"
            }));

            var ahora = _reloj.AhoraUtc;
            return eventos
                .OrderByDescending(e => e.Fecha)
                .Take(6)
                .Select(e =>
                {
                    e.TiempoRelativo = FormatHace(e.Fecha, ahora);
                    return e;
                })
                .ToList();
        }

        /// <summary>Texto relativo en español a partir de una fecha UTC.</summary>
        private static string FormatHace(DateTime fechaUtc, DateTime ahoraUtc)
        {
            var delta = ahoraUtc - fechaUtc;
            if (delta.TotalSeconds < 60) return "Recién";
            if (delta.TotalMinutes < 60) return $"Hace {(int)delta.TotalMinutes} min";
            if (delta.TotalHours < 24) return $"Hace {(int)delta.TotalHours} h";
            if (delta.TotalDays < 30) return $"Hace {(int)delta.TotalDays} d";
            return fechaUtc.AHoraComercial().ToString("dd MMM", CultureInfo.GetCultureInfo("es-AR"));
        }

        #endregion
    }
}
