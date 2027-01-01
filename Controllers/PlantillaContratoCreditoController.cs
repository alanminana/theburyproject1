using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Services;
using TheBuryProject.Services.Documentos;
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
        public async Task<IActionResult> Create()
        {
            return await FormularioAsync(new PlantillaContratoCreditoViewModel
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
                return await FormularioAsync(model);

            model.Id = 0; // Siempre un alta: un Id enviado no puede convertirla en la edición de otra plantilla.
            return await GuardarAsync(model, "creada exitosamente");
        }

        [HttpGet]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> Edit(int id)
        {
            var plantilla = await _plantillas.ObtenerAsync(id);
            return plantilla == null ? NoEncontrada() : await FormularioAsync(plantilla);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> Edit(int id, PlantillaContratoCreditoViewModel model)
        {
            if (id != model.Id)
                return BadRequest();

            if (!ModelState.IsValid)
                return await FormularioAsync(model);

            if (await _plantillas.ObtenerAsync(id) == null)
                return NoEncontrada();

            return await GuardarAsync(model, "actualizada");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> ToggleActiva(int id)
        {
            try
            {
                var plantilla = await _plantillas.CambiarActivaAsync(id);
                if (plantilla == null)
                    return NoEncontrada();

                TempData["Success"] = plantilla.Activa
                    ? $"Plantilla \"{plantilla.Nombre}\" activada."
                    : $"Plantilla \"{plantilla.Nombre}\" desactivada.";
            }
            catch (DocumentoException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        // Lleva al contrato impreso el texto de la plantilla en uso cuando difiere (una programada que llegó a su fecha, o un texto cambiado
        // directamente en Documentos); esa plantilla toma, además, los datos de la empresa.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> AplicarAlImpreso()
        {
            try
            {
                var aplicada = await _plantillas.AplicarAlImpresoAsync();
                if (aplicada == null)
                    TempData["Error"] = "No había cambios para aplicar al contrato impreso.";
                else
                    TempData["Success"] = $"Los contratos nuevos se imprimen con la plantilla \"{aplicada}\".";
            }
            catch (DocumentoException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        // Si otra persona está guardando las plantillas y la espera se agota, vuelve al formulario con lo escrito y el motivo.
        private async Task<IActionResult> GuardarAsync(PlantillaContratoCreditoViewModel model, string resultado)
        {
            try
            {
                var guardada = await _plantillas.GuardarEnListadoAsync(model);
                TempData["Success"] = $"Plantilla \"{guardada.Nombre}\" {resultado}.";
                return RedirectToAction(nameof(Index));
            }
            catch (DocumentoException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return await FormularioAsync(model);
            }
        }

        // Los datos del vendedor se muestran como están en «Datos de la empresa», su única fuente, y no como llegaron en el envío (son de
        // solo lectura y el guardado no los usa). Sin esos datos, la vista avisa dónde cargarlos.
        private async Task<IActionResult> FormularioAsync(PlantillaContratoCreditoViewModel model)
        {
            foreach (var campo in PlantillaContratoCreditoViewModel.CamposDelVendedor)
                ModelState.Remove(campo);
            ViewData["SinDatosDeEmpresa"] = !await _plantillas.CompletarVendedorDesdeEmpresaAsync(model);
            return View("CreateEdit", model);
        }

        private RedirectToActionResult NoEncontrada()
        {
            TempData["Error"] = "Plantilla no encontrada.";
            return RedirectToAction(nameof(Index));
        }
    }
}
