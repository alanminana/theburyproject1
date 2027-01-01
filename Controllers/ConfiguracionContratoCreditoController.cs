using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    [Authorize]
    [PermisoRequerido(Modulo = "configuracion", Accion = "view")]
    public class ConfiguracionContratoCreditoController : Controller
    {
        private readonly IPlantillaContratoCreditoService _plantillaService;
        private readonly ILogger<ConfiguracionContratoCreditoController> _logger;

        public ConfiguracionContratoCreditoController(
            IPlantillaContratoCreditoService plantillaService,
            ILogger<ConfiguracionContratoCreditoController> logger)
        {
            _plantillaService = plantillaService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);
            var model = await _plantillaService.ObtenerParaEdicionAsync();
            return await FormularioAsync(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> Index(PlantillaContratoCreditoViewModel model, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);

            if (model.VigenteHasta.HasValue && model.VigenteHasta.Value.Date < model.VigenteDesde.Date)
                ModelState.AddModelError(nameof(model.VigenteHasta), "La fecha de fin no puede ser anterior al inicio.");

            if (!ModelState.IsValid)
                return await FormularioAsync(model);

            try
            {
                var guardada = await _plantillaService.GuardarAsync(model);
                TempData["Success"] = "Plantilla de contrato guardada correctamente.";

                var safeReturnUrl = Url.GetSafeReturnUrl(returnUrl);
                if (!string.IsNullOrWhiteSpace(safeReturnUrl))
                    return Redirect(safeReturnUrl);

                return RedirectToAction(nameof(Index), new { id = guardada.Id });
            }
            catch (DocumentoException ex)
            {
                // Un motivo que la persona puede resolver (faltan los datos de la empresa, otra persona está guardando): se muestra tal cual.
                ModelState.AddModelError(string.Empty, ex.Message);
                return await FormularioAsync(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al guardar plantilla de contrato de crédito");
                ModelState.AddModelError("", "No se pudo guardar la plantilla. Intentá nuevamente; si el problema continúa, avisá a soporte.");
                return await FormularioAsync(model);
            }
        }

        // Los datos del vendedor se muestran como están en «Datos de la empresa», su única fuente, y no como llegaron en el envío (son de
        // solo lectura y el guardado no los usa). Sin esos datos, la vista avisa dónde cargarlos.
        private async Task<IActionResult> FormularioAsync(PlantillaContratoCreditoViewModel model)
        {
            foreach (var campo in PlantillaContratoCreditoViewModel.CamposDelVendedor)
                ModelState.Remove(campo);
            ViewData["SinDatosDeEmpresa"] = !await _plantillaService.CompletarVendedorDesdeEmpresaAsync(model);
            return View("Index_tw", model);
        }
    }
}
