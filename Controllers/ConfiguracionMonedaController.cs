using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using TheBuryProject.Filters;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    /// <summary>Configuración → Moneda y cotizaciones. No modifica precios, costos ni operaciones.</summary>
    [Authorize]
    [PermisoRequerido(Modulo = "moneda", Accion = "view")]
    public class ConfiguracionMonedaController : Controller
    {
        private const int CantidadIntentos = 10;

        private readonly IDolarCotizacionService _dolar;
        private readonly IRelojComercial _reloj;
        private readonly IConversionMonetariaService _conversiones;
        private readonly ICajaDolaresService? _cajaDolares;
        private readonly IVueltoDolaresConfiguracion? _vueltoDolares;

        public ConfiguracionMonedaController(
            IDolarCotizacionService dolar, IRelojComercial reloj, IConversionMonetariaService conversiones,
            ICajaDolaresService? cajaDolares = null, IVueltoDolaresConfiguracion? vueltoDolares = null)
        {
            _dolar = dolar;
            _reloj = reloj;
            _conversiones = conversiones;
            _cajaDolares = cajaDolares;
            _vueltoDolares = vueltoDolares;
        }

        /// <summary>
        /// Fase 4.8 (D48-02): tope del vuelto en pesos al recibir dólares billete. Permiso moneda.configure, motivo obligatorio y auditoría.
        /// Solo con la caja en dólares disponible (hoy, el laboratorio). El valor definitivo queda sujeto a la aprobación comercial.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "configure")]
        public async Task<IActionResult> GuardarVueltoDolares([TheBuryProject.Validation.MontoSinAmbiguedad] decimal? vueltoMaximoUsd, string? motivo, CancellationToken cancellationToken)
        {
            if (_vueltoDolares is null || _cajaDolares?.MotivoNoDisponible() is not null)
                return Volver(ResultadoOperacionDolar.Falla("La caja en dólares no está disponible en esta instalación."));
            if (vueltoMaximoUsd is not { } valor)
                return Volver(ResultadoOperacionDolar.Falla("Ingresá el tope del vuelto en dólares."));
            try
            {
                await _vueltoDolares.CambiarAsync(valor, motivo ?? string.Empty, cancellationToken);
                return Volver(ResultadoOperacionDolar.Ok($"Tope del vuelto al recibir dólares billete: US$ {valor:N2}."));
            }
            catch (ArgumentException ex)
            {
                return Volver(ResultadoOperacionDolar.Falla(ex.Message));
            }
            catch (UnauthorizedAccessException ex)
            {
                return Volver(ResultadoOperacionDolar.Falla(ex.Message));
            }
        }

        [HttpGet]
        public async Task<IActionResult> Index(TipoDolar? tipo = null, int pagina = 1, CancellationToken cancellationToken = default) =>
            View("Index_tw", await ArmarModeloAsync(tipo, pagina, cancellationToken));

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "updaterate")]
        public async Task<IActionResult> Actualizar(CancellationToken cancellationToken)
        {
            var resultado = await _dolar.ActualizarAsync(DisparadorActualizacionDolar.Usuario, Usuario, cancellationToken);
            return await VolverTrasCambioDeCotizacionAsync(resultado, cancellationToken);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "updaterate")]
        public async Task<IActionResult> CargarManual(
            [Bind(Prefix = "Manual")] CargaManualDolarViewModel manual, CancellationToken cancellationToken)
        {
            DateTime? hastaUtc = null;
            if (manual.Vigencia == CargaManualDolarViewModel.VigenciaHastaFecha)
            {
                if (manual.VigenteHasta is { } hasta)
                    hastaUtc = TimeZoneInfo.ConvertTimeToUtc(
                        DateTime.SpecifyKind(hasta, DateTimeKind.Unspecified), _reloj.ZonaComercial);
                else
                    ModelState.AddModelError("Manual.VigenteHasta", "Indicá hasta cuándo rige la carga manual.");
            }
            else if (manual.Vigencia != CargaManualDolarViewModel.VigenciaIndefinida)
            {
                ModelState.AddModelError("Manual.Vigencia", "Elegí la vigencia de la carga manual.");
            }

            if (ModelState.IsValid)
            {
                var resultado = await _dolar.CargarManualAsync(
                    new CargaManualDolar(manual.Compra!.Value, manual.Venta, hastaUtc, manual.Motivo!, manual.ConfirmaVariacion),
                    Usuario, cancellationToken);

                if (resultado.Exitoso)
                    return await VolverTrasCambioDeCotizacionAsync(resultado, cancellationToken);

                ModelState.AddModelError(string.Empty, resultado.Mensaje);
            }

            var modelo = await ArmarModeloAsync(null, 1, cancellationToken);
            modelo.Manual = manual;
            return View("Index_tw", modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "updaterate")]
        public async Task<IActionResult> FinalizarManual(int id, CancellationToken cancellationToken) =>
            await VolverTrasCambioDeCotizacionAsync(
                await _dolar.FinalizarManualAsync(id, Usuario, cancellationToken), cancellationToken);

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "moneda", Accion = "updaterate")]
        public async Task<IActionResult> ConfirmarRechazada(int id, CancellationToken cancellationToken) =>
            await VolverTrasCambioDeCotizacionAsync(
                await _dolar.ConfirmarRechazadaAsync(id, Usuario, cancellationToken), cancellationToken);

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
                        config.ActualizacionAutomatica, config.FuenteAutomatica, config.FrecuenciaMinutos,
                        config.HorasVigenciaDato, config.VariacionMaximaPorcentaje, config.RowVersion),
                    cancellationToken);

                if (resultado.Exitoso)
                    return Volver(resultado);

                ModelState.AddModelError(string.Empty, resultado.Mensaje);
            }

            var modelo = await ArmarModeloAsync(null, 1, cancellationToken);
            // Se conservan los valores escritos, pero con la versión actual para poder reintentar a conciencia.
            config.RowVersion = modelo.Config.RowVersion;
            ModelState.Remove("Config.RowVersion");
            modelo.Config = config;
            return View("Index_tw", modelo);
        }

        private string Usuario => User.Identity?.Name ?? "Desconocido";

        /// <summary>
        /// Con la aplicación automática habilitada, una cotización nueva se aplica en el momento y se informa junto con
        /// el resultado de la acción.
        /// </summary>
        private async Task<IActionResult> VolverTrasCambioDeCotizacionAsync(
            ResultadoOperacionDolar resultado, CancellationToken cancellationToken)
        {
            if (resultado.Exitoso
                && await _conversiones.RevaluarSiCorrespondeAsync(cancellationToken) is { } revaluacion)
            {
                resultado = revaluacion.Exitoso
                    ? ResultadoOperacionDolar.Ok($"{resultado.Mensaje} {revaluacion.Mensaje}")
                    : ResultadoOperacionDolar.Falla(
                        $"{resultado.Mensaje} Los precios no se revaluaron: {revaluacion.Mensaje}");
            }

            return Volver(resultado);
        }

        private IActionResult Volver(ResultadoOperacionDolar resultado)
        {
            TempData[resultado.Exitoso ? "Success" : "Error"] = resultado.Mensaje;
            return RedirectToAction(nameof(Index));
        }

        private async Task<ConfiguracionMonedaViewModel> ArmarModeloAsync(
            TipoDolar? tipo, int pagina, CancellationToken cancellationToken)
        {
            if (tipo.HasValue && !Enum.IsDefined(tipo.Value))
                tipo = null;

            var estado = await _dolar.ObtenerEstadoAsync(cancellationToken);
            var configuracion = estado.Configuracion;

            var vueltoDolares = _vueltoDolares is not null && _cajaDolares?.MotivoNoDisponible() is null
                ? await _vueltoDolares.ObtenerAsync(cancellationToken)
                : null;

            return new ConfiguracionMonedaViewModel
            {
                VueltoDolares = vueltoDolares,
                Estado = estado,
                FiltroTipo = tipo,
                Historial = await _dolar.ObtenerHistorialAsync(tipo, pagina, cancellationToken),
                Intentos = await _dolar.ObtenerIntentosAsync(CantidadIntentos, cancellationToken),
                Manual = new CargaManualDolarViewModel
                {
                    VigenteHasta = RedondearAMinutos(_reloj.AhoraComercial.AddHours(24))
                },
                Config = new ConfiguracionCotizacionViewModel
                {
                    ActualizacionAutomatica = configuracion.ActualizacionAutomatica,
                    FuenteAutomatica = configuracion.FuenteAutomatica,
                    FrecuenciaMinutos = configuracion.FrecuenciaMinutos,
                    HorasVigenciaDato = configuracion.HorasVigenciaDato,
                    VariacionMaximaPorcentaje = configuracion.VariacionMaximaPorcentaje,
                    RowVersion = configuracion.RowVersion
                }
            };
        }

        private static DateTime RedondearAMinutos(DateTime fecha) =>
            new(fecha.Year, fecha.Month, fecha.Day, fecha.Hour, fecha.Minute, 0);
    }
}
