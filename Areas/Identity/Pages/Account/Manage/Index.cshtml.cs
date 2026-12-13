using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Areas.Identity.Pages.Account.Manage
{
    // Reemplaza a la página "Perfil" de Identity.UI (misma ruta, la de la app gana) con el mismo comportamiento:
    // usuario en solo lectura y teléfono editable. La del paquete respondía 500: _ViewStart de la app (Layout = null)
    // deja a Manage/_Layout sin layout padre y su sección "Scripts" nunca se renderiza.
    // La autorización de la carpeta Account/Manage la sigue aplicando Identity.UI (y el FallbackPolicy).
    public class IndexModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;

        public IndexModel(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
        }

        public string? Username { get; set; }

        [TempData]
        public string? StatusMessage { get; set; }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public class InputModel
        {
            [Phone(ErrorMessage = "Ingresá un número de teléfono válido.")]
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

            if (Input.PhoneNumber != await _userManager.GetPhoneNumberAsync(user))
            {
                var resultado = await _userManager.SetPhoneNumberAsync(user, Input.PhoneNumber);
                if (!resultado.Succeeded)
                {
                    StatusMessage = "Error: no se pudo actualizar el teléfono.";
                    return RedirectToPage();
                }
            }

            await _signInManager.RefreshSignInAsync(user);
            StatusMessage = "Tu perfil se actualizó.";
            return RedirectToPage();
        }
    }
}
