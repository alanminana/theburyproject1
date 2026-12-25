using TheBuryProject.Services;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    [Authorize]
    [PermisoRequerido(Modulo = "reportes", Accion = "view")]
    public class ReporteController : Controller
    {
        private readonly IReporteService _reporteService;
        private readonly IClienteService _clienteService;
        private readonly IProductoService _productoService;
        private readonly ICategoriaService _categoriaService;
        private readonly IMarcaService _marcaService;
        private readonly IUsuarioService _usuarioService;
        private readonly ILogger<ReporteController> _logger;

        public ReporteController(
            IReporteService reporteService,
            IClienteService clienteService,
            IProductoService productoService,
            ICategoriaService categoriaService,
            IMarcaService marcaService,
            IUsuarioService usuarioService,
            ILogger<ReporteController> logger)
        {
            _reporteService = reporteService;
            _clienteService = clienteService;
            _productoService = productoService;
            _categoriaService = categoriaService;
            _marcaService = marcaService;
            _usuarioService = usuarioService;
            _logger = logger;
        }

        #region Vistas — Index / Ventas / Márgenes / Morosidad / Agrupadas

        // GET: Reporte
        public IActionResult Index()
        {
            return View("Index_tw");
        }

        // GET: Reporte/Ventas
        public async Task<IActionResult> Ventas()
        {
            await CargarFiltrosViewBagAsync();

            // Por defecto mostrar último mes
            var filtro = new ReporteVentasFiltroViewModel
            {
                FechaDesde = RelojComercial.Sistema.InicioDiaComercial.AddMonths(-1),
                FechaHasta = RelojComercial.Sistema.InicioDiaComercial
            };

            ViewBag.Filtro = filtro;
            return View("Ventas_tw");
        }

        // POST: Reporte/Ventas
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Ventas(ReporteVentasFiltroViewModel filtro)
        {
            var rechazo = RechazarRango(filtro.FechaDesde, filtro.FechaHasta, nameof(Ventas));
            if (rechazo != null)
                return rechazo;

            try
            {
                await CargarFiltrosViewBagAsync();

                var resultado = await _reporteService.GenerarReporteVentasAsync(filtro);
                ViewBag.Filtro = filtro;

                return View("Ventas_tw", resultado);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar reporte de ventas");
                TempData["Error"] = "Error al generar el reporte de ventas";
                return RedirectToAction(nameof(Ventas));
            }
        }

        // GET: Reporte/Iva
        public async Task<IActionResult> Iva([FromQuery] ReporteIvaFiltroViewModel filtro)
        {
            try
            {
                filtro.FechaDesde ??= RelojComercial.Sistema.InicioDiaComercial.AddMonths(-1);
                filtro.FechaHasta ??= RelojComercial.Sistema.InicioDiaComercial;

                var rechazo = RechazarRango(filtro.FechaDesde, filtro.FechaHasta, nameof(Index));
                if (rechazo != null)
                    return rechazo;

                var resultado = await _reporteService.GenerarReporteIvaAsync(filtro);
                return View("Iva_tw", resultado);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar reporte de IVA");
                TempData["Error"] = "Error al generar el reporte de IVA";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: Reporte/Margenes
        public async Task<IActionResult> Margenes(int? categoriaId, int? marcaId)
        {
            try
            {
                await CargarFiltrosViewBagAsync();

                var resultado = await _reporteService.GenerarReporteMargenesAsync(categoriaId, marcaId);

                ViewBag.CategoriaId = categoriaId;
                ViewBag.MarcaId = marcaId;

                return View("Margenes_tw", resultado);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar reporte de márgenes");
                TempData["Error"] = "Error al generar el reporte de márgenes";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: Reporte/Morosidad
        public async Task<IActionResult> Morosidad()
        {
            try
            {
                var resultado = await _reporteService.GenerarReporteMorosidadAsync();
                return View("Morosidad_tw", resultado);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar reporte de morosidad");
                TempData["Error"] = "Error al generar el reporte de morosidad";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: Reporte/ComisionesVendedores
        [HttpGet]
        public async Task<IActionResult> ComisionesVendedores([FromQuery] ComisionVendedorFilterViewModel filtro)
        {
            try
            {
                filtro.FechaDesde ??= new DateTime(RelojComercial.Sistema.InicioDiaComercial.Year, RelojComercial.Sistema.InicioDiaComercial.Month, 1);
                filtro.FechaHasta ??= RelojComercial.Sistema.InicioDiaComercial;

                var rechazo = RechazarRango(filtro.FechaDesde, filtro.FechaHasta, nameof(Index));
                if (rechazo != null)
                    return rechazo;

                // Sin reportes.viewallcommissions solo se ven las comisiones propias.
                var verTodas = User.TienePermiso("reportes", "viewallcommissions");
                if (!verTodas)
                    filtro.VendedorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "-";

                var resultado = await _reporteService.GenerarReporteComisionesVendedoresAsync(filtro);
                await CargarFiltrosComisionesAsync(resultado);
                ViewBag.PuedeVerTodasComisiones = verTodas;

                return View("ComisionesVendedores_tw", resultado);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar reporte de comisiones por vendedor");
                TempData["Error"] = "Error al generar el reporte de comisiones por vendedor";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: Reporte/MovimientosValorizados
        [HttpGet]
        [PermisoRequerido(Modulo = "reportes", Accion = "stock")]
        public async Task<IActionResult> MovimientosValorizados()
        {
            await CargarFiltrosMovimientosValorizadosAsync();

            var filtro = new ReporteMovimientosValorizadosFiltroViewModel
            {
                FechaDesde = RelojComercial.Sistema.InicioDiaComercial.AddMonths(-1),
                FechaHasta = RelojComercial.Sistema.InicioDiaComercial
            };

            var resultado = new ReporteMovimientosValorizadosViewModel
            {
                Filtros = filtro
            };

            return View("MovimientosValorizados_tw", resultado);
        }

        // POST: Reporte/MovimientosValorizados
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "reportes", Accion = "stock")]
        public async Task<IActionResult> MovimientosValorizados(ReporteMovimientosValorizadosFiltroViewModel filtro)
        {
            var rechazo = RechazarRango(filtro.FechaDesde, filtro.FechaHasta, nameof(MovimientosValorizados));
            if (rechazo != null)
                return rechazo;

            try
            {
                await CargarFiltrosMovimientosValorizadosAsync();
                var resultado = await _reporteService.GenerarReporteMovimientosValorizadosAsync(filtro);

                return View("MovimientosValorizados_tw", resultado);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar reporte de movimientos valorizados");
                TempData["Error"] = "Error al generar el reporte de movimientos valorizados";
                return RedirectToAction(nameof(MovimientosValorizados));
            }
        }

        // GET: Reporte/VentasAgrupadas
        [HttpGet]
        public async Task<IActionResult> VentasAgrupadas(DateTime? fechaDesde, DateTime? fechaHasta, string agruparPor = "dia")
        {
            try
            {
                var desde = fechaDesde ?? RelojComercial.Sistema.InicioDiaComercial.AddMonths(-1);
                var hasta = fechaHasta ?? RelojComercial.Sistema.InicioDiaComercial;

                var errorRango = ErrorRango(desde, hasta);
                if (errorRango != null)
                    return BadRequest(errorRango);

                var datos = await _reporteService.ObtenerVentasAgrupadasAsync(desde, hasta, agruparPor);

                return Json(datos);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener ventas agrupadas");
                return BadRequest("Error al obtener datos");
            }
        }

        #endregion

        #region Exportar — Excel y PDF

        // GET: Reporte/ExportarVentasExcel
        [PermisoRequerido(Modulo = "reportes", Accion = "export")]
        public async Task<IActionResult> ExportarVentasExcel([FromQuery] ReporteVentasFiltroViewModel filtro)
            => RechazarRango(filtro.FechaDesde, filtro.FechaHasta, nameof(Ventas)) ?? await ExportarExcel(
                () => _reporteService.ExportarVentasExcelAsync(filtro, User.PuedeAplicarDescuentos()),
                "ReporteVentas",
                nameof(Ventas));

        // GET: Reporte/ExportarMargenesExcel
        [PermisoRequerido(Modulo = "reportes", Accion = "export")]
        public async Task<IActionResult> ExportarMargenesExcel(int? categoriaId, int? marcaId)
            => await ExportarExcel(
                () => _reporteService.ExportarMargenesExcelAsync(categoriaId, marcaId),
                "ReporteMargenes",
                nameof(Margenes));

        // GET: Reporte/ExportarMorosidadExcel
        [PermisoRequerido(Modulo = "reportes", Accion = "export")]
        public async Task<IActionResult> ExportarMorosidadExcel()
            => await ExportarExcel(
                () => _reporteService.ExportarMorosidadExcelAsync(),
                "ReporteMorosidad",
                nameof(Morosidad));

        // GET: Reporte/ExportarMovimientosValorizadosExcel
        // SEG-003: exportar exige además el permiso de la pantalla (reportes.stock). Cada [PermisoRequerido] es un filtro de autorización
        // propio (AllowMultiple): se exigen todos.
        [PermisoRequerido(Modulo = "reportes", Accion = "export")]
        [PermisoRequerido(Modulo = "reportes", Accion = "stock")]
        public async Task<IActionResult> ExportarMovimientosValorizadosExcel([FromQuery] ReporteMovimientosValorizadosFiltroViewModel filtro)
            => RechazarRango(filtro.FechaDesde, filtro.FechaHasta, nameof(MovimientosValorizados)) ?? await ExportarExcel(
                () => _reporteService.ExportarMovimientosValorizadosExcelAsync(filtro),
                "ReporteMovimientosValorizados",
                nameof(MovimientosValorizados));

        // GET: Reporte/ExportarVentasPdf
        [PermisoRequerido(Modulo = "reportes", Accion = "export")]
        public async Task<IActionResult> ExportarVentasPdf([FromQuery] ReporteVentasFiltroViewModel filtro)
            => RechazarRango(filtro.FechaDesde, filtro.FechaHasta, nameof(Ventas)) ?? await ExportarPdf(
                () => _reporteService.GenerarVentasPdfAsync(filtro),
                "ReporteVentas",
                nameof(Ventas));

        // GET: Reporte/ExportarMorosidadPdf
        [PermisoRequerido(Modulo = "reportes", Accion = "export")]
        public async Task<IActionResult> ExportarMorosidadPdf()
            => await ExportarPdf(
                () => _reporteService.GenerarMorosidadPdfAsync(),
                "ReporteMorosidad",
                nameof(Morosidad));

        #endregion

        #region Métodos auxiliares

        private const int AnioMinimo = 2000;
        private const int AnioMaximo = 2100;

        // Un rango invertido devolvía un reporte vacío o en cero sin avisar, y fechas extremas terminaban en un error genérico.
        internal static string? ErrorRango(DateTime? desde, DateTime? hasta)
        {
            if ((desde.HasValue && (desde.Value.Year < AnioMinimo || desde.Value.Year > AnioMaximo)) ||
                (hasta.HasValue && (hasta.Value.Year < AnioMinimo || hasta.Value.Year > AnioMaximo)))
                return $"Las fechas deben estar entre los años {AnioMinimo} y {AnioMaximo}.";

            if (desde.HasValue && hasta.HasValue && desde.Value.Date > hasta.Value.Date)
                return "La fecha desde no puede ser posterior a la fecha hasta.";

            return null;
        }

        private IActionResult? RechazarRango(DateTime? desde, DateTime? hasta, string accion)
        {
            var error = ErrorRango(desde, hasta);
            if (error == null)
                return null;

            TempData["Error"] = error;
            return RedirectToAction(accion);
        }

        private async Task<IActionResult> ExportarExcel(Func<Task<byte[]>> generarDatos, string nombreReporte, string accionFallback)
        {
            try
            {
                var data = await generarDatos();
                var fileName = $"{nombreReporte}_{DateTime.UtcNow.AHoraComercial():yyyyMMdd_HHmmss}.xlsx";   // P-1: hora comercial
                return File(data, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
            catch (NotImplementedException)
            {
                TempData["Warning"] = "La exportación a Excel aún no está implementada. Requiere instalar el paquete ClosedXML.";
                return RedirectToAction(accionFallback);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al exportar {Reporte} a Excel", nombreReporte);
                TempData["Error"] = "Error al exportar el reporte";
                return RedirectToAction(accionFallback);
            }
        }

        private async Task<IActionResult> ExportarPdf(Func<Task<byte[]>> generarDatos, string nombreReporte, string accionFallback)
        {
            try
            {
                var data = await generarDatos();
                var fileName = $"{nombreReporte}_{DateTime.UtcNow.AHoraComercial():yyyyMMdd_HHmmss}.pdf";   // P-1: hora comercial
                return File(data, "application/pdf", fileName);
            }
            catch (NotImplementedException)
            {
                TempData["Warning"] = "La exportación a PDF aún no está implementada. Requiere instalar el paquete QuestPDF o iTextSharp.";
                return RedirectToAction(accionFallback);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al exportar {Reporte} a PDF", nombreReporte);
                TempData["Error"] = "Error al exportar el reporte";
                return RedirectToAction(accionFallback);
            }
        }

        private async Task CargarFiltrosViewBagAsync()
        {
            var clientes = await _clienteService.GetAllAsync();
            var productos = await _productoService.GetAllAsync();
            var categorias = await _categoriaService.GetAllAsync();
            var marcas = await _marcaService.GetAllAsync();

            var usuarios = await _usuarioService.GetUsuarioSelectListAsync();

            ViewBag.Clientes = new SelectList(clientes, "Id", "NombreCompleto");
            ViewBag.Productos = new SelectList(productos, "Id", "Nombre");
            ViewBag.Categorias = new SelectList(categorias, "Id", "Nombre");
            ViewBag.Marcas = new SelectList(marcas, "Id", "Nombre");
            ViewBag.Vendedores = new SelectList(usuarios, "Id", "UserName");
        }

        private async Task CargarFiltrosComisionesAsync(ComisionVendedorReporteViewModel reporte)
        {
            var productos = await _productoService.GetAllAsync();
            var usuarios = await _usuarioService.GetUsuarioSelectListAsync();

            reporte.Vendedores = new SelectList(
                usuarios,
                "Id",
                "UserName",
                reporte.Filtros.VendedorUserId);

            reporte.Productos = new SelectList(
                productos,
                "Id",
                "Nombre",
                reporte.Filtros.ProductoId);

            reporte.TiposPago = EnumHelper.GetSelectList<TipoPago>(reporte.Filtros.TipoPago);
            reporte.EstadosVenta = EnumHelper.GetSelectList<EstadoVenta>(reporte.Filtros.EstadoVenta);
        }

        private async Task CargarFiltrosMovimientosValorizadosAsync()
        {
            var productos = await _productoService.GetAllAsync();

            ViewBag.Productos = new SelectList(
                productos.OrderBy(p => p.Nombre),
                "Id",
                "Nombre");

            ViewBag.TiposMovimiento = EnumHelper.GetSelectList<TipoMovimiento>();
            ViewBag.FuentesCosto = new SelectList(
                FuenteCostoUi.Todas.Select(f => new SelectListItem(FuenteCostoUi.Legible(f), f)),
                "Value",
                "Text");
        }

        #endregion
    }
}
