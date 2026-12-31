// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file under the MIT license.
#nullable disable

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Areas.Identity.Pages.Account
{
    // Explícito porque Program.cs define un FallbackPolicy que exige autenticación
    // por defecto en cualquier endpoint sin [Authorize]/[AllowAnonymous] propio: sin este
    // atributo, un usuario sin sesión no podría ni siquiera ver el formulario de login.
    [AllowAnonymous]
    public class LoginModel : PageModel
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ITerminosCondicionesService _terminosCondicionesService;
        private readonly ILogger<LoginModel> _logger;
        private readonly ISeguridadAuditoriaService _auditoria;

        /// <summary>SEG-BAJA: un evento de login fallido/bloqueo por usuario+IP cada esta ventana (acota el volumen de la tabla).</summary>
        internal static readonly TimeSpan VentanaAuditoriaAcceso = TimeSpan.FromMinutes(5);
        internal const string AccionAuditoria2FANoDisponible = "Login2FANoDisponible";
        internal const string Mensaje2FANoDisponible = "No se pudo ingresar con esta cuenta. Contactá al administrador.";
        /// <summary>DEF-011: «Bloqueo» es el automático por intentos; un intento sobre una cuenta bloqueada por un administrador va aparte.</summary>
        internal const string AccionAuditoriaBloqueoPorIntentos = "Bloqueo";
        internal const string AccionAuditoriaIngresoConBloqueoAdministrativo = "IngresoConBloqueoAdministrativo";

        public LoginModel(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            ITerminosCondicionesService terminosCondicionesService,
            ILogger<LoginModel> logger,
            ISeguridadAuditoriaService auditoria = null)
        {
            _auditoria = auditoria;
            _signInManager = signInManager;
            _userManager = userManager;
            _terminosCondicionesService = terminosCondicionesService;
            _logger = logger;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public IList<AuthenticationScheme> ExternalLogins { get; set; } = new List<AuthenticationScheme>();

        public string ReturnUrl { get; set; }

        /// <summary>
        /// Cuando es true, esta misma página muestra el paso de aceptación de Términos y
        /// Condiciones en lugar del formulario de usuario/contraseña (las credenciales ya
        /// se validaron; no se navega a otra URL).
        /// </summary>
        public bool MostrarTerminos { get; set; }

        [TempData]
        public string ErrorMessage { get; set; }

        public class InputModel
        {
            [Display(Name = "Usuario")]
            [StringLength(256)]
            public string UserName { get; set; }

            [DataType(DataType.Password)]
            [StringLength(256)]
            public string Password { get; set; }

            [Display(Name = "Recordarme")]
            public bool RememberMe { get; set; }

            [Display(Name = "Nombre completo")]
            public string NombreCompleto { get; set; }

            public bool AceptaTerminos { get; set; }
        }

        public async Task<IActionResult> OnGetAsync(string returnUrl = null)
        {
            if (!string.IsNullOrEmpty(ErrorMessage))
            {
                ModelState.AddModelError(string.Empty, ErrorMessage);
            }

            returnUrl = ObtenerReturnUrlSeguraOFallback(returnUrl);
            ReturnUrl = returnUrl;

            if (User.Identity?.IsAuthenticated == true)
            {
                var authUser = await _userManager.GetUserAsync(User);
                if (authUser == null)
                {
                    return Page();
                }

                if (!await _terminosCondicionesService.UsuarioAceptoVersionActualAsync(authUser.Id))
                {
                    MostrarTerminos = true;
                    Input.NombreCompleto = authUser.NombreCompleto;
                    return Page();
                }

                return LocalRedirect(returnUrl);
            }

            // Clear the existing external cookie to ensure a clean login process.
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            return Page();
        }

        public async Task<IActionResult> OnPostAsync(string returnUrl = null)
        {
            returnUrl = ObtenerReturnUrlSeguraOFallback(returnUrl);
            ReturnUrl = returnUrl;

            // Fase 2: las credenciales ya se validaron en el POST anterior (cookie activa);
            // esta vez se está confirmando la aceptación de los Términos y Condiciones,
            // en la misma pantalla de login.
            if (User.Identity?.IsAuthenticated == true)
            {
                MostrarTerminos = true;

                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    return Challenge();
                }

                if (await _terminosCondicionesService.UsuarioAceptoVersionActualAsync(user.Id))
                {
                    return LocalRedirect(returnUrl);
                }

                if (string.IsNullOrWhiteSpace(Input.NombreCompleto) || Input.NombreCompleto.Trim().Length < 3)
                {
                    ModelState.AddModelError("Input.NombreCompleto", "Debés escribir tu nombre completo (mínimo 3 caracteres) para confirmar la aceptación.");
                }

                if (!Input.AceptaTerminos)
                {
                    ModelState.AddModelError("Input.AceptaTerminos", "Tenés que aceptar los Términos y Condiciones para continuar.");
                }

                if (!ModelState.IsValid)
                {
                    return Page();
                }

                await _terminosCondicionesService.RegistrarAceptacionAsync(user.Id, user.UserName, Input.NombreCompleto);
                _logger.LogInformation("Términos y condiciones aceptados por {UserName}", user.UserName);
                // Las páginas de Identity no pasan por el registro automático de acciones (es de controladores).
                if (_auditoria != null)
                    await _auditoria.RegistrarEventoDeAsync(user.Id, user.UserName ?? user.Id, "Seguridad", "AceptarTerminos",
                        $"Usuario:{user.Id}", "Aceptó los términos y condiciones.");

                return LocalRedirect(returnUrl);
            }

            // Fase 1: usuario y contraseña.
            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            if (string.IsNullOrWhiteSpace(Input.UserName))
            {
                ModelState.AddModelError("Input.UserName", "El usuario es obligatorio.");
            }

            if (string.IsNullOrWhiteSpace(Input.Password))
            {
                ModelState.AddModelError("Input.Password", "La contraseña es obligatoria.");
            }

            if (ModelState.IsValid)
            {
                var userName = Input.UserName?.Trim();
                var result = await _signInManager.PasswordSignInAsync(
                    userName,
                    Input.Password,
                    Input.RememberMe,
                    lockoutOnFailure: true);

                if (result.Succeeded)
                {
                    var user = await _userManager.FindByNameAsync(userName);
                    _logger.LogInformation("Usuario autenticado: {UserId}", user?.Id);
                    if (user != null)
                    {
                        try
                        {
                            user.UltimoAcceso = DateTime.UtcNow;
                            await _userManager.UpdateAsync(user);
                        }
                        catch (Exception ex)
                        {
                            // El registro de último acceso nunca debe impedir el ingreso.
                            _logger.LogWarning(ex, "No se pudo registrar el último acceso de {UserId}", user.Id);
                        }

                        // La entrada queda en la auditoría a nombre de quien entró (la salida ya quedaba). Nunca impide el ingreso:
                        // el servicio no lanza.
                        if (_auditoria != null)
                            await _auditoria.RegistrarEventoDeAsync(user.Id, user.UserName ?? user.Id, "Seguridad", "Login",
                                $"Usuario:{user.Id}", "Entró con su usuario y contraseña.");
                    }

                    if (user != null && !await _terminosCondicionesService.UsuarioAceptoVersionActualAsync(user.Id))
                    {
                        MostrarTerminos = true;
                        Input.NombreCompleto = user.NombreCompleto;
                        Input.Password = null;
                        return Page();
                    }

                    return LocalRedirect(returnUrl);
                }

                // LOG-D-002 / LOG-D-004: los intentos fallidos y bloqueos quedan en el log (Warning) con el id interno, nunca con el
                // nombre tipeado (puede ser una contraseña pegada por error).
                var usuarioIntento = await _userManager.FindByNameAsync(userName);
                var idUsuario = usuarioIntento?.Id ?? "desconocido";

                if (result.RequiresTwoFactor)
                {
                    // SEG-005 / N-08: la contraseña es correcta, pero la cuenta tiene 2FA activo y el ERP no ofrece el segundo paso
                    // (no hay página LoginWith2fa). Antes caía en «Usuario o contraseña incorrectos». El 2FA no se habilita: se descarta
                    // el estado parcial que dejó PasswordSignInAsync, se audita y se deriva al administrador. Solo llega acá quien
                    // escribió la contraseña correcta, así que el mensaje no revela nada a quien no la conoce.
                    await HttpContext.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
                    _logger.LogWarning("Ingreso rechazado: la cuenta {UserId} tiene 2FA activo y el 2FA no está disponible", idUsuario);
                    await RegistrarAccesoAsync(AccionAuditoria2FANoDisponible, idUsuario, "La cuenta tiene 2FA activo y el 2FA no está disponible");
                    ModelState.AddModelError(string.Empty, Mensaje2FANoDisponible);
                    return Page();
                }

                if (result.IsLockedOut)
                {
                    // DEF-011: antes todo bloqueo se registraba «por intentos fallidos», también el de un administrador.
                    var finBloqueo = usuarioIntento == null ? null : await _userManager.GetLockoutEndDateAsync(usuarioIntento);
                    var tipo = BloqueoUsuario.Clasificar(finBloqueo, DateTimeOffset.UtcNow, _userManager.Options.Lockout.DefaultLockoutTimeSpan);
                    _logger.LogWarning("Cuenta bloqueada ({Tipo}): {UserId}", tipo, idUsuario);
                    if (tipo == TipoBloqueoUsuario.Administrativo)
                        await RegistrarAccesoAsync(AccionAuditoriaIngresoConBloqueoAdministrativo, idUsuario,
                            $"Intento de ingreso con la cuenta bloqueada por un administrador. Vigencia: {BloqueoUsuario.Vigencia(finBloqueo)}.");
                    else
                        await RegistrarAccesoAsync(AccionAuditoriaBloqueoPorIntentos, idUsuario,
                            $"Cuenta bloqueada por intentos fallidos. Vigencia: {BloqueoUsuario.Vigencia(finBloqueo)}.");

                    // R-D4 (decisión del propietario, 2026-12-15): el aviso de bloqueo confirmaría que la cuenta existe. Solo lo ve
                    // quien escribió la contraseña correcta; con una incorrecta, el mismo mensaje que un usuario inexistente. El
                    // bloqueo no cambia: CheckPasswordAsync no cuenta intentos ni habilita el ingreso.
                    if (usuarioIntento != null && await _userManager.CheckPasswordAsync(usuarioIntento, Input.Password))
                        return RedirectToPage("./Lockout");

                    ModelState.AddModelError(string.Empty, "Usuario o contraseña incorrectos.");
                    return Page();
                }

                _logger.LogWarning("Intento de acceso fallido para {UserId}", idUsuario);
                await RegistrarAccesoAsync("LoginFallido", idUsuario, "Credenciales inválidas");
                ModelState.AddModelError(string.Empty, "Usuario o contraseña incorrectos.");
            }

            return Page();
        }

        /// <summary>
        /// SEG-BAJA: auditoría de acceso. La entidad es el id interno del usuario ("desconocido" si el nombre no existe):
        /// nunca el nombre tipeado (LOG-D-002: puede ser una contraseña pegada por error). La IP la agrega el servicio.
        /// </summary>
        private async Task RegistrarAccesoAsync(string accion, string idUsuario, string detalle)
        {
            if (_auditoria == null)
                return;
            await _auditoria.RegistrarEventoAgrupadoAsync("Seguridad", accion, $"Usuario:{idUsuario}", detalle, VentanaAuditoriaAcceso);
        }

        /// <summary>
        /// Vía alternativa ("desafiar a los dioses"): activa el flag de bypass para el
        /// usuario autenticado en sesión. El id nunca se toma del request, solo de User.
        /// </summary>
        public async Task<IActionResult> OnPostDesafiarAsync(string returnUrl = null)
        {
            returnUrl = ObtenerReturnUrlSeguraOFallback(returnUrl);
            ReturnUrl = returnUrl;
            MostrarTerminos = true;

            if (User.Identity?.IsAuthenticated != true)
            {
                return Challenge();
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return Challenge();
            }

            Input.NombreCompleto = user.NombreCompleto;

            var activado = await _terminosCondicionesService.ActivarDesafioALosDiosesAsync(user.Id, user.UserName);
            if (!activado)
            {
                ModelState.AddModelError(string.Empty, "No se pudo procesar la solicitud. Intentá nuevamente.");
                return Page();
            }

            _logger.LogInformation("Usuario {UserName} desafió a los dioses", user.UserName);
            if (_auditoria != null)
                await _auditoria.RegistrarEventoDeAsync(user.Id, user.UserName ?? user.Id, "Seguridad", "DesafiarTerminos",
                    $"Usuario:{user.Id}", "Siguió sin aceptar los términos y condiciones.");
            return LocalRedirect(returnUrl);
        }

        /// <summary>
        /// Normaliza el returnUrl recibido por query/form antes de guardarlo o usarlo en
        /// LocalRedirect: null/vacío/no-local (externo, malformado, protocol-relative, etc.)
        /// caen al home. LocalRedirect lanza InvalidOperationException si recibe una URL que
        /// Url.IsLocalUrl rechaza, así que esa validación tiene que pasar SIEMPRE antes,
        /// nunca solo confiar en el valor recibido del request.
        /// </summary>
        private string ObtenerReturnUrlSeguraOFallback(string returnUrl)
        {
            var home = Url.Content("~/");
            return !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? returnUrl
                : home;
        }
    }
}
