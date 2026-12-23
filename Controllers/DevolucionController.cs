using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Rendering;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers;

/// <summary>
/// Controlador para gestión de devoluciones, garantías y reclamos al proveedor (RMA)
/// </summary>
[Authorize]
[PermisoRequerido(Modulo = "devoluciones", Accion = "view")]
public class DevolucionController : Controller
{
    private const string PantallaDesactualizada = "La devolución cambió o la página quedó desactualizada. Revisá los datos y volvé a intentar.";
    private const int PorPagina = 20;

    private readonly IDevolucionService _devolucionService;
    private readonly IClienteService _clienteService;
    private readonly IVentaService _ventaService;
    private readonly IProveedorService _proveedorService;
    private readonly ICajaService _cajaService;
    private readonly IRelojComercial _reloj;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<DevolucionController> _logger;
    private readonly INotaCreditoFiscalExternaService? _ncFiscalExterna;

    public DevolucionController(
        IDevolucionService devolucionService,
        IClienteService clienteService,
        IVentaService ventaService,
        IProveedorService proveedorService,
        ICajaService cajaService,
        IRelojComercial reloj,
        ICurrentUserService currentUser,
        ILogger<DevolucionController> logger,
        INotaCreditoFiscalExternaService? ncFiscalExterna = null)
    {
        _ncFiscalExterna = ncFiscalExterna;
        _devolucionService = devolucionService;
        _clienteService = clienteService;
        _ventaService = ventaService;
        _proveedorService = proveedorService;
        _cajaService = cajaService;
        _reloj = reloj;
        _currentUser = currentUser;
        _logger = logger;
    }

    #region Devoluciones

    /// <summary>
    /// Portada: devoluciones y garantías (<paramref name="tab"/>), con filtros rápidos, búsqueda y orden. Con <paramref name="parcial"/>
    /// devuelve solo los resultados (búsqueda mientras se escribe); con <paramref name="exportCsv"/>, lo mismo que se ve, en CSV.
    /// </summary>
    public async Task<IActionResult> Index(
        string? tab = null,
        string? search = null,
        string? estado = null,
        string? resolucion = null,
        string? garantiaEstado = null,
        string? garantiaVentana = null,
        int page = 1,
        bool exportCsv = false,
        string? vista = null,
        string? orderBy = null,
        string? orderDirection = null,
        bool parcial = false)
    {
        var buscar = search?.Trim() ?? string.Empty;
        var orden = orderBy?.Trim().ToLowerInvariant();
        var descendente = string.Equals(orderDirection, "desc", StringComparison.OrdinalIgnoreCase);
        var puedeIniciar = User.TienePermiso("devoluciones", "create") && User.TienePermiso("ventas", "view");

        DevolucionIndexViewModel modelo;
        if (string.Equals(tab, "garantias", StringComparison.OrdinalIgnoreCase))
        {
            var hoy = _reloj.InicioDiaComercial;
            var vistaElegida = Opcion<VistaGarantias>(garantiaVentana) ?? VistaGarantias.Todas;
            var estadoElegido = Opcion<EstadoGarantia>(garantiaEstado);
            var encontradas = _devolucionService.FiltrarGarantias(await _devolucionService.ObtenerTodasGarantiasAsync(), buscar, null, null)
                .Where(g => ListadoDevoluciones.Pertenece(g, estadoElegido, hoy))
                .ToList();
            var garantias = ListadoDevoluciones.Ordenar(
                encontradas.Where(g => ListadoDevoluciones.Pertenece(g, vistaElegida, hoy)), orden, descendente, hoy);

            if (exportCsv)
                return File(_devolucionService.GenerarCsvGarantias(garantias), "text/csv", $"garantias-{DateTime.UtcNow:yyyyMMddHHmmss}.csv");

            modelo = new DevolucionIndexViewModel
            {
                EnGarantias = true,
                Buscar = buscar,
                OrdenadoPor = orden,
                Descendente = descendente,
                VistaGarantias = vistaElegida,
                EstadoGarantia = estadoElegido,
                ConteosGarantias = Enum.GetValues<VistaGarantias>()
                    .ToDictionary(v => v, v => encontradas.Count(g => ListadoDevoluciones.Pertenece(g, v, hoy))),
                Garantias = Paginar(garantias, page),
                Hoy = hoy,
                PuedeIniciar = puedeIniciar
            };
        }
        else
        {
            var vistaElegida = Opcion<VistaDevoluciones>(vista) ?? VistaDevoluciones.Todas;
            var encontradas = _devolucionService.FiltrarDevoluciones(
                await _devolucionService.ObtenerTodasDevolucionesAsync(), buscar, estado, resolucion);
            var devoluciones = ListadoDevoluciones.Ordenar(
                encontradas.Where(d => ListadoDevoluciones.Pertenece(d, vistaElegida)), orden, descendente);

            if (exportCsv)
                return File(_devolucionService.GenerarCsvDevoluciones(devoluciones), "text/csv", $"devoluciones-{DateTime.UtcNow:yyyyMMddHHmmss}.csv");

            var pagina = Paginar(devoluciones, page);
            var enDolares = new Dictionary<int, ReembolsoEnDolares>();
            foreach (var devolucion in pagina.Items.Where(d => DevolucionEstadoUi.Paso(d) == PasoDevolucion.Reembolsar))
            {
                if (await _devolucionService.ObtenerReembolsoEnDolaresAsync(devolucion) is { } reembolso)
                    enDolares[devolucion.Id] = reembolso;
            }

            modelo = new DevolucionIndexViewModel
            {
                Buscar = buscar,
                OrdenadoPor = orden,
                Descendente = descendente,
                Vista = vistaElegida,
                Estado = Opcion<EstadoDevolucion>(estado),
                Resolucion = Opcion<TipoResolucionDevolucion>(resolucion),
                Conteos = Enum.GetValues<VistaDevoluciones>()
                    .ToDictionary(v => v, v => encontradas.Count(d => ListadoDevoluciones.Pertenece(d, v))),
                Devoluciones = pagina,
                ReembolsosEnDolares = enDolares,
                PuedeIniciar = puedeIniciar
            };
        }

        return parcial ? PartialView("_DevolucionesResultados", modelo) : View(modelo);
    }

    /// <summary>Valor de un filtro que llega por la dirección; lo que no existe se ignora.</summary>
    private static T? Opcion<T>(string? valor) where T : struct, Enum =>
        Enum.TryParse<T>(valor?.Trim(), ignoreCase: true, out var opcion) && Enum.IsDefined(opcion) ? opcion : null;

    private static PaginatedResult<T> Paginar<T>(IReadOnlyCollection<T> items, int pagina)
    {
        var paginas = Math.Max(1, (int)Math.Ceiling(items.Count / (double)PorPagina));
        var actual = Math.Clamp(pagina, 1, paginas);
        return new PaginatedResult<T>
        {
            Items = items.Skip((actual - 1) * PorPagina).Take(PorPagina).ToList(),
            TotalRecords = items.Count,
            PageNumber = actual,
            PageSize = PorPagina
        };
    }

    /// <summary>
    /// Formulario para crear nueva devolución.
    /// La creación se hace desde la venta (QuickCreate); esta ruta solo redirige.
    /// </summary>
    [HttpGet]
    public IActionResult Create(int? ventaId)
    {
        TempData["Info"] = "Una devolución se empieza desde la venta: buscala en Ventas y elegí «Devolver productos».";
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

        var admiteDevolucion = await _devolucionService.PuedeDevolverVentaAsync(ventaId);
        var quedanUnidades = itemsDisponibles.Any(i => i.Preview.CantidadDisponible > 0);
        var puedeDevolver = admiteDevolucion && quedanUnidades;
        // Por qué no se puede, dicho antes de cargar nada. El registro lo vuelve a validar el servicio.
        var motivoBloqueo = !venta.PuedeCrearDevolucion ? "Solo se devuelven productos de ventas confirmadas, facturadas o entregadas."
            : !admiteDevolucion ? $"Pasaron {diasDesdeVenta} días desde la venta: ya no está en plazo para devolver."
            : !quedanUnidades ? "Todo lo que se vendió ya está en otra devolución."
            : CreditoVigente(venta) ? "La venta tiene un crédito personal vigente. Para devolver, primero hay que cancelar o saldar ese crédito."
            : null;

        // Lo pagado en dólares billete se reembolsa en dólares: acá solo se avisa; el importe lo calcula el servicio al completar.
        var cobradaEnDolares = permiteImpactoCaja && await _devolucionService.ObtenerReembolsoEnDolaresAsync(new Devolucion
        {
            VentaId = ventaId,
            TipoResolucion = TipoResolucionDevolucion.ReembolsoDinero,
            TotalDevolucion = itemsDisponibles.Sum(i => i.Preview.Remanente)
        }) is not null;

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
                motivoBloqueo,
                permiteImpactoCaja,
                cobradaEnDolares,
                mensajeCaja = permiteImpactoCaja
                    ? "Al completar la devolución, el dinero sale de la caja."
                    : "Esta venta no se cobró por caja: no se puede reembolsar en efectivo.",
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
                return BadRequest(new { success = false, message = "Esta venta ya no está en plazo para devolver." });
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
                        message = $"La cantidad a devolver de {item.ProductoNombre} es mayor que la que se puede devolver."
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
                id = creada.Id,
                url = Url.Action(nameof(Detalles), new { id = creada.Id }),
                numeroDevolucion = creada.NumeroDevolucion,
                message = $"Devolución {creada.NumeroDevolucion} creada. Falta aprobarla."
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

        var abierta = DevolucionEstadoUi.Paso(devolucion) != PasoDevolucion.Ninguno;
        var usuario = _currentUser.GetUsername();
        var cajaAbierta = !abierta || await _cajaService.ObtenerAperturaActivaParaUsuarioAsync(usuario) is not null;

        return View(new DevolucionDetallesViewModel
        {
            Devolucion = devolucion,
            Detalles = devolucion.Detalles.ToList(),
            NotaCredito = devolucion.NotaCredito,
            RMA = devolucion.RMA,
            ReembolsoEnDolares = await _devolucionService.ObtenerReembolsoEnDolaresAsync(devolucion),
            VentaCobradaPorCaja = devolucion.Venta is null || _devolucionService.PermiteImpactoCaja(devolucion.Venta.TipoPago),
            CreditoVigente = abierta && CreditoVigente(await _ventaService.GetByIdAsync(devolucion.VentaId)),
            CajaAbierta = cajaAbierta,
            TurnoAnteriorAbierto = !cajaAbierta
                && (await _cajaService.ObtenerAperturasAbiertasAsync()).Any(a => a.UsuarioApertura == usuario),
            NotaInterna = NotaInterna(devolucion),
            // El reclamo solo se puede crear sobre una devolución aprobada que todavía no lo tiene.
            Proveedores = devolucion.Estado == EstadoDevolucion.Aprobada && devolucion.RMA == null && User.TienePermiso("rmas", "create")
                ? (await _proveedorService.GetAllAsync())
                    .Where(p => p.Activo && !p.IsDeleted)
                    .OrderBy(p => p.RazonSocial)
                    .Select(p => new SelectListItem(p.RazonSocial, p.Id.ToString()))
                    .ToList()
                : null,
            Cambio = await CambioPorEntregarAsync(devolucion, cajaAbierta),
            SeLlevo = devolucion.Estado == EstadoDevolucion.Completada && DevolucionEstadoUi.EsCambio(devolucion.TipoResolucion)
                ? await _devolucionService.ObtenerEntregadoEnCambioAsync(devolucion)
                : null,
            DineroDelCambio = await _devolucionService.ObtenerDineroDelCambioAsync(devolucion)
        });
    }

    /// <summary>Lo que se entrega al completar un cambio aprobado, con lo ya cargado si el servidor rechazó el envío; null si no corresponde.</summary>
    private async Task<CambioEntregaViewModel?> CambioPorEntregarAsync(Devolucion devolucion, bool cajaAbierta)
    {
        if (devolucion.Estado != EstadoDevolucion.Aprobada || !DevolucionEstadoUi.EsCambio(devolucion.TipoResolucion))
            return null;

        var escrito = CambioEscrito(devolucion.Id);
        return new CambioEntregaViewModel
        {
            EligeProducto = devolucion.TipoResolucion == TipoResolucionDevolucion.CambioOtroProducto,
            Productos = await _devolucionService.ObtenerEntregaDeCambioAsync(devolucion, escrito),
            Escrito = escrito,
            Renglones = Math.Max(3, devolucion.Detalles.Count),
            CantidadDevuelta = devolucion.Detalles.Sum(d => d.Cantidad),
            // La misma cuenta que al completar, con lo cargado: sin JavaScript (o al volver de un rechazo) la diferencia ya se ve.
            Diferencia = await _devolucionService.ObtenerDiferenciaDeCambioAsync(devolucion, escrito),
            Eleccion = EleccionEscrita(devolucion.Id),
            CajaAbierta = cajaAbierta,
            UrlDiferencia = Url.Action(nameof(CambioDiferencia), new { id = devolucion.Id })
        };
    }

    /// <summary>Lo escrito con el rechazo de <see cref="Completar"/> (ver <see cref="ConservaLoEscritoAttribute"/>); null si no es de este formulario.</summary>
    private IDictionary<string, string>? EscritoAlCompletar(int devolucionId) =>
        TempData.Peek("Escrito") is IDictionary<string, string> escrito
        && escrito["accion"] == nameof(Completar) && escrito["para"] == ParaQuien(devolucionId, User)
            ? escrito
            : null;

    /// <summary>Los renglones que quedaron guardados con el rechazo de <see cref="Completar"/>.</summary>
    private List<CambioEntregaRenglon> CambioEscrito(int devolucionId)
    {
        var renglones = new List<CambioEntregaRenglon>();
        if (EscritoAlCompletar(devolucionId) is not { } escrito)
            return renglones;

        for (var i = 0; escrito.TryGetValue($"seLleva[{i}].Codigo", out var codigo); i++)
        {
            renglones.Add(new CambioEntregaRenglon
            {
                Codigo = codigo,
                Cantidad = escrito.TryGetValue($"seLleva[{i}].Cantidad", out var cantidad) ? Entero(cantidad) : null,
                Unidades = escrito.TryGetValue($"seLleva[{i}].Unidades", out var unidades) ? unidades.Split(',').Select(Entero).ToList() : []
            });
        }
        return renglones;

        static int? Entero(string texto) => int.TryParse(texto, out var numero) ? numero : null;
    }

    /// <summary>Cómo se había elegido resolver la diferencia, si el servidor rechazó el envío.</summary>
    private CambioDiferenciaEleccion? EleccionEscrita(int devolucionId)
    {
        if (EscritoAlCompletar(devolucionId) is not { } escrito)
            return null;

        return new CambioDiferenciaEleccion
        {
            Saldo = escrito.TryGetValue("diferencia.Saldo", out var saldo) && Enum.TryParse<SaldoDeCambio>(saldo, out var s) && Enum.IsDefined(s) ? s : null,
            Medio = escrito.TryGetValue("diferencia.Medio", out var medio) && Enum.TryParse<TipoPago>(medio, out var m)
                && m is TipoPago.Efectivo or TipoPago.Transferencia ? m : null
        };
    }

    /// <summary>Mismo criterio que valida el servicio al registrar, aprobar y completar: acá solo se usa para avisar antes.</summary>
    private static bool CreditoVigente(VentaViewModel? venta) =>
        venta?.CreditoEstado is not (null or EstadoCredito.Finalizado or EstadoCredito.Rechazado or EstadoCredito.Cancelado);

    /// <summary>
    /// Las observaciones internas sin el texto que el sistema escribe al registrar (repite la resolución y la forma de pago, que ya
    /// están en pantalla). En una rechazada o cancelada son el motivo y se muestran como tal.
    /// </summary>
    private string? NotaInterna(Devolucion devolucion)
    {
        var texto = devolucion.ObservacionesInternas?.Trim();
        if (string.IsNullOrEmpty(texto) || devolucion.Estado is EstadoDevolucion.Rechazada or EstadoDevolucion.Cancelada)
            return null;

        foreach (var conEgreso in new[] { true, false })
        {
            var automatico = _devolucionService.ConstruirObservacionesInternas(
                devolucion.TipoResolucion, conEgreso, devolucion.Venta?.TipoPago ?? TipoPago.Efectivo);
            if (texto.StartsWith(automatico, StringComparison.Ordinal))
                texto = texto[automatico.Length..].Trim(' ', '|', '\n', '\r');
        }
        // La etiqueta entre corchetes con que el sistema marca cada constancia no le dice nada a quien lee.
        texto = System.Text.RegularExpressions.Regex.Replace(texto, @"\[[^\]]+\]\s*", string.Empty);
        return texto.Length > 0 ? texto : null;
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
                TempData["Error"] = PantallaDesactualizada;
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
                TipoResolucionDevolucion.NotaCredito => "Devolución aprobada. Ya está la nota de crédito a favor del cliente.",
                TipoResolucionDevolucion.ReembolsoDinero => "Devolución aprobada. Falta completarla para que caja devuelva el dinero.",
                _ => "Devolución aprobada. Falta completarla cuando se haga el cambio."
            };
        }
        catch (Exception ex)
        {
            TempData["Error"] = MensajeDeError(ex, "aprobar la devolución", id);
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
            TempData["Error"] = "Escribí por qué se rechaza.";
            return RedirectToAction(nameof(Detalles), new { id });
        }

        if (motivo.Trim().Length > 500)
        {
            TempData["Error"] = "El motivo no puede superar los 500 caracteres.";
            return RedirectToAction(nameof(Detalles), new { id });
        }

        if (rowVersion is null || rowVersion.Length == 0)
        {
            TempData["Error"] = PantallaDesactualizada;
            return RedirectToAction(nameof(Detalles), new { id });
        }

        try
        {
            await _devolucionService.RechazarDevolucionAsync(id, motivo, rowVersion);
            TempData["Success"] = "Devolución rechazada.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = MensajeDeError(ex, "rechazar la devolución", id);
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
            TempData["Error"] = "Escribí por qué se cancela.";
            return RedirectToAction(nameof(Detalles), new { id });
        }

        if (rowVersion is null || rowVersion.Length == 0)
        {
            TempData["Error"] = PantallaDesactualizada;
            return RedirectToAction(nameof(Detalles), new { id });
        }

        try
        {
            await _devolucionService.CancelarDevolucionAsync(id, motivo, rowVersion);
            TempData["Success"] = "Devolución cancelada.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = MensajeDeError(ex, "cancelar la devolución", id);
        }

        return RedirectToAction(nameof(Detalles), new { id });
    }

    /// <summary>
    /// Completar devolución (procesar stock). En un cambio, <paramref name="seLleva"/> dice qué se lleva el cliente.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "devoluciones", Accion = "complete")]
    [ConservaLoEscrito("seLleva*", "diferencia*")]
    public async Task<IActionResult> Completar(
        int id, byte[]? rowVersion, List<CambioEntregaRenglon>? seLleva = null, CambioDiferenciaEleccion? diferencia = null)
    {
        try
        {
            if (rowVersion is null || rowVersion.Length == 0)
            {
                TempData["Error"] = PantallaDesactualizada;
                return RedirectToAction(nameof(Detalles), new { id });
            }

            var devolucion = await _devolucionService.CompletarDevolucionAsync(id, rowVersion, seLleva, diferencia);
            TempData["Success"] = DevolucionEstadoUi.EsCambio(devolucion.TipoResolucion)
                ? $"Devolución completada. Lo que se llevó el cliente ya salió del stock.{await FraseDelDineroAsync(devolucion)}"
                : "Devolución completada.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = MensajeDeError(ex, "completar la devolución", id);
        }

        return RedirectToAction(nameof(Detalles), new { id });
    }

    /// <summary>
    /// Cómo se resolvió el dinero del cambio, para el aviso. Se lee después de completar: si esa lectura falla, la devolución ya quedó
    /// completada y el aviso lo dice igual (el detalle muestra el resumen).
    /// </summary>
    private async Task<string> FraseDelDineroAsync(Devolucion devolucion)
    {
        try
        {
            var dinero = await _devolucionService.ObtenerDineroDelCambioAsync(devolucion);
            return dinero is null ? "" : " " + dinero.Frase;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "La devolución {DevolucionId} quedó completada pero no se pudo leer cómo se resolvió el dinero", devolucion.Id);
            return "";
        }
    }

    /// <summary>
    /// La diferencia de precio de un cambio por otro producto con lo que se está cargando, para mostrarla en el diálogo de completar. Es el mismo
    /// cálculo que hace el servidor al completar y no escribe nada; la pantalla solo la muestra.
    /// </summary>
    [HttpGet]
    [PermisoRequerido(Modulo = "devoluciones", Accion = "complete")]
    public async Task<IActionResult> CambioDiferencia(int id, List<CambioEntregaRenglon>? seLleva = null)
    {
        var devolucion = await _devolucionService.ObtenerDevolucionAsync(id);
        if (devolucion is not { Estado: EstadoDevolucion.Aprobada, TipoResolucion: TipoResolucionDevolucion.CambioOtroProducto })
            return NotFound(new { success = false, message = "No hay un cambio por otro producto para completar." });

        var calculo = (await _devolucionService.ObtenerDiferenciaDeCambioAsync(devolucion, seLleva ?? []))!;
        var cajaAbierta = await _cajaService.ObtenerAperturaActivaParaUsuarioAsync(_currentUser.GetUsername()) is not null;
        // Importes y textos salen del servidor: la pantalla solo los pinta.
        return Json(new
        {
            success = true,
            devuelto = calculo.ValorDevuelto,
            seLleva = calculo.ValorSeLleva,
            diferencia = calculo.Diferencia,
            centavos = calculo.Centavos,
            aCobrar = calculo.ACobrar,
            saldo = calculo.SaldoADevolver,
            saldoConTope = calculo.SaldoConTope,
            saldoEnDolares = calculo.SaldoEnDolares?.MontoUsd,
            admiteReembolso = calculo.AdmiteReembolso,
            reembolsoPosible = calculo.ReembolsoPosible(cajaAbierta),
            cajaAbierta,
            bloqueo = calculo.Bloqueo,
            cuenta = calculo.Cuenta,
            ayudaReembolso = calculo.AyudaReembolso(cajaAbierta),
            avisoCaja = calculo.AvisoCaja(cajaAbierta)
        });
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
    /// Los reclamos al proveedor no tienen listado propio: están en cada devolución.
    /// </summary>
    public IActionResult RMAs(DateTime? desde, DateTime? hasta)
    {
        TempData["Info"] = "Los reclamos al proveedor se crean y se ven dentro de cada devolución.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Crear el reclamo al proveedor (RMA) de una devolución
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "rmas", Accion = "create")]
    [ConservaLoEscrito("proveedorId", "motivoSolicitud")]
    public async Task<IActionResult> CrearRMA(int devolucionId, int proveedorId, string motivoSolicitud, byte[]? devolucionRowVersion)
    {
        if (string.IsNullOrWhiteSpace(motivoSolicitud) || motivoSolicitud.Trim().Length > 1000)
        {
            TempData["Error"] = "Escribí por qué se reclama, en 1000 caracteres como máximo.";
            return RedirectToAction(nameof(Detalles), new { id = devolucionId });
        }

        try
        {
            if (devolucionRowVersion is null || devolucionRowVersion.Length == 0)
            {
                TempData["Error"] = PantallaDesactualizada;
                return RedirectToAction(nameof(Detalles), new { id = devolucionId });
            }

            var rma = new RMA
            {
                DevolucionId = devolucionId,
                ProveedorId = proveedorId,
                MotivoSolicitud = motivoSolicitud
            };

            await _devolucionService.CrearRMAAsync(rma, devolucionRowVersion);
            TempData["Success"] = $"Reclamo al proveedor {rma.NumeroRMA} creado.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = MensajeDeError(ex, "crear el reclamo al proveedor", devolucionId);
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
            ClienteNombre = DevolucionEstadoUi.Cliente(cliente),
            ClienteDocumento = DevolucionEstadoUi.Documento(cliente),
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
            TempData["Error"] = "No se puede vincular el comprobante fiscal en esta instalación.";
            return RedirectToAction(nameof(Detalles), new { id });
        }

        var devolucion = await _devolucionService.ObtenerDevolucionAsync(id);
        if (devolucion?.NotaCredito == null)
        {
            TempData["Error"] = "Esta devolución no tiene nota de crédito para vincular.";
            return RedirectToAction(nameof(Detalles), new { id });
        }

        var resultado = await _ncFiscalExterna.RegistrarAsync(devolucion.NotaCredito.Id, request);
        if (resultado.Exitoso)
            TempData["Success"] = "Comprobante fiscal vinculado.";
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
        TempData["Info"] = "Todavía no hay estadísticas de devoluciones.";
        return RedirectToAction(nameof(Index));
    }

    #endregion

    #region Métodos Privados

    /// <summary>
    /// El rechazo vuelve por redirección: lo escrito viaja con el aviso para que el formulario no quede vacío.
    /// Lleva el nombre de la acción porque «motivo» lo usan Rechazar y Cancelar, y la devolución y el usuario porque TempData es de todo
    /// el navegador: otra pestaña, u otra persona que ingrese después, no tiene que encontrar estos datos en su formulario.
    /// </summary>
    /// <param name="campos">Nombres de los campos; con «*» al final, todos los que empiezan así.</param>
    private sealed class ConservaLoEscritoAttribute(params string[] campos) : ActionFilterAttribute
    {
        public override void OnActionExecuted(ActionExecutedContext context)
        {
            var tempData = ((Controller)context.Controller).TempData;
            if (tempData.Peek("Error") is null || (context.Result as RedirectToActionResult)?.RouteValues?["id"] is not { } devolucionId)
                return;

            var form = context.HttpContext.Request.Form;
            var escrito = campos
                .SelectMany(campo => campo.EndsWith('*') ? form.Keys.Where(clave => clave.StartsWith(campo[..^1], StringComparison.Ordinal)) : [campo])
                .ToDictionary(campo => campo, campo => form[campo].ToString());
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

    /// <summary>Lo que explica una regla se muestra tal cual; una falla técnica se registra y se dice en simple.</summary>
    private string MensajeDeError(Exception ex, string accion, int devolucionId)
    {
        if (ex is InvalidOperationException or KeyNotFoundException or ArgumentException)
            return ex.Message;

        _logger.LogError(ex, "No se pudo {Accion} {DevolucionId}", accion, devolucionId);
        return $"No se pudo {accion}. Volvé a intentar; si sigue pasando, avisá a quien administra el sistema.";
    }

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
