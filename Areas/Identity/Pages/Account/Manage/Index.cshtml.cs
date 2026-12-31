using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Validation;

namespace TheBuryProject.Areas.Identity.Pages.Account.Manage
{
    // Reemplaza a la página "Perfil" de Identity.UI (misma ruta, la de la app gana) con el mismo comportamiento:
    // usuario en solo lectura y teléfono editable. La del paquete respondía 500: _ViewStart de la app (Layout = null)
    // deja a Manage/_Layout sin layout padre y su sección "Scripts" nunca se renderiza.
    // La autorización de la carpeta Account/Manage la sigue aplicando Identity.UI (y el FallbackPolicy).
    public class IndexModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ISeguridadAuditoriaService? _auditoria;

        public IndexModel(UserManager<ApplicationUser> userManager, ISeguridadAuditoriaService? auditoria = null)
        {
            _userManager = userManager;
            _auditoria = auditoria;
        }

        public string? Username { get; set; }

        [TempData]
        public string? StatusMessage { get; set; }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public class InputModel
        {
            // Misma regla que la edición de usuarios: es el mismo dato.
            [Phone(ErrorMessage = "Ingresá un número de teléfono válido.")]
            [TelefonoArgentino]
            [Display(Name = "Teléfono")]
            public string? PhoneNumber { get; set; }
        }

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound();
            }

            Username = await _userManager.GetUserNameAsync(user);
            Input = new InputModel { PhoneNumber = await _userManager.GetPhoneNumberAsync(user) };
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                Username = await _userManager.GetUserNameAsync(user);
                return Page();
            }

            // Sin SetPhoneNumberAsync: renueva el SecurityStamp y, como se valida en cada pedido, cerraba las demás sesiones del
            // usuario. El teléfono es un dato de contacto (no interviene en el ingreso). Se guarda en los dos campos, igual que
            // UsuarioService.UpdateUsuarioAsync: Seguridad lee Telefono.
            var telefono = string.IsNullOrWhiteSpace(Input.PhoneNumber) ? null : Input.PhoneNumber.Trim();
            if (telefono != user.PhoneNumber || telefono != user.Telefono)
            {
                if (telefono != user.PhoneNumber)
                    user.PhoneNumberConfirmed = false;
                user.PhoneNumber = telefono;
                user.Telefono = telefono;

                var resultado = await _userManager.UpdateAsync(user);
                if (!resultado.Succeeded)
                {
                    StatusMessage = "Error: no se pudo actualizar el teléfono.";
                    return RedirectToPage();
                }

                // Las páginas de Identity no pasan por el registro automático de acciones (es de controladores).
                if (_auditoria != null)
                    await _auditoria.RegistrarEventoAsync("Seguridad", "EditarPerfil", $"Usuario:{user.Id}", "Cambió su teléfono.");
            }

            StatusMessage = "Tu perfil se actualizó.";
            return RedirectToPage();
        }
    }
}
