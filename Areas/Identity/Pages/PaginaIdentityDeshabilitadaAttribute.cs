using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace TheBuryProject.Areas.Identity.Pages
{
    /// <summary>
    /// SEC-S-003: marca una página de Identity UI como no disponible. Responde 404 a CUALQUIER verbo
    /// (GET, POST, PUT, handlers arbitrarios) antes de ejecutar el handler, de modo que el comportamiento es uniforme
    /// y no depende de que exista un OnPost.
    /// Va siempre acompañado de [IgnoreAntiforgeryToken]: por sí solo no evita el antiforgery automático de Razor Pages,
    /// que es un filtro de autorización, corre antes que este y contestaría 400 a un POST sin token.
    /// Se aplica de dos formas: sobre una página propia que reemplaza a la de Identity UI (misma ruta, la de la app gana)
    /// y, por convención, sobre toda página del área que no esté en PaginasIdentityPermitidas.
    /// No se usa AddPageRoute porque agrega rutas sin quitar las originales.
    /// IAllowAnonymous es intencional y NO debe reutilizarse en paginas que deban exigir sesion: hace que el
    /// FallbackPolicy no redirija al login antes de llegar al 404, para que anonimos y autenticados vean lo mismo.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public sealed class PaginaIdentityDeshabilitadaAttribute : Attribute, IResourceFilter, IAllowAnonymous
    {
        public void OnResourceExecuting(ResourceExecutingContext context) =>
            context.Result = new NotFoundResult();

        public void OnResourceExecuted(ResourceExecutedContext context)
        {
        }
    }
}
