using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Helpers.Ayuda;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// Centro de ayuda (<c>/Ayuda</c>): guías por módulo y por rol, buscador local, manual para imprimir y simuladores. Solo lectura: ninguna acción lee datos del
    /// negocio ni guarda nada. Cada usuario autenticado ve únicamente las guías de lo que sus permisos le dejan hacer (<see cref="CatalogoAyuda"/>).
    /// </summary>
    [Authorize]
    [Route("Ayuda")]
    public class AyudaController : Controller
    {
        private const string SuperAdmin = "SuperAdmin";
        private readonly IRolService _roles;

        public AyudaController(IRolService roles)
        {
            _roles = roles;
        }

        [HttpGet("")]
        public Task<IActionResult> Index(string? q, string? rol) => Centro(null, q, rol);

        [HttpGet("{modulo:regex(^[[a-z]]+$)}")]
        public Task<IActionResult> Modulo(string modulo, string? q, string? rol)
        {
            var encontrado = CatalogoAyuda.Modulo(modulo);
            return encontrado is null ? Task.FromResult<IActionResult>(NotFound()) : Centro(encontrado, q, rol);
        }

        [HttpGet("Guia/{clave}")]
        public async Task<IActionResult> Guia(string clave)
        {
            var guia = CatalogoAyuda.Guia(clave);
            if (guia is null || !CatalogoAyuda.PuedeVer(User, guia))
                return NotFound();

            var recorrido = CatalogoAyuda.Recorrido(guia.Recorrido);
            var matriz = await _roles.GetPermissionsMatrixAsync();
            ViewData["SinBarraModulo"] = true;
            return View(new AyudaGuiaViewModel
            {
                Guia = guia,
                Modulo = CatalogoAyuda.Modulo(guia.Modulo)!,
                RolesQuePueden = matriz.Keys.Where(r => RolPuede(matriz, r, guia)).Order(StringComparer.CurrentCulture).ToList(),
                Recorrido = recorrido,
                UrlRecorrido = recorrido is not null && CatalogoAyuda.PuedeRecorrer(User, recorrido)
                    ? Url.Action(recorrido.Pantalla.Accion, recorrido.Pantalla.Controlador, new { recorrido = recorrido.Clave })
                    : null,
                Relacionadas = CatalogoAyuda.GuiasVisibles(User).Where(g => g.Modulo == guia.Modulo && g.Clave != guia.Clave).ToList()
            });
        }

        /// <summary>Resultados del buscador para el panel «¿Cómo funciona?». Los tramos marcados se muestran como texto.</summary>
        [HttpGet("Buscar")]
        public IActionResult Buscar(string? q)
        {
            var resultados = AyudaBuscador.Buscar(CatalogoAyuda.GuiasVisibles(User), q)
                .Take(8)
                .Select(r => new
                {
                    clave = r.Guia.Clave,
                    modulo = CatalogoAyuda.Modulo(r.Guia.Modulo)?.Titulo,
                    url = Url.Action(nameof(Guia), new { clave = r.Guia.Clave }),
                    titulo = r.Titulo.Select(t => new { texto = t.Texto, marca = t.Marca }),
                    resumen = r.Resumen.Select(t => new { texto = t.Texto, marca = t.Marca })
                });
            return Json(resultados);
        }

        /// <summary>Simulador de la ayuda de Moneda: convierte con la regla real (<see cref="ConversionPrecios"/>). No lee ni guarda datos.</summary>
        [HttpGet("Simular/Conversion")]
        public IActionResult SimularConversion(decimal pesos, decimal cotizacion)
        {
            if (pesos is < 0.01m or > 1_000_000_000m)
                return BadRequest(new { error = "El importe en pesos tiene que estar entre $ 0,01 y $ 1.000.000.000." });
            if (cotizacion < DolarReglas.ValorMinimo || cotizacion > DolarReglas.ValorMaximo)
                return BadRequest(new { error = "La cotización tiene que estar entre $ 1 y $ 10.000.000." });
            return Json(AyudaMonedaSimulador.Conversion(pesos, cotizacion));
        }

        /// <summary>Simulador de la ayuda de Moneda: ¿se retendría esta cotización? Misma regla que la actualización real. No lee ni guarda datos.</summary>
        [HttpGet("Simular/Variacion")]
        public IActionResult SimularVariacion(decimal anterior, decimal nueva, decimal maxima)
        {
            if (anterior < DolarReglas.ValorMinimo || anterior > DolarReglas.ValorMaximo
                || nueva < DolarReglas.ValorMinimo || nueva > DolarReglas.ValorMaximo)
                return BadRequest(new { error = "Las cotizaciones tienen que estar entre $ 1 y $ 10.000.000." });
            if (maxima is < 1m or > 100m)
                return BadRequest(new { error = "La variación máxima tiene que estar entre 1 % y 100 %." });
            return Json(AyudaMonedaSimulador.Variacion(anterior, nueva, maxima));
        }

        /// <summary>
        /// Manual para imprimir o guardar como PDF (<c>/Ayuda/Manual</c>): todas las guías que el usuario puede ver, o las de un módulo, con el
        /// mismo filtro «Para quién» del centro. Muestra los mismos parciales que el centro y los diálogos: el texto no se copia.
        /// </summary>
        [HttpGet("Manual")]
        public async Task<IActionResult> Manual(string? modulo, string? rol)
        {
            ModuloAyuda? elegido = null;
            if (!string.IsNullOrWhiteSpace(modulo))
            {
                elegido = CatalogoAyuda.Modulo(modulo);
                if (elegido is null)
                    return NotFound();
            }

            ViewData["SinBarraModulo"] = true;
            var (roles, rolElegido, visibles) = await GuiasParaAsync(elegido, rol);
            return View(new AyudaManualViewModel
            {
                Modulo = elegido,
                Rol = rolElegido,
                Roles = roles,
                Grupos = Agrupar(visibles)
            });
        }

        private async Task<IActionResult> Centro(ModuloAyuda? modulo, string? q, string? rol)
        {
            ViewData["SinBarraModulo"] = true;
            var (roles, rolElegido, visibles) = await GuiasParaAsync(modulo, rol);

            var consulta = string.IsNullOrWhiteSpace(q) ? null : q.Trim();
            return View("Index", new AyudaIndexViewModel
            {
                Consulta = consulta,
                Rol = rolElegido,
                Modulo = modulo,
                Roles = roles,
                Resultados = consulta is null ? null : AyudaBuscador.Buscar(visibles, consulta),
                Grupos = Agrupar(visibles)
            });
        }

        /// <summary>Guías que el usuario puede ver, del módulo si se eligió uno y, si se eligió un rol existente, solo las que ese rol puede hacer.</summary>
        private async Task<(IReadOnlyList<string> Roles, string? Rol, IReadOnlyList<GuiaAyuda> Guias)> GuiasParaAsync(ModuloAyuda? modulo, string? rol)
        {
            var visibles = CatalogoAyuda.GuiasVisibles(User);
            if (modulo is not null)
                visibles = visibles.Where(g => g.Modulo == modulo.Clave).ToList();

            var matriz = await _roles.GetPermissionsMatrixAsync();
            var roles = matriz.Keys.Order(StringComparer.CurrentCulture).ToList();
            var rolElegido = roles.FirstOrDefault(r => string.Equals(r, rol, StringComparison.OrdinalIgnoreCase));
            if (rolElegido is not null)
                visibles = visibles.Where(g => RolPuede(matriz, rolElegido, g)).ToList();
            return (roles, rolElegido, visibles);
        }

        private static List<GrupoGuiasAyuda> Agrupar(IReadOnlyList<GuiaAyuda> guias) =>
            CatalogoAyuda.Modulos
                .Select(m => new GrupoGuiasAyuda(m, guias.Where(g => g.Modulo == m.Clave).ToList()))
                .Where(g => g.Guias.Count > 0)
                .ToList();

        /// <summary>Una guía sin permisos (las generales) la puede hacer cualquier rol.</summary>
        private static bool RolPuede(Dictionary<string, Dictionary<string, List<string>>> matriz, string rol, GuiaAyuda guia) =>
            guia.Permisos.Count == 0
            || string.Equals(rol, SuperAdmin, StringComparison.Ordinal)
            || (matriz.TryGetValue(rol, out var permisos)
                && guia.Permisos.Any(p => permisos.TryGetValue(p.Modulo, out var acciones) && acciones.Contains(p.Accion)));
    }
}
