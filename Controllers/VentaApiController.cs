using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels.Responses;
using TheBuryProject.ViewModels.Requests;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    [Authorize]
    [PermisoRequerido(Modulo = "ventas", Accion = "view")]
    [AutoValidateAntiforgeryToken]
    [ApiController]
    [Route("api/ventas/[action]")]
    public class VentaApiController : ControllerBase
    {
        private readonly IProductoService _productoService;
        private readonly IVentaService _ventaService;
        private readonly IClienteService _clienteService;
        private readonly IConfiguracionPagoService _configuracionPagoService;
        private readonly IConfiguracionPagoGlobalQueryService _configuracionPagoGlobalQueryService;
        private readonly IValidacionVentaService _validacionVentaService;
        private readonly IConfiguracionActualizacionDatosClienteService _actualizacionDatosClienteService;
        private readonly ILogger<VentaApiController> _logger;

        public VentaApiController(
            IProductoService productoService,
            IVentaService ventaService,
            IClienteService clienteService,
            IConfiguracionPagoService configuracionPagoService,
            IConfiguracionPagoGlobalQueryService configuracionPagoGlobalQueryService,
            IValidacionVentaService validacionVentaService,
            IConfiguracionActualizacionDatosClienteService actualizacionDatosClienteService,
            ILogger<VentaApiController> logger)
        {
            _actualizacionDatosClienteService = actualizacionDatosClienteService;
            _productoService = productoService;
            _ventaService = ventaService;
            _clienteService = clienteService;
            _configuracionPagoService = configuracionPagoService;
            _configuracionPagoGlobalQueryService = configuracionPagoGlobalQueryService;
            _validacionVentaService = validacionVentaService;
            _logger = logger;
        }

        #region Clientes

        /// <summary>
        /// Busca clientes por nombre, apellido o número de documento.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> BuscarClientes(string term, int take = 15)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(term))
                    return Ok(new List<object>());

                var limite = Math.Clamp(take, 1, 50);

                var configActualizacion = await _actualizacionDatosClienteService.GetConfiguracionAsync();
                var ahoraUtc = DateTime.UtcNow;

                var clientes = (await _clienteService.SearchAsync(
                        searchTerm: term.Trim(),
                        soloActivos: true,
                        orderBy: "nombre"))
                    .Take(limite)
                    .Select(c => new
                    {
                        // Aviso periódico "actualizar datos del cliente" (configuración global).
                        requiereActualizacion = configActualizacion.RequiereActualizacion(
                            c.FechaUltimaActualizacionDatos, c.CreatedAt, ahoraUtc, out var diasSinActualizar),
                        diasSinActualizar,

                        id = c.Id,
                        nombre = c.Nombre,
                        apellido = c.Apellido,
                        tipoDocumento = TiposDocumentoIdentidad.Abreviatura(c.TipoDocumento),
                        numeroDocumento = c.NumeroDocumento,
                        // «área número»: el código de área va en su propio campo.
                        telefono = TelefonoCliente.Completo(c.CodigoArea, c.Telefono),
                        email = c.Email,
                        display = c.ToDisplayName(),
                        // ENVIO-ML4: precarga del paso Envío del wizard al tildar "Tiene envío".
                        domicilio = c.Domicilio,
                        localidad = c.Localidad,
                        provincia = c.Provincia,
                        codigoPostal = c.CodigoPostal
                    });

                return Ok(clientes);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al buscar clientes con término {Term}", term);
                return StatusCode(500, new { error = "Error al buscar clientes" });
            }
        }

        /// <summary>
        /// Evalúa si un cliente ya elegido (venta precargada, cambio al paso Revisión) tiene los datos vencidos.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> EstadoActualizacionDatosCliente(int clienteId)
        {
            try
            {
                var estado = await _actualizacionDatosClienteService.EvaluarClienteAsync(clienteId);
                return Ok(new { requiereActualizacion = estado.Requiere, diasSinActualizar = estado.DiasTranscurridos });
            }
            catch (Exception ex)
            {
                // El aviso es accesorio: nunca debe impedir vender.
                _logger.LogWarning(ex, "No se pudo evaluar la actualización de datos del cliente {Id}", clienteId);
                return Ok(new { requiereActualizacion = false, diasSinActualizar = 0 });
            }
        }

        #endregion

        #region Productos

        [HttpGet]
        public async Task<IActionResult> BuscarProductos(
            string term,
            int take = 20,
            int? categoriaId = null,
            int? marcaId = null,
            bool soloConStock = true,
            decimal? precioMin = null,
            decimal? precioMax = null)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(term))
                    return Ok(new List<object>());

                var resultado = await _productoService.BuscarParaVentaAsync(
                    term, take, categoriaId, marcaId, soloConStock, precioMin, precioMax);

                return Ok(resultado);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al buscar productos para venta con término {Term}", term);
                return StatusCode(500, new { error = "Error al buscar productos" });
            }
        }

        #endregion

        #region Crédito y cálculos

        [HttpGet]
        public async Task<IActionResult> CalcularCuotasTarjeta(int tarjetaId, decimal monto, int cuotas)
        {
            try
            {
                if (tarjetaId <= 0 || monto <= 0 || cuotas <= 0)
                {
                    return BadRequest(new { error = "Los parámetros para calcular cuotas deben ser válidos" });
                }

                var resultado = await _ventaService.CalcularCuotasTarjetaAsync(tarjetaId, monto, cuotas);

                return Ok(new
                {
                    montoCuota = resultado.MontoCuota,
                    montoTotal = resultado.MontoTotalConInteres,
                    interes = resultado.MontoTotalConInteres - monto
                });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Configuración de tarjeta no disponible para calcular cuotas: {TarjetaId}", tarjetaId);
                return BadRequest(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al calcular cuotas de tarjeta");
                return StatusCode(500, new { error = "Error al calcular las cuotas" });
            }
        }

        [HttpPost]
        public async Task<IActionResult> CalcularTotalesVenta([FromBody] CalcularTotalesVentaRequest request)
        {
            try
            {
                if (request == null || !ModelState.IsValid || request.Detalles.Count == 0)
                {
                    return BadRequest(new { error = "Debe especificar al menos un detalle para calcular los totales" });
                }

                var totales = await _ventaService.CalcularTotalesPreviewConServiciosAsync(request);

                if (request.TarjetaId.HasValue)
                {
                    var productoIds = request.Detalles.Select(d => d.ProductoId);
                    var maxResult = await _configuracionPagoService.ObtenerMaxCuotasSinInteresEfectivoAsync(
                        request.TarjetaId.Value, productoIds);
                    if (maxResult != null)
                    {
                        totales.MaxCuotasSinInteresEfectivo = maxResult.MaxCuotas;
                        totales.CuotasSinInteresLimitadasPorProducto = maxResult.LimitadoPorProducto;
                    }

                    var tarjeta = await _configuracionPagoService.GetTarjetaByIdAsync(request.TarjetaId.Value);
                    if (!request.ConfiguracionPagoPlanId.HasValue &&
                        tarjeta is
                        {
                            Activa: true,
                            TipoTarjeta: TipoTarjeta.Debito,
                            TieneRecargoDebito: true,
                            PorcentajeRecargoDebito: > 0m
                        })
                    {
                        var porcentaje = tarjeta.PorcentajeRecargoDebito.Value;
                        var recargo = RedondearMoneda(totales.Total * (porcentaje / 100m));

                        totales.PorcentajeRecargoDebitoAplicado = porcentaje;
                        totales.RecargoDebitoAplicado = recargo;
                        totales.TotalConRecargoDebito = totales.Total + recargo;
                    }
                }

                return Ok(totales);
            }
            catch (DescuentoNoAutorizadoException ex)
            {
                _logger.LogWarning(ex, "Preview de totales rechazado: descuentos sin permiso ventas.discount");
                return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Solicitud invalida al calcular totales de venta");
                return BadRequest(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al calcular totales de venta desde el backend");
                return StatusCode(500, new { error = "No se pudieron calcular los totales" });
            }
        }

        /// <summary>
        /// H4-E2: notas de crédito del cliente utilizables como medio de pago (saldo, no vencidas). Solo lectura.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> NotasCreditoCliente(int clienteId)
        {
            if (clienteId <= 0)
                return Ok(Array.Empty<object>());

            try
            {
                var notas = await _ventaService.ObtenerNotasCreditoDisponiblesAsync(clienteId);
                return Ok(notas.Select(n => new
                {
                    id = n.Id,
                    numero = n.Numero,
                    montoDisponible = n.MontoDisponible,
                    fechaVencimiento = n.FechaVencimiento
                }));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener notas de crédito del cliente {ClienteId}", clienteId);
                return StatusCode(500, new { error = "No se pudieron obtener las notas de crédito del cliente" });
            }
        }

        [HttpGet("/api/ventas/configuracion-pagos-global")]
        public async Task<IActionResult> ConfiguracionPagosGlobal(CancellationToken cancellationToken = default)
        {
            try
            {
                var configuracion = await _configuracionPagoGlobalQueryService
                    .ObtenerActivaParaVentaAsync(cancellationToken);

                return Ok(MapConfiguracionPagoGlobal(configuracion));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener configuracion global de pagos para venta");
                return StatusCode(500, new { error = "No se pudo obtener la configuracion global de pagos" });
            }
        }

        #endregion

        #region Tarjetas y prevalidación

        [HttpGet]
        public async Task<IActionResult> GetTarjetasActivas()
        {
            try
            {
                var tarjetas = await _configuracionPagoService.GetTarjetasActivasParaVentaAsync();

                var resultado = tarjetas.Select(t => new
                {
                    id = t.Id,
                    nombre = t.Nombre,
                    tipo = t.Tipo,
                    permiteCuotas = t.PermiteCuotas,
                    cantidadMaximaCuotas = t.CantidadMaximaCuotas,
                    tipoCuota = t.TipoCuota,
                    tasaInteres = t.TasaInteres,
                    tieneRecargo = t.TieneRecargo,
                    porcentajeRecargo = t.PorcentajeRecargo
                });

                return Ok(resultado);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener tarjetas activas");
                return StatusCode(500, new { error = "Error al obtener las tarjetas" });
            }
        }

        [HttpGet]
        public async Task<IActionResult> PrevalidarCredito(int clienteId, decimal monto, int? ventaId = null)
        {
            try
            {
                if (clienteId <= 0)
                    return BadRequest(new { error = "Debe seleccionar un cliente válido" });

                if (monto <= 0)
                    return BadRequest(new { error = "El monto debe ser mayor a cero" });

                var resultado = await _validacionVentaService.PrevalidarAsync(clienteId, monto, ventaId);
                return Ok(resultado);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al prevalidar crédito para cliente {ClienteId}", clienteId);
                return StatusCode(500, new { error = "Error interno al validar aptitud crediticia" });
            }
        }

        #endregion

        private static decimal RedondearMoneda(decimal value) =>
            Math.Round(value, 2, MidpointRounding.AwayFromZero);

        private static ConfiguracionPagoGlobalResponse MapConfiguracionPagoGlobal(
            ConfiguracionPagoGlobalResultado configuracion)
        {
            var medios = configuracion.Medios
                .Where(m => m.TipoPago != TipoPago.Tarjeta)
                .Select(m =>
                {
                    var planesGenerales = m.Planes
                        .Where(p => p.EsPlanGeneral)
                        .Select(MapPlan)
                        .ToList();

                    var planesPorTarjeta = m.Planes
                        .Where(p => p.ConfiguracionTarjetaId.HasValue)
                        .GroupBy(p => p.ConfiguracionTarjetaId!.Value)
                        .ToDictionary(g => g.Key, g => g.Select(MapPlan).ToList());

                    return new MedioPagoGlobalResponse
                    {
                        Id = m.Id,
                        TipoPago = m.TipoPago,
                        Nombre = m.NombreVisible,
                        Activo = m.Activo,
                        Observaciones = m.Observaciones,
                        Ajuste = new AjusteMedioPagoGlobalResponse
                        {
                            PermiteDescuento = m.Ajuste.PermiteDescuento,
                            PorcentajeDescuentoMaximo = m.Ajuste.PorcentajeDescuentoMaximo,
                            TieneRecargo = m.Ajuste.TieneRecargo,
                            PorcentajeRecargo = m.Ajuste.PorcentajeRecargo
                        },
                        Tarjetas = m.Tarjetas
                            .Select(t => new TarjetaPagoGlobalResponse
                            {
                                Id = t.Id,
                                Nombre = t.Nombre,
                                TipoTarjeta = t.TipoTarjeta,
                                PlanesEspecificos = planesPorTarjeta.TryGetValue(t.Id, out var planesTarjeta)
                                    ? planesTarjeta
                                    : Array.Empty<PlanPagoGlobalResponse>()
                            })
                            .ToList(),
                        PlanesGenerales = planesGenerales
                    };
                })
                .ToList();

            return new ConfiguracionPagoGlobalResponse { Medios = medios };
        }

        private static PlanPagoGlobalResponse MapPlan(PlanPagoGlobalConfiguradoDto plan) =>
            new()
            {
                Id = plan.Id,
                CantidadCuotas = plan.CantidadCuotas,
                TipoAjuste = plan.TipoAjuste,
                AjustePorcentaje = plan.AjustePorcentaje,
                Etiqueta = plan.Etiqueta,
                Orden = plan.Orden,
                Observaciones = plan.Observaciones
            };
    }
}
