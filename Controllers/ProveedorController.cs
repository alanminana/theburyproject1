// ProveedorController.cs
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    [Authorize]
    [PermisoRequerido(Modulo = "proveedores", Accion = "view")]
    public class ProveedorController : Controller
    {
        private readonly IProveedorService _proveedorService;
        private readonly ILogger<ProveedorController> _logger;
        private readonly IMapper _mapper;
        private readonly ICatalogLookupService _catalogLookupService;
        private readonly ICuentaPorPagarService _cuentaPorPagarService;

        public ProveedorController(
            IProveedorService proveedorService,
            ICatalogLookupService catalogLookupService,
            ICuentaPorPagarService cuentaPorPagarService,
            ILogger<ProveedorController> logger,
            IMapper mapper)
        {
            _proveedorService = proveedorService;
            _catalogLookupService = catalogLookupService;
            _cuentaPorPagarService = cuentaPorPagarService;
            _logger = logger;
            _mapper = mapper;
        }

        #region CRUD

        // GET: Proveedor
        public async Task<IActionResult> Index(
            string? searchTerm = null,
            string? estado = null,
            string? orderBy = null,
            string? orderDirection = "asc",
            int pageNumber = 1,
            bool parcial = false)
        {
            // parcial=true: la búsqueda en vivo (erp-listado.js) pide solo la región de resultados.
            IActionResult Responder(ProveedorFilterViewModel vm) =>
                parcial ? PartialView("_ProveedoresResultados", vm) : View("Index_tw", vm);

            try
            {
                const int pageSize = 25;
                // Por defecto solo activos: un proveedor inactivo no recibe órdenes de compra ni reclamos nuevos.
                var pagina = await _proveedorService.SearchPagedAsync(
                    searchTerm,
                    EstadoActividadListado.FiltroActivo(estado),
                    orderBy,
                    orderDirection,
                    pageNumber,
                    pageSize
                );

                var viewModels = _mapper.Map<IEnumerable<ProveedorViewModel>>(pagina.Items);

                // Cantidades de los filtros rápidos (Activos, Inactivos, Todos) con la misma búsqueda. Con «Todos» ya las trae la página.
                var conteo = EstadoActividadListado.Normalizar(estado) == EstadoActividadListado.Todos
                    ? pagina
                    : await _proveedorService.SearchPagedAsync(searchTerm, activo: null, null, null, 1, 1);

                // Si no quedó ningún activo, el listado vacío dice cuántos inactivos coinciden.
                var inactivosOcultos = pagina.Total == 0 && EstadoActividadListado.EsPorDefecto(estado)
                    ? conteo.Total - conteo.TotalActivos
                    : 0;

                var filterViewModel = new ProveedorFilterViewModel
                {
                    SearchTerm = searchTerm,
                    Estado = estado,
                    InactivosOcultos = inactivosOcultos,
                    OrderBy = orderBy,
                    OrderDirection = orderDirection,
                    Proveedores = viewModels,
                    TotalResultados = pagina.Total,
                    TotalActivos = pagina.TotalActivos,
                    ConteoTodos = conteo.Total,
                    ConteoActivos = conteo.TotalActivos,
                    PageNumber = pagina.PageNumber,
                    PageSize = pageSize
                };

                // Los datos de los drawers de alta y edición solo hacen falta en la página entera.
                if (!parcial)
                {
                    var (categorias, marcas, productos) = await _catalogLookupService.GetCategoriasMarcasYProductosAsync();
                    filterViewModel.CategoriasDisponibles = categorias.OrderBy(c => c.Nombre).Select(c => new SelectListItem { Value = c.Id.ToString(), Text = c.Nombre }).ToList();
                    filterViewModel.MarcasDisponibles = marcas.OrderBy(m => m.Nombre).Select(m => new SelectListItem { Value = m.Id.ToString(), Text = m.Nombre }).ToList();
                    filterViewModel.ProductosDisponibles = productos.OrderBy(p => p.Nombre).Select(p => new SelectListItem { Value = p.Id.ToString(), Text = string.IsNullOrWhiteSpace(p.Codigo) ? p.Nombre : $"{p.Codigo} - {p.Nombre}" }).ToList();
                    filterViewModel.ProductosPickerJson = BuildProductosPickerJson(productos);
                }

                return Responder(filterViewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener listado de proveedores");
                // Estado de error propio de la vista (persistente, con «Reintentar» sobre los mismos filtros): un aviso que
                // se oculta solo dejaba debajo el estado vacío y parecía que no había proveedores.
                return Responder(new ProveedorFilterViewModel
                {
                    ErrorCarga = true,
                    SearchTerm = searchTerm,
                    Estado = estado,
                    OrderBy = orderBy,
                    OrderDirection = orderDirection,
                    PageNumber = Math.Max(1, pageNumber)
                });
            }
        }

        // GET: Proveedor/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            try
            {
                var proveedor = await _proveedorService.GetByIdAsync(id.Value);
                if (proveedor == null) return NotFound();

                var viewModel = _mapper.Map<ProveedorViewModel>(proveedor);
                OcultarIndicadoresSinPermiso(viewModel);
                // D11: «Le debés» es el saldo neto de la cuenta corriente, el mismo de Cuentas por pagar › Cuenta corriente.
                if (User.TienePermiso("cuentasporpagar", "view"))
                    viewModel.SaldoCuentaCorriente = (await _cuentaPorPagarService.ObtenerEstadoCuentaAsync(proveedor.Id))?.SaldoNeto;
                await CargarAsociacionesAsync(viewModel);
                return View("Details_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener detalles del proveedor {Id}", id);
                TempData["Error"] = "Error al cargar los detalles del proveedor. Intentá nuevamente.";
                return RedirectToAction(nameof(Index));
            }
        }

        /// <summary>
        /// DEF-008: las órdenes de compra (cantidad y total) solo con ordenescompra.view y los cheques vigentes solo con cheques.view
        /// (el permiso del módulo de cheques emitidos). Sin el permiso el dato ni llega a la vista: la vista tampoco muestra la tarjeta.
        /// </summary>
        private void OcultarIndicadoresSinPermiso(ProveedorViewModel viewModel)
        {
            if (!User.TienePermiso("ordenescompra", "view"))
            {
                viewModel.TotalOrdenesCompra = 0;
                viewModel.TotalDeuda = 0;
            }
            if (!User.TienePermiso("cheques", "view"))
                viewModel.ChequesVigentes = 0;
        }

        // GET: Proveedor/Create → redirige a Index (la creación es modal)
        public IActionResult Create()
        {
            return RedirectToAction(nameof(Index));
        }

        // POST: Proveedor/CreateAjax (AJAX modal)
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "proveedores", Accion = "create")]
        public async Task<IActionResult> CreateAjax(ProveedorViewModel viewModel)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState
                    .Where(x => x.Value!.Errors.Count > 0)
                    .ToDictionary(k => k.Key, v => v.Value!.Errors.Select(e => e.ErrorMessage).ToArray());
                return Json(new { success = false, errors });
            }

            try
            {
                if (await _proveedorService.ExistsCuitAsync(viewModel.Cuit))
                    return Json(new { success = false, errors = new Dictionary<string, string[]> { { "Cuit", new[] { "Ya existe un proveedor con este CUIT" } } } });

                var proveedor = _mapper.Map<Proveedor>(viewModel);
                await _proveedorService.CreateAsync(proveedor);
                // El drawer recarga la página al guardar: el aviso se muestra ya renderizado por el servidor.
                TempData["Success"] = $"Proveedor creado: {proveedor.RazonSocial}";
                return Json(new { success = true, message = "Proveedor creado exitosamente", entity = new { id = proveedor.Id, cuit = proveedor.Cuit, razonSocial = proveedor.RazonSocial, nombreFantasia = proveedor.NombreFantasia, email = proveedor.Email, telefono = proveedor.Telefono, activo = proveedor.Activo } });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Error de validación al crear proveedor vía AJAX");
                return Json(new { success = false, errors = new Dictionary<string, string[]> { { "", new[] { ex.Message } } } });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear proveedor vía AJAX");
                return Json(new { success = false, errors = new Dictionary<string, string[]> { { "", new[] { "Error al crear el proveedor. Intentá nuevamente." } } } });
            }
        }

        // GET: Proveedor/Edit → redirige a Index (la edición es modal)
        public IActionResult Edit(int? id)
        {
            return RedirectToAction(nameof(Index));
        }

        // GET: Proveedor/GetEditData/5 (AJAX - devuelve JSON con los datos del proveedor)
        [HttpGet]
        [PermisoRequerido(Modulo = "proveedores", Accion = "update")]
        public async Task<IActionResult> GetEditData(int id)
        {
            try
            {
                var proveedor = await _proveedorService.GetByIdAsync(id);
                if (proveedor == null)
                    return Json(new { success = false, errors = new Dictionary<string, string[]> { { "", new[] { "Proveedor no encontrado" } } } });

                var viewModel = _mapper.Map<ProveedorViewModel>(proveedor);
                return Json(new
                {
                    success = true,
                    data = new
                    {
                        viewModel.Id,
                        rowVersion = viewModel.RowVersion != null ? Convert.ToBase64String(viewModel.RowVersion) : null,
                        viewModel.Cuit,
                        viewModel.RazonSocial,
                        viewModel.NombreFantasia,
                        viewModel.Email,
                        viewModel.Telefono,
                        viewModel.Contacto,
                        viewModel.Direccion,
                        viewModel.Ciudad,
                        viewModel.Provincia,
                        viewModel.CodigoPostal,
                        viewModel.Aclaraciones,
                        viewModel.Activo,
                        viewModel.CategoriasSeleccionadas,
                        viewModel.MarcasSeleccionadas,
                        viewModel.ProductosSeleccionados
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener datos del proveedor {Id} para edición", id);
                return Json(new { success = false, errors = new Dictionary<string, string[]> { { "", new[] { "Error al cargar el proveedor." } } } });
            }
        }

        // POST: Proveedor/EditAjax (AJAX modal)
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "proveedores", Accion = "update")]
        public async Task<IActionResult> EditAjax(ProveedorViewModel viewModel)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState
                    .Where(x => x.Value!.Errors.Count > 0)
                    .ToDictionary(k => k.Key, v => v.Value!.Errors.Select(e => e.ErrorMessage).ToArray());
                return Json(new { success = false, errors });
            }

            try
            {
                if (await _proveedorService.ExistsCuitAsync(viewModel.Cuit, viewModel.Id))
                    return Json(new { success = false, errors = new Dictionary<string, string[]> { { "Cuit", new[] { "Ya existe otro proveedor con este CUIT" } } } });

                var proveedor = _mapper.Map<Proveedor>(viewModel);
                await _proveedorService.UpdateAsync(proveedor);
                TempData["Success"] = $"Proveedor actualizado: {proveedor.RazonSocial}";
                return Json(new { success = true, message = "Proveedor actualizado exitosamente", entity = new { id = proveedor.Id, cuit = proveedor.Cuit, razonSocial = proveedor.RazonSocial, nombreFantasia = proveedor.NombreFantasia, email = proveedor.Email, telefono = proveedor.Telefono, activo = proveedor.Activo } });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Error de validación al actualizar proveedor vía AJAX {Id}", viewModel.Id);
                return Json(new { success = false, errors = new Dictionary<string, string[]> { { "", new[] { ex.Message } } } });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar proveedor vía AJAX {Id}", viewModel.Id);
                return Json(new { success = false, errors = new Dictionary<string, string[]> { { "", new[] { "Error al actualizar el proveedor. Intentá nuevamente." } } } });
            }
        }

        // POST: Proveedor/CambiarActividad/5 — «Desactivar» y «Reactivar» del encabezado del proveedor (_ProveedorContexto), con el
        // mismo permiso que editar. No usa EditAjax: guarda el formulario entero y vuelve a crear los productos, marcas y categorías
        // asociados (S-01). Vuelve a la ficha con el aviso.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "proveedores", Accion = "update")]
        public async Task<IActionResult> CambiarActividad(int id, bool activo, string? rowVersion)
        {
            var verbo = activo ? "reactivar" : "desactivar";
            var version = LeerRowVersion(rowVersion);
            if (!ModelState.IsValid || version == null)
            {
                TempData["Error"] = $"No se pudo {verbo} al proveedor: faltan datos de la ficha. Recargá la página y probá de nuevo.";
                return RedirectToAction(nameof(Details), new { id });
            }

            try
            {
                var resultado = await _proveedorService.CambiarActividadAsync(id, activo, version);
                if (resultado == null)
                {
                    TempData["Error"] = "No se encontró el proveedor.";
                    return RedirectToAction(nameof(Index));
                }

                if (resultado.Cambio)
                    TempData["Success"] = $"{(activo ? "Reactivaste" : "Desactivaste")} a {resultado.RazonSocial}.";
                else
                    TempData["Warning"] = $"{resultado.RazonSocial} ya estaba {(activo ? "activo" : "inactivo")}: no cambió nada.";
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "No se pudo {Accion} el proveedor {Id}", verbo, id);
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al {Accion} el proveedor {Id}", verbo, id);
                TempData["Error"] = $"No se pudo {verbo} al proveedor. Probá de nuevo.";
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        /// <summary>La versión que viaja en el formulario (base64, como en GetEditData); null si falta o no es válida.</summary>
        private static byte[]? LeerRowVersion(string? base64)
        {
            if (string.IsNullOrWhiteSpace(base64))
                return null;
            var bytes = new byte[base64.Length];
            return Convert.TryFromBase64String(base64.Trim(), bytes, out var largo) && largo > 0 ? bytes[..largo] : null;
        }

        // GET: Proveedor/Delete/5
        public IActionResult Delete(int? id)
        {
            TempData["Warning"] = "La eliminación de proveedores se confirma desde el listado.";
            return RedirectToAction(nameof(Index));
        }

        // POST: Proveedor/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "proveedores", Accion = "delete")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                var result = await _proveedorService.DeleteAsync(id);
                if (result)
                {
                    TempData["Success"] = "Proveedor eliminado exitosamente";
                }
                else
                {
                    TempData["Error"] = "No se encontró el proveedor a eliminar";
                }
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Error de validación al eliminar proveedor {Id}", id);
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar proveedor {Id}", id);
                TempData["Error"] = "Error al eliminar el proveedor. Intentá nuevamente.";
            }

            return RedirectToAction(nameof(Index));
        }

        #endregion

        #region API y helpers

        // API: Obtener productos del proveedor
        [HttpGet]
        public async Task<IActionResult> GetProductos(int id)
        {
            try
            {
                var productos = await _proveedorService.GetProductosActivosProveedorAsync(id);
                // D7: el costo de compra, con el mismo permiso que en el Catálogo. Sin él, el dato no sale del servidor.
                if (!User.TienePermiso("productos", "update"))
                    productos.ForEach(p => p.Precio = null);
                return Json(productos);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener productos del proveedor {Id}", id);
                return StatusCode(500, new { error = "Error al obtener productos" });
            }
        }

        private static string BuildProductosPickerJson(IEnumerable<Producto> productos) =>
            System.Text.Json.JsonSerializer.Serialize(
                productos.OrderBy(p => p.Nombre).Select(p => new
                {
                    id = p.Id,
                    codigo = p.Codigo ?? "",
                    nombre = p.Nombre,
                    marca = p.Marca?.Nombre ?? "",
                    categoria = p.Categoria?.Nombre ?? "",
                    marcaId = p.MarcaId,
                    categoriaId = p.CategoriaId
                }));

        private async Task CargarAsociacionesAsync(ProveedorViewModel viewModel)
        {
            var (categorias, marcas, productos) = await _catalogLookupService.GetCategoriasMarcasYProductosAsync();

            viewModel.CategoriasDisponibles = categorias
                .OrderBy(c => c.Nombre)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Nombre,
                    Selected = viewModel.CategoriasSeleccionadas.Contains(c.Id)
                })
                .ToList();

            viewModel.MarcasDisponibles = marcas
                .OrderBy(m => m.Nombre)
                .Select(m => new SelectListItem
                {
                    Value = m.Id.ToString(),
                    Text = m.Nombre,
                    Selected = viewModel.MarcasSeleccionadas.Contains(m.Id)
                })
                .ToList();

            viewModel.ProductosPickerJson = BuildProductosPickerJson(productos);

            viewModel.ProductosDisponibles = productos
                .OrderBy(p => p.Nombre)
                .Select(p => new SelectListItem
                {
                    Value = p.Id.ToString(),
                    Text = string.IsNullOrWhiteSpace(p.Codigo) ? p.Nombre : $"{p.Codigo} - {p.Nombre}",
                    Selected = viewModel.ProductosSeleccionados.Contains(p.Id)
                })
                .ToList();
        }

        #endregion
    }
}
