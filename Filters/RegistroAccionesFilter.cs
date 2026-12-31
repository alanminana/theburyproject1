using System.Collections;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Filters
{
    /// <summary>
    /// Deja en la auditoría de Seguridad cada cambio que hace una persona (alta, modificación, baja, confirmación, cobro…): toda
    /// acción que no sea GET. Antes solo quedaba lo que cada módulo registraba a mano (usuarios, roles, documentos, cajas…) y el
    /// resto del trabajo no dejaba rastro. Reglas:
    /// <list type="bullet">
    /// <item>Solo con sesión iniciada y solo si la acción escribió algo en la base (<see cref="CambiosEnLaBase"/>; las filas de la
    /// propia auditoría no cuentan). Hay pantallas que responden «eliminada» o «recalculada» aunque no exista lo pedido: sin filas
    /// escritas no se anota nada. Lo que solo calcula, simula o previsualiza no escribe y queda afuera solo.</item>
    /// <item>Si escribió, se anota siempre, aunque haya terminado mal (excepción, validación, 4xx/5xx, <c>TempData["Error"]</c> o un
    /// JSON con <c>success</c>/<c>ok</c> en falso): el detalle lo dice, porque puede que se haya revertido. Así nadie oculta un cambio
    /// mandando un dato inválido.</item>
    /// <item>El detalle es el mensaje que vio la persona (el de éxito o, si no hubo, el aviso).</item>
    /// <item>Si el mismo módulo ya guardó su propio evento en la petición (más detallado), no agrega otro; uno de otro módulo (el
    /// documento que emite una venta, por ejemplo) no lo reemplaza.</item>
    /// <item>El id es el que devuelve el servidor (la ficha a la que redirige o el «id» del JSON) antes que el que mandó el pedido.</item>
    /// <item>Marcar una notificación como leída y las notas personales no se anotan.</item>
    /// <item>Guarda con su propio contexto de base: nunca confirma algo que la acción haya dejado sin guardar, y si falla no cambia
    /// la respuesta.</item>
    /// </list>
    /// </summary>
    public sealed class RegistroAccionesFilter : IAsyncActionFilter
    {
        private static readonly string[] ClavesDeError = ["Error", "TicketError", "ErrorMessage"];
        private static readonly string[] ClavesDeExito = ["Success", "TicketSuccess", "SuccessMessage"];
        private static readonly string[] ClavesDeAviso = ["Warning", "Info"];
        private static readonly string[] ClavesDeMensaje = [.. ClavesDeError, .. ClavesDeExito, .. ClavesDeAviso];

        /// <summary>Controladores sin una persona detrás o que no cambian datos.</summary>
        private static readonly HashSet<string> ControladoresQueNoSeRegistran = new(StringComparer.OrdinalIgnoreCase)
        {
            "NotaRapidaApi",       // notas personales de cada usuario (excluidas por diseño del inventario de acciones)
            "MercadoLibreWebhook", // llega de Mercado Libre, sin sesión
            "Reporte",             // arma un reporte: no cambia nada
        };

        /// <summary>Acciones POST que solo marcan algo como leído para quien lo mira, o validan sin guardar.</summary>
        private static readonly HashSet<string> AccionesQueNoSeRegistran = new(StringComparer.OrdinalIgnoreCase)
        {
            "Notificacion.MarcarComoLeida", "Notificacion.MarcarTodasComoLeidas", "Mora.MarcarLeida",
            "CotizacionApi.ConversionPreflight", "MercadoLibre.BorradorValidar",
        };

        private readonly ISeguridadAuditoriaService _auditoria;
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<RegistroAccionesFilter> _logger;

        public RegistroAccionesFilter(ISeguridadAuditoriaService auditoria, IServiceScopeFactory scopes, ILogger<RegistroAccionesFilter> logger)
        {
            _auditoria = auditoria;
            _scopes = scopes;
            _logger = logger;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (context.ActionDescriptor is not ControllerActionDescriptor accion || !SeRegistra(context.HttpContext, accion))
            {
                await next();
                return;
            }

            var idPedido = IdDeLosArgumentos(context.ActionArguments);
            // Los mensajes que quedaron de una petición anterior (sin leer todavía) se apartan y se devuelven después: así se ve
            // solo lo que dejó esta acción, aunque repita el mismo texto.
            var anteriores = ApartarMensajes(context.Controller);
            ActionExecutedContext ejecutada;
            IReadOnlyDictionary<string, string> mensajes;
            int filasEscritas;
            using (var medicion = CambiosEnLaBase.Medir())
            {
                try
                {
                    ejecutada = await next();
                }
                finally
                {
                    filasEscritas = medicion.Filas;
                    mensajes = LeerMensajes(context.Controller);
                    DevolverMensajes(context.Controller, anteriores, mensajes);
                }
            }

            try
            {
                var modulo = RotulosAuditoria.ModuloDeControlador(accion.ControllerName);
                if (filasEscritas == 0 || _auditoria.RegistroEventoDelModulo(modulo))
                    return;

                var id = IdDelResultado(ejecutada.Result, accion.ControllerName) ?? idPedido;
                var entidad = RotulosAuditoria.EntidadDeControlador(accion.ControllerName) + (id == null ? string.Empty : $" {id}");
                var detalle = TerminoBien(ejecutada, mensajes) ? MensajeVisto(ejecutada, mensajes) : DetalleDeFalla(ejecutada, mensajes);

                // Contexto propio: la acción ya guardó lo suyo; acá no se arrastra nada que haya quedado pendiente en el suyo.
                using var scope = _scopes.CreateScope();
                var registro = scope.ServiceProvider.GetRequiredService<ISeguridadAuditoriaService>();
                await registro.RegistrarEventoAsync(
                    modulo,
                    RotulosAuditoria.AccionDeEndpoint(accion.ControllerName, accion.ActionName),
                    entidad.Length <= 200 ? entidad : entidad[..200],
                    detalle);
            }
            catch (Exception ex)
            {
                // La auditoría nunca cambia la respuesta de una acción que ya terminó.
                _logger.LogError(ex, "No se pudo registrar la acción {Controlador}.{Accion} en la auditoría",
                    accion.ControllerName, accion.ActionName);
            }
        }

        internal static bool SeRegistra(HttpContext http, ControllerActionDescriptor accion)
        {
            if (HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method)
                || HttpMethods.IsOptions(http.Request.Method) || HttpMethods.IsTrace(http.Request.Method))
                return false;
            return http.User.Identity?.IsAuthenticated == true && SeRegistraAccion(accion.ControllerName, accion.ActionName);
        }

        /// <summary>Si la acción se anota cuando escribe (todas, salva las de las dos listas de arriba).</summary>
        internal static bool SeRegistraAccion(string controlador, string nombre)
            => !ControladoresQueNoSeRegistran.Contains(controlador) && !AccionesQueNoSeRegistran.Contains($"{controlador}.{nombre}");

        internal static bool TerminoBien(ActionExecutedContext ejecutada, IReadOnlyDictionary<string, string> mensajes)
        {
            if (ejecutada.Canceled || (ejecutada.Exception != null && !ejecutada.ExceptionHandled))
                return false;
            if (!ejecutada.ModelState.IsValid || ejecutada.HttpContext.Response.StatusCode >= 400)
                return false;
            if (Primero(mensajes, ClavesDeError) != null)
                return false;

            return ejecutada.Result switch
            {
                IStatusCodeActionResult { StatusCode: >= 400 } => false,
                ForbidResult or ChallengeResult or SignOutResult => false,
                JsonResult json => !IndicaFalla(json.Value),
                ObjectResult objeto => !IndicaFalla(objeto.Value),
                ViewResult vista => !TieneError(vista.ViewData),
                PartialViewResult parcial => !TieneError(parcial.ViewData),
                _ => true,
            };
        }

        private static Dictionary<string, object> ApartarMensajes(object controlador)
        {
            var apartados = new Dictionary<string, object>(StringComparer.Ordinal);
            if (controlador is not Controller c)
                return apartados;
            foreach (var clave in ClavesDeMensaje)
            {
                if (c.TempData.Peek(clave) is { } valor)
                {
                    apartados[clave] = valor;
                    c.TempData.Remove(clave);
                }
            }
            return apartados;
        }

        /// <summary>Los mensajes que dejó la acción (los de antes ya se apartaron).</summary>
        private static IReadOnlyDictionary<string, string> LeerMensajes(object controlador)
        {
            var mensajes = new Dictionary<string, string>(StringComparer.Ordinal);
            if (controlador is Controller c)
                foreach (var clave in ClavesDeMensaje)
                    if (c.TempData.Peek(clave) is string texto && !string.IsNullOrWhiteSpace(texto))
                        mensajes[clave] = texto;
            return mensajes;
        }

        /// <summary>Vuelve a poner los mensajes de antes que la acción no reemplazó: TempData queda como sin el filtro.</summary>
        private static void DevolverMensajes(object controlador, Dictionary<string, object> anteriores, IReadOnlyDictionary<string, string> nuevos)
        {
            if (controlador is not Controller c)
                return;
            foreach (var (clave, valor) in anteriores)
                if (!nuevos.ContainsKey(clave) && !c.TempData.ContainsKey(clave))
                    c.TempData[clave] = valor;
        }

        private static string? Primero(IReadOnlyDictionary<string, string> mensajes, string[] claves)
            => claves.Select(clave => mensajes.GetValueOrDefault(clave)).FirstOrDefault(texto => texto != null);

        /// <summary>Lo que se le dijo a la persona: el mensaje de éxito, el «message» del JSON o el aviso.</summary>
        private static string? MensajeVisto(ActionExecutedContext ejecutada, IReadOnlyDictionary<string, string> mensajes)
        {
            var texto = Primero(mensajes, ClavesDeExito)
                        ?? (ejecutada.Result is JsonResult { Value: { } valor } && valor is not IEnumerable
                            ? (Leer(valor, "message") ?? Leer(valor, "mensaje")) as string
                            : null)
                        ?? Primero(mensajes, ClavesDeAviso);
            if (string.IsNullOrWhiteSpace(texto))
                return null;
            texto = texto.Trim();
            return texto.Length <= 1000 ? texto : texto[..1000];
        }

        /// <summary>Escribió pero terminó mal: se dice, con el mensaje de error si lo hubo.</summary>
        private static string DetalleDeFalla(ActionExecutedContext ejecutada, IReadOnlyDictionary<string, string> mensajes)
        {
            var error = Primero(mensajes, ClavesDeError)
                        ?? (ejecutada.Result is JsonResult { Value: { } valor } && valor is not IEnumerable
                            ? (Leer(valor, "error") ?? Leer(valor, "message") ?? Leer(valor, "mensaje")) as string
                            : null);
            var texto = "Terminó con un error y puede que no se haya guardado"
                        + (string.IsNullOrWhiteSpace(error) ? "." : ": " + error.Trim());
            return texto.Length <= 1000 ? texto : texto[..1000];
        }

        private static bool TieneError(ViewDataDictionary viewData)
            => ClavesDeError.Any(clave => viewData[clave] is string texto && !string.IsNullOrWhiteSpace(texto));

        /// <summary>Respuestas JSON del ERP: <c>{ success = false, … }</c>, <c>{ ok = false, … }</c> o <c>{ error = "…" }</c>.</summary>
        internal static bool IndicaFalla(object? valor)
        {
            if (valor == null || valor is string || valor is IEnumerable)
                return false;
            foreach (var nombre in new[] { "success", "ok", "exito" })
                if (Leer(valor, nombre) is bool b && !b)
                    return true;
            return Leer(valor, "error") is string error && !string.IsNullOrWhiteSpace(error);
        }

        private static object? Leer(object valor, string propiedad)
            => valor.GetType().GetProperty(propiedad, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)?.GetValue(valor);

        /// <summary>El id sobre el que se actuó: el parámetro «id» o el primero terminado en «Id» (ventaId, clienteId…).</summary>
        private static string? IdDeLosArgumentos(IDictionary<string, object?> argumentos)
        {
            foreach (var (clave, valor) in argumentos.OrderByDescending(a => string.Equals(a.Key, "id", StringComparison.OrdinalIgnoreCase)))
            {
                if (!string.Equals(clave, "id", StringComparison.OrdinalIgnoreCase) && !clave.EndsWith("Id", StringComparison.Ordinal))
                    continue;
                var texto = ComoId(valor);
                if (texto != null)
                    return texto;
            }

            // Formularios con modelo: su propiedad Id, si ya existe (una edición).
            foreach (var valor in argumentos.Values)
            {
                if (valor == null || EsSimple(valor.GetType()))
                    continue;
                var texto = ComoId(Leer(valor, "Id"));
                if (texto != null)
                    return texto;
            }
            return null;
        }

        /// <summary>
        /// El id que devuelve el servidor: la redirección a una ficha del mismo controlador o el «id» del JSON. Va antes que el del
        /// pedido, que en un alta lo podría poner quien la manda. Una redirección a otro controlador es otra cosa (el crédito de una venta).
        /// </summary>
        private static string? IdDelResultado(IActionResult? resultado, string controlador) => resultado switch
        {
            RedirectToActionResult r when r.ControllerName == null || string.Equals(r.ControllerName, controlador, StringComparison.OrdinalIgnoreCase)
                => ComoId(r.RouteValues?.GetValueOrDefault("id")),
            // { id = … } o { success = true, entity = new { id = … } } (altas rápidas del catálogo).
            JsonResult j when j.Value != null && j.Value is not IEnumerable
                => ComoId(Leer(j.Value, "id")) ?? (Leer(j.Value, "entity") is { } entidad and not IEnumerable ? ComoId(Leer(entidad, "id")) : null),
            _ => null,
        };

        private static string? ComoId(object? valor) => valor switch
        {
            int n when n > 0 => n.ToString(System.Globalization.CultureInfo.InvariantCulture),
            long n when n > 0 => n.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Guid g when g != Guid.Empty => g.ToString(),
            string s when !string.IsNullOrWhiteSpace(s) && s.Length <= 64 => s.Trim(),
            _ => null,
        };

        private static bool EsSimple(Type tipo)
        {
            var t = Nullable.GetUnderlyingType(tipo) ?? tipo;
            return t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t == typeof(Guid)
                   || t == typeof(DateTime) || t == typeof(DateOnly) || t == typeof(DateTimeOffset) || typeof(IFormFile).IsAssignableFrom(t)
                   || typeof(IEnumerable).IsAssignableFrom(t);
        }
    }
}
