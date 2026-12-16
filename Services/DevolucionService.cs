using System.Globalization;
using TheBuryProject.Services.Models;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services;

/// <summary>
/// Implementación del servicio de devoluciones, garantías y RMAs
/// </summary>
public class DevolucionService : IDevolucionService
{
    /// <summary>Plazo máximo (días) para aceptar una devolución desde la fecha de venta.</summary>
    private const int DiasLimiteDevolucion = 30;

    private readonly AppDbContext _context;
    private readonly IMovimientoStockService _movimientoStockService;
    private readonly ICurrentUserService _currentUserService;
    private readonly ICajaService? _cajaService;
    private readonly ISeguridadAuditoriaService? _auditoria;
    private readonly ILogger<DevolucionService> _logger;
    private readonly Moneda.ICajaDolaresService? _cajaDolares;

    public DevolucionService(
        AppDbContext context,
        IMovimientoStockService movimientoStockService,
        ICurrentUserService currentUserService,
        ILogger<DevolucionService> logger,
        ICajaService? cajaService = null,
        ISeguridadAuditoriaService? auditoria = null,
        Moneda.ICajaDolaresService? cajaDolares = null)
    {
        _context = context;
        _movimientoStockService = movimientoStockService;
        _currentUserService = currentUserService;
        _logger = logger;
        _cajaService = cajaService;
        _auditoria = auditoria;
        _cajaDolares = cajaDolares;
    }

    #region Devoluciones

    public async Task<List<Devolucion>> ObtenerTodasDevolucionesAsync()
    {
        return await _context.Devoluciones
            .AsNoTracking()
            .Include(d => d.Cliente)
            .Include(d => d.Venta)
            .Include(d => d.Detalles.Where(dd => !dd.IsDeleted && dd.Producto != null && !dd.Producto.IsDeleted))
                .ThenInclude(dd => dd.Producto)
            .Where(d => !d.IsDeleted && d.Cliente != null)
            .OrderByDescending(d => d.FechaDevolucion)
            .ToListAsync();
    }

    public async Task<List<Devolucion>> ObtenerDevolucionesPorClienteAsync(int clienteId)
    {
        return await _context.Devoluciones
            .AsNoTracking()
            .Include(d => d.Venta)
            .Include(d => d.Detalles.Where(dd => !dd.IsDeleted && dd.Producto != null && !dd.Producto.IsDeleted))
                .ThenInclude(dd => dd.Producto)
            .Where(d => d.ClienteId == clienteId && !d.IsDeleted && d.Cliente != null)
            .OrderByDescending(d => d.FechaDevolucion)
            .ToListAsync();
    }

    public async Task<List<Devolucion>> ObtenerDevolucionesPorEstadoAsync(EstadoDevolucion estado)
    {
        return await _context.Devoluciones
            .AsNoTracking()
            .Include(d => d.Cliente)
            .Include(d => d.Venta)
            .Include(d => d.Detalles.Where(dd => !dd.IsDeleted && dd.Producto != null && !dd.Producto.IsDeleted))
                .ThenInclude(dd => dd.Producto)
            .Where(d => d.Estado == estado && !d.IsDeleted && d.Cliente != null)
            .OrderByDescending(d => d.FechaDevolucion)
            .ToListAsync();
    }

    public async Task<Moneda.ReembolsoEnDolares?> ObtenerReembolsoEnDolaresAsync(Devolucion devolucion)
    {
        ArgumentNullException.ThrowIfNull(devolucion);
        if (devolucion.TipoResolucion != TipoResolucionDevolucion.ReembolsoDinero)
            return null;
        if (devolucion.Estado == EstadoDevolucion.Completada)
        {
            var clave = Moneda.ReembolsoDolares.Clave(devolucion.Id);
            return await _context.MovimientosCajaDolares.AsNoTracking()
                .Where(m => m.IdempotencyKey == clave && !m.IsDeleted && m.TipoCambio != null && m.EquivalentePesos != null)
                .Select(m => new Moneda.ReembolsoEnDolares(m.MontoUsd, m.EquivalentePesos!.Value, m.TipoCambio!.Value))
                .FirstOrDefaultAsync();
        }
        if (devolucion.Estado is not (EstadoDevolucion.Pendiente or EstadoDevolucion.EnRevision or EstadoDevolucion.Aprobada))
            return null;
        return await Moneda.ReembolsoDolares.CalcularAsync(_context, devolucion.VentaId, devolucion.Id, devolucion.TotalDevolucion);
    }

    public async Task<Devolucion?> ObtenerDevolucionAsync(int id)
    {
        return await _context.Devoluciones
            .Include(d => d.Cliente)
            .Include(d => d.Venta)
            .Include(d => d.Detalles.Where(dd => !dd.IsDeleted && dd.Producto != null && !dd.Producto.IsDeleted))
                .ThenInclude(dd => dd.Producto)
            .Include(d => d.Detalles.Where(dd => !dd.IsDeleted && dd.Producto != null && !dd.Producto.IsDeleted))
                .ThenInclude(dd => dd.ProductoUnidad)
            .Include(d => d.NotaCredito)
            .Include(d => d.RMA).ThenInclude(r => r!.Proveedor)
            .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted && d.Cliente != null);
    }

    public async Task<Devolucion?> ObtenerDevolucionPorNumeroAsync(string numeroDevolucion)
    {
        return await _context.Devoluciones
            .AsNoTracking()
            .Include(d => d.Cliente)
            .Include(d => d.Venta)
            .Include(d => d.Detalles.Where(dd => !dd.IsDeleted && dd.Producto != null && !dd.Producto.IsDeleted))
                .ThenInclude(dd => dd.Producto)
            .FirstOrDefaultAsync(d => d.NumeroDevolucion == numeroDevolucion && !d.IsDeleted && d.Cliente != null);
    }

    /// <summary>
    /// HITO4-E1: una devolución no puede registrarse, aprobarse ni completarse mientras el crédito personal de la
    /// venta siga vigente (el reintegro de stock dejaría crédito, cuotas y anticipo intactos y sin egreso).
    /// Solo no bloquean los créditos Finalizado, Rechazado o Cancelado, o la ausencia de crédito.
    /// </summary>
    private async Task ValidarCreditoNoVigenteAsync(int ventaId, string accion)
    {
        // E-05: el filtro global oculta los créditos en dólares; sin pedirlos, una venta con un crédito en dólares vigente se tomaba como
        // «sin crédito» y se devolvía con la deuda intacta. Solo se lee el estado del crédito.
        var estadoCredito = await _context.Ventas.ConCreditosEnDolares()
            .AsNoTracking()
            .Where(v => v.Id == ventaId && !v.IsDeleted && v.CreditoId != null)
            .Select(v => v.Credito != null && !v.Credito.IsDeleted ? (EstadoCredito?)v.Credito.Estado : null)
            .FirstOrDefaultAsync();

        if (estadoCredito is null
            or EstadoCredito.Finalizado
            or EstadoCredito.Rechazado
            or EstadoCredito.Cancelado)
            return;

        throw new InvalidOperationException(
            $"No se puede {accion} la devolución: la venta tiene un crédito personal vigente ({estadoCredito}). " +
            "Primero hay que resolver el crédito (cancelarlo o saldarlo) y luego gestionar la devolución.");
    }

    public async Task<Devolucion> CrearDevolucionAsync(Devolucion devolucion, List<DevolucionDetalle> detalles)
    {
        if (detalles == null || detalles.Count == 0)
            throw new InvalidOperationException("Debe incluir al menos un detalle para la devolución");

        // FIN-DEV-P0 (H-DEV-1): la transacción y el lock de la venta se toman ANTES de leer nada que se vaya a
        // validar (estado de la venta, cantidades ya devueltas, unidades). Es el mismo lock que toma la
        // cancelación, de modo que una venta no puede cancelarse entre esta validación y el insert.
        var hasAmbientTransaction = _context.Database.CurrentTransaction != null;
        await using var transaction = hasAmbientTransaction
            ? null
            : await _context.Database.BeginTransactionAsync();

        try
        {
            var estadoVenta = await VentaConcurrencia.BloquearYObtenerEstadoAsync(_context, devolucion.VentaId);
            if (estadoVenta == null)
                throw new InvalidOperationException("La venta no existe");

            if (estadoVenta == EstadoVenta.Cancelada)
                throw new InvalidOperationException(
                    "No se puede registrar una devolución sobre una venta cancelada.");

            if (!EstadoPermiteDevolucion(estadoVenta.Value))
                throw new InvalidOperationException(MensajeVentaNoDevolvible);

            await ValidarCreditoNoVigenteAsync(devolucion.VentaId, "registrar");

            // Validar que la venta existe
            var venta = await _context.Ventas
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == devolucion.VentaId && !v.IsDeleted);

            if (venta == null)
                throw new InvalidOperationException("La venta no existe");

            // Etapa 2 (VP-07, decisión 5 del propietario): una venta pactada en dólares se devuelve como las demás. Sus importes son los pesos de la
            // venta (a la cotización del pacto, la de la factura); el reembolso en dinero devuelve en dólares lo que se cobró en dólares billete
            // (ReembolsoDolares) y la nota de crédito queda en pesos con los importes originales. La cotización de la nota de crédito fiscal la
            // define el contador fuera del sistema (ARCA).

            // Devolucion.ClienteId es obligatorio: una venta sin cliente (ClienteId null) no puede
            // devolverse; sin esta guarda el insert falla con FK_Devoluciones_Clientes_ClienteId.
            if (venta.ClienteId is null || devolucion.ClienteId != venta.ClienteId)
                throw new InvalidOperationException("La venta no tiene un cliente asociado válido para registrar la devolución");

            // Validaciones básicas de detalles
            if (detalles.Any(d => d.Cantidad <= 0))
                throw new InvalidOperationException("La cantidad a devolver debe ser mayor a 0");

            var duplicatedProduct = detalles
                .GroupBy(d => d.ProductoId)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .FirstOrDefault();

            if (duplicatedProduct != 0)
                throw new InvalidOperationException("No se permiten productos duplicados en la devolución");

            // Ventas: obtener lo vendido por producto (cantidad y total ponderado)
            // P-02: misma valuación que la vista previa del modal (ObtenerPreviewDevolucionAsync): lo que se muestra es lo que se persiste.
            var ventaDetallesRaw = await ObtenerLineasValuacionAsync(devolucion.VentaId);
            var vendidoPorProducto = ValuarProductos(ventaDetallesRaw, await ObtenerServiciosBrutoAsync(devolucion.VentaId, ventaDetallesRaw), venta)
                .ToDictionary(v => v.ProductoId, v => (v.CantidadVendida, TotalVendido: v.TotalReintegrable));

            if (vendidoPorProducto.Count == 0)
                throw new InvalidOperationException("La venta no tiene detalles para devolver");

            // Auto-inferencia: ProductoId con exactamente una VentaDetalle que tiene unidad trazada
            var unidadPorProducto = ventaDetallesRaw
                .Where(vd => vd.ProductoUnidadId.HasValue)
                .GroupBy(vd => vd.ProductoId)
                .Where(g => g.Count() == 1)
                .ToDictionary(g => g.Key, g => g.First().ProductoUnidadId!.Value);

            // Devoluciones previas (incluye pendientes/en revisión/aprobadas/completadas; excluye rechazadas y canceladas: ninguna de las
            // dos devuelve nada, y contarlas bloqueaba para siempre devolver esas unidades — H-31)
            var devueltoPorProducto = await _context.DevolucionDetalles
                .Where(dd => !dd.IsDeleted)
                .Join(
                    _context.Devoluciones.Where(d => !d.IsDeleted && d.VentaId == devolucion.VentaId
                        && d.Estado != EstadoDevolucion.Rechazada && d.Estado != EstadoDevolucion.Cancelada),
                    dd => dd.DevolucionId,
                    d => d.Id,
                    (dd, d) => new { dd.ProductoId, dd.Cantidad, dd.Subtotal })
                .GroupBy(x => x.ProductoId)
                .Select(g => new { ProductoId = g.Key, Cantidad = g.Sum(x => x.Cantidad), Importe = g.Sum(x => x.Subtotal) })
                .ToDictionaryAsync(x => x.ProductoId, x => (x.Cantidad, x.Importe));

            // Resolver ProductoUnidadId efectivo para cada detalle (explícito o auto-inferido)
            var unidadIdPorDetalle = detalles.ToDictionary(
                d => d,
                d => d.ProductoUnidadId
                    ?? (unidadPorProducto.TryGetValue(d.ProductoId, out var inferida) ? inferida : (int?)null));

            // Validar unidades físicas referenciadas
            var unidadIdsAValidar = unidadIdPorDetalle.Values
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .Distinct()
                .ToList();

            if (unidadIdsAValidar.Count > 0)
            {
                var unidadesValidacion = await _context.ProductoUnidades
                    .Where(u => unidadIdsAValidar.Contains(u.Id) && !u.IsDeleted)
                    .Select(u => new { u.Id, u.ProductoId, u.Estado })
                    .ToListAsync();

                foreach (var detalle in detalles.Where(d => unidadIdPorDetalle[d].HasValue))
                {
                    var unidadId = unidadIdPorDetalle[detalle]!.Value;
                    var unidad = unidadesValidacion.FirstOrDefault(u => u.Id == unidadId);

                    if (unidad == null)
                        throw new InvalidOperationException($"La unidad física {unidadId} no existe o fue eliminada");

                    if (unidad.ProductoId != detalle.ProductoId)
                        throw new InvalidOperationException($"La unidad física {unidadId} no corresponde al producto {detalle.ProductoId}");

                    if (unidad.Estado is EstadoUnidad.Baja or EstadoUnidad.Faltante or EstadoUnidad.Anulada or EstadoUnidad.EnReparacion)
                        throw new InvalidOperationException(
                            $"La unidad física {unidadId} tiene un estado incompatible con la devolución ({unidad.Estado})");
                }
            }

            // Generar número + estado
            devolucion.NumeroDevolucion = await GenerarNumeroDevolucionAsync();
            devolucion.Estado = EstadoDevolucion.Pendiente;
            devolucion.FechaDevolucion = devolucion.FechaDevolucion == default ? DateTime.UtcNow : devolucion.FechaDevolucion;

            // Calcular precios/subtotales desde la venta y validar cantidades
            decimal total = 0m;
            foreach (var detalle in detalles)
            {
                if (!vendidoPorProducto.TryGetValue(detalle.ProductoId, out var vendido))
                    throw new InvalidOperationException("El producto a devolver no pertenece a la venta");

                var (yaDevuelto, importeYaDevuelto) = devueltoPorProducto.TryGetValue(detalle.ProductoId, out var previo)
                    ? previo
                    : (0, 0m);

                var disponible = vendido.CantidadVendida - yaDevuelto;
                if (detalle.Cantidad > disponible)
                {
                    throw new InvalidOperationException(
                        $"La cantidad a devolver excede lo disponible. Vendido: {vendido.CantidadVendida}, Ya devuelto: {yaDevuelto}, Disponible: {disponible}");
                }

                // H5-I: la suma de todas las devoluciones de un producto nunca excede lo cobrado por él (ver SubtotalDevolucion).
                var valuacion = new DevolucionValuacionProducto(detalle.ProductoId, vendido.CantidadVendida, 0m, 0m, 0m, vendido.TotalVendido);
                detalle.PrecioUnitario = valuacion.PrecioUnitarioReintegrable;
                detalle.Subtotal = SubtotalDevolucion(detalle.Cantidad, disponible, valuacion, importeYaDevuelto);
                // Lo que el operador confirmó es lo que se persiste: si otra devolución cambió el remanente entre la vista previa y esta
                // confirmación, se rechaza y debe volver a abrir el modal (nunca se cobra/reintegra un importe distinto al visto).
                if (detalle.ImporteEsperado.HasValue && detalle.ImporteEsperado.Value != detalle.Subtotal)
                    throw new InvalidOperationException(
                        $"El importe a reintegrar cambió (se mostraba {detalle.ImporteEsperado.Value:N2} y ahora corresponde {detalle.Subtotal:N2}) porque se registró otra devolución de esta venta. Volvé a abrir la devolución para confirmar el nuevo importe.");
                total += detalle.Subtotal;

                // Aplicar ProductoUnidadId efectivo (explícito o auto-inferido)
                detalle.ProductoUnidadId = unidadIdPorDetalle[detalle];

                // Relación: el detalle debe quedar en la colección del padre para que
                // EF lo descubra al hacer Add(devolucion); la referencia inversa sola
                // no lo trackea y el detalle no se persiste.
                detalle.Devolucion = devolucion;
                devolucion.Detalles.Add(detalle);
            }

            devolucion.TotalDevolucion = total;

            // P-02 / C13-C14: política comercial (72 h presencial, 30 días Mercado Libre, dinero solo en 24 h). Es INFORMATIVA: nunca
            // bloquea una devolución; si queda fuera de política se deja constancia auditable en las observaciones internas y en el log.
            var esMercadoLibre = await _context.MercadoLibreOrders.AnyAsync(o => o.VentaId == venta.Id);
            var politica = DevolucionPolitica.Evaluar(
                esMercadoLibre, venta.FechaVenta, DateTime.UtcNow, devolucion.Motivo,
                devolucion.TipoResolucion == TipoResolucionDevolucion.ReembolsoDinero);
            if (politica.FueraDePolitica)
            {
                AgregarConstancia(devolucion,
                    $"[Política comercial] {politica.Aviso} Registrada igualmente ({politica.HorasDesdeVenta:0.#} h desde la venta).");
                _logger.LogWarning(
                    "Devolución fuera de la política comercial - Venta {VentaId} - {Aviso} - {Horas:0.#} h",
                    venta.Id, politica.Aviso, politica.HorasDesdeVenta);
            }

            _context.Devoluciones.Add(devolucion);
            await _context.SaveChangesAsync();

            // Número definitivo derivado del Id real: el MAX(Id)+1 provisorio puede
            // colisionar entre creaciones concurrentes y no hay índice único que lo frene.
            devolucion.NumeroDevolucion = await FormatearNumeroAsync(TipoPrefijoNumeracion.Devolucion, devolucion.Id);
            await _context.SaveChangesAsync();

            if (transaction != null)
                await transaction.CommitAsync();

            _logger.LogInformation(
                "Devolución creada - Numero {Numero} - Cliente {ClienteId} - Venta {VentaId} - Total {Total}",
                devolucion.NumeroDevolucion, devolucion.ClienteId, devolucion.VentaId, devolucion.TotalDevolucion);

            return devolucion;
        }
        catch
        {
            if (transaction != null)
                await transaction.RollbackAsync();
            throw;
        }
    }

    /// <summary>Deja una constancia en las observaciones internas, que admiten 500 caracteres: va al final y el texto anterior se recorta primero.</summary>
    private static void AgregarConstancia(Devolucion devolucion, string nota)
    {
        var observaciones = string.IsNullOrWhiteSpace(devolucion.ObservacionesInternas)
            ? nota
            : devolucion.ObservacionesInternas + Environment.NewLine + nota;
        if (observaciones.Length > 500)
        {
            var texto = (devolucion.ObservacionesInternas ?? string.Empty).Trim();
            var maximo = Math.Max(0, 500 - nota.Length - Environment.NewLine.Length);
            observaciones = (texto.Length > maximo ? texto[..maximo] : texto) + Environment.NewLine + nota;
            if (observaciones.Length > 500)
                observaciones = nota[..500];
        }

        devolucion.ObservacionesInternas = observaciones;
    }

    /// <summary>
    /// H3-Q2: importe efectivamente cobrado por una línea de venta (producto), con los descuentos de línea y el
    /// descuento general prorrateado ya aplicados: <c>SubtotalFinal</c>, o <c>Subtotal</c> en líneas anteriores al
    /// prorrateo. Valuar la devolución con el precio de lista (<c>PrecioUnitario x Cantidad</c>) devolvía más de lo
    /// cobrado cuando la línea tenía descuento. Sin ningún subtotal persistido (dato muy antiguo) se usa el bruto,
    /// salvo descuento del 100 %. No incluye el recargo/ajuste del medio de pago, el envío ni los armados: eso es
    /// una regla de dinero aparte.
    /// </summary>
    /// <summary>
    /// H5-I: parte del recargo del medio de pago (IVA incluido) que corresponde a cada línea de producto: el recargo
    /// (total cobrado - lo que suman los ítems, truncado a pesos) se prorratea entre producto y servicios y, dentro de los
    /// productos, proporcionalmente a lo cobrado por línea (mayor resto en centavos: la suma es exacta).
    /// </summary>
    internal static decimal[] RecargoPorLinea(IReadOnlyList<decimal> cobradoPorLinea, decimal serviciosBruto, decimal totalVenta, ICriterioFiscal? criterio = null)
    {
        var productos = cobradoPorLinea.Sum();
        var bruto = productos + serviciosBruto;
        if (productos <= 0m || totalVenta <= 0m)
            return new decimal[cobradoPorLinea.Count];

        // Ajuste NETO del total cobrado respecto de lo que suman los ítems (con signo), igual que RecargoMedioPagoIva.Discriminar:
        // recargo o interés (+), descuento del medio de pago (−) y el truncado a pesos del total (los centavos de los ítems que el
        // total entero no cobra, siempre −). Así devolver todo reintegra EXACTAMENTE lo cobrado por los productos y nunca más
        // (antes, un total truncado de 999 sobre ítems de 999,99 reintegraba 999,99: +0,99 sobre Caja).
        // Un total con centavos (venta no truncada) no fue truncado: el ajuste es la diferencia exacta, sin recargo espurio.
        var neto = totalVenta - bruto;
        if (neto == 0m)
            return new decimal[cobradoPorLinea.Count];

        // P-02 / C5 (V2): el descuento del medio de pago se calculó solo sobre los productos, así que se les reintegra completo
        // (armados y envío no recibieron descuento ni se devuelven); con V1 se prorratea entre productos y servicios como siempre.
        var soloProductos = neto < 0m && (criterio ?? CriterioFiscalRegistry.Vigente).DescuentoDeMedioSoloSobreProductos;
        var parteProductos = serviciosBruto <= 0m || soloProductos
            ? Math.Abs(neto)
            : Math.Round(Math.Abs(neto) * productos / bruto, 2, MidpointRounding.AwayFromZero);
        // Un descuento nunca devuelve menos que cero por producto.
        if (neto < 0m)
            parteProductos = Math.Min(parteProductos, productos);

        var partes = (criterio ?? CriterioFiscalRegistry.Vigente).Prorratear(cobradoPorLinea, parteProductos);
        return neto > 0m ? partes : partes.Select(x => -x).ToArray();
    }

    internal static decimal ImporteCobradoDeLinea(int cantidad, decimal precioUnitario, decimal descuento, decimal subtotal, decimal subtotalFinal)
    {
        if (subtotalFinal > 0m) return subtotalFinal;
        if (subtotal > 0m) return subtotal;
        return descuento >= 100m ? 0m : cantidad * precioUnitario;
    }

    public async Task<Devolucion> ActualizarDevolucionAsync(Devolucion devolucion)
    {
        var existente = await ObtenerDevolucionAsync(devolucion.Id);
        if (existente == null)
        {
            throw new KeyNotFoundException($"Devolución con ID {devolucion.Id} no encontrada");
        }

        existente.Descripcion = devolucion.Descripcion;
        existente.ObservacionesInternas = devolucion.ObservacionesInternas;
        existente.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return existente;
    }

    public async Task<Devolucion> AprobarDevolucionAsync(int id, string aprobadoPor, byte[] rowVersion)
    {
        var devolucion = await ObtenerDevolucionAsync(id);
        if (devolucion == null)
        {
            throw new KeyNotFoundException($"Devolución con ID {id} no encontrada");
        }

        if (devolucion.Estado != EstadoDevolucion.Pendiente && devolucion.Estado != EstadoDevolucion.EnRevision)
        {
            throw new InvalidOperationException($"No se puede aprobar una devolución en estado {devolucion.Estado}");
        }

        if (rowVersion is null || rowVersion.Length == 0)
            throw new InvalidOperationException("Falta información de concurrencia (RowVersion). Recargá la devolución e intentá nuevamente.");

        // Concurrencia optimista
        _context.Entry(devolucion).Property(d => d.RowVersion).OriginalValue = rowVersion;

        // Idempotencia: evitar doble generación de nota de crédito cuando la resolución sí la requiere
        if (devolucion.TipoResolucion == TipoResolucionDevolucion.NotaCredito &&
            (devolucion.NotaCreditoGenerada || devolucion.NotaCredito != null ||
             await _context.NotasCredito.AnyAsync(nc => nc.DevolucionId == devolucion.Id && !nc.IsDeleted)))
        {
            throw new InvalidOperationException("La nota de crédito ya fue generada para esta devolución");
        }

        var hasAmbientTransaction = _context.Database.CurrentTransaction != null;
        await using var transaction = hasAmbientTransaction
            ? null
            : await _context.Database.BeginTransactionAsync();

        try
        {
            // FIN-DEV-P0: lock de la venta (el mismo de la cancelación y de crear/completar devolución) y
            // revalidación de su estado DENTRO de la transacción y ANTES de cambiar el estado de la devolución o
            // generar la nota de crédito. Cubre devoluciones pendientes históricas sobre ventas ya canceladas.
            var estadoVenta = await VentaConcurrencia.BloquearYObtenerEstadoAsync(_context, devolucion.VentaId);
            if (estadoVenta == null)
                throw new InvalidOperationException(
                    "No se puede aprobar la devolución: la venta asociada no existe o fue eliminada.");

            if (estadoVenta == EstadoVenta.Cancelada)
                throw new InvalidOperationException(
                    "No se puede aprobar la devolución: la venta asociada está cancelada.");

            if (!EstadoPermiteDevolucion(estadoVenta.Value))
                throw new InvalidOperationException($"No se puede aprobar la devolución. {MensajeVentaNoDevolvible}");

            await ValidarCreditoNoVigenteAsync(devolucion.VentaId, "aprobar");

            // P-02 / C13: UN solo instante para la aprobación y la emisión de la NC; los períodos imputan la devolución a
            // FechaAprobacion, así que no puede quedar un mes distinto al de NotaCredito.FechaEmision.
            var instanteAprobacion = DateTime.UtcNow;
            devolucion.Estado = EstadoDevolucion.Aprobada;
            devolucion.AprobadoPor = aprobadoPor;
            devolucion.FechaAprobacion = instanteAprobacion;
            devolucion.UpdatedAt = instanteAprobacion;

            NotaCredito? notaCredito = null;
            if (devolucion.TipoResolucion == TipoResolucionDevolucion.NotaCredito)
            {
                notaCredito = new NotaCredito
                {
                    DevolucionId = devolucion.Id,
                    ClienteId = devolucion.ClienteId,
                    NumeroNotaCredito = await GenerarNumeroNotaCreditoAsync(),
                    FechaEmision = instanteAprobacion,
                    MontoTotal = devolucion.TotalDevolucion,
                    Estado = EstadoNotaCredito.Vigente,
                    FechaVencimiento = DateTime.UtcNow.AddYears(1)
                };

                _context.NotasCredito.Add(notaCredito);
                devolucion.NotaCreditoGenerada = true;
            }
            else
            {
                devolucion.NotaCreditoGenerada = false;
            }

            await _context.SaveChangesAsync();

            if (notaCredito != null)
            {
                // Número definitivo desde el Id real (ver FormatearNumero) y columna
                // denormalizada: la FK del vínculo vive en NotaCredito.DevolucionId,
                // por lo que NotaCreditoId no se completa solo.
                notaCredito.NumeroNotaCredito = await FormatearNumeroAsync(TipoPrefijoNumeracion.NotaCreditoDevolucion, notaCredito.Id);
                devolucion.NotaCreditoId = notaCredito.Id;
                await _context.SaveChangesAsync();
            }

            if (transaction != null)
                await transaction.CommitAsync();

            _logger.LogInformation(
                "Devolución aprobada - Numero {Numero} - AprobadoPor {AprobadoPor} - Resolucion {Resolucion}",
                devolucion.NumeroDevolucion, aprobadoPor, devolucion.TipoResolucion);

            return devolucion;
        }
        catch (DbUpdateConcurrencyException)
        {
            if (transaction != null)
                await transaction.RollbackAsync();
            throw new InvalidOperationException("La devolución fue modificada por otro usuario. Recargá los datos e intentá nuevamente.");
        }
        catch
        {
            if (transaction != null)
                await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<Devolucion> RechazarDevolucionAsync(int id, string motivo, byte[] rowVersion)
    {
        var devolucion = await ObtenerDevolucionAsync(id);
        if (devolucion == null)
        {
            throw new KeyNotFoundException($"Devolución con ID {id} no encontrada");
        }

        if (devolucion.Estado == EstadoDevolucion.Completada)
            throw new InvalidOperationException("No se puede rechazar una devolución completada");

        if (rowVersion is null || rowVersion.Length == 0)
            throw new InvalidOperationException("Falta información de concurrencia (RowVersion). Recargá la devolución e intentá nuevamente.");

        _context.Entry(devolucion).Property(d => d.RowVersion).OriginalValue = rowVersion;

        // Si la devolución ya se aprobó con nota de crédito, el rechazo debe anularla;
        // con usos registrados no hay vuelta atrás (quedaría plata entregada sin respaldo).
        var notaCredito = await _context.NotasCredito
            .FirstOrDefaultAsync(nc => nc.DevolucionId == devolucion.Id && !nc.IsDeleted);
        if (notaCredito != null)
        {
            if (notaCredito.MontoUtilizado > 0)
                throw new InvalidOperationException(
                    $"No se puede rechazar: la nota de crédito {notaCredito.NumeroNotaCredito} ya registra usos por {notaCredito.MontoUtilizado:C2}.");

            notaCredito.Estado = EstadoNotaCredito.Cancelada;
            notaCredito.UpdatedAt = DateTime.UtcNow;
        }

        devolucion.Estado = EstadoDevolucion.Rechazada;
        devolucion.ObservacionesInternas = motivo;
        devolucion.UpdatedAt = DateTime.UtcNow;

        try
        {
            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "Devolución rechazada - Numero {Numero} - Motivo {Motivo} - NotaCreditoAnulada {NotaCredito}",
                devolucion.NumeroDevolucion, motivo, notaCredito?.NumeroNotaCredito ?? "-");

            return devolucion;
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new InvalidOperationException("La devolución fue modificada por otro usuario. Recargá los datos e intentá nuevamente.");
        }
    }

    public async Task<Devolucion> CancelarDevolucionAsync(int id, string motivo, byte[] rowVersion)
    {
        var devolucion = await ObtenerDevolucionAsync(id);
        if (devolucion == null)
        {
            throw new KeyNotFoundException($"Devolución con ID {id} no encontrada");
        }

        // Cancelar = anular una devolución cargada por error, antes de que genere
        // efectos (la NC nace al aprobar y el stock/caja se mueven al completar).
        if (devolucion.Estado != EstadoDevolucion.Pendiente && devolucion.Estado != EstadoDevolucion.EnRevision)
            throw new InvalidOperationException($"Solo se puede cancelar una devolución pendiente o en revisión (estado actual: {devolucion.Estado})");

        if (rowVersion is null || rowVersion.Length == 0)
            throw new InvalidOperationException("Falta información de concurrencia (RowVersion). Recargá la devolución e intentá nuevamente.");

        _context.Entry(devolucion).Property(d => d.RowVersion).OriginalValue = rowVersion;

        devolucion.Estado = EstadoDevolucion.Cancelada;
        devolucion.ObservacionesInternas = motivo;
        devolucion.UpdatedAt = DateTime.UtcNow;

        try
        {
            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "Devolución cancelada - Numero {Numero} - Motivo {Motivo}",
                devolucion.NumeroDevolucion, motivo);

            return devolucion;
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new InvalidOperationException("La devolución fue modificada por otro usuario. Recargá los datos e intentá nuevamente.");
        }
    }

    public async Task<Devolucion> CompletarDevolucionAsync(int id, byte[] rowVersion)
    {
        await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_context);

        var devolucion = await ObtenerDevolucionAsync(id);
        if (devolucion == null)
        {
            throw new KeyNotFoundException($"Devolución con ID {id} no encontrada");
        }

        if (devolucion.Estado != EstadoDevolucion.Aprobada)
        {
            throw new InvalidOperationException("Solo se pueden completar devoluciones aprobadas");
        }

        if (rowVersion is null || rowVersion.Length == 0)
            throw new InvalidOperationException("Falta información de concurrencia (RowVersion). Recargá la devolución e intentá nuevamente.");

        _context.Entry(devolucion).Property(d => d.RowVersion).OriginalValue = rowVersion;

        var hasAmbientTransaction = _context.Database.CurrentTransaction != null;
        await using var transaction = hasAmbientTransaction
            ? null
            : await _context.Database.BeginTransactionAsync();

        var usuario = _currentUserService.GetUsername();

        try
        {
            // FIN-DEV-P0 (H-DEV-3): lock de la venta (el mismo de la cancelación) y revalidación de su estado
            // DENTRO de la transacción y antes de cualquier escritura: ni el cambio de estado de la devolución,
            // ni el reintegro de stock, ni el cambio de unidades, ni el egreso de caja. Cubre también
            // devoluciones aprobadas históricas sobre ventas que ya se cancelaron.
            var estadoVenta = await VentaConcurrencia.BloquearYObtenerEstadoAsync(_context, devolucion.VentaId);
            if (estadoVenta == null)
                throw new InvalidOperationException(
                    "No se puede completar la devolución: la venta asociada no existe o fue eliminada.");

            if (estadoVenta == EstadoVenta.Cancelada)
                throw new InvalidOperationException(
                    "No se puede completar la devolución: la venta asociada está cancelada.");

            if (!EstadoPermiteDevolucion(estadoVenta.Value))
                throw new InvalidOperationException($"No se puede completar la devolución. {MensajeVentaNoDevolvible}");

            await ValidarCreditoNoVigenteAsync(devolucion.VentaId, "completar");

            // H-04: un reembolso en efectivo de una venta que no se cobró por caja (nota de crédito, crédito personal, cuenta
            // corriente) no tiene efectivo que devolver: se rechaza igual que al crearlo (antes quedaba «Completada» sin
            // egreso ni nota de crédito, y el cliente no recibía nada).
            if (devolucion.TipoResolucion == TipoResolucionDevolucion.ReembolsoDinero
                && !PermiteImpactoCaja(devolucion.Venta.TipoPago))
            {
                throw new InvalidOperationException(
                    "Esta venta no se cobró por caja: no admite reembolso en efectivo. Rechazá o cancelá esta devolución y resolvela con nota de crédito.");
            }

            // P13 bis: si Mercado Libre ya reingresó el stock de la venta, la devolución se completa sin volver a sumarlo. El resto queda igual.
            var stockDevueltoPorMercadoLibre = await MercadoLibreStockDevuelto.ExisteAsync(_context, devolucion.Venta);
            if (stockDevueltoPorMercadoLibre)
                DejarConstanciaDeStockYaDevuelto(devolucion, usuario);

            // Marcar como completada primero (misma transacción) para evitar doble procesamiento
            devolucion.Estado = EstadoDevolucion.Completada;
            devolucion.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            // Procesar stock según acción recomendada en cada detalle
            var referencia = devolucion.NumeroDevolucion; // H-02: el número ya lleva el prefijo configurado; antes salía "DEV-DEV-…"
            var lineasVenta = await ObtenerLineasVentaPorProductoAsync(devolucion.VentaId);

            var reintegros = devolucion.Detalles
                .Where(d => d.AccionRecomendada == AccionProducto.ReintegrarStock)
                .Select(d => (d.ProductoId, (decimal)d.Cantidad, (string?)referencia))
                .ToList();
            var costosReintegros = devolucion.Detalles
                .Where(d => d.AccionRecomendada == AccionProducto.ReintegrarStock)
                .Select(d => CostoDeReingreso(lineasVenta, d, referencia))
                .ToList();

            var cuarentenas = devolucion.Detalles
                .Where(d => d.AccionRecomendada == AccionProducto.Cuarentena)
                .Select(d => (d.ProductoId, (decimal)d.Cantidad, (string?)referencia))
                .ToList();
            var costosCuarentenas = devolucion.Detalles
                .Where(d => d.AccionRecomendada == AccionProducto.Cuarentena)
                .Select(d => CostoDeReingreso(lineasVenta, d, referencia))
                .ToList();

            if (reintegros.Count > 0 && !stockDevueltoPorMercadoLibre)
            {
                await _movimientoStockService.RegistrarEntradasAsync(
                    reintegros,
                    $"Reintegro por devolución {devolucion.NumeroDevolucion}",
                    usuario,
                    costos: costosReintegros);
            }

            if (cuarentenas.Count > 0 && !stockDevueltoPorMercadoLibre)
            {
                await _movimientoStockService.RegistrarEntradasAsync(
                    cuarentenas,
                    $"En cuarentena por devolución {devolucion.NumeroDevolucion}",
                    usuario,
                    costos: costosCuarentenas);
            }

            // Actualizar estado de unidades físicas según AccionRecomendada
            var lineasDeLaVenta = lineasVenta.SelectMany(g => g).Select(d => d.Id).ToHashSet();
            var detallesDevuelta = devolucion.Detalles
                .Where(d => d.ProductoUnidadId.HasValue &&
                            (d.AccionRecomendada == AccionProducto.ReintegrarStock ||
                             d.AccionRecomendada == AccionProducto.Cuarentena))
                .ToList();

            var detallesReparacion = devolucion.Detalles
                .Where(d => d.ProductoUnidadId.HasValue &&
                            d.AccionRecomendada == AccionProducto.Reparacion)
                .ToList();

            if (detallesDevuelta.Count > 0)
                await ActualizarEstadoUnidadDevolucionAsync(
                    detallesDevuelta, devolucion,
                    EstadoUnidad.Devuelta,
                    $"Devolución completada: {devolucion.NumeroDevolucion}",
                    usuario, lineasDeLaVenta, stockDevueltoPorMercadoLibre);

            if (detallesReparacion.Count > 0)
                await ActualizarEstadoUnidadDevolucionAsync(
                    detallesReparacion, devolucion,
                    EstadoUnidad.EnReparacion,
                    $"Reparación iniciada por devolución: {devolucion.NumeroDevolucion}",
                    usuario, lineasDeLaVenta, stockDevueltoPorMercadoLibre);

            var detallesDescarte = devolucion.Detalles
                .Where(d => d.ProductoUnidadId.HasValue &&
                            d.AccionRecomendada == AccionProducto.Descarte)
                .ToList();

            if (detallesDescarte.Count > 0)
                await ActualizarEstadoUnidadDevolucionAsync(
                    detallesDescarte, devolucion,
                    EstadoUnidad.Baja,
                    $"Unidad dada de baja por devolución descartada: {devolucion.NumeroDevolucion}",
                    usuario, lineasDeLaVenta, stockDevueltoPorMercadoLibre);

            var detallesDevolverProveedor = devolucion.Detalles
                .Where(d => d.ProductoUnidadId.HasValue &&
                            d.AccionRecomendada == AccionProducto.DevolverProveedor)
                .ToList();

            if (detallesDevolverProveedor.Count > 0)
                await ActualizarEstadoUnidadDevolucionAsync(
                    detallesDevolverProveedor, devolucion,
                    EstadoUnidad.Devuelta,
                    $"Unidad devuelta para gestión con proveedor: {devolucion.NumeroDevolucion}",
                    usuario, lineasDeLaVenta, stockDevueltoPorMercadoLibre);

            // H-04: el reembolso en efectivo siempre sale de la caja abierta, también en devoluciones creadas antes de esta regla
            // con la marca apagada (las ventas no cobradas por caja ya se rechazaron más arriba).
            var egresoObligatorio = devolucion.TipoResolucion == TipoResolucionDevolucion.ReembolsoDinero;
            if (egresoObligatorio)
            {
                devolucion.RegistrarEgresoCaja = true;
                await _context.SaveChangesAsync();
                if (_cajaService == null)
                    throw new InvalidOperationException("No hay servicio de caja configurado para registrar el reembolso.");

                // Etapa 2 (decisión 5): lo que la venta cobró en dólares billete se devuelve en dólares, a la cotización con que entró; el resto,
                // en pesos. Sin dólares recibidos es el reembolso en pesos de siempre. Se calcula bajo el lock de la venta tomado arriba.
                var enDolares = await Moneda.ReembolsoDolares.CalcularAsync(
                    _context, devolucion.VentaId, devolucion.Id, devolucion.TotalDevolucion);
                var pesos = devolucion.TotalDevolucion - (enDolares?.EquivalentePesos ?? 0m);
                // Sin parte en dólares, la caja valida el importe como siempre (un reembolso de $0 se rechaza); solo se omite el egreso en
                // pesos cuando los dólares cubren todo el reembolso.
                if (pesos > 0m || enDolares is null)
                {
                    await _cajaService.RegistrarMovimientoDevolucionAsync(
                        devolucion.Id,
                        devolucion.VentaId,
                        devolucion.Venta.Numero,
                        devolucion.NumeroDevolucion,
                        pesos,
                        usuario);
                }

                if (enDolares is not null)
                {
                    if (_cajaDolares is null)
                        throw new InvalidOperationException(
                            "La venta se cobró en dólares billete y la caja en dólares no está disponible en esta instalación: no se puede devolver en la moneda pagada.");
                    var apertura = await _cajaService.ObtenerAperturaActivaParaUsuarioAsync(usuario)
                        ?? throw new InvalidOperationException("No hay una caja abierta para registrar el reembolso.");
                    await _cajaDolares.ReembolsarDevolucionAsync(apertura.Id, devolucion.Id, devolucion.NumeroDevolucion,
                        devolucion.VentaId, devolucion.Venta.Numero, enDolares, usuario);
                }
            }

            if (transaction != null)
                await transaction.CommitAsync();

            _logger.LogInformation(
                "Devolución completada - Numero {Numero} - StockReintegrado {Reintegros} - Cuarentenas {Cuarentenas} - YaReingresadoPorMercadoLibre {YaReingresado}",
                devolucion.NumeroDevolucion, reintegros.Count, cuarentenas.Count, stockDevueltoPorMercadoLibre);

            return devolucion;
        }
        catch (DbUpdateConcurrencyException)
        {
            if (transaction != null)
                await transaction.RollbackAsync();
            throw new InvalidOperationException("La devolución fue modificada por otro usuario. Recargá los datos e intentá nuevamente.");
        }
        catch
        {
            if (transaction != null)
                await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<string> GenerarNumeroDevolucionAsync()
    {
        var ultimaDevolucion = await _context.Devoluciones
            .AsNoTracking()
            .OrderByDescending(d => d.Id)
            .FirstOrDefaultAsync();

        int siguiente = (ultimaDevolucion?.Id ?? 0) + 1;
        return await FormatearNumeroAsync(TipoPrefijoNumeracion.Devolucion, siguiente);
    }

    // Los números definitivos se derivan del Id real después del insert; los
    // generadores MAX(Id)+1 solo dan un valor provisorio (dos creaciones
    // concurrentes leen el mismo MAX y no hay índice único que lo frene).
    private async Task<string> FormatearNumeroAsync(TipoPrefijoNumeracion tipo, int id) =>
        FormatearNumero(await PrefijosNumeracion.ObtenerAsync(_context, tipo), id);

    private static string FormatearNumero(string prefijo, int id) =>
        $"{prefijo}-{DateTime.UtcNow:yyyyMM}-{id:D6}";

    // Solo se devuelve lo que se vendió: una venta confirmada (con stock descontado e ingreso en caja), facturada o entregada.
    // Una cotización, un presupuesto o una venta pendiente de requisitos/financiación nunca movió stock ni caja: devolverla
    // reingresaría stock inexistente y registraría un reembolso sin cobro.
    private const string MensajeVentaNoDevolvible = "Solo se pueden registrar devoluciones sobre ventas confirmadas, facturadas o entregadas.";

    private static bool EstadoPermiteDevolucion(EstadoVenta estado) =>
        estado is EstadoVenta.Confirmada or EstadoVenta.Facturada or EstadoVenta.Entregada;

    public async Task<bool> PuedeDevolverVentaAsync(int ventaId)
    {
        var venta = await _context.Ventas
            .AsNoTracking()
            .Where(v => v.Id == ventaId && !v.IsDeleted)
            .Select(v => new { v.Estado, v.FechaVenta })
            .FirstOrDefaultAsync();
        if (venta == null || !EstadoPermiteDevolucion(venta.Estado)) return false;

        return (DateTime.UtcNow - venta.FechaVenta).Days <= DiasLimiteDevolucion;
    }

    private sealed record LineaValuacion(int ProductoId, int Cantidad, decimal PrecioUnitario, decimal Descuento, decimal Subtotal, decimal SubtotalFinal, decimal ArmadoSubtotal, int? ProductoUnidadId);

    private async Task<List<LineaValuacion>> ObtenerLineasValuacionAsync(int ventaId)
        => await _context.VentaDetalles
            .Where(vd => vd.VentaId == ventaId && !vd.IsDeleted)
            .Select(vd => new LineaValuacion(vd.ProductoId, vd.Cantidad, vd.PrecioUnitario, vd.Descuento, vd.Subtotal, vd.SubtotalFinal, vd.ArmadoSubtotal, vd.ProductoUnidadId))
            .ToListAsync();

    /// <summary>
    /// H5-I: lo cobrado por línea incluye su parte proporcional del recargo del medio de pago (con su IVA), de modo que devolver
    /// todas las líneas reintegre exactamente lo cobrado por los productos. Armados y envío no se devuelven (regla vigente): su
    /// parte del recargo tampoco. Devuelve el bruto de esos servicios.
    /// </summary>
    private async Task<decimal> ObtenerServiciosBrutoAsync(int ventaId, IReadOnlyList<LineaValuacion> lineas)
    {
        var envioIncluido = await _context.VentaEnvios
            .Where(e => e.VentaId == ventaId && !e.IsDeleted && e.IncluidoEnTotal)
            .Select(e => (decimal?)e.CostoEnvio)
            .FirstOrDefaultAsync();
        return lineas.Sum(x => x.ArmadoSubtotal) + VentaMontos.NormalizarImporteEnvio(envioIncluido);
    }

    private static List<DevolucionValuacionProducto> ValuarProductos(IReadOnlyList<LineaValuacion> lineas, decimal serviciosBruto, Venta venta)
    {
        var cobradoPorLinea = lineas
            .Select(x => ImporteCobradoDeLinea(x.Cantidad, x.PrecioUnitario, x.Descuento, x.Subtotal, x.SubtotalFinal))
            .ToList();
        var ajustePorLinea = RecargoPorLinea(cobradoPorLinea, serviciosBruto, venta.Total, CriterioFiscalRegistry.Resolver(venta));

        return lineas
            .Select((vd, i) => (Linea: vd, Cobrado: cobradoPorLinea[i], Ajuste: ajustePorLinea[i]))
            .GroupBy(x => x.Linea.ProductoId)
            .Select(g =>
            {
                var lista = g.Sum(x => x.Linea.Cantidad * x.Linea.PrecioUnitario);
                var cobrado = g.Sum(x => x.Cobrado);
                var ajuste = g.Sum(x => x.Ajuste);
                return new DevolucionValuacionProducto(g.Key, g.Sum(x => x.Linea.Cantidad), lista, lista - cobrado, ajuste, cobrado + ajuste);
            })
            .ToList();
    }

    /// <summary>
    /// Importe que se reintegra por <paramref name="cantidad"/> unidades de un producto: precio unitario reintegrable x cantidad con
    /// tope en el remanente; la devolución que agota las unidades reintegra exactamente el remanente (sin centavos de redondeo).
    /// </summary>
    internal static decimal SubtotalDevolucion(int cantidad, int disponible, DevolucionValuacionProducto valuacion, decimal importeYaDevuelto)
    {
        var remanente = Math.Max(0m, valuacion.TotalReintegrable - importeYaDevuelto);
        return cantidad == disponible
            ? remanente
            : Math.Min(cantidad * valuacion.PrecioUnitarioReintegrable, remanente);
    }

    public async Task<IReadOnlyList<DevolucionPreviewProducto>> ObtenerPreviewDevolucionAsync(int ventaId)
    {
        var venta = await _context.Ventas.AsNoTracking().FirstOrDefaultAsync(v => v.Id == ventaId && !v.IsDeleted);
        if (venta == null) return Array.Empty<DevolucionPreviewProducto>();

        var lineas = await ObtenerLineasValuacionAsync(ventaId);
        var valuaciones = ValuarProductos(lineas, await ObtenerServiciosBrutoAsync(ventaId, lineas), venta);
        var devuelto = await _context.DevolucionDetalles
            .AsNoTracking()
            .Where(dd => !dd.IsDeleted)
            .Join(
                _context.Devoluciones.Where(d => !d.IsDeleted && d.VentaId == ventaId
                    && d.Estado != EstadoDevolucion.Rechazada && d.Estado != EstadoDevolucion.Cancelada),
                dd => dd.DevolucionId, d => d.Id,
                (dd, d) => new { dd.ProductoId, dd.Cantidad, dd.Subtotal })
            .GroupBy(x => x.ProductoId)
            .Select(g => new { ProductoId = g.Key, Cantidad = g.Sum(x => x.Cantidad), Importe = g.Sum(x => x.Subtotal) })
            .ToDictionaryAsync(x => x.ProductoId, x => (Cantidad: (int)x.Cantidad, x.Importe));

        return valuaciones.Select(v =>
        {
            var (yaDevuelto, importe) = devuelto.TryGetValue(v.ProductoId, out var d) ? d : (0, 0m);
            var disponible = Math.Max(0, v.CantidadVendida - yaDevuelto);
            return new DevolucionPreviewProducto(v, disponible, Math.Max(0m, v.TotalReintegrable - importe));
        }).ToList();
    }

    public async Task<Dictionary<int, int>> ObtenerCantidadesDevueltasPorProductoAsync(int ventaId)
    {
        return await _context.DevolucionDetalles
            .AsNoTracking()
            .Where(dd => !dd.IsDeleted)
            .Join(
                _context.Devoluciones.Where(d => !d.IsDeleted && d.VentaId == ventaId
                    && d.Estado != EstadoDevolucion.Rechazada && d.Estado != EstadoDevolucion.Cancelada),
                dd => dd.DevolucionId,
                d => d.Id,
                (dd, d) => new { dd.ProductoId, dd.Cantidad })
            .GroupBy(x => x.ProductoId)
            .Select(g => new { ProductoId = g.Key, Cantidad = g.Sum(x => x.Cantidad) })
            .ToDictionaryAsync(x => x.ProductoId, x => (int)x.Cantidad);
    }

    public async Task<int> ObtenerDiasDesdeVentaAsync(int ventaId)
    {
        var venta = await _context.Ventas
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == ventaId && !v.IsDeleted);
        if (venta == null) return int.MaxValue;

        return (DateTime.UtcNow - venta.FechaVenta).Days;
    }

    private async Task ActualizarEstadoUnidadDevolucionAsync(
        List<DevolucionDetalle> detalles,
        Devolucion devolucion,
        EstadoUnidad estadoDestino,
        string motivo,
        string usuario,
        IReadOnlySet<int> lineasDeLaVenta,
        bool stockDevueltoPorMercadoLibre)
    {
        var unidadIds = detalles.Select(d => d.ProductoUnidadId!.Value).ToList();
        var unidades = await _context.ProductoUnidades
            .Where(u => unidadIds.Contains(u.Id) && !u.IsDeleted)
            .ToListAsync();

        foreach (var detalle in detalles)
        {
            var unidad = unidades.FirstOrDefault(u => u.Id == detalle.ProductoUnidadId!.Value);
            if (unidad == null) continue;

            // Un reclamo de Mercado Libre ya la dejó disponible. Si después se vendió, es de otra venta y no se toca.
            var yaDisponible = stockDevueltoPorMercadoLibre && unidad.Estado == EstadoUnidad.EnStock && detalle.AccionRecomendada == AccionProducto.ReintegrarStock;
            var deOtraVenta = unidad.VentaDetalleId.HasValue && !lineasDeLaVenta.Contains(unidad.VentaDetalleId.Value);
            if (yaDisponible || deOtraVenta)
            {
                _logger.LogWarning(
                    "Devolución {Numero}: la unidad {UnidadId} no cambia de estado ({Estado}, línea de venta {VentaDetalleId})",
                    devolucion.NumeroDevolucion, unidad.Id, unidad.Estado, unidad.VentaDetalleId);
                continue;
            }

            var estadoAnterior = unidad.Estado;
            unidad.Estado = estadoDestino;
            unidad.UpdatedAt = DateTime.UtcNow;

            _context.ProductoUnidadMovimientos.Add(new ProductoUnidadMovimiento
            {
                ProductoUnidadId = unidad.Id,
                EstadoAnterior = estadoAnterior,
                EstadoNuevo = estadoDestino,
                Motivo = motivo,
                OrigenReferencia = $"Devolucion:{devolucion.Id}",
                UsuarioResponsable = usuario,
                FechaCambio = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Unidades físicas marcadas como {Estado} - Devolucion {Numero} - Unidades {Cantidad}",
            estadoDestino, devolucion.NumeroDevolucion, detalles.Count);
    }

    /// <summary>
    /// Completar sin sumar stock tiene que poder explicarse: queda en las observaciones de la devolución y en la auditoría, en el mismo guardado.
    /// Mercado Libre reingresó la venta entera, así que lo que no vuelve a la venta (reparación, descarte, proveedor) sigue contado: se avisa.
    /// </summary>
    private void DejarConstanciaDeStockYaDevuelto(Devolucion devolucion, string usuario)
    {
        var siguenContadas = devolucion.Detalles
            .Where(d => d.AccionRecomendada is not (AccionProducto.ReintegrarStock or AccionProducto.Cuarentena))
            .Sum(d => d.Cantidad);
        AgregarConstancia(devolucion,
            "[Stock] Mercado Libre ya había reingresado el stock de esta venta: no se sumó otra vez." +
            (siguenContadas > 0 ? $" Unidades en reparación, descarte o proveedor que siguen contadas en el stock: {siguenContadas}." : ""));

        _auditoria?.AgregarEvento("Devoluciones", "CompletarDevolucion", $"Devolucion:{devolucion.Id}",
            $"Numero={devolucion.NumeroDevolucion}; Venta={devolucion.Venta.Numero}; Usuario={usuario}; " +
            $"Stock=ya reingresado por Mercado Libre, no se suma otra vez; SiguenContadas={siguenContadas}");
    }

    private async Task<ILookup<int, VentaDetalle>> ObtenerLineasVentaPorProductoAsync(int ventaId) =>
        (await _context.VentaDetalles
            .AsNoTracking()
            .Where(d => d.VentaId == ventaId && !d.IsDeleted)
            .ToListAsync())
        .ToLookup(d => d.ProductoId);

    /// <summary>Costo con el que vuelve al stock lo devuelto: el mismo que usa la rentabilidad.</summary>
    private static MovimientoStockCostoLinea CostoDeReingreso(
        ILookup<int, VentaDetalle> lineasVenta, DevolucionDetalle detalle, string? referencia) =>
        VentasNetas.CostoDeDevolucion(lineasVenta[detalle.ProductoId], detalle.Cantidad)
            .ComoLineaDeMovimiento(detalle.ProductoId, detalle.Cantidad, referencia);

    #endregion

    #region Detalles de Devolución

    public async Task<List<DevolucionDetalle>> ObtenerDetallesDevolucionAsync(int devolucionId)
    {
        return await _context.DevolucionDetalles
            .AsNoTracking()
            .Include(dd => dd.Producto)
            .Include(dd => dd.Garantia)
            .Where(dd =>
                dd.DevolucionId == devolucionId &&
                !dd.IsDeleted &&
                dd.Producto != null &&
                !dd.Producto.IsDeleted)
            .ToListAsync();
    }

    public async Task<DevolucionDetalle> AgregarDetalleAsync(DevolucionDetalle detalle)
    {
        detalle.Subtotal = detalle.Cantidad * detalle.PrecioUnitario;
        _context.DevolucionDetalles.Add(detalle);
        await _context.SaveChangesAsync();

        // Actualizar total de la devolución
        var devolucion = await _context.Devoluciones
            .FirstOrDefaultAsync(d => d.Id == detalle.DevolucionId && !d.IsDeleted);
        if (devolucion != null)
        {
            devolucion.TotalDevolucion = await _context.DevolucionDetalles
                .Where(dd => dd.DevolucionId == detalle.DevolucionId && !dd.IsDeleted)
                .SumAsync(dd => dd.Subtotal);
            await _context.SaveChangesAsync();
        }

        return detalle;
    }

    public async Task<DevolucionDetalle> ActualizarEstadoProductoAsync(int detalleId, EstadoProductoDevuelto estado, AccionProducto accion)
    {
        var detalle = await _context.DevolucionDetalles
            .FirstOrDefaultAsync(d => d.Id == detalleId && !d.IsDeleted);
        if (detalle == null)
        {
            throw new KeyNotFoundException($"Detalle con ID {detalleId} no encontrado");
        }

        detalle.EstadoProducto = estado;
        detalle.AccionRecomendada = accion;
        detalle.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return detalle;
    }

    public async Task<bool> VerificarAccesoriosAsync(int detalleId, bool completos, string? faltantes)
    {
        var detalle = await _context.DevolucionDetalles
            .FirstOrDefaultAsync(d => d.Id == detalleId && !d.IsDeleted);
        if (detalle == null) return false;

        detalle.AccesoriosCompletos = completos;
        detalle.AccesoriosFaltantes = faltantes;
        detalle.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return true;
    }

    #endregion

    #region Garantías

    public async Task<List<Garantia>> ObtenerTodasGarantiasAsync()
    {
        return await _context.Garantias
            .AsNoTracking()
            .Include(g => g.Cliente)
            .Include(g => g.Producto)
            .Where(g =>
                !g.IsDeleted &&
                g.Cliente != null &&
                g.Producto != null &&
                !g.Producto.IsDeleted)
            .OrderByDescending(g => g.FechaInicio)
            .ToListAsync();
    }

    public async Task<List<Garantia>> ObtenerGarantiasVigentesAsync()
    {
        var hoy = DateTime.UtcNow;
        return await _context.Garantias
            .AsNoTracking()
            .Include(g => g.Cliente)
            .Include(g => g.Producto)
            .Where(g => !g.IsDeleted &&
                       g.Cliente != null &&
                       g.Producto != null &&
                       !g.Producto.IsDeleted &&
                       g.Estado == EstadoGarantia.Vigente &&
                       g.FechaVencimiento >= hoy)
            .OrderBy(g => g.FechaVencimiento)
            .ToListAsync();
    }

    public async Task<List<Garantia>> ObtenerGarantiasPorClienteAsync(int clienteId)
    {
        return await _context.Garantias
            .AsNoTracking()
            .Include(g => g.Producto)
            .Where(g =>
                g.ClienteId == clienteId &&
                !g.IsDeleted &&
                g.Cliente != null &&
                g.Producto != null &&
                !g.Producto.IsDeleted)
            .OrderByDescending(g => g.FechaInicio)
            .ToListAsync();
    }

    public async Task<Garantia?> ObtenerGarantiaAsync(int id)
    {
        return await _context.Garantias
            .Include(g => g.Cliente)
            .Include(g => g.Producto)
            .Include(g => g.VentaDetalle)
            .FirstOrDefaultAsync(g =>
                g.Id == id &&
                !g.IsDeleted &&
                g.Cliente != null &&
                g.Producto != null &&
                !g.Producto.IsDeleted);
    }

    public async Task<Garantia?> ObtenerGarantiaPorNumeroAsync(string numeroGarantia)
    {
        return await _context.Garantias
            .AsNoTracking()
            .Include(g => g.Cliente)
            .Include(g => g.Producto)
            .FirstOrDefaultAsync(g =>
                g.NumeroGarantia == numeroGarantia &&
                !g.IsDeleted &&
                g.Cliente != null &&
                g.Producto != null &&
                !g.Producto.IsDeleted);
    }

    public async Task<Garantia> CrearGarantiaAsync(Garantia garantia)
    {
        garantia.NumeroGarantia = await GenerarNumeroGarantiaAsync();
        garantia.FechaVencimiento = garantia.FechaInicio.AddMonths(garantia.MesesGarantia);
        garantia.Estado = EstadoGarantia.Vigente;

        _context.Garantias.Add(garantia);
        await _context.SaveChangesAsync();

        garantia.NumeroGarantia = await FormatearNumeroAsync(TipoPrefijoNumeracion.Garantia, garantia.Id);
        await _context.SaveChangesAsync();
        return garantia;
    }

    public async Task<Garantia> ActualizarGarantiaAsync(Garantia garantia)
    {
        var existente = await ObtenerGarantiaAsync(garantia.Id);
        if (existente == null)
        {
            throw new KeyNotFoundException($"Garantía con ID {garantia.Id} no encontrada");
        }

        existente.Estado = garantia.Estado;
        existente.ObservacionesActivacion = garantia.ObservacionesActivacion;
        existente.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return existente;
    }

    public async Task<bool> ValidarGarantiaVigenteAsync(int garantiaId)
    {
        var garantia = await ObtenerGarantiaAsync(garantiaId);
        if (garantia == null) return false;

        return garantia.Estado == EstadoGarantia.Vigente &&
               garantia.FechaVencimiento >= DateTime.UtcNow;
    }

    public async Task<List<Garantia>> ObtenerGarantiasProximasVencerAsync(int dias = 30)
    {
        var hoy = DateTime.UtcNow;
        var fechaLimite = hoy.AddDays(dias);

        return await _context.Garantias
            .AsNoTracking()
            .Include(g => g.Cliente)
            .Include(g => g.Producto)
            .Where(g => !g.IsDeleted &&
                       g.Cliente != null &&
                       g.Producto != null &&
                       !g.Producto.IsDeleted &&
                       g.Estado == EstadoGarantia.Vigente &&
                       g.FechaVencimiento >= hoy &&
                       g.FechaVencimiento <= fechaLimite)
            .OrderBy(g => g.FechaVencimiento)
            .ToListAsync();
    }

    public async Task<string> GenerarNumeroGarantiaAsync()
    {
        var ultimaGarantia = await _context.Garantias
            .AsNoTracking()
            .OrderByDescending(g => g.Id)
            .FirstOrDefaultAsync();

        int siguiente = (ultimaGarantia?.Id ?? 0) + 1;
        return $"GAR-{DateTime.UtcNow:yyyyMM}-{siguiente:D6}";
    }

    #endregion

    #region RMAs

    public async Task<List<RMA>> ObtenerTodosRMAsAsync()
    {
        return await _context.RMAs
            .AsNoTracking()
            .Include(r => r.Proveedor)
            .Include(r => r.Devolucion).ThenInclude(d => d.Cliente)
            .Where(r =>
                !r.IsDeleted &&
                r.Devolucion != null &&
                !r.Devolucion.IsDeleted &&
                r.Devolucion.Cliente != null)
            .OrderByDescending(r => r.FechaSolicitud)
            .ToListAsync();
    }

    public async Task<List<RMA>> ObtenerRMAsPorEstadoAsync(EstadoRMA estado)
    {
        return await _context.RMAs
            .AsNoTracking()
            .Include(r => r.Proveedor)
            .Include(r => r.Devolucion)
            .Where(r =>
                r.Estado == estado &&
                !r.IsDeleted &&
                r.Devolucion != null &&
                !r.Devolucion.IsDeleted &&
                r.Devolucion.Cliente != null)
            .OrderByDescending(r => r.FechaSolicitud)
            .ToListAsync();
    }

    public async Task<List<RMA>> ObtenerRMAsPorProveedorAsync(int proveedorId)
    {
        return await _context.RMAs
            .AsNoTracking()
            .Include(r => r.Devolucion).ThenInclude(d => d.Cliente)
            .Where(r =>
                r.ProveedorId == proveedorId &&
                !r.IsDeleted &&
                r.Devolucion != null &&
                !r.Devolucion.IsDeleted &&
                r.Devolucion.Cliente != null)
            .OrderByDescending(r => r.FechaSolicitud)
            .ToListAsync();
    }

    public async Task<RMA?> ObtenerRMAAsync(int id)
    {
        return await _context.RMAs
            .Include(r => r.Proveedor)
            .Include(r => r.Devolucion).ThenInclude(d => d.Cliente)
            .Include(r => r.Devolucion)
                .ThenInclude(d => d.Detalles.Where(dd =>
                    !dd.IsDeleted &&
                    dd.Producto != null &&
                    !dd.Producto.IsDeleted))
                .ThenInclude(dd => dd.Producto)
            .FirstOrDefaultAsync(r =>
                r.Id == id &&
                !r.IsDeleted &&
                r.Devolucion != null &&
                !r.Devolucion.IsDeleted &&
                r.Devolucion.Cliente != null);
    }

    public async Task<RMA?> ObtenerRMAPorNumeroAsync(string numeroRMA)
    {
        return await _context.RMAs
            .AsNoTracking()
            .Include(r => r.Proveedor)
            .Include(r => r.Devolucion)
            .FirstOrDefaultAsync(r =>
                r.NumeroRMA == numeroRMA &&
                !r.IsDeleted &&
                r.Devolucion != null &&
                !r.Devolucion.IsDeleted &&
                r.Devolucion.Cliente != null);
    }

    public async Task<RMA> CrearRMAAsync(RMA rma, byte[] devolucionRowVersion)
    {
        if (devolucionRowVersion is null || devolucionRowVersion.Length == 0)
            throw new InvalidOperationException("Falta información de concurrencia (RowVersion). Recargá la devolución e intentá nuevamente.");

        var devolucion = await _context.Devoluciones
            .FirstOrDefaultAsync(d => d.Id == rma.DevolucionId && !d.IsDeleted);

        if (devolucion == null)
            throw new InvalidOperationException("Devolución no encontrada");

        if (devolucion.Estado != EstadoDevolucion.Aprobada)
            throw new InvalidOperationException("Solo se puede crear RMA para devoluciones aprobadas");

        if (devolucion.RequiereRMA || await _context.RMAs.AnyAsync(x => x.DevolucionId == devolucion.Id && !x.IsDeleted))
            throw new InvalidOperationException("Esta devolución ya tiene un RMA asociado");

        _context.Entry(devolucion).Property(d => d.RowVersion).OriginalValue = devolucionRowVersion;

        var hasAmbientTransaction = _context.Database.CurrentTransaction != null;
        await using var transaction = hasAmbientTransaction
            ? null
            : await _context.Database.BeginTransactionAsync();

        try
        {
            rma.NumeroRMA = await GenerarNumeroRMAAsync();
            rma.Estado = EstadoRMA.Pendiente;

            _context.RMAs.Add(rma);

            devolucion.RequiereRMA = true;
            devolucion.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            // El Id del RMA recién existe tras el insert; asignarlo antes dejaba RMAId=0.
            rma.NumeroRMA = FormatearNumero("RMA", rma.Id);
            devolucion.RMAId = rma.Id;
            await _context.SaveChangesAsync();

            if (transaction != null)
                await transaction.CommitAsync();

            _logger.LogInformation(
                "RMA creado - Numero {NumeroRMA} - Devolucion {DevolucionId}",
                rma.NumeroRMA, rma.DevolucionId);

            return rma;
        }
        catch (DbUpdateConcurrencyException)
        {
            if (transaction != null)
                await transaction.RollbackAsync();
            throw new InvalidOperationException("La devolución fue modificada por otro usuario. Recargá los datos e intentá nuevamente.");
        }
        catch
        {
            if (transaction != null)
                await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<RMA> ActualizarRMAAsync(RMA rma)
    {
        var existente = await ObtenerRMAAsync(rma.Id);
        if (existente == null)
        {
            throw new KeyNotFoundException($"RMA con ID {rma.Id} no encontrado");
        }

        existente.ObservacionesProveedor = rma.ObservacionesProveedor;
        existente.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return existente;
    }

    public async Task<RMA> AprobarRMAProveedorAsync(int rmaId, string numeroRMAProveedor)
    {
        var rma = await ObtenerRMAAsync(rmaId);
        if (rma == null)
        {
            throw new KeyNotFoundException($"RMA con ID {rmaId} no encontrado");
        }

        rma.Estado = EstadoRMA.AprobadoProveedor;
        rma.FechaAprobacion = DateTime.UtcNow;
        rma.NumeroRMAProveedor = numeroRMAProveedor;
        rma.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "RMA aprobado por proveedor - Id {RMAId} - NumeroRMAProveedor {NumeroRMAProveedor}",
            rmaId, numeroRMAProveedor);

        return rma;
    }

    public async Task<RMA> RegistrarEnvioRMAAsync(int rmaId, string numeroGuia)
    {
        var rma = await ObtenerRMAAsync(rmaId);
        if (rma == null)
        {
            throw new KeyNotFoundException($"RMA con ID {rmaId} no encontrado");
        }

        rma.Estado = EstadoRMA.EnTransito;
        rma.FechaEnvio = DateTime.UtcNow;
        rma.NumeroGuiaEnvio = numeroGuia;
        rma.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "RMA enviado a proveedor - Id {RMAId} - Guia {NumeroGuia}",
            rmaId, numeroGuia);

        return rma;
    }

    public async Task<RMA> RegistrarRecepcionProveedorAsync(int rmaId)
    {
        var rma = await ObtenerRMAAsync(rmaId);
        if (rma == null)
        {
            throw new KeyNotFoundException($"RMA con ID {rmaId} no encontrado");
        }

        rma.Estado = EstadoRMA.RecibidoProveedor;
        rma.FechaRecepcionProveedor = DateTime.UtcNow;
        rma.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        _logger.LogInformation("RMA recibido por proveedor - Id {RMAId}", rmaId);

        return rma;
    }

    public async Task<RMA> ResolverRMAAsync(int rmaId, TipoResolucionRMA tipoResolucion, decimal? montoReembolso, string detalleResolucion)
    {
        var rma = await ObtenerRMAAsync(rmaId);
        if (rma == null)
        {
            throw new KeyNotFoundException($"RMA con ID {rmaId} no encontrado");
        }

        rma.Estado = EstadoRMA.Resuelto;
        rma.TipoResolucion = tipoResolucion;
        rma.FechaResolucion = DateTime.UtcNow;
        rma.MontoReembolso = montoReembolso;
        rma.DetalleResolucion = detalleResolucion;
        rma.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "RMA resuelto - Id {RMAId} - Resolucion {TipoResolucion} - Monto {MontoReembolso}",
            rmaId, tipoResolucion, montoReembolso);

        return rma;
    }

    public async Task<string> GenerarNumeroRMAAsync()
    {
        var ultimoRMA = await _context.RMAs
            .OrderByDescending(r => r.Id)
            .FirstOrDefaultAsync();

        int siguiente = (ultimoRMA?.Id ?? 0) + 1;
        return $"RMA-{DateTime.UtcNow:yyyyMM}-{siguiente:D6}";
    }

    #endregion

    #region Notas de Crédito

    public async Task<List<NotaCredito>> ObtenerTodasNotasCreditoAsync()
    {
        return await _context.NotasCredito
            .AsNoTracking()
            .Include(nc => nc.Cliente)
            .Include(nc => nc.Devolucion)
            .Where(nc =>
                !nc.IsDeleted &&
                nc.Cliente != null &&
                (nc.Devolucion == null || !nc.Devolucion.IsDeleted))
            .OrderByDescending(nc => nc.FechaEmision)
            .ToListAsync();
    }

    public async Task<List<NotaCredito>> ObtenerNotasCreditoPorClienteAsync(int clienteId)
    {
        return await _context.NotasCredito
            .AsNoTracking()
            .Include(nc => nc.Devolucion)
            .Where(nc =>
                nc.ClienteId == clienteId &&
                !nc.IsDeleted &&
                nc.Cliente != null &&
                (nc.Devolucion == null || !nc.Devolucion.IsDeleted))
            .OrderByDescending(nc => nc.FechaEmision)
            .ToListAsync();
    }

    public async Task<List<NotaCredito>> ObtenerNotasCreditoVigentesAsync(int clienteId)
    {
        var hoy = DateTime.UtcNow;
        return await _context.NotasCredito
            .AsNoTracking()
            .Where(nc => nc.ClienteId == clienteId &&
                        !nc.IsDeleted &&
                        nc.Cliente != null &&
                        // MontoDisponible es propiedad computada no mapeada: usarla acá
                        // no traduce a SQL y la query explota en runtime.
                        (nc.MontoTotal - nc.MontoUtilizado) > 0 &&
                        (nc.FechaVencimiento == null || nc.FechaVencimiento >= hoy) &&
                        (nc.Estado == EstadoNotaCredito.Vigente ||
                         nc.Estado == EstadoNotaCredito.UtilizadaParcialmente))
            .OrderBy(nc => nc.FechaEmision)
            .ToListAsync();
    }

    public async Task<NotaCredito?> ObtenerNotaCreditoAsync(int id)
    {
        return await _context.NotasCredito
            .Include(nc => nc.Cliente)
            .Include(nc => nc.Devolucion)
            .FirstOrDefaultAsync(nc =>
                nc.Id == id &&
                !nc.IsDeleted &&
                nc.Cliente != null &&
                (nc.Devolucion == null || !nc.Devolucion.IsDeleted));
    }

    public async Task<NotaCredito?> ObtenerNotaCreditoPorNumeroAsync(string numeroNotaCredito)
    {
        return await _context.NotasCredito
            .AsNoTracking()
            .Include(nc => nc.Cliente)
            .FirstOrDefaultAsync(nc =>
                nc.NumeroNotaCredito == numeroNotaCredito &&
                !nc.IsDeleted &&
                nc.Cliente != null);
    }

    public async Task<NotaCredito> CrearNotaCreditoAsync(NotaCredito notaCredito)
    {
        notaCredito.NumeroNotaCredito = await GenerarNumeroNotaCreditoAsync();
        notaCredito.Estado = EstadoNotaCredito.Vigente;
        notaCredito.MontoUtilizado = 0;

        _context.NotasCredito.Add(notaCredito);
        await _context.SaveChangesAsync();

        notaCredito.NumeroNotaCredito = await FormatearNumeroAsync(TipoPrefijoNumeracion.NotaCreditoDevolucion, notaCredito.Id);
        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Nota de crédito creada - Numero {Numero} - Cliente {ClienteId} - Monto {Monto}",
            notaCredito.NumeroNotaCredito, notaCredito.ClienteId, notaCredito.MontoTotal);

        return notaCredito;
    }

    public async Task<decimal> ObtenerCreditoDisponibleClienteAsync(int clienteId)
    {
        var notasVigentes = await ObtenerNotasCreditoVigentesAsync(clienteId);
        return notasVigentes.Sum(nc => nc.MontoDisponible);
    }

    public async Task<string> GenerarNumeroNotaCreditoAsync()
    {
        var ultimaNotaCredito = await _context.NotasCredito
            .OrderByDescending(nc => nc.Id)
            .FirstOrDefaultAsync();

        int siguiente = (ultimaNotaCredito?.Id ?? 0) + 1;
        return await FormatearNumeroAsync(TipoPrefijoNumeracion.NotaCreditoDevolucion, siguiente);
    }

    #endregion

    #region Reportes y Estadísticas

    public async Task<Dictionary<MotivoDevolucion, int>> ObtenerEstadisticasMotivoDevolucionAsync(DateTime? desde = null, DateTime? hasta = null)
    {
        var query = _context.Devoluciones.AsNoTracking().Where(d => !d.IsDeleted);

        if (desde.HasValue)
            query = query.Where(d => d.FechaDevolucion >= desde.Value);

        if (hasta.HasValue)
            query = query.Where(d => d.FechaDevolucion <= hasta.Value);

        return await query
            .GroupBy(d => d.Motivo)
            .Select(g => new { Motivo = g.Key, Cantidad = g.Count() })
            .ToDictionaryAsync(x => x.Motivo, x => x.Cantidad);
    }

    public async Task<List<Producto>> ObtenerProductosMasDevueltosAsync(int top = 10)
    {
        var productosIds = await _context.DevolucionDetalles
            .AsNoTracking()
            .Where(dd => !dd.IsDeleted
                && _context.Devoluciones.Any(d => d.Id == dd.DevolucionId && !d.IsDeleted
                    && d.Estado != EstadoDevolucion.Rechazada && d.Estado != EstadoDevolucion.Cancelada))
            .GroupBy(dd => dd.ProductoId)
            .OrderByDescending(g => g.Sum(dd => dd.Cantidad))
            .Take(top)
            .Select(g => g.Key)
            .ToListAsync();

        if (productosIds.Count == 0)
            return new List<Producto>();

        var productos = await _context.Productos
            .AsNoTracking()
            .Where(p => productosIds.Contains(p.Id) && !p.IsDeleted)
            .ToListAsync();

        // Mantener el orden de ranking calculado en productosIds.
        return productos
            .OrderBy(p => productosIds.IndexOf(p.Id))
            .ToList();
    }

    public async Task<decimal> ObtenerTotalDevolucionesPeriodoAsync(DateTime desde, DateTime hasta)
    {
        return await _context.Devoluciones
            .AsNoTracking()
            .Where(d => !d.IsDeleted &&
                       // P-02 / C13: misma fecha de efecto que Reportes y Dashboard (V2 = aprobación; V1 = alta).
                       (d.Venta.CriterioFiscalVersion >= CriterioFiscalRegistry.VersionDosRedondeoComercial && d.FechaAprobacion != null
                           ? d.FechaAprobacion.Value
                           : d.FechaDevolucion) >= desde &&
                       (d.Venta.CriterioFiscalVersion >= CriterioFiscalRegistry.VersionDosRedondeoComercial && d.FechaAprobacion != null
                           ? d.FechaAprobacion.Value
                           : d.FechaDevolucion) <= hasta &&
                       d.Estado == EstadoDevolucion.Completada)
            .SumAsync(d => d.TotalDevolucion);
    }

    public async Task<int> ObtenerCantidadRMAsPendientesAsync()
    {
        return await _context.RMAs
            .AsNoTracking()
            .Where(r => !r.IsDeleted &&
                       (r.Estado == EstadoRMA.Pendiente ||
                        r.Estado == EstadoRMA.AprobadoProveedor ||
                        r.Estado == EstadoRMA.EnTransito))
            .CountAsync();
    }

    #endregion

    #region Filtrado y exportación

    public List<Devolucion> FiltrarDevoluciones(
        IEnumerable<Devolucion> devoluciones,
        string search,
        string? estado,
        string? resolucion)
    {
        var query = devoluciones.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(d =>
                Contiene(d.NumeroDevolucion, search) ||
                Contiene(d.Cliente != null ? d.Cliente.ToDisplayName() : null, search) ||
                Contiene(d.Cliente?.NumeroDocumento, search) ||
                Contiene(d.Venta?.Numero, search) ||
                Contiene(d.Descripcion, search));
        }

        if (Enum.TryParse<EstadoDevolucion>(estado, true, out var estadoParsed))
        {
            query = query.Where(d => d.Estado == estadoParsed);
        }

        if (Enum.TryParse<TipoResolucionDevolucion>(resolucion, true, out var resolucionParsed))
        {
            query = query.Where(d => d.TipoResolucion == resolucionParsed);
        }

        return query
            .OrderByDescending(d => d.FechaDevolucion)
            .ThenByDescending(d => d.Id)
            .ToList();
    }

    public List<Garantia> FiltrarGarantias(
        IEnumerable<Garantia> garantias,
        string search,
        string? garantiaEstado,
        string? garantiaVentana)
    {
        var hoy = RelojComercial.Sistema.InicioDiaComercial;
        var query = garantias.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(g =>
                Contiene(g.NumeroGarantia, search) ||
                Contiene(g.Cliente != null ? g.Cliente.ToDisplayName() : null, search) ||
                Contiene(g.Cliente?.NumeroDocumento, search) ||
                Contiene(g.Producto?.Nombre, search) ||
                Contiene(g.Producto?.Codigo, search) ||
                Contiene(g.ObservacionesActivacion, search));
        }

        if (Enum.TryParse<EstadoGarantia>(garantiaEstado, true, out var estadoParsed))
        {
            query = query.Where(g => g.Estado == estadoParsed);
        }

        query = garantiaVentana?.Trim().ToLowerInvariant() switch
        {
            "proximas" => query.Where(g => g.FechaVencimiento.Date >= hoy && g.FechaVencimiento.Date <= hoy.AddDays(30)),
            "vencidas" => query.Where(g => g.FechaVencimiento.Date < hoy || g.Estado == EstadoGarantia.Vencida),
            "enuso" => query.Where(g => g.Estado == EstadoGarantia.EnUso),
            "extendidas" => query.Where(g => g.GarantiaExtendida),
            _ => query
        };

        return query
            .OrderBy(g => g.FechaVencimiento)
            .ThenByDescending(g => g.Id)
            .ToList();
    }

    public byte[] GenerarCsvDevoluciones(IEnumerable<Devolucion> devoluciones)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Id;Cliente;Documento;Venta;Motivo;Resolucion;Impacto;Estado;Fecha;Monto");

        foreach (var devolucion in devoluciones)
        {
            var impacto = devolucion.TipoResolucion == TipoResolucionDevolucion.ReembolsoDinero
                ? (devolucion.RegistrarEgresoCaja ? "Reembolso por caja" : "Reembolso sin caja")
                : devolucion.TipoResolucion == TipoResolucionDevolucion.NotaCredito
                    ? "Nota de credito"
                    : "Cambio / reposicion";

            sb.AppendLine(string.Join(";",
                EscapeCsv(devolucion.NumeroDevolucion),
                EscapeCsv(NombreClienteCsv(devolucion.Cliente)),
                EscapeCsv(devolucion.Cliente?.NumeroDocumento),
                EscapeCsv(devolucion.Venta?.Numero),
                EscapeCsv(devolucion.Motivo.GetDisplayName()),
                EscapeCsv(devolucion.TipoResolucion.GetDisplayName()),
                EscapeCsv(impacto),
                EscapeCsv(devolucion.Estado.GetDisplayName()),
                EscapeCsv(devolucion.FechaDevolucion.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)),
                EscapeCsv(devolucion.TotalDevolucion.ToString("F2", CultureInfo.InvariantCulture))));
        }

        return CsvConBom(sb.ToString());
    }

    public byte[] GenerarCsvGarantias(IEnumerable<Garantia> garantias)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Garantia;Cliente;Documento;Producto;Codigo;Estado;Inicio;Vencimiento;CoberturaMeses;Extendida;Observacion");

        foreach (var garantia in garantias)
        {
            sb.AppendLine(string.Join(";",
                EscapeCsv(garantia.NumeroGarantia),
                EscapeCsv(NombreClienteCsv(garantia.Cliente)),
                EscapeCsv(garantia.Cliente?.NumeroDocumento),
                EscapeCsv(garantia.Producto?.Nombre),
                EscapeCsv(garantia.Producto?.Codigo),
                EscapeCsv(garantia.Estado.GetDisplayName()),
                EscapeCsv(garantia.FechaInicio.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)),
                EscapeCsv(garantia.FechaVencimiento.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)),
                EscapeCsv(garantia.MesesGarantia.ToString(CultureInfo.InvariantCulture)),
                EscapeCsv(garantia.GarantiaExtendida ? "Si" : "No"),
                EscapeCsv(garantia.ObservacionesActivacion)));
        }

        return CsvConBom(sb.ToString());
    }

    private static bool Contiene(string? source, string search)
    {
        return !string.IsNullOrWhiteSpace(source) &&
               source.Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// El CSV se abre en Excel: sin BOM, Excel lo interpreta como ANSI y rompe tildes y eñes (clientes, productos, motivos).
    /// </summary>
    private static byte[] CsvConBom(string contenido)
    {
        var utf8ConBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        return utf8ConBom.GetPreamble().Concat(utf8ConBom.GetBytes(contenido)).ToArray();
    }

    /// <summary>"Apellido, Nombre" sin el "- DNI: ..." de ToDisplayName(): el documento ya tiene su propia columna.</summary>
    private static string? NombreClienteCsv(Cliente? cliente) =>
        cliente == null ? null : $"{cliente.Apellido}, {cliente.Nombre}";

    private static string EscapeCsv(string? value)
    {
        var texto = value ?? string.Empty;

        // Inyección de fórmulas (CWE-1236): Excel/LibreOffice evalúan una celda que empieza con = + - @ (o tab/CR)
        // aunque venga entre comillas. El texto libre (nombre de producto, observaciones) se neutraliza con un
        // apóstrofo inicial; los importes numéricos legítimos (p. ej. "-15.50") no se alteran.
        if (texto.Length > 0
            && texto[0] is '=' or '+' or '-' or '@' or '\t' or '\r'
            && !decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
        {
            texto = "'" + texto;
        }

        var sanitized = texto.Replace("\"", "\"\"");
        return $"\"{sanitized}\"";
    }

    #endregion

    #region Reglas de negocio

    public AccionProducto DeterminarAccionRecomendada(EstadoProductoDevuelto estado)
    {
        return estado switch
        {
            EstadoProductoDevuelto.Nuevo => AccionProducto.ReintegrarStock,
            EstadoProductoDevuelto.NuevoSellado => AccionProducto.ReintegrarStock,
            EstadoProductoDevuelto.UsadoBuenEstado => AccionProducto.ReintegrarStock,
            EstadoProductoDevuelto.AbiertoSinUso => AccionProducto.Cuarentena,
            EstadoProductoDevuelto.UsadoConDetalles => AccionProducto.Cuarentena,
            EstadoProductoDevuelto.Marcado => AccionProducto.Cuarentena,
            EstadoProductoDevuelto.Defectuoso => AccionProducto.DevolverProveedor,
            EstadoProductoDevuelto.Incompleto => AccionProducto.Cuarentena,
            EstadoProductoDevuelto.Danado => AccionProducto.Descarte,
            _ => AccionProducto.Cuarentena
        };
    }

    public bool PermiteImpactoCaja(TipoPago tipoPago)
    {
        // H4-E2: una venta pagada con nota de crédito no entró plata a caja: no se reembolsa en efectivo (el cliente conserva
        // el saldo como nota de crédito).
        return tipoPago != TipoPago.CreditoPersonal && tipoPago != TipoPago.CuentaCorriente && tipoPago != TipoPago.NotaCredito;
    }

    public string ConstruirObservacionesInternas(
        TipoResolucionDevolucion tipoResolucion,
        bool registrarEgresoCaja,
        TipoPago tipoPagoOriginal)
    {
        var observaciones = new List<string>
        {
            $"Resolución solicitada: {tipoResolucion.GetDisplayName()}",
            $"Pago original: {tipoPagoOriginal.GetDisplayName()}"
        };

        if (tipoResolucion == TipoResolucionDevolucion.ReembolsoDinero)
        {
            observaciones.Add(registrarEgresoCaja
                ? "Registrar egreso en caja al completar."
                : "No registra egreso automático en caja.");
        }
        else
        {
            observaciones.Add("No genera movimiento automático en caja. La reposición se resuelve por circuito operativo.");
        }

        return string.Join(" | ", observaciones);
    }

    #endregion
}
