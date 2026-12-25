using TheBuryProject.Validation;
using AutoMapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using System.Data;
using System.Data.Common;
using System.Threading;
using TheBuryProject.Data;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;
using TheBuryProject.ViewModels.Requests;

namespace TheBuryProject.Services
{
    public partial class CreditoService : ICreditoService, ICreditoLecturaConfiguracion
    {
        private readonly IHabilitacionCreditosDolares? _habilitacionDolares;
        /// <summary>
        /// Única tolerancia admitida al comparar el importe enviado por el cliente contra el
        /// saldo calculado por el servidor. Cubre exclusivamente el redondeo a dos decimales:
        /// no habilita diferencias de importe.
        /// </summary>
        private const decimal ToleranciaImportePago = 0.01m;

        private readonly AppDbContext _context;
        private readonly IMapper _mapper;
        private readonly ILogger<CreditoService> _logger;
        private readonly IFinancialCalculationService _financialService;
        private readonly ICajaService _cajaService;
        private readonly ICreditoDisponibleService _creditoDisponibleService;
        private readonly ICurrentUserService _currentUserService;
        private readonly IClienteScoringService _clienteScoringService;
        private readonly IConfiguracionPagoService? _configuracionPagoService;
        private readonly IRelojComercial _reloj;
        private readonly IPunitorioService _punitorioService;
        private readonly IDocumentoService? _documentoService;
        private readonly ICompuertaCreditosDolarizados? _compuertaDolares;
        private readonly ICotizacionDeudaProvider? _cotizacionesDolares;
        private readonly ICajaDolaresService? _cajaDolares;
        private readonly ISeguridadAuditoriaService? _auditoria;

        public CreditoService(
            AppDbContext context,
            IMapper mapper,
            ILogger<CreditoService> logger,
            IFinancialCalculationService financialService,
            ICajaService cajaService,
            ICreditoDisponibleService creditoDisponibleService,
            ICurrentUserService currentUserService,
            IClienteScoringService? clienteScoringService = null,
            IConfiguracionPagoService? configuracionPagoService = null,
            IRelojComercial? reloj = null,
            IPunitorioService? punitorioService = null,
            IDocumentoService? documentoService = null,
            ICompuertaCreditosDolarizados? compuertaDolares = null,
            ICotizacionDeudaProvider? cotizacionesDolares = null,
            ISeguridadAuditoriaService? auditoria = null,
            IHabilitacionCreditosDolares? habilitacionDolares = null,
            ICajaDolaresService? cajaDolares = null)
        {
            _cajaDolares = cajaDolares;
            _habilitacionDolares = habilitacionDolares;
            _auditoria = auditoria;
            _compuertaDolares = compuertaDolares;
            _cotizacionesDolares = cotizacionesDolares;
            _context = context;
            _mapper = mapper;
            _logger = logger;
            _financialService = financialService;
            _cajaService = cajaService;
            _creditoDisponibleService = creditoDisponibleService;
            _currentUserService = currentUserService;
            _clienteScoringService = clienteScoringService ?? new ClienteScoringService(context, NullLogger<ClienteScoringService>.Instance);
            _configuracionPagoService = configuracionPagoService;
            // Fuente temporal única. En DI llega RelojComercial; el fallback al reloj del sistema
            // conserva la compatibilidad de los constructores de tests que no lo inyectan.
            _reloj = reloj ?? RelojComercial.Sistema;
            // PUN-ML6: fuente única del punitorio aplicado pendiente a cobrar. Mismo AppDbContext que
            // este servicio (alcance de request): comparte transacción sin round-trips adicionales.
            // El fallback solo evita romper tests preexistentes que no lo inyectan y no ejercitan
            // punitorio (cuota siempre no vencida): en ese camino nunca se invoca.
            _punitorioService = punitorioService ?? new PunitorioService(
                context, new PunitorioCalculator(), _reloj, currentUserService, NullLogger<PunitorioService>.Instance, compuertaDolares);
            // Opcional: sin motor documental (tests que construyen el servicio a mano) no se emite
            // ningún recibo; en producción DI siempre lo resuelve.
            _documentoService = documentoService;
        }

        /// <summary>
        /// Dispara PAGO_REGISTRADO por cada pago aplicado, dentro de la transacción del cobro: un
        /// documento obligatorio que falle revierte el cobro; los no obligatorios (el recibo por
        /// defecto) quedan como error recuperable y no bloquean el pago.
        /// </summary>
        private async Task EmitirDocumentosPagoAsync(IReadOnlyCollection<int> pagoCuotaIds)
        {
            if (_documentoService == null || pagoCuotaIds.Count == 0)
                return;

            // Una cobranza es UN evento aunque cubra varias cuotas: el recibo lista todas las imputaciones y es único
            // (idempotente por el pago ancla, el de menor id).
            var ids = pagoCuotaIds.OrderBy(i => i).ToList();
            var resultado = await _documentoService.ProcesarEventoAsync(new DocumentoEventoRequest
            {
                Evento = EventosDocumentales.PagoRegistrado,
                Origen = new DocumentoOrigen { PagoCuotaId = ids[0], PagoCuotaIds = ids }
            });

            foreach (var error in resultado.Errores)
                _logger.LogWarning("Pago {PagoCuotaId}: documento no obligatorio no generado ({Codigo}): {Mensaje}",
                    ids[0], error.Codigo, error.Mensaje);
        }

        /// <summary>
        /// Resuelve el porcentaje de ajuste vigente del medio de pago (recargo positivo /
        /// descuento negativo) para cobros en un pago, y el TipoPago estructurado del medio.
        /// </summary>
        private async Task<(decimal Porcentaje, TipoPago? TipoPago)> ObtenerAjusteMedioPagoAsync(string medioPago)
        {
            if (_configuracionPagoService == null || !MediosPagoCredito.TipoPorMedio.TryGetValue(medioPago, out var tipoPago))
                return (0m, null);

            // El medio puede excluir el cobro de cuotas/moras del recargo/descuento (config. de pagos).
            if (!await _configuracionPagoService.AplicaAjusteEnCobroCuotasAsync(tipoPago))
                return (0m, tipoPago);

            var porcentaje = await _configuracionPagoService.ObtenerPorcentajeAjusteUnPagoAsync(tipoPago);
            return (porcentaje, tipoPago);
        }

        private static decimal CalcularRecargoMedioPago(decimal montoBase, decimal porcentaje) =>
            montoBase <= 0m || porcentaje == 0m
                ? 0m
                : Math.Round(montoBase * porcentaje / 100m, 2, MidpointRounding.AwayFromZero);

        #region CRUD Básico

        public async Task<List<CreditoViewModel>> GetAllAsync(CreditoFilterViewModel? filter = null)
        {
            try
            {
                // Fase 4.4: el listado ve también los créditos en dólares (con su saldo en dólares y su equivalente aparte).
                var query = _context.Creditos
                    .ConCreditosEnDolares()
                    .AsNoTracking()
                    .Where(c => !c.IsDeleted &&
                                c.Cliente != null)
                    .Include(c => c.Cliente)
                    .Include(c => c.Garante)
                    .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted))
                    .AsQueryable();

                // Aplicar filtros
                if (filter != null)
                {
                    if (filter.ClienteId.HasValue)
                        query = query.Where(c => c.ClienteId == filter.ClienteId.Value);

                    if (!string.IsNullOrWhiteSpace(filter.Numero))
                        query = query.Where(c => c.Numero.Contains(filter.Numero));

                    if (!string.IsNullOrWhiteSpace(filter.Cliente))
                    {
                        var clienteTerm = filter.Cliente.Trim();
                        query = query.Where(c =>
                            c.Numero.Contains(clienteTerm) ||
                            c.Cliente.NumeroDocumento.Contains(clienteTerm) ||
                            c.Cliente.Nombre.Contains(clienteTerm) ||
                            c.Cliente.Apellido.Contains(clienteTerm));
                    }

                    if (filter.Estado.HasValue)
                        query = query.Where(c => c.Estado == filter.Estado.Value);

                    // Desde/hasta son días comerciales completos elegidos por la persona; FechaSolicitud es un instante UTC. Comparar contra la
                    // medianoche de «hasta» dejaba afuera los créditos de ese mismo día.
                    if (filter.FechaDesde.HasValue)
                    {
                        var desdeUtc = FechaComercial.InicioDiaUtc(filter.FechaDesde.Value);
                        query = query.Where(c => c.FechaSolicitud >= desdeUtc);
                    }

                    if (filter.FechaHasta.HasValue && filter.FechaHasta.Value.Date < DateTime.MaxValue.Date)
                    {
                        var hastaExclusivoUtc = FechaComercial.InicioDiaUtc(filter.FechaHasta.Value.AddDays(1));
                        query = query.Where(c => c.FechaSolicitud < hastaExclusivoUtc);
                    }

                    if (filter.MontoMinimo.HasValue)
                        query = query.Where(c => c.MontoAprobado >= filter.MontoMinimo.Value);

                    if (filter.MontoMaximo.HasValue)
                        query = query.Where(c => c.MontoAprobado <= filter.MontoMaximo.Value);

                    if (filter.SoloCuotasVencidas)
                    {
                        // Vencida = anterior a la fecha comercial actual (Argentina). Comparar contra
                        // el inicio del día comercial y no contra UtcNow evita marcar como vencida una
                        // cuota que vence hoy cuando el instante UTC ya cruzó de día (21:00 en −03:00).
                        var inicioHoy = _reloj.InicioDiaComercial;
                        query = query.Where(c => c.Cuotas.Any(cu =>
                            !cu.IsDeleted &&
                            (cu.Estado == EstadoCuota.Vencida ||
                             ((cu.Estado == EstadoCuota.Pendiente || cu.Estado == EstadoCuota.Parcial) &&
                              cu.FechaVencimiento < inicioHoy))));
                    }
                }

                // El listado principal muestra solo creditos generados correctamente.
                // Operaciones en curso (solicitud, configuracion pendiente, plan configurado
                // sin confirmar) o rechazadas aparecen unicamente al filtrar por ese estado.
                if (filter?.Estado == null)
                {
                    query = query.Where(c =>
                        c.Estado != EstadoCredito.Solicitado &&
                        c.Estado != EstadoCredito.PendienteConfiguracion &&
                        c.Estado != EstadoCredito.Configurado &&
                        c.Estado != EstadoCredito.Rechazado);
                }

                var creditos = await query
                    .OrderByDescending(c => c.CreatedAt)
                    .ToListAsync();

                var modelos = _mapper.Map<List<CreditoViewModel>>(creditos);
                await CompletarEquivalenteEnPesosDeCreditosAsync(modelos);
                await CargarProductosAsociadosAsync(modelos);

                return modelos;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener créditos");
                throw;
            }
        }

        public async Task<CreditoViewModel?> GetByIdAsync(int id)
        {
            try
            {
                var credito = await _context.Creditos
                    .ConCreditosEnDolares()
                    .AsNoTracking()
                    .Include(c => c.Cliente)
                    .Include(c => c.Garante)
                    .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted).OrderBy(cu => cu.NumeroCuota))
                    .FirstOrDefaultAsync(c => c.Id == id &&
                                              !c.IsDeleted &&
                                              c.Cliente != null);

                if (credito == null)
                    return null;

                var modelo = _mapper.Map<CreditoViewModel>(credito);
                await CompletarEquivalenteEnPesosAsync(modelo);
                await CargarProductosAsociadosAsync(new[] { modelo });
                modelo.CfteaPresentacion = ResolverCfteaPresentacion(modelo);

                return modelo;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener crédito por ID: {Id}", id);
                throw;
            }
        }

        /// <summary>Igual que <see cref="GetByIdAsync"/> pero también ve créditos en dólares (solo para el asistente de ventas, fase 4).</summary>
        public async Task<CreditoViewModel?> ObtenerParaConfiguracionAsync(int id)
        {
            var credito = await _context.Creditos
                .ConCreditosEnDolares()
                .AsNoTracking()
                .Include(c => c.Cliente)
                .Include(c => c.Garante)
                .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted).OrderBy(cu => cu.NumeroCuota))
                .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted && c.Cliente != null);

            if (credito == null)
                return null;

            return _mapper.Map<CreditoViewModel>(credito);
        }

        /// <summary>
        /// Deriva el CFTEA para Details desde saldo financiado + total financiado real
        /// (cuotas persistidas si existen, si no <see cref="Credito.TotalAPagar"/>) —
        /// nunca desde <see cref="Credito.TasaInteres"/> (CalcularCFTEADesdeTasa asume
        /// interés compuesto mensual, no el modelo de recargo total). Null cuando no hay
        /// datos suficientes (p. ej. crédito configurado pero aún no confirmado, sin
        /// cuotas ni total persistido).
        /// </summary>
        private decimal? ResolverCfteaPresentacion(CreditoViewModel credito)
        {
            var saldoFinanciado = credito.MontoAprobado;
            if (saldoFinanciado <= 0)
                return null;

            if (credito.Cuotas is { Count: > 0 } cuotas)
            {
                var totalDesdeCuotas = cuotas.Sum(c => c.MontoTotal);
                return _financialService.CalcularCFTEA(totalDesdeCuotas, saldoFinanciado, cuotas.Count);
            }

            if (credito.CantidadCuotas > 0 && credito.TotalAPagar > 0)
                return _financialService.CalcularCFTEA(credito.TotalAPagar, saldoFinanciado, credito.CantidadCuotas);

            return null;
        }

        public async Task<List<CreditoViewModel>> GetByClienteIdAsync(int clienteId)
        {
            try
            {
                var creditos = await _context.Creditos
                    .ConCreditosEnDolares()
                    .AsNoTracking()
                    .Include(c => c.Cliente)
                    .Include(c => c.Garante)
                    .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted).OrderBy(cu => cu.NumeroCuota))
                    .Where(c => c.ClienteId == clienteId &&
                                !c.IsDeleted &&
                                c.Cliente != null)
                    .OrderByDescending(c => c.FechaSolicitud)
                    .ToListAsync();

                var modelos = _mapper.Map<List<CreditoViewModel>>(creditos);
                await CompletarEquivalenteEnPesosDeCreditosAsync(modelos);
                await CargarProductosAsociadosAsync(modelos);

                return modelos;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener créditos del cliente: {ClienteId}", clienteId);
                throw;
            }
        }

        public async Task<CreditoViewModel> CreateAsync(CreditoViewModel viewModel)
        {
            try
            {
                // H-24: el alta de un crédito se serializa con la baja del cliente (mismo lock de la fila de Clientes).
                await using var transaccionAlta = _context.Database.CurrentTransaction == null
                    ? await _context.Database.BeginTransactionAsync()
                    : null;
                await ClienteConcurrencia.BloquearAsync(_context, viewModel.ClienteId);

                // Obtener cliente para validaciones (leído después del lock: si lo dieron de baja, se rechaza)
                var cliente = await _context.Clientes
                    .FirstOrDefaultAsync(c => c.Id == viewModel.ClienteId && !c.IsDeleted);
                if (cliente == null)
                    throw new InvalidOperationException("Cliente no encontrado");
                // DEC-13: un cliente inactivo no inicia un crédito nuevo.
                if (!cliente.Activo)
                    throw new InvalidOperationException(
                        "El cliente está inactivo: no se puede otorgar un crédito nuevo. Si corresponde, reactivalo desde su ficha.");

                await ValidarMontoDentroDelDisponibleAsync(cliente.Id, viewModel.MontoSolicitado);

                // Generar número de crédito
                viewModel.Numero = await GenerarNumeroCreditoAsync();
                viewModel.PuntajeRiesgoInicial = cliente.PuntajeRiesgo;
                if (viewModel.Estado == 0)
                    viewModel.Estado = EstadoCredito.Solicitado;
                viewModel.FechaSolicitud = DateTime.UtcNow;

                // CAMBIO IMPORTANTE: No calculamos cuotas ni totales
                // El MontoAprobado se iguala al MontoSolicitado
                viewModel.MontoAprobado = viewModel.MontoSolicitado;
                // El SaldoPendiente inicia igual al monto aprobado (disponible completo)
                viewModel.SaldoPendiente = viewModel.MontoAprobado;

                var credito = _mapper.Map<Credito>(viewModel);
                _context.Creditos.Add(credito);
                await _context.SaveChangesAsync();
                if (transaccionAlta != null)
                    await transaccionAlta.CommitAsync();

                viewModel.Id = credito.Id;

                _logger.LogInformation("Línea de crédito {Numero} creada para cliente {ClienteId} por ${Monto}",
                    viewModel.Numero, viewModel.ClienteId, viewModel.MontoAprobado);

                return viewModel;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear crédito");
                throw;
            }
        }
        public async Task<CreditoViewModel> CreatePendienteConfiguracionAsync(int clienteId, decimal montoTotal)
        {
            var creditoVm = new CreditoViewModel
            {
                ClienteId = clienteId,
                MontoSolicitado = montoTotal,
                MontoAprobado = montoTotal,
                SaldoPendiente = montoTotal,
                TasaInteres = 0,
                CantidadCuotas = 0,
                Estado = EstadoCredito.PendienteConfiguracion,
                FechaSolicitud = DateTime.UtcNow
            };

            return await CreateAsync(creditoVm);
        }

        public async Task<bool> UpdateAsync(CreditoViewModel viewModel)
        {
            try
            {
                // H-24: se serializa con la baja del cliente y todo se evalúa bajo esos locks.
                await using var transaccionUpdate = _context.Database.CurrentTransaction == null
                    ? await _context.Database.BeginTransactionAsync()
                    : null;
                var clienteDelCredito = await _context.Creditos.AsNoTracking()
                    .Where(c => c.Id == viewModel.Id && !c.IsDeleted)
                    .Select(c => (int?)c.ClienteId)
                    .FirstOrDefaultAsync();
                if (clienteDelCredito == null)
                    return false;
                // Orden Crédito -> Cliente (igual que cobros/punitorios y la baja): nunca Cliente antes que Crédito.
                await CreditoConcurrencia.BloquearAsync(_context, viewModel.Id);
                await ClienteConcurrencia.BloquearAsync(_context, clienteDelCredito.Value);

                var credito = await _context.Creditos.FirstOrDefaultAsync(c => c.Id == viewModel.Id && !c.IsDeleted);
                if (credito == null)
                    return false;

                var clienteActivo = await ClienteConcurrencia.EstaActivoAsync(_context, credito.ClienteId);
                if (!clienteActivo)
                    return false;

                var clienteOriginalId = credito.ClienteId;
                _mapper.Map(viewModel, credito);
                // H-24: un crédito no se reasigna a otro cliente (podría ser uno dado de baja ni se serializaría con su baja).
                credito.ClienteId = clienteOriginalId;
                await _context.SaveChangesAsync();
                if (transaccionUpdate != null)
                    await transaccionUpdate.CommitAsync();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar crédito: {Id}", viewModel.Id);
                throw;
            }
        }

        public async Task<bool> DeleteAsync(int id)
        {
            try
            {
                // Misma serialización que los cobros (lock de la fila del crédito, tomado antes de leer cuotas y pagos):
                // un pago simultáneo confirma antes y la baja lo ve, o espera y ya no encuentra la cuota.
                await using var transaccion = _context.Database.CurrentTransaction == null
                    ? await _context.Database.BeginTransactionAsync()
                    : null;
                await CreditoConcurrencia.BloquearAsync(_context, id);

                var credito = await _context.Creditos
                    .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted))
                    .Include(c => c.Cliente)
                    .FirstOrDefaultAsync(c => c.Id == id &&
                                              !c.IsDeleted &&
                                              c.Cliente != null);

                if (credito == null)
                    return false;

                if (await ResolverMotivoBajaNoPermitidaAsync(credito) is { } motivo)
                    throw new InvalidOperationException(motivo);

                credito.IsDeleted = true;
                foreach (var cuota in credito.Cuotas)
                    cuota.IsDeleted = true;
                await _context.SaveChangesAsync();
                if (transaccion != null)
                    await transaccion.CommitAsync();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar crédito: {Id}", id);
                throw;
            }
        }

        public async Task<string?> ObtenerMotivoBajaNoPermitidaAsync(int id)
        {
            var credito = await _context.Creditos
                .AsNoTracking()
                .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted))
                .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

            return credito == null ? "Crédito no encontrado" : await ResolverMotivoBajaNoPermitidaAsync(credito);
        }

        /// <summary>
        /// Única regla de la baja de un crédito (la usan el POST y la pantalla): estado Solicitado y ningún pago registrado,
        /// ni en los importes de las cuotas ni en el ledger <see cref="PagoCuota"/>.
        /// </summary>
        private async Task<string?> ResolverMotivoBajaNoPermitidaAsync(Credito credito)
        {
            if (credito.Estado != EstadoCredito.Solicitado)
                return "Solo se pueden eliminar créditos en estado Solicitado";

            var tienePagos = credito.Cuotas.Any(c => c.Estado is EstadoCuota.Pagada or EstadoCuota.Parcial
                    || c.MontoPagado > 0m || c.MontoPagadoUsd > 0m)
                || await _context.PagosCuota
                    .IgnoreQueryFilters()
                    .AnyAsync(p => !p.IsDeleted && p.Estado == EstadoPagoCuota.Aplicado && p.Cuota.CreditoId == credito.Id);

            return tienePagos
                ? "No se puede eliminar un crédito con cuotas pagadas total o parcialmente o con pagos registrados"
                : null;
        }

        #endregion

        #region Operaciones de Crédito

        public async Task<bool> AprobarCreditoAsync(int creditoId, string aprobadoPor)
        {
            try
            {
                var credito = await _context.Creditos
                    .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted))
                    .Include(c => c.Cliente)
                    .FirstOrDefaultAsync(c => c.Id == creditoId &&
                                              !c.IsDeleted &&
                                              c.Cliente != null);

                if (credito == null)
                    return false;

                if (credito.Estado != EstadoCredito.Solicitado)
                    throw new InvalidOperationException("Solo se pueden aprobar créditos en estado Solicitado");

                credito.Estado = EstadoCredito.Aprobado;
                credito.FechaAprobacion = DateTime.UtcNow;
                credito.AprobadoPor = aprobadoPor;
                credito.MontoAprobado = credito.MontoSolicitado;
                credito.SaldoPendiente = credito.MontoAprobado; // Saldo disponible completo

                // CAMBIO IMPORTANTE: NO generamos cuotas aquí
                // Las cuotas se generan cuando el cliente hace una compra

                await _context.SaveChangesAsync();

                _logger.LogInformation("Línea de crédito {Id} aprobada por {Usuario}. Saldo disponible: ${Saldo}",
                    creditoId, aprobadoPor, credito.SaldoPendiente);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al aprobar crédito: {Id}", creditoId);
                throw;
            }
        }

        public async Task<bool> RechazarCreditoAsync(int creditoId, string motivo)
        {
            // VALID-L2: el motivo se guarda como "Rechazado: {motivo}" en Observaciones (1000).
            LongitudTexto.Validar(motivo, 980, "El motivo");

            try
            {
                var credito = await _context.Creditos
                    .Include(c => c.Cliente)
                    .FirstOrDefaultAsync(c => c.Id == creditoId &&
                                              !c.IsDeleted &&
                                              c.Cliente != null);
                if (credito == null)
                    return false;

                // Mismo gate que la UI (solo se rechaza una solicitud): rechazar un crédito ya
                // aprobado/activo dejaría cuotas y saldo vigentes de un crédito "rechazado".
                if (credito.Estado != EstadoCredito.Solicitado)
                    throw new InvalidOperationException("Solo se pueden rechazar créditos en estado Solicitado");

                credito.Estado = EstadoCredito.Rechazado;
                credito.Observaciones = $"Rechazado: {motivo}";
                await _context.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al rechazar crédito: {Id}", creditoId);
                throw;
            }
        }

        public async Task<bool> CancelarCreditoAsync(int creditoId, string motivo)
        {
            // VALID-L2: el motivo se guarda como "Cancelado: {motivo}" en Observaciones (1000).
            LongitudTexto.Validar(motivo, 980, "El motivo");

            // QA-FIN-CONC-P0: misma serialización que la cancelación de venta y los cobros (lock de la fila
            // del crédito durante toda la transacción): un pago no puede confirmar entre la comprobación de
            // "cuotas parciales" y la escritura de Cancelado.
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                await CreditoConcurrencia.BloquearAsync(_context, creditoId);

                var credito = await _context.Creditos
                    .ConCreditosEnDolares()
                    .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted))
                    .Include(c => c.Cliente)
                    .FirstOrDefaultAsync(c => c.Id == creditoId &&
                                              !c.IsDeleted &&
                                              c.Cliente != null);

                if (credito == null)
                    return false;

                // Fase 4: cancelar un crédito en dólares pasa por la compuerta con la operación «anular» (no depende de C-12, de la habilitación ni de
                // la cotización); las restricciones de abajo son las mismas que en pesos (C-11).
                if (credito.Modalidad == ModalidadCredito.Dolares)
                {
                    if (_compuertaDolares is null)
                        throw new CreditoDolarizadoNoHabilitadoException(PermisosDolares.MotivoNoDisponible);
                    await _compuertaDolares.AutorizarAsync(OperacionCreditoDolares.Anular);
                }

                // Mismo gate que la UI: un crédito terminal no se cancela (evita pisar la fecha de
                // finalización y el motivo del cierre original).
                if (credito.Estado is EstadoCredito.Cancelado or EstadoCredito.Finalizado or EstadoCredito.Rechazado)
                    throw new InvalidOperationException($"No se puede cancelar un crédito en estado {credito.Estado}");

                // Una cuota con pago parcial ya cobró dinero: cancelarla lo ocultaría. Hay que resolver
                // ese cobro antes de cancelar el crédito.
                if (credito.Cuotas.Any(c => c.Estado == EstadoCuota.Parcial))
                    throw new InvalidOperationException(
                        "No se puede cancelar un crédito con cuotas pagadas parcialmente. Resuelva primero el cobro parcial.");

                credito.Estado = EstadoCredito.Cancelado;
                credito.FechaFinalizacion = DateTime.UtcNow;
                credito.Observaciones = $"Cancelado: {motivo}";

                // Cancelar cuotas sin pago (pendientes y vencidas): una cuota vencida de un crédito
                // cancelado seguiría acumulando mora y punitorio.
                foreach (var cuota in credito.Cuotas.Where(c => c.Estado is EstadoCuota.Pendiente or EstadoCuota.Vencida))
                {
                    cuota.Estado = EstadoCuota.Cancelada;
                }

                if (credito.Modalidad == ModalidadCredito.Dolares)
                    credito.SaldoPendienteUsd = credito.Cuotas.Where(c => c.Estado != EstadoCuota.Cancelada).Sum(CalcularCapitalPendienteCuotaUsd);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cancelar crédito: {Id}", creditoId);
                throw;
            }
        }

        #endregion

        #region Operaciones de Cuotas

        public async Task<PagoCuotaContextoResultado?> ObtenerContextoPagoCuotaAsync(
            int cuotaId,
            CancellationToken cancellationToken = default)
        {
            if (cuotaId <= 0)
                return null;

            if (await EsCuotaEnDolaresAsync(cuotaId, cancellationToken))
                return await ObtenerContextoEnDolaresAsync(cuotaId, cancellationToken);

            var cuota = await _context.Cuotas
                .AsNoTracking()
                .Include(c => c.Credito)
                    .ThenInclude(c => c.Cliente)
                .FirstOrDefaultAsync(c => c.Id == cuotaId &&
                                          !c.IsDeleted &&
                                          !c.Credito.IsDeleted,
                    cancellationToken);

            if (cuota is null)
                return null;

            PunitorioCuotaDetalleResultado detalle;
            try
            {
                detalle = await _punitorioService.ObtenerDetalleCuotaAsync(cuotaId, cancellationToken);
            }
            catch (KeyNotFoundException)
            {
                return null;
            }

            if (detalle.CreditoId != cuota.CreditoId)
                return null;

            var punitorioAplicadoPendiente = detalle.CalculoActual.PunitorioAplicadoPendienteReal;
            decimal? totalCobrable = punitorioAplicadoPendiente.HasValue
                ? RedondearImporte(detalle.CapitalPendiente + punitorioAplicadoPendiente.Value)
                : null;
            var clienteNombre = string.Join(' ', new[]
            {
                cuota.Credito.Cliente.Nombre,
                cuota.Credito.Cliente.Apellido
            }.Where(valor => !string.IsNullOrWhiteSpace(valor)));

            return new PagoCuotaContextoResultado(
                cuota.Id,
                cuota.CreditoId,
                cuota.NumeroCuota,
                cuota.Credito.Numero,
                clienteNombre,
                DateOnly.FromDateTime(cuota.FechaVencimiento),
                _reloj.HoyComercial,
                cuota.Estado,
                EstadoCuotaResolver.DiasAtrasoDerivado(
                    cuota.Estado, cuota.FechaVencimiento, _reloj.HoyComercial),
                detalle.CapitalPendiente,
                detalle.CalculoActual.ImporteCalculado,
                detalle.CalculoActual.Estado,
                detalle.CalculoActual.MotivoNoCalculo,
                punitorioAplicadoPendiente,
                totalCobrable,
                detalle.HistorialCompleto,
                detalle.MotivoHistorialIncompleto,
                detalle.CuotaRowVersionBase64);
        }

        public async Task<PagoCuotaPreviewResultado?> PrevisualizarPagoCuotaAsync(
            PagoCuotaIndividualComando comando,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(comando);
            ValidarRowVersionEsperada(comando.CuotaRowVersionEsperada);

            if (await EsCuotaEnDolaresAsync(comando.CuotaId, cancellationToken))
                return await PrevisualizarCobroEnDolaresAsync(
                    comando.CuotaId, comando.MontoIngresado, comando.MedioPago, comando.CuotaRowVersionEsperada, adelanto: false, cancellationToken);

            var contexto = await ObtenerContextoPagoCuotaAsync(comando.CuotaId, cancellationToken);
            if (contexto is null)
                return null;

            var cuota = await _context.Cuotas
                .AsNoTracking()
                .Include(c => c.Credito)
                .FirstOrDefaultAsync(c => c.Id == comando.CuotaId &&
                                          !c.IsDeleted &&
                                          !c.Credito.IsDeleted,
                    cancellationToken);
            if (cuota is null)
                return null;

            VerificarRowVersion(cuota.RowVersion, comando.CuotaRowVersionEsperada);

            if (!contexto.PunitorioAplicadoPendiente.HasValue)
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.Conflicto,
                    "No puede determinarse el punitorio aplicado pendiente porque el historial es incompleto.");

            var medioPago = NormalizarMedioPago(comando.MedioPago);
            await ValidarMedioPagoHabilitadoAsync(medioPago);
            var cobro = await ResolverCobroCuotaAsync(
                cuota,
                contexto.PunitorioAplicadoPendiente.Value,
                comando.MontoIngresado,
                medioPago,
                ModoCobroCuota.PagoManual);

            var punitorioRestante = Math.Max(
                0m,
                contexto.PunitorioAplicadoPendiente.Value - cobro.AplicadoPunitorio);
            var capitalRestante = Math.Max(
                0m,
                contexto.CapitalPendiente - cobro.AplicadoCuota);
            var estadoEstimado = EstadoCuotaResolver.Resolver(
                cuota.Estado,
                cuota.FechaVencimiento,
                _reloj.HoyComercial,
                cuota.MontoPagado + cobro.AplicadoCuota,
                cuota.MontoTotal,
                punitorioRestante);

            return new PagoCuotaPreviewResultado(
                cuota.Id,
                cobro.MontoBase,
                cobro.AplicadoPunitorio,
                cobro.AplicadoCuota,
                cobro.Excedente,
                cobro.RecargoMedioPago,
                cobro.MontoBase + cobro.RecargoMedioPago,
                punitorioRestante,
                capitalRestante,
                estadoEstimado,
                _reloj.HoyComercial,
                Convert.ToBase64String(cuota.RowVersion),
                cobro.PorcentajeAjuste);
        }

        public async Task<PagoCuotaResultado?> RegistrarPagoCuotaIndividualAsync(
            PagoCuotaIndividualComando comando,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(comando);
            ValidarRowVersionEsperada(comando.CuotaRowVersionEsperada);

            // Solo se usa para resolver la relación autoritativa cuota→crédito. La confirmación
            // vuelve a cargar y recalcular todo dentro de la transacción serializable.
            var contexto = await ObtenerContextoPagoCuotaAsync(comando.CuotaId, cancellationToken);
            if (contexto is null)
                return null;

            var aplicado = await RegistrarPagoCuotaAsync(
                new PagarCuotaViewModel
                {
                    CreditoId = contexto.CreditoId,
                    CuotaId = comando.CuotaId,
                    MontoPagado = comando.MontoIngresado,
                    MedioPago = comando.MedioPago,
                    ComprobantePago = comando.Comprobante,
                    Observaciones = comando.Observaciones,
                    OperacionExternaId = comando.OperacionExternaId,
                    TipoCambioAceptadoId = comando.TipoCambioAceptadoId,
                    DolaresBilleteUsd = comando.DolaresBilleteUsd
                },
                ModoCobroCuota.PagoManual,
                comando.CuotaRowVersionEsperada,
                exigirPendienteAplicadoAutoritativo: true,
                motivoCotizacionVencida: comando.MotivoCotizacionVencida);

            if (aplicado is null)
                return null;

            return new PagoCuotaResultado(
                aplicado.CuotaId,
                aplicado.CreditoId,
                aplicado.NumeroCuota,
                aplicado.MontoBase,
                aplicado.AplicadoPunitorio,
                aplicado.AplicadoCuota,
                aplicado.RecargoMedioPago,
                aplicado.MontoBase + aplicado.RecargoMedioPago,
                aplicado.PunitorioRestante,
                aplicado.CapitalRestante,
                aplicado.Estado,
                aplicado.FechaComercial,
                aplicado.MovimientoCajaId,
                aplicado.PagoCuotaId,
                aplicado.MedioPago,
                aplicado.CuotaRowVersionBase64,
                aplicado.PorcentajeRecargoMedioPago)
            { Dolares = aplicado.Dolares };
        }

        public async Task<bool> PagarCuotaAsync(PagarCuotaViewModel pago)
        {
            return await RegistrarPagoCuotaAsync(pago) != null;
        }

        /// <inheritdoc/>
        public async Task<PagoCuotaContextoResultado?> ObtenerContextoAdelantoAsync(
            int creditoId,
            CancellationToken cancellationToken = default)
        {
            if (creditoId <= 0)
                return null;

            // Misma resolución de "última cuota pendiente" que usa la confirmación
            // (ResolverCuotaAdelantableAsync, cuotaIdSolicitada=0 nunca dispara el rechazo por
            // "no es la última pendiente"): read-only, sin abrir transacción.
            if (await EsCreditoEnDolaresAsync(creditoId, cancellationToken))
            {
                var enDolares = await ResolverCuotaAdelantableEnDolaresAsync(creditoId, 0);
                return enDolares is null ? null : await ObtenerContextoEnDolaresAsync(enDolares.Id, cancellationToken);
            }

            var adelantable = await ResolverCuotaAdelantableAsync(creditoId, 0);
            if (adelantable is null)
                return null;

            return await ObtenerContextoPagoCuotaAsync(adelantable.Id, cancellationToken);
        }

        /// <inheritdoc/>
        public async Task<PagoCuotaPreviewResultado?> PrevisualizarAdelantoAsync(
            AdelantoCuotaComando comando,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(comando);
            ValidarRowVersionEsperada(comando.CuotaRowVersionEsperada);

            if (await EsCreditoEnDolaresAsync(comando.CreditoId, cancellationToken))
            {
                var cuotaAdelantable = await ResolverCuotaAdelantableEnDolaresAsync(comando.CreditoId, 0);
                return cuotaAdelantable is null
                    ? null
                    : await PrevisualizarCobroEnDolaresAsync(
                        cuotaAdelantable.Id, 0m, comando.MedioPago, comando.CuotaRowVersionEsperada, adelanto: true, cancellationToken);
            }

            var contexto = await ObtenerContextoAdelantoAsync(comando.CreditoId, cancellationToken);
            if (contexto is null)
                return null;

            var cuota = await _context.Cuotas
                .AsNoTracking()
                .Include(c => c.Credito)
                .FirstOrDefaultAsync(c => c.Id == contexto.CuotaId &&
                                          !c.IsDeleted &&
                                          !c.Credito.IsDeleted,
                    cancellationToken);
            if (cuota is null)
                return null;

            VerificarRowVersion(cuota.RowVersion, comando.CuotaRowVersionEsperada);

            if (!contexto.PunitorioAplicadoPendiente.HasValue)
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.Conflicto,
                    "No puede determinarse el punitorio aplicado pendiente porque el historial es incompleto.");

            if (contexto.TotalCobrableActual is not > 0m)
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.Conflicto,
                    "La cuota no tiene saldo pendiente.");

            var medioPago = NormalizarMedioPago(comando.MedioPago);
            await ValidarMedioPagoHabilitadoAsync(medioPago);

            // El adelanto no negocia importe: el "monto solicitado" que valida ResolverCobroCuotaAsync
            // lo fija el servidor (total autoritativo), nunca el navegador.
            var cobro = await ResolverCobroCuotaAsync(
                cuota,
                contexto.PunitorioAplicadoPendiente.Value,
                contexto.TotalCobrableActual.Value,
                medioPago,
                ModoCobroCuota.AdelantoUltimaCuota);

            var punitorioRestante = Math.Max(
                0m,
                contexto.PunitorioAplicadoPendiente.Value - cobro.AplicadoPunitorio);
            var capitalRestante = Math.Max(
                0m,
                contexto.CapitalPendiente - cobro.AplicadoCuota);
            var estadoEstimado = EstadoCuotaResolver.Resolver(
                cuota.Estado,
                cuota.FechaVencimiento,
                _reloj.HoyComercial,
                cuota.MontoPagado + cobro.AplicadoCuota,
                cuota.MontoTotal,
                punitorioRestante);

            return new PagoCuotaPreviewResultado(
                cuota.Id,
                cobro.MontoBase,
                cobro.AplicadoPunitorio,
                cobro.AplicadoCuota,
                cobro.Excedente,
                cobro.RecargoMedioPago,
                cobro.MontoBase + cobro.RecargoMedioPago,
                punitorioRestante,
                capitalRestante,
                estadoEstimado,
                _reloj.HoyComercial,
                Convert.ToBase64String(cuota.RowVersion),
                cobro.PorcentajeAjuste);
        }

        /// <inheritdoc/>
        public async Task<PagoCuotaResultado?> RegistrarAdelantoAsync(
            AdelantoCuotaComando comando,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(comando);
            ValidarRowVersionEsperada(comando.CuotaRowVersionEsperada);

            // Fase 4.3: un crédito en dólares resuelve la cuota adelantable y el importe DENTRO de la transacción (y reconoce un reintento de la misma operación
            // aunque ya no quede ninguna cuota por adelantar).
            if (await EsCreditoEnDolaresAsync(comando.CreditoId, cancellationToken))
            {
                var enDolares = await RegistrarPagoCuotaAsync(
                    new PagarCuotaViewModel
                    {
                        CreditoId = comando.CreditoId,
                        CuotaId = 0,
                        MedioPago = comando.MedioPago,
                        ComprobantePago = comando.Comprobante,
                        Observaciones = comando.Observaciones,
                        OperacionExternaId = comando.OperacionExternaId,
                        TipoCambioAceptadoId = comando.TipoCambioAceptadoId
                    },
                    ModoCobroCuota.AdelantoUltimaCuota,
                    comando.CuotaRowVersionEsperada,
                    exigirPendienteAplicadoAutoritativo: true,
                    motivoCotizacionVencida: comando.MotivoCotizacionVencida);
                return enDolares is null ? null : new PagoCuotaResultado(
                    enDolares.CuotaId, enDolares.CreditoId, enDolares.NumeroCuota, enDolares.MontoBase, enDolares.AplicadoPunitorio, enDolares.AplicadoCuota,
                    enDolares.RecargoMedioPago, enDolares.MontoBase + enDolares.RecargoMedioPago, enDolares.PunitorioRestante, enDolares.CapitalRestante,
                    enDolares.Estado, enDolares.FechaComercial, enDolares.MovimientoCajaId, enDolares.PagoCuotaId, enDolares.MedioPago,
                    enDolares.CuotaRowVersionBase64, enDolares.PorcentajeRecargoMedioPago)
                { Dolares = enDolares.Dolares };
            }

            // Sólo se usa para fijar cuál es la cuota adelantable y su total autoritativo "de
            // referencia". La confirmación vuelve a resolver y recalcular todo dentro de la
            // transacción serializable — este valor no es lo que finalmente se cobra si cambió.
            var contexto = await ObtenerContextoAdelantoAsync(comando.CreditoId, cancellationToken);
            if (contexto is null || contexto.TotalCobrableActual is not > 0m)
                return null;

            var aplicado = await RegistrarPagoCuotaAsync(
                new PagarCuotaViewModel
                {
                    CreditoId = comando.CreditoId,
                    CuotaId = contexto.CuotaId,
                    MontoPagado = contexto.TotalCobrableActual.Value,
                    MedioPago = comando.MedioPago,
                    ComprobantePago = comando.Comprobante,
                    Observaciones = comando.Observaciones,
                    OperacionExternaId = comando.OperacionExternaId,
                    TipoCambioAceptadoId = comando.TipoCambioAceptadoId
                },
                ModoCobroCuota.AdelantoUltimaCuota,
                comando.CuotaRowVersionEsperada,
                exigirPendienteAplicadoAutoritativo: true,
                motivoCotizacionVencida: comando.MotivoCotizacionVencida);

            if (aplicado is null)
                return null;

            return new PagoCuotaResultado(
                aplicado.CuotaId,
                aplicado.CreditoId,
                aplicado.NumeroCuota,
                aplicado.MontoBase,
                aplicado.AplicadoPunitorio,
                aplicado.AplicadoCuota,
                aplicado.RecargoMedioPago,
                aplicado.MontoBase + aplicado.RecargoMedioPago,
                aplicado.PunitorioRestante,
                aplicado.CapitalRestante,
                aplicado.Estado,
                aplicado.FechaComercial,
                aplicado.MovimientoCajaId,
                aplicado.PagoCuotaId,
                aplicado.MedioPago,
                aplicado.CuotaRowVersionBase64,
                aplicado.PorcentajeRecargoMedioPago)
            { Dolares = aplicado.Dolares };
        }

        /// <summary>
        /// Camino canónico único de validación, cálculo y registro del cobro de una cuota.
        /// Lo usan tanto el pago normal (<see cref="PagarCuotaAsync"/>) como el cobro de la
        /// primera cuota al generar el crédito (<see cref="CobrarPrimeraCuotaAlGenerarAsync"/>).
        ///
        /// Reglas de autoridad: el servidor resuelve la cuota desde la relación con el crédito,
        /// recalcula punitorio, saldo pendiente, recargo/descuento del medio de pago, total y
        /// estado. Del cliente solo se acepta el importe a imputar, y únicamente si cae dentro
        /// de (0, saldo]; nunca se toman recargo, descuento, total, saldo ni estado enviados.
        /// </summary>
        /// <param name="pago">Datos del cobro. <c>MontoPagado</c> es la intención del operador.</param>
        /// <param name="modo">
        /// Determina cómo se resuelve la cuota y qué autoridad tiene <c>pago.MontoPagado</c>.
        /// Ver <see cref="ModoCobroCuota"/>.
        /// </param>
        /// <returns><c>null</c> si el crédito o la cuota no existen o la cuota no pertenece al crédito.</returns>
        private async Task<PagoCuotaAplicado?> RegistrarPagoCuotaAsync(
            PagarCuotaViewModel pago,
            ModoCobroCuota modo = ModoCobroCuota.PagoManual,
            byte[]? cuotaRowVersionEsperada = null,
            bool exigirPendienteAplicadoAutoritativo = false,
            string? motivoCotizacionVencida = null)
        {
            if (pago == null)
                throw new ArgumentNullException(nameof(pago));

            // Fase 4.3: un crédito en dólares tiene su propio circuito de cobro (dólares, cotización de cobro, caja en pesos).
            if (await EsCreditoEnDolaresAsync(pago.CreditoId))
            {
                if (modo == ModoCobroCuota.CobroPrimeraCuota)
                    throw new PagoCuotaRechazadoException(
                        MotivoRechazoPagoCuota.Conflicto, "El cobro de la primera cuota al confirmar no está disponible para créditos en dólares.");
                return await RegistrarCobroEnDolaresAsync(pago, modo, cuotaRowVersionEsperada, motivoCotizacionVencida);
            }

            if (pago.DolaresBilleteUsd is not null)
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.SolicitudInvalida, "Los dólares billete solo se reciben al cobrar cuotas de créditos en dólares.");

            var medioPago = NormalizarMedioPago(pago.MedioPago);
            await ValidarMedioPagoHabilitadoAsync(medioPago);

            var cajaActiva = await _cajaService.ObtenerAperturaActivaParaUsuarioAsync(_currentUserService.GetUsername());
            if (cajaActiva == null)
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.Conflicto,
                    "Debe existir una caja abierta para registrar el pago.");

            // La cuota se lee DENTRO de la transacción serializable: es lo que impide que dos
            // envíos simultáneos del mismo cobro vean ambos la cuota con saldo.
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            try
            {
                // QA-FIN-CONC-P0: primer paso de la transacción, antes de leer cuotas/pagos/caja. Lock de la
                // fila del crédito (recurso compartido con la cancelación de venta/crédito) y re-comprobación
                // del estado del crédito YA bajo ese lock: un pago no puede confirmar sobre un crédito
                // cancelado ni cancelarse el crédito entre esta comprobación y el commit.
                await CreditoConcurrencia.BloquearAsync(_context, pago.CreditoId);
                await AsegurarCreditoAdmiteCobrosAsync(pago.CreditoId);

                // El adelanto no acepta la cuota que indique el cliente: la resuelve el servidor
                // aplicando la regla funcional (última cuota pendiente del plan).
                var cuota = modo == ModoCobroCuota.AdelantoUltimaCuota
                    ? await ResolverCuotaAdelantableAsync(pago.CreditoId, pago.CuotaId)
                    : await ObtenerCuotaDelCreditoAsync(pago.CreditoId, pago.CuotaId);

                if (cuota == null)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    _logger.LogWarning(
                        "Cobro rechazado: la cuota {CuotaId} no existe o no pertenece al crédito {CreditoId}.",
                        pago.CuotaId,
                        pago.CreditoId);
                    return null;
                }

                await AsegurarCuotaNoCubiertaPorAcuerdoAsync(cuota.Id, pago.OperacionExternaId);

                if (cuotaRowVersionEsperada is not null)
                    VerificarRowVersion(cuota.RowVersion, cuotaRowVersionEsperada);

                // PUN-ML6: el punitorio pendiente a cobrar viene EXCLUSIVAMENTE de una aplicación
                // autorizada previa (PunitorioAplicado), nunca de una fórmula recalculada acá. Sin
                // aplicación activa esto es 0 en los tres modos por igual — incluido el adelanto, que
                // así "no inventa punitorio" (nada que aplicar automáticamente) pero tampoco condona
                // uno ya aplicado por inconsistencia (se cobra igual que cualquier otro camino, según
                // la misma regla canónica).
                var infoPunitorio = await _punitorioService.ObtenerAplicacionActivaConProgresoAsync(cuota.Id);
                var punitorioPendiente = infoPunitorio?.MontoPendiente ?? 0m;

                if (exigirPendienteAplicadoAutoritativo)
                {
                    var detalle = await _punitorioService.ObtenerDetalleCuotaAsync(cuota.Id);
                    var pendienteReal = detalle.CalculoActual.PunitorioAplicadoPendienteReal;
                    if (!pendienteReal.HasValue)
                    {
                        throw new PagoCuotaRechazadoException(
                            MotivoRechazoPagoCuota.Conflicto,
                            "No puede determinarse el punitorio aplicado pendiente porque el historial es incompleto.");
                    }

                    if (Math.Abs(pendienteReal.Value - punitorioPendiente) > ToleranciaImportePago)
                    {
                        throw new PagoCuotaRechazadoException(
                            MotivoRechazoPagoCuota.Conflicto,
                            "El punitorio aplicado cambió desde la consulta. Recargá la cuota e intentá nuevamente.");
                    }

                    punitorioPendiente = pendienteReal.Value;
                }

                var cobro = await ResolverCobroCuotaAsync(cuota, punitorioPendiente, pago.MontoPagado, medioPago, modo);

                // Solo el componente de cuota mueve MontoPagado: es lo único que reduce capital y
                // libera cupo (CalcularCapitalPendienteCuota deriva de MontoPagado). El componente de
                // punitorio nunca toca este campo.
                cuota.MontoPagado += cobro.AplicadoCuota;
                cuota.RecargoMedioPago += cobro.RecargoMedioPago;
                cuota.MedioPago = medioPago;
                cuota.ComprobantePago = pago.ComprobantePago;

                var observaciones = modo == ModoCobroCuota.AdelantoUltimaCuota
                    ? ComponerObservacionAdelanto(pago.Observaciones, _reloj.HoyComercial)
                    : pago.Observaciones;

                if (!string.IsNullOrWhiteSpace(observaciones))
                    cuota.Observaciones = observaciones;

                var punitorioPendienteDespues = Math.Max(0m, punitorioPendiente - cobro.AplicadoPunitorio);

                // PUN-ML7 (corrección): única autoridad de estado — EstadoCuotaResolver.Resolver,
                // con contexto completo (estado/vencimiento/fecha comercial). Antes se usaba un
                // resolver de 3 args sin noción de vencimiento: si un pago se imputaba íntegramente
                // a punitorio (MontoPagado queda en 0) sobre una cuota ya vencida, ese resolver
                // devolvía Pendiente en lugar de Vencida, ocultando la mora real.
                cuota.Estado = EstadoCuotaResolver.Resolver(
                    cuota.Estado, cuota.FechaVencimiento, _reloj.HoyComercial,
                    cuota.MontoPagado, cuota.MontoTotal, punitorioPendienteDespues);

                // PUN-ML7: FechaPago es "fecha comercial en que la cuota quedó saldada" — nunca la
                // fecha que haya enviado el navegador (pago.FechaPago es un campo editable del
                // formulario, ignorado a propósito) ni se toca en un pago parcial o que imputa solo a
                // punitorio (Estado != Pagada acá).
                if (cuota.Estado == EstadoCuota.Pagada)
                    cuota.FechaPago = FechaComercialComoDateTime();

                await _context.SaveChangesAsync();

                var movimientoCaja = await _cajaService.RegistrarMovimientoCuotaAsync(
                    cuota.Id,
                    cuota.Credito.Numero,
                    cuota.NumeroCuota,
                    cobro.MontoBase,
                    cobro.RecargoMedioPago,
                    cobro.TipoPago,
                    medioPago,
                    _currentUserService.GetUsername(),
                    cajaActiva.Id);

                if (movimientoCaja == null)
                    throw new PagoCuotaRechazadoException(
                        MotivoRechazoPagoCuota.Conflicto,
                        "Debe existir una caja abierta para registrar el pago.");

                var aplicacionCobrada = cobro.AplicadoPunitorio > 0m ? infoPunitorio!.Aplicacion : null;

                var pagoCuota = new PagoCuota
                {
                    CuotaId = cuota.Id,
                    FechaPagoComercial = _reloj.HoyComercial,
                    ImporteTotal = cobro.MontoBase,
                    ImporteAplicadoCuota = cobro.AplicadoCuota,
                    ImporteAplicadoPunitorio = cobro.AplicadoPunitorio,
                    PunitorioAplicadoId = aplicacionCobrada?.Id,
                    MovimientoCajaId = movimientoCaja.Id,
                    MedioPago = medioPago,
                    Origen = OrigenPagoCuota.RegistradoPorSistema,
                    Estado = EstadoPagoCuota.Aplicado,
                    // Con la prioridad punitorio→cuota decidida (PUN-ML6) la composición de un pago
                    // nuevo siempre es evidencia exacta: ya no existe el caso ambiguo de PUN-ML2.
                    HistorialCompleto = true,
                    MotivoIncompleto = null,
                    OperacionExternaId = pago.OperacionExternaId
                };
                _context.PagosCuota.Add(pagoCuota);
                await _context.SaveChangesAsync();

                if (aplicacionCobrada != null)
                {
                    var montoPagadoAplicacion = infoPunitorio!.MontoPagado + cobro.AplicadoPunitorio;
                    aplicacionCobrada.Estado = PunitorioService.ResolverEstadoAplicado(
                        aplicacionCobrada.Importe, montoPagadoAplicacion);
                    await _context.SaveChangesAsync();
                }

                await RecalcularSaldoCreditoAsync(cuota.CreditoId);
                await RecalcularPuntajeClientePorPagoAsync(cuota.Credito.ClienteId);
                await EmitirDocumentosPagoAsync(new[] { pagoCuota.Id });
                await transaction.CommitAsync();

                var capitalRestante = Math.Max(0m, cuota.MontoTotal - cuota.MontoPagado);

                return new PagoCuotaAplicado(
                    cuota.Id,
                    cuota.CreditoId,
                    cuota.NumeroCuota,
                    cobro.MontoBase,
                    cobro.AplicadoPunitorio,
                    cobro.AplicadoCuota,
                    cobro.RecargoMedioPago,
                    medioPago,
                    cuota.Estado,
                    punitorioPendienteDespues,
                    capitalRestante,
                    _reloj.HoyComercial,
                    movimientoCaja.Id,
                    pagoCuota.Id,
                    Convert.ToBase64String(cuota.RowVersion),
                    cobro.PorcentajeAjuste);
            }
            catch (PagoCuotaRechazadoException ex)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _logger.LogWarning(
                    "Cobro de cuota {CuotaId} (crédito {CreditoId}) rechazado: {Motivo}",
                    pago.CuotaId,
                    pago.CreditoId,
                    ex.Message);
                throw;
            }
            catch (DbUpdateConcurrencyException ex)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _logger.LogWarning(
                    ex,
                    "Conflicto de concurrencia al cobrar la cuota {CuotaId} del crédito {CreditoId}.",
                    pago.CuotaId,
                    pago.CreditoId);
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.Conflicto,
                    "La cuota fue modificada por otro usuario. Recargá el crédito e intentá nuevamente.");
            }
            catch (Exception ex) when (EsConflictoTransitorioDeBase(ex))
            {
                // Dos cobros simultáneos sobre la misma cuota: la transacción serializable que
                // pierde es rechazo por concurrencia, no un error interno que deba filtrarse.
                await transaction.RollbackAsync(CancellationToken.None);
                _logger.LogWarning(
                    ex,
                    "Conflicto de concurrencia en base al cobrar la cuota {CuotaId} del crédito {CreditoId}.",
                    pago.CuotaId,
                    pago.CreditoId);
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.Conflicto,
                    "El cobro se cruzó con otra operación sobre la misma cuota. Recargá el crédito e intentá nuevamente.");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _logger.LogError(ex, "Error al pagar cuota: {CuotaId}", pago.CuotaId);
                throw;
            }
        }

        /// <summary>
        /// Rechaza el cobro si el crédito ya no lo admite (cancelado, rechazado). Se lee de la
        /// BASE y debe invocarse con el lock del crédito tomado, para que el estado no cambie hasta el commit.
        /// </summary>
        /// <summary>
        /// Una cuota cubierta por un acuerdo ACTIVO solo se cobra por el circuito del acuerdo (su deuda está congelada y el
        /// acuerdo imputa los pagos): cualquier otro cobro cambiaría la deuda acordada sin reflejarse en el acuerdo. Para cobrar
        /// por otro circuito hay que cancelar el acuerdo antes. La excepción es una intención Pendiente del propio acuerdo,
        /// identificada por una operación persistida en el servidor (nunca por un valor del cliente HTTP).
        /// </summary>
        private async Task AsegurarCuotaNoCubiertaPorAcuerdoAsync(int cuotaId, Guid? operacionExternaId, CancellationToken cancellationToken = default)
        {
            var acuerdo = await AcuerdoPagoCobertura.ActivoQueCubreAsync(_context, cuotaId, cancellationToken);
            if (acuerdo is null)
                return;
            if (await AcuerdoPagoCobertura.EsCobroGestionadoPorElAcuerdoAsync(_context, acuerdo.Id, cuotaId, operacionExternaId, cancellationToken))
                return;

            _logger.LogWarning("Cobro rechazado: la cuota {CuotaId} está cubierta por el acuerdo activo {Acuerdo}.", cuotaId, acuerdo.NumeroAcuerdo);
            throw new PagoCuotaRechazadoException(
                MotivoRechazoPagoCuota.Conflicto,
                $"La cuota está cubierta por el acuerdo {acuerdo.NumeroAcuerdo}: los pagos se registran desde el acuerdo (Mora) o hay que cancelarlo antes.");
        }

        private async Task AsegurarCreditoAdmiteCobrosAsync(int creditoId, CancellationToken cancellationToken = default, bool permitirDolares = false)
        {
            // Los caminos de cobro en pesos NUNCA operan sobre un crédito en dólares: el de dólares entra solo por RegistrarCobroEnDolaresAsync.
            if (!permitirDolares && await EsCreditoEnDolaresAsync(creditoId, cancellationToken))
            {
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.Conflicto,
                    "Un crédito en dólares se cobra por su propio circuito.");
            }

            var estado = await CreditoConcurrencia.ObtenerEstadoAsync(_context, creditoId, cancellationToken);
            if (estado.HasValue && CreditoConcurrencia.NoAdmiteCobros(estado.Value))
            {
                _logger.LogWarning(
                    "Cobro rechazado: el crédito {CreditoId} está {Estado} y no admite cobros.", creditoId, estado.Value);
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.Conflicto,
                    $"El crédito está {estado.Value} y no admite cobros.");
            }
        }

        /// <summary>
        /// Reconoce el fallo que reporta el motor cuando la transacción serializable pierde
        /// frente a otra simultánea. EF lo envuelve en un <see cref="InvalidOperationException"/>,
        /// por eso hay que recorrer la cadena interna.
        /// </summary>
        internal static bool EsConflictoTransitorioDeBase(Exception excepcion)
        {
            for (Exception? actual = excepcion; actual != null; actual = actual.InnerException)
            {
                // 1205: elegido víctima de un interbloqueo. 3960: conflicto de actualización
                // bajo aislamiento por instantáneas. Ambos son "reintentá", no error interno.
                if (actual is SqlException sql && sql.Errors.Cast<SqlError>().Any(e => e.Number is 1205 or 3960))
                    return true;

                if (actual is DbException { IsTransient: true })
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Resuelve la cuota exigiendo que pertenezca al crédito indicado. La pertenencia se
        /// valida en el propio predicado (<c>CreditoId</c>), no con dos consultas independientes.
        /// Devuelve <c>null</c> —sin distinguir el motivo— para no revelar la existencia de
        /// cuotas o créditos ajenos.
        /// </summary>
        private async Task<Cuota?> ObtenerCuotaDelCreditoAsync(int creditoId, int cuotaId)
        {
            if (creditoId <= 0 || cuotaId <= 0)
                return null;

            return await _context.Cuotas
                .Include(c => c.Credito)
                .FirstOrDefaultAsync(c => c.Id == cuotaId &&
                                          c.CreditoId == creditoId &&
                                          !c.IsDeleted &&
                                          !c.Credito.IsDeleted);
        }

        /// <summary>
        /// Resuelve, con autoridad exclusiva del servidor, cuál es la cuota que puede adelantarse:
        /// la última pendiente o parcial del plan, porque el adelanto reduce el plazo del crédito.
        /// </summary>
        /// <param name="cuotaIdSolicitada">
        /// Cuota que el cliente creyó estar adelantando. Cuando viene informada debe coincidir con
        /// la que resuelve el servidor: si la cartera cambió entre el GET y el POST se rechaza en
        /// lugar de cobrar silenciosamente una cuota distinta de la que vio el operador.
        /// </param>
        /// <returns><c>null</c> si no hay cuota adelantable o la indicada no pertenece al crédito.</returns>
        private async Task<Cuota?> ResolverCuotaAdelantableAsync(int creditoId, int cuotaIdSolicitada)
        {
            if (creditoId <= 0)
                return null;

            // PUN-ML9-E (fix): Vencida es un estado cobrable como cualquier otro (mismo criterio
            // que el gate de "Pagar" individual en Details_tw y que PlanificarPagoMultipleAsync,
            // que sólo rechaza Pagada/Cancelada) — omitirla acá dejaba una cuota recién vencida
            // (p.ej. por el efecto colateral de EstadoCuotaResolver al aplicar un punitorio)
            // invisible para "última cuota pendiente", saltando en silencio a una cuota anterior.
            var adelantable = await _context.Cuotas
                .Include(c => c.Credito)
                .Where(c => c.CreditoId == creditoId &&
                            !c.IsDeleted &&
                            !c.Credito.IsDeleted &&
                            (c.Estado == EstadoCuota.Pendiente ||
                             c.Estado == EstadoCuota.Vencida ||
                             c.Estado == EstadoCuota.Parcial))
                .OrderByDescending(c => c.NumeroCuota)
                .FirstOrDefaultAsync();

            if (adelantable == null)
                return null;

            if (cuotaIdSolicitada <= 0 || cuotaIdSolicitada == adelantable.Id)
                return adelantable;

            // La cuota indicada no es la adelantable. Si además no pertenece al crédito se
            // devuelve null (mismo tratamiento que el pago normal: no se revela su existencia).
            var solicitada = await ObtenerCuotaDelCreditoAsync(creditoId, cuotaIdSolicitada);
            if (solicitada == null)
                return null;

            throw new PagoCuotaRechazadoException(
                MotivoRechazoPagoCuota.Conflicto,
                $"Solo puede adelantarse la última cuota pendiente del plan (cuota #{adelantable.NumeroCuota}).");
        }

        /// <summary>
        /// Calcula, con autoridad exclusiva del servidor, el importe base a imputar y el
        /// recargo/descuento del medio de pago, rechazando toda combinación inconsistente.
        /// </summary>
        private async Task<CobroCuotaCalculado> ResolverCobroCuotaAsync(
            Cuota cuota,
            decimal punitorioPendiente,
            decimal montoSolicitado,
            string medioPago,
            ModoCobroCuota modo)
        {
            if (cuota.Estado == EstadoCuota.Pagada)
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.Conflicto,
                    "La cuota ya está pagada");

            if (cuota.Estado == EstadoCuota.Cancelada)
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.Conflicto,
                    "La cuota está cancelada y no admite cobros.");

            // PUN-ML6: el total server-side a cobrar es saldo de cuota + punitorio aplicado
            // pendiente — nunca Cuota.MontoPunitorio (legacy, ya no participa de ninguna decisión).
            var saldoCuota = RedondearImporte(CalcularSaldoPendienteCuota(cuota));
            var totalACobrar = RedondearImporte(saldoCuota + punitorioPendiente);

            if (totalACobrar <= 0m)
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.Conflicto,
                    "La cuota no tiene saldo pendiente.");

            decimal montoBase;

            if (modo == ModoCobroCuota.CobroPrimeraCuota)
            {
                montoBase = totalACobrar;
            }
            else
            {
                var solicitado = RedondearImporte(montoSolicitado);

                if (solicitado <= 0m)
                    throw new PagoCuotaRechazadoException(
                        MotivoRechazoPagoCuota.SolicitudInvalida,
                        "El monto a pagar debe ser mayor a cero.");

                if (solicitado - totalACobrar > ToleranciaImportePago)
                    throw new PagoCuotaRechazadoException(
                        MotivoRechazoPagoCuota.SolicitudInvalida,
                        $"El monto a pagar no puede superar el saldo pendiente de la cuota ({totalACobrar:N2}).");

                // El adelanto cancela la cuota para reducir el plazo: no admite imputación
                // parcial. El pago normal sí, porque es una funcionalidad vigente del módulo.
                if (modo == ModoCobroCuota.AdelantoUltimaCuota &&
                    totalACobrar - solicitado > ToleranciaImportePago)
                    throw new PagoCuotaRechazadoException(
                        MotivoRechazoPagoCuota.SolicitudInvalida,
                        $"El adelanto cancela la cuota completa: el importe debe ser el saldo pendiente ({totalACobrar:N2}).");

                // Dentro de la tolerancia de redondeo se cobra el saldo exacto del servidor, para
                // que una diferencia decimal del cliente no deje la cuota impaga por centavos.
                montoBase = totalACobrar - solicitado <= ToleranciaImportePago ? totalACobrar : solicitado;
            }

            var (aplicadoPunitorio, aplicadoCuota, excedente) =
                DistribuirPago(montoBase, punitorioPendiente, saldoCuota);

            var (ajustePorcentaje, tipoPagoMedio) = await ObtenerAjusteMedioPagoAsync(medioPago);
            var recargoMedioPago = CalcularRecargoMedioPago(montoBase, ajustePorcentaje);

            return new CobroCuotaCalculado(
                montoBase,
                aplicadoPunitorio,
                aplicadoCuota,
                excedente,
                recargoMedioPago,
                tipoPagoMedio,
                ajustePorcentaje);
        }

        /// <summary>
        /// Distribuidor canónico de un pago entre punitorio aplicado pendiente y saldo de cuota
        /// (PUN-ML6, decisión de negocio congelada): prioridad estricta punitorio → cuota. Puro y
        /// reutilizado por los cuatro caminos de cobro (pago individual, múltiple, primera cuota,
        /// adelanto) — no se duplica esta lógica en ninguno.
        /// </summary>
        internal static (decimal AplicadoPunitorio, decimal AplicadoCuota, decimal Excedente) DistribuirPago(
            decimal importeDisponible, decimal punitorioPendiente, decimal saldoCuota)
        {
            var aplicadoPunitorio = Math.Min(importeDisponible, Math.Max(0m, punitorioPendiente));
            var remanente = importeDisponible - aplicadoPunitorio;
            var aplicadoCuota = Math.Min(remanente, Math.Max(0m, saldoCuota));
            var excedente = remanente - aplicadoCuota;
            return (aplicadoPunitorio, aplicadoCuota, excedente);
        }

        /// <summary>
        /// Verifica que el medio de pago esté habilitado. Si no existe configuración para el
        /// medio se mantiene el comportamiento vigente (ajuste 0%); solo se rechaza cuando la
        /// configuración existe y está desactivada.
        /// </summary>
        private async Task ValidarMedioPagoHabilitadoAsync(string medioPago)
        {
            if (!MediosPagoCredito.TipoPorMedio.TryGetValue(medioPago, out var tipoPago))
                return;

            var activo = await _context.ConfiguracionesPago
                .AsNoTracking()
                .Where(c => c.TipoPago == tipoPago && !c.IsDeleted)
                .Select(c => (bool?)c.Activo)
                .FirstOrDefaultAsync();

            if (activo == false)
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.SolicitudInvalida,
                    $"El medio de pago {medioPago} no está habilitado.");
        }

        private static decimal RedondearImporte(decimal valor) =>
            Math.Round(valor, 2, MidpointRounding.AwayFromZero);

        private static void ValidarRowVersionEsperada(byte[]? rowVersion)
        {
            if (rowVersion is not { Length: > 0 })
            {
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.SolicitudInvalida,
                    "La versión de la cuota es inválida. Recargá la pantalla.");
            }
        }

        private static void VerificarRowVersion(byte[] actual, byte[] esperada)
        {
            ValidarRowVersionEsperada(esperada);
            if (actual is null || !actual.AsSpan().SequenceEqual(esperada))
            {
                throw new PagoCuotaRechazadoException(
                    MotivoRechazoPagoCuota.Conflicto,
                    "La cuota cambió desde que fue consultada. Recargá e intentá nuevamente.");
            }
        }

        /// <summary>
        /// Fecha comercial actual expresada como <see cref="DateTime"/> a medianoche, para
        /// persistir en <see cref="Cuota.FechaPago"/> (columna <see cref="DateTime"/>, no
        /// <see cref="DateOnly"/>). Único punto de conversión — evita repetir
        /// <c>_reloj.HoyComercial.ToDateTime(TimeOnly.MinValue)</c> en cada call site.
        /// </summary>
        private DateTime FechaComercialComoDateTime() => _reloj.HoyComercial.ToDateTime(TimeOnly.MinValue);

        /// <summary>
        /// Marca de trazabilidad del adelanto sobre la cuota, respetando el límite de la columna.
        /// </summary>
        private static string ComponerObservacionAdelanto(string? observacionesOperador, DateOnly fechaComercial)
        {
            var etiqueta = $"[ADELANTO] Cuota adelantada el {fechaComercial:dd/MM/yyyy}";

            var observaciones = string.IsNullOrWhiteSpace(observacionesOperador)
                ? etiqueta
                : $"{etiqueta}. {observacionesOperador}";

            return observaciones.Length <= 500 ? observaciones : observaciones[..500];
        }

        /// <summary>
        /// Variantes del cobro de una cuota. Todas comparten validación, cálculo, transacción y
        /// registro en caja; solo cambian cómo se elige la cuota y qué autoridad tiene el importe
        /// enviado por el cliente.
        /// </summary>
        private enum ModoCobroCuota
        {
            /// <summary>Pago de una cuota indicada por el operador. Admite imputación parcial dentro de (0, saldo].</summary>
            PagoManual = 0,

            /// <summary>Cobro automático de la primera cuota al generar el crédito. Ignora el importe recibido.</summary>
            CobroPrimeraCuota = 1,

            /// <summary>Adelanto de la última cuota pendiente. Exige cancelar el saldo completo.</summary>
            AdelantoUltimaCuota = 2
        }

        /// <summary>
        /// Importe base, su distribución punitorio/cuota (PUN-ML6, <see cref="DistribuirPago"/>) y el
        /// ajuste del medio de pago, todo resuelto por el servidor.
        /// </summary>
        private sealed record CobroCuotaCalculado(
            decimal MontoBase,
            decimal AplicadoPunitorio,
            decimal AplicadoCuota,
            decimal Excedente,
            decimal RecargoMedioPago,
            TipoPago? TipoPago,
            decimal PorcentajeAjuste);

        /// <summary>Resultado de un cobro efectivamente aplicado y confirmado.</summary>
        private sealed record PagoCuotaAplicado(
            int CuotaId,
            int CreditoId,
            int NumeroCuota,
            decimal MontoBase,
            decimal AplicadoPunitorio,
            decimal AplicadoCuota,
            decimal RecargoMedioPago,
            string MedioPago,
            EstadoCuota Estado,
            decimal PunitorioRestante,
            decimal CapitalRestante,
            DateOnly FechaComercial,
            int MovimientoCajaId,
            int PagoCuotaId,
            string CuotaRowVersionBase64,
            decimal PorcentajeRecargoMedioPago)
        {
            public PagoCuotaDolaresInfo? Dolares { get; init; }
        }

        /// <inheritdoc />
        public async Task<CobroPrimeraCuotaResultado> CobrarPrimeraCuotaAlGenerarAsync(
            int creditoId,
            string? medioPago = null,
            string? comprobante = null,
            string? observaciones = null)
        {
            if (await EsCreditoEnDolaresAsync(creditoId))
                return CobroPrimeraCuotaResultado.NoAplica("El cobro de la primera cuota al confirmar no está disponible para créditos en dólares.");

            var credito = await _context.Creditos
                .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted))
                .FirstOrDefaultAsync(c => c.Id == creditoId && !c.IsDeleted);

            if (credito == null)
                return CobroPrimeraCuotaResultado.NoAplica("El crédito no existe.");

            // F2 server-authoritative: el medio se toma del parámetro explícito o, si viene vacío,
            // de la decisión persistida en la configuración del crédito. Sin medio no hay cobro.
            var medioElegido = !string.IsNullOrWhiteSpace(medioPago)
                ? medioPago
                : credito.MedioPagoPrimeraCuota;

            if (string.IsNullOrWhiteSpace(medioElegido))
                return CobroPrimeraCuotaResultado.NoAplica("No se definió el medio de pago de la primera cuota.");

            if (MediosPagoCredito.EsCheque(medioElegido))
                return CobroPrimeraCuotaResultado.NoAplica(MediosPagoCredito.MensajeChequeNoAdmitido);
            var medioNormalizado = NormalizarMedioPago(medioElegido);

            var primeraCuota = credito.Cuotas
                .OrderBy(c => c.NumeroCuota)
                .FirstOrDefault();

            if (primeraCuota == null)
                return CobroPrimeraCuotaResultado.NoAplica("El crédito no tiene cuotas generadas.");

            if (primeraCuota.Estado != EstadoCuota.Pendiente)
                return CobroPrimeraCuotaResultado.NoAplica("La primera cuota no está pendiente de cobro.");

            // "Vence hoy" según la fecha comercial de Argentina (autoridad única). No usar
            // DateTime.Today (zona del proceso) ni comparar contra UtcNow: la cuota se almacena a
            // medianoche y el punitorio se calcula con la misma fecha comercial (coherencia total).
            if (DateOnly.FromDateTime(primeraCuota.FechaVencimiento) != _reloj.HoyComercial)
                return CobroPrimeraCuotaResultado.NoAplica("La primera cuota no vence hoy.");

            // Precondición del cobro automático: si la cuota ya no tiene saldo, no aplica. Chequeo
            // rápido y suficiente (una primera cuota recién generada nunca tiene punitorio aplicado);
            // el importe efectivo y la autoridad real los resuelve RegistrarPagoCuotaAsync.
            if (CalcularSaldoPendienteCuota(primeraCuota) <= 0m)
                return CobroPrimeraCuotaResultado.NoAplica("La primera cuota no tiene saldo por cobrar.");

            var pago = new PagarCuotaViewModel
            {
                CreditoId = credito.Id,
                CuotaId = primeraCuota.Id,
                NumeroCuota = primeraCuota.NumeroCuota,
                FechaPago = _reloj.AhoraUtc,
                MedioPago = medioNormalizado,
                ComprobantePago = comprobante,
                Observaciones = observaciones
            };

            // CobroPrimeraCuota: el servidor ignora cualquier importe de entrada y cobra el
            // saldo real de la cuota, aplicando las mismas validaciones que el pago manual.
            var aplicado = await RegistrarPagoCuotaAsync(pago, ModoCobroCuota.CobroPrimeraCuota);

            if (aplicado == null)
            {
                return new CobroPrimeraCuotaResultado
                {
                    Estado = EstadoCobroPrimeraCuota.Error,
                    CuotaId = primeraCuota.Id,
                    NumeroCuota = primeraCuota.NumeroCuota,
                    MedioPago = medioNormalizado,
                    Mensaje = "No se pudo registrar el cobro de la primera cuota."
                };
            }

            return new CobroPrimeraCuotaResultado
            {
                Estado = EstadoCobroPrimeraCuota.Cobrada,
                CuotaId = aplicado.CuotaId,
                NumeroCuota = aplicado.NumeroCuota,
                MontoBase = aplicado.MontoBase,
                RecargoMedioPago = aplicado.RecargoMedioPago,
                MedioPago = aplicado.MedioPago
            };
        }

        public async Task<PagoMultipleCuotasResult> PagarCuotasAsync(
            PagoMultipleCuotasRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            if (request.ClienteId <= 0)
                throw new InvalidOperationException("El cliente es requerido.");

            var cuotaIdsRequest = request.CuotaIds ?? new List<int>();
            var cuotaIds = cuotaIdsRequest
                .Where(id => id > 0)
                .Distinct()
                .ToList();

            if (!cuotaIds.Any())
                throw new InvalidOperationException("Debe seleccionar al menos una cuota.");

            if (cuotaIds.Count != cuotaIdsRequest.Count)
                throw new InvalidOperationException("La selección contiene cuotas duplicadas o inválidas.");

            await ExigirSinCuotasEnDolaresAsync(cuotaIds, cancellationToken);

            var rowVersionsEsperadas = DecodificarRowVersionsPorCuota(request.RowVersionsPorCuota);

            var medioPago = NormalizarMedioPago(request.MedioPago);
            var observaciones = request.Observaciones?.Trim();
            var fechaPago = _reloj.AhoraUtc;
            var hoyComercial = _reloj.HoyComercial;
            var fechaPagoComercial = hoyComercial.ToDateTime(TimeOnly.MinValue);
            var usuario = _currentUserService.GetUsername();
            await ValidarMedioPagoHabilitadoAsync(medioPago);
            var (ajustePorcentajeMedio, tipoPagoMedio) = await ObtenerAjusteMedioPagoAsync(medioPago);

            var cajaActiva = await _cajaService.ObtenerAperturaActivaParaUsuarioAsync(usuario);
            if (cajaActiva == null)
                throw new InvalidOperationException("Debe existir una caja abierta para registrar el pago múltiple.");

            // Los créditos involucrados se resuelven ANTES de abrir la transacción (lectura sin tracking ni
            // locks retenidos): leerlos dentro, bajo SERIALIZABLE, dejaría locks compartidos sobre las
            // cuotas que bloquearían a una cancelación que ya retiene el crédito (deadlock evitable).
            var creditoIdsAfectados = await _context.Cuotas
                .AsNoTracking()
                .Where(c => cuotaIds.Contains(c.Id) && !c.IsDeleted)
                .Select(c => c.CreditoId)
                .Distinct()
                .ToListAsync(cancellationToken);

            await using var transaction = await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

            try
            {
                // QA-FIN-CONC-P0: locks del crédito en orden ascendente + re-comprobación de estado bajo lock.
                await CreditoConcurrencia.BloquearOrdenadosAsync(_context, creditoIdsAfectados, cancellationToken);
                foreach (var creditoIdAfectado in creditoIdsAfectados.OrderBy(x => x))
                    await AsegurarCreditoAdmiteCobrosAsync(creditoIdAfectado, cancellationToken);

                // El pago múltiple nunca es un cobro del acuerdo: ninguna de sus cuotas puede estar cubierta por uno activo.
                foreach (var cuotaIdSeleccionada in cuotaIds)
                    await AsegurarCuotaNoCubiertaPorAcuerdoAsync(cuotaIdSeleccionada, null, cancellationToken);

                // Una sola pasada de lectura+validación (incluye RowVersion) ANTES de tocar nada:
                // si una sola cuota falla acá, no se mutó ninguna todavía (rollback total real).
                var pagosPlanificados = await PlanificarPagoMultipleAsync(
                    request.ClienteId, cuotaIds, rowVersionsEsperadas, cancellationToken);

                foreach (var pago in pagosPlanificados)
                {
                    // Solo el componente de cuota mueve MontoPagado (libera cupo/capital); el de
                    // punitorio nunca lo toca.
                    pago.Cuota.MontoPagado += pago.Subtotal;
                    pago.Cuota.RecargoMedioPago += CalcularRecargoMedioPago(pago.Total, ajustePorcentajeMedio);
                    pago.Cuota.MedioPago = medioPago;

                    if (!string.IsNullOrWhiteSpace(observaciones))
                    {
                        pago.Cuota.Observaciones = CombinarObservacionesCuota(
                            pago.Cuota.Observaciones,
                            observaciones);
                    }

                    var punitorioPendienteDespues = Math.Max(0m, (pago.InfoPunitorio?.MontoPendiente ?? 0m) - pago.Mora);

                    // PUN-ML7 (corrección): misma autoridad única que el pago individual —
                    // EstadoCuotaResolver.Resolver, nunca una regla propia de este método.
                    pago.Cuota.Estado = EstadoCuotaResolver.Resolver(
                        pago.Cuota.Estado, pago.Cuota.FechaVencimiento, hoyComercial,
                        pago.Cuota.MontoPagado, pago.Cuota.MontoTotal, punitorioPendienteDespues);

                    // PUN-ML7: misma regla que el pago individual — FechaPago solo se establece al
                    // quedar Pagada, con la fecha comercial del servidor.
                    if (pago.Cuota.Estado == EstadoCuota.Pagada)
                        pago.Cuota.FechaPago = fechaPagoComercial;
                }

                await _context.SaveChangesAsync(cancellationToken);

                var pagosCuotaPorCuotaId = new Dictionary<int, PagoCuota>();
                var recargoPorCuotaId = new Dictionary<int, decimal>();

                foreach (var pago in pagosPlanificados)
                {
                    var recargoCuota = CalcularRecargoMedioPago(pago.Total, ajustePorcentajeMedio);
                    recargoPorCuotaId[pago.Cuota.Id] = recargoCuota;

                    var movimientoCaja = await _cajaService.RegistrarMovimientoCuotaAsync(
                        pago.Cuota.Id,
                        pago.Cuota.Credito.Numero,
                        pago.Cuota.NumeroCuota,
                        pago.Total,
                        recargoCuota,
                        tipoPagoMedio,
                        medioPago,
                        usuario,
                        cajaActiva.Id);

                    if (movimientoCaja == null)
                        throw new InvalidOperationException("Debe existir una caja abierta para registrar el pago múltiple.");

                    var aplicacionCobrada = pago.Mora > 0m ? pago.InfoPunitorio!.Aplicacion : null;

                    // PagarCuotasAsync siempre cancela el saldo completo de cada cuota (no admite
                    // imputación parcial): a diferencia del pago manual, acá la composición
                    // cuota/punitorio es siempre evidencia directa, nunca ambigua.
                    var pagoCuota = new PagoCuota
                    {
                        CuotaId = pago.Cuota.Id,
                        FechaPagoComercial = hoyComercial,
                        ImporteTotal = pago.Total,
                        ImporteAplicadoCuota = pago.Subtotal,
                        ImporteAplicadoPunitorio = pago.Mora,
                        PunitorioAplicadoId = aplicacionCobrada?.Id,
                        MovimientoCajaId = movimientoCaja.Id,
                        MedioPago = medioPago,
                        Origen = OrigenPagoCuota.RegistradoPorSistema,
                        Estado = EstadoPagoCuota.Aplicado,
                        HistorialCompleto = true,
                        MotivoIncompleto = null
                    };
                    _context.PagosCuota.Add(pagoCuota);
                    pagosCuotaPorCuotaId[pago.Cuota.Id] = pagoCuota;
                }

                await _context.SaveChangesAsync(cancellationToken);

                foreach (var pago in pagosPlanificados.Where(p => p.Mora > 0m))
                {
                    var aplicacion = pago.InfoPunitorio!.Aplicacion;
                    var montoPagadoAplicacion = pago.InfoPunitorio.MontoPagado + pago.Mora;
                    aplicacion.Estado = PunitorioService.ResolverEstadoAplicado(aplicacion.Importe, montoPagadoAplicacion);
                }

                if (pagosPlanificados.Any(p => p.Mora > 0m))
                    await _context.SaveChangesAsync(cancellationToken);

                var creditoIds = pagosPlanificados
                    .Select(p => p.Cuota.CreditoId)
                    .Distinct()
                    .ToList();

                foreach (var creditoId in creditoIds)
                {
                    await RecalcularSaldoCreditoAsync(creditoId);
                }

                await RecalcularPuntajeClientePorPagoAsync(request.ClienteId, cancellationToken);

                await EmitirDocumentosPagoAsync(pagosCuotaPorCuotaId.Values.Select(p => p.Id).ToList());

                await transaction.CommitAsync(cancellationToken);

                var recargoTotal = recargoPorCuotaId.Values.Sum();

                var result = new PagoMultipleCuotasResult
                {
                    ClienteId = request.ClienteId,
                    CuotaIds = pagosPlanificados.Select(p => p.Cuota.Id).ToList(),
                    CreditoIds = creditoIds,
                    CantidadCuotas = pagosPlanificados.Count,
                    CantidadCreditos = creditoIds.Count,
                    Subtotal = pagosPlanificados.Sum(p => p.Subtotal),
                    MoraTotal = pagosPlanificados.Sum(p => p.Mora),
                    TotalPagado = pagosPlanificados.Sum(p => p.Total),
                    RecargoTotal = recargoTotal,
                    TotalCaja = pagosPlanificados.Sum(p => p.Total) + recargoTotal,
                    PorcentajeRecargoMedioPago = ajustePorcentajeMedio,
                    FechaPago = fechaPago,
                    PagoCuotaIdRecibo = pagosCuotaPorCuotaId.Count == 0 ? null : pagosCuotaPorCuotaId.Values.Min(p => p.Id),
                    Cuotas = pagosPlanificados
                        .Select(p => new PagoMultipleCuotaResult
                        {
                            CuotaId = p.Cuota.Id,
                            CreditoId = p.Cuota.CreditoId,
                            CreditoNumero = p.Cuota.Credito.Numero,
                            NumeroCuota = p.Cuota.NumeroCuota,
                            Subtotal = p.Subtotal,
                            Mora = p.Mora,
                            TotalPagado = p.Total,
                            Estado = p.Cuota.Estado.ToString(),
                            PagoCuotaId = pagosCuotaPorCuotaId[p.Cuota.Id].Id,
                            RecargoMedioPago = recargoPorCuotaId[p.Cuota.Id],
                            TotalCaja = p.Total + recargoPorCuotaId[p.Cuota.Id]
                        })
                        .ToList()
                };

                _logger.LogInformation(
                    "Pago múltiple registrado para cliente {ClienteId}: {CantidadCuotas} cuotas, {CantidadCreditos} créditos, total {Total:N2}",
                    request.ClienteId,
                    result.CantidadCuotas,
                    result.CantidadCreditos,
                    result.TotalPagado);

                return result;
            }
            catch (PagoCuotaRechazadoException ex)
            {
                // RowVersion faltante/desactualizada (409) o dato inválido (400) de alguna de las
                // cuotas: nada se persistió todavía (el rechazo ocurre en PlanificarPagoMultipleAsync,
                // antes de la primera escritura), así que el rollback no revierte nada además de la
                // propia transacción vacía — cero pagos parciales, cero movimientos, cero cupo liberado.
                await transaction.RollbackAsync(CancellationToken.None);
                _logger.LogWarning(
                    "Pago múltiple rechazado para cliente {ClienteId}: {Motivo}",
                    request.ClienteId,
                    ex.Message);
                throw;
            }
            catch (DbUpdateConcurrencyException ex)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _logger.LogWarning(
                    ex,
                    "Conflicto de concurrencia al registrar pago múltiple para cliente {ClienteId}. Cuotas: {CuotaIds}",
                    request.ClienteId,
                    string.Join(", ", cuotaIds));
                throw new InvalidOperationException("Una o más cuotas fueron modificadas por otro usuario. Recargá la cartera e intentá nuevamente.", ex);
            }
            catch (Exception ex) when (EsConflictoTransitorioDeBase(ex))
            {
                // Dos pagos múltiples simultáneos sobre alguna cuota compartida: la transacción
                // serializable que pierde es rechazo por concurrencia, no un error interno.
                await transaction.RollbackAsync(CancellationToken.None);
                _logger.LogWarning(
                    ex,
                    "Conflicto de concurrencia en base al registrar pago múltiple para cliente {ClienteId}. Cuotas: {CuotaIds}",
                    request.ClienteId,
                    string.Join(", ", cuotaIds));
                throw new InvalidOperationException("El pago se cruzó con otra operación sobre alguna de las cuotas. Recargá la cartera e intentá nuevamente.", ex);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _logger.LogError(
                    ex,
                    "Error al registrar pago múltiple para cliente {ClienteId}. Cuotas: {CuotaIds}",
                    request.ClienteId,
                    string.Join(", ", cuotaIds));
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<PagoMultiplePreviewResultado> PrevisualizarPagoMultipleAsync(
            int clienteId,
            List<int> cuotaIds,
            string medioPago,
            CancellationToken cancellationToken = default)
        {
            if (clienteId <= 0)
                throw new InvalidOperationException("El cliente es requerido.");

            var cuotaIdsFiltrados = (cuotaIds ?? new List<int>())
                .Where(id => id > 0)
                .Distinct()
                .ToList();

            if (!cuotaIdsFiltrados.Any())
                throw new InvalidOperationException("Debe seleccionar al menos una cuota.");

            await ExigirSinCuotasEnDolaresAsync(cuotaIdsFiltrados, cancellationToken);

            var medioNormalizado = NormalizarMedioPago(medioPago);
            await ValidarMedioPagoHabilitadoAsync(medioNormalizado);
            var (ajustePorcentajeMedio, _) = await ObtenerAjusteMedioPagoAsync(medioNormalizado);

            // Read-only: mismo cálculo que la confirmación (misma autoridad), sin RowVersion (el
            // preview no exige haber leído antes) y sin abrir transacción — no muta nada.
            var planificados = await PlanificarPagoMultipleAsync(
                clienteId, cuotaIdsFiltrados, rowVersionsEsperadas: null, cancellationToken);

            var cuotasPreview = planificados
                .Select(p =>
                {
                    var recargo = CalcularRecargoMedioPago(p.Total, ajustePorcentajeMedio);
                    return new PagoMultiplePreviewCuotaResultado(
                        p.Cuota.Id,
                        p.Cuota.CreditoId,
                        p.Cuota.Credito.Numero,
                        p.Cuota.NumeroCuota,
                        p.Subtotal,
                        p.Mora,
                        p.Total,
                        recargo,
                        p.Total + recargo,
                        Convert.ToBase64String(p.Cuota.RowVersion));
                })
                .ToList();

            return new PagoMultiplePreviewResultado(
                clienteId,
                cuotasPreview,
                cuotasPreview.Sum(c => c.CapitalPendiente),
                cuotasPreview.Sum(c => c.PunitorioAplicadoPendiente),
                cuotasPreview.Sum(c => c.RecargoMedioPago),
                cuotasPreview.Sum(c => c.TotalCaja),
                _reloj.HoyComercial,
                ajustePorcentajeMedio);
        }

        /// <summary>
        /// Camino canónico único de lectura y validación del pago múltiple: resuelve las cuotas,
        /// valida pertenencia/estado/RowVersion y calcula la composición punitorio→capital de cada
        /// una (mismo <see cref="DistribuirPago"/> que el resto de los caminos de cobro). Usado por
        /// <see cref="PagarCuotasAsync"/> (dentro de la transacción) y por
        /// <see cref="PrevisualizarPagoMultipleAsync"/> (read-only, sin transacción) — cero
        /// duplicación de la regla de negocio entre preview y confirmación.
        /// </summary>
        /// <param name="rowVersionsEsperadas">
        /// <c>null</c> en el preview (no exige haber leído antes). En la confirmación, obligatorio
        /// para cada cuota: falta una entrada o no coincide con el valor real → rechazo total, sin
        /// mutar nada (esta validación corre antes de la primera escritura).
        /// </param>
        private async Task<List<PagoMultiplePlanItem>> PlanificarPagoMultipleAsync(
            int clienteId,
            List<int> cuotaIds,
            IReadOnlyDictionary<int, byte[]>? rowVersionsEsperadas,
            CancellationToken cancellationToken)
        {
            var cuotas = await _context.Cuotas
                .Include(c => c.Credito)
                    .ThenInclude(c => c.Cliente)
                .Where(c => cuotaIds.Contains(c.Id) &&
                            !c.IsDeleted &&
                            !c.Credito.IsDeleted &&
                            c.Credito.Cliente != null)
                .ToListAsync(cancellationToken);

            var cuotasEncontradas = cuotas.Select(c => c.Id).ToHashSet();
            var cuotasFaltantes = cuotaIds
                .Where(id => !cuotasEncontradas.Contains(id))
                .ToList();

            if (cuotasFaltantes.Any())
                throw new InvalidOperationException($"No se encontraron cuotas seleccionadas: {string.Join(", ", cuotasFaltantes)}.");

            var clienteIds = cuotas
                .Select(c => c.Credito.ClienteId)
                .Distinct()
                .ToList();

            if (clienteIds.Count != 1 || clienteIds[0] != clienteId)
                throw new InvalidOperationException("Todas las cuotas seleccionadas deben pertenecer al cliente indicado.");

            var pagosPlanificados = new List<PagoMultiplePlanItem>();

            foreach (var cuota in cuotas.OrderBy(c => c.CreditoId).ThenBy(c => c.NumeroCuota))
            {
                if (rowVersionsEsperadas is not null)
                {
                    if (!rowVersionsEsperadas.TryGetValue(cuota.Id, out var esperado))
                        throw new PagoCuotaRechazadoException(
                            MotivoRechazoPagoCuota.SolicitudInvalida,
                            $"Falta la versión de la cuota #{cuota.NumeroCuota} del crédito {cuota.Credito.Numero}. Recargá la cartera e intentá nuevamente.");

                    VerificarRowVersion(cuota.RowVersion, esperado);
                }

                if (cuota.Estado == EstadoCuota.Pagada)
                    throw new InvalidOperationException($"La cuota #{cuota.NumeroCuota} del crédito {cuota.Credito.Numero} ya está pagada.");

                if (cuota.Estado == EstadoCuota.Cancelada)
                    throw new InvalidOperationException($"La cuota #{cuota.NumeroCuota} del crédito {cuota.Credito.Numero} está cancelada.");

                // PUN-ML6: punitorio pendiente exclusivamente desde una aplicación autorizada
                // previa — nunca recalculado acá. PagarCuotasAsync siempre cancela el saldo
                // completo de cada cuota (no admite imputación parcial), así que el importe
                // disponible para el distribuidor es directamente el total de esa cuota.
                var infoPunitorio = await _punitorioService.ObtenerAplicacionActivaConProgresoAsync(cuota.Id, cancellationToken);
                var punitorioPendiente = infoPunitorio?.MontoPendiente ?? 0m;
                var saldoCuota = CalcularSaldoPendienteCuota(cuota);
                var total = RedondearImporte(saldoCuota + punitorioPendiente);

                if (total <= 0)
                    throw new InvalidOperationException($"La cuota #{cuota.NumeroCuota} del crédito {cuota.Credito.Numero} no tiene saldo pendiente.");

                var (mora, subtotal, _) = DistribuirPago(total, punitorioPendiente, saldoCuota);

                pagosPlanificados.Add(new PagoMultiplePlanItem(cuota, infoPunitorio, subtotal, mora, total));
            }

            return pagosPlanificados;
        }

        /// <summary>
        /// Decodifica y valida el mapa RowVersion del pago múltiple. Una entrada con Base64
        /// malformado se trata como versión inválida (mismo criterio que
        /// <see cref="ValidarRowVersionEsperada"/> en el pago individual/adelanto) — se detecta acá,
        /// antes de abrir la transacción, para no depender de que el mensaje de error identifique la
        /// cuota exacta más adelante.
        /// </summary>
        private static Dictionary<int, byte[]> DecodificarRowVersionsPorCuota(
            IReadOnlyDictionary<int, string>? rowVersionsPorCuota)
        {
            var resultado = new Dictionary<int, byte[]>();
            foreach (var (cuotaId, base64) in rowVersionsPorCuota ?? new Dictionary<int, string>())
            {
                if (string.IsNullOrWhiteSpace(base64))
                    continue;

                try
                {
                    var bytes = Convert.FromBase64String(base64);
                    if (bytes.Length == 8)
                        resultado[cuotaId] = bytes;
                }
                catch (FormatException)
                {
                    // Queda sin entrada válida: PlanificarPagoMultipleAsync lo rechaza como
                    // "falta la versión de la cuota" al no encontrarla en el diccionario.
                }
            }

            return resultado;
        }

        /// <summary>Cuota planificada dentro de un pago múltiple, con su composición punitorio→capital ya resuelta.</summary>
        private sealed record PagoMultiplePlanItem(
            Cuota Cuota,
            PunitorioAplicadoProgreso? InfoPunitorio,
            decimal Subtotal,
            decimal Mora,
            decimal Total);

        /// <inheritdoc/>
        public async Task<bool> AdelantarCuotaAsync(PagarCuotaViewModel pago)
        {
            if (pago == null)
                throw new ArgumentNullException(nameof(pago));

            // Mismo camino canónico que el pago normal: el servidor resuelve la cuota (la última
            // pendiente del plan), recalcula saldo, recargo, total y estado, y registra caja
            // dentro de la misma transacción. Del cliente no se toma ningún importe derivado.
            var aplicado = await RegistrarPagoCuotaAsync(pago, ModoCobroCuota.AdelantoUltimaCuota);

            if (aplicado == null)
            {
                _logger.LogWarning("No hay cuota adelantable en el crédito {CreditoId}", pago.CreditoId);
                return false;
            }

            // Se devuelve al modelo la cuota realmente adelantada para que la confirmación al
            // operador no repita el número que había enviado el formulario.
            pago.CuotaId = aplicado.CuotaId;
            pago.NumeroCuota = aplicado.NumeroCuota;

            _logger.LogInformation(
                "Cuota #{NumeroCuota} adelantada en crédito {CreditoId}. Monto: {Monto:C2}",
                aplicado.NumeroCuota, pago.CreditoId, aplicado.MontoBase);

            return true;
        }

        public async Task<List<CuotaViewModel>> GetCuotasVencidasAsync()
        {
            try
            {
                // Vencidas = vencimiento anterior a la fecha comercial actual (Argentina).
                var inicioHoy = _reloj.InicioDiaComercial;
                var cuotas = await _context.Cuotas
                    .ConCreditosEnDolares()
                    .AsNoTracking()
                    .Include(c => c.Credito)
                        .ThenInclude(cr => cr.Cliente)
                    .Where(c => !c.IsDeleted &&
                               !c.Credito.IsDeleted &&
                               c.FechaVencimiento < inicioHoy &&
                               (c.Estado == EstadoCuota.Pendiente || c.Estado == EstadoCuota.Parcial || c.Estado == EstadoCuota.Vencida))
                    .OrderBy(c => c.FechaVencimiento)
                    .ToListAsync();

                var modelos = _mapper.Map<List<CuotaViewModel>>(cuotas);
                await CompletarEquivalenteEnPesosAsync(modelos);
                return modelos;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener cuotas vencidas");
                throw;
            }
        }

        /// <summary>
        /// PUN-ML7: sincronización persistente Pendiente→Vencida, centralizada sobre
        /// <see cref="EstadoCuotaResolver.Resolver"/> — no por invocarlo por fila (sería un
        /// <c>SELECT</c>+<c>N</c> updates para una tabla potencialmente grande), sino porque su
        /// condición SQL es la traducción exacta de la misma regla: para una cuota <c>Pendiente</c>
        /// el resolver garantiza <c>montoPagado==0</c> (invariante mantenido por todo escritor de
        /// <see cref="Cuota.Estado"/> en este servicio y en <see cref="PunitorioService"/>), así que
        /// <c>Resolver(Pendiente, fv, fc, 0, total, 0)</c> vale <c>Vencida</c> exactamente cuando
        /// <see cref="EstadoCuotaResolver.EsVencidaPorFecha"/> es verdadero — la misma frontera que
        /// expresa <c>FechaVencimiento &lt; InicioDiaComercial</c> abajo (ver
        /// <c>EstadoCuotaResolverActualizarEstadoCuotasEquivalenciaTests</c> para la prueba de esta
        /// equivalencia). No se recategorizan cuotas <c>Parcial</c>: por diseño (ver
        /// <see cref="EstadoCuotaResolver.Resolver"/>) una cuota con pago parcial nunca pasa a
        /// <c>Vencida</c>, sea cual sea la fecha — sigue <c>Parcial</c>, que ya se incluye junto con
        /// <c>Vencida</c> en todo query de "cuotas impagas" del sistema (evidencia: <c>GetCuotasVencidasAsync</c>,
        /// <c>CreditoUiQueryService</c>, etc.). No toca estados terminales (<c>Cancelada</c> ni
        /// <c>Pagada</c> quedan fuera del <c>WHERE</c>), no recalcula punitorios ni escribe
        /// <see cref="Cuota.MontoPunitorio"/>. Idempotente y segura ante concurrencia: repetir la
        /// misma corrida el mismo día no cambia nada (el <c>WHERE</c> ya no matchea las filas que
        /// actualizó la corrida anterior) y dos ejecuciones simultáneas son un <c>UPDATE</c> por
        /// filas SQL estándar, sin condición de carrera con un cobro (que exige <c>Estado</c> no
        /// terminal y recalcula su propio estado dentro de su propia transacción serializable).
        /// </summary>
        public async Task ActualizarEstadoCuotasAsync()
        {
            try
            {
                // Solo cuotas cuyo vencimiento es anterior a la fecha comercial actual (Argentina).
                var inicioHoy = _reloj.InicioDiaComercial;
                var now = _reloj.AhoraUtc;

                await _context.Cuotas
                    .Where(c => !c.IsDeleted &&
                               c.FechaVencimiento < inicioHoy &&
                               c.Estado == EstadoCuota.Pendiente)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(c => c.Estado, EstadoCuota.Vencida)
                        .SetProperty(c => c.UpdatedAt, now));

                // Fase 4.3: las cuotas de créditos en dólares pasan a Vencida por fecha con la misma regla, pero esta escritura masiva no pasa por la barrera de
                // guardado: por eso exige explícitamente la compuerta abierta (con la compuerta cerrada no se toca ninguna cuota en dólares).
                if (_compuertaDolares is not null && await _compuertaDolares.MotivoDeBloqueoAsync(OperacionCreditoDolares.Cobrar) is null)
                {
                    await _context.Cuotas
                        .ConCreditosEnDolares()
                        .Where(c => !c.IsDeleted &&
                                   c.Credito.Modalidad == ModalidadCredito.Dolares &&
                                   c.FechaVencimiento < inicioHoy &&
                                   c.Estado == EstadoCuota.Pendiente)
                        .ExecuteUpdateAsync(setters => setters
                            .SetProperty(c => c.Estado, EstadoCuota.Vencida)
                            .SetProperty(c => c.UpdatedAt, now));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar estado de cuotas");
                throw;
            }
        }

        /// <summary>
        /// PUN-ML7: consulta histórica derivada — reconstruye el <see cref="EstadoCuota"/> que
        /// habría resuelto el sistema en <paramref name="fecha"/>, ignorando cualquier pago o
        /// aplicación/anulación de punitorio posterior. Solo lectura (<c>AsNoTracking</c>): nunca
        /// escribe <see cref="Cuota.Estado"/>/<see cref="Cuota.FechaPago"/> ni aplica/anula punitorios
        /// — no debe mezclarse con <see cref="ActualizarEstadoCuotasAsync"/> (esa es la única
        /// sincronización persistente).
        ///
        /// Limitaciones documentadas: (1) una cuota actualmente <see cref="EstadoCuota.Cancelada"/>
        /// se reporta Cancelada en cualquier fecha histórica — el modelo no guarda cuándo se canceló,
        /// y tratarla como reabierta hacia el pasado sería peor (contrato: terminal no se reabre).
        /// (2) filas de <see cref="PagoCuota"/> con <c>HistorialCompleto=false</c> (backfill sin
        /// composición confiable, PUN-ML2) aportan 0 a capital histórico — mismo criterio conservador
        /// que el resto del ledger, documentado ahí.
        /// </summary>
        public async Task<EstadoCuota> ResolverEstadoCuotaHistoricoAsync(int cuotaId, DateOnly fecha)
        {
            var cuota = await _context.Cuotas
                .AsNoTracking()
                .Include(c => c.Pagos)
                .FirstOrDefaultAsync(c => c.Id == cuotaId && !c.IsDeleted)
                ?? throw new KeyNotFoundException($"Cuota #{cuotaId} no encontrada.");

            if (cuota.Estado == EstadoCuota.Cancelada)
                return EstadoCuota.Cancelada;

            var montoPagadoHistorico = cuota.Pagos
                .Where(p => p.Estado == EstadoPagoCuota.Aplicado && p.FechaPagoComercial <= fecha)
                .Sum(p => p.ImporteAplicadoCuota ?? 0m);

            var aplicaciones = await _context.PunitoriosAplicados
                .AsNoTracking()
                .Where(p => p.CuotaId == cuotaId && p.FechaCalculo <= fecha)
                .ToListAsync();

            decimal punitorioPendienteHistorico = 0m;
            foreach (var aplicacion in aplicaciones)
            {
                // Vigente a esa fecha: no fue anulada, o la anulación ocurrió después (en UTC — se
                // compara contra el cierre del día comercial consultado, igual que FechaAplicacion).
                var limiteFecha = fecha.ToDateTime(TimeOnly.MaxValue);
                var vigenteEnFecha = aplicacion.Estado != EstadoPunitorioAplicado.Anulado ||
                    (aplicacion.FechaAnulacion.HasValue && aplicacion.FechaAnulacion.Value > limiteFecha);

                if (!vigenteEnFecha)
                    continue;

                var pagadoHistorico = cuota.Pagos
                    .Where(p => p.Estado == EstadoPagoCuota.Aplicado &&
                                p.FechaPagoComercial <= fecha &&
                                p.PunitorioAplicadoId == aplicacion.Id)
                    .Sum(p => p.ImporteAplicadoPunitorio ?? 0m);

                punitorioPendienteHistorico += Math.Max(0m, aplicacion.Importe - pagadoHistorico);
            }

            return EstadoCuotaResolver.Resolver(
                cuota.Estado, cuota.FechaVencimiento, fecha, montoPagadoHistorico, cuota.MontoTotal, punitorioPendienteHistorico);
        }

        #endregion

        #region Cálculos Financieros

        public async Task<bool> RecalcularSaldoCreditoAsync(int creditoId)
        {
            try
            {
                var credito = await _context.Creditos
                    .ConCreditosEnDolares()
                    .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted))
                    .Include(c => c.Cliente)
                    .FirstOrDefaultAsync(c => c.Id == creditoId &&
                                              !c.IsDeleted &&
                                              c.Cliente != null);

                if (credito == null)
                    return false;

                if (credito.Modalidad == ModalidadCredito.Dolares)
                    return await RecalcularSaldoCreditoEnDolaresAsync(credito);

                // Calcular saldo pendiente de capital para liberar cupo en función de amortización real.
                credito.SaldoPendiente = credito.Cuotas
                    .Where(c => c.Estado != EstadoCuota.Cancelada)
                    .Sum(CalcularCapitalPendienteCuota);

                // Verificar si todas las cuotas están pagadas
                if (credito.Cuotas.All(c => c.Estado == EstadoCuota.Pagada || c.Estado == EstadoCuota.Cancelada))
                {
                    credito.Estado = EstadoCredito.Finalizado;
                    credito.FechaFinalizacion = DateTime.UtcNow;
                }
                else if (credito.Estado == EstadoCredito.Aprobado && credito.Cuotas.Any(c => c.Estado == EstadoCuota.Pagada))
                {
                    credito.Estado = EstadoCredito.Activo;
                }

                await _context.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al recalcular saldo del crédito: {CreditoId}", creditoId);
                throw;
            }
        }

        /// <summary>
        /// Recalcula PuntajeCliente reusando ClienteScoringService y audita el cambio en
        /// ClientePuntajeHistorial solo si el puntaje efectivamente cambió.
        /// </summary>
        private async Task RecalcularPuntajeClientePorPagoAsync(int clienteId, CancellationToken cancellationToken = default)
        {
            await _clienteScoringService.RecalcularYAuditarAsync(
                clienteId,
                origen: "RecalculoAutomaticoPago",
                observacion: "Recalculo automático por pago de cuota",
                registradoPor: _currentUserService.GetUsername(),
                ct: cancellationToken);
        }

        #endregion

        #region Métodos Privados

        private static string NormalizarMedioPago(string? medioPago)
        {
            var valor = medioPago?.Trim();
            if (string.IsNullOrWhiteSpace(valor))
                throw new InvalidOperationException("El medio de pago es requerido.");

            // D5: el cheque no es un medio válido para cuotas (único punto de entrada de todos los caminos de cobro).
            if (MediosPagoCredito.EsCheque(valor))
                throw new PagoCuotaRechazadoException(MotivoRechazoPagoCuota.SolicitudInvalida, MediosPagoCredito.MensajeChequeNoAdmitido);

            if (MediosPagoCredito.TryNormalizar(valor, out var medioPagoPermitido))
                return medioPagoPermitido;

            throw new InvalidOperationException(
                $"Medio de pago inválido. Valores permitidos: {string.Join(", ", MediosPagoCredito.Nombres)}.");
        }

        private async Task CargarProductosAsociadosAsync(IReadOnlyCollection<CreditoViewModel> creditos)
        {
            if (creditos.Count == 0)
                return;

            var creditoIds = creditos
                .Select(c => c.Id)
                .Where(id => id > 0)
                .Distinct()
                .ToList();

            if (creditoIds.Count == 0)
                return;

            var detalles = await _context.Ventas
                .AsNoTracking()
                .Where(v => !v.IsDeleted &&
                            v.CreditoId.HasValue &&
                            creditoIds.Contains(v.CreditoId.Value))
                .SelectMany(
                    v => v.Detalles.Where(d => !d.IsDeleted),
                    (venta, detalle) => new
                    {
                        CreditoId = venta.CreditoId!.Value,
                        detalle.ProductoId,
                        // Identidad histórica: snapshot al momento de la venta → relación viva sólo
                        // para filas legacy. El fallback "Producto #<id>" se aplica abajo. Micro-lote 5.
                        ProductoNombre = detalle.ProductoNombreAlMomento != null
                            ? detalle.ProductoNombreAlMomento
                            : (detalle.Producto != null ? detalle.Producto.Nombre : null),
                        ProductoCodigo = detalle.ProductoCodigoAlMomento != null
                            ? detalle.ProductoCodigoAlMomento
                            : (detalle.Producto != null ? detalle.Producto.Codigo : null),
                        detalle.Cantidad,
                        Total = detalle.SubtotalFinal != 0 ? detalle.SubtotalFinal : detalle.Subtotal
                    })
                .ToListAsync();

            var productosPorCredito = detalles
                .GroupBy(d => d.CreditoId)
                .ToDictionary(
                    grupo => grupo.Key,
                    grupo => grupo
                        .GroupBy(d => new
                        {
                            d.ProductoId,
                            d.ProductoNombre,
                            d.ProductoCodigo
                        })
                        .Select(producto => new CreditoProductoAsociadoViewModel
                        {
                            ProductoId = producto.Key.ProductoId,
                            ProductoNombre = string.IsNullOrWhiteSpace(producto.Key.ProductoNombre)
                                ? $"Producto #{producto.Key.ProductoId}"
                                : producto.Key.ProductoNombre,
                            ProductoCodigo = producto.Key.ProductoCodigo,
                            Cantidad = producto.Sum(x => x.Cantidad),
                            Total = producto.Sum(x => x.Total)
                        })
                        .OrderBy(p => p.ProductoNombre)
                        .ToList());

            foreach (var credito in creditos)
            {
                credito.ProductosAsociados = productosPorCredito.TryGetValue(credito.Id, out var productos)
                    ? productos
                    : new List<CreditoProductoAsociadoViewModel>();
            }
        }

        /// <summary>
        /// Saldo pendiente de la cuota en sí (capital + interés originales, sin punitorio: PUN-ML6
        /// lo trackea por separado vía <c>PunitorioAplicado</c>/<c>IPunitorioService</c>).
        /// </summary>
        private static decimal CalcularSaldoPendienteCuota(Cuota cuota)
        {
            return cuota.MontoTotal - cuota.MontoPagado;
        }

        private static string CombinarObservacionesCuota(string? observacionesActuales, string observacionesNuevas)
        {
            var observaciones = string.IsNullOrWhiteSpace(observacionesActuales)
                ? observacionesNuevas
                : $"{observacionesActuales}{Environment.NewLine}{observacionesNuevas}";

            return observaciones.Length <= 500
                ? observaciones
                : observaciones[..500];
        }

        /// <summary>
        /// Capital amortizado pendiente de la cuota (proporcional a lo pagado). Es distinto de
        /// <see cref="CalcularSaldoPendienteCuota"/> (capital + interés a cobrar): éste libera cupo
        /// del crédito (<c>SaldoPendiente</c>), aquél es lo que el cliente debe pagar de la cuota.
        /// </summary>
        private static decimal CalcularCapitalPendienteCuota(Cuota cuota)
        {
            if (cuota.MontoCapital <= 0)
            {
                return 0m;
            }

            if (cuota.MontoTotal <= 0)
            {
                return cuota.Estado == EstadoCuota.Pagada ? 0m : cuota.MontoCapital;
            }

            var montoPagado = Math.Max(0m, cuota.MontoPagado);
            var proporcionCapital = cuota.MontoCapital / cuota.MontoTotal;
            var capitalPagadoEstimado = Math.Min(cuota.MontoCapital, montoPagado * proporcionCapital);
            capitalPagadoEstimado = Math.Round(capitalPagadoEstimado, 2, MidpointRounding.AwayFromZero);

            var capitalPendiente = cuota.MontoCapital - capitalPagadoEstimado;
            capitalPendiente = Math.Round(capitalPendiente, 2, MidpointRounding.AwayFromZero);

            return capitalPendiente > 0m ? capitalPendiente : 0m;
        }

        private async Task<string> GenerarNumeroCreditoAsync()
        {
            // 4.6: el número se deriva del último Id de TODA la tabla (créditos en dólares y eliminados incluidos): el índice único IX_Creditos_Numero
            // abarca todas las filas y, con el filtro SoloPesosFijos, un crédito en dólares posterior hacía repetir el número.
            var ultimoId = await _context.Creditos.ConEliminadosYCreditosEnDolares()
                .OrderByDescending(c => c.Id)
                .Select(c => (int?)c.Id)
                .FirstOrDefaultAsync();

            var numero = (ultimoId ?? 0) + 1;
            var prefijo = await PrefijosNumeracion.ObtenerAsync(_context, TipoPrefijoNumeracion.Credito);
            return $"{prefijo}-{DateTime.UtcNow:yyyyMM}-{numero:D6}";
        }

        private async Task ValidarMontoDentroDelDisponibleAsync(
            int clienteId,
            decimal montoSolicitado,
            CancellationToken cancellationToken = default)
        {
            if (montoSolicitado <= 0)
                return;

            var disponible = await _creditoDisponibleService.CalcularDisponibleAsync(clienteId, cancellationToken);
            if (montoSolicitado <= disponible.Disponible)
                return;

            throw new CreditoDisponibleException(
                $"Excede el crédito disponible por puntaje. Disponible: {disponible.Disponible:C2}. Ajuste el monto, cambie método de pago o actualice puntaje/límites.");
        }

        #endregion

        #region Configuración de crédito

        public async Task ConfigurarCreditoAsync(ConfiguracionCreditoComando cmd)
        {
            // PROMPT 96: mismo orden de locks que ConfirmarVentaCreditoAsync/Cancelar/Pagos (Crédito PRIMERO).
            // Sin esto, el SaveChanges de abajo escribe Contrato -> Crédito -> Venta en un único batch y toma
            // X sobre el contrato ANTES de pedir el crédito, mientras Confirmar retiene el crédito y luego lee
            // el contrato: deadlock (SQL 1205, RCSI OFF). Si la víctima es Configurar, el controller (que solo
            // captura rechazo y DbUpdateConcurrencyException) lo propaga como HTTP 500. Con el lock tomado antes
            // de leer, ambas operaciones se serializan por el crédito y
            // Configurar relee el estado ya comprometido por Confirmar (el RowVersion queda como segunda defensa).
            await using var transaccionPropia = _context.Database.CurrentTransaction == null
                ? await _context.Database.BeginTransactionAsync()
                : null;
            await CreditoConcurrencia.BloquearAsync(_context, cmd.CreditoId);

            var credito = await _context.Creditos
                .ConCreditosEnDolares()
                .FirstOrDefaultAsync(c => c.Id == cmd.CreditoId && !c.IsDeleted);

            if (credito == null)
                throw new ConfiguracionCreditoRechazadaException(
                    MotivoRechazoConfiguracionCreditoServicio.NoEncontrado,
                    $"Crédito {cmd.CreditoId} no encontrado.");

            // Defensa en profundidad: el controller ya valida, pero el servicio no confía en que
            // sus callers lo hayan hecho. El estado se revisa sobre la entidad recién leída (el
            // RowVersion del SaveChanges cubre una transición concurrente a Generado/Activo).
            if (credito.Estado is not (EstadoCredito.PendienteConfiguracion
                                      or EstadoCredito.Solicitado
                                      or EstadoCredito.Configurado))
                throw new ConfiguracionCreditoRechazadaException(
                    MotivoRechazoConfiguracionCreditoServicio.Conflicto,
                    $"El crédito no puede configurarse en estado {credito.Estado}.");

            var relacion = await ValidarRelacionConfiguracionAsync(cmd.CreditoId, cmd.VentaId);
            if (!relacion.EsValida)
                throw new ConfiguracionCreditoRechazadaException(relacion.Motivo!.Value, relacion.Mensaje!);

            // Fase 4.9 (D49-P1): la venta se bloquea (orden Crédito -> Venta) y se lee DESPUÉS del lock, así su pacto en USD y su total son los
            // definitivos: una edición concurrente espera o ya quedó guardada.
            Venta? ventaBloqueada = null;
            if (cmd.VentaId is { } ventaIdConfigurada)
            {
                await VentaConcurrencia.BloquearYObtenerEstadoAsync(_context, ventaIdConfigurada);
                if (_context.Ventas.Local.FirstOrDefault(v => v.Id == ventaIdConfigurada) is { } rastreada)
                    await _context.Entry(rastreada).ReloadAsync();
                ventaBloqueada = await _context.Ventas.Include(v => v.Envio)
                    .FirstOrDefaultAsync(v => v.Id == ventaIdConfigurada && !v.IsDeleted);
            }
            var financiacionUsd = await ResolverFinanciacionPactoUsdAsync(cmd, ventaBloqueada);

            // Fase 4: la modalidad se fija al configurar por primera vez y no cambia más. Pesos fijos sigue exactamente igual.
            var esDolares = cmd.Modalidad == ModalidadCredito.Dolares;
            // MetodoCalculoAplicado solo lo escribe una configuración: si ya tiene valor, la modalidad quedó fijada aunque el crédito haya vuelto a pendiente.
            var yaFueConfigurado = credito.Estado == EstadoCredito.Configurado || credito.MetodoCalculoAplicado != null;
            if ((credito.Modalidad != cmd.Modalidad && yaFueConfigurado)
                || (credito.Modalidad == ModalidadCredito.Dolares && !esDolares))
                throw new ConfiguracionCreditoRechazadaException(
                    MotivoRechazoConfiguracionCreditoServicio.Conflicto,
                    "La modalidad del crédito (pesos o dólares) no se puede cambiar una vez configurado.");
            CotizacionDeuda? cotizacionAceptada = null;
            CondicionesPlanDolares? condicionesUsd = null;
            if (esDolares)
            {
                cotizacionAceptada = await AutorizarConfiguracionEnDolaresAsync(cmd);
                // 4.7: la tasa y los gastos de un crédito en dólares salen del plan (configuración propia de dólares), nunca del formulario ni de pesos.
                condicionesUsd = await _habilitacionDolares!.ObtenerCondicionesAsync(cmd.CantidadCuotas)
                    ?? throw new CreditoDolarizadoNoHabilitadoException(PermisoCreditosDolares.MotivoPlanSinTasa(cmd.CantidadCuotas));
            }
            var tasa = condicionesUsd?.TasaMensualUsd ?? cmd.TasaMensual;
            var gastosDeclarados = condicionesUsd?.GastosAdministrativosPesos ?? cmd.GastosAdministrativos;

            credito.CantidadCuotas            = cmd.CantidadCuotas;
            credito.TasaInteres               = tasa;
            credito.FechaPrimeraCuota         = cmd.FechaPrimeraCuota;
            // Venta en USD: el financiado en pesos sale de la venta bloqueada y del anticipo convertido UNA vez a la cotización del pacto.
            credito.MontoAprobado             = financiacionUsd is null
                ? Math.Max(0, cmd.Monto - cmd.Anticipo)
                : ventaBloqueada!.Total - financiacionUsd.Anticipo.Pesos;
            credito.MontoSolicitado           = credito.MontoAprobado;
            credito.SaldoPendiente            = credito.MontoAprobado;
            credito.Estado                    = EstadoCredito.Configurado;

            // CFTEA desde el plan canónico de recargo total (no CalcularCFTEADesdeTasa,
            // que asume interés compuesto mensual): mismo recargo de un solo pago que ya
            // aplica FinancialCalculationService.SimularPlanCredito, anualizado sobre la
            // cantidad de cuotas real. Antes quedaba en el default 0 de la entidad (nunca
            // se seteaba acá), indistinguible de "0% real" con TasaMensual=0.
            var recargoTotal = Math.Round(credito.MontoAprobado * tasa / 100m, 2, MidpointRounding.AwayFromZero);
            var totalAPagarPlan = credito.MontoAprobado + recargoTotal;
            credito.CFTEA = _financialService.CalcularCFTEA(totalAPagarPlan, credito.MontoAprobado, cmd.CantidadCuotas);

            if (cotizacionAceptada != null)
            {
                // C-02: el monto financiado en pesos (total de la venta menos el anticipo, que se paga en pesos) se convierte UNA vez a la cotización
                // aceptada. Las columnas en pesos del crédito quedan como equivalente congelado; la deuda es el capital en dólares.
                // Fase 4.9 (D49-P1): en una venta pactada en USD el capital es el total pactado menos el anticipo en US$ (nunca se reconvierte
                // desde pesos) y la cotización de origen es la del pacto (AutorizarConfiguracionEnDolaresAsync exigió que sea la vigente).
                if (financiacionUsd is not null && cotizacionAceptada.Id != financiacionUsd.CotizacionId)
                    throw new ConfiguracionCreditoRechazadaException(
                        MotivoRechazoConfiguracionCreditoServicio.Conflicto,
                        "La cotización aceptada para el crédito en dólares no es la del pacto de la venta. Revisá los importes y volvé a aceptar.");
                var financiadoUsd = financiacionUsd is not null
                    ? Moneda.PactoVentaUsd.CapitalUsd(financiacionUsd.TotalPactadoUsd, financiacionUsd.Anticipo)
                    : CreditoDolaresCalculador.ConvertirFinanciadoAUsd(credito.MontoAprobado, cotizacionAceptada.Compra);
                if (financiadoUsd <= 0m)
                    throw new ConfiguracionCreditoRechazadaException(
                        MotivoRechazoConfiguracionCreditoServicio.Conflicto,
                        "El monto financiado es menor a US$ 0,01 a la cotización vigente: no se puede otorgar en dólares.");

                var recargoUsd = Math.Round(financiadoUsd * tasa / 100m, 2, MidpointRounding.AwayFromZero);
                // 4.7: gastos financiados convertidos UNA vez a la cotización de origen; una reconfiguración (antes de confirmar) los recalcula, no los suma.
                var gastosUsd = condicionesUsd!.FinanciarGastos
                    ? CreditoDolaresCalculador.ConvertirFinanciadoAUsd(condicionesUsd.GastosAdministrativosPesos, cotizacionAceptada.Compra)
                    : (decimal?)null;
                credito.GastosAdministrativosUsd = gastosUsd is > 0m ? gastosUsd : null;
                credito.CFTEA = _financialService.CalcularCFTEA(financiadoUsd + recargoUsd + (credito.GastosAdministrativosUsd ?? 0m), financiadoUsd, cmd.CantidadCuotas);
                credito.Modalidad = ModalidadCredito.Dolares;
                credito.MontoFinanciadoUsd = financiadoUsd;
                credito.SaldoPendienteUsd = financiadoUsd;
                credito.TipoCambioOrigen = cotizacionAceptada.Compra;
                credito.TipoCambioOrigenId = cotizacionAceptada.Id;
                credito.FechaTipoCambioOrigenUtc = cotizacionAceptada.FechaDatoUtc;
                // Quién aceptó sale siempre del usuario autenticado del servidor, nunca del formulario.
                credito.AceptacionDolaresPor = _currentUserService.GetUsername();
                credito.AceptacionDolaresUtc = DateTime.UtcNow;
            }
            // Fase 4.9 (D49-P1): anticipo de la venta pactada en USD y la cotización con la que se convirtió (null en ventas en pesos).
            credito.AnticipoPactoUsd          = financiacionUsd?.Anticipo.Usd;
            credito.AnticipoBilletePactoUsd   = financiacionUsd?.Anticipo.Billete;
            credito.CotizacionPactoVentaId    = financiacionUsd?.CotizacionId;
            credito.MetodoCalculoAplicado     = cmd.MetodoCalculo;
            credito.FuenteConfiguracionAplicada = cmd.FuenteConfiguracion;
            credito.GastosAdministrativos     = gastosDeclarados;
            credito.TasaInteresAplicada       = tasa;
            credito.CuotasMinimasPermitidas       = cmd.CuotasMinPermitidas;
            credito.CuotasMaximasPermitidas       = cmd.CuotasMaxPermitidas;
            credito.FuenteRestriccionCuotasSnap   = cmd.FuenteRestriccionCuotasSnap;
            credito.ProductoIdRestrictivoSnap     = cmd.ProductoIdRestrictivoSnap;
            credito.MaxCuotasBaseSnap             = cmd.MaxCuotasBaseSnap;
            // F2: decisión de cobro de la 1ª cuota (ya validada server-side en la configuración).
            credito.CobrarPrimeraCuotaSolicitada  = cmd.CobrarPrimeraCuota;
            credito.MedioPagoPrimeraCuota         = cmd.CobrarPrimeraCuota ? cmd.MedioPagoPrimeraCuota : null;

            if (cmd.PerfilCreditoAplicadoId.HasValue)
            {
                credito.PerfilCreditoAplicadoId     = cmd.PerfilCreditoAplicadoId;
                credito.PerfilCreditoAplicadoNombre = cmd.PerfilCreditoAplicadoNombre;
            }

            credito.Observaciones = BuildObservaciones(credito.Observaciones, cmd);

            if (cmd.VentaId.HasValue)
            {
                var venta = await _context.Ventas.FindAsync(cmd.VentaId.Value);
                if (venta != null)
                {
                    // La venta de la validación previa se leyó sin tracking: una confirmación en el
                    // medio no modifica el crédito y su RowVersion no la detectaría. Se revisa sobre
                    // la entidad recién leída, antes de tocar nada.
                    if (VentaNoAdmiteReconfigurarCredito(venta.Estado))
                        throw new ConfiguracionCreditoRechazadaException(
                            MotivoRechazoConfiguracionCreditoServicio.Conflicto,
                            $"La venta está en estado {venta.Estado} y su crédito ya no puede configurarse.");

                    if (!venta.FechaConfiguracionCredito.HasValue)
                        venta.FechaConfiguracionCredito = DateTime.UtcNow;

                    // Configurar el crédito fija condiciones de la venta: quien lo hace no puede ser el segundo usuario de las
                    // referencias (ver VentaService.ValidarSegundoUsuarioParaReferencias).
                    var configurador = _currentUserService?.GetUsername();
                    if (!string.IsNullOrWhiteSpace(configurador))
                        venta.UsuarioSolicita = configurador;

                    if (venta.Estado == EstadoVenta.PendienteFinanciacion)
                    {
                        venta.Estado = EstadoVenta.Presupuesto;
                        _logger.LogInformation(
                            "Venta {VentaId} cambiada de PendienteFinanciacion a Presupuesto",
                            cmd.VentaId.Value);
                    }
                }

                // Etapa 2 (C-12): también el contrato de un crédito en dólares (el filtro global lo ocultaría y quedaría vigente con los importes viejos).
                var contratoExistente = await _context.ContratosVentaCredito.ConCreditosEnDolares()
                    .FirstOrDefaultAsync(c => c.VentaId == cmd.VentaId.Value);
                if (contratoExistente != null)
                {
                    // El contrato y el pagaré emitidos para el contrato invalidado tienen los importes viejos: se cancelan con él.
                    // SEG-002: si alguno está firmado y falta «Regenerar firmados», se rechaza la reconfiguración entera (nada se guardó todavía
                    // y la transacción propia se revierte al salir).
                    try
                    {
                        await ContratoVentaCreditoInvalidacion.InvalidarAsync(_context, contratoExistente, _currentUserService?.GetUsername() ?? "Sistema",
                            DateTime.UtcNow, $"Crédito reconfigurado: el contrato {contratoExistente.NumeroContrato} quedó invalidado.",
                            _currentUserService, _auditoria);
                    }
                    catch (ContratoConDocumentosFirmadosException ex)
                    {
                        throw new ConfiguracionCreditoRechazadaException(MotivoRechazoConfiguracionCreditoServicio.SinPermiso, ex.Message);
                    }
                    _logger.LogWarning(
                        "Contrato {NumeroContrato} invalidado por re-configuración del crédito {CreditoId} (venta {VentaId})",
                        contratoExistente.NumeroContrato, cmd.CreditoId, cmd.VentaId.Value);
                }
            }

            await RegistrarAutorizacionDolaresAsync(credito, cmd.VentaId, condicionesUsd);

            await _context.SaveChangesAsync();
            if (transaccionPropia != null)
                await transaccionPropia.CommitAsync();

            _logger.LogInformation(
                "Crédito {CreditoId} configurado: Método={Metodo}, Fuente={Fuente}, " +
                "Tasa={Tasa:F4}%, Gastos={Gastos:C}, Cuotas=[{Min}-{Max}], Perfil={PerfilId}",
                cmd.CreditoId, cmd.MetodoCalculo, cmd.FuenteConfiguracion,
                cmd.TasaMensual, cmd.GastosAdministrativos,
                cmd.CuotasMinPermitidas, cmd.CuotasMaxPermitidas,
                cmd.PerfilCreditoAplicadoId?.ToString() ?? "N/A");
        }

        /// <summary>
        /// Fase 4.9 (C-15 ajustada): quien configura un crédito en dólares (con <c>creditos.otorgardolarizado</c>, ya exigido en
        /// <see cref="AutorizarConfiguracionEnDolaresAsync"/>) autoriza sus condiciones. Se registra el usuario autenticado del servidor, la fecha y la
        /// huella de la venta, el crédito y el plan en dólares, en la misma transacción, después de fijar todas las condiciones. Cada configuración la
        /// renueva; una configuración en pesos la borra. Sin venta asociada no hay nada que autorizar (y no se registra nada).
        /// </summary>
        private async Task RegistrarAutorizacionDolaresAsync(Credito credito, int? ventaIdComando, CondicionesPlanDolares? condicionesUsd)
        {
            credito.AutorizacionDolaresPor = null;
            credito.AutorizacionDolaresUserId = null;
            credito.AutorizacionDolaresUtc = null;
            credito.AutorizacionDolaresHuella = null;
            if (credito.Modalidad != ModalidadCredito.Dolares || condicionesUsd is null)
                return;

            var ventaId = ventaIdComando ?? await _context.Ventas.AsNoTracking()
                .Where(v => v.CreditoId == credito.Id && !v.IsDeleted)
                .Select(v => (int?)v.Id)
                .FirstOrDefaultAsync();
            if (ventaId is null)
                return;

            var venta = await _context.Ventas
                .Include(v => v.Envio)
                .Include(v => v.Detalles.Where(d => !d.IsDeleted && d.Producto != null && !d.Producto.IsDeleted))
                .FirstAsync(v => v.Id == ventaId.Value);

            credito.AutorizacionDolaresPor = _currentUserService.GetUsername();
            credito.AutorizacionDolaresUserId = _currentUserService.GetUserId();
            credito.AutorizacionDolaresUtc = DateTime.UtcNow;
            credito.AutorizacionDolaresHuella = VentaHuellaCondiciones.Calcular(venta, credito, condicionesUsd);
        }

        /// <summary>
        /// Otorgar un crédito en dólares (fase 4): solo un SuperAdmin autenticado (se verifica acá, no en el formulario), con la compuerta abierta
        /// (laboratorio, sin lectores pendientes, habilitado), sin gastos administrativos (pendientes del contador), con aceptación expresa del cliente
        /// y con la cotización vigente que el cliente vio. Si esa cotización cambió, no se guarda nada: hay que mostrar la nueva y volver a aceptar.
        /// </summary>
        private async Task<CotizacionDeuda> AutorizarConfiguracionEnDolaresAsync(ConfiguracionCreditoComando cmd)
        {
            // C-15: permiso específico del usuario autenticado (nunca un campo del formulario), habilitación global de un SuperAdmin y plan habilitado.
            if (_habilitacionDolares is null)
                throw new CreditoDolarizadoNoHabilitadoException(PermisosDolares.MotivoNoDisponible);
            if (await _habilitacionDolares.MotivoParaOtorgarAsync(cmd.CantidadCuotas) is { } motivoHabilitacion)
                throw new CreditoDolarizadoNoHabilitadoException(motivoHabilitacion);
            if (_compuertaDolares is null || _cotizacionesDolares is null)
                throw new CreditoDolarizadoNoHabilitadoException(PermisosDolares.MotivoNoDisponible);

            await _compuertaDolares.AutorizarAsync(OperacionCreditoDolares.Otorgar);

            // Ninguna carga manual de cotización se intercala entre esta comprobación y el guardado (el bloqueo vive hasta el final de la transacción).
            await MonedaBloqueo.TomarAsync(_context, MonedaBloqueo.CargaManual);

            if (cmd.GastosAdministrativos != 0m)
                throw new ConfiguracionCreditoRechazadaException(
                    MotivoRechazoConfiguracionCreditoServicio.Conflicto,
                    "Los gastos administrativos de un crédito en dólares salen de la configuración del plan, no del formulario.");
            if (!cmd.AceptaDolares)
                throw new ConfiguracionCreditoRechazadaException(
                    MotivoRechazoConfiguracionCreditoServicio.Conflicto,
                    "Falta la aceptación expresa del cliente a un crédito en dólares: deuda en dólares, cobrada en pesos a la cotización del día de pago.");

            var vigente = await _cotizacionesDolares.ObtenerAsync();
            if (vigente is null || vigente.Estado != EstadoCotizacionDolar.Vigente)
                throw new CreditoDolarizadoNoHabilitadoException(CompuertaCreditosDolarizados.MotivoSinCotizacionVigente);
            if (cmd.TipoCambioAceptadoId != vigente.Id)
                throw new CotizacionCambioDuranteOtorgamientoException(
                    $"La cotización del dólar vigente es {vigente.Compra:N4}: no es la que se le mostró al cliente. Mostrásela y pedile que acepte de nuevo.",
                    vigente.Compra, vigente.Id);

            return vigente;
        }

        /// <summary>Fase 4.9 (D49-P1): datos de la financiación de una venta pactada en USD, ya validados contra la venta bloqueada.</summary>
        private sealed record FinanciacionPactoUsd(Moneda.PactoVentaUsd.AnticipoPacto Anticipo, decimal Cotizacion, int CotizacionId, decimal TotalPactadoUsd);

        private static ConfiguracionCreditoRechazadaException RechazoPactoUsd(string mensaje) =>
            new(MotivoRechazoConfiguracionCreditoServicio.Conflicto, mensaje);

        /// <summary>
        /// Fase 4.9 (D49-P1): financiación de una venta pactada en USD. La cotización es la del pacto (sigue VIGENTE y es la que se mostró); el
        /// anticipo, en pesos o en dólares billete, se convierte una sola vez con ella; el capital en US$ es el total pactado menos el anticipo en US$.
        /// Null si la venta es en pesos (y entonces no se admite anticipo en dólares).
        /// </summary>
        private async Task<FinanciacionPactoUsd?> ResolverFinanciacionPactoUsdAsync(ConfiguracionCreditoComando cmd, Venta? venta)
        {
            if (venta is null || venta.MonedaComercial != CodigoMoneda.USD)
            {
                if (cmd.AnticipoBilleteUsd is not null || cmd.AnticipoMixto)
                    throw RechazoPactoUsd("El anticipo en dólares billete solo corresponde a una venta pactada en dólares.");
                return null;
            }
            if (venta.CotizacionPactada is not { } cotizacion || venta.CotizacionPactadaId is not { } cotizacionId || venta.TotalPactadoUsd is not { } totalUsd)
                throw RechazoPactoUsd("La venta en dólares no tiene su pacto completo: abrila y guardala otra vez antes de financiarla.");
            if (_cotizacionesDolares is null)
                throw new CreditoDolarizadoNoHabilitadoException(PermisosDolares.MotivoNoDisponible);

            // Ninguna carga manual de cotización se intercala entre esta comprobación y el guardado.
            await MonedaBloqueo.TomarAsync(_context, MonedaBloqueo.CargaManual);
            var vigente = await new CotizacionPactoProvider(_context, _cotizacionesDolares).ObtenerVigenteAsync();
            if (vigente is null || vigente.Id != cotizacionId)
                throw RechazoPactoUsd(
                    "La cotización del dólar cambió desde que se pactó la venta: abrí la venta, revisá los importes con la cotización nueva y guardala otra vez antes de financiarla.");
            if (cmd.CotizacionPactoMostradaId != cotizacionId)
                throw RechazoPactoUsd("Los importes de la financiación se mostraron con otra cotización del pacto: revisalos y volvé a guardar.");
            if (venta.TotalACobrar != venta.Total)
                throw RechazoPactoUsd(
                    "La venta en dólares tiene un envío cobrado aparte del total: su financiación no está definida. Incluí el envío en el total o cobrá la venta al contado.");
            if (totalUsd != Moneda.PactoVentaUsd.TotalUsd(venta.TotalACobrar, cotizacion))
                throw RechazoPactoUsd("El total pactado en dólares no coincide con el total de la venta: abrila y guardala otra vez.");

            Moneda.PactoVentaUsd.AnticipoPacto anticipo;
            try
            {
                anticipo = Moneda.PactoVentaUsd.CalcularAnticipo(cmd.Anticipo, cmd.AnticipoBilleteUsd, cotizacion, cmd.AnticipoMixto);
            }
            catch (InvalidOperationException ex)
            {
                throw RechazoPactoUsd(ex.Message);
            }
            if (anticipo.Pesos > venta.Total || anticipo.Usd > totalUsd)
                throw RechazoPactoUsd("El anticipo no puede superar el total de la venta.");
            if (Moneda.PactoVentaUsd.CapitalUsd(totalUsd, anticipo) < 0.01m || venta.Total - anticipo.Pesos <= 0m)
                throw RechazoPactoUsd("El anticipo cubre todo el total pactado: no queda capital para financiar.");
            return new FinanciacionPactoUsd(anticipo, cotizacion, cotizacionId, totalUsd);
        }

        private static bool VentaNoAdmiteReconfigurarCredito(EstadoVenta estado) =>
            estado is EstadoVenta.Confirmada or EstadoVenta.Facturada
                   or EstadoVenta.Entregada or EstadoVenta.Cancelada;

        public async Task<ResultadoRelacionConfiguracionCredito> ValidarRelacionConfiguracionAsync(int creditoId, int? ventaId)
        {
            var clienteIdCredito = await _context.Creditos
                .ConCreditosEnDolares()
                .AsNoTracking()
                .Where(c => c.Id == creditoId && !c.IsDeleted)
                .Select(c => (int?)c.ClienteId)
                .FirstOrDefaultAsync();

            if (clienteIdCredito == null)
                return ResultadoRelacionConfiguracionCredito.Invalida(
                    MotivoRechazoConfiguracionCreditoServicio.NoEncontrado,
                    "No se encontró el crédito indicado.");

            if (ventaId.HasValue)
            {
                var venta = await _context.Ventas
                    .AsNoTracking()
                    .Where(v => v.Id == ventaId.Value && !v.IsDeleted)
                    .Select(v => new { v.CreditoId, v.ClienteId, v.Estado })
                    .FirstOrDefaultAsync();

                if (venta == null)
                    return ResultadoRelacionConfiguracionCredito.Invalida(
                        MotivoRechazoConfiguracionCreditoServicio.NoEncontrado,
                        "No se encontró la venta indicada.");

                if (venta.CreditoId != creditoId || venta.ClienteId != clienteIdCredito.Value)
                    return ResultadoRelacionConfiguracionCredito.Invalida(
                        MotivoRechazoConfiguracionCreditoServicio.Conflicto,
                        "La venta indicada no corresponde a este crédito.");

                // Reconfigurar invalida el contrato y reescribe monto/cuotas: una venta ya
                // confirmada, facturada, entregada o cancelada no admite cambiar su financiación.
                if (VentaNoAdmiteReconfigurarCredito(venta.Estado))
                    return ResultadoRelacionConfiguracionCredito.Invalida(
                        MotivoRechazoConfiguracionCreditoServicio.Conflicto,
                        $"La venta está en estado {venta.Estado} y su crédito ya no puede configurarse.");
            }
            else
            {
                // Un crédito asociado a una venta solo se configura desde esa venta: sin ella el
                // monto lo definiría el formulario y no se invalidaría su contrato.
                var tieneVenta = await _context.Ventas
                    .AsNoTracking()
                    .AnyAsync(v => v.CreditoId == creditoId && !v.IsDeleted);

                if (tieneVenta)
                    return ResultadoRelacionConfiguracionCredito.Invalida(
                        MotivoRechazoConfiguracionCreditoServicio.Conflicto,
                        "El crédito pertenece a una venta y debe configurarse desde ella.");
            }

            return ResultadoRelacionConfiguracionCredito.Valida(clienteIdCredito.Value);
        }

        private static string? BuildObservaciones(string? observacionesActuales, ConfiguracionCreditoComando cmd)
        {
            var partes = new List<string>();

            if (observacionesActuales != null)
                partes.Add(observacionesActuales);

            if (cmd.GastosAdministrativos > 0)
                partes.Add($"Gastos administrativos declarados: ${cmd.GastosAdministrativos:N2}");

            var fuenteTexto = cmd.FuenteConfiguracion switch
            {
                FuenteConfiguracionCredito.PorCliente => "Configuración del Cliente",
                FuenteConfiguracionCredito.Manual     => "Configuración Manual",
                _                                     => "Configuración Global"
            };

            var metodoTexto = cmd.MetodoCalculo switch
            {
                MetodoCalculoCredito.AutomaticoPorCliente => "Automático (Por Cliente)",
                MetodoCalculoCredito.UsarPerfil           => $"Perfil: {cmd.PerfilCreditoAplicadoNombre ?? "N/A"}",
                MetodoCalculoCredito.UsarCliente          => "Cliente Personalizado",
                MetodoCalculoCredito.Global               => "Global",
                MetodoCalculoCredito.Manual               => "Manual",
                _                                         => "Desconocido"
            };

            partes.Add($"[{metodoTexto} | {fuenteTexto}]");

            return string.Join(" | ", partes);
        }

        #endregion
    }
}
