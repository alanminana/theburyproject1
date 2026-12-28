using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Geografia;
using TheBuryProject.Services.Planillas;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// Calidad de datos (Configuración › Datos y documentos): qué clientes, productos, proveedores, categorías y marcas tienen
    /// datos por completar o revisar, con el enlace para completarlos en la pantalla de cada maestro (al guardarlos se revalidan
    /// solos). También: la revisión integral, la descarga en CSV y la corrección con una planilla (vista previa, confirmación y
    /// aplicación con el servicio de cada maestro, ver <see cref="CorreccionCsvService"/>).
    /// </summary>
    [Authorize]
    [PermisoRequerido(Modulo = "calidaddatos", Accion = "view")]
    public class CalidadDatosController : Controller
    {
        private const int CorreccionesAnteriores = 10;

        private readonly CalidadDatosService _calidad;
        private readonly CorreccionCsvService _correccion;
        private readonly ICatalogoGeograficoService _geografia;
        private readonly ILogger<CalidadDatosController> _logger;

        public CalidadDatosController(
            CalidadDatosService calidad, CorreccionCsvService correccion, ICatalogoGeograficoService geografia,
            ILogger<CalidadDatosController> logger)
        {
            _calidad = calidad;
            _correccion = correccion;
            _geografia = geografia;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(FiltroCalidadDatos filtro, bool parcial = false, string? volverA = null, CancellationToken ct = default)
        {
            // Llegando desde el aviso de Inventario, «Volver a Inventario» lleva a esa lista con su filtro (S-24).
            ViewData["VolverInventario"] = Url.VolverAInventario(volverA);
            // Sin la pestaña pedida (o sin ninguna elegida), la primera que el usuario puede ver; sin ninguna, nada.
            var visibles = CalidadDatosUi.Visibles(User);
            if (visibles.Count == 0)
                return Forbid();
            filtro = Validado(filtro);
            if (!visibles.Contains(filtro.Entidad))
                filtro = filtro with { Entidad = visibles[0], Regla = null };
            var modelo = await _calidad.ListarAsync(filtro, ct);
            return parcial ? PartialView("_CalidadResultados", modelo) : View(modelo);
        }

        /// <summary>
        /// Descarga de lo filtrado: <c>tipo=correccion</c> es la planilla para corregir (exige además poder corregir), en CSV o, con
        /// <c>formato=Excel</c>, como libro de Excel; si no, la lista de datos a completar o revisar (CSV).
        /// </summary>
        [HttpGet]
        [PermisoRequerido(Modulo = "calidaddatos", Accion = "export")]
        public async Task<IActionResult> Exportar(FiltroCalidadDatos filtro, string? tipo, FormatoPlanilla formato = FormatoPlanilla.Csv,
            CancellationToken ct = default)
        {
            filtro = Validado(filtro) with { Pagina = 1 };
            if (!CalidadDatosUi.PuedeVer(User, filtro.Entidad))
                return Forbid();
            if (string.Equals(tipo, "correccion", StringComparison.OrdinalIgnoreCase))
            {
                if (!User.TienePermiso("calidaddatos", "correct") || !PuedeEditar(filtro.Entidad))
                    return Forbid();
                if (!Enum.IsDefined(formato))
                    return BadRequest();
                var (planilla, total) = await _correccion.ExportarCorreccionAsync(filtro, formato, ct);
                if (planilla == null)
                {
                    TempData["Error"] = total <= CorreccionCsvService.MaximoFilas
                        ? EscritorPlanilla.SinTurno
                        : $"Lo filtrado tiene {total:N0} registros y la planilla admite hasta {CorreccionCsvService.MaximoFilas:N0}: "
                          + "filtrá por lo que falta o por estado antes de descargarla.";
                    return RedirectToAction(nameof(Corregir), RutaFiltro(filtro));
                }
                return File(planilla.Contenido, planilla.TipoContenido, planilla.Nombre);
            }

            var lista = await _correccion.ExportarDiagnosticoAsync(filtro, ct);
            if (lista == null)
            {
                TempData["Error"] = "Lo filtrado es demasiado para una sola descarga: filtrá antes de descargar.";
                return RedirectToAction(nameof(Index), RutaFiltro(filtro));
            }
            return File(lista.Contenido, "text/csv; charset=utf-8", lista.Nombre);
        }

        /// <summary>Página «Corregir con una planilla»: descargar lo filtrado, completar y subir.</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = "calidaddatos", Accion = "correct")]
        public async Task<IActionResult> Corregir(FiltroCalidadDatos filtro, CancellationToken ct = default)
        {
            filtro = Validado(filtro) with { Pagina = 1, Estado = EstadoInconsistencia.Abierta };
            if (!PuedeEditar(filtro.Entidad))
                return Forbid();
            var listado = await _calidad.ListarAsync(filtro, ct);
            return View(new CorregirCalidadViewModel
            {
                Filtro = listado.Filtro,
                Registros = listado.Pagina.TotalRecords,
                Columnas = PlantillaCorreccion.De(filtro.Entidad).Campos.Select(c => c.Encabezado).ToList(),
                Anteriores = await _correccion.UltimasAsync(filtro.Entidad, User.Identity?.Name, CorreccionesAnteriores, ct),
            });
        }

        /// <summary>Sube la planilla y arma la vista previa. No cambia ningún dato.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "calidaddatos", Accion = "correct")]
        [RequestSizeLimit(2 * CorreccionCsvService.MaximoBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = 2 * CorreccionCsvService.MaximoBytes)]
        public async Task<IActionResult> Corregir(EntidadMaestra entidad, IFormFile? archivo, CancellationToken ct = default)
        {
            if (!Enum.IsDefined(entidad))
                return BadRequest();
            if (!PuedeEditar(entidad))
                return Forbid();
            if (archivo == null || archivo.Length == 0)
            {
                TempData["Error"] = "Elegí el archivo de la planilla.";
                return RedirectToAction(nameof(Corregir), new { Entidad = entidad });
            }

            await using var contenido = archivo.OpenReadStream();
            var (loteId, error) = await _correccion.PrepararAsync(entidad, archivo.FileName, contenido, User.Identity?.Name, Permisos(entidad), ct);
            if (loteId == null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Corregir), new { Entidad = entidad });
            }
            return RedirectToAction(nameof(Correccion), new { id = loteId });
        }

        /// <summary>Vista previa (o resultado) de una corrección propia.</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = "calidaddatos", Accion = "correct")]
        public async Task<IActionResult> Correccion(int id, CancellationToken ct = default)
        {
            var modelo = await _correccion.ObtenerAsync(id, User.Identity?.Name, ct);
            return modelo == null ? NotFound() : View(modelo);
        }

        private static string Corregidos(EntidadMaestra entidad, int cantidad) =>
            (cantidad == 1 ? "Se corrigió " : "Se corrigieron ") + CalidadDatosUi.Cantidad(entidad, cantidad);

        /// <summary>Aplica la vista previa (una sola vez).</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "calidaddatos", Accion = "correct")]
        public async Task<IActionResult> Aplicar(int id, CancellationToken ct = default)
        {
            var previa = await _correccion.ObtenerAsync(id, User.Identity?.Name, ct);
            if (previa == null)
                return NotFound();
            if (!PuedeEditar(previa.Entidad))
                return Forbid();

            // Las filas con errores ya se veían en la vista previa: solo es un problema lo que falló al aplicar.
            var aCambiar = previa.Filas.Count(f => f.Accion == AccionImportacionItem.Modificar);
            var (lote, error) = await _correccion.AplicarAsync(id, User.Identity?.Name, Permisos(previa.Entidad), ct);
            if (lote == null)
                TempData["Error"] = error;
            else if (lote.Modificados >= aCambiar)
                TempData["Success"] = $"{Corregidos(previa.Entidad, lote.Modificados)}.";
            else
            {
                var fallaron = aCambiar - lote.Modificados;
                TempData["Error"] = $"{Corregidos(previa.Entidad, lote.Modificados)}. "
                    + (fallaron == 1 ? "1 no se pudo corregir" : $"{fallaron:N0} no se pudieron corregir")
                    + ": abajo, en «No se aplicaron», está el motivo.";
            }
            return RedirectToAction(nameof(Correccion), new { id });
        }

        /// <summary>Descarta la vista previa sin cambiar nada.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "calidaddatos", Accion = "correct")]
        public async Task<IActionResult> Descartar(int id, CancellationToken ct = default)
        {
            var previa = await _correccion.ObtenerAsync(id, User.Identity?.Name, ct);
            if (previa == null)
                return NotFound();
            // La corrección automática con la lista oficial no viene de una planilla: vuelve a Calidad de datos.
            var automatica = previa.Lote.SistemaOrigen == PlanillaService.OrigenCorreccionLocalidades;
            if (await _correccion.DescartarAsync(id, User.Identity?.Name, ct))
                TempData["Success"] = $"Se descartó {(automatica ? "la corrección" : "la planilla")}: no se cambió ningún dato.";
            else
                TempData["Error"] = "Esta vista previa ya se aplicó o se descartó.";
            return automatica
                ? RedirectToAction(nameof(Index), new { Entidad = previa.Entidad })
                : RedirectToAction(nameof(Corregir), new { Entidad = previa.Entidad });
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

        /// <summary>
        /// Q-44: prepara la corrección automática de las localidades de los clientes con la lista oficial y abre su vista previa.
        /// No cambia ningún cliente: se aplica desde la vista previa, como una planilla.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "calidaddatos", Accion = "correct")]
        public async Task<IActionResult> CorregirLocalidades(CancellationToken ct = default)
        {
            if (!PuedeEditar(EntidadMaestra.Cliente))
                return Forbid();
            var (loteId, error) = await _correccion.PrepararCorreccionLocalidadesAsync(
                User.Identity?.Name, Permisos(EntidadMaestra.Cliente), ct);
            if (loteId == null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Index), new { Entidad = EntidadMaestra.Cliente });
            }
            return RedirectToAction(nameof(Correccion), new { id = loteId });
        }

        /// <summary>Descarga ahora la lista oficial de provincias y localidades (la tarea programada lo hace cada 30 días).</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "calidaddatos", Accion = "revalidate")]
        public async Task<IActionResult> ActualizarLocalidades(CancellationToken ct = default)
        {
            var resultado = await _geografia.ActualizarAsync(
                DisparadorActualizacionCatalogo.Usuario, User.Identity?.Name ?? "Usuario", ct);
            TempData[resultado.Exitoso ? "Success" : "Error"] = resultado.Mensaje;
            return RedirectToAction(nameof(Index), new { Entidad = EntidadMaestra.Cliente });
        }

        private static FiltroCalidadDatos Validado(FiltroCalidadDatos filtro)
        {
            if (!Enum.IsDefined(filtro.Entidad))
                filtro = filtro with { Entidad = EntidadMaestra.Cliente };
            if (!Enum.IsDefined(filtro.Estado))
                filtro = filtro with { Estado = EstadoInconsistencia.Abierta };
            if (filtro.Gravedad is { } g && !Enum.IsDefined(g))
                filtro = filtro with { Gravedad = null };
            return filtro;
        }

        private static object RutaFiltro(FiltroCalidadDatos f) =>
            new { f.Entidad, f.Regla, f.Gravedad, f.Estado, f.Activo, f.Buscar };

        /// <summary>Corregir muestra y cambia los datos del maestro: exige verlo y editarlo.</summary>
        private bool PuedeEditar(EntidadMaestra entidad)
        {
            var (modulo, accion) = CalidadDatosUi.PermisoEdicion(entidad);
            return CalidadDatosUi.PuedeVer(User, entidad) && User.TienePermiso(modulo, accion);
        }

        /// <summary>Costos y precios de productos exigen además «Aplicar cambio» de Precios, como en la edición del producto.</summary>
        private PermisosCorreccion Permisos(EntidadMaestra entidad) =>
            new(PuedeEditar(entidad), entidad == EntidadMaestra.Producto && User.TienePermiso("precios", "apply"));
    }
}
