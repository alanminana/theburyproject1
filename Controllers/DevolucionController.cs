using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Rendering;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers;

/// <summary>
/// Controlador para gestión de devoluciones, garantías y RMAs
/// </summary>
[Authorize]
[PermisoRequerido(Modulo = "devoluciones", Accion = "view")]
public class DevolucionController : Controller
{
    private readonly IDevolucionService _devolucionService;
    private readonly IClienteService _clienteService;
    private readonly IVentaService _ventaService;
    private readonly IProveedorService _proveedorService;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<DevolucionController> _logger;
    private readonly INotaCreditoFiscalExternaService? _ncFiscalExterna;

    public DevolucionController(
        IDevolucionService devolucionService,
        IClienteService clienteService,
        IVentaService ventaService,
        IProveedorService proveedorService,
        ICurrentUserService currentUser,
        ILogger<DevolucionController> logger,
        INotaCreditoFiscalExternaService? ncFiscalExterna = null)
    {
        _ncFiscalExterna = ncFiscalExterna;
        _devolucionService = devolucionService;
        _clienteService = clienteService;
        _ventaService = ventaService;
        _proveedorService = proveedorService;
        _currentUser = currentUser;
        _logger = logger;
    }

    #region Devoluciones

    /// <summary>
    /// Lista de todas las devoluciones
    /// </summary>
    public async Task<IActionResult> Index(
        string? tab = null,
        string? search = null,
        string? estado = null,
        string? resolucion = null,
        string? garantiaEstado = null,
        string? garantiaVentana = null,
        int page = 1,
        bool exportCsv = false)
    {
        var todasDevoluciones = await _devolucionService.ObtenerTodasDevolucionesAsync();
        var todasGarantias = await _devolucionService.ObtenerTodasGarantiasAsync();
        var proximasVencer = await _devolucionService.ObtenerGarantiasProximasVencerAsync(30);
        var motivosFrecuentes = await _devolucionService.ObtenerEstadisticasMotivoDevolucionAsync(DateTime.UtcNow.AddMonths(-1), DateTime.UtcNow);
        var activeTab = string.Equals(tab, "garantias", StringComparison.OrdinalIgnoreCase)
            ? "garantias"
            : "devoluciones";
        var searchTerm = search?.Trim() ?? string.Empty;

        var devolucionesFiltradas = _devolucionService.FiltrarDevoluciones(todasDevoluciones, searchTerm, estado, resolucion);
        var garantiasFiltradas = _devolucionService.FiltrarGarantias(todasGarantias, searchTerm, garantiaEstado, garantiaVentana);

        if (exportCsv)
        {
            return activeTab == "garantias"
                ? File(_devolucionService.GenerarCsvGarantias(garantiasFiltradas), "text/csv", $"garantias-{DateTime.UtcNow:yyyyMMddHHmmss}.csv")
                : File(_devolucionService.GenerarCsvDevoluciones(devolucionesFiltradas), "text/csv", $"devoluciones-{DateTime.UtcNow:yyyyMMddHHmmss}.csv");
        }

        const int pageSize = 10;
        var totalFiltered = activeTab == "garantias" ? garantiasFiltradas.Count : devolucionesFiltradas.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalFiltered / (double)pageSize));
        var currentPage = Math.Min(Math.Max(page, 1), totalPages);
        var firstItemIndex = totalFiltered == 0 ? 0 : ((currentPage - 1) * pageSize) + 1;
        var lastItemIndex = totalFiltered == 0 ? 0 : Math.Min(currentPage * pageSize, totalFiltered);

        var viewModel = new DevolucionIndexViewModel
        {
            ActiveTab = activeTab,
            Search = searchTerm,
            EstadoFilter = estado?.Trim() ?? string.Empty,
            ResolucionFilter = resolucion?.Trim() ?? string.Empty,
            GarantiaEstadoFilter = garantiaEstado?.Trim() ?? string.Empty,
            GarantiaVentanaFilter = garantiaVentana?.Trim() ?? string.Empty,
            CurrentPage = currentPage,
            PageSize = pageSize,
            TotalFiltered = totalFiltered,
            TotalPages = totalPages,
            FirstItemIndex = firstItemIndex,
            LastItemIndex = lastItemIndex,
            TodasDevoluciones = todasDevoluciones,
            Pendientes = todasDevoluciones.Where(d => d.Estado == EstadoDevolucion.Pendiente).ToList(),
            EnRevision = todasDevoluciones.Where(d => d.Estado == EstadoDevolucion.EnRevision).ToList(),
            Aprobadas = todasDevoluciones.Where(d => d.Estado == EstadoDevolucion.Aprobada).ToList(),
            Completadas = todasDevoluciones.Where(d => d.Estado == EstadoDevolucion.Completada).ToList(),
            Rechazadas = todasDevoluciones.Where(d => d.Estado == EstadoDevolucion.Rechazada).ToList(),
            DevolucionesPagina = devolucionesFiltradas
                .Skip((currentPage - 1) * pageSize)
                .Take(pageSize)
                .ToList(),
            TotalPendientes = todasDevoluciones.Count(d => d.Estado == EstadoDevolucion.Pendiente),
            TotalAprobadas = todasDevoluciones.Count(d => d.Estado == EstadoDevolucion.Aprobada),
            TotalRechazadas = todasDevoluciones.Count(d => d.Estado == EstadoDevolucion.Rechazada),
            TotalCompletadas = todasDevoluciones.Count(d => d.Estado == EstadoDevolucion.Completada),
            MontoTotalMes = todasDevoluciones
                .Where(d => TheBuryProject.Services.VentasNetas.FechaDeEfecto(d) >= DateTime.UtcNow.AddMonths(-1) && d.Estado == EstadoDevolucion.Completada)
                .Sum(d => d.TotalDevolucion),
            TodasGarantias = todasGarantias,
            Vigentes = todasGarantias.Where(g => g.Estado == EstadoGarantia.Vigente && g.FechaVencimiento >= DateTime.UtcNow).ToList(),
            ProximasVencer = proximasVencer,
            Vencidas = todasGarantias.Where(g => g.FechaVencimiento < DateTime.UtcNow || g.Estado == EstadoGarantia.Vencida).ToList(),
            EnUso = todasGarantias.Where(g => g.Estado == EstadoGarantia.EnUso).ToList(),
            GarantiasPagina = garantiasFiltradas
                .Skip((currentPage - 1) * pageSize)
                .Take(pageSize)
                .ToList(),
            TotalGarantiasVigentes = todasGarantias.Count(g => g.Estado == EstadoGarantia.Vigente && g.FechaVencimiento >= DateTime.UtcNow),
            TotalGarantiasProximasVencer = proximasVencer.Count,
            TotalGarantiasVencidas = todasGarantias.Count(g => g.FechaVencimiento < DateTime.UtcNow || g.Estado == EstadoGarantia.Vencida),
            TotalGarantiasEnUso = todasGarantias.Count(g => g.Estado == EstadoGarantia.EnUso),
            RmasPendientes = await _devolucionService.ObtenerCantidadRMAsPendientesAsync(),
            ReembolsosPendientesCaja = todasDevoluciones.Count(d =>
                d.Estado == EstadoDevolucion.Aprobada &&
                d.TipoResolucion == TipoResolucionDevolucion.ReembolsoDinero &&
                d.RegistrarEgresoCaja),
            MontoReembolsosPendientesCaja = todasDevoluciones
                .Where(d =>
                    d.Estado == EstadoDevolucion.Aprobada &&
                    d.TipoResolucion == TipoResolucionDevolucion.ReembolsoDinero &&
                    d.RegistrarEgresoCaja)
                .Sum(d => d.TotalDevolucion),
            MotivosFrecuentes = motivosFrecuentes
                .OrderByDescending(kvp => kvp.Value)
                .Take(4)
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value)
        };

        return View(viewModel);
    }

    /// <summary>
    /// Formulario para crear nueva devolución.
    /// La creación se hace desde la venta (QuickCreate); esta ruta solo redirige.
    /// </summary>
    [HttpGet]
    public IActionResult Create(int? ventaId)
    {
        TempData["Info"] = "La creación de devoluciones se inicia desde una venta mientras esta superficie se estabiliza.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [PermisoRequerido(Modulo = "devoluciones", Accion = "create")]
    public async Task<IActionResult> GetQuickCreateContext(int ventaId)
    {
        if (ventaId <= 0)
        {
            return BadRequest(new { success = false, message = "La venta indicada no es válida." });
        }

        var venta = await _ventaService.GetByIdAsync(ventaId);
        if (venta == null)
        {
            return NotFound(new { success = false, message = "No se encontró la venta seleccionada." });
        }

        var diasDesdeVenta = await _devolucionService.ObtenerDiasDesdeVentaAsync(ventaId);
        var permiteImpactoCaja = _devolucionService.PermiteImpactoCaja(venta.TipoPago);

        // P-07: la cantidad ofrecida descuenta lo ya devuelto (mismo criterio que valida CrearDevolucionAsync). Antes se
        // ofrecía siempre lo vendido: tras devolver todo, el modal seguía dejando elegir unidades que el servidor rechazaba.
        // P-02: el importe de cada producto es lo REINTEGRABLE (descuentos y ajuste del medio de pago incluidos), no el precio de
        // lista: sale de la misma valuación que persiste CrearDevolucionAsync, así lo que ve el operador es lo que se registra.
        var preview = await _devolucionService.ObtenerPreviewDevolucionAsync(ventaId);
        var itemsDisponibles = preview
            .Select(p => new
            {
                Preview = p,
                Detalle = venta.Detalles.First(d => d.ProductoId == p.Valuacion.ProductoId)
            })
            .ToList();

        var puedeDevolver = await _devolucionService.PuedeDevolverVentaAsync(ventaId)
                            && itemsDisponibles.Any(i => i.Preview.CantidadDisponible > 0);

        return Json(new
        {
            success = true,
            venta = new
            {
                id = venta.Id,
                numero = venta.Numero,
                clienteId = venta.ClienteId,
                clienteNombre = venta.ClienteNombre,
                fechaVenta = venta.FechaVenta.ToString("dd/MM/yyyy"),
                total = venta.Total,
                totalDisplay = venta.Total.ToString("C2"),
                tipoPago = venta.TipoPago.ToString(),
                tipoPagoDisplay = venta.TipoPago.GetDisplayName(),
                diasDesdeVenta,
                puedeDevolver,
                permiteImpactoCaja,
                mensajeCaja = permiteImpactoCaja
                    ? "Si elegís reembolso, podés registrar el egreso en caja al completar la devolución."
                    : "Esta venta no genera impacto automático en caja. Si hay reintegro, deberá resolverse por fuera de caja.",
                items = itemsDisponibles.Select(item => new
                {
                    productoId = item.Detalle.ProductoId,
                    productoNombre = item.Detalle.ProductoNombre ?? "Producto",
                    productoCodigo = item.Detalle.ProductoCodigo,
                    cantidadDisponible = item.Preview.CantidadDisponible,
                    cantidadVendida = item.Preview.Valuacion.CantidadVendida,
                    precioUnitario = item.Preview.Valuacion.PrecioUnitarioReintegrable,
                    precioUnitarioDisplay = item.Preview.Valuacion.PrecioUnitarioReintegrable.ToString("C2"),
                    valorLista = item.Preview.Valuacion.ValorLista,
                    descuentos = item.Preview.Valuacion.DescuentoLineas,
                    ajusteMedioPago = item.Preview.Valuacion.AjusteMedioPago,
                    totalReintegrable = item.Preview.Valuacion.TotalReintegrable,
                    remanente = item.Preview.Remanente
                })
            }
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "devoluciones", Accion = "create")]
    public async Task<IActionResult> QuickCreate(CrearDevolucionRapidaViewModel model)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(new
                {
                    success = false,
                    message = ObtenerPrimerErrorModelState()
                });
            }

            var venta = await _ventaService.GetByIdAsync(model.VentaId);
            if (venta == null)
            {
                return NotFound(new { success = false, message = "La venta ya no existe." });
            }

            if (model.ClienteId != venta.ClienteId)
            {
                return BadRequest(new { success = false, message = "El cliente de la devolución no coincide con el de la venta." });
            }

            if (!await _devolucionService.PuedeDevolverVentaAsync(model.VentaId))
            {
                return BadRequest(new { success = false, message = "La venta ya no está dentro de la ventana habilitada para devoluciones." });
            }

            var itemsSeleccionados = model.Items
                .Where(item => item.Seleccionado && item.CantidadDevolver > 0)
                .ToList();

            if (!itemsSeleccionados.Any())
            {
                return BadRequest(new { success = false, message = "Seleccioná al menos un producto y una cantidad a devolver." });
            }

            foreach (var item in itemsSeleccionados)
            {
                if (item.CantidadDevolver > item.CantidadDisponible)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = $"La cantidad a devolver de {item.ProductoNombre} supera lo vendido."
                    });
                }
            }

            // H-04: el reembolso en efectivo SIEMPRE se refleja en caja (no depende de lo que envíe el navegador); la nota de
            // crédito y los cambios nunca generan egreso. Una venta que no se cobró por caja no admite reembolso en efectivo.
            if (model.TipoResolucion == TipoResolucionDevolucion.ReembolsoDinero
                && !_devolucionService.PermiteImpactoCaja(venta.TipoPago))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Esta venta no se cobró por caja: no admite reembolso en efectivo. Resolvela con nota de crédito."
                });
            }

            var registrarEgresoCaja = model.TipoResolucion == TipoResolucionDevolucion.ReembolsoDinero;

            var devolucion = new Devolucion
            {
                VentaId = model.VentaId,
                ClienteId = model.ClienteId,
                Motivo = model.Motivo,
                Descripcion = model.Descripcion.Trim(),
                TipoResolucion = model.TipoResolucion,
                RegistrarEgresoCaja = registrarEgresoCaja,
                ObservacionesInternas = _devolucionService.ConstruirObservacionesInternas(model.TipoResolucion, registrarEgresoCaja, venta.TipoPago)
            };

            var detalles = itemsSeleccionados
                .Select(item => new DevolucionDetalle
                {
                    ProductoId = item.ProductoId,
                    Cantidad = item.CantidadDevolver,
                    ImporteEsperado = item.ImporteEsperadoCentavos.HasValue ? item.ImporteEsperadoCentavos.Value / 100m : null,
                    EstadoProducto = item.EstadoProducto,
                    AccionRecomendada = _devolucionService.DeterminarAccionRecomendada(item.EstadoProducto)
                })
                .ToList();

            var creada = await _devolucionService.CrearDevolucionAsync(devolucion, detalles);

            return Json(new
            {
                success = true,
                numeroDevolucion = creada.NumeroDevolucion,
                message = $"Devolución {creada.NumeroDevolucion} creada. Quedó pendiente de aprobación."
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new
            {
                success = false,
                message = ex.Message
            });
        }
    }

    /// <summary>
    /// Ver detalles de una devolución
    /// </summary>
    public async Task<IActionResult> Detalles(int id)
    {
        var devolucion = await _devolucionService.ObtenerDevolucionAsync(id);
        if (devolucion == null)
        {
            TempData["Error"] = "Devolución no encontrada.";
            return RedirectToAction(nameof(Index));
        }

        var viewModel = new DevolucionDetallesViewModel
        {
            Devolucion = devolucion,
            Detalles = devolucion.Detalles.ToList(),
            NotaCredito = devolucion.NotaCredito,
            RMA = devolucion.RMA,
            ReembolsoEnDolares = await _devolucionService.ObtenerReembolsoEnDolaresAsync(devolucion)
        };

        // RMA: el formulario de solicitud solo se ofrece sobre una devolución aprobada sin RMA, a quien puede crearlo.
        if (devolucion.Estado == EstadoDevolucion.Aprobada && devolucion.RMA == null && User.TienePermiso("rmas", "create"))
        {
            var proveedores = await _proveedorService.GetAllAsync();
            ViewBag.ProveedoresRma = proveedores
                .Where(p => p.Activo && !p.IsDeleted)
                .OrderBy(p => p.RazonSocial)
                .Select(p => new SelectListItem(p.RazonSocial, p.Id.ToString()))
                .ToList();
        }

        return View(viewModel);
    }

    /// <summary>
    /// Aprobar devolución
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "devoluciones", Accion = "approve")]
    public async Task<IActionResult> Aprobar(int id, byte[]? rowVersion)
    {
        try
        {
            if (rowVersion is null || rowVersion.Length == 0)
            {
                TempData["Error"] = "Falta información de concurrencia (RowVersion). Recargá la página e intentá nuevamente.";
                return RedirectToAction(nameof(Detalles), new { id });
            }

            var devolucion = await _devolucionService.ObtenerDevolucionAsync(id);
            if (devolucion == null)
            {
                TempData["Error"] = "Devolución no encontrada.";
                return RedirectToAction(nameof(Index));
            }

            await _devolucionService.AprobarDevolucionAsync(id, _currentUser.GetUsername(), rowVersion);

            TempData["Success"] = devolucion.TipoResolucion switch
            {
                TipoResolucionDevolucion.NotaCredito => "Devolución aprobada. Se generó la nota de crédito correspondiente.",
                TipoResolucionDevolucion.ReembolsoDinero => "Devolución aprobada. Quedó lista para completar el reembolso.",
                TipoResolucionDevolucion.CambioMismoProducto => "Devolución aprobada. Quedó lista para gestionar la reposición del mismo producto.",
                TipoResolucionDevolucion.CambioOtroProducto => "Devolución aprobada. Quedó lista para gestionar el cambio por otro producto.",
                _ => "Devolución aprobada exitosamente."
            };
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al aprobar devolución: {ex.Message}";
        }

        return RedirectToAction(nameof(Detalles), new { id });
    }

    /// <summary>
    /// Rechazar devolución
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "devoluciones", Accion = "reject")]
    [ConservaLoEscrito("motivo")]
    public async Task<IActionResult> Rechazar(int id, string motivo, byte[]? rowVersion)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            TempData["Error"] = "Debe proporcionar un motivo para rechazar la devolución";
            return RedirectToAction(nameof(Detalles), new { id });
        }

        if (motivo.Trim().Length > 500)
        {
            TempData["Error"] = "El motivo no puede superar los 500 caracteres.";
            return RedirectToAction(nameof(Detalles), new { id });
        }

        if (rowVersion is null || rowVersion.Length == 0)
        {
            TempData["Error"] = "Falta información de concurrencia (RowVersion). Recargá la página e intentá nuevamente.";
            return RedirectToAction(nameof(Detalles), new { id });
        }

        try
        {
            await _devolucionService.RechazarDevolucionAsync(id, motivo, rowVersion);
            TempData["Success"] = "Devolución rechazada";
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al rechazar devolución: {ex.Message}";
        }

        return RedirectToAction(nameof(Detalles), new { id });
    }

    /// <summary>
    /// Cancelar devolución (anular una carga por error, antes de aprobar)
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    // El catálogo de devoluciones no define acción "cancel"; se gatea con "reject"
    // porque ambas terminan la devolución sin efectos de stock/caja.
    [PermisoRequerido(Modulo = "devoluciones", Accion = "reject")]
    [ConservaLoEscrito("motivo")]
    public async Task<IActionResult> Cancelar(int id, string motivo, byte[]? rowVersion)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            TempData["Error"] = "Debe proporcionar un motivo para cancelar la devolución";
            return RedirectToAction(nameof(Detalles), new { id });
        }

        if (rowVersion is null || rowVersion.Length == 0)
        {
            TempData["Error"] = "Falta información de concurrencia (RowVersion). Recargá la página e intentá nuevamente.";
            return RedirectToAction(nameof(Detalles), new { id });
        }

        try
        {
            await _devolucionService.CancelarDevolucionAsync(id, motivo, rowVersion);
            TempData["Success"] = "Devolución cancelada";
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al cancelar devolución: {ex.Message}";
        }

        return RedirectToAction(nameof(Detalles), new { id });
    }

    /// <summary>
    /// Completar devolución (procesar stock)
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "devoluciones", Accion = "complete")]
    public async Task<IActionResult> Completar(int id, byte[]? rowVersion)
    {
        try
        {
            if (rowVersion is null || rowVersion.Length == 0)
            {
                TempData["Error"] = "Falta información de concurrencia (RowVersion). Recargá la página e intentá nuevamente.";
                return RedirectToAction(nameof(Detalles), new { id });
            }

            await _devolucionService.CompletarDevolucionAsync(id, rowVersion);
            TempData["Success"] = "Devolución completada.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al completar devolución: {ex.Message}";
        }

        return RedirectToAction(nameof(Detalles), new { id });
    }

    #endregion

    #region Garantías

    /// <summary>
    /// Lista de garantías
    /// </summary>
    public async Task<IActionResult> Garantias()
    {
        return RedirectToAction(nameof(Index), new { tab = "garantias" });
    }

    #endregion

    #region RMAs

    /// <summary>
    /// Estadísticas de RMAs y devoluciones
    /// </summary>
    public IActionResult RMAs(DateTime? desde, DateTime? hasta)
    {
        TempData["Info"] = "La vista de RMA todavía no está disponible en esta superficie.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Crear RMA para una devolución
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "rmas", Accion = "create")]
    [ConservaLoEscrito("proveedorId", "motivoSolicitud")]
    public async Task<IActionResult> CrearRMA(int devolucionId, int proveedorId, string motivoSolicitud, byte[]? devolucionRowVersion)
    {
        if (string.IsNullOrWhiteSpace(motivoSolicitud) || motivoSolicitud.Trim().Length > 1000)
        {
            TempData["Error"] = "El motivo de la solicitud es obligatorio y no puede superar los 1000 caracteres.";
            return RedirectToAction(nameof(Detalles), new { id = devolucionId });
        }

        try
        {
            if (devolucionRowVersion is null || devolucionRowVersion.Length == 0)
            {
                TempData["Error"] = "Falta información de concurrencia (RowVersion). Recargá la devolución e intentá nuevamente.";
                return RedirectToAction(nameof(Detalles), new { id = devolucionId });
            }

            var rma = new RMA
            {
                DevolucionId = devolucionId,
                ProveedorId = proveedorId,
                MotivoSolicitud = motivoSolicitud
            };

            await _devolucionService.CrearRMAAsync(rma, devolucionRowVersion);
            TempData["Success"] = $"RMA {rma.NumeroRMA} creado exitosamente";
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al crear RMA: {ex.Message}";
        }

        return RedirectToAction(nameof(Detalles), new { id = devolucionId });
    }

    #endregion

    #region Notas de Crédito

    /// <summary>
    /// Ver notas de crédito de un cliente
    /// </summary>
    [PermisoRequerido(Modulo = "notascredito", Accion = "view")]
    public async Task<IActionResult> NotasCredito(int clienteId)
    {
        var cliente = await _clienteService.GetByIdAsync(clienteId);
        if (cliente == null)
        {
            TempData["Error"] = "Cliente no encontrado";
            return RedirectToAction("Index", "Cliente");
        }

        var todasNotas = await _devolucionService.ObtenerNotasCreditoPorClienteAsync(clienteId);
        var creditoDisponible = await _devolucionService.ObtenerCreditoDisponibleClienteAsync(clienteId);

        // Con saldo usable = vigentes o parcialmente usadas; el resto (agotadas,
        // vencidas, canceladas) va al historial.
        var notasConSaldo = todasNotas
            .Where(nc => nc.MontoDisponible > 0 &&
                         (nc.Estado == EstadoNotaCredito.Vigente ||
                          nc.Estado == EstadoNotaCredito.UtilizadaParcialmente))
            .ToList();

        var viewModel = new NotasCreditoClienteViewModel
        {
            ClienteId = clienteId,
            ClienteNombre = cliente.ToDisplayName(),
            NotasVigentes = notasConSaldo,
            NotasUtilizadas = todasNotas.Except(notasConSaldo).ToList(),
            CreditoTotalDisponible = creditoDisponible
        };

        return View(viewModel);
    }

    /// <summary>
    /// P-02 / P3: vincula la nota de crédito interna de la devolución con la NC FISCAL emitida por el sistema externo.
    /// No netea IVA ni cambia ningún importe. Permiso propio <c>notascredito.linkfiscal</c> (distinto de devoluciones.approve).
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "notascredito", Accion = "linkfiscal")]
    [ConservaLoEscrito("Tipo", "PuntoVenta", "Numero", "Fecha", "Importe", "Cae")]
    public async Task<IActionResult> VincularNcFiscal(int id, NotaCreditoFiscalExternaRequest request)
    {
        if (_ncFiscalExterna == null)
        {
            TempData["Error"] = "El vínculo con la nota de crédito fiscal no está disponible.";
            return RedirectToAction(nameof(Detalles), new { id });
        }

        var devolucion = await _devolucionService.ObtenerDevolucionAsync(id);
        if (devolucion?.NotaCredito == null)
        {
            TempData["Error"] = "La devolución no tiene una nota de crédito interna para vincular.";
            return RedirectToAction(nameof(Detalles), new { id });
        }

        var resultado = await _ncFiscalExterna.RegistrarAsync(devolucion.NotaCredito.Id, request);
        if (resultado.Exitoso)
            TempData["Success"] = "Nota de crédito fiscal externa vinculada.";
        else
            TempData["Error"] = string.Join(" ", resultado.Errores);

        return RedirectToAction(nameof(Detalles), new { id });
    }

    #endregion

    #region Estadísticas

    /// <summary>
    /// Estadísticas de devoluciones
    /// </summary>
    public IActionResult Estadisticas(DateTime? desde, DateTime? hasta)
    {
        TempData["Info"] = "La vista de estadísticas de devoluciones todavía no está disponible en esta superficie.";
        return RedirectToAction(nameof(Index));
    }

    #endregion

    #region Métodos Privados

    /// <summary>
    /// El rechazo vuelve por redirección: lo escrito viaja con el aviso para que el formulario no quede vacío.
    /// Lleva el nombre de la acción porque «motivo» lo usan Rechazar y Cancelar, y la devolución y el usuario porque TempData es de todo
    /// el navegador: otra pestaña, u otra persona que ingrese después, no tiene que encontrar estos datos en su formulario.
    /// </summary>
    private sealed class ConservaLoEscritoAttribute(params string[] campos) : ActionFilterAttribute
    {
        public override void OnActionExecuted(ActionExecutedContext context)
        {
            var tempData = ((Controller)context.Controller).TempData;
            if (tempData.Peek("Error") is null || (context.Result as RedirectToActionResult)?.RouteValues?["id"] is not { } devolucionId)
                return;

            var form = context.HttpContext.Request.Form;
            var escrito = campos.ToDictionary(campo => campo, campo => form[campo].ToString());
            // Los formularios no dejan escribir más que esto: un envío directo más largo no se arrastra.
            if (escrito.Values.Sum(valor => valor.Length) > 2000)
                return;

            escrito["accion"] = context.ActionDescriptor.RouteValues["action"]!;
            escrito["para"] = ParaQuien(devolucionId, context.HttpContext.User);
            tempData["Escrito"] = escrito;
        }
    }

    /// <summary>Destinatario de lo escrito: la devolución y el usuario que la estaba cargando.</summary>
    [NonAction]
    public static string ParaQuien(object devolucionId, System.Security.Claims.ClaimsPrincipal usuario) =>
        $"{devolucionId}|{usuario.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value}";

    private string ObtenerPrimerErrorModelState()
    {
        return ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage)
            .FirstOrDefault(error => !string.IsNullOrWhiteSpace(error))
            ?? "No se pudo procesar la devolución.";
    }

    #endregion
}
