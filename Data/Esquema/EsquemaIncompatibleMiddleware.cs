namespace TheBuryProject.Data.Esquema
{
    /// <summary>
    /// Con esquema incompatible responde 503 genérico a todo salvo <c>/health/*</c>. No expone migraciones, servidor ni errores.
    /// </summary>
    public sealed class EsquemaIncompatibleMiddleware(RequestDelegate next, EstadoEsquema estado)
    {
        public const string Mensaje = "Servicio no disponible. Intente nuevamente más tarde.";

        public Task InvokeAsync(HttpContext context)
        {
            if (estado.EsCompatible || context.Request.Path.StartsWithSegments("/health"))
                return next(context);

            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            context.Response.Headers.RetryAfter = "30";
            context.Response.Headers.CacheControl = "no-store";
            context.Response.ContentType = "text/plain; charset=utf-8";
            return context.Response.WriteAsync(Mensaje);
        }
    }
}
