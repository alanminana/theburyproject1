using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    /// <summary>Vista previa, ejecución e historial de la activación, revaluación y reversión de la dolarización.</summary>
    [Authorize]
    [PermisoRequerido(Modulo = "moneda", Accion = "view")]
    public class ConversionMonedaController : Controller
    {
        private const int FilasPorPagina = 50;

        private readonly IConversionMonetariaService _conversiones;

        public ConversionMonedaController(IConversionMonetariaService conversiones) => _conversiones = conversiones;

        [HttpGet]
        public async Task<IActionResult> VistaPrevia(
            TipoConversionMonetaria tipo, int pagina = 1, CancellationToken cancellationToken = default)
        {
            if (!Enum.IsDefined(tipo) || tipo == TipoConversionMonetaria.Recuperacion)
                return NotFound();
            if (!PuedeEjecutar(tipo))
                return Forbid();

            return View("VistaPrevia_tw", await ArmarAsync(tipo, pagina, cancellationToken));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "activate")]
        public Task<IActionResult> Activar(ConfirmarConversionViewModel pedido, CancellationToken cancellationToken) =>
            EjecutarAsync(TipoConversionMonetaria.Activacion, pedido, cancellationToken);

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "activate")]
        public Task<IActionResult> Revertir(ConfirmarConversionViewModel pedido, CancellationToken cancellationToken) =>
            EjecutarAsync(TipoConversionMonetaria.Reversion, pedido, cancellationToken);

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "revalue")]
        public Task<IActionResult> AplicarCotizacion(ConfirmarConversionViewModel pedido, CancellationToken cancellationToken) =>
            EjecutarAsync(TipoConversionMonetaria.Revaluacion, pedido, cancellationToken);

        [HttpGet]
        [PermisoRequerido(Modulo = "moneda", Accion = "activate")]
        public async Task<IActionResult> Recuperar(int id, int pagina = 1, CancellationToken cancellationToken = default)
        {
            if (!PuedeEjecutar(TipoConversionMonetaria.Reversion))
                return Forbid();

            var modelo = await ArmarRecuperacionAsync(id, pagina, cancellationToken);
            return modelo == null ? NotFound() : View("Recuperar_tw", modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "activate")]
        public async Task<IActionResult> Recuperar(
            int id, ConfirmarConversionViewModel pedido, CancellationToken cancellationToken)
        {
            if (ModelState.IsValid && !pedido.Confirmo)
                ModelState.AddModelError(nameof(pedido.Confirmo), "Marcá la confirmación para continuar.");

            if (ModelState.IsValid)
            {
                var resultado = await _conversiones.RecuperarAsync(
                    new PedidoRecuperacion(id, pedido.Huella!, pedido.ClaveOperacion, pedido.Motivo!),
                    Actor(TipoConversionMonetaria.Reversion), cancellationToken);

                if (resultado.Exitoso)
                {
                    TempData["Success"] = resultado.Mensaje;
                    return RedirectToAction("Index", "ConfiguracionMoneda", new { tab = ConfiguracionMonedaViewModel.TabPrecios });
                }

                ModelState.AddModelError(string.Empty, resultado.Mensaje);
            }

            var modelo = await ArmarRecuperacionAsync(id, 1, cancellationToken);
            if (modelo == null)
                return NotFound();

            modelo.Confirmacion.Motivo = pedido.Motivo;
            ModelState.Remove(nameof(pedido.Huella));
            ModelState.Remove(nameof(pedido.ClaveOperacion));
            return View("Recuperar_tw", modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "configure")]
        public async Task<IActionResult> GuardarRevaluacion(
            bool automatica, string? rowVersion, CancellationToken cancellationToken)
        {
            var version = Version(rowVersion);
            var resultado = version == null
                ? ResultadoConversion.Falla("El formulario está incompleto. Recargá la página y volvé a intentar.")
                : await _conversiones.GuardarModoRevaluacionAsync(automatica, version, cancellationToken);

            TempData[resultado.Exitoso ? "Success" : "Error"] = resultado.Mensaje;
            return RedirectToAction("Index", "ConfiguracionMoneda", new { tab = ConfiguracionMonedaViewModel.TabPrecios });
        }

        [HttpGet]
        public async Task<IActionResult> Detalle(int id, int pagina = 1, CancellationToken cancellationToken = default)
        {
            pagina = Math.Max(1, pagina);
            var (conversion, items, total) =
                await _conversiones.ObtenerDetalleAsync(id, pagina, FilasPorPagina, cancellationToken);

            return conversion == null
                ? NotFound()
                : View("Detalle_tw", new DetalleConversionViewModel(
                    conversion, items, total, pagina, FilasPorPagina));
        }

        // D-13 integrado a permisos (2026-12): activar, revertir y recuperar exigen moneda.activate; revaluar, moneda.revalue. Sin chequeo de rol fijo.
        private bool PuedeEjecutar(TipoConversionMonetaria tipo) =>
            User.TienePermiso("moneda", tipo == TipoConversionMonetaria.Revaluacion ? "revalue" : "activate");

        private ActorConversion Actor(TipoConversionMonetaria tipo) => new(User.Identity?.Name ?? "Desconocido", PuedeEjecutar(tipo));

        private async Task<VistaPreviaRecuperacionViewModel?> ArmarRecuperacionAsync(
            int id, int pagina, CancellationToken cancellationToken)
        {
            var vista = await _conversiones.PrevisualizarRecuperacionAsync(id, cancellationToken);
            if (vista == null)
                return null;

            var paginas = Math.Max(1, (int)Math.Ceiling(vista.Filas.Count / (double)FilasPorPagina));
            return new VistaPreviaRecuperacionViewModel
            {
                Vista = vista,
                Pagina = Math.Clamp(pagina, 1, paginas),
                TotalPaginas = paginas,
                FilasPorPagina = FilasPorPagina,
                Confirmacion = new ConfirmarConversionViewModel { Huella = vista.Huella, ClaveOperacion = Guid.NewGuid() }
            };
        }

        private async Task<VistaPreviaConversionViewModel> ArmarAsync(
            TipoConversionMonetaria tipo, int pagina, CancellationToken cancellationToken)
        {
            var vista = await _conversiones.PrevisualizarAsync(tipo, cancellationToken);
            var paginas = Math.Max(1, (int)Math.Ceiling(vista.Filas.Count / (double)FilasPorPagina));
            return new VistaPreviaConversionViewModel
            {
                Vista = vista,
                Pagina = Math.Clamp(pagina, 1, paginas),
                TotalPaginas = paginas,
                FilasPorPagina = FilasPorPagina,
                Confirmacion = new ConfirmarConversionViewModel { Huella = vista.Huella, ClaveOperacion = Guid.NewGuid() }
            };
        }

        private async Task<IActionResult> EjecutarAsync(
            TipoConversionMonetaria tipo, ConfirmarConversionViewModel pedido, CancellationToken cancellationToken)
        {
            if (ModelState.IsValid && !pedido.Confirmo)
                ModelState.AddModelError(nameof(pedido.Confirmo), "Marcá la confirmación para continuar.");

            if (ModelState.IsValid)
            {
                var resultado = await _conversiones.EjecutarAsync(
                    new PedidoConversion(tipo, pedido.Huella!, pedido.ClaveOperacion, pedido.Motivo!, pedido.AceptaDesactualizada),
                    Actor(tipo),
                    cancellationToken);

                if (resultado.Exitoso)
                {
                    TempData["Success"] = resultado.Mensaje;
                    return RedirectToAction("Index", "ConfiguracionMoneda", new { tab = ConfiguracionMonedaViewModel.TabPrecios });
                }

                ModelState.AddModelError(string.Empty, resultado.Mensaje);
            }

            // Se muestra la vista previa actual (con huella y clave nuevas) conservando el motivo escrito.
            var modelo = await ArmarAsync(tipo, 1, cancellationToken);
            modelo.Confirmacion.Motivo = pedido.Motivo;
            ModelState.Remove(nameof(pedido.Huella));
            ModelState.Remove(nameof(pedido.ClaveOperacion));
            return View("VistaPrevia_tw", modelo);
        }

        private static byte[]? Version(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return null;

            var bytes = new byte[texto.Length];
            return Convert.TryFromBase64String(texto, bytes, out var largo) && largo > 0 ? bytes[..largo] : null;
        }
    }
}
