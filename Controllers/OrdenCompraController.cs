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
            // El proveedor del filtro se elige con su buscador (Shared/_BuscadorProveedor, OC-04): solo hace falta su nombre, para el
            // buscador y para el «×» del conteo. Solo la pestaña de la ficha (FichaProveedor) lo pone como contexto: el filtro
            // «Proveedor» del listado general conserva la barra del módulo, el buscador y su «×» (descubrimiento, parte 1, §8.1).
            var proveedorNombre = filter.ProveedorId is { } proveedorId
                ? (await _proveedorService.GetByIdAsync(proveedorId))?.RazonSocial
                : null;
            var proveedorEnContexto = filter.FichaProveedor ? proveedorNombre : null;
            var marcas = (await _marcaService.GetAllAsync()).OrderBy(m => m.Nombre)
                .Select(m => new { m.Id, Nombre = m.Activo ? m.Nombre : m.Nombre + " (inactiva)" });

            // «Para facturar» y lo que cada orden tiene en Cuentas por pagar, solo para quien lo ve (S-05).
            var permisos = PermisosOrdenCompraUi.De(User);
            if (filter.Vista == VistaOrdenesCompra.ParaFacturar && !permisos.VerFacturas)
                filter.Vista = VistaOrdenesCompra.Todas;

            async Task<OrdenCompraListadoViewModel> ModeloAsync(OrdenesCompraPagina? resultado)
            {
                var items = resultado is null ? [] : _mapper.Map<List<OrdenCompraViewModel>>(resultado.Items);
                return new()
                {
                    Filtro = filter,
                    Pagina = new PaginatedResult<OrdenCompraViewModel>
                    {
                        Items = items,
                        TotalRecords = resultado?.Total ?? 0,
                        PageNumber = resultado?.Pagina ?? 1,
                        PageSize = resultado?.TamanoPagina ?? OrdenCompraService.TamanoPaginaListado
                    },
                    Conteos = resultado?.Conteos ?? new ConteosOrdenesCompra(0, 0, 0, 0, 0),
                    TotalSinCanceladas = resultado?.TotalSinCanceladas ?? 0m,
                    ProveedorEnContexto = proveedorEnContexto,
                    ProveedorFiltroNombre = proveedorNombre,
                    Marcas = new SelectList(marcas, "Id", "Nombre", filter.MarcaId),
                    Facturacion = permisos.VerFacturas ? await FacturacionDeAsync(items.Select(o => o.Id).ToList()) : null
                };
            }

            OrdenCompraListadoViewModel modelo;
            try
            {
                modelo = await ModeloAsync(await _ordenCompraService.SearchAsync(filter));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener las órdenes de compra");
                // La búsqueda en vivo, ante un error, recarga la pantalla entera: ahí se muestra el aviso.
                if (parcial) return StatusCode(StatusCodes.Status500InternalServerError);
                TempData["Error"] = "No se pudieron cargar las órdenes de compra. Probá de nuevo en un momento.";
                modelo = await ModeloAsync(null);
            }

            return parcial ? PartialView("_OrdenesResultados", modelo) : View("Index_tw", modelo);
        }

        // GET: OrdenCompra/Details/5
        // returnUrl: el listado (con su búsqueda y filtros) o la pantalla de la que se abrió; la ficha ofrece «‹ Volver a …» (S-11).
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionVer)]
        public async Task<IActionResult> Details(int id, string? returnUrl = null)
        {
            try
            {
                var orden = await _ordenCompraService.GetByIdAsync(id);
                if (orden == null)
                {
                    TempData["Error"] = NoEncontrada;
                    return RedirectToAction(nameof(Index));
                }

                var viewModel = _mapper.Map<OrdenCompraViewModel>(orden);
                PrepararVuelta(returnUrl, id, viewModel.ProveedorNombre);
                // S-05: el recorrido muestra la factura y lo que se debe solo a quien ve Cuentas por pagar.
                if (PermisosOrdenCompraUi.De(User).VerFacturas)
                    ViewData["Facturacion"] = (await FacturacionDeAsync([id])).GetValueOrDefault(id, FacturacionOrdenCompra.Vacia);
                // OC-19: la orden impresa lleva el CUIT y la dirección del proveedor.
                if (orden.Proveedor is { } proveedor)
                    ViewData["ProveedorImpresion"] = DatosDelProveedorParaImprimir(proveedor);
                return View("Details_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener la orden de compra {Id}", id);
                TempData["Error"] = "No se pudo abrir la orden. Probá de nuevo en un momento.";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: OrdenCompra/Create
        // returnUrl: de dónde se abrió (la ficha del proveedor, el Catálogo…): «Cancelar» y «‹ Volver a …» vuelven ahí.
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionCrear)]
        public async Task<IActionResult> Create(int? productoId = null, int? proveedorId = null, string? returnUrl = null)
        {
            PrepararVuelta(returnUrl);
            try
            {
                var permisos = OrdenCompraFormularioPermisos.Para(User, esEdicion: false);
                var proveedores = await CargarDatosSelectListsAsync(proveedorId, esEdicion: false);

                // B-5 (P-43): el número se asigna al guardar (OrdenCompraService.CreateAsync); reservarlo al abrir el formulario
                // trababa a la segunda persona que cargaba una orden a la vez y le hacía perder lo cargado.
                var viewModel = new OrdenCompraViewModel
                {
                    Numero = string.Empty,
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

                        // A-4: sin permiso para ver el costo, la línea llega sin precio y se escribe a mano.
                        var precio = permisos.VerCosto ? producto.PrecioCompra : 0m;
                        viewModel.Detalles.Add(new OrdenCompraDetalleViewModel
                        {
                            ProductoId = producto.Id,
                            ProductoNombre = producto.Nombre,
                            ProductoCodigo = producto.Codigo,
                            Cantidad = sugerida,
                            PrecioUnitario = precio,
                            Subtotal = sugerida * precio
                        });

                        // S-07 (OC-11): si un solo proveedor activo tiene el producto asociado, ya viene elegido (se puede cambiar;
                        // no queda fijo). Con varios, el buscador los pone primero con «Tiene este producto».
                        if (!proveedorId.HasValue)
                        {
                            var conElProducto = proveedores
                                .Where(p => p.Activo && (p.ProveedorProductos ?? new List<ProveedorProducto>())
                                    .Any(pp => !pp.IsDeleted && pp.ProductoId == producto.Id))
                                .Take(2)
                                .ToList();
                            if (conElProducto.Count == 1)
                            {
                                viewModel.ProveedorId = conElProducto[0].Id;
                                ViewData["ProveedorNombre"] = conElProducto[0].RazonSocial;
                            }
                        }
                    }
                }

                return View("Create_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el formulario de creación");
                TempData["Error"] = "No se pudo abrir el formulario de la orden. Probá de nuevo en un momento.";
                return this.VolverO(returnUrl, RedirectToAction(nameof(Index)));
            }
        }

        // POST: OrdenCompra/Create
        // returnUrl viaja oculto: un rechazo vuelve al formulario con la misma vuelta, y la orden creada la conserva en su ficha.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionCrear)]
        public async Task<IActionResult> Create(OrdenCompraViewModel viewModel, bool proveedorFijo = false, string? returnUrl = null)
        {
            // Si vuelve al formulario por un error, el proveedor sigue como venía (fijo desde su ficha o a elegir).
            ViewData["ProveedorFijo"] = proveedorFijo;
            PrepararVuelta(returnUrl);
            try
            {
                // OC-14: sin productos se avisa junto con los demás datos para revisar, no recién en el envío siguiente.
                if (viewModel.Detalles == null || !viewModel.Detalles.Any())
                    ModelState.AddModelError(nameof(OrdenCompraViewModel.Detalles), SinProductos);
                if (!ModelState.IsValid)
                {
                    await CargarDatosSelectListsAsync(viewModel.ProveedorId, esEdicion: false);
                    return View("Create_tw", viewModel);
                }

                var orden = _mapper.Map<OrdenCompra>(viewModel);
                await _ordenCompraService.CreateAsync(orden);

                TempData["Success"] = $"Creaste la orden {orden.Numero}.";
                return RedirectToAction(nameof(Details), new { id = orden.Id, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                await CargarDatosSelectListsAsync(viewModel.ProveedorId, esEdicion: false);
                return View("Create_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear la orden de compra");
                ModelState.AddModelError("", "No se pudo guardar la orden. Probá de nuevo en un momento.");
                await CargarDatosSelectListsAsync(viewModel.ProveedorId, esEdicion: false);
                return View("Create_tw", viewModel);
            }
        }

        // GET: OrdenCompra/Edit/5
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionActualizar)]
        public async Task<IActionResult> Edit(int id, string? returnUrl = null)
        {
            try
            {
                var orden = await _ordenCompraService.GetByIdAsync(id);
                if (orden == null)
                {
                    TempData["Error"] = NoEncontrada;
                    return RedirectToAction(nameof(Index));
                }

                if (!EsEditable(orden.Estado))
                {
                    TempData["Error"] = $"La orden {orden.Numero} está {OrdenCompraUiHelper.EstadoNombre(orden.Estado)}: solo se editan las órdenes en Borrador o Enviadas.";
                    return this.VolverO(returnUrl, RedirectToAction(nameof(Details), new { id }));
                }

                var viewModel = _mapper.Map<OrdenCompraViewModel>(orden);
                PrepararVuelta(returnUrl, proveedorNombre: viewModel.ProveedorNombre);
                await CargarDatosSelectListsAsync(viewModel.ProveedorId, esEdicion: true);
                return View("Create_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar la orden de compra {Id} para edición", id);
                TempData["Error"] = "No se pudo abrir la orden para editarla. Probá de nuevo en un momento.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: OrdenCompra/Edit/5
        // returnUrl viaja oculto: un rechazo lo conserva y, al guardar, la ficha de la orden lo sigue ofreciendo como vuelta.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionActualizar)]
        public async Task<IActionResult> Edit(int id, OrdenCompraViewModel viewModel, string? returnUrl = null)
        {
            if (id != viewModel.Id)
            {
                TempData["Error"] = NoEncontrada;
                return RedirectToAction(nameof(Index));
            }

            PrepararVuelta(returnUrl);
            try
            {
                // OC-14: sin productos se avisa junto con los demás datos para revisar, no recién en el envío siguiente.
                if (viewModel.Detalles == null || !viewModel.Detalles.Any())
                    ModelState.AddModelError(nameof(OrdenCompraViewModel.Detalles), SinProductos);
                if (!ModelState.IsValid)
                {
                    await CargarDatosSelectListsAsync(viewModel.ProveedorId, esEdicion: true);
                    return View("Create_tw", viewModel);
                }

                var orden = _mapper.Map<OrdenCompra>(viewModel);
                await _ordenCompraService.UpdateAsync(orden);

                TempData["Success"] = $"Guardaste los cambios de la orden {orden.Numero}.";
                return AFichaDeLaOrden(id, returnUrl);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                await CargarDatosSelectListsAsync(viewModel.ProveedorId, esEdicion: true);
                return View("Create_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar la orden de compra {Id}", id);
                ModelState.AddModelError("", "No se pudieron guardar los cambios de la orden. Probá de nuevo en un momento.");
                await CargarDatosSelectListsAsync(viewModel.ProveedorId, esEdicion: true);
                return View("Create_tw", viewModel);
            }
        }

        // POST: OrdenCompra/AsociarProducto — S-07 (rediseño de Proveedores, tanda 4): «Agregarlo a sus productos» en el formulario de la
        // orden, sin dejarla ni perder lo cargado. Solo suma el producto a los del proveedor (ProveedorService.AsociarProductoAsync:
        // idempotente y sin tocar las demás asociaciones) y responde JSON; la orden no se guarda acá. Pide editar proveedores, el mismo
        // permiso que la ficha del proveedor para sus productos (además de ver órdenes, por el controlador).
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "proveedores", Accion = "update")]
        public async Task<IActionResult> AsociarProducto(int proveedorId, int productoId)
        {
            try
            {
                var resultado = await _proveedorService.AsociarProductoAsync(proveedorId, productoId);
                if (resultado is null)
                    return NotFound(new { success = false, error = "No se encontró el proveedor o el producto. Recargá la página y probá de nuevo." });

                // El nombre va al final: con «S.R.L.» o «S.A.» no lleva otro punto.
                var proveedor = resultado.Proveedor.EndsWith('.') ? resultado.Proveedor : resultado.Proveedor + ".";
                return Json(new
                {
                    success = true,
                    proveedorId,
                    productoId,
                    yaEstaba = !resultado.Cambio,
                    mensaje = resultado.Cambio
                        ? $"«{resultado.Producto}» ya está entre los productos de {proveedor}"
                        : $"«{resultado.Producto}» ya estaba entre los productos de {proveedor}"
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { success = false, error = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al asociar el producto {ProductoId} al proveedor {ProveedorId}", productoId, proveedorId);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { success = false, error = "No se pudo agregar el producto a los del proveedor. Probá de nuevo en un momento." });
            }
        }

        private static bool EsEditable(EstadoOrdenCompra estado) =>
            estado == EstadoOrdenCompra.Borrador || estado == EstadoOrdenCompra.Enviada;

        // GET: OrdenCompra/Delete/5
        // D4 A: eliminar conserva su página. returnUrl: de dónde se abrió (la fila del listado o la ficha de la orden).
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionCancelar)]
        public async Task<IActionResult> Delete(int id, string? returnUrl = null)
        {
            try
            {
                var orden = await _ordenCompraService.GetByIdAsync(id);
                if (orden == null)
                {
                    TempData["Error"] = NoEncontrada;
                    return RedirectToAction(nameof(Index));
                }

                // B-2 (P-41): se elimina solo un borrador, lo mismo que acepta el servicio.
                if (orden.Estado != EstadoOrdenCompra.Borrador)
                {
                    TempData["Error"] = $"La orden {orden.Numero} está {OrdenCompraUiHelper.EstadoNombre(orden.Estado)}: solo se eliminan las órdenes en Borrador.";
                    return this.VolverO(returnUrl, RedirectToAction(nameof(Details), new { id }));
                }

                if (orden.Detalles?.Any(d => d.CantidadRecibida > 0) == true)
                {
                    TempData["Error"] = $"La orden {orden.Numero} ya recibió mercadería y el stock que entró lleva su número: no se puede eliminar. Si no sigue, cancelala.";
                    return this.VolverO(returnUrl, RedirectToAction(nameof(Details), new { id }));
                }

                var viewModel = _mapper.Map<OrdenCompraViewModel>(orden);
                PrepararVuelta(returnUrl, proveedorNombre: viewModel.ProveedorNombre);
                return View("Delete_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar la orden de compra {Id} para eliminación", id);
                TempData["Error"] = "No se pudo abrir la orden. Probá de nuevo en un momento.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: OrdenCompra/Delete/5
        // returnUrl viaja oculto: después de eliminar se vuelve ahí, salvo que sea una pantalla de la orden eliminada.
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionCancelar)]
        public async Task<IActionResult> DeleteConfirmed(int id, string? returnUrl = null)
        {
            try
            {
                // El número, para el mensaje: después de eliminarla ya no se lee.
                var numero = (await _ordenCompraService.GetByIdAsync(id))?.Numero;
                if (await _ordenCompraService.DeleteAsync(id))
                {
                    TempData["Success"] = numero is null ? "Se eliminó la orden de compra." : $"Se eliminó la orden {numero}.";
                }
                else
                {
                    // DeleteAsync devuelve false solo si la orden no existe o ya estaba dada de baja.
                    TempData["Error"] = "No se eliminó: la orden de compra no existe o ya había sido eliminada.";
                }

                return DespuesDeEliminar(id, returnUrl);
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
                return RedirectToAction(nameof(Delete), new { id, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar la orden de compra {Id}", id);
                TempData["Error"] = "No se pudo eliminar la orden. Probá de nuevo en un momento.";
                return RedirectToAction(nameof(Delete), new { id, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
            }
        }

        /// <summary>
        /// Después de eliminar: a <paramref name="returnUrl"/>; si es una pantalla de la orden eliminada (su ficha), adonde volvía esa
        /// pantalla (el listado del que se abrió la ficha); si no queda ninguna, al listado general.
        /// </summary>
        private IActionResult DespuesDeEliminar(int id, string? returnUrl)
        {
            var destino = Url.GetSafeReturnUrl(returnUrl);
            if (destino is not null && OrdenCompraUiHelper.EsDeLaOrden(destino, id))
            {
                destino = Url.GetSafeReturnUrl(OrdenCompraUiHelper.VueltaDe(destino));
                if (destino is not null && OrdenCompraUiHelper.EsDeLaOrden(destino, id))
                    destino = null;
            }
            return destino is not null ? LocalRedirect(destino) : RedirectToAction(nameof(Index));
        }

        #endregion

        #region Operaciones especiales — Cambiar estado / Recepcionar

        // POST: OrdenCompra/CambiarEstado
        // returnUrl: la dirección de la pantalla del formulario (el listado con su búsqueda y filtros, la pestaña de la ficha del
        // proveedor o la ficha de la orden con su propia vuelta): se vuelve ahí. Sin returnUrl, como antes: desdeIndex al listado
        // general y si no a la ficha.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionActualizar)]
        // rowVersion (B-10, P-45): la versión que tenía la pantalla; si la orden cambió desde entonces, el servicio no la pisa.
        public async Task<IActionResult> CambiarEstado(int id, EstadoOrdenCompra nuevoEstado, bool desdeIndex = false, string? returnUrl = null,
            byte[]? rowVersion = null)
        {
            IActionResult Volver() => this.VolverO(returnUrl, desdeIndex
                ? RedirectToAction(nameof(Index))
                : RedirectToAction(nameof(Details), new { id }));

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
                // El número, para los mensajes; y, desde el listado, el estado de ahora.
                var orden = await _ordenCompraService.GetByIdAsync(id);
                if (orden is null)
                {
                    TempData["Error"] = NoEncontrada;
                    return this.VolverO(returnUrl, RedirectToAction(nameof(Index)));
                }

                // Desde el listado solo vale el cambio que ofrecía la fila (OrdenCompraAccionesUi, el mismo cálculo que la dibuja): si
                // la orden cambió mientras tanto, la fila quedó vieja. La recepción va por Recepcionar.
                if (desdeIndex && !OrdenCompraAccionesUi.Para(orden.Estado, PermisosOrdenCompraUi.De(User)).OfreceCambioA(nuevoEstado))
                {
                    TempData["Error"] = orden.Estado == nuevoEstado
                        ? $"La orden {orden.Numero} ya estaba {OrdenCompraUiHelper.EstadoNombre(orden.Estado)}: alguien la cambió antes."
                        : $"La orden {orden.Numero} está {OrdenCompraUiHelper.EstadoNombre(orden.Estado)} y no puede pasar a {OrdenCompraUiHelper.EstadoNombre(nuevoEstado)}. Puede que alguien la haya cambiado mientras la mirabas.";
                    return Volver();
                }

                var resultado = await _ordenCompraService.CambiarEstadoAsync(id, nuevoEstado, rowVersion);
                if (resultado)
                {
                    TempData["Success"] = $"La orden {orden.Numero} quedó {OrdenCompraUiHelper.EstadoNombre(nuevoEstado)}.";
                }
                else
                {
                    TempData["Error"] = $"No se pudo cambiar el estado de la orden {orden.Numero}.";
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
                TempData["Error"] = "No se pudo cambiar el estado de la orden. Probá de nuevo en un momento.";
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
                    TempData["Error"] = NoEncontrada;
                    return RedirectToAction(nameof(Index));
                }

                // A-2: se recibe desde Enviada, Confirmada o En tránsito (el mismo circuito que RecepcionarAsync).
                if (!OrdenCompraTransiciones.EsValida(orden.Estado, EstadoOrdenCompra.Recibida))
                {
                    TempData["Error"] = OrdenCompraService.NoSeRecibe;
                    return RedirectToAction(nameof(Details), new { id });
                }

                // La recepción vive en Details; esta ruta se mantiene por compatibilidad de enlaces
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar orden para recepción {Id}", id);
                TempData["Error"] = "No se pudo abrir la orden. Probá de nuevo en un momento.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: OrdenCompra/Recepcionar/5
        // returnUrl: la dirección de la ficha desde la que se recibe, con su propia vuelta (S-11); sin él, la ficha de la orden.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloCompras, Accion = AccionRecepcionar)]
        public async Task<IActionResult> Recepcionar(int id, byte[] rowVersion, List<RecepcionDetalleViewModel> detalles, string? returnUrl = null)
        {
            IActionResult Volver() => this.VolverO(returnUrl, RedirectToAction(nameof(Details), new { id }));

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
                    return Volver();
                }

                // Validar que al menos se haya recepcionado algo
                if (detalles == null || !detalles.Any(d => d.CantidadARecepcionar > 0))
                {
                    TempData["Error"] = "Escribí cuántas unidades llegaron de al menos un producto.";
                    return Volver();
                }

                var orden = await _ordenCompraService.RecepcionarAsync(id, rowVersion, detalles);

                // El aviso dice qué entró al stock: las unidades que se recibieron ahora (las que aceptó el servicio, que rechaza todo si
                // una línea no se puede recibir).
                var unidades = detalles.Where(d => d.CantidadARecepcionar > 0).Sum(d => d.CantidadARecepcionar);
                var entraron = unidades == 1 ? "entró 1 unidad al stock" : $"entraron {unidades} unidades al stock";
                TempData["Success"] = orden switch
                {
                    null => $"Recibiste la mercadería: {entraron}.",
                    { Estado: EstadoOrdenCompra.Recibida } => $"Recibiste la mercadería de la orden {orden.Numero}: {entraron} y ya llegó todo.",
                    _ => $"Recibiste mercadería de la orden {orden.Numero}: {entraron}. Falta recibir el resto."
                };
                // La ficha ofrece «¿Ya tenés la factura? Cargala» si la orden todavía no tiene y el usuario la puede cargar.
                TempData["OfrecerFactura"] = true;
                return Volver();
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
                return Volver();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al recepcionar orden {Id}", id);
                TempData["Error"] = "No se pudo registrar la recepción. Probá de nuevo en un momento.";
                return Volver();
            }
        }
        #endregion

        #region Métodos auxiliares

        private const string NoEncontrada = "No encontramos esa orden de compra: puede que la hayan eliminado.";
        private const string SinProductos = "Agregá al menos un producto a la orden.";

        /// <summary>
        /// «‹ Volver a …» de la pantalla (ViewData["Vuelta"], parcial Shared/_VolverAlLugar): <paramref name="returnUrl"/> si es local.
        /// La ficha de una orden no se ofrece a sí misma como vuelta (<paramref name="ordenId"/>). Con el proveedor de la orden, la
        /// vuelta a la pestaña de su ficha lo nombra.
        /// </summary>
        private void PrepararVuelta(string? returnUrl, int? ordenId = null, string? proveedorNombre = null)
        {
            var segura = Url.GetSafeReturnUrl(returnUrl);
            if (segura is not null && ordenId is { } id && OrdenCompraUiHelper.EsDeLaOrden(segura, id))
                segura = null;
            ViewData["Vuelta"] = Url.Vuelta(segura, OrdenCompraUiHelper.TextoVuelta(segura, proveedorNombre));
        }

        /// <summary>Lo que cada orden tiene en Cuentas por pagar (sus comprobantes vigentes), por id; las que no tienen, vacías.</summary>
        private async Task<IReadOnlyDictionary<int, FacturacionOrdenCompra>> FacturacionDeAsync(IReadOnlyCollection<int> ordenIds)
        {
            var comprobantes = await _ordenCompraService.ObtenerComprobantesAsync(ordenIds);
            var porOrden = comprobantes.GroupBy(c => c.OrdenCompraId).ToDictionary(g => g.Key, g => g.ToList());
            return ordenIds.Distinct().ToDictionary(
                id => id,
                id => porOrden.TryGetValue(id, out var propios) ? new FacturacionOrdenCompra(propios) : FacturacionOrdenCompra.Vacia);
        }

        /// <summary>El CUIT y la dirección del proveedor, como los muestra su ficha (OC-19: van en la orden impresa).</summary>
        private static ProveedorImpresionOrden DatosDelProveedorParaImprimir(Proveedor proveedor)
        {
            // Con el CUIT provisional de la importación, «pendiente» (como en la ficha del proveedor).
            var cuit = string.IsNullOrWhiteSpace(proveedor.Cuit) ? null : ValoresProvisionales.CuitParaMostrar(proveedor.Cuit);
            var partes = new[] { proveedor.Direccion, proveedor.Ciudad, proveedor.Provincia, proveedor.CodigoPostal }
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p!.Trim());
            var direccion = string.Join(", ", partes);
            return new ProveedorImpresionOrden(cuit, string.IsNullOrEmpty(direccion) ? null : direccion);
        }

        /// <summary>
        /// Después de guardar una orden, su ficha con la vuelta de la que se partió: si se editó desde la misma ficha, la vuelta de esa
        /// ficha; si se editó desde otro lugar (el listado), ese lugar.
        /// </summary>
        private IActionResult AFichaDeLaOrden(int id, string? returnUrl)
        {
            var segura = Url.GetSafeReturnUrl(returnUrl);
            if (segura is not null && OrdenCompraUiHelper.EsDeLaOrden(segura, id))
                segura = Url.GetSafeReturnUrl(OrdenCompraUiHelper.VueltaDe(segura));
            return RedirectToAction(nameof(Details), new { id, returnUrl = segura });
        }

        // Helper: los datos del formulario de la orden (Create_tw). Devuelve los proveedores que conoce el formulario.
        private async Task<List<Proveedor>> CargarDatosSelectListsAsync(int? proveedorIdSeleccionado = null, bool esEdicion = false)
        {
            var permisos = OrdenCompraFormularioPermisos.Para(User, esEdicion);
            ViewData["PermisosFormulario"] = permisos;

            var proveedores = (await _proveedorService.SearchAsync(soloActivos: true)).ToList();
            // Una orden ya hecha conserva su proveedor aunque esté inactivo: sin él, el formulario quedaba sin proveedor y no se podía
            // guardar sin pasarla a otro. Una orden nueva o el cambio a un proveedor inactivo los rechaza el servicio.
            if (proveedorIdSeleccionado is int seleccionadoId && proveedores.All(p => p.Id != seleccionadoId)
                && await _proveedorService.GetByIdAsync(seleccionadoId) is { } seleccionado)
                proveedores.Add(seleccionado);
            // S-07: el proveedor se elige con el buscador (Shared/_BuscadorProveedor), que arranca con su nombre.
            if (proveedorIdSeleccionado is int elegidoId && proveedores.FirstOrDefault(p => p.Id == elegidoId) is { } elegido)
            {
                ViewData["ProveedorNombre"] = elegido.RazonSocial;
                // El desplegable lo decía con «(inactivo)»; el buscador lo dice en la ayuda del campo.
                ViewData["ProveedorInactivo"] = !elegido.Activo;
            }

            var productos = (await _productoService.SearchAsync(soloActivos: true)).ToList();
            ViewBag.Productos = new SelectList(productos, "Id", "Nombre");
            // PorcentajeIva alimenta la vista previa del desglose de IVA incluido en el
            // formulario; el cálculo autoritativo lo hace el servicio al guardar.
            // D7 con la excepción A-4 (OrdenCompraFormularioPermisos.Para): el costo de compra sale solo para quien puede verlo; sin el
            // permiso, el buscador de productos no lo trae y el precio se escribe a mano.
            ViewBag.ProductosJson = productos
                .Select(p => permisos.VerCosto
                    ? (object)new
                    {
                        p.Id,
                        p.Nombre,
                        p.Codigo,
                        p.PrecioCompra,
                        PorcentajeIva = Services.ProductoIvaResolver.ResolverPorcentajeIVAProducto(p)
                    }
                    : new
                    {
                        p.Id,
                        p.Nombre,
                        p.Codigo,
                        PorcentajeIva = Services.ProductoIvaResolver.ResolverPorcentajeIVAProducto(p)
                    })
                .ToList();
            var productoIdsActivos = productos.Select(p => p.Id).ToHashSet();
            // Los productos de cada proveedor: con ellos el formulario marca las líneas que no son del proveedor elegido (OC-11).
            ViewBag.ProveedoresJson = proveedores
                .Select(p => new
                {
                    p.Id,
                    Nombre = p.RazonSocial,
                    p.Activo,
                    ProductoIds = (p.ProveedorProductos ?? new List<ProveedorProducto>())
                        .Where(pp => !pp.IsDeleted && productoIdsActivos.Contains(pp.ProductoId))
                        .Select(pp => pp.ProductoId)
                        .Distinct()
                        .ToList()
                })
                .ToList();

            ViewBag.Estados = new SelectList(Enum.GetValues(typeof(EstadoOrdenCompra)));
            return proveedores;
        }

        #endregion
    }
}
