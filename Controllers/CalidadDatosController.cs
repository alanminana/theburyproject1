using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// Calidad de datos (Configuración › Datos y documentos): qué clientes, productos, proveedores, categorías y marcas tienen
    /// datos por completar o revisar, con el enlace para completarlos. Los datos se corrigen en la pantalla de cada maestro: al
    /// guardarlos se revalidan solos. Acá solo se consulta y se pide la revisión integral.
    /// </summary>
    [Authorize]
    [PermisoRequerido(Modulo = "calidaddatos", Accion = "view")]
    public class CalidadDatosController : Controller
    {
        private readonly CalidadDatosService _calidad;
        private readonly ILogger<CalidadDatosController> _logger;

        public CalidadDatosController(CalidadDatosService calidad, ILogger<CalidadDatosController> logger)
        {
            _calidad = calidad;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(FiltroCalidadDatos filtro, bool parcial = false, CancellationToken ct = default)
        {
            if (!Enum.IsDefined(filtro.Entidad))
                filtro = filtro with { Entidad = EntidadMaestra.Cliente };
            if (!Enum.IsDefined(filtro.Estado))
                filtro = filtro with { Estado = EstadoInconsistencia.Abierta };
            if (filtro.Gravedad is { } g && !Enum.IsDefined(g))
                filtro = filtro with { Gravedad = null };

            var modelo = await _calidad.ListarAsync(filtro, ct);
            return parcial ? PartialView("_CalidadResultados", modelo) : View(modelo);
        }

        /// <summary>Vuelve a revisar todos los registros vigentes de un maestro. No cambia datos ni estados.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "calidaddatos", Accion = "revalidate")]
        public async Task<IActionResult> Revisar(EntidadMaestra entidad, CancellationToken ct = default)
        {
            if (!Enum.IsDefined(entidad))
                return BadRequest();

            try
            {
                var r = await _calidad.RevisarTodoAsync(entidad, User.Identity?.Name, ct);
                TempData["Success"] = $"Se revisaron {CalidadDatosUi.Cantidad(entidad, r.Revisados)}: "
                    + $"{r.Nuevas:N0} {(r.Nuevas == 1 ? "dato nuevo" : "datos nuevos")} por completar o revisar y "
                    + $"{r.Resueltas:N0} {(r.Resueltas == 1 ? "resuelto" : "resueltos")}.";
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Falló la revisión integral de calidad de {Entidad}", entidad);
                TempData["Error"] = "No se pudo terminar la revisión. Lo revisado hasta el error quedó guardado; probá de nuevo.";
            }
            return RedirectToAction(nameof(Index), new { Entidad = entidad });
        }
    }
}
