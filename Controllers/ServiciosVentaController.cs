using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// Administración de los precios fijos globales de Envío Ciudad/Rural y Armado N.º 1..6.
    /// Vive como pestaña de "Configuración de pagos" y usa los mismos permisos (configuracion:view/update).
    /// </summary>
    [Authorize]
    [PermisoRequerido(Modulo = "configuracion", Accion = "view")]
    public class ServiciosVentaController : Controller
    {
        private readonly IServicioVentaPrecioService _servicio;
        private readonly ILogger<ServiciosVentaController> _logger;

        public ServiciosVentaController(IServicioVentaPrecioService servicio, ILogger<ServiciosVentaController> logger)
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
        public async Task<IActionResult> Guardar(ServiciosVentaAdminViewModel modelo)
        {
            // Un importe que el binder rechazó (p. ej. "1.500", ambiguo) llega como 0: si se guardara, pisaría el precio
            // vigente por cero. Un error en cualquier Precio aborta sin tocar nada. Solo se miran los errores de Precio:
            // el formulario no envía Nombre (se muestra, no se edita) y MVC lo marca como requerido por ser no nulo.
            var errorDePrecio = ModelState
                .Where(kv => (kv.Key.EndsWith(".Precio", StringComparison.Ordinal) || kv.Key.EndsWith(".Costo", StringComparison.Ordinal)) && kv.Value?.Errors.Count > 0)
                .SelectMany(kv => kv.Value!.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault();
            if (errorDePrecio != null)
            {
                TempData["Error"] = string.IsNullOrWhiteSpace(errorDePrecio)
                    ? "Revisá los importes: no se guardó ningún precio ni costo."
                    : errorDePrecio;
                return await DevolverRechazadoAsync(modelo);
            }

            var items = (modelo.Envios ?? new()).Concat(modelo.Armados ?? new()).ToList();

            if (items.Any(i => i.Precio < 0m || i.Costo < 0m))
            {
                TempData["Error"] = "Los precios y costos no pueden ser negativos.";
                return await DevolverRechazadoAsync(modelo);
            }

            try
            {
                await _servicio.GuardarAsync(items.Select(i =>
                    new ServicioVentaPrecioComando(i.Tipo, i.Precio, i.Activo, i.Costo)));
                TempData["Success"] = "Precios y costos de envíos y armados guardados.";
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "No se pudieron guardar los precios de servicios de venta");
                TempData["Error"] = ex.Message;
                return await DevolverRechazadoAsync(modelo);
            }

            return RedirectToAction(nameof(Index));
        }

        // Nada se guardó: la pantalla vuelve con lo que la persona escribió (los importes que el binder no pudo leer salen
        // de ModelState, tal cual), para corregir solo el campo que está mal.
        private async Task<IActionResult> DevolverRechazadoAsync(ServiciosVentaAdminViewModel enviado)
        {
            var modelo = await ConstruirModeloAsync();

            // Los índices del formulario son los de la pantalla; si no coinciden (pedido armado a mano) no hay dónde mostrarlo.
            if (!Copiar(enviado.Envios, modelo.Envios) || !Copiar(enviado.Armados, modelo.Armados))
                return RedirectToAction(nameof(Index));

            ViewData["CfgRechazado"] = true;
            return View("Index_tw", modelo);

            static bool Copiar(List<ServicioVentaPrecioItemViewModel>? de, List<ServicioVentaPrecioItemViewModel> a)
            {
                if (de == null || !de.Select(i => i.Tipo).SequenceEqual(a.Select(i => i.Tipo)))
                    return false;

                for (var i = 0; i < a.Count; i++)
                    (a[i].Precio, a[i].Costo, a[i].Activo) = (de[i].Precio, de[i].Costo, de[i].Activo);
                return true;
            }
        }

        private async Task<ServiciosVentaAdminViewModel> ConstruirModeloAsync()
        {
            var precios = await _servicio.ListarAsync();
            var modelo = new ServiciosVentaAdminViewModel();

            foreach (var p in precios)
            {
                var item = new ServicioVentaPrecioItemViewModel
                {
                    Tipo = p.Tipo,
                    Nombre = p.Tipo.NombreVisible(),
                    Domiciliario = p.Tipo.EsDomiciliario(),
                    Precio = p.Precio,
                    Costo = p.Costo,
                    // Un importe en cero es «sin precio/costo cargado»: no se le muestra una referencia.
                    PrecioUsd = p.Precio > 0m ? p.PrecioUsd : null,
                    CostoUsd = p.Costo > 0m ? p.CostoUsd : null,
                    Activo = p.Activo
                };

                (p.Tipo.EsEnvio() ? modelo.Envios : modelo.Armados).Add(item);
            }

            return modelo;
        }
    }
}
