using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers;

[Authorize]
public class SeguridadController : Controller
{
    // Ordered list of tabs with the minimum permission required to view each one.
    private static readonly (string Tab, string Modulo, string Accion)[] TabPermissions =
    [
        ("usuarios",    "usuarios", "view"),
        ("roles",       "roles",    "view"),
        ("permisos-rol","roles",    "view"),
        ("auditoria",   "roles",    "view")
    ];

    private readonly IRolService _rolService;
    private readonly IUsuarioService _usuarioService;
    private readonly ISeguridadAuditoriaService _seguridadAuditoria;
    private readonly IGuardiaPrivilegiosService _guardia;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<SeguridadController> _logger;

    public SeguridadController(
        IRolService rolService,
        IUsuarioService usuarioService,
        ISeguridadAuditoriaService seguridadAuditoria,
        IGuardiaPrivilegiosService guardia,
        ICurrentUserService currentUser,
        ILogger<SeguridadController> logger)
    {
        _rolService = rolService;
        _usuarioService = usuarioService;
        _seguridadAuditoria = seguridadAuditoria;
        _guardia = guardia;
        _currentUser = currentUser;
        _logger = logger;
    }

    #region Dashboard

    [HttpGet]
    public async Task<IActionResult> Index(
        string? tab,
        bool mostrarInactivos = false,
        string? roleId = null,
        string? buscarModulo = null,
        string? grupo = null,
        List<string>? compareIds = null,
        bool soloDiferencias = true,
        string? usuario = null,
        string? modulo = null,
        string? accion = null,
        DateOnly? desde = null,
        DateOnly? hasta = null,
        int pagina = 1)
    {
        var activeTab = ResolvePermittedTab(NormalizeTab(tab));
        if (string.IsNullOrEmpty(activeTab))
            return Forbid();

        // Un rango invertido mostraba la auditoría vacía como si no hubiera eventos.
        if (activeTab == "auditoria" && desde.HasValue && hasta.HasValue && desde.Value > hasta.Value)
        {
            TempData["Error"] = "La fecha desde no puede ser posterior a la fecha hasta.";
            return RedirectToAction(nameof(Index), new { tab = "auditoria", usuario, modulo, accion });
        }

        var roles = await _rolService.GetAllRolesAsync();
        var roleMetadata = await _rolService.GetAllRoleMetadataAsync();
        var stats = await _rolService.GetRoleAggregateStatsAsync();
        var userStats = await _usuarioService.GetDashboardStatsAsync();

        var viewModel = new SeguridadIndexViewModel
        {
            ActiveTab = activeTab,
            UsuariosActivos = userStats.Activos,
            UsuariosBloqueados = userStats.Bloqueados,
            RolesActivos = roles.Count(role =>
                !roleMetadata.TryGetValue(role.Id, out var metadata) || metadata.Activo),
            PermisosAsignados = stats.PermissionCounts.Values.Sum(),
            UsuariosTab = activeTab == "usuarios"
                ? await BuildUsuariosTabViewModelAsync(mostrarInactivos)
                : null,
            RolesTab = activeTab == "roles"
                ? await BuildRolesTabViewModelAsync(roles, roleMetadata)
                : null,
            PermisosRolTab = activeTab == "permisos-rol"
                ? await BuildPermisosRolViewModelAsync(roleId, buscarModulo, grupo, roles, roleMetadata, compareIds, soloDiferencias)
                : null,
            AuditoriaTab = activeTab == "auditoria"
                ? await BuildAuditoriaViewModelAsync(usuario, modulo, accion, desde, hasta, pagina)
                : null
        };

        return View(viewModel);
    }

    #endregion

    #region Gestión de usuarios

    [HttpGet]
    [PermisoRequerido(Modulo = "usuarios", Accion = "update")]
    public async Task<IActionResult> EditUsuario(string id, string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return NotFound();
        }

        try
        {
            var model = await BuildEditUsuarioViewModelAsync(id);
            if (model == null)
            {
                return NotFound();
            }

            ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);
            return View("EditUsuario_tw", model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al cargar la edición de seguridad para usuario {UserId}", id);
            TempData["Error"] = "Error al cargar la edición del usuario.";
            return RedirectToAction(nameof(Index), new { tab = "usuarios" });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "usuarios", Accion = "update")]
    public async Task<IActionResult> EditUsuario(SeguridadEditarUsuarioViewModel model, string? returnUrl)
    {
        ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);

        model.RolesSeleccionados = model.RolesSeleccionados
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (model.RowVersion is null || model.RowVersion.Length == 0)
        {
            ModelState.AddModelError(string.Empty, "No se recibió la versión de fila (RowVersion). Recargá la pantalla e intentá nuevamente.");
        }

        await PopulateEditUsuarioOptionsAsync(model);

        if (!ModelState.IsValid)
        {
            return View("EditUsuario_tw", model);
        }

        try
        {
            string? sucursalNombre = null;
            if (model.SucursalId.HasValue)
            {
                var sucursalOption = model.AllSucursales?.FirstOrDefault(s => s.Id == model.SucursalId.Value);
                if (sucursalOption == null && !await _usuarioService.ExistsSucursalActivaAsync(model.SucursalId.Value))
                {
                    ModelState.AddModelError(nameof(model.SucursalId), "La sucursal seleccionada no existe o está inactiva.");
                }
                else
                {
                    sucursalNombre = sucursalOption?.Nombre;
                }
            }

            var unicidadErrors = await _usuarioService.ValidarUnicidadUsuarioAsync(model.Id, model.UserName, model.Email);
            foreach (var error in unicidadErrors)
            {
                ModelState.AddModelError(error.Campo, error.Mensaje);
            }

            var invalidRoles = await _rolService.GetRolesInvalidosAsync(model.RolesSeleccionados);

            if (invalidRoles.Any())
            {
                ModelState.AddModelError(nameof(model.RolesSeleccionados),
                    $"Roles inválidos: {string.Join(", ", invalidRoles)}");
            }

            if (!ModelState.IsValid)
            {
                return View("EditUsuario_tw", model);
            }

            var guardiaUsuario = await _guardia.ValidarGestionUsuarioAsync(model.Id);
            var rolesActuales = await _rolService.GetUserRolesAsync(model.Id);
            var rolesAgregar = model.RolesSeleccionados
                .Except(rolesActuales, StringComparer.OrdinalIgnoreCase).ToList();
            var rolesQuitar = rolesActuales
                .Except(model.RolesSeleccionados, StringComparer.OrdinalIgnoreCase).ToList();
            var guardiaRoles = guardiaUsuario.Permitido
                ? await _guardia.ValidarCambioRolesAsync(rolesAgregar, rolesQuitar)
                : guardiaUsuario;

            if (!guardiaRoles.Permitido)
            {
                await _guardia.RegistrarDenegacionAsync("Editar usuario", $"Usuario \"{model.UserName}\"", guardiaRoles.Motivo!);
                ModelState.AddModelError(string.Empty, guardiaRoles.Motivo!);
                Response.StatusCode = StatusCodes.Status403Forbidden;
                return View("EditUsuario_tw", model);
            }

            var result = UsuarioUpdateResult.Failed("Operación no ejecutada.");
            var rolDenegadoBajoLock = GuardiaResultado.Ok;
            var invariante = await _guardia.EjecutarConservandoSuperAdminAsync(async () =>
            {
                // Con el lock tomado se recalculan los deltas con los roles vigentes: el servicio también los
                // recalcula, y un cambio concurrente no debe esquivar la regla de rango/permisos.
                var rolesVigentes = await _rolService.GetUserRolesAsync(model.Id);
                rolDenegadoBajoLock = await _guardia.ValidarCambioRolesAsync(
                    model.RolesSeleccionados.Except(rolesVigentes, StringComparer.OrdinalIgnoreCase).ToList(),
                    rolesVigentes.Except(model.RolesSeleccionados, StringComparer.OrdinalIgnoreCase).ToList());
                if (!rolDenegadoBajoLock.Permitido)
                    return false;

                result = await _usuarioService.UpdateUsuarioAsync(new UsuarioUpdateRequest
                {
                    UserId = model.Id,
                    UserName = model.UserName,
                    Email = model.Email,
                    Nombre = model.Nombre,
                    Apellido = model.Apellido,
                    Telefono = model.Telefono,
                    SucursalId = model.SucursalId,
                    SucursalNombre = sucursalNombre,
                    Activo = model.Activo,
                    // Misma política que Desactivar, Delete, Reactivar y la acción masiva de UsuariosController.
                    PuedeCambiarActivo = _currentUser.HasPermission("usuarios", "delete"),
                    RolesDeseados = model.RolesSeleccionados,
                    RowVersion = model.RowVersion!,
                    EditadoPor = _currentUser.GetUsername()
                });
                return result.Ok;
            }, [model.Id]);

            if (!rolDenegadoBajoLock.Permitido)
            {
                await _guardia.RegistrarDenegacionAsync("Editar usuario", $"Usuario \"{model.UserName}\"", rolDenegadoBajoLock.Motivo!);
                ModelState.AddModelError(string.Empty, rolDenegadoBajoLock.Motivo!);
                Response.StatusCode = StatusCodes.Status403Forbidden;
                return View("EditUsuario_tw", model);
            }

            if (!invariante.Permitido)
            {
                await _guardia.RegistrarDenegacionAsync("Editar usuario", $"Usuario \"{model.UserName}\"", invariante.Motivo!);
                ModelState.AddModelError(string.Empty, invariante.Motivo!);
                Response.StatusCode = StatusCodes.Status403Forbidden;
                return View("EditUsuario_tw", model);
            }

            if (result.CambioDeActivoDenegado)
            {
                await _guardia.RegistrarDenegacionAsync("Editar usuario", $"Usuario \"{model.UserName}\"", result.Errors[0]);
                ModelState.AddModelError(string.Empty, result.Errors[0]);
                // Lo guardado es lo contrario de lo pedido: la pantalla vuelve a mostrar el estado real de la cuenta.
                ModelState.Remove(nameof(model.Activo));
                model.Activo = !model.Activo;
                Response.StatusCode = StatusCodes.Status403Forbidden;
                return View("EditUsuario_tw", model);
            }

            if (!result.Ok)
            {
                if (result.ConcurrencyConflict)
                {
                    _logger.LogWarning("Conflicto de concurrencia al editar usuario {UserId} desde Seguridad", model.Id);
                }

                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error);
                }

                return View("EditUsuario_tw", model);
            }

            _logger.LogInformation("Usuario editado desde Seguridad: {UserId} por {Admin}",
                model.Id, _currentUser.GetUsername());
            TempData["Success"] = $"Usuario '{model.UserName}' actualizado exitosamente.";
            await _seguridadAuditoria.RegistrarEventoAsync(
                "Seguridad",
                "Editar",
                $"Usuario \"{model.UserName}\"",
                $"Edición de usuario. Roles: {(model.RolesSeleccionados.Count > 0 ? string.Join(", ", model.RolesSeleccionados) : "sin roles")} · Sucursal: {sucursalNombre ?? "sin sucursal"} · Estado: {(model.Activo ? "activo" : "inactivo")}.");

            var safeReturnUrl = Url.GetSafeReturnUrl(returnUrl);
            if (safeReturnUrl != null)
            {
                return LocalRedirect(safeReturnUrl);
            }

            return RedirectToAction(nameof(Index), new { tab = "usuarios" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al editar usuario {UserId} desde Seguridad", model.Id);
            ModelState.AddModelError(string.Empty, "Error al actualizar el usuario.");
            return View("EditUsuario_tw", model);
        }
    }

    #endregion

    #region Gestión de roles

    [HttpGet]
    [PermisoRequerido(Modulo = "roles", Accion = "view")]
    public async Task<IActionResult> RolDetails(string id, string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return NotFound();
        }

        try
        {
            var model = await BuildRoleDetailsViewModelAsync(id);
            if (model == null)
            {
                return NotFound();
            }

            ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);
            return View("RolDetails_tw", model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al cargar detalle de rol {RoleId}", id);
            TempData["Error"] = "Error al cargar el detalle del rol.";
            return RedirectToAction(nameof(Index), new { tab = "roles" });
        }
    }

    [HttpGet]
    [PermisoRequerido(Modulo = "roles", Accion = "create")]
    public IActionResult CreateRol(string? returnUrl)
    {
        ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);
        return PartialView("_CreateRoleModal_tw", new CrearRolViewModel { Activo = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "roles", Accion = "create")]
    public async Task<IActionResult> CreateRol([FromForm] CrearRolViewModel model, string? returnUrl)
    {
        var safeReturnUrl = Url.GetSafeReturnUrl(returnUrl);
        NormalizeRoleCreateModel(model);
        if (string.IsNullOrWhiteSpace(model.Nombre))
        {
            ModelState.AddModelError(nameof(model.Nombre), "El nombre del rol es requerido.");
        }

        if (!ModelState.IsValid)
        {
            return this.JsonModelErrors();
        }

        var guardiaNombre = await _guardia.ValidarNombreRolAsync(model.Nombre);
        if (!guardiaNombre.Permitido)
        {
            return await DenegarJsonAsync("Crear rol", $"Rol \"{model.Nombre}\"", guardiaNombre.Motivo!);
        }

        if (await _rolService.RoleExistsAsync(model.Nombre))
        {
            ModelState.AddModelError(nameof(model.Nombre), $"El rol '{model.Nombre}' ya existe.");
            return this.JsonModelErrors();
        }

        try
        {
            var (ok, error, roleId, roleName) = await _rolService.CreateRoleWithMetadataAsync(
                model.Nombre, model.Descripcion, model.Activo);

            if (!ok)
            {
                ModelState.AddModelError(string.Empty, error ?? "Error al crear el rol.");
                return this.JsonModelErrors();
            }

            _logger.LogInformation("Rol creado desde Seguridad: {RoleName} por {Admin}", roleName, _currentUser.GetUsername());
            TempData["Success"] = $"Rol '{roleName}' creado correctamente.";
            await _seguridadAuditoria.RegistrarEventoAsync(
                "Seguridad",
                "Crear",
                $"Rol \"{roleName}\"",
                $"Rol creado con estado {(model.Activo ? "activo" : "inactivo")}.");
            return Json(new
            {
                success = true,
                redirectUrl = safeReturnUrl ?? Url.Action(nameof(Index), new { tab = "roles" })
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al crear rol {RoleName} desde Seguridad", model.Nombre);
            ModelState.AddModelError(string.Empty, "Error al crear el rol.");
            return this.JsonModelErrors();
        }
    }

    [HttpGet]
    [PermisoRequerido(Modulo = "roles", Accion = "update")]
    public async Task<IActionResult> EditRol(string id, string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return NotFound();
        }

        var role = await _rolService.GetRoleByIdAsync(id);
        if (role == null)
        {
            return NotFound();
        }

        var metadata = await _rolService.GetRoleMetadataAsync(role.Id);
        ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);

        return PartialView("_EditRoleModal_tw", new EditarRolViewModel
        {
            Id = role.Id,
            Nombre = role.Name ?? string.Empty,
            Descripcion = metadata?.Descripcion ?? RolMetadataDefaults.GetDescripcion(role.Name),
            Activo = metadata?.Activo ?? true
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "roles", Accion = "update")]
    public async Task<IActionResult> EditRol([FromForm] EditarRolViewModel model, string? returnUrl)
    {
        var safeReturnUrl = Url.GetSafeReturnUrl(returnUrl);
        NormalizeRoleEditModel(model);
        if (string.IsNullOrWhiteSpace(model.Nombre))
        {
            ModelState.AddModelError(nameof(model.Nombre), "El nombre del rol es requerido.");
        }

        if (!ModelState.IsValid)
        {
            return this.JsonModelErrors();
        }

        var guardia = await _guardia.ValidarGestionRolAsync(model.Id);
        if (guardia.Permitido)
            guardia = await _guardia.ValidarInmutabilidadRolSuperAdminAsync(model.Id, model.Nombre, model.Activo, eliminar: false);
        if (guardia.Permitido)
            guardia = await _guardia.ValidarIdentidadRolReservadoAsync(model.Id, model.Nombre, model.Activo, eliminar: false);

        // Reactivar un rol desde acá es lo mismo que ToggleRolActivo(activo: true): mismo control.
        if (guardia.Permitido && model.Activo)
        {
            var metadataActual = await _rolService.GetRoleMetadataAsync(model.Id);
            if (metadataActual is { Activo: false })
                guardia = await _guardia.ValidarActivacionRolAsync(model.Id);
        }

        if (!guardia.Permitido)
        {
            return await DenegarJsonAsync("Editar rol", $"Rol \"{model.Nombre}\"", guardia.Motivo!);
        }

        try
        {
            var (ok, error, roleName) = await _rolService.UpdateRoleWithMetadataAsync(
                model.Id, model.Nombre, model.Descripcion, model.Activo);

            if (!ok)
            {
                ModelState.AddModelError(string.Empty, error ?? "Error al actualizar el rol.");
                return this.JsonModelErrors();
            }

            _logger.LogInformation("Rol editado desde Seguridad: {RoleId} por {Admin}", model.Id, _currentUser.GetUsername());
            TempData["Success"] = $"Rol '{roleName}' actualizado correctamente.";
            await _seguridadAuditoria.RegistrarEventoAsync(
                "Seguridad",
                "Editar",
                $"Rol \"{roleName}\"",
                $"Rol actualizado. Estado: {(model.Activo ? "activo" : "inactivo")}.");
            return Json(new
            {
                success = true,
                redirectUrl = safeReturnUrl ?? Url.Action(nameof(Index), new { tab = "roles" })
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al editar rol {RoleId} desde Seguridad", model.Id);
            ModelState.AddModelError(string.Empty, "Error al actualizar el rol.");
            return this.JsonModelErrors();
        }
    }

    [HttpGet]
    [PermisoRequerido(Modulo = "roles", Accion = "create")]
    public async Task<IActionResult> DuplicateRol(string id, string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return NotFound();
        }

        var role = await _rolService.GetRoleByIdAsync(id);
        if (role == null)
        {
            return NotFound();
        }

        var metadata = await _rolService.GetRoleMetadataAsync(role.Id);
        ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);

        return PartialView("_DuplicateRoleModal_tw", new DuplicarRolViewModel
        {
            RolOrigenId = role.Id,
            RolOrigenNombre = role.Name ?? string.Empty,
            Nombre = await BuildDuplicateRoleNameAsync(role.Name),
            Descripcion = metadata?.Descripcion,
            Activo = metadata?.Activo ?? true
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "roles", Accion = "create")]
    public async Task<IActionResult> DuplicateRol([FromForm] DuplicarRolViewModel model, string? returnUrl)
    {
        var safeReturnUrl = Url.GetSafeReturnUrl(returnUrl);
        model.Nombre = (model.Nombre ?? string.Empty).Trim();
        model.Descripcion = NormalizeNullable(model.Descripcion);
        if (string.IsNullOrWhiteSpace(model.Nombre))
        {
            ModelState.AddModelError(nameof(model.Nombre), "El nombre del rol es requerido.");
        }

        if (!ModelState.IsValid)
        {
            return this.JsonModelErrors();
        }

        var guardia = await _guardia.ValidarNombreRolAsync(model.Nombre);
        if (guardia.Permitido)
            guardia = await _guardia.ValidarDuplicadoRolAsync(model.RolOrigenId);
        if (!guardia.Permitido)
        {
            return await DenegarJsonAsync("Duplicar rol", $"Rol origen \"{model.RolOrigenId}\"", guardia.Motivo!);
        }

        try
        {
            var (ok, error, roleId, roleName, permisosCopiados) = await _rolService.DuplicateRoleAsync(
                model.RolOrigenId, model.Nombre, model.Descripcion, model.Activo);

            if (!ok)
            {
                ModelState.AddModelError(string.Empty, error ?? "Error al duplicar el rol.");
                return this.JsonModelErrors();
            }

            _logger.LogInformation("Rol duplicado desde Seguridad: {SourceRoleId} -> {NewRole} por {Admin}",
                model.RolOrigenId, roleName, _currentUser.GetUsername());
            TempData["Success"] = $"Rol '{roleName}' duplicado correctamente.";
            await _seguridadAuditoria.RegistrarEventoAsync(
                "Seguridad",
                "Crear",
                $"Rol \"{roleName}\"",
                $"Rol duplicado desde \"{model.RolOrigenId}\" con {permisosCopiados} permisos.");
            return Json(new
            {
                success = true,
                redirectUrl = safeReturnUrl ?? Url.Action(nameof(Index), new { tab = "roles" })
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al duplicar rol {RoleId} desde Seguridad", model.RolOrigenId);
            ModelState.AddModelError(string.Empty, "Error al duplicar el rol.");
            return this.JsonModelErrors();
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "roles", Accion = "update")]
    public async Task<IActionResult> ToggleRolActivo(string id, bool activo, string? returnUrl)
    {
        var guardiaEstado = await _guardia.ValidarIdentidadRolReservadoAsync(id, null, activo, eliminar: false);
        if (guardiaEstado.Permitido && activo)
            guardiaEstado = await _guardia.ValidarActivacionRolAsync(id);
        if (!guardiaEstado.Permitido)
        {
            await _guardia.RegistrarDenegacionAsync(activo ? "Activar rol" : "Desactivar rol", $"Rol \"{id}\"", guardiaEstado.Motivo!);
            TempData["Error"] = guardiaEstado.Motivo;
            return RedirectToAction(nameof(Index), new { tab = "roles" });
        }

        try
        {
            if (!activo)
            {
                var rol = await _rolService.GetRoleByIdAsync(id);
                if (rol?.Name == Roles.SuperAdmin)
                {
                    TempData["Error"] = $"El rol '{Roles.SuperAdmin}' no se puede desactivar.";
                    return RedirectToAction(nameof(Index), new { tab = "roles" });
                }

                if (rol?.Name != null && await _rolService.UserIsInRoleAsync(_currentUser.GetUserId(), rol.Name))
                {
                    TempData["Error"] = $"No podés desactivar el rol '{rol.Name}' porque es uno de tus propios roles.";
                    return RedirectToAction(nameof(Index), new { tab = "roles" });
                }
            }

            var activoAnterior = (await _rolService.GetRoleMetadataAsync(id))?.Activo ?? true;
            var roleName = await _rolService.ToggleRoleActivoAsync(id, activo);
            if (roleName == null)
            {
                TempData["Error"] = "Rol no encontrado.";
                return RedirectToAction(nameof(Index), new { tab = "roles" });
            }

            var actionLabel = activo ? "activado" : "desactivado";
            _logger.LogInformation("Rol {RoleId} {ActionLabel} desde Seguridad por {Admin}", id, actionLabel, _currentUser.GetUsername());
            TempData["Success"] = $"Rol '{roleName}' {actionLabel} correctamente.";
            if (activoAnterior != activo)
            {
                await _seguridadAuditoria.RegistrarEventoAsync(
                    "Seguridad",
                    activo ? "Activar" : "Desactivar",
                    $"Rol \"{roleName}\"",
                    $"Rol {actionLabel} desde Seguridad.");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al cambiar estado del rol {RoleId}", id);
            TempData["Error"] = "Error al actualizar el estado del rol.";
        }

        var safeReturnUrl = Url.GetSafeReturnUrl(returnUrl);
        return safeReturnUrl != null
            ? LocalRedirect(safeReturnUrl)
            : RedirectToAction(nameof(Index), new { tab = "roles" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "roles", Accion = "delete")]
    public async Task<IActionResult> DeleteRol(string id, string? returnUrl)
    {
        var guardia = await _guardia.ValidarGestionRolAsync(id);
        if (guardia.Permitido)
            guardia = await _guardia.ValidarInmutabilidadRolSuperAdminAsync(id, null, null, eliminar: true);
        if (guardia.Permitido)
            guardia = await _guardia.ValidarIdentidadRolReservadoAsync(id, null, null, eliminar: true);
        if (!guardia.Permitido)
        {
            await _guardia.RegistrarDenegacionAsync("Eliminar rol", $"Rol \"{id}\"", guardia.Motivo!);
            TempData["Error"] = guardia.Motivo;
            return RedirectToAction(nameof(Index), new { tab = "roles" });
        }

        try
        {
            // Después de borrar ya no hay de dónde leer el nombre para la auditoría.
            var nombreRol = (await _rolService.GetRoleByIdAsync(id))?.Name ?? id;
            var result = await _rolService.DeleteRoleAsync(id);
            if (result.Succeeded)
            {
                TempData["Success"] = "Rol eliminado correctamente.";
                await _seguridadAuditoria.RegistrarEventoAsync(
                    "Seguridad",
                    "Eliminar",
                    $"Rol \"{nombreRol}\"",
                    "Rol eliminado junto con sus permisos.");
            }
            else
            {
                TempData["Error"] = string.Join(" ", result.Errors.Select(e => e.Description));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al eliminar rol {RoleId}", id);
            TempData["Error"] = "Error al eliminar el rol.";
        }

        var safeReturnUrl = Url.GetSafeReturnUrl(returnUrl);
        return safeReturnUrl != null
            ? LocalRedirect(safeReturnUrl)
            : RedirectToAction(nameof(Index), new { tab = "roles" });
    }

    #endregion

    #region Gestión de permisos

    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "roles", Accion = "assignpermissions")]
    public async Task<IActionResult> SavePermisosRol(string roleId, List<int>? accionIds, string? returnUrl)
    {
        var safeReturnUrl = Url.GetSafeReturnUrl(returnUrl);

        if (string.IsNullOrWhiteSpace(roleId))
        {
            TempData["Error"] = "Debés seleccionar un rol.";
            return RedirectToAction(nameof(Index), new { tab = "permisos-rol" });
        }

        var role = await _rolService.GetRoleByIdAsync(roleId);
        if (role == null)
        {
            TempData["Error"] = "Rol no encontrado.";
            return RedirectToAction(nameof(Index), new { tab = "permisos-rol" });
        }

        var guardia = await _guardia.ValidarCambioPermisosRolAsync(roleId, accionIds ?? []);
        if (!guardia.Permitido)
        {
            await _guardia.RegistrarDenegacionAsync("Guardar permisos de rol", $"Rol \"{role.Name}\"", guardia.Motivo!);
            TempData["Error"] = guardia.Motivo;
            return RedirectToAction(nameof(Index), new { tab = "permisos-rol", roleId });
        }

        try
        {
            var (ok, error, permisosAsignados) = await _rolService.SyncPermisosForRoleAsync(roleId, accionIds ?? []);

            if (!ok)
            {
                TempData["Error"] = error ?? "Error al guardar los permisos del rol.";
            }
            else
            {
                _logger.LogInformation("Permisos guardados para rol {RoleId} por {Admin}", roleId, _currentUser.GetUsername());
                TempData["Success"] = $"Permisos actualizados para '{role.Name}'.";
                await _seguridadAuditoria.RegistrarEventoAsync(
                    "Seguridad",
                    "Permisos",
                    $"Rol \"{role.Name}\"",
                    $"{permisosAsignados} permisos guardados manualmente.");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al guardar permisos del rol {RoleId}", roleId);
            TempData["Error"] = "Error al guardar los permisos del rol.";
        }

        return safeReturnUrl != null
            ? LocalRedirect(safeReturnUrl)
            : RedirectToAction(nameof(Index), new { tab = "permisos-rol", roleId });
    }

    [HttpGet]
    [PermisoRequerido(Modulo = "roles", Accion = "assignpermissions")]
    public async Task<IActionResult> CopyPermisosRol(string roleId, string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(roleId))
        {
            return NotFound();
        }

        var role = await _rolService.GetRoleByIdAsync(roleId);
        if (role == null)
        {
            return NotFound();
        }

        ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);

        return PartialView("_CopyPermisosRolModal_tw", new CopiarPermisosRolViewModel
        {
            RolDestinoId = role.Id,
            RolDestinoNombre = role.Name ?? string.Empty,
            RolesDisponibles = (await GetRoleSelectorItemsAsync())
                .Where(r => r.Id != role.Id)
                .ToList()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "roles", Accion = "assignpermissions")]
    public async Task<IActionResult> CopyPermisosRol([FromForm] CopiarPermisosRolViewModel model, string? returnUrl)
    {
        var safeReturnUrl = Url.GetSafeReturnUrl(returnUrl);

        if (string.IsNullOrWhiteSpace(model.RolDestinoId))
        {
            ModelState.AddModelError(nameof(model.RolDestinoId), "Rol destino inválido.");
        }

        if (string.Equals(model.RolDestinoId, model.RolOrigenId, StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.RolOrigenId), "El rol origen debe ser distinto del rol actual.");
        }

        if (!ModelState.IsValid)
        {
            return this.JsonModelErrors();
        }

        var targetRole = await _rolService.GetRoleByIdAsync(model.RolDestinoId);
        var sourceRole = await _rolService.GetRoleByIdAsync(model.RolOrigenId);

        if (targetRole == null || sourceRole == null)
        {
            return Json(new { success = false, errors = new[] { "No se encontraron los roles seleccionados." } });
        }

        var guardia = await _guardia.ValidarCopiaPermisosAsync(sourceRole.Id, targetRole.Id);
        if (!guardia.Permitido)
        {
            return await DenegarJsonAsync("Copiar permisos entre roles", $"Rol \"{targetRole.Name}\"", guardia.Motivo!);
        }

        try
        {
            var (ok, error, permisosCopiados) = await _rolService.CopyPermisosFromRoleAsync(sourceRole.Id, targetRole.Id);

            if (!ok)
            {
                return Json(new { success = false, errors = new[] { error ?? "Error al copiar permisos entre roles." } });
            }

            _logger.LogInformation("Permisos copiados de {SourceRole} a {TargetRole} por {Admin}",
                sourceRole.Name, targetRole.Name, _currentUser.GetUsername());

            TempData["Success"] = $"Permisos copiados desde '{sourceRole.Name}' hacia '{targetRole.Name}'.";
            await _seguridadAuditoria.RegistrarEventoAsync(
                "Seguridad",
                "Permisos",
                $"Rol \"{targetRole.Name}\"",
                $"Permisos copiados desde \"{sourceRole.Name}\".");
            return Json(new
            {
                success = true,
                redirectUrl = safeReturnUrl ?? Url.Action(nameof(Index), new { tab = "permisos-rol", roleId = targetRole.Id })
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al copiar permisos entre roles {SourceRoleId} -> {TargetRoleId}", model.RolOrigenId, model.RolDestinoId);
            return Json(new { success = false, errors = new[] { "Error al copiar permisos entre roles." } });
        }
    }

    #endregion

    private async Task<IActionResult> DenegarJsonAsync(string operacion, string entidad, string motivo)
    {
        await _guardia.RegistrarDenegacionAsync(operacion, entidad, motivo);
        return StatusCode(StatusCodes.Status403Forbidden, new { success = false, errors = new[] { motivo } });
    }

    #region Auditoría

    [HttpGet]
    [PermisoRequerido(Modulo = "roles", Accion = "view")]
    public IActionResult Auditoria(
        string? usuario,
        string? modulo,
        string? accion,
        DateOnly? desde,
        DateOnly? hasta,
        int pagina = 1)
        // La auditoría vive como pestaña de Seguridad; esta ruta se conserva para enlaces guardados.
        => RedirectToAction(nameof(Index), new { tab = "auditoria", usuario, modulo, accion, desde, hasta, pagina });

    #endregion

    #region Métodos privados

    // (pagina - 1) * tamanoPagina desbordaba int con valores enormes (?pagina=2147483647) y daba un salto negativo.
    internal const int PaginaAuditoriaMaxima = 1_000_000;

    private async Task<SeguridadAuditoriaViewModel> BuildAuditoriaViewModelAsync(
        string? usuario,
        string? modulo,
        string? accion,
        DateOnly? desde,
        DateOnly? hasta,
        int pagina)
    {
        const int tamanoPagina = SeguridadAuditoriaViewModel.TamanoPaginaDefault;
        pagina = Math.Clamp(pagina, 1, PaginaAuditoriaMaxima);

        var result = await _seguridadAuditoria.ConsultarEventosAsync(
            usuario, modulo, accion, desde, hasta, (pagina - 1) * tamanoPagina, tamanoPagina);

        // Página fuera de rango (ej. filtros nuevos sobre un enlace viejo): se clampea a la última válida.
        var ultimaPagina = Math.Max(1, (int)Math.Ceiling(result.TotalRegistros / (double)tamanoPagina));
        if (pagina > ultimaPagina)
        {
            pagina = ultimaPagina;
            result = await _seguridadAuditoria.ConsultarEventosAsync(
                usuario, modulo, accion, desde, hasta, (pagina - 1) * tamanoPagina, tamanoPagina);
        }

        return new SeguridadAuditoriaViewModel
        {
            UsuarioSeleccionado = usuario,
            ModuloSeleccionado = modulo,
            AccionSeleccionada = accion,
            Desde = desde,
            Hasta = hasta,
            Pagina = pagina,
            TamanoPagina = tamanoPagina,
            TotalRegistros = result.TotalRegistros,
            Usuarios = result.Usuarios,
            Modulos = result.Modulos,
            Acciones = result.Acciones,
            Registros = result.Registros.Select(r => new RegistroAuditoriaViewModel
            {
                FechaHora = r.FechaHora,
                Usuario = r.Usuario,
                Accion = r.Accion,
                Modulo = r.Modulo,
                Entidad = r.Entidad,
                Detalle = r.Detalle,
                UsuarioTexto = r.UsuarioTexto,
                AccionTexto = r.AccionTexto,
                ModuloTexto = r.ModuloTexto,
                EntidadTexto = r.EntidadTexto
            }).ToList()
        };
    }

    private static string NormalizeTab(string? tab)
    {
        return (tab ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "roles" => "roles",
            "permisos-rol" => "permisos-rol",
            "auditoria" => "auditoria",
            _ => "usuarios"
        };
    }

    // Returns the tab the current user may actually view.
    // If the requested tab is permitted, returns it as-is.
    // Otherwise falls back to the first permitted tab in TabPermissions order.
    // Returns empty string when the user holds no security-module permission.
    private string ResolvePermittedTab(string normalizedTab)
    {
        var permitted = TabPermissions
            .Where(t => User.TienePermiso(t.Modulo, t.Accion))
            .Select(t => t.Tab)
            .ToList();

        if (permitted.Count == 0)
            return string.Empty;

        return permitted.Contains(normalizedTab) ? normalizedTab : permitted[0];
    }

    private async Task<SeguridadUsuariosTabViewModel> BuildUsuariosTabViewModelAsync(bool mostrarInactivos)
    {
        var resumenList = await _usuarioService.GetUsuariosConRolesAsync(incluirInactivos: mostrarInactivos);
        var sucursales = await _usuarioService.GetSucursalOptionsAsync();

        var usuarios = resumenList.Select(u => new UsuarioViewModel
        {
            Id = u.Id,
            Email = u.Email,
            UserName = u.UserName,
            EmailConfirmed = u.EmailConfirmed,
            LockoutEnabled = u.LockoutEnabled,
            LockoutEnd = u.LockoutEnd,
            Roles = u.Roles,
            Activo = u.Activo,
            NombreCompleto = u.NombreCompleto,
            SucursalId = u.SucursalId,
            Sucursal = u.Sucursal,
            UltimoAcceso = u.UltimoAcceso,
            FechaCreacion = u.FechaCreacion
        }).ToList();

        return new SeguridadUsuariosTabViewModel
        {
            Usuarios = usuarios,
            MostrarInactivos = mostrarInactivos,
            AllRoles = usuarios
                .SelectMany(u => u.Roles)
                .Distinct()
                .OrderBy(r => r)
                .ToList(),
            AllSucursales = sucursales
        };
    }

    private async Task<SeguridadRolesTabViewModel> BuildRolesTabViewModelAsync(
        IReadOnlyCollection<IdentityRole>? roles = null,
        IReadOnlyDictionary<string, RolMetadata>? roleMetadata = null)
    {
        var roleList = roles?.ToList() ?? await _rolService.GetAllRolesAsync();
        var metadataLookup = roleMetadata ?? await _rolService.GetAllRoleMetadataAsync();
        var aggregateStats = await _rolService.GetRoleAggregateStatsAsync();

        var userCounts = aggregateStats.UserCounts;
        var activeUserCounts = aggregateStats.ActiveUserCounts;
        var permissionCounts = aggregateStats.PermissionCounts;

        return new SeguridadRolesTabViewModel
        {
            Roles = roleList
                .Select(role =>
                {
                    metadataLookup.TryGetValue(role.Id, out var metadata);

                    return new RolViewModel
                    {
                        Id = role.Id,
                        Nombre = role.Name ?? string.Empty,
                        Descripcion = metadata?.Descripcion ?? RolMetadataDefaults.GetDescripcion(role.Name),
                        Activo = metadata?.Activo ?? true,
                        CantidadUsuarios = userCounts.GetValueOrDefault(role.Id),
                        CantidadUsuariosActivos = activeUserCounts.GetValueOrDefault(role.Id),
                        CantidadPermisos = permissionCounts.GetValueOrDefault(role.Id)
                    };
                })
                .OrderByDescending(r => r.Activo)
                .ThenBy(r => r.Nombre)
                .ToList()
        };
    }

    private async Task<SeguridadPermisosRolViewModel> BuildPermisosRolViewModelAsync(
        string? roleId,
        string? buscarModulo,
        string? grupo,
        IReadOnlyCollection<IdentityRole>? roles = null,
        IReadOnlyDictionary<string, RolMetadata>? roleMetadata = null,
        IReadOnlyCollection<string>? compareIds = null,
        bool soloDiferencias = true)
    {
        var roleList = roles?.ToList() ?? await _rolService.GetAllRolesAsync();
        var metadataLookup = roleMetadata ?? await _rolService.GetAllRoleMetadataAsync();

        var modulos = await _rolService.GetAllModulosAsync();

        var selectedRole = !string.IsNullOrWhiteSpace(roleId)
            ? roleList.FirstOrDefault(role => role.Id == roleId)
            : null;

        var permisosSeleccionados = selectedRole == null
            ? []
            : await _rolService.GetPermissionsForRoleAsync(selectedRole.Id);
        var accionesSeleccionadas = permisosSeleccionados
            .Select(p => p.AccionId)
            .ToHashSet();

        // Un módulo expone solo sus propias acciones (nombre real en español);
        // luego se agrupan por categoría para el layout de acordeón.
        var gruposModulos = modulos
            .OrderBy(m => m.Categoria)
            .ThenBy(m => m.Orden)
            .GroupBy(m => string.IsNullOrWhiteSpace(m.Categoria) ? "General" : m.Categoria)
            .Select(grupoModulos => new SeguridadPermisosRolGrupoViewModel
            {
                Nombre = grupoModulos.Key,
                Modulos = grupoModulos
                    .Select(modulo => new SeguridadPermisosRolModuloViewModel
                    {
                        ModuloId = modulo.Id,
                        ModuloNombre = modulo.Nombre,
                        ModuloClave = modulo.Clave,
                        Grupo = grupoModulos.Key,
                        Descripcion = modulo.Descripcion,
                        Acciones = modulo.Acciones
                            .OrderBy(a => a.Orden)
                            .Select(accion => new SeguridadPermisosRolAccionViewModel
                            {
                                AccionId = accion.Id,
                                AccionClave = accion.Clave,
                                AccionNombre = accion.Nombre,
                                Seleccionado = accionesSeleccionadas.Contains(accion.Id)
                            })
                            .ToList()
                    })
                    .ToList()
            })
            .ToList();

        var selectorItems = MapRoleSelectorItems(roleList, metadataLookup);

        // Solo ids de roles existentes, sin repetir y en el orden en que se pidieron.
        var comparedIds = (compareIds ?? [])
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct()
            .Where(id => selectorItems.Any(r => r.Id == id))
            .ToList();

        var comparacion = comparedIds.Count >= 2
            ? await BuildComparacionRolesAsync(comparedIds, selectorItems, modulos)
            : null;

        return new SeguridadPermisosRolViewModel
        {
            RolesComparadosIds = comparedIds,
            SoloDiferencias = soloDiferencias,
            Comparacion = comparacion,
            RolSeleccionadoId = selectedRole?.Id,
            RolSeleccionadoNombre = selectedRole?.Name,
            BuscarModulo = buscarModulo,
            GrupoSeleccionado = grupo,
            Roles = selectorItems,
            Grupos = gruposModulos
                .Select(g => g.Nombre)
                .Distinct()
                .OrderBy(g => g)
                .ToList(),
            GruposModulos = gruposModulos
        };
    }

    private async Task<SeguridadComparacionRolesViewModel> BuildComparacionRolesAsync(
        IReadOnlyList<string> roleIds,
        IReadOnlyList<SeguridadRolSelectorItemViewModel> selectorItems,
        IReadOnlyCollection<ModuloSistema> modulos)
    {
        var columnas = new List<SeguridadComparacionRolColumnaViewModel>();
        var accionesPorRol = new List<HashSet<int>>();

        foreach (var id in roleIds)
        {
            var rol = selectorItems.First(r => r.Id == id);
            var acciones = (await _rolService.GetPermissionsForRoleAsync(id))
                .Select(p => p.AccionId)
                .ToHashSet();

            accionesPorRol.Add(acciones);
            columnas.Add(new SeguridadComparacionRolColumnaViewModel
            {
                Id = rol.Id,
                Nombre = rol.Nombre,
                Activo = rol.Activo,
                TotalPermisos = acciones.Count
            });
        }

        var grupos = modulos
            .OrderBy(m => m.Categoria)
            .ThenBy(m => m.Orden)
            .GroupBy(m => string.IsNullOrWhiteSpace(m.Categoria) ? "General" : m.Categoria)
            .Select(grupo => new SeguridadComparacionGrupoViewModel
            {
                Nombre = grupo.Key,
                Filas = grupo
                    .SelectMany(modulo => modulo.Acciones
                        .OrderBy(a => a.Orden)
                        .Select(accion => new SeguridadComparacionAccionFilaViewModel
                        {
                            ModuloNombre = modulo.Nombre,
                            ModuloClave = modulo.Clave,
                            AccionNombre = accion.Nombre,
                            AccionClave = accion.Clave,
                            TienePermiso = accionesPorRol.Select(set => set.Contains(accion.Id)).ToList()
                        }))
                    .ToList()
            })
            .Where(g => g.Filas.Count > 0)
            .ToList();

        var todas = grupos.SelectMany(g => g.Filas).ToList();

        return new SeguridadComparacionRolesViewModel
        {
            Roles = columnas,
            Grupos = grupos,
            TotalAcciones = todas.Count,
            TotalDiferencias = todas.Count(f => f.EsDiferente)
        };
    }

    private async Task<SeguridadEditarUsuarioViewModel?> BuildEditUsuarioViewModelAsync(string id)
    {
        var data = await _usuarioService.GetUsuarioParaEdicionAsync(id);
        if (data == null) return null;

        var model = new SeguridadEditarUsuarioViewModel
        {
            Id = data.Id,
            UserName = data.UserName,
            Email = data.Email,
            Nombre = data.Nombre,
            Apellido = data.Apellido,
            Telefono = data.Telefono,
            RolesSeleccionados = data.Roles,
            SucursalId = data.SucursalId,
            Activo = data.Activo,
            RowVersion = data.RowVersion
        };

        await PopulateEditUsuarioOptionsAsync(model);
        return model;
    }

    private async Task PopulateEditUsuarioOptionsAsync(SeguridadEditarUsuarioViewModel model)
    {
        var allRoles = await _rolService.GetAllRolesAsync();
        model.AllRoles = allRoles
            .Select(r => r.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Cast<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name)
            .ToList();

        model.AllSucursales = await _usuarioService.GetSucursalOptionsAsync();
    }

    private async Task<RolDetalleViewModel?> BuildRoleDetailsViewModelAsync(string id)
    {
        var role = await _rolService.GetRoleByIdAsync(id);
        if (role == null)
        {
            return null;
        }

        var metadata = await _rolService.GetRoleMetadataAsync(role.Id);
        var permisos = await _rolService.GetPermissionsForRoleAsync(id);
        var usuarios = await _rolService.GetUsersInRoleAsync(role.Name ?? string.Empty, includeInactive: true);

        return new RolDetalleViewModel
        {
            Id = role.Id,
            Nombre = role.Name ?? string.Empty,
            Descripcion = metadata?.Descripcion ?? RolMetadataDefaults.GetDescripcion(role.Name),
            Activo = metadata?.Activo ?? true,
            CantidadUsuarios = usuarios.Count,
            CantidadUsuariosActivos = usuarios.Count(u => u.Activo),
            Permisos = permisos.Select(p => new PermisoViewModel
            {
                Id = p.Id,
                ModuloNombre = p.Modulo.Nombre,
                AccionNombre = p.Accion.Nombre,
                ClaimValue = p.ClaimValue
            }).ToList(),
            Usuarios = usuarios.Select(u => new UsuarioBasicoViewModel
            {
                Id = u.Id,
                Email = u.Email ?? string.Empty,
                UserName = u.UserName ?? string.Empty,
                NombreCompleto = u.NombreCompleto ?? string.Empty,
                UltimoAcceso = u.UltimoAcceso,
                Activo = u.Activo,
                EmailConfirmed = u.EmailConfirmed
            }).ToList()
        };
    }


    private static void NormalizeRoleCreateModel(CrearRolViewModel model)
    {
        model.Nombre = (model.Nombre ?? string.Empty).Trim();
        model.Descripcion = NormalizeNullable(model.Descripcion);
    }

    private static void NormalizeRoleEditModel(EditarRolViewModel model)
    {
        model.Nombre = (model.Nombre ?? string.Empty).Trim();
        model.Descripcion = NormalizeNullable(model.Descripcion);
    }

    private static string? NormalizeNullable(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task<List<SeguridadRolSelectorItemViewModel>> GetRoleSelectorItemsAsync()
    {
        var roles = await _rolService.GetAllRolesAsync();
        var metadataLookup = await _rolService.GetAllRoleMetadataAsync();
        return MapRoleSelectorItems(roles, metadataLookup);
    }

    private static List<SeguridadRolSelectorItemViewModel> MapRoleSelectorItems(
        IEnumerable<IdentityRole> roles,
        IReadOnlyDictionary<string, RolMetadata> metadataLookup)
    {
        return roles
            .Select(role =>
            {
                metadataLookup.TryGetValue(role.Id, out var metadata);
                return new SeguridadRolSelectorItemViewModel
                {
                    Id = role.Id,
                    Nombre = role.Name ?? string.Empty,
                    Activo = metadata?.Activo ?? true
                };
            })
            .OrderByDescending(role => role.Activo)
            .ThenBy(role => role.Nombre)
            .ToList();
    }

    private async Task<string> BuildDuplicateRoleNameAsync(string? sourceRoleName)
    {
        var baseName = string.IsNullOrWhiteSpace(sourceRoleName)
            ? "Rol copia"
            : $"{sourceRoleName.Trim()} Copia";

        var existingNamesSet = await _rolService.GetAllRoleNamesAsync();

        if (!existingNamesSet.Contains(baseName))
        {
            return baseName;
        }

        var suffix = 2;
        var candidate = $"{baseName} {suffix}";
        while (existingNamesSet.Contains(candidate))
        {
            suffix++;
            candidate = $"{baseName} {suffix}";
        }

        return candidate;
    }

    #endregion
}
