using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text.Json;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Auditoria;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Implementación del servicio de aptitud crediticia.
    /// Evalúa: documentación completa/no vencida + cupo manual + mora.
    /// </summary>
    public class ClienteAptitudService : IClienteAptitudService
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ClienteAptitudService> _logger;
        private readonly ICreditoDisponibleService _creditoDisponibleService;
        private readonly IGaranteService _garanteService;
        private readonly IRelojComercial _reloj;
        private readonly IPunitorioService _punitorioService;
        private readonly ISeguridadAuditoriaService? _auditoria;

        /// <summary>
        /// Implementación inerte de <see cref="ICurrentUserService"/> usada exclusivamente para el
        /// fallback de <see cref="_punitorioService"/> cuando nadie lo inyecta (mismos tests
        /// preexistentes de <see cref="ClienteAptitudService"/> que tampoco inyectan
        /// <c>IRelojComercial</c>). Segura porque el único método de <c>IPunitorioService</c> que
        /// este servicio invoca — <c>ObtenerPunitorioAplicadoPendientePorCuotasAsync</c> — es de solo
        /// lectura y nunca resuelve actor/permiso (a diferencia de AplicarAsync/AnularAsync).
        /// </summary>
        private sealed class NullCurrentUserService : ICurrentUserService
        {
            public static readonly NullCurrentUserService Instance = new();
            public string GetUsername() => "Sistema";
            public string GetUserId() => "system";
            public bool IsAuthenticated() => false;
            public string? GetEmail() => null;
            public bool IsInRole(string role) => false;
            public bool HasPermission(string modulo, string accion) => false;
            public string? GetIpAddress() => null;
        }

        private readonly ICotizacionDeudaProvider? _cotizaciones;

        public ClienteAptitudService(
            AppDbContext context,
            ILogger<ClienteAptitudService> logger,
            ICreditoDisponibleService creditoDisponibleService,
            IGaranteService garanteService,
            IRelojComercial? reloj = null,
            IPunitorioService? punitorioService = null,
            ISeguridadAuditoriaService? auditoria = null,
            ICotizacionDeudaProvider? cotizaciones = null)
        {
            _auditoria = auditoria;
            _cotizaciones = cotizaciones;
            _context = context;
            _logger = logger;
            _creditoDisponibleService = creditoDisponibleService;
            _garanteService = garanteService;
            // PUN-ML7: fuente única de "hoy" para decidir mora. La inyección obligatoria sería
            // preferible, pero varios tests fuera del alcance de esta corrección construyen este
            // servicio sin pasar reloj — el fallback es inerte en producción (Program.cs registra
            // IRelojComercial como Singleton; DI siempre lo resuelve) y solo se alcanza ahí.
            _reloj = reloj ?? RelojComercial.Sistema;
            // PUN-ML10-C: fuente única del punitorio APLICADO pendiente (deuda distinta de la mora de
            // capital). Mismo patrón de fallback que CreditoService — evita romper los constructores
            // de test preexistentes que no lo inyectan; en producción DI siempre resuelve el real.
            _punitorioService = punitorioService ?? new PunitorioService(
                context, new PunitorioCalculator(), _reloj, NullCurrentUserService.Instance, NullLogger<PunitorioService>.Instance);
        }

        #region Evaluación de Aptitud

        public async Task<AptitudCrediticiaViewModel> EvaluarAptitudAsync(int clienteId, bool guardarResultado = true)
        {
            var resultado = await EvaluarAptitudInternoAsync(clienteId);

            if (guardarResultado)
            {
                await GuardarResultadoEvaluacionAsync(clienteId, resultado);
            }

            return resultado;
        }

        public async Task<AptitudCrediticiaViewModel> EvaluarAptitudSinGuardarAsync(int clienteId)
        {
            return await EvaluarAptitudInternoAsync(clienteId);
        }

        private async Task<AptitudCrediticiaViewModel> EvaluarAptitudInternoAsync(int clienteId)
        {
            var resultado = new AptitudCrediticiaViewModel
            {
                FechaEvaluacion = DateTime.UtcNow
            };

            // Obtener configuración
            var config = await GetConfiguracionAsync();
            var (configCompleta, mensajeConfig) = await VerificarConfiguracionAsync();
            
            if (!configCompleta)
            {
                resultado.ConfiguracionCompleta = false;
                resultado.AdvertenciaConfiguracion = mensajeConfig;
                resultado.Estado = EstadoCrediticioCliente.NoEvaluado;
                return resultado;
            }

            // Ejecutar las evaluaciones
            resultado.Documentacion = await EvaluarDocumentacionInternaAsync(clienteId, config);
            resultado.Cupo = await EvaluarCupoInternoAsync(clienteId, config);
            resultado.Mora = await EvaluarMoraInternaAsync(clienteId, config);
            resultado.Bcra = await EvaluarBcraInternaAsync(clienteId);
            resultado.Referencias = await EvaluarReferenciasInternaAsync(clienteId, config);

            var cliente = await _context.Clientes
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == clienteId && !c.IsDeleted);

            // Consolidar resultado
            DeterminarEstadoFinal(resultado, config, cliente);

            return resultado;
        }

        private static AptitudDetalleItem CrearDetalle(
            string categoria,
            string descripcion,
            bool esBloqueo,
            string icono,
            string color)
        {
            return new AptitudDetalleItem
            {
                Categoria = categoria,
                Descripcion = descripcion,
                EsBloqueo = esBloqueo,
                Icono = icono,
                Color = color
            };
        }

        private static void RegistrarHallazgo(
            List<AptitudDetalleItem> detalles,
            List<string> motivos,
            string motivo,
            string categoria,
            string descripcion,
            bool esBloqueo,
            string icono,
            string color)
        {
            motivos.Add(motivo);
            detalles.Add(CrearDetalle(categoria, descripcion, esBloqueo, icono, color));
        }

        internal static (EstadoCrediticioCliente Estado, string? Motivo) ResolverEstadoFinal(
            bool esNoApto,
            bool requiereAutorizacion,
            List<string> motivos)
        {
            if (esNoApto)
            {
                return (EstadoCrediticioCliente.NoApto, string.Join(". ", motivos));
            }
            else if (requiereAutorizacion)
            {
                return (EstadoCrediticioCliente.RequiereAutorizacion, string.Join(". ", motivos));
            }
            else
            {
                return (EstadoCrediticioCliente.Apto, null);
            }
        }

        /// <summary>
        /// FASE 4D: excepción conservadora para cliente antiguo con buen historial de pago.
        /// No blanquea un mal BCRA, pero evita el bloqueo automático (NoApto) cuando el
        /// comportamiento propio del cliente contradice el riesgo informado por BCRA/Veraz.
        /// </summary>
        private static bool EsClienteAntiguoBuenPagador(Cliente cliente, AptitudMoraDetalle mora)
        {
            return cliente.PuntajeCliente >= 4
                && cliente.AntiguedadDias >= 90
                && cliente.CantidadComprasCliente > 0
                && cliente.CreditosEnTermino >= 1
                && cliente.CreditosConAtraso == 0
                && !mora.TieneMora;
        }

        private void DeterminarEstadoFinal(AptitudCrediticiaViewModel resultado, ConfiguracionCredito config, Cliente? cliente)
        {
            var detalles = new List<AptitudDetalleItem>();
            var esNoApto = false;
            var requiereAutorizacion = false;
            var motivos = new List<string>();

            // Evaluar documentación
            if (config.ValidarDocumentacion && resultado.Documentacion.Evaluada)
            {
                if (!resultado.Documentacion.Completa)
                {
                    esNoApto = true;
                    var faltantes = string.Join(", ", resultado.Documentacion.DocumentosFaltantes);
                    RegistrarHallazgo(detalles, motivos, $"Documentación incompleta: {faltantes}", "Documentación", $"Faltan documentos: {faltantes}", true, "bi-file-earmark-x", "danger");
                }

                if (resultado.Documentacion.TieneVencidos && config.ValidarVencimientoDocumentos)
                {
                    esNoApto = true;
                    var vencidos = string.Join(", ", resultado.Documentacion.DocumentosVencidos);
                    RegistrarHallazgo(detalles, motivos, $"Documentos vencidos: {vencidos}", "Documentación", $"Documentos vencidos: {vencidos}", true, "bi-calendar-x", "danger");
                }
            }

            // Evaluar cupo
            if (config.ValidarLimiteCredito && resultado.Cupo.Evaluado)
            {
                if (!resultado.Cupo.TieneCupoAsignado)
                {
                    esNoApto = true;
                    var motivoCupo = string.IsNullOrWhiteSpace(resultado.Cupo.Mensaje)
                        ? "No hay límite de crédito configurado para el puntaje del cliente"
                        : resultado.Cupo.Mensaje;
                    RegistrarHallazgo(detalles, motivos, motivoCupo, "Cupo", motivoCupo, true, "bi-credit-card-2-front", "danger");
                }
                else if (!resultado.Cupo.CupoSuficiente)
                {
                    esNoApto = true;
                    RegistrarHallazgo(detalles, motivos, $"Cupo insuficiente (disponible: {resultado.Cupo.CupoDisponible:C0})", "Cupo", $"Cupo agotado. Disponible: {resultado.Cupo.CupoDisponible:C0}", true, "bi-wallet2", "danger");
                }
            }

            // Evaluar mora de CAPITAL (predicado canónico, PUN-ML10-C: nunca incluye punitorio)
            if (config.ValidarMora && resultado.Mora.Evaluada && resultado.Mora.TieneMora)
            {
                if (resultado.Mora.EsBloqueante)
                {
                    esNoApto = true;
                    RegistrarHallazgo(detalles, motivos, $"Mora crítica: {resultado.Mora.DiasMaximoMora} días, {resultado.Mora.MontoTotalMora:C0}", "Mora", $"Mora crítica: {resultado.Mora.DiasMaximoMora} días, monto {resultado.Mora.MontoTotalMora:C0}", true, "bi-exclamation-octagon", "danger");
                }
                else if (resultado.Mora.RequiereAutorizacion)
                {
                    requiereAutorizacion = true;
                    motivos.Add($"Tiene mora: {resultado.Mora.DiasMaximoMora} días");
                    detalles.Add(CrearDetalle("Mora", $"Cliente en mora ({resultado.Mora.DiasMaximoMora} días) - Requiere autorización de supervisor", false, "bi-clock-history", "warning"));
                }
            }

            // PUN-ML10-C: punitorio APLICADO pendiente es deuda separada de la mora de capital
            // (regla 1/2/6). Nunca por sí solo produce NoApto (regla 4); si ya hay NoApto por
            // cualquier otra causa (documentación, cupo, mora de capital, BCRA) no lo rebaja ni
            // duplica bloqueo/autorización (regla 5/9) — sólo agrega el motivo informativo. Categoría
            // "Punitorio" (nunca "Mora", regla 10) para que la UI no lo etiquete como mora de capital.
            if (config.ValidarMora && resultado.Mora.Evaluada && resultado.Mora.TienePunitorioAplicadoPendiente)
            {
                if (!esNoApto)
                {
                    requiereAutorizacion = true;
                }

                var cantidadCuotasPunitorio = resultado.Mora.CuotasConPunitorioAplicadoPendiente;
                var motivoPunitorio = $"Punitorio aplicado pendiente: {resultado.Mora.MontoPunitorioAplicadoPendiente:C0} ({cantidadCuotasPunitorio} cuota{(cantidadCuotasPunitorio == 1 ? "" : "s")})";
                motivos.Add(motivoPunitorio);
                detalles.Add(CrearDetalle("Punitorio", motivoPunitorio, false, "bi-cash-coin", "warning"));
            }

            // Evaluar BCRA/Veraz (Central de Deudores). Bloqueo duro independiente de los flags de config:
            // la consulta BCRA/Veraz es obligatoria (sin CUIL/CUIT o sin consulta => no apto).
            if (resultado.Bcra.Evaluada)
            {
                if (resultado.Bcra.EsBloqueante)
                {
                    // Bloqueo por situación BCRA/Veraz >= 3 (no por falta de CUIL/consulta):
                    // el cliente antiguo con buen comportamiento de pago no queda NoApto
                    // automáticamente, sino que se degrada a RequiereAutorizacion.
                    var bcraPorSituacionAlta = resultado.Bcra.ConsultaOk
                        && resultado.Bcra.Situacion.HasValue
                        && resultado.Bcra.Situacion.Value >= 3;

                    if (bcraPorSituacionAlta && cliente != null && EsClienteAntiguoBuenPagador(cliente, resultado.Mora))
                    {
                        requiereAutorizacion = true;
                        var motivoExcepcion = "BCRA/Veraz desfavorable, pero cliente antiguo buen pagador: requiere autorización manual.";
                        motivos.Add(motivoExcepcion);
                        detalles.Add(CrearDetalle("BCRA", motivoExcepcion, false, "bi-bank", "warning"));
                    }
                    else
                    {
                        esNoApto = true;
                        RegistrarHallazgo(detalles, motivos, resultado.Bcra.Mensaje, "BCRA", resultado.Bcra.Mensaje, true, "bi-bank", "danger");
                    }
                }
                else if (resultado.Bcra.RequiereAutorizacion)
                {
                    requiereAutorizacion = true;
                    motivos.Add(resultado.Bcra.Mensaje);
                    detalles.Add(CrearDetalle("BCRA", resultado.Bcra.Mensaje, false, "bi-bank", "warning"));
                }
            }

            // D-02: referencias verificadas insuficientes => requiere la autorización individual de un segundo usuario.
            // No es bloqueo (no suma a NoApto) y no reemplaza ni oculta ningún otro hallazgo: mora, BCRA, cupo y
            // documentación se evalúan arriba con sus propias reglas y siguen bloqueando.
            if (resultado.Referencias.Evaluada && !resultado.Referencias.Cumple)
            {
                requiereAutorizacion = true;
                motivos.Add(resultado.Referencias.Mensaje);
                detalles.Add(CrearDetalle("Referencias", resultado.Referencias.Mensaje, false, "bi-person-lines-fill", "warning"));
            }

            resultado.Detalles = detalles;

            var (estado, motivo) = ResolverEstadoFinal(esNoApto, requiereAutorizacion, motivos);
            resultado.Estado = estado;
            resultado.Motivo = motivo;
        }

        private async Task GuardarResultadoEvaluacionAsync(int clienteId, AptitudCrediticiaViewModel resultado)
        {
            try
            {
                var cliente = await _context.Clientes.FindAsync(clienteId);
                if (cliente == null) return;

                var estadoAnterior = cliente.EstadoCrediticio;

                cliente.EstadoCrediticio = resultado.Estado;
                cliente.MotivoNoApto = resultado.Motivo;
                cliente.FechaUltimaEvaluacion = resultado.FechaEvaluacion;

                await _context.SaveChangesAsync();

                // Log de auditoría si cambió el estado
                if (estadoAnterior != resultado.Estado)
                {
                    _logger.LogInformation(
                        "Cambio de estado crediticio del cliente {ClienteId}: {Anterior} -> {Nuevo}. Motivo: {Motivo}",
                        clienteId, estadoAnterior, resultado.Estado, resultado.Motivo ?? "N/A");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al guardar resultado de evaluación para cliente {ClienteId}", clienteId);
            }
        }

        public async Task<AptitudCrediticiaViewModel?> GetUltimaEvaluacionAsync(int clienteId)
        {
            var cliente = await _context.Clientes
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == clienteId && !c.IsDeleted);

            if (cliente == null || cliente.FechaUltimaEvaluacion == null)
                return null;

            return new AptitudCrediticiaViewModel
            {
                Estado = cliente.EstadoCrediticio,
                Motivo = cliente.MotivoNoApto,
                FechaEvaluacion = cliente.FechaUltimaEvaluacion.Value
            };
        }

        public async Task<(bool EsApto, string? Motivo)> VerificarAptitudParaMontoAsync(int clienteId, decimal monto)
        {
            var evaluacion = await EvaluarAptitudSinGuardarAsync(clienteId);

            if (evaluacion.Estado == EstadoCrediticioCliente.NoApto)
                return (false, evaluacion.Motivo);

            // Verificar si tiene cupo suficiente para el monto específico
            if (evaluacion.Cupo.CupoDisponible < monto)
                return (false, $"Cupo insuficiente. Disponible: {evaluacion.Cupo.CupoDisponible:C0}, Solicitado: {monto:C0}");

            return (evaluacion.Estado == EstadoCrediticioCliente.Apto, null);
        }

        #endregion

        #region Evaluaciones Parciales

        /// <summary>
        /// D-02: cuenta las referencias Verificadas (no dadas de baja) del cliente. Fuente única de la regla; la usan la
        /// aptitud, la prevalidación, la venta, la conversión de cotización y la confirmación.
        /// </summary>
        private async Task<AptitudReferenciasDetalle> EvaluarReferenciasInternaAsync(int clienteId, ConfiguracionCredito config)
        {
            var requeridas = Math.Clamp(config.ReferenciasVerificadasMinimas, 0, ConfiguracionCredito.ReferenciasVerificadasMinimasMaximo);
            if (requeridas == 0)
            {
                return new AptitudReferenciasDetalle { Evaluada = false, Mensaje = "Validación de referencias deshabilitada" };
            }

            var verificadas = await _context.ClienteReferencias
                .AsNoTracking()
                .CountAsync(r => r.ClienteId == clienteId
                                 && !r.IsDeleted
                                 && r.EstadoVerificacion == EstadoVerificacionReferencia.Verificada);

            return new AptitudReferenciasDetalle
            {
                Evaluada = true,
                Requeridas = requeridas,
                Verificadas = verificadas,
                Mensaje = verificadas >= requeridas
                    ? $"Referencias verificadas: {verificadas} de {requeridas} requeridas"
                    : $"Referencias verificadas insuficientes: {verificadas} de {requeridas} requeridas"
            };
        }

        public async Task<AptitudDocumentacionDetalle> EvaluarDocumentacionAsync(int clienteId)
        {
            var config = await GetConfiguracionAsync();
            return await EvaluarDocumentacionInternaAsync(clienteId, config);
        }

        private async Task<AptitudDocumentacionDetalle> EvaluarDocumentacionInternaAsync(int clienteId, ConfiguracionCredito config)
        {
            var resultado = new AptitudDocumentacionDetalle { Evaluada = config.ValidarDocumentacion };

            if (!config.ValidarDocumentacion)
            {
                resultado.Completa = true;
                resultado.Mensaje = "Validación de documentación deshabilitada";
                return resultado;
            }

            // Obtener tipos requeridos
            var tiposRequeridos = ObtenerTiposDocumentoRequeridos(config);

            // Obtener documentos del cliente
            var documentos = await _context.Set<DocumentoCliente>()
                .Where(d => d.ClienteId == clienteId && !d.IsDeleted)
                .ToListAsync();

            var faltantes = new List<string>();
            var vencidos = new List<string>();
            var hoy = _reloj.InicioDiaComercial;
            var diasGracia = config.DiasGraciaVencimientoDocumento ?? 0;

            foreach (var tipo in tiposRequeridos)
            {
                var doc = documentos
                    .Where(d => d.TipoDocumento == tipo && d.Estado == EstadoDocumento.Verificado)
                    .OrderByDescending(d => d.FechaVerificacion)
                    .FirstOrDefault();

                if (doc == null)
                {
                    if (tipo == TipoDocumentoCliente.ReciboSueldo && await TieneGaranteValidoAsync(clienteId))
                    {
                        continue;
                    }

                    faltantes.Add(tipo.ToString());
                }
                else if (config.ValidarVencimientoDocumentos && doc.FechaVencimiento.HasValue)
                {
                    var fechaLimite = doc.FechaVencimiento.Value.AddDays(diasGracia);
                    if (hoy > fechaLimite)
                    {
                        vencidos.Add(tipo.ToString());
                    }
                }
            }

            resultado.DocumentosFaltantes = faltantes;
            resultado.DocumentosVencidos = vencidos;
            resultado.TieneVencidos = vencidos.Count > 0;
            resultado.Completa = faltantes.Count == 0 && vencidos.Count == 0;

            if (resultado.Completa)
            {
                resultado.Mensaje = "Documentación completa y vigente";
            }
            else
            {
                var mensajes = new List<string>();
                if (faltantes.Count > 0) mensajes.Add($"Faltan: {string.Join(", ", faltantes)}");
                if (vencidos.Count > 0) mensajes.Add($"Vencidos: {string.Join(", ", vencidos)}");
                resultado.Mensaje = string.Join(". ", mensajes);
            }

            return resultado;
        }

        /// <summary>
        /// Vía alternativa al recibo de sueldo: un garante actual válido (ObtenerInfoGaranteAsync.EsValido)
        /// cubre el requisito documental de ingresos.
        /// </summary>
        private async Task<bool> TieneGaranteValidoAsync(int clienteId)
        {
            var infoGarante = await _garanteService.ObtenerInfoGaranteAsync(clienteId);
            return infoGarante?.EsValido == true;
        }

        private List<TipoDocumentoCliente> ObtenerTiposDocumentoRequeridos(ConfiguracionCredito config)
        {
            if (string.IsNullOrWhiteSpace(config.TiposDocumentoRequeridos))
                return DropdownConstants.DocumentosClienteRequeridos.ToList();

            try
            {
                return JsonSerializer.Deserialize<List<TipoDocumentoCliente>>(config.TiposDocumentoRequeridos)
                    ?? DropdownConstants.DocumentosClienteRequeridos.ToList();
            }
            catch
            {
                return DropdownConstants.DocumentosClienteRequeridos.ToList();
            }
        }

        public async Task<AptitudCupoDetalle> EvaluarCupoAsync(int clienteId)
        {
            var config = await GetConfiguracionAsync();
            return await EvaluarCupoInternoAsync(clienteId, config);
        }

        private async Task<AptitudCupoDetalle> EvaluarCupoInternoAsync(int clienteId, ConfiguracionCredito config)
        {
            var resultado = new AptitudCupoDetalle { Evaluado = config.ValidarLimiteCredito };

            if (!config.ValidarLimiteCredito)
            {
                resultado.CupoSuficiente = true;
                resultado.Mensaje = "Validación de cupo deshabilitada";
                return resultado;
            }

            var cliente = await _context.Clientes
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == clienteId && !c.IsDeleted);

            if (cliente == null)
            {
                resultado.Mensaje = "Cliente no encontrado";
                return resultado;
            }

            try
            {
                var disponible = await _creditoDisponibleService.CalcularDisponibleAsync(clienteId);
                resultado.LimiteCredito = disponible.Limite;
                resultado.CreditoUtilizado = disponible.SaldoVigente;
                resultado.CupoDisponible = disponible.Disponible;
                resultado.TieneCupoAsignado = disponible.Limite > 0;
                resultado.PorcentajeUtilizado = disponible.Limite > 0
                    ? (disponible.SaldoVigente / disponible.Limite) * 100
                    : 0;
            }
            catch (CreditoDisponibleException ex)
            {
                resultado.LimiteCredito = null;
                resultado.CreditoUtilizado = 0;
                resultado.CupoDisponible = 0;
                resultado.PorcentajeUtilizado = 0;
                resultado.TieneCupoAsignado = false;
                resultado.CupoSuficiente = false;
                resultado.Mensaje = ex.Message;
                return resultado;
            }

            // Verificar porcentaje mínimo si está configurado
            if (config.PorcentajeCupoMinimoRequerido.HasValue)
            {
                var porcentajeDisponible = 100 - resultado.PorcentajeUtilizado;
                resultado.CupoSuficiente = porcentajeDisponible >= config.PorcentajeCupoMinimoRequerido.Value;
            }
            else
            {
                // Si no hay porcentaje mínimo, basta con que tenga algo disponible
                resultado.CupoSuficiente = resultado.CupoDisponible > 0 ||
                    (config.LimiteCreditoMinimo.HasValue && resultado.CupoDisponible >= config.LimiteCreditoMinimo.Value);
            }

            resultado.Mensaje = resultado.CupoSuficiente
                ? $"Cupo disponible: {resultado.CupoDisponible:C0}"
                : $"Cupo insuficiente. Disponible: {resultado.CupoDisponible:C0}";

            return resultado;
        }

        private async Task<AptitudBcraDetalle> EvaluarBcraInternaAsync(int clienteId)
        {
            var cliente = await _context.Clientes
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == clienteId && !c.IsDeleted);

            return ConstruirBcraDetalle(
                // El «00…0» de un CUIL sin cargar se evalúa como una consulta fallida: el crédito requiere autorización, no queda
                // «no apto» (decisión del propietario 2026-12-23: sin CUIL se completa con ceros y la consulta falla).
                CuilHelper.Efectivo(cliente?.TipoDocumento, cliente?.NumeroDocumento, cliente?.CuilCuit) ?? cliente?.CuilCuit,
                cliente?.SituacionCrediticiaBcra,
                cliente?.SituacionCrediticiaConsultaOk,
                cliente?.SituacionCrediticiaDescripcion,
                cliente?.SituacionCrediticiaUltimaConsultaUtc,
                cliente?.SituacionCrediticiaBcraUltimoExito,
                cliente?.SituacionCrediticiaDescripcionUltimoExito,
                cliente?.SituacionCrediticiaUltimoExitoUtc);
        }

        /// <summary>
        /// Clasifica la situación BCRA/Veraz en aptitud. Lógica pura (sin DB) para test directo.
        /// La consulta BCRA/Veraz es obligatoria: sin CUIL/CUIT o sin consulta registrada => bloqueante (NoApto).
        /// Si existe última consulta EXITOSA (situacionUltimoExito/ultimoExitoUtc), la clasificación
        /// se basa en ella aunque el último intento haya fallado (FASE 11C): un error transitorio
        /// no debe hacer perder la última situación BCRA válida conocida. Si el último intento falló
        /// pero hay último éxito, se agrega una advertencia al mensaje sin cambiar la clasificación.
        /// Sin último éxito: consulta intentada pero fallida, o exitosa sin situación informada =>
        /// requiere autorización. Situación 0/1 normal; 2 requiere revisión; >= 3 no apto.
        /// </summary>
        internal static AptitudBcraDetalle ConstruirBcraDetalle(
            string? cuilCuit,
            int? situacion,
            bool? consultaOk,
            string? descripcion,
            DateTime? ultimaConsultaUtc,
            int? situacionUltimoExito = null,
            string? descripcionUltimoExito = null,
            DateTime? ultimoExitoUtc = null)
        {
            var detalle = new AptitudBcraDetalle
            {
                ConsultaOk = consultaOk == true,
                Situacion = situacion,
                Descripcion = descripcion
            };

            if (string.IsNullOrWhiteSpace(cuilCuit))
            {
                detalle.Evaluada = true;
                detalle.EsBloqueante = true;
                detalle.Mensaje = "Falta CUIL/CUIT para consultar BCRA/Veraz";
                return detalle;
            }

            var tieneUltimoExito = ultimoExitoUtc.HasValue && situacionUltimoExito.HasValue;

            if (!ultimaConsultaUtc.HasValue && !tieneUltimoExito)
            {
                detalle.Evaluada = true;
                detalle.EsBloqueante = true;
                detalle.Mensaje = "Falta consulta BCRA/Veraz obligatoria";
                return detalle;
            }

            if (tieneUltimoExito)
            {
                detalle.Evaluada = true;
                detalle.Situacion = situacionUltimoExito;
                detalle.Descripcion = descripcionUltimoExito;

                var situacionValue = situacionUltimoExito!.Value;
                string mensajeBase;
                if (situacionValue <= 1)
                {
                    mensajeBase = $"Situación BCRA {situacionValue}: normal";
                }
                else if (situacionValue == 2)
                {
                    detalle.RequiereAutorizacion = true;
                    mensajeBase = $"Situación BCRA {situacionValue}: requiere revisión";
                }
                else
                {
                    detalle.EsBloqueante = true;
                    mensajeBase = $"Situación BCRA {situacionValue}: riesgo alto / no apto";
                }

                detalle.Mensaje = consultaOk != true
                    ? $"{mensajeBase}. Último intento BCRA falló. Se usa última consulta válida."
                    : mensajeBase;

                return detalle;
            }

            if (consultaOk != true)
            {
                detalle.Evaluada = true;
                detalle.RequiereAutorizacion = true;
                detalle.Mensaje = "No se pudo validar BCRA/Veraz";
                return detalle;
            }

            if (!situacion.HasValue)
            {
                detalle.Evaluada = true;
                detalle.RequiereAutorizacion = true;
                detalle.Mensaje = "Consulta BCRA/Veraz incompleta";
                return detalle;
            }

            detalle.Evaluada = true;

            if (situacion.Value <= 1)
            {
                detalle.Mensaje = $"Situación BCRA {situacion.Value}: normal";
            }
            else if (situacion.Value == 2)
            {
                detalle.RequiereAutorizacion = true;
                detalle.Mensaje = $"Situación BCRA {situacion.Value}: requiere revisión";
            }
            else
            {
                detalle.EsBloqueante = true;
                detalle.Mensaje = $"Situación BCRA {situacion.Value}: riesgo alto / no apto";
            }

            return detalle;
        }

        public async Task<AptitudMoraDetalle> EvaluarMoraAsync(int clienteId)
        {
            var config = await GetConfiguracionAsync();
            return await EvaluarMoraInternaAsync(clienteId, config);
        }

        /// <summary>
        /// PUN-ML10-C: separa dos deudas de naturaleza distinta que antes se mezclaban en un único
        /// monto — mora de CAPITAL (predicado canónico <see cref="EstadoCuotaResolver.EstaEnMoraCapitalDerivado"/>,
        /// nunca lee <c>Cuota.MontoPunitorio</c>) y punitorio APLICADO pendiente de cobro
        /// (<see cref="IPunitorioService.ObtenerPunitorioAplicadoPendientePorCuotasAsync"/>, una sola
        /// consulta batch, cero N+1, nunca punitorio calculado-no-aplicado/pagado/anulado). Ver
        /// <see cref="AptitudMoraDetalle"/> para la semántica exacta de cada campo, incluidas las
        /// propiedades legacy.
        /// </summary>
        private async Task<AptitudMoraDetalle> EvaluarMoraInternaAsync(int clienteId, ConfiguracionCredito config)
        {
            var resultado = new AptitudMoraDetalle
            {
                Evaluada = config.ValidarMora,
                DiasParaRequerirAutorizacion = config.DiasParaRequerirAutorizacion,
                DiasParaNoApto = config.DiasParaNoApto
            };

            if (!config.ValidarMora)
            {
                resultado.TieneMora = false;
                resultado.Mensaje = "Validación de mora deshabilitada";
                return resultado;
            }

            // PUN-ML7: fecha comercial única (antes DateTime.UtcNow.Date — adelantaba mora hasta 3hs
            // por el cruce de día UTC/Argentina, ver IRelojComercial). PUN-ML10-C: HoyComercial
            // (DateOnly) porque el predicado canónico EstadoCuotaResolver.EstaEnMoraCapitalDerivado
            // recibe la fecha comercial como DateOnly, no como DateTime a medianoche.
            var hoy = _reloj.HoyComercial;

            // PUN-ML10-C: se traen TODAS las cuotas no eliminadas del cliente (no solo las vencidas)
            // porque un punitorio aplicado pendiente puede existir sobre una cuota con capital ya
            // saldado — esa cuota queda "Parcial" solo por el punitorio (ver EstadoCuotaResolver.Resolver)
            // y no debe perderse. La mora de CAPITAL se filtra aparte, en memoria, con el predicado
            // canónico. Proyección (sin Include) — no se necesita materializar Credito.
            // Fase 4.4 (C-08): también las cuotas de créditos en dólares. Su mora se decide por días y por saldo EN DÓLARES; el equivalente en pesos
            // (a la cotización de hoy) solo se usa para comparar los umbrales monetarios, así que una suba del dólar nunca vuelve moroso a quien está al día.
            var cuotas = await _context.Cuotas
                .ConCreditosEnDolares()
                .Where(c => c.Credito!.ClienteId == clienteId && !c.Credito.IsDeleted)
                .Select(c => new
                {
                    c.Id,
                    c.Estado,
                    c.FechaVencimiento,
                    c.MontoPagado,
                    c.MontoTotal,
                    Modalidad = c.Credito!.Modalidad,
                    c.MontoPagadoUsd,
                    c.MontoTotalUsd,
                    TipoCambioOrigen = c.Credito!.TipoCambioOrigen
                })
                .ToListAsync();
            var cotizacionDelDia = cuotas.Any(c => c.Modalidad == ModalidadCredito.Dolares) && _cotizaciones is not null
                ? (await _cotizaciones.ObtenerAsync())?.Compra
                : null;

            // Mora de CAPITAL: predicado canónico único (EstadoCuotaResolver), nunca
            // Cuota.MontoPunitorio; excluye capital totalmente saldado (regla 8) aunque la cuota siga
            // "Parcial" solo por punitorio pendiente.
            var cuotasConMoraCapital = cuotas
                .Where(c => SaldoCuotaDolares.EstaEnMoraCapital(c.Estado, c.Modalidad, c.MontoPagado, c.MontoTotal, c.MontoPagadoUsd, c.MontoTotalUsd, c.FechaVencimiento, hoy))
                .ToList();

            resultado.CuotasConMoraCapital = cuotasConMoraCapital.Count;
            resultado.MontoMoraCapital = cuotasConMoraCapital.Sum(c =>
                SaldoCuotaDolares.SaldoEnPesos(c.Modalidad, c.MontoPagado, c.MontoTotal, c.MontoPagadoUsd, c.MontoTotalUsd, cotizacionDelDia, c.TipoCambioOrigen));
            resultado.MontoMoraCapitalUsd = cuotasConMoraCapital.Sum(c => SaldoCuotaDolares.SaldoUsd(c.Modalidad, c.MontoPagadoUsd, c.MontoTotalUsd));
            var diasMaximoMoraCapital = cuotasConMoraCapital.Count > 0
                ? cuotasConMoraCapital.Max(c => EstadoCuotaResolver.DiasAtrasoDerivado(c.Estado, c.FechaVencimiento, hoy))
                : 0;

            // Legacy: TieneMora/DiasMaximoMora/MontoTotalMora/CuotasVencidas representan
            // EXCLUSIVAMENTE mora de capital — nunca mezclan punitorio (ver AptitudMoraDetalle).
            resultado.TieneMora = resultado.CuotasConMoraCapital > 0;
            resultado.CuotasVencidas = resultado.CuotasConMoraCapital;
            resultado.MontoTotalMora = resultado.MontoMoraCapital;
            resultado.DiasMaximoMora = diasMaximoMoraCapital;

            // PUN-ML10-C, regla 6/9: punitorio APLICADO pendiente, una única consulta batch (cero
            // N+1, sin importar cuántas cuotas tenga el cliente), sobre todas las cuotas del cliente
            // (no solo las vencidas — regla 4). Nunca lee Cuota.MontoPunitorio ni recalcula "al vuelo".
            var punitorioPorCuota = await _punitorioService.ObtenerPunitorioAplicadoPendientePorCuotasAsync(
                cuotas.Select(c => c.Id));

            var cuotasConPunitorioPendiente = punitorioPorCuota.Where(kv => kv.Value > 0m).ToList();
            resultado.CuotasConPunitorioAplicadoPendiente = cuotasConPunitorioPendiente.Count;
            resultado.MontoPunitorioAplicadoPendiente = cuotasConPunitorioPendiente.Sum(kv => kv.Value);
            resultado.TienePunitorioAplicadoPendiente = resultado.MontoPunitorioAplicadoPendiente > 0m;

            if (!resultado.TieneMora && !resultado.TienePunitorioAplicadoPendiente)
            {
                resultado.Mensaje = "Sin mora";
                return resultado;
            }

            // Umbrales de mora de CAPITAL — política sin cambios (regla 3): sólo el capital vencido
            // decide EsBloqueante/RequiereAutorizacion acá. El punitorio aplicado pendiente se combina
            // aparte, en DeterminarEstadoFinal (regla 4/5: nunca escala a NoApto por sí solo).
            var esBloqueante = false;
            var requiereAuth = false;

            if (resultado.TieneMora)
            {
                // Verificar días para NoApto
                if (config.DiasParaNoApto.HasValue && resultado.DiasMaximoMora >= config.DiasParaNoApto.Value)
                {
                    esBloqueante = true;
                }

                // Verificar monto para NoApto
                if (config.MontoMoraParaNoApto.HasValue && resultado.MontoTotalMora >= config.MontoMoraParaNoApto.Value)
                {
                    esBloqueante = true;
                }

                // Verificar cuotas para NoApto
                if (config.CuotasVencidasParaNoApto.HasValue && resultado.CuotasVencidas >= config.CuotasVencidasParaNoApto.Value)
                {
                    esBloqueante = true;
                }

                // Si no es bloqueante, verificar si requiere autorización
                if (!esBloqueante)
                {
                    if (config.DiasParaRequerirAutorizacion.HasValue && resultado.DiasMaximoMora >= config.DiasParaRequerirAutorizacion.Value)
                    {
                        requiereAuth = true;
                    }

                    if (config.MontoMoraParaRequerirAutorizacion.HasValue && resultado.MontoTotalMora >= config.MontoMoraParaRequerirAutorizacion.Value)
                    {
                        requiereAuth = true;
                    }
                }
            }

            resultado.EsBloqueante = esBloqueante;
            resultado.RequiereAutorizacion = requiereAuth || esBloqueante;

            var mensajes = new List<string>();
            if (resultado.TieneMora)
            {
                mensajes.Add(esBloqueante
                    ? $"Mora crítica: {resultado.DiasMaximoMora} días, {resultado.CuotasVencidas} cuotas, {resultado.MontoTotalMora:C0}"
                    : $"En mora: {resultado.DiasMaximoMora} días - Requiere autorización");
            }
            if (resultado.TienePunitorioAplicadoPendiente)
            {
                mensajes.Add($"Punitorio aplicado pendiente: {resultado.MontoPunitorioAplicadoPendiente:C0} ({resultado.CuotasConPunitorioAplicadoPendiente} cuota{(resultado.CuotasConPunitorioAplicadoPendiente == 1 ? "" : "s")})");
            }
            resultado.Mensaje = string.Join(". ", mensajes);

            return resultado;
        }

        #endregion

        #region Configuración

        public async Task<ConfiguracionCredito> GetConfiguracionAsync()
        {
            var config = await _context.Set<ConfiguracionCredito>()
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync();

            if (config == null)
            {
                // Configuración por defecto. La columna UpdatedAt no admite NULL y el contexto solo la sella al modificar.
                config = new ConfiguracionCredito { UpdatedAt = DateTime.UtcNow };
                _context.Set<ConfiguracionCredito>().Add(config);
                await _context.SaveChangesAsync();
                _logger.LogInformation("Configuración de crédito creada con valores por defecto");
            }

            return config;
        }

        public async Task<ConfiguracionCredito> UpdateConfiguracionAsync(ConfiguracionCreditoViewModel viewModel)
        {
            var config = await GetConfiguracionAsync();

            config.ValidarDocumentacion = viewModel.ValidarDocumentacion;
            config.TiposDocumentoRequeridos = viewModel.TiposDocumentoRequeridos?.Count > 0
                ? JsonSerializer.Serialize(viewModel.TiposDocumentoRequeridos)
                : null;
            config.ValidarVencimientoDocumentos = viewModel.ValidarVencimientoDocumentos;
            config.DiasGraciaVencimientoDocumento = viewModel.DiasGraciaVencimientoDocumento;

            config.ValidarLimiteCredito = viewModel.ValidarLimiteCredito;
            config.LimiteCreditoMinimo = viewModel.LimiteCreditoMinimo;
            config.LimiteCreditoDefault = viewModel.LimiteCreditoDefault;
            config.PorcentajeCupoMinimoRequerido = viewModel.PorcentajeCupoMinimoRequerido;

            config.ValidarMora = viewModel.ValidarMora;
            config.DiasParaRequerirAutorizacion = viewModel.DiasParaRequerirAutorizacion;
            config.DiasParaNoApto = viewModel.DiasParaNoApto;
            config.MontoMoraParaRequerirAutorizacion = viewModel.MontoMoraParaRequerirAutorizacion;
            config.MontoMoraParaNoApto = viewModel.MontoMoraParaNoApto;
            config.CuotasVencidasParaNoApto = viewModel.CuotasVencidasParaNoApto;

            config.RecalculoAutomatico = viewModel.RecalculoAutomatico;
            config.DiasValidezEvaluacion = viewModel.DiasValidezEvaluacion;
            config.AuditoriaActiva = viewModel.AuditoriaActiva;

            config.FechaUltimaModificacion = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            _logger.LogInformation("Configuración de crédito actualizada");

            return config;
        }

        public async Task<ScoringThresholdsViewModel> GetScoringThresholdsAsync()
        {
            var config = await _context.Set<ConfiguracionCredito>()
                .AsNoTracking()
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync(c => !c.IsDeleted);

            if (config == null)
                return new ScoringThresholdsViewModel();

            return new ScoringThresholdsViewModel
            {
                PuntajeRiesgoMinimo         = config.PuntajeRiesgoMinimo,
                PuntajeRiesgoMedio          = config.PuntajeRiesgoMedio,
                PuntajeRiesgoExcelente      = config.PuntajeRiesgoExcelente,
                RelacionCuotaIngresoMax     = config.RelacionCuotaIngresoMax,
                UmbralCuotaIngresoBajo      = config.UmbralCuotaIngresoBajo,
                UmbralCuotaIngresoAlto      = config.UmbralCuotaIngresoAlto,
                MontoRequiereGarante        = config.MontoRequiereGarante,
                PuntajeMinimoParaAprobacion = config.PuntajeMinimoParaAprobacion,
                PuntajeMinimoParaAnalisis   = config.PuntajeMinimoParaAnalisis
            };
        }

        public async Task UpdateScoringThresholdsAsync(ScoringThresholdsViewModel model)
        {
            var config = await GetConfiguracionAsync();

            config.PuntajeRiesgoMinimo         = model.PuntajeRiesgoMinimo;
            config.PuntajeRiesgoMedio          = model.PuntajeRiesgoMedio;
            config.PuntajeRiesgoExcelente      = model.PuntajeRiesgoExcelente;
            config.RelacionCuotaIngresoMax     = model.RelacionCuotaIngresoMax;
            config.UmbralCuotaIngresoBajo      = model.UmbralCuotaIngresoBajo;
            config.UmbralCuotaIngresoAlto      = model.UmbralCuotaIngresoAlto;
            config.MontoRequiereGarante        = model.MontoRequiereGarante;
            config.PuntajeMinimoParaAprobacion = model.PuntajeMinimoParaAprobacion;
            config.PuntajeMinimoParaAnalisis   = model.PuntajeMinimoParaAnalisis;
            config.FechaUltimaModificacion     = DateTime.UtcNow;
            AuditarCambios(config, AccionAuditoriaUmbralesPuntaje, "Cambió los umbrales de puntaje del crédito", CamposUmbralesPuntaje);

            await _context.SaveChangesAsync();
            _logger.LogInformation(
                "Umbrales de scoring actualizados: RiesgoMin={R}, RiesgoMedio={Rm}, RiesgoExc={Re}, CuotaBajo={Cb}, CuotaMax={C}, CuotaAlto={Ca}, Garante={G}, Aprobacion={A}, Analisis={An}",
                model.PuntajeRiesgoMinimo, model.PuntajeRiesgoMedio, model.PuntajeRiesgoExcelente,
                model.UmbralCuotaIngresoBajo, model.RelacionCuotaIngresoMax, model.UmbralCuotaIngresoAlto,
                model.MontoRequiereGarante, model.PuntajeMinimoParaAprobacion, model.PuntajeMinimoParaAnalisis);
        }

        public async Task<ReferenciasCreditoViewModel> GetReferenciasCreditoAsync()
        {
            var config = await _context.Set<ConfiguracionCredito>()
                .AsNoTracking()
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync(c => !c.IsDeleted);

            return new ReferenciasCreditoViewModel
            {
                ReferenciasVerificadasMinimas = config?.ReferenciasVerificadasMinimas
                    ?? ConfiguracionCredito.ReferenciasVerificadasMinimasPorDefecto
            };
        }

        public async Task UpdateReferenciasCreditoAsync(ReferenciasCreditoViewModel model)
        {
            ArgumentNullException.ThrowIfNull(model);
            if (model.ReferenciasVerificadasMinimas < 0 || model.ReferenciasVerificadasMinimas > ConfiguracionCredito.ReferenciasVerificadasMinimasMaximo)
            {
                throw new ArgumentOutOfRangeException(nameof(model), model.ReferenciasVerificadasMinimas,
                    $"El mínimo de referencias verificadas debe estar entre 0 y {ConfiguracionCredito.ReferenciasVerificadasMinimasMaximo}.");
            }

            var config = await GetConfiguracionAsync();
            var anterior = config.ReferenciasVerificadasMinimas;
            if (anterior == model.ReferenciasVerificadasMinimas)
            {
                return;
            }

            config.ReferenciasVerificadasMinimas = model.ReferenciasVerificadasMinimas;
            config.FechaUltimaModificacion = DateTime.UtcNow;

            // El evento se guarda con el mismo SaveChanges que el cambio (si uno falla, tampoco queda el otro).
            _auditoria?.AgregarEvento("Configuracion", "ReferenciasMinimasCredito", $"ConfiguracionCredito:{config.Id}",
                $"Mínimo de referencias verificadas: {anterior} -> {model.ReferenciasVerificadasMinimas}");

            await _context.SaveChangesAsync();
            _logger.LogInformation(
                "Mínimo de referencias verificadas actualizado: {Anterior} -> {Nuevo}",
                anterior, model.ReferenciasVerificadasMinimas);
        }

        // B-6 (R10): los cambios de Crédito personal dejan el valor de antes y el de después, con el rótulo de su pantalla.
        public const string ModuloAuditoriaConfiguracion = "Configuracion";
        public const string AccionAuditoriaSemaforo = "SemaforoFinanciero";
        public const string AccionAuditoriaUmbralesPuntaje = "UmbralesPuntajeCredito";

        private static readonly CampoAuditado[] CamposSemaforo =
        [
            new(nameof(ConfiguracionCredito.SemaforoFinancieroRatioVerdeMax), "Verde si la cuota es hasta el", FormatoAuditoria.Proporcion),
            new(nameof(ConfiguracionCredito.SemaforoFinancieroRatioAmarilloMax), "Amarillo si es hasta el", FormatoAuditoria.Proporcion),
        ];

        private static readonly CampoAuditado[] CamposUmbralesPuntaje =
        [
            new(nameof(ConfiguracionCredito.PuntajeRiesgoMinimo), "Puntaje de riesgo mínimo"),
            new(nameof(ConfiguracionCredito.PuntajeRiesgoMedio), "Puntaje de riesgo medio"),
            new(nameof(ConfiguracionCredito.PuntajeRiesgoExcelente), "Puntaje de riesgo excelente"),
            new(nameof(ConfiguracionCredito.UmbralCuotaIngresoBajo), "Cuota sobre ingreso baja hasta", FormatoAuditoria.Proporcion),
            new(nameof(ConfiguracionCredito.RelacionCuotaIngresoMax), "Cuota sobre ingreso máxima", FormatoAuditoria.Proporcion),
            new(nameof(ConfiguracionCredito.UmbralCuotaIngresoAlto), "Cuota sobre ingreso alta desde", FormatoAuditoria.Proporcion),
            new(nameof(ConfiguracionCredito.MontoRequiereGarante), "Pedir garante desde", FormatoAuditoria.Pesos),
            new(nameof(ConfiguracionCredito.PuntajeMinimoParaAprobacion), "Puntaje mínimo para aprobar"),
            new(nameof(ConfiguracionCredito.PuntajeMinimoParaAnalisis), "Puntaje mínimo para analizar"),
        ];

        /// <summary>El evento con lo que cambió (nada si no cambió); queda con el SaveChanges del cambio.</summary>
        private void AuditarCambios(ConfiguracionCredito config, string accion, string encabezado, IReadOnlyList<CampoAuditado> campos)
        {
            if (_auditoria != null && DiferenciasAuditoria.Cambios(_context.Entry(config), campos) is { } cambios)
                _auditoria.AgregarEvento(ModuloAuditoriaConfiguracion, accion, $"{nameof(ConfiguracionCredito)}:{config.Id}",
                    DiferenciasAuditoria.Detalle(encabezado, cambios));
        }

        public async Task<SemaforoFinancieroViewModel> GetSemaforoFinancieroAsync()
        {
            var config = await _context.Set<ConfiguracionCredito>()
                .AsNoTracking()
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync(c => !c.IsDeleted);

            if (config == null)
                return new SemaforoFinancieroViewModel();

            return new SemaforoFinancieroViewModel
            {
                RatioVerdeMax = config.SemaforoFinancieroRatioVerdeMax,
                RatioAmarilloMax = config.SemaforoFinancieroRatioAmarilloMax
            };
        }

        public async Task UpdateSemaforoFinancieroAsync(SemaforoFinancieroViewModel model)
        {
            var config = await GetConfiguracionAsync();

            config.SemaforoFinancieroRatioVerdeMax = model.RatioVerdeMax;
            config.SemaforoFinancieroRatioAmarilloMax = model.RatioAmarilloMax;
            config.FechaUltimaModificacion = DateTime.UtcNow;
            AuditarCambios(config, AccionAuditoriaSemaforo, "Cambió los colores de la cuota al simular", CamposSemaforo);

            await _context.SaveChangesAsync();
            _logger.LogInformation(
                "Umbrales de semáforo financiero actualizados: VerdeMax={VerdeMax}, AmarilloMax={AmarilloMax}",
                model.RatioVerdeMax, model.RatioAmarilloMax);
        }

        public async Task<(bool EstaConfigurando, string? Mensaje)> VerificarConfiguracionAsync()
        {
            var config = await GetConfiguracionAsync();

            // La configuración está completa si al menos una validación está activa
            // o todas están explícitamente deshabilitadas (lo cual es válido)
            var alMenosUnaActiva = config.ValidarDocumentacion ||
                                    config.ValidarLimiteCredito ||
                                    config.ValidarMora;

            if (!alMenosUnaActiva)
            {
                return (true, "Todas las validaciones de aptitud crediticia están deshabilitadas. Los clientes serán marcados como 'Apto' automáticamente.");
            }

            return (true, null);
        }

        #endregion

        #region Gestión de Límite de Crédito

        public async Task<bool> AsignarLimiteCreditoAsync(int clienteId, decimal limite, string? motivo = null)
        {
            try
            {
                var cliente = await _context.Clientes.FindAsync(clienteId);
                if (cliente == null) return false;

                var limiteAnterior = cliente.LimiteCredito;
                cliente.LimiteCredito = limite;

                await _context.SaveChangesAsync();

                _logger.LogInformation(
                    "Límite de crédito actualizado para cliente {ClienteId}: {Anterior} -> {Nuevo}. Motivo: {Motivo}",
                    clienteId, limiteAnterior, limite, motivo ?? "N/A");

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al asignar límite de crédito al cliente {ClienteId}", clienteId);
                return false;
            }
        }

        public async Task<decimal> GetCupoDisponibleAsync(int clienteId)
        {
            try
            {
                var disponible = await _creditoDisponibleService.CalcularDisponibleAsync(clienteId);
                return disponible.Disponible;
            }
            catch (CreditoDisponibleException ex)
            {
                _logger.LogWarning(
                    ex,
                    "No fue posible calcular cupo disponible por puntaje para cliente {ClienteId}. Se retorna 0.",
                    clienteId);
                return 0;
            }
        }

        public async Task<decimal> GetCupoDisponibleAsync(int clienteId, decimal saldoPropioExcluido)
        {
            if (saldoPropioExcluido <= 0m)
                return await GetCupoDisponibleAsync(clienteId);

            try
            {
                // Recalcula sobre el límite (con clamp a 0): no se suma el saldo propio al disponible ya clampeado, porque
                // eso perdería el exceso cuando OTRA deuda ya supera el límite por sí sola.
                var disponible = await _creditoDisponibleService.CalcularDisponibleAsync(clienteId);
                var saldoSinPropio = Math.Max(0m, disponible.SaldoVigente - saldoPropioExcluido);
                return Math.Max(0m, disponible.Limite - saldoSinPropio);
            }
            catch (CreditoDisponibleException ex)
            {
                _logger.LogWarning(ex, "No fue posible calcular cupo disponible para cliente {ClienteId}. Se retorna 0.", clienteId);
                return 0;
            }
        }

        public async Task<decimal> GetCreditoUtilizadoAsync(int clienteId)
        {
            // Suma de saldo pendiente de todos los créditos activos
            // Se usa ToListAsync + Sum client-side para compatibilidad con todos los proveedores
            // Fase 4.4 (C-10): un crédito en dólares consume cupo por su saldo en dólares al dólar de hoy (la de origen solo si nunca hubo cotización).
            var saldos = await _context.Creditos
                .ConCreditosEnDolares()
                .Where(c => c.ClienteId == clienteId &&
                           !c.IsDeleted &&
                           (c.Estado == EstadoCredito.Activo ||
                            c.Estado == EstadoCredito.Aprobado ||
                            c.Estado == EstadoCredito.Solicitado ||
                            c.Estado == EstadoCredito.PendienteConfiguracion ||
                            c.Estado == EstadoCredito.Configurado ||
                            c.Estado == EstadoCredito.Generado))
                .Select(c => new { c.Modalidad, c.SaldoPendiente, c.SaldoPendienteUsd, c.TipoCambioOrigen })
                .ToListAsync();
            var cotizacion = saldos.Any(s => s.Modalidad == ModalidadCredito.Dolares) && _cotizaciones is not null
                ? (await _cotizaciones.ObtenerAsync())?.Compra
                : null;
            return saldos.Sum(s => ValuacionDeuda.SaldoCreditoEnPesos(s.Modalidad, s.SaldoPendiente, s.SaldoPendienteUsd, cotizacion, s.TipoCambioOrigen));
        }

        #endregion
    }
}
