using TheBuryProject.Services;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    [Authorize]
    [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionVer)]
    public class OrdenCompraController : Controller
    {
        private const string ModuloCompras = "ordenescompra";
        private const string AccionVer = "view";
        private const string AccionCrear = "create";
        private const string AccionActualizar = "update";
        private const string AccionRecepcionar = "receive";
        private const string AccionCancelar = "cancel";

        private readonly IOrdenCompraService _ordenCompraService;
        private readonly IProveedorService _proveedorService;
        private readonly IProductoService _productoService;
        private readonly IMarcaService _marcaService;
        private readonly IMapper _mapper;
        private readonly ILogger<OrdenCompraController> _logger;

        public OrdenCompraController(
            IOrdenCompraService ordenCompraService,
            IProveedorService proveedorService,
            IProductoService productoService,
            IMarcaService marcaService,
            IMapper mapper,
            ILogger<OrdenCompraController> logger)
        {
            _ordenCompraService = ordenCompraService;
            _proveedorService = proveedorService;
            _productoService = productoService;
            _marcaService = marcaService;
            _mapper = mapper;
            _logger = logger;
        }

        #region CRUD — Index / Detalle / Crear / Editar / Eliminar

        // GET: OrdenCompra
        // Con parcial=true responde solo la región de resultados: la búsqueda en vivo (erp-listado.js) la reemplaza.
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionVer)]
        public async Task<IActionResult> Index(OrdenCompraFilterViewModel filter, bool parcial = false)
        {
            var proveedores = await _proveedorService.GetAllAsync();
            var proveedorEnContexto = filter.ProveedorId is { } proveedorId
                ? proveedores.FirstOrDefault(p => p.Id == proveedorId)?.RazonSocial
                : null;
            var marcas = (await _marcaService.GetAllAsync()).OrderBy(m => m.Nombre)
                .Select(m => new { m.Id, Nombre = m.Activo ? m.Nombre : m.Nombre + " (inactiva)" });

            OrdenCompraListadoViewModel Modelo(OrdenesCompraPagina? resultado) => new()
            {
                Filtro = filter,
                Pagina = new PaginatedResult<OrdenCompraViewModel>
                {
                    Items = resultado is null ? [] : _mapper.Map<List<OrdenCompraViewModel>>(resultado.Items),
                    TotalRecords = resultado?.Total ?? 0,
                    PageNumber = resultado?.Pagina ?? 1,
                    PageSize = resultado?.TamanoPagina ?? OrdenCompraService.TamanoPaginaListado
                },
                Conteos = resultado?.Conteos ?? new ConteosOrdenesCompra(0, 0, 0, 0, 0),
                TotalSinCanceladas = resultado?.TotalSinCanceladas ?? 0m,
                ProveedorEnContexto = proveedorEnContexto,
                Proveedores = new SelectList(proveedores.OrderBy(p => p.RazonSocial), "Id", "RazonSocial", filter.ProveedorId),
                Marcas = new SelectList(marcas, "Id", "Nombre", filter.MarcaId)
            };

            OrdenCompraListadoViewModel modelo;
            try
            {
                modelo = Modelo(await _ordenCompraService.SearchAsync(filter));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener las órdenes de compra");
                // La búsqueda en vivo, ante un error, recarga la pantalla entera: ahí se muestra el aviso.
                if (parcial) return StatusCode(StatusCodes.Status500InternalServerError);
                TempData["Error"] = "Error al cargar las órdenes de compra";
                modelo = Modelo(null);
            }

            return parcial ? PartialView("_OrdenesResultados", modelo) : View("Index_tw", modelo);
        }

        // GET: OrdenCompra/Details/5
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionVer)]
        public async Task<IActionResult> Details(int id)
        {
            try
            {
                var orden = await _ordenCompraService.GetByIdAsync(id);
                if (orden == null)
                {
                    TempData["Error"] = "Orden de compra no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                var viewModel = _mapper.Map<OrdenCompraViewModel>(orden);
                return View("Details_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener la orden de compra {Id}", id);
                TempData["Error"] = "Error al cargar los detalles de la orden";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: OrdenCompra/Create
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionCrear)]
        public async Task<IActionResult> Create(int? productoId = null, int? proveedorId = null)
        {
            try
            {
                await CargarDatosSelectListsAsync(proveedorId);

                // Generar número de orden automáticamente
                var numeroOrden = await _ordenCompraService.GenerarNumeroOrdenAsync();

                var viewModel = new OrdenCompraViewModel
                {
                    Numero = numeroOrden,
                    FechaEmision = RelojComercial.Sistema.InicioDiaComercial,
                    Estado = EstadoOrdenCompra.Borrador
                };

                // Desde la ficha del proveedor el formulario lo muestra fijo (con «Elegir otro proveedor»). Es solo un valor
                // inicial: el alta valida el proveedor igual que siempre.
                if (proveedorId.HasValue)
                {
                    viewModel.ProveedorId = proveedorId.Value;
                    ViewData["ProveedorFijo"] = true;
                }

                // Pre-cargar un detalle cuando se llega desde "Reponer" (dashboard / alertas de stock)
                if (productoId.HasValue)
                {
                    var producto = await _productoService.GetByIdAsync(productoId.Value);
                    if (producto != null)
                    {
                        var sugerida = (int)Math.Ceiling((producto.StockMinimo * 3) - producto.StockActual);
                        if (sugerida < 1) sugerida = 1;

                        viewModel.Detalles.Add(new OrdenCompraDetalleViewModel
                        {
                            ProductoId = producto.Id,
                            ProductoNombre = producto.Nombre,
                            ProductoCodigo = producto.Codigo,
                            Cantidad = sugerida,
                            PrecioUnitario = producto.PrecioCompra,
                            Subtotal = sugerida * producto.PrecioCompra
                        });
                    }
                }

                return View("Create_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el formulario de creación");
                TempData["Error"] = "Error al cargar el formulario";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: OrdenCompra/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionCrear)]
        public async Task<IActionResult> Create(OrdenCompraViewModel viewModel, bool proveedorFijo = false)
        {
            // Si vuelve al formulario por un error, el proveedor sigue como venía (fijo desde su ficha o a elegir).
            ViewData["ProveedorFijo"] = proveedorFijo;
            try
            {
                if (!ModelState.IsValid)
                {
                    await CargarDatosSelectListsAsync(viewModel.ProveedorId);
                    return View("Create_tw", viewModel);
                }

                // Validar que tenga al menos un detalle
                if (viewModel.Detalles == null || !viewModel.Detalles.Any())
                {
                    ModelState.AddModelError("", "Debe agregar al menos un producto a la orden");
                    await CargarDatosSelectListsAsync(viewModel.ProveedorId);
                    return View("Create_tw", viewModel);
                }

                var orden = _mapper.Map<OrdenCompra>(viewModel);
                await _ordenCompraService.CreateAsync(orden);

                TempData["Success"] = $"Orden de compra {orden.Numero} creada exitosamente";
                return RedirectToAction(nameof(Details), new { id = orden.Id });
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                await CargarDatosSelectListsAsync(viewModel.ProveedorId);
                return View("Create_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear la orden de compra");
                ModelState.AddModelError("", "Error al crear la orden de compra");
                await CargarDatosSelectListsAsync(viewModel.ProveedorId);
                return View("Create_tw", viewModel);
            }
        }

        // GET: OrdenCompra/Edit/5
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionActualizar)]
        public async Task<IActionResult> Edit(int id)
        {
            try
            {
                var orden = await _ordenCompraService.GetByIdAsync(id);
                if (orden == null)
                {
                    TempData["Error"] = "Orden de compra no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                if (!EsEditable(orden.Estado))
                {
                    TempData["Error"] = "Solo se pueden editar órdenes en estado Borrador o Enviada";
                    return RedirectToAction(nameof(Details), new { id });
                }

                var viewModel = _mapper.Map<OrdenCompraViewModel>(orden);
                await CargarDatosSelectListsAsync(viewModel.ProveedorId);
                return View("Create_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar la orden de compra {Id} para edición", id);
                TempData["Error"] = "Error al cargar la orden para edición";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: OrdenCompra/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionActualizar)]
        public async Task<IActionResult> Edit(int id, OrdenCompraViewModel viewModel)
        {
            if (id != viewModel.Id)
            {
                TempData["Error"] = "Orden de compra no encontrada";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                if (!ModelState.IsValid)
                {
                    await CargarDatosSelectListsAsync(viewModel.ProveedorId);
                    return View("Create_tw", viewModel);
                }

                if (viewModel.Detalles == null || !viewModel.Detalles.Any())
                {
                    ModelState.AddModelError("", "Debe agregar al menos un producto a la orden");
                    await CargarDatosSelectListsAsync(viewModel.ProveedorId);
                    return View("Create_tw", viewModel);
                }

                var orden = _mapper.Map<OrdenCompra>(viewModel);
                await _ordenCompraService.UpdateAsync(orden);

                TempData["Success"] = $"Orden de compra {orden.Numero} actualizada exitosamente";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                await CargarDatosSelectListsAsync(viewModel.ProveedorId);
                return View("Create_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar la orden de compra {Id}", id);
                ModelState.AddModelError("", "Error al actualizar la orden de compra");
                await CargarDatosSelectListsAsync(viewModel.ProveedorId);
                return View("Create_tw", viewModel);
            }
        }

        private static bool EsEditable(EstadoOrdenCompra estado) =>
            estado == EstadoOrdenCompra.Borrador || estado == EstadoOrdenCompra.Enviada;

        // GET: OrdenCompra/Delete/5
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionCancelar)]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var orden = await _ordenCompraService.GetByIdAsync(id);
                if (orden == null)
                {
                    TempData["Error"] = "Orden de compra no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                if (orden.Estado == EstadoOrdenCompra.Recibida || orden.Estado == EstadoOrdenCompra.EnTransito)
                {
                    TempData["Error"] = "No se puede eliminar una orden en tránsito o recibida";
                    return RedirectToAction(nameof(Details), new { id });
                }

                if (orden.Detalles?.Any(d => d.CantidadRecibida > 0) == true)
                {
                    TempData["Error"] = "No se puede eliminar una orden con mercadería ya recepcionada: el stock ingresado y el Kardex referencian su número. Dejala como Cancelada.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                var viewModel = _mapper.Map<OrdenCompraViewModel>(orden);
                return View("Delete_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar la orden de compra {Id} para eliminación", id);
                TempData["Error"] = "Error al cargar la orden";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: OrdenCompra/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionCancelar)]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                if (await _ordenCompraService.DeleteAsync(id))
                {
                    TempData["Success"] = "Orden de compra eliminada exitosamente";
                }
                else
                {
                    // DeleteAsync devuelve false solo si la orden no existe o ya estaba dada de baja.
                    TempData["Error"] = "No se eliminó: la orden de compra no existe o ya había sido eliminada.";
                }

                return RedirectToAction(nameof(Index));
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
                return RedirectToAction(nameof(Delete), new { id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar la orden de compra {Id}", id);
                TempData["Error"] = "Error al eliminar la orden de compra";
                return RedirectToAction(nameof(Delete), new { id });
            }
        }

        #endregion

        #region Operaciones especiales — Cambiar estado / Recepcionar

        // POST: OrdenCompra/CambiarEstado
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionActualizar)]
        public async Task<IActionResult> CambiarEstado(int id, EstadoOrdenCompra nuevoEstado, bool desdeIndex = false)
        {
            IActionResult Volver() => desdeIndex
                ? RedirectToAction(nameof(Index))
                : RedirectToAction(nameof(Details), new { id });

            // COM-S-007: marcar una orden como Recibida es una recepción; con ordenescompra.update alcanzaba para saltarse el
            // permiso de recepción (ordenescompra.receive) que sí exige Recepcionar.
            if (nuevoEstado == EstadoOrdenCompra.Recibida && !User.TienePermiso(ModuloCompras, AccionRecepcionar))
            {
                TempData["Error"] = "Marcar una orden como recibida requiere el permiso de recepción de compras.";
                return Volver();
            }

            // H9-M6: cancelar tiene su propio permiso (ordenescompra.cancel), como Delete; con update alcanzaba para cancelar.
            if (nuevoEstado == EstadoOrdenCompra.Cancelada && !User.TienePermiso(ModuloCompras, AccionCancelar))
            {
                TempData["Error"] = "Cancelar una orden de compra requiere el permiso de cancelación de compras.";
                return Volver();
            }

            try
            {
                if (desdeIndex)
                {
                    // Desde el listado solo vale el cambio que ofrecía la fila (OrdenCompraAccionesUi, el mismo cálculo que la
                    // dibuja): si la orden cambió mientras tanto, la fila quedó vieja. La recepción va por Recepcionar.
                    var actual = (await _ordenCompraService.GetByIdAsync(id))?.Estado;
                    if (actual is null || !OrdenCompraAccionesUi.Para(actual.Value, PermisosOrdenCompraUi.De(User)).OfreceCambioA(nuevoEstado))
                    {
                        TempData["Error"] = "El estado de la orden cambió o la transición no es válida";
                        return Volver();
                    }
                }

                var resultado = await _ordenCompraService.CambiarEstadoAsync(id, nuevoEstado);
                if (resultado)
                {
                    TempData["Success"] = $"Estado cambiado a {OrdenCompraUiHelper.EstadoNombre(nuevoEstado)} exitosamente";
                }
                else
                {
                    TempData["Error"] = "No se pudo cambiar el estado";
                }

                return Volver();
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
                return Volver();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cambiar el estado de la orden {Id}", id);
                TempData["Error"] = "Error al cambiar el estado";
                return Volver();
            }
        }
        // GET: OrdenCompra/Recepcionar/5
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionRecepcionar)]
        public async Task<IActionResult> Recepcionar(int id)
        {
            try
            {
                var orden = await _ordenCompraService.GetByIdAsync(id);

                if (orden == null)
                {
                    TempData["Error"] = "Orden no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                // Solo se puede recepcionar si está confirmada o en tránsito
                if (orden.Estado != EstadoOrdenCompra.Confirmada &&
                    orden.Estado != EstadoOrdenCompra.EnTransito)
                {
                    TempData["Error"] = "Solo se pueden recepcionar órdenes confirmadas o en tránsito";
                    return RedirectToAction(nameof(Details), new { id });
                }

                // La recepción vive en Details; esta ruta se mantiene por compatibilidad de enlaces
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar orden para recepción {Id}", id);
                TempData["Error"] = "Error al cargar la orden";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: OrdenCompra/Recepcionar/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionRecepcionar)]
        public async Task<IActionResult> Recepcionar(int id, byte[] rowVersion, List<RecepcionDetalleViewModel> detalles)
        {
            try
            {
                // Las cantidades son enteras: «9,5» no se enlaza al int y quedaba en 0, así que se recibían las otras líneas y
                // esa se descartaba sin avisar. Si algún valor enviado de los detalles no se pudo enlazar, no se recibe nada.
                // Un campo vacío no es un error: es «nada que recepcionar» en esa línea (el formulario lo muestra como 0).
                var enlaceFallido = ModelState.Any(e =>
                    e.Key.StartsWith(nameof(detalles) + "[", StringComparison.OrdinalIgnoreCase)
                    && e.Value is { Errors.Count: > 0 } entrada
                    && !string.IsNullOrWhiteSpace(entrada.AttemptedValue));
                if (enlaceFallido)
                {
                    TempData["Error"] = "Las cantidades a recepcionar deben ser números enteros.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                // Validar que al menos se haya recepcionado algo
                if (detalles == null || !detalles.Any(d => d.CantidadARecepcionar > 0))
                {
                    TempData["Error"] = "Debe recepcionar al menos un producto";
                    return RedirectToAction(nameof(Details), new { id });
                }

                await _ordenCompraService.RecepcionarAsync(id, rowVersion, detalles);

                TempData["Success"] = "Mercadería recepcionada exitosamente";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al recepcionar orden {Id}", id);
                TempData["Error"] = "Error al recepcionar mercadería";
                return RedirectToAction(nameof(Details), new { id });
            }
        }
        #endregion

        #region Métodos auxiliares

        // Helper: Cargar datos para los SelectLists
        private async Task CargarDatosSelectListsAsync(int? proveedorIdSeleccionado = null)
        {
            var proveedores = (await _proveedorService.SearchAsync(soloActivos: true)).ToList();
            // Una orden ya hecha conserva su proveedor aunque esté inactivo: sin él en la lista, el formulario quedaba en
            // «Seleccione un proveedor» y no se podía guardar sin pasarla a otro. Una orden nueva o el cambio a un proveedor
            // inactivo los rechaza el servicio.
            if (proveedorIdSeleccionado is int seleccionadoId && proveedores.All(p => p.Id != seleccionadoId)
                && await _proveedorService.GetByIdAsync(seleccionadoId) is { } seleccionado)
                proveedores.Add(seleccionado);
            ViewBag.Proveedores = new SelectList(
                proveedores.Select(p => new { p.Id, RazonSocial = p.Activo ? p.RazonSocial : $"{p.RazonSocial} (inactivo)" }),
                "Id", "RazonSocial", proveedorIdSeleccionado);

            var productos = (await _productoService.SearchAsync(soloActivos: true)).ToList();
            ViewBag.Productos = new SelectList(productos, "Id", "Nombre");
            // PorcentajeIva alimenta la vista previa del desglose de IVA incluido en el
            // formulario; el cálculo autoritativo lo hace el servicio al guardar.
            ViewBag.ProductosJson = productos
                .Select(p => new
                {
                    p.Id,
                    p.Nombre,
                    p.Codigo,
                    p.PrecioCompra,
                    PorcentajeIva = Services.ProductoIvaResolver.ResolverPorcentajeIVAProducto(p)
                })
                .ToList();
            var productoIdsActivos = productos.Select(p => p.Id).ToHashSet();
            ViewBag.ProveedoresJson = proveedores
                .Select(p => new
                {
                    p.Id,
                    Nombre = p.RazonSocial,
                    ProductoIds = (p.ProveedorProductos ?? new List<ProveedorProducto>())
                        .Where(pp => !pp.IsDeleted && productoIdsActivos.Contains(pp.ProductoId))
                        .Select(pp => pp.ProductoId)
                        .Distinct()
                        .ToList()
                })
                .ToList();

            ViewBag.Estados = new SelectList(Enum.GetValues(typeof(EstadoOrdenCompra)));
        }

        #endregion
    }
}
