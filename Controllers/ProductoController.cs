using System.Globalization;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Validation;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    [Authorize]
    [PermisoRequerido(Modulo = "productos", Accion = "view")]
    public class ProductoController : Controller
    {
        private readonly IProductoService _productoService;
        private readonly IProductoUnidadService _productoUnidadService;
        private readonly IMovimientoStockService _movimientoStockService;
        private readonly ICatalogLookupService _catalogLookupService;
        private readonly ICatalogoService _catalogoService;
        private readonly IProductoCreditoPersonalConfigService _productoCreditoPersonalConfigService;
        private readonly ILogger<ProductoController> _logger;
        private readonly IMapper _mapper;
        private readonly AppDbContext _context;
        private readonly IFinancialCalculationService _financialService;
        private const int MaxUnidadesCargaMasiva = 200;

        public ProductoController(
            IProductoService productoService,
            IProductoUnidadService productoUnidadService,
            IMovimientoStockService movimientoStockService,
            ICatalogLookupService catalogLookupService,
            ICatalogoService catalogoService,
            IProductoCreditoPersonalConfigService productoCreditoPersonalConfigService,
            ILogger<ProductoController> logger,
            IMapper mapper,
            AppDbContext context,
            IFinancialCalculationService? financialService = null)
        {
            _productoService = productoService;
            _productoUnidadService = productoUnidadService;
            _movimientoStockService = movimientoStockService;
            _catalogLookupService = catalogLookupService;
            _catalogoService = catalogoService;
            _productoCreditoPersonalConfigService = productoCreditoPersonalConfigService;
            _logger = logger;
            _mapper = mapper;
            _context = context;
            _financialService = financialService ?? new FinancialCalculationService();
        }

        #region CRUD

        // GET: Producto
        /// <summary>
        /// Vista legacy de productos. Redirige al Catálogo unificado.
        /// </summary>
        public IActionResult Index(
            string? searchTerm = null,
            int? categoriaId = null,
            int? marcaId = null,
            bool stockBajo = false,
            bool soloActivos = false,
            string? orderBy = null,
            string? orderDirection = "asc")
        {
            // Redirect permanente al nuevo Catálogo unificado preservando filtros
            return RedirectToActionPermanent("Index", "Catalogo", new
            {
                searchTerm,
                categoriaId,
                marcaId,
                stockBajo,
                soloActivos,
                orderBy,
                orderDirection
            });
        }

        /// <summary>
        /// Crea un producto vía AJAX (desde el modal del catálogo).
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "create")]
        public async Task<IActionResult> CreateAjax(ProductoViewModel viewModel)
        {
            IgnorarValidacionDelCostoEnviado(viewModel);
            if (!ModelState.IsValid)
            {
                var errors = ModelState
                    .Where(x => x.Value!.Errors.Count > 0)
                    .ToDictionary(
                        k => k.Key,
                        v => v.Value!.Errors.Select(e => e.ErrorMessage).ToArray()
                    );
                return Json(new { success = false, errors });
            }

            // Sin permiso, el costo de envío no se puede fijar al crear: se ignora lo enviado
            // (antes de resolver el costo real, para que no lo incluya).
            if (!PuedeEditarCostoEnvio())
                viewModel.CostoEnvio = 0m;
            var errorCostoReal = ResolverCostoReal(viewModel, persistido: null);
            if (errorCostoReal != null)
                return ErrorCostoReal(errorCostoReal);

            // Se valida Crédito Personal antes de crear el producto: si el payload es
            // inconsistente (modo manipulado, duplicados, etc.) no debe quedar un producto
            // creado sin su configuración de crédito. Validar() es puro (no toca la base), así
            // que este rechazo ocurre sin abrir ninguna transacción.
            var erroresCredito = _productoCreditoPersonalConfigService.Validar(viewModel.CreditoPersonal);
            if (erroresCredito.Count > 0)
            {
                return Json(new
                {
                    success = false,
                    errors = new Dictionary<string, string[]> { { nameof(viewModel.CreditoPersonal), erroresCredito.ToArray() } }
                });
            }

            // Producto general y Crédito Personal se persisten como una única unidad de trabajo
            // sobre el mismo AppDbContext scoped (ProductoService y ProductoCreditoPersonalConfigService
            // inyectan la misma instancia dentro del scope de este request): si cualquiera de los dos
            // falla — validación tardía o excepción — ninguno queda parcialmente guardado.
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var producto = await MapearProductoParaPersistenciaAsync(viewModel);
                await _productoService.CreateAsync(producto);

                var (creditoOk, erroresCreditoPersist) = await _productoCreditoPersonalConfigService.GuardarAsync(
                    producto.Id,
                    viewModel.CreditoPersonal,
                    User.Identity?.Name ?? "sistema");

                if (!creditoOk)
                {
                    await transaction.RollbackAsync();
                    return Json(new
                    {
                        success = false,
                        errors = new Dictionary<string, string[]> { { nameof(viewModel.CreditoPersonal), erroresCreditoPersist.ToArray() } }
                    });
                }

                await transaction.CommitAsync();

                var productoCreado = await _productoService.GetByIdAsync(producto.Id);
                var filaCreada = await _catalogoService.ObtenerFilaAsync(producto.Id);

                return Json(new
                {
                    success = true,
                    message = "Producto creado exitosamente",
                    advertencias = AdvertenciasDePrecio(producto),
                    entity = new
                    {
                        id                 = producto.Id,
                        codigo             = productoCreado?.Codigo             ?? producto.Codigo,
                        nombre             = productoCreado?.Nombre             ?? producto.Nombre,
                        descripcion        = productoCreado?.Descripcion        ?? producto.Descripcion,
                        categoriaNombre    = productoCreado?.Categoria?.Nombre  ?? "—",
                        marcaNombre        = productoCreado?.Marca?.Nombre      ?? "—",
                        precioVenta        = productoCreado?.PrecioVenta        ?? viewModel.PrecioVenta,
                        comisionPorcentaje = 0m,
                        stockActual        = filaCreada?.StockActual            ?? productoCreado?.StockActual ?? viewModel.StockActual,
                        estadoStock        = filaCreada?.EstadoStock            ?? "Normal",
                        activo             = productoCreado?.Activo             ?? viewModel.Activo
                    }
                });
            }
            catch (InvalidOperationException ex)
            {
                await transaction.RollbackAsync();
                _logger.LogWarning(ex, "Error de validación al crear producto vía AJAX");
                return Json(new { success = false, errors = new Dictionary<string, string[]> { { "", new[] { ex.Message } } } });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Error al crear producto vía AJAX");
                return Json(new { success = false, errors = new Dictionary<string, string[]> { { "", new[] { "Error al crear el producto. Intentá nuevamente." } } } });
            }
        }

        // POST: Producto/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "delete")]
        public async Task<IActionResult> DeleteConfirmed(int id, string? returnUrl = null)
        {
            try
            {
                var result = await _productoService.DeleteAsync(id);
                if (result)
                {
                    TempData["Success"] = "Producto eliminado exitosamente";
                }
                else
                {
                    TempData["Error"] = "No se encontró el producto a eliminar";
                }
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Error de validación al eliminar producto {Id}", id);
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar producto {Id}", id);
                TempData["Error"] = "Error al eliminar el producto. Intentá nuevamente.";
            }

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);
            return RedirectToAction(nameof(Index));
        }

        #endregion

        #region API y helpers

        // Devuelve costos, precios y configuración de crédito del producto: exige productos.view
        // (antes lo leía cualquier usuario autenticado).
        [HttpGet]
        [PermisoRequerido(Modulo = "productos", Accion = "view")]
        public async Task<IActionResult> GetJson(int id)
        {
            try
            {
                var producto = await _productoService.GetByIdAsync(id);
                if (producto == null) return NotFound();

                var vm = _mapper.Map<ProductoViewModel>(producto);
                var fila = await _catalogoService.ObtenerFilaAsync(id);
                var creditoConfig = await _productoCreditoPersonalConfigService.ObtenerAsync(id);

                return Json(new
                {
                    id = vm.Id,
                    rowVersion = vm.RowVersion != null ? Convert.ToBase64String(vm.RowVersion) : "",
                    codigo = vm.Codigo,
                    nombre = vm.Nombre,
                    descripcion = vm.Descripcion,
                    categoriaId = vm.CategoriaId,
                    categoriaNombre = vm.CategoriaNombre,
                    subcategoriaId = vm.SubcategoriaId,
                    subcategoriaNombre = vm.SubcategoriaNombre,
                    marcaId = vm.MarcaId,
                    marcaNombre = vm.MarcaNombre,
                    submarcaId = vm.SubmarcaId,
                    submarcaNombre = vm.SubmarcaNombre,
                    precioCompra = vm.PrecioCompra,
                    costoEnvio = vm.CostoEnvio,
                    percepcionesCompra = vm.PercepcionesCompra,
                    otrosCostosCompra = vm.OtrosCostosCompra,
                    precioVenta = vm.PrecioVenta,
                    // Referencias en USD (solo lectura); null en modo pesos.
                    precioVentaUsd = producto.PrecioVentaUsd,
                    precioCompraUsd = producto.PrecioCompra > 0m ? producto.PrecioCompraUsd : null,
                    costoEnvioUsd = producto.CostoEnvioUsd,
                    porcentajeIVA = vm.PorcentajeIVA,
                    porcentajeIVACompra = vm.PorcentajeIVACompra,
                    alicuotaIVAId = vm.AlicuotaIVAId,
                    comisionPorcentaje = vm.ComisionPorcentaje,
                    maxCuotasSinInteresPermitidas = vm.MaxCuotasSinInteresPermitidas,
                    stockActual = vm.StockActual,
                    stockMinimo = vm.StockMinimo,
                    activo = vm.Activo,
                    caracteristicas = vm.Caracteristicas.Select(c => new { id = c.Id, nombre = c.Nombre, valor = c.Valor }),
                    precioActual = fila?.PrecioActual ?? vm.PrecioVenta,
                    precioBase = fila?.PrecioBase ?? vm.PrecioVenta,
                    tienePrecioLista = fila?.TienePrecioLista ?? false,
                    listaPrecioActualNombre = fila?.ListaPrecioActualNombre,
                    creditoPersonal = new
                    {
                        modo = creditoConfig.Modo.ToString(),
                        admiteCreditoPersonal = creditoConfig.AdmiteCreditoPersonal,
                        maxCuotasCredito = creditoConfig.MaxCuotasCredito,
                        cuotas = creditoConfig.Cuotas.Select(c => new
                        {
                            id = c.Id,
                            cantidadCuotas = c.CantidadCuotas,
                            tasaMensual = c.TasaMensual,
                            activo = c.Activo,
                            orden = c.Orden
                        })
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener producto JSON {Id}", id);
                return StatusCode(500, new { error = "Error al cargar el producto" });
            }
        }

        /// <summary>
        /// Avisos no bloqueantes sobre el precio guardado (B8). La política vigente es advertir y no impedir:
        /// la simulación y el ajuste masivo también solo advierten.
        /// </summary>
        private static string[] AdvertenciasDePrecio(Producto producto) =>
            producto.PrecioVenta < producto.PrecioCompra
                ? new[] { $"El precio de venta ({producto.PrecioVenta:N2}) quedó por debajo del costo ({producto.PrecioCompra:N2}): se vende con pérdida." }
                : Array.Empty<string>();

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "edit")]
        public async Task<IActionResult> EditAjax(int id, ProductoViewModel viewModel)
        {
            if (id != viewModel.Id)
                return Json(new { success = false, errors = new Dictionary<string, string[]> { { "", new[] { "Id inválido." } } } });

            IgnorarValidacionDelCostoEnviado(viewModel);
            if (!ModelState.IsValid)
            {
                var errors = ModelState
                    .Where(e => e.Value?.Errors.Count > 0)
                    .ToDictionary(e => e.Key, e => e.Value!.Errors.Select(x => x.ErrorMessage).ToArray());
                return Json(new { success = false, errors });
            }

            // Sin permiso, el costo de envío es solo lectura: se usa el persistido aunque el request
            // traiga otro (input readonly manipulado). Se fija antes de resolver el costo real.
            var costoPersistido = await ObtenerCostoPersistidoAsync(id);
            if (!PuedeEditarCostoEnvio())
                viewModel.CostoEnvio = costoPersistido?.CostoEnvio ?? 0m;
            var errorCostoReal = ResolverCostoReal(viewModel, costoPersistido);
            if (errorCostoReal != null)
                return ErrorCostoReal(errorCostoReal);

            // Costos y precio de venta son importes: editar el producto (productos.update) no alcanza
            // para cambiarlos, hace falta precios.apply. Se valida antes de abrir la transacción para
            // que un rechazo no deje escritura ni historial. Ocultar los inputs no es el control.
            var importesVigentes = await ObtenerImportesVigentesSiNoPuedeModificarAsync(id);
            if (importesVigentes != null && ImportesModificados(viewModel, importesVigentes))
            {
                _logger.LogWarning(
                    "Edición de producto {Id} rechazada: {Usuario} intentó modificar costos/precio sin el permiso precios.apply",
                    id, User.Identity?.Name);
                Response.StatusCode = StatusCodes.Status403Forbidden;
                return Json(new
                {
                    success = false,
                    errors = new Dictionary<string, string[]> { { "", new[] { "No tenés permiso para modificar costos ni precios. Pedí el permiso «Aplicar Cambio» de Precios." } } }
                });
            }

            // Crédito Personal y los campos generales del producto se persisten como una única
            // unidad de trabajo sobre el mismo AppDbContext scoped: ver comentario equivalente en
            // Edit (POST) y CreateAjax.
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var (creditoOk, erroresCredito) = await _productoCreditoPersonalConfigService.GuardarAsync(
                    id,
                    viewModel.CreditoPersonal,
                    User.Identity?.Name ?? "sistema");

                if (!creditoOk)
                {
                    await transaction.RollbackAsync();
                    return Json(new
                    {
                        success = false,
                        errors = new Dictionary<string, string[]> { { nameof(viewModel.CreditoPersonal), erroresCredito.ToArray() } }
                    });
                }

                var producto = await MapearProductoParaPersistenciaAsync(viewModel);
                producto.RowVersion = viewModel.RowVersion!;
                // El costo de envío sin permiso ya quedó en el valor persistido (ver arriba).
                // Sin precios.apply los importes quedan en el valor persistido (las diferencias de
                // redondeo del formulario no cuentan como cambio y no deben dejar historial).
                if (importesVigentes != null)
                {
                    producto.PrecioCompra = importesVigentes.PrecioCompra;
                    producto.PercepcionesCompra = importesVigentes.PercepcionesCompra;
                    producto.OtrosCostosCompra = importesVigentes.OtrosCostosCompra;
                    producto.PrecioVenta = importesVigentes.PrecioVenta;
                    producto.PorcentajeIVACompra = importesVigentes.PorcentajeIVACompra;
                }
                // Subcategoría/submarca: el select vacío envía "" (= quitar la selección, se persiste null), pero un
                // cliente que ni siquiera envía el campo no debe borrar lo guardado. El binding de MVC no distingue
                // ambos casos (los dos dan null), por eso se mira si la clave llegó: ModelState solo registra los
                // campos que el cliente envió (aunque sea con valor vacío).
                var omiteSubcategoria = !ModelState.ContainsKey(nameof(ProductoViewModel.SubcategoriaId));
                var omiteSubmarca = !ModelState.ContainsKey(nameof(ProductoViewModel.SubmarcaId));
                if (omiteSubcategoria || omiteSubmarca)
                {
                    var persistidas = await _context.Productos
                        .AsNoTracking()
                        .Where(p => p.Id == id)
                        .Select(p => new { p.SubcategoriaId, p.SubmarcaId })
                        .FirstOrDefaultAsync();
                    if (persistidas != null)
                    {
                        if (omiteSubcategoria) producto.SubcategoriaId = persistidas.SubcategoriaId;
                        if (omiteSubmarca) producto.SubmarcaId = persistidas.SubmarcaId;
                    }
                }
                await _productoService.UpdateAsync(producto);

                await transaction.CommitAsync();

                var fila = await _catalogoService.ObtenerFilaAsync(id);

                return Json(new
                {
                    success = true,
                    message = "Producto actualizado exitosamente",
                    advertencias = AdvertenciasDePrecio(producto),
                    entity = new
                    {
                        id = fila!.ProductoId,
                        codigo = fila.Codigo,
                        nombre = fila.Nombre,
                        descripcion = fila.Descripcion,
                        categoriaNombre = fila.CategoriaNombre,
                        marcaNombre = fila.MarcaNombre,
                        precioActual = fila.PrecioActual,
                        precioBase = fila.PrecioBase,
                        tienePrecioLista = fila.TienePrecioLista,
                        listaPrecioActualNombre = fila.ListaPrecioActualNombre,
                        margenPorcentaje = fila.MargenPorcentaje,
                        comisionPorcentaje = fila.ComisionPorcentaje,
                        stockActual = fila.StockActual,
                        stockMinimo = fila.StockMinimo,
                        estadoStock = fila.EstadoStock,
                        activo = fila.Activo
                    }
                });
            }
            catch (InvalidOperationException ex)
            {
                await transaction.RollbackAsync();
                return Json(new { success = false, errors = new Dictionary<string, string[]> { { "", new[] { ex.Message } } } });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Error al actualizar producto {Id} vía AJAX", id);
                return Json(new { success = false, errors = new Dictionary<string, string[]> { { "", new[] { "Error al actualizar el producto. Intentá nuevamente." } } } });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "edit")]
        public async Task<IActionResult> ActualizarComisionVendedor(int productoId, string porcentajeComision)
        {
            if (!DecimalParsingHelper.TryParseFlexibleDecimal(porcentajeComision, out var porcentaje))
                return Json(new { success = false, message = "El porcentaje ingresado no es válido." });

            try
            {
                var producto = await _productoService.ActualizarComisionAsync(productoId, porcentaje);
                return Json(new { success = true, message = "Comisión actualizada exitosamente.", comisionPorcentaje = producto.ComisionPorcentaje });
            }
            catch (InvalidOperationException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar comisión del producto {Id}", productoId);
                return Json(new { success = false, message = "Error al actualizar la comisión. Intentá nuevamente." });
            }
        }

        /// <summary>
        /// Obtiene las subcategorías (hijas) de una categoría padre para dropdown AJAX
        /// </summary>
        [HttpGet("Producto/GetSubcategorias/{categoriaId}")]
        public async Task<IActionResult> GetSubcategorias(int categoriaId)
        {
            try
            {
                var subcategorias = await _catalogLookupService.GetSubcategoriasAsync(categoriaId);
                return Json(subcategorias.Select(s => new { id = s.Id, nombre = s.Nombre }));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener subcategorías para categoría {CategoriaId}", categoriaId);
                return Json(new List<object>());
            }
        }

        /// <summary>
        /// Obtiene las submarcas (hijas) de una marca padre para dropdown AJAX
        /// </summary>
        [HttpGet("Producto/GetSubmarcas/{marcaId}")]
        public async Task<IActionResult> GetSubmarcas(int marcaId)
        {
            try
            {
                var submarcas = await _catalogLookupService.GetSubmarcasAsync(marcaId);
                return Json(submarcas.Select(s => new { id = s.Id, nombre = s.Nombre }));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener submarcas para marca {MarcaId}", marcaId);
                return Json(new List<object>());
            }
        }

        /// <summary>
        /// Plantillas candidatas de Crédito Personal (cantidades + recargo heredado de la
        /// configuración global) para el modal de alta, donde todavía no existe un ProductoId.
        /// Reutiliza <see cref="IProductoCreditoPersonalConfigService.ObtenerAsync"/> con 0: no
        /// hay ninguna restricción ni plan propio que pueda matchear ese id, así que devuelve
        /// solo las plantillas — el mismo camino que ya usa Editar para las cantidades no
        /// configuradas todavía.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> CreditoPersonalCandidatosJson()
        {
            var candidatos = await _productoCreditoPersonalConfigService.ObtenerAsync(0);
            return Json(new
            {
                cuotas = candidatos.Cuotas.Select(c => new
                {
                    cantidadCuotas = c.CantidadCuotas,
                    tasaMensual = c.TasaMensual,
                    orden = c.Orden
                })
            });
        }

        /// <summary>
        /// Vista previa de recargo TOTAL de Crédito Personal para la sección del producto, sobre
        /// un monto de referencia ilustrativo. Reutiliza el mismo cálculo canónico que la
        /// persistencia (<see cref="IFinancialCalculationService.SimularPlanCredito"/>): no
        /// implementa una fórmula independiente y no persiste nada. Vive bajo el permiso de
        /// "productos" (no "configuracion") para que cualquiera que edite el producto pueda verla.
        /// </summary>
        [HttpGet]
        public IActionResult PreviewRecargoCreditoPersonal(int cuotas, decimal porcentajeRecargoTotal)
        {
            const decimal montoReferencia = 100_000m;

            if (cuotas < 1)
                return BadRequest(new { error = "La cantidad de cuotas debe ser al menos 1." });

            if (porcentajeRecargoTotal < 0)
                return BadRequest(new { error = "El porcentaje de recargo no puede ser negativo." });

            var resultado = _financialService.SimularPlanCredito(
                montoReferencia, 0m, cuotas, porcentajeRecargoTotal, 0m, RelojComercial.Sistema.InicioDiaComercial.AddMonths(1));

            return Json(new
            {
                montoReferencia,
                saldoAFinanciar = resultado.MontoFinanciado,
                recargoTotal = resultado.InteresTotal,
                totalFinanciado = resultado.TotalAPagar,
                cuotaEstimada = resultado.CuotaEstimada,
                // Vector exacto de cuotas (misma fuente que persiste el guardado real): el
                // front no debe reconstruir la ultima cuota multiplicando cuotaEstimada por
                // la cantidad, porque esa multiplicacion no cierra contra totalFinanciado
                // cuando el residuo de redondeo no es exactamente divisible entre cuotas.
                cuotas = resultado.Cuotas.Select(c => new { numero = c.NumeroCuota, total = c.Total }).ToList()
            });
        }

        private bool PuedeEditarCostoEnvio() => User.TienePermiso("productos", "editshippingcost");

        private bool PuedeModificarImportes() => User.TienePermiso("precios", "apply");

        private sealed record ImportesProducto(
            decimal PrecioCompra,
            decimal PercepcionesCompra,
            decimal OtrosCostosCompra,
            decimal PrecioVenta,
            decimal? PorcentajeIVACompra);

        /// <summary>Importes persistidos del producto, o null si el usuario puede modificarlos.</summary>
        private async Task<ImportesProducto?> ObtenerImportesVigentesSiNoPuedeModificarAsync(int id)
        {
            if (PuedeModificarImportes())
                return null;

            return await _context.Productos
                .AsNoTracking()
                .Where(p => p.Id == id && !p.IsDeleted)
                .Select(p => new ImportesProducto(p.PrecioCompra, p.PercepcionesCompra, p.OtrosCostosCompra, p.PrecioVenta, p.PorcentajeIVACompra))
                .FirstOrDefaultAsync();
        }

        // El formulario recalcula el costo neto con 2 decimales: una diferencia menor a un centavo es
        // redondeo, no un cambio de importe.
        private static bool ImportesModificados(ProductoViewModel vm, ImportesProducto vigente)
        {
            static bool Distinto(decimal a, decimal b) => Math.Abs(a - b) >= 0.01m;

            return Distinto(vm.PrecioCompra, vigente.PrecioCompra)
                || Distinto(vm.PercepcionesCompra, vigente.PercepcionesCompra)
                || Distinto(vm.OtrosCostosCompra, vigente.OtrosCostosCompra)
                || Distinto(vm.PrecioVenta, vigente.PrecioVenta)
                || (vm.PorcentajeIVACompra.HasValue && vigente.PorcentajeIVACompra.HasValue
                    && Math.Abs(vm.PorcentajeIVACompra.Value - vigente.PorcentajeIVACompra.Value) >= 0.01m);
        }

        private sealed record CostoProducto(
            decimal PrecioCompra,
            decimal CostoEnvio,
            decimal PercepcionesCompra,
            decimal OtrosCostosCompra);

        private async Task<CostoProducto?> ObtenerCostoPersistidoAsync(int id) =>
            await _context.Productos
                .AsNoTracking()
                .Where(p => p.Id == id)
                .Select(p => new CostoProducto(p.PrecioCompra, p.CostoEnvio, p.PercepcionesCompra, p.OtrosCostosCompra))
                .FirstOrDefaultAsync();

        /// <summary>
        /// Regla comercial: PrecioCompra persiste el costo real = compra con IVA + envío + percepciones + otros.
        /// El formulario lo manda ya sumado en un oculto que calcula el JavaScript; si ese cálculo no corrió
        /// (P0-1: el oculto llegaba en 0) se pisaba el costo. Por eso, cuando el request trae la compra con IVA,
        /// el costo se resuelve acá desde sus componentes:
        /// - si los componentes son los guardados (tal como el formulario los muestra), el costo no cambió y se
        ///   conserva el persistido, aunque el oculto diga otra cosa; así tampoco se "corrigen" en silencio datos
        ///   históricos cuyos gastos superan el costo;
        /// - si cambió alguno, el costo es su suma.
        /// Sin compra con IVA (cliente anterior) rige el contrato previo: PrecioCompra tal como llega.
        /// Devuelve un mensaje de error si el costo resultante no es un monto válido.
        /// </summary>
        private string? ResolverCostoReal(ProductoViewModel vm, CostoProducto? persistido)
        {
            if (!vm.PrecioCompraTotalConIva.HasValue)
                return null;

            var costoReal = persistido != null && ComponentesDelCostoSinCambios(vm, persistido)
                ? persistido.PrecioCompra
                : vm.PrecioCompraTotalConIva.Value + vm.CostoEnvio + vm.PercepcionesCompra + vm.OtrosCostosCompra;

            if (costoReal > MontoArgentinoAttribute.Maximo)
                return "El costo real (compra con IVA, envío, percepciones y otros costos) no puede superar " +
                       MontoArgentinoAttribute.Maximo.ToString("N0", CultureInfo.GetCultureInfo("es-AR")) + ".";

            // El oculto ya no se valida (IgnorarValidacionDelCostoEnviado): fuera de rango solo se registra, sin
            // restarlo del costo resuelto, porque un extremo de decimal desborda la resta.
            var ocultoFueraDeRango = vm.PrecioCompra < 0m || vm.PrecioCompra > MontoArgentinoAttribute.Maximo;
            if (ocultoFueraDeRango || Math.Abs(costoReal - vm.PrecioCompra) >= 0.01m)
            {
                _logger.LogWarning(
                    "Producto {Id}: el costo real enviado ({Enviado}) no coincide con sus componentes; se guarda {Resuelto}",
                    vm.Id, vm.PrecioCompra, costoReal);
            }

            vm.PrecioCompra = costoReal;
            return null;
        }

        // Con la compra con IVA, el costo lo resuelve ResolverCostoReal y el oculto PrecioCompra solo se compara: un
        // valor inválido o fuera de rango en él no debe frenar la edición antes de resolverlo (con gastos históricos
        // mayores al costo, el oculto puede superar el máximo aunque el costo guardado no cambie). El costo resuelto
        // se valida igual contra el máximo. Sin compra con IVA (cliente anterior) PrecioCompra se valida como siempre.
        private void IgnorarValidacionDelCostoEnviado(ProductoViewModel vm)
        {
            if (vm.PrecioCompraTotalConIva.HasValue)
                ModelState.Remove(nameof(ProductoViewModel.PrecioCompra));
        }

        // Misma descomposición que hace el formulario al abrir (producto-editar-modal.js, populate): la compra con
        // IVA es el costo menos los gastos, nunca negativa. Una diferencia menor a un centavo es redondeo.
        private static bool ComponentesDelCostoSinCambios(ProductoViewModel vm, CostoProducto persistido)
        {
            static bool Igual(decimal a, decimal b) => Math.Abs(a - b) < 0.01m;

            var compraPersistida = Math.Max(0m,
                persistido.PrecioCompra - persistido.CostoEnvio - persistido.PercepcionesCompra - persistido.OtrosCostosCompra);

            return Igual(vm.PrecioCompraTotalConIva!.Value, compraPersistida)
                && Igual(vm.CostoEnvio, persistido.CostoEnvio)
                && Igual(vm.PercepcionesCompra, persistido.PercepcionesCompra)
                && Igual(vm.OtrosCostosCompra, persistido.OtrosCostosCompra);
        }

        private JsonResult ErrorCostoReal(string mensaje) => Json(new
        {
            success = false,
            errors = new Dictionary<string, string[]> { { nameof(ProductoViewModel.PrecioCompraTotalConIva), new[] { mensaje } } }
        });

        private async Task<Producto> MapearProductoParaPersistenciaAsync(ProductoViewModel viewModel)
        {
            var producto = _mapper.Map<Producto>(viewModel);
            await _productoService.ResolverIvaVentaAsync(producto);

            viewModel.PorcentajeIVA = producto.PorcentajeIVA;

            return producto;
        }

        [HttpPost("Producto/ActivarTrazabilidad/{productoId:int}")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "edit")]
        public async Task<IActionResult> ActivarTrazabilidad(int productoId)
        {
            try
            {
                await _productoService.CambiarTrazabilidadIndividualAsync(productoId, true);
                TempData["Success"] = "Se activó la trazabilidad individual. Cargá unidades físicas antes de vender este producto.";
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Error al activar trazabilidad para producto {ProductoId}", productoId);
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al activar trazabilidad para producto {ProductoId}", productoId);
                TempData["Error"] = "Error al activar la trazabilidad. Intentá nuevamente.";
            }
            return RedirectToAction(nameof(Unidades), new { productoId });
        }

        [HttpPost("Producto/DesactivarTrazabilidad/{productoId:int}")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "edit")]
        public async Task<IActionResult> DesactivarTrazabilidad(int productoId)
        {
            try
            {
                await _productoService.CambiarTrazabilidadIndividualAsync(productoId, false);
                TempData["Success"] = "Se desactivó la trazabilidad individual para este producto.";
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Error al desactivar trazabilidad para producto {ProductoId}", productoId);
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al desactivar trazabilidad para producto {ProductoId}", productoId);
                TempData["Error"] = "Error al desactivar la trazabilidad. Intentá nuevamente.";
            }
            return RedirectToAction(nameof(Unidades), new { productoId });
        }

        [HttpGet("Producto/Unidades/{productoId:int}")]
        public async Task<IActionResult> Unidades(
            int productoId,
            EstadoUnidad? estado = null,
            string? texto = null,
            bool soloDisponibles = false,
            bool soloVendidas = false,
            bool soloSinNumeroSerie = false)
        {
            try
            {
                var filtros = new ProductoUnidadFiltros
                {
                    Estado = estado,
                    Texto = texto,
                    SoloDisponibles = soloDisponibles,
                    SoloVendidas = soloVendidas,
                    SoloSinNumeroSerie = soloSinNumeroSerie
                };

                var viewModel = await ConstruirProductoUnidadesViewModelAsync(productoId, filtros);
                if (viewModel == null)
                    return NotFound();

                return View("Unidades", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar unidades del producto {ProductoId}", productoId);
                TempData["Error"] = "Error al cargar las unidades del producto. Intentá nuevamente.";
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpGet("Producto/Inventario/{productoId:int}")]
        public async Task<IActionResult> Inventario(int productoId)
        {
            try
            {
                var viewModel = await ConstruirProductoUnidadesViewModelAsync(productoId, new ProductoUnidadFiltros());
                if (viewModel == null)
                    return NotFound();

                var movimientos = await _movimientoStockService.GetByProductoIdAsync(productoId);
                var movimientosVm = _mapper.Map<List<MovimientoStockViewModel>>(movimientos);
                await CompletarDatosDeVentaAsync(movimientosVm);
                ViewBag.Movimientos = movimientosVm;
                // Para el modal "Registrar ajuste" embebido en esta vista (producto fijo).
                ViewBag.Tipos = new SelectList(Enum.GetValues(typeof(TipoMovimiento)));

                return View("FichaInventario", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar ficha de inventario del producto {ProductoId}", productoId);
                TempData["Error"] = "Error al cargar la ficha de inventario. Intentá nuevamente.";
                return RedirectToAction(nameof(Index));
            }
        }

        /// <summary>
        /// Los movimientos de venta guardan solo "Venta {Numero}" como referencia (y el motivo con el
        /// nombre sin apellido en datos históricos). Se resuelve la venta al leer para mostrar cliente
        /// completo y medio de pago, también en movimientos ya registrados.
        /// </summary>
        private async Task CompletarDatosDeVentaAsync(List<MovimientoStockViewModel> movimientos)
        {
            const string prefijoVenta = "Venta ";
            const string prefijoCancelacion = "Cancelación Venta ";

            static string? NumeroDeVenta(string? referencia)
            {
                if (string.IsNullOrWhiteSpace(referencia)) return null;
                if (referencia.StartsWith(prefijoCancelacion, StringComparison.Ordinal))
                    return referencia[prefijoCancelacion.Length..].Trim();
                if (referencia.StartsWith(prefijoVenta, StringComparison.Ordinal))
                    return referencia[prefijoVenta.Length..].Trim();
                return null;
            }

            var numeros = movimientos
                .Select(m => NumeroDeVenta(m.Referencia))
                .Where(n => !string.IsNullOrEmpty(n))
                .Distinct()
                .ToList();
            if (numeros.Count == 0) return;

            var ventas = await _context.Ventas
                .AsNoTracking()
                .Where(v => numeros.Contains(v.Numero))
                .Select(v => new
                {
                    v.Numero,
                    v.TipoPago,
                    v.NombreClienteLibre,
                    Apellido = v.Cliente != null ? v.Cliente.Apellido : null,
                    Nombre = v.Cliente != null ? v.Cliente.Nombre : null
                })
                .ToListAsync();
            var porNumero = ventas.GroupBy(v => v.Numero).ToDictionary(g => g.Key, g => g.First());

            foreach (var m in movimientos)
            {
                var numero = NumeroDeVenta(m.Referencia);
                if (numero == null || !porNumero.TryGetValue(numero, out var v)) continue;

                var cliente = !string.IsNullOrWhiteSpace(v.Nombre)
                    ? $"{v.Nombre} {v.Apellido}".Trim()
                    : v.NombreClienteLibre?.Trim();
                m.VentaCliente = string.IsNullOrWhiteSpace(cliente) ? "Sin cliente asignado" : cliente;
                m.VentaMedioPago = v.TipoPago.GetDisplayName();

                // El motivo histórico trae el cliente truncado; la vista ya lo muestra completo.
                if (m.Motivo != null && m.Motivo.StartsWith("Confirmación de venta - Cliente:", StringComparison.Ordinal))
                    m.Motivo = "Confirmación de venta";
            }
        }

        [HttpPost("Producto/CrearUnidad")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "edit")]
        public async Task<IActionResult> CrearUnidad(ProductoUnidadCrearViewModel crearUnidad)
        {
            if (!ModelState.IsValid)
                return await VolverAUnidadesConFormularioAsync(crearUnidad);

            try
            {
                var producto = await _productoService.GetByIdAsync(crearUnidad.ProductoId);
                if (producto == null)
                    return NotFound();

                await _productoUnidadService.CrearUnidadAsync(
                    crearUnidad.ProductoId,
                    crearUnidad.NumeroSerie,
                    crearUnidad.UbicacionActual,
                    crearUnidad.Observaciones,
                    User?.Identity?.Name);

                TempData["Success"] = "Unidad fisica creada correctamente. El stock agregado no fue modificado.";
                return RedirectToAction(nameof(Unidades), new { productoId = crearUnidad.ProductoId });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Error de validacion al crear unidad para producto {ProductoId}", crearUnidad.ProductoId);
                ModelState.AddModelError($"{nameof(ProductoUnidadesViewModel.CrearUnidad)}.{nameof(ProductoUnidadCrearViewModel.NumeroSerie)}", ex.Message);
                return await VolverAUnidadesConFormularioAsync(crearUnidad);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear unidad para producto {ProductoId}", crearUnidad.ProductoId);
                TempData["Error"] = "Error al crear la unidad fisica. Intenta nuevamente.";
                return RedirectToAction(nameof(Unidades), new { productoId = crearUnidad.ProductoId });
            }
        }

        [HttpPost("Producto/CrearUnidadesMasivas")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "edit")]
        public async Task<IActionResult> CrearUnidadesMasivas(ProductoUnidadCargaMasivaViewModel cargaMasiva)
        {
            if (!ModelState.IsValid)
                return await VolverAUnidadesConCargaMasivaAsync(cargaMasiva);

            var producto = await _productoService.GetByIdAsync(cargaMasiva.ProductoId);
            if (producto == null)
                return NotFound();

            await PrepararPreviewCargaMasivaAsync(cargaMasiva);

            if (!ModelState.IsValid || !cargaMasiva.Preview.Any())
                return await VolverAUnidadesConCargaMasivaAsync(cargaMasiva);

            if (!cargaMasiva.Confirmar)
            {
                cargaMasiva.PreviewListo = true;
                return await VolverAUnidadesConCargaMasivaAsync(cargaMasiva);
            }

            try
            {
                await _productoUnidadService.CrearUnidadesAsync(
                    cargaMasiva.ProductoId,
                    cargaMasiva.Preview.Select(p => p.NumeroSerie).ToList(),
                    cargaMasiva.UbicacionActual,
                    cargaMasiva.Observaciones,
                    User?.Identity?.Name);

                TempData["Success"] =
                    $"{cargaMasiva.Preview.Count} unidades fisicas creadas correctamente. El stock agregado no fue modificado.";

                return RedirectToAction(nameof(Unidades), new { productoId = cargaMasiva.ProductoId });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Error de validacion al crear unidades masivas para producto {ProductoId}", cargaMasiva.ProductoId);
                ModelState.AddModelError($"{nameof(ProductoUnidadesViewModel.CargaMasiva)}.{nameof(ProductoUnidadCargaMasivaViewModel.NumerosSerieTexto)}", ex.Message);
                return await VolverAUnidadesConCargaMasivaAsync(cargaMasiva);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear unidades masivas para producto {ProductoId}", cargaMasiva.ProductoId);
                TempData["Error"] = "Error al crear las unidades fisicas. Intenta nuevamente.";
                return RedirectToAction(nameof(Unidades), new { productoId = cargaMasiva.ProductoId });
            }
        }

        /// <summary>
        /// Alta directa de N unidades fisicas sin numero de serie desde la ficha de Inventario.
        /// Reusa la regla canonica CrearUnidadesAsync; a diferencia de CrearUnidadesMasivas no tiene
        /// paso de preview/confirmacion y vuelve a la ficha (ReturnUrl local) con banner TempData.
        /// No modifica el stock agregado (Producto.StockActual), igual que el resto del alta de unidades.
        /// </summary>
        [HttpPost("Producto/AgregarUnidadesFisicasInline")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "edit")]
        public async Task<IActionResult> AgregarUnidadesFisicasInline(
            int productoId,
            int cantidad,
            string? ubicacionActual,
            string? observaciones,
            string? returnUrl)
        {
            var volverInline = !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl);
            IActionResult Volver() => volverInline
                ? Redirect(returnUrl!)
                : RedirectToAction(nameof(Unidades), new { productoId });

            if (cantidad < 1 || cantidad > MaxUnidadesCargaMasiva)
            {
                TempData["Error"] = $"La cantidad debe estar entre 1 y {MaxUnidadesCargaMasiva}.";
                return Volver();
            }

            try
            {
                var producto = await _productoService.GetByIdAsync(productoId);
                if (producto == null)
                    return NotFound();

                await _productoUnidadService.CrearUnidadesAsync(
                    productoId,
                    Enumerable.Repeat<string?>(null, cantidad).ToList(),
                    ubicacionActual,
                    observaciones,
                    User?.Identity?.Name);

                TempData["Success"] = cantidad == 1
                    ? "1 unidad fisica agregada. El stock agregado no fue modificado."
                    : $"{cantidad} unidades fisicas agregadas. El stock agregado no fue modificado.";
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Error de validacion al agregar unidades fisicas inline para producto {ProductoId}", productoId);
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al agregar unidades fisicas inline para producto {ProductoId}", productoId);
                TempData["Error"] = "Error al agregar las unidades fisicas. Intenta nuevamente.";
            }

            return Volver();
        }

        [HttpGet("Producto/UnidadHistorial/{unidadId:int}")]
        public async Task<IActionResult> UnidadHistorial(int unidadId)
        {
            try
            {
                var unidad = await _productoUnidadService.ObtenerPorIdAsync(unidadId);
                if (unidad == null)
                    return NotFound();

                var movimientos = await _productoUnidadService.ObtenerHistorialAsync(unidadId);
                var viewModel = new ProductoUnidadHistorialViewModel
                {
                    UnidadId = unidad.Id,
                    ProductoId = unidad.ProductoId,
                    ProductoCodigo = unidad.Producto?.Codigo ?? string.Empty,
                    ProductoNombre = unidad.Producto?.Nombre ?? string.Empty,
                    CodigoInternoUnidad = unidad.CodigoInternoUnidad,
                    NumeroSerie = unidad.NumeroSerie,
                    EstadoActual = unidad.Estado,
                    Movimientos = movimientos.Select(m => new ProductoUnidadMovimientoItemViewModel
                    {
                        FechaCambio = m.FechaCambio,
                        EstadoAnterior = m.EstadoAnterior,
                        EstadoNuevo = m.EstadoNuevo,
                        Motivo = m.Motivo,
                        OrigenReferencia = m.OrigenReferencia,
                        UsuarioResponsable = m.UsuarioResponsable
                    }).ToList()
                };

                return View("UnidadHistorial", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar historial de unidad {UnidadId}", unidadId);
                TempData["Error"] = "Error al cargar el historial de la unidad. Intentá nuevamente.";
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpPost("Producto/MarcarUnidadFaltante")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "edit")]
        public Task<IActionResult> MarcarUnidadFaltante(ProductoUnidadAjusteViewModel ajuste)
            => AplicarAjusteUnidadAsync(
                ajuste,
                (id, motivo, usuario) => _productoUnidadService.MarcarFaltanteAsync(id, motivo, usuario),
                "Unidad marcada como faltante. El stock agregado no fue modificado.");

        [HttpPost("Producto/DarUnidadBaja")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "edit")]
        public Task<IActionResult> DarUnidadBaja(ProductoUnidadAjusteViewModel ajuste)
            => AplicarAjusteUnidadAsync(
                ajuste,
                (id, motivo, usuario) => _productoUnidadService.MarcarBajaAsync(id, motivo, usuario),
                "Unidad dada de baja. El stock agregado no fue modificado.");

        [HttpPost("Producto/ReintegrarUnidadAStock")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "edit")]
        public Task<IActionResult> ReintegrarUnidadAStock(ProductoUnidadAjusteViewModel ajuste)
            => AplicarAjusteUnidadAsync(
                ajuste,
                (id, motivo, usuario) => _productoUnidadService.ReintegrarAStockAsync(id, motivo, usuario),
                "Unidad reintegrada a stock. El stock agregado no fue modificado.");

        [HttpPost("Producto/FinalizarReparacionUnidad")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "edit")]
        public async Task<IActionResult> FinalizarReparacionUnidad(ProductoUnidadFinalizarReparacionViewModel vm)
        {
            var unidad = await _productoUnidadService.ObtenerPorIdAsync(vm.ProductoUnidadId);
            if (unidad == null)
                return NotFound();

            if (string.IsNullOrWhiteSpace(vm.Motivo))
            {
                TempData["Error"] = "El motivo es obligatorio para finalizar la reparación.";
                return RedirectToAction(nameof(Unidades), new { productoId = unidad.ProductoId });
            }

            if (vm.Motivo.Length > 500)
            {
                TempData["Error"] = "El motivo no puede superar los 500 caracteres.";
                return RedirectToAction(nameof(Unidades), new { productoId = unidad.ProductoId });
            }

            try
            {
                await _productoUnidadService.FinalizarReparacionAsync(
                    vm.ProductoUnidadId,
                    vm.EstadoDestino,
                    vm.Motivo.Trim(),
                    User?.Identity?.Name);

                TempData["Success"] = $"Reparación finalizada. Unidad pasó a estado {vm.EstadoDestino}. El stock agregado no fue modificado.";
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Parámetro inválido al finalizar reparación de unidad {ProductoUnidadId}", vm.ProductoUnidadId);
                TempData["Error"] = ex.Message;
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Transición inválida al finalizar reparación de unidad {ProductoUnidadId}", vm.ProductoUnidadId);
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al finalizar reparación de unidad {ProductoUnidadId}", vm.ProductoUnidadId);
                TempData["Error"] = "Error al finalizar la reparación. Intentá nuevamente.";
            }

            return RedirectToAction(nameof(Unidades), new { productoId = unidad.ProductoId });
        }

        [HttpPost("Producto/ConciliarStockUnidades")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "edit")]
        public IActionResult ConciliarStockUnidades(ProductoUnidadConciliarStockViewModel vm)
        {
            TempData["Error"] = "La conciliacion generica fue reemplazada por acciones explicitas segun el signo de la diferencia.";
            return RedirectToAction(nameof(Unidades), new { productoId = vm.ProductoId });
        }

        [HttpPost("Producto/AjustarStockAgregadoAUnidadesFisicas")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "edit")]
        [PermisoRequerido(Modulo = "movimientos", Accion = "create")]
        public async Task<IActionResult> AjustarStockAgregadoAUnidadesFisicas(ProductoUnidadConciliarStockViewModel vm)
            => await AplicarAjusteStockAgregadoDesdeConciliacionAsync(
                vm,
                diferencia => diferencia < 0m,
                "Esta accion solo aplica cuando hay mas unidades fisicas disponibles que stock agregado.",
                "Error de validacion al ajustar stock agregado hacia arriba del producto {ProductoId}",
                "Error al ajustar stock agregado hacia arriba. Intenta nuevamente.");

        [HttpPost("Producto/AjustarStockAgregadoHaciaAbajo")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "productos", Accion = "edit")]
        [PermisoRequerido(Modulo = "movimientos", Accion = "create")]
        public async Task<IActionResult> AjustarStockAgregadoHaciaAbajo(ProductoUnidadConciliarStockViewModel vm)
            => await AplicarAjusteStockAgregadoDesdeConciliacionAsync(
                vm,
                diferencia => diferencia > 0m,
                "Esta accion solo aplica cuando el stock agregado es mayor que las unidades fisicas disponibles.",
                "Error de validacion al ajustar stock agregado hacia abajo del producto {ProductoId}",
                "Error al ajustar stock agregado hacia abajo. Intenta nuevamente.");

        private async Task<IActionResult> AplicarAjusteStockAgregadoDesdeConciliacionAsync(
            ProductoUnidadConciliarStockViewModel vm,
            Func<decimal, bool> signoPermitido,
            string mensajeSignoIncorrecto,
            string logValidacion,
            string mensajeErrorGeneral)
        {
            if (string.IsNullOrWhiteSpace(vm.Motivo))
            {
                TempData["Error"] = "El motivo es obligatorio para ajustar el stock agregado.";
                return RedirectToAction(nameof(Unidades), new { productoId = vm.ProductoId });
            }

            if (vm.Motivo.Length > 500)
            {
                TempData["Error"] = "El motivo no puede superar los 500 caracteres.";
                return RedirectToAction(nameof(Unidades), new { productoId = vm.ProductoId });
            }

            try
            {
                // Siempre recalcular en servidor; ignorar cualquier valor enviado por el cliente
                var conciliacion = await _productoUnidadService.ObtenerConciliacionPorProductoAsync(vm.ProductoId);

                if (conciliacion.DiferenciaStockVsUnidadesEnStock == 0m)
                {
                    TempData["Error"] = "El stock ya esta conciliado. No se genero ningun ajuste.";
                    return RedirectToAction(nameof(Unidades), new { productoId = vm.ProductoId });
                }

                if (!signoPermitido(conciliacion.DiferenciaStockVsUnidadesEnStock))
                {
                    TempData["Error"] = mensajeSignoIncorrecto;
                    return RedirectToAction(nameof(Unidades), new { productoId = vm.ProductoId });
                }

                var nuevoStockAbsoluto = (decimal)conciliacion.UnidadesEnStock;
                var referencia = $"ConciliacionUnidad:{vm.ProductoId}";

                await _movimientoStockService.RegistrarAjusteAsync(
                    vm.ProductoId,
                    TipoMovimiento.Ajuste,
                    nuevoStockAbsoluto,
                    referencia,
                    vm.Motivo.Trim(),
                    User?.Identity?.Name);

                TempData["Success"] = $"Stock agregado ajustado a {nuevoStockAbsoluto:G29}. Kardex actualizado. Unidades fisicas sin cambios.";
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, logValidacion, vm.ProductoId);
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al ajustar stock agregado del producto {ProductoId}", vm.ProductoId);
                TempData["Error"] = mensajeErrorGeneral;
            }

            return RedirectToAction(nameof(Unidades), new { productoId = vm.ProductoId });
        }

        private async Task<IActionResult> AplicarAjusteUnidadAsync(
            ProductoUnidadAjusteViewModel ajuste,
            Func<int, string, string?, Task<ProductoUnidad>> aplicarAjuste,
            string mensajeExito)
        {
            var unidad = await _productoUnidadService.ObtenerPorIdAsync(ajuste.ProductoUnidadId);
            if (unidad == null)
                return NotFound();

            if (string.IsNullOrWhiteSpace(ajuste.Motivo))
            {
                TempData["Error"] = "El motivo es obligatorio para ajustar la unidad.";
                return RedirectToAction(nameof(Unidades), new { productoId = unidad.ProductoId });
            }

            if (ajuste.Motivo.Length > 500)
            {
                TempData["Error"] = "El motivo no puede superar los 500 caracteres.";
                return RedirectToAction(nameof(Unidades), new { productoId = unidad.ProductoId });
            }

            try
            {
                await aplicarAjuste(
                    ajuste.ProductoUnidadId,
                    ajuste.Motivo.Trim(),
                    User?.Identity?.Name);

                TempData["Success"] = mensajeExito;
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Motivo invalido al ajustar unidad {ProductoUnidadId}", ajuste.ProductoUnidadId);
                TempData["Error"] = ex.Message;
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Transicion invalida al ajustar unidad {ProductoUnidadId}", ajuste.ProductoUnidadId);
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al ajustar unidad {ProductoUnidadId}", ajuste.ProductoUnidadId);
                TempData["Error"] = "Error al ajustar la unidad. Intenta nuevamente.";
            }

            return RedirectToAction(nameof(Unidades), new { productoId = unidad.ProductoId });
        }

        private async Task<IActionResult> VolverAUnidadesConFormularioAsync(ProductoUnidadCrearViewModel crearUnidad)
        {
            var viewModel = await ConstruirProductoUnidadesViewModelAsync(
                crearUnidad.ProductoId,
                new ProductoUnidadFiltros(),
                crearUnidad);

            if (viewModel == null)
                return NotFound();

            return View("Unidades", viewModel);
        }

        private async Task<IActionResult> VolverAUnidadesConCargaMasivaAsync(ProductoUnidadCargaMasivaViewModel cargaMasiva)
        {
            var viewModel = await ConstruirProductoUnidadesViewModelAsync(
                cargaMasiva.ProductoId,
                new ProductoUnidadFiltros(),
                cargaMasiva: cargaMasiva);

            if (viewModel == null)
                return NotFound();

            return View("Unidades", viewModel);
        }

        private async Task<ProductoUnidadesViewModel?> ConstruirProductoUnidadesViewModelAsync(
            int productoId,
            ProductoUnidadFiltros filtros,
            ProductoUnidadCrearViewModel? crearUnidad = null,
            ProductoUnidadCargaMasivaViewModel? cargaMasiva = null)
        {
            var producto = await _productoService.GetByIdAsync(productoId);
            if (producto == null)
                return null;

            var unidadesFiltradas = (await _productoUnidadService
                .ObtenerPorProductoFiltradoAsync(productoId, filtros))
                .ToList();

            var unidadesResumen = (await _productoUnidadService
                .ObtenerPorProductoAsync(productoId))
                .ToList();

            var conciliacion = await _productoUnidadService
                .ObtenerConciliacionPorProductoAsync(productoId);

            return new ProductoUnidadesViewModel
            {
                ProductoId = producto.Id,
                Codigo = producto.Codigo,
                Nombre = producto.Nombre,
                RequiereNumeroSerie = producto.RequiereNumeroSerie,
                StockActual = producto.StockActual,
                Conciliacion = MapearConciliacion(conciliacion),
                Filtros = new ProductoUnidadesFiltroViewModel
                {
                    Estado = filtros.Estado,
                    Texto = filtros.Texto,
                    SoloDisponibles = filtros.SoloDisponibles,
                    SoloVendidas = filtros.SoloVendidas,
                    SoloSinNumeroSerie = filtros.SoloSinNumeroSerie
                },
                CrearUnidad = crearUnidad ?? new ProductoUnidadCrearViewModel { ProductoId = producto.Id },
                CargaMasiva = cargaMasiva ?? new ProductoUnidadCargaMasivaViewModel { ProductoId = producto.Id },
                ResumenEstados = unidadesResumen
                    .GroupBy(u => u.Estado)
                    .OrderBy(g => g.Key)
                    .Select(g => new ProductoUnidadEstadoResumenViewModel
                    {
                        Estado = g.Key,
                        Cantidad = g.Count()
                    })
                    .ToList(),
                Unidades = unidadesFiltradas.Select(MapearUnidadItem).ToList()
            };
        }

        private static ProductoUnidadConciliacionViewModel MapearConciliacion(
            ProductoUnidadConciliacionReadModel conciliacion)
            => new()
            {
                ProductoId = conciliacion.ProductoId,
                ProductoNombre = conciliacion.ProductoNombre,
                ProductoCodigo = conciliacion.ProductoCodigo,
                RequiereNumeroSerie = conciliacion.RequiereNumeroSerie,
                StockActual = conciliacion.StockActual,
                UnidadesEnStock = conciliacion.UnidadesEnStock,
                UnidadesVendidas = conciliacion.UnidadesVendidas,
                UnidadesFaltantes = conciliacion.UnidadesFaltantes,
                UnidadesBaja = conciliacion.UnidadesBaja,
                UnidadesDevueltas = conciliacion.UnidadesDevueltas,
                UnidadesReservadas = conciliacion.UnidadesReservadas,
                UnidadesEnReparacion = conciliacion.UnidadesEnReparacion,
                TotalUnidadesActivas = conciliacion.TotalUnidadesActivas,
                DiferenciaStockVsUnidadesEnStock = conciliacion.DiferenciaStockVsUnidadesEnStock,
                UltimoMovimientoStockFecha = conciliacion.UltimoMovimientoStockFecha,
                UltimoMovimientoUnidadFecha = conciliacion.UltimoMovimientoUnidadFecha
            };

        private static ProductoUnidadItemViewModel MapearUnidadItem(ProductoUnidad unidad)
            => new()
            {
                Id = unidad.Id,
                CodigoInternoUnidad = unidad.CodigoInternoUnidad,
                NumeroSerie = unidad.NumeroSerie,
                Estado = unidad.Estado,
                UbicacionActual = unidad.UbicacionActual,
                FechaIngreso = unidad.FechaIngreso,
                ClienteAsociado = unidad.Cliente?.ToDisplayName(),
                VentaDetalleId = unidad.VentaDetalleId,
                VentaId = unidad.VentaDetalle?.VentaId,
                VentaNumero = unidad.VentaDetalle?.Venta?.Numero,
                FechaVenta = unidad.FechaVenta,
                Observaciones = unidad.Observaciones,
                PuedeMarcarFaltante = unidad.Estado == EstadoUnidad.EnStock,
                PuedeDarBaja = unidad.Estado == EstadoUnidad.EnStock
                    || unidad.Estado == EstadoUnidad.Faltante
                    || unidad.Estado == EstadoUnidad.Devuelta,
                PuedeReintegrarAStock = unidad.Estado == EstadoUnidad.Faltante
                    || unidad.Estado == EstadoUnidad.Devuelta,
                PuedeFinalizarReparacion = unidad.Estado == EstadoUnidad.EnReparacion
            };

        [HttpGet("Producto/UnidadesGlobal")]
        public async Task<IActionResult> UnidadesGlobal(
            int? productoId = null,
            EstadoUnidad? estado = null,
            string? texto = null,
            bool soloDisponibles = false,
            bool soloSinNumeroSerie = false,
            bool soloVendidas = false,
            bool soloFaltantes = false,
            bool soloBaja = false,
            bool soloDevueltas = false)
        {
            try
            {
                var filtros = new ProductoUnidadesGlobalFiltros
                {
                    ProductoId = productoId,
                    Estado = estado,
                    Texto = texto,
                    SoloDisponibles = soloDisponibles,
                    SoloSinNumeroSerie = soloSinNumeroSerie,
                    SoloVendidas = soloVendidas,
                    SoloFaltantes = soloFaltantes,
                    SoloBaja = soloBaja,
                    SoloDevueltas = soloDevueltas
                };

                var resultado = await _productoUnidadService.BuscarUnidadesGlobalAsync(filtros);
                var productos = await _productoService.GetAllAsync();

                var viewModel = new ProductoUnidadesGlobalViewModel
                {
                    Filtros = new ProductoUnidadesGlobalFiltrosViewModel
                    {
                        ProductoId = productoId,
                        Estado = estado,
                        Texto = texto,
                        SoloDisponibles = soloDisponibles,
                        SoloSinNumeroSerie = soloSinNumeroSerie,
                        SoloVendidas = soloVendidas,
                        SoloFaltantes = soloFaltantes,
                        SoloBaja = soloBaja,
                        SoloDevueltas = soloDevueltas
                    },
                    Resumen = new ProductoUnidadesGlobalResumenViewModel
                    {
                        TotalUnidades = resultado.TotalUnidades,
                        TotalEnStock = resultado.TotalEnStock,
                        TotalVendidas = resultado.TotalVendidas,
                        TotalFaltantes = resultado.TotalFaltantes,
                        TotalBaja = resultado.TotalBaja,
                        TotalDevueltas = resultado.TotalDevueltas,
                        TotalEnReparacion = resultado.TotalEnReparacion,
                        TotalAnuladas = resultado.TotalAnuladas,
                        TotalReservadas = resultado.TotalReservadas
                    },
                    Items = resultado.Items.Select(i => new ProductoUnidadGlobalItemViewModel
                    {
                        Id = i.Id,
                        ProductoId = i.ProductoId,
                        ProductoCodigo = i.ProductoCodigo,
                        ProductoNombre = i.ProductoNombre,
                        CodigoInternoUnidad = i.CodigoInternoUnidad,
                        NumeroSerie = i.NumeroSerie,
                        Estado = i.Estado,
                        UbicacionActual = i.UbicacionActual,
                        FechaIngreso = i.FechaIngreso,
                        ClienteNombre = i.ClienteNombre,
                        VentaDetalleId = i.VentaDetalleId,
                        FechaVenta = i.FechaVenta
                    }).ToList()
                };

                ViewBag.ProductosDropdown = new SelectList(
                    productos
                        .OrderBy(p => p.Nombre)
                        .Select(p => new { Id = p.Id, Texto = $"{p.Codigo} — {p.Nombre}" }),
                    "Id", "Texto", productoId);

                ViewBag.EstadosDropdown = new SelectList(
                    Enum.GetValues<EstadoUnidad>()
                        .Select(e => new { Id = (int)e, Texto = HumanizarEstadoUnidad(e) }),
                    "Id", "Texto",
                    estado.HasValue ? (int?)estado.Value : null);

                return View("UnidadesGlobal", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar reporte global de unidades");
                TempData["Error"] = "Error al cargar el reporte. Intentá nuevamente.";
                return RedirectToAction(nameof(Index));
            }
        }

        // Mismas etiquetas que _EstadoUnidadBadge (el dropdown de filtro mostraba el nombre del enum crudo).
        private static string HumanizarEstadoUnidad(EstadoUnidad e) => e switch
        {
            EstadoUnidad.EnStock => "En stock",
            EstadoUnidad.EnReparacion => "En reparación",
            _ => e.ToString()
        };

        private async Task PrepararPreviewCargaMasivaAsync(ProductoUnidadCargaMasivaViewModel cargaMasiva)
        {
            cargaMasiva.Preview.Clear();
            cargaMasiva.PreviewListo = false;

            var series = ParsearNumerosSerieCargaMasiva(cargaMasiva.NumerosSerieTexto);

            ValidarCantidadSinSerieCargaMasiva(cargaMasiva.CantidadSinSerie);
            ValidarDuplicadosEnCargaMasiva(series);
            await ValidarDuplicadosExistentesCargaMasivaAsync(cargaMasiva.ProductoId, series);

            var total = cargaMasiva.CantidadSinSerie + series.Count;
            if (total == 0)
            {
                ModelState.AddModelError(
                    $"{nameof(ProductoUnidadesViewModel.CargaMasiva)}.{nameof(ProductoUnidadCargaMasivaViewModel.CantidadSinSerie)}",
                    "Indica una cantidad sin serie o pega al menos un numero de serie.");
                return;
            }

            if (total > MaxUnidadesCargaMasiva)
            {
                ModelState.AddModelError(
                    $"{nameof(ProductoUnidadesViewModel.CargaMasiva)}.{nameof(ProductoUnidadCargaMasivaViewModel.CantidadSinSerie)}",
                    $"La carga masiva admite hasta {MaxUnidadesCargaMasiva} unidades por operacion.");
                return;
            }

            var orden = 1;
            for (var i = 0; i < cargaMasiva.CantidadSinSerie; i++)
            {
                cargaMasiva.Preview.Add(new ProductoUnidadCargaMasivaPreviewItemViewModel
                {
                    Orden = orden++
                });
            }

            foreach (var serie in series)
            {
                cargaMasiva.Preview.Add(new ProductoUnidadCargaMasivaPreviewItemViewModel
                {
                    Orden = orden++,
                    NumeroSerie = serie
                });
            }
        }

        private static List<string> ParsearNumerosSerieCargaMasiva(string? numerosSerieTexto)
            => string.IsNullOrWhiteSpace(numerosSerieTexto)
                ? new List<string>()
                : numerosSerieTexto
                    .Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None)
                    .Select(s => s.Trim())
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .ToList();

        private void ValidarCantidadSinSerieCargaMasiva(int cantidadSinSerie)
        {
            if (cantidadSinSerie < 0)
            {
                ModelState.AddModelError(
                    $"{nameof(ProductoUnidadesViewModel.CargaMasiva)}.{nameof(ProductoUnidadCargaMasivaViewModel.CantidadSinSerie)}",
                    "La cantidad sin serie no puede ser negativa.");
            }

            if (cantidadSinSerie > MaxUnidadesCargaMasiva)
            {
                ModelState.AddModelError(
                    $"{nameof(ProductoUnidadesViewModel.CargaMasiva)}.{nameof(ProductoUnidadCargaMasivaViewModel.CantidadSinSerie)}",
                    $"La cantidad sin serie no puede superar {MaxUnidadesCargaMasiva} unidades.");
            }
        }

        private void ValidarDuplicadosEnCargaMasiva(IReadOnlyCollection<string> series)
        {
            var seriesDuplicadas = series
                .GroupBy(s => s, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();

            if (seriesDuplicadas.Any())
            {
                ModelState.AddModelError(
                    $"{nameof(ProductoUnidadesViewModel.CargaMasiva)}.{nameof(ProductoUnidadCargaMasivaViewModel.NumerosSerieTexto)}",
                    $"Hay numeros de serie repetidos en la carga: {string.Join(", ", seriesDuplicadas)}.");
            }

            var seriesLargas = series
                .Where(s => s.Length > 100)
                .ToList();

            if (seriesLargas.Any())
            {
                ModelState.AddModelError(
                    $"{nameof(ProductoUnidadesViewModel.CargaMasiva)}.{nameof(ProductoUnidadCargaMasivaViewModel.NumerosSerieTexto)}",
                    "Cada numero de serie debe tener 100 caracteres o menos.");
            }
        }

        private async Task ValidarDuplicadosExistentesCargaMasivaAsync(int productoId, IReadOnlyCollection<string> series)
        {
            if (!series.Any())
                return;

            var existentes = await _productoUnidadService.ObtenerPorProductoAsync(productoId);
            var seriesExistentes = existentes
                .Where(u => !string.IsNullOrWhiteSpace(u.NumeroSerie))
                .Select(u => u.NumeroSerie!)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var duplicadas = series
                .Where(seriesExistentes.Contains)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (duplicadas.Any())
            {
                ModelState.AddModelError(
                    $"{nameof(ProductoUnidadesViewModel.CargaMasiva)}.{nameof(ProductoUnidadCargaMasivaViewModel.NumerosSerieTexto)}",
                    $"Ya existen unidades activas con estos numeros de serie: {string.Join(", ", duplicadas)}.");
            }
        }

        #endregion
    }
}
