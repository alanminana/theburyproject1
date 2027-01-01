using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Controllers
{
    [Authorize]
    [PermisoRequerido(Modulo = "ventas", Accion = "view")]
    public class ContratoVentaCreditoController : Controller
    {
        private const string ErrorInesperadoAlGenerar =
            "No se pudo generar el contrato. Intentá nuevamente; si el problema continúa, avisá a soporte.";

        private readonly IContratoVentaCreditoService _contratoService;
        private readonly ICurrentUserService _currentUser;
        private readonly ILogger<ContratoVentaCreditoController> _logger;
        private readonly IDescuentoVisibilidadService _descuentoVisibilidad;
        private readonly IDocumentosEmitidosTracker? _tracker;

        public ContratoVentaCreditoController(
            IContratoVentaCreditoService contratoService,
            ICurrentUserService currentUser,
            ILogger<ContratoVentaCreditoController> logger,
            IDescuentoVisibilidadService descuentoVisibilidad,
            IDocumentosEmitidosTracker? tracker = null)
        {
            _descuentoVisibilidad = descuentoVisibilidad;
            _tracker = tracker;
            _contratoService = contratoService;
            _currentUser = currentUser;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Preparar(int ventaId)
        {
            var contratoGenerado = await _contratoService.ExisteContratoGeneradoAsync(ventaId);
            ViewBag.VentaId = ventaId;
            ViewBag.ContratoGenerado = contratoGenerado;

            // PROBLEMA 1 (Localidad): antes esto se descubría recién al pulsar "Generar e
            // imprimir contrato" (InvalidOperationException 500, sin ningún aviso previo).
            // ValidarDatosParaGenerarAsync ya agrega TODOS los faltantes de una sola pasada
            // (Cliente/Crédito/Garante/Plantilla — no sólo Localidad) sin persistir nada.
            if (!contratoGenerado)
            {
                var validacion = await _contratoService.ValidarDatosParaGenerarAsync(ventaId);
                ViewBag.DatosFaltantes = validacion.EsValido ? new List<string>() : validacion.Errores;
                // B-9: de esos faltantes, los que se arreglan en Configuración («Configurar…» solo con el permiso del destino).
                ViewBag.FaltasConfiguracion = validacion.Faltas;
                ViewBag.ClienteId = validacion.ClienteId;
                // Etapa 2 (C-12): en el laboratorio el contrato de un crédito en dólares se genera como cualquier otro (texto provisorio); fuera de él
                // los datos faltantes traen el motivo C-12.
            }
            else
            {
                ViewBag.DatosFaltantes = new List<string>();
                // El contrato sigue ahí aunque la venta ya se haya cancelado o confirmado: se puede ver, pero no hay nada que confirmar.
                var estado = (await _contratoService.ObtenerContratoPorVentaAsync(ventaId))?.Venta?.Estado;
                if (estado is EstadoVenta.Confirmada or EstadoVenta.Facturada or EstadoVenta.Entregada or EstadoVenta.Cancelada)
                    ViewBag.EstadoSinConfirmacion = estado.Value.GetDisplayName();
            }

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        // FIN-S-004: generar el contrato fija los términos del crédito de la venta; es una función de configuración de
        // crédito (creditos.configure), no de cualquiera que pueda ver ventas.
        [PermisoRequerido(Modulo = "creditos", Accion = "configure")]
        public async Task<IActionResult> Generar(int ventaId)
        {
            var isAjax = Request.Headers.XRequestedWith == "XMLHttpRequest";

            // Fase 4.9 (circuito de permisos): generar el contrato modifica la venta. Sin ventas.update, solo el borrador propio
            // (ventas.editdraft, validado en el servidor). Sin el servicio (dobles de prueba) solo pasa ventas.update.
            var autorizacion = HttpContext?.RequestServices?.GetService<TheBuryProject.Services.IVentaEdicionAutorizacion>();
            var motivoEdicion = autorizacion is not null
                ? await autorizacion.MotivoParaNoEditarCreditoDeVentaAsync(ventaId)
                : _currentUser.HasPermission("ventas", "update") ? null : TheBuryProject.Services.VentaEdicionAutorizacion.MensajeSinPermiso;
            // Venta inexistente: sigue la respuesta de negocio de siempre (GenerarPdfAsync la rechaza), no un 403.
            if (motivoEdicion is not null && motivoEdicion != TheBuryProject.Services.VentaEdicionAutorizacion.MensajeNoEncontrada)
            {
                _logger.LogWarning("Generar el contrato de la venta {VentaId} denegado: {Motivo}", ventaId, motivoEdicion);
                if (!isAjax)
                    return Forbid();
                Response.StatusCode = StatusCodes.Status403Forbidden;
                return Json(new { success = false, message = motivoEdicion });
            }

            try
            {
                await _contratoService.GenerarPdfAsync(ventaId, _currentUser.GetUsername());

                // Esta pantalla abre el PDF del contrato por su cuenta (verUrl): el aviso general no debe abrirlo de nuevo.
                _tracker?.Limpiar();

                if (isAjax)
                {
                    return Json(new
                    {
                        success = true,
                        ventaId,
                        verUrl = Url.Action(nameof(Ver), new { ventaId }),
                        confirmarUrl = Url.Action("Confirmar", "Venta", new { id = ventaId })
                    });
                }

                return RedirectToAction(nameof(Preparar), new { ventaId });
            }
            catch (ContratoVentaCreditoValidacionException ex)
            {
                // §12 del pedido: una validación de negocio conocida (cliente sin localidad,
                // crédito sin plan, plantilla incompleta, etc. — ver
                // ContratoVentaCreditoService.CargarDatosValidadosAsync) no es un error
                // inesperado del sistema. El preflight ya evita que el usuario llegue hasta
                // acá con datos faltantes (Preparar GET y ConfigurarVenta GET la corren
                // antes), así que si esto se dispara es porque algo cambió entre el aviso y
                // el click (u otro caller que no pasó por el preflight) — se registra como
                // advertencia, no como error, y el mensaje sigue siendo el mismo para el usuario.
                // Se atrapa el tipo específico (no InvalidOperationException genérico) para no
                // esconder como Warning otras InvalidOperationException reales del mismo camino
                // (ruta de archivo inválida, snapshot corrupto, contrato no encontrado tras
                // generarlo) — esas siguen cayendo al catch (Exception) de abajo como Error.
                _logger.LogWarning(ex, "Validación de negocio al generar contrato para venta {VentaId}", ventaId);

                if (isAjax)
                {
                    // Faltan datos del cliente: el front abre el modal "Completar datos del cliente"
                    // (necesita el id del cliente de ESTA venta, no el que tenga cargado la pantalla).
                    var faltaDatosCliente = ex.Errores.Any(e => e.StartsWith("El cliente debe", StringComparison.Ordinal));
                    int? clienteId = faltaDatosCliente
                        ? (await _contratoService.ValidarDatosParaGenerarAsync(ventaId)).ClienteId
                        : null;

                    return Json(new
                    {
                        success = false,
                        message = "No se pudo generar el contrato: " + ex.Message,
                        faltaDatosCliente,
                        clienteId,
                        // B-9: «Configurar…» para la primera falta de configuración, solo con el permiso del destino.
                        configurar = DestinosConfiguracion.ParaJson(this, ConfiguracionFaltanteException.De(ex))
                    });
                }

                TempData["Error"] = "No se pudo generar el contrato: " + ex.Message;
                return RedirectToAction(nameof(Preparar), new { ventaId });
            }
            catch (ContratoConDocumentosFirmadosException ex)
            {
                // SEG-002: regenerar anularía documentos firmados y falta «Regenerar firmados». No se cambió nada.
                _logger.LogWarning("Regenerar el contrato de la venta {VentaId} denegado: hay documentos firmados", ventaId);
                if (isAjax)
                {
                    Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Json(new { success = false, message = ex.Message });
                }

                TempData["Error"] = ex.Message;
                return RedirectToAction(nameof(Preparar), new { ventaId });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar contrato para venta {VentaId}", ventaId);

                if (isAjax)
                {
                    return Json(new
                    {
                        success = false,
                        message = ErrorInesperadoAlGenerar
                    });
                }

                TempData["Error"] = ErrorInesperadoAlGenerar;
                return RedirectToAction("Details", "Venta", new { id = ventaId });
            }
        }

        [HttpGet]
        public async Task<IActionResult> Ver(int ventaId)
        {
            // DESCUENTO-PERMISO-03: el contrato emitido se conserva intacto; no se entrega a quien no tiene
            // ventas.discount cuando la venta tiene descuentos comerciales.
            if (await _descuentoVisibilidad.DebeDenegarVentaAsync(ventaId))
            {
                return Forbid();
            }

            var archivo = await _contratoService.ObtenerPdfAsync(ventaId);
            if (archivo == null)
            {
                // H10: el contrato figura emitido (PDF verificado en la base) pero el archivo no está en el servidor (copia
                // restaurada sin App_Data). Sin esto el operador quedaba en Details sin ningún camino para regenerarlo, y
                // la factura de la venta a crédito seguía bloqueada. Preparar ofrece "Generar PDF" (regenera desde el snapshot).
                var registrado = await _contratoService.ObtenerContratoPorVentaAsync(ventaId);
                if (registrado != null && !string.IsNullOrWhiteSpace(registrado.RutaArchivo))
                {
                    TempData["Error"] = "El contrato figura emitido, pero su archivo PDF no está disponible en el servidor. " +
                                        "Generá el PDF de nuevo para poder verlo, confirmar o facturar la venta.";
                    return RedirectToAction(nameof(Preparar), new { ventaId });
                }

                TempData["Error"] = "Contrato no encontrado. Genere el contrato antes de visualizarlo.";
                return RedirectToAction("Details", "Venta", new { id = ventaId });
            }

            Response.Headers.ContentDisposition = $"inline; filename=\"{archivo.NombreArchivo}\"";
            return File(archivo.Contenido, archivo.TipoContenido, enableRangeProcessing: true);
        }
    }
}
