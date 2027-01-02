using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;
using TheBuryProject.ViewModels.Shared;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// D-03 Tesorería administrativa, separada de la Caja de ventas. Tanda 7 de Proveedores: es «Pagos hechos», la tercera vista de
    /// «Facturas y pagos»: el período, lo que salió de cada cuenta de pago (el resumen de siempre), la lista de pagos y adelantos y las
    /// cuentas de pago (orígenes de fondos) en una ventana. Ver = tesoreria.view; alta, edición y baja de cuentas = tesoreria.configure.
    /// Registrar pagos y adelantos sigue regido por cuentasporpagar.pay. No toca la Caja.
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

        /// <summary>
        /// «Pagos hechos». <paramref name="parcial"/>: solo la región de resultados, para la búsqueda en vivo (erp-listado.js).
        /// <paramref name="cuentas"/> abre al cargar la ventana «Cuentas de pago» (<c>lista</c>) y, con tesoreria.configure, encima la
        /// de una cuenta nueva (<c>nueva</c>) o la de editar la cuenta <paramref name="id"/> (<c>editar</c>).
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Index(DateTime? desde, DateTime? hasta, int? cuenta, string? busqueda, int pagina = 1,
            bool parcial = false, string? cuentas = null, int? id = null)
        {
            var filtro = new PagosHechosFiltro { Desde = desde, Hasta = hasta, Cuenta = cuenta, Busqueda = busqueda?.Trim(), Pagina = pagina };
            if (parcial)
                return PartialView("_PagosHechosResultados", await ArmarAsync(filtro, conResumen: false));

            var modelo = await ArmarAsync(filtro, conResumen: true);
            PedirVentanas(modelo, cuentas, id);
            return View("Index_tw", modelo);
        }

        /// <summary>La página de antes de la tanda 7: ahora es la ventana de una cuenta nueva en «Pagos hechos».</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = "tesoreria", Accion = "configure")]
        public IActionResult Crear(string? returnUrl) => Redirect(DireccionConVentana(returnUrl, "nueva", null));

        /// <summary>La página de antes de la tanda 7: ahora es la ventana de editar la cuenta en «Pagos hechos».</summary>
        [HttpGet]
        [PermisoRequerido(Modulo = "tesoreria", Accion = "configure")]
        public async Task<IActionResult> Editar(int id, string? returnUrl)
        {
            if (await _service.ObtenerOrigenAsync(id) is null)
                return NotFound();
            return Redirect(DireccionConVentana(returnUrl, "editar", id));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "tesoreria", Accion = "configure")]
        public async Task<IActionResult> Guardar(OrigenFondosRequest datos, string? returnUrl)
        {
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
                // Tanda 7: la ventana de la cuenta se vuelve a abrir en «Pagos hechos», encima de «Cuentas de pago», con lo escrito y el
                // mensaje junto a su campo. ViewBag.Error queda para la auditoría (RegistroAccionesFilter): el envío no terminó bien.
                ViewBag.Error = resultado.Error;
                var vuelta = Url.GetSafeReturnUrl(returnUrl);
                var consulta = vuelta is null ? null : QueryHelpers.ParseQuery(new Uri(new Uri("http://local"), vuelta).Query);
                var modelo = await ArmarAsync(new PagosHechosFiltro
                {
                    Desde = Fecha(consulta, "desde"), Hasta = Fecha(consulta, "hasta"),
                    Cuenta = int.TryParse(Valor(consulta, "cuenta"), out var c) ? c : null,
                    Busqueda = Valor(consulta, "busqueda")
                }, conResumen: true);
                modelo.AbrirCuentas = true;
                modelo.Rechazo = new CuentaRechazada(datos, ErroresPorCampo(resultado.Error));
                return View("Index_tw", modelo);
            }

            TempData["Success"] = datos.Id.HasValue ? "Cuenta de pago actualizada." : "Cuenta de pago creada.";
            return this.VolverO(returnUrl, RedirectToAction(nameof(Index)));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "tesoreria", Accion = "configure")]
        public async Task<IActionResult> Eliminar(int id, string? returnUrl)
        {
            var resultado = await _service.EliminarOrigenAsync(id, _currentUser.GetUsername());
            if (resultado.Ok)
                TempData["Success"] = "Cuenta de pago eliminada.";
            else
                TempData["Error"] = resultado.Error;
            return this.VolverO(returnUrl, RedirectToAction(nameof(Index)));
        }

        private async Task<PagosHechosViewModel> ArmarAsync(PagosHechosFiltro filtro, bool conResumen)
        {
            // Cada pago y adelanto (el proveedor, el importe, la referencia) son datos de Cuentas por pagar: la lista pide además
            // cuentasporpagar.view (diagnóstico de Proveedores, S-09). Sin ese permiso queda lo de Tesorería de siempre, el período y lo
            // que salió de cada cuenta, y ni la búsqueda ni la cuenta filtran: la suma de una búsqueda diría a quién se le pagó.
            var verDetalle = User.TienePermiso("cuentasporpagar", "view");
            if (!verDetalle)
            {
                filtro.Busqueda = null;
                filtro.Cuenta = null;
                filtro.Pagina = 1;
            }

            var lista = await _service.ListarPagosHechosAsync(filtro);
            // El período ya completo y en orden (el mismo del resumen): con él se arman los enlaces.
            filtro.Desde = lista.Desde;
            filtro.Hasta = lista.Hasta;
            filtro.Pagina = lista.Pagina;
            var modelo = new PagosHechosViewModel
            {
                Filtro = filtro,
                Lista = lista,
                PuedeConfigurar = User.TienePermiso("tesoreria", "configure"),
                PuedeVerDetalle = verDetalle,
                PuedeVerProveedor = User.TienePermiso("proveedores", "view"),
                // CuentaPorPagar/Pagar pide los dos: cuentasporpagar.view (la clase) y cuentasporpagar.pay.
                PuedeRegistrarPagos = verDetalle && User.TienePermiso("cuentasporpagar", "pay")
            };
            if (conResumen)
            {
                modelo.Resumen = await _service.ObtenerResumenAsync(lista.Desde, lista.Hasta);
                modelo.Cuentas = await _service.ListarOrigenesAsync();
            }
            else if (filtro.Cuenta is int idCuenta && idCuenta != PagosHechosFiltro.SinCuenta
                     && await _service.ObtenerOrigenAsync(idCuenta) is { } elegida)
            {
                // La búsqueda en vivo no trae el resumen: el nombre de la cuenta elegida sale de acá aunque no haya pagos que coincidan.
                modelo.Cuentas = [elegida];
            }
            return modelo;
        }

        // ?cuentas=lista|nueva|editar (con id): qué ventanas se abren al cargar. Sin tesoreria.configure, solo la lista (de lectura).
        private static void PedirVentanas(PagosHechosViewModel modelo, string? cuentas, int? id)
        {
            switch (cuentas?.Trim().ToLowerInvariant())
            {
                case "lista":
                    modelo.AbrirCuentas = true;
                    break;
                case "nueva":
                    modelo.AbrirCuentas = true;
                    if (modelo.PuedeConfigurar)
                        modelo.AbrirEncima = NuevoOrigenDialogoVista.IdNueva;
                    break;
                case "editar":
                    modelo.AbrirCuentas = true;
                    if (modelo.PuedeConfigurar && id is int cuentaId && modelo.Cuentas.Any(o => o.Id == cuentaId))
                        modelo.AbrirEncima = NuevoOrigenDialogoVista.IdEditar(cuentaId);
                    break;
            }
        }

        /// <summary>
        /// «Pagos hechos» con la ventana pedida abierta. De una vuelta local a «Pagos hechos» (S-11) se conserva el período, la cuenta y
        /// la búsqueda; de cualquier otra, nada.
        /// </summary>
        private string DireccionConVentana(string? returnUrl, string ventana, int? id)
        {
            var parametros = new Dictionary<string, string?>();
            if (Url.GetSafeReturnUrl(returnUrl) is { } vuelta && EsPagosHechos(vuelta))
            {
                var consulta = QueryHelpers.ParseQuery(new Uri(new Uri("http://local"), vuelta).Query);
                foreach (var clave in new[] { "desde", "hasta", "cuenta", "busqueda" })
                    if (Valor(consulta, clave) is { } valor)
                        parametros[clave] = valor;
            }
            parametros["cuentas"] = ventana;
            if (id.HasValue)
                parametros["id"] = id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return QueryHelpers.AddQueryString(Url.Action(nameof(Index))!, parametros);
        }

        private static bool EsPagosHechos(string url)
        {
            var ruta = url.Split('?', '#')[0].TrimEnd('/');
            return string.Equals(ruta, "/Tesoreria", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(ruta, "/Tesoreria/Index", StringComparison.OrdinalIgnoreCase);
        }

        private static string? Valor(Dictionary<string, Microsoft.Extensions.Primitives.StringValues>? consulta, string clave)
        {
            if (consulta is null)
                return null;
            var par = consulta.FirstOrDefault(p => string.Equals(p.Key, clave, StringComparison.OrdinalIgnoreCase));
            var valor = par.Key is null ? null : par.Value.ToString();
            return string.IsNullOrWhiteSpace(valor) ? null : valor;
        }

        private static DateTime? Fecha(Dictionary<string, Microsoft.Extensions.Primitives.StringValues>? consulta, string clave) =>
            DateTime.TryParseExact(Valor(consulta, clave), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var fecha) ? fecha : null;

        /// <summary>
        /// S-03: el rechazo del servicio, con su mismo mensaje, junto al campo del que habla (el código, el nombre o el tipo) en la forma
        /// <c>{ Campo: [...], "": [...] }</c> de los formularios en diálogo; lo demás (concurrencia, un origen que no existe) va arriba.
        /// No valida nada: si un mensaje cambia y no se reconoce, se muestra igual, arriba.
        /// </summary>
        private static Dictionary<string, string[]> ErroresPorCampo(string? error)
        {
            var mensaje = string.IsNullOrWhiteSpace(error) ? "No se pudo guardar la cuenta de pago." : error;
            var campo = mensaje.Contains("el código", StringComparison.OrdinalIgnoreCase) ? nameof(OrigenFondosRequest.Codigo)
                : mensaje.StartsWith("El nombre", StringComparison.Ordinal) ? nameof(OrigenFondosRequest.Nombre)
                : mensaje.StartsWith("El tipo", StringComparison.Ordinal) ? nameof(OrigenFondosRequest.Tipo)
                : string.Empty;
            return new Dictionary<string, string[]> { [campo] = new[] { mensaje } };
        }
    }
}
