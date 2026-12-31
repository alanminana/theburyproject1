using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// Configuración del sistema documental: tipos, plantillas (versionadas), reglas y paquetes.
    /// Toda la lógica y validación vive en <see cref="IDocumentoConfiguracionService"/>; acá solo se
    /// resuelven permisos (uno por área) y la navegación.
    /// </summary>
    [Authorize]
    public class DocumentosConfigController : Controller
    {
        private readonly IDocumentoConfiguracionService _config;
        private readonly IDocumentoPdfService _pdf;
        private readonly ISeguridadAuditoriaService _auditoria;
        private readonly IDescuentoVisibilidadService _descuentoVisibilidad;
        private readonly ILogger<DocumentosConfigController> _logger;

        /// <summary>SEG-004: la vista previa en vivo se pide cada vez que se escribe; se audita una vez por usuario, plantilla y operación en esta ventana.</summary>
        internal static readonly TimeSpan VentanaAuditoriaVistaPrevia = TimeSpan.FromMinutes(10);
        internal const string AccionAuditoriaVistaPrevia = "VistaPreviaConDatosReales";
        internal const string AccionAuditoriaVistaPreviaPdf = "VistaPreviaPdfConDatosReales";

        public DocumentosConfigController(IDocumentoConfiguracionService config, IDocumentoPdfService pdf, ISeguridadAuditoriaService auditoria,
            IDescuentoVisibilidadService descuentoVisibilidad, ILogger<DocumentosConfigController> logger)
        {
            _config = config;
            _pdf = pdf;
            _auditoria = auditoria;
            _descuentoVisibilidad = descuentoVisibilidad;
            _logger = logger;
        }

        /// <summary>Entrada a la configuración: lleva a la primera área que el usuario puede administrar.</summary>
        [HttpGet]
        public IActionResult Index()
        {
            if (User.TienePermiso("documentos", "managetemplates")) return RedirectToAction(nameof(Plantillas));
            if (User.TienePermiso("documentos", "managerules")) return RedirectToAction(nameof(Reglas));
            if (User.TienePermiso("documentos", "managetypes")) return RedirectToAction(nameof(Tipos));
            return Forbid();
        }

        // ------------------------------------------------------------------ Plantillas

        [HttpGet]
        [PermisoRequerido(Modulo = "documentos", Accion = "managetemplates")]
        public async Task<IActionResult> Plantillas(int? tipoId)
        {
            ViewBag.Tipos = await _config.ListarTiposAsync();
            ViewBag.TipoId = tipoId;
            ViewBag.Reglas = await _config.ListarReglasAsync();
            ViewBag.Paquetes = await _config.ListarPaquetesAsync();
            return View(await _config.ListarPlantillasAsync(tipoId));
        }

        [HttpGet]
        [PermisoRequerido(Modulo = "documentos", Accion = "managetemplates")]
        public async Task<IActionResult> PlantillaEdit(int? id, int? tipoId)
        {
            var input = new PlantillaDocumentoInput { TipoDocumentoId = tipoId ?? 0 };
            if (id is int plantillaId)
            {
                var plantilla = await _config.ObtenerPlantillaAsync(plantillaId);
                if (plantilla == null)
                    return NotFound();

                var version = plantilla.Versiones.FirstOrDefault(v => v.Numero == plantilla.VersionActual);
                input = new PlantillaDocumentoInput
                {
                    Id = plantilla.Id,
                    TipoDocumentoId = plantilla.TipoDocumentoId,
                    Codigo = plantilla.Codigo,
                    Nombre = plantilla.Nombre,
                    Descripcion = plantilla.Descripcion,
                    Activa = plantilla.Activa,
                    VigenteDesde = plantilla.VigenteDesde,
                    VigenteHasta = plantilla.VigenteHasta,
                    RequiereFirma = plantilla.RequiereFirma,
                    FirmantesRequeridos = plantilla.FirmantesRequeridos,
                    Copias = plantilla.Copias,
                    Contenido = version?.Contenido ?? string.Empty,
                    VariablesRequeridas = version?.VariablesRequeridas
                };
            }

            await CargarListasPlantillaAsync(input.Id);
            return View(input);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "documentos", Accion = "managetemplates")]
        public async Task<IActionResult> PlantillaEdit(PlantillaDocumentoInput input)
        {
            try
            {
                var plantilla = await _config.GuardarPlantillaAsync(input);
                TempData["Success"] = $"Se guardó «{plantilla.Nombre}».";
                return RedirectToAction(nameof(PlantillaEdit), new { id = plantilla.Id });
            }
            catch (DocumentoException ex)
            {
                Rechazar(ex);
            }

            await CargarListasPlantillaAsync(input.Id);
            return View(input);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "documentos", Accion = "managetemplates")]
        public Task<IActionResult> PlantillaActivar(int id, bool activa)
            => EjecutarAsync(() => _config.SetPlantillaActivaAsync(id, activa),
                activa ? "La plantilla quedó activa." : "La plantilla quedó inactiva.", nameof(Plantillas));

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "documentos", Accion = "managetemplates")]
        public async Task<IActionResult> PlantillaRestaurar(int id, int version)
        {
            try
            {
                var plantilla = await _config.RestaurarVersionAsync(id, version);
                TempData["Success"] = $"Volvió el texto de la versión {version}. Quedó guardado como versión {plantilla.VersionActual}.";
            }
            catch (DocumentoException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(PlantillaEdit), new { id });
        }

        /// <summary>Vista previa (AJAX): renderiza el contenido con datos de ejemplo o de una operación real. No guarda nada.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "documentos", Accion = "managetemplates")]
        public async Task<IActionResult> PlantillaPreview(
            string? contenido, string? variablesRequeridas, string? evento,
            int? ventaId, int? pagoCuotaId, int? cotizacionId, int? plantillaId)
        {
            if (await FaltaPermisoDeOperacionAsync(ventaId, pagoCuotaId, cotizacionId) is string sinPermiso)
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = sinPermiso });

            try
            {
                var preview = await _config.PrevisualizarAsync(
                    contenido ?? string.Empty, variablesRequeridas,
                    string.IsNullOrWhiteSpace(evento) ? EventosDocumentales.ContratoCreditoSolicitado : evento,
                    ventaId, pagoCuotaId, cotizacionId);
                if (preview.UsaDatosReales)
                    await AuditarDatosRealesAsync(AccionAuditoriaVistaPrevia, plantillaId, evento, ventaId, pagoCuotaId, cotizacionId, agrupar: true);

                return Json(new
                {
                    success = true,
                    texto = preview.Texto,
                    errores = preview.ErroresPlantilla,
                    vacias = preview.VariablesVacias,
                    noResueltas = preview.VariablesNoResueltas,
                    requeridasFaltantes = preview.RequeridasFaltantes,
                    datosReales = preview.UsaDatosReales,
                    documentoDePrueba = preview.EsDocumentoDePrueba,
                    generable = preview.EsGenerable
                });
            }
            catch (DocumentoException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // SEG-004: con una operación real, la vista previa muestra sus datos (cliente, importes, cuotas): exige además el permiso de la
        // pantalla de detalle de esa operación (venta → ventas.view; pago de cuota → creditos.view, se ve en el detalle del crédito;
        // presupuesto → cotizaciones.view). Sin operación, datos de ejemplo como siempre. Una operación con descuentos comerciales exige
        // además ventas.discount, con el mismo criterio que su contrato o sus documentos (IDescuentoVisibilidadService).
        private async Task<string?> FaltaPermisoDeOperacionAsync(int? ventaId, int? pagoCuotaId, int? cotizacionId)
        {
            var faltan = new List<string>();
            if (ventaId != null && !User.TienePermiso("ventas", "view")) faltan.Add("ver ventas");
            if (pagoCuotaId != null && !User.TienePermiso("creditos", "view")) faltan.Add("ver créditos");
            if (cotizacionId != null && !User.TienePermiso("cotizaciones", "view")) faltan.Add("ver cotizaciones");
            if (faltan.Count == 0)
            {
                var conDescuentos = (ventaId is int venta && await _descuentoVisibilidad.DebeDenegarVentaAsync(venta))
                    || (pagoCuotaId is int pago && await _descuentoVisibilidad.DebeDenegarPagoCuotaAsync(pago))
                    || (cotizacionId is int cotizacion && await _descuentoVisibilidad.DebeDenegarCotizacionAsync(cotizacion));
                if (!conDescuentos) return null;
                _logger.LogWarning("Vista previa de plantilla con datos reales rechazada por descuentos comerciales para {Usuario}",
                    User.Identity?.Name);
                return "Esa operación tiene descuentos comerciales: para ver la vista previa con sus datos hace falta el permiso de " +
                       "descuentos de ventas. Podés usar los datos de ejemplo.";
            }
            _logger.LogWarning("Vista previa de plantilla con datos reales rechazada por permisos ({Faltan}) para {Usuario}",
                string.Join(", ", faltan), User.Identity?.Name);
            return $"Para ver la vista previa con los datos de esa operación hace falta el permiso de {string.Join(" y ", faltan)}. " +
                   "Podés usar los datos de ejemplo.";
        }

        // SEG-004: quién (el usuario del evento), qué plantilla y qué operación; solo si la vista previa mostró datos reales (una operación
        // inexistente o que no se pudo leer cae en los datos de ejemplo y no se audita). La vista previa en vivo se agrupa por usuario, plantilla y
        // operación (la clave de agrupación no incluye al usuario, por eso va en la entidad); el PDF se pide con un clic y se audita siempre.
        private async Task AuditarDatosRealesAsync(string accion, int? plantillaId, string? evento, int? ventaId, int? pagoCuotaId, int? cotizacionId,
            bool agrupar)
        {
            var recursos = new List<string>();
            if (ventaId is int venta) recursos.Add($"Venta:{venta}");
            if (pagoCuotaId is int pago) recursos.Add($"PagoCuota:{pago}");
            if (cotizacionId is int cotizacion) recursos.Add($"Cotizacion:{cotizacion}");
            if (recursos.Count == 0) return;

            var plantilla = plantillaId is int id && id > 0 ? id.ToString(System.Globalization.CultureInfo.InvariantCulture) : "nueva (sin guardar)";
            var recurso = string.Join(", ", recursos);
            var entidad = Recortar($"{recurso} | Plantilla:{plantilla} | Usuario:{User.FindFirstValue(ClaimTypes.NameIdentifier)}", 200);
            var detalle = Recortar($"Plantilla={plantilla}; Evento={evento}; Operacion={recurso}; Actor={User.Identity?.Name}", 1000);
            if (agrupar)
                await _auditoria.RegistrarEventoAgrupadoAsync("documentos", accion, entidad, detalle, VentanaAuditoriaVistaPrevia);
            else
                await _auditoria.RegistrarEventoAsync("documentos", accion, entidad, detalle);
        }

        private static string Recortar(string texto, int maximo) => texto.Length <= maximo ? texto : texto[..maximo];

        // Lo que la pantalla muestra además de lo que se edita: con lo guardado, aunque lo escrito se haya rechazado.
        private async Task CargarListasPlantillaAsync(int plantillaId)
        {
            ViewBag.Tipos = await _config.ListarTiposAsync();
            ViewBag.Eventos = EventosDocumentales.Todos;
            // SEG-004: el selector «Con los datos de» solo ofrece las operaciones que el usuario puede ver (su nombre ya trae cliente e importe).
            var operaciones = await _config.ListarOperacionesRecientesAsync();
            ViewBag.Operaciones = new OperacionesParaVistaPrevia
            {
                Ventas = User.TienePermiso("ventas", "view") ? operaciones.Ventas : Array.Empty<OperacionVistaPrevia>(),
                Cobros = User.TienePermiso("creditos", "view") ? operaciones.Cobros : Array.Empty<OperacionVistaPrevia>()
            };
            ViewBag.Guardada = plantillaId == 0 ? null : await _config.ObtenerPlantillaAsync(plantillaId);

            var paquetes = await _config.ListarPaquetesAsync();
            var reglas = plantillaId == 0
                ? new List<ReglaDocumento>()
                : DocumentosConfigUi.ReglasDePlantilla(plantillaId, await _config.ListarReglasAsync(), paquetes).ToList();
            ViewBag.Reglas = reglas;
            ViewBag.EventoVistaPrevia = EventoDe(reglas, plantillaId, paquetes.Select(p => p.Id));
        }

        /// <summary>
        /// Vista previa en PDF (con el mismo formato de impresión que el documento real): renderiza el contenido del editor con una
        /// operación real o datos de ejemplo y lo abre en una pestaña. No guarda nada ni consume numeración.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "documentos", Accion = "managetemplates")]
        public async Task<IActionResult> PlantillaPreviewPdf(
            string? contenido, string? variablesRequeridas, string? evento, string? firmantes,
            int? ventaId, int? pagoCuotaId, int? cotizacionId, int? plantillaId)
        {
            if (await FaltaPermisoDeOperacionAsync(ventaId, pagoCuotaId, cotizacionId) is string sinPermiso)
                return StatusCode(StatusCodes.Status403Forbidden, sinPermiso);

            try
            {
                var preview = await _config.PrevisualizarAsync(
                    contenido ?? string.Empty, variablesRequeridas,
                    string.IsNullOrWhiteSpace(evento) ? EventosDocumentales.ContratoCreditoSolicitado : evento,
                    ventaId, pagoCuotaId, cotizacionId);
                if (preview.UsaDatosReales)
                    await AuditarDatosRealesAsync(AccionAuditoriaVistaPreviaPdf, plantillaId, evento, ventaId, pagoCuotaId, cotizacionId, agrupar: false);

                var documento = new DocumentoGenerado
                {
                    Numero = "VISTA-PREVIA",
                    ContenidoRenderizado = preview.Texto,
                    Estado = EstadoDocumentoGenerado.Generado,
                    FechaGeneracionUtc = DateTime.UtcNow,
                    FirmantesRequeridos = firmantes,
                    TipoDocumento = new TipoDocumento { Nombre = "Vista previa" }
                };
                var archivo = _pdf.GenerarPdf(new[] { documento });
                Response.Headers.ContentDisposition = "inline; filename=\"vista-previa.pdf\"";
                return File(archivo.Contenido, archivo.TipoContenido);
            }
            catch (DocumentoException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // ------------------------------------------------------------------ Vista previa del resultado final (PDF)

        /// <summary>PDF de una plantilla guardada (versión vigente) con datos de ejemplo. No guarda ni consume numeración.</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = "documentos", Accion = "managetemplates")]
        public async Task<IActionResult> PlantillaVistaPreviaPdf(int id)
        {
            var plantilla = await _config.ObtenerPlantillaAsync(id);
            if (plantilla == null) return NotFound();

            var reglas = await _config.ListarReglasAsync();
            var paquetes = await _config.ListarPaquetesAsync();
            var evento = EventoDe(reglas, plantilla.Id, paquetes.Where(p => p.Items.Any(i => i.PlantillaDocumentoId == plantilla.Id)).Select(p => p.Id));
            return await PdfDePlantillasAsync(new[] { plantilla }, evento, $"vista-previa-{plantilla.Codigo}.pdf");
        }

        /// <summary>PDF del paquete completo: todas sus plantillas en orden, impresas juntas como en la emisión real.</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = "documentos", Accion = "managetemplates")]
        public async Task<IActionResult> PaqueteVistaPreviaPdf(int id)
        {
            var paquete = await _config.ObtenerPaqueteAsync(id);
            if (paquete == null) return NotFound();

            var plantillas = new List<PlantillaDocumento>();
            foreach (var item in paquete.Items.OrderBy(i => i.Orden))
            {
                var p = await _config.ObtenerPlantillaAsync(item.PlantillaDocumentoId);
                if (p != null) plantillas.Add(p);
            }

            if (plantillas.Count == 0)
                return BadRequest("El paquete no tiene documentos.");

            var reglas = await _config.ListarReglasAsync();
            var evento = EventoDe(reglas, null, new[] { paquete.Id });
            return await PdfDePlantillasAsync(plantillas, evento, $"vista-previa-{paquete.Codigo}.pdf");
        }

        /// <summary>PDF de lo que genera una regla (su plantilla o su paquete) con datos de ejemplo del evento de la regla.</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = "documentos", Accion = "managerules")]
        public async Task<IActionResult> ReglaVistaPreviaPdf(int id)
        {
            var regla = await _config.ObtenerReglaAsync(id);
            if (regla == null) return NotFound();

            var plantillas = new List<PlantillaDocumento>();
            if (regla.PaqueteDocumentalId is int paqueteId)
            {
                var paquete = await _config.ObtenerPaqueteAsync(paqueteId);
                foreach (var item in paquete?.Items.OrderBy(i => i.Orden) ?? Enumerable.Empty<PaqueteDocumentalItem>())
                {
                    var p = await _config.ObtenerPlantillaAsync(item.PlantillaDocumentoId);
                    if (p != null) plantillas.Add(p);
                }
            }
            else if (regla.PlantillaDocumentoId is int plantillaId)
            {
                var p = await _config.ObtenerPlantillaAsync(plantillaId);
                if (p != null) plantillas.Add(p);
            }

            if (plantillas.Count == 0)
                return BadRequest("La regla no genera ningún documento.");

            return await PdfDePlantillasAsync(plantillas, regla.EventoCodigo, $"vista-previa-regla-{regla.Id}.pdf");
        }

        private static string EventoDe(IEnumerable<ReglaDocumento> reglas, int? plantillaId, IEnumerable<int> paqueteIds)
        {
            var ids = paqueteIds.ToHashSet();
            var regla = reglas.OrderBy(r => r.Activa ? 0 : 1).ThenByDescending(r => r.Prioridad).FirstOrDefault(r =>
                (plantillaId != null && r.PlantillaDocumentoId == plantillaId)
                || (r.PaqueteDocumentalId != null && ids.Contains(r.PaqueteDocumentalId.Value)));
            return regla?.EventoCodigo ?? EventosDocumentales.ContratoCreditoSolicitado;
        }

        private async Task<IActionResult> PdfDePlantillasAsync(IReadOnlyList<PlantillaDocumento> plantillas, string evento, string nombreArchivo)
        {
            try
            {
                var documentos = new List<DocumentoGenerado>();
                foreach (var plantilla in plantillas)
                {
                    var version = plantilla.Versiones.FirstOrDefault(v => v.Numero == plantilla.VersionActual);
                    var preview = await _config.PrevisualizarAsync(version?.Contenido ?? string.Empty, version?.VariablesRequeridas, evento);
                    documentos.Add(new DocumentoGenerado
                    {
                        Numero = "VISTA-PREVIA",
                        ContenidoRenderizado = preview.Texto,
                        Estado = EstadoDocumentoGenerado.Generado,
                        FechaGeneracionUtc = DateTime.UtcNow,
                        FirmantesRequeridos = plantilla.RequiereFirma ? plantilla.FirmantesRequeridos : null,
                        PlantillaDocumento = plantilla,
                        TipoDocumento = plantilla.TipoDocumento ?? new TipoDocumento { Nombre = plantilla.Nombre }
                    });
                }

                var archivo = _pdf.GenerarPdf(documentos);
                Response.Headers.ContentDisposition = $"inline; filename=\"{nombreArchivo}\"";
                return File(archivo.Contenido, archivo.TipoContenido);
            }
            catch (DocumentoException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // ------------------------------------------------------------------ Reglas

        [HttpGet]
        [PermisoRequerido(Modulo = "documentos", Accion = "managerules")]
        public async Task<IActionResult> Reglas()
        {
            ViewBag.Eventos = EventosDocumentales.Todos;
            return View(await _config.ListarReglasAsync());
        }

        [HttpGet]
        [PermisoRequerido(Modulo = "documentos", Accion = "managerules")]
        public async Task<IActionResult> ReglaEdit(int? id, string? evento)
        {
            var input = new ReglaDocumentoInput
            {
                EventoCodigo = EventosDocumentales.Existe(evento) ? evento! : EventosDocumentales.ContratoCreditoSolicitado
            };

            if (id is int reglaId)
            {
                var regla = await _config.ObtenerReglaAsync(reglaId);
                if (regla == null)
                    return NotFound();

                input = new ReglaDocumentoInput
                {
                    Id = regla.Id,
                    Nombre = regla.Nombre,
                    EventoCodigo = regla.EventoCodigo,
                    CondicionJson = regla.CondicionJson,
                    PlantillaDocumentoId = regla.PlantillaDocumentoId,
                    PaqueteDocumentalId = regla.PaqueteDocumentalId,
                    Prioridad = regla.Prioridad,
                    Activa = regla.Activa,
                    Obligatoria = regla.Obligatoria,
                    GrupoExclusion = regla.GrupoExclusion,
                    ExigeFirmaParaContinuar = regla.ExigeFirmaParaContinuar
                };
            }

            await CargarListasReglaAsync(input.Id);
            return View(input);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "documentos", Accion = "managerules")]
        public async Task<IActionResult> ReglaEdit(ReglaDocumentoInput input)
        {
            try
            {
                var regla = await _config.GuardarReglaAsync(input);
                TempData["Success"] = $"Se guardó la regla «{regla.Nombre}».";
                return RedirectToAction(nameof(Reglas));
            }
            catch (DocumentoException ex)
            {
                Rechazar(ex);
            }

            await CargarListasReglaAsync(input.Id);
            return View(input);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "documentos", Accion = "managerules")]
        public Task<IActionResult> ReglaActivar(int id, bool activa)
            => EjecutarAsync(() => _config.SetReglaActivaAsync(id, activa),
                activa ? "La regla quedó activa." : "La regla quedó inactiva.", nameof(Reglas));

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "documentos", Accion = "managerules")]
        public Task<IActionResult> ReglaEliminar(int id)
            => EjecutarAsync(() => _config.EliminarReglaAsync(id), "Se eliminó la regla.", nameof(Reglas));

        private async Task CargarListasReglaAsync(int reglaId)
        {
            ViewBag.Eventos = EventosDocumentales.Todos;
            ViewBag.Plantillas = await _config.ListarPlantillasAsync();
            ViewBag.Paquetes = await _config.ListarPaquetesAsync();

            var reglas = await _config.ListarReglasAsync();
            var guardada = reglas.FirstOrDefault(r => r.Id == reglaId);
            ViewBag.AlDesactivar = guardada is { Activa: true } ? DocumentosConfigUi.AlQuitarRegla(guardada, reglas) : null;
        }

        // ------------------------------------------------------------------ Paquetes

        [HttpGet]
        [PermisoRequerido(Modulo = "documentos", Accion = "managerules")]
        public async Task<IActionResult> Paquetes()
            => View(await _config.ListarPaquetesAsync());

        [HttpGet]
        [PermisoRequerido(Modulo = "documentos", Accion = "managerules")]
        public async Task<IActionResult> PaqueteEdit(int? id)
        {
            var input = new PaqueteDocumentalInput();
            if (id is int paqueteId)
            {
                var paquete = await _config.ObtenerPaqueteAsync(paqueteId);
                if (paquete == null)
                    return NotFound();

                input = new PaqueteDocumentalInput
                {
                    Id = paquete.Id,
                    Codigo = paquete.Codigo,
                    Nombre = paquete.Nombre,
                    Descripcion = paquete.Descripcion,
                    Activo = paquete.Activo,
                    PlantillaIds = paquete.Items.OrderBy(i => i.Orden).Select(i => i.PlantillaDocumentoId).ToList()
                };
            }

            await CargarListasPaqueteAsync(input.Id);
            return View(input);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "documentos", Accion = "managerules")]
        public async Task<IActionResult> PaqueteEdit(PaqueteDocumentalInput input)
        {
            try
            {
                var paquete = await _config.GuardarPaqueteAsync(input);
                TempData["Success"] = $"Se guardó el paquete «{paquete.Nombre}».";
                return RedirectToAction(nameof(Paquetes));
            }
            catch (DocumentoException ex)
            {
                Rechazar(ex);
            }

            // Un renglón vacío no es un error de conversión: el único mensaje del campo es el del servicio.
            if (ModelState[nameof(input.PlantillaIds)] is { } documentos && documentos.Errors.Count > 1)
                documentos.Errors.RemoveAt(0);
            await CargarListasPaqueteAsync(input.Id);
            return View(input);
        }

        private async Task CargarListasPaqueteAsync(int paqueteId)
        {
            ViewBag.Plantillas = await _config.ListarPlantillasAsync();
            var guardado = paqueteId == 0 ? null : await _config.ObtenerPaqueteAsync(paqueteId);
            ViewBag.AlDesactivar = guardado is { Activo: true }
                ? DocumentosConfigUi.AlDesactivar(guardado.Nombre, (await _config.ListarReglasAsync()).Where(r => r.PaqueteDocumentalId == paqueteId))
                : null;
        }

        // ------------------------------------------------------------------ Tipos

        [HttpGet]
        [PermisoRequerido(Modulo = "documentos", Accion = "managetypes")]
        public async Task<IActionResult> Tipos()
            => View(await _config.ListarTiposAsync());

        [HttpGet]
        [PermisoRequerido(Modulo = "documentos", Accion = "managetypes")]
        public async Task<IActionResult> TipoEdit(int? id)
        {
            var input = new TipoDocumentoInput();
            if (id is int tipoId)
            {
                var tipo = (await _config.ListarTiposAsync()).FirstOrDefault(t => t.Id == tipoId);
                if (tipo == null)
                    return NotFound();

                input = new TipoDocumentoInput
                {
                    Id = tipo.Id,
                    Codigo = tipo.Codigo,
                    Nombre = tipo.Nombre,
                    Descripcion = tipo.Descripcion,
                    Categoria = tipo.Categoria,
                    Activo = tipo.Activo,
                    PermiteMultiples = tipo.PermiteMultiples,
                    RequiereFirma = tipo.RequiereFirma,
                    Prefijo = tipo.Prefijo
                };
            }

            await CargarConsecuenciaTipoAsync(input.Id);
            return View(input);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "documentos", Accion = "managetypes")]
        public async Task<IActionResult> TipoEdit(TipoDocumentoInput input)
        {
            try
            {
                var tipo = await _config.GuardarTipoAsync(input);
                TempData["Success"] = $"Se guardó el tipo «{tipo.Nombre}».";
                return RedirectToAction(nameof(Tipos));
            }
            catch (DocumentoException ex)
            {
                Rechazar(ex);
            }

            await CargarConsecuenciaTipoAsync(input.Id);
            return View(input);
        }

        // Un tipo inactivo frena todas sus plantillas: la consecuencia es la de las reglas que las usan.
        private async Task CargarConsecuenciaTipoAsync(int tipoId)
        {
            var guardado = tipoId == 0 ? null : (await _config.ListarTiposAsync()).FirstOrDefault(t => t.Id == tipoId);
            if (guardado is not { Activo: true })
                return;

            var reglas = await _config.ListarReglasAsync();
            var paquetes = await _config.ListarPaquetesAsync();
            ViewBag.AlDesactivar = DocumentosConfigUi.AlDesactivar(guardado.Nombre, (await _config.ListarPlantillasAsync(tipoId))
                .SelectMany(p => DocumentosConfigUi.ReglasDePlantilla(p.Id, reglas, paquetes)).DistinctBy(r => r.Id));
        }

        // ------------------------------------------------------------------ Empresa

        // returnUrl (B-9): se llega desde un rechazo del contrato con «Configurar los datos de la empresa»; «Volver» y el guardado
        // regresan ahí (solo una dirección local).
        [HttpGet]
        [PermisoRequerido(Modulo = "documentos", Accion = "managetemplates")]
        public async Task<IActionResult> Empresa(string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);
            var e = await _config.ObtenerEmpresaAsync();
            return View(e == null ? new EmpresaInput() : new EmpresaInput
            {
                Nombre = e.Nombre, Cuit = e.Cuit, Dni = e.Dni, TipoDocumento = e.TipoDocumento, Domicilio = e.Domicilio, Ciudad = e.Ciudad,
                Jurisdiccion = e.Jurisdiccion, InteresMoraDiarioPorcentaje = e.InteresMoraDiarioPorcentaje,
                NombreComercial = e.NombreComercial, DomicilioCompleto = e.DomicilioCompleto,
                CondicionFiscalClientePorDefecto = e.CondicionFiscalClientePorDefecto,
                PagareVencimientoModo = e.PagareVencimientoModo, PagareVencimientoDias = e.PagareVencimientoDias
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "documentos", Accion = "managetemplates")]
        public async Task<IActionResult> Empresa(EmpresaInput input, string? returnUrl = null)
        {
            var vuelta = Url.GetSafeReturnUrl(returnUrl);
            ViewData["ReturnUrl"] = vuelta;
            try
            {
                await _config.GuardarEmpresaAsync(input);
                TempData["Success"] = "Se guardaron los datos de la empresa.";
                return vuelta is not null ? LocalRedirect(vuelta) : RedirectToAction(nameof(Empresa));
            }
            catch (DocumentoException ex)
            {
                Rechazar(ex);
            }

            // El interés por mora no es un dato de la empresa: viene de los punitorios vigentes.
            ModelState.Remove(nameof(EmpresaInput.InteresMoraDiarioPorcentaje));
            return View(input);
        }

        // ------------------------------------------------------------------ Variables

        [HttpGet]
        [PermisoRequerido(Modulo = "documentos", Accion = "managetemplates")]
        public IActionResult Variables()
        {
            ViewBag.Eventos = EventosDocumentales.Todos;
            return View();
        }

        // El rechazo del servicio, junto al campo al que se refiere; lo que no es de un campo va arriba del formulario.
        private void Rechazar(DocumentoException ex)
        {
            var (campo, texto) = DocumentosConfigUi.Rechazo(ex.Message);
            ModelState.AddModelError(campo, texto);
        }

        private async Task<IActionResult> EjecutarAsync(Func<Task> accion, string mensajeOk, string redirect)
        {
            try
            {
                await accion();
                TempData["Success"] = mensajeOk;
            }
            catch (DocumentoException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(redirect);
        }
    }
}
