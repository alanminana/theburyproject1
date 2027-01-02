using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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
    /// Planillas de un maestro («Importar / Exportar» de Clientes, Proveedores, Inventario › Productos, Categorías y Marcas, el
    /// ViewComponent <c>PlanillasMenu</c>): bajar lo filtrado en Excel o CSV e «Importar planilla», que crea lo que no existe y cambia
    /// lo que ya existe (Q-43; vista previa, confirmación y aplicación todo junto o nada, ver <see cref="PlanillaService"/>). Las
    /// ventanas para importar están en el listado: lo que se rechaza vuelve a él con la ventana abierta y el motivo junto al campo de
    /// archivo; las vistas previas son páginas propias que vuelven al listado.
    /// <para>
    /// Los permisos dependen del maestro, así que cada acción los controla adentro: bajar exige verlo y su «Exportar»; «Subir
    /// planilla» exige verlo, «Planillas» de su módulo (<c>importar</c>) y su «Crear» o su permiso de edición (modificar exige además
    /// poder bajar: la planilla de lo filtrado trae los datos de hasta 5.000 registros, es también una exportación). Cada fila se
    /// controla con lo que el usuario puede: sin «Crear», una fila nueva es un error de esa fila; sin la edición, también una fila que
    /// cambia (<see cref="PlanillasUi.PuedeSubir"/>). Deshacer exige además el «Eliminar» si la planilla creó. Las acciones que cambian
    /// datos figuran con ese motivo en <c>AccionesMutantesTodosLosControllersContractTests</c>.
    /// </para>
    /// <para>
    /// Las planillas de antes, «Cambiar datos» y de altas (PLA-003), ya no se suben; las que ya se subieron se siguen viendo,
    /// aplicando y deshaciendo, con los permisos de antes (<see cref="PlanillasUi.PuedeCambiar"/>, <see cref="PlanillasUi.PuedeDarDeAlta"/>
    /// y <see cref="PlanillasUi.PuedeDeshacerAltas"/>).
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
        /// <summary>Se apretó «Subir y revisar» sin elegir el archivo.</summary>
        public const string MensajeSinArchivo = "Elegí el archivo de la planilla.";

        private readonly ListadosPlanillaService _listados;
        private readonly PlanillaService _planillas;
        private readonly ISeguridadAuditoriaService _auditoria;

        public PlanillasController(ListadosPlanillaService listados, PlanillaService planillas, ISeguridadAuditoriaService auditoria)
        {
            _listados = listados;
            _planillas = planillas;
            _auditoria = auditoria;
        }

        /// <summary>
        /// La pantalla «Planillas de …» de antes: ahora es «Importar / Exportar» del listado. Lleva al listado con el mismo filtro (los
        /// enlaces guardados siguen andando); el listado muestra solo lo que el usuario puede usar.
        /// </summary>
        [HttpGet]
        public IActionResult Index(EntidadMaestra entidad, FiltroPlanilla filtro)
        {
            if (!PlanillasUi.SeBajan.Contains(entidad))
                return NotFound();
            if (!PlanillasUi.PuedeEntrar(User, entidad))
                return Forbid();
            QuitarFiltrosSinPermiso(entidad, filtro);
            return Redirect(PlanillasUi.RutaDelListado(Url, entidad, filtro.Ruta(entidad)));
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
            QuitarFiltrosSinPermiso(entidad, filtro);

            // N-37: el costo y el margen se ven con «Ver» de Precios (R-22), no con la edición de productos.
            var (contenido, total) = await _listados.ListadoAsync(entidad, filtro, verCosto: PlanillasUi.PuedeVerCosto(User));
            if (contenido == null)
            {
                TempData["Error"] = $"Lo filtrado tiene {total:N0} registros y se pueden exportar hasta {ListadosPlanillaService.MaximoListado:N0} "
                    + "de una vez: filtrá la lista antes de exportarla.";
                return AlListado(entidad, filtro);
            }

            var archivo = await EscritorPlanilla.EscribirAsync(formato, Archivo(entidad, "lista"), contenido, ct);
            if (archivo == null)
            {
                TempData["Error"] = EscritorPlanilla.SinTurno;
                return AlListado(entidad, filtro);
            }
            var (modulo, _) = PlanillasUi.PermisoExportar(entidad);
            await _auditoria.RegistrarEventoAsync(modulo, "export", entidad.ToString(), Detalle("Bajó la lista", total, entidad, filtro, formato));
            return File(archivo.Contenido, archivo.TipoContenido, archivo.Nombre);
        }

        /// <summary>
        /// «Exportar» de la barra de los marcados del listado de Clientes: lo mismo que «Exportar» del menú (la planilla para modificar,
        /// o la lista de consulta si solo puede exportar), pero con los clientes marcados, activos o no, sin el filtro de la pantalla.
        /// Va por POST: la lista de marcados no entra en una dirección.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ExportarMarcados(EntidadMaestra entidad, string? ids, FormatoPlanilla formato = FormatoPlanilla.Excel,
            CancellationToken ct = default)
        {
            if (entidad != EntidadMaestra.Cliente || !Enum.IsDefined(formato))
                return NotFound();
            var modificar = PlanillasUi.PuedeModificar(User, entidad);
            if (!modificar && !PuedeBajar(entidad))
                return Forbid();

            var sinFiltro = new FiltroPlanilla();
            var (marcados, error) = IdsMarcados.Leer(ids, PlanillaService.MaximoFilas);
            if (error != null)
            {
                TempData["Error"] = error;
                return AlListado(entidad, sinFiltro);
            }

            var contenido = modificar
                ? await _planillas.ArmarUnicaAsync(entidad, marcados, vacia: false, ct)
                : await _listados.ListadoClientesAsync(marcados);
            if (contenido.Filas.Count == 0)
            {
                TempData["Error"] = "Ninguno de los clientes marcados sigue en el ERP (los dieron de baja): no hay nada para exportar.";
                return AlListado(entidad, sinFiltro);
            }

            var archivo = await EscritorPlanilla.EscribirAsync(formato, Archivo(entidad, modificar ? "planilla" : "lista"), contenido, ct);
            if (archivo == null)
            {
                TempData["Error"] = EscritorPlanilla.SinTurno;
                return AlListado(entidad, sinFiltro);
            }
            var (modulo, _) = PlanillasUi.PermisoExportar(entidad);
            await _auditoria.RegistrarEventoAsync(modulo, "export", entidad.ToString(),
                Detalle(modificar ? "Descargó la planilla de los marcados" : "Bajó la lista de los marcados", contenido.Filas.Count, entidad,
                    sinFiltro, formato));
            return File(archivo.Contenido, archivo.TipoContenido, archivo.Nombre);
        }

        // ---- «Subir planilla» (Q-43): crear lo que no existe y cambiar lo que ya existe -------------------------------------
        // Cada acción controla adentro el permiso del maestro (PlanillasUi.PuedeSubir y, por fila, PermisosUnica). Las planillas
        // «Cambiar datos» de antes que ya se subieron se siguen viendo, aplicando y deshaciendo con las mismas rutas (Lote, Aplicar,
        // Descartar, Deshacer), que eligen por el tipo de la planilla.

        /// <summary>
        /// La planilla para «Subir planilla»: lo filtrado (firmado fila por fila, para cambiarlo y sumarle filas nuevas) o, con
        /// <paramref name="vacia"/>, vacía para cargar registros nuevos.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Descargar(EntidadMaestra entidad, FiltroPlanilla filtro, FormatoPlanilla formato = FormatoPlanilla.Excel,
            bool vacia = false, CancellationToken ct = default)
        {
            if (!PerfilPlanilla.Unica.Entidades.Contains(entidad) || !Enum.IsDefined(formato))
                return NotFound();
            // La vacía es para crear (no trae datos). Lo filtrado es para modificar y también una exportación (PuedeModificar exige bajar).
            if (vacia ? !PlanillasUi.PuedeDarDeAlta(User, entidad) : !PlanillasUi.PuedeModificar(User, entidad))
                return Forbid();
            QuitarFiltrosSinPermiso(entidad, filtro);

            ContenidoPlanilla contenido;
            if (vacia)
                contenido = await _planillas.ArmarUnicaAsync(entidad, null, vacia: true, ct);
            else
            {
                var (ids, total) = await _listados.IdsAsync(entidad, filtro, PlanillaService.MaximoFilas);
                if (total == 0 || total > PlanillaService.MaximoFilas)
                {
                    TempData["Error"] = total == 0
                        ? $"No hay {CalidadDatosUi.Plural(entidad).ToLowerInvariant()} en lo filtrado."
                        : $"Lo filtrado tiene {total:N0} registros y la planilla admite hasta {PlanillaService.MaximoFilas:N0}: filtrá la lista antes de exportarla.";
                    return AlListado(entidad, filtro);
                }
                contenido = await _planillas.ArmarUnicaAsync(entidad, ids, vacia: false, ct);
            }

            var archivo = await EscritorPlanilla.EscribirAsync(formato, Archivo(entidad, vacia ? "planilla-vacia" : "planilla"), contenido, ct);
            if (archivo == null)
            {
                TempData["Error"] = EscritorPlanilla.SinTurno;
                return AlListado(entidad, filtro);
            }
            if (!vacia)
            {
                var (modulo, _) = PlanillasUi.PermisoExportar(entidad);
                await _auditoria.RegistrarEventoAsync(modulo, "export", entidad.ToString(),
                    Detalle("Descargó la planilla para «Subir planilla»", contenido.Filas.Count, entidad, filtro, formato));
            }
            return File(archivo.Contenido, archivo.TipoContenido, archivo.Nombre);
        }

        /// <summary>Sube la planilla y arma la vista previa: qué se crea y qué cambia. No cambia ningún dato.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(2 * PerfilPlanilla.MaximoBytesDatos)]
        [RequestFormLimits(MultipartBodyLengthLimit = 2 * PerfilPlanilla.MaximoBytesDatos)]
        public async Task<IActionResult> Subir(EntidadMaestra entidad, IFormFile? archivo, CancellationToken ct = default)
        {
            if (!PerfilPlanilla.Unica.Entidades.Contains(entidad))
                return NotFound();
            if (!PlanillasUi.PuedeSubir(User, entidad))
                return Forbid();
            // Sin archivo (sin JavaScript, o si el navegador no lo frenó) o con la planilla rechazada: al listado, con la ventana abierta.
            if (archivo == null || archivo.Length == 0)
                return Rechazada(entidad, PlanillasUi.VentanaImportar, MensajeSinArchivo);

            await using var contenido = archivo.OpenReadStream();
            var (loteId, error) = await _planillas.PrepararUnicaAsync(entidad, archivo.FileName, contenido, User.Identity?.Name,
                PlanillasUi.PermisosUnica(User, entidad), ct);
            if (loteId == null)
                return Rechazada(entidad, PlanillasUi.VentanaImportar, error);
            return RedirectToAction(nameof(Lote), new { id = loteId });
        }

        /// <summary>Vista previa (o resultado) de una planilla propia: «Subir planilla» o una «Cambiar datos» de antes.</summary>
        [HttpGet]
        public async Task<IActionResult> Lote(int id, CancellationToken ct = default)
        {
            var lote = await _planillas.PlanillaDelMaestroAsync(id, User.Identity?.Name, ct);
            if (lote?.Entidad is not { } entidad)
                return NotFound();
            if (lote.Tipo == TipoImportacionLote.Planilla)
            {
                if (!PlanillasUi.PuedeSubir(User, entidad))
                    return Forbid();
                var unica = await _planillas.ObtenerUnicaAsync(id, User.Identity?.Name, ct);
                return unica == null ? NotFound() : View("LotePlanilla", unica);
            }
            var modelo = await _planillas.ObtenerAsync(PerfilPlanilla.Datos, id, User.Identity?.Name, ct);
            if (modelo == null)
                return NotFound();
            return PuedeCambiar(modelo.Entidad) ? View(modelo) : Forbid();
        }

        /// <summary>«Subir planilla»: las filas que no se pueden aplicar, con qué corregir, para volver a subirlas.</summary>
        [HttpGet]
        public async Task<IActionResult> Errores(int id, FormatoPlanilla formato = FormatoPlanilla.Excel, CancellationToken ct = default)
        {
            if (!Enum.IsDefined(formato))
                return NotFound();
            var lote = await _planillas.PlanillaDelMaestroAsync(id, User.Identity?.Name, ct);
            if (lote is not { Tipo: TipoImportacionLote.Planilla, Entidad: { } entidad })
                return NotFound();
            if (!PlanillasUi.PuedeSubir(User, entidad))
                return Forbid();
            var contenido = await _planillas.ErroresUnicaAsync(id, User.Identity?.Name, ct);
            if (contenido == null)
            {
                TempData["Error"] = "Esta planilla no tiene filas para corregir.";
                return RedirectToAction(nameof(Lote), new { id });
            }
            var archivo = await EscritorPlanilla.EscribirAsync(formato, Archivo(entidad, "para-corregir"), contenido, ct);
            if (archivo == null)
            {
                TempData["Error"] = EscritorPlanilla.SinTurno;
                return RedirectToAction(nameof(Lote), new { id });
            }
            return File(archivo.Contenido, archivo.TipoContenido, archivo.Nombre);
        }

        /// <summary>Aplica la vista previa, una sola vez. «Subir planilla»: todo junto o nada.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Aplicar(int id, CancellationToken ct = default)
        {
            var lote = await _planillas.PlanillaDelMaestroAsync(id, User.Identity?.Name, ct);
            if (lote?.Entidad is not { } entidad)
                return NotFound();
            if (lote.Tipo == TipoImportacionLote.Planilla)
            {
                if (!PlanillasUi.PuedeSubir(User, entidad))
                    return Forbid();
                var (aplicado, motivo) = await _planillas.AplicarUnicaAsync(id, User.Identity?.Name, PlanillasUi.PermisosUnica(User, entidad), ct);
                if (aplicado == null)
                    TempData["Error"] = motivo;
                else
                    TempData["Success"] = $"Se aplicó la planilla: {Hecho(entidad, aplicado.Creados, aplicado.Modificados)}.";
                return RedirectToAction(nameof(Lote), new { id });
            }

            var previa = await _planillas.ObtenerAsync(PerfilPlanilla.Datos, id, User.Identity?.Name, ct);
            if (previa == null)
                return NotFound();
            if (!PuedeCambiar(previa.Entidad))
                return Forbid();

            // Las filas con errores ya se veían en la vista previa: solo es un problema lo que falló al aplicar.
            var aCambiar = previa.Filas.Count(f => f.Accion == AccionImportacionItem.Modificar);
            var (resultado, error) = await _planillas.AplicarAsync(PerfilPlanilla.Datos, id, User.Identity?.Name, Permisos(previa.Entidad), ct);
            if (resultado == null)
                TempData["Error"] = error;
            else if (resultado.Modificados >= aCambiar)
                TempData["Success"] = $"{Cambiados(previa.Entidad, resultado.Modificados)}.";
            else
            {
                var fallaron = aCambiar - resultado.Modificados;
                TempData["Error"] = $"{Cambiados(previa.Entidad, resultado.Modificados)}. "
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
            var lote = await _planillas.PlanillaDelMaestroAsync(id, User.Identity?.Name, ct);
            if (lote?.Entidad is not { } entidad)
                return NotFound();
            var unica = lote.Tipo == TipoImportacionLote.Planilla;
            if (unica ? !PlanillasUi.PuedeSubir(User, entidad) : !PuedeCambiar(entidad))
                return Forbid();
            if (await _planillas.DescartarAsync(unica ? PerfilPlanilla.Unica : PerfilPlanilla.Datos, id, User.Identity?.Name, ct))
                TempData["Success"] = unica ? "Se descartó la planilla: no se creó ni se cambió nada." : "Se descartó la planilla: no se cambió ningún dato.";
            else
                TempData["Error"] = unica ? PrecioService.MensajePlanillaYaUsada : "Esta vista previa ya se aplicó o se descartó.";
            return Redirect(PlanillasUi.RutaDelListado(Url, entidad));
        }

        /// <summary>
        /// Deshace una planilla aplicada, todo junto o nada. «Subir planilla» (§1.10): vuelve lo cambiado a sus datos de antes y da de baja
        /// lo creado. «Cambiar datos» de antes (PLA-004, Q-36): vuelve los datos de antes.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deshacer(int id, CancellationToken ct = default)
        {
            var lote = await _planillas.PlanillaDelMaestroAsync(id, User.Identity?.Name, ct);
            if (lote?.Entidad is not { } entidad)
                return NotFound();
            bool exitoso;
            string mensaje;
            if (lote.Tipo == TipoImportacionLote.Planilla)
            {
                // Si creó, dar de baja; si cambió, editar (el servicio lo vuelve a controlar).
                if (!PlanillasUi.PuedeDeshacerUnica(User, entidad, lote.Creados, lote.Modificados))
                    return Forbid();
                (exitoso, mensaje) = await _planillas.DeshacerUnicaAsync(id, User.Identity?.Name, PlanillasUi.PermisosDeshacerUnica(User, entidad), ct);
            }
            else
            {
                if (!PuedeCambiar(entidad))
                    return Forbid();
                (exitoso, mensaje) = await _planillas.DeshacerDatosAsync(id, User.Identity?.Name, Permisos(entidad), ct);
            }
            TempData[exitoso ? "Success" : "Error"] = mensaje;
            return RedirectToAction(nameof(Lote), new { id });
        }

        // ---- PLA-003: altas por planilla de antes ------------------------------------------------------------------------
        // «Dar de alta con una planilla» se reemplazó por «Subir planilla» (Q-43): ya no se sube. Las que ya se subieron se siguen
        // viendo, aplicando, descartando y deshaciendo. Cada acción controla adentro el permiso del maestro (PlanillasUi.PuedeDarDeAlta;
        // deshacer, PuedeDeshacerAltas).

        /// <summary>La planilla vacía de antes: ahora es la de «Subir planilla» (los enlaces guardados siguen andando).</summary>
        [HttpGet]
        public IActionResult DescargarAlta(EntidadMaestra entidad, FormatoPlanilla formato = FormatoPlanilla.Excel)
        {
            if (!AltasPlanilla.Entidades.Contains(entidad) || !Enum.IsDefined(formato))
                return NotFound();
            return RedirectToAction(nameof(Descargar), new { entidad, formato, vacia = true });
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
            return Redirect(PlanillasUi.RutaDelListado(Url, previa.Entidad));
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

        /// <summary>
        /// La pantalla «Cambiar precios de productos» de antes: ahora es la ventana «Importar precios» del listado de productos. Lleva al
        /// listado con el mismo filtro y la ventana abierta (los enlaces guardados siguen andando).
        /// </summary>
        [HttpGet]
        [PermisoRequerido(Modulo = ModuloPrecios, Accion = AccionPlanillas)]
        public IActionResult Precios(FiltroPlanilla filtro)
        {
            if (!PlanillasUi.PuedeCambiarPrecios(User))
                return Forbid();
            TempData[PlanillasUi.ClaveVentana] = PlanillasUi.Ventana(PlanillasUi.VentanaPrecios, EntidadMaestra.Producto);
            return AlListado(EntidadMaestra.Producto, filtro);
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
            if (await _planillas.DolarizadoAsync(ct))
            {
                TempData["Error"] = PrecioService.MensajePlanillaDolarizada;
                return AlListado(EntidadMaestra.Producto, filtro);
            }

            var (ids, total) = await _listados.IdsAsync(EntidadMaestra.Producto, filtro, PlanillaService.MaximoFilas);
            if (total == 0 || total > PlanillaService.MaximoFilas)
            {
                TempData["Error"] = total == 0
                    ? "No hay productos en lo filtrado."
                    : $"Lo filtrado tiene {total:N0} productos y la planilla admite hasta {PlanillaService.MaximoFilas:N0}: filtrá la lista antes de bajarla.";
                return AlListado(EntidadMaestra.Producto, filtro);
            }

            var contenido = await _planillas.ArmarPreciosAsync(ids, ct);
            var archivo = await EscritorPlanilla.EscribirAsync(formato, "productos-cambiar-precios", contenido, ct);
            if (archivo == null)
            {
                TempData["Error"] = EscritorPlanilla.SinTurno;
                return AlListado(EntidadMaestra.Producto, filtro);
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
                return Rechazada(EntidadMaestra.Producto, PlanillasUi.VentanaPrecios, MensajeSinArchivo);

            await using var contenido = archivo.OpenReadStream();
            var (loteId, error) = await _planillas.PrepararPreciosAsync(archivo.FileName, contenido, User.Identity?.Name, ct);
            if (loteId == null)
                return Rechazada(EntidadMaestra.Producto, PlanillasUi.VentanaPrecios, error);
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
            return Redirect(PlanillasUi.RutaDelListado(Url, EntidadMaestra.Producto));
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

        /// <summary>
        /// La pantalla «Cargar el stock contado» de antes: ahora es la ventana «Importar stock contado» del listado de productos. Lleva
        /// al listado con el mismo filtro y la ventana abierta (los enlaces guardados siguen andando).
        /// </summary>
        [HttpGet]
        [PermisoRequerido(Modulo = ModuloStock, Accion = AccionAjusteStock)]
        public IActionResult Stock(FiltroPlanilla filtro)
        {
            if (!PlanillasUi.PuedeCargarStock(User))
                return Forbid();
            TempData[PlanillasUi.ClaveVentana] = PlanillasUi.Ventana(PlanillasUi.VentanaStock, EntidadMaestra.Producto);
            return AlListado(EntidadMaestra.Producto, filtro);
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
            // Vuelve al listado tal como estaba; la planilla trae solo los activos de lo filtrado.
            var ruta = filtro.Ruta(EntidadMaestra.Producto);
            filtro.Estado = EstadoActividadListado.Activos;

            var (ids, total) = await _listados.IdsAsync(EntidadMaestra.Producto, filtro, PlanillaService.MaximoFilas);
            if (total == 0 || total > PlanillaService.MaximoFilas)
            {
                TempData["Error"] = total == 0
                    ? "No hay productos activos en lo filtrado."
                    : $"Lo filtrado tiene {total:N0} productos y la planilla admite hasta {PlanillaService.MaximoFilas:N0}: filtrá la lista "
                      + "(por ejemplo, por categoría) antes de bajarla.";
                return Redirect(PlanillasUi.RutaDelListado(Url, EntidadMaestra.Producto, ruta));
            }

            var contenido = await _planillas.ArmarStockAsync(ids, ct);
            var archivo = await EscritorPlanilla.EscribirAsync(formato, "productos-stock-contado", contenido, ct);
            if (archivo == null)
            {
                TempData["Error"] = EscritorPlanilla.SinTurno;
                return Redirect(PlanillasUi.RutaDelListado(Url, EntidadMaestra.Producto, ruta));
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
                return Rechazada(EntidadMaestra.Producto, PlanillasUi.VentanaStock, MensajeSinArchivo);

            await using var contenido = archivo.OpenReadStream();
            var (loteId, error) = await _planillas.PrepararStockAsync(archivo.FileName, contenido, User.Identity?.Name, ct);
            if (loteId == null)
                return Rechazada(EntidadMaestra.Producto, PlanillasUi.VentanaStock, error);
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
            return Redirect(PlanillasUi.RutaDelListado(Url, EntidadMaestra.Producto));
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

        /// <summary>
        /// S-15: los filtros rápidos del listado de proveedores, cada uno con su permiso, como en el listado (ProveedorController.Index):
        /// «Con deuda vencida» con <c>cuentasporpagar.view</c> y «Con órdenes esperando» con <c>ordenescompra.view</c>. Sin el permiso
        /// se borra (se baja como si no viniera) y el servicio ni consulta ese dato.
        /// </summary>
        private void QuitarFiltrosSinPermiso(EntidadMaestra entidad, FiltroPlanilla filtro)
        {
            if (entidad != EntidadMaestra.Proveedor || !User.TienePermiso("cuentasporpagar", "view"))
                filtro.ConDeudaVencida = null;
            if (entidad != EntidadMaestra.Proveedor || !User.TienePermiso("ordenescompra", "view"))
                filtro.ConOrdenesEsperando = null;
        }

        private bool PuedeCambiar(EntidadMaestra entidad) => PlanillasUi.PuedeCambiar(User, entidad);

        /// <summary>La planilla «Cambiar datos» no tiene importes; el permiso de precios va por si una columna futura lo pide.</summary>
        private PermisosCorreccion Permisos(EntidadMaestra entidad) =>
            new(PuedeCambiar(entidad), entidad == EntidadMaestra.Producto && User.TienePermiso("precios", "apply"));

        // ---- Auxiliares -------------------------------------------------------------------------------------------------

        private static string Cambiados(EntidadMaestra entidad, int cantidad) =>
            (cantidad == 1 ? "Se cambió " : "Se cambiaron ") + CalidadDatosUi.Cantidad(entidad, cantidad);

        /// <summary>Lo que hizo una planilla única aplicada: «se crearon 2 clientes y se cambió 1 cliente».</summary>
        private static string Hecho(EntidadMaestra entidad, int creados, int modificados)
        {
            var partes = new List<string>();
            if (creados > 0)
                partes.Add((creados == 1 ? "se creó " : "se crearon ") + CalidadDatosUi.Cantidad(entidad, creados));
            if (modificados > 0)
                partes.Add((modificados == 1 ? "se cambió " : "se cambiaron ") + CalidadDatosUi.Cantidad(entidad, modificados));
            return partes.Count == 0 ? "no se creó ni se cambió nada" : string.Join(" y ", partes);
        }

        /// <summary>Al listado del maestro, con el filtro que tenía (lo que se bajaba no se pudo bajar: el motivo va en TempData).</summary>
        private RedirectResult AlListado(EntidadMaestra entidad, FiltroPlanilla filtro) =>
            Redirect(PlanillasUi.RutaDelListado(Url, entidad, filtro.Ruta(entidad)));

        /// <summary>
        /// La planilla subida se rechazó: al listado del maestro, con la ventana de donde se subió abierta y el motivo junto a su campo de
        /// archivo (el POST no trae el filtro del listado, así que vuelve sin filtro).
        /// </summary>
        private RedirectResult Rechazada(EntidadMaestra entidad, string ventana, string? motivo)
        {
            TempData[PlanillasUi.ClaveVentana] = PlanillasUi.Ventana(ventana, entidad);
            TempData[PlanillasUi.ErrorArchivo] = motivo;
            return Redirect(PlanillasUi.RutaDelListado(Url, entidad));
        }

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
    }
}
