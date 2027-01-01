using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    /// <summary>Configuración → Dólar (hoy, ajustes, precios en dólares e historial). No modifica precios, costos ni operaciones.</summary>
    [Authorize]
    [PermisoRequerido(Modulo = "moneda", Accion = "view")]
    public class ConfiguracionMonedaController : Controller
    {
        private const int CantidadIntentos = 10;
        private const int CantidadUltimosCambios = 5;
        private const int CantidadConversiones = 10;
        private const string PropositoConfirmacionVariacion = "TheBuryProject.ConfiguracionMoneda.ConfirmacionVariacion.v1";
        private static readonly TimeSpan VigenciaConfirmacionVariacion = TimeSpan.FromMinutes(30);

        private readonly IDolarCotizacionService _dolar;
        private readonly IRelojComercial _reloj;
        private readonly IConversionMonetariaService _conversiones;
        private readonly ITimeLimitedDataProtector _confirmacionVariacion;
        private readonly ICapacidadAuditoriaService _capacidad;
        private readonly IVueltoDolaresConfiguracion? _vueltoDolares;

        public ConfiguracionMonedaController(
            IDolarCotizacionService dolar, IRelojComercial reloj, IConversionMonetariaService conversiones,
            IDataProtectionProvider dataProtection, ICapacidadAuditoriaService capacidad,
            IVueltoDolaresConfiguracion? vueltoDolares = null)
        {
            _dolar = dolar;
            _reloj = reloj;
            _conversiones = conversiones;
            _confirmacionVariacion = dataProtection.CreateProtector(PropositoConfirmacionVariacion).ToTimeLimitedDataProtector();
            _capacidad = capacidad;
            _vueltoDolares = vueltoDolares;
        }

        /// <summary>
        /// Fase 4.8 (D48-02): tope del vuelto en pesos al recibir dólares billete. Permiso moneda.configure, motivo obligatorio y auditoría.
        /// Es configuración (no operar dólares): no depende del permiso de la caja en dólares. El valor definitivo queda sujeto a la aprobación comercial.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "configure")]
        public async Task<IActionResult> GuardarVueltoDolares([TheBuryProject.Validation.MontoSinAmbiguedad] decimal? vueltoMaximoUsd, string? motivo, CancellationToken cancellationToken)
        {
            if (_vueltoDolares is null)
                return Volver(ResultadoOperacionDolar.Falla("La caja en dólares no está disponible en esta instalación."), ConfiguracionMonedaViewModel.TabAjustes);

            if (ModelState.IsValid && vueltoMaximoUsd is null)
                ModelState.AddModelError(nameof(vueltoMaximoUsd), "Ingresá el tope del vuelto en dólares.");

            if (ModelState.IsValid)
            {
                try
                {
                    await _vueltoDolares.CambiarAsync(vueltoMaximoUsd!.Value, motivo ?? string.Empty, cancellationToken);
                    return Volver(ResultadoOperacionDolar.Ok($"Tope del vuelto al recibir dólares billete: {FormatoUsd.Texto(vueltoMaximoUsd.Value)}."),
                        ConfiguracionMonedaViewModel.TabAjustes);
                }
                catch (ArgumentException ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
                catch (UnauthorizedAccessException ex)
                {
                    return Volver(ResultadoOperacionDolar.Falla(ex.Message), ConfiguracionMonedaViewModel.TabAjustes);
                }
            }

            var modelo = await ArmarModeloAsync(ConfiguracionMonedaViewModel.TabAjustes, null, 1, cancellationToken);
            modelo.VueltoRechazado = (vueltoMaximoUsd, motivo);
            modelo.FormularioConErrores = ConfiguracionMonedaViewModel.FormularioVuelto;
            return View("Index_tw", modelo);
        }

        /// <summary>ViewData de Index: abrir «Cargar a mano» al llegar (_CargaManual, data-dialogo-al-cargar).</summary>
        public const string AbrirCargaManual = "DolarAbrirCargaManual";

        /// <param name="cargar">«1» desde «Cargar a mano» del encabezado: solo decide si la ventana se abre al llegar.</param>
        /// <param name="returnUrl">B-9: se llega desde un rechazo con «Configurar el dólar de hoy»; «Volver» regresa ahí (solo una dirección local).</param>
        [HttpGet]
        public async Task<IActionResult> Index(
            string? tab = null, TipoDolar? tipo = null, int pagina = 1, string? cargar = null, string? returnUrl = null,
            CancellationToken cancellationToken = default)
        {
            ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);
            // Sin pestaña: un enlace viejo con filtro o página del historial sigue abriendo el historial.
            tab ??= tipo.HasValue || pagina > 1 ? ConfiguracionMonedaViewModel.TabHistorial : null;
            var modelo = await ArmarModeloAsync(tab, tipo, pagina, cancellationToken);

            // La consulta que acaba de fallar ya la cuenta la propia pantalla: no se dice dos veces.
            if (modelo.Tab == ConfiguracionMonedaViewModel.TabHoy
                && TempData.Peek("Error") is string error && error == modelo.Estado.UltimoIntento?.Mensaje)
                TempData.Remove("Error");

            // La ventana está solo en Dólar de hoy y solo para quien puede cargar el dólar: cualquier otro caso abre la página como siempre.
            ViewData[AbrirCargaManual] = cargar == "1"
                && modelo.Tab == ConfiguracionMonedaViewModel.TabHoy
                && User.TienePermiso("moneda", "updaterate");

            return View("Index_tw", modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "updaterate")]
        public async Task<IActionResult> Actualizar(CancellationToken cancellationToken, string? returnUrl = null)
        {
            var resultado = await _dolar.ActualizarAsync(DisparadorActualizacionDolar.Usuario, Usuario, cancellationToken);
            return await VolverTrasCambioDeCotizacionAsync(resultado, cancellationToken, returnUrl);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "updaterate")]
        public async Task<IActionResult> CargarManual(
            [Bind(Prefix = "Manual")] CargaManualDolarViewModel manual, CancellationToken cancellationToken, string? returnUrl = null)
        {
            DateTime? hastaUtc = null;
            if (manual.Vigencia == CargaManualDolarViewModel.VigenciaHastaFecha)
            {
                if (manual.VigenteHasta is { } hasta)
                    hastaUtc = TimeZoneInfo.ConvertTimeToUtc(
                        DateTime.SpecifyKind(hasta, DateTimeKind.Unspecified), _reloj.ZonaComercial);
                else
                    ModelState.AddModelError("Manual.VigenteHasta", "Indicá hasta cuándo se usa este valor.");
            }
            else if (manual.Vigencia != CargaManualDolarViewModel.VigenciaIndefinida)
            {
                ModelState.AddModelError("Manual.Vigencia", "Elegí hasta cuándo se usa este valor.");
            }

            // La confirmación de variación solo vale para el valor que este servidor ya rechazó por variación excesiva, y la
            // constancia es un token protegido (usuario, valor y vencimiento), no un dato del formulario. Marcada de antemano,
            // con otro valor o con un token ajeno, vencido o alterado, el servicio vuelve a controlar.
            manual.CompraConfirmada = LeerConfirmacionVariacion(manual.TokenVariacion);
            var pideConfirmar = manual.PideConfirmarVariacion;
            var confirmaVariacion = manual.ConfirmaVariacion && pideConfirmar;

            if (ModelState.IsValid)
            {
                var resultado = await _dolar.CargarManualAsync(
                    new CargaManualDolar(manual.Compra!.Value, manual.Venta, hastaUtc, manual.Motivo!, confirmaVariacion),
                    Usuario, cancellationToken);

                if (resultado.Exitoso)
                    return await VolverTrasCambioDeCotizacionAsync(resultado, cancellationToken, returnUrl);

                ModelState.AddModelError(string.Empty, resultado.Mensaje);
                if (resultado.RequiereConfirmarVariacion)
                {
                    pideConfirmar = true;
                    confirmaVariacion = false;
                }
            }

            // La ventana vuelve abierta con lo escrito y la pantalla conserva «Volver» a la de origen.
            ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);
            var modelo = await ArmarModeloAsync(ConfiguracionMonedaViewModel.TabHoy, null, 1, cancellationToken);
            manual.CompraConfirmada = pideConfirmar ? manual.Compra : null;
            manual.TokenVariacion = pideConfirmar && manual.Compra is { } rechazada ? ProtegerConfirmacionVariacion(rechazada) : null;
            manual.ConfirmaVariacion = pideConfirmar && confirmaVariacion;
            // La casilla y el token se dibujan con estos valores, no con los recibidos.
            ModelState.Remove("Manual.TokenVariacion");
            ModelState.Remove("Manual.ConfirmaVariacion");
            modelo.Manual = manual;
            modelo.FormularioConErrores = ConfiguracionMonedaViewModel.FormularioManual;
            return View("Index_tw", modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "updaterate")]
        public async Task<IActionResult> FinalizarManual(int id, CancellationToken cancellationToken, string? returnUrl = null) =>
            await VolverTrasCambioDeCotizacionAsync(
                await _dolar.FinalizarManualAsync(id, Usuario, cancellationToken), cancellationToken, returnUrl);

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "updaterate")]
        public async Task<IActionResult> ConfirmarRechazada(int id, CancellationToken cancellationToken, string? returnUrl = null) =>
            await VolverTrasCambioDeCotizacionAsync(
                await _dolar.ConfirmarRechazadaAsync(id, Usuario, cancellationToken), cancellationToken, returnUrl);

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "configure")]
        public async Task<IActionResult> GuardarConfiguracion(
            [Bind(Prefix = "Config")] ConfiguracionCotizacionViewModel config, CancellationToken cancellationToken)
        {
            // La fila existe siempre: sin versión no se puede garantizar que no se pise el cambio de otro usuario.
            if (ModelState.IsValid && config.RowVersion is not { Length: > 0 })
                ModelState.AddModelError(string.Empty, "El formulario está incompleto. Recargá la página y volvé a intentar.");

            if (ModelState.IsValid)
            {
                var resultado = await _dolar.GuardarConfiguracionAsync(
                    new ConfiguracionMonedaCambios(
                        config.FuenteAutomatica, config.FrecuenciaMinutos,
                        config.HorasVigenciaDato, config.VariacionMaximaPorcentaje, config.RowVersion),
                    cancellationToken);

                if (resultado.Exitoso)
                    return Volver(resultado, ConfiguracionMonedaViewModel.TabAjustes);

                ModelState.AddModelError(string.Empty, resultado.Mensaje);
            }

            var modelo = await ArmarModeloAsync(ConfiguracionMonedaViewModel.TabAjustes, null, 1, cancellationToken);
            // Se conservan los valores escritos, pero con la versión actual para poder reintentar a conciencia.
            config.RowVersion = modelo.Config.RowVersion;
            ModelState.Remove("Config.RowVersion");
            modelo.Config = config;
            modelo.FormularioConErrores = ConfiguracionMonedaViewModel.FormularioConfiguracion;
            return View("Index_tw", modelo);
        }

        private string Usuario => User.Identity?.Name ?? "Desconocido";

        /// <summary>Id del usuario autenticado: la constancia de una variación no sirve a otro usuario.</summary>
        private string? UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier);

        private string? ProtegerConfirmacionVariacion(decimal compra) =>
            UsuarioId is { Length: > 0 } id
                ? _confirmacionVariacion.Protect($"{id}|{compra.ToString(CultureInfo.InvariantCulture)}", VigenciaConfirmacionVariacion)
                : null;

        /// <summary>Valor rechazado por variación que acredita el token, o null si falta, venció, fue alterado o es de otro usuario.</summary>
        private decimal? LeerConfirmacionVariacion(string? token)
        {
            if (string.IsNullOrEmpty(token) || UsuarioId is not { Length: > 0 } id)
                return null;
            try
            {
                var contenido = _confirmacionVariacion.Unprotect(token);
                var separador = contenido.LastIndexOf('|');
                if (separador > 0
                    && contenido[..separador] == id
                    && decimal.TryParse(contenido[(separador + 1)..], NumberStyles.Number, CultureInfo.InvariantCulture, out var compra))
                    return compra;
            }
            catch (CryptographicException)
            {
            }
            catch (FormatException)
            {
            }
            return null;
        }

        /// <summary>
        /// Con la aplicación automática habilitada, una cotización nueva se aplica en el momento y se informa junto con
        /// el resultado de la acción.
        /// </summary>
        private async Task<IActionResult> VolverTrasCambioDeCotizacionAsync(
            ResultadoOperacionDolar resultado, CancellationToken cancellationToken, string? returnUrl)
        {
            if (resultado.Exitoso
                && await _conversiones.RevaluarSiCorrespondeAsync(cancellationToken) is { } revaluacion)
            {
                resultado = revaluacion.Exitoso
                    ? ResultadoOperacionDolar.Ok($"{resultado.Mensaje} {revaluacion.Mensaje}")
                    : ResultadoOperacionDolar.Falla(
                        $"{resultado.Mensaje} Los precios no se revaluaron: {revaluacion.Mensaje}");
            }

            return Volver(resultado, returnUrl: returnUrl);
        }

        /// <param name="returnUrl">B-9: la vuelta a la pantalla de origen («Volver» de Index) sigue después del POST; solo una dirección local.</param>
        private IActionResult Volver(ResultadoOperacionDolar resultado, string tab = ConfiguracionMonedaViewModel.TabHoy, string? returnUrl = null)
        {
            TempData[resultado.Exitoso ? "Success" : "Error"] = resultado.Mensaje;
            return RedirectToAction(nameof(Index), new { tab, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
        }

        /// <summary>Cada pestaña consulta solo lo que muestra; una desconocida abre «Dólar de hoy».</summary>
        private async Task<ConfiguracionMonedaViewModel> ArmarModeloAsync(
            string? tab, TipoDolar? tipo, int pagina, CancellationToken cancellationToken)
        {
            if (tipo.HasValue && !Enum.IsDefined(tipo.Value))
                tipo = null;

            var modelo = new ConfiguracionMonedaViewModel
            {
                Estado = await _dolar.ObtenerEstadoAsync(cancellationToken)
            };

            switch (tab?.ToLowerInvariant())
            {
                case ConfiguracionMonedaViewModel.TabHistorial:
                    modelo.Tab = ConfiguracionMonedaViewModel.TabHistorial;
                    modelo.FiltroTipo = tipo;
                    modelo.Historial = await _dolar.ObtenerHistorialAsync(tipo, pagina, cancellationToken);
                    modelo.Intentos = await _dolar.ObtenerIntentosAsync(CantidadIntentos, cancellationToken);
                    break;

                case ConfiguracionMonedaViewModel.TabPrecios:
                    modelo.Tab = ConfiguracionMonedaViewModel.TabPrecios;
                    modelo.Conversiones = await _conversiones.ObtenerHistorialAsync(CantidadConversiones, cancellationToken);
                    modelo.Capacidad = await _capacidad.ComprobarAsync(cancellationToken);
                    break;

                case ConfiguracionMonedaViewModel.TabAjustes:
                    modelo.Tab = ConfiguracionMonedaViewModel.TabAjustes;
                    var configuracion = modelo.Estado.Configuracion;
                    modelo.Config = new ConfiguracionCotizacionViewModel
                    {
                        FuenteAutomatica = configuracion.FuenteAutomatica,
                        FrecuenciaMinutos = configuracion.FrecuenciaMinutos,
                        HorasVigenciaDato = configuracion.HorasVigenciaDato,
                        VariacionMaximaPorcentaje = configuracion.VariacionMaximaPorcentaje,
                        RowVersion = configuracion.RowVersion
                    };
                    if (_vueltoDolares is not null)
                        modelo.VueltoDolares = await _vueltoDolares.ObtenerAsync(cancellationToken);
                    break;

                default:
                    var historial = await _dolar.ObtenerHistorialAsync(TipoDolar.Oficial, 1, cancellationToken);
                    modelo.Historial = historial with { Cotizaciones = [.. historial.Cotizaciones.Take(CantidadUltimosCambios)] };
                    modelo.Manual.VigenteHasta = RedondearAMinutos(_reloj.AhoraComercial.AddHours(24));
                    break;
            }

            return modelo;
        }

        private static DateTime RedondearAMinutos(DateTime fecha) =>
            new(fecha.Year, fecha.Month, fecha.Day, fecha.Hour, fecha.Minute, 0);
    }
}
