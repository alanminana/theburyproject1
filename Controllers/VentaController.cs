using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Serialization;
using TheBuryProject.Data;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    [Authorize]
    [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionVer)]
    public class VentaController : Controller
    {
        private const string ModuloVentas = "ventas";
        private const string AccionVer = "view";
        private const string AccionCrear = "create";
        private const string AccionActualizar = "update";
        private const string AccionAutorizar = "authorize";
        private const string AccionRechazar = "reject";
        private const string AccionFacturar = "invoice";
        private const string AccionCancelar = "cancel";
        private const string AccionEditarBorrador = VentaConstants.PermisoEditarBorrador.Accion;
        private const string AccionConfirmar = VentaConstants.PermisoConfirmar.Accion;
        private readonly IVentaService _ventaService;
        private readonly ILogger<VentaController> _logger;
        private readonly ICreditoService _creditoService;
        private readonly IDocumentacionService _documentacionService;
        private readonly IClienteLookupService _clienteLookup;
        private readonly IValidacionVentaService _validacionVentaService;
        private readonly ICurrentUserService _currentUser;
        private readonly ICajaService _cajaService;
        private readonly VentaViewBagBuilder _viewBagBuilder;
        private readonly IContratoVentaCreditoService _contratoVentaCreditoService;
        private readonly AppDbContext _context;
        private readonly IRelojComercial _reloj;
        private readonly IVentaEnvioService _ventaEnvioService;

        #region Helpers de caja

        private async Task<bool> UsuarioTieneCajaAbiertaAsync()
        {
            var userName = _currentUser.GetUsername();
            if (string.IsNullOrWhiteSpace(userName))
            {
                return false;
            }

            var aperturaActiva = await _cajaService.ObtenerAperturaActivaParaUsuarioAsync(userName);
            return aperturaActiva != null;
        }

        /// <summary>
        /// Cuando el usuario no tiene un turno operable, distingue "nunca abrió caja" de "tiene un
        /// turno abierto de un día anterior": en el segundo caso "Abrir caja" no lista su caja
        /// (sigue con turno abierto) y el aviso genérico lo deja sin salida — hay que cerrarlo primero.
        /// </summary>
        private async Task<string?> ObtenerTurnoVencidoDescripcionAsync(string? userName)
        {
            if (string.IsNullOrWhiteSpace(userName))
            {
                return null;
            }

            var apertura = (await _cajaService.ObtenerAperturasAbiertasAsync())
                .FirstOrDefault(a => a.UsuarioApertura == userName);
            return apertura == null
                ? null
                : $"{apertura.Caja?.Nombre ?? "Caja"} · abierta el {TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(apertura.FechaApertura, DateTimeKind.Utc), _reloj.ZonaComercial):dd/MM/yyyy}";
        }

        /// <summary>
        /// Estado real de las cajas para decidir qué acción ofrece el aviso "caja requerida":
        /// crear una caja, ver las existentes o abrir una disponible. Mismo criterio que "Abrir caja"
        /// (activa, sin turno abierto y, para no supervisores, dentro de su padrón).
        /// </summary>
        private async Task<CajaDisponibilidad> ResolverDisponibilidadCajasAsync()
        {
            var cajas = await _cajaService.ObtenerTodasCajasAsync();
            var aperturas = await _cajaService.ObtenerAperturasAbiertasAsync();

            IReadOnlyCollection<int>? padron = null;
            var esSupervisor = _currentUser.IsInRole(Roles.SuperAdmin) || _currentUser.IsInRole(Roles.Administrador);
            if (!esSupervisor)
            {
                var cajaVendedor = HttpContext?.RequestServices?.GetService<ICajaVendedorService>();
                padron = cajaVendedor == null
                    ? Array.Empty<int>()
                    : (await cajaVendedor.ObtenerCajaIdsDeUsuarioAsync(_currentUser.GetUserId())).ToHashSet();
            }

            return CajaDisponibilidad.Resolver(cajas, aperturas, padron, usuarioTieneTurno: false);
        }

        /// <summary>
        /// Fase 4.9 (circuito vendedor / cajero): alta y edición (preparar, sin cobrar). Además del turno propio, sirve el turno abierto hoy de
        /// una caja del padrón del usuario (ver <see cref="AperturaParaPrepararVenta"/>). Confirmar, cobrar y facturar siguen con el turno propio.
        /// </summary>
        private async Task<bool> UsuarioPuedePrepararVentasAsync() =>
            await AperturaParaPrepararVenta.ResolverAsync(_context, _cajaService, _reloj, _currentUser.GetUsername(), _currentUser.GetUserId()) != null;

        private async Task<IActionResult?> RedirigirSiCajaCerradaAsync(string mensaje, string actionName, object? routeValues = null, bool preparar = false)
        {
            if (preparar ? await UsuarioPuedePrepararVentasAsync() : await UsuarioTieneCajaAbiertaAsync())
            {
                return null;
            }

            TempData["Warning"] = mensaje;
            return RedirectToAction(actionName, routeValues);
        }

        /// <summary>
        /// Autorizar, rechazar y cancelar se resuelven en un diálogo del detalle (2026-12-21): sus direcciones propias siguen
        /// valiendo y abren ese diálogo.
        /// </summary>
        private IActionResult AbrirEnDetalle(int id, string accion) => RedirectToAction(nameof(Details), new { id, accion });

        private readonly IChequeRecibidoService? _chequeService;
        private readonly ICompuertaCreditosDolarizados? _compuertaDolares;
        private readonly ICreditoLecturaConfiguracion? _lecturaConfiguracion;
        private readonly IMonedaVisualizacion? _monedaVisualizacion;
        private readonly IPermisosDolares? _permisosDolares;
        private readonly ICriteriosDolares? _criteriosDolares;

        public VentaController(
            IVentaService ventaService,
            ILogger<VentaController> logger,
            ICreditoService creditoService,
            IDocumentacionService documentacionService,
            IClienteLookupService clienteLookup,
            IValidacionVentaService validacionVentaService,
            ICurrentUserService currentUser,
            ICajaService cajaService,
            VentaViewBagBuilder viewBagBuilder,
            IContratoVentaCreditoService contratoVentaCreditoService,
            AppDbContext context,
            IRelojComercial reloj,
            IVentaEnvioService ventaEnvioService,
            IChequeRecibidoService? chequeService = null,
            ICompuertaCreditosDolarizados? compuertaDolares = null,
            ICreditoLecturaConfiguracion? lecturaConfiguracion = null,
            IMonedaVisualizacion? monedaVisualizacion = null,
            IPermisosDolares? permisosDolares = null,
            ICriteriosDolares? criteriosDolares = null)
        {
            _monedaVisualizacion = monedaVisualizacion;
            _permisosDolares = permisosDolares;
            _criteriosDolares = criteriosDolares;
            _compuertaDolares = compuertaDolares;
            _lecturaConfiguracion = lecturaConfiguracion;
            _chequeService = chequeService;
            _ventaService = ventaService;
            _logger = logger;
            _creditoService = creditoService;
            _documentacionService = documentacionService;
            _clienteLookup = clienteLookup;
            _validacionVentaService = validacionVentaService;
            _currentUser = currentUser;
            _cajaService = cajaService;
            _viewBagBuilder = viewBagBuilder;
            _contratoVentaCreditoService = contratoVentaCreditoService;
            _context = context;
            _reloj = reloj;
            _ventaEnvioService = ventaEnvioService;
        }

        internal async Task<string?> MotivoBloqueoSiTieneCreditoEnDolaresConfiguradoAsync(int ventaId)
        {
            var creditoId = await _context.Ventas.AsNoTracking().Where(v => v.Id == ventaId).Select(v => v.CreditoId).FirstOrDefaultAsync();
            if (creditoId is null)
                return null;

            var enDolaresConfigurado = await _context.Creditos.ConCreditosEnDolares().AsNoTracking()
                .AnyAsync(c => c.Id == creditoId && c.Modalidad == ModalidadCredito.Dolares && c.Estado == EstadoCredito.Configurado);
            if (!enDolaresConfigurado)
                return null;

            return _compuertaDolares is null
                ? PermisosDolares.MotivoNoDisponible
                : await _compuertaDolares.MotivoDeBloqueoAsync(OperacionCreditoDolares.Otorgar);
        }

        /// <summary>El asistente de ventas ve también el crédito en dólares de la venta (fase 4); sin el servicio de lectura cae al comportamiento de siempre.</summary>
        private Task<CreditoViewModel?> ObtenerCreditoParaConfiguracionAsync(int id) =>
            _lecturaConfiguracion is null ? _creditoService.GetByIdAsync(id) : _lecturaConfiguracion.ObtenerParaConfiguracionAsync(id);

        #endregion

        #region Index / Detalle

        // GET: Venta
        public async Task<IActionResult> Index(VentaFilterViewModel filter, string? enviosMes = null, bool parcial = false)
        {
            try
            {
                var userName = _currentUser.GetUsername();

                // VENTA-UI-04B: page size fijo de Operaciones, sin selector de usuario.
                // Se normaliza antes de consultar para que ViewBag.Filter (los links del
                // paginador) ya refleje el valor efectivo aunque llegue otro por querystring.
                filter.PageSize = 20;

                // Ejecutar secuencialmente: el DbContext compartido no soporta operaciones concurrentes.
                var ventas = await _ventaService.GetAllAsync(filter);
                // DEF-007: «Venció sin actividad» sale del evento de auditoría, antes de ordenar por estado.
                await VencimientoSinActividadConsulta.MarcarAsync(_context, ventas);
                // Conteos de los filtros rápidos antes de aplicar el elegido.
                ViewBag.Conteos = ListadoVentas.Contar(ventas);
                ventas = ListadoVentas.Preparar(ventas, filter);
                var aperturaActiva = !string.IsNullOrWhiteSpace(userName)
                    ? await _cajaService.ObtenerAperturaActivaParaUsuarioAsync(userName)
                    : null;

                // Envíos cerrados (vista «Por entregar»): mes en curso por defecto (completo, desde el día 1),
                // o el mes elegido con el buscador (yyyy-MM). No depende de los demás filtros.
                var mesHistorial = DateTime.TryParseExact(enviosMes, "yyyy-MM",
                        System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out var mesElegido)
                    ? new DateTime(mesElegido.Year, mesElegido.Month, 1)
                    : new DateTime(RelojComercial.Sistema.InicioDiaComercial.Year, RelojComercial.Sistema.InicioDiaComercial.Month, 1);
                ViewBag.EnviosMes = mesHistorial;
                ViewBag.EnviosHistorial = await _ventaEnvioService.GetCerradosPorMesAsync(mesHistorial.Year, mesHistorial.Month);

                ViewBag.Filter = filter;

                // Circuito vendedor / cajero: crear (preparar) admite la caja del padrón; operar (confirmar, cobrar) exige el turno propio.
                ViewBag.PuedeCrearVenta = aperturaActiva != null || await UsuarioPuedePrepararVentasAsync();
                ViewBag.PuedeOperarVentas = aperturaActiva != null;
                if (aperturaActiva == null)
                {
                    ViewBag.TurnoVencido = await ObtenerTurnoVencidoDescripcionAsync(userName);
                    ViewBag.CajaDisponibilidad = await ResolverDisponibilidadCajasAsync();
                }

                // VENTA-UI-04B: paginación server-rendered en memoria. El modelo es el conjunto filtrado completo; el recorte ocurre
                // acá, después de traer todo.
                var totalRegistros = ventas.Count;
                var totalPaginas = totalRegistros == 0
                    ? 0
                    : (int)Math.Ceiling(totalRegistros / (double)filter.PageSize);

                // PageNumber < 1 ya lo clampea el setter de PaginationViewModel; acá solo
                // falta el límite superior, que depende del total recién calculado.
                if (totalPaginas == 0)
                {
                    filter.PageNumber = 1;
                }
                else if (filter.PageNumber > totalPaginas)
                {
                    filter.PageNumber = totalPaginas;
                }

                var ventasOperacionesPagina = ventas
                    .Skip((filter.PageNumber - 1) * filter.PageSize)
                    .Take(filter.PageSize)
                    .ToList();

                ViewBag.Paginacion = new PaginatedResult<VentaViewModel>
                {
                    Items = ventasOperacionesPagina,
                    TotalRecords = totalRegistros,
                    PageNumber = filter.PageNumber,
                    PageSize = filter.PageSize
                };

                return parcial ? PartialView("_VentasResultados", ventas) : View("Index_tw", ventas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener las ventas");
                TempData["Error"] = "Error al cargar las ventas";
                ViewBag.Paginacion = new PaginatedResult<VentaViewModel> { PageNumber = 1, PageSize = 20 };
                return View("Index_tw", new List<VentaViewModel>());
            }
        }

        /// <summary>
        /// Aviso de la primera cuota que vence hoy (fecha comercial de Argentina). Micro-lote 6: la DECISIÓN de cobrarla al confirmar se toma en la configuración del
        /// crédito; esta pantalla solo la muestra. Fase 4.4: un crédito en dólares NO admite cobrar la primera cuota al generar (se rechaza al configurar), así que antes
        /// de confirmar no se ofrece; una vez confirmada, la cuota se cobra como cualquier otra (el cobro en dólares existe desde 4.3).
        /// </summary>
        internal async Task AplicarAvisoPrimeraCuotaHoyAsync(VentaViewModel venta)
        {
            if (venta.TipoPago != TipoPago.CreditoPersonal || !venta.CreditoId.HasValue)
                return;

            var creditoDetalle = await ObtenerCreditoParaConfiguracionAsync(venta.CreditoId.Value);
            var hoy = _reloj.HoyComercial;
            if (creditoDetalle?.Modalidad == ModalidadCredito.Dolares && venta.Estado != EstadoVenta.Confirmada)
                creditoDetalle = null;

            if (venta.Estado == EstadoVenta.Confirmada)
            {
                // Post-confirmación: la 1ª cuota ya existe, está pendiente y vence hoy → banner
                // con link al cobro (flujo PagarCuota). Fallback si no se cobró al confirmar.
                var primeraCuota = creditoDetalle?.Cuotas?
                    .OrderBy(c => c.NumeroCuota)
                    .FirstOrDefault();
                if (primeraCuota != null &&
                    primeraCuota.Estado == EstadoCuota.Pendiente &&
                    DateOnly.FromDateTime(primeraCuota.FechaVencimiento) == hoy)
                {
                    ViewBag.PrimeraCuotaHoyCreditoId = venta.CreditoId.Value;
                    ViewBag.PrimeraCuotaHoyCuotaId = primeraCuota.Id;
                }
            }
            else if (venta.PuedeConfirmar &&
                     creditoDetalle?.FechaPrimeraCuota.HasValue == true &&
                     DateOnly.FromDateTime(creditoDetalle.FechaPrimeraCuota.Value) == hoy)
            {
                // Pre-confirmación: la 1ª cuota vence hoy. Se muestra el resumen de la decisión
                // tomada en la configuración (cobrar o no + medio); no se re-pregunta.
                ViewBag.PrimeraCuotaVenceHoy = true;
                ViewBag.PrimeraCuotaDecisionCobrar = creditoDetalle.CobrarPrimeraCuotaSolicitada;
                ViewBag.PrimeraCuotaDecisionMedio = creditoDetalle.MedioPagoPrimeraCuota;
            }
        }

        // GET: Venta/Details/5
        public async Task<IActionResult> Details(int id)
        {
            try
            {
                var venta = await _ventaService.GetByIdAsync(id);
                if (venta == null)
                {
                    _logger.LogWarning("Details(GET) venta {Id} not found", id);
                    TempData["Error"] = "Venta no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                // DEF-007: «Venció sin actividad» sale del evento de auditoría, no del texto del motivo.
                await VencimientoSinActividadConsulta.MarcarAsync(_context, [venta]);

                ViewBag.PuedeOperarVentas = await UsuarioTieneCajaAbiertaAsync();
                // Circuito vendedor / cajero: editar, configurar el crédito y preparar admiten la caja del padrón; cobrar y facturar, no.
                ViewBag.PuedePrepararVentas = (bool)ViewBag.PuedeOperarVentas || await UsuarioPuedePrepararVentasAsync();
                // Fase 4.9 (circuito de permisos): ventas.update, o ventas.editdraft sobre un borrador propio (lo decide el servidor).
                ViewBag.PuedeEditarEstaVenta = await MotivoParaNoEditarAsync(id) is null;
                if (!(bool)ViewBag.PuedeOperarVentas)
                {
                    ViewBag.TurnoVencido = await ObtenerTurnoVencidoDescripcionAsync(_currentUser.GetUsername());
                }
                ViewBag.ContratoVentaCredito = await ObtenerContratoResumenPorVentaAsync(id);
                if (venta.TipoPago == TipoPago.Cheque && _chequeService != null)
                    ViewBag.ChequeEstado = await _chequeService.ObtenerEstadoChequeVentaAsync(id);

                // Cobro de la primera cuota el mismo día (fecha comercial de Argentina, no la zona
                // del proceso). Micro-lote 6: la DECISIÓN se toma en la configuración del crédito;
                // esta pantalla solo la muestra (no la vuelve a pedir).
                await AplicarAvisoPrimeraCuotaHoyAsync(venta);

                // Datos para modal de facturación
                var facturaViewModel = CrearFacturaViewModel(venta);
                ViewBag.TiposFactura = TipoFacturaEmision.CrearSelectList(facturaViewModel.Tipo);
                ViewBag.FacturaViewModel = facturaViewModel;

                return View("Details_tw", venta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener la venta {Id}", id);
                TempData["Error"] = "Error al cargar los detalles de la venta";
                return RedirectToAction(nameof(Index));
            }
        }

        private async Task<ContratoVentaCreditoResumenViewModel?> ObtenerContratoResumenPorVentaAsync(int ventaId)
        {
            var contrato = await _contratoVentaCreditoService.ObtenerContratoPorVentaAsync(ventaId);
            if (contrato == null)
                return null;

            return new ContratoVentaCreditoResumenViewModel
            {
                VentaId = contrato.VentaId,
                CreditoId = contrato.CreditoId,
                NumeroContrato = contrato.NumeroContrato,
                NumeroPagare = contrato.NumeroPagare,
                FechaGeneracionUtc = contrato.FechaGeneracionUtc,
                UsuarioGeneracion = contrato.UsuarioGeneracion,
                EstadoDocumento = contrato.EstadoDocumento,
                NombreArchivo = contrato.NombreArchivo,
                ContentHash = contrato.ContentHash
            };
        }

        #endregion

        #region Cotizar / Crear

        // POST: Venta/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionCrear)]
        public async Task<IActionResult> Create([FromForm] VentaViewModel viewModel)
        {
            // FIN-S-018: el token lo emite el GET y es obligatorio. Ausente o vacio se rechaza sin crear nada; el POST
            // nunca fabrica uno (eso anularia la proteccion contra doble envio). Se vuelve al formulario con clave nueva.
            if (viewModel.IdempotencyKey is null || viewModel.IdempotencyKey == Guid.Empty)
            {
                TempData["Error"] = "El formulario perdió su clave de seguridad. Complete la venta nuevamente.";
                return RedirectToAction(nameof(Create));
            }

            try
            {
                var cajaGuard = await RedirigirSiCajaCerradaAsync(
                    "Debe abrir una caja antes de crear una venta.",
                    nameof(Index), preparar: true);
                if (cajaGuard != null)
                {
                    return cajaGuard;
                }

                LimpiarModelStateSegunTipoPago(viewModel.TipoPago, viewModel);
                LimpiarModelStateSegunEnvio(viewModel);

                // El vendedor siempre es el usuario logueado: el backend lo resuelve
                // (VentaService.ResolverVendedorAsync). No se delega ni se selecciona en la UI.

                _logger.LogInformation(
                    "Create POST: TipoPago={TipoPago} AplicarExcepcion={Excepcion} Motivo={Motivo}",
                    viewModel.TipoPago,
                    viewModel.AplicarExcepcionDocumental,
                    viewModel.MotivoExcepcionDocumentalCreate ?? "(vacío)");

                if (!ModelState.IsValid || !ValidarDetalles(viewModel))
                {
                    return await RetornarVistaConDatos(viewModel);
                }

                // FIN-S-018: huella de TODO lo enviado, para detectar la clave reutilizada con otro contenido.
                viewModel.HuellaSolicitud = Request?.HasFormContentType == true ? HuellaFormulario.De(Request.Form) : null;

                var venta = await _ventaService.CreateAsync(viewModel);

                // La configuración final necesita el crédito persistido.
                if (venta.TipoPago == TipoPago.CreditoPersonal && venta.CreditoId.HasValue)
                {
                    var returnToVentaDetailsUrl = Url.Action(nameof(Details), new { id = venta.Id });
                    TempData["Success"] = $"Venta {venta.Numero} creada. Configure el plan de financiamiento.";
                    return RedirectToAction(
                        "ConfigurarVenta",
                        "Credito",
                        new { id = venta.CreditoId, ventaId = venta.Id, returnUrl = returnToVentaDetailsUrl });
                }

                // Para otros tipos de pago
                var mensajeCreacion = venta.RequiereAutorizacion
                    ? $"Venta {venta.Numero} creada. Requiere autorización antes de confirmar."
                    : $"Venta {venta.Numero} creada exitosamente";

                TempData[venta.RequiereAutorizacion ? "Warning" : "Success"] = mensajeCreacion;
                return RedirectToAction(nameof(Details), new { id = venta.Id });
            }
            catch (CambioDeImportesSinConfirmarException ex)
            {
                _logger.LogInformation("Create(POST) espera la confirmación de importes nuevos");
                ModelState.Remove(nameof(VentaViewModel.ConfirmacionImportes));
                ModelState.AddModelError("", ex.Message);
                viewModel.ImportesAConfirmar = ex.Comparacion;
                return await RetornarVistaConDatos(viewModel);
            }
            catch (CotizacionPactoCambiadaException ex)
            {
                // Fase 4.9 (VP-04/VP-05): la cotización del dólar cambió desde que el vendedor vio los importes en USD. Se vuelve a
                // mostrar con la cotización vigente y se exige reconfirmar; no se guardó nada.
                _logger.LogInformation("Venta en USD: la cotización cambió; se pide reconfirmar");
                ModelState.Remove(nameof(VentaViewModel.CotizacionPactoMostradaId));
                ModelState.AddModelError("", ex.Message);
                viewModel.CotizacionPactoMostradaId = ex.Vigente?.Id;
                return await RetornarVistaConDatos(viewModel);
            }
            catch (CondicionesPagoVentaException ex)
            {
                var mensaje = CrearMensajePresentacionCondicionesPago(ex.Message);
                _logger.LogWarning(ex, "Venta rechazada por condiciones de pago en Create");
                ModelState.AddModelError("", mensaje);
                return await RetornarVistaConDatos(viewModel);
            }
            catch (InvalidOperationException ex)
            {
                // Regla de negocio con mensaje ya redactado para el operador (ver Edit POST).
                _logger.LogWarning(ex, "Venta rechazada por regla de negocio en Create");
                ModelState.AddModelError("", ex.Message);
                return await RetornarVistaConDatos(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear venta");
                ModelState.AddModelError("", "Error al crear la venta: " + ex.Message);
                return await RetornarVistaConDatos(viewModel);
            }
        }

        // GET: Venta/Create
        [HttpGet]
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionCrear)]
        public async Task<IActionResult> Create()
        {
            var cajaGuard = await RedirigirSiCajaCerradaAsync(
                "Debe abrir una caja antes de crear una venta.",
                nameof(Index), preparar: true);
            if (cajaGuard != null)
            {
                return cajaGuard;
            }

            await CargarViewBags();
            var inicial = CrearVentaInicial();
            // Fase 4.9 (VP-02): la preferencia de visualización solo SUGIERE la moneda de una operación nueva; el vendedor la cambia en el asistente.
            // Tanda de permisos de dólares: se sugiere USD solo si el usuario puede pactarla (ventas.pactardolares) y el criterio VP-05 lo
            // permite; si no, el asistente arrancaría con una moneda que el servidor rechaza al guardar.
            if (_monedaVisualizacion is not null && PuedePactarVentaEnDolares()
                && await _monedaVisualizacion.ObtenerAsync(HttpContext.RequestAborted) is { Preferida: CodigoMoneda.USD, CotizacionVigente: true })
                inicial.MonedaComercial = CodigoMoneda.USD;
            return View("Create_tw", inicial);
        }

        /// <summary>Sin los servicios de dólares registrados falla cerrado (no se sugiere USD).</summary>
        private bool PuedePactarVentaEnDolares() =>
            _permisosDolares is not null && _criteriosDolares is not null
            && _permisosDolares.MotivoSinPactarDolares() is null
            && _criteriosDolares.MotivoCriterioPendiente(CriterioPendienteDolares.FacturacionDeVentasEnDolares) is null;

        // POST: Venta/CreateAjax — version AJAX para el modal del Index
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionCrear)]
        public async Task<IActionResult> CreateAjax([FromForm] VentaViewModel viewModel)
        {
            // FIN-S-018: ver Create. Sin clave valida no se crea nada.
            if (viewModel.IdempotencyKey is null || viewModel.IdempotencyKey == Guid.Empty)
            {
                return Json(new
                {
                    success = false,
                    errors = ErrorGlobal("El formulario perdió su clave de seguridad. Recargue la página y complete la venta nuevamente.")
                });
            }

            try
            {
                if (!await UsuarioPuedePrepararVentasAsync())
                {
                    return Json(new
                    {
                        success = false,
                        errors = ErrorGlobal("Debe abrir una caja antes de crear una venta.")
                    });
                }

                LimpiarModelStateSegunTipoPago(viewModel.TipoPago, viewModel);
                LimpiarModelStateSegunEnvio(viewModel);

                // El vendedor siempre es el usuario logueado: el backend lo resuelve
                // (VentaService.ResolverVendedorAsync). No se delega ni se selecciona en la UI.

                if (!ModelState.IsValid || !ValidarDetalles(viewModel))
                {
                    return Json(new { success = false, errors = ErroresDeModelState() });
                }

                // FIN-S-018: huella de TODO lo enviado, para detectar la clave reutilizada con otro contenido.
                viewModel.HuellaSolicitud = Request?.HasFormContentType == true ? HuellaFormulario.De(Request.Form) : null;

                var venta = await _ventaService.CreateAsync(viewModel);

                if (venta.TipoPago == TipoPago.CreditoPersonal && venta.CreditoId.HasValue)
                {
                    var returnToVentaDetailsUrl = Url.Action(nameof(Details), new { id = venta.Id });
                    var redirectUrl = Url.Action(
                        "ConfigurarVenta", "Credito",
                        new { id = venta.CreditoId, ventaId = venta.Id, embedded = true });
                    var msg = $"Venta {venta.Numero} creada. Configure el plan de financiamiento.";

                    // El wizard conserva este identificador (y el RowVersion) para confirmar
                    // el mismo borrador luego de configurar el crédito por Edit, sin crear
                    // una segunda venta.
                    return Json(new { success = true, requiresRedirect = true, redirectUrl, ventaId = venta.Id, creditoId = venta.CreditoId, rowVersion = venta.RowVersion, message = msg });
                }

                var detailsUrl = Url.Action(nameof(Details), new { id = venta.Id });
                var mensaje = venta.RequiereAutorizacion
                    ? $"Venta {venta.Numero} creada. Requiere autorización antes de confirmar."
                    : $"Venta {venta.Numero} creada exitosamente";

                return Json(new { success = true, requiresRedirect = true, redirectUrl = detailsUrl, message = mensaje });
            }
            catch (DescuentoNoAutorizadoException ex)
            {
                _logger.LogWarning(ex, "CreateAjax rechazado: descuentos sin permiso ventas.discount");
                Response.StatusCode = StatusCodes.Status403Forbidden;
                return Json(new
                {
                    success = false,
                    message = ex.Message,
                    errors = ErrorGlobal(ex.Message)
                });
            }
            catch (CambioDeImportesSinConfirmarException ex)
            {
                return Json(new
                {
                    success = false,
                    message = ex.Message,
                    errors = ErrorGlobal(ex.Message),
                    confirmacionImportes = ex.Comparacion
                });
            }
            catch (CotizacionPactoCambiadaException ex)
            {
                return Json(new
                {
                    success = false,
                    message = ex.Message,
                    errors = ErrorGlobal(ex.Message),
                    cotizacionPactoVigente = ex.Vigente is null ? null : new
                    {
                        id = ex.Vigente.Id,
                        valor = ex.Vigente.Valor,
                        fuente = ex.Vigente.Fuente,
                        fechaDatoUtc = ex.Vigente.FechaDatoUtc
                    }
                });
            }
            catch (CondicionesPagoVentaException ex)
            {
                var mensaje = CrearMensajePresentacionCondicionesPago(ex.Message);
                _logger.LogWarning(ex, "Venta rechazada por condiciones de pago en CreateAjax");
                return Json(new
                {
                    success = false,
                    message = mensaje,
                    errors = ErrorGlobal(mensaje)
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear venta via AJAX");
                return Json(new
                {
                    success = false,
                    errors = ErrorGlobal("Error al crear la venta: " + ex.Message)
                });
            }
        }

        #endregion

        #region Editar

        // GET: Venta/Edit/5
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionActualizar, AccionAlternativa = AccionEditarBorrador)]
        public async Task<IActionResult> Edit(int id)
        {
            try
            {
                if (await DenegarSiNoPuedeEditarAsync(id) is { } denegado)
                    return denegado;

                var cajaGuard = await RedirigirSiCajaCerradaAsync(
                    "Debe abrir una caja antes de editar ventas.",
                    nameof(Details),
                    new { id }, preparar: true);
                if (cajaGuard != null)
                {
                    return cajaGuard;
                }

                _logger.LogDebug(
                    "Edit(GET) venta {Id} requested. Path:{Path} Query:{Query} User:{User}",
                    id,
                    Request.Path.Value ?? string.Empty,
                    Request.QueryString.HasValue ? Request.QueryString.Value : string.Empty,
                    _currentUser.GetUsername());

                var venta = await _ventaService.GetByIdAsync(id);
                if (venta == null)
                {
                    _logger.LogWarning("Edit(GET) venta {Id} not found", id);
                    TempData["Error"] = "Venta no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                if (venta.Estado != EstadoVenta.Cotizacion &&
                    venta.Estado != EstadoVenta.Presupuesto &&
                    venta.Estado != EstadoVenta.PendienteRequisitos &&
                    venta.Estado != EstadoVenta.PendienteFinanciacion)
                {
                    _logger.LogWarning(
                        "Edit(GET) venta {Id} estado no editable. Estado:{Estado}",
                        id,
                        venta.Estado);
                    TempData["Error"] = VentaEdicionAutorizacion.MensajeEstadoNoEditable;
                    return RedirectToAction(nameof(Details), new { id });
                }

                await CargarViewBags(
                    venta.ClienteId,
                    venta.Detalles.Select(d => d.ProductoId).Distinct(),
                    tipoPagoSeleccionado: venta.TipoPago);
                ViewBag.PuedeOperarVentas = await UsuarioTieneCajaAbiertaAsync();
                var ventaJson = _logger.IsEnabled(LogLevel.Debug)
                    ? JsonSerializer.Serialize(venta, new JsonSerializerOptions
                    {
                        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
                    })
                    : null;
                _logger.LogDebug(
                    "Edit(GET) venta {Id} model loaded. Detalles:{Detalles} TipoPago:{TipoPago} Estado:{Estado} RowVersion:{RowVersionLength} Data:{VentaJson}",
                    id,
                    venta.Detalles.Count,
                    venta.TipoPago,
                    venta.Estado,
                    venta.RowVersion?.Length ?? 0,
                    ventaJson);
                return View("Edit_tw", venta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar venta para editar: {Id}", id);
                TempData["Error"] = "Error al cargar la venta";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Venta/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionActualizar, AccionAlternativa = AccionEditarBorrador)]
        public async Task<IActionResult> Edit(
            int id,
            VentaViewModel viewModel,
            // "Confirmar venta" (+ checkbox "Facturar") del wizard: en vez de solo guardar,
            // este POST puede encadenar Confirmar/ConfirmarYFacturar sin duplicar su lógica
            // (ver ProcesarAccionPostGuardadoAsync). "guardar" preserva el comportamiento
            // histórico de este botón (botón secundario "Guardar sin confirmar").
            [FromForm] string accionConfirmacion = "guardar",
            [FromForm] TipoFactura tipoFactura = TipoFactura.B,
            // Fase 4.8: moneda de cobro elegida antes de confirmar (pesos o dólares billete).
            [Bind(Prefix = CobroDolaresFormulario.Prefijo)] CobroDolaresFormulario? cobroDolares = null,
            // Fase 4.9: clave del envío de «Confirmar (y facturar)» (la emite el formulario).
            [FromForm] Guid? claveConfirmacion = null)
        {
            try
            {
                if (await DenegarSiNoPuedeEditarAsync(id) is { } denegado)
                    return denegado;

                var cajaGuard = await RedirigirSiCajaCerradaAsync(
                    "Debe abrir una caja antes de editar ventas.",
                    nameof(Details),
                    new { id }, preparar: true);
                if (cajaGuard != null)
                {
                    return cajaGuard;
                }

                var ventaAntes = await _ventaService.GetByIdAsync(id);

                // Fase 4.9: reintento (o doble envío) del MISMO formulario sobre la venta que ese envío ya confirmó: no se vuelve a
                // guardar ni a confirmar. Si pidió facturar y la factura falta, se completa solo la factura.
                if (accionConfirmacion is "confirmar" or "confirmar-facturar"
                    && claveConfirmacion is { } clave && clave != Guid.Empty
                    && ventaAntes?.ClaveConfirmacion == clave)
                {
                    return await ReanudarConfirmacionAsync(id, accionConfirmacion, tipoFactura, clave);
                }

                // Se rechaza ANTES de UpdateAsync/Confirmar: un tipo inválido no debe dejar la venta
                // guardada o confirmada a medias. Solo aplica si el POST realmente va a facturar.
                if (accionConfirmacion == "confirmar-facturar" && !TipoFacturaEmision.EsPermitido(tipoFactura))
                {
                    ModelState.AddModelError("tipoFactura", TipoFacturaEmision.MensajeInvalido);
                }

                _logger.LogDebug(
                    "Edit(POST) venta {Id} received. ModelStateValid:{ModelStateValid} Detalles:{Detalles} TipoPago:{TipoPago} RowVersion:{RowVersionLength}",
                    id,
                    ModelState.IsValid,
                    viewModel.Detalles?.Count ?? 0,
                    viewModel.TipoPago,
                    viewModel.RowVersion?.Length ?? 0);

                LimpiarModelStateSegunTipoPago(viewModel.TipoPago, viewModel);
                LimpiarModelStateSegunEnvio(viewModel);
                // Si se eligieron dólares y el importe no sirve, el error queda en ModelState: se rechaza acá, antes de UpdateAsync.
                MotivoMontoUsdInvalido(cobroDolares);

                if (!ModelState.IsValid || !ValidarDetalles(viewModel))
                {
                    var errors = ModelState
                        .Where(kvp => kvp.Value?.Errors.Count > 0)
                        .Select(kvp => new
                        {
                            Field = kvp.Key,
                            Errors = kvp.Value!.Errors.Select(e => e.ErrorMessage).ToList()
                        })
                        .ToList();
                    var errorsJson = JsonSerializer.Serialize(errors, new JsonSerializerOptions
                    {
                        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
                    });
                    _logger.LogWarning(
                        "Edit(POST) venta {Id} ModelState invalid. Errors:{Errors}",
                        id,
                        errorsJson);
                    return await RetornarVistaEdicionConDatos(viewModel);
                }

                var resultado = await _ventaService.UpdateAsync(id, viewModel);

                if (resultado == null)
                {
                    _logger.LogWarning("Edit(POST) venta {Id} not found on update", id);
                    TempData["Error"] = "Venta no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                if (resultado.TipoPago == TipoPago.CreditoPersonal)
                {
                    var returnToVentaDetailsUrl = Url.Action(nameof(Details), new { id = resultado.Id });

                    // Si la venta ya tenía crédito asociado antes de este edit, se conserva el
                    // recheck de documentación existente. Si no tenía (p.ej. venta convertida
                    // desde cotización), UpdateAsync ya corrió la validación de aptitud +
                    // excepción documental (misma que CreateAsync) y creó el crédito pendiente,
                    // o lanzó una excepción si quedó NoViable sin excepción aplicada.
                    //
                    // BUG reportado: con una excepción documental ya autorizada (motivo cargado,
                    // crédito configurado y contrato generado en el wizard), este recheck volvía a
                    // exigir documentación real del cliente y mandaba a "Confirmar operación" a
                    // /DocumentoCliente en vez de a los detalles de la venta — pisando una excepción
                    // que el propio sistema ya había aceptado y auditado (MotivoAutorizacion
                    // "EXCEPCION_DOC|..."). El recheck sólo tiene sentido cuando nadie autorizó
                    // todavía esa excepción para esta venta.
                    if (ventaAntes?.CreditoId.HasValue == true && !resultado.TieneExcepcionDocumentalRegistrada)
                    {
                        var documentacion = await _documentacionService.ProcesarDocumentacionVentaAsync(resultado.Id);

                        if (!documentacion.DocumentacionCompleta)
                        {
                            TempData["Warning"] =
                                $"Falta documentación obligatoria para otorgar crédito: {documentacion.MensajeFaltantes}";

                            return RedirectToAction(
                                "Index",
                                "DocumentoCliente",
                                new { clienteId = resultado.ClienteId, returnToVentaId = resultado.Id, returnUrl = returnToVentaDetailsUrl });
                        }
                    }

                    // Si el crédito ya fue configurado (p.ej. por el configurador embebido del
                    // wizard, antes de este guardado), no reenviar a ConfigurarVenta: seguiría
                    // rebotando al operador ahí en cada guardado posterior. Sólo faltan
                    // configurar los créditos que siguen PendienteConfiguracion.
                    if (resultado.CreditoConfigurado)
                    {
                        return await ProcesarAccionPostGuardadoAsync(id, accionConfirmacion, tipoFactura, cobroDolares, claveConfirmacion);
                    }

                    TempData["Success"] = "Venta actualizada. Crédito listo para configurar.";
                    return RedirectToAction(
                        "ConfigurarVenta",
                        "Credito",
                        new { id = resultado.CreditoId, ventaId = resultado.Id, returnUrl = returnToVentaDetailsUrl });
                }

                var respuesta = await ProcesarAccionPostGuardadoAsync(id, accionConfirmacion, tipoFactura, cobroDolares, claveConfirmacion);
                if (ventaAntes?.CreditoId != null && resultado.CreditoId == null)
                    TempData["Info"] = "Se liberó el crédito que tenía reservado esta venta.";
                return respuesta;
            }
            catch (CambioDeImportesSinConfirmarException ex)
            {
                _logger.LogInformation("Edit(POST) venta {Id} espera la confirmación de importes nuevos", id);
                ModelState.AddModelError("", ex.Message);
                viewModel.ImportesAConfirmar = ex.Comparacion;
                return await RetornarVistaEdicionConDatos(viewModel);
            }
            catch (CotizacionPactoCambiadaException ex)
            {
                // Fase 4.9 (VP-04/VP-05): la cotización del dólar cambió desde que el vendedor vio los importes en USD. Se vuelve a
                // mostrar con la cotización vigente y se exige reconfirmar; no se guardó nada.
                _logger.LogInformation("Venta en USD: la cotización cambió; se pide reconfirmar");
                ModelState.Remove(nameof(VentaViewModel.CotizacionPactoMostradaId));
                ModelState.AddModelError("", ex.Message);
                viewModel.CotizacionPactoMostradaId = ex.Vigente?.Id;
                return await RetornarVistaEdicionConDatos(viewModel);
            }
            catch (CondicionesPagoVentaException ex)
            {
                var mensaje = CrearMensajePresentacionCondicionesPago(ex.Message);
                _logger.LogWarning(ex, "Edit(POST) venta {Id} rechazada por condiciones de pago", id);
                ModelState.AddModelError("", mensaje);
                return await RetornarVistaEdicionConDatos(viewModel);
            }
            catch (InvalidOperationException ex)
            {
                // Regla de negocio (trazabilidad, estado, concurrencia, crédito): el mensaje ya
                // viene redactado para el operador, así que se muestra tal cual y se registra
                // como warning. No es una falla del sistema.
                _logger.LogWarning(ex, "Edit(POST) venta {Id} rechazada por regla de negocio", id);
                ModelState.AddModelError("", ex.Message);
                return await RetornarVistaEdicionConDatos(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar venta: {Id}", id);
                ModelState.AddModelError("", "Error al actualizar la venta: " + ex.Message);
                return await RetornarVistaEdicionConDatos(viewModel);
            }
        }

        // Fase 4.9: el mismo envío ya confirmó la venta (reintento, doble clic, «volver» del navegador). Nada se repite.
        private async Task<IActionResult> ReanudarConfirmacionAsync(int id, string accionConfirmacion, TipoFactura tipoFactura, Guid clave)
        {
            var puedeFacturar = (User ?? new ClaimsPrincipal(new ClaimsIdentity())).TienePermiso(ModuloVentas, AccionFacturar);
            if (accionConfirmacion == "confirmar-facturar" && puedeFacturar)
                return await EjecutarConfirmarYFacturarAsync(id, tipoFactura, cobroDolares: null, clave);

            _logger.LogInformation("Edit(POST) venta {Id}: reintento de una confirmación ya aplicada; no se repite", id);
            TempData["Info"] = "La venta ya había quedado confirmada con este mismo envío: no se repitió nada.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // "Confirmar venta" (+ checkbox "Facturar") del wizard de edición: decide qué pasa
        // después de guardar según lo que pidió el operador, reutilizando la misma lógica
        // de negocio de Confirmar/ConfirmarYFacturar que ya usa Details en vez de
        // duplicarla. "guardar" (botón secundario "Guardar sin confirmar") conserva el
        // comportamiento histórico de este POST: sólo persiste, sin cambiar de estado.
        private async Task<IActionResult> ProcesarAccionPostGuardadoAsync(
            int id,
            string accionConfirmacion,
            TipoFactura tipoFactura,
            CobroDolaresFormulario? cobroDolares = null,
            Guid? claveConfirmacion = null)
        {
            var usuarioActual = User ?? new ClaimsPrincipal(new ClaimsIdentity());
            var puedeFacturar = usuarioActual.TienePermiso(ModuloVentas, AccionFacturar);

            // FIN-S-005: Edit exige ventas.update (o editdraft), pero confirmar exige ventas.confirm. Encadenar la confirmación
            // desde Edit no puede saltarse ese permiso: sin él, el guardado ya aplicado se conserva y la venta NO se
            // confirma (mismo criterio de degradación que el checkbox "Facturar" sin ventas.invoice). ventas.create no alcanza.
            if (accionConfirmacion is "confirmar" or "confirmar-facturar"
                && !usuarioActual.TienePermiso(ModuloVentas, AccionConfirmar))
            {
                TempData["Warning"] = "La venta se guardó, pero tu usuario no tiene permiso para confirmarla. Pedile a un usuario autorizado que la confirme.";
                return RedirectToAction(nameof(Details), new { id });
            }

            switch (accionConfirmacion)
            {
                case "confirmar-facturar" when puedeFacturar:
                    return await EjecutarConfirmarYFacturarAsync(id, tipoFactura, cobroDolares, claveConfirmacion);
                case "confirmar":
                case "confirmar-facturar":
                    // Sin permiso de facturar (checkbox forzado a mano sin el permiso real,
                    // o venta con Crédito Personal donde ConfirmarYFacturar ya se autobloquea):
                    // degrada a "solo confirmar" en vez de descartar el guardado ya aplicado.
                    return await EjecutarConfirmarVentaAsync(id, aplicarExcepcionDocumental: false, motivoExcepcionDocumental: null, cobroDolares, claveConfirmacion);
                default:
                    TempData["Success"] = "Venta actualizada exitosamente";
                    return RedirectToAction(nameof(Details), new { id });
            }
        }

        // POST: Venta/EditAjax/5 — versión AJAX para el configurador de crédito embebido
        // del wizard. Existe porque una venta en edición puede llegar al paso "Crédito"
        // todavía sin CreditoId (p.ej. el operador recién cambia el medio de pago a
        // Crédito Personal en este mismo edit, o la venta nunca llegó a tener un crédito
        // pendiente creado). CreateAjax no sirve acá: la venta YA existe, y usarlo
        // duplicaría la venta (crea una segunda fila) en vez de actualizar ésta.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionActualizar, AccionAlternativa = AccionEditarBorrador)]
        public async Task<IActionResult> EditAjax(int id, VentaViewModel viewModel)
        {
            try
            {
                if (await MotivoParaNoEditarAsync(id) is { } motivoEdicion)
                {
                    Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Json(new { success = false, message = motivoEdicion, errors = ErrorGlobal(motivoEdicion) });
                }

                if (!await UsuarioPuedePrepararVentasAsync())
                {
                    return Json(new
                    {
                        success = false,
                        errors = ErrorGlobal("Debe abrir una caja antes de editar ventas.")
                    });
                }

                LimpiarModelStateSegunTipoPago(viewModel.TipoPago, viewModel);
                LimpiarModelStateSegunEnvio(viewModel);

                if (!ModelState.IsValid || !ValidarDetalles(viewModel))
                {
                    return Json(new { success = false, errors = ErroresDeModelState() });
                }

                // Fase 4: si la venta tiene un crédito en dólares ya configurado, invalidarlo exige la compuerta abierta; se comprueba ANTES de guardar
                // la venta para no dejar cambios a medias.
                var motivoBloqueoDolares = await MotivoBloqueoSiTieneCreditoEnDolaresConfiguradoAsync(id);
                if (motivoBloqueoDolares != null)
                    return Json(new { success = false, message = motivoBloqueoDolares, errors = ErrorGlobal(motivoBloqueoDolares) });

                var resultado = await _ventaService.UpdateAsync(id, viewModel);
                if (resultado == null)
                {
                    return Json(new { success = false, message = "Venta no encontrada." });
                }

                // El wizard sólo llama a EditAjax para (a) crear el crédito pendiente la
                // primera vez que hace falta, o (b) resincronizar el borrador porque el
                // configurador embebido detectó un cambio invalidante (cliente, productos o
                // pago) después de que el crédito ya estaba Configurado. En el caso (b), el
                // crédito quedó con un saldo/tasa calculados sobre un total que ya no es el
                // vigente: GenerarCuotasCreditoAsync usa credito.MontoAprobado tal cual, sin
                // re-derivarlo de venta.Total, así que confirmar con el estado Configurado
                // stale generaría cuotas sobre el importe viejo. Se revierte a
                // PendienteConfiguracion para forzar una reconfiguración real antes de poder
                // confirmar; no toca TasaInteres/MontoAprobado (se sobrescriben enteros la
                // próxima vez que se configure).
                if (resultado.CreditoId.HasValue)
                {
                    var creditoActual = await _context.Creditos
                        .ConCreditosEnDolares()
                        .FirstOrDefaultAsync(c => c.Id == resultado.CreditoId.Value && !c.IsDeleted);
                    if (creditoActual != null && creditoActual.Estado == EstadoCredito.Configurado)
                    {
                        // Fase 4: modificar un crédito en dólares exige la compuerta abierta; el cliente tendrá que volver a aceptar la cotización al reconfigurar.
                        if (creditoActual.Modalidad == ModalidadCredito.Dolares)
                        {
                            if (_compuertaDolares is null)
                                throw new TheBuryProject.Data.CreditoDolarizadoNoHabilitadoException(PermisosDolares.MotivoNoDisponible);
                            await _compuertaDolares.AutorizarAsync(OperacionCreditoDolares.Otorgar);
                        }
                        creditoActual.Estado = EstadoCredito.PendienteConfiguracion;
                        var ventaEntidad = await _context.Ventas.FindAsync(resultado.Id);
                        if (ventaEntidad != null)
                        {
                            ventaEntidad.FechaConfiguracionCredito = null;
                        }
                        await _context.SaveChangesAsync();
                        resultado.RowVersion = ventaEntidad?.RowVersion ?? resultado.RowVersion;
                    }
                }

                return Json(new
                {
                    success = true,
                    ventaId = resultado.Id,
                    creditoId = resultado.CreditoId,
                    rowVersion = resultado.RowVersion,
                    message = "Venta actualizada."
                });
            }
            catch (CambioDeImportesSinConfirmarException ex)
            {
                return Json(new
                {
                    success = false,
                    message = ex.Message,
                    errors = ErrorGlobal(ex.Message),
                    confirmacionImportes = ex.Comparacion
                });
            }
            catch (CotizacionPactoCambiadaException ex)
            {
                return Json(new
                {
                    success = false,
                    message = ex.Message,
                    errors = ErrorGlobal(ex.Message),
                    cotizacionPactoVigente = ex.Vigente is null ? null : new
                    {
                        id = ex.Vigente.Id,
                        valor = ex.Vigente.Valor,
                        fuente = ex.Vigente.Fuente,
                        fechaDatoUtc = ex.Vigente.FechaDatoUtc
                    }
                });
            }
            catch (CondicionesPagoVentaException ex)
            {
                var mensaje = CrearMensajePresentacionCondicionesPago(ex.Message);
                _logger.LogWarning(ex, "Venta rechazada por condiciones de pago en EditAjax {Id}", id);
                return Json(new
                {
                    success = false,
                    message = mensaje,
                    errors = ErrorGlobal(mensaje)
                });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Venta rechazada por regla de negocio en EditAjax {Id}", id);
                if (ex is DescuentoNoAutorizadoException)
                {
                    Response.StatusCode = StatusCodes.Status403Forbidden;
                }

                return Json(new
                {
                    success = false,
                    message = ex.Message,
                    errors = ErrorGlobal(ex.Message)
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar venta via AJAX {Id}", id);
                return Json(new
                {
                    success = false,
                    errors = ErrorGlobal("Error al actualizar la venta: " + ex.Message)
                });
            }
        }

        #endregion

        #region Eliminar

        // GET: Venta/Delete/5
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var venta = await _ventaService.GetByIdAsync(id);
                if (venta == null)
                {
                    _logger.LogWarning("Delete(GET) venta {Id} not found", id);
                    TempData["Error"] = "Venta no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                if (venta.Estado != EstadoVenta.Cotizacion && venta.Estado != EstadoVenta.Presupuesto)
                {
                    TempData["Error"] = "Solo se pueden eliminar ventas por confirmar.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                return View("Delete_tw", venta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar venta para eliminar: {Id}", id);
                TempData["Error"] = "Error al cargar la venta";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Venta/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "ventas", Accion = "delete")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                await _ventaService.DeleteAsync(id);
                TempData["Success"] = "Venta eliminada exitosamente";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar venta: {Id}", id);
                TempData["Error"] = "Error al eliminar la venta: " + ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        #endregion

        #region Confirmar

        // POST: Venta/PrepararVenta/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionActualizar, AccionAlternativa = AccionEditarBorrador)]
        public async Task<IActionResult> PrepararVenta(int id)
        {
            try
            {
                if (await DenegarSiNoPuedeEditarAsync(id) is { } denegado)
                    return denegado;

                var cajaGuard = await RedirigirSiCajaCerradaAsync(
                    "Debe abrir una caja antes de preparar una venta.",
                    nameof(Details),
                    new { id }, preparar: true);
                if (cajaGuard != null)
                {
                    return cajaGuard;
                }

                var resultado = await _ventaService.PrepararVentaDesdeCotizacionAsync(id);
                if (resultado)
                {
                    TempData["Success"] = "Venta preparada. Ya puede confirmarla antes de facturar.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                TempData["Error"] = "Venta no encontrada";
                return RedirectToAction(nameof(Index));
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "No se pudo preparar venta {Id}", id);
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al preparar venta {Id}", id);
                TempData["Error"] = "Error al preparar la venta: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        // POST: Venta/Confirmar/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Fase 4.9: confirmar exige ventas.confirm (ya no alcanza con ventas.create: el vendedor prepara, no confirma). Este endpoint confirma sin la
        // pantalla de revisión, así que además exige ventas.create (quien prepara y confirma: Gerente, Administrador, SuperAdmin; dos atributos = AND):
        // el cajero (solo confirm) confirma únicamente desde Venta/Confirmacion, que verifica la versión que revisó.
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionConfirmar)]
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionCrear)]
        public async Task<IActionResult> Confirmar(
            int id,
            bool aplicarExcepcionDocumental = false,
            string? motivoExcepcionDocumental = null)
        {
            return await EjecutarConfirmarVentaAsync(id, aplicarExcepcionDocumental, motivoExcepcionDocumental);
        }

        // GET: Venta/Confirmacion/5 — Fase 4.9 (circuito de permisos): confirmar, cobrar y facturar una venta preparada SIN poder editarla.
        // La venta y el crédito se muestran en solo lectura; solo se elige cómo cobra el cliente y si se factura. Exige turno de caja propio.
        [HttpGet]
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionConfirmar)]
        public async Task<IActionResult> Confirmacion(int id)
        {
            var cajaGuard = await RedirigirSiCajaCerradaAsync(
                "Abrí tu caja (turno propio) antes de confirmar una venta.", nameof(Details), new { id });
            if (cajaGuard != null)
                return cajaGuard;

            // La venta mostrada, el resumen del crédito y la huella que viaja en el formulario salen de UNA misma instantánea: lectura en una
            // transacción serializable (solo lectura). Sin ella, una edición entre la lectura mostrada y el cálculo de la huella haría confirmar
            // condiciones que el cajero no vio (la huella coincidiría con la base, no con la pantalla).
            VentaViewModel? venta;
            string? huella;
            CreditoConfirmacionResumen? credito;
            string? autorizacionDolaresInvalidada;
            try
            {
                await using var lectura = _context.Database.CurrentTransaction is null
                    ? await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable)
                    : null;

                venta = await _ventaService.GetByIdAsync(id);
                if (venta == null)
                {
                    TempData["Error"] = "Venta no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                if (!EstadosConfirmables.Contains(venta.Estado))
                {
                    TempData["Info"] = $"La venta está en estado {venta.EstadoDisplay}: no hay nada que confirmar.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                huella = await _ventaService.CalcularHuellaConfirmacionAsync(id);
                if (huella == null)
                {
                    TempData["Error"] = "Venta no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                credito = venta.CreditoId is { } creditoId ? await ResumirCreditoParaConfirmarAsync(creditoId, id) : null;
                // Aviso anticipado (no reemplaza la validación del servidor al confirmar): si la autorización en dólares ya no vale, se dice acá.
                autorizacionDolaresInvalidada = credito?.EnDolares == true ? await _ventaService.MotivoAutorizacionDolaresInvalidadaAsync(id) : null;
                if (lectura is not null)
                    await lectura.CommitAsync();
            }
            catch (System.Data.Common.DbException ex)
            {
                // Choque con una edición simultánea (p. ej. víctima de interbloqueo): no se muestra nada a medias.
                _logger.LogWarning(ex, "Confirmacion GET: lectura consistente de la venta {VentaId} interrumpida", id);
                TempData["Error"] = "La venta se estaba modificando mientras se abría la confirmación. Volvé a intentarlo.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var usuario = User ?? new ClaimsPrincipal(new ClaimsIdentity());
            return View("Confirmacion_tw", new VentaConfirmacionViewModel
            {
                Venta = venta,
                Huella = huella,
                PuedeFacturar = usuario.TienePermiso(ModuloVentas, AccionFacturar),
                Credito = credito,
                Bloqueos = BloqueosParaConfirmar(venta, credito, usuario, autorizacionDolaresInvalidada)
            });
        }

        // POST: Venta/Confirmacion/5 — no guarda la venta (no llama a UpdateAsync): confirma la que se mostró. La huella mostrada se verifica
        // dentro de la transacción de confirmación (ConfirmacionEsperada): si la venta o el crédito cambiaron, no se confirma nada.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionConfirmar)]
        public async Task<IActionResult> Confirmacion(
            int id,
            [FromForm] string? huella,
            [FromForm] string accionConfirmacion = "confirmar",
            [FromForm] TipoFactura tipoFactura = TipoFactura.B,
            [Bind(Prefix = CobroDolaresFormulario.Prefijo)] CobroDolaresFormulario? cobroDolares = null,
            [FromForm] Guid? claveConfirmacion = null)
        {
            if (accionConfirmacion is not ("confirmar" or "confirmar-facturar"))
                return BadRequest();

            var ventaAntes = await _ventaService.GetByIdAsync(id);
            if (ventaAntes == null)
            {
                TempData["Error"] = "Venta no encontrada";
                return RedirectToAction(nameof(Index));
            }

            // Reintento (o doble envío) del mismo formulario sobre la venta que ese envío ya confirmó: no se repite nada.
            if (claveConfirmacion is { } clave && clave != Guid.Empty && ventaAntes.ClaveConfirmacion == clave)
                return await ReanudarConfirmacionAsync(id, accionConfirmacion, tipoFactura, clave);

            var esperada = HttpContext?.RequestServices?.GetService<ConfirmacionEsperada>();
            if (string.IsNullOrWhiteSpace(huella) || esperada is null)
            {
                TempData["Error"] = "Falta la versión de la venta que revisaste. Volvé a abrir la confirmación.";
                return RedirectToAction(nameof(Confirmacion), new { id });
            }

            if (accionConfirmacion == "confirmar-facturar" && !TipoFacturaEmision.EsPermitido(tipoFactura))
            {
                TempData["Error"] = TipoFacturaEmision.MensajeInvalido;
                return RedirectToAction(nameof(Confirmacion), new { id });
            }

            if (MotivoMontoUsdInvalido(cobroDolares) is { } motivoMontoUsd)
            {
                TempData["Error"] = motivoMontoUsd;
                return RedirectToAction(nameof(Confirmacion), new { id });
            }

            esperada.HuellaVenta = huella;
            return await ProcesarAccionPostGuardadoAsync(id, accionConfirmacion, tipoFactura, cobroDolares, claveConfirmacion);
        }

        /// <summary>
        /// Error de lectura de los dólares billete (p. ej. «1.500», que puede ser 1,5 o 1500), o null si se puede seguir. El campo viaja aunque se
        /// cobre en pesos (el panel queda oculto): si no se eligieron dólares no se usa, y su error se descarta para no bloquear la venta.
        /// </summary>
        private string? MotivoMontoUsdInvalido(CobroDolaresFormulario? cobroDolares)
        {
            const string campo = CobroDolaresFormulario.Prefijo + "." + nameof(CobroDolaresFormulario.MontoUsd);
            if (cobroDolares?.EligioDolares != true)
            {
                ModelState.Remove(campo);
                return null;
            }

            return ModelState.TryGetValue(campo, out var entrada) ? entrada.Errors.FirstOrDefault()?.ErrorMessage : null;
        }

        private static readonly EstadoVenta[] EstadosConfirmables =
            [EstadoVenta.Cotizacion, EstadoVenta.Presupuesto, EstadoVenta.PendienteRequisitos, EstadoVenta.PendienteFinanciacion];

        /// <summary>Condiciones del crédito configurado, para mostrarlas en solo lectura (incluye los créditos en dólares).</summary>
        private async Task<CreditoConfirmacionResumen?> ResumirCreditoParaConfirmarAsync(int creditoId, int ventaId)
        {
            var c = await _context.Creditos.ConCreditosEnDolares().AsNoTracking()
                .Where(x => x.Id == creditoId && !x.IsDeleted)
                .Select(x => new
                {
                    x.Numero, x.Modalidad, x.Estado, x.CantidadCuotas, x.TasaInteres, x.MontoAprobado, x.GastosAdministrativos,
                    x.MontoFinanciadoUsd, x.GastosAdministrativosUsd, x.AnticipoPactoUsd, x.AnticipoBilletePactoUsd, x.TipoCambioOrigen,
                    x.FechaPrimeraCuota, x.AutorizacionDolaresPor, x.AutorizacionDolaresUtc, x.AceptacionDolaresPor
                })
                .FirstOrDefaultAsync();
            if (c == null)
                return null;

            var configuradoPor = await _context.Ventas.AsNoTracking()
                .Where(v => v.Id == ventaId)
                .Select(v => v.UsuarioSolicita)
                .FirstOrDefaultAsync();
            decimal? interesUsd = c.MontoFinanciadoUsd is { } fin
                ? Math.Round(fin * c.TasaInteres / 100m, 2, MidpointRounding.AwayFromZero)
                : null;
            decimal? totalUsd = c.MontoFinanciadoUsd is { } financiado ? financiado + interesUsd!.Value + (c.GastosAdministrativosUsd ?? 0m) : null;
            var contrato = await _contratoVentaCreditoService.ExisteContratoGeneradoAsync(ventaId);

            return new CreditoConfirmacionResumen(
                c.Numero, c.Modalidad, c.Estado, c.CantidadCuotas, c.TasaInteres, c.MontoAprobado, c.GastosAdministrativos,
                c.MontoFinanciadoUsd, interesUsd, c.GastosAdministrativosUsd, totalUsd, c.AnticipoPactoUsd, c.AnticipoBilletePactoUsd,
                c.TipoCambioOrigen, c.FechaPrimeraCuota, configuradoPor, c.AutorizacionDolaresPor, c.AutorizacionDolaresUtc,
                c.AceptacionDolaresPor, contrato);
        }

        /// <summary>Lo que falta para confirmar (se muestra; las reglas reales las vuelve a aplicar la confirmación).</summary>
        private static List<string> BloqueosParaConfirmar(
            VentaViewModel venta, CreditoConfirmacionResumen? credito, ClaimsPrincipal usuario, string? autorizacionDolaresInvalidada = null)
        {
            var bloqueos = new List<string>();
            if (venta.RequiereAutorizacion && venta.EstadoAutorizacion != EstadoAutorizacionVenta.Autorizada)
                bloqueos.Add("La venta espera autorización: la autoriza un gerente desde el detalle de la venta.");

            // VP-05: sin el permiso de facturar no hay cómo confirmarla (el servidor rechaza confirmar sin facturar una venta en dólares).
            if (VentaConfirmacionViewModel.SeFacturaAlConfirmar(venta) && !usuario.TienePermiso(ModuloVentas, AccionFacturar))
                bloqueos.Add("Una venta en dólares se confirma y se factura en el mismo paso: la confirma un usuario con permiso para facturar.");

            if (venta.TipoPago != TipoPago.CreditoPersonal)
                return bloqueos;

            if (credito == null || venta.Estado == EstadoVenta.PendienteFinanciacion || !venta.CreditoConfigurado)
            {
                bloqueos.Add("El crédito todavía no está configurado: lo configura el vendedor (o el gerente, si es en dólares).");
                return bloqueos;
            }

            // Etapa 2 (E-04): también en dólares.
            if (!credito.ContratoGenerado)
                bloqueos.Add("Falta generar e imprimir el contrato del crédito (lo hace quien preparó la venta).");

            if (credito.EnDolares && !string.IsNullOrWhiteSpace(autorizacionDolaresInvalidada))
                bloqueos.Add(autorizacionDolaresInvalidada);

            if (credito.EnDolares && credito.AutorizadoPor == null
                && !usuario.TienePermiso(PermisoCreditosDolares.Modulo, PermisoCreditosDolares.Accion))
                bloqueos.Add("Este crédito en dólares se configuró antes de registrar autorizaciones: hay que volver a configurarlo "
                    + "(alguien con el permiso para otorgar créditos en dólares) o confirmarlo con ese permiso.");

            return bloqueos;
        }

        // Lógica real de "Confirmar", extraída para reutilizarla desde Edit(POST) (botón
        // "Confirmar venta" del wizard de edición): guardar y confirmar en un solo submit
        // sin duplicar toda esta lógica de negocio (crédito personal, contrato, excepción
        // documental, cobro de 1ª cuota, etc.).
        private async Task<IActionResult> EjecutarConfirmarVentaAsync(
            int id,
            bool aplicarExcepcionDocumental,
            string? motivoExcepcionDocumental,
            CobroDolaresFormulario? cobroDolares = null,
            Guid? claveConfirmacion = null)
        {
            try
            {
                var cajaGuard = await RedirigirSiCajaCerradaAsync(
                    "Debe abrir una caja antes de confirmar una venta.",
                    nameof(Details),
                    new { id });
                if (cajaGuard != null)
                {
                    return cajaGuard;
                }

                _logger.LogInformation(
                    "Confirmar(POST) venta {Id} requested. User:{User}",
                    id,
                    _currentUser.GetUsername());

                var venta = await _ventaService.GetByIdAsync(id);
                if (venta == null)
                {
                    _logger.LogWarning("Confirmar(POST) venta {Id} not found", id);
                    TempData["Error"] = "Venta no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                // Para crédito personal, flujo simplificado
                _logger.LogInformation(
                    "Confirmar(POST) venta {Id} loaded. Estado:{Estado} TipoPago:{TipoPago} RequiereAutorizacion:{RequiereAutorizacion} EstadoAutorizacion:{EstadoAutorizacion}",
                    id,
                    venta.Estado,
                    venta.TipoPago,
                    venta.RequiereAutorizacion,
                    venta.EstadoAutorizacion);

                var cobro = cobroDolares?.ACobro();
                if (cobro is not null && venta.TipoPago != TipoPago.Efectivo)
                    throw new InvalidOperationException("Solo una venta en efectivo se puede cobrar en dólares billete al confirmarla.");

                if (venta.TipoPago == TipoPago.CreditoPersonal)
                {
                    return await ConfirmarVentaCreditoPersonalAsync(
                        venta, id, aplicarExcepcionDocumental, motivoExcepcionDocumental);
                }

                // Para otros tipos de pago
                var resultado = claveConfirmacion is null
                    ? await _ventaService.ConfirmarVentaAsync(id, cobro)
                    : await _ventaService.ConfirmarVentaAsync(id, cobro, claveConfirmacion);
                _logger.LogInformation(
                    "Confirmar(POST) venta {Id} resultado confirmacion {Resultado}",
                    id,
                    resultado);
                if (resultado)
                {
                    TempData["Success"] = cobro is null
                        ? "Venta confirmada exitosamente. El stock ha sido descontado."
                        : $"Venta confirmada y cobrada {DescribirCobroDolares(cobro)}. El stock ha sido descontado.";
                }
                else
                {
                    TempData["Error"] = "No se pudo confirmar la venta";
                }
            }
            catch (CondicionesPagoVentaException ex)
            {
                _logger.LogWarning(ex, "Venta {Id} rechazada por condiciones de pago al confirmar", id);
                TempData["Error"] = CrearMensajePresentacionCondicionesPago(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al confirmar venta: {Id}", id);
                TempData["Error"] = "Error al confirmar la venta: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        /// <summary>
        /// Confirmación de una venta con crédito personal (reglas 1-4). Siempre devuelve un redirect;
        /// las excepciones las maneja el caller (EjecutarConfirmarVentaAsync).
        /// </summary>
        private async Task<IActionResult> ConfirmarVentaCreditoPersonalAsync(
            VentaViewModel venta,
            int id,
            bool aplicarExcepcionDocumental,
            string? motivoExcepcionDocumental)
        {
            var returnToVentaDetailsUrl = Url.Action(nameof(Details), new { id });

            // REGLA 1: Si está en PendienteFinanciacion → debe configurar primero
            if (venta.Estado == EstadoVenta.PendienteFinanciacion)
            {
                if (!venta.CreditoId.HasValue)
                {
                    _logger.LogWarning(
                        "Confirmar(POST) venta {Id} sin CreditoId en PendienteFinanciacion",
                        id);
                    TempData["Error"] = "La venta no tiene crédito asociado. Error de datos.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                _logger.LogInformation(
                    "Confirmar(POST) venta {Id} pendiente financiacion, redirigiendo a configuracion",
                    id);
                TempData["Warning"] = "Debe configurar el plan de financiamiento antes de confirmar.";
                return RedirectToAction(
                    "ConfigurarVenta",
                    "Credito",
                    new { id = venta.CreditoId.Value, ventaId = venta.Id, returnUrl = returnToVentaDetailsUrl });
            }

            // Verificar que tiene crédito asociado
            if (!venta.CreditoId.HasValue)
            {
                _logger.LogWarning(
                    "Confirmar(POST) venta {Id} sin CreditoId en flujo credito personal",
                    id);
                TempData["Error"] = "La venta con crédito personal debe tener un crédito asociado.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var credito = await ObtenerCreditoParaConfiguracionAsync(venta.CreditoId.Value);

            // REGLA 2: Si el crédito ya está Generado/Activo → venta ya confirmada
            if (credito != null && (credito.Estado == EstadoCredito.Generado ||
                                    credito.Estado == EstadoCredito.Activo ||
                                    credito.Estado == EstadoCredito.Finalizado))
            {
                _logger.LogInformation(
                    "Confirmar(POST) venta {Id} ya confirmada con credito {EstadoCredito}",
                    id,
                    credito.Estado);
                TempData["Info"] = "Esta venta ya fue confirmada con crédito generado.";
                return RedirectToAction(nameof(Details), new { id });
            }

            // REGLA 3: Si financiación NO configurada → redirigir a configurar
            if (!venta.FinanciamientoConfigurado &&
                (credito == null || credito.Estado == EstadoCredito.PendienteConfiguracion))
            {
                _logger.LogInformation(
                    "Confirmar(POST) venta {Id} sin financiamiento configurado, redirigiendo a configuracion",
                    id);
                TempData["Warning"] = "El crédito debe configurarse antes de confirmar la venta.";
                return RedirectToAction(
                    "ConfigurarVenta",
                    "Credito",
                    new { id = venta.CreditoId.Value, ventaId = venta.Id, returnUrl = returnToVentaDetailsUrl });
            }

            // REGLA 3.5: Crédito configurado → contrato obligatorio antes de confirmar. Etapa 2 (E-04): también en dólares (su contrato se emite donde
            // C-12 está abierto; fuera de ahí un crédito en dólares tampoco se otorga).
            var contratoGenerado = await _contratoVentaCreditoService.ExisteContratoGeneradoAsync(id);
            if (!contratoGenerado)
            {
                _logger.LogInformation(
                    "Confirmar(POST) venta {Id}: contrato no generado, redirigiendo a Preparar",
                    id);
                TempData["Warning"] = "Debe generar e imprimir el contrato antes de confirmar la operación con Crédito Personal.";
                return RedirectToAction("Preparar", "ContratoVentaCredito", new { ventaId = id });
            }

            // REGLA 4: Financiación configurada → confirmar y generar cuotas
            var validacionConfirmacion = await _validacionVentaService.ValidarConfirmacionVentaAsync(id);
            var (redireccion, excepcionDocumentalAplicada) = await ResolverExcepcionDocumentalAlConfirmarAsync(
                venta, id, validacionConfirmacion, aplicarExcepcionDocumental, motivoExcepcionDocumental);
            if (redireccion != null)
            {
                return redireccion;
            }

            if (validacionConfirmacion.NoViable || validacionConfirmacion.PendienteRequisitos)
            {
                TempData["Error"] = validacionConfirmacion.MensajeResumen;
                return RedirectToAction(nameof(Details), new { id });
            }

            var resultadoCredito = await _ventaService.ConfirmarVentaCreditoAsync(id);
            _logger.LogInformation(
                "Confirmar(POST) venta {Id} resultado confirmacion credito {Resultado}",
                id,
                resultadoCredito);
            if (resultadoCredito)
            {
                var tempDataKey = excepcionDocumentalAplicada ? "Warning" : "Success";
                var mensajeConfirmacion = excepcionDocumentalAplicada
                    ? "Venta confirmada por excepción documental autorizada. Crédito generado con cuotas."
                    : "Venta confirmada. Crédito generado con cuotas.";

                (mensajeConfirmacion, tempDataKey) = await CobrarPrimeraCuotaAlConfirmarAsync(
                    venta, id, mensajeConfirmacion, tempDataKey);

                TempData[tempDataKey] = mensajeConfirmacion;
            }
            else
            {
                TempData["Error"] = "No se pudo confirmar la venta con crédito";
            }
            return RedirectToAction(nameof(Details), new { id });
        }

        /// <summary>
        /// Decide si la validación de confirmación se levanta por excepción documental: la aplica el
        /// usuario ahora (con permiso y motivo), o se reutiliza una ya registrada/autorizada formalmente.
        /// Devuelve un redirect cuando hay que cortar el flujo (motivo faltante o fallo de auditoría).
        /// </summary>
        private async Task<(IActionResult? Redireccion, bool Aplicada)> ResolverExcepcionDocumentalAlConfirmarAsync(
            VentaViewModel venta,
            int id,
            ValidacionVentaResult validacionConfirmacion,
            bool aplicarExcepcionDocumental,
            string? motivoExcepcionDocumental)
        {
            var usuarioActual = User ?? new ClaimsPrincipal(new ClaimsIdentity());
            var puedeAplicarExcepcionDocumental = usuarioActual.TienePermiso(ModuloVentas, AccionAutorizar);
            var excepcionDocumentalRegistrada = !string.IsNullOrWhiteSpace(venta.MotivoAutorizacion)
                && venta.MotivoAutorizacion.Contains("EXCEPCION_DOC|", StringComparison.Ordinal);
            var autorizacionFormalDocumental = venta.RequiereAutorizacion
                && venta.EstadoAutorizacion == EstadoAutorizacionVenta.Autorizada
                && venta.RazonesAutorizacion.Any(r => r.Tipo == TipoRazonAutorizacion.DocumentacionVencida);
            var soloDocumentacionFaltante = validacionConfirmacion.RequisitosPendientes.Any()
                && validacionConfirmacion.RequisitosPendientes.All(r =>
                    r.Tipo == TipoRequisitoPendiente.DocumentacionFaltante);

            if (aplicarExcepcionDocumental && puedeAplicarExcepcionDocumental && soloDocumentacionFaltante)
            {
                if (string.IsNullOrWhiteSpace(motivoExcepcionDocumental))
                {
                    TempData["Error"] = "Debe ingresar un motivo para aplicar la excepción documental.";
                    return (RedirectToAction(nameof(Details), new { id }), false);
                }

                var usuarioAutoriza = _currentUser.GetUsername();
                var motivoNormalizado = motivoExcepcionDocumental.Trim();
                var auditoriaRegistrada = await _ventaService.RegistrarExcepcionDocumentalAsync(
                    id,
                    usuarioAutoriza,
                    motivoNormalizado);

                if (!auditoriaRegistrada)
                {
                    TempData["Error"] = "No se pudo registrar la auditoría de excepción documental.";
                    return (RedirectToAction(nameof(Details), new { id }), false);
                }

                validacionConfirmacion.NoViable = false;
                validacionConfirmacion.PendienteRequisitos = false;

                _logger.LogWarning(
                    "Confirmar(POST) venta {Id}: se aplica excepción documental por usuario {Usuario}. Motivo: {Motivo}",
                    id,
                    usuarioAutoriza,
                    motivoNormalizado);
                return (null, true);
            }

            if ((excepcionDocumentalRegistrada || autorizacionFormalDocumental) && soloDocumentacionFaltante)
            {
                validacionConfirmacion.NoViable = false;
                validacionConfirmacion.PendienteRequisitos = false;

                _logger.LogInformation(
                    "Confirmar(POST) venta {Id}: se reutiliza excepción documental ya autorizada (traza de confirmación o autorización formal de creación).",
                    id);
                return (null, true);
            }

            return (null, false);
        }

        /// <summary>
        /// F2 (Micro-lote 6): la decisión de cobrar la 1ª cuota se tomó y persistió en la configuración del
        /// crédito. Acá se lee de la base (server-authoritative, no del payload) y se ejecuta reutilizando
        /// PagarCuota (aplica recargo del medio e impacta en caja). El servidor revalida vence-hoy, saldo,
        /// medio y caja. Un fallo del cobro NO revierte la venta/crédito ya confirmados: se informa en el mensaje.
        /// </summary>
        private async Task<(string Mensaje, string TempDataKey)> CobrarPrimeraCuotaAlConfirmarAsync(
            VentaViewModel venta,
            int id,
            string mensajeConfirmacion,
            string tempDataKey)
        {
            var decisionCredito = venta.CreditoId.HasValue
                ? await _creditoService.GetByIdAsync(venta.CreditoId.Value)
                : null; // un crédito en dólares no es visible acá: su primera cuota no se cobra al confirmar (4.3)

            if (decisionCredito?.CobrarPrimeraCuotaSolicitada == true && venta.CreditoId.HasValue)
            {
                try
                {
                    var cobro = await _creditoService.CobrarPrimeraCuotaAlGenerarAsync(
                        venta.CreditoId.Value,
                        decisionCredito.MedioPagoPrimeraCuota);

                    switch (cobro.Estado)
                    {
                        case EstadoCobroPrimeraCuota.Cobrada:
                            mensajeConfirmacion += $" Se cobró la 1ª cuota: {cobro.Total:C2} ({cobro.MedioPago}).";
                            break;
                        case EstadoCobroPrimeraCuota.Error:
                            mensajeConfirmacion += " No se pudo cobrar la 1ª cuota; podés cobrarla desde el detalle.";
                            tempDataKey = "Warning";
                            break;
                        default:
                            mensajeConfirmacion += " La 1ª cuota no se cobró: " + (cobro.Mensaje ?? "no corresponde.");
                            break;
                    }
                }
                catch (Exception exCobro)
                {
                    _logger.LogError(exCobro, "Error al cobrar 1ª cuota al confirmar venta {Id}", id);
                    mensajeConfirmacion += " No se pudo cobrar la 1ª cuota: " + exCobro.Message;
                    tempDataKey = "Warning";
                }
            }

            return (mensajeConfirmacion, tempDataKey);
        }
        #endregion

        #region Cancelar

        // GET: Venta/Cancelar/5
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionCancelar)]
        public async Task<IActionResult> Cancelar(int id)
        {
            try
            {
                var cajaGuard = await RedirigirSiCajaCerradaAsync(
                    "Debe abrir una caja antes de operar sobre ventas.",
                    nameof(Details),
                    new { id });
                if (cajaGuard != null)
                {
                    return cajaGuard;
                }

                var venta = await _ventaService.GetByIdAsync(id);
                if (venta == null)
                {
                    TempData["Error"] = "Venta no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                return AbrirEnDetalle(id, "cancelar");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar venta para cancelar: {Id}", id);
                TempData["Error"] = "Error al cargar la venta";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Venta/Cancelar/5
        [HttpPost, ActionName("Cancelar")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionCancelar)]
        public async Task<IActionResult> CancelarConfirmed(int id, string motivo)
        {
            try
            {
                var cajaGuard = await RedirigirSiCajaCerradaAsync(
                    "Debe abrir una caja antes de operar sobre ventas.",
                    nameof(Details),
                    new { id });
                if (cajaGuard != null)
                {
                    return cajaGuard;
                }

                if (string.IsNullOrWhiteSpace(motivo))
                {
                    TempData["Error"] = "Debe indicar el motivo de la cancelación";
                    return RedirectToAction(nameof(Cancelar), new { id });
                }

                var resultado = await _ventaService.CancelarVentaAsync(id, motivo);
                if (resultado)
                {
                    TempData["Success"] = "Venta cancelada. El stock y las unidades físicas asociadas están disponibles.";
                }
                else
                {
                    TempData["Error"] = "No se pudo cancelar la venta";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cancelar venta: {Id}", id);
                TempData["Error"] = "Error al cancelar la venta: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        #endregion

        #region Envío

        // POST: Venta/CambiarEstadoEnvio/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionActualizar)]
        public async Task<IActionResult> CambiarEstadoEnvio(int id, EstadoEnvio estado, string? motivo, DateTime? fechaProgramada = null, string? volverA = null)
        {
            try
            {
                var cajaGuard = await RedirigirSiCajaCerradaAsync(
                    "Debe abrir una caja antes de operar sobre ventas.",
                    nameof(Details),
                    new { id });
                if (cajaGuard != null)
                {
                    return cajaGuard;
                }

                var resultado = await _ventaEnvioService.CambiarEstadoAsync(
                    id, estado, motivo, _currentUser.GetUsername(), fechaProgramada);

                if (resultado.Exitoso)
                {
                    TempData["Success"] = $"Envío actualizado a \"{resultado.Envio!.Estado}\".";
                }
                else
                {
                    TempData["Error"] = resultado.Error;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cambiar estado de envío de la venta {Id}", id);
                TempData["Error"] = "Error al actualizar el estado del envío: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id, volverA = volverA == "envios" ? volverA : null });
        }

        #endregion

        #region Autorizar / Rechazar

        // GET: Venta/Autorizar/5
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionAutorizar)]
        public async Task<IActionResult> Autorizar(int id)
        {
            try
            {
                var venta = await _ventaService.GetByIdAsync(id);
                if (venta == null)
                {
                    TempData["Error"] = "Venta no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                if (venta.EstadoAutorizacion != EstadoAutorizacionVenta.PendienteAutorizacion)
                {
                    TempData["Error"] = "La venta no está pendiente de autorización";
                    return RedirectToAction(nameof(Details), new { id });
                }

                return AbrirEnDetalle(id, "autorizar");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar venta para autorizar: {Id}", id);
                TempData["Error"] = "Error al cargar la venta";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Venta/Autorizar/5
        [HttpPost, ActionName("Autorizar")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionAutorizar)]
        public async Task<IActionResult> AutorizarConfirmed(int id, string motivo, int[]? razones = null)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(motivo))
                {
                    TempData["Error"] = "Debe indicar el motivo de la autorización";
                    return RedirectToAction(nameof(Autorizar), new { id });
                }

                // D-02: cada razón se autoriza de forma expresa. Un tipo que no existe nunca llega al servicio como valor válido.
                IReadOnlyCollection<TipoRazonAutorizacion>? tiposAutorizados = null;
                if (razones != null && razones.Length > 0)
                {
                    if (razones.Any(r => !Enum.IsDefined(typeof(TipoRazonAutorizacion), r)))
                    {
                        TempData["Error"] = "La lista de razones a autorizar no es válida.";
                        return RedirectToAction(nameof(Autorizar), new { id });
                    }

                    tiposAutorizados = razones.Select(r => (TipoRazonAutorizacion)r).ToList();
                }

                var usuarioAutoriza = _currentUser.GetUsername();

                var resultado = await _ventaService.AutorizarVentaAsync(id, usuarioAutoriza, motivo, tiposAutorizados);
                if (resultado)
                {
                    var actual = await _ventaService.GetByIdAsync(id);
                    var faltan = actual?.EstadoAutorizacion == EstadoAutorizacionVenta.PendienteAutorizacion
                        ? actual.RazonesAutorizacion.Where(r => !r.Autorizada).Select(r => r.TipoDisplay).ToList()
                        : new List<string>();
                    if (faltan.Count > 0)
                    {
                        TempData["Success"] = "Se registró la autorización de las razones indicadas. La venta sigue pendiente: falta autorizar " + string.Join("; ", faltan) + ".";
                    }
                    else
                    {
                        TempData["Success"] = "Venta autorizada exitosamente";
                    }
                }
                else
                {
                    TempData["Error"] = "No se pudo autorizar la venta";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al autorizar venta: {Id}", id);
                TempData["Error"] = "Error al autorizar la venta: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        // GET: Venta/Rechazar/5
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionRechazar)]
        public async Task<IActionResult> Rechazar(int id)
        {
            try
            {
                var venta = await _ventaService.GetByIdAsync(id);
                if (venta == null)
                {
                    TempData["Error"] = "Venta no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                if (venta.EstadoAutorizacion != EstadoAutorizacionVenta.PendienteAutorizacion)
                {
                    TempData["Error"] = "La venta no está pendiente de autorización";
                    return RedirectToAction(nameof(Details), new { id });
                }

                return AbrirEnDetalle(id, "rechazar");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar venta para rechazar: {Id}", id);
                TempData["Error"] = "Error al cargar la venta";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Venta/Rechazar/5
        [HttpPost, ActionName("Rechazar")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionRechazar)]
        public async Task<IActionResult> RechazarConfirmed(int id, string motivo)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(motivo))
                {
                    TempData["Error"] = "Debe indicar el motivo del rechazo";
                    return RedirectToAction(nameof(Rechazar), new { id });
                }

                var usuarioAutoriza = _currentUser.GetUsername();

                var resultado = await _ventaService.RechazarVentaAsync(id, usuarioAutoriza, motivo);
                if (resultado)
                {
                    TempData["Success"] = "Venta rechazada";
                }
                else
                {
                    TempData["Error"] = "No se pudo rechazar la venta";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al rechazar venta: {Id}", id);
                TempData["Error"] = "Error al rechazar la venta: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        #endregion

        #region Facturar

        // GET: Venta/Facturar/5
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionFacturar)]
        public async Task<IActionResult> Facturar(int id)
        {
            try
            {
                var cajaGuard = await RedirigirSiCajaCerradaAsync(
                    "Debe abrir una caja antes de facturar una venta.",
                    nameof(Details),
                    new { id });
                if (cajaGuard != null)
                {
                    return cajaGuard;
                }

                var venta = await _ventaService.GetByIdAsync(id);
                if (venta == null)
                {
                    TempData["Error"] = "Venta no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                if (venta.Estado != EstadoVenta.Confirmada)
                {
                    TempData["Error"] = "Solo se pueden facturar ventas confirmadas";
                    return RedirectToAction(nameof(Details), new { id });
                }

                if (venta.RequiereAutorizacion && venta.EstadoAutorizacion != EstadoAutorizacionVenta.Autorizada)
                {
                    TempData["Error"] = "La venta requiere autorización antes de ser facturada";
                    return RedirectToAction(nameof(Details), new { id });
                }

                var facturaViewModel = CrearFacturaViewModel(venta);

                ViewBag.Venta = venta;
                ViewBag.TiposFactura = TipoFacturaEmision.CrearSelectList(facturaViewModel.Tipo);

                return View("Facturar_tw", facturaViewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar formulario de facturación: {Id}", id);
                TempData["Error"] = "Error al cargar el formulario";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Venta/Facturar
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionFacturar)]
        public async Task<IActionResult> Facturar(FacturaViewModel facturaViewModel)
        {
            try
            {
                var cajaGuard = await RedirigirSiCajaCerradaAsync(
                    "Debe abrir una caja antes de facturar una venta.",
                    nameof(Details),
                    new { id = facturaViewModel.VentaId });
                if (cajaGuard != null)
                {
                    return cajaGuard;
                }

                if (!TipoFacturaEmision.EsPermitido(facturaViewModel.Tipo))
                {
                    ModelState.AddModelError(nameof(FacturaViewModel.Tipo), TipoFacturaEmision.MensajeInvalido);
                }

                if (!ModelState.IsValid)
                {
                    var venta = await _ventaService.GetByIdAsync(facturaViewModel.VentaId);
                    ViewBag.Venta = venta;
                    ViewBag.TiposFactura = TipoFacturaEmision.CrearSelectList(facturaViewModel.Tipo);
                    return View("Facturar_tw", facturaViewModel);
                }

                var resultado = await _ventaService.FacturarVentaAsync(facturaViewModel.VentaId, facturaViewModel);
                if (resultado)
                {
                    TempData["Success"] = "Factura generada exitosamente";
                    return RedirectToAction(nameof(Details), new { id = facturaViewModel.VentaId });
                }
                else
                {
                    TempData["Error"] = "No se pudo generar la factura";
                }
            }
            catch (InvalidOperationException ex)
            {
                // Rechazo de negocio (crédito no generado, caja cerrada, estado inválido, etc.): el mensaje es
                // propio del servicio y se muestra en Details, que sí renderiza TempData (antes se perdía en el redirect).
                _logger.LogWarning(ex, "Facturación rechazada para la venta {Id}", facturaViewModel.VentaId);
                TempData["Error"] = "No se pudo facturar la venta: " + ex.Message;
                return RedirectToAction(nameof(Details), new { id = facturaViewModel.VentaId });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al facturar venta");
                TempData["Error"] = "Error inesperado al generar la factura. Intentá nuevamente.";
                return RedirectToAction(nameof(Details), new { id = facturaViewModel.VentaId });
            }

            return RedirectToAction(nameof(Index));
        }

        // Confirmar + facturar en un paso (mostrador). Sólo la invoca Edit(POST) cuando el
        // operador tilda "Facturar" al confirmar desde el wizard; ya no existe una acción
        // pública propia (Venta/ConfirmarYFacturar fue retirada: ningún formulario la posteaba).
        private async Task<IActionResult> EjecutarConfirmarYFacturarAsync(int id, TipoFactura tipo, CobroDolaresFormulario? cobroDolares = null, Guid? claveConfirmacion = null)
        {
            // Antes de cualquier efecto (confirmar descuenta stock): tipo inválido => nada se procesa.
            if (!TipoFacturaEmision.EsPermitido(tipo))
            {
                TempData["Error"] = TipoFacturaEmision.MensajeInvalido;
                return RedirectToAction(nameof(Details), new { id });
            }

            try
            {
                var cajaGuard = await RedirigirSiCajaCerradaAsync(
                    "Debe abrir una caja antes de confirmar y facturar una venta.",
                    nameof(Details),
                    new { id });
                if (cajaGuard != null)
                {
                    return cajaGuard;
                }

                var venta = await _ventaService.GetByIdAsync(id);
                if (venta == null)
                {
                    TempData["Error"] = "Venta no encontrada";
                    return RedirectToAction(nameof(Index));
                }

                if (venta.TipoPago == TipoPago.CreditoPersonal)
                {
                    TempData["Error"] = "Las ventas con crédito personal no se pueden facturar en un solo paso. Use el flujo de confirmación con contrato.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                _logger.LogInformation(
                    "ConfirmarYFacturar(POST) venta {Id}. Estado:{Estado} TipoPago:{TipoPago} User:{User}",
                    id,
                    venta.Estado,
                    venta.TipoPago,
                    _currentUser.GetUsername());

                var cobro = cobroDolares?.ACobro();
                var facturaViewModel = new FacturaViewModel
                {
                    VentaId = id,
                    FechaEmision = RelojComercial.Sistema.InicioDiaComercial,
                    Tipo = tipo
                };

                // Fase 4.9: confirmar, cobrar y facturar en UNA transacción. Si la factura falla, no queda nada confirmado.
                var resultado = await _ventaService.ConfirmarYFacturarAsync(id, cobro, facturaViewModel, claveConfirmacion);
                if (!resultado.Confirmada)
                {
                    TempData["Error"] = "No se pudo confirmar la venta; no se generó la factura.";
                }
                else if (resultado.YaProcesada)
                {
                    TempData["Info"] = $"La venta ya había quedado confirmada y facturada con este mismo envío ({resultado.NumeroFactura}): no se repitió nada.";
                }
                else
                {
                    TempData["Success"] = cobro is null
                        ? "Venta confirmada y facturada en un solo paso. El stock fue descontado."
                        : $"Venta confirmada, cobrada {DescribirCobroDolares(cobro)} y facturada en un solo paso. El stock fue descontado.";
                }

                return RedirectToAction(nameof(Details), new { id });
            }
            catch (CondicionesPagoVentaException ex)
            {
                _logger.LogWarning(ex, "Venta {Id} rechazada por condiciones de pago en ConfirmarYFacturar", id);
                TempData["Error"] = CrearMensajePresentacionCondicionesPago(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "ConfirmarYFacturar venta {Id} bloqueada", id);
                TempData["Error"] = ex.Message + " No se confirmó ni se facturó nada: podés corregirlo y volver a intentar.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al confirmar y facturar venta {Id}", id);
                TempData["Error"] = "Error al confirmar y facturar la venta: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = ModuloVentas, Accion = AccionFacturar)]
        public async Task<IActionResult> AnularFactura(int facturaId, string motivo)
        {
            try
            {
                var cajaGuard = await RedirigirSiCajaCerradaAsync(
                    "Debe abrir una caja antes de operar sobre ventas.",
                    nameof(Index));
                if (cajaGuard != null)
                {
                    return cajaGuard;
                }

                if (string.IsNullOrWhiteSpace(motivo))
                {
                    TempData["Error"] = "Debe indicar el motivo de la anulación.";
                    return RedirectToAction(nameof(Index));
                }

                var ventaId = await _ventaService.AnularFacturaAsync(facturaId, motivo);
                if (!ventaId.HasValue)
                {
                    TempData["Error"] = "Factura no encontrada.";
                    return RedirectToAction(nameof(Index));
                }

                TempData["Success"] = "Factura anulada exitosamente.";
                return RedirectToAction(nameof(Details), new { id = ventaId.Value });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Intento inválido de anular factura {FacturaId}", facturaId);
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al anular factura {FacturaId}", facturaId);
                TempData["Error"] = "Error al anular la factura: " + ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> ComprobanteFactura(int facturaId)
        {
            // DESCUENTO-PERMISO-03: la factura emitida no se altera ni se censura; si contiene descuentos comerciales
            // y el usuario no tiene ventas.discount, simplemente no se le entrega (mismo 403 que un permiso faltante).
            var visibilidad = HttpContext.RequestServices.GetRequiredService<IDescuentoVisibilidadService>();
            if (await visibilidad.DebeDenegarFacturaAsync(facturaId))
            {
                return Forbid();
            }

            var factura = await _context.Facturas
                .AsNoTracking()
                .Include(f => f.Venta)
                    .ThenInclude(v => v.Cliente)
                .Include(f => f.Venta)
                    .ThenInclude(v => v.DatosTarjeta)
                .Include(f => f.Venta)
                    .ThenInclude(v => v.Envio)
                .Include(f => f.Venta)
                    .ThenInclude(v => v.Detalles.Where(d => !d.IsDeleted))
                    .ThenInclude(d => d.Producto)
                .FirstOrDefaultAsync(f => f.Id == facturaId && !f.IsDeleted);

            if (factura == null)
            {
                return NotFound();
            }

            var viewModel = FacturaComprobanteBuilder.Build(factura);
            viewModel.CobroEnDolares = await TheBuryProject.Services.Moneda.CobroEnDolaresComprobante.TextoAsync(_context, factura.VentaId);
            return View("ComprobanteFactura_tw", viewModel);
        }

        #endregion

        #region Métodos privados

        private async Task CargarViewBags(
            int? clienteIdSeleccionado = null,
            IEnumerable<int>? productoIdsIncluidos = null,
            TipoPago? tipoPagoSeleccionado = null)
        {
            await _viewBagBuilder.CargarAsync(
                ViewBag,
                clienteIdSeleccionado,
                productoIdsIncluidos,
                tipoPagoSeleccionado: tipoPagoSeleccionado);
        }

        private Dictionary<string, string[]> ErroresDeModelState() =>
            ModelState
                .Where(k => k.Value?.Errors.Any() == true)
                .ToDictionary(
                    k => k.Key,
                    k => k.Value!.Errors.Select(e => e.ErrorMessage).ToArray());

        /// <summary>
        /// Fase 4.9 (circuito de permisos): null si el usuario puede modificar la venta (<c>ventas.update</c>, o <c>ventas.editdraft</c> sobre un
        /// borrador propio o asignado en estado editable, validado en el servidor); si no, el motivo. Sin el servicio (dobles de prueba) solo
        /// pasa <c>ventas.update</c>.
        /// </summary>
        private async Task<string?> MotivoParaNoEditarAsync(int id)
        {
            var autorizacion = HttpContext?.RequestServices?.GetService<IVentaEdicionAutorizacion>();
            if (autorizacion is not null)
                return await autorizacion.MotivoParaNoEditarAsync(id);

            return (User ?? new ClaimsPrincipal(new ClaimsIdentity())).TienePermiso(ModuloVentas, AccionActualizar)
                ? null
                : VentaEdicionAutorizacion.MensajeSinPermiso;
        }

        /// <summary>
        /// Acceso directo a la edición de una venta ajena (o sin permiso): 403. Una venta propia que ya no está en borrador vuelve al detalle con
        /// el motivo, como hacía la edición.
        /// </summary>
        private async Task<IActionResult?> DenegarSiNoPuedeEditarAsync(int id)
        {
            var motivo = await MotivoParaNoEditarAsync(id);
            if (motivo is null)
                return null;

            _logger.LogWarning(
                "Edición de la venta {Id} denegada: {Motivo}. UsuarioId: {UserId}", id, motivo, _currentUser.GetUserId());
            if (motivo == VentaEdicionAutorizacion.MensajeNoEncontrada)
            {
                TempData["Error"] = "Venta no encontrada";
                return RedirectToAction(nameof(Index));
            }
            if (motivo == VentaEdicionAutorizacion.MensajeEstadoNoEditable)
            {
                TempData["Error"] = motivo;
                return RedirectToAction(nameof(Details), new { id });
            }

            return Forbid();
        }

        private static Dictionary<string, string[]> ErrorGlobal(string mensaje) =>
            new() { { "", new[] { mensaje } } };

        private static FacturaViewModel CrearFacturaViewModel(VentaViewModel venta)
        {
            return new FacturaViewModel
            {
                VentaId = venta.Id,
                FechaEmision = RelojComercial.Sistema.InicioDiaComercial,
                Tipo = TipoFactura.B,
                Subtotal = venta.Subtotal,
                IVA = venta.IVA,
                Total = venta.TotalFacturable,
                ImporteEnvio = venta.ImporteEnvioFueraDelTotal,
                TotalACobrar = venta.TotalACobrar,
                ResumenAlicuotas = FacturaAlicuotaResumenBuilder.Build(
                    venta.Detalles, venta.ImporteEnvioIncluido, CriterioFiscalRegistry.Resolver(venta.CriterioFiscalVersion, venta.AlicuotaServiciosSnapshot))
            };
        }

        private VentaViewModel CrearVentaInicial()
        {
            return new VentaViewModel
            {
                FechaVenta = RelojComercial.Sistema.InicioDiaComercial,
                Estado = EstadoVenta.Presupuesto,
                TipoPago = TipoPago.Efectivo,
                // FIN-S-018: una clave nueva por cada apertura del formulario de alta.
                IdempotencyKey = Guid.NewGuid()
            };
        }

        /// <summary>
        /// Elimina del ModelState los errores de validación de los sub-modelos
        /// que no corresponden al tipo de pago seleccionado.
        /// DatosTarjeta, DatosCheque y CreditoId tienen [Required] internamente,
        /// pero solo deben validarse cuando su tipo de pago está activo.
        /// </summary>
        private void LimpiarModelStateSegunTipoPago(TipoPago tipoPago, VentaViewModel? viewModel = null)
        {
            bool esTarjeta = tipoPago == TipoPago.TarjetaCredito
                          || tipoPago == TipoPago.TarjetaDebito
                          || tipoPago == TipoPago.MercadoPago
                          || tipoPago == TipoPago.Tarjeta;
            bool esCheque = tipoPago == TipoPago.Cheque;

            if (!esTarjeta)
            {
                foreach (var key in ModelState.Keys
                    .Where(k => k.StartsWith("DatosTarjeta.", StringComparison.OrdinalIgnoreCase))
                    .ToList())
                    ModelState.Remove(key);

                if (viewModel != null) viewModel.DatosTarjeta = null;
            }

            if (!esCheque)
            {
                foreach (var key in ModelState.Keys
                    .Where(k => k.StartsWith("DatosCheque.", StringComparison.OrdinalIgnoreCase))
                    .ToList())
                    ModelState.Remove(key);

                if (viewModel != null) viewModel.DatosCheque = null;
            }

            // CreditoId nunca es obligatorio: el sistema crea el crédito automáticamente
            ModelState.Remove("CreditoId");
        }

        /// <summary>
        /// Elimina del ModelState los errores de validación de Envio.* cuando el operador
        /// no tildó "Esta venta tiene envío a domicilio" (TieneEnvio=false). Los inputs
        /// Envio.Destinatario/Envio.Domicilio son [Required] en VentaEnvioViewModel, pero
        /// el panel "envio-datos" del wizard sólo se oculta con la clase CSS "hidden": los
        /// <input> siguen en el DOM y se postean vacíos, así que el model binder construye
        /// igual un VentaEnvioViewModel y dispara esos Required aunque el checkbox esté
        /// apagado. Mismo patrón que LimpiarModelStateSegunTipoPago con DatosTarjeta/Cheque.
        /// </summary>
        private void LimpiarModelStateSegunEnvio(VentaViewModel viewModel)
        {
            if (viewModel.TieneEnvio)
            {
                return;
            }

            foreach (var key in ModelState.Keys
                .Where(k => k.StartsWith("Envio.", StringComparison.OrdinalIgnoreCase))
                .ToList())
                ModelState.Remove(key);

            viewModel.Envio = null;
        }

        private bool ValidarDetalles(VentaViewModel viewModel)
        {
            if (viewModel.Detalles != null && viewModel.Detalles.Any())
            {
                return true;
            }

            ModelState.AddModelError("", "Debe agregar al menos un producto a la venta");
            return false;
        }

        /// <summary>
        /// Cómo se cobró, para el aviso de éxito: en el cobro mixto los dólares cubren solo una parte y el resto se cobra en pesos.
        /// </summary>
        private static string DescribirCobroDolares(CobroDolaresConfirmacion cobro) => cobro.RestoEnPesos
            ? $"en dólares billete (US$ {cobro.MontoUsd:N2}) y el resto en pesos"
            : $"en dólares billete (US$ {cobro.MontoUsd:N2})";

        private static string CrearMensajePresentacionCondicionesPago(string mensajeBackend)
        {
            var mensaje = mensajeBackend.Trim();
            return mensaje.StartsWith("Condiciones de pago del producto:", StringComparison.OrdinalIgnoreCase)
                ? mensaje
                : $"Condiciones de pago del producto: {mensaje}";
        }

        private async Task<IActionResult> RetornarVistaConDatos(VentaViewModel viewModel)
        {
            await PrepararVistaFormularioAsync(viewModel);
            return View("Create_tw", viewModel);
        }

        private async Task<IActionResult> RetornarVistaEdicionConDatos(VentaViewModel viewModel)
        {
            await PrepararVistaFormularioAsync(viewModel);
            return View("Edit_tw", viewModel);
        }

        private async Task PrepararVistaFormularioAsync(VentaViewModel viewModel)
        {
            await RehidratarCamposDeVistaAsync(viewModel);
            await CargarViewBags(
                viewModel.ClienteId,
                viewModel.Detalles?.Select(d => d.ProductoId).Distinct(),
                tipoPagoSeleccionado: viewModel.TipoPago);
            ViewBag.PuedeOperarVentas = await UsuarioTieneCajaAbiertaAsync();
        }

        /// <summary>
        /// Repone los campos de sólo lectura que el formulario no postea (número y autorización de la venta, nombre y documento del
        /// cliente, código/nombre/stock del producto, código de la unidad física). Sin esto, al
        /// volver a la vista por un error el wizard se re-hidrata con esos campos vacíos y el
        /// operador ve el cliente y el detalle "borrados" aunque los datos sigan en el POST.
        /// </summary>
        private async Task RehidratarCamposDeVistaAsync(VentaViewModel viewModel)
        {
            // El número y la autorización salen siempre de la base: no los envía el formulario.
            var guardada = viewModel.Id > 0
                ? await _context.Ventas.AsNoTracking()
                    .Where(v => v.Id == viewModel.Id)
                    .Select(v => new { v.Numero, v.RequiereAutorizacion, v.EstadoAutorizacion, v.CreditoId, v.Descuento })
                    .FirstOrDefaultAsync()
                : null;
            if (guardada != null)
            {
                ViewBag.CreditoReservado = guardada.CreditoId.HasValue;
                viewModel.Numero = guardada.Numero;
                viewModel.RequiereAutorizacion = guardada.RequiereAutorizacion;
                viewModel.EstadoAutorizacion = guardada.EstadoAutorizacion;

                // Quien no puede cambiar los descuentos los envía en 0: se vuelven a mostrar los guardados.
                if (viewModel.DescuentosSoloLectura || User?.PuedeAplicarDescuentos() != true)
                {
                    var lineas = await _context.VentaDetalles.AsNoTracking()
                        .Where(d => d.VentaId == viewModel.Id && !d.IsDeleted)
                        .OrderBy(d => d.Id)
                        .Select(d => new { d.Id, d.ProductoId, d.Descuento })
                        .ToListAsync();
                    var usadas = viewModel.Detalles?.Select(d => d.Id).ToHashSet() ?? [];
                    viewModel.Descuento = guardada.Descuento;
                    ModelState.Remove(nameof(VentaViewModel.Descuento));
                    foreach (var detalle in viewModel.Detalles ?? [])
                    {
                        // Elegir las cuotas del crédito guarda la venta y renueva los Id de sus líneas: la que ya no está se reconoce
                        // por el producto. Una línea nueva (Id 0) no tiene descuento.
                        var linea = lineas.FirstOrDefault(l => l.Id == detalle.Id)
                            ?? lineas.FirstOrDefault(l => detalle.Id > 0 && l.ProductoId == detalle.ProductoId && usadas.Add(l.Id));
                        detalle.Descuento = linea?.Descuento ?? 0m;
                    }
                }
            }

            if (viewModel.ClienteId > 0 && string.IsNullOrWhiteSpace(viewModel.ClienteNombre))
            {
                var cliente = await _context.Clientes
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == viewModel.ClienteId && !c.IsDeleted);

                if (cliente != null)
                {
                    viewModel.ClienteNombre = cliente.ToDisplayName();
                    viewModel.ClienteDocumento = cliente.NumeroDocumento;
                }
            }

            var detalles = viewModel.Detalles;
            if (detalles == null || detalles.Count == 0)
            {
                return;
            }

            var productoIds = detalles.Select(d => d.ProductoId).Distinct().ToList();
            var productos = await _context.Productos
                .AsNoTracking()
                .Where(p => productoIds.Contains(p.Id))
                .Select(p => new { p.Id, p.Codigo, p.Nombre, p.StockActual, p.RequiereNumeroSerie })
                .ToListAsync();

            var unidadIds = detalles
                .Where(d => d.ProductoUnidadId.HasValue)
                .Select(d => d.ProductoUnidadId!.Value)
                .Distinct()
                .ToList();

            var unidades = unidadIds.Count == 0
                ? new Dictionary<int, string>()
                : await _context.ProductoUnidades
                    .AsNoTracking()
                    .Where(u => unidadIds.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id, u => u.CodigoInternoUnidad);

            foreach (var detalle in detalles)
            {
                var producto = productos.FirstOrDefault(p => p.Id == detalle.ProductoId);
                if (producto != null)
                {
                    if (string.IsNullOrWhiteSpace(detalle.ProductoCodigo))
                    {
                        detalle.ProductoCodigo = producto.Codigo;
                    }

                    if (string.IsNullOrWhiteSpace(detalle.ProductoNombre))
                    {
                        detalle.ProductoNombre = producto.Nombre;
                    }

                    detalle.StockDisponible = (int)producto.StockActual;
                    detalle.RequiereNumeroSerie = producto.RequiereNumeroSerie;
                }

                if (detalle.ProductoUnidadId.HasValue &&
                    string.IsNullOrWhiteSpace(detalle.ProductoUnidadCodigoInterno) &&
                    unidades.TryGetValue(detalle.ProductoUnidadId.Value, out var codigoUnidad))
                {
                    detalle.ProductoUnidadCodigoInterno = codigoUnidad;
                }
            }
        }

        #endregion
    }
}

