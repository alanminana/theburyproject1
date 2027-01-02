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
            bool parcial = false,
            bool conDeudaVencida = false,
            bool conOrdenesEsperando = false)
        {
            // parcial=true: la búsqueda en vivo (erp-listado.js) pide solo la región de resultados.
            IActionResult Responder(ProveedorFilterViewModel vm) =>
                parcial ? PartialView("_ProveedoresResultados", vm) : View("Index_tw", vm);

            // S-15: «Le debés» y «Con deuda vencida» solo con cuentasporpagar.view; «Órdenes abiertas» y «Con órdenes esperando» solo con
            // ordenescompra.view. Sin el permiso el servidor no consulta el dato y el filtro que traiga la dirección se ignora.
            var veDeuda = User.TienePermiso("cuentasporpagar", "view");
            var veOrdenes = User.TienePermiso("ordenescompra", "view");
            conDeudaVencida &= veDeuda;
            conOrdenesEsperando &= veOrdenes;

            try
            {
                const int pageSize = 25;
                // Por defecto solo activos: un proveedor inactivo no recibe órdenes de compra ni reclamos nuevos.
                var activo = EstadoActividadListado.FiltroActivo(estado);

                // Una lectura de cada dato, de todos los proveedores que tienen algo: da la cantidad de cada filtro rápido, el filtro
                // (sobre todas las páginas) y las celdas de la página. El que no está no debe nada o no tiene órdenes abiertas.
                var deudas = veDeuda ? await _cuentaPorPagarService.ObtenerDeudaPorProveedorAsync(null) : null;
                var ordenes = veOrdenes ? await _proveedorService.ObtenerOrdenesAbiertasAsync(null) : null;
                var conVencido = deudas is null ? null : IdsConDeudaVencida(deudas);
                var esperando = ordenes is null ? null : IdsConOrdenesEsperando(ordenes);
                var permitidos = IdsPermitidos(conDeudaVencida ? conVencido : null, conOrdenesEsperando ? esperando : null);

                var pagina = await _proveedorService.SearchPagedAsync(
                    searchTerm,
                    activo,
                    orderBy,
                    orderDirection,
                    pageNumber,
                    pageSize,
                    permitidos
                );

                var viewModels = _mapper.Map<List<ProveedorViewModel>>(pagina.Items);

                // S-13: «Eliminar proveedor» solo en las filas que la baja aceptaría (las mismas condiciones que DeleteAsync). Sin el
                // permiso no se ofrece en ninguna, así que no se consulta. La fila también se arma en la búsqueda en vivo (parcial).
                if (viewModels.Count > 0 && User.TienePermiso("proveedores", "delete"))
                {
                    var noSePueden = await _proveedorService.MotivosParaNoEliminarAsync(viewModels.Select(p => p.Id).ToList());
                    foreach (var p in viewModels)
                        p.SePuedeEliminar = !noSePueden.ContainsKey(p.Id);
                }

                // Cantidades de «Mostrar» (Activos, Inactivos, Todos) con la misma búsqueda y el mismo filtro rápido. Con «Todos» ya las
                // trae la página.
                var conteo = EstadoActividadListado.Normalizar(estado) == EstadoActividadListado.Todos
                    ? pagina
                    : await _proveedorService.SearchPagedAsync(searchTerm, activo: null, null, null, 1, 1, permitidos);

                // Si no quedó ningún activo, el listado vacío dice cuántos inactivos coinciden.
                var inactivosOcultos = pagina.Total == 0 && EstadoActividadListado.EsPorDefecto(estado)
                    ? conteo.Total - conteo.TotalActivos
                    : 0;

                var filterViewModel = new ProveedorFilterViewModel
                {
                    SearchTerm = searchTerm,
                    Estado = estado,
                    VeDeuda = veDeuda,
                    VeOrdenes = veOrdenes,
                    ConDeudaVencida = conDeudaVencida,
                    ConOrdenesEsperando = conOrdenesEsperando,
                    // La cantidad de cada filtro rápido, con la búsqueda y el estado elegidos, no depende del filtro rápido elegido.
                    ConteoDeudaVencida = await ContarFiltroRapidoAsync(conVencido, permitidos, pagina, searchTerm, activo),
                    ConteoOrdenesEsperando = await ContarFiltroRapidoAsync(esperando, permitidos, pagina, searchTerm, activo),
                    Deudas = deudas ?? new Dictionary<int, TheBuryProject.Services.Models.DeudaConProveedor>(),
                    OrdenesAbiertas = ordenes ?? new Dictionary<int, OrdenesAbiertasProveedor>(),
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
                    VeDeuda = veDeuda,
                    VeOrdenes = veOrdenes,
                    ConDeudaVencida = conDeudaVencida,
                    ConOrdenesEsperando = conOrdenesEsperando,
                    OrderBy = orderBy,
                    OrderDirection = orderDirection,
                    PageNumber = Math.Max(1, pageNumber)
                });
            }
        }

        /// <summary>«Con deuda vencida»: los proveedores con alguna factura vencida sin pagar, aunque tengan algo a favor sin usar.</summary>
        private static HashSet<int> IdsConDeudaVencida(IReadOnlyDictionary<int, TheBuryProject.Services.Models.DeudaConProveedor> deudas) =>
            deudas.Where(d => d.Value.Vencido > 0m).Select(d => d.Key).ToHashSet();

        /// <summary>«Con órdenes esperando»: los proveedores con órdenes ya mandadas que todavía no llegaron (un borrador no espera nada).</summary>
        private static HashSet<int> IdsConOrdenesEsperando(IReadOnlyDictionary<int, OrdenesAbiertasProveedor> ordenes) =>
            ordenes.Where(o => o.Value.EsperandoMercaderia > 0).Select(o => o.Key).ToHashSet();

        /// <summary>Los proveedores que pasan los filtros rápidos elegidos (los dos juntos, si la dirección trae los dos); null sin filtro.</summary>
        private static IReadOnlyCollection<int>? IdsPermitidos(HashSet<int>? conVencido, HashSet<int>? esperando)
        {
            if (conVencido is null)
                return esperando;
            if (esperando is null)
                return conVencido;
            return conVencido.Intersect(esperando).ToHashSet();
        }

        /// <summary>
        /// Cuántos proveedores de la búsqueda y del estado elegido tiene un filtro rápido; 0 sin el permiso (<paramref name="filtro"/>
        /// null). Si es el único filtro elegido, ya lo contó la página.
        /// </summary>
        private async Task<int> ContarFiltroRapidoAsync(HashSet<int>? filtro, IReadOnlyCollection<int>? permitidos,
            ProveedorPaginaResultado pagina, string? searchTerm, bool? activo)
        {
            if (filtro is null)
                return 0;
            if (ReferenceEquals(filtro, permitidos))
                return pagina.Total;
            if (filtro.Count == 0)
                return 0;
            return (await _proveedorService.SearchPagedAsync(searchTerm, activo, null, null, 1, 1, filtro)).Total;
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
                // D11 A, S-02: «Le debés» es el saldo neto de la cuenta corriente, el mismo de Cuentas por pagar › Cuenta corriente, con
                // su desglose. Sin cuentasporpagar.view el dato ni se consulta.
                if (User.TienePermiso("cuentasporpagar", "view"))
                    viewModel.Deuda = await _cuentaPorPagarService.ObtenerDeudaAsync(proveedor.Id);
                await CargarAsociacionesAsync(viewModel);
                return View("Details_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener detalles del proveedor {Id}", id);
                TempData["Error"] = "No se pudo abrir la ficha del proveedor. Probá de nuevo.";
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
                // P-10: al guardar, el panel abre la ficha del proveedor nuevo (redirectUrl, modal-form-base.js), que muestra el aviso.
                var mensaje = $"Cargaste a {proveedor.RazonSocial}.";
                TempData["Success"] = mensaje;
                return Json(new
                {
                    success = true,
                    message = mensaje,
                    redirectUrl = Url.Action(nameof(Details), new { id = proveedor.Id }),
                    entity = new { id = proveedor.Id, cuit = proveedor.Cuit, razonSocial = proveedor.RazonSocial, nombreFantasia = proveedor.NombreFantasia, email = proveedor.Email, telefono = proveedor.Telefono, activo = proveedor.Activo }
                });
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
                // Sin redirectUrl: el panel recarga la pantalla de la que se abrió (el listado o la ficha), que muestra el aviso.
                var mensaje = $"Guardaste los cambios de {proveedor.RazonSocial}.";
                TempData["Success"] = mensaje;
                return Json(new { success = true, message = mensaje, entity = new { id = proveedor.Id, cuit = proveedor.Cuit, razonSocial = proveedor.RazonSocial, nombreFantasia = proveedor.NombreFantasia, email = proveedor.Email, telefono = proveedor.Telefono, activo = proveedor.Activo } });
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

        // POST: Proveedor/AnularChequesHeredados/5 — B-6 (P-44): desde la ficha, anula de una vez los cheques emitidos heredados vigentes
        // del proveedor, con un motivo y un evento de auditoría por cheque (IChequeService.AnularHeredadosVigentesAsync). Los que respaldan
        // un pago o un anticipo vigente quedan, y el aviso los nombra. Con cheques.cancel («Anular» del módulo de cheques).
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "cheques", Accion = "cancel")]
        public async Task<IActionResult> AnularChequesHeredados(int id, string? motivo, [FromServices] IChequeService cheques)
        {
            try
            {
                var resultado = await cheques.AnularHeredadosVigentesAsync(id, motivo, User.Identity?.Name ?? "desconocido");
                if (resultado.Anulados.Count > 0)
                    TempData["Success"] = resultado.Anulados.Count == 1
                        ? $"Anulaste el cheque n.º {resultado.Anulados[0]}."
                        : $"Anulaste {resultado.Anulados.Count} cheques: n.º {string.Join(", ", resultado.Anulados)}.";
                if (resultado.EnUso.Count > 0)
                    TempData["Warning"] = (resultado.EnUso.Count == 1
                        ? $"El cheque n.º {resultado.EnUso[0]} no se anuló porque respalda un pago o un anticipo vigente."
                        : $"Los cheques n.º {string.Join(", ", resultado.EnUso)} no se anularon porque respaldan pagos o anticipos vigentes.")
                        + " Para anularlos, anulá primero ese pago en Cuentas por pagar.";
                if (resultado.Anulados.Count == 0 && resultado.EnUso.Count == 0)
                    TempData["Warning"] = "No había cheques vigentes para anular: no cambió nada.";
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al anular los cheques heredados del proveedor {Id}", id);
                TempData["Error"] = "No se pudieron anular los cheques. Probá de nuevo.";
            }
            return RedirectToAction(nameof(Details), new { id });
        }

        // POST: Proveedor/CambiarActividad/5 — «Desactivar» y «Reactivar» del encabezado del proveedor (_ProveedorContexto) y
        // «Desactivar proveedor» del «Más» de la fila del listado, con el mismo permiso que editar. No usa EditAjax: guarda el formulario
        // entero y vuelve a crear los productos, marcas y categorías asociados (S-01). Vuelve con el aviso a la ficha o, desde el
        // listado, a la dirección de la que vino (returnUrl local, S-11: con su búsqueda, sus filtros y su página).
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "proveedores", Accion = "update")]
        public async Task<IActionResult> CambiarActividad(int id, bool activo, string? rowVersion, string? returnUrl = null)
        {
            var verbo = activo ? "reactivar" : "desactivar";
            IActionResult Volver() => this.VolverO(returnUrl, RedirectToAction(nameof(Details), new { id }));
            var version = LeerRowVersion(rowVersion);
            if (!ModelState.IsValid || version == null)
            {
                TempData["Error"] = $"No se pudo {verbo} al proveedor: faltan datos de la ficha. Recargá la página y probá de nuevo.";
                return Volver();
            }

            try
            {
                var resultado = await _proveedorService.CambiarActividadAsync(id, activo, version);
                if (resultado == null)
                {
                    // La ficha no manda returnUrl; el listado, sí: se vuelve a él con sus filtros.
                    TempData["Error"] = "No se encontró el proveedor.";
                    return this.VolverO(returnUrl, RedirectToAction(nameof(Index)));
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

            return Volver();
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

        // POST: Proveedor/Delete/5 — «Eliminar proveedor» del «Más» de la fila. La fila lo ofrece solo si se puede (S-13), pero la baja
        // lo vuelve a controlar bajo el lock del proveedor: un POST forzado se rechaza igual. Vuelve al listado del que vino (returnUrl
        // local, S-11), con su búsqueda, sus filtros y su página; si falta o no es de este sitio, al listado.
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "proveedores", Accion = "delete")]
        public async Task<IActionResult> DeleteConfirmed(int id, string? returnUrl = null)
        {
            try
            {
                var baja = await _proveedorService.EliminarAsync(id);
                if (baja is null)
                    TempData["Error"] = "No se encontró el proveedor: puede que ya se haya eliminado.";
                else if (baja.Motivo is { } motivo)
                    TempData["Error"] = ProveedorBaja.Rechazo(motivo, baja.RazonSocial);
                else
                    TempData["Success"] = $"Se eliminó a «{baja.RazonSocial}».";
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Error de validación al eliminar proveedor {Id}", id);
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar proveedor {Id}", id);
                TempData["Error"] = "No se pudo eliminar el proveedor. Probá de nuevo.";
            }

            return this.VolverO(returnUrl, RedirectToAction(nameof(Index)));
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
