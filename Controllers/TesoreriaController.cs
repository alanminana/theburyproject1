using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// D-03 Tesorería administrativa, separada de la Caja de ventas: catálogo configurable de orígenes de fondos y resumen de egresos
    /// administrativos por origen. Ver = tesoreria.view; alta, edición y baja de orígenes = tesoreria.configure. Registrar pagos y
    /// anticipos sigue regido por cuentasporpagar.pay. No toca la Caja.
    /// </summary>
    [Authorize]
    [PermisoRequerido(Modulo = "tesoreria", Accion = "view")]
    public class TesoreriaController : Controller
    {
        private readonly ITesoreriaService _service;
        private readonly ICurrentUserService _currentUser;

        public TesoreriaController(ITesoreriaService service, ICurrentUserService currentUser)
        {
            _service = service;
            _currentUser = currentUser;
        }

        [HttpGet]
        public async Task<IActionResult> Index(DateTime? desde, DateTime? hasta)
        {
            return View("Index_tw", new TesoreriaIndexViewModel
            {
                Resumen = await _service.ObtenerResumenAsync(desde, hasta),
                Origenes = await _service.ListarOrigenesAsync(),
                PuedeConfigurar = User.TienePermiso("tesoreria", "configure")
            });
        }

        [HttpGet]
        [PermisoRequerido(Modulo = "tesoreria", Accion = "configure")]
        public IActionResult Crear(string? returnUrl)
        {
            RecordarVuelta(returnUrl);
            return View("Form_tw", new OrigenFondosFormViewModel { Datos = new OrigenFondosRequest { Activo = true } });
        }

        [HttpGet]
        [PermisoRequerido(Modulo = "tesoreria", Accion = "configure")]
        public async Task<IActionResult> Editar(int id, string? returnUrl)
        {
            RecordarVuelta(returnUrl);
            var o = await _service.ObtenerOrigenAsync(id);
            if (o is null)
                return NotFound();
            return View("Form_tw", new OrigenFondosFormViewModel
            {
                Movimientos = o.Movimientos,
                Datos = new OrigenFondosRequest
                {
                    Id = o.Id, Codigo = o.Codigo, Nombre = o.Nombre, Tipo = o.Tipo, Descripcion = o.Descripcion,
                    Activo = o.Activo, Orden = o.Orden, RowVersion = o.RowVersion
                }
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "tesoreria", Accion = "configure")]
        public async Task<IActionResult> Guardar(OrigenFondosRequest datos, string? returnUrl)
        {
            RecordarVuelta(returnUrl);
            var resultado = await _service.GuardarOrigenAsync(datos, _currentUser.GetUsername());
            // S-03: el diálogo «+ Crear otra cuenta» del pago y del adelanto (Tesoreria/_NuevoOrigenDialogo) pide JSON para dejar la cuenta
            // elegida sin recargar. Misma validación: la del servicio. Sin ese encabezado, la respuesta de siempre (vista o redirección).
            if (Request.Headers.XRequestedWith == "XMLHttpRequest")
            {
                return resultado.Ok
                    ? Json(new { success = true, id = resultado.Id, nombre = (datos.Nombre ?? string.Empty).Trim() })
                    : Json(new { success = false, errors = ErroresPorCampo(resultado.Error) });
            }

            if (!resultado.Ok)
            {
                ViewBag.Error = resultado.Error;
                var movimientos = datos.Id.HasValue ? (await _service.ObtenerOrigenAsync(datos.Id.Value))?.Movimientos ?? 0 : 0;
                return View("Form_tw", new OrigenFondosFormViewModel { Datos = datos, Movimientos = movimientos });
            }

            TempData["Success"] = datos.Id.HasValue ? "Origen de fondos actualizado." : "Origen de fondos creado.";
            return this.VolverO(returnUrl, RedirectToAction(nameof(Index)));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "tesoreria", Accion = "configure")]
        public async Task<IActionResult> Eliminar(int id, string? returnUrl)
        {
            var resultado = await _service.EliminarOrigenAsync(id, _currentUser.GetUsername());
            if (resultado.Ok)
                TempData["Success"] = "Origen de fondos eliminado.";
            else
                TempData["Error"] = resultado.Error;
            return this.VolverO(returnUrl, RedirectToAction(nameof(Index)));
        }

        // S-11: la dirección de origen (el listado con su período), solo si es local, para «Cancelar» y el campo oculto del envío.
        private void RecordarVuelta(string? returnUrl) => ViewData[VueltaAlLugar.Parametro] = Url.GetSafeReturnUrl(returnUrl);

        /// <summary>
        /// S-03: el rechazo del servicio, con su mismo mensaje, junto al campo del que habla (el código, el nombre o el tipo) en la forma
        /// <c>{ Campo: [...], "": [...] }</c> de los formularios en diálogo; lo demás (concurrencia, un origen que no existe) va arriba.
        /// No valida nada: si un mensaje cambia y no se reconoce, se muestra igual, arriba.
        /// </summary>
        private static Dictionary<string, string[]> ErroresPorCampo(string? error)
        {
            var mensaje = string.IsNullOrWhiteSpace(error) ? "No se pudo guardar el origen de fondos." : error;
            var campo = mensaje.Contains("el código", StringComparison.OrdinalIgnoreCase) ? nameof(OrigenFondosRequest.Codigo)
                : mensaje.StartsWith("El nombre", StringComparison.Ordinal) ? nameof(OrigenFondosRequest.Nombre)
                : mensaje.StartsWith("El tipo", StringComparison.Ordinal) ? nameof(OrigenFondosRequest.Tipo)
                : string.Empty;
            return new Dictionary<string, string[]> { [campo] = new[] { mensaje } };
        }
    }
}
