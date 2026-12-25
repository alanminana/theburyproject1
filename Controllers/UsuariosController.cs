using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers;

/// <summary>
/// Controller para gestión de usuarios del sistema
/// </summary>
[Authorize]
[PermisoRequerido(Modulo = "usuarios", Accion = "view")]
public class UsuariosController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IUsuarioService _usuarioService;
    private readonly IRolService _rolService;
    private readonly ISeguridadAuditoriaService _seguridadAuditoria;
    private readonly IGuardiaPrivilegiosService _guardia;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<UsuariosController> _logger;
    private readonly IdentityOptions _identityOptions;

    #region Helpers de navegación

    private IActionResult RedirectToReturnUrlOrIndex(string? returnUrl)
    {
        var safeReturnUrl = Url.GetSafeReturnUrl(returnUrl);
        return safeReturnUrl != null ? LocalRedirect(safeReturnUrl) : RedirectToAction("Index", "Seguridad", new { tab = "usuarios" });
    }

    private IActionResult RedirectToReturnUrlOrDetails(string id, string? returnUrl)
    {
        var safeReturnUrl = Url.GetSafeReturnUrl(returnUrl);
        return safeReturnUrl != null ? LocalRedirect(safeReturnUrl) : RedirectToAction(nameof(Details), new { id });
    }

    #endregion

    public UsuariosController(
        UserManager<ApplicationUser> userManager,
        IUsuarioService usuarioService,
        IRolService rolService,
        ISeguridadAuditoriaService seguridadAuditoria,
        IGuardiaPrivilegiosService guardia,
        ICurrentUserService currentUser,
        ILogger<UsuariosController> logger,
        IOptions<IdentityOptions> identityOptions)
    {
        _userManager = userManager;
        _usuarioService = usuarioService;
        _rolService = rolService;
        _seguridadAuditoria = seguridadAuditoria;
        _guardia = guardia;
        _currentUser = currentUser;
        _logger = logger;
        _identityOptions = identityOptions.Value;
    }

    #region Detalles

    /// <summary>
    /// Muestra detalles de un usuario
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Details(string id, string? returnUrl)
    {
        if (string.IsNullOrEmpty(id))
        {
            return NotFound();
        }

        ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);

        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var roles = await _userManager.GetRolesAsync(user);
            var permisos = await _rolService.GetUserEffectivePermissionsAsync(id);

            var viewModel = new UsuarioDetalleViewModel
            {
                Id = user.Id,
                Email = user.Email!,
                UserName = user.UserName!,
                EmailConfirmed = user.EmailConfirmed,
                LockoutEnabled = user.LockoutEnabled,
                LockoutEnd = user.LockoutEnd,
                Activo = user.Activo,
                Nombre = user.Nombre,
                Apellido = user.Apellido,
                Telefono = user.Telefono,
                Sucursal = user.Sucursal,
                FechaCreacion = user.FechaCreacion,
                UltimoAcceso = user.UltimoAcceso,
                FechaDesactivacion = user.FechaDesactivacion,
                DesactivadoPor = user.DesactivadoPor,
                MotivoDesactivacion = user.MotivoDesactivacion,
                Roles = roles.ToList(),
                Permisos = permisos,
            };

            return View("Details_tw", viewModel);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al obtener detalles del usuario {UserId}", id);
            TempData["Error"] = "Error al cargar los detalles del usuario";
            return RedirectToAction("Index", "Seguridad", new { tab = "usuarios" });
        }
    }

    #endregion

    #region Crear usuario

    /// <summary>
    /// Devuelve el partial del modal para crear usuario (AJAX)
    /// </summary>
    [HttpGet]
    [PermisoRequerido(Modulo = "usuarios", Accion = "create")]
    public async Task<IActionResult> Create()
    {
        await CargarRolesEnViewBag();
        await CargarSucursalesEnViewBag();
        return PartialView("_CreateModal_tw", new CrearUsuarioViewModel());
    }

    /// <summary>
    /// Crea un nuevo usuario via AJAX y devuelve JSON
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "usuarios", Accion = "create")]
    public async Task<IActionResult> Create([FromForm] CrearUsuarioViewModel model)
    {
        model.RolesSeleccionados = model.RolesSeleccionados
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (!ModelState.IsValid)
            return this.JsonModelErrors();

        try
        {
            var invalidRoles = await _rolService.GetRolesInvalidosAsync(model.RolesSeleccionados);

            if (invalidRoles.Any())
            {
                return Json(new
                {
                    success = false,
                    errors = invalidRoles.Select(r => $"El rol '{r}' no existe.").ToList()
                });
            }

            var guardia = await _guardia.ValidarCambioRolesAsync(model.RolesSeleccionados, []);
            if (!guardia.Permitido)
            {
                return await DenegarJsonAsync("Crear usuario", $"Usuario \"{model.UserName}\"", guardia.Motivo!);
            }

            var sucursal = await _usuarioService.GetSucursalByIdAsync(model.SucursalId);
            if (model.SucursalId.HasValue && sucursal == null)
            {
                return Json(new { success = false, errors = new[] { "La sucursal seleccionada no existe o está inactiva." } });
            }

            var unicidadErrors = await _usuarioService.ValidarUnicidadUsuarioAsync(string.Empty, model.UserName, model.Email);
            if (unicidadErrors.Any())
            {
                return Json(new { success = false, errors = new[] { unicidadErrors[0].Mensaje } });
            }

            var user = new ApplicationUser
            {
                UserName = model.UserName,
                Email = model.Email,
                EmailConfirmed = model.EmailConfirmed,
                Nombre = model.Nombre,
                Apellido = model.Apellido,
                Telefono = model.Telefono,
                PhoneNumber = model.Telefono,
                SucursalId = sucursal?.Id,
                Sucursal = sucursal?.Nombre,
                Activo = model.Activo,
                FechaCreacion = DateTime.UtcNow
            };

            var result = await _userManager.CreateAsync(user, model.Password);

            if (result.Succeeded)
            {
                if (model.RolesSeleccionados.Any())
                {
                    var roleResult = await _userManager.AddToRolesAsync(user, model.RolesSeleccionados);
                    if (!roleResult.Succeeded)
                    {
                        await _userManager.DeleteAsync(user);
                        return Json(new
                        {
                            success = false,
                            errors = roleResult.Errors.Select(e => e.Description).ToList()
                        });
                    }
                }

                _logger.LogInformation("Usuario creado: {Email} por {Admin}",
                    model.Email, _currentUser.GetUsername());
                TempData["Success"] = $"Usuario '{model.UserName}' creado exitosamente.";
                await _seguridadAuditoria.RegistrarEventoAsync(
                    "Seguridad",
                    "Crear",
                    $"Usuario \"{model.UserName}\"",
                    $"Alta de usuario con roles: {(model.RolesSeleccionados.Count > 0 ? string.Join(", ", model.RolesSeleccionados) : "sin roles")} · Sucursal: {sucursal?.Nombre ?? "sin sucursal"}.");
                return Json(new { success = true });
            }

            return Json(new { success = false, errors = result.Errors.Select(e => e.Description).ToList() });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al crear usuario {Email}", model.Email);
            return Json(new { success = false, errors = new[] { "Error interno al crear el usuario." } });
        }
    }

    #endregion

    #region Ciclo de vida — Desactivar / Reactivar / Eliminar

    private const string MensajeBajaYaRegistrada =
        "El usuario ya estaba inactivo: se conserva la baja original (fecha, autor y motivo).";

    /// <summary>
    /// Desactiva rápidamente un usuario (soft delete)
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "usuarios", Accion = "delete")]
    public async Task<IActionResult> Desactivar(string id, string? returnUrl)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                TempData["Error"] = "Usuario no encontrado";
                return RedirectToReturnUrlOrIndex(returnUrl);
            }

            var guardiaUsuario = await _guardia.ValidarGestionUsuarioAsync(user.Id);
            if (!guardiaUsuario.Permitido)
                return await DenegarRedirectAsync("Desactivar usuario", user, guardiaUsuario.Motivo!, returnUrl);

            if (!user.Activo)
            {
                TempData["Info"] = "El usuario ya estaba inactivo";
                return RedirectToReturnUrlOrIndex(returnUrl);
            }

            user.Activo = false;
            user.SecurityStamp = Guid.NewGuid().ToString(); // invalida cookies emitidas
            user.FechaDesactivacion = DateTime.UtcNow;
            user.DesactivadoPor = _currentUser.GetUsername();
            user.MotivoDesactivacion = "Desactivación rápida desde la grilla de usuarios.";

            IdentityResult result = IdentityResult.Failed();
            var invariante = await _guardia.EjecutarConservandoSuperAdminAsync(async () =>
            {
                result = await _userManager.UpdateAsync(user);
                return result.Succeeded;
            }, [user.Id]);
            if (!invariante.Permitido)
                return await DenegarRedirectAsync("Desactivar usuario", user, invariante.Motivo!, returnUrl);

            if (result.Succeeded)
            {
                _logger.LogInformation("Usuario desactivado rápidamente: {UserId} por usuario {User}",
                    id, _currentUser.GetUsername());
                TempData["Success"] = $"Usuario '{user.UserName}' desactivado exitosamente.";
                await _seguridadAuditoria.RegistrarEventoAsync(
                    "Seguridad",
                    "Desactivar",
                    $"Usuario \"{user.UserName}\"",
                    "Desactivación rápida desde la grilla de usuarios.");
            }
            else
            {
                TempData["Error"] = string.Join(", ", result.Errors.Select(e => e.Description));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al desactivar rápidamente usuario {UserId}", id);
            TempData["Error"] = "Error al desactivar el usuario";
        }

        return RedirectToReturnUrlOrIndex(returnUrl);
    }

    /// <summary>
    /// Muestra formulario para desactivar lógicamente un usuario
    /// </summary>
    [HttpGet]
    [PermisoRequerido(Modulo = "usuarios", Accion = "delete")]
    public async Task<IActionResult> Delete(string id, string? returnUrl)
    {
        if (string.IsNullOrEmpty(id))
        {
            return NotFound();
        }

        ViewData["ReturnUrl"] = Url.GetSafeReturnUrl(returnUrl);

        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            if (!user.Activo)
            {
                TempData["Error"] = MensajeBajaYaRegistrada;
                return RedirectToReturnUrlOrIndex(returnUrl);
            }

            var roles = await _userManager.GetRolesAsync(user);

            var viewModel = new EliminarUsuarioViewModel
            {
                Id = user.Id,
                Email = user.Email!,
                UserName = user.UserName!,
                Roles = roles.ToList()
            };

            return View("Delete_tw", viewModel);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al cargar formulario de desactivación para usuario {UserId}", id);
            TempData["Error"] = "Error al cargar el formulario de desactivación";
            return RedirectToAction("Index", "Seguridad", new { tab = "usuarios" });
        }
    }

    /// <summary>
    /// Desactiva un usuario (soft delete)
    /// </summary>
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "usuarios", Accion = "delete")]
    public async Task<IActionResult> DeleteConfirmed(string id, string? returnUrl, string? motivo)
    {
        motivo = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (motivo != null && motivo.Length > 500)
        {
            TempData["Error"] = "El motivo no puede superar los 500 caracteres.";
            return RedirectToReturnUrlOrIndex(returnUrl);
        }

        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                TempData["Error"] = "Usuario no encontrado";
                return RedirectToAction("Index", "Seguridad", new { tab = "usuarios" });
            }

            var guardiaUsuario = await _guardia.ValidarGestionUsuarioAsync(user.Id);
            if (!guardiaUsuario.Permitido)
                return await DenegarRedirectAsync("Eliminar usuario", user, guardiaUsuario.Motivo!, returnUrl);

            // La baja original (fecha, autor, motivo y sesiones invalidadas) no se vuelve a escribir. Dos solicitudes
            // simultáneas que la vean activa las separa el ConcurrencyStamp de Identity en UpdateAsync.
            if (!user.Activo)
            {
                TempData["Error"] = MensajeBajaYaRegistrada;
                return RedirectToReturnUrlOrIndex(returnUrl);
            }

            // Soft delete: marcar como inactivo en lugar de eliminar
            user.Activo = false;
            user.SecurityStamp = Guid.NewGuid().ToString(); // invalida cookies emitidas
            user.FechaDesactivacion = DateTime.UtcNow;
            user.DesactivadoPor = _currentUser.GetUsername();
            user.MotivoDesactivacion = motivo;

            IdentityResult result = IdentityResult.Failed();
            var invariante = await _guardia.EjecutarConservandoSuperAdminAsync(async () =>
            {
                result = await _userManager.UpdateAsync(user);
                return result.Succeeded;
            }, [user.Id]);
            if (!invariante.Permitido)
                return await DenegarRedirectAsync("Eliminar usuario", user, invariante.Motivo!, returnUrl);

            if (result.Succeeded)
            {
                _logger.LogInformation("Usuario desactivado: {UserId} por usuario {User}. Motivo: {Motivo}",
                    id, _currentUser.GetUsername(), motivo ?? "No especificado");
                TempData["Success"] = "Usuario desactivado exitosamente. El usuario no podrá iniciar sesión, pero se mantiene el historial de ventas y auditorías.";
                await _seguridadAuditoria.RegistrarEventoAsync(
                    "Seguridad",
                    "Desactivar",
                    $"Usuario \"{user.UserName}\"",
                    $"Baja desde el formulario de desactivación. Motivo: {motivo ?? "no especificado"}");
            }
            else if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure)))
            {
                TempData["Error"] = "Otra operación modificó el usuario al mismo tiempo: no se registró esta baja. Revisá su estado antes de reintentar.";
            }
            else
            {
                TempData["Error"] = string.Join(", ", result.Errors.Select(e => e.Description));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al desactivar usuario {UserId}", id);
            TempData["Error"] = "Error al desactivar el usuario";
        }

        return RedirectToReturnUrlOrIndex(returnUrl);
    }

    /// <summary>
    /// Reactiva un usuario previamente desactivado
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "usuarios", Accion = "delete")] // Mismo permiso que desactivar
    public async Task<IActionResult> Reactivar(string id, string? returnUrl)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                TempData["Error"] = "Usuario no encontrado";
                return RedirectToAction("Index", "Seguridad", new { tab = "usuarios" });
            }

            var guardiaUsuario = await _guardia.ValidarGestionUsuarioAsync(user.Id);
            if (!guardiaUsuario.Permitido)
                return await DenegarRedirectAsync("Reactivar usuario", user, guardiaUsuario.Motivo!, returnUrl);

            if (user.Activo)
            {
                TempData["Warning"] = "El usuario ya está activo";
                return RedirectToReturnUrlOrIndex(returnUrl);
            }

            // La reactivación borra la baja (fecha, autor y motivo): se conserva en el evento de auditoría.
            var bajaAnterior = DescribirBaja(user);

            // Reactivar usuario
            user.Activo = true;
            user.FechaDesactivacion = null;
            user.DesactivadoPor = null;
            user.MotivoDesactivacion = null;

            IdentityResult result = IdentityResult.Failed();
            var invariante = await _guardia.EjecutarConservandoSuperAdminAsync(async () =>
            {
                result = await _userManager.UpdateAsync(user);
                return result.Succeeded;
            }, [user.Id]);
            if (!invariante.Permitido)
                return await DenegarRedirectAsync("Reactivar usuario", user, invariante.Motivo!, returnUrl);

            if (result.Succeeded)
            {
                _logger.LogInformation("Usuario reactivado: {UserId} por usuario {User}",
                    id, _currentUser.GetUsername());
                TempData["Success"] = "Usuario reactivado exitosamente";
                await _seguridadAuditoria.RegistrarEventoAsync(
                    "Seguridad",
                    "Reactivar",
                    $"Usuario \"{user.UserName}\"",
                    $"Reactivación de usuario. Baja anterior: {bajaAnterior}");
            }
            else
            {
                TempData["Error"] = string.Join(", ", result.Errors.Select(e => e.Description));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al reactivar usuario {UserId}", id);
            TempData["Error"] = "Error al reactivar el usuario";
        }

        return RedirectToReturnUrlOrIndex(returnUrl);
    }

    #endregion

    #region Cambiar contraseña

    /// <summary>
    /// Devuelve el partial del modal para cambiar contraseña (AJAX)
    /// </summary>
    [HttpGet]
    [PermisoRequerido(Modulo = "usuarios", Accion = "resetpassword")]
    public async Task<IActionResult> CambiarPassword(string id)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
            return NotFound();

        var viewModel = new CambiarPasswordUsuarioViewModel
        {
            UserId = user.Id,
            UserName = user.UserName!,
            RequiredLength = _identityOptions.Password.RequiredLength,
            RequireUppercase = _identityOptions.Password.RequireUppercase,
            RequireLowercase = _identityOptions.Password.RequireLowercase,
            RequireDigit = _identityOptions.Password.RequireDigit,
            RequireNonAlphanumeric = _identityOptions.Password.RequireNonAlphanumeric
        };

        return PartialView("_CambiarPasswordModal_tw", viewModel);
    }

    /// <summary>
    /// Cambia la contraseña de un usuario via AJAX y devuelve JSON
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "usuarios", Accion = "resetpassword")]
    public async Task<IActionResult> CambiarPassword([FromForm] CambiarPasswordUsuarioViewModel model)
    {
        foreach (var error in ValidatePasswordPolicy(model.NewPassword))
        {
            ModelState.AddModelError(nameof(model.NewPassword), error);
        }

        if (!ModelState.IsValid)
            return this.JsonModelErrors();

        try
        {
            var user = await _userManager.FindByIdAsync(model.UserId);
            if (user == null)
                return Json(new { success = false, errors = new[] { "Usuario no encontrado." } });

            var guardia = await _guardia.ValidarGestionUsuarioAsync(user.Id);
            if (!guardia.Permitido)
            {
                return await DenegarJsonAsync("Reset de contraseña", $"Usuario \"{user.UserName}\"", guardia.Motivo!);
            }

            // Se revalida bajo el lock: si un SuperAdmin promovió al usuario después del chequeo previo,
            // el actor no-SuperAdmin ya no puede cambiarle la contraseña.
            var result = IdentityResult.Failed();
            var invariante = await _guardia.EjecutarConservandoSuperAdminAsync(async () =>
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                result = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);
                return result.Succeeded;
            }, [user.Id]);
            if (!invariante.Permitido)
                return await DenegarJsonAsync("Reset de contraseña", $"Usuario \"{user.UserName}\"", invariante.Motivo!);

            if (result.Succeeded)
            {
                _logger.LogInformation("Contraseña cambiada para usuario {UserId} por {User}",
                    model.UserId, _currentUser.GetUsername());
                await _seguridadAuditoria.RegistrarEventoAsync(
                    "Seguridad",
                    "Reset Password",
                    $"Usuario \"{user.UserName}\"",
                    "Reseteo manual de contraseña desde modal de Seguridad.");
                return Json(new { success = true });
            }

            return Json(new { success = false, errors = result.Errors.Select(e => e.Description).ToList() });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al cambiar contraseña de usuario {UserId}", model.UserId);
            return Json(new { success = false, errors = new[] { "Error al cambiar la contraseña." } });
        }
    }

    private IEnumerable<string> ValidatePasswordPolicy(string password)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            yield break;
        }

        var policy = _identityOptions.Password;

        if (password.Length < policy.RequiredLength)
        {
            yield return $"La contraseña debe tener al menos {policy.RequiredLength} caracteres.";
        }

        if (policy.RequireUppercase && !password.Any(char.IsUpper))
        {
            yield return "La contraseña debe incluir al menos una letra mayúscula.";
        }

        if (policy.RequireLowercase && !password.Any(char.IsLower))
        {
            yield return "La contraseña debe incluir al menos una letra minúscula.";
        }

        if (policy.RequireDigit && !password.Any(char.IsDigit))
        {
            yield return "La contraseña debe incluir al menos un número.";
        }

        if (policy.RequireNonAlphanumeric && password.All(char.IsLetterOrDigit))
        {
            yield return "La contraseña debe incluir al menos un símbolo.";
        }
    }

    #endregion

    #region Confirmar email

    /// <summary>
    /// Confirma el email de un usuario manualmente (sin token)
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "usuarios", Accion = "update")]
    public async Task<IActionResult> ConfirmarEmail(string id, string? returnUrl)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var guardia = await _guardia.ValidarGestionUsuarioAsync(user.Id);
            if (!guardia.Permitido)
            {
                await _guardia.RegistrarDenegacionAsync("Confirmar email", $"Usuario \"{user.UserName}\"", guardia.Motivo!);
                TempData["Error"] = guardia.Motivo;
                return RedirectToReturnUrlOrDetails(id, returnUrl);
            }

            if (user.EmailConfirmed)
            {
                TempData["Info"] = "El email ya estaba confirmado";
                return RedirectToReturnUrlOrDetails(id, returnUrl);
            }

            // Generar token y confirmar email
            var result = IdentityResult.Failed();
            var invariante = await _guardia.EjecutarConservandoSuperAdminAsync(async () =>
            {
                var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                result = await _userManager.ConfirmEmailAsync(user, token);
                return result.Succeeded;
            }, [user.Id]);
            if (!invariante.Permitido)
            {
                await _guardia.RegistrarDenegacionAsync("Confirmar email", $"Usuario \"{user.UserName}\"", invariante.Motivo!);
                TempData["Error"] = invariante.Motivo;
                return RedirectToReturnUrlOrDetails(id, returnUrl);
            }

            if (result.Succeeded)
            {
                _logger.LogInformation("Email confirmado para usuario {UserId} por {Admin}",
                    id, _currentUser.GetUsername());
                TempData["Success"] = $"Email confirmado exitosamente para {user.Email}. Ahora puede iniciar sesión.";
                await _seguridadAuditoria.RegistrarEventoAsync(
                    "Seguridad",
                    "Confirmar email",
                    $"Usuario \"{user.UserName}\"",
                    "Confirmación manual del email desde el detalle del usuario.");
            }
            else if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure)))
            {
                TempData["Error"] = "Otra operación modificó el usuario al mismo tiempo: no se confirmó el email. Revisá su estado antes de reintentar.";
            }
            else
            {
                TempData["Error"] = "Error al confirmar el email: " + string.Join(", ", result.Errors.Select(e => e.Description));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al confirmar email de usuario {UserId}", id);
            TempData["Error"] = "Error al confirmar el email";
        }

        return RedirectToReturnUrlOrDetails(id, returnUrl);
    }

    #endregion

    #region Bloqueo / Desbloqueo

    /// <summary>
    /// Devuelve el partial del modal para bloquear usuario (AJAX)
    /// </summary>
    [HttpGet]
    [PermisoRequerido(Modulo = "usuarios", Accion = "update")]
    public async Task<IActionResult> Bloquear(string id, string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(id))
            return NotFound();

        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
            return NotFound();

        var viewModel = new BloquearUsuarioViewModel
        {
            UserId = user.Id,
            UserName = user.UserName ?? string.Empty,
            ReturnUrl = Url.GetSafeReturnUrl(returnUrl)
        };

        return PartialView("_BloquearUsuarioModal_tw", viewModel);
    }

    /// <summary>
    /// Bloquea un usuario con motivo y fecha opcional
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "usuarios", Accion = "update")]
    public async Task<IActionResult> Bloquear([FromForm] BloquearUsuarioViewModel model)
    {
        if (model.BloqueadoHasta.HasValue)
        {
            // El input datetime-local llega sin zona: es la hora comercial argentina que eligió la persona (así se aplica abajo),
            // no la del servidor (el contenedor corre en UTC y el bloqueo terminaba tres horas antes).
            var hasta = model.BloqueadoHasta.Value;
            var ahora = RelojComercial.Sistema.AhoraComercial;
            if (hasta <= ahora)
                ModelState.AddModelError(nameof(model.BloqueadoHasta), "La fecha de bloqueo debe ser posterior a la fecha actual.");
            else if (hasta > ahora.AddYears(10))
                ModelState.AddModelError(nameof(model.BloqueadoHasta), "La fecha de bloqueo no puede superar los 10 años. Para un bloqueo sin fecha dejá el campo vacío.");
        }

        if (!ModelState.IsValid)
            return this.JsonModelErrors();

        try
        {
            var user = await _userManager.FindByIdAsync(model.UserId);
            if (user == null)
                return Json(new { success = false, errors = new[] { "Usuario no encontrado." } });

            var guardiaUsuario = await _guardia.ValidarGestionUsuarioAsync(user.Id);
            if (!guardiaUsuario.Permitido)
                return await DenegarJsonAsync("Bloquear usuario", $"Usuario \"{user.UserName}\"", guardiaUsuario.Motivo!);

            if (!user.Activo)
                return Json(new { success = false, errors = new[] { "No se puede bloquear un usuario inactivo." } });

            var lockoutEnd = model.BloqueadoHasta.HasValue
                ? new DateTimeOffset(FechaComercial.AUtc(model.BloqueadoHasta.Value))
                : DateTimeOffset.MaxValue;

            var bloqueado = false;
            var invariante = await _guardia.EjecutarConservandoSuperAdminAsync(async () =>
            {
                var habilitar = await _userManager.SetLockoutEnabledAsync(user, true);
                var fijar = await _userManager.SetLockoutEndDateAsync(user, lockoutEnd);
                bloqueado = habilitar.Succeeded && fijar.Succeeded;
                // DEF-011: la guardia confirma el evento junto con el bloqueo (si se revierte, tampoco queda el evento).
                if (bloqueado)
                    AgregarEventoBloqueo(user, model.MotivoBloqueo, lockoutEnd);
                return bloqueado;
            }, [user.Id]);
            if (!invariante.Permitido)
                return await DenegarJsonAsync("Bloquear usuario", $"Usuario \"{user.UserName}\"", invariante.Motivo!);
            if (!bloqueado)
                return Json(new { success = false, errors = new[] { "No se pudo bloquear al usuario. Reintentá." } });

            var bloqueoLabel = model.BloqueadoHasta.HasValue
                ? $"hasta {model.BloqueadoHasta.Value:dd/MM/yyyy HH:mm}"
                : "por tiempo indefinido";

            _logger.LogInformation(
                "Usuario {UserId} bloqueado por {Admin}. Motivo: {Motivo}. Bloqueado hasta: {BloqueadoHasta}",
                model.UserId,
                _currentUser.GetUsername(),
                model.MotivoBloqueo,
                model.BloqueadoHasta?.ToString("O") ?? "indefinido");

            TempData["Success"] = $"Usuario {user.UserName} bloqueado correctamente {bloqueoLabel}.";
            return Json(new { success = true });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al bloquear usuario {UserId}", model.UserId);
            return Json(new { success = false, errors = new[] { "Error al bloquear el usuario." } });
        }
    }

    /// <summary>
    /// Devuelve el partial del modal para desbloquear usuario (AJAX). DEF-011: el desbloqueo pide un motivo, como el bloqueo.
    /// </summary>
    [HttpGet]
    [PermisoRequerido(Modulo = "usuarios", Accion = "update")]
    public async Task<IActionResult> Desbloquear(string id, string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(id))
            return NotFound();

        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
            return NotFound();

        return PartialView("_DesbloquearUsuarioModal_tw", new DesbloquearUsuarioViewModel
        {
            Id = user.Id,
            UserName = user.UserName ?? string.Empty,
            BloqueoActual = BloqueoUsuario.Descripcion(TipoDeBloqueo(user.LockoutEnd), user.LockoutEnd),
            ReturnUrl = Url.GetSafeReturnUrl(returnUrl)
        });
    }

    /// <summary>
    /// Desbloquea un usuario (remueve lockout). DEF-011: exige motivo (hasta 250 caracteres) y audita quién, a quién, por qué y qué
    /// bloqueo levantó (por intentos o administrativo).
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "usuarios", Accion = "update")]
    [ActionName(nameof(Desbloquear))]
    public async Task<IActionResult> DesbloquearConfirmado(string id, string? motivo)
    {
        // Parámetros sueltos (no un ViewModel) para conservar el contrato del POST (id) que recorre AutorizacionMutantesSinEfectosHttpTests.
        var motivoLimpio = motivo?.Trim() ?? string.Empty;
        if (motivoLimpio.Length == 0)
            return Json(new { success = false, errors = new[] { DesbloquearUsuarioViewModel.MensajeMotivoRequerido } });
        if (motivoLimpio.Length > DesbloquearUsuarioViewModel.LargoMaximoMotivo)
            return Json(new { success = false, errors = new[] { DesbloquearUsuarioViewModel.MensajeMotivoLargo } });

        try
        {
            var user = string.IsNullOrWhiteSpace(id) ? null : await _userManager.FindByIdAsync(id);
            if (user == null)
                return Json(new { success = false, errors = new[] { "Usuario no encontrado." } });

            var guardiaUsuario = await _guardia.ValidarGestionUsuarioAsync(user.Id);
            if (!guardiaUsuario.Permitido)
                return await DenegarJsonAsync("Desbloquear usuario", $"Usuario \"{user.UserName}\"", guardiaUsuario.Motivo!);

            var finPrevio = user.LockoutEnd;
            var desbloqueado = false;
            var invariante = await _guardia.EjecutarConservandoSuperAdminAsync(async () =>
            {
                desbloqueado = (await _userManager.SetLockoutEndDateAsync(user, null)).Succeeded;
                if (desbloqueado)
                    _seguridadAuditoria.AgregarEvento("Seguridad", "Desbloquear", $"Usuario \"{user.UserName}\"", Recortar(
                        $"UsuarioId={user.Id}; Usuario={user.UserName}; Motivo={motivoLimpio}; " +
                        $"BloqueoLevantado={DescribirBloqueo(finPrevio)}; Actor={_currentUser.GetUsername()}", 1000));
                return desbloqueado;
            }, [user.Id]);
            if (!invariante.Permitido)
                return await DenegarJsonAsync("Desbloquear usuario", $"Usuario \"{user.UserName}\"", invariante.Motivo!);
            if (!desbloqueado)
                return Json(new { success = false, errors = new[] { "No se pudo desbloquear al usuario. Reintentá." } });

            _logger.LogInformation("Usuario {UserId} desbloqueado por {Admin}", user.Id, _currentUser.GetUsername());
            TempData["Success"] = $"Usuario {user.UserName} desbloqueado correctamente.";
            return Json(new { success = true });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al desbloquear usuario {UserId}", id);
            return Json(new { success = false, errors = new[] { "Error al desbloquear el usuario." } });
        }
    }

    private const string MotivoBloqueoMasivo = "Bloqueo masivo desde Seguridad.";

    /// <summary>DEF-011: evento de un bloqueo administrativo (individual o masivo); se confirma con el cambio, dentro de la guardia.</summary>
    private void AgregarEventoBloqueo(ApplicationUser user, string? motivo, DateTimeOffset fin) =>
        _seguridadAuditoria.AgregarEvento("Seguridad", "Bloquear", $"Usuario \"{user.UserName}\"", Recortar(
            $"Tipo={TipoBloqueoUsuario.Administrativo}; UsuarioId={user.Id}; Usuario={user.UserName}; Motivo={motivo?.Trim()}; " +
            $"Vigencia={BloqueoUsuario.Vigencia(fin)}; Actor={_currentUser.GetUsername()}", 1000));

    private TipoBloqueoUsuario TipoDeBloqueo(DateTimeOffset? fin) =>
        BloqueoUsuario.Clasificar(fin, DateTimeOffset.UtcNow, _userManager.Options.Lockout.DefaultLockoutTimeSpan);

    /// <summary>Para la auditoría: «Administrativo (indefinida)», «PorIntentos (hasta …)» o «Ninguno».</summary>
    private string DescribirBloqueo(DateTimeOffset? fin) => TipoDeBloqueo(fin) is var tipo && tipo == TipoBloqueoUsuario.Ninguno
        ? tipo.ToString()
        : $"{tipo} ({BloqueoUsuario.Vigencia(fin)})";

    private static string Recortar(string texto, int maximo) => texto.Length <= maximo ? texto : texto[..maximo];

    #endregion

    #region Acciones masivas

    /// <summary>
    /// Acción masiva sobre múltiples usuarios
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [PermisoRequerido(Modulo = "usuarios", Accion = "update")]
    public async Task<IActionResult> BulkAction(string ids, string accion, string? rol, int? sucursalId, string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(ids))
        {
            TempData["Error"] = "No se seleccionaron usuarios.";
            return RedirectToReturnUrlOrIndex(returnUrl);
        }

        if (string.IsNullOrWhiteSpace(accion))
        {
            TempData["Error"] = "No se indicó ninguna acción masiva.";
            return RedirectToReturnUrlOrIndex(returnUrl);
        }

        var permisoRequerido = accion switch
        {
            "activar" or "desactivar" => (modulo: "usuarios", accion: "delete"),
            "bloquear" or "cambiarSucursal" => (modulo: "usuarios", accion: "update"),
            "asignarRol" => (modulo: "usuarios", accion: "assignroles"),
            _ => default
        };

        if (string.IsNullOrWhiteSpace(permisoRequerido.modulo) || !_currentUser.HasPermission(permisoRequerido.modulo, permisoRequerido.accion))
        {
            TempData["Error"] = "No tenés permisos para ejecutar esta acción masiva.";
            return RedirectToReturnUrlOrIndex(returnUrl);
        }

        if (accion == "asignarRol")
        {
            rol = rol?.Trim();
            if (string.IsNullOrWhiteSpace(rol))
            {
                TempData["Error"] = "Debés seleccionar un rol para la asignación masiva.";
                return RedirectToReturnUrlOrIndex(returnUrl);
            }

            if (!await _rolService.RoleExistsAsync(rol))
            {
                TempData["Error"] = $"El rol '{rol}' no existe.";
                return RedirectToReturnUrlOrIndex(returnUrl);
            }

            var guardia = await _guardia.ValidarCambioRolesAsync([rol], []);
            if (!guardia.Permitido)
            {
                await _guardia.RegistrarDenegacionAsync("Asignación masiva de rol", $"Rol \"{rol}\"", guardia.Motivo!);
                TempData["Error"] = guardia.Motivo;
                return RedirectToReturnUrlOrIndex(returnUrl);
            }
        }

        Sucursal? sucursalDestino = null;
        if (accion == "cambiarSucursal")
        {
            if (!sucursalId.HasValue)
            {
                TempData["Error"] = "Debés indicar una sucursal para el cambio masivo.";
                return RedirectToReturnUrlOrIndex(returnUrl);
            }

            sucursalDestino = await _usuarioService.GetSucursalByIdAsync(sucursalId);
            if (sucursalDestino == null)
            {
                TempData["Error"] = "La sucursal seleccionada no existe o está inactiva.";
                return RedirectToReturnUrlOrIndex(returnUrl);
            }
        }

        var userIds = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var errores = new List<string>();
        var aplicados = new List<string>();
        var sinCambios = new List<string>();
        var seleccionados = new List<string>();
        // Lo que se audita en cualquier resultado: la acción y con qué rol o sucursal.
        var operacion = accion switch
        {
            "asignarRol" => $"Acción masiva 'asignarRol' con el rol '{rol}'",
            "cambiarSucursal" => $"Acción masiva 'cambiarSucursal' a la sucursal '{sucursalDestino!.Nombre}'",
            _ => $"Acción masiva '{accion}'"
        };

        static string Nombre(ApplicationUser user) => user.UserName ?? user.Id;

        async Task AuditarDenegacionAsync(string motivo)
        {
            var prefijo = $"{operacion}: "; // lo vuelve a poner la guardia
            foreach (var parte in DetallesAccionMasiva(prefijo + motivo, ("Seleccionados", seleccionados)))
                await _guardia.RegistrarDenegacionAsync(operacion, $"{seleccionados.Count} usuario(s)", parte[prefijo.Length..]);
        }

        async Task AuditarReversionAsync(string resultado)
        {
            var partes = DetallesAccionMasiva($"{operacion} {resultado}", ("Seleccionados", seleccionados));
            foreach (var parte in partes.SkipLast(1))
                _seguridadAuditoria.AgregarEvento("Seguridad", "Revertido", $"{userIds.Length} usuario(s)", parte);
            await _seguridadAuditoria.RegistrarEventoAsync("Seguridad", "Revertido", $"{userIds.Length} usuario(s)", partes[^1]);
        }

        try
        {
            var usuarios = await _usuarioService.GetUsuariosByIdsAsync(userIds);

            // Todo o nada: un id inexistente invalida la operación completa (no se aplica a "los que sí están").
            if (userIds.Length == 0 || usuarios.Count != userIds.Length)
            {
                TempData["Error"] = "Algunos de los usuarios seleccionados no existen. No se aplicó ningún cambio.";
                return RedirectToReturnUrlOrIndex(returnUrl);
            }

            seleccionados.AddRange(usuarios.Select(Nombre));

            // Todo o nada: si el actor no puede administrar a alguno de los seleccionados (p. ej. un
            // SuperAdmin), no se aplica la acción a ninguno.
            var guardiaUsuarios = await _guardia.ValidarGestionUsuariosAsync(usuarios.Select(u => u.Id));
            if (!guardiaUsuarios.Permitido)
            {
                await AuditarDenegacionAsync(guardiaUsuarios.Motivo!);
                TempData["Error"] = guardiaUsuarios.Motivo;
                return RedirectToReturnUrlOrIndex(returnUrl);
            }

            // Devuelve true si el resultado falló. Ante el primer fallo individual la operación retorna
            // false: la guardia revierte la transacción completa y descarta el tracker, de modo que no
            // queda ningún usuario/rol/bloqueo/sucursal confirmado.
            bool Falla(ApplicationUser user, IdentityResult result)
            {
                if (result.Succeeded)
                    return false;

                errores.Add($"{user.UserName}: {string.Join(", ", result.Errors.Select(e => e.Description))}");
                return true;
            }

            var invariante = await _guardia.EjecutarConservandoSuperAdminAsync(async () =>
            {
                foreach (var user in usuarios)
                {
                    switch (accion)
                    {
                        case "activar":
                            if (user.Activo)
                            {
                                sinCambios.Add(Nombre(user));
                                continue;
                            }

                            user.Activo = true;
                            user.FechaDesactivacion = null;
                            user.DesactivadoPor = null;
                            user.MotivoDesactivacion = null;

                            if (Falla(user, await _userManager.UpdateAsync(user)))
                                return false;
                            aplicados.Add(Nombre(user));
                            break;

                        case "desactivar":
                            if (!user.Activo)
                            {
                                sinCambios.Add(Nombre(user));
                                continue;
                            }

                            user.Activo = false;
                            user.SecurityStamp = Guid.NewGuid().ToString(); // invalida cookies emitidas
                            user.FechaDesactivacion = DateTime.UtcNow;
                            user.DesactivadoPor = _currentUser.GetUsername();
                            user.MotivoDesactivacion = "Desactivación masiva desde Seguridad.";

                            if (Falla(user, await _userManager.UpdateAsync(user)))
                                return false;
                            aplicados.Add(Nombre(user));
                            break;

                        case "bloquear":
                            // DEF-011: solo un bloqueo administrativo vigente deja la cuenta «sin cambios». El de intentos fallidos
                            // vence solo en minutos: se reemplaza por el administrativo, como en el bloqueo individual.
                            if (user.LockoutEnabled && TipoDeBloqueo(user.LockoutEnd) == TipoBloqueoUsuario.Administrativo)
                            {
                                sinCambios.Add(Nombre(user));
                                continue;
                            }

                            if (Falla(user, await _userManager.SetLockoutEnabledAsync(user, true)) ||
                                Falla(user, await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue)))
                                return false;
                            // DEF-011: además del resumen de la acción masiva, cada cuenta bloqueada tiene su evento.
                            AgregarEventoBloqueo(user, MotivoBloqueoMasivo, DateTimeOffset.MaxValue);
                            aplicados.Add(Nombre(user));
                            break;

                        case "asignarRol":
                            if (rol != null && !await _userManager.IsInRoleAsync(user, rol))
                            {
                                if (Falla(user, await _userManager.AddToRoleAsync(user, rol)))
                                    return false;
                                aplicados.Add(Nombre(user));
                            }
                            else
                            {
                                sinCambios.Add(Nombre(user));
                            }
                            break;

                        case "cambiarSucursal":
                            if (sucursalDestino != null && user.SucursalId == sucursalDestino.Id)
                            {
                                sinCambios.Add(Nombre(user));
                                continue;
                            }

                            user.SucursalId = sucursalDestino?.Id;
                            user.Sucursal = sucursalDestino?.Nombre;
                            if (Falla(user, await _userManager.UpdateAsync(user)))
                                return false;
                            aplicados.Add(Nombre(user));
                            break;

                        default:
                            // Inalcanzable: una acción desconocida se rechaza antes por no tener permiso asociado.
                            break;
                    }
                }

                // La guardia lo guarda en la misma transacción que el cambio: si el evento falla, tampoco queda el cambio.
                if (aplicados.Count > 0)
                {
                    foreach (var detalle in DetallesAccionMasiva(
                        $"{operacion} aplicada a {aplicados.Count} de {userIds.Length} usuario(s) seleccionados.",
                        ("Aplicado a", aplicados), ("Sin cambios (ya estaban así)", sinCambios)))
                    {
                        _seguridadAuditoria.AgregarEvento("Seguridad", "Acción masiva", $"{aplicados.Count} usuario(s)", detalle);
                    }
                }

                return true;
            }, usuarios.Select(u => u.Id));

            if (!invariante.Permitido)
            {
                await AuditarDenegacionAsync(invariante.Motivo!);
                TempData["Error"] = invariante.Motivo;
                return RedirectToReturnUrlOrIndex(returnUrl);
            }

            if (errores.Count > 0)
            {
                // La guardia ya revirtió todo: lo que se informa y se audita es lo realmente persistido (nada).
                var detalle = errores.Count <= 3
                    ? string.Join(" | ", errores)
                    : $"{errores.Count} error(es), primero: {errores[0]}";
                _logger.LogWarning("Acción masiva '{Accion}' revertida por {Admin}: {Detalle}",
                    accion, _currentUser.GetUsername(), detalle);
                await AuditarReversionAsync($"revertida sin cambios: {detalle}");
                TempData["Error"] = $"No se aplicó ningún cambio. {detalle}";
                return RedirectToReturnUrlOrIndex(returnUrl);
            }

            var accionLabel = accion switch
            {
                "activar" => "activados",
                "desactivar" => "desactivados",
                "bloquear" => "bloqueados",
                "asignarRol" => $"actualizados con el rol '{rol}'",
                "cambiarSucursal" => $"movidos a la sucursal '{sucursalDestino?.Nombre}'",
                _ => accion
            };

            _logger.LogInformation("Acción masiva '{Accion}' ejecutada sobre {Count} usuarios por {Admin}",
                accion, aplicados.Count, _currentUser.GetUsername());

            if (aplicados.Count > 0)
            {
                TempData["Success"] = $"{aplicados.Count} usuario(s) {accionLabel} correctamente.";
            }
            else
            {
                TempData["Error"] = "La acción masiva no produjo cambios sobre los usuarios seleccionados.";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error en acción masiva '{Accion}'", accion);
            // La guardia ya revirtió y descartó el tracker: queda constancia de que no se persistió nada.
            try
            {
                await AuditarReversionAsync("abortada por un error inesperado; no se aplicó ningún cambio.");
            }
            catch (Exception auditEx)
            {
                _logger.LogError(auditEx, "No se pudo auditar la reversión de la acción masiva '{Accion}'", accion);
            }

            TempData["Error"] = "Error al ejecutar la acción masiva. No se aplicó ningún cambio.";
        }

        return RedirectToReturnUrlOrIndex(returnUrl);
    }

    #endregion

    #region Métodos auxiliares

    /// <summary>Fecha (hora comercial), autor y motivo de la baja vigente, para dejarlos en la auditoría antes de que se borren.</summary>
    private static string DescribirBaja(ApplicationUser user)
    {
        var fecha = user.FechaDesactivacion.HasValue
            ? user.FechaDesactivacion.Value.AHoraComercial().ToString("dd/MM/yyyy HH:mm")
            : "sin fecha";
        var autor = string.IsNullOrWhiteSpace(user.DesactivadoPor) ? "sin autor" : user.DesactivadoPor;
        var motivo = string.IsNullOrWhiteSpace(user.MotivoDesactivacion) ? "no especificado" : user.MotivoDesactivacion;
        // La columna no tiene tope y el detalle del evento admite 1000 caracteres: un motivo viejo más largo haría fallar (en silencio) el registro.
        if (motivo.Length > 500)
            motivo = motivo[..500] + "…";
        return $"{fecha}, por {autor}. Motivo: {motivo}";
    }

    /// <summary>
    /// Detalle de auditoría de una acción masiva con el nombre de cada usuario. El detalle de un evento admite 1000 caracteres y
    /// uno más largo no se guarda: si los nombres no entran, siguen en otro evento numerado de la misma acción.
    /// </summary>
    internal static List<string> DetallesAccionMasiva(string encabezado, params (string Titulo, List<string> Usuarios)[] grupos)
    {
        const int maximo = 970; // 1000 menos la numeración de las partes
        if (encabezado.Length > 600)
            encabezado = encabezado[..600] + "…";

        var partes = new List<string>();
        var actual = encabezado;
        foreach (var (titulo, usuarios) in grupos.Where(g => g.Usuarios.Count > 0))
        {
            var separador = $" {titulo}: ";
            foreach (var usuario in usuarios)
            {
                if (actual.Length + separador.Length + usuario.Length + 1 > maximo)
                {
                    partes.Add(actual.EndsWith('.') ? actual : actual + ".");
                    actual = encabezado;
                    separador = $" {titulo}: ";
                }

                actual += separador + usuario;
                separador = ", ";
            }

            actual += ".";
        }

        partes.Add(actual);
        return partes.Count == 1
            ? partes
            : partes.Select((parte, i) => $"{parte} (parte {i + 1} de {partes.Count})").ToList();
    }

    private async Task<IActionResult> DenegarRedirectAsync(string operacion, ApplicationUser user, string motivo, string? returnUrl)
    {
        await _guardia.RegistrarDenegacionAsync(operacion, $"Usuario \"{user.UserName}\"", motivo);
        TempData["Error"] = motivo;
        return RedirectToReturnUrlOrIndex(returnUrl);
    }

    private async Task<IActionResult> DenegarJsonAsync(string operacion, string entidad, string motivo)
    {
        await _guardia.RegistrarDenegacionAsync(operacion, entidad, motivo);
        return StatusCode(StatusCodes.Status403Forbidden, new { success = false, errors = new[] { motivo } });
    }

    private async Task CargarRolesEnViewBag()
    {
        var roles = await _rolService.GetAllRolesAsync();
        ViewBag.Roles = roles.Select(r => r.Name).ToList();
    }

    private async Task CargarSucursalesEnViewBag()
    {
        var sucursales = await _usuarioService.GetSucursalOptionsAsync();
        ViewBag.Sucursales = sucursales;
    }

    #endregion
}
