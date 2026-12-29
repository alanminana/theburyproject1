using AutoMapper;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Validation;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    [Authorize]
    [PermisoRequerido(Modulo = "clientes", Accion = "view")]
    public class ClienteController : Controller
    {
        private readonly IClienteService _clienteService;
        private readonly IDocumentoClienteService _documentoService;
        private readonly ICreditoService _creditoService;
        private readonly ICreditoDisponibleService _creditoDisponibleService;
        private readonly IClienteAptitudService _aptitudService;
        private readonly IClienteScoringService _scoringService;
        private readonly ISituacionCrediticiaBcraService _bcraService;
        private readonly IConfiguracionPagoService _configuracionPagoService;
        private readonly IGaranteService _garanteService;
        private readonly IVentaService _ventaService;
        private readonly ICurrentUserService _currentUser;
        private readonly IConfiguracionActualizacionDatosClienteService _actualizacionDatosService;
        private readonly IMapper _mapper;
        private readonly ILogger<ClienteController> _logger;

        public ClienteController(
            IClienteService clienteService,
            IDocumentoClienteService documentoService,
            ICreditoService creditoService,
            ICreditoDisponibleService creditoDisponibleService,
            IClienteAptitudService aptitudService,
            IClienteScoringService scoringService,
            ISituacionCrediticiaBcraService bcraService,
            IConfiguracionPagoService configuracionPagoService,
            IGaranteService garanteService,
            IVentaService ventaService,
            ICurrentUserService currentUser,
            IConfiguracionActualizacionDatosClienteService actualizacionDatosService,
            IMapper mapper,
            ILogger<ClienteController> logger)
        {
            _actualizacionDatosService = actualizacionDatosService;
            _clienteService = clienteService;
            _documentoService = documentoService;
            _creditoService = creditoService;
            _creditoDisponibleService = creditoDisponibleService;
            _aptitudService = aptitudService;
            _scoringService = scoringService;
            _bcraService = bcraService;
            _configuracionPagoService = configuracionPagoService;
            _garanteService = garanteService;
            _ventaService = ventaService;
            _currentUser = currentUser;
            _mapper = mapper;
            _logger = logger;
        }

        #region CRUD

        public async Task<IActionResult> Index(ClienteFilterViewModel filter, string? returnUrl = null, bool parcial = false)
        {
            // parcial=true: la búsqueda en vivo (erp-listado.js) pide solo la región de resultados.
            IActionResult Responder(ClienteFilterViewModel vm) =>
                parcial ? PartialView("_ClientesResultados", vm) : View("Index_tw", vm);

            try
            {
                ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);

                var (clientes, total, paginaEfectiva) = await _clienteService.SearchPagedAsync(
                    searchTerm: filter.SearchTerm,
                    tipoDocumento: filter.TipoDocumento,
                    soloActivos: filter.SoloActivos,
                    conCreditosActivos: filter.ConCreditosActivos,
                    puntajeMinimo: filter.PuntajeMinimo,
                    nivelRiesgo: filter.NivelRiesgoFiltro,
                    orderBy: filter.OrderBy,
                    orderDirection: filter.OrderDirection,
                    page: filter.PageNumber,
                    pageSize: filter.PageSize);

                var viewModels = _mapper.Map<List<ClienteViewModel>>(clientes);
                await CompletarCreditoDisponibleAsync(viewModels);

                filter.Clientes = viewModels;
                filter.TotalResultados = total;
                filter.PosiblesDuplicados = (await BuscarPosiblesDuplicadosSinFallarAsync(clientes.Select(c => c.Id).ToList()))
                    .Keys.ToHashSet();
                filter.PageNumber = paginaEfectiva; // clampeada si venía fuera de rango (§9 ERP-UI-STANDARD)

                // Cantidades de los filtros rápidos (Activos, Inactivos, Todos) con la misma búsqueda: la página ya trae la de su
                // estado y una consulta más trae la que falta (con «Todos», los activos; si no, todos).
                var estado = filter.EstadoEfectivo;
                var (_, otro, _) = await _clienteService.SearchPagedAsync(
                    searchTerm: filter.SearchTerm,
                    tipoDocumento: filter.TipoDocumento,
                    soloActivos: estado == EstadoActividadListado.Todos ? true : null,
                    conCreditosActivos: filter.ConCreditosActivos,
                    puntajeMinimo: filter.PuntajeMinimo,
                    nivelRiesgo: filter.NivelRiesgoFiltro,
                    page: 1,
                    pageSize: 1);
                filter.ConteoTodos = estado == EstadoActividadListado.Todos ? total : otro;
                filter.ConteoActivos = estado switch
                {
                    EstadoActividadListado.Activos => total,
                    EstadoActividadListado.Inactivos => otro - total,
                    _ => otro,
                };

                // Por defecto se ocultan los inactivos: si no quedó ningún activo, el listado vacío dice cuántos inactivos
                // coinciden en lugar de «No hay clientes registrados».
                if (total == 0 && EstadoActividadListado.EsPorDefecto(filter.Estado))
                {
                    filter.InactivosOcultos = filter.ConteoInactivos;
                }

                // La UI oculta "Editar"/"Eliminar" sin permiso, pero el gate real vive en el
                // controller ([PermisoRequerido] en Edit/Delete): ocultar un botón no reemplaza
                // esa verificación, solo evita ofrecer una acción que el backend va a rechazar.
                ViewBag.PuedeCrearClientes = _currentUser.HasPermission("clientes", "create");
                ViewBag.PuedeEditarClientes = _currentUser.HasPermission("clientes", "edit");
                ViewBag.PuedeEliminarClientes = User.PuedeEliminarClientes();

                if (!parcial)
                {
                    CargarDropdowns();
                }
                return Responder(filter);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener clientes");
                // La búsqueda en vivo, ante un error, pide la página entera (erp-listado.js), que muestra el error de carga.
                if (parcial)
                {
                    return StatusCode(StatusCodes.Status500InternalServerError);
                }
                ViewBag.ErrorCarga = true;

                var fallback = new ClienteFilterViewModel();
                CargarDropdowns();
                return View("Index_tw", fallback);
            }
        }

        /// <summary>
        /// Completa el cupo de crédito disponible de cada fila con la misma autoridad que ya
        /// usa la ficha del cliente (<see cref="ICreditoDisponibleService.CalcularDisponibleAsync"/>),
        /// para no duplicar la regla de cálculo de cupo. Acotado al tamaño de la página actual
        /// (paginación real de por medio), no a todo el listado filtrado.
        /// </summary>
        private async Task CompletarCreditoDisponibleAsync(List<ClienteViewModel> pagina)
        {
            foreach (var vm in pagina)
            {
                try
                {
                    var valores = await _creditoDisponibleService.CalcularDisponibleAsync(vm.Id);
                    vm.CreditoDisponible = valores.Disponible;
                }
                catch (CreditoDisponibleException ex)
                {
                    vm.CreditoRequiereConfiguracion = true;
                    vm.CreditoMensajeError = ex.Message;
                }
            }
        }

        public async Task<IActionResult> Details(int id, string? tab, string? returnUrl = null)
        {
            try
            {
                ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);

                var cliente = await _clienteService.GetByIdAsync(id);
                if (cliente == null)
                    return this.RedirectToReturnUrlOrIndex(returnUrl);

                var detalleViewModel = await ConstructDetalleViewModel(cliente!, tab);
                await PrepararAvisoActualizacionDatosAsync(cliente!);
                return View("Details_tw", detalleViewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener cliente {Id}", id);
                TempData["Error"] = "Error al cargar el cliente";
                return this.RedirectToReturnUrlOrIndex(returnUrl);
            }
        }

        /// <summary>
        /// Sin el permiso clientes.configurecredit la UI no muestra los parámetros crediticios;
        /// acá se garantiza en el servidor que tampoco puedan modificarse: en alta quedan vacíos
        /// y en edición se conservan los valores persistidos.
        /// </summary>
        private bool PuedeConfigurarCredito() => _currentUser.HasPermission("clientes", "configurecredit");

        /// <summary>
        /// Valores personalizados de crédito guardados antes de que existieran los topes de validación (p. ej. un monto máximo
        /// de 100.000.000 contra el tope de 20.000.000) no deben impedir editar datos que no tienen relación con el crédito.
        /// Se exceptúa SOLO la validación individual del valor histórico, y solo si el valor enviado se leyó bien y es el
        /// guardado (o si el usuario no puede configurar crédito: su valor se descarta y rige el guardado). Un valor nuevo
        /// fuera de tope, o uno que ni se pudo interpretar, se rechaza igual que siempre.
        /// MVC omite la validación de objeto (<see cref="IValidatableObject"/>: mínimo ≤ máximo, fecha de nacimiento, CUIL) cuando
        /// falla una propiedad; al descartar ese error de propiedad se ejecuta esa validación sobre los valores efectivos.
        /// </summary>
        private async Task AceptarValoresHistoricosDeCreditoAsync(ClienteViewModel viewModel)
        {
            if (viewModel.Id <= 0 || ModelState.IsValid)
                return;

            var actual = await _clienteService.GetByIdAsync(viewModel.Id);
            if (actual == null)
                return;

            var puedeConfigurar = PuedeConfigurarCredito();

            // Un valor escrito que no se pudo interpretar (el binder lo dejó null) nunca se tolera, con o sin permiso y aunque el
            // guardado también sea null: se detecta ANTES de sustituir los valores por los guardados.
            var noInterpretados = new HashSet<string>(StringComparer.Ordinal);
            NoInterpretado(nameof(ClienteViewModel.TasaInteresMensualPersonalizada), viewModel.TasaInteresMensualPersonalizada);
            NoInterpretado(nameof(ClienteViewModel.GastosAdministrativosPersonalizados), viewModel.GastosAdministrativosPersonalizados);
            NoInterpretado(nameof(ClienteViewModel.CuotasMaximasPersonalizadas), viewModel.CuotasMaximasPersonalizadas);
            NoInterpretado(nameof(ClienteViewModel.MontoMinimoPersonalizado), viewModel.MontoMinimoPersonalizado);
            NoInterpretado(nameof(ClienteViewModel.MontoMaximoPersonalizado), viewModel.MontoMaximoPersonalizado);

            if (!puedeConfigurar)
                await AplicarRestriccionConfigCreditoAsync(viewModel); // valores efectivos = los guardados

            var toleradas = false;
            toleradas |= Tolerar(nameof(ClienteViewModel.TasaInteresMensualPersonalizada), viewModel.TasaInteresMensualPersonalizada, actual.TasaInteresMensualPersonalizada);
            toleradas |= Tolerar(nameof(ClienteViewModel.GastosAdministrativosPersonalizados), viewModel.GastosAdministrativosPersonalizados, actual.GastosAdministrativosPersonalizados);
            toleradas |= Tolerar(nameof(ClienteViewModel.CuotasMaximasPersonalizadas), viewModel.CuotasMaximasPersonalizadas, actual.CuotasMaximasPersonalizadas);
            toleradas |= Tolerar(nameof(ClienteViewModel.MontoMinimoPersonalizado), viewModel.MontoMinimoPersonalizado, actual.MontoMinimoPersonalizado);
            toleradas |= Tolerar(nameof(ClienteViewModel.MontoMaximoPersonalizado), viewModel.MontoMaximoPersonalizado, actual.MontoMaximoPersonalizado);

            if (!toleradas)
                return;

            foreach (var resultado in ((IValidatableObject)viewModel).Validate(new ValidationContext(viewModel)))
            {
                var miembros = resultado.MemberNames.Any() ? resultado.MemberNames : new[] { string.Empty };
                foreach (var miembro in miembros)
                    ModelState.AddModelError(miembro, resultado.ErrorMessage ?? string.Empty);
            }

            void NoInterpretado(string campo, object? enviado)
            {
                if (enviado == null && ModelState.TryGetValue(campo, out var entrada)
                    && entrada.Errors.Count > 0 && !string.IsNullOrWhiteSpace(entrada.AttemptedValue))
                    noInterpretados.Add(campo);
            }

            bool Tolerar(string campo, object? enviado, object? guardado)
            {
                if (!ModelState.TryGetValue(campo, out var entrada) || entrada.Errors.Count == 0)
                    return false;

                if (noInterpretados.Contains(campo) || (puedeConfigurar && !Equals(enviado, guardado)))
                    return false;

                entrada.Errors.Clear();
                entrada.ValidationState = Microsoft.AspNetCore.Mvc.ModelBinding.ModelValidationState.Valid;
                return true;
            }
        }

        private async Task AplicarRestriccionConfigCreditoAsync(ClienteViewModel viewModel)
        {
            if (PuedeConfigurarCredito())
                return;

            var actual = viewModel.Id > 0 ? await _clienteService.GetByIdAsync(viewModel.Id) : null;

            // NivelRiesgo es parte de la configuración de crédito: sin el permiso se conserva el persistido (o el inicial en un alta).
            viewModel.NivelRiesgo = actual?.NivelRiesgo ?? NivelRiesgoCredito.AprobadoCondicional;
            viewModel.PerfilCreditoPreferidoId = actual?.PerfilCreditoPreferidoId;
            viewModel.TasaInteresMensualPersonalizada = actual?.TasaInteresMensualPersonalizada;
            viewModel.GastosAdministrativosPersonalizados = actual?.GastosAdministrativosPersonalizados;
            viewModel.CuotasMaximasPersonalizadas = actual?.CuotasMaximasPersonalizadas;
            viewModel.MontoMinimoPersonalizado = actual?.MontoMinimoPersonalizado;
            viewModel.MontoMaximoPersonalizado = actual?.MontoMaximoPersonalizado;
        }

        [PermisoRequerido(Modulo = "clientes", Accion = "create")]
        public async Task<IActionResult> Create(string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);
            CargarDropdowns();
            await CargarPerfilesCredito();
            return View("Create_tw", new ClienteViewModel { CondicionIva = await _clienteService.ObtenerCondicionIvaPorDefectoAsync() });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "create")]
        public async Task<IActionResult> Create(ClienteViewModel viewModel, string? returnUrl = null)
        {
            try
            {
                ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);

                if (!ModelState.IsValid)
                {
                    CargarDropdowns();
                    await CargarPerfilesCredito(viewModel.PerfilCreditoPreferidoId);
                    return View("Create_tw", viewModel);
                }

                await AplicarRestriccionConfigCreditoAsync(viewModel);
                var cliente = _mapper.Map<Cliente>(viewModel);
                await _clienteService.CreateAsync(cliente);

                TempData["Success"] = $"Cliente {cliente.NombreCompleto} creado exitosamente";
                return RedirectToAction(nameof(Details), new { id = cliente.Id, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                CargarDropdowns();
                await CargarPerfilesCredito(viewModel.PerfilCreditoPreferidoId);
                return View("Create_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear cliente");
                ModelState.AddModelError("", "Error al crear el cliente");
                CargarDropdowns();
                await CargarPerfilesCredito(viewModel.PerfilCreditoPreferidoId);
                return View("Create_tw", viewModel);
            }
        }

        [PermisoRequerido(Modulo = "clientes", Accion = "edit")]
        public async Task<IActionResult> Edit(int id, string? returnUrl = null)
        {
            try
            {
                ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);

                var cliente = await _clienteService.GetByIdAsync(id);
                if (cliente == null)
                    return this.RedirectToReturnUrlOrIndex(returnUrl);

                var viewModel = _mapper.Map<ClienteViewModel>(cliente!);
                CargarDropdowns();
                await CargarPerfilesCredito(viewModel.PerfilCreditoPreferidoId);
                return View("Edit_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar cliente {Id} para edición", id);
                TempData["Error"] = "Error al cargar el cliente";
                return this.RedirectToReturnUrlOrIndex(returnUrl);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "edit")]
        public async Task<IActionResult> Edit(int id, ClienteViewModel viewModel, string? returnUrl = null)
        {
            if (id != viewModel.Id)
                return NotFound();

            try
            {
                ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);

                await AceptarValoresHistoricosDeCreditoAsync(viewModel);
                if (!ModelState.IsValid)
                {
                    CargarDropdowns();
                    await CargarPerfilesCredito(viewModel.PerfilCreditoPreferidoId);
                    return View("Edit_tw", viewModel);
                }

                await AplicarRestriccionConfigCreditoAsync(viewModel);
                var cliente = _mapper.Map<Cliente>(viewModel);
                await _clienteService.UpdateAsync(cliente, PuedeConfigurarCredito());

                TempData["Success"] = "Cliente actualizado exitosamente";
                return RedirectToAction(nameof(Details), new { id, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                CargarDropdowns();
                await CargarPerfilesCredito(viewModel.PerfilCreditoPreferidoId);
                return View("Edit_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar cliente {Id}", id);
                ModelState.AddModelError("", "Error al actualizar el cliente");
                CargarDropdowns();
                await CargarPerfilesCredito(viewModel.PerfilCreditoPreferidoId);
                return View("Edit_tw", viewModel);
            }
        }

        #endregion

        #region Modal AJAX (Create / Edit sin navegación)

        [HttpGet]
        public async Task<IActionResult> ModalCreate()
        {
            CargarDropdowns();
            await CargarPerfilesCredito();
            return PartialView("_ClienteFormPartial", new ClienteViewModel { CondicionIva = await _clienteService.ObtenerCondicionIvaPorDefectoAsync() });
        }

        [HttpGet]
        public async Task<IActionResult> ModalEdit(int id)
        {
            var cliente = await _clienteService.GetByIdAsync(id);
            if (cliente == null)
                return NotFound();

            var viewModel = _mapper.Map<ClienteViewModel>(cliente);
            CargarDropdowns();
            await CargarPerfilesCredito(viewModel.PerfilCreditoPreferidoId);
            return PartialView("_ClienteFormPartial", viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "create")]
        public async Task<IActionResult> CreateAjax(ClienteViewModel viewModel)
        {
            if (!ModelState.IsValid)
                return Json(new { success = false, errors = ErroresPorCampo() });

            try
            {
                await AplicarRestriccionConfigCreditoAsync(viewModel);
                var cliente = _mapper.Map<Cliente>(viewModel);
                await _clienteService.CreateAsync(cliente);
                await AvisarPosibleDuplicadoAsync(cliente);
                return Json(new { success = true, id = cliente.Id, nombre = cliente.NombreCompleto });
            }
            catch (InvalidOperationException ex)
            {
                return Json(new { success = false, errors = ErrorGeneral(ex.Message) });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear cliente vía AJAX");
                return Json(new { success = false, errors = ErrorGeneral("Error al crear el cliente.") });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "edit")]
        public async Task<IActionResult> EditAjax(ClienteViewModel viewModel)
        {
            await AceptarValoresHistoricosDeCreditoAsync(viewModel);
            if (!ModelState.IsValid)
                return Json(new { success = false, errors = ErroresPorCampo() });

            try
            {
                await AplicarRestriccionConfigCreditoAsync(viewModel);
                var cliente = _mapper.Map<Cliente>(viewModel);
                await _clienteService.UpdateAsync(cliente, PuedeConfigurarCredito());
                await AvisarPosibleDuplicadoAsync(cliente);
                return Json(new { success = true, id = cliente.Id, nombre = cliente.NombreCompleto });
            }
            catch (InvalidOperationException ex)
            {
                return Json(new { success = false, errors = ErrorGeneral(ex.Message) });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar cliente {Id} vía AJAX", viewModel.Id);
                return Json(new { success = false, errors = ErrorGeneral("Error al actualizar el cliente.") });
            }
        }

        // DEF-002: errores por campo, con la misma forma que Proveedor (ProveedorController.CreateAjax): { "Campo": [mensajes] }.
        // La clave "" junta los generales (reglas del servicio, errores del modelo entero), que el drawer muestra arriba.
        private Dictionary<string, string[]> ErroresPorCampo() => ModelState
            .Where(x => x.Value!.Errors.Count > 0)
            .Select(x => (Campo: x.Key, Mensajes: x.Value!.Errors
                .Select(e => e.ErrorMessage)
                .Where(m => !string.IsNullOrEmpty(m))
                .ToArray()))
            .Where(x => x.Mensajes.Length > 0)
            .ToDictionary(x => x.Campo, x => x.Mensajes);

        private static Dictionary<string, string[]> ErrorGeneral(string mensaje) => new() { [""] = new[] { mensaje } };

        #endregion

        [PermisoRequerido(Modulo = "clientes", Accion = "delete")]
        public async Task<IActionResult> Delete(int id, string? returnUrl = null)
        {
            if (!User.PuedeEliminarClientes())
                return Forbid();
            try
            {
                ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);

                var cliente = await _clienteService.GetByIdAsync(id);
                if (cliente == null)
                    return this.RedirectToReturnUrlOrIndex(returnUrl);

                var viewModel = _mapper.Map<ClienteViewModel>(cliente!);
                // H-24: el motivo de bloqueo lo decide el servicio (misma regla que DeleteAsync), no el resumen de la vista.
                ViewData["MotivoBloqueoBaja"] = await _clienteService.ObtenerMotivoBloqueoBajaAsync(id);
                return View("Delete_tw", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar cliente {Id} para eliminación", id);
                TempData["Error"] = "Error al cargar el cliente";
                return this.RedirectToReturnUrlOrIndex(returnUrl);
            }
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "delete")]
        public async Task<IActionResult> DeleteConfirmed(int id, string? returnUrl = null)
        {
            if (!User.PuedeEliminarClientes())
                return Forbid();
            try
            {
                await _clienteService.DeleteAsync(id);
                TempData["Success"] = "Cliente dado de baja";
                return this.RedirectToReturnUrlOrIndex(returnUrl);
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
                return RedirectToAction(nameof(Delete), new { id, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar cliente {Id}", id);
                TempData["Error"] = "Error al eliminar el cliente";
                return RedirectToAction(nameof(Delete), new { id, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
            }
        }

        #region Acciones sobre los clientes marcados

        // La marca vive en el navegador (cliente-index.js) y llega en un solo campo «ids» (IdsMarcados). Cada acción exige lo mismo que
        // su versión de a uno: desactivar y reactivar, clientes.edit (es «Cliente activo» del formulario de edición); dar de baja, la
        // regla de Delete (clientes.delete y Administrador o SuperAdmin), cliente por cliente con DeleteAsync.

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "edit")]
        public async Task<IActionResult> CambiarActividadMarcados(string? ids, bool activo, string? returnUrl,
            [FromServices] ISeguridadAuditoriaService auditoria)
        {
            var (marcados, error) = IdsMarcados.Leer(ids, IdsMarcados.MaximoAccion);
            if (error != null)
            {
                TempData["Error"] = error;
                return this.RedirectToReturnUrlOrIndex(returnUrl);
            }

            try
            {
                var cambiados = await _clienteService.CambiarActividadAsync(marcados, activo);
                var resto = marcados.Count - cambiados;
                var estado = activo ? "activo" : "inactivo";
                // Los que no cambiaron ya estaban así o los dieron de baja mientras tanto.
                string YaEstaban(int cantidad, string quienes) => cantidad == 1
                    ? $"{quienes} ya estaba {estado} o lo dieron de baja."
                    : $"{quienes} ya estaban {estado}s o los dieron de baja.";
                if (cambiados == 0)
                    TempData["Warning"] = "No cambió nada: "
                        + YaEstaban(marcados.Count, marcados.Count == 1 ? "el cliente marcado" : $"los {marcados.Count} marcados");
                else
                    TempData["Success"] = (cambiados == 1
                            ? $"Se {(activo ? "reactivó" : "desactivó")} 1 cliente."
                            : $"Se {(activo ? "reactivaron" : "desactivaron")} {cambiados} clientes.")
                        + (resto > 0 ? " " + YaEstaban(resto, resto == 1 ? "Otro" : $"Otros {resto}") : string.Empty);

                await auditoria.RegistrarEventoAsync("clientes", activo ? "reactivar" : "desactivar", "Cliente",
                    $"{(activo ? "Reactivó" : "Desactivó")} {cambiados} de {marcados.Count} clientes marcados en el listado");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al {Accion} clientes marcados", activo ? "reactivar" : "desactivar");
                TempData["Error"] = $"No se pudo {(activo ? "reactivar" : "desactivar")} a los marcados: no cambió nada. Probá de nuevo.";
            }
            return this.RedirectToReturnUrlOrIndex(returnUrl);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "delete")]
        public async Task<IActionResult> EliminarMarcados(string? ids, string? returnUrl, [FromServices] ISeguridadAuditoriaService auditoria)
        {
            if (!User.PuedeEliminarClientes())
                return Forbid();
            var (marcados, error) = IdsMarcados.Leer(ids, IdsMarcados.MaximoAccion);
            if (error != null)
            {
                TempData["Error"] = error;
                return this.RedirectToReturnUrlOrIndex(returnUrl);
            }

            var bajas = 0;
            var inexistentes = 0;
            var rechazados = new List<(int Id, string Motivo)>();
            var detenida = false;
            foreach (var id in marcados)
            {
                try
                {
                    if (await _clienteService.DeleteAsync(id))
                        bajas++;
                    else
                        inexistentes++;
                }
                catch (InvalidOperationException ex)
                {
                    // La regla de la baja (H-24) rechaza antes de tocar el cliente: se sigue con el próximo.
                    rechazados.Add((id, ex.Message));
                }
                catch (Exception ex)
                {
                    // Un error de la base puede dejar cambios a medio guardar en el contexto: no se sigue con los demás.
                    _logger.LogError(ex, "Error al dar de baja al cliente {Id} de los marcados", id);
                    detenida = true;
                    break;
                }
            }

            if (bajas > 0)
                TempData["Success"] = bajas == 1 ? "Se dio de baja 1 cliente." : $"Se dieron de baja {bajas} clientes.";
            var avisos = new List<string>();
            if (rechazados.Count > 0)
                avisos.Add(await DescribirRechazadosAsync(rechazados));
            if (inexistentes > 0)
                avisos.Add(inexistentes == 1 ? "Uno ya no estaba (dado de baja antes)." : $"{inexistentes} ya no estaban (dados de baja antes).");
            if (detenida)
                TempData["Error"] = $"Se detuvo por un error después de {bajas + rechazados.Count + inexistentes} de {marcados.Count}: "
                    + "los que quedan siguen como estaban. Probá de nuevo con ellos.";
            if (avisos.Count > 0)
                TempData["Warning"] = string.Join(" ", avisos);

            await auditoria.RegistrarEventoAsync("clientes", "delete", "Cliente",
                $"Dio de baja {bajas} de {marcados.Count} clientes marcados en el listado; {rechazados.Count} rechazados por la regla de la baja");
            return this.RedirectToReturnUrlOrIndex(returnUrl);
        }

        /// <summary>Los rechazados por la regla de la baja, con su nombre y el motivo (los 3 primeros; el resto, contados).</summary>
        private async Task<string> DescribirRechazadosAsync(List<(int Id, string Motivo)> rechazados)
        {
            const string prefijo = "No se puede dar de baja al cliente: ";
            var detalles = new List<string>();
            foreach (var (id, motivo) in rechazados.Take(3))
            {
                Cliente? cliente = null;
                try
                {
                    cliente = await _clienteService.GetByIdAsync(id);
                }
                catch (Exception ex)
                {
                    // Solo es para el mensaje: si la base falló (la baja se detuvo por un error), se lo nombra por su número.
                    _logger.LogWarning(ex, "No se pudo leer el nombre del cliente {Id} para el aviso de los marcados", id);
                }
                var nombre = cliente == null ? $"el cliente {id}" : $"{cliente.Apellido}, {cliente.Nombre}".Trim(' ', ',');
                // Solo la primera oración («tiene 2 crédito(s) vigente(s)… (números)»); qué hacer se dice una vez al final.
                var porque = motivo.StartsWith(prefijo, StringComparison.Ordinal) ? motivo[prefijo.Length..] : motivo;
                var fin = porque.IndexOf(". ", StringComparison.Ordinal);
                detalles.Add($"{nombre} ({(fin > 0 ? porque[..fin] : porque.TrimEnd('.'))})");
            }
            var resto = rechazados.Count - detalles.Count;
            return (rechazados.Count == 1 ? "No se dio de baja a " : $"No se dieron de baja {rechazados.Count}: ")
                + string.Join("; ", detalles)
                + (resto > 0 ? $"; y {resto} más" : string.Empty)
                + ". Antes hay que finalizar o cancelar sus créditos y cuotas pendientes.";
        }

        #endregion

        #region Crédito y aptitud

        /// <summary>
        /// GET: Devuelve el contenido parcial del modal de límites por puntaje (carga vía AJAX).
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> LimitesPorPuntajePartial()
        {
            try
            {
                ViewBag.PuedeAdministrarLimites = _currentUser.HasPermission("clientes", "managecreditlimits");
                var model = await ConstruirModeloLimitesPorPuntajeAsync();
                return PartialView("_LimitesPorPuntajeModal_tw", model);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar partial de límites por puntaje");
                return StatusCode(500, "No se pudo cargar la configuración de límites por puntaje.");
            }
        }

        /// <summary>
        /// POST: Guarda la configuración de límites por puntaje vía AJAX y devuelve JSON.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "managecreditlimits")]
        public async Task<IActionResult> LimitesPorPuntajeGuardar([FromForm] ClienteCreditoLimitesViewModel model)
        {
            try
            {
                // Un límite ambiguo ("500.000") lo rechaza el binder y llega en 0: sin este control se guardaba un límite de $0.
                if (!ModelState.IsValid)
                    return Json(new { ok = false, errores = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).Distinct() });

                var items = (model.Items ?? new List<ClienteCreditoLimiteItemViewModel>())
                    .Select(i => (i.Puntaje, i.LimiteMonto, i.Activo))
                    .ToList()
                    .AsReadOnly();

                var usuario = _currentUser.GetUsername();

                var (ok, errores) = await _creditoDisponibleService.GuardarLimitesPorPuntajeAsync(items, usuario);

                if (!ok)
                    return Json(new { ok = false, errores });

                return Json(new { ok = true, mensaje = "Configuración de límites por puntaje guardada correctamente." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al guardar configuración de límites por puntaje");
                return Json(new { ok = false, errores = new[] { "No se pudo guardar la configuración. Intentá de nuevo." } });
            }
        }

        /// <summary>
        /// Asigna o actualiza el límite de crédito (cupo) de un cliente.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "managecreditlimits")]
        public async Task<IActionResult> AsignarLimiteCredito(
            int clienteId,
            [MontoArgentino] decimal limiteCredito,
            [StringLength(1000, ErrorMessage = "El motivo no puede superar los 1000 caracteres.")] string? motivo = null,
            string? returnUrl = null)
        {
            try
            {
                // VALID-L2: el límite es un importe tipeado a mano; un valor ambiguo, mal formado o fuera de rango
                // (la regla de montos del ERP: 0 a 20.000.000, 2 decimales) llega con el ModelState inválido.
                if (!ModelState.IsValid)
                {
                    TempData["Error"] = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)
                        .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m)) ?? "El límite de crédito no es válido.";
                    return RedirectToAction(nameof(Details), new { id = clienteId, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
                }

                var exito = await _aptitudService.AsignarLimiteCreditoAsync(clienteId, limiteCredito, motivo);

                if (exito)
                {
                    // Re-evaluar aptitud después de asignar cupo
                    await _aptitudService.EvaluarAptitudAsync(clienteId, guardarResultado: true);
                    TempData["Success"] = $"Límite de crédito actualizado a {limiteCredito:C0}";
                }
                else
                {
                    TempData["Error"] = "Error al actualizar el límite de crédito";
                }

                return RedirectToAction(nameof(Details), new { id = clienteId, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al asignar límite de crédito al cliente {ClienteId}", clienteId);
                TempData["Error"] = "Error al actualizar el límite de crédito";
                return RedirectToAction(nameof(Details), new { id = clienteId, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "managecreditlimits")]
        public async Task<IActionResult> AsignarNivelCreditoManual(
            int clienteId,
            int nivelCreditoManual,
            string motivo,
            string? returnUrl = null)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(motivo))
                {
                    TempData["Error"] = "Escribí el motivo para asignar el puntaje manual.";
                    return RedirectToAction(nameof(Details), new { id = clienteId, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
                }

                var exito = await _clienteService.AsignarNivelCreditoManualAsync(
                    clienteId,
                    nivelCreditoManual,
                    motivo,
                    _currentUser.GetUsername());

                if (!exito)
                {
                    TempData["Error"] = "No se pudo asignar el puntaje manual.";
                    return RedirectToAction(nameof(Details), new { id = clienteId, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
                }

                await _aptitudService.EvaluarAptitudAsync(clienteId, guardarResultado: true);
                TempData["Success"] = $"Puntaje crediticio manual asignado: {nivelCreditoManual}.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al asignar nivel crediticio manual al cliente {ClienteId}", clienteId);
                TempData["Error"] = "No se pudo asignar el puntaje manual por un error. Probá de nuevo.";
            }

            return RedirectToAction(nameof(Details), new { id = clienteId, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "managecreditlimits")]
        public async Task<IActionResult> LimpiarNivelCreditoManual(
            int clienteId,
            string motivo,
            string? returnUrl = null)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(motivo))
                {
                    TempData["Error"] = "Escribí el motivo para quitar el puntaje manual.";
                    return RedirectToAction(nameof(Details), new { id = clienteId, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
                }

                var exito = await _clienteService.LimpiarNivelCreditoManualAsync(
                    clienteId,
                    motivo,
                    _currentUser.GetUsername());

                if (!exito)
                {
                    TempData["Error"] = "No se pudo quitar el puntaje manual.";
                    return RedirectToAction(nameof(Details), new { id = clienteId, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
                }

                await _aptitudService.EvaluarAptitudAsync(clienteId, guardarResultado: true);
                TempData["Success"] = "Se quitó el puntaje manual. El cliente vuelve al cálculo automático.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al limpiar nivel crediticio manual del cliente {ClienteId}", clienteId);
                TempData["Error"] = "No se pudo quitar el puntaje manual por un error. Probá de nuevo.";
            }

            return RedirectToAction(nameof(Details), new { id = clienteId, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
        }

        /// <summary>
        /// Recalcula la aptitud crediticia del cliente.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "edit")]
        public async Task<IActionResult> RecalcularAptitud(int clienteId, string? returnUrl = null)
        {
            try
            {
                // Refrescar BCRA (con caché) antes de evaluar para que la aptitud
                // considere el dato consultado en esta misma operación.
                await _bcraService.ConsultarYActualizarAsync(clienteId);
                await _aptitudService.EvaluarAptitudAsync(clienteId, guardarResultado: true);
                TempData["Success"] = "Aptitud crediticia recalculada";
                return RedirectToAction(nameof(Details), new { id = clienteId, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al recalcular aptitud del cliente {ClienteId}", clienteId);
                TempData["Error"] = "Error al recalcular aptitud";
                return RedirectToAction(nameof(Details), new { id = clienteId, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
            }
        }

        /// <summary>
        /// Recalcula el scoring de comportamiento del cliente (PuntajeCliente + snapshots).
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "edit")]
        public async Task<IActionResult> RecalcularPuntaje(int clienteId, string? returnUrl = null)
        {
            try
            {
                var resultado = await _scoringService.RecalcularYAuditarAsync(
                    clienteId,
                    origen: "RecalculoManual",
                    observacion: "Recálculo manual desde ficha de cliente",
                    registradoPor: _currentUser.GetUsername());
                TempData[resultado != null ? "Success" : "Error"] =
                    resultado != null ? "Puntaje del cliente recalculado" : "No se pudo recalcular el puntaje";
                return RedirectToAction(nameof(Details), new { id = clienteId, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al recalcular puntaje del cliente {ClienteId}", clienteId);
                TempData["Error"] = "Error al recalcular puntaje";
                return RedirectToAction(nameof(Details), new { id = clienteId, returnUrl = Url.GetSafeReturnUrl(returnUrl) });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "consultbcra")]
        public async Task<IActionResult> ActualizarBcra(int clienteId)
        {
            try
            {
                await _bcraService.ForzarActualizacionAsync(clienteId);

                var cliente = await _clienteService.GetByIdAsync(clienteId);
                if (cliente == null)
                    return NotFound();

                // Clasificador puro de FASE 11C: resuelve situación/descripción efectivas
                // (último éxito cuando el último intento falló) sin duplicar la regla acá.
                var cuilEfectivo = CuilHelper.Efectivo(cliente.TipoDocumento, cliente.NumeroDocumento, cliente.CuilCuit);
                var detalle = ClienteAptitudService.ConstruirBcraDetalle(
                    cuilEfectivo,
                    cliente.SituacionCrediticiaBcra,
                    cliente.SituacionCrediticiaConsultaOk,
                    cliente.SituacionCrediticiaDescripcion,
                    cliente.SituacionCrediticiaUltimaConsultaUtc,
                    cliente.SituacionCrediticiaBcraUltimoExito,
                    cliente.SituacionCrediticiaDescripcionUltimoExito,
                    cliente.SituacionCrediticiaUltimoExitoUtc);

                var tieneCuil = !string.IsNullOrWhiteSpace(cuilEfectivo);
                var ultimoIntentoOk = cliente.SituacionCrediticiaConsultaOk == true;
                var tieneUltimoExito = cliente.SituacionCrediticiaUltimoExitoUtc.HasValue
                    && cliente.SituacionCrediticiaBcraUltimoExito.HasValue;
                var usandoUltimoExito = tieneCuil && !ultimoIntentoOk && tieneUltimoExito;
                var nuncaConsultado = tieneCuil && !cliente.SituacionCrediticiaUltimaConsultaUtc.HasValue && !tieneUltimoExito;

                return Json(new
                {
                    ok = ultimoIntentoOk,
                    tieneCuil,
                    nuncaConsultado,
                    usandoUltimoExito,
                    situacion = detalle.Situacion,
                    descripcion = tieneCuil ? detalle.Descripcion : "CUIL/CUIT no cargado",
                    periodo = usandoUltimoExito ? cliente.SituacionCrediticiaPeriodoUltimoExito : cliente.SituacionCrediticiaPeriodo,
                    ultimaConsulta = cliente.SituacionCrediticiaUltimaConsultaUtc?.AHoraComercial().ToString("dd/MM/yyyy HH:mm"),
                    mensaje = detalle.Mensaje
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error forzando actualización BCRA para cliente {Id}", clienteId);
                return Json(new { ok = false, descripcion = "Error al consultar BCRA" });
            }
        }

        #endregion

        #region Métodos Privados

        /// <summary>
        /// Aviso periódico "actualizar datos del cliente": solo se ofrece a quien puede editar clientes,
        /// porque el aviso lleva directo a la pantalla de edición.
        /// </summary>
        private async Task PrepararAvisoActualizacionDatosAsync(Cliente cliente)
        {
            if (!_currentUser.HasPermission("clientes", "edit"))
                return;

            try
            {
                var estado = await _actualizacionDatosService.EvaluarClienteAsync(cliente.Id);
                if (!estado.Requiere)
                    return;

                ViewData["ActualizarDatosClienteId"] = cliente.Id;
                ViewData["ActualizarDatosClienteNombre"] = $"{cliente.Nombre} {cliente.Apellido}".Trim();
                ViewData["ActualizarDatosClienteDias"] = estado.DiasTranscurridos;
            }
            catch (Exception ex)
            {
                // El aviso es accesorio: nunca debe impedir abrir la ficha.
                _logger.LogWarning(ex, "No se pudo evaluar la actualización de datos del cliente {Id}", cliente.Id);
            }
        }

        /// <summary>
        /// Después de guardar desde el modal del listado (que recarga la página), avisa si el cliente quedó marcado como posible
        /// duplicado. Desde el formulario completo no hace falta: se vuelve a la ficha, que lo muestra.
        /// </summary>
        private async Task AvisarPosibleDuplicadoAsync(Cliente cliente)
        {
            var duplicados = await BuscarPosiblesDuplicadosSinFallarAsync(new[] { cliente.Id });
            if (!duplicados.TryGetValue(cliente.Id, out var otros))
                return;

            var otro = otros[0];
            TempData["Warning"] =
                $"{cliente.Apellido}, {cliente.Nombre} se guardó, pero puede ser la misma persona que {otro.Apellido}, {otro.Nombre} " +
                $"({TiposDocumentoIdentidad.Texto(otro.TipoDocumento, otro.NumeroDocumento)}). Quedó marcado como posible duplicado: " +
                "revisalo en su ficha.";
        }

        /// <summary>
        /// La marca de posible duplicado es solo un aviso: si su consulta falla, se registra y la pantalla (o el guardado, que ya se
        /// hizo) sigue sin marca, en vez de mostrarse como error.
        /// </summary>
        private async Task<IReadOnlyDictionary<int, IReadOnlyList<Cliente>>> BuscarPosiblesDuplicadosSinFallarAsync(IReadOnlyCollection<int> ids)
        {
            try
            {
                return await _clienteService.BuscarPosiblesDuplicadosAsync(ids);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo buscar posibles clientes duplicados ({Cantidad} clientes)", ids.Count);
                return new Dictionary<int, IReadOnlyList<Cliente>>();
            }
        }

        private async Task<ClienteDetalleViewModel> ConstructDetalleViewModel(Cliente cliente, string? tab)
        {
            var detalleViewModel = new ClienteDetalleViewModel
            {
                TabActivo = tab ?? "informacion",
                Cliente = _mapper.Map<ClienteViewModel>(cliente)
            };

            if ((await BuscarPosiblesDuplicadosSinFallarAsync(new[] { cliente.Id })).TryGetValue(cliente.Id, out var duplicados))
                detalleViewModel.PosiblesDuplicados = duplicados
                    .Select(o => new ClientePosibleDuplicadoViewModel(
                        o.Id, $"{o.Apellido}, {o.Nombre}", TiposDocumentoIdentidad.Texto(o.TipoDocumento, o.NumeroDocumento)))
                    .ToList();

            detalleViewModel.Documentos = await _documentoService.GetByClienteIdAsync(cliente.Id);
            detalleViewModel.CreditosActivos = await _creditoService.GetByClienteIdAsync(cliente.Id);

            // Situación Crediticia BCRA (con caché de 7 días). Debe refrescarse antes de
            // evaluar aptitud para que el semáforo use el dato de la misma operación.
            try
            {
                var situacionBcra = await _bcraService.ConsultarYObtenerAsync(cliente.Id);
                if (situacionBcra != null)
                    AplicarSituacionBcra(detalleViewModel.Cliente, situacionBcra);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error consultando BCRA para cliente {Id}", cliente.Id);
            }

            // Evaluar aptitud crediticia (semáforo)
            detalleViewModel.AptitudCrediticia = await _aptitudService.EvaluarAptitudSinGuardarAsync(cliente.Id);

            // Panel de visibilidad del crédito disponible
            detalleViewModel.CreditoDisponiblePanel.PuntajeActual = cliente.PuntajeCliente;
            detalleViewModel.CreditoDisponiblePanel.NivelesDisponibles = await ConstruirOpcionesNivelCreditoAsync();
            try
            {
                var valores = await _creditoDisponibleService.CalcularDisponibleAsync(cliente.Id);
                detalleViewModel.CreditoDisponiblePanel.Valores = valores;
                detalleViewModel.CreditoDisponiblePanel.PuntajeActual = valores.NivelCreditoFinal;
                detalleViewModel.CreditoDisponiblePanel.PorcentajeLibre =
                    valores.Limite > 0 ? Math.Round(valores.Disponible / valores.Limite * 100, 0) : 0m;
            }
            catch (CreditoDisponibleException ex)
            {
                detalleViewModel.CreditoDisponiblePanel.TieneErrorConfiguracion = true;
                detalleViewModel.CreditoDisponiblePanel.MensajeError = ex.Message;
            }

            // Garante actual del cliente
            try
            {
                detalleViewModel.GaranteInfo = await _garanteService.ObtenerInfoGaranteAsync(cliente.Id);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error obteniendo info de garante para cliente {Id}", cliente.Id);
            }

            // Historial de PuntajeCliente (solo lectura)
            try
            {
                detalleViewModel.HistorialPuntaje = await _clienteService.GetHistorialPuntajeAsync(cliente.Id);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error obteniendo historial de puntaje para cliente {Id}", cliente.Id);
            }

            // Ventas pendientes de autorización crediticia (solo lectura)
            try
            {
                var ventasPendientes = await _ventaService.GetAllAsync(new VentaFilterViewModel
                {
                    ClienteId = cliente.Id,
                    EstadoAutorizacion = EstadoAutorizacionVenta.PendienteAutorizacion
                });

                detalleViewModel.VentasPendientesAutorizacion = ventasPendientes
                    .Where(v => v.RequiereAutorizacion)
                    .Take(5)
                    .Select(v => new VentaPendienteAutorizacionItemViewModel
                    {
                        VentaId = v.Id,
                        Numero = v.Numero,
                        Fecha = v.FechaVenta, // VentaViewModel ya la trae en hora comercial (MappingProfile)
                        Total = v.Total,
                        Resumen = v.RazonesAutorizacion.Any()
                            ? string.Join("; ", v.RazonesAutorizacion.Select(r => r.Descripcion))
                            : null
                    })
                    .ToList();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error obteniendo ventas pendientes de autorización para cliente {Id}", cliente.Id);
            }

            return detalleViewModel;
        }

        private void CargarDropdowns()
        {
            // Filtro del listado: la abreviatura, como la columna y el chip (el nombre largo no entra en el filtro angosto).
            ViewBag.TiposDocumento = new SelectList(TiposDocumentoIdentidad.Todos, nameof(TiposDocumentoIdentidad.Tipo.Codigo), nameof(TiposDocumentoIdentidad.Tipo.Abreviatura));
            ViewBag.EstadosCiviles = new SelectList(DropdownConstants.EstadosCiviles);
            ViewBag.TiposEmpleo = new SelectList(DropdownConstants.TiposEmpleo);
            // Las provincias las arma el parcial _ProvinciaOpciones desde la lista oficial.

            // Niveles de riesgo crediticio (1-5)
            ViewBag.NivelesRiesgo = Enum.GetValues<NivelRiesgoCredito>()
                .Select(n => new SelectListItem
                {
                    Value = ((int)n).ToString(),
                    Text = n.GetDisplayName()
                })
                .ToList();
        }

        private async Task CargarPerfilesCredito(int? perfilSeleccionadoId = null)
        {
            var perfiles = await _configuracionPagoService.GetPerfilesCreditoAsync();
            ViewBag.PerfilesCredito = new SelectList(perfiles, "Id", "Nombre", perfilSeleccionadoId);
        }

        private async Task<ClienteCreditoLimitesViewModel> ConstruirModeloLimitesPorPuntajeAsync()
        {
            var dbItems = await _creditoDisponibleService.GetAllLimitesPorPuntajeAsync();

            var items = new List<ClienteCreditoLimiteItemViewModel>();

            foreach (var puntaje in Enumerable.Range(0, 6))
            {
                var existente = dbItems.FirstOrDefault(x => x.Puntaje == puntaje);
                if (existente != null)
                {
                    items.Add(new ClienteCreditoLimiteItemViewModel
                    {
                        Id = existente.Id,
                        Puntaje = existente.Puntaje,
                        LimiteMonto = existente.LimiteMonto,
                        Activo = existente.Activo,
                        FechaActualizacion = existente.FechaActualizacion,
                        UsuarioActualizacion = existente.UsuarioActualizacion
                    });
                }
                else
                {
                    items.Add(new ClienteCreditoLimiteItemViewModel
                    {
                        Puntaje = puntaje,
                        LimiteMonto = 0m,
                        Activo = true
                    });
                }
            }

            return new ClienteCreditoLimitesViewModel { Items = items };
        }

        private async Task<List<ClienteNivelCreditoOpcionViewModel>> ConstruirOpcionesNivelCreditoAsync()
        {
            var dbItems = await _creditoDisponibleService.GetAllLimitesPorPuntajeAsync();

            return Enumerable.Range(0, 6)
                .Select(nivel =>
                {
                    var existente = dbItems.FirstOrDefault(x => x.Puntaje == nivel);
                    return new ClienteNivelCreditoOpcionViewModel
                    {
                        Nivel = nivel,
                        LimiteMonto = existente?.LimiteMonto ?? 0m,
                        Activo = existente?.Activo ?? false
                    };
                })
                .ToList();
        }

        private static void AplicarSituacionBcra(ClienteViewModel vm, SituacionBcraResult resultado)
        {
            vm.SituacionCrediticiaBcra = resultado.SituacionCrediticiaBcra;
            vm.SituacionCrediticiaDescripcion = resultado.SituacionCrediticiaDescripcion;
            vm.SituacionCrediticiaPeriodo = resultado.SituacionCrediticiaPeriodo;
            vm.SituacionCrediticiaUltimaConsultaUtc = resultado.SituacionCrediticiaUltimaConsultaUtc;
            vm.SituacionCrediticiaConsultaOk = resultado.SituacionCrediticiaConsultaOk;
            vm.SituacionCrediticiaBcraUltimoExito = resultado.SituacionCrediticiaBcraUltimoExito;
            vm.SituacionCrediticiaDescripcionUltimoExito = resultado.SituacionCrediticiaDescripcionUltimoExito;
            vm.SituacionCrediticiaPeriodoUltimoExito = resultado.SituacionCrediticiaPeriodoUltimoExito;
            vm.SituacionCrediticiaUltimoExitoUtc = resultado.SituacionCrediticiaUltimoExitoUtc;
        }

        #endregion

        #region Garante

        /// <summary>
        /// GET /Cliente/BuscarPosiblesGarantes?q=...&amp;clienteId=...
        /// Devuelve candidatos a garante filtrados por nombre o documento.
        /// </summary>
        [HttpGet]
        [PermisoRequerido(Modulo = "clientes", Accion = "view")]
        public async Task<IActionResult> BuscarPosiblesGarantes(string? q, int clienteId)
        {
            if (string.IsNullOrWhiteSpace(q) || q.Length < 2)
                return Json(new List<object>());

            var candidatos = await _garanteService.BuscarCandidatosAsync(q, clienteId, maxResultados: 10);

            var resultado = candidatos.Select(c => new
            {
                clienteId = c.ClienteId,
                nombreCompleto = c.NombreCompleto,
                numeroDocumento = c.NumeroDocumento,
                tipoDocumento = TiposDocumentoIdentidad.Abreviatura(c.TipoDocumento),
                puntajeCliente = c.PuntajeCliente,
                fuentePuntaje = c.FuentePuntaje,
                activo = c.Activo,
                cantidadCompras = c.CantidadCompras,
                garantiasActivas = c.GarantiasActivas,
                display = $"{c.NombreCompleto} — {TiposDocumentoIdentidad.Texto(c.TipoDocumento, c.NumeroDocumento)} — Puntaje {c.PuntajeCliente}"
            });

            return Json(resultado);
        }

        /// <summary>
        /// POST /Cliente/AsignarGarante
        /// Asigna un cliente como garante de otro. Valida todas las reglas antes de persistir.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "edit")]
        public async Task<IActionResult> AsignarGarante([FromBody] AsignarGaranteRequest request)
        {
            if (request is null || request.ClienteId <= 0 || request.GaranteClienteId <= 0)
                return BadRequest(new { ok = false, error = "Datos inválidos." });

            var usuario = _currentUser.GetUsername();
            var (ok, error) = await _garanteService.AsignarGaranteAsync(
                request.ClienteId,
                request.GaranteClienteId,
                request.Observacion,
                usuario);

            if (!ok)
                return BadRequest(new { ok = false, error });

            var info = await _garanteService.ObtenerInfoGaranteAsync(request.ClienteId);
            return Ok(new { ok = true, garante = info });
        }

        /// <summary>
        /// POST /Cliente/RemoverGarante
        /// Remueve el garante actual del cliente (baja suave).
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "clientes", Accion = "edit")]
        public async Task<IActionResult> RemoverGarante([FromBody] RemoverGaranteRequest request)
        {
            if (request is null || request.ClienteId <= 0)
                return BadRequest(new { ok = false, error = "Datos inválidos." });

            var motivo = string.IsNullOrWhiteSpace(request.Motivo) ? "Removido manualmente." : request.Motivo;
            var usuario = _currentUser.GetUsername();

            var (ok, error) = await _garanteService.RemoverGaranteAsync(request.ClienteId, motivo, usuario);

            if (!ok)
                return BadRequest(new { ok = false, error });

            return Ok(new { ok = true });
        }

        #endregion
    }
}
