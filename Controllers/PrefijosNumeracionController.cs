using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// Prefijos de los números de documento (cotización, venta, facturas, crédito, devolución, etc.).
    /// Vive como pestaña de "Configuración" y usa los mismos permisos (configuracion:view/update).
    /// Cambiar un prefijo solo afecta a los números nuevos.
    /// </summary>
    [Authorize]
    [PermisoRequerido(Modulo = "configuracion", Accion = "view")]
    public class PrefijosNumeracionController : Controller
    {
        private readonly IPrefijoNumeracionService _servicio;
        private readonly ILogger<PrefijosNumeracionController> _logger;

        public PrefijosNumeracionController(IPrefijoNumeracionService servicio, ILogger<PrefijosNumeracionController> logger)
        {
            _servicio = servicio;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            return View("Index_tw", await ConstruirModeloAsync());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> Guardar(PrefijosNumeracionAdminViewModel modelo)
        {
            try
            {
                await _servicio.GuardarAsync((modelo.Items ?? new()).Select(i =>
                    new PrefijoNumeracionComando(i.Tipo, i.Prefijo)));
                TempData["Success"] = "Se guardaron los prefijos. Valen para los números nuevos.";
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "No se pudieron guardar los prefijos de numeración");
                return await DevolverRechazadoAsync(modelo, ex.Message);
            }

            return RedirectToAction(nameof(Index));
        }

        // Nada se guardó: la pantalla vuelve con lo que la persona escribió, para corregir solo lo que está mal.
        private async Task<IActionResult> DevolverRechazadoAsync(PrefijosNumeracionAdminViewModel enviado, string motivo)
        {
            var modelo = await ConstruirModeloAsync();
            var items = enviado.Items ?? new();

            // Los índices del formulario son los de la pantalla; si no coinciden (pedido armado a mano) no hay dónde mostrarlo.
            if (!items.Select(i => i.Tipo).SequenceEqual(modelo.Items.Select(i => i.Tipo)))
            {
                TempData["Error"] = motivo;
                return RedirectToAction(nameof(Index));
            }

            for (var i = 0; i < items.Count; i++)
                modelo.Items[i].Prefijo = items[i].Prefijo ?? string.Empty;

            // El servicio nombra el documento entre comillas. Sus reglas son las únicas: un prefijo vacío no es un error (vuelve al original).
            var rechazado = modelo.Items.FindIndex(i => motivo.Contains($"«{i.Nombre}»", StringComparison.Ordinal));
            ModelState.Clear();
            ModelState.AddModelError(rechazado < 0 ? string.Empty : $"Items[{rechazado}].Prefijo", motivo);
            return View("Index_tw", modelo);
        }

        private async Task<PrefijosNumeracionAdminViewModel> ConstruirModeloAsync()
        {
            var modelo = new PrefijosNumeracionAdminViewModel();
            var rigenTipos = await _servicio.RigenTiposDeContratoYPagareAsync();
            foreach (var p in await _servicio.ListarAsync())
            {
                modelo.Items.Add(new PrefijoNumeracionItemViewModel
                {
                    Tipo = p.Tipo,
                    Nombre = p.Tipo.NombreVisible(),
                    Prefijo = p.Prefijo,
                    PrefijoPorDefecto = p.PrefijoPorDefecto,
                    Ejemplo = p.Tipo.Ejemplo(p.Prefijo),
                    SufijoEjemplo = p.Tipo.Ejemplo(string.Empty),
                    LongitudMaxima = p.Tipo.LongitudMaxima(),
                    LoDefineElTipo = !rigenTipos ? null : p.Tipo switch
                    {
                        TipoPrefijoNumeracion.ContratoCredito => "Contrato",
                        TipoPrefijoNumeracion.Pagare => "Pagaré",
                        _ => null
                    }
                });
            }

            return modelo;
        }
    }
}
