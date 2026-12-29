using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Implementación del servicio de validación unificada para ventas con crédito personal.
    /// Integra el servicio de aptitud crediticia con las validaciones de venta.
    /// </summary>
    public class ValidacionVentaService : IValidacionVentaService
    {
        private readonly AppDbContext _context;
        private readonly IClienteAptitudService _aptitudService;
        private readonly ISituacionCrediticiaBcraService _bcraService;
        private readonly ILogger<ValidacionVentaService> _logger;

        public ValidacionVentaService(
            AppDbContext context,
            IClienteAptitudService aptitudService,
            ISituacionCrediticiaBcraService bcraService,
            ILogger<ValidacionVentaService> logger,
            TheBuryProject.Services.Moneda.ICotizacionDeudaProvider? cotizaciones = null)
        {
            _context = context;
            _aptitudService = aptitudService;
            _bcraService = bcraService;
            _logger = logger;
            _cotizaciones = cotizaciones;
        }

        private readonly TheBuryProject.Services.Moneda.ICotizacionDeudaProvider? _cotizaciones;

        /// <summary>Saldo del crédito (el cupo que ocupa) en pesos: para dólares, el equivalente a la cotización del día (C-10).</summary>
        private async Task<decimal> SaldoEnPesosAsync(Credito credito)
        {
            decimal? cotizacionDelDia = null;
            if (credito.Modalidad == ModalidadCredito.Dolares && _cotizaciones != null)
                cotizacionDelDia = (await _cotizaciones.ObtenerAsync())?.Compra;

            return TheBuryProject.Services.Moneda.ValuacionDeuda.SaldoCreditoEnPesos(
                credito.Modalidad, credito.SaldoPendiente, credito.SaldoPendienteUsd, cotizacionDelDia, credito.TipoCambioOrigen);
        }

        #region Prevalidación (E1 - Solo lectura, no persiste)

        /// <inheritdoc />
        public Task<PrevalidacionResultViewModel> PrevalidarAsync(int clienteId, decimal monto)
            => PrevalidarAsync(clienteId, monto, ventaId: null);

        /// <inheritdoc />
        public async Task<PrevalidacionResultViewModel> PrevalidarAsync(int clienteId, decimal monto, int? ventaId)
        {
            _logger.LogInformation(
                "Iniciando prevalidación para cliente {ClienteId}, monto {Monto}",
                clienteId, monto);

            try
            {
                // Usar evaluación unificada
                var saldoPropio = await ObtenerSaldoCreditoPropioAsync(clienteId, ventaId);
                var evaluacion = await EvaluarCreditoUnificadoAsync(clienteId, monto, null, saldoPropio);

                // Mapear a PrevalidacionResultViewModel
                var resultado = MapearAPrevalidacion(evaluacion);

                _logger.LogInformation(
                    "Prevalidación completada para cliente {ClienteId}: {Resultado}",
                    clienteId, resultado.Resultado);

                return resultado;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en prevalidación para cliente {ClienteId}", clienteId);

                return new PrevalidacionResultViewModel
                {
                    ClienteId = clienteId,
                    MontoSolicitado = monto,
                    Timestamp = DateTime.UtcNow,
                    Resultado = ResultadoPrevalidacion.NoViable,
                    Motivos = new List<MotivoPrevalidacion>
                    {
                        new()
                        {
                            Categoria = CategoriaMotivo.Configuracion,
                            Descripcion = "Error al evaluar aptitud crediticia",
                            EsBloqueante = true
                        }
                    }
                };
            }
        }

        #endregion

        #region Validación de Venta

        public async Task<ValidacionVentaResult> ValidarVentaCreditoPersonalAsync(
            int clienteId,
            decimal montoVenta,
            int? creditoId = null)
        {
            // Usar evaluación unificada
            var evaluacion = await EvaluarCreditoUnificadoAsync(clienteId, montoVenta, creditoId);

            // Mapear a ValidacionVentaResult
            return MapearAValidacionVenta(evaluacion);
        }

        /// <inheritdoc />
        public async Task<ValidacionVentaResult> EvaluarVentaCreditoPersonalSinActualizarAsync(int clienteId, decimal montoVenta)
        {
            // Mismas reglas, sin el refresco BCRA/Veraz: un GET de consulta no sale a la red ni escribe la situación del cliente.
            var evaluacion = await EvaluarCreditoUnificadoAsync(clienteId, montoVenta, refrescarBcra: false);
            return MapearAValidacionVenta(evaluacion);
        }

        #endregion

        #region Evaluación Unificada (Core)

        /// <summary>
        /// Evaluación unificada de crédito que puede mapearse a cualquier ViewModel de resultado.
        /// </summary>
        private async Task<EvaluacionCrediticiaIntermedia> EvaluarCreditoUnificadoAsync(
            int clienteId,
            decimal monto,
            int? creditoId = null,
            decimal saldoPropioExcluido = 0m,
            bool refrescarBcra = true)
        {
            var evaluacion = new EvaluacionCrediticiaIntermedia
            {
                ClienteId = clienteId,
                MontoSolicitado = monto
            };

            // 1. Refrescar BCRA/Veraz (con caché) para que la aptitud evalúe con el
            // dato más reciente disponible en esta misma operación. La vista previa de solo lectura
            // (EvaluarVentaCreditoPersonalSinActualizarAsync) lo omite y usa la última situación guardada.
            if (refrescarBcra)
                await RefrescarBcraAntesDeEvaluarCreditoAsync(clienteId);

            // 2. Evaluar aptitud crediticia del cliente
            var aptitud = await _aptitudService.EvaluarAptitudSinGuardarAsync(clienteId);

            // 3. Poblar datos básicos
            PoblarDatosBasicos(evaluacion, aptitud);

            // 3b. El crédito propio de la venta que se está editando ya figura como "utilizado" (existe en
            // PendienteConfiguracion/Configurado antes de confirmar): se excluye para no descontarlo dos veces
            // (misma regla que VentaService al confirmar). Se recalcula con el clamp a 0 sobre el límite.
            if (saldoPropioExcluido > 0m && evaluacion.LimiteCredito.HasValue && evaluacion.LimiteCredito.Value > 0m)
            {
                evaluacion.CreditoUtilizado = Math.Max(0m, evaluacion.CreditoUtilizado - saldoPropioExcluido);
                evaluacion.CupoDisponible = Math.Max(0m, evaluacion.LimiteCredito.Value - evaluacion.CreditoUtilizado);
            }

            // 4. Evaluar según estado de aptitud. En edición (crédito propio excluido) un NoApto cuyo ÚNICO bloqueo es el cupo
            // (el cálculo de aptitud cuenta el crédito propio como usado) no es definitivo: igual que al confirmar
            // (ValidarSinCupoAsync), el cupo se reevalúa abajo sin el crédito propio.
            var bloqueos = aptitud.Detalles.Where(d => d.EsBloqueo).ToList();
            if (saldoPropioExcluido > 0m
                && aptitud.ConfiguracionCompleta
                && aptitud.Estado == EstadoCrediticioCliente.NoApto
                && bloqueos.Count > 0
                && bloqueos.All(d => d.Categoria == "Cupo"))
            {
                evaluacion.Resultado = ResultadoPrevalidacion.Aprobable;
            }
            else
            {
                EvaluarSegunEstadoAptitud(evaluacion, aptitud);
            }

            // 4b. D-02: referencias verificadas insuficientes. Es razón de autorización, nunca bloqueo: si el resultado ya es
            // NoViable (mora, BCRA, cupo, documentación) se informa pero NO lo levanta; si era Aprobable (incluida la
            // rama de edición que reevalúa el cupo) pasa a RequiereAutorizacion.
            if (aptitud.ConfiguracionCompleta
                && aptitud.Referencias.Evaluada
                && !aptitud.Referencias.Cumple
                && !evaluacion.Problemas.Any(p => p.Categoria == CategoriaMotivo.Referencias))
            {
                var problemaReferencias = new ProblemaCredito();
                AplicarProblemaReferencias(problemaReferencias, clienteId, aptitud.Referencias.Mensaje);
                evaluacion.Problemas.Add(problemaReferencias);

                if (evaluacion.Resultado == ResultadoPrevalidacion.Aprobable)
                {
                    evaluacion.Resultado = ResultadoPrevalidacion.RequiereAutorizacion;
                }
            }

            // 5. Verificar cupo para el monto específico (si no es NoViable)
            if (!evaluacion.EsNoViable)
            {
                await VerificarCupoUnificado(evaluacion, clienteId, monto, creditoId, saldoPropioExcluido);
            }

            return evaluacion;
        }

        /// <summary>
        /// Saldo pendiente del crédito propio de la venta en edición (0 si no hay venta, no es del cliente o el
        /// crédito ya está finalizado/rechazado/cancelado). Solo lectura.
        /// </summary>
        private async Task<decimal> ObtenerSaldoCreditoPropioAsync(int clienteId, int? ventaId)
        {
            if (ventaId is null or <= 0)
                return 0m;

            // Solo una venta editable (aún sin confirmar) de crédito personal del mismo cliente: la deuda de una venta ya
            // confirmada/facturada/entregada es deuda real y no se descuenta.
            var credito = await _context.Ventas
                .ConCreditosEnDolares()
                .AsNoTracking()
                .Where(v => v.Id == ventaId.Value && !v.IsDeleted && v.ClienteId == clienteId && v.CreditoId != null
                            && v.TipoPago == TipoPago.CreditoPersonal
                            && (v.Estado == EstadoVenta.Cotizacion || v.Estado == EstadoVenta.Presupuesto
                                || v.Estado == EstadoVenta.PendienteRequisitos || v.Estado == EstadoVenta.PendienteFinanciacion))
                .Select(v => v.Credito)
                .FirstOrDefaultAsync();

            if (credito == null || credito.IsDeleted || credito.ClienteId != clienteId
                || credito.Estado is EstadoCredito.Finalizado or EstadoCredito.Rechazado or EstadoCredito.Cancelado)
                return 0m;

            var saldo = await SaldoEnPesosAsync(credito);
            return saldo <= 0m ? 0m : saldo;
        }

        /// <summary>
        /// Refresca la situación BCRA/Veraz del cliente (con caché) antes de evaluar
        /// aptitud, para que la clasificación (FASE 4B) use el dato más reciente
        /// disponible en la misma operación de venta.
        /// </summary>
        private async Task RefrescarBcraAntesDeEvaluarCreditoAsync(int clienteId)
        {
            // ConsultarYActualizarAsync ya maneja internamente errores de red/timeout/
            // parseo (los persiste como consulta fallida y no relanza), por eso no se
            // envuelve en try/catch acá.
            await _bcraService.ConsultarYActualizarAsync(clienteId);
        }

        private void PoblarDatosBasicos(
            EvaluacionCrediticiaIntermedia evaluacion,
            AptitudCrediticiaViewModel aptitud)
        {
            // Estado de aptitud
            evaluacion.EstadoAptitud = aptitud.Estado;
            
            // Documentación
            if (aptitud.Documentacion != null)
            {
                evaluacion.DocumentacionCompleta = aptitud.Documentacion.Completa;
                evaluacion.DocumentosFaltantes = aptitud.Documentacion.DocumentosFaltantes ?? new List<string>();
                evaluacion.DocumentosVencidos = aptitud.Documentacion.DocumentosVencidos ?? new List<string>();
            }

            // Cupo
            if (aptitud.Cupo != null)
            {
                evaluacion.LimiteCredito = aptitud.Cupo.LimiteCredito;
                evaluacion.CupoDisponible = aptitud.Cupo.CupoDisponible;
                evaluacion.CreditoUtilizado = aptitud.Cupo.CreditoUtilizado;
            }

            // Mora
            if (aptitud.Mora != null)
            {
                evaluacion.TieneMora = aptitud.Mora.TieneMora;
                evaluacion.DiasMora = aptitud.Mora.DiasMaximoMora;
                evaluacion.MontoMora = aptitud.Mora.MontoTotalMora;
            }
        }

        private void EvaluarSegunEstadoAptitud(
            EvaluacionCrediticiaIntermedia evaluacion,
            AptitudCrediticiaViewModel aptitud)
        {
            // Verificar configuración del sistema
            if (!aptitud.ConfiguracionCompleta)
            {
                evaluacion.Resultado = ResultadoPrevalidacion.NoViable;
                evaluacion.Problemas.Add(new ProblemaCredito
                {
                    Categoria = CategoriaMotivo.Configuracion,
                    Titulo = "Configuración del sistema",
                    Descripcion = aptitud.AdvertenciaConfiguracion ?? "Sistema de crédito no configurado",
                    AccionSugerida = "Contactar al administrador",
                    EsBloqueante = true,
                    TipoRequisito = TipoRequisitoPendiente.SinEvaluacionCrediticia
                });
                return;
            }

            switch (aptitud.Estado)
            {
                case EstadoCrediticioCliente.NoEvaluado:
                    EvaluarClienteNoEvaluadoUnificado(evaluacion, aptitud);
                    break;

                case EstadoCrediticioCliente.NoApto:
                    EvaluarClienteNoAptoUnificado(evaluacion, aptitud);
                    break;

                case EstadoCrediticioCliente.RequiereAutorizacion:
                    EvaluarClienteRequiereAutorizacionUnificado(evaluacion, aptitud);
                    break;

                case EstadoCrediticioCliente.Apto:
                    evaluacion.Resultado = ResultadoPrevalidacion.Aprobable;
                    break;
            }
        }

        private void EvaluarClienteNoEvaluadoUnificado(
            EvaluacionCrediticiaIntermedia evaluacion,
            AptitudCrediticiaViewModel aptitud)
        {
            evaluacion.Resultado = ResultadoPrevalidacion.NoViable;

            // Analizar qué falta para estar evaluado
            if (aptitud.Documentacion != null && !aptitud.Documentacion.Completa)
            {
                var faltantes = string.Join(", ", aptitud.Documentacion.DocumentosFaltantes);
                evaluacion.Problemas.Add(new ProblemaCredito
                {
                    Categoria = CategoriaMotivo.Documentacion,
                    Titulo = "Documentación incompleta",
                    Descripcion = $"Documentación faltante: {faltantes}",
                    AccionSugerida = "Cargar documentación obligatoria",
                    UrlAccion = $"/DocumentoCliente/Index?clienteId={evaluacion.ClienteId}",
                    EsBloqueante = true,
                    TipoRequisito = TipoRequisitoPendiente.DocumentacionFaltante
                });
            }

            if (aptitud.Cupo != null && !aptitud.Cupo.TieneCupoAsignado)
            {
                var descripcionCupo = string.IsNullOrWhiteSpace(aptitud.Cupo.Mensaje)
                    ? "No hay límite de crédito configurado para el puntaje del cliente."
                    : aptitud.Cupo.Mensaje;

                evaluacion.Problemas.Add(new ProblemaCredito
                {
                    Categoria = CategoriaMotivo.Cupo,
                    Titulo = "Sin límite de crédito por puntaje",
                    Descripcion = descripcionCupo,
                    AccionSugerida = "Configurar límite por puntaje desde Clientes > Límites por Puntaje",
                    UrlAccion = $"/Cliente/Details/{evaluacion.ClienteId}",
                    EsBloqueante = true,
                    TipoRequisito = TipoRequisitoPendiente.SinLimiteCredito
                });
            }

            // Si no hay problemas específicos, agregar uno genérico
            if (!evaluacion.Problemas.Any())
            {
                evaluacion.Problemas.Add(new ProblemaCredito
                {
                    Categoria = CategoriaMotivo.EstadoCliente,
                    Titulo = "Cliente sin evaluar",
                    Descripcion = "El cliente no ha sido evaluado crediticiamente.",
                    AccionSugerida = "Completar evaluación del cliente",
                    UrlAccion = $"/Cliente/Details/{evaluacion.ClienteId}",
                    EsBloqueante = true,
                    TipoRequisito = TipoRequisitoPendiente.SinEvaluacionCrediticia
                });
            }
        }

        private void EvaluarClienteNoAptoUnificado(
            EvaluacionCrediticiaIntermedia evaluacion,
            AptitudCrediticiaViewModel aptitud)
        {
            evaluacion.Resultado = ResultadoPrevalidacion.NoViable;

            // Analizar los detalles para determinar qué bloquea
            foreach (var detalle in aptitud.Detalles.Where(d => d.EsBloqueo))
            {
                var problema = new ProblemaCredito
                {
                    Descripcion = detalle.Descripcion,
                    EsBloqueante = true
                };

                switch (detalle.Categoria)
                {
                    case "Documentación":
                        problema.Categoria = CategoriaMotivo.Documentacion;
                        problema.Titulo = "Documentación";
                        problema.AccionSugerida = "Actualizar documentación";
                        problema.UrlAccion = $"/DocumentoCliente/Index?clienteId={evaluacion.ClienteId}";
                        problema.TipoRequisito = TipoRequisitoPendiente.DocumentacionFaltante;
                        break;

                    case "Cupo":
                        problema.Categoria = CategoriaMotivo.Cupo;
                        problema.Titulo = "Cupo";
                        problema.AccionSugerida = "Configurar o actualizar límites por puntaje";
                        problema.UrlAccion = $"/Cliente/Details/{evaluacion.ClienteId}";
                        problema.TipoRequisito = TipoRequisitoPendiente.SinLimiteCredito;
                        break;

                    case "Mora":
                        problema.Categoria = CategoriaMotivo.Mora;
                        problema.Titulo = "Mora activa";
                        problema.AccionSugerida = "Regularizar mora antes de continuar";
                        // A la ficha del cliente, que puede abrir todo el que vende: la ficha de mora le responde
                        // «Acceso denegado» al Vendedor. Desde la ficha, quien gestiona la mora llega a la suya.
                        problema.UrlAccion = $"/Cliente/Details/{evaluacion.ClienteId}";
                        problema.TipoRequisito = TipoRequisitoPendiente.ClienteNoApto;
                        break;

                    default:
                        problema.Categoria = CategoriaMotivo.EstadoCliente;
                        problema.Titulo = "Estado del cliente";
                        problema.TipoRequisito = TipoRequisitoPendiente.ClienteNoApto;
                        break;
                }

                evaluacion.Problemas.Add(problema);
            }

            // Si no hay detalles específicos, usar el motivo general
            if (!evaluacion.Problemas.Any())
            {
                evaluacion.Problemas.Add(new ProblemaCredito
                {
                    Categoria = CategoriaMotivo.EstadoCliente,
                    Titulo = "Cliente no apto",
                    Descripcion = aptitud.Motivo ?? "Cliente no apto para crédito",
                    AccionSugerida = "Revisar estado del cliente",
                    UrlAccion = $"/Cliente/Details/{evaluacion.ClienteId}",
                    EsBloqueante = true,
                    TipoRequisito = TipoRequisitoPendiente.ClienteNoApto
                });
            }

            // PUN-ML10-D (regla 3): capital NoApto (u otra causa bloqueante) + punitorio aplicado
            // pendiente — el punitorio nunca es la causa del bloqueo (ClienteAptitudService ya lo
            // marca EsBloqueo=false, PUN-ML10-C regla 4), pero se informa como deuda adicional sin
            // duplicar bloqueo ni autorización: el resultado ya quedó NoViable arriba y este motivo
            // se agrega sólo como razón informativa adicional.
            // Mismo criterio para la mora NO bloqueante: si la causa bloqueante se exceptúa (documentación/cupo), la mora sigue
            // siendo una razón que necesita su propia autorización; no puede perderse por estar el cliente NoApto por otra causa.
            foreach (var detalle in aptitud.Detalles.Where(d => !d.EsBloqueo && d.Categoria == "Mora"))
            {
                evaluacion.Problemas.Add(new ProblemaCredito
                {
                    Categoria = CategoriaMotivo.Mora,
                    Titulo = "Mora no bloqueante",
                    Descripcion = detalle.Descripcion,
                    AccionSugerida = "Supervisor debe autorizar venta",
                    DetalleAdicional = detalle.Descripcion,
                    EsBloqueante = false,
                    TipoRazon = TipoRazonAutorizacion.MoraActiva,
                    DiasAsociado = aptitud.Mora?.DiasMaximoMora,
                    ValorAsociado = aptitud.Mora?.DiasMaximoMora,
                    Unidad = UnidadValorAsociado.Dias
                });
            }

            foreach (var detalle in aptitud.Detalles.Where(d => !d.EsBloqueo && d.Categoria == "Punitorio"))
            {
                evaluacion.Problemas.Add(new ProblemaCredito
                {
                    Categoria = CategoriaMotivo.Punitorio,
                    Titulo = "Punitorio aplicado pendiente",
                    Descripcion = detalle.Descripcion,
                    AccionSugerida = "Deuda adicional; no bloquea por sí sola",
                    DetalleAdicional = detalle.Descripcion,
                    EsBloqueante = false,
                    TipoRazon = TipoRazonAutorizacion.Punitorio,
                    // PUN-ML10-F: monto real del punitorio aplicado pendiente (nunca días,
                    // nunca $0 espurio — este bloque sólo corre cuando TienePunitorioAplicadoPendiente).
                    MontoAsociado = aptitud.Mora?.MontoPunitorioAplicadoPendiente,
                    ValorAsociado = aptitud.Mora?.MontoPunitorioAplicadoPendiente,
                    Unidad = UnidadValorAsociado.Monto
                });
            }
        }

        /// <summary>
        /// D-02: describe el faltante de referencias como razón de autorización (nunca como bloqueo). La autoridad es
        /// <c>ClienteAptitudService</c>; acá sólo se traduce a la presentación de crédito.
        /// </summary>
        private const string DetalleExcepcionReferencias =
            "La autoriza un segundo usuario con permiso de autorizar ventas y vale solo para esta venta";

        private static void AplicarProblemaReferencias(ProblemaCredito problema, int clienteId, string descripcion)
        {
            problema.Categoria = CategoriaMotivo.Referencias;
            problema.Titulo = "Referencias verificadas insuficientes";
            problema.Descripcion = descripcion;
            problema.AccionSugerida = "Verificar las referencias del cliente o pedir la autorización de un segundo usuario con permiso de autorizar ventas";
            problema.UrlAccion = $"/Cliente/Details/{clienteId}#referencias-card";
            problema.DetalleAdicional = DetalleExcepcionReferencias;
            problema.EsBloqueante = false;
            problema.TipoRazon = TipoRazonAutorizacion.ReferenciasInsuficientes;
        }

        private void EvaluarClienteRequiereAutorizacionUnificado(
            EvaluacionCrediticiaIntermedia evaluacion,
            AptitudCrediticiaViewModel aptitud)
        {
            evaluacion.Resultado = ResultadoPrevalidacion.RequiereAutorizacion;

            // Analizar razones de por qué requiere autorización
            foreach (var detalle in aptitud.Detalles.Where(d => !d.EsBloqueo))
            {
                var problema = new ProblemaCredito
                {
                    Descripcion = detalle.Descripcion,
                    EsBloqueante = false
                };

                switch (detalle.Categoria)
                {
                    case "Mora":
                        problema.Categoria = CategoriaMotivo.Mora;
                        problema.Titulo = "Mora no bloqueante";
                        problema.AccionSugerida = "Supervisor debe autorizar venta";
                        problema.DetalleAdicional = detalle.Descripcion; // Incluye "mora" y días
                        problema.TipoRazon = TipoRazonAutorizacion.MoraActiva;
                        // Convención de Mora: el valor asociado es días de atraso (nunca dinero).
                        problema.DiasAsociado = aptitud.Mora?.DiasMaximoMora;
                        problema.ValorAsociado = aptitud.Mora?.DiasMaximoMora;
                        problema.Unidad = UnidadValorAsociado.Dias;
                        break;

                    // PUN-ML10-D: punitorio aplicado pendiente sin mora de capital bloqueante —
                    // motivo específico, nunca el genérico "Requiere revisión" (regla 3 de PUN-ML10-D).
                    // PUN-ML10-F: el valor asociado es el MONTO real del punitorio pendiente, nunca
                    // días de mora de capital (bug corregido — antes reutilizaba DiasMaximoMora acá
                    // y mostraba "Monto: $0,00" cuando no había mora de capital).
                    case "Punitorio":
                        problema.Categoria = CategoriaMotivo.Punitorio;
                        problema.Titulo = "Punitorio aplicado pendiente";
                        problema.AccionSugerida = "Supervisor debe autorizar venta";
                        problema.DetalleAdicional = detalle.Descripcion;
                        problema.TipoRazon = TipoRazonAutorizacion.Punitorio;
                        problema.MontoAsociado = aptitud.Mora?.MontoPunitorioAplicadoPendiente;
                        problema.ValorAsociado = aptitud.Mora?.MontoPunitorioAplicadoPendiente;
                        problema.Unidad = UnidadValorAsociado.Monto;
                        break;

                    case "Referencias":
                        AplicarProblemaReferencias(problema, evaluacion.ClienteId, detalle.Descripcion);
                        break;

                    default:
                        problema.Categoria = CategoriaMotivo.EstadoCliente;
                        problema.Titulo = "Requiere revisión";
                        problema.TipoRazon = TipoRazonAutorizacion.ClienteRequiereAutorizacion;
                        break;
                }

                evaluacion.Problemas.Add(problema);
            }

            // Si no hay detalles específicos, agregar razón genérica
            if (!evaluacion.Problemas.Any())
            {
                evaluacion.Problemas.Add(new ProblemaCredito
                {
                    Categoria = CategoriaMotivo.EstadoCliente,
                    Titulo = "Requiere autorización",
                    Descripcion = aptitud.Motivo ?? "Cliente requiere autorización para crédito",
                    AccionSugerida = "La venta requerirá aprobación de un supervisor",
                    EsBloqueante = false,
                    TipoRazon = TipoRazonAutorizacion.ClienteRequiereAutorizacion
                });
            }
        }

        private async Task VerificarCupoUnificado(
            EvaluacionCrediticiaIntermedia evaluacion,
            int clienteId,
            decimal monto,
            int? creditoId,
            decimal saldoPropioExcluido = 0m)
        {
            // Si se especifica un crédito, verificar contra ese crédito específico
            if (creditoId.HasValue)
            {
                var credito = await _context.Creditos
                    .ConCreditosEnDolares()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == creditoId.Value && c.ClienteId == clienteId && !c.IsDeleted);

                // FIN-S-002 (A1): un crédito ajeno se trata como inexistente (no revela su existencia
                // ni permite evaluar el cupo contra el saldo de otro cliente).
                if (credito == null)
                {
                    evaluacion.Resultado = ResultadoPrevalidacion.NoViable;
                    evaluacion.Problemas.Add(new ProblemaCredito
                    {
                        Categoria = CategoriaMotivo.EstadoCliente,
                        Titulo = "Crédito no encontrado",
                        Descripcion = "El crédito especificado no existe o fue eliminado",
                        EsBloqueante = true,
                        TipoRequisito = TipoRequisitoPendiente.SinCreditoAprobado
                    });
                    return;
                }

                if (credito.Estado != EstadoCredito.Activo && credito.Estado != EstadoCredito.Aprobado)
                {
                    evaluacion.Resultado = ResultadoPrevalidacion.NoViable;
                    evaluacion.Problemas.Add(new ProblemaCredito
                    {
                        Categoria = CategoriaMotivo.EstadoCliente,
                        Titulo = "Crédito no activo",
                        Descripcion = $"El crédito no está activo (estado: {credito.Estado})",
                        EsBloqueante = true,
                        TipoRequisito = TipoRequisitoPendiente.SinCreditoAprobado
                    });
                    return;
                }

                var disponibleEnPesos = await SaldoEnPesosAsync(credito);
                if (monto > disponibleEnPesos)
                {
                    evaluacion.Resultado = ResultadoPrevalidacion.NoViable;
                    evaluacion.Problemas.Add(new ProblemaCredito
                    {
                        Categoria = CategoriaMotivo.Cupo,
                        Titulo = "Excede crédito disponible",
                        Descripcion = $"Excede el crédito disponible por puntaje. Disponible: {disponibleEnPesos:C2}. Ajuste el monto, cambie método de pago o actualice puntaje/límites.",
                        AccionSugerida = "Ajustar monto, cambiar método de pago o actualizar puntaje/límites",
                        ValorAsociado = monto,
                        ValorLimite = disponibleEnPesos,
                        EsBloqueante = true,
                        TipoRequisito = TipoRequisitoPendiente.ClienteNoApto
                    });
                }
                return;
            }

            // Verificar contra el cupo general del cliente
            // Con crédito propio excluido, el disponible ya se recalculó sobre el límite (ver EvaluarCreditoUnificadoAsync).
            var cupoDisponible = await _aptitudService.GetCupoDisponibleAsync(clienteId, saldoPropioExcluido);
            evaluacion.CupoDisponible = cupoDisponible;

            if (monto > cupoDisponible)
            {
                // Si ya es NoViable, no cambiar
                if (evaluacion.Resultado == ResultadoPrevalidacion.NoViable)
                    return;

                var limiteCredito = evaluacion.LimiteCredito;
                if (!await ValidaLimiteCreditoAsync())
                {
                    // R-D1 (decisión del propietario, 2026-12-15): con la validación del límite desactivada la aptitud no
                    // leyó el límite. Sin límite configurado (el cupo del puntaje del cliente está desactivado y el cliente
                    // no tiene un límite propio) se opera sin límite. Un límite configurado se sigue controlando: uno mayor a
                    // $0 contra el disponible y uno de $0 como el cierre del crédito (decisión 2026-11-22), igual que con la
                    // casilla activada. Si el límite no se puede calcular, también se rechaza como antes de R-D1.
                    var limite = await ResolverLimiteConfiguradoAsync(clienteId);
                    if (limite.SinConfigurar)
                        return;
                    if (limite.Valor is decimal valor)
                        limiteCredito = valor;
                }

                // Verificar si hay cupo asignado (limite o cupo > 0)
                var tieneCupoAsignado = (limiteCredito.HasValue && limiteCredito.Value > 0)
                                       || cupoDisponible > 0;
                
                // Si excede cupo pero hay cupo asignado, requiere autorización
                if (tieneCupoAsignado)
                {
                    evaluacion.Resultado = ResultadoPrevalidacion.NoViable;
                    evaluacion.Problemas.Add(new ProblemaCredito
                    {
                        Categoria = CategoriaMotivo.Cupo,
                        Titulo = "Excede crédito disponible",
                        Descripcion = $"Excede el crédito disponible por puntaje. Disponible: {cupoDisponible:C2}. Ajuste el monto, cambie método de pago o actualice puntaje/límites.",
                        AccionSugerida = "Ajustar monto, cambiar método de pago o actualizar puntaje/límites",
                        ValorAsociado = monto,
                        ValorLimite = cupoDisponible,
                        EsBloqueante = true,
                        TipoRequisito = TipoRequisitoPendiente.ClienteNoApto
                    });
                }
                else
                {
                    // Sin cupo asignado, es bloqueante
                    evaluacion.Resultado = ResultadoPrevalidacion.NoViable;
                    evaluacion.Problemas.Add(new ProblemaCredito
                    {
                        Categoria = CategoriaMotivo.Cupo,
                        Titulo = "Sin límite de crédito por puntaje",
                        Descripcion = "No hay límite de crédito configurado para el puntaje del cliente.",
                        AccionSugerida = "Configurar límite por puntaje del cliente",
                        UrlAccion = $"/Cliente/Details/{clienteId}",
                        EsBloqueante = true,
                        TipoRequisito = TipoRequisitoPendiente.SinLimiteCredito
                    });
                }
            }
        }

        /// <summary>
        /// Casilla «Validar límite de crédito» de la configuración de crédito (sin configuración guardada vale el
        /// valor por defecto, validar). Solo lectura: no crea la configuración.
        /// </summary>
        private async Task<bool> ValidaLimiteCreditoAsync()
            => await _context.ConfiguracionesCredito
                .AsNoTracking()
                .OrderByDescending(c => c.Id)
                .Select(c => (bool?)c.ValidarLimiteCredito)
                .FirstOrDefaultAsync() ?? true;

        /// <summary>Límite del cliente con la validación del límite desactivada (R-D1).</summary>
        /// <param name="SinConfigurar">Sin límite configurado: se opera sin límite.</param>
        /// <param name="Valor">El límite configurado ($0 es el cierre del crédito); <c>null</c> si no se puede calcular.</param>
        private readonly record struct LimiteSinValidacion(bool SinConfigurar, decimal? Valor);

        /// <summary>
        /// Límite de crédito configurado para el cliente, con la misma resolución que el cupo real
        /// (<see cref="CreditoDisponibleService.ResolverLimiteAsync"/>). «Sin límite configurado» es solo el caso en que el cupo
        /// del puntaje efectivo del cliente está desactivado en la configuración y el cliente no tiene un límite propio. Un cupo
        /// activo de $0 es un límite configurado (el cierre del crédito). Un puntaje sin fila de cupo, un preset asignado
        /// inactivo o un límite propio sin el cupo que la resolución necesita no se pueden calcular.
        /// </summary>
        private async Task<LimiteSinValidacion> ResolverLimiteConfiguradoAsync(int clienteId)
        {
            var cliente = await _context.Clientes
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == clienteId && !c.IsDeleted);
            if (cliente == null)
                return new LimiteSinValidacion(false, null);

            var config = await _context.ClientesCreditoConfiguraciones
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.ClienteId == clienteId);

            try
            {
                var resuelto = await CreditoDisponibleService.ResolverLimiteAsync(_context, cliente, config, DateTime.UtcNow);
                return new LimiteSinValidacion(false, resuelto.Limite);
            }
            catch (TheBuryProject.Services.Exceptions.CreditoDisponibleException)
            {
                if (TieneLimitePropio(cliente, config))
                    return new LimiteSinValidacion(false, null);

                var puntaje = PuntajeCreditoEfectivo.Resolver(cliente.PuntajeCliente, config?.NivelCreditoManual);
                var cupoDesactivado = await _context.PuntajesCreditoLimite
                    .AsNoTracking()
                    .AnyAsync(p => p.Puntaje == puntaje && !p.Activo);
                return new LimiteSinValidacion(cupoDesactivado, null);
            }
        }

        /// <summary>
        /// Fuentes de límite del cliente que la resolución canónica aplica además del preset de su puntaje, en el mismo orden:
        /// con puntaje manual solo cuenta ese preset; con configuración, el override (también uno de $0), el preset asignado o
        /// la excepción; sin configuración, el límite manual y el monto máximo personalizado.
        /// </summary>
        private static bool TieneLimitePropio(Cliente cliente, ClienteCreditoConfiguracion? config)
        {
            if (config?.NivelCreditoManual.HasValue == true)
                return false;

            if (config is not null)
                return config.LimiteOverride.HasValue || config.CreditoPresetId.HasValue || config.ExcepcionDelta is > 0m;

            return cliente.LimiteCredito is > 0m || cliente.MontoMaximoPersonalizado is > 0m;
        }

        #endregion

        #region Mappers

        private PrevalidacionResultViewModel MapearAPrevalidacion(EvaluacionCrediticiaIntermedia evaluacion)
        {
            var resultado = new PrevalidacionResultViewModel
            {
                ClienteId = evaluacion.ClienteId,
                MontoSolicitado = evaluacion.MontoSolicitado,
                Resultado = evaluacion.Resultado,
                Timestamp = DateTime.UtcNow,
                LimiteCredito = evaluacion.LimiteCredito,
                CupoDisponible = evaluacion.CupoDisponible,
                CreditoUtilizado = evaluacion.CreditoUtilizado,
                TieneMora = evaluacion.TieneMora,
                DiasMora = evaluacion.DiasMora,
                MontoMora = evaluacion.MontoMora,
                DocumentacionCompleta = evaluacion.DocumentacionCompleta,
                DocumentosFaltantes = evaluacion.DocumentosFaltantes,
                DocumentosVencidos = evaluacion.DocumentosVencidos
            };

            foreach (var problema in evaluacion.Problemas)
            {
                resultado.Motivos.Add(new MotivoPrevalidacion
                {
                    Categoria = problema.Categoria,
                    Titulo = problema.Titulo,
                    Descripcion = problema.Descripcion,
                    AccionSugerida = problema.AccionSugerida,
                    UrlAccion = problema.UrlAccion,
                    EsBloqueante = problema.EsBloqueante,
                    // PUN-ML10-F: valor tipado (nunca mezcla monto/días sin unidad).
                    MontoAsociado = problema.MontoAsociado,
                    DiasAsociado = problema.DiasAsociado,
                    Unidad = problema.Unidad
                });
            }

            return resultado;
        }

        private ValidacionVentaResult MapearAValidacionVenta(EvaluacionCrediticiaIntermedia evaluacion)
        {
            var resultado = new ValidacionVentaResult
            {
                NoViable = evaluacion.EsNoViable,
                RequiereAutorizacion = evaluacion.RequiereAutorizacion,
                PendienteRequisitos = evaluacion.EsNoViable,
                EstadoAptitud = evaluacion.EstadoAptitud
            };

            foreach (var problema in evaluacion.Problemas)
            {
                if (problema.EsBloqueante)
                {
                    resultado.RequisitosPendientes.Add(new RequisitoPendiente
                    {
                        Tipo = problema.TipoRequisito ?? TipoRequisitoPendiente.ClienteNoApto,
                        Descripcion = problema.Descripcion,
                        AccionRequerida = problema.AccionSugerida,
                        UrlAccion = problema.UrlAccion
                    });
                }
                else
                {
                    resultado.RazonesAutorizacion.Add(new RazonAutorizacion
                    {
                        Tipo = problema.TipoRazon ?? TipoRazonAutorizacion.ClienteRequiereAutorizacion,
                        Descripcion = problema.Descripcion,
                        DetalleAdicional = problema.DetalleAdicional ?? problema.AccionSugerida,
                        ValorAsociado = problema.ValorAsociado,
                        ValorLimite = problema.ValorLimite,
                        // PUN-ML10-F: valor tipado (nunca mezcla monto/días sin unidad).
                        MontoAsociado = problema.MontoAsociado,
                        DiasAsociado = problema.DiasAsociado,
                        Unidad = problema.Unidad
                    });
                }
            }

            return resultado;
        }

        #endregion

        #region Otros Métodos Públicos

        public async Task<ValidacionVentaResult> ValidarConfirmacionVentaAsync(int ventaId)
        {
            var venta = await _context.Ventas
                .AsNoTracking()
                .Include(v => v.Cliente)
                .FirstOrDefaultAsync(v => v.Id == ventaId && !v.IsDeleted);

            if (venta == null)
            {
                return new ValidacionVentaResult
                {
                    PendienteRequisitos = true,
                    RequisitosPendientes = new List<RequisitoPendiente>
                    {
                        new() { Tipo = TipoRequisitoPendiente.SinCreditoAprobado, Descripcion = "Venta no encontrada" }
                    }
                };
            }

            // Si no es crédito personal, no hay validaciones adicionales
            if (venta.TipoPago != TipoPago.CreditoPersonal)
            {
                return new ValidacionVentaResult(); // Puede proceder
            }

            var clienteId = venta.ClienteId ?? throw new InvalidOperationException("El crédito requiere un cliente registrado.");

            // Si el crédito ya está configurado/generado/activo, la aptitud fue evaluada
            // al configurar. En confirmación sólo corresponde verificar mora y documentación,
            // no volver a bloquear por cupo (que ya fue comprometido en la configuración).
            if (venta.CreditoId.HasValue)
            {
                var credito = await _context.Creditos
                    .ConCreditosEnDolares()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == venta.CreditoId.Value && !c.IsDeleted);

                if (credito != null && (
                    credito.Estado == EstadoCredito.Configurado ||
                    credito.Estado == EstadoCredito.Generado   ||
                    credito.Estado == EstadoCredito.Activo))
                {
                    return await ValidarSinCupoAsync(clienteId);
                }
            }

            return await ValidarVentaCreditoPersonalAsync(clienteId, venta.Total, venta.CreditoId);
        }

        // Evaluación sin cupo: sólo mora bloqueante y documentación.
        // Para el paso de confirmación, donde el cupo ya fue comprometido.
        private async Task<ValidacionVentaResult> ValidarSinCupoAsync(int clienteId)
        {
            var aptitud = await _aptitudService.EvaluarAptitudSinGuardarAsync(clienteId);
            var resultado = new ValidacionVentaResult();

            foreach (var detalle in aptitud.Detalles.Where(d => d.EsBloqueo && d.Categoria != "Cupo"))
            {
                var tipo = detalle.Categoria switch
                {
                    "Documentación" => TipoRequisitoPendiente.DocumentacionFaltante,
                    _               => TipoRequisitoPendiente.ClienteNoApto
                };
                resultado.RequisitosPendientes.Add(new RequisitoPendiente
                {
                    Tipo             = tipo,
                    Descripcion      = detalle.Descripcion,
                    AccionRequerida  = "Revisar"
                });
            }

            if (resultado.RequisitosPendientes.Any())
            {
                resultado.NoViable          = true;
                resultado.PendienteRequisitos = true;
            }

            // Razones de autorización NO bloqueantes vigentes hoy (mora no bloqueante, punitorio pendiente, revisión del cliente):
            // la confirmación debe exigir que cada una tenga su autorización expresa, no solo el estado global de la venta.
            // El cupo no se revalida acá (ya fue comprometido) y las referencias se agregan abajo con su propia razón.
            // Se conservan aunque coexista un bloqueo (p. ej. documentación vencida): una razón vigente nunca se pierde.
            foreach (var detalle in aptitud.Detalles.Where(d => !d.EsBloqueo && d.Categoria != "Cupo" && d.Categoria != "Referencias"))
            {
                var tipo = detalle.Categoria switch
                {
                    "Mora" => TipoRazonAutorizacion.MoraActiva,
                    "Punitorio" => TipoRazonAutorizacion.Punitorio,
                    _ => TipoRazonAutorizacion.ClienteRequiereAutorizacion
                };
                if (resultado.RazonesAutorizacion.Any(r => r.Tipo == tipo))
                {
                    continue;
                }

                resultado.RequiereAutorizacion = true;
                resultado.RazonesAutorizacion.Add(new RazonAutorizacion
                {
                    Tipo = tipo,
                    Descripcion = detalle.Descripcion,
                    DetalleAdicional = detalle.Descripcion
                });
            }

            // D-02: en la confirmación también se revalida el mínimo de referencias (pudieron darse de baja o dejar de
            // estar verificadas desde que se armó la venta). Es razón de autorización, no bloqueo.
            if (aptitud.Referencias.Evaluada && !aptitud.Referencias.Cumple)
            {
                resultado.RequiereAutorizacion = true;
                resultado.RazonesAutorizacion.Add(new RazonAutorizacion
                {
                    Tipo = TipoRazonAutorizacion.ReferenciasInsuficientes,
                    Descripcion = aptitud.Referencias.Mensaje,
                    DetalleAdicional = DetalleExcepcionReferencias
                });
            }

            return resultado;
        }

        #endregion
    }
}
