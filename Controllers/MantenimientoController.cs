using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using TheBuryProject.Filters;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// PUN-ML10-G: operaciones administrativas de mantenimiento de datos, de máximo privilegio.
    /// Ningún método corre automáticamente (ni al iniciar la app, ni desde una migración) — sólo
    /// vía este endpoint HTTP explícito, autenticado y con permiso dedicado.
    /// </summary>
    [PermisoRequerido(Modulo = "configuracion", Accion = "recalcularscoringglobal")]
    public class MantenimientoController : Controller
    {
        private readonly IClienteScoringService _scoringService;
        private readonly ICurrentUserService _currentUser;
        private readonly ILogger<MantenimientoController> _logger;

        public MantenimientoController(
            IClienteScoringService scoringService,
            ICurrentUserService currentUser,
            ILogger<MantenimientoController> logger)
        {
            _scoringService = scoringService;
            _currentUser = currentUser;
            _logger = logger;
        }

        // GET: Mantenimiento/ScoringGlobal
        [HttpGet]
        public IActionResult ScoringGlobal()
        {
            return View("ScoringGlobal_tw");
        }

        /// <summary>
        /// Tono y texto del resultado según lo que informó el servicio: éxito (ningún fallo), parcial (warning) o
        /// fallo total (error, ningún cliente procesado correctamente, o un recálculo aplicado que se deshizo entero).
        /// </summary>
        [NonAction]
        public static (string Tono, string Mensaje) DescribirResultado(RecalculoGlobalScoringResultado resultado)
        {
            static string Frase(int n, string uno, string varios) => $"{n} {(n == 1 ? uno : varios)}";

            var cambios = resultado.Preview
                ? Frase(resultado.Recalculados, "cambiaría de puntaje", "cambiarían de puntaje")
                : Frase(resultado.Recalculados, "cambió de puntaje", "cambiaron de puntaje");
            var iguales = resultado.Preview
                ? Frase(resultado.SinCambios, "quedaría igual", "quedarían igual")
                : Frase(resultado.SinCambios, "quedó igual", "quedaron igual");
            var fallidos = resultado.Fallidos > 0 ? $", {Frase(resultado.Fallidos, "no se pudo calcular", "no se pudieron calcular")}" : "";
            var cifras = $"{Frase(resultado.Examinados, "cliente revisado", "clientes revisados")}: {cambios}, {iguales}{fallidos}.";
            var cierre = resultado.Preview ? " Todavía no se guardó nada." : "";

            // Al aplicar es todo o nada: si algo falló o se cortó, las cifras no se guardaron y no se muestran como si hubieran quedado.
            if (resultado.Revertido)
                return ("error", "No se guardó ningún puntaje: el recálculo no pudo terminar y se deshizo todo. Probá de nuevo.");

            if (resultado.Fallidos > 0 && resultado.Recalculados + resultado.SinCambios == 0)
                return ("error", $"No se pudo calcular ningún puntaje. {cifras} Probá de nuevo.");

            if (resultado.Fallidos > 0 || resultado.Interrumpido)
                return ("warning", $"{(resultado.Interrumpido ? "Se cortó antes de revisar a todos los clientes." : "Faltaron clientes.")} {cifras}{cierre}");

            var inicio = !resultado.Preview ? "Listo, los puntajes están al día."
                : resultado.Recalculados == 0 ? "No hay puntajes para cambiar."
                : "Así quedaría.";
            return ("success", $"{inicio} {cifras}{cierre}");
        }

        // POST: Mantenimiento/RecalcularScoringGlobal
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RecalcularScoringGlobal(bool preview, CancellationToken cancellationToken)
        {
            try
            {
                var opciones = new RecalculoGlobalScoringOpciones
                {
                    Preview = preview,
                    Origen = preview ? "RecalculoGlobalPreview" : "RecalculoGlobalManual",
                    Observacion = preview
                        ? "Vista previa de recálculo global (nada persistido)"
                        : "Recálculo global manual desde Mantenimiento",
                    RegistradoPor = _currentUser.GetUsername(),
                    // Sigue tras un cliente que ya no existe; al aplicar, un error al calcular o guardar deshace todo (Revertido).
                    PoliticaErrores = PoliticaErroresRecalculoGlobal.ContinuarTrasFallos
                };

                var resultado = await _scoringService.RecalcularTodosAsync(opciones, cancellationToken);

                (TempData["RecalculoGlobalTono"], TempData["RecalculoGlobalMensaje"]) = DescribirResultado(resultado);

                TempData["RecalculoGlobalIdsFallidos"] = string.Join(", ", resultado.IdsFallidos);
                // «Aplicar» se habilita después de mirar: la pantalla recibe cuántos cambiarían según la vista previa.
                if (resultado.Preview)
                    TempData["RecalculoGlobalPorAplicar"] = resultado.Recalculados;

                return RedirectToAction(nameof(ScoringGlobal));
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error al ejecutar el recálculo global de scoring (preview={Preview})", preview);
                TempData["Error"] = preview ? "No se pudo ver qué cambiaría. Probá de nuevo." : "No se pudieron aplicar los puntajes. Probá de nuevo.";
                return RedirectToAction(nameof(ScoringGlobal));
            }
        }
    }
}
