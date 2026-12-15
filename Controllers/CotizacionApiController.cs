using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers;

/// <summary>
/// API de cotizaciones: simulación, persistencia y conversión a venta.
/// </summary>
[Authorize]
[AutoValidateAntiforgeryToken]
[ApiController]
[Route("api/cotizacion")]
[PermisoRequerido(Modulo = "cotizaciones", Accion = "view")]
public sealed class CotizacionApiController : ControllerBase
{
    private readonly ICotizacionPagoCalculator _calculator;
    private readonly ICotizacionService _cotizacionService;
    private readonly ICotizacionConversionService _conversionService;
    private readonly IClienteAptitudService _aptitudService;
    private readonly ILogger<CotizacionApiController> _logger;

    public CotizacionApiController(
        ICotizacionPagoCalculator calculator,
        ICotizacionService cotizacionService,
        ICotizacionConversionService conversionService,
        IClienteAptitudService aptitudService,
        ILogger<CotizacionApiController> logger)
    {
        _calculator = calculator;
        _cotizacionService = cotizacionService;
        _conversionService = conversionService;
        _aptitudService = aptitudService;
        _logger = logger;
    }

    /// <summary>
    /// Evaluación de aptitud crediticia (Crédito personal) en modo preview, para que
    /// Cotización pueda mostrar si el cliente es apto ANTES de convertirse en venta.
    /// Reutiliza la misma fuente de verdad que ya usa Venta (ValidacionVentaService) y
    /// Cliente/Details (mismo método <see cref="IClienteAptitudService.EvaluarAptitudSinGuardarAsync"/>,
    /// que no persiste ni reserva cupo — es sólo lectura/consulta, ver su XML doc).
    /// No duplica reglas de aptitud ni recalcula nada en el cliente.
    /// </summary>
    [HttpGet("aptitud-credito")]
    public async Task<IActionResult> AptitudCredito(
        [FromQuery] int clienteId,
        [FromQuery] decimal monto = 0,
        CancellationToken cancellationToken = default)
    {
        if (clienteId <= 0)
            return BadRequest(new { error = "Cliente inválido." });

        try
        {
            var aptitud = await _aptitudService.EvaluarAptitudSinGuardarAsync(clienteId);

            var motivos = aptitud.Detalles
                .Select(d => d.Descripcion)
                .Where(d => !string.IsNullOrWhiteSpace(d))
                .Distinct()
                .ToList();

            var (cupoEvaluado, cupoDisponible, excedeCupo, faltante) = ResumirCupo(aptitud.Cupo, monto);

            return Ok(new
            {
                estado = aptitud.Estado.ToString(),
                apto = aptitud.Estado == EstadoCrediticioCliente.Apto,
                motivo = aptitud.Motivo,
                motivos,
                cupoEvaluado,
                cupoDisponible,
                montoSolicitado = monto,
                excedeCupo,
                faltante,
                mora = new { tiene = aptitud.Mora.TieneMora, dias = aptitud.Mora.DiasMaximoMora },
                // D-02: referencias verificadas vs. mínimo configurado (la decisión es del servicio de aptitud).
                referencias = new
                {
                    evaluada = aptitud.Referencias.Evaluada,
                    requeridas = aptitud.Referencias.Requeridas,
                    verificadas = aptitud.Referencias.Verificadas,
                    cumple = aptitud.Referencias.Cumple,
                    url = $"/Cliente/Details/{clienteId}#referencias-card"
                },
                documentacion = new
                {
                    completa = aptitud.Documentacion.Completa,
                    faltantes = aptitud.Documentacion.DocumentosFaltantes
                }
            });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al evaluar aptitud crediticia (preview) para cliente {ClienteId}", clienteId);
            return StatusCode(500, new { error = "No se pudo evaluar el crédito." });
        }
    }

    /// <summary>
    /// H11: lo que la tarjeta de aptitud muestra del cupo. Con la validación de cupo desactivada el cupo no se calcula
    /// (<c>CupoDisponible</c> queda en 0): se informa como «no evaluado» y no como «$0». Si se evalúa y el monto supera
    /// lo disponible, <c>excedeCupo</c> lo marca aunque el cliente sea «Apto» (la confirmación de la venta lo rechaza).
    /// </summary>
    internal static (bool CupoEvaluado, decimal CupoDisponible, bool ExcedeCupo, decimal Faltante) ResumirCupo(
        AptitudCupoDetalle cupo, decimal monto)
    {
        var excede = cupo.Evaluado && monto > cupo.CupoDisponible;
        return (cupo.Evaluado, cupo.CupoDisponible, excede, excede ? monto - cupo.CupoDisponible : 0m);
    }

    private ObjectResult DescuentoSinPermiso() =>
        StatusCode(StatusCodes.Status403Forbidden, new { error = VentaConstants.PermisoDescuento.MensajeSinPermiso });

    [HttpPost("simular")]
    public async Task<IActionResult> Simular(
        [FromBody] CotizacionSimulacionRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
            return BadRequest(new { error = "El request de cotizacion es obligatorio." });

        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        // DESCUENTO-PERMISO-01: el simulador no devuelve descuentos que el usuario no puede otorgar.
        if (request.TieneDescuentosManuales() && !User.PuedeAplicarDescuentos())
            return DescuentoSinPermiso();

        try
        {
            var resultado = await _calculator.SimularAsync(request, cancellationToken);
            return Ok(resultado);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al simular cotizacion read-only");
            return StatusCode(500, new { error = "No se pudo simular la cotizacion." });
        }
    }

    [HttpPost("guardar")]
    [PermisoRequerido(Modulo = "cotizaciones", Accion = "create")]
    public async Task<IActionResult> Guardar(
        [FromBody] CotizacionCrearRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
            return BadRequest(new { error = "El request de guardado de cotizacion es obligatorio." });

        try
        {
            var usuario = User?.Identity?.Name ?? "System";
            var resultado = await _cotizacionService.CrearAsync(request, usuario, cancellationToken);
            return Ok(new
            {
                resultado.Id,
                resultado.Numero,
                detalleUrl = Url.Action("Detalles", "Cotizacion", new { id = resultado.Id })
            });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (DescuentoNoAutorizadoException)
        {
            return DescuentoSinPermiso();
        }
        catch (TheBuryProject.Services.Exceptions.CotizacionPreciosCambiadosException ex)
        {
            return BadRequest(new { error = ex.Message, preciosCambiaron = true });
        }
        catch (TheBuryProject.Services.Moneda.CotizacionPactoCambiadaException ex)
        {
            // Fase 4.9: presupuesto en USD con otra cotización vigente: mismo tratamiento (recalcular y reconfirmar).
            return BadRequest(new { error = ex.Message, preciosCambiaron = true, cotizacionVigenteId = ex.Vigente?.Id });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al guardar cotizacion");
            return StatusCode(500, new { error = "No se pudo guardar la cotizacion." });
        }
    }

    [HttpPost("{id:int}/conversion/preview")]
    [PermisoRequerido(Modulo = "cotizaciones", Accion = "convert")]
    public async Task<IActionResult> ConversionPreview(
        [FromRoute] int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var resultado = await _conversionService.PreviewConversionAsync(id, cancellationToken);
            return Ok(resultado);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al calcular preview de conversion para cotizacion {Id}", id);
            return StatusCode(500, new { error = "No se pudo calcular el preview de conversión." });
        }
    }

    [HttpPost("{id:int}/cancelar")]
    [PermisoRequerido(Modulo = "cotizaciones", Accion = "cancel")]
    public async Task<IActionResult> Cancelar(
        [FromRoute] int id,
        [FromBody] CotizacionCancelacionRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
            return BadRequest(new { error = "El request de cancelación es obligatorio." });

        try
        {
            var usuario = User?.Identity?.Name ?? "System";
            var resultado = await _cotizacionService.CancelarAsync(id, request, usuario, cancellationToken);

            if (!resultado.Exitoso)
                return BadRequest(new { errores = resultado.Errores });

            return Ok(resultado);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al cancelar cotización {Id}", id);
            return StatusCode(500, new { error = "No se pudo cancelar la cotización." });
        }
    }

    [HttpPost("vencer-expiradas")]
    [PermisoRequerido(Modulo = "cotizaciones", Accion = "expire")]
    public async Task<IActionResult> VencerExpiradas(CancellationToken cancellationToken = default)
    {
        try
        {
            var usuario = User?.Identity?.Name ?? "System";
            var resultado = await _cotizacionService.VencerEmitidasAsync(DateTime.UtcNow, usuario, cancellationToken);

            if (resultado.Exitoso)
                return Ok(resultado);

            // A7: con pendientes, las demás sí vencieron. Se devuelve el detalle (cuántas vencieron, cuáles quedaron y por qué) para que
            // se sepa que la próxima corrida las vuelve a evaluar. Sin pendientes es que no se pudo vencer ninguna: error interno, como antes.
            if (resultado.CantidadPendientes > 0)
                return Conflict(resultado);

            return StatusCode(500, new { errores = resultado.Errores });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al vencer cotizaciones expiradas");
            return StatusCode(500, new { error = "No se pudo ejecutar el vencimiento de cotizaciones." });
        }
    }

    // COTIZACION-MIVENTA-02: chequeo de sólo lectura antes de convertir — "Confirmar Mi Venta"
    // lo llama primero para saber si puede terminar de verdad sin crear la Venta a ciegas.
    [HttpPost("{id:int}/conversion/preflight")]
    [PermisoRequerido(Modulo = "cotizaciones", Accion = "convert")]
    public async Task<IActionResult> ConversionPreflight(
        [FromRoute] int id,
        [FromBody] CotizacionConversionRequest? request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var usuario = User?.Identity?.Name ?? "System";
            var resultado = await _conversionService.PreflightConversionAsync(id, request ?? new CotizacionConversionRequest(), usuario, cancellationToken);
            return Ok(resultado);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al calcular preflight de conversion para cotizacion {Id}", id);
            return StatusCode(500, new { error = "No se pudo calcular el preflight de la venta." });
        }
    }

    // COTIZACION-MIVENTA-02: preview de Subtotal/IVA/alícuotas para el modal "Facturar al
    // confirmar" — sin crear Venta ni Factura.
    [HttpGet("{id:int}/conversion/factura-preview")]
    [PermisoRequerido(Modulo = "cotizaciones", Accion = "convert")]
    public async Task<IActionResult> FacturaPreview(
        [FromRoute] int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var resultado = await _conversionService.PreviewFacturaAsync(id, cancellationToken);
            if (!resultado.Exitoso)
                return BadRequest(new { errores = resultado.Errores });

            return Ok(resultado);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al calcular preview de factura para cotizacion {Id}", id);
            return StatusCode(500, new { error = "No se pudo calcular el preview de facturación." });
        }
    }

    [HttpPost("{id:int}/conversion/convertir")]
    [PermisoRequerido(Modulo = "cotizaciones", Accion = "convert")]
    public async Task<IActionResult> Convertir(
        [FromRoute] int id,
        [FromBody] CotizacionConversionRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
            return BadRequest(new { error = "El request de conversión es obligatorio." });

        try
        {
            var usuario = User?.Identity?.Name ?? "System";
            var resultado = await _conversionService.ConvertirAVentaAsync(id, request, usuario, cancellationToken);

            if (!resultado.Exitoso)
                return BadRequest(new
                {
                    errores = resultado.Errores,
                    advertencias = resultado.Advertencias,
                    // Fase 4.9: presupuesto en USD con otra cotización vigente: se reconfirma enviando su id.
                    cotizacionDolarCambio = resultado.CotizacionDolarCambio,
                    cotizacionVigente = resultado.CotizacionVigente,
                    cotizacionVigenteId = resultado.CotizacionVigenteId
                });

            return Ok(resultado);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al convertir cotizacion {Id} a venta", id);
            return StatusCode(500, new { error = "No se pudo convertir la cotización." });
        }
    }
}
