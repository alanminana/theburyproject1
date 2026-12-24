using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Planillas;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// Planillas de un maestro (botón «Planillas» de Clientes, Proveedores e Inventario › Productos): bajar lo filtrado en Excel o
    /// CSV y cambiar datos con una planilla (vista previa, confirmación y aplicación con el servicio de cada maestro; ver
    /// <see cref="PlanillaService"/>).
    /// <para>
    /// Los permisos dependen del maestro, así que cada acción los controla adentro: bajar exige verlo y su «Exportar»; cambiar
    /// datos exige además «Planillas: cambiar datos por planilla» (<c>importar</c>) y su permiso de edición (la planilla trae los
    /// datos de hasta 5.000 registros: es también una exportación). Las acciones que cambian datos figuran con ese motivo en
    /// <c>AccionesMutantesTodosLosControllersContractTests</c>.
    /// </para>
    /// </summary>
    [Authorize]
    public class PlanillasController : Controller
    {
        private const int PlanillasAnteriores = 10;

        private readonly ListadosPlanillaService _listados;
        private readonly PlanillaService _planillas;
        private readonly ISeguridadAuditoriaService _auditoria;

        public PlanillasController(ListadosPlanillaService listados, PlanillaService planillas, ISeguridadAuditoriaService auditoria)
        {
            _listados = listados;
            _planillas = planillas;
            _auditoria = auditoria;
        }

        /// <summary>Los maestros que se pueden bajar. Cambiar datos: los de <see cref="PerfilPlanilla.Datos"/>.</summary>
        private static readonly EntidadMaestra[] SeBajan =
            [EntidadMaestra.Cliente, EntidadMaestra.Proveedor, EntidadMaestra.Producto, EntidadMaestra.Categoria, EntidadMaestra.Marca];

        [HttpGet]
        public async Task<IActionResult> Index(EntidadMaestra entidad, FiltroPlanilla filtro, CancellationToken ct = default)
        {
            if (!SeBajan.Contains(entidad))
                return NotFound();
            var puedeBajar = PuedeBajar(entidad);
            var puedeCambiar = PuedeCambiar(entidad);
            if (!puedeBajar && !puedeCambiar)
                return Forbid();

            return View(new PlanillasViewModel
            {
                Entidad = entidad,
                Ruta = filtro.Ruta(entidad),
                Filtrado = filtro.Descripcion(entidad),
                Registros = await _listados.ContarAsync(entidad, filtro),
                PuedeBajar = puedeBajar,
                PuedeCambiar = puedeCambiar,
                Columnas = puedeCambiar ? PerfilPlanilla.Datos.Campos(entidad).Select(c => c.Encabezado).ToList() : [],
                Anteriores = puedeCambiar
                    ? await _planillas.UltimasAsync(PerfilPlanilla.Datos, entidad, User.Identity?.Name, PlanillasAnteriores, ct)
                    : [],
                VolverUrl = Volver(entidad, filtro),
                VolverTexto = Listado(entidad),
            });
        }

        /// <summary>Lo filtrado, con las columnas del listado, para consultar (no se vuelve a subir).</summary>
        [HttpGet]
        public async Task<IActionResult> Bajar(EntidadMaestra entidad, FiltroPlanilla filtro, FormatoPlanilla formato = FormatoPlanilla.Excel)
        {
            if (!SeBajan.Contains(entidad) || !Enum.IsDefined(formato))
                return NotFound();
            if (!PuedeBajar(entidad))
                return Forbid();

            // El costo y el margen, con el mismo permiso que en la tabla del catálogo.
            var (contenido, total) = await _listados.ListadoAsync(entidad, filtro, verCosto: User.TienePermiso("productos", "update"));
            if (contenido == null)
            {
                TempData["Error"] = $"Lo filtrado tiene {total:N0} registros y se pueden bajar hasta {ListadosPlanillaService.MaximoListado:N0} "
                    + "de una vez: filtrá el listado antes de bajarlo.";
                return RedirectToAction(nameof(Index), Ruta(entidad, filtro));
            }

            var (modulo, _) = PermisoExportar(entidad);
            await _auditoria.RegistrarEventoAsync(modulo, "export", entidad.ToString(), Detalle("Bajó la lista", total, entidad, filtro, formato));
            var archivo = EscritorPlanilla.Escribir(formato, Archivo(entidad, "lista"), contenido);
            return File(archivo.Contenido, archivo.TipoContenido, archivo.Nombre);
        }

        /// <summary>La planilla «Cambiar datos» de lo filtrado (firmada fila por fila), para completar y subir.</summary>
        [HttpGet]
        public async Task<IActionResult> Descargar(EntidadMaestra entidad, FiltroPlanilla filtro, FormatoPlanilla formato = FormatoPlanilla.Excel,
            CancellationToken ct = default)
        {
            if (!PerfilPlanilla.Datos.Entidades.Contains(entidad) || !Enum.IsDefined(formato))
                return NotFound();
            if (!PuedeCambiar(entidad))
                return Forbid();

            var (ids, total) = await _listados.IdsAsync(entidad, filtro, PlanillaService.MaximoFilas);
            if (total == 0 || total > PlanillaService.MaximoFilas)
            {
                TempData["Error"] = total == 0
                    ? $"No hay {CalidadDatosUi.Plural(entidad).ToLowerInvariant()} en lo filtrado."
                    : $"Lo filtrado tiene {total:N0} registros y la planilla admite hasta {PlanillaService.MaximoFilas:N0}: filtrá el listado antes de descargarla.";
                return RedirectToAction(nameof(Index), Ruta(entidad, filtro));
            }

            var contenido = await _planillas.ArmarAsync(PerfilPlanilla.Datos, entidad, ids, problemas: null, ct);
            var (modulo, _) = PermisoExportar(entidad);
            await _auditoria.RegistrarEventoAsync(modulo, "export", entidad.ToString(),
                Detalle("Descargó la planilla «Cambiar datos»", contenido.Filas.Count, entidad, filtro, formato));
            var archivo = EscritorPlanilla.Escribir(formato, Archivo(entidad, "cambiar-datos"), contenido);
            return File(archivo.Contenido, archivo.TipoContenido, archivo.Nombre);
        }

        /// <summary>Sube la planilla «Cambiar datos» y arma la vista previa. No cambia ningún dato.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(2 * PerfilPlanilla.MaximoBytesDatos)]
        [RequestFormLimits(MultipartBodyLengthLimit = 2 * PerfilPlanilla.MaximoBytesDatos)]
        public async Task<IActionResult> Subir(EntidadMaestra entidad, IFormFile? archivo, CancellationToken ct = default)
        {
            if (!PerfilPlanilla.Datos.Entidades.Contains(entidad))
                return NotFound();
            if (!PuedeCambiar(entidad))
                return Forbid();
            if (archivo == null || archivo.Length == 0)
            {
                TempData["Error"] = "Elegí el archivo de la planilla.";
                return RedirectToAction(nameof(Index), new { entidad });
            }

            await using var contenido = archivo.OpenReadStream();
            var (loteId, error) = await _planillas.PrepararAsync(PerfilPlanilla.Datos, entidad, archivo.FileName, contenido,
                User.Identity?.Name, Permisos(entidad), ct);
            if (loteId == null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Index), new { entidad });
            }
            return RedirectToAction(nameof(Lote), new { id = loteId });
        }

        /// <summary>Vista previa (o resultado) de una planilla propia.</summary>
        [HttpGet]
        public async Task<IActionResult> Lote(int id, CancellationToken ct = default)
        {
            var modelo = await _planillas.ObtenerAsync(PerfilPlanilla.Datos, id, User.Identity?.Name, ct);
            if (modelo == null)
                return NotFound();
            return PuedeCambiar(modelo.Entidad) ? View(modelo) : Forbid();
        }

        /// <summary>Aplica la vista previa (una sola vez).</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Aplicar(int id, CancellationToken ct = default)
        {
            var previa = await _planillas.ObtenerAsync(PerfilPlanilla.Datos, id, User.Identity?.Name, ct);
            if (previa == null)
                return NotFound();
            if (!PuedeCambiar(previa.Entidad))
                return Forbid();

            // Las filas con errores ya se veían en la vista previa: solo es un problema lo que falló al aplicar.
            var aCambiar = previa.Filas.Count(f => f.Accion == AccionImportacionItem.Modificar);
            var (lote, error) = await _planillas.AplicarAsync(PerfilPlanilla.Datos, id, User.Identity?.Name, Permisos(previa.Entidad), ct);
            if (lote == null)
                TempData["Error"] = error;
            else if (lote.Modificados >= aCambiar)
                TempData["Success"] = $"{Cambiados(previa.Entidad, lote.Modificados)}.";
            else
            {
                var fallaron = aCambiar - lote.Modificados;
                TempData["Error"] = $"{Cambiados(previa.Entidad, lote.Modificados)}. "
                    + (fallaron == 1 ? "1 no se pudo cambiar" : $"{fallaron:N0} no se pudieron cambiar")
                    + ": abajo, en «No se aplicaron», está el motivo.";
            }
            return RedirectToAction(nameof(Lote), new { id });
        }

        /// <summary>Descarta la vista previa sin cambiar nada.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Descartar(int id, CancellationToken ct = default)
        {
            var previa = await _planillas.ObtenerAsync(PerfilPlanilla.Datos, id, User.Identity?.Name, ct);
            if (previa == null)
                return NotFound();
            if (!PuedeCambiar(previa.Entidad))
                return Forbid();
            if (await _planillas.DescartarAsync(PerfilPlanilla.Datos, id, User.Identity?.Name, ct))
                TempData["Success"] = "Se descartó la planilla: no se cambió ningún dato.";
            else
                TempData["Error"] = "Esta vista previa ya se aplicó o se descartó.";
            return RedirectToAction(nameof(Index), new { entidad = previa.Entidad });
        }

        // ---- Permisos ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// «Exportar» de cada maestro. Categorías y marcas no tienen uno propio: su árbol se baja con el de Productos (es parte del
        /// catálogo y no lleva datos personales).
        /// </summary>
        private static (string Modulo, string Accion) PermisoExportar(EntidadMaestra entidad) => entidad switch
        {
            EntidadMaestra.Cliente => ("clientes", "export"),
            EntidadMaestra.Proveedor => ("proveedores", "export"),
            _ => ("productos", "export"),
        };

        private bool PuedeBajar(EntidadMaestra entidad)
        {
            var (modulo, accion) = PermisoExportar(entidad);
            return CalidadDatosUi.PuedeVer(User, entidad) && User.TienePermiso(modulo, accion);
        }

        /// <summary>
        /// Cambiar datos: bajar el maestro (verlo y su «Exportar», porque la planilla trae sus datos), «Planillas» del maestro y su
        /// permiso de edición (el de su pantalla).
        /// </summary>
        private bool PuedeCambiar(EntidadMaestra entidad)
        {
            if (!PerfilPlanilla.Datos.Entidades.Contains(entidad))
                return false;
            var (moduloVer, _) = CalidadDatosUi.PermisoVer(entidad);
            var (moduloEdicion, accionEdicion) = CalidadDatosUi.PermisoEdicion(entidad);
            return PuedeBajar(entidad)
                && User.TienePermiso(moduloVer, "importar")
                && User.TienePermiso(moduloEdicion, accionEdicion);
        }

        /// <summary>La planilla «Cambiar datos» no tiene importes; el permiso de precios va por si una columna futura lo pide.</summary>
        private PermisosCorreccion Permisos(EntidadMaestra entidad) =>
            new(PuedeCambiar(entidad), entidad == EntidadMaestra.Producto && User.TienePermiso("precios", "apply"));

        // ---- Auxiliares -------------------------------------------------------------------------------------------------

        private static string Cambiados(EntidadMaestra entidad, int cantidad) =>
            (cantidad == 1 ? "Se cambió " : "Se cambiaron ") + CalidadDatosUi.Cantidad(entidad, cantidad);

        private static Dictionary<string, string?> Ruta(EntidadMaestra entidad, FiltroPlanilla filtro) =>
            new(filtro.Ruta(entidad)) { ["entidad"] = entidad.ToString() };

        /// <summary>Qué se bajó, para la auditoría: cantidad, filtro en palabras y formato (sin el texto buscado ni datos personales).</summary>
        private static string Detalle(string que, int cantidad, EntidadMaestra entidad, FiltroPlanilla filtro, FormatoPlanilla formato)
        {
            var filtrado = filtro.Descripcion(entidad);
            return $"{que}: {CalidadDatosUi.Cantidad(entidad, cantidad)}"
                + (filtrado.Count > 0 ? $" ({string.Join(", ", filtrado)})" : string.Empty)
                + $", en {(formato == FormatoPlanilla.Excel ? "Excel" : "CSV")}.";
        }

        private static string Archivo(EntidadMaestra entidad, string que) =>
            $"{CalidadDatosUi.Plural(entidad).ToLowerInvariant().Replace('í', 'i')}-{que}";

        private static string Listado(EntidadMaestra entidad) => entidad switch
        {
            EntidadMaestra.Cliente => "Clientes",
            EntidadMaestra.Proveedor => "Proveedores",
            EntidadMaestra.Categoria => "Categorías",
            EntidadMaestra.Marca => "Marcas",
            _ => "Productos",
        };

        /// <summary>El controlador del listado del maestro: el menú marca ese módulo en las pantallas de Planillas.</summary>
        public static string ControladorDelListado(EntidadMaestra entidad) => entidad switch
        {
            EntidadMaestra.Cliente => "Cliente",
            EntidadMaestra.Proveedor => "Proveedor",
            _ => "Catalogo",
        };

        /// <summary>El listado de donde se vino, con el mismo filtro.</summary>
        private string Volver(EntidadMaestra entidad, FiltroPlanilla filtro)
        {
            var ruta = filtro.Ruta(entidad);
            var solapa = entidad switch
            {
                EntidadMaestra.Categoria => "categorias",
                EntidadMaestra.Marca => "marcas",
                _ => null,
            };
            if (solapa != null)
                ruta["tab"] = solapa;
            return QueryHelpers.AddQueryString(Url.Action("Index", ControladorDelListado(entidad))!, ruta);
        }
    }
}
