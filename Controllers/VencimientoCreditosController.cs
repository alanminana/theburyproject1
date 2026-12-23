using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// Configuración → Créditos y mora → «Ventas a crédito sin confirmar». Con configuracion.view se ve el plazo, el interruptor de la
    /// instalación y la simulación (solo lectura, misma regla que la corrida diaria, sin locks ni escrituras); con configuracion.update
    /// se cambia el plazo. No hay acción para vencer a mano: lo hace solo la corrida, si la instalación la tiene encendida.
    /// </summary>
    [Authorize]
    [PermisoRequerido(Modulo = "configuracion", Accion = "view")]
    public class VencimientoCreditosController : Controller
    {
        private readonly IBorradorCreditoVencimientoService _servicio;
        private readonly IRelojComercial _reloj;
        private readonly ILogger<VencimientoCreditosController> _logger;

        public VencimientoCreditosController(
            IBorradorCreditoVencimientoService servicio,
            IRelojComercial reloj,
            ILogger<VencimientoCreditosController> logger)
        {
            _servicio = servicio;
            _reloj = reloj;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var modelo = await ArmarAsync(cancellationToken);
            modelo.Dias = modelo.PlazoGuardado;
            return View("Index_tw", modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> Index(
            [Bind(nameof(VencimientoCreditosViewModel.Dias))] VencimientoCreditosViewModel formulario, CancellationToken cancellationToken)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    await _servicio.GuardarPlazoAsync(formulario.Dias, cancellationToken);
                    TempData["Success"] = formulario.Dias is null or 0
                        ? "Listo: ninguna venta a crédito vence sola."
                        : $"Listo: el plazo quedó en {VencimientoSinActividadTexto.Plazo(formulario.Dias.Value)} sin movimiento.";
                    return RedirectToAction(nameof(Index));
                }
                catch (ArgumentOutOfRangeException ex)
                {
                    ModelState.AddModelError(nameof(formulario.Dias), ex.Message.Split(" (Parameter")[0]);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Error al guardar el plazo de vencimiento de ventas a crédito sin confirmar");
                    ModelState.AddModelError(string.Empty, "No se pudo guardar el plazo. Probá de nuevo.");
                }
            }

            // Rechazado: la pantalla vuelve con lo que se escribió y la simulación del plazo que sigue guardado.
            var modelo = await ArmarAsync(cancellationToken);
            modelo.Dias = formulario.Dias;
            return View("Index_tw", modelo);
        }

        private async Task<VencimientoCreditosViewModel> ArmarAsync(CancellationToken cancellationToken)
        {
            var simulacion = await _servicio.SimularAsync(_reloj.AhoraUtc, cancellationToken);
            return new VencimientoCreditosViewModel
            {
                PlazoGuardado = simulacion.PlazoDias,
                VencimientoAutomaticoEncendido = _servicio.VencimientoAutomaticoEncendido,
                RevisadoUtc = simulacion.AhoraUtc,
                Filas = simulacion.Filas
                    // Primero lo que vencería, después lo que hay que mirar, al final lo que no vence; dentro, lo más viejo primero.
                    .OrderBy(f => f.Resultado switch
                    {
                        ResultadoVencimientoCredito.Venceria => 0,
                        ResultadoVencimientoCredito.RevisarAMano => 1,
                        _ => 2
                    })
                    .ThenBy(f => f.UltimaActividadUtc)
                    .Select(f => new VencimientoCreditoFilaViewModel
                    {
                        CreditoId = f.CreditoId,
                        CreditoNumero = f.CreditoNumero,
                        ClienteId = f.ClienteId,
                        ClienteNombre = f.ClienteNombre,
                        VentaId = f.VentaId,
                        VentaNumero = f.VentaNumero,
                        VentaEliminada = f.VentaEliminada,
                        EstadoVentaTexto = TextoEstadoVenta(f),
                        EstadoCreditoTexto = VencimientoCreditoFilaViewModel.TextoEstadoCredito(f.EstadoCredito),
                        EnDolares = f.EnDolares,
                        CupoPesos = f.CupoPesos,
                        CupoDolares = f.CupoDolares,
                        UltimaActividadUtc = f.UltimaActividadUtc,
                        DiasSinActividad = f.DiasSinActividad,
                        CierraAutorizacion = f.CierraAutorizacion,
                        AutorizacionPedidaUtc = f.AutorizacionPedidaUtc,
                        Resultado = f.Resultado,
                        Codigo = f.Codigo,
                        Motivo = f.Motivo
                    })
                    .ToList()
            };
        }

        private static string TextoEstadoVenta(EvaluacionVencimientoCredito fila)
        {
            if (fila.VentaId is null)
                return "Sin venta";
            if (fila.VentaEliminada)
                return "Eliminada";

            var estado = VentaEstadoUi.Texto(new VentaViewModel
            {
                Estado = fila.EstadoVenta ?? EstadoVenta.Cotizacion,
                EstadoAutorizacion = fila.CierraAutorizacion ? EstadoAutorizacionVenta.PendienteAutorizacion : EstadoAutorizacionVenta.NoRequiere
            });
            return fila.TipoPagoVenta is { } tipo and not TipoPago.CreditoPersonal
                ? $"{estado} · {VentaEstadoUi.FormaDePago(tipo)}"
                : estado;
        }
    }
}
