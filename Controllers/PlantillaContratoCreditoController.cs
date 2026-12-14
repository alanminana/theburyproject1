using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    [Authorize]
    [PermisoRequerido(Modulo = "configuracion", Accion = "view")]
    public class PlantillaContratoCreditoController : Controller
    {
        private readonly IPlantillaContratoCreditoService _plantillas;

        public PlantillaContratoCreditoController(IPlantillaContratoCreditoService plantillas)
        {
            _plantillas = plantillas;
        }

        public async Task<IActionResult> Index() => View(await _plantillas.ObtenerListadoAsync());

        [HttpGet]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public IActionResult Create()
        {
            return View("CreateEdit", new PlantillaContratoCreditoViewModel
            {
                Activa       = true,
                VigenteDesde = RelojComercial.Sistema.InicioDiaComercial
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> Create(PlantillaContratoCreditoViewModel model)
        {
            if (!ModelState.IsValid)
                return View("CreateEdit", model);

            model.Id = 0; // Siempre un alta: un Id enviado no puede convertirla en la edición de otra plantilla.
            var creada = await _plantillas.GuardarEnListadoAsync(model);

            TempData["Success"] = $"Plantilla \"{creada.Nombre}\" creada exitosamente.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> Edit(int id)
        {
            var plantilla = await _plantillas.ObtenerAsync(id);
            return plantilla == null ? NoEncontrada() : View("CreateEdit", plantilla);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> Edit(int id, PlantillaContratoCreditoViewModel model)
        {
            if (id != model.Id)
                return BadRequest();

            if (!ModelState.IsValid)
                return View("CreateEdit", model);

            if (await _plantillas.ObtenerAsync(id) == null)
                return NoEncontrada();

            var guardada = await _plantillas.GuardarEnListadoAsync(model);

            TempData["Success"] = $"Plantilla \"{guardada.Nombre}\" actualizada.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> ToggleActiva(int id)
        {
            var plantilla = await _plantillas.CambiarActivaAsync(id);
            if (plantilla == null)
                return NoEncontrada();

            TempData["Success"] = plantilla.Activa
                ? $"Plantilla \"{plantilla.Nombre}\" activada."
                : $"Plantilla \"{plantilla.Nombre}\" desactivada.";

            return RedirectToAction(nameof(Index));
        }

        // Lleva al contrato impreso el texto y los datos de la plantilla en uso cuando difieren (una programada que llegó a su fecha, o un
        // texto cambiado directamente en Documentos).
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> AplicarAlImpreso()
        {
            var aplicada = await _plantillas.AplicarAlImpresoAsync();
            if (aplicada == null)
                TempData["Error"] = "No había cambios para aplicar al contrato impreso.";
            else
                TempData["Success"] = $"Los contratos nuevos se imprimen con la plantilla \"{aplicada}\".";

            return RedirectToAction(nameof(Index));
        }

        private RedirectToActionResult NoEncontrada()
        {
            TempData["Error"] = "Plantilla no encontrada.";
            return RedirectToAction(nameof(Index));
        }
    }
}
