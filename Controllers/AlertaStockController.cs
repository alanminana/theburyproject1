using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    [Authorize]
    [PermisoRequerido(Modulo = "stock", Accion = "viewalerts")]
    public class AlertaStockController : Controller
    {
        private readonly IAlertaStockService _alertaStockService;
        private readonly IProductoService _productoService;
        private readonly ILogger<AlertaStockController> _logger;
        private readonly ICurrentUserService _currentUser;

        public AlertaStockController(
            IAlertaStockService alertaStockService,
            IProductoService productoService,
            ILogger<AlertaStockController> logger,
            ICurrentUserService currentUser)
        {
            _alertaStockService = alertaStockService;
            _productoService = productoService;
            _logger = logger;
            _currentUser = currentUser;
        }

        #region Vistas — Index / Pendientes / Críticos / Detalle / Estadísticas / PorProducto

        // GET: AlertaStock
        public async Task<IActionResult> Index(AlertaStockFiltroViewModel filtro)
        {
            try
            {
                // Por defecto mostrar solo pendientes
                if (!filtro.Estado.HasValue)
                {
                    filtro.Estado = EstadoAlerta.Pendiente;
                }

                var resultado = await _alertaStockService.BuscarAsync(filtro);
                var (totalPendientes, totalCriticas) = await _alertaStockService.ContarPorEstadoAsync(filtro);

                ViewBag.Filtro = filtro;
                ViewBag.TiposAlerta = Enum.GetValues<TipoAlertaStock>();
                ViewBag.Prioridades = Enum.GetValues<PrioridadAlerta>();
                ViewBag.Estados = Enum.GetValues<EstadoAlerta>();
                ViewBag.TotalPendientes = totalPendientes;
                ViewBag.TotalCriticas = totalCriticas;

                return View("Index_tw", resultado);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al listar alertas de stock");
                TempData["Error"] = "Error al cargar las alertas de stock";
                return View("Index_tw", new PaginatedResult<AlertaStockViewModel>());
            }
        }

        // GET: AlertaStock/Pendientes
        public async Task<IActionResult> Pendientes()
        {
            try
            {
                // No hay vista dedicada; Index ya soporta filtro por estado
                return RedirectToAction(nameof(Index), new { Estado = (int)EstadoAlerta.Pendiente });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener alertas pendientes");
                TempData["Error"] = "Error al cargar las alertas pendientes";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: AlertaStock/Criticos
        // «Productos críticos» pasó a ser el filtro rápido «Críticas» de Alertas (rediseño de Inventario, S-16): la dirección
        // vieja lleva ahí, en la pestaña del catálogo si se la puede abrir y si no en la lista propia.
        public IActionResult Criticos()
        {
            if (User.TienePermiso("productos", "view"))
            {
                return Redirect(Url.Action("Index", "Catalogo", new Microsoft.AspNetCore.Routing.RouteValueDictionary
                {
                    ["tab"] = "alertas",
                    ["alerta.SoloCriticos"] = true
                }) ?? "/Catalogo?tab=alertas");
            }
            return RedirectToAction(nameof(Index), new { SoloCriticos = true });
        }

        // GET: AlertaStock/Details/5
        public async Task<IActionResult> Details(int id, string? returnUrl = null)
        {
            try
            {
                // "Volver" respeta de dónde vino (Índice o Por producto) en vez de ir
                // siempre a Index — ver Details_tw.cshtml.
                ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);

                var alerta = await _alertaStockService.GetByIdAsync(id);
                if (alerta == null)
                {
                    TempData["Error"] = "Alerta no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                return View("Details_tw", alerta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener detalle de alerta {AlertaId}", id);
                TempData["Error"] = "Error al cargar los detalles de la alerta";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: AlertaStock/Estadisticas
        public async Task<IActionResult> Estadisticas()
        {
            try
            {
                var estadisticas = await _alertaStockService.GetEstadisticasAsync();
                return View("Estadisticas_tw", estadisticas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener estadísticas de alertas");
                TempData["Error"] = "Error al cargar las estadísticas";
                return View("Estadisticas_tw", new AlertaStockEstadisticasViewModel());
            }
        }

        #endregion

        #region Acciones — Resolver / Ignorar / GenerarAlertas

        // POST: AlertaStock/Resolver/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "stock", Accion = "adjust")]
        public async Task<IActionResult> Resolver(int id, string? observaciones, byte[]? rowVersion, string? returnUrl)
        {
            return await ProcesarAccionAlerta(
                id,
                observaciones,
            rowVersion,
                _alertaStockService.ResolverAlertaAsync,
                "La alerta se resolvió exitosamente",
                "No se pudo resolver la alerta",
                "resolver",
                returnUrl);
        }

        // POST: AlertaStock/Ignorar/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "stock", Accion = "adjust")]
        public async Task<IActionResult> Ignorar(int id, string? observaciones, byte[]? rowVersion, string? returnUrl)
        {
            return await ProcesarAccionAlerta(
                id,
                observaciones,
            rowVersion,
                _alertaStockService.IgnorarAlertaAsync,
                "La alerta se ignoró exitosamente",
                "No se pudo ignorar la alerta",
                "ignorar",
                returnUrl);
        }

        // POST: AlertaStock/MarcarEnProceso/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "stock", Accion = "adjust")]
        public async Task<IActionResult> MarcarEnProceso(int id, string? observaciones, byte[]? rowVersion, string? returnUrl)
        {
            return await ProcesarAccionAlerta(
                id,
                observaciones,
                rowVersion,
                _alertaStockService.MarcarEnProcesoAsync,
                "La alerta quedó marcada como en proceso",
                "No se pudo marcar la alerta como en proceso",
                "marcar en proceso",
                returnUrl);
        }

        // POST: AlertaStock/GenerarAlertas
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "stock", Accion = "adjust")]
        public async Task<IActionResult> GenerarAlertas(string? returnUrl = null)
        {
            try
            {
                var alertasCreadas = await _alertaStockService.GenerarAlertasStockBajoAsync();

                if (alertasCreadas > 0)
                {
                    TempData["Success"] = $"Se generaron {alertasCreadas} nuevas alertas de stock";
                }
                else
                {
                    TempData["Info"] = "No se generaron nuevas alertas. Todos los productos tienen stock adecuado.";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar alertas manualmente");
                TempData["Error"] = "Error al generar alertas de stock";
            }

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: AlertaStock/PorProducto/5
        public async Task<IActionResult> PorProducto(int id)
        {
            try
            {
                var producto = await _productoService.GetByIdAsync(id);
                if (producto == null)
                {
                    TempData["Error"] = "Producto no encontrado";
                    return RedirectToAction("Index", "Producto");
                }

                var alertas = await _alertaStockService.GetAlertasByProductoIdAsync(id);

                ViewBag.Producto = producto;
                return View(alertas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener alertas del producto {ProductoId}", id);
                TempData["Error"] = "Error al cargar las alertas del producto";
                return RedirectToAction("Index", "Producto");
            }
        }

        #endregion

        #region Métodos auxiliares

        // Columna Observaciones: StringLength(1000).
        internal static bool ObservacionesExcedidas(string? observaciones)
            => observaciones != null && observaciones.Trim().Length > 1000;

        private async Task<IActionResult> ProcesarAccionAlerta(
            int id,
            string? observaciones,
            byte[]? rowVersion,
            Func<int, string, string?, byte[]?, Task<bool>> accion,
            string mensajeExito,
            string mensajeError,
            string accionLog,
            string? returnUrl)
        {
            if (ObservacionesExcedidas(observaciones))
            {
                TempData["Error"] = "Las observaciones no pueden superar los 1000 caracteres.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                var exito = await accion(id, _currentUser.GetUsername(), observaciones, rowVersion);

                TempData[exito ? "Success" : "Error"] = exito ? mensajeExito : mensajeError;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al {Accion} alerta {AlertaId}", accionLog, id);
                TempData["Error"] = $"Error al {accionLog} la alerta: {ex.Message}";
            }

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction(nameof(Index));
        }

        #endregion
    }
}