using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Vencimiento de las ventas a crédito sin confirmar. Una venta a crédito empezada y abandonada reserva cupo del cliente con su
    /// crédito sin confirmar (Solicitado, PendienteConfiguracion o Configurado). Pasado el plazo sin movimiento, la corrida diaria la
    /// cancela con la misma cancelación que la baja manual (<see cref="IVentaService.VencerCreditoSinActividadAsync"/>) y el cupo se
    /// libera con las mismas reglas. También libera el crédito sin confirmar que ya no usa ninguna venta (cancelada, eliminada o con
    /// otra forma de pago). La regla es una sola (<see cref="VencimientoCreditoRegla"/>): la usan esta corrida, la simulación de
    /// Configuración y la re-verificación bajo lock. Cada crédito va en su propia transacción.
    /// </summary>
    public class BorradorCreditoVencimientoService : IBorradorCreditoVencimientoService
    {
        public const int PlazoMaximoDias = 90;

        private readonly AppDbContext _context;
        private readonly IVentaService _ventaService;
        private readonly ILogger<BorradorCreditoVencimientoService> _logger;
        private readonly ISeguridadAuditoriaService? _auditoria;

        public BorradorCreditoVencimientoService(
            AppDbContext context,
            IVentaService ventaService,
            ILogger<BorradorCreditoVencimientoService> logger,
            ISeguridadAuditoriaService? auditoria = null,
            IConfiguration? configuration = null)
        {
            _context = context;
            _ventaService = ventaService;
            _logger = logger;
            _auditoria = auditoria;
            VencimientoAutomaticoEncendido = configuration != null && BorradorCreditoVencimientoBackgroundService.EstaHabilitado(configuration);
        }

        public bool VencimientoAutomaticoEncendido { get; }

        public async Task<int?> ObtenerPlazoAsync(CancellationToken cancellationToken = default)
        {
            var config = await _context.ConfiguracionesCredito
                .AsNoTracking()
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync(cancellationToken);

            // Sin fila de configuración rige el valor por defecto; null o menor que 1 en la fila = desactivado.
            var plazo = config == null
                ? ConfiguracionCredito.DiasVencimientoBorradorCreditoPorDefecto
                : config.DiasVencimientoBorradorCredito ?? 0;
            return plazo < 1 ? null : plazo;
        }

        public async Task GuardarPlazoAsync(int? dias, CancellationToken cancellationToken = default)
        {
            var nuevo = dias is null or 0 ? (int?)null : dias;
            if (nuevo is < 1 or > PlazoMaximoDias)
                throw new ArgumentOutOfRangeException(nameof(dias), dias,
                    $"Ingresá una cantidad de días entre 1 y {PlazoMaximoDias}, o dejalo vacío para que no venza ninguna.");

            var config = await _context.ConfiguracionesCredito
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (config == null)
            {
                // Misma alta que ClienteAptitudService: la fila nace con los valores por defecto. UpdatedAt no admite NULL.
                config = new ConfiguracionCredito { UpdatedAt = DateTime.UtcNow };
                _context.ConfiguracionesCredito.Add(config);
                await _context.SaveChangesAsync(cancellationToken);
            }

            var anterior = config.DiasVencimientoBorradorCredito is >= 1 ? config.DiasVencimientoBorradorCredito : null;
            if (anterior == nuevo)
                return;

            config.DiasVencimientoBorradorCredito = nuevo;
            config.FechaUltimaModificacion = DateTime.UtcNow;

            // El evento se guarda con el mismo SaveChanges que el cambio (si uno falla, tampoco queda el otro).
            _auditoria?.AgregarEvento("Configuracion", "PlazoVencimientoCreditoSinConfirmar", $"ConfiguracionCredito:{config.Id}",
                $"Días sin movimiento para vencer una venta a crédito sin confirmar: {Describir(anterior)} -> {Describir(nuevo)}");

            await _context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Plazo de vencimiento de ventas a crédito sin confirmar: {Anterior} -> {Nuevo}",
                Describir(anterior), Describir(nuevo));
        }

        private static string Describir(int? dias) => dias is null ? "desactivado" : $"{dias} días";

        public async Task<SimulacionVencimientoCreditos> SimularAsync(DateTime ahoraUtc, CancellationToken cancellationToken = default)
        {
            var plazo = await ObtenerPlazoAsync(cancellationToken);
            if (plazo is null)
                return new SimulacionVencimientoCreditos(null, ahoraUtc, []);

            // Solo lectura: sin transacción, sin locks y sin rastreo.
            var filas = await VencimientoCreditoRegla.EvaluarAsync(_context, ahoraUtc, plazo.Value, cancellationToken: cancellationToken);
            return new SimulacionVencimientoCreditos(plazo, ahoraUtc, filas);
        }

        public async Task<BorradorCreditoVencimientoResultado> VencerBorradoresAsync(
            DateTime ahoraUtc, CancellationToken cancellationToken = default)
        {
            var plazoVigente = await ObtenerPlazoAsync(cancellationToken);
            if (plazoVigente is not { } plazo)
            {
                _logger.LogInformation("Vencimiento de ventas a crédito sin confirmar desactivado (plazo vacío o 0).");
                return new BorradorCreditoVencimientoResultado(false, 0, 0, Array.Empty<int>(), 0, 0);
            }

            // Prefiltro con la misma regla; la decisión final se toma bajo lock en VencerCreditoSinActividadAsync.
            var candidatos = (await VencimientoCreditoRegla.EvaluarAsync(_context, ahoraUtc, plazo, cancellationToken: cancellationToken))
                .Where(e => e.Resultado == ResultadoVencimientoCredito.Venceria)
                .ToList();

            var ventasVencidas = new List<int>();
            var creditosLiberados = new List<int>();
            var omitidos = new List<VencimientoOmitido>();
            var fallidos = 0;

            foreach (var candidato in candidatos)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var resultado = await _ventaService.VencerCreditoSinActividadAsync(candidato.CreditoId, ahoraUtc, plazo);
                    if (resultado.Vencido)
                    {
                        creditosLiberados.Add(resultado.CreditoId);
                        if (resultado.VentaCancelada && resultado.VentaId is { } ventaId)
                            ventasVencidas.Add(ventaId);
                        _logger.LogInformation(
                            "Venció sin actividad el crédito {CreditoId} (venta {VentaId}, caso {Caso}); plazo {Plazo} día(s). Cupo liberado.",
                            candidato.CreditoId, candidato.VentaId, candidato.Caso, plazo);
                    }
                    else
                    {
                        omitidos.Add(new VencimientoOmitido(candidato.CreditoId, candidato.VentaId, resultado.MotivoOmision ?? "ya no correspondía"));
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex) when (EsExclusionEsperada(ex))
                {
                    // Una guardia de la cancelación (anticipo, pagos, devoluciones, crédito ya confirmado) dejó todo intacto: no es un
                    // error que se arregle reintentando en una hora. Mañana se vuelve a evaluar.
                    omitidos.Add(new VencimientoOmitido(candidato.CreditoId, candidato.VentaId, ex.Message));
                    _logger.LogInformation("No se venció el crédito {CreditoId}: {Motivo}", candidato.CreditoId, ex.Message);
                }
                catch (Exception ex)
                {
                    // Error técnico (conexión, interbloqueo, otra operación al mismo tiempo): se reintenta en la próxima revisión.
                    fallidos++;
                    _logger.LogWarning(ex, "No se pudo vencer el crédito {CreditoId}; se reintenta en la próxima revisión.", candidato.CreditoId);
                }
                finally
                {
                    // Cada crédito empieza con el contexto limpio: nada rastreado de uno se guarda con el siguiente.
                    _context.ChangeTracker.Clear();
                }
            }

            _logger.LogInformation(
                "Vencimiento de ventas a crédito sin confirmar: plazo {Plazo} día(s), {Evaluados} para vencer, {Vencidos} vencidos, {Omitidos} omitidos, {Fallidos} con error.",
                plazo, candidatos.Count, creditosLiberados.Count, omitidos.Count, fallidos);

            if (candidatos.Count > 0)
            {
                _auditoria?.AgregarEvento("Ventas", "VencimientoSinActividadCorrida", "VencimientoCreditos",
                    $"Plazo={plazo} días; ParaVencer={candidatos.Count}; Vencidos={creditosLiberados.Count}; VentasCanceladas={ventasVencidas.Count}; " +
                    $"Omitidos={omitidos.Count}; ConError={fallidos}; Creditos={string.Join(",", creditosLiberados.Take(40))}");
                await _context.SaveChangesAsync(cancellationToken);
                _context.ChangeTracker.Clear();
            }

            return new BorradorCreditoVencimientoResultado(true, plazo, candidatos.Count, ventasVencidas, omitidos.Count, fallidos)
            {
                CreditosLiberadosIds = creditosLiberados,
                OmitidosConMotivo = omitidos
            };
        }

        /// <summary>
        /// Exclusión esperada: una guardia de negocio (InvalidOperationException propia) que rechazó la cancelación. La carrera con
        /// otra operación y los conflictos del motor son técnicos: se reintentan.
        /// </summary>
        internal static bool EsExclusionEsperada(Exception ex) =>
            ex is InvalidOperationException
            && ex.InnerException is null
            && ex.Message != VentaConcurrencia.MensajeOperacionSimultanea
            && !VentaConcurrencia.EsCarreraConOtraOperacion(ex)
            && !CreditoService.EsConflictoTransitorioDeBase(ex);
    }

    /// <summary>
    /// La regla única del vencimiento: a qué créditos sin confirmar alcanza, cuál es su venta, cuándo fue su último movimiento y si
    /// vencerían, no vencen (con el porqué) o hay que revisarlos a mano. Solo lee (sin rastreo ni locks): la usan la simulación, el
    /// prefiltro de la corrida y la re-verificación con los locks ya tomados. <c>scripts/sql/creditos-vencimiento-simulacion.sql</c>
    /// repite el mismo criterio (lo prueba <c>VencimientoCreditosSqlServerTests</c>).
    /// <para>
    /// Población: créditos no borrados en Solicitado, PendienteConfiguracion o Configurado que reservan cupo (saldo en su moneda), en
    /// pesos y en dólares. Orden de las decisiones: sin ninguna venta → revisar; cualquier operación real (cuotas, anticipo, caja,
    /// factura, devoluciones, venta confirmada) → no vence; varias ventas vigentes o contrato (vigente o sin efecto) → revisar; luego
    /// el caso según la venta y, por último, la antigüedad del último movimiento.
    /// </para>
    /// </summary>
    internal static class VencimientoCreditoRegla
    {
        private sealed record VentaLeida(
            int Id, int CreditoId, string Numero, bool Eliminada, EstadoVenta Estado, TipoPago TipoPago, DateTime Actividad,
            DateTime? FechaConfiguracionCredito, bool Confirmada, EstadoAutorizacionVenta EstadoAutorizacion,
            DateTime? FechaSolicitudAutorizacion, DateTime? FechaAutorizacion);

        /// <param name="actividadVerificadaVentaId">
        /// Venta cuya actividad ya se verificó de forma atómica en el UPDATE del lock (que la acaba de sellar): no se vuelve a leer.
        /// </param>
        internal static async Task<List<EvaluacionVencimientoCredito>> EvaluarAsync(
            AppDbContext context, DateTime ahoraUtc, int plazoDias, int? soloCreditoId = null, int? actividadVerificadaVentaId = null,
            CancellationToken cancellationToken = default)
        {
            var poblacion = context.Creditos.ConCreditosEnDolares().AsNoTracking()
                .Where(c => !c.IsDeleted
                            && (c.Estado == EstadoCredito.Solicitado
                                || c.Estado == EstadoCredito.PendienteConfiguracion
                                || c.Estado == EstadoCredito.Configurado)
                            && ((c.Modalidad == ModalidadCredito.PesosFijos && c.SaldoPendiente > 0m)
                                || (c.Modalidad == ModalidadCredito.Dolares && c.SaldoPendienteUsd > 0m)));
            if (soloCreditoId is { } unico)
                poblacion = poblacion.Where(c => c.Id == unico);

            var leidos = await poblacion
                .OrderBy(c => c.Id)
                .Select(c => new
                {
                    c.Id, c.Numero, c.ClienteId, c.Estado, c.Modalidad, c.SaldoPendiente, c.SaldoPendienteUsd,
                    Actividad = c.UpdatedAt ?? c.CreatedAt
                })
                .ToListAsync(cancellationToken);
            if (leidos.Count == 0)
                return [];

            var ids = leidos.Select(c => c.Id).ToList();
            var clienteIds = leidos.Select(c => c.ClienteId).Distinct().ToList();

            // Las ventas del crédito, también las eliminadas: una venta borrada igual dice de dónde salió el crédito.
            var ventas = await context.Ventas.AsNoTracking()
                .Where(v => v.CreditoId != null && ids.Contains(v.CreditoId.Value))
                .Select(v => new VentaLeida(
                    v.Id, v.CreditoId!.Value, v.Numero, v.IsDeleted, v.Estado, v.TipoPago, v.UpdatedAt ?? v.CreatedAt,
                    v.FechaConfiguracionCredito,
                    v.Estado == EstadoVenta.Confirmada || v.Estado == EstadoVenta.Facturada || v.Estado == EstadoVenta.Entregada
                        || v.FechaConfirmacion != null || v.FechaFacturacion != null || v.FechaEntrega != null,
                    v.EstadoAutorizacion, v.FechaSolicitudAutorizacion, v.FechaAutorizacion))
                .ToListAsync(cancellationToken);
            var ventaIds = ventas.Select(v => v.Id).ToList();

            // Cualquier registro, aun dado de baja, prueba que hubo una operación real.
            var conCuotas = (await context.Cuotas.ConEliminadosYCreditosEnDolares().AsNoTracking()
                .Where(c => ids.Contains(c.CreditoId))
                .Select(c => c.CreditoId)
                .Distinct()
                .ToListAsync(cancellationToken)).ToHashSet();

            var anticipoPorReferencia = (await context.MovimientosCaja.IgnoreQueryFilters().AsNoTracking()
                .Where(m => m.Concepto == ConceptoMovimientoCaja.AnticipoCredito && m.ReferenciaId != null && ids.Contains(m.ReferenciaId.Value))
                .Select(m => m.ReferenciaId!.Value)
                .Distinct()
                .ToListAsync(cancellationToken)).ToHashSet();

            var anticipoPorVenta = (await context.MovimientosCaja.IgnoreQueryFilters().AsNoTracking()
                .Where(m => m.Concepto == ConceptoMovimientoCaja.AnticipoCredito && m.VentaId != null && ventaIds.Contains(m.VentaId.Value))
                .Select(m => m.VentaId!.Value)
                .Distinct()
                .ToListAsync(cancellationToken)).ToHashSet();

            var cajaPorVenta = (await context.MovimientosCaja.IgnoreQueryFilters().AsNoTracking()
                .Where(m => m.VentaId != null && ventaIds.Contains(m.VentaId.Value))
                .Select(m => m.VentaId!.Value)
                .Distinct()
                .ToListAsync(cancellationToken)).ToHashSet();

            cajaPorVenta.UnionWith(await context.MovimientosCajaDolares.IgnoreQueryFilters().AsNoTracking()
                .Where(m => m.VentaId != null && ventaIds.Contains(m.VentaId.Value))
                .Select(m => m.VentaId!.Value)
                .Distinct()
                .ToListAsync(cancellationToken));

            var facturaPorVenta = (await context.Facturas.IgnoreQueryFilters().AsNoTracking()
                .Where(f => ventaIds.Contains(f.VentaId))
                .Select(f => f.VentaId)
                .Distinct()
                .ToListAsync(cancellationToken)).ToHashSet();

            var devolucionPorVenta = (await context.Devoluciones.IgnoreQueryFilters().AsNoTracking()
                .Where(d => ventaIds.Contains(d.VentaId))
                .Select(d => d.VentaId)
                .Distinct()
                .ToListAsync(cancellationToken)).ToHashSet();

            // El contrato invalidado queda dado de baja: también se cuenta (se revisa a mano).
            var contratos = await context.ContratosVentaCredito.ConEliminadosYCreditosEnDolares().AsNoTracking()
                .Where(k => ids.Contains(k.CreditoId) || ventaIds.Contains(k.VentaId))
                .Select(k => new { k.VentaId, k.CreditoId, k.IsDeleted })
                .ToListAsync(cancellationToken);

            var clientes = await context.Clientes.IgnoreQueryFilters().AsNoTracking()
                .Where(c => clienteIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Apellido, c.Nombre, c.NombreCompleto })
                .ToListAsync(cancellationToken);

            var limite = ahoraUtc.AddDays(-plazoDias);
            var filas = new List<EvaluacionVencimientoCredito>(leidos.Count);
            foreach (var c in leidos)
            {
                var propias = ventas.Where(v => v.CreditoId == c.Id).ToList();
                var propiasIds = propias.Select(v => v.Id).ToHashSet();
                var contratosPropios = contratos.Where(k => k.CreditoId == c.Id || propiasIds.Contains(k.VentaId)).ToList();
                var cliente = clientes.FirstOrDefault(x => x.Id == c.ClienteId);

                filas.Add(Clasificar(
                    new DatosCredito(
                        c.Id, c.Numero, c.ClienteId,
                        cliente is null ? $"Cliente {c.ClienteId}"
                            : !string.IsNullOrWhiteSpace(cliente.NombreCompleto) ? cliente.NombreCompleto! : $"{cliente.Apellido}, {cliente.Nombre}",
                        c.Estado, c.Modalidad == ModalidadCredito.Dolares, c.SaldoPendiente, c.SaldoPendienteUsd, c.Actividad, propias,
                        TieneCuotas: conCuotas.Contains(c.Id),
                        TieneAnticipo: anticipoPorReferencia.Contains(c.Id) || propiasIds.Overlaps(anticipoPorVenta),
                        TieneCaja: propiasIds.Overlaps(cajaPorVenta),
                        TieneFactura: propiasIds.Overlaps(facturaPorVenta),
                        TieneDevolucion: propiasIds.Overlaps(devolucionPorVenta),
                        TieneContratoVigente: contratosPropios.Any(k => !k.IsDeleted),
                        TieneContratoSinEfecto: contratosPropios.Any(k => k.IsDeleted)),
                    ahoraUtc, limite, plazoDias, actividadVerificadaVentaId));
            }

            return filas;
        }

        private sealed record DatosCredito(
            int Id, string Numero, int ClienteId, string Cliente, EstadoCredito Estado, bool EnDolares, decimal Saldo, decimal? SaldoUsd,
            DateTime Actividad, IReadOnlyList<VentaLeida> Ventas, bool TieneCuotas, bool TieneAnticipo, bool TieneCaja, bool TieneFactura,
            bool TieneDevolucion, bool TieneContratoVigente, bool TieneContratoSinEfecto);

        private static EvaluacionVencimientoCredito Clasificar(
            DatosCredito d, DateTime ahoraUtc, DateTime limite, int plazoDias, int? actividadVerificadaVentaId)
        {
            var vigentes = d.Ventas.Where(v => !v.Eliminada && v.Estado != EstadoVenta.Cancelada).ToList();
            // La venta que se muestra y sobre la que se actúa: la vigente; si no hay, la última cancelada; si no, la última eliminada.
            var venta = vigentes.MaxBy(v => v.Id)
                        ?? d.Ventas.Where(v => !v.Eliminada).MaxBy(v => v.Id)
                        ?? d.Ventas.MaxBy(v => v.Id);

            var caso = CasoVencimientoCredito.Ninguno;
            var actividad = d.Actividad;
            if (vigentes.Count == 1 && venta!.TipoPago == TipoPago.CreditoPersonal)
            {
                if (venta.Estado == EstadoVenta.PendienteFinanciacion && d.Estado == EstadoCredito.PendienteConfiguracion
                    && venta.FechaConfiguracionCredito == null)
                    caso = CasoVencimientoCredito.BorradorSinPlan;
                else if (venta.Estado == EstadoVenta.Presupuesto && d.Estado == EstadoCredito.Configurado)
                    caso = CasoVencimientoCredito.PlanSinContrato;

                // Venta a crédito vigente: cuentan su movimiento, el del crédito y el de su autorización.
                if (actividadVerificadaVentaId != venta.Id)
                    actividad = Mayor(actividad, venta.Actividad, venta.FechaSolicitudAutorizacion, venta.FechaAutorizacion);
            }
            else if (vigentes.Count == 1)
                caso = CasoVencimientoCredito.VentaConOtroMedio;
            else if (vigentes.Count == 0 && venta is { Eliminada: false })
                caso = CasoVencimientoCredito.VentaCancelada;
            else if (vigentes.Count == 0 && venta is not null)
                caso = CasoVencimientoCredito.VentaEliminada;

            var dias = (int)Math.Max(0, Math.Floor((ahoraUtc - actividad).TotalDays));

            (ResultadoVencimientoCredito Resultado, string Codigo, string Motivo) decision =
                d.Ventas.Count == 0 ? Revisar("SIN_VENTA", "el crédito no tiene venta (se cargó aparte)")
                : d.TieneCuotas ? No("CUOTAS", "el crédito ya tiene cuotas")
                : d.TieneAnticipo ? No("ANTICIPO", "se cobró un anticipo")
                : d.TieneCaja ? No("CAJA", "la venta tiene movimientos de caja")
                : d.TieneFactura ? No("FACTURA", "la venta tiene factura")
                : d.TieneDevolucion ? No("DEVOLUCION", "la venta tiene devoluciones")
                : d.Ventas.Any(v => v.Confirmada) ? No("CONFIRMADA", "la venta ya se confirmó")
                : vigentes.Count > 1 ? Revisar("VARIAS_VENTAS", "el crédito figura en más de una venta")
                : d.TieneContratoVigente ? Revisar("CONTRATO", "ya se generó el contrato y el pagaré")
                : d.TieneContratoSinEfecto ? Revisar("CONTRATO_SIN_EFECTO", "tuvo un contrato que quedó sin efecto")
                : caso == CasoVencimientoCredito.Ninguno ? Revisar("ESTADO", "la venta está en un paso que no vence solo")
                : actividad > limite ? No("RECIENTE", $"tuvo movimiento hace {VencimientoSinActividadTexto.Plazo(dias)}; vence a los {plazoDias}")
                : (ResultadoVencimientoCredito.Venceria, "VENCE", caso switch
                {
                    CasoVencimientoCredito.BorradorSinPlan => "nadie eligió el plan de crédito",
                    CasoVencimientoCredito.PlanSinContrato => "se eligió el plan pero nadie siguió con el contrato",
                    CasoVencimientoCredito.VentaCancelada => "la venta se canceló y el crédito siguió reservando cupo",
                    CasoVencimientoCredito.VentaConOtroMedio => "la venta pasó a otra forma de pago y el crédito siguió reservando cupo",
                    _ => "la venta se eliminó y el crédito siguió reservando cupo"
                });

            var cierraAutorizacion = venta is { Eliminada: false, EstadoAutorizacion: EstadoAutorizacionVenta.PendienteAutorizacion };
            return new EvaluacionVencimientoCredito
            {
                CreditoId = d.Id,
                CreditoNumero = d.Numero,
                ClienteId = d.ClienteId,
                ClienteNombre = d.Cliente,
                VentaId = venta?.Id,
                VentaNumero = venta?.Numero,
                VentaEliminada = venta?.Eliminada ?? false,
                EstadoVenta = venta?.Estado,
                TipoPagoVenta = venta?.TipoPago,
                EstadoCredito = d.Estado,
                EnDolares = d.EnDolares,
                CupoPesos = d.EnDolares ? 0m : d.Saldo,
                CupoDolares = d.EnDolares ? d.SaldoUsd : null,
                UltimaActividadUtc = actividad,
                DiasSinActividad = dias,
                CierraAutorizacion = cierraAutorizacion,
                AutorizacionPedidaUtc = cierraAutorizacion ? venta!.FechaSolicitudAutorizacion : null,
                Resultado = decision.Resultado,
                Caso = caso,
                Codigo = decision.Codigo,
                Motivo = decision.Motivo
            };

            static (ResultadoVencimientoCredito, string, string) No(string codigo, string motivo) => (ResultadoVencimientoCredito.NoVence, codigo, motivo);
            static (ResultadoVencimientoCredito, string, string) Revisar(string codigo, string motivo) => (ResultadoVencimientoCredito.RevisarAMano, codigo, motivo);
        }

        private static DateTime Mayor(DateTime actual, params DateTime?[] otras)
        {
            foreach (var otra in otras)
                if (otra is { } valor && valor > actual)
                    actual = valor;
            return actual;
        }
    }
}
