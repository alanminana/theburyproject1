using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    public partial class ReporteService : IReporteService
    {
        #region Constructor y dependencias

        // Umbrales de margen para clasificación de productos
        // Tramos de antigüedad de mora (días)
        private const int TramoMora30Dias = 30;
        private const int TramoMora60Dias = 60;
        private const int TramoMora90Dias = 90;

        // Ventas que cuentan como operación comercial real en los reportes de ventas/márgenes.
        // Excluye cotizaciones, presupuestos, pendientes de requisitos/financiación y canceladas
        // (mismo criterio que el reporte de comisiones).
        private static readonly EstadoVenta[] EstadosVentaComerciales =
        {
            EstadoVenta.Confirmada,
            EstadoVenta.Facturada,
            EstadoVenta.Entregada
        };

        private readonly AppDbContext _context;
        private readonly ILogger<ReporteService> _logger;
        private readonly IConfiguracionRentabilidadService? _configuracionRentabilidadService;
        private readonly IRelojComercial _reloj;
        private static readonly object QuestPdfSettingsLock = new();
        private static bool questPdfSettingsConfigured;

        private readonly TheBuryProject.Services.Moneda.ICotizacionDeudaProvider? _cotizaciones;

        public ReporteService(
            AppDbContext context,
            ILogger<ReporteService> logger,
            IConfiguracionRentabilidadService? configuracionRentabilidadService = null,
            IRelojComercial? reloj = null,
            TheBuryProject.Services.Moneda.ICotizacionDeudaProvider? cotizaciones = null)
        {
            _cotizaciones = cotizaciones;
            _context = context;
            _logger = logger;
            _configuracionRentabilidadService = configuracionRentabilidadService;
            // PUN-ML7: fuente única de "hoy" para vencimiento de cuotas. La inyección obligatoria
            // sería preferible, pero ReporteServiceTests/ReporteMorosidadTests (fuera del alcance de
            // esta corrección) construyen este servicio sin pasar reloj — el fallback es inerte en
            // producción (Program.cs registra IRelojComercial como Singleton; DI siempre lo resuelve)
            // y solo se alcanza ahí.
            _reloj = reloj ?? RelojComercial.Sistema;
        }

        #endregion

        #region Generación de reportes

        private static void ConfigurarQuestPdf()
        {
            lock (QuestPdfSettingsLock)
            {
                if (questPdfSettingsConfigured)
                    return;

                QuestPDF.Settings.License = LicenseType.Community;
                QuestPDF.Settings.UseEnvironmentFonts = false;
                QuestPDF.Settings.FontDiscoveryPaths.Clear();
                questPdfSettingsConfigured = true;
            }
        }

        public async Task<ReporteVentasResultadoViewModel> GenerarReporteVentasAsync(ReporteVentasFiltroViewModel filtro)
        {
            try
            {
                var query = _context.Ventas
                    .AsNoTracking()
                    .Include(v => v.Cliente)
                    .Include(v => v.VendedorUser)
                    .Include(v => v.DatosTarjeta)
                    .Include(v => v.Envio)
                    .Include(v => v.Detalles.Where(d =>
                        !d.IsDeleted &&
                        d.Producto != null &&
                        !d.Producto.IsDeleted))
                        .ThenInclude(d => d.Producto)
                            .ThenInclude(p => p!.Categoria)
                    .Comerciales()
                    .AsQueryable();

                // Filtros que no son de fecha: se reutilizan para decidir qué devoluciones restan (mismas ventas).
                query = AplicarFiltrosVenta(query, filtro);

                // Aplicar filtros de fecha. "Hasta" es un día completo (inclusivo), no medianoche.
                // P-02 / C15: el período son DÍAS comerciales argentinos; FechaVenta (y FechaDevolucion) son instantes UTC.
                var queryPeriodo = query;
                DateTime? desdeUtcFiltro = filtro.FechaDesde.HasValue ? FechaComercial.InicioDiaUtc(filtro.FechaDesde.Value) : null;
                if (desdeUtcFiltro.HasValue)
                    queryPeriodo = queryPeriodo.Where(v => v.FechaVenta >= desdeUtcFiltro.Value);

                DateTime? hastaExclusivoFiltro = filtro.FechaHasta.HasValue
                    ? FechaComercial.InicioDiaUtc(filtro.FechaHasta.Value.Date.AddDays(1))
                    : null;
                if (hastaExclusivoFiltro.HasValue)
                    queryPeriodo = queryPeriodo.Where(v => v.FechaVenta < hastaExclusivoFiltro.Value);

                var ventas = await queryPeriodo.OrderByDescending(v => v.FechaVenta).ToListAsync();

                // Mapear a ViewModels
                var ventasItems = ventas.Select(v =>
                {
                    var detallesValidos = v.Detalles
                        .Where(d => !d.IsDeleted && d.Producto != null && !d.Producto.IsDeleted)
                        .ToList();

                    // Costo de productos + costo de servicios (entrega y armados): el real reemplaza al estándar.
                    var costo = detallesValidos.Sum(CalcularCostoTotalDetalle) + CostoServiciosVenta.Total(v);
                    var recargoDebitoAplicado = ResolverRecargoDebitoAplicado(v);
                    // H10/D5: ganancia y margen sobre neto sin IVA (docs/reportes-ganancia-devoluciones.md).
                    var ingresoNeto = VentasNetas.CalcularIngresoNeto(v, recargoDebitoAplicado, detallesValidos);
                    var (ingresoSinCosto, ganancia) = Rentabilidad(v, ingresoNeto, costo, detallesValidos);

                    return new VentaReporteItemViewModel
                    {
                        Id = v.Id,
                        NumeroVenta = v.Numero,
                        FechaVenta = FechaComercial.AComercial(v.FechaVenta),
                        // Cliente.NombreCompleto es un campo propio (nunca lo completa el alta estándar de
                        // Cliente/CreateAjax); usarlo acá dejaba el reporte con "Anónimo" para clientes reales.
                        // Se arma Apellido, Nombre directo (sin ToDisplayName(), que agrega "- DNI: ..." y
                        // duplicaba el documento en otras vistas — ver ficha del cliente en Venta/Index).
                        ClienteNombre = v.Cliente != null ? $"{v.Cliente.Apellido}, {v.Cliente.Nombre}" : v.NombreClienteLibre ?? "Anónimo",
                        VendedorNombre = !string.IsNullOrWhiteSpace(v.VendedorNombre)
                            ? v.VendedorNombre
                            : v.VendedorUser?.UserName ?? "Sin asignar",
                        TipoPago = v.TipoPago,
                        Subtotal = v.Subtotal,
                        Descuento = v.Descuento,
                        IVA = v.IVA,
                        RecargoDebitoAplicado = recargoDebitoAplicado,
                        Total = v.Total,
                        IngresoNeto = ingresoNeto,
                        Costo = costo,
                        Ganancia = ganancia,
                        MargenPorcentaje = CalcularMargenPorcentaje(ganancia, ingresoNeto - ingresoSinCosto),
                        SinCostoRegistrado = detallesValidos.Any(d => !TieneCostoRegistrado(d)),
                        IngresoNetoSinCosto = ingresoSinCosto,
                        CotizacionAplicada = v.CotizacionAplicada,
                        MonedaComercial = v.MonedaComercial,
                        TotalPactadoUsd = v.TotalPactadoUsd,
                        CotizacionPactada = v.CotizacionPactada,
                        CantidadProductos = detallesValidos.Sum(d => (int)d.Cantidad)
                    };
                }).ToList();

                // Calcular estadísticas
                var totalVentas = ventasItems.Sum(v => v.Total);
                var totalRecargoDebito = ventasItems.Sum(v => v.RecargoDebitoAplicado);
                var totalCosto = ventasItems.Sum(v => v.Costo);
                var totalIngresoNeto = ventasItems.Sum(v => v.IngresoNeto);
                var totalGananciaVentas = ventasItems.Sum(v => v.Ganancia);

                // H10/D3: devoluciones Aprobadas/Completadas por su FECHA DE EFECTO (C13: con V2 la aprobación = emisión de la NC; con V1 la fecha de alta) dentro del período (aunque la venta sea de otro
                // período), de las mismas ventas que pasan los filtros; sin alterar ningún registro histórico.
                var devoluciones = await VentasNetas.ObtenerDevolucionesAsync(
                    _context,
                    desdeUtcFiltro ?? DateTime.MinValue,
                    hastaExclusivoFiltro,
                    query.Select(v => v.Id));
                var totalDevoluciones = devoluciones.Sum(d => d.Bruto);
                var totalDevolucionesNeto = devoluciones.Sum(d => d.Neto);
                var totalCostoDevuelto = devoluciones.Sum(d => d.Costo);
                var totalIngresoSinCosto = ventasItems.Sum(v => v.IngresoNetoSinCosto);
                var totalDevolucionesSinCosto = devoluciones.Sum(d => d.NetoSinCosto);

                // Ganancia neta = ganancia de las ventas - (neto devuelto - costo devuelto). Margen sobre el ingreso neto de devoluciones.
                // D-09: lo vendido (y devuelto) sin costo registrado no entra en la ganancia ni en el margen.
                var totalGanancia = totalGananciaVentas
                    - (totalDevolucionesNeto - totalDevolucionesSinCosto - totalCostoDevuelto);
                var margenPromedio = CalcularMargenPorcentaje(
                    totalGanancia,
                    totalIngresoNeto - totalIngresoSinCosto - (totalDevolucionesNeto - totalDevolucionesSinCosto));

                // Ventas por tipo de pago
                var ventasPorTipoPago = ventasItems
                    .GroupBy(v => v.TipoPago)
                    .ToDictionary(
                        g => g.Key.ToString(),
                        g => g.Sum(v => v.Total)
                    );

                // Productos más vendidos
                var productosMasVendidos = ObtenerProductosMasVendidos(ventas, filtro);

                // Clientes top
                var clientesTop = ObtenerClientesTop(ventas, devoluciones);
                var productosMenosVendidos = ObtenerProductosMasVendidos(ventas, filtro, menosVendidos: true);
                var clientesFrecuentes = ObtenerClientesTop(ventas, devoluciones, porFrecuencia: true);
                var referenciaUsd = await CompletarReferenciaUsdAsync(ventasItems, devoluciones);

                return new ReporteVentasResultadoViewModel
                {
                    Ventas = ventasItems,
                    TotalVentas = totalVentas,
                    TotalDevoluciones = totalDevoluciones,
                    CantidadDevoluciones = devoluciones.Count,
                    TotalDevolucionesNeto = totalDevolucionesNeto,
                    TotalCostoDevuelto = totalCostoDevuelto,
                    TotalIngresoNeto = totalIngresoNeto,
                    TotalGananciaVentas = totalGananciaVentas,
                    TotalRecargoDebito = totalRecargoDebito,
                    TotalCosto = totalCosto,
                    TotalGanancia = totalGanancia,
                    MargenPromedio = margenPromedio,
                    CantidadVentas = ventasItems.Count,
                    CantidadVentasSinCosto = ventasItems.Count(v => v.SinCostoRegistrado),
                    TotalIngresoNetoSinCosto = totalIngresoSinCosto,
                    TotalDevolucionesNetoSinCosto = totalDevolucionesSinCosto,
                    CantidadProductosVendidos = ventasItems.Sum(v => v.CantidadProductos),
                    TicketPromedio = VentasNetas.CalcularTicketPromedio(
                        totalVentas, ventasItems.Count, devoluciones, ventasItems.Select(v => v.Id).ToHashSet()),
                    VentasPorTipoPago = ventasPorTipoPago,
                    ProductosMasVendidos = productosMasVendidos,
                    ClientesTop = clientesTop,
                    ProductosMenosVendidos = productosMenosVendidos,
                    ClientesFrecuentes = clientesFrecuentes,
                    ReferenciaUsd = referenciaUsd
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar reporte de ventas");
                throw;
            }
        }

        /// <summary>Filtros de venta del reporte que no son de fecha (cliente, tipo de pago, vendedor, producto, categoría, marca).</summary>
        private static IQueryable<Venta> AplicarFiltrosVenta(IQueryable<Venta> query, ReporteVentasFiltroViewModel filtro)
        {
            if (filtro.ClienteId.HasValue)
                query = query.Where(v => v.ClienteId == filtro.ClienteId.Value);

            if (filtro.TipoPago.HasValue)
                query = query.Where(v => v.TipoPago == filtro.TipoPago.Value);

            if (!string.IsNullOrWhiteSpace(filtro.VendedorId))
                query = query.Where(v => v.VendedorUserId == filtro.VendedorId);

            if (filtro.ProductoId.HasValue)
                query = query.Where(v => v.Detalles.Any(d =>
                    !d.IsDeleted &&
                    d.ProductoId == filtro.ProductoId.Value &&
                    d.Producto != null &&
                    !d.Producto.IsDeleted));

            if (filtro.CategoriaId.HasValue)
                query = query.Where(v => v.Detalles.Any(d =>
                    !d.IsDeleted &&
                    d.Producto != null &&
                    !d.Producto.IsDeleted &&
                    d.Producto.CategoriaId == filtro.CategoriaId.Value));

            if (filtro.MarcaId.HasValue)
                query = query.Where(v => v.Detalles.Any(d =>
                    !d.IsDeleted &&
                    d.Producto != null &&
                    !d.Producto.IsDeleted &&
                    d.Producto.MarcaId == filtro.MarcaId.Value));

            return query;
        }

        public async Task<ReporteIvaResultadoViewModel> GenerarReporteIvaAsync(ReporteIvaFiltroViewModel filtro)
        {
            try
            {
                var resultado = new ReporteIvaResultadoViewModel { Filtro = filtro };

                DateTime? desde = filtro.FechaDesde?.Date;
                DateTime? hastaExclusivo = filtro.FechaHasta?.Date.AddDays(1);
                // P-02 / C15: las ventas se filtran por día comercial argentino (FechaVenta es UTC); las compras conservan su fecha.
                DateTime? desdeVentasUtc = desde.HasValue ? FechaComercial.InicioDiaUtc(desde.Value) : null;
                DateTime? hastaVentasExclusivoUtc = hastaExclusivo.HasValue ? FechaComercial.InicioDiaUtc(hastaExclusivo.Value) : null;

                if (filtro.IncluyeVentas)
                {
                    // Fuente: snapshot histórico de VentaDetalle (alícuota, neto e IVA al momento de la operación) más lo que
                    // la factura también cobra y discrimina: armados y envío incluidos en el total (IVA a la alícuota de los
                    // servicios) y el ajuste del medio de pago (recargo o descuento, prorrateado por alícuota). Una venta
                    // genera un solo registro de IVA aunque se cobre en varios movimientos de Caja. Solo Facturada/Entregada
                    // tienen factura real detrás y discriminan IVA (mismo criterio que CajaConciliacionBuilder.DiscriminaIva);
                    // una Confirmada sin facturar es una venta informal que no declara IVA, y se excluye igual que
                    // borradores/cotizaciones y canceladas.
                    var ventasQuery = _context.Ventas
                        .AsNoTracking()
                        .Include(v => v.Detalles.Where(d => !d.IsDeleted))
                        .Include(v => v.Envio)
                        .Where(v =>
                            !v.IsDeleted &&
                            (v.Estado == EstadoVenta.Facturada ||
                             v.Estado == EstadoVenta.Entregada));

                    if (desdeVentasUtc.HasValue)
                        ventasQuery = ventasQuery.Where(v => v.FechaVenta >= desdeVentasUtc.Value);
                    if (hastaVentasExclusivoUtc.HasValue)
                        ventasQuery = ventasQuery.Where(v => v.FechaVenta < hastaVentasExclusivoUtc.Value);

                    // Agregación en memoria: SQLite (tests) no traduce Sum de decimal en el servidor.
                    var ventasIva = await ventasQuery.ToListAsync();

                    // Líneas legacy sin snapshot de desglose (neto e IVA en cero con importe
                    // facturado): se excluyen de los buckets y se informan aparte. Una línea
                    // exenta legítima (0%) tiene neto = total, por lo que no cae acá.
                    static bool SinDesglose(VentaDetalle d) =>
                        d.SubtotalFinalNeto == 0m && d.SubtotalFinalIVA == 0m && d.SubtotalFinal > 0m;

                    var ventaRows = new List<(int VentaId, decimal PorcentajeIVA, decimal Neto, decimal Iva, decimal Total)>();
                    var ventasSinDesglose = new List<(int VentaId, decimal Total)>();
                    var ventasVersionInvalida = new List<(int VentaId, decimal Total)>();
                    foreach (var venta in ventasIva)
                    {
                        // P-02 / P5: la venta se relee con el criterio fiscal con el que nació, no con el vigente.
                        // Versión no registrada (dato inválido): la venta NO se recalcula con otra regla ni rompe el reporte;
                        // se excluye de los totales y se informa aparte (sin exponer detalles internos al usuario).
                        ICriterioFiscal criterio;
                        try
                        {
                            criterio = CriterioFiscalRegistry.Resolver(venta);
                        }
                        catch (CriterioFiscalDesconocidoException ex)
                        {
                            _logger.LogError(ex, "Reporte de IVA: la venta {VentaId} tiene una versión de criterio fiscal no registrada ({Version}); se excluye de los totales.", venta.Id, ex.Version);
                            ventasVersionInvalida.Add((venta.Id, venta.Total));
                            continue;
                        }
                        var detalles = venta.Detalles.Where(d => !d.IsDeleted).ToList();
                        var lineasSinDesglose = detalles.Where(SinDesglose).ToList();
                        foreach (var d in lineasSinDesglose.Where(d => !filtro.Alicuota.HasValue || d.PorcentajeIVA == filtro.Alicuota.Value))
                            ventasSinDesglose.Add((venta.Id, d.SubtotalFinal));
                        if (lineasSinDesglose.Count > 0)
                        {
                            // Venta con líneas legacy: las líneas con desglose se informan tal cual, sin ajuste de venta.
                            foreach (var d in detalles.Where(d => !SinDesglose(d) && (!filtro.Alicuota.HasValue || d.PorcentajeIVA == filtro.Alicuota.Value)))
                                ventaRows.Add((venta.Id, d.PorcentajeIVA, d.SubtotalFinalNeto, d.SubtotalFinalIVA, d.SubtotalFinal));
                            continue;
                        }

                        var items = detalles
                            .Select(d => (d.PorcentajeIVA, Bruto: d.SubtotalFinal, Neto: d.SubtotalFinalNeto, Iva: d.SubtotalFinalIVA))
                            .ToList();
                        var envioIncluido = venta.Envio is { IncluidoEnTotal: true, IsDeleted: false }
                            ? VentaMontos.NormalizarImporteEnvio(venta.Envio.CostoEnvio)
                            : 0m;
                        var servicios = detalles.Sum(d => d.ArmadoSubtotal) + envioIncluido;
                        if (servicios > 0m)
                        {
                            var (neto, iva) = criterio.SepararServicios(servicios);
                            items.Add((criterio.AlicuotaServicios, servicios, neto, iva));
                        }

                        if (items.Count == 0)
                            continue;

                        foreach (var parte in criterio.ResumenPorAlicuota(
                                   venta.Total, items,
                                   new RecargoMedioPagoIva.AjusteMedioContexto(
                                       venta.AjusteMedioPagoMonto,
                                       criterio.DescuentoDeMedioSoloSobreProductos ? servicios : 0m,
                                       criterio.AlicuotaServicios)))
                        {
                            if (filtro.Alicuota.HasValue && parte.Porcentaje != filtro.Alicuota.Value)
                                continue;
                            ventaRows.Add((venta.Id, parte.Porcentaje, parte.Neto, parte.Iva, parte.Bruto));
                        }
                    }

                    resultado.VentasVersionFiscalInvalida = ventasVersionInvalida.Count;
                    resultado.VentasVersionFiscalInvalidaTotal = ventasVersionInvalida.Sum(d => d.Total);
                    resultado.VentasSinDesglose = ventasSinDesglose.Select(d => d.VentaId).Distinct().Count();
                    resultado.VentasSinDesgloseTotal = ventasSinDesglose.Sum(d => d.Total);

                    resultado.VentasPorAlicuota = ventaRows
                        .GroupBy(d => d.PorcentajeIVA)
                        .Select(g => new ReporteIvaAlicuotaItemViewModel
                        {
                            Porcentaje = g.Key,
                            Operaciones = g.Select(d => d.VentaId).Distinct().Count(),
                            Neto = g.Sum(d => d.Neto),
                            Iva = g.Sum(d => d.Iva),
                            Total = g.Sum(d => d.Total)
                        })
                        .OrderByDescending(x => x.Total)
                        .ToList();

                    resultado.VentasNeto = resultado.VentasPorAlicuota.Sum(x => x.Neto);
                    resultado.VentasIva = resultado.VentasPorAlicuota.Sum(x => x.Iva);
                    resultado.VentasTotal = resultado.VentasPorAlicuota.Sum(x => x.Total);
                    resultado.VentasCantidad = ventaRows.Select(r => r.VentaId).Distinct().Count();

                    await AgregarNotasCreditoFiscalesAsync(resultado, filtro, desde, hastaExclusivo);
                }

                if (filtro.IncluyeCompras)
                {
                    // Fuente: snapshot por línea de OrdenCompraDetalle (alícuota e IVA incluido al
                    // momento de la operación). Órdenes legacy sin desglose por línea se agrupan a
                    // la alícuota general de cabecera (21%, la única aplicada en ese momento).
                    var comprasQuery = _context.OrdenesCompra
                        .AsNoTracking()
                        .Where(o =>
                            !o.IsDeleted &&
                            (o.Estado == EstadoOrdenCompra.Confirmada ||
                             o.Estado == EstadoOrdenCompra.EnTransito ||
                             o.Estado == EstadoOrdenCompra.Recibida));

                    if (desde.HasValue)
                        comprasQuery = comprasQuery.Where(o => o.FechaEmision >= desde.Value);
                    if (hastaExclusivo.HasValue)
                        comprasQuery = comprasQuery.Where(o => o.FechaEmision < hastaExclusivo.Value);

                    // Agregación en memoria: SQLite (tests) no traduce Sum de decimal en el servidor.
                    var compraRows = await comprasQuery
                        .Select(o => new
                        {
                            o.Id,
                            o.Iva,
                            o.Total,
                            Detalles = o.Detalles
                                .Where(d => !d.IsDeleted)
                                .Select(d => new { d.Subtotal, d.PorcentajeIVA, d.IvaImporte })
                                .ToList()
                        })
                        .ToListAsync();

                    var buckets = new List<(decimal Porcentaje, int OrdenId, decimal Neto, decimal Iva, decimal Total)>();

                    foreach (var orden in compraRows)
                    {
                        var tieneDesglosePorLinea = orden.Detalles.Any(d => d.PorcentajeIVA > 0m || d.IvaImporte > 0m);

                        if (tieneDesglosePorLinea)
                        {
                            var subtotalLineas = orden.Detalles.Sum(d => d.Subtotal);
                            var factorDescuento = subtotalLineas > 0 ? orden.Total / subtotalLineas : 0m;

                            foreach (var grupo in orden.Detalles.GroupBy(d => d.PorcentajeIVA))
                            {
                                var total = Math.Round(grupo.Sum(d => d.Subtotal) * factorDescuento, 2, MidpointRounding.AwayFromZero);
                                var iva = grupo.Sum(d => d.IvaImporte);
                                buckets.Add((grupo.Key, orden.Id, total - iva, iva, total));
                            }
                        }
                        else if (orden.Iva > 0m)
                        {
                            // Legacy: IVA de cabecera registrado a la alícuota general (21%)
                            // al momento de la operación. No se reconstruye por producto.
                            resultado.ComprasSinDesglosePorLinea++;
                            buckets.Add((21m, orden.Id, orden.Total - orden.Iva, orden.Iva, orden.Total));
                        }
                        else
                        {
                            // Sin IVA registrado: exenta o legacy en cero.
                            buckets.Add((0m, orden.Id, orden.Total, 0m, orden.Total));
                        }
                    }

                    if (filtro.Alicuota.HasValue)
                        buckets = buckets.Where(b => b.Porcentaje == filtro.Alicuota.Value).ToList();

                    resultado.ComprasPorAlicuota = buckets
                        .GroupBy(b => b.Porcentaje)
                        .Select(g => new ReporteIvaAlicuotaItemViewModel
                        {
                            Porcentaje = g.Key,
                            Operaciones = g.Select(b => b.OrdenId).Distinct().Count(),
                            Neto = g.Sum(b => b.Neto),
                            Iva = g.Sum(b => b.Iva),
                            Total = g.Sum(b => b.Total)
                        })
                        .OrderByDescending(x => x.Total)
                        .ToList();

                    resultado.ComprasNeto = resultado.ComprasPorAlicuota.Sum(x => x.Neto);
                    resultado.ComprasIva = resultado.ComprasPorAlicuota.Sum(x => x.Iva);
                    resultado.ComprasTotal = resultado.ComprasPorAlicuota.Sum(x => x.Total);
                    resultado.ComprasCantidad = buckets.Select(b => b.OrdenId).Distinct().Count();
                }

                return resultado;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar reporte de IVA");
                throw;
            }
        }

        /// <summary>
        /// Neteo INFORMATIVO del IVA de las notas de crédito fiscales EXTERNAS vinculadas (criterio interno del propietario, 2026-11-25; no es
        /// una certificación fiscal del contador). Reglas: (1) se imputa al período de la FECHA DE LA NC FISCAL (<c>FiscalExternaFecha</c>),
        /// nunca al de la venta ni a la fecha de la devolución; (2) sin NC fiscal externa válida vinculada no se resta nada; (3) no modifica
        /// importes ni período de la venta original (el IVA de ventas del reporte queda intacto: la NC se informa aparte y se resta en la
        /// diferencia); (4) cada NC cuenta una sola vez (hay una por devolución y el comprobante fiscal es único); (5) el IVA sale del importe
        /// de la NC FISCAL repartido entre las alícuotas históricas de lo efectivamente devuelto (alícuotas mixtas, devoluciones parciales).
        /// Válida = vínculo completo, importe &gt; 0 y no superior a la NC interna, NC no cancelada, devolución aprobada/completada y venta
        /// facturada/entregada (la única que declara IVA en este reporte).
        /// </summary>
        private async Task AgregarNotasCreditoFiscalesAsync(
            ReporteIvaResultadoViewModel resultado, ReporteIvaFiltroViewModel filtro, DateTime? desde, DateTime? hastaExclusivo)
        {
            const decimal tolerancia = 0.01m;

            var query = _context.NotasCredito
                .AsNoTracking()
                .Where(n => !n.IsDeleted &&
                            n.Estado != EstadoNotaCredito.Cancelada &&
                            n.FiscalExternaPuntoVenta != null && n.FiscalExternaTipo != null && n.FiscalExternaNumero != null &&
                            n.FiscalExternaFecha != null && n.FiscalExternaImporte != null &&
                            !n.Devolucion.IsDeleted &&
                            VentasNetas.EstadosDevolucionQueRestan.Contains(n.Devolucion.Estado) &&
                            !n.Devolucion.Venta.IsDeleted &&
                            (n.Devolucion.Venta.Estado == EstadoVenta.Facturada || n.Devolucion.Venta.Estado == EstadoVenta.Entregada));

            // La fecha fiscal es un día comercial sin hora (se guarda como .Date): se compara por día, sin conversión UTC.
            if (desde.HasValue)
                query = query.Where(n => n.FiscalExternaFecha!.Value >= desde.Value);
            if (hastaExclusivo.HasValue)
                query = query.Where(n => n.FiscalExternaFecha!.Value < hastaExclusivo.Value);

            // Las comparaciones de importes se hacen en memoria (SQLite de las pruebas no traduce decimal).
            var ncs = (await query
                    .Select(n => new
                    {
                        n.Id,
                        n.DevolucionId,
                        VentaId = n.Devolucion.VentaId,
                        n.Devolucion.Venta.CriterioFiscalVersion,
                        n.Devolucion.Venta.AlicuotaServiciosSnapshot,
                        Importe = n.FiscalExternaImporte!.Value,
                        n.MontoTotal
                    })
                    .ToListAsync())
                .Where(n => n.Importe > 0m && n.Importe <= n.MontoTotal + tolerancia)
                .GroupBy(n => n.Id).Select(g => g.First())   // una NC cuenta una sola vez
                .ToList();
            if (ncs.Count == 0)
                return;

            var ventaIds = ncs.Select(n => n.VentaId).Distinct().ToList();
            var devolucionIds = ncs.Select(n => n.DevolucionId).Distinct().ToList();
            var lineas = await _context.VentaDetalles.AsNoTracking()
                .Where(d => !d.IsDeleted && ventaIds.Contains(d.VentaId))
                .Select(d => new { d.VentaId, d.ProductoId, d.PorcentajeIVA, d.SubtotalFinal, d.SubtotalFinalNeto, d.SubtotalFinalIVA })
                .ToListAsync();
            var devueltos = await _context.DevolucionDetalles.AsNoTracking()
                .Where(d => !d.IsDeleted && devolucionIds.Contains(d.DevolucionId))
                .Select(d => new { d.DevolucionId, d.ProductoId, d.Subtotal })
                .ToListAsync();

            var filas = new List<(int NcId, IvaNotaCreditoFiscal.Parte Parte)>();
            foreach (var nc in ncs)
            {
                // Misma exclusión que las ventas del reporte: con una versión de criterio fiscal no registrada el débito de la venta
                // quedó fuera de los totales, así que su NC tampoco se resta (se informa aparte).
                try
                {
                    CriterioFiscalRegistry.Resolver(nc.CriterioFiscalVersion, nc.AlicuotaServiciosSnapshot);
                }
                catch (CriterioFiscalDesconocidoException ex)
                {
                    _logger.LogError(ex, "Reporte de IVA: la NC fiscal {NcId} pertenece a una venta con criterio fiscal no registrado ({Version}); no se netea.", nc.Id, ex.Version);
                    resultado.NotasCreditoSinDesglose++;
                    resultado.NotasCreditoSinDesgloseTotal += nc.Importe;
                    continue;
                }

                var lineasVenta = lineas.Where(l => l.VentaId == nc.VentaId).ToList();
                // Líneas legacy sin desglose: no están en los totales de ventas (el reporte sí incluye las demás líneas de esa venta), así
                // que solo se omite la NC cuando lo devuelto toca una de ellas; una devolución de líneas con desglose se netea normalmente.
                static bool LineaSinDesglose(decimal neto, decimal iva, decimal bruto) => neto == 0m && iva == 0m && bruto > 0m;
                var omitida = false;

                // Peso por alícuota = bruto devuelto de cada producto repartido entre las líneas de ese producto (alícuota histórica de la línea).
                var pesos = new List<(decimal Porcentaje, decimal Peso)>();
                foreach (var dev in devueltos.Where(d => d.DevolucionId == nc.DevolucionId))
                {
                    var delProducto = lineasVenta.Where(l => l.ProductoId == dev.ProductoId).ToList();
                    if (delProducto.Any(l => LineaSinDesglose(l.SubtotalFinalNeto, l.SubtotalFinalIVA, l.SubtotalFinal)))
                    {
                        omitida = true;
                        break;
                    }
                    var base_ = delProducto.Sum(l => l.SubtotalFinal);
                    if (base_ <= 0m) continue;
                    pesos.AddRange(delProducto.Select(l => (l.PorcentajeIVA, dev.Subtotal * l.SubtotalFinal / base_)));
                }
                // Devolución sin detalle utilizable: se reparte como la venta (proporción de sus líneas), nunca con la alícuota actual del producto.
                if (!omitida && pesos.Sum(p => p.Peso) <= 0m)
                {
                    if (lineasVenta.Any(l => LineaSinDesglose(l.SubtotalFinalNeto, l.SubtotalFinalIVA, l.SubtotalFinal)))
                        omitida = true;
                    else
                        pesos = lineasVenta.Select(l => (l.PorcentajeIVA, l.SubtotalFinal)).ToList();
                }

                if (omitida)
                {
                    resultado.NotasCreditoSinDesglose++;
                    resultado.NotasCreditoSinDesgloseTotal += nc.Importe;
                    continue;
                }

                var partes = IvaNotaCreditoFiscal.Repartir(nc.Importe, pesos);
                if (partes.Count == 0)
                {
                    resultado.NotasCreditoSinDesglose++;
                    resultado.NotasCreditoSinDesgloseTotal += nc.Importe;
                    continue;
                }
                foreach (var parte in partes)
                {
                    if (filtro.Alicuota.HasValue && parte.Porcentaje != filtro.Alicuota.Value)
                        continue;
                    filas.Add((nc.Id, parte));
                }
            }

            resultado.NotasCreditoPorAlicuota = filas
                .GroupBy(f => f.Parte.Porcentaje)
                .Select(g => new ReporteIvaAlicuotaItemViewModel
                {
                    Porcentaje = g.Key,
                    Operaciones = g.Select(f => f.NcId).Distinct().Count(),
                    Neto = g.Sum(f => f.Parte.Neto),
                    Iva = g.Sum(f => f.Parte.Iva),
                    Total = g.Sum(f => f.Parte.Total)
                })
                .OrderByDescending(x => x.Total)
                .ToList();
            resultado.NotasCreditoNeto = resultado.NotasCreditoPorAlicuota.Sum(x => x.Neto);
            resultado.NotasCreditoIva = resultado.NotasCreditoPorAlicuota.Sum(x => x.Iva);
            resultado.NotasCreditoTotal = resultado.NotasCreditoPorAlicuota.Sum(x => x.Total);
            resultado.NotasCreditoCantidad = filas.Select(f => f.NcId).Distinct().Count();
        }

        public async Task<ReporteMargenesViewModel> GenerarReporteMargenesAsync(int? categoriaId = null, int? marcaId = null)
        {
            try
            {
                var configRentabilidad = _configuracionRentabilidadService != null
                    ? await _configuracionRentabilidadService.GetConfiguracionAsync()
                    : new ConfiguracionRentabilidad();

                var query = _context.Productos
                    .Include(p => p.Categoria)
                        .ThenInclude(c => c!.AlicuotaIVA)
                    .Include(p => p.AlicuotaIVA)
                    .Include(p => p.Marca)
                    .AsNoTracking()
                    .Where(p => !p.IsDeleted)
                    .AsQueryable();

                if (categoriaId.HasValue)
                    query = query.Where(p => p.CategoriaId == categoriaId.Value);

                if (marcaId.HasValue)
                    query = query.Where(p => p.MarcaId == marcaId.Value);

                var productos = await query.ToListAsync();

                // Obtener ventas de los últimos 30 días para cada producto
                var hace30Dias = DateTime.UtcNow.AddDays(-30);
                var ventasRecientes = await _context.VentaDetalles
                    .AsNoTracking()
                    .Include(vd => vd.Venta)
                    .Where(vd => !vd.IsDeleted &&
                                 vd.Venta != null &&
                                 !vd.Venta.IsDeleted &&
                                 EstadosVentaComerciales.Contains(vd.Venta.Estado) &&
                                 vd.Venta.FechaVenta >= hace30Dias)
                    .GroupBy(vd => vd.ProductoId)
                    .Select(g => new
                    {
                        ProductoId = g.Key,
                        CantidadVendida = g.Sum(vd => vd.Cantidad)
                    })
                    .ToListAsync();

                // H10/D3: las unidades devueltas (Aprobadas/Completadas, con V2 por fecha de aprobación = emisión de la NC; C13) se restan de lo vendido.
                var devueltasRecientes = await _context.DevolucionDetalles
                    .AsNoTracking()
                    .Where(dd => !dd.IsDeleted &&
                                 !dd.Devolucion.IsDeleted &&
                                 VentasNetas.EstadosDevolucionQueRestan.Contains(dd.Devolucion.Estado) &&
                                 (dd.Devolucion.Venta.CriterioFiscalVersion >= CriterioFiscalRegistry.VersionDosRedondeoComercial && dd.Devolucion.FechaAprobacion != null ? dd.Devolucion.FechaAprobacion.Value : dd.Devolucion.FechaDevolucion) >= hace30Dias &&
                                 !dd.Devolucion.Venta.IsDeleted &&
                                 EstadosVentaComerciales.Contains(dd.Devolucion.Venta.Estado))
                    .GroupBy(dd => dd.ProductoId)
                    .Select(g => new { ProductoId = g.Key, CantidadDevuelta = g.Sum(dd => dd.Cantidad) })
                    .ToDictionaryAsync(x => x.ProductoId, x => x.CantidadDevuelta);

                var ventasPorProducto = ventasRecientes.ToDictionary(
                    v => v.ProductoId,
                    v => Math.Max(0, (int)v.CantidadVendida - devueltasRecientes.GetValueOrDefault(v.ProductoId, 0)));

                var productosMargen = productos.Select(p =>
                {
                    // H10/D5: PrecioVenta incluye IVA; ganancia y margen se calculan sobre el precio neto (sin IVA).
                    var precioVentaNeto = VentasNetas.SinIva(p.PrecioVenta, ProductoIvaResolver.ResolverPorcentajeIVAProducto(p));
                    // D-15: un costo en cero es desconocido; no convierte el precio entero en ganancia.
                    var ganancia = p.PrecioCompra > 0m ? precioVentaNeto - p.PrecioCompra : 0m;
                    var margenPorcentaje = CalcularMargenPorcentaje(ganancia, precioVentaNeto);

                    var ventasUltimos30Dias = ventasPorProducto.GetValueOrDefault(p.Id, 0);
                    var rotacionMensual = p.StockActual > 0
                        ? (ventasUltimos30Dias / p.StockActual) * 100
                        : 0;

                    return new ProductoMargenViewModel
                    {
                        Id = p.Id,
                        Codigo = p.Codigo,
                        Nombre = p.Nombre,
                        CategoriaNombre = p.Categoria?.Nombre ?? "",
                        MarcaNombre = p.Marca?.Nombre,
                        PrecioCompra = p.PrecioCompra,
                        PrecioVenta = p.PrecioVenta,
                        PrecioCompraUsd = p.PrecioCompra > 0m ? p.PrecioCompraUsd : null,
                        PrecioVentaUsd = p.PrecioVentaUsd,
                        PrecioVentaNeto = precioVentaNeto,
                        Ganancia = ganancia,
                        MargenPorcentaje = margenPorcentaje,
                        StockActual = p.StockActual,
                        GananciaPotencial = ganancia * p.StockActual,
                        VentasUltimos30Dias = ventasUltimos30Dias,
                        RotacionMensual = rotacionMensual,
                        MargenBajoMax = configRentabilidad.MargenBajoMax,
                        MargenAltoMin = configRentabilidad.MargenAltoMin
                    };
                }).ToList();

                var conCosto = productosMargen.Where(p => p.CostoRegistrado).ToList();
                var cotizacionActual = (await Moneda.ReferenciaMonetaria.LeerAsync(_context)).Compra;

                return new ReporteMargenesViewModel
                {
                    Productos = productosMargen.OrderByDescending(p => p.GananciaPotencial).ToList(),
                    ProductosSinCosto = productosMargen.Count - conCosto.Count,
                    CotizacionActual = cotizacionActual,
                    MargenPromedioGeneral = conCosto.Any()
                        ? conCosto.Average(p => p.MargenPorcentaje)
                        : 0,
                    GananciaTotalPotencial = productosMargen.Sum(p => p.GananciaPotencial),
                    ProductosConMargenBajo = conCosto.Count(p => p.MargenPorcentaje < configRentabilidad.MargenBajoMax),
                    ProductosConMargenAlto = conCosto.Count(p => p.MargenPorcentaje >= configRentabilidad.MargenAltoMin),
                    MargenBajoMax = configRentabilidad.MargenBajoMax,
                    MargenAltoMin = configRentabilidad.MargenAltoMin
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar reporte de márgenes");
                throw;
            }
        }

        public async Task<ReporteMorosidadViewModel> GenerarReporteMorosidadAsync()
        {
            try
            {
                // PUN-ML7: fecha comercial única (antes DateTime.UtcNow.Date — adelantaba
                // vencimiento hasta 3hs por el cruce de día UTC/Argentina, ver IRelojComercial).
                var hoy = _reloj.InicioDiaComercial;

                // Cuotas con saldo de capital/interés pendiente. El job ActualizarEstadoCuotasAsync pasa
                // Pendiente→Vencida y los pagos parciales quedan en Parcial: filtrar solo por Pendiente
                // hacía desaparecer del reporte justo las cuotas más atrasadas. La deuda es el saldo
                // (MontoTotal - MontoPagado), no el valor original de la cuota; el punitorio es un
                // concepto aparte y no se suma acá.
                // Fase 4 (C-14): también las cuotas de créditos en dólares, con su saldo en dólares (el de pesos nunca se toca para ellas).
                var cuotasConSaldo = await _context.Cuotas
                    .ConCreditosEnDolares()
                    .AsNoTracking()
                    .Include(c => c.Credito)
                        .ThenInclude(cr => cr.Cliente)
                    .Where(c => !c.IsDeleted
                             && !c.Credito.IsDeleted
                             && (c.Estado == EstadoCuota.Pendiente
                                 || c.Estado == EstadoCuota.Vencida
                                 || c.Estado == EstadoCuota.Parcial)
                             && ((c.Credito.Modalidad == ModalidadCredito.PesosFijos && c.MontoPagado < c.MontoTotal)
                                 || (c.Credito.Modalidad == ModalidadCredito.Dolares && c.MontoPagadoUsd < c.MontoTotalUsd)))
                    .ToListAsync();

                decimal? cotizacionDelDia = null;
                TheBuryProject.Services.Moneda.CotizacionDeuda? cotizacionUsada = null;
                if (_cotizaciones != null && cuotasConSaldo.Any(c => c.Credito.Modalidad == ModalidadCredito.Dolares))
                {
                    cotizacionUsada = await _cotizaciones.ObtenerAsync();
                    cotizacionDelDia = cotizacionUsada?.Compra;
                }

                decimal CalcularSaldoCuota(Cuota c) => CalcularSaldoCuotaEnPesos(c, cotizacionDelDia);
                decimal SaldoUsd(Cuota c) => c.Credito.Modalidad == ModalidadCredito.Dolares
                    ? Math.Max(0m, (c.MontoTotalUsd ?? 0m) - (c.MontoPagadoUsd ?? 0m))
                    : 0m;

                var cuotasVencidas = cuotasConSaldo
                    .Where(c => c.FechaVencimiento < hoy)
                    .ToList();

                // H-22: misma definicion que la bandeja de cobranza (MoraClasificacion): en gracia vs en mora.
                // Igual que MoraService.GetConfiguracionAsync: sin configuracion guardada rige la gracia por defecto.
                var configMora = await _context.ConfiguracionesMora.AsNoTracking().FirstOrDefaultAsync();
                var diasGraciaMora = configMora == null ? MoraClasificacion.DiasGraciaPorDefecto : configMora.DiasGracia;

                var deudaVigenteDict = cuotasConSaldo
                    .Where(c => c.FechaVencimiento >= hoy)
                    .GroupBy(c => c.Credito.ClienteId)
                    .ToDictionary(g => g.Key, g => g.Sum(CalcularSaldoCuota));

                // Agrupar por cliente
                var clientesMorosos = cuotasVencidas
                    .GroupBy(c => c.Credito.ClienteId)
                    .Select(g =>
                    {
                        var cuotaMasAntigua = g.OrderBy(c => c.FechaVencimiento).First();
                        var cliente = cuotaMasAntigua.Credito.Cliente;
                        var diasMaxAtraso = (hoy - cuotaMasAntigua.FechaVencimiento).Days;
                        var (enGracia, enMora) = MoraClasificacion.Separar(
                            g.Select(c => (c.FechaVencimiento, CalcularSaldoCuota(c))), hoy, diasGraciaMora);

                        return new ClienteMorosoViewModel
                        {
                            ClienteId = g.Key,
                            // Apellido, Nombre sin "- DNI:": el documento ya tiene su propia columna.
                            ClienteNombre = $"{cliente.Apellido}, {cliente.Nombre}",
                            ClienteDocumento = cliente.NumeroDocumento,
                            ClienteTelefono = TelefonoCliente.Completo(cliente.CodigoArea, cliente.Telefono),
                            CantidadCreditosVencidos = g.Select(c => c.CreditoId).Distinct().Count(),
                            TotalDeudaVencida = g.Sum(CalcularSaldoCuota),
                            TotalDeudaVencidaUsd = g.Sum(SaldoUsd),
                            DeudaEnGracia = enGracia,
                            DeudaEnMora = enMora,
                            TotalDeudaVigente = deudaVigenteDict.GetValueOrDefault(g.Key, 0m),
                            FechaPrimerVencimiento = cuotaMasAntigua.FechaVencimiento,
                            DiasMaximoAtraso = diasMaxAtraso,
                            MontoCuotaVencidaMasAntigua = CalcularSaldoCuota(cuotaMasAntigua),
                            CreditoIdMasAntiguo = cuotaMasAntigua.CreditoId
                        };
                    })
                    .OrderByDescending(c => c.DiasMaximoAtraso)
                    .ThenByDescending(c => c.TotalDeudaVencida)
                    .ToList();

                // Antigüedad por cuota (no por cliente): una cuota de 10 días no pasa a ">90" porque
                // el mismo cliente tenga otra de 100.
                decimal DeudaDesde(int dias) => cuotasVencidas
                    .Where(c => (hoy - c.FechaVencimiento).Days >= dias)
                    .Sum(CalcularSaldoCuota);

                var totalDeudaVencida = clientesMorosos.Sum(c => c.TotalDeudaVencida);
                var totalDeudaVigente = clientesMorosos.Sum(c => c.TotalDeudaVigente);

                return new ReporteMorosidadViewModel
                {
                    ClientesMorosos = clientesMorosos,
                    TotalDeudaVencida = totalDeudaVencida,
                    TotalDeudaVencidaUsd = clientesMorosos.Sum(c => c.TotalDeudaVencidaUsd),
                    EtiquetaCotizacionEquivalente = clientesMorosos.Any(c => c.TotalDeudaVencidaUsd > 0m)
                        ? TheBuryProject.Services.Moneda.ReferenciaCotizacion.EtiquetaDeTotal(cotizacionUsada) : null,
                    TotalDeudaEnGracia = clientesMorosos.Sum(c => c.DeudaEnGracia),
                    TotalDeudaEnMora = clientesMorosos.Sum(c => c.DeudaEnMora),
                    DiasGracia = diasGraciaMora ?? 0,
                    CantidadClientesEnMora = clientesMorosos.Count(c => c.DeudaEnMora > 0m),
                    TotalDeudaVigente = totalDeudaVigente,
                    CantidadClientesMorosos = clientesMorosos.Count,
                    CantidadCreditosVencidos = clientesMorosos.Sum(c => c.CantidadCreditosVencidos),
                    PromedioDeudaPorCliente = clientesMorosos.Any()
                        ? totalDeudaVencida / clientesMorosos.Count
                        : 0,
                    DeudaMayor30Dias = DeudaDesde(TramoMora30Dias),
                    DeudaMayor60Dias = DeudaDesde(TramoMora60Dias),
                    DeudaMayor90Dias = DeudaDesde(TramoMora90Dias)
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar reporte de morosidad");
                throw;
            }
        }

        #endregion

        #region Consultas y agregaciones

        public async Task<List<VentasAgrupadasViewModel>> ObtenerVentasAgrupadasAsync(
            DateTime fechaDesde,
            DateTime fechaHasta,
            string agruparPor)
        {
            try
            {
                // "Hasta" es un día completo (inclusivo).
                // P-02 / C15: período y agrupación por día/mes COMERCIAL argentino (FechaVenta es un instante UTC).
                var desdeUtc = FechaComercial.InicioDiaUtc(fechaDesde);
                var hastaExclusivo = FechaComercial.InicioDiaUtc(fechaHasta.Date.AddDays(1));

                // H-25: mismo universo de ventas que el Reporte de ventas y el Dashboard (VentasNetas.Comerciales).
                var ventas = await _context.Ventas
                    .AsNoTracking()
                    .Include(v => v.Envio)
                    .Include(v => v.Detalles.Where(d =>
                        !d.IsDeleted &&
                        d.Producto != null &&
                        !d.Producto.IsDeleted))
                        .ThenInclude(d => d.Producto)
                            .ThenInclude(p => p.Categoria)
                    .Comerciales()
                    .Where(v =>
                        v.FechaVenta >= desdeUtc &&
                        v.FechaVenta < hastaExclusivo)
                    .Include(v => v.DatosTarjeta)
                    .ToListAsync();

                return agruparPor?.ToLower() switch
                {
                    "dia" => ventas
                        .GroupBy(v => FechaComercial.DiaComercial(v.FechaVenta))
                        .OrderBy(g => g.Key)
                        .Select(g => new VentasAgrupadasViewModel
                        {
                            Etiqueta = g.Key.ToString("dd/MM/yyyy"),
                            Monto = g.Sum(v => v.Total),
                            Cantidad = g.Count(),
                            Ganancia = g.Sum(GananciaNetaDeVenta)
                        })
                        .ToList(),

                    "mes" => ventas
                        .GroupBy(v => new { FechaComercial.AComercial(v.FechaVenta).Year, FechaComercial.AComercial(v.FechaVenta).Month })
                        .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                        .Select(g => new VentasAgrupadasViewModel
                        {
                            Etiqueta = $"{g.Key.Month:D2}/{g.Key.Year}",
                            Monto = g.Sum(v => v.Total),
                            Cantidad = g.Count(),
                            Ganancia = g.Sum(GananciaNetaDeVenta)
                        })
                        .ToList(),

                    "categoria" => ventas
                        .SelectMany(v => v.Detalles)
                        .Where(d => !d.IsDeleted && d.Producto != null && !d.Producto.IsDeleted)
                        .GroupBy(d => d.Producto.Categoria.Nombre)
                        .Select(g => new VentasAgrupadasViewModel
                        {
                            Etiqueta = g.Key,
                            Monto = g.Sum(d => d.SubtotalFinal > 0m ? d.SubtotalFinal : d.Subtotal),
                            Cantidad = (int)g.Sum(d => d.Cantidad),
                            Ganancia = g.Where(TieneCostoRegistrado)
                                .Sum(d => VentasNetas.NetoDeLinea(d) - CalcularCostoTotalDetalle(d))
                        })
                        .OrderByDescending(v => v.Monto)
                        .ToList(),

                    _ => new List<VentasAgrupadasViewModel>()
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener ventas agrupadas");
                throw;
            }
        }

        /// <summary>Saldo de la cuota en pesos: para pesos fijos es exactamente <c>MontoTotal − MontoPagado</c> (como siempre); para dólares, su equivalente a la cotización del día.</summary>
        internal static decimal CalcularSaldoCuotaEnPesos(Cuota cuota, decimal? cotizacionDelDia) =>
            Math.Max(0m, TheBuryProject.Services.Moneda.ValuacionDeuda.SaldoCuotaEnPesos(
                cuota.Credito?.Modalidad ?? ModalidadCredito.PesosFijos, cuota.MontoTotal, cuota.MontoPagado,
                cuota.MontoTotalUsd, cuota.MontoPagadoUsd, cotizacionDelDia, cuota.Credito?.TipoCambioOrigen));

        internal static decimal CalcularMargenPorcentaje(decimal ganancia, decimal @base) =>
            @base > 0 ? (ganancia / @base) * 100 : 0;

        /// <summary>Ganancia de una venta sobre neto sin IVA (H10/D5): ingreso neto sin recargo de débito - costo.</summary>
        internal static decimal GananciaNetaDeVenta(Venta venta)
        {
            var detalles = venta.Detalles
                .Where(d => !d.IsDeleted && d.Producto != null && !d.Producto.IsDeleted)
                .ToList();
            var ingresoNeto = VentasNetas.CalcularIngresoNeto(venta, ResolverRecargoDebitoAplicado(venta), detalles);
            var costo = detalles.Sum(CalcularCostoTotalDetalle) + CostoServiciosVenta.Total(venta);
            return Rentabilidad(venta, ingresoNeto, costo, detalles).Ganancia;
        }

        internal static bool TieneCostoRegistrado(VentaDetalle detalle) =>
            VentasNetas.TieneCostoRegistrado(detalle.CostoTotalAlMomento, detalle.CostoUnitarioAlMomento);

        /// <summary>
        /// Ganancia de una venta según D-09: el ingreso de las líneas sin costo registrado no es ganancia. Si ninguna
        /// línea tiene costo, la venta entera queda fuera (no hay con qué calcularla).
        /// </summary>
        private static (decimal IngresoSinCosto, decimal Ganancia) Rentabilidad(
            Venta venta, decimal ingresoNeto, decimal costo, IReadOnlyCollection<VentaDetalle> detalles)
        {
            var sinCosto = detalles.Where(d => !TieneCostoRegistrado(d)).ToList();
            if (sinCosto.Count == 0)
                return (0m, ingresoNeto - costo);
            if (sinCosto.Count == detalles.Count)
                return (ingresoNeto, 0m);

            var ingresoSinCosto = Math.Clamp(
                VentasNetas.IngresoNetoDeLineas(venta, ResolverRecargoDebitoAplicado(venta), detalles, sinCosto),
                0m, Math.Max(0m, ingresoNeto));
            return (ingresoSinCosto, ingresoNeto - ingresoSinCosto - costo);
        }

        internal static decimal CalcularCostoDetalles(IEnumerable<VentaDetalle> detalles) =>
            detalles.Where(d => !d.IsDeleted && d.Producto != null && !d.Producto.IsDeleted)
                    .Sum(CalcularCostoTotalDetalle);

        internal static decimal CalcularCostoTotalDetalle(VentaDetalle detalle)
        {
            if (detalle.CostoTotalAlMomento > 0m)
                return detalle.CostoTotalAlMomento;

            // Nunca el costo actual del producto: sin costo congelado la línea no tiene costo registrado.
            return detalle.CostoUnitarioAlMomento * detalle.Cantidad;
        }

        internal static decimal ResolverRecargoDebitoAplicado(Venta venta)
        {
            if (venta.DatosTarjeta?.TipoTarjeta != TipoTarjeta.Debito)
                return 0m;

            var recargo = venta.DatosTarjeta.RecargoAplicado.GetValueOrDefault();
            return recargo > 0m ? recargo : 0m;
        }

        public async Task<ComisionVendedorReporteViewModel> GenerarReporteComisionesVendedoresAsync(
            ComisionVendedorFilterViewModel filtro)
        {
            try
            {
                var query = _context.VentaDetalles
                    .AsNoTracking()
                    .Where(d =>
                        !d.IsDeleted &&
                        d.Venta != null &&
                        !d.Venta.IsDeleted &&
                        d.Producto != null &&
                        !d.Producto.IsDeleted)
                    .AsQueryable();

                if (filtro.FechaDesde.HasValue)
                {
                    var desde = FechaComercial.InicioDiaUtc(filtro.FechaDesde.Value);
                    query = query.Where(d => d.Venta.FechaVenta >= desde);
                }

                if (filtro.FechaHasta.HasValue)
                {
                    var hastaExclusivo = FechaComercial.InicioDiaUtc(filtro.FechaHasta.Value.Date.AddDays(1));
                    query = query.Where(d => d.Venta.FechaVenta < hastaExclusivo);
                }

                if (!string.IsNullOrWhiteSpace(filtro.VendedorUserId))
                {
                    query = query.Where(d => d.Venta.VendedorUserId == filtro.VendedorUserId);
                }

                if (filtro.TipoPago.HasValue)
                {
                    query = query.Where(d => d.Venta.TipoPago == filtro.TipoPago.Value);
                }

                if (filtro.EstadoVenta.HasValue)
                {
                    query = query.Where(d => d.Venta.Estado == filtro.EstadoVenta.Value);
                }
                else
                {
                    query = query.Where(d =>
                        d.Venta.Estado == EstadoVenta.Confirmada ||
                        d.Venta.Estado == EstadoVenta.Facturada ||
                        d.Venta.Estado == EstadoVenta.Entregada);
                }

                if (filtro.ProductoId.HasValue)
                {
                    query = query.Where(d => d.ProductoId == filtro.ProductoId.Value);
                }

                if (!string.IsNullOrWhiteSpace(filtro.ClienteTexto))
                {
                    var texto = filtro.ClienteTexto.Trim();
                    query = query.Where(d =>
                        d.Venta.Numero.Contains(texto) ||
                        d.Producto.Nombre.Contains(texto) ||
                        d.Producto.Codigo.Contains(texto) ||
                        (d.Venta.Cliente != null && (d.Venta.Cliente.Nombre.Contains(texto) ||
                        d.Venta.Cliente.Apellido.Contains(texto) ||
                        d.Venta.Cliente.NumeroDocumento.Contains(texto))) ||
                        (d.Venta.NombreClienteLibre != null && d.Venta.NombreClienteLibre.Contains(texto)) ||
                        (d.Venta.DniClienteLibre != null && d.Venta.DniClienteLibre.Contains(texto)));
                }

                var items = await query
                    .OrderByDescending(d => d.Venta.FechaVenta)
                    .ThenByDescending(d => d.Venta.Id)
                    .ThenBy(d => d.Id)
                    .Select(d => new ComisionVendedorItemViewModel
                    {
                        FechaVenta = d.Venta.FechaVenta,
                        NumeroVenta = d.Venta.Numero,
                        VentaId = d.VentaId,
                        VendedorUserId = d.Venta.VendedorUserId,
                        VendedorNombre = !string.IsNullOrWhiteSpace(d.Venta.VendedorNombre)
                            ? d.Venta.VendedorNombre!
                            : d.Venta.VendedorUser != null && !string.IsNullOrWhiteSpace(d.Venta.VendedorUser.UserName)
                                ? d.Venta.VendedorUser.UserName!
                                : "Sin vendedor",
                        ClienteNombre = d.Venta.Cliente != null ? d.Venta.Cliente.Apellido + ", " + d.Venta.Cliente.Nombre : d.Venta.NombreClienteLibre ?? "Sin cliente",
                        ProductoId = d.ProductoId,
                        ProductoNombre = d.Producto.Nombre,
                        Cantidad = d.Cantidad,
                        PrecioUnitario = d.PrecioUnitario,
                        PrecioFinalItem = d.SubtotalFinal > 0m ? d.SubtotalFinal : d.Subtotal,
                        TipoPago = d.Venta.TipoPago,
                        TipoPagoDescripcion = d.Venta.TipoPago.GetDisplayName(),
                        EstadoVenta = d.Venta.Estado,
                        EstadoVentaDescripcion = d.Venta.Estado.GetDisplayName(),
                        ComisionPorcentajeAplicada = d.ComisionPorcentajeAplicada,
                        ComisionMonto = d.ComisionMonto
                    })
                    .ToListAsync();
                // P-02 / C15: FechaVenta es un instante UTC; el reporte la muestra en hora comercial argentina.
                foreach (var item in items)
                    item.FechaVenta = FechaComercial.AComercial(item.FechaVenta);

                var resumenPorVendedor = items
                    .GroupBy(i => i.VendedorUserId)
                    .Select(g => new ComisionVendedorResumenViewModel
                    {
                        VendedorUserId = g.Key,
                        VendedorNombre = g.First().VendedorNombre,
                        TotalVendido = g.Sum(i => i.PrecioFinalItem),
                        TotalComision = g.Sum(i => i.ComisionMonto),
                        CantidadVentas = g.Select(i => i.VentaId).Distinct().Count(),
                        CantidadProductosVendidos = g.Sum(i => i.Cantidad),
                        PromedioComisionPorcentaje = g.Any() ? g.Average(i => i.ComisionPorcentajeAplicada) : 0m,
                        Items = g.OrderByDescending(i => i.FechaVenta).ThenByDescending(i => i.VentaId).ToList()
                    })
                    .OrderByDescending(r => r.TotalComision)
                    .ToList();

                return new ComisionVendedorReporteViewModel
                {
                    Filtros = filtro,
                    Items = items,
                    ResumenPorVendedor = resumenPorVendedor,
                    TotalVendido = items.Sum(i => i.PrecioFinalItem),
                    TotalComision = items.Sum(i => i.ComisionMonto),
                    CantidadVentas = items.Select(i => i.VentaId).Distinct().Count(),
                    CantidadProductosVendidos = items.Sum(i => i.Cantidad),
                    PromedioComisionPorcentaje = items.Count > 0
                        ? items.Average(i => i.ComisionPorcentajeAplicada)
                        : 0m
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar reporte de comisiones por vendedor");
                throw;
            }
        }

        // Métodos auxiliares privados
        public async Task<ReporteMovimientosValorizadosViewModel> GenerarReporteMovimientosValorizadosAsync(
            ReporteMovimientosValorizadosFiltroViewModel filtro)
        {
            try
            {
                var query = _context.MovimientosStock
                    .AsNoTracking()
                    .Include(m => m.Producto)
                    .Where(m => !m.IsDeleted && m.Producto != null)
                    .AsQueryable();

                if (filtro.FechaDesde.HasValue)
                {
                    var desde = filtro.FechaDesde.Value.Date;
                    query = query.Where(m => m.CreatedAt >= desde);
                }

                if (filtro.FechaHasta.HasValue)
                {
                    var hastaExclusivo = filtro.FechaHasta.Value.Date.AddDays(1);
                    query = query.Where(m => m.CreatedAt < hastaExclusivo);
                }

                if (filtro.ProductoId.HasValue)
                    query = query.Where(m => m.ProductoId == filtro.ProductoId.Value);

                if (filtro.Tipo.HasValue)
                    query = query.Where(m => m.Tipo == filtro.Tipo.Value);

                if (!string.IsNullOrWhiteSpace(filtro.FuenteCosto))
                {
                    var fuente = filtro.FuenteCosto.Trim();
                    query = query.Where(m => m.FuenteCosto == fuente);
                }

                if (!string.IsNullOrWhiteSpace(filtro.Texto))
                {
                    var texto = filtro.Texto.Trim();
                    query = query.Where(m =>
                        m.Producto.Nombre.Contains(texto) ||
                        m.Producto.Codigo.Contains(texto) ||
                        (m.Referencia != null && m.Referencia.Contains(texto)) ||
                        (m.Motivo != null && m.Motivo.Contains(texto)));
                }

                var movimientos = await query
                    .OrderByDescending(m => m.CreatedAt)
                    .ThenByDescending(m => m.Id)
                    .Select(m => new
                    {
                        m.Id,
                        Fecha = m.CreatedAt,
                        m.Tipo,
                        m.ProductoId,
                        ProductoCodigo = m.Producto.Codigo,
                        ProductoNombre = m.Producto.Nombre,
                        m.Cantidad,
                        m.CostoUnitarioAlMomento,
                        m.CostoTotalAlMomento,
                        m.FuenteCosto,
                        m.Referencia,
                        m.Motivo,
                        m.CreatedBy
                    })
                    .ToListAsync();

                var items = movimientos.Select(m =>
                {
                    var impacto = CalcularImpactoValorizado(
                        m.Tipo,
                        m.Cantidad,
                        m.CostoTotalAlMomento);

                    return new ReporteMovimientoValorizadoItemViewModel
                    {
                        Id = m.Id,
                        Fecha = m.Fecha,
                        Tipo = m.Tipo,
                        ProductoId = m.ProductoId,
                        ProductoCodigo = m.ProductoCodigo ?? string.Empty,
                        ProductoNombre = m.ProductoNombre ?? string.Empty,
                        Cantidad = m.Cantidad,
                        CostoUnitarioAlMomento = m.CostoUnitarioAlMomento,
                        CostoTotalAlMomento = m.CostoTotalAlMomento,
                        ImpactoValorizado = impacto,
                        FuenteCosto = string.IsNullOrWhiteSpace(m.FuenteCosto) ? "NoInformado" : m.FuenteCosto,
                        Referencia = m.Referencia,
                        Motivo = m.Motivo,
                        CreatedBy = m.CreatedBy
                    };
                }).ToList();

                return new ReporteMovimientosValorizadosViewModel
                {
                    Filtros = filtro,
                    Items = items,
                    CantidadMovimientos = items.Count,
                    EntradasValorizadas = items
                        .Where(i => i.Tipo == TipoMovimiento.Entrada)
                        .Sum(i => i.CostoTotalAlMomento),
                    SalidasValorizadas = items
                        .Where(i => i.Tipo == TipoMovimiento.Salida)
                        .Sum(i => i.CostoTotalAlMomento),
                    AjustesValorizadosNetos = items
                        .Where(i => i.Tipo == TipoMovimiento.Ajuste)
                        .Sum(i => i.ImpactoValorizado),
                    NetoValorizado = items.Sum(i => i.ImpactoValorizado),
                    MovimientosSinCostoInformado = items.Count(i =>
                        i.CostoTotalAlMomento <= 0m ||
                        string.Equals(i.FuenteCosto, "NoInformado", StringComparison.OrdinalIgnoreCase))
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar reporte de movimientos valorizados");
                throw;
            }
        }

        internal static decimal CalcularImpactoValorizado(
            TipoMovimiento tipo,
            decimal cantidad,
            decimal costoTotalAlMomento)
        {
            var costoAbs = Math.Abs(costoTotalAlMomento);

            return tipo switch
            {
                TipoMovimiento.Entrada => costoAbs,
                TipoMovimiento.Salida => -costoAbs,
                TipoMovimiento.Ajuste when cantidad > 0m => costoAbs,
                TipoMovimiento.Ajuste when cantidad < 0m => -costoAbs,
                _ => 0m
            };
        }

        // Top de productos/clientes se calcula sobre las mismas ventas ya filtradas del reporte,
        // para que los paneles sean coherentes con los totales y filtros seleccionados.
        private static List<ProductoMasVendidoViewModel> ObtenerProductosMasVendidos(
            IEnumerable<Venta> ventas,
            ReporteVentasFiltroViewModel filtro,
            bool menosVendidos = false)
        {
            var lineas = ventas
                .SelectMany(v => v.Detalles)
                .Where(d => !d.IsDeleted && d.Producto != null && !d.Producto.IsDeleted);

            if (filtro.ProductoId.HasValue)
                lineas = lineas.Where(d => d.ProductoId == filtro.ProductoId.Value);
            if (filtro.CategoriaId.HasValue)
                lineas = lineas.Where(d => d.Producto.CategoriaId == filtro.CategoriaId.Value);
            if (filtro.MarcaId.HasValue)
                lineas = lineas.Where(d => d.Producto.MarcaId == filtro.MarcaId.Value);

            var agrupados = lineas
                .GroupBy(d => d.ProductoId)
                .Select(g =>
                {
                    var producto = g.First().Producto;
                    var montoTotal = g.Sum(d => d.SubtotalFinal > 0m ? d.SubtotalFinal : d.Subtotal);
                    var costoTotal = g.Sum(CalcularCostoTotalDetalle);
                    var netoConCosto = g.Where(TieneCostoRegistrado).Sum(VentasNetas.NetoDeLinea);
                    var gananciaTotal = netoConCosto - costoTotal;

                    return new ProductoMasVendidoViewModel
                    {
                        ProductoId = g.Key,
                        ProductoCodigo = producto.Codigo,
                        ProductoNombre = producto.Nombre,
                        CategoriaNombre = producto.Categoria?.Nombre ?? string.Empty,
                        CantidadVendida = (int)g.Sum(d => d.Cantidad),
                        MontoTotal = montoTotal,
                        GananciaTotal = gananciaTotal,
                        MargenPromedio = CalcularMargenPorcentaje(gananciaTotal, netoConCosto),
                        SinCostoRegistrado = g.Any(d => !TieneCostoRegistrado(d))
                    };
                })
                .ToList();

            // "Menos vendidos" = los de menor rotación entre los que tuvieron ventas en el período.
            var ordenados = menosVendidos
                ? agrupados.OrderBy(p => p.CantidadVendida).ThenBy(p => p.MontoTotal)
                : agrupados.OrderByDescending(p => p.CantidadVendida).ThenByDescending(p => p.MontoTotal);

            return ordenados.Take(10).ToList();
        }

        // H-12: el ticket promedio por cliente descuenta lo devuelto de SUS ventas (misma fórmula que el ticket global,
        // VentasNetas.CalcularTicketPromedio); antes era el promedio bruto y no coincidía con el global.
        internal static List<ClienteTopViewModel> ObtenerClientesTop(
            IEnumerable<Venta> ventas, IReadOnlyCollection<VentasNetas.DevolucionNeta> devoluciones, bool porFrecuencia = false)
        {
            var clientes = ventas
                .Where(v => v.Cliente != null && v.ClienteId.HasValue)
                .GroupBy(v => v.ClienteId!.Value)
                .Select(g =>
                {
                    var cliente = g.First().Cliente!;
                    var idsCliente = g.Select(v => v.Id).ToHashSet();
                    return new ClienteTopViewModel
                    {
                        ClienteId = g.Key,
                        // Apellido, Nombre sin "- DNI:": el documento ya se muestra en su propia columna.
                        ClienteNombre = $"{cliente.Apellido}, {cliente.Nombre}",
                        ClienteDocumento = cliente.NumeroDocumento,
                        CantidadCompras = g.Count(),
                        MontoTotal = g.Sum(v => v.Total),
                        TicketPromedio = VentasNetas.CalcularTicketPromedio(g.Sum(v => v.Total), g.Count(), devoluciones, idsCliente),
                        UltimaCompra = g.Max(v => v.FechaVenta)
                    };
                })
                .ToList();

            var ordenados = porFrecuencia
                ? clientes.OrderByDescending(c => c.CantidadCompras).ThenByDescending(c => c.MontoTotal)
                : clientes.OrderByDescending(c => c.MontoTotal);

            return ordenados.Take(10).ToList();
        }

        #endregion

        #region Exportación Excel
        public async Task<byte[]> ExportarVentasExcelAsync(ReporteVentasFiltroViewModel filtro, bool incluirDescuentos)
        {
            try
            {
                var reporte = await GenerarReporteVentasAsync(filtro);

                using var workbook = new XLWorkbook();
                var worksheet = workbook.Worksheets.Add("Ventas");

                // Sin ventas.discount no se expone el descuento comercial: se omite su columna. Venta.Subtotal ya es
                // neto de descuentos (Subtotal + IVA = Total), así que no se resta nada más: restarlo dejaba
                // Total − (Subtotal + IVA) = importe exacto del descuento.
                var encabezados = new List<string> { "Nº Venta", "Fecha", "Cliente", "Vendedor", "Tipo Pago", "Subtotal Neto" };
                if (incluirDescuentos) encabezados.Add("Descuento ($)");
                encabezados.AddRange(new[] { "IVA", "Recargo débito", "Total", "Ganancia", "Margen %" });
                // D-09: la columna aparece solo si hay importes sin costo registrado que quedaron fuera de la ganancia.
                var haySinCosto = reporte.CantidadVentasSinCosto > 0 || reporte.TotalDevolucionesNetoSinCosto != 0m;
                if (haySinCosto) encabezados.Add("Neto sin costo registrado");
                // Fase 4.9: moneda comercial. Los importes de arriba son siempre en pesos (los facturados); lo pactado en US$ va aparte.
                var hayVentasUsd = reporte.Ventas.Any(v => v.MonedaComercial == CodigoMoneda.USD);
                var colMoneda = encabezados.Count + 1;
                if (hayVentasUsd) encabezados.AddRange(new[] { "Moneda comercial", "Total pactado (US$)", "Cotización del pacto" });
                for (var i = 0; i < encabezados.Count; i++)
                    worksheet.Cell(1, i + 1).Value = encabezados[i];

                var ultimaColumna = encabezados.Count;
                var colIva = incluirDescuentos ? 8 : 7;
                var colRecargo = colIva + 1;
                var colTotal = colIva + 2;
                var colGanancia = colIva + 3;
                var colMargen = colIva + 4;
                var colSinCosto = colIva + 5;

                // Estilo de encabezados
                var headerRange = worksheet.Range(1, 1, 1, ultimaColumna);
                headerRange.Style.Font.Bold = true;
                headerRange.Style.Fill.BackgroundColor = XLColor.LightBlue;

                // Datos
                int row = 2;
                foreach (var venta in reporte.Ventas)
                {
                    worksheet.Cell(row, 1).Value = venta.NumeroVenta;
                    worksheet.Cell(row, 2).Value = venta.FechaVenta;
                    worksheet.Cell(row, 3).Value = venta.ClienteNombre;
                    worksheet.Cell(row, 4).Value = venta.VendedorNombre;
                    worksheet.Cell(row, 5).Value = venta.TipoPagoDescripcion;
                    worksheet.Cell(row, 6).Value = venta.Subtotal;
                    if (incluirDescuentos) worksheet.Cell(row, 7).Value = venta.Descuento;
                    worksheet.Cell(row, colIva).Value = venta.IVA;
                    worksheet.Cell(row, colRecargo).Value = venta.RecargoDebitoAplicado;
                    worksheet.Cell(row, colTotal).Value = venta.Total;
                    worksheet.Cell(row, colGanancia).Value = venta.Ganancia;
                    worksheet.Cell(row, colMargen).Value = venta.MargenPorcentaje;
                    if (haySinCosto) worksheet.Cell(row, colSinCosto).Value = venta.IngresoNetoSinCosto;
                    if (hayVentasUsd)
                    {
                        worksheet.Cell(row, colMoneda).Value = venta.MonedaComercial.ToString();
                        if (venta.TotalPactadoUsd is { } usd) worksheet.Cell(row, colMoneda + 1).Value = usd;
                        if (venta.CotizacionPactada is { } q) worksheet.Cell(row, colMoneda + 2).Value = q;
                    }
                    row++;
                }

                // Totales
                worksheet.Cell(row, 5).Value = "TOTALES:";
                worksheet.Cell(row, 5).Style.Font.Bold = true;
                worksheet.Cell(row, 6).Value = reporte.Ventas.Sum(v => v.Subtotal);
                if (incluirDescuentos) worksheet.Cell(row, 7).Value = reporte.Ventas.Sum(v => v.Descuento);
                worksheet.Cell(row, colIva).Value = reporte.Ventas.Sum(v => v.IVA);
                worksheet.Cell(row, colRecargo).Value = reporte.TotalRecargoDebito;
                worksheet.Cell(row, colTotal).Value = reporte.TotalVentas;
                worksheet.Cell(row, colGanancia).Value = reporte.TotalGananciaVentas;
                worksheet.Cell(row, colMargen).Value = CalcularMargenPorcentaje(
                    reporte.TotalGananciaVentas, reporte.TotalIngresoNeto - reporte.TotalIngresoNetoSinCosto);
                if (haySinCosto) worksheet.Cell(row, colSinCosto).Value = reporte.TotalIngresoNetoSinCosto;
                if (hayVentasUsd)
                    worksheet.Cell(row, colMoneda + 1).Value = reporte.Ventas.Where(v => v.MonedaComercial == CodigoMoneda.USD).Sum(v => v.TotalPactadoUsd ?? 0m);

                // H10/D3: devoluciones del período (por fecha de efecto, C13) y totales netos. Ganancia y margen sin IVA.
                row++;
                worksheet.Cell(row, 5).Value = "Devoluciones del período:";
                worksheet.Cell(row, colTotal).Value = -reporte.TotalDevoluciones;
                worksheet.Cell(row, colGanancia).Value = -(reporte.TotalDevolucionesNeto
                    - reporte.TotalDevolucionesNetoSinCosto - reporte.TotalCostoDevuelto);
                if (haySinCosto) worksheet.Cell(row, colSinCosto).Value = -reporte.TotalDevolucionesNetoSinCosto;
                row++;
                worksheet.Cell(row, 5).Value = "NETO (ventas - devoluciones):";
                worksheet.Cell(row, 5).Style.Font.Bold = true;
                worksheet.Cell(row, colTotal).Value = reporte.TotalVentasNetas;
                worksheet.Cell(row, colGanancia).Value = reporte.TotalGanancia;
                worksheet.Cell(row, colMargen).Value = reporte.MargenPromedio;
                if (haySinCosto)
                {
                    worksheet.Cell(row, colSinCosto).Value =
                        reporte.TotalIngresoNetoSinCosto - reporte.TotalDevolucionesNetoSinCosto;
                    worksheet.Range(2, colSinCosto, row, colSinCosto).Style.NumberFormat.Format = "$#,##0.00";
                }

                // Formatear columnas monetarias y porcentuales
                worksheet.Range(2, 6, row, colGanancia).Style.NumberFormat.Format = "$#,##0.00";  // Subtotal neto, [Descuento], IVA, Recargo, Total, Ganancia
                worksheet.Range(2, colMargen, row, colMargen).Style.NumberFormat.Format = "0.00";  // Margen %

                // Ajustar ancho de columnas
                worksheet.Columns().AdjustToContents();

                if (reporte.ReferenciaUsd != null)
                    AgregarHojaReferenciaUsd(workbook, reporte);

                using var stream = new MemoryStream();
                workbook.SaveAs(stream);
                return stream.ToArray();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al exportar ventas a Excel");
                throw;
            }
        }

        public async Task<byte[]> ExportarMargenesExcelAsync(int? categoriaId = null, int? marcaId = null)
        {
            try
            {
                var reporte = await GenerarReporteMargenesAsync(categoriaId, marcaId);

                using var workbook = new XLWorkbook();
                var worksheet = workbook.Worksheets.Add("Margenes");

                // Encabezados
                worksheet.Cell(1, 1).Value = "Código";
                worksheet.Cell(1, 2).Value = "Producto";
                worksheet.Cell(1, 3).Value = "Categoría";
                worksheet.Cell(1, 4).Value = "Marca";
                worksheet.Cell(1, 5).Value = "P. Compra";
                worksheet.Cell(1, 6).Value = "P. Venta";
                worksheet.Cell(1, 7).Value = "Ganancia";
                worksheet.Cell(1, 8).Value = "Margen %";
                worksheet.Cell(1, 9).Value = "Stock";
                worksheet.Cell(1, 10).Value = "Ganancia Potencial";

                var headerRange = worksheet.Range("A1:J1");
                headerRange.Style.Font.Bold = true;
                headerRange.Style.Fill.BackgroundColor = XLColor.LightGreen;

                int row = 2;
                foreach (var producto in reporte.Productos)
                {
                    worksheet.Cell(row, 1).Value = producto.Codigo;
                    worksheet.Cell(row, 2).Value = producto.Nombre;
                    worksheet.Cell(row, 3).Value = producto.CategoriaNombre;
                    worksheet.Cell(row, 4).Value = producto.MarcaNombre;
                    worksheet.Cell(row, 5).Value = producto.PrecioCompra;
                    worksheet.Cell(row, 6).Value = producto.PrecioVenta;
                    // D-15: sin costo registrado no se escribe una ganancia ni un margen.
                    if (producto.CostoRegistrado)
                    {
                        worksheet.Cell(row, 7).Value = producto.Ganancia;
                        worksheet.Cell(row, 8).Value = producto.MargenPorcentaje;
                        worksheet.Cell(row, 10).Value = producto.GananciaPotencial;
                    }
                    else
                    {
                        worksheet.Cell(row, 8).Value = "Sin costo registrado";
                    }
                    worksheet.Cell(row, 9).Value = producto.StockActual;
                    if (reporte.CotizacionActual.HasValue)
                    {
                        if (producto.PrecioCompraUsd.HasValue) worksheet.Cell(row, 11).Value = producto.PrecioCompraUsd.Value;
                        if (producto.PrecioVentaUsd.HasValue) worksheet.Cell(row, 12).Value = producto.PrecioVentaUsd.Value;
                    }
                    row++;
                }

                if (reporte.CotizacionActual is { } cotizacionAplicada)
                {
                    worksheet.Cell(1, 11).Value = "P. Compra (US$ ref.)";
                    worksheet.Cell(1, 12).Value = "P. Venta (US$ ref.)";
                    worksheet.Range("K1:L1").Style.Font.Bold = true;
                    worksheet.Range("K1:L1").Style.Fill.BackgroundColor = XLColor.LightGreen;
                    worksheet.Range($"K2:L{row}").Style.NumberFormat.Format = "\"US$ \"#,##0.00##";
                    worksheet.Cell(row + 1, 1).Value =
                        $"Rentabilidad estimada actual: precios y costos vigentes. Los importes en pesos son el equivalente de la referencia en US$ a ${cotizacionAplicada:N2} por dólar.";
                }

                worksheet.Range($"E2:G{row}").Style.NumberFormat.Format = "$#,##0.00";
                worksheet.Range($"H2:H{row}").Style.NumberFormat.Format = "0.00";
                worksheet.Range($"J2:J{row}").Style.NumberFormat.Format = "$#,##0.00";
                worksheet.Columns().AdjustToContents();

                using var stream = new MemoryStream();
                workbook.SaveAs(stream);
                return stream.ToArray();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al exportar márgenes a Excel");
                throw;
            }
        }

        public async Task<byte[]> ExportarMovimientosValorizadosExcelAsync(
            ReporteMovimientosValorizadosFiltroViewModel filtro)
        {
            try
            {
                var reporte = await GenerarReporteMovimientosValorizadosAsync(filtro);

                using var workbook = new XLWorkbook();
                var worksheet = workbook.Worksheets.Add("Movimientos valorizados");

                worksheet.Cell(1, 1).Value = "Fecha";
                worksheet.Cell(1, 2).Value = "Tipo";
                worksheet.Cell(1, 3).Value = "Codigo";
                worksheet.Cell(1, 4).Value = "Producto";
                worksheet.Cell(1, 5).Value = "Cantidad";
                worksheet.Cell(1, 6).Value = "Costo unitario";
                worksheet.Cell(1, 7).Value = "Costo total";
                worksheet.Cell(1, 8).Value = "Impacto valorizado";
                worksheet.Cell(1, 9).Value = "Fuente costo";
                worksheet.Cell(1, 10).Value = "Referencia";
                worksheet.Cell(1, 11).Value = "Motivo";
                worksheet.Cell(1, 12).Value = "Usuario";

                var headerRange = worksheet.Range("A1:L1");
                headerRange.Style.Font.Bold = true;
                headerRange.Style.Fill.BackgroundColor = XLColor.LightBlue;

                var row = 2;
                foreach (var item in reporte.Items)
                {
                    worksheet.Cell(row, 1).Value = item.Fecha;
                    worksheet.Cell(row, 2).Value = item.TipoDescripcion;
                    worksheet.Cell(row, 3).Value = item.ProductoCodigo;
                    worksheet.Cell(row, 4).Value = item.ProductoNombre;
                    worksheet.Cell(row, 5).Value = item.Cantidad;
                    worksheet.Cell(row, 6).Value = item.CostoUnitarioAlMomento;
                    worksheet.Cell(row, 7).Value = item.CostoTotalAlMomento;
                    worksheet.Cell(row, 8).Value = item.ImpactoValorizado;
                    worksheet.Cell(row, 9).Value = Helpers.FuenteCostoUi.Legible(item.FuenteCosto);
                    worksheet.Cell(row, 10).Value = Helpers.ReferenciaStockUi.Legible(item.Referencia) ?? string.Empty;
                    worksheet.Cell(row, 11).Value = item.Motivo ?? string.Empty;
                    worksheet.Cell(row, 12).Value = item.CreatedBy ?? string.Empty;
                    row++;
                }

                worksheet.Cell(row, 4).Value = "TOTALES:";
                worksheet.Cell(row, 4).Style.Font.Bold = true;
                worksheet.Cell(row, 7).Value = reporte.Items.Sum(i => i.CostoTotalAlMomento);
                worksheet.Cell(row, 8).Value = reporte.NetoValorizado;

                worksheet.Range($"A2:A{row}").Style.DateFormat.Format = "dd/mm/yyyy hh:mm";
                worksheet.Range($"F2:H{row}").Style.NumberFormat.Format = "$#,##0.00";
                worksheet.Columns().AdjustToContents();

                using var stream = new MemoryStream();
                workbook.SaveAs(stream);
                return stream.ToArray();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al exportar movimientos valorizados a Excel");
                throw;
            }
        }

        public async Task<byte[]> ExportarMorosidadExcelAsync()
        {
            try
            {
                var reporte = await GenerarReporteMorosidadAsync();

                using var workbook = new XLWorkbook();
                var worksheet = workbook.Worksheets.Add("Morosidad");

                // Encabezados
                worksheet.Cell(1, 1).Value = "Cliente";
                worksheet.Cell(1, 2).Value = "Documento";
                worksheet.Cell(1, 3).Value = "Teléfono";
                worksheet.Cell(1, 4).Value = "Créditos Vencidos";
                worksheet.Cell(1, 5).Value = "Deuda Vencida";
                worksheet.Cell(1, 6).Value = "Deuda Vigente";
                worksheet.Cell(1, 7).Value = "Días Atraso";
                worksheet.Cell(1, 8).Value = "Nivel Riesgo";
                worksheet.Cell(1, 9).Value = "Deuda en Mora";
                worksheet.Cell(1, 10).Value = "Deuda en Gracia";
                // Fase 4.5 (C-14): la parte en dólares, en dólares (las columnas en pesos la incluyen convertida; ver la nota al pie).
                worksheet.Cell(1, 11).Value = "Deuda Vencida en Dólares (US$)";

                var headerRange = worksheet.Range("A1:K1");
                headerRange.Style.Font.Bold = true;
                headerRange.Style.Fill.BackgroundColor = XLColor.LightCoral;

                int row = 2;
                foreach (var cliente in reporte.ClientesMorosos)
                {
                    worksheet.Cell(row, 1).Value = cliente.ClienteNombre;
                    worksheet.Cell(row, 2).Value = cliente.ClienteDocumento;
                    worksheet.Cell(row, 3).Value = cliente.ClienteTelefono;
                    worksheet.Cell(row, 4).Value = cliente.CantidadCreditosVencidos;
                    worksheet.Cell(row, 5).Value = cliente.TotalDeudaVencida;
                    worksheet.Cell(row, 6).Value = cliente.TotalDeudaVigente;
                    worksheet.Cell(row, 7).Value = cliente.DiasMaximoAtraso;
                    worksheet.Cell(row, 8).Value = cliente.NivelRiesgo;
                    worksheet.Cell(row, 9).Value = cliente.DeudaEnMora;
                    worksheet.Cell(row, 10).Value = cliente.DeudaEnGracia;
                    worksheet.Cell(row, 11).Value = cliente.TotalDeudaVencidaUsd;
                    row++;
                }

                worksheet.Range($"K2:K{row}").Style.NumberFormat.Format = "\"US$\" #,##0.00";
                if (reporte.EtiquetaCotizacionEquivalente is { } etiqueta)
                    worksheet.Cell(row + 1, 1).Value = $"Las columnas en pesos incluyen la deuda en dólares convertida {etiqueta}.";

                worksheet.Range($"E2:F{row}").Style.NumberFormat.Format = "$#,##0.00";
                worksheet.Range($"I2:J{row}").Style.NumberFormat.Format = "$#,##0.00";   // Deuda en Mora / Deuda en Gracia
                worksheet.Columns().AdjustToContents();

                using var stream = new MemoryStream();
                workbook.SaveAs(stream);
                return stream.ToArray();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al exportar morosidad a Excel");
                throw;
            }
        }

        #endregion

        #region Exportación PDF

        /// <summary>
        /// Filas de detalle del PDF de ventas: TODAS las del reporte (la tabla pagina sola). Antes se truncaba en 50 filas
        /// sin avisar, mientras el resumen del encabezado sumaba todas las ventas y el Excel las listaba completas.
        /// </summary>
        internal static IReadOnlyList<VentaReporteItemViewModel> FilasDelPdfDeVentas(ReporteVentasResultadoViewModel reporte) =>
            reporte.Ventas;

        public async Task<byte[]> GenerarVentasPdfAsync(ReporteVentasFiltroViewModel filtro)
        {
            try
            {
                ConfigurarQuestPdf();
                var reporte = await GenerarReporteVentasAsync(filtro);

                var documento = Document.Create(container =>
                {
                    container.Page(page =>
                    {
                        page.Size(PageSizes.A4.Landscape());
                        page.Margin(2, Unit.Centimetre);
                        page.PageColor(Colors.White);
                        page.DefaultTextStyle(x => x.FontSize(10));

                        page.Header().Text("Reporte de Ventas")
                            .SemiBold().FontSize(20).FontColor(Colors.Blue.Medium);

                        page.Content().PaddingVertical(1, Unit.Centimetre).Column(col =>
                        {
                            // Resumen
                            col.Item().Row(row =>
                            {
                                row.RelativeItem().Text($"Ventas brutas: ${reporte.TotalVentas:N2}").Bold();
                                row.RelativeItem().Text($"Devoluciones: ${reporte.TotalDevoluciones:N2}").Bold();
                                row.RelativeItem().Text($"Ventas netas: ${reporte.TotalVentasNetas:N2}").Bold();
                                row.RelativeItem().Text($"Total Recargo débito: ${reporte.TotalRecargoDebito:N2}").Bold();
                                row.RelativeItem().Text($"Ganancia (sin IVA): ${reporte.TotalGanancia:N2}").Bold();
                                row.RelativeItem().Text($"Margen: {reporte.MargenPromedio:N1}%").Bold();
                            });

                            if (reporte.CantidadVentasSinCosto > 0 || reporte.TotalDevolucionesNetoSinCosto != 0m)
                                col.Item().Text(
                                    $"Sin costo registrado: {reporte.CantidadVentasSinCosto} venta(s). Neto fuera de la ganancia y " +
                                    $"del margen: ${reporte.TotalIngresoNetoSinCosto - reporte.TotalDevolucionesNetoSinCosto:N2}. " +
                                    "No se estima ningún costo.").FontSize(8);

                            col.Item().PaddingVertical(5);

                            // Tabla
                            col.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.ConstantColumn(55);
                                    columns.ConstantColumn(60);
                                    columns.RelativeColumn();
                                    columns.ConstantColumn(70);
                                    columns.ConstantColumn(65);
                                    columns.ConstantColumn(65);
                                    columns.ConstantColumn(65);
                                    columns.ConstantColumn(55);
                                });

                                table.Header(header =>
                                {
                                    header.Cell().Background(Colors.Grey.Lighten2).Padding(3).Text("Nº Venta").FontSize(8).Bold();
                                    header.Cell().Background(Colors.Grey.Lighten2).Padding(3).Text("Fecha").FontSize(8).Bold();
                                    header.Cell().Background(Colors.Grey.Lighten2).Padding(3).Text("Cliente").FontSize(8).Bold();
                                    header.Cell().Background(Colors.Grey.Lighten2).Padding(3).Text("Tipo Pago").FontSize(8).Bold();
                                    header.Cell().Background(Colors.Grey.Lighten2).Padding(3).Text("Rec. débito").FontSize(8).Bold();
                                    header.Cell().Background(Colors.Grey.Lighten2).Padding(3).Text("Total").FontSize(8).Bold();
                                    header.Cell().Background(Colors.Grey.Lighten2).Padding(3).Text("Ganancia").FontSize(8).Bold();
                                    header.Cell().Background(Colors.Grey.Lighten2).Padding(3).Text("Margen %").FontSize(8).Bold();
                                });

                                foreach (var venta in FilasDelPdfDeVentas(reporte))
                                {
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(3).Text(venta.NumeroVenta).FontSize(8);
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(3).Text(venta.FechaVenta.ToString("dd/MM/yy")).FontSize(8);
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(3).Text(venta.ClienteNombre).FontSize(8);
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(3).Text(venta.TipoPagoDescripcion).FontSize(8);
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(3).Text($"${venta.RecargoDebitoAplicado:N2}").FontSize(8);
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(3).Text($"${venta.Total:N2}").FontSize(8);
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(3).Text($"${venta.Ganancia:N2}").FontSize(8);
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(3).Text($"{venta.MargenPorcentaje:N1}%").FontSize(8);
                                }
                            });

                            if (reporte.ReferenciaUsd != null)
                                col.Item().PaddingTop(14).Element(c => ComponerReferenciaUsdPdf(c, reporte));
                        });

                        page.Footer().AlignCenter().Text(text =>
                        {
                            text.Span("Página ");
                            text.CurrentPageNumber();
                            text.Span(" de ");
                            text.TotalPages();
                        });
                    });
                });

                return documento.GeneratePdf();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar PDF de ventas");
                throw;
            }
        }

        public async Task<byte[]> GenerarMorosidadPdfAsync()
        {
            try
            {
                ConfigurarQuestPdf();
                var reporte = await GenerarReporteMorosidadAsync();

                var documento = Document.Create(container =>
                {
                    container.Page(page =>
                    {
                        page.Size(PageSizes.A4);
                        page.Margin(2, Unit.Centimetre);
                        page.PageColor(Colors.White);
                        page.DefaultTextStyle(x => x.FontSize(10));

                        page.Header().Text("Reporte de Morosidad")
                            .SemiBold().FontSize(20).FontColor(Colors.Red.Medium);

                        page.Content().PaddingVertical(1, Unit.Centimetre).Column(col =>
                        {
                            col.Item().Row(row =>
                            {
                                row.RelativeItem().Text($"Deuda Vencida: ${reporte.TotalDeudaVencida:N2}").Bold();
                                row.RelativeItem().Text($"Clientes: {reporte.CantidadClientesMorosos}").Bold();
                            });

                            // Fase 4.5 (C-14): la parte en dólares, en dólares, y de qué cotización sale su equivalente.
                            if (reporte.TotalDeudaVencidaUsd > 0m)
                                col.Item().Text($"Incluye US$ {reporte.TotalDeudaVencidaUsd:N2} de créditos en dólares, convertidos {reporte.EtiquetaCotizacionEquivalente}.");

                            col.Item().Row(row =>
                            {
                                row.RelativeItem().Text($"En mora: ${reporte.TotalDeudaEnMora:N2} ({reporte.CantidadClientesEnMora} clientes)");
                                row.RelativeItem().Text($"En gracia ({reporte.DiasGracia} dias): ${reporte.TotalDeudaEnGracia:N2}");
                            });

                            col.Item().PaddingVertical(5);

                            col.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.RelativeColumn(2);
                                    columns.RelativeColumn();
                                    columns.ConstantColumn(80);
                                    columns.ConstantColumn(70);
                                    columns.ConstantColumn(70);
                                });

                                table.Header(header =>
                                {
                                    header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Cliente").Bold();
                                    header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Documento").Bold();
                                    header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Deuda").Bold();
                                    header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Días").Bold();
                                    header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Riesgo").Bold();
                                });

                                foreach (var cliente in reporte.ClientesMorosos)
                                {
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(cliente.ClienteNombre);
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(cliente.ClienteDocumento);
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(cliente.TotalDeudaVencidaUsd > 0m
                                        ? $"${cliente.TotalDeudaVencida:N2} (incl. US$ {cliente.TotalDeudaVencidaUsd:N2})"
                                        : $"${cliente.TotalDeudaVencida:N2}");
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(cliente.DiasMaximoAtraso.ToString());
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(cliente.NivelRiesgo);
                                }
                            });
                        });

                        page.Footer().AlignCenter().Text(text =>
                        {
                            text.Span("Generado el ");
                            text.Span(DateTime.UtcNow.AHoraComercial().ToString("dd/MM/yyyy HH:mm"));   // P-1: hora comercial
                        });
                    });
                });

                return documento.GeneratePdf();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar PDF de morosidad");
                throw;
            }
        }

        #endregion
    }
}
