using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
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
    /// <para>
    /// Altas por planilla (PLA-003) de los cinco maestros: exigen verlo, «importar» de su módulo y su «Crear»; deshacer una planilla
    /// de altas (PLA-004) exige además su «Eliminar» (<see cref="PlanillasUi.PuedeDarDeAlta"/>). Deshacer «Cambiar datos» exige lo
    /// mismo que aplicarla. También se controlan adentro.
    /// </para>
    /// <para>
    /// Planillas de precios (T5): costos y precios de productos (PLA-001) y precios de una lista (PLA-002). Todas exigen
    /// «Planillas: cambiar precios por planilla» (<c>precios.importar</c>) con el atributo; el resto de los permisos, adentro
    /// (<see cref="PlanillasUi.PuedeCambiarPrecios"/> y <see cref="PlanillasUi.PuedeCambiarLista"/>).
    /// </para>
    /// <para>
    /// Stock contado (stock inicial): el ajuste de stock de muchos productos. Exige lo mismo que el ajuste de MovimientoStock
    /// (<c>movimientos.create</c> con el atributo y <c>movimientos.view</c> adentro, <see cref="PlanillasUi.PuedeCargarStock"/>).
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

        [HttpGet]
        public async Task<IActionResult> Index(EntidadMaestra entidad, FiltroPlanilla filtro, CancellationToken ct = default)
        {
            if (!PlanillasUi.SeBajan.Contains(entidad))
                return NotFound();
            var puedeBajar = PuedeBajar(entidad);
            var puedeCambiar = PuedeCambiar(entidad);
            var puedeDarDeAlta = PlanillasUi.PuedeDarDeAlta(User, entidad);
            if (!PlanillasUi.PuedeEntrar(User, entidad))
                return Forbid();
            // D5: con la dolarización activa los productos no se dan de alta por planilla; la pantalla lo dice antes de bajarla.
            ViewData["AltaDolarizada"] = puedeDarDeAlta && entidad == EntidadMaestra.Producto && await _planillas.DolarizadoAsync(ct);

            return View(new PlanillasViewModel
            {
                Entidad = entidad,
                Ruta = filtro.Ruta(entidad),
                Filtrado = filtro.Descripcion(entidad),
                Registros = await _listados.ContarAsync(entidad, filtro),
                PuedeBajar = puedeBajar,
                PuedeCambiar = puedeCambiar,
                Columnas = puedeCambiar ? PerfilPlanilla.Datos.Campos(entidad).Select(c => c.Encabezado).ToList() : [],
                Anteriores = await _planillas.UltimasDelMaestroAsync(
                    entidad, User.Identity?.Name, puedeCambiar, puedeDarDeAlta, PlanillasAnteriores, ct),
                VolverUrl = Volver(entidad, filtro),
                VolverTexto = Listado(entidad),
            });
        }

        /// <summary>Lo filtrado, con las columnas del listado, para consultar (no se vuelve a subir).</summary>
        [HttpGet]
        public async Task<IActionResult> Bajar(EntidadMaestra entidad, FiltroPlanilla filtro, FormatoPlanilla formato = FormatoPlanilla.Excel,
            CancellationToken ct = default)
        {
            if (!PlanillasUi.SeBajan.Contains(entidad) || !Enum.IsDefined(formato))
                return NotFound();
            if (!PuedeBajar(entidad))
                return Forbid();

            // N-37: el costo y el margen se ven con «Ver» de Precios (R-22), no con la edición de productos.
            var (contenido, total) = await _listados.ListadoAsync(entidad, filtro, verCosto: PlanillasUi.PuedeVerCosto(User));
            if (contenido == null)
            {
                TempData["Error"] = $"Lo filtrado tiene {total:N0} registros y se pueden bajar hasta {ListadosPlanillaService.MaximoListado:N0} "
                    + "de una vez: filtrá el listado antes de bajarlo.";
                return RedirectToAction(nameof(Index), Ruta(entidad, filtro));
            }

            var archivo = await EscritorPlanilla.EscribirAsync(formato, Archivo(entidad, "lista"), contenido, ct);
            if (archivo == null)
            {
                TempData["Error"] = EscritorPlanilla.SinTurno;
                return RedirectToAction(nameof(Index), Ruta(entidad, filtro));
            }
            var (modulo, _) = PlanillasUi.PermisoExportar(entidad);
            await _auditoria.RegistrarEventoAsync(modulo, "export", entidad.ToString(), Detalle("Bajó la lista", total, entidad, filtro, formato));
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
            var archivo = await EscritorPlanilla.EscribirAsync(formato, Archivo(entidad, "cambiar-datos"), contenido, ct);
            if (archivo == null)
            {
                TempData["Error"] = EscritorPlanilla.SinTurno;
                return RedirectToAction(nameof(Index), Ruta(entidad, filtro));
            }
            var (modulo, _) = PlanillasUi.PermisoExportar(entidad);
            await _auditoria.RegistrarEventoAsync(modulo, "export", entidad.ToString(),
                Detalle("Descargó la planilla «Cambiar datos»", contenido.Filas.Count, entidad, filtro, formato));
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

        /// <summary>PLA-004 (Q-36): deshace una planilla «Cambiar datos» aplicada, todo junto o nada.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deshacer(int id, CancellationToken ct = default)
        {
            var planilla = await _planillas.ObtenerAsync(PerfilPlanilla.Datos, id, User.Identity?.Name, ct);
            if (planilla == null)
                return NotFound();
            if (!PuedeCambiar(planilla.Entidad))
                return Forbid();
            var (exitoso, mensaje) = await _planillas.DeshacerDatosAsync(id, User.Identity?.Name, Permisos(planilla.Entidad), ct);
            TempData[exitoso ? "Success" : "Error"] = mensaje;
            return RedirectToAction(nameof(Lote), new { id });
        }

        // ---- PLA-003: altas por planilla ---------------------------------------------------------------------------------
        // Cada acción controla adentro el permiso del maestro (PlanillasUi.PuedeDarDeAlta; deshacer, PuedeDeshacerAltas).

        /// <summary>La planilla de altas vacía (con instrucciones y listas válidas), para completar y subir.</summary>
        [HttpGet]
        public async Task<IActionResult> DescargarAlta(EntidadMaestra entidad, FormatoPlanilla formato = FormatoPlanilla.Excel,
            CancellationToken ct = default)
        {
            if (!AltasPlanilla.Entidades.Contains(entidad) || !Enum.IsDefined(formato))
                return NotFound();
            if (!PlanillasUi.PuedeDarDeAlta(User, entidad))
                return Forbid();

            var contenido = await _planillas.ArmarPlantillaAltaAsync(entidad, ct);
            var archivo = await EscritorPlanilla.EscribirAsync(formato, Archivo(entidad, "dar-de-alta"), contenido, ct);
            if (archivo == null)
            {
                TempData["Error"] = EscritorPlanilla.SinTurno;
                return RedirectToAction(nameof(Index), new { entidad });
            }
            return File(archivo.Contenido, archivo.TipoContenido, archivo.Nombre);
        }

        /// <summary>Sube la planilla de altas y arma la vista previa. No crea nada.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(2 * PerfilPlanilla.MaximoBytesDatos)]
        [RequestFormLimits(MultipartBodyLengthLimit = 2 * PerfilPlanilla.MaximoBytesDatos)]
        public async Task<IActionResult> SubirAlta(EntidadMaestra entidad, IFormFile? archivo, CancellationToken ct = default)
        {
            if (!AltasPlanilla.Entidades.Contains(entidad))
                return NotFound();
            if (!PlanillasUi.PuedeDarDeAlta(User, entidad))
                return Forbid();
            if (archivo == null || archivo.Length == 0)
            {
                TempData["Error"] = "Elegí el archivo de la planilla.";
                return RedirectToAction(nameof(Index), new { entidad });
            }

            await using var contenido = archivo.OpenReadStream();
            var (loteId, error) = await _planillas.PrepararAltaAsync(entidad, archivo.FileName, contenido, User.Identity?.Name, ct);
            if (loteId == null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Index), new { entidad });
            }
            return RedirectToAction(nameof(LoteAlta), new { id = loteId });
        }

        /// <summary>Vista previa (o resultado) de una planilla de altas propia.</summary>
        [HttpGet]
        public async Task<IActionResult> LoteAlta(int id, CancellationToken ct = default)
        {
            var modelo = await _planillas.ObtenerAltaAsync(id, User.Identity?.Name, ct);
            if (modelo == null)
                return NotFound();
            return PlanillasUi.PuedeDarDeAlta(User, modelo.Entidad) ? View(modelo) : Forbid();
        }

        /// <summary>Las filas de una planilla de altas que no se pueden crear, con qué corregir, para volver a subirlas.</summary>
        [HttpGet]
        public async Task<IActionResult> ErroresAlta(int id, FormatoPlanilla formato = FormatoPlanilla.Excel, CancellationToken ct = default)
        {
            if (!Enum.IsDefined(formato))
                return NotFound();
            var previa = await _planillas.ObtenerAltaAsync(id, User.Identity?.Name, ct);
            if (previa == null)
                return NotFound();
            if (!PlanillasUi.PuedeDarDeAlta(User, previa.Entidad))
                return Forbid();
            var contenido = await _planillas.ArmarErroresAltaAsync(id, User.Identity?.Name, ct);
            if (contenido == null)
            {
                TempData["Error"] = "Esta planilla no tiene filas para corregir.";
                return RedirectToAction(nameof(LoteAlta), new { id });
            }
            var archivo = await EscritorPlanilla.EscribirAsync(formato, Archivo(previa.Entidad, "para-corregir"), contenido, ct);
            if (archivo == null)
            {
                TempData["Error"] = EscritorPlanilla.SinTurno;
                return RedirectToAction(nameof(LoteAlta), new { id });
            }
            return File(archivo.Contenido, archivo.TipoContenido, archivo.Nombre);
        }

        /// <summary>Crea lo de la vista previa: todo junto o nada, una sola vez.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AplicarAlta(int id, CancellationToken ct = default)
        {
            var previa = await _planillas.ObtenerAltaAsync(id, User.Identity?.Name, ct);
            if (previa == null)
                return NotFound();
            if (!PlanillasUi.PuedeDarDeAlta(User, previa.Entidad))
                return Forbid();

            var (lote, error) = await _planillas.AplicarAltaAsync(id, User.Identity?.Name, ct);
            if (lote == null)
                TempData["Error"] = error;
            else
                TempData["Success"] = $"{(lote.Creados == 1 ? "Se creó" : "Se crearon")} {CalidadDatosUi.Cantidad(previa.Entidad, lote.Creados)}.";
            return RedirectToAction(nameof(LoteAlta), new { id });
        }

        /// <summary>Descarta la vista previa de altas sin crear nada.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DescartarAlta(int id, CancellationToken ct = default)
        {
            var previa = await _planillas.ObtenerAltaAsync(id, User.Identity?.Name, ct);
            if (previa == null)
                return NotFound();
            if (!PlanillasUi.PuedeDarDeAlta(User, previa.Entidad))
                return Forbid();
            if (await _planillas.DescartarAltaAsync(id, User.Identity?.Name, ct))
                TempData["Success"] = "Se descartó la planilla: no se creó nada.";
            else
                TempData["Error"] = PrecioService.MensajePlanillaYaUsada;
            return RedirectToAction(nameof(Index), new { entidad = previa.Entidad });
        }

        /// <summary>PLA-004 (Q-14): da de baja lo que creó una planilla de altas, todo junto o nada.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeshacerAlta(int id, CancellationToken ct = default)
        {
            var planilla = await _planillas.ObtenerAltaAsync(id, User.Identity?.Name, ct);
            if (planilla == null)
                return NotFound();
            if (!PlanillasUi.PuedeDeshacerAltas(User, planilla.Entidad))
                return Forbid();
            var (exitoso, mensaje) = await _planillas.DeshacerAltaAsync(id, User.Identity?.Name, ct);
            TempData[exitoso ? "Success" : "Error"] = mensaje;
            return RedirectToAction(nameof(LoteAlta), new { id });
        }

        // ---- PLA-001: costos y precios de productos ----------------------------------------------------------------------
        // Las acciones exigen «Planillas: cambiar precios por planilla» (precios.importar) con el atributo y, adentro, lo demás:
        // bajar productos, ver el costo (precios.view) y aplicar precios (precios.apply). D5: con la dolarización activa la
        // planilla en pesos no se ofrece y el servidor la rechaza.

        /// <summary>«Cambiar precios con una planilla»: lo filtrado en el listado de productos.</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = ModuloPrecios, Accion = AccionPlanillas)]
        public async Task<IActionResult> Precios(FiltroPlanilla filtro, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCambiarPrecios(User))
                return Forbid();

            return View(new PlanillaPreciosViewModel
            {
                Ruta = filtro.Ruta(EntidadMaestra.Producto),
                Filtrado = filtro.Descripcion(EntidadMaestra.Producto),
                Registros = await _listados.ContarAsync(EntidadMaestra.Producto, filtro),
                Dolarizado = await _planillas.DolarizadoAsync(ct),
                Anteriores = await _planillas.UltimasPreciosAsync(User.Identity?.Name, PlanillasAnteriores, ct),
                VolverUrl = QueryHelpers.AddQueryString(Url.Action(nameof(Index))!, Ruta(EntidadMaestra.Producto, filtro)),
            });
        }

        /// <summary>La planilla de precios de lo filtrado (firmada fila por fila), para completar y subir.</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = ModuloPrecios, Accion = AccionPlanillas)]
        public async Task<IActionResult> DescargarPrecios(FiltroPlanilla filtro, FormatoPlanilla formato = FormatoPlanilla.Excel,
            CancellationToken ct = default)
        {
            if (!Enum.IsDefined(formato))
                return NotFound();
            if (!PlanillasUi.PuedeCambiarPrecios(User))
                return Forbid();
            var ruta = filtro.Ruta(EntidadMaestra.Producto);
            if (await _planillas.DolarizadoAsync(ct))
            {
                TempData["Error"] = PrecioService.MensajePlanillaDolarizada;
                return RedirectToAction(nameof(Precios), ruta);
            }

            var (ids, total) = await _listados.IdsAsync(EntidadMaestra.Producto, filtro, PlanillaService.MaximoFilas);
            if (total == 0 || total > PlanillaService.MaximoFilas)
            {
                TempData["Error"] = total == 0
                    ? "No hay productos en lo filtrado."
                    : $"Lo filtrado tiene {total:N0} productos y la planilla admite hasta {PlanillaService.MaximoFilas:N0}: filtrá el listado antes de descargarla.";
                return RedirectToAction(nameof(Precios), ruta);
            }

            var contenido = await _planillas.ArmarPreciosAsync(ids, ct);
            var archivo = await EscritorPlanilla.EscribirAsync(formato, "productos-cambiar-precios", contenido, ct);
            if (archivo == null)
            {
                TempData["Error"] = EscritorPlanilla.SinTurno;
                return RedirectToAction(nameof(Precios), ruta);
            }
            await _auditoria.RegistrarEventoAsync(ModuloPrecios, "export", nameof(EntidadMaestra.Producto),
                Detalle("Descargó la planilla de precios", contenido.Filas.Count, EntidadMaestra.Producto, filtro, formato));
            return File(archivo.Contenido, archivo.TipoContenido, archivo.Nombre);
        }

        /// <summary>Sube la planilla de precios y arma la vista previa. No cambia ningún precio.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloPrecios, Accion = AccionPlanillas)]
        [RequestSizeLimit(2 * PerfilPlanilla.MaximoBytesDatos)]
        [RequestFormLimits(MultipartBodyLengthLimit = 2 * PerfilPlanilla.MaximoBytesDatos)]
        public async Task<IActionResult> SubirPrecios(IFormFile? archivo, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCambiarPrecios(User))
                return Forbid();
            if (archivo == null || archivo.Length == 0)
            {
                TempData["Error"] = "Elegí el archivo de la planilla.";
                return RedirectToAction(nameof(Precios));
            }

            await using var contenido = archivo.OpenReadStream();
            var (loteId, error) = await _planillas.PrepararPreciosAsync(archivo.FileName, contenido, User.Identity?.Name, ct);
            if (loteId == null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Precios));
            }
            return RedirectToAction(nameof(LotePrecios), new { id = loteId });
        }

        /// <summary>Vista previa (o resultado) de una planilla de precios propia.</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = ModuloPrecios, Accion = AccionPlanillas)]
        public async Task<IActionResult> LotePrecios(int id, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCambiarPrecios(User))
                return Forbid();
            var modelo = await _planillas.ObtenerPreciosAsync(id, User.Identity?.Name, ct);
            return modelo == null ? NotFound() : View(modelo);
        }

        /// <summary>Aplica la planilla de precios: todo junto o nada, una sola vez.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloPrecios, Accion = AccionPlanillas)]
        public async Task<IActionResult> AplicarPrecios(int id, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCambiarPrecios(User))
                return Forbid();
            if (await _planillas.ObtenerPreciosAsync(id, User.Identity?.Name, ct) == null)
                return NotFound();

            var (resultado, error) = await _planillas.AplicarPreciosAsync(id, User.Identity?.Name, ct);
            if (resultado == null)
                TempData["Error"] = error;
            else
                TempData["Success"] = string.Join(" ", new[] { resultado.Mensaje }.Concat(resultado.Advertencias.Select(a => "Atención: " + a)));
            return RedirectToAction(nameof(LotePrecios), new { id });
        }

        /// <summary>Deshace una planilla de precios aplicada: vuelven el precio y el costo (Q-11.2).</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloPrecios, Accion = AccionPlanillas)]
        public async Task<IActionResult> DeshacerPrecios(int id, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeDeshacerPrecios(User))
                return Forbid();
            if (await _planillas.ObtenerPreciosAsync(id, User.Identity?.Name, ct) == null)
                return NotFound();

            var (exitoso, mensaje) = await _planillas.DeshacerPreciosAsync(id, User.Identity?.Name, ct);
            TempData[exitoso ? "Success" : "Error"] = mensaje;
            return RedirectToAction(nameof(LotePrecios), new { id });
        }

        /// <summary>Descarta la vista previa de precios sin cambiar nada.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloPrecios, Accion = AccionPlanillas)]
        public async Task<IActionResult> DescartarPrecios(int id, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCambiarPrecios(User))
                return Forbid();
            if (await _planillas.ObtenerPreciosAsync(id, User.Identity?.Name, ct) == null)
                return NotFound();
            if (await _planillas.DescartarPreciosAsync(id, User.Identity?.Name, ct))
                TempData["Success"] = "Se descartó la planilla: no se cambió ningún precio.";
            else
                TempData["Error"] = PrecioService.MensajePlanillaYaUsada;
            return RedirectToAction(nameof(Precios));
        }

        // ---- PLA-002: precios de una lista --------------------------------------------------------------------------------
        // Arma un lote de precios (Q-12): además de precios.importar exige «Simular cambio» de Precios; aprobar, aplicar y
        // revertir el lote siguen en Cambios de precios, con sus permisos.

        /// <summary>«Planilla de la lista»: bajar los precios de una lista y cambiarlos, agregar productos o quitarlos.</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = ModuloPrecios, Accion = AccionPlanillas)]
        public async Task<IActionResult> Lista(int id, bool incluirSinPrecio = false, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCambiarLista(User))
                return Forbid();
            var lista = await _planillas.BuscarListaAsync(id, ct);
            if (lista == null)
                return NotFound();
            TempData[PistaLista] = id;

            return View(new PlanillaListaViewModel
            {
                Lista = lista,
                IncluirSinPrecio = incluirSinPrecio,
                Registros = await _planillas.ContarListaAsync(id, incluirSinPrecio, ct),
                Dolarizado = await _planillas.DolarizadoAsync(ct),
            });
        }

        /// <summary>La planilla de la lista (firmada fila por fila), para completar y subir.</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = ModuloPrecios, Accion = AccionPlanillas)]
        public async Task<IActionResult> DescargarLista(int id, bool incluirSinPrecio = false, FormatoPlanilla formato = FormatoPlanilla.Excel,
            CancellationToken ct = default)
        {
            if (!Enum.IsDefined(formato))
                return NotFound();
            if (!PlanillasUi.PuedeCambiarLista(User))
                return Forbid();
            var lista = await _planillas.BuscarListaAsync(id, ct);
            if (lista == null)
                return NotFound();
            if (await _planillas.DolarizadoAsync(ct))
            {
                TempData["Error"] = PrecioService.MensajePlanillaDolarizada;
                return RedirectToAction(nameof(Lista), new { id, incluirSinPrecio });
            }
            var total = await _planillas.ContarListaAsync(id, incluirSinPrecio, ct);
            if (total == 0 || total > PlanillaService.MaximoFilas)
            {
                TempData["Error"] = total == 0
                    ? "La lista no tiene productos con precio. Para agregarle productos, descargala con los que no tienen precio en ella."
                    : $"La planilla tendría {total:N0} productos y admite hasta {PlanillaService.MaximoFilas:N0}.";
                return RedirectToAction(nameof(Lista), new { id, incluirSinPrecio });
            }

            var contenido = await _planillas.ArmarListaAsync(lista, incluirSinPrecio, ct);
            var archivo = await EscritorPlanilla.EscribirAsync(formato, $"lista-{lista.Id}-precios", contenido, ct);
            if (archivo == null)
            {
                TempData["Error"] = EscritorPlanilla.SinTurno;
                return RedirectToAction(nameof(Lista), new { id, incluirSinPrecio });
            }
            await _auditoria.RegistrarEventoAsync(ModuloPrecios, "export", nameof(ListaPrecio),
                $"Descargó la planilla de la lista {lista.Id}: {contenido.Filas.Count:N0} productos"
                + (incluirSinPrecio ? " (con los que no tienen precio en ella)" : string.Empty)
                + $", en {(formato == FormatoPlanilla.Excel ? "Excel" : "CSV")}.");
            return File(archivo.Contenido, archivo.TipoContenido, archivo.Nombre);
        }

        /// <summary>Sube la planilla de una lista y arma la vista previa. No cambia ningún precio.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloPrecios, Accion = AccionPlanillas)]
        [RequestSizeLimit(2 * PerfilPlanilla.MaximoBytesDatos)]
        [RequestFormLimits(MultipartBodyLengthLimit = 2 * PerfilPlanilla.MaximoBytesDatos)]
        public async Task<IActionResult> SubirLista(IFormFile? archivo, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCambiarLista(User))
                return Forbid();
            // Solo para volver a la pantalla de donde se subió si el archivo no dice de qué lista es.
            var pista = TempData.Peek(PistaLista) as int?;
            if (archivo == null || archivo.Length == 0)
            {
                TempData["Error"] = "Elegí el archivo de la planilla.";
                return VolverALaLista(pista);
            }

            await using var contenido = archivo.OpenReadStream();
            var (loteId, listaId, error) = await _planillas.PrepararListaAsync(archivo.FileName, contenido, User.Identity?.Name, ct);
            if (loteId == null)
            {
                TempData["Error"] = error;
                return VolverALaLista(listaId ?? pista);
            }
            return RedirectToAction(nameof(LoteLista), new { id = loteId });
        }

        /// <summary>Vista previa (o resultado) de una planilla de lista propia.</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = ModuloPrecios, Accion = AccionPlanillas)]
        public async Task<IActionResult> LoteLista(int id, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCambiarLista(User))
                return Forbid();
            var modelo = await _planillas.ObtenerListaAsync(id, User.Identity?.Name, ct);
            return modelo == null ? NotFound() : View(modelo);
        }

        /// <summary>Arma el lote de precios con la vista previa (una sola vez). El lote sigue su circuito de aprobación.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloPrecios, Accion = AccionPlanillas)]
        public async Task<IActionResult> ConfirmarLista(int id, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCambiarLista(User))
                return Forbid();
            if (await _planillas.ObtenerListaAsync(id, User.Identity?.Name, ct) == null)
                return NotFound();

            var (batchId, error) = await _planillas.ConfirmarListaAsync(id, User.Identity?.Name, ct);
            if (batchId == null)
                TempData["Error"] = error;
            else
                TempData["Success"] = $"Se armó el lote de precios #{batchId}. Todavía no cambió ningún precio: falta aprobarlo y aplicarlo.";
            return RedirectToAction(nameof(LoteLista), new { id });
        }

        /// <summary>Descarta la vista previa de una lista sin armar el lote.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloPrecios, Accion = AccionPlanillas)]
        public async Task<IActionResult> DescartarLista(int id, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCambiarLista(User))
                return Forbid();
            var previa = await _planillas.ObtenerListaAsync(id, User.Identity?.Name, ct);
            if (previa == null)
                return NotFound();
            if (await _planillas.DescartarListaAsync(id, User.Identity?.Name, ct))
                TempData["Success"] = "Se descartó la planilla: no se cambió ningún precio.";
            else
                TempData["Error"] = PrecioService.MensajePlanillaYaUsada;
            return VolverALaLista(previa.Lista?.Id);
        }

        // ---- Stock contado (stock inicial) ------------------------------------------------------------------------------------
        // Es el ajuste de stock de muchos productos: exige lo mismo que el ajuste de MovimientoStock, «Crear» de Movimientos de stock
        // con el atributo y «Ver» adentro (PlanillasUi.PuedeCargarStock). Deshacer es otro ajuste: el mismo permiso.

        /// <summary>«Cargar el stock contado»: los productos activos de lo filtrado en el listado de productos.</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = ModuloStock, Accion = AccionAjusteStock)]
        public async Task<IActionResult> Stock(FiltroPlanilla filtro, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCargarStock(User))
                return Forbid();
            filtro.Estado = EstadoActividadListado.Activos;
            var conPlanillas = PlanillasUi.PuedeEntrar(User, EntidadMaestra.Producto);

            return View(new PlanillaStockViewModel
            {
                Ruta = filtro.Ruta(EntidadMaestra.Producto),
                Filtrado = filtro.Descripcion(EntidadMaestra.Producto),
                Registros = await _listados.ContarAsync(EntidadMaestra.Producto, filtro),
                Anteriores = await _planillas.UltimasStockAsync(User.Identity?.Name, PlanillasAnteriores, ct),
                VolverUrl = conPlanillas
                    ? QueryHelpers.AddQueryString(Url.Action(nameof(Index))!, Ruta(EntidadMaestra.Producto, filtro))
                    : Url.Action("Index", "MovimientoStock")!,
                VolverTexto = conPlanillas ? "Volver a las planillas" : "Volver a Movimientos de stock",
            });
        }

        /// <summary>La planilla de stock de lo filtrado (solo activos, firmada fila por fila), para completar y subir.</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = ModuloStock, Accion = AccionAjusteStock)]
        public async Task<IActionResult> DescargarStock(FiltroPlanilla filtro, FormatoPlanilla formato = FormatoPlanilla.Excel,
            CancellationToken ct = default)
        {
            if (!Enum.IsDefined(formato))
                return NotFound();
            if (!PlanillasUi.PuedeCargarStock(User))
                return Forbid();
            filtro.Estado = EstadoActividadListado.Activos;
            var ruta = filtro.Ruta(EntidadMaestra.Producto);

            var (ids, total) = await _listados.IdsAsync(EntidadMaestra.Producto, filtro, PlanillaService.MaximoFilas);
            if (total == 0 || total > PlanillaService.MaximoFilas)
            {
                TempData["Error"] = total == 0
                    ? "No hay productos activos en lo filtrado."
                    : $"Lo filtrado tiene {total:N0} productos y la planilla admite hasta {PlanillaService.MaximoFilas:N0}: filtrá el listado "
                      + "(por ejemplo, por categoría) antes de descargarla.";
                return RedirectToAction(nameof(Stock), ruta);
            }

            var contenido = await _planillas.ArmarStockAsync(ids, ct);
            var archivo = await EscritorPlanilla.EscribirAsync(formato, "productos-stock-contado", contenido, ct);
            if (archivo == null)
            {
                TempData["Error"] = EscritorPlanilla.SinTurno;
                return RedirectToAction(nameof(Stock), ruta);
            }
            await _auditoria.RegistrarEventoAsync(ModuloStock, "export", nameof(EntidadMaestra.Producto),
                Detalle("Descargó la planilla de stock", contenido.Filas.Count, EntidadMaestra.Producto, filtro, formato));
            return File(archivo.Contenido, archivo.TipoContenido, archivo.Nombre);
        }

        /// <summary>Sube la planilla de stock y arma la vista previa. No cambia ningún stock.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloStock, Accion = AccionAjusteStock)]
        [RequestSizeLimit(2 * PerfilPlanilla.MaximoBytesDatos)]
        [RequestFormLimits(MultipartBodyLengthLimit = 2 * PerfilPlanilla.MaximoBytesDatos)]
        public async Task<IActionResult> SubirStock(IFormFile? archivo, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCargarStock(User))
                return Forbid();
            if (archivo == null || archivo.Length == 0)
            {
                TempData["Error"] = "Elegí el archivo de la planilla.";
                return RedirectToAction(nameof(Stock));
            }

            await using var contenido = archivo.OpenReadStream();
            var (loteId, error) = await _planillas.PrepararStockAsync(archivo.FileName, contenido, User.Identity?.Name, ct);
            if (loteId == null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Stock));
            }
            return RedirectToAction(nameof(LoteStock), new { id = loteId });
        }

        /// <summary>Vista previa (o resultado) de una planilla de stock propia.</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = ModuloStock, Accion = AccionAjusteStock)]
        public async Task<IActionResult> LoteStock(int id, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCargarStock(User))
                return Forbid();
            var modelo = await _planillas.ObtenerStockAsync(id, User.Identity?.Name, ct);
            return modelo == null ? NotFound() : View(modelo);
        }

        /// <summary>Carga el stock contado de la vista previa, fila por fila y una sola vez.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloStock, Accion = AccionAjusteStock)]
        public async Task<IActionResult> AplicarStock(int id, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCargarStock(User))
                return Forbid();
            var previa = await _planillas.ObtenerStockAsync(id, User.Identity?.Name, ct);
            if (previa == null)
                return NotFound();

            // Las filas con errores ya se veían en la vista previa: solo es un problema lo que no se pudo cargar al aplicar.
            var problemasPrevios = previa.Filas.Count(f => f.Accion is AccionImportacionItem.Error
                or AccionImportacionItem.ConflictoVersion or AccionImportacionItem.NoEncontrado);
            var (lote, error) = await _planillas.AplicarStockAsync(id, User.Identity?.Name, ct);
            if (lote == null || error != null)
                TempData["Error"] = error;
            else
            {
                var cargados = $"Se cargó el stock contado de {CalidadDatosUi.Cantidad(EntidadMaestra.Producto, lote.Modificados)}.";
                var fallaron = lote.Conflictos + lote.Errores - problemasPrevios;
                if (fallaron <= 0)
                    TempData["Success"] = cargados;
                else
                    TempData["Error"] = $"{cargados} " + (fallaron == 1 ? "1 no se pudo cargar" : $"{fallaron:N0} no se pudieron cargar")
                        + ": abajo, en «No se aplicaron», está el motivo.";
            }
            return RedirectToAction(nameof(LoteStock), new { id });
        }

        /// <summary>Deshace una planilla de stock aplicada, en los productos que no tuvieron movimientos después.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloStock, Accion = AccionAjusteStock)]
        public async Task<IActionResult> DeshacerStock(int id, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCargarStock(User))
                return Forbid();
            if (await _planillas.ObtenerStockAsync(id, User.Identity?.Name, ct) == null)
                return NotFound();

            var (exitoso, mensaje) = await _planillas.DeshacerStockAsync(id, User.Identity?.Name, ct);
            TempData[exitoso ? "Success" : "Error"] = mensaje;
            return RedirectToAction(nameof(LoteStock), new { id });
        }

        /// <summary>Descarta la vista previa de stock sin cargar nada.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloStock, Accion = AccionAjusteStock)]
        public async Task<IActionResult> DescartarStock(int id, CancellationToken ct = default)
        {
            if (!PlanillasUi.PuedeCargarStock(User))
                return Forbid();
            if (await _planillas.ObtenerStockAsync(id, User.Identity?.Name, ct) == null)
                return NotFound();
            if (await _planillas.DescartarStockAsync(id, User.Identity?.Name, ct))
                TempData["Success"] = "Se descartó la planilla: no se cargó ningún stock.";
            else
                TempData["Error"] = PrecioService.MensajePlanillaYaUsada;
            return RedirectToAction(nameof(Stock));
        }

        private const string ModuloPrecios = "precios";
        private const string AccionPlanillas = "importar";

        /// <summary>El permiso del ajuste de stock de MovimientoStockController (su «Ver» se controla adentro).</summary>
        private const string ModuloStock = "movimientos";
        private const string AccionAjusteStock = "create";

        /// <summary>TempData con la última lista abierta en «Planilla de la lista».</summary>
        private const string PistaLista = "PlanillaListaId";

        private IActionResult VolverALaLista(int? listaId) =>
            listaId is { } id ? RedirectToAction(nameof(Lista), new { id }) : RedirectToAction("Index", "ListaPrecio");

        // ---- Permisos ---------------------------------------------------------------------------------------------------

        private bool PuedeBajar(EntidadMaestra entidad) => PlanillasUi.PuedeBajar(User, entidad);

        private bool PuedeCambiar(EntidadMaestra entidad) => PlanillasUi.PuedeCambiar(User, entidad);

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
            return QueryHelpers.AddQueryString(Url.Action("Index", PlanillasUi.ControladorDelListado(entidad))!, ruta);
        }
    }
}
