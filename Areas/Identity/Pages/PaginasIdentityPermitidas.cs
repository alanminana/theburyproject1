using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace TheBuryProject.Areas.Identity.Pages
{
    /// <summary>
    /// SEC-04: lista blanca de las páginas del área Identity que el ERP sirve. Toda otra página del área, propia o del
    /// paquete Identity.UI (incluidas las que traiga una actualización), responde 404.
    /// Las páginas por defecto de Account/Manage daban 500 al abrirlas, pero sus POST se ejecutaban: cambio de contraseña,
    /// 2FA, descarga y borrado de la propia cuenta. El ERP no ofrece esas funciones: la contraseña la cambia un
    /// administrador desde Usuarios y las cuentas se dan de baja lógica.
    /// </summary>
    public static class PaginasIdentityPermitidas
    {
        // Ruta completa de la página dentro del área, sin prefijos ni comodines: permitir una carpeta volvería a abrir
        // las páginas del paquete que viven en ella. "/Account/Manage" es la misma página que "/Account/Manage/Index".
        private static readonly HashSet<string> Permitidas = new(StringComparer.OrdinalIgnoreCase)
        {
            "/Account/Login",
            "/Account/Logout",
            "/Account/Lockout",
            "/Account/AccessDenied",
            "/Account/Manage/Index",
        };

        /// <summary>Convención del área Identity: deshabilita la página si no está en la lista.</summary>
        public static void DeshabilitarLasDemas(PageApplicationModel pagina)
        {
            if (Permitidas.Contains(pagina.ViewEnginePath))
                return;

            pagina.Filters.Add(new PaginaIdentityDeshabilitadaAttribute());
            // El antiforgery automático de Razor Pages es un filtro de autorización y corre antes: sin esto, un POST
            // sin token recibiría 400 en lugar del 404.
            pagina.Filters.Add(new IgnoreAntiforgeryTokenAttribute());
        }
    }
}
