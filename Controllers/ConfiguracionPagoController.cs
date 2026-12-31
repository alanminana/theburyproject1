using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;
using TheBuryProject.ViewModels.Punitorio;
using PunitorioEntity = TheBuryProject.Models.Entities.ConfiguracionPunitorio;

namespace TheBuryProject.Controllers
{
    [Authorize]
    [PermisoRequerido(Modulo = "configuracion", Accion = "view")]
    public class ConfiguracionPagoController : Controller
    {
        private readonly IConfiguracionPagoService _configuracionPagoService;
        private readonly IConfiguracionPagoGlobalAdminService _configuracionPagoGlobalAdminService;
        private readonly IClienteAptitudService _aptitudService;
        private readonly ICreditoDisponibleService _creditoDisponibleService;
        private readonly IFinancialCalculationService _financialService;
        private readonly IConfiguracionPunitorioService _configuracionPunitorioService;
        private readonly IPunitorioCalculator _punitorioCalculator;
        private readonly IRelojComercial _reloj;
        private readonly ILogger<ConfiguracionPagoController> _logger;
        private readonly IHabilitacionCreditosDolares? _habilitacionDolares;
        private readonly ICreditoPersonalConfiguracionGuardado _guardadoCreditoPersonal;

        public ConfiguracionPagoController(
            IConfiguracionPagoService configuracionPagoService,
            IConfiguracionPagoGlobalAdminService configuracionPagoGlobalAdminService,
            IClienteAptitudService aptitudService,
            ICreditoDisponibleService creditoDisponibleService,
            IConfiguracionPunitorioService configuracionPunitorioService,
            IPunitorioCalculator punitorioCalculator,
            IRelojComercial reloj,
            ILogger<ConfiguracionPagoController> logger,
            IFinancialCalculationService? financialService = null,
            IHabilitacionCreditosDolares? habilitacionDolares = null,
            ICreditoPersonalConfiguracionGuardado? guardadoCreditoPersonal = null)
        {
            _habilitacionDolares = habilitacionDolares;
            // Sin el servicio registrado (pruebas del controlador con dobles), los mismos pasos sin transacción.
            _guardadoCreditoPersonal = guardadoCreditoPersonal
                ?? new CreditoPersonalConfiguracionGuardado(null, configuracionPagoService, aptitudService, creditoDisponibleService);
            _configuracionPagoService = configuracionPagoService;
            _configuracionPagoGlobalAdminService = configuracionPagoGlobalAdminService;
            _aptitudService = aptitudService;
            _creditoDisponibleService = creditoDisponibleService;
            _configuracionPunitorioService = configuracionPunitorioService;
            _punitorioCalculator = punitorioCalculator;
            _reloj = reloj;
            _logger = logger;
            _financialService = financialService ?? new FinancialCalculationService();
        }

        #region CRUD — Index / Detalle / Crear / Editar / Eliminar

        // GET: ConfiguracionPago
        // La vista lista "Index_tw" fue retirada en el rework; el landing canónico de este
        // controller es MediosPago (así lo enlaza el menú y así redirigen todas las demás acciones).
        // Redirigir evita el HTTP 500 por vista inexistente al entrar a /ConfiguracionPago.
        public IActionResult Index()
        {
            return RedirectToAction(nameof(MediosPago));
        }

        // GET: ConfiguracionPago/MediosPago
        public async Task<IActionResult> MediosPago()
        {
            try
            {
                var modelo = await _configuracionPagoGlobalAdminService.ObtenerAdminGlobalAsync();
                return View("MediosPago_tw", modelo);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener configuracion global de pagos");
                TempData["Error"] = "No se pudieron cargar los medios de pago. Volvé a intentarlo.";
                return View("MediosPago_tw", new ConfiguracionPagoGlobalAdminViewModel());
            }
        }

        // ListarTarjetasGlobales, ObtenerTarjetaGlobal, EliminarTarjetaGlobal, GetTarjetaConfig y CalcularCuotas se retiraron
        // (CFG-UX-01): ninguna pantalla ni script las usaba —las tres primeras nacieron en 4d7822ef sin consumidor; la vista dejó
        // de eliminar tarjetas en 98951a0c, que las quita sin borrarlas; las dos últimas venían del commit inicial—. Las cuotas
        // con tarjeta de una venta se calculan en VentaApi/CalcularCuotasTarjeta.

        /// <summary>
        /// H-15: el medio Cheque (y sus tarjetas/planes) lo administra solo un SuperAdmin. Devuelve true si la operación recae
        /// sobre el medio Cheque (directamente, o por un plan/tarjeta que le pertenece) y el usuario NO es SuperAdmin.
        /// </summary>
        private async Task<bool> BloqueadaPorChequeAsync(int? medioId = null, int? planId = null, int? tarjetaId = null)
        {
            if (User.IsInRole(Roles.SuperAdmin))
                return false;

            var admin = await _configuracionPagoGlobalAdminService.ObtenerAdminGlobalAsync();
            return admin.Medios.Any(m => m.TipoPago == TipoPago.Cheque
                && ((medioId.HasValue && m.Id == medioId.Value)
                    || (planId.HasValue && m.Planes.Any(p => p.Id == planId.Value))
                    || (tarjetaId.HasValue && m.Tarjetas.Any(t => t.Id == tarjetaId.Value))));
        }

        /// <summary>
        /// El servidor rechazó una alta o edición: vuelve al mismo medio y deja lo escrito en <c>TempData["MediosBorrador"]</c>
        /// (JSON: dialogo, error, campos) para que la pantalla reabra ese diálogo sin que haya que cargarlo de nuevo.
        /// Los campos salen de ModelState porque conservan el texto tal como se escribió, aunque no haya podido convertirse.
        /// </summary>
        private IActionResult MediosPagoRechazado(string dialogo, string error, int medioId = 0)
        {
            TempData["MediosBorrador"] = JsonSerializer.Serialize(new
            {
                dialogo,
                error,
                campos = ModelState.Where(e => e.Value?.AttemptedValue != null).ToDictionary(e => e.Key, e => e.Value!.AttemptedValue)
            });
            TempData["Error"] = error;
            return RedirectToAction(nameof(MediosPago), medioId > 0 ? new { medioId } : null);
        }

        private IActionResult ChequeSoloSuperAdmin(int medioId = 0)
        {
            TempData["Error"] = "El medio Cheque (sus planes y tarjetas) solo lo administra un SuperAdmin.";
            return RedirectToAction(nameof(MediosPago), medioId > 0 ? new { medioId } : null);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> CrearTarjetaGlobal(TarjetaGlobalCommandViewModel tarjeta)
        {
            if (await BloqueadaPorChequeAsync(medioId: tarjeta.ConfiguracionPagoId))
                return ChequeSoloSuperAdmin(tarjeta.ConfiguracionPagoId);

            if (!ModelState.IsValid)
            {
                return MediosPagoRechazado("tarjeta", ObtenerPrimerErrorModelState("No se pudo crear la tarjeta."), tarjeta.ConfiguracionPagoId);
            }

            try
            {
                await _configuracionPagoGlobalAdminService.CrearTarjetaGlobalAsync(tarjeta);
                TempData["Success"] = "Tarjeta creada correctamente.";
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error al crear tarjeta global");
                return MediosPagoRechazado("tarjeta", ex.Message, tarjeta.ConfiguracionPagoId);
            }

            return RedirectToAction(nameof(MediosPago), new { medioId = tarjeta.ConfiguracionPagoId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> EditarTarjetaGlobal(int id, TarjetaGlobalCommandViewModel tarjeta)
        {
            if (await BloqueadaPorChequeAsync(medioId: tarjeta.ConfiguracionPagoId, tarjetaId: id))
                return ChequeSoloSuperAdmin(tarjeta.ConfiguracionPagoId);

            if (!ModelState.IsValid)
            {
                return MediosPagoRechazado("tarjeta", ObtenerPrimerErrorModelState("No se pudo editar la tarjeta."), tarjeta.ConfiguracionPagoId);
            }

            try
            {
                var resultado = await _configuracionPagoGlobalAdminService.ActualizarTarjetaGlobalAsync(id, tarjeta);
                TempData[resultado == null ? "Error" : "Success"] = resultado == null
                    ? "Tarjeta no encontrada."
                    : "Tarjeta actualizada correctamente.";
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error al editar tarjeta global {TarjetaId}", id);
                return MediosPagoRechazado("tarjeta", ex.Message, tarjeta.ConfiguracionPagoId);
            }

            return RedirectToAction(nameof(MediosPago), new { medioId = tarjeta.ConfiguracionPagoId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> CambiarEstadoTarjetaGlobal(int id, bool activa, int medioId = 0)
        {
            if (await BloqueadaPorChequeAsync(tarjetaId: id))
                return ChequeSoloSuperAdmin(medioId);

            try
            {
                var actualizado = await _configuracionPagoGlobalAdminService.CambiarEstadoTarjetaGlobalAsync(id, activa);
                TempData[actualizado ? "Success" : "Error"] = actualizado
                    ? (activa ? "Tarjeta activada correctamente." : "Tarjeta quitada correctamente.")
                    : "Tarjeta no encontrada.";
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                // Regla del servicio (duplicados, medio sin tarjetas): el motivo es para quien está cambiando.
                _logger.LogWarning(ex, "Error al cambiar estado de tarjeta global {TarjetaId}", id);
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cambiar estado de tarjeta global {TarjetaId}", id);
                TempData["Error"] = "Hubo un problema al guardar. Probá de nuevo en unos minutos.";
            }

            return RedirectToAction(nameof(MediosPago), medioId > 0 ? new { medioId } : null);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> CrearPlanGlobal(PlanPagoGlobalCommandViewModel plan)
        {
            if (await BloqueadaPorChequeAsync(medioId: plan.ConfiguracionPagoId))
                return ChequeSoloSuperAdmin(plan.ConfiguracionPagoId);

            if (!ModelState.IsValid)
            {
                return MediosPagoRechazado("plan", ObtenerPrimerErrorModelState("No se pudo crear el plan."), plan.ConfiguracionPagoId);
            }

            try
            {
                await _configuracionPagoGlobalAdminService.CrearPlanGlobalAsync(plan);
                TempData["Success"] = "Plan creado correctamente.";
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error al crear plan global de pago");
                return MediosPagoRechazado("plan", ex.Message, plan.ConfiguracionPagoId);
            }

            return RedirectToAction(nameof(MediosPago), new { medioId = plan.ConfiguracionPagoId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> EditarPlanGlobal(int id, PlanPagoGlobalCommandViewModel plan)
        {
            if (await BloqueadaPorChequeAsync(medioId: plan.ConfiguracionPagoId, planId: id))
                return ChequeSoloSuperAdmin(plan.ConfiguracionPagoId);

            if (!ModelState.IsValid)
            {
                return MediosPagoRechazado("plan", ObtenerPrimerErrorModelState("No se pudo editar el plan."), plan.ConfiguracionPagoId);
            }

            try
            {
                var resultado = await _configuracionPagoGlobalAdminService.ActualizarPlanGlobalAsync(id, plan);
                TempData[resultado == null ? "Error" : "Success"] = resultado == null
                    ? "Plan no encontrado."
                    : "Plan actualizado correctamente.";
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error al editar plan global de pago {PlanId}", id);
                return MediosPagoRechazado("plan", ex.Message, plan.ConfiguracionPagoId);
            }

            return RedirectToAction(nameof(MediosPago), new { medioId = plan.ConfiguracionPagoId });
        }

        /// <summary>
        /// D7: todas las cuotas de una tarjeta (o de «Todas las tarjetas», o de un medio sin tarjetas) en una ventana con un solo
        /// «Guardar». El servicio pone el signo, compara con la base y guarda todo o nada; un rechazo vuelve a abrir la ventana con lo
        /// escrito y el foco en la cuota que hay que corregir.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> EditarCuotasTarjeta(CuotasTarjetaCommandViewModel cuotas)
        {
            // El servicio solo acepta planes de ese medio y esa tarjeta: con el medio alcanza para saber si es el cheque.
            if (await BloqueadaPorChequeAsync(medioId: cuotas.ConfiguracionPagoId, tarjetaId: cuotas.ConfiguracionTarjetaId))
                return ChequeSoloSuperAdmin(cuotas.ConfiguracionPagoId);

            if (!ModelState.IsValid)
                return CuotasRechazadas(cuotas, ObtenerPrimerErrorModelState("No se pudieron guardar las cuotas."));

            try
            {
                var resultado = await _configuracionPagoGlobalAdminService.ActualizarCuotasTarjetaAsync(cuotas);
                if (!resultado.Ok)
                    return CuotasRechazadas(cuotas, resultado.Error!, resultado.PlanIdConError);

                TempData["Success"] = resultado.Cambiadas == 0
                    ? $"No había cambios: las cuotas {resultado.Alcance} siguen como estaban."
                    : $"Se guardaron las cuotas {resultado.Alcance}: {TextoUi.Cantidad(resultado.Cambiadas, "cambio")}.";
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Cuotas del medio de pago {MedioId} rechazadas", cuotas.ConfiguracionPagoId);
                return CuotasRechazadas(cuotas, ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al guardar las cuotas del medio de pago {MedioId}", cuotas.ConfiguracionPagoId);
                return CuotasRechazadas(cuotas, "No se pudieron guardar las cuotas. Volvé a intentarlo.");
            }

            return RedirectToAction(nameof(MediosPago), new { medioId = cuotas.ConfiguracionPagoId });
        }

        /// <summary>
        /// Como <see cref="MediosPagoRechazado"/>, con el plan que hay que corregir: el que dijo el servicio o, si el rechazo es del
        /// formulario («Filas[2].Porcentaje»), el de esa fila.
        /// </summary>
        private IActionResult CuotasRechazadas(CuotasTarjetaCommandViewModel cuotas, string error, int? planId = null)
        {
            if (planId is null)
            {
                var campo = ModelState.FirstOrDefault(e => e.Value?.Errors.Count > 0).Key;
                var fila = campo is null ? null : System.Text.RegularExpressions.Regex.Match(campo, @"^Filas\[(\d+)\]\.");
                if (fila is { Success: true } && int.TryParse(fila.Groups[1].Value, out var indice) && indice < cuotas.Filas.Count)
                    planId = cuotas.Filas[indice].PlanId;
            }
            if (planId is int id)
            {
                var texto = id.ToString(System.Globalization.CultureInfo.InvariantCulture);
                ModelState.SetModelValue(CuotasTarjetaUi.PlanConError, texto, texto);
            }
            return MediosPagoRechazado("cuotas", error, cuotas.ConfiguracionPagoId);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> CrearMedioPagoGlobal(MedioPagoGlobalCommandViewModel command)
        {
            if (!ModelState.IsValid)
            {
                return MediosPagoRechazado("medio", ObtenerPrimerErrorModelState("No se pudo crear el medio de pago."));
            }

            // H-15: el medio Cheque solo lo habilita un SuperAdmin y nace SIEMPRE inactivo (hasta resolver la decisión pendiente de
            // la cuota con cheque rechazado); activarlo es una acción explícita posterior.
            var esCheque = command.TipoPago == TipoPago.Cheque;
            if (esCheque && !User.IsInRole(Roles.SuperAdmin))
            {
                TempData["Error"] = "Solo un SuperAdmin puede crear el medio Cheque.";
                return RedirectToAction(nameof(MediosPago));
            }

            try
            {
                command.Activo = !esCheque && command.Activo;
                var resultado = await _configuracionPagoGlobalAdminService.AgregarMedioPagoAsync(command);
                var mensaje = resultado.Recuperado ? "Volviste a cargar el medio de pago." : "Medio de pago creado correctamente.";
                if (resultado.TarjetasQuitadas + resultado.PlanesQuitados > 0)
                    mensaje += " Sus tarjetas y cuotas anteriores están en «Quitado»: usá «Volver a usar» en las que quieras ofrecer.";
                if (esCheque)
                    mensaje += " El medio Cheque quedó desactivado: un SuperAdmin tiene que activarlo para que aparezca en las ventas.";
                TempData["Success"] = mensaje;
                return RedirectToAction(nameof(MediosPago), new { medioId = resultado.Id });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Alta de medio de pago rechazada");
                return MediosPagoRechazado("medio", ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear método de pago global");
                return MediosPagoRechazado("medio", "No se pudo guardar el medio de pago. Volvé a intentarlo.");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> EditarMedioPagoGlobal(int id, MedioPagoGlobalEditViewModel command)
        {
            if (!ModelState.IsValid)
            {
                return MediosPagoRechazado("medio", ObtenerPrimerErrorModelState("No se pudo guardar el medio de pago."), id);
            }

            var medioActual = await _configuracionPagoService.GetByIdAsync(id);
            if (medioActual?.TipoPago == TipoPago.Cheque && !User.IsInRole(Roles.SuperAdmin))
            {
                TempData["Error"] = "Solo un SuperAdmin puede modificar o activar el medio Cheque.";
                return RedirectToAction(nameof(MediosPago), new { medioId = id });
            }

            try
            {
                var actualizado = await _configuracionPagoGlobalAdminService.EditarMedioPagoAsync(id, command);
                TempData[actualizado ? "Success" : "Error"] = actualizado
                    ? "Medio de pago actualizado correctamente."
                    : "Medio de pago no encontrado.";
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Edición del método de pago {MedioId} rechazada", id);
                return MediosPagoRechazado("medio", ex.Message, id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al editar método de pago {MedioId}", id);
                return MediosPagoRechazado("medio", "No se pudo guardar el medio de pago. Volvé a intentarlo.", id);
            }

            return RedirectToAction(nameof(MediosPago), new { medioId = id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> EliminarMedioPagoGlobal(int id)
        {
            if (await BloqueadaPorChequeAsync(medioId: id))
                return ChequeSoloSuperAdmin(id);

            try
            {
                var eliminado = await _configuracionPagoGlobalAdminService.EliminarMedioPagoAsync(id);
                TempData[eliminado ? "Success" : "Error"] = eliminado
                    ? "Medio de pago eliminado. Si hace falta, se vuelve a cargar con «Agregar medio»."
                    : "Medio de pago no encontrado.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar método de pago {MedioId}", id);
                TempData["Error"] = "No se pudo eliminar el medio de pago. Volvé a intentarlo.";
            }

            return RedirectToAction(nameof(MediosPago));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> CambiarEstadoPlanGlobal(int id, bool activo, int medioId = 0)
        {
            if (await BloqueadaPorChequeAsync(planId: id))
                return ChequeSoloSuperAdmin(medioId);

            try
            {
                var actualizado = await _configuracionPagoGlobalAdminService.CambiarEstadoPlanGlobalAsync(id, activo);
                TempData[actualizado ? "Success" : "Error"] = actualizado
                    ? (activo ? "Plan activado correctamente." : "Plan quitado correctamente.")
                    : "Plan no encontrado.";
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                // Regla del servicio (duplicados, medio sin tarjetas): el motivo es para quien está cambiando.
                _logger.LogWarning(ex, "Error al cambiar estado del plan global de pago {PlanId}", id);
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cambiar estado del plan global de pago {PlanId}", id);
                TempData["Error"] = "Hubo un problema al guardar. Probá de nuevo en unos minutos.";
            }

            return RedirectToAction(nameof(MediosPago), medioId > 0 ? new { medioId } : null);
        }

        // Details / Create / Edit / Delete de ConfiguracionPago se retiraron: sus vistas (*_tw) ya no existen y la
        // configuración se administra desde MediosPago y CreditoPersonal (FUN-D-001).

        #endregion

        private string ObtenerPrimerErrorModelState(string fallback)
        {
            return ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault(e => !string.IsNullOrWhiteSpace(e))
                ?? fallback;
        }

        #region Crédito personal — Perfiles y configuración

        [HttpGet]
        public async Task<IActionResult> CreditoPersonal(string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);
            var modelo = await ConstruirCreditoPersonalConfigAsync();
            return View("CreditoPersonal_tw", modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> CreditoPersonal(
            CreditoPersonalConfigViewModel config,
            string? nuevoPerfilNombre,
            string? nuevoPerfilDescripcion,
            decimal? nuevoPerfilTasaMensual,
            [TheBuryProject.Validation.MontoSinAmbiguedad] decimal? nuevoPerfilGastosAdministrativos,
            int? nuevoPerfilMinCuotas,
            int? nuevoPerfilMaxCuotas,
            bool nuevoPerfilActivo = true,
            int? nuevoPerfilOrden = null,
            int? nuevaCuotaCantidad = null,
            decimal? nuevaCuotaTasaMensual = null,
            bool nuevaCuotaActivo = true,
            int? nuevaCuotaOrden = null,
            string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);
            config.ScoringThresholds = null;
            config.MontosPorPuntaje = new List<MontoPorPuntajeCreditoViewModel>();

            // Los cupos por puntaje los administra clientes.managecreditlimits (mismo permiso que Clientes → Límites por
            // puntaje): con solo configuracion.update se descarta la grilla enviada y rigen los valores guardados.
            if (!User.TienePermiso("clientes", "managecreditlimits"))
            {
                config.LimitesPorPuntaje = new List<ClienteCreditoLimiteItemViewModel>();
                // El binder admite el campo sin prefijo y con el nombre del parámetro ("config."), sin distinguir mayúsculas.
                ModelState.ClearValidationState(nameof(config.LimitesPorPuntaje));
                var prefijos = new[] { nameof(config.LimitesPorPuntaje), $"config.{nameof(config.LimitesPorPuntaje)}" };
                foreach (var clave in ModelState.Keys.Where(k => prefijos.Any(p => k.StartsWith(p, StringComparison.OrdinalIgnoreCase))).ToList())
                    ModelState.Remove(clave);
            }

            if (config.DefaultsGlobales == null)
            {
                ModelState.AddModelError(nameof(config.DefaultsGlobales), "Debe indicar los valores globales.");
            }
            else if (config.DefaultsGlobales.MaxCuotas < config.DefaultsGlobales.MinCuotas)
            {
                ModelState.AddModelError("DefaultsGlobales.MaxCuotas", "El máximo global debe ser mayor o igual al mínimo.");
            }

            if (config.ScoringThresholds != null)
            {
                var sc = config.ScoringThresholds;

                if (sc.PuntajeMinimoParaAprobacion <= sc.PuntajeMinimoParaAnalisis)
                    ModelState.AddModelError(
                        "ScoringThresholds.PuntajeMinimoParaAprobacion",
                        "El umbral de aprobación debe ser mayor al umbral de análisis.");

                if (sc.PuntajeRiesgoMinimo >= sc.PuntajeRiesgoMedio)
                    ModelState.AddModelError(
                        "ScoringThresholds.PuntajeRiesgoMedio",
                        "El puntaje de riesgo medio debe ser mayor al mínimo.");

                if (sc.PuntajeRiesgoMedio >= sc.PuntajeRiesgoExcelente)
                    ModelState.AddModelError(
                        "ScoringThresholds.PuntajeRiesgoExcelente",
                        "El puntaje de riesgo excelente debe ser mayor al medio.");

                if (sc.UmbralCuotaIngresoBajo >= sc.RelacionCuotaIngresoMax)
                    ModelState.AddModelError(
                        "ScoringThresholds.RelacionCuotaIngresoMax",
                        "La relación cuota/ingreso máxima debe ser mayor al umbral bajo.");

                if (sc.RelacionCuotaIngresoMax >= sc.UmbralCuotaIngresoAlto)
                    ModelState.AddModelError(
                        "ScoringThresholds.UmbralCuotaIngresoAlto",
                        "El umbral alto de cuota/ingreso debe ser mayor a la relación máxima.");
            }

            if (config.SemaforoFinanciero != null)
            {
                var sf = config.SemaforoFinanciero;

                if (sf.RatioVerdeMax >= sf.RatioAmarilloMax)
                    ModelState.AddModelError(
                        "SemaforoFinanciero.RatioAmarilloMax",
                        "El porcentaje del amarillo tiene que ser mayor que el del verde.");
            }

            config.Perfiles = (config.Perfiles ?? new List<PerfilCreditoViewModel>())
                .Where(p => p.Id > 0 || !string.IsNullOrWhiteSpace(p.Nombre))
                .ToList();

            foreach (var perfil in config.Perfiles)
            {
                if (string.IsNullOrWhiteSpace(perfil.Nombre))
                {
                    ModelState.AddModelError(nameof(config.Perfiles), "Los perfiles existentes deben tener nombre.");
                }

                if (perfil.MaxCuotas < perfil.MinCuotas)
                {
                    ModelState.AddModelError(nameof(config.Perfiles), $"El perfil '{perfil.Nombre}' tiene máximo menor al mínimo.");
                }
            }

            if (!string.IsNullOrWhiteSpace(nuevoPerfilNombre))
            {
                var minNuevo = nuevoPerfilMinCuotas ?? 1;
                var maxNuevo = nuevoPerfilMaxCuotas ?? 24;
                if (maxNuevo < minNuevo)
                {
                    ModelState.AddModelError("nuevoPerfilMaxCuotas", "El máximo del nuevo perfil debe ser mayor o igual al mínimo.");
                }

                config.Perfiles.Add(new PerfilCreditoViewModel
                {
                    Nombre = nuevoPerfilNombre.Trim(),
                    Descripcion = nuevoPerfilDescripcion,
                    TasaMensual = nuevoPerfilTasaMensual ?? 0m,
                    GastosAdministrativos = nuevoPerfilGastosAdministrativos ?? 0m,
                    MinCuotas = minNuevo,
                    MaxCuotas = maxNuevo,
                    Activo = nuevoPerfilActivo,
                    Orden = nuevoPerfilOrden ?? 0
                });
            }

            config.CuotasCreditoPersonal = (config.CuotasCreditoPersonal ?? new List<CuotaCreditoPersonalViewModel>())
                .Where(c => c.Id > 0 || c.CantidadCuotas > 0)
                .ToList();

            if (nuevaCuotaCantidad.HasValue && nuevaCuotaCantidad.Value > 0)
            {
                config.CuotasCreditoPersonal.Add(new CuotaCreditoPersonalViewModel
                {
                    CantidadCuotas = nuevaCuotaCantidad.Value,
                    TasaMensual = nuevaCuotaTasaMensual, // vacio = null: hereda el recargo global legacy al resolverse contra una venta
                    Activo = nuevaCuotaActivo,
                    Orden = nuevaCuotaOrden ?? nuevaCuotaCantidad.Value
                });
            }

            if (config.CuotasCreditoPersonal.Count > 0)
            {
                var cuotasEnviadas = config.CuotasCreditoPersonal.Select(c => c.CantidadCuotas).ToList();
                var duplicadasCuotas = cuotasEnviadas.GroupBy(c => c).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
                if (duplicadasCuotas.Any())
                    ModelState.AddModelError(nameof(config.CuotasCreditoPersonal), $"Hay más de un plan con la misma cantidad de cuotas: {string.Join(", ", duplicadasCuotas)}.");

                var fueraDeRangoCuotas = cuotasEnviadas.Where(c => c < 1 || c > 120).ToList();
                if (fueraDeRangoCuotas.Any())
                    ModelState.AddModelError(nameof(config.CuotasCreditoPersonal), $"Cantidades de cuotas fuera de rango 1–120: {string.Join(", ", fueraDeRangoCuotas)}.");

                if (config.CuotasCreditoPersonal.Any(c => c.TasaMensual < 0))
                    ModelState.AddModelError(nameof(config.CuotasCreditoPersonal), "Las tasas mensuales por cuota no pueden ser negativas.");

                // Un plan activo puede guardarse sin recargo explicito: hereda el recargo global
                // legacy al resolverse contra una venta (ver ConfiguracionPagoService.
                // ResolverPlanesCreditoPersonalAsync). No hay gate temprano que lo rechace acá.

                // CSR-ML5 — gate temprano (antes de guardar nada): misma regla pura que valida la
                // persistencia (ConfiguracionCreditoPersonalCuotaSinRecargoRules.Validar, ya usada
                // por GuardarCuotasSinRecargoCreditoPersonalAsync), evaluada contra el estado que
                // ESTA request está por guardar (CantidadCuotas/TasaMensual posteados, no los ya
                // persistidos). Un payload manipulado (numero fuera de [1, CantidadCuotas],
                // duplicado, o la totalidad marcada con un recargo > 0) nunca llega a tocar la
                // base de datos: ni este plan ni el resto de la configuracion de esta misma
                // request se guardan.
                // Un plan sin TasaMensual propia va a heredar el recargo global legacy al resolverse
                // (ver ResolverPlanesCreditoPersonalAsync): la regla de "no marcar todas sin recargo
                // con un recargo > 0" debe validarse contra ese porcentaje EFECTIVO, no contra el
                // valor crudo (posiblemente null) que se está por guardar.
                var legacyTasaGlobalPreview = await _configuracionPagoService.ObtenerTasaInteresMensualCreditoPersonalAsync();
                foreach (var cuota in config.CuotasCreditoPersonal)
                {
                    var tasaEfectiva = cuota.TasaMensual ?? legacyTasaGlobalPreview;
                    var erroresSinRecargo = ConfiguracionCreditoPersonalCuotaSinRecargoRules.Validar(
                        cuota.CantidadCuotas, tasaEfectiva, cuota.CuotasSinRecargo);
                    foreach (var err in erroresSinRecargo)
                        ModelState.AddModelError(
                            nameof(config.CuotasCreditoPersonal),
                            $"Cuotas sin recargo del plan de {cuota.CantidadCuotas} cuotas: {err}");
                }
            }

            ValidarLimitesPorPuntaje(config);

            // Validar tabla montos por puntaje
            if (config.MontosPorPuntaje != null && config.MontosPorPuntaje.Count > 0)
            {
                var puntajesEnviados = config.MontosPorPuntaje.Select(m => m.Puntaje).ToList();
                var duplicados = puntajesEnviados.GroupBy(p => p).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
                if (duplicados.Any())
                    ModelState.AddModelError(nameof(config.MontosPorPuntaje), $"Puntajes duplicados: {string.Join(", ", duplicados)}.");

                var fueraRango = puntajesEnviados.Where(p => p < 0 || p > 10).ToList();
                if (fueraRango.Any())
                    ModelState.AddModelError(nameof(config.MontosPorPuntaje), $"Puntajes fuera de rango 0–10: {string.Join(", ", fueraRango)}.");

                if (config.MontosPorPuntaje.Any(m => m.MontoMaximoFinanciable < 0))
                    ModelState.AddModelError(nameof(config.MontosPorPuntaje), "Los montos no pueden ser negativos.");
            }

            if (!ModelState.IsValid)
            {
                await PrepararCreditoPersonalConfigParaVistaAsync(config);
                return View("CreditoPersonal_tw", config);
            }

            // Todo o nada (DF-4): si un paso se rechaza, no queda guardado ninguno y la pantalla vuelve con lo escrito.
            var rechazoGuardado = await _guardadoCreditoPersonal.GuardarAsync(config, User.Identity?.Name ?? "sistema");
            if (rechazoGuardado != null)
            {
                foreach (var err in rechazoGuardado.Errores)
                    ModelState.AddModelError(rechazoGuardado.Campo, err);
                await PrepararCreditoPersonalConfigParaVistaAsync(config);
                return View("CreditoPersonal_tw", config);
            }

            TempData["Success"] = "Configuración de crédito personal guardada correctamente.";

            var safeReturnUrl = Url.GetSafeReturnUrl(returnUrl);
            if (!string.IsNullOrWhiteSpace(safeReturnUrl))
                return Redirect(safeReturnUrl);

            return RedirectToAction(nameof(CreditoPersonal));
        }

        /// <summary>
        /// «Agregar un plan»: guarda solo el plan nuevo (U-R13). Antes enviaba la pantalla entera y un dato para corregir en otra
        /// sección impedía agregarlo. Un rechazo vuelve a la pantalla con la ventana abierta y lo escrito.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> AgregarPlanCreditoPersonal(
            int? nuevaCuotaCantidad,
            decimal? nuevaCuotaTasaMensual,
            bool nuevaCuotaActivo = true,
            int? nuevaCuotaOrden = null,
            string? returnUrl = null)
        {
            if (nuevaCuotaCantidad is not (>= 1 and <= 120))
                ModelState.AddModelError(nameof(nuevaCuotaCantidad), "Escribí una cantidad de cuotas entre 1 y 120.");
            if (nuevaCuotaTasaMensual < 0)
                ModelState.AddModelError(nameof(nuevaCuotaTasaMensual), "El recargo no puede ser negativo.");

            if (ModelState.IsValid)
            {
                var rechazo = await _guardadoCreditoPersonal.AgregarPlanAsync(new CuotaCreditoPersonalViewModel
                {
                    CantidadCuotas = nuevaCuotaCantidad!.Value,
                    TasaMensual = nuevaCuotaTasaMensual, // vacío = null: usa el recargo general
                    Activo = nuevaCuotaActivo,
                    Orden = nuevaCuotaOrden ?? nuevaCuotaCantidad.Value
                }, User.Identity?.Name ?? "sistema");
                if (rechazo == null)
                {
                    TempData["Success"] = $"Se agregó el plan de {nuevaCuotaCantidad} cuota{(nuevaCuotaCantidad == 1 ? "" : "s")}.";
                    return RedirectToAction(nameof(CreditoPersonal), null, new { returnUrl = Url.GetSafeReturnUrl(returnUrl) }, "s2");
                }

                foreach (var err in rechazo.Errores)
                    ModelState.AddModelError(rechazo.Campo, err);
            }

            return await DevolverAltaRechazadaAsync(returnUrl);
        }

        /// <summary>«Agregar un perfil»: guarda solo el perfil nuevo (U-R13), como «Agregar un plan».</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> AgregarPerfilCreditoPersonal(
            string? nuevoPerfilNombre,
            string? nuevoPerfilDescripcion,
            decimal? nuevoPerfilTasaMensual,
            [TheBuryProject.Validation.MontoSinAmbiguedad] decimal? nuevoPerfilGastosAdministrativos,
            int? nuevoPerfilMinCuotas,
            int? nuevoPerfilMaxCuotas,
            bool nuevoPerfilActivo = true,
            int? nuevoPerfilOrden = null,
            string? returnUrl = null)
        {
            var minimo = nuevoPerfilMinCuotas ?? 1;
            var maximo = nuevoPerfilMaxCuotas ?? 24;
            if (string.IsNullOrWhiteSpace(nuevoPerfilNombre))
                ModelState.AddModelError(nameof(nuevoPerfilNombre), "Escribí el nombre del perfil.");
            if (maximo < minimo)
                ModelState.AddModelError(nameof(nuevoPerfilMaxCuotas), "El máximo del nuevo perfil debe ser mayor o igual al mínimo.");

            if (ModelState.IsValid)
            {
                var rechazo = await _guardadoCreditoPersonal.AgregarPerfilAsync(new PerfilCreditoViewModel
                {
                    Nombre = nuevoPerfilNombre!.Trim(),
                    Descripcion = nuevoPerfilDescripcion,
                    TasaMensual = nuevoPerfilTasaMensual ?? 0m,
                    GastosAdministrativos = nuevoPerfilGastosAdministrativos ?? 0m,
                    MinCuotas = minimo,
                    MaxCuotas = maximo,
                    Activo = nuevoPerfilActivo,
                    Orden = nuevoPerfilOrden ?? 0
                });
                if (rechazo == null)
                {
                    TempData["Success"] = $"Se agregó el perfil «{nuevoPerfilNombre.Trim()}».";
                    return RedirectToAction(nameof(CreditoPersonal), null, new { returnUrl = Url.GetSafeReturnUrl(returnUrl) }, "s4");
                }

                foreach (var err in rechazo.Errores)
                    ModelState.AddModelError(rechazo.Campo, err);
            }

            return await DevolverAltaRechazadaAsync(returnUrl);
        }

        // La pantalla vuelve con lo guardado y la ventana del alta abierta con lo escrito (la vista la abre por los valores
        // que quedan en ModelState).
        private async Task<IActionResult> DevolverAltaRechazadaAsync(string? returnUrl)
        {
            ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);
            return View("CreditoPersonal_tw", await ConstruirCreditoPersonalConfigAsync());
        }

        /// <summary>
        /// Vista previa de recargo TOTAL para la sección "Config financiera base" (#s2), sobre
        /// un monto de referencia ilustrativo. Reutiliza el mismo cálculo canónico que la
        /// persistencia (<see cref="IFinancialCalculationService.SimularPlanCredito"/>): no
        /// implementa una fórmula independiente, no persiste nada y no es autoridad para
        /// guardar (el guardado real vuelve a validar el porcentaje server-side).
        /// </summary>
        [HttpGet]
        public IActionResult PreviewRecargoCreditoPersonal(int cuotas, decimal porcentajeRecargoTotal)
        {
            const decimal montoReferencia = 100_000m;

            if (cuotas < 1)
                return BadRequest(new { error = "La cantidad de cuotas debe ser al menos 1." });

            if (porcentajeRecargoTotal < 0)
                return BadRequest(new { error = "El porcentaje de recargo no puede ser negativo." });

            var resultado = _financialService.SimularPlanCredito(
                montoReferencia, 0m, cuotas, porcentajeRecargoTotal, 0m, RelojComercial.Sistema.InicioDiaComercial.AddMonths(1));

            return Json(new
            {
                montoReferencia,
                saldoAFinanciar = resultado.MontoFinanciado,
                recargoTotal = resultado.InteresTotal,
                totalFinanciado = resultado.TotalAPagar,
                cuotaEstimada = resultado.CuotaEstimada,
                // Vector exacto de cuotas (misma fuente que persiste el guardado real): el
                // front no debe reconstruir la ultima cuota multiplicando cuotaEstimada por
                // la cantidad, porque esa multiplicacion no cierra contra totalFinanciado
                // cuando el residuo de redondeo no es exactamente divisible entre cuotas.
                cuotas = resultado.Cuotas.Select(c => new { numero = c.NumeroCuota, total = c.Total }).ToList()
            });
        }

        #region Punitorios por mora — PUN-ML8

        /// <summary>
        /// Crea una nueva versión de <see cref="PunitorioEntity"/> (append-only, PUN-ML3). Acción y
        /// permiso distintos de <see cref="CreditoPersonal(CreditoPersonalConfigViewModel, string?, string?, decimal?, decimal?, int?, int?, bool, int?, int?, decimal?, bool, int?, string?)"/>:
        /// gestionar punitorios no implica poder editar el resto de la configuración de crédito
        /// personal. <see cref="ConfiguracionPunitorioComando.ProrrateoDiario"/>,
        /// <see cref="ConfiguracionPunitorioComando.AplicacionRetroactiva"/> y
        /// <see cref="ConfiguracionPunitorioComando.AutorizadoParaRetroactivo"/> nunca se leen del
        /// formulario: se derivan/resuelven acá, server-side.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "managepunitorio")]
        // Gestionar implica poder ver: sin "viewpunitorio" la pestaña s7 no se renderiza en el
        // re-render tras un error de validación, y el usuario perdería el mensaje de error.
        [PermisoRequerido(Modulo = "configuracion", Accion = "viewpunitorio")]
        // La vista arma los name="" de los inputs relativos al modelo de PAGINA completo
        // (Punitorios.CrearForm.*, vía asp-for="Punitorios!.CrearForm.X" en CreditoPersonal_tw),
        // no al nombre de este parámetro. Sin este prefijo explícito, el binder nunca encuentra
        // ninguna clave coincidente y "form" queda con los valores por defecto del tipo — la
        // creación de versiones fallaba en silencio (sin fila persistida, sin error visible)
        // para toda request real del navegador, aunque los tests unitarios/HTTP que construyen
        // el ViewModel en código o postean con claves sin prefijo pasaban igual.
        public async Task<IActionResult> CrearVersionPunitorio(
            [Bind(Prefix = "Punitorios.CrearForm")] CrearConfiguracionPunitorioViewModel form,
            string? returnUrl)
        {
            ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);

            var hoy = _reloj.HoyComercial;
            var esRetroactiva = form.VigenteDesde.HasValue && form.VigenteDesde.Value < hoy;
            var autorizadoRetroactivo = User.TienePermiso("configuracion", "retroactivepunitorio");

            if (esRetroactiva)
            {
                if (string.IsNullOrWhiteSpace(form.MotivoCambio))
                    ModelState.AddModelError(nameof(form.MotivoCambio), "Una vigencia retroactiva requiere motivo.");

                if (!autorizadoRetroactivo)
                    ModelState.AddModelError(nameof(form.VigenteDesde), "La fecha elegida es retroactiva y requiere permiso administrativo específico.");
            }

            // 4.7: la configuración de punitorios en dólares la gobierna el mismo permiso que la de pesos (configuracion.managepunitorio).

            if (ModelState.IsValid)
            {
                try
                {
                    var comando = new ConfiguracionPunitorioComando
                    {
                        Moneda = form.Moneda,
                        Porcentaje = form.Porcentaje,
                        PeriodoDias = form.PeriodoDias,
                        DiasGracia = form.DiasGracia,
                        ProrrateoDiario = true,
                        AplicacionRetroactiva = esRetroactiva,
                        VigenteDesde = form.VigenteDesde!.Value,
                        Activa = form.Activa,
                        MotivoCambio = string.IsNullOrWhiteSpace(form.MotivoCambio) ? null : form.MotivoCambio.Trim(),
                        AutorizadoParaRetroactivo = esRetroactiva && autorizadoRetroactivo
                    };

                    await _configuracionPunitorioService.CrearNuevaVersionAsync(comando);

                    TempData["Success"] = form.Moneda == ModalidadCredito.Dolares
                        ? "Se guardó el nuevo recargo por atraso de los créditos en dólares."
                        : "Se guardó el nuevo recargo por atraso.";

                    var safeReturnUrl = Url.GetSafeReturnUrl(returnUrl);
                    var destino = string.IsNullOrWhiteSpace(safeReturnUrl)
                        ? Url.Action(nameof(CreditoPersonal))
                        : safeReturnUrl;

                    return Redirect($"{destino}#s7");
                }
                catch (ConfiguracionPunitorioRechazadaException ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error al crear una nueva versión de punitorios");
                    ModelState.AddModelError(string.Empty, "Error inesperado al crear la nueva versión. Intentá nuevamente.");
                }
            }

            var config = await ConstruirCreditoPersonalConfigAsync();
            config.Punitorios!.CrearForm = form;
            ViewData["ActiveSection"] = "s7";
            return View("CreditoPersonal_tw", config);
        }

        /// <summary>
        /// Vista previa NO autoritativa del punitorio sobre una deuda de referencia, reutilizando el
        /// mismo <see cref="IPunitorioCalculator"/> puro que usa la persistencia real (PUN-ML4/ML5).
        /// No persiste nada, no depende de <c>Credito.TasaInteres</c>, no reimplementa la fórmula.
        /// </summary>
        [HttpGet]
        [PermisoRequerido(Modulo = "configuracion", Accion = "viewpunitorio")]
        public IActionResult PreviewPunitorio(decimal porcentaje, int periodoDias, int diasGracia)
        {
            if (periodoDias < 1)
                return BadRequest(new { error = "El período debe ser de al menos 1 día." });
            if (porcentaje < 0)
                return BadRequest(new { error = "El porcentaje no puede ser negativo." });
            if (diasGracia < 0)
                return BadRequest(new { error = "Los días de gracia no pueden ser negativos." });

            const decimal montoReferencia = 100_000m;
            var vencimiento = _reloj.HoyComercial;

            var configuracion = new ConfiguracionPunitorioEntrada
            {
                Id = 0,
                VigenteDesde = vencimiento,
                Porcentaje = porcentaje,
                PeriodoDias = periodoDias,
                DiasGracia = diasGracia,
                ProrrateoDiario = true,
                Activa = true
            };

            PunitorioPreviewPuntoViewModel Punto(string etiqueta, int dias)
            {
                var resultado = _punitorioCalculator.Calcular(new PunitorioCalculoEntrada
                {
                    MontoOriginalCuota = montoReferencia,
                    FechaVencimiento = vencimiento,
                    FechaCalculo = vencimiento.AddDays(dias),
                    Configuraciones = new[] { configuracion }
                });

                return new PunitorioPreviewPuntoViewModel
                {
                    Etiqueta = etiqueta,
                    Dias = dias,
                    Estado = resultado.EstadoResultado.ToString(),
                    Importe = resultado.PunitorioRedondeado
                };
            }

            var puntos = new List<PunitorioPreviewPuntoViewModel>
            {
                Punto($"A los {diasGracia} día(s) (dentro de gracia)", diasGracia),
                Punto("Primer día posterior a la gracia", diasGracia + 1),
                Punto($"A los {periodoDias} día(s)", periodoDias),
                Punto($"A los {periodoDias * 2} día(s)", periodoDias * 2)
            };

            return Json(new PunitorioPreviewViewModel { MontoReferencia = montoReferencia, Puntos = puntos });
        }

        private async Task<ConfiguracionPunitorioPageViewModel> ConstruirPunitorioPageAsync()
        {
            var pesos = await ConstruirPunitorioPageAsync(ModalidadCredito.PesosFijos);
            pesos.Dolares = await ConstruirPunitorioPageAsync(ModalidadCredito.Dolares);
            return pesos;
        }

        private async Task<ConfiguracionPunitorioPageViewModel> ConstruirPunitorioPageAsync(ModalidadCredito moneda)
        {
            var hoy = _reloj.HoyComercial;
            var vigente = await _configuracionPunitorioService.ObtenerVigenteAsync(hoy, moneda);
            var historialEntidades = await _configuracionPunitorioService.ListarHistorialAsync(moneda);
            var vigenteId = vigente.Configuracion?.Id;

            var historial = historialEntidades
                .Select(c => ConstruirVersionViewModel(c, hoy, vigenteId))
                .ToList();

            var proxima = historial
                .Where(v => v.EsFutura)
                .OrderBy(v => v.VigenteDesde)
                .FirstOrDefault();

            var actual = new ConfiguracionPunitorioActualViewModel
            {
                TieneConfiguracion = vigente.Estado != EstadoConfiguracionPunitorio.Ausente,
                EsActiva = vigente.Estado == EstadoConfiguracionPunitorio.Activa && vigente.Configuracion!.Porcentaje > 0m,
                EsInactiva = vigente.Estado == EstadoConfiguracionPunitorio.Inactiva,
                EsCero = vigente.Estado == EstadoConfiguracionPunitorio.Activa && vigente.Configuracion?.Porcentaje == 0m,
                VigenteDesde = vigente.Configuracion?.VigenteDesde,
                Porcentaje = vigente.Configuracion?.Porcentaje,
                PeriodoDias = vigente.Configuracion?.PeriodoDias,
                DiasGracia = vigente.Configuracion?.DiasGracia,
                ProximaVersion = proxima,
                ReglaTexto = ConstruirReglaTexto(vigente)
            };

            (actual.EstadoTexto, actual.EstadoBadgeClass) = vigente.Estado switch
            {
                EstadoConfiguracionPunitorio.Inactiva => ("Inactivo", "badge-erp badge-erp-warning"),
                EstadoConfiguracionPunitorio.Activa when vigente.Configuracion!.Porcentaje == 0m => ("Activo al 0%", "badge-erp badge-erp-info"),
                EstadoConfiguracionPunitorio.Activa => ("Activo", "badge-erp badge-erp-success"),
                _ => ("Sin configuración", "badge-erp")
            };

            return new ConfiguracionPunitorioPageViewModel
            {
                Actual = actual,
                Historial = historial,
                CrearForm = new CrearConfiguracionPunitorioViewModel { Moneda = moneda },
                HoyComercial = hoy
            };
        }

        private static ConfiguracionPunitorioVersionViewModel ConstruirVersionViewModel(
            PunitorioEntity c, DateOnly hoy, int? vigenteId) => new()
        {
            Id = c.Id,
            VigenteDesde = c.VigenteDesde,
            Activa = c.Activa,
            Porcentaje = c.Porcentaje,
            PeriodoDias = c.PeriodoDias,
            DiasGracia = c.DiasGracia,
            MotivoCambio = c.MotivoCambio,
            EsRetroactiva = c.AplicacionRetroactiva,
            CreatedBy = c.CreatedBy,
            CreatedAt = c.CreatedAt,
            EsVigenteHoy = vigenteId.HasValue && c.Id == vigenteId.Value,
            EsFutura = c.VigenteDesde > hoy
        };

        private static string ConstruirReglaTexto(ConfiguracionPunitorioVigente vigente)
        {
            if (vigente.Estado == EstadoConfiguracionPunitorio.Ausente || vigente.Configuracion is null)
                return "No existe una regla de punitorios aplicable para hoy. No se pueden aplicar nuevos punitorios.";

            var c = vigente.Configuracion;

            if (vigente.Estado == EstadoConfiguracionPunitorio.Inactiva)
                return $"La configuración existe, pero el cobro de nuevos punitorios está desactivado desde {c.VigenteDesde:dd/MM/yyyy}.";

            if (c.Porcentaje == 0m)
                return "La regla está activa con una tasa de 0%. El cálculo es válido, pero no genera importe.";

            return $"Se aplica un {c.Porcentaje.ToString("0.##")}% cada {c.PeriodoDias} día(s), prorrateado diariamente. " +
                   $"Durante los primeros {c.DiasGracia} día(s) posteriores al vencimiento no se cobra. " +
                   "Al superar la gracia solo devengan los días posteriores a ella (gracia real, sin retroactividad).";
        }

        #endregion

        #region Crédito personal — Créditos en dólares (sección s8)

        // Tanda de permisos de dólares (D-2): la habilitación global, la de cada plan y las condiciones en dólares viven en Crédito personal y
        // las gobierna configuracion.update, el mismo permiso que el resto de la pantalla. El servicio vuelve a verificarlo, pide motivo y audita.
        // Reemplaza a la página retirada /Configuracion/CreditosDolares (A10).

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = PermisoCreditosDolares.ModuloConfigurar, Accion = PermisoCreditosDolares.AccionConfigurar)]
        public Task<IActionResult> CreditosDolaresGlobal(bool habilitar, string? motivo, string? returnUrl, CancellationToken cancellationToken) =>
            EjecutarCreditosDolaresAsync(h => h.CambiarGlobalAsync(habilitar, motivo ?? string.Empty, cancellationToken),
                habilitar ? "Créditos en dólares habilitados para otorgar." : "Créditos en dólares deshabilitados para otorgar: los ya otorgados se siguen cobrando.",
                returnUrl);

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = PermisoCreditosDolares.ModuloConfigurar, Accion = PermisoCreditosDolares.AccionConfigurar)]
        public Task<IActionResult> CreditosDolaresPlan(int id, bool permiteDolares, string? motivo, string? returnUrl, CancellationToken cancellationToken) =>
            EjecutarCreditosDolaresAsync(h => h.CambiarPlanAsync(id, permiteDolares, motivo ?? string.Empty, cancellationToken),
                permiteDolares ? "El plan ahora admite créditos en dólares." : "El plan ya no admite créditos en dólares nuevos.",
                returnUrl);

        /// <summary>
        /// Tasa y gastos de los créditos en dólares de un plan. Los importes llegan como texto (punto o coma decimal) y se interpretan acá,
        /// sin depender de la cultura del pedido. Vacío = sin configurar (tasa) o sin gastos.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = PermisoCreditosDolares.ModuloConfigurar, Accion = PermisoCreditosDolares.AccionConfigurar)]
        public Task<IActionResult> CreditosDolaresCondiciones(int id, string? tasaMensualUsd, string? gastosAdministrativosDolares, bool financiarGastos,
            string? motivo, string? returnUrl, CancellationToken cancellationToken)
        {
            if (!IntentarLeerImporte(tasaMensualUsd, out var tasa) || !IntentarLeerImporte(gastosAdministrativosDolares, out var gastos))
            {
                TempData["Error"] = "Revisá los importes: usá números con hasta 4 decimales en la tasa y 2 en los gastos.";
                return Task.FromResult(VolverACreditosDolares(returnUrl));
            }
            return EjecutarCreditosDolaresAsync(h => h.CambiarCondicionesPlanAsync(id, tasa, gastos, financiarGastos, motivo ?? string.Empty, cancellationToken),
                "Condiciones en dólares del plan guardadas. Los créditos ya otorgados conservan las suyas.", returnUrl);
        }

        /// <summary>Vacío = null (sin configurar). Mismo contrato de separadores que el resto del ERP (<see cref="DecimalParsingHelper"/>).</summary>
        internal static bool IntentarLeerImporte(string? texto, out decimal? valor)
        {
            valor = null;
            if (string.IsNullOrWhiteSpace(texto))
                return true;
            if (!DecimalParsingHelper.TryParseFlexibleDecimal(texto.Replace(" ", string.Empty), out var leido, allowMixedSeparators: true))
                return false;
            valor = leido;
            return true;
        }

        private async Task<IActionResult> EjecutarCreditosDolaresAsync(Func<IHabilitacionCreditosDolares, Task> cambio, string exito, string? returnUrl)
        {
            if (_habilitacionDolares is null)
            {
                TempData["Error"] = PermisosDolares.MotivoNoDisponible;
                return VolverACreditosDolares(returnUrl);
            }
            try
            {
                await cambio(_habilitacionDolares);
                TempData["Success"] = exito;
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException or InvalidOperationException)
            {
                TempData["Error"] = ex.Message;
            }
            return VolverACreditosDolares(returnUrl);
        }

        private IActionResult VolverACreditosDolares(string? returnUrl)
        {
            var seguro = Url.GetSafeReturnUrl(returnUrl);
            var destino = Url.Action(nameof(CreditoPersonal), string.IsNullOrWhiteSpace(seguro) ? null : new { returnUrl = seguro }) ?? "/ConfiguracionPago/CreditoPersonal";
            return Redirect($"{destino}#s8");
        }

        #endregion

        private async Task<CreditoPersonalConfigViewModel> ConstruirCreditoPersonalConfigAsync()
        {
            var configuraciones = await _configuracionPagoService.GetAllAsync();
            var creditoPersonal = configuraciones
                .FirstOrDefault(c => c.TipoPago == TipoPago.CreditoPersonal);

            var perfiles = await _configuracionPagoService.GetPerfilesCreditoAsync();
            var semaforo = await _aptitudService.GetSemaforoFinancieroAsync();
            var referenciasCredito = await _aptitudService.GetReferenciasCreditoAsync();
            var limites = await ConstruirLimitesPorPuntajeAsync();
            var cuotas = await _configuracionPagoService.GetCuotasCreditoPersonalAsync();

            return new CreditoPersonalConfigViewModel
            {
                DefaultsGlobales = new DefaultsGlobalesViewModel
                {
                    TasaMensual = creditoPersonal?.TasaInteresMensualCreditoPersonal,
                    GastosAdministrativos = creditoPersonal?.GastosAdministrativosDefaultCreditoPersonal ?? 0m,
                    MinCuotas = creditoPersonal?.MinCuotasDefaultCreditoPersonal ?? 1,
                    MaxCuotas = creditoPersonal?.MaxCuotasDefaultCreditoPersonal ?? 24
                },
                Perfiles = perfiles,
                SemaforoFinanciero = semaforo,
                ReferenciasCredito = referenciasCredito,
                LimitesPorPuntaje = limites,
                CuotasCreditoPersonal = cuotas,
                Punitorios = await ConstruirPunitorioPageAsync(),
                CreditosDolares = await ConstruirCreditosDolaresAsync()
            };
        }

        private async Task<EstadoHabilitacionDolares?> ConstruirCreditosDolaresAsync() =>
            _habilitacionDolares is null ? null : await _habilitacionDolares.ObtenerEstadoAsync(HttpContext?.RequestAborted ?? default);

        private async Task PrepararCreditoPersonalConfigParaVistaAsync(CreditoPersonalConfigViewModel config)
        {
            config.Perfiles ??= await _configuracionPagoService.GetPerfilesCreditoAsync();
            config.SemaforoFinanciero ??= await _aptitudService.GetSemaforoFinancieroAsync();
            config.ReferenciasCredito ??= await _aptitudService.GetReferenciasCreditoAsync();
            config.CuotasCreditoPersonal ??= await _configuracionPagoService.GetCuotasCreditoPersonalAsync();
            config.Punitorios ??= await ConstruirPunitorioPageAsync();
            config.CreditosDolares ??= await ConstruirCreditosDolaresAsync();

            if (config.LimitesPorPuntaje.Count == 0)
                config.LimitesPorPuntaje = await ConstruirLimitesPorPuntajeAsync();
        }

        private async Task<List<ClienteCreditoLimiteItemViewModel>> ConstruirLimitesPorPuntajeAsync()
        {
            var dbItems = await _creditoDisponibleService.GetAllLimitesPorPuntajeAsync();

            return Enumerable.Range(0, 6)
                .Select(puntaje =>
                {
                    var existente = dbItems.FirstOrDefault(x => x.Puntaje == puntaje);
                    return new ClienteCreditoLimiteItemViewModel
                    {
                        Id = existente?.Id ?? 0,
                        Puntaje = puntaje,
                        LimiteMonto = existente?.LimiteMonto ?? 0m,
                        Activo = existente?.Activo ?? true,
                        FechaActualizacion = existente?.FechaActualizacion,
                        UsuarioActualizacion = existente?.UsuarioActualizacion
                    };
                })
                .ToList();
        }

        private void ValidarLimitesPorPuntaje(CreditoPersonalConfigViewModel config)
        {
            if (config.LimitesPorPuntaje.Count == 0)
                return;

            var puntajesEsperados = Enumerable.Range(0, 6).ToArray();
            var puntajes = config.LimitesPorPuntaje.Select(i => i.Puntaje).ToList();

            var duplicados = puntajes
                .GroupBy(p => p)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();

            if (duplicados.Any())
                ModelState.AddModelError(nameof(config.LimitesPorPuntaje), $"Puntajes duplicados: {string.Join(", ", duplicados)}.");

            if (puntajes.Count != puntajesEsperados.Length || puntajesEsperados.Except(puntajes).Any())
                ModelState.AddModelError(nameof(config.LimitesPorPuntaje), "Tienen que estar los puntajes del 0 al 5, una vez cada uno.");

            if (config.LimitesPorPuntaje.Any(i => i.LimiteMonto < 0))
                ModelState.AddModelError(nameof(config.LimitesPorPuntaje), "Los límites no pueden ser negativos.");

            if (config.LimitesPorPuntaje.Any(i => i.LimiteMonto != decimal.Truncate(i.LimiteMonto)))
                ModelState.AddModelError(nameof(config.LimitesPorPuntaje), "Los límites por puntaje van en números enteros.");

            // Misma regla que aplica el servicio al guardar los límites. Los planes se guardan antes: sin este control, la pantalla
            // decía «No se guardaron los cambios» con los planes ya guardados.
            var activos = config.LimitesPorPuntaje.Where(i => i.Activo).OrderBy(i => i.Puntaje).ToList();
            for (var k = 1; k < activos.Count; k++)
            {
                if (activos[k].LimiteMonto < activos[k - 1].LimiteMonto)
                    ModelState.AddModelError(nameof(config.LimitesPorPuntaje),
                        $"El límite del puntaje {activos[k].Puntaje} no puede ser menor que el del puntaje {activos[k - 1].Puntaje}.");
            }
        }

        #endregion
    }

}
