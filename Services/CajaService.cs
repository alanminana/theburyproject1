using AutoMapper;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Servicio centralizado para gestión de cajas y arqueos.
    /// </summary>
    public partial class CajaService : ICajaService, IChequeRecibidoService
    {
        private readonly ISeguridadAuditoriaService? _auditoria;
        private readonly AppDbContext _context;
        private readonly IMapper _mapper;
        private readonly ILogger<CajaService> _logger;
        private readonly INotificacionService _notificacionService;

        private readonly IRelojComercial _relojComercial;

        private const string MensajeCajaVencida =
            "La caja quedó abierta desde el día anterior. Debés cerrarla (arqueo y justificación) antes de poder operar.";

        internal const string MensajeAcreditacionCajaCerrada =
            "No se puede acreditar el movimiento: pertenece a una caja ya cerrada. Se requiere una conciliación auditada.";

        public CajaService(
            AppDbContext context,
            IMapper mapper,
            ILogger<CajaService> logger,
            INotificacionService notificacionService,
            IRelojComercial? relojComercial = null,
            ISeguridadAuditoriaService? auditoria = null)
        {
            _auditoria = auditoria;
            _context = context;
            _mapper = mapper;
            _logger = logger;
            _notificacionService = notificacionService;
            _relojComercial = relojComercial ?? RelojComercial.Sistema;
        }

        #region CRUD de Cajas

        public async Task<List<Caja>> ObtenerTodasCajasAsync()
        {
            try
            {
                return await _context.Cajas
                    .AsNoTracking()
                    .Where(c => !c.IsDeleted)
                    .OrderBy(c => c.Codigo)
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener todas las cajas");
                throw;
            }
        }

        public async Task<Caja?> ObtenerCajaPorIdAsync(int id)
        {
            try
            {
                return await _context.Cajas
                    .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener caja {Id}", id);
                throw;
            }
        }

        public async Task<Caja> CrearCajaAsync(CajaViewModel model)
        {
            try
            {
                ValidarCaja(model);

                if (await ExisteCodigoCajaAsync(model.Codigo))
                {
                    throw new InvalidOperationException($"Ya existe una caja con el código '{model.Codigo}'");
                }

                var caja = _mapper.Map<Caja>(model);
                caja.Estado = EstadoCaja.Cerrada;
                caja.CreatedAt = DateTime.UtcNow;

                _context.Cajas.Add(caja);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Caja creada: {Codigo} - {Nombre}", caja.Codigo, caja.Nombre);

                return caja;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear caja");
                throw;
            }
        }

        public async Task<Caja> ActualizarCajaAsync(int id, CajaViewModel model)
        {
            try
            {
                var caja = await ObtenerCajaPorIdAsync(id);
                if (caja == null)
                {
                    throw new InvalidOperationException("Caja no encontrada");
                }

                // Concurrencia optimista
                if (model.RowVersion is null || model.RowVersion.Length == 0)
                {
                    throw new InvalidOperationException("Falta información de concurrencia (RowVersion). Recargá la caja e intentá nuevamente.");
                }

                _context.Entry(caja).Property(c => c.RowVersion).OriginalValue = model.RowVersion;

                ValidarCaja(model);

                // Validar código único (excluyendo la caja actual)
                if (await ExisteCodigoCajaAsync(model.Codigo, id))
                {
                    throw new InvalidOperationException($"Ya existe otra caja con el código '{model.Codigo}'");
                }

                // No permitir desactivar si está abierta
                if (!model.Activa && caja.Estado == EstadoCaja.Abierta)
                {
                    throw new InvalidOperationException("No se puede desactivar una caja que está abierta");
                }

                _mapper.Map(model, caja);
                caja.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                _logger.LogInformation("Caja actualizada: {Codigo}", caja.Codigo);

                return caja;
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(ex, "Conflicto de concurrencia al actualizar caja {Id}", id);
                throw new InvalidOperationException("La caja fue modificada por otro usuario. Recargá los datos e intentá nuevamente.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar caja {Id}", id);
                throw;
            }
        }

        public async Task EliminarCajaAsync(int id, byte[]? rowVersion = null)
        {
            try
            {
                var caja = await ObtenerCajaPorIdAsync(id);
                if (caja == null)
                {
                    throw new InvalidOperationException("Caja no encontrada");
                }

                // Concurrencia optimista
                if (rowVersion is null || rowVersion.Length == 0)
                {
                    throw new InvalidOperationException("Falta información de concurrencia (RowVersion). Recargá la caja e intentá nuevamente.");
                }

                _context.Entry(caja).Property(c => c.RowVersion).OriginalValue = rowVersion;

                // No permitir eliminar si está abierta
                if (caja.Estado == EstadoCaja.Abierta)
                {
                    throw new InvalidOperationException("No se puede eliminar una caja que está abierta");
                }

                caja.IsDeleted = true;
                caja.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                _logger.LogInformation("Caja eliminada: {Codigo}", caja.Codigo);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(ex, "Conflicto de concurrencia al eliminar caja {Id}", id);
                throw new InvalidOperationException("La caja fue modificada por otro usuario. Recargá los datos e intentá nuevamente.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar caja {Id}", id);
                throw;
            }
        }

        public async Task<bool> ExisteCodigoCajaAsync(string codigo, int? cajaIdExcluir = null)
        {
            try
            {
                // El código identifica a la caja: "CAJA-01" y "caja-01" son la misma, sin depender del collation del motor.
                var codigoNormalizado = (codigo ?? string.Empty).Trim().ToLower();
                var query = _context.Cajas.Where(c => c.Codigo.ToLower() == codigoNormalizado && !c.IsDeleted);

                if (cajaIdExcluir.HasValue)
                {
                    query = query.Where(c => c.Id != cajaIdExcluir.Value);
                }

                return await query.AnyAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al verificar código de caja {Codigo}", codigo);
                throw;
            }
        }

        #endregion

        #region Apertura de Caja

        public async Task<AperturaCaja> AbrirCajaAsync(AbrirCajaViewModel model, string usuario)
        {
            try
            {
                // H-11 / H-05: la comprobación («¿ya hay apertura?») y el alta se serializan con locks de aplicación (por usuario y
                // por caja) dentro de una transacción; todo se lee DESPUÉS de tomarlos para no validar contra un estado viejo.
                var propia = _context.Database.CurrentTransaction == null;
                await using var transaccion = propia ? await _context.Database.BeginTransactionAsync() : null;

                await AperturaCajaConcurrencia.BloquearAperturaAsync(_context, usuario, model.CajaId);

                var caja = await ObtenerCajaPorIdAsync(model.CajaId);
                if (caja == null)
                {
                    throw new InvalidOperationException("Caja no encontrada");
                }

                if (!caja.Activa)
                {
                    throw new InvalidOperationException("La caja no está activa");
                }

                // El estado se relee de la base: el change tracker pudo cargar la caja antes de esperar el lock.
                await _context.Entry(caja).ReloadAsync();
                if (!caja.Activa)
                {
                    throw new InvalidOperationException("La caja no está activa");
                }

                if (await TieneCajaAbiertaAsync(model.CajaId))
                {
                    throw new InvalidOperationException("La caja ya tiene una apertura activa");
                }

                // Regla de negocio (H-05): un usuario mantiene UNA sola apertura activa. «Activa» = no cerrada y del día comercial
                // vigente (mismo criterio que ObtenerAperturaActivaParaUsuarioAsync): una apertura vencida de un día anterior no
                // sirve para operar y no impide abrir la de hoy (la caja vencida igual debe cerrarse para poder reabrirla).
                var inicioDiaComercialUtc = InicioDiaComercialUtc;
                var aperturaPropia = await _context.AperturasCaja
                    .AsNoTracking()
                    .Where(a => !a.Cerrada && !a.IsDeleted && a.UsuarioApertura == usuario
                             && a.FechaApertura >= inicioDiaComercialUtc)
                    .Select(a => new { a.Id, Codigo = a.Caja.Codigo })
                    .FirstOrDefaultAsync();
                if (aperturaPropia != null)
                {
                    throw new InvalidOperationException(
                        $"Ya tenés una caja abierta ({aperturaPropia.Codigo}). Cerrala antes de abrir otra.");
                }

                // Fase 4.8: el fondo en dólares billete es opcional (el controlador lo pone en 0 sin la caja en dólares disponible).
                if (model.MontoInicialUsd < 0m || decimal.Round(model.MontoInicialUsd, 2) != model.MontoInicialUsd)
                {
                    throw new InvalidOperationException("El fondo inicial en dólares debe ser cero o positivo, con hasta dos decimales.");
                }

                var apertura = new AperturaCaja
                {
                    CajaId = model.CajaId,
                    FechaApertura = DateTime.UtcNow,
                    MontoInicial = model.MontoInicial,
                    MontoInicialUsd = model.MontoInicialUsd,
                    UsuarioApertura = usuario,
                    ObservacionesApertura = model.ObservacionesApertura,
                    Cerrada = false,
                    CreatedAt = DateTime.UtcNow
                };

                _context.AperturasCaja.Add(apertura);

                // Actualizar estado de la caja
                caja.Estado = EstadoCaja.Abierta;
                caja.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                if (transaccion != null)
                    await transaccion.CommitAsync();

                _logger.LogInformation(
                    "Caja abierta: {Codigo} por {Usuario} con monto inicial ${Monto:N2}",
                    caja.Codigo, usuario, model.MontoInicial);

                // Crear notificación (no debe bloquear la apertura)
                try
                {
                    await NotificarRolesAutorizantesAsync(
                        TipoNotificacion.CajaAbierta,
                        "Caja Abierta",
                        $"Caja {caja.Codigo} abierta por {usuario} con monto inicial ${model.MontoInicial:N2}",
                        $"/Caja/DetallesApertura/{apertura.Id}",
                        PrioridadNotificacion.Baja
                    );
                }
                catch (Exception exNoti)
                {
                    _logger.LogWarning(exNoti, "Error al crear notificación de apertura de caja");
                }

                return apertura;
            }
            catch (InvalidOperationException)
            {
                // Regla de negocio (caja inactiva / ya abierta): el controller la registra como warning y la muestra al usuario.
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al abrir caja");
                throw;
            }
        }

        public async Task<decimal?> ObtenerUltimoEfectivoCierreAsync(int cajaId)
        {
            try
            {
                return await _context.CierresCaja
                    .AsNoTracking()
                    .Where(c => !c.IsDeleted
                        && c.AperturaCaja.CajaId == cajaId
                        && !c.AperturaCaja.IsDeleted)
                    .OrderByDescending(c => c.FechaCierre)
                    .Select(c => (decimal?)c.EfectivoContado)
                    .FirstOrDefaultAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener último efectivo de cierre para caja {CajaId}", cajaId);
                throw;
            }
        }

        public async Task<AperturaCaja?> ObtenerAperturaActivaAsync(int cajaId)
        {
            try
            {
                return await _context.AperturasCaja
                    .Include(a => a.Caja)
                    .Include(a => a.Movimientos)
                    .FirstOrDefaultAsync(a => a.CajaId == cajaId && !a.Cerrada && !a.IsDeleted);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener apertura activa para caja {CajaId}", cajaId);
                throw;
            }
        }

        public async Task<AperturaCaja?> ObtenerAperturaPorIdAsync(int id)
        {
            try
            {
                return await _context.AperturasCaja
                    .Include(a => a.Caja)
                    .Include(a => a.Movimientos)
                    .Include(a => a.Cierre)
                    .FirstOrDefaultAsync(a => a.Id == id && !a.IsDeleted);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener apertura {Id}", id);
                throw;
            }
        }

        public async Task<List<AperturaCaja>> ObtenerAperturasAbiertasAsync()
        {
            try
            {
                return await _context.AperturasCaja
                    .AsNoTracking()
                    .Include(a => a.Caja)
                    .Include(a => a.Movimientos)
                    .Where(a => !a.Cerrada && !a.IsDeleted)
                    .OrderByDescending(a => a.FechaApertura)
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener aperturas abiertas");
                throw;
            }
        }

        public async Task<AperturaCaja?> ObtenerAperturaActivaParaUsuarioAsync(string usuario)
        {
            if (string.IsNullOrWhiteSpace(usuario))
            {
                return null;
            }

            try
            {
                // Excluye aperturas vencidas (de un día comercial anterior): no son válidas para
                // seguir operando, deben cerrarse primero (ver EsAperturaVencida).
                var inicioDiaComercialUtc = InicioDiaComercialUtc;

                return await _context.AperturasCaja
                    .Include(a => a.Caja)
                    .Where(a => !a.Cerrada && !a.IsDeleted && a.UsuarioApertura == usuario
                             && a.FechaApertura >= inicioDiaComercialUtc)
                    .OrderByDescending(a => a.FechaApertura)
                    .FirstOrDefaultAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener apertura activa para usuario {Usuario}", usuario);
                throw;
            }
        }

        public async Task<bool> TieneCajaAbiertaAsync(int cajaId)
        {
            try
            {
                return await _context.AperturasCaja
                    .AnyAsync(a => a.CajaId == cajaId && !a.Cerrada && !a.IsDeleted);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al verificar si caja tiene apertura activa {CajaId}", cajaId);
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<bool> ExisteAlgunaCajaAbiertaAsync()
        {
            try
            {
                return await _context.AperturasCaja
                    .AnyAsync(a => !a.Cerrada && !a.IsDeleted);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al verificar si existe alguna caja abierta");
                throw;
            }
        }

        /// <summary>
        /// Calcula el resumen de efectivo (caja fisica esperada) de una apertura a partir de
        /// sus movimientos ya cargados. Misma logica que el detalle y el cierre, de modo que el
        /// Index muestre el mismo valor que el detalle de apertura. Es un calculo puro (sin DB).
        /// </summary>
        public static AperturaFisicoResumen CalcularResumenFisico(AperturaCaja apertura)
        {
            var movimientos = (apertura.Movimientos ?? Enumerable.Empty<MovimientoCaja>())
                .Where(m => !m.IsDeleted);

            var (ingresos, egresos) = CalcularTotalesMovimientosFisicos(movimientos);

            return new AperturaFisicoResumen
            {
                IngresosFisicos = ingresos,
                EgresosFisicos = egresos,
                CajaFisicaEsperada = apertura.MontoInicial + ingresos - egresos
            };
        }

        /// <summary>
        /// Indica si una apertura sigue abierta desde un día comercial anterior a <paramref name="hoyComercial"/>
        /// ("vencida"). Una apertura vencida no puede seguir operando (ventas, cuotas, movimientos
        /// manuales): debe cerrarse (arqueo + justificación) antes de continuar. Cálculo puro (sin DB),
        /// reutilizado por el enforcement de escritura y por el badge de <c>Caja/Index</c>.
        /// </summary>
        public static bool EsAperturaVencida(AperturaCaja apertura, DateOnly hoyComercial, TimeZoneInfo zonaComercial)
        {
            if (apertura.Cerrada)
            {
                return false;
            }

            var fechaAperturaComercial = DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTimeFromUtc(apertura.FechaApertura, zonaComercial));

            return fechaAperturaComercial < hoyComercial;
        }

        private bool EsAperturaVencida(AperturaCaja apertura) =>
            EsAperturaVencida(apertura, _relojComercial.HoyComercial, _relojComercial.ZonaComercial);

        /// <summary>
        /// Medianoche del día comercial de hoy (Argentina), expresada en UTC. Umbral traducible a
        /// SQL para que las consultas de "apertura activa para operar" excluyan aperturas vencidas
        /// sin necesitar conversión de zona horaria dentro de la query.
        /// </summary>
        private DateTime InicioDiaComercialUtc =>
            TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(_relojComercial.InicioDiaComercial, DateTimeKind.Unspecified),
                _relojComercial.ZonaComercial);

        #endregion

        #region Movimientos de Caja

        /// <summary>
        /// Ejecuta un alta de movimiento de caja bajo el lock compartido de la apertura (H-CAJA-1). Abre una
        /// transacción si no hay una ambiental (y la confirma al terminar bien) o participa en la existente sin
        /// confirmarla. Bajo el lock relee la apertura de la base y rechaza si no existe, está cerrada o vencida:
        /// el cierre toma el mismo lock, así que un movimiento nunca se inserta en una apertura ya cerrada.
        /// Con <paramref name="validarVigencia"/> en false (contramovimiento de venta, H-CAJA-2) la apertura
        /// vencida-pero-abierta sigue admitiéndose (regla comercial vigente), pero una apertura CERRADA se
        /// rechaza siempre: el libro de una caja cerrada es inmutable.
        /// </summary>
        private async Task<T> BajoLockDeAperturaAsync<T>(
            int aperturaId,
            Func<Task<T>> operacion,
            bool validarVigencia = true,
            string mensajeCerrada = "No se pueden registrar movimientos en una caja cerrada",
            string? usuarioPropietario = null)
        {
            var propia = _context.Database.CurrentTransaction == null;
            await using var transaccion = propia ? await _context.Database.BeginTransactionAsync() : null;

            await AperturaCajaConcurrencia.BloquearAsync(_context, aperturaId);

            var apertura = await AperturaCajaConcurrencia.LeerAsync(_context, aperturaId)
                ?? throw new InvalidOperationException("Apertura de caja no encontrada");

            if (apertura.Cerrada)
            {
                throw new InvalidOperationException(mensajeCerrada);
            }

            if (validarVigencia && EsAperturaVencida(apertura))
            {
                throw new InvalidOperationException(MensajeCajaVencida);
            }

            // H-CAJA-4: el id de una apertura resuelto antes del lock es solo un candidato; bajo el lock se exige que
            // siga siendo la caja del usuario que opera (nunca se acepta ni se sustituye por la de otro usuario).
            if (usuarioPropietario != null
                && !string.Equals(apertura.UsuarioApertura, usuarioPropietario, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("La caja indicada no pertenece al usuario que registra el movimiento.");
            }

            var resultado = await operacion();

            if (transaccion != null)
            {
                await transaccion.CommitAsync();
            }

            return resultado;
        }

        /// <summary>
        /// H-IDEM-1. Resuelve un reintento: si ya existe un movimiento con la clave, devuelve ese mismo movimiento
        /// cuando la intención coincide (aun con la caja cerrada: no se escribe nada), y rechaza si difiere.
        /// </summary>
        private async Task<MovimientoCaja?> BuscarMovimientoIdempotenteAsync(MovimientoCajaViewModel model, string usuario)
        {
            var existente = await _context.MovimientosCaja
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.IdempotencyKey == model.IdempotencyKey);

            if (existente == null)
            {
                return null;
            }

            var mismaIntencion = existente.AperturaCajaId == model.AperturaCajaId
                && existente.Tipo == model.Tipo
                && existente.Concepto == model.Concepto
                && existente.Monto == model.Monto
                && existente.Descripcion == model.Descripcion
                && existente.Referencia == model.Referencia
                && existente.Observaciones == model.Observaciones
                && existente.Usuario == usuario;

            if (!mismaIntencion)
            {
                throw new InvalidOperationException(
                    "La clave de la operación ya fue usada con datos distintos. Recargue el formulario para registrar un movimiento nuevo.");
            }

            return existente;
        }

        internal const string IndiceIdempotenciaMovimiento = "IX_MovimientosCaja_IdempotencyKey";

        /// <summary>
        /// FIN-IDEM-HARDENING-P0. True solo si la excepción es una violación REAL de unicidad (SQL Server 2601/2627)
        /// del índice <see cref="IndiceIdempotenciaMovimiento"/>. Cualquier otro error de persistencia (truncamiento,
        /// FK, timeout, deadlock, otra unicidad) NO es un duplicado y debe propagarse.
        /// </summary>
        internal static bool EsViolacionIndiceIdempotencia(DbUpdateException ex)
        {
            for (Exception? actual = ex; actual != null; actual = actual.InnerException)
            {
                if (actual is SqlException sql)
                {
                    return sql.Errors.Cast<SqlError>().Any(e =>
                        e.Number is 2601 or 2627
                        && e.Message.Contains(IndiceIdempotenciaMovimiento, StringComparison.OrdinalIgnoreCase));
                }
            }

            return false;
        }

        /// <summary>
        /// Registra un movimiento de caja. <see cref="MovimientoCajaViewModel.IdempotencyKey"/> es opcional a nivel de
        /// servicio SOLO para llamadores automáticos justificados (p. ej. liquidación de Mercado Libre, que ya tiene su
        /// propia guarda de unicidad por orden); el POST HTTP manual la exige en el controller. Una clave
        /// <see cref="Guid.Empty"/> se rechaza siempre: colisionaría entre operaciones no relacionadas.
        /// </summary>
        public async Task<MovimientoCaja> RegistrarMovimientoAsync(MovimientoCajaViewModel model, string usuario)
        {
            try
            {
                if (model.IdempotencyKey == Guid.Empty)
                {
                    throw new InvalidOperationException("La clave de la operación no es válida. Recargue el formulario.");
                }

                if (model.IdempotencyKey.HasValue)
                {
                    var previo = await BuscarMovimientoIdempotenteAsync(model, usuario);
                    if (previo != null)
                    {
                        return previo;
                    }
                }

                var apertura = await ObtenerAperturaPorIdAsync(model.AperturaCajaId);
                if (apertura == null)
                {
                    throw new InvalidOperationException("Apertura de caja no encontrada");
                }

                if (apertura.Cerrada)
                {
                    throw new InvalidOperationException("No se pueden registrar movimientos en una caja cerrada");
                }

                if (EsAperturaVencida(apertura))
                {
                    throw new InvalidOperationException(MensajeCajaVencida);
                }

                var esReintento = false;
                MovimientoCaja? nuevo = null;
                MovimientoCaja movimiento;
                try
                {
                    movimiento = await BajoLockDeAperturaAsync(model.AperturaCajaId, async () =>
                    {
                        // Con el lock de apertura tomado, un reintento concurrente ya confirmado se ve acá.
                        if (model.IdempotencyKey.HasValue)
                        {
                            var previo = await BuscarMovimientoIdempotenteAsync(model, usuario);
                            if (previo != null)
                            {
                                esReintento = true;
                                return previo;
                            }
                        }

                        // FIN-S-007: bajo el lock de la apertura (sin carrera entre egresos simultáneos), un egreso manual no
                        // puede superar el efectivo físico de la caja salvo que lo cargue un supervisor de caja. Se mide con el
                        // mismo criterio que el cierre (solo movimientos en efectivo): el dinero acreditado por transferencia o
                        // tarjeta no está en la caja y no habilita retirarlo como efectivo.
                        if (model.ExigirSaldoSuficiente && model.Tipo == TipoMovimientoCaja.Egreso)
                        {
                            var movimientosApertura = (await ObtenerMovimientosDeAperturaAsync(model.AperturaCajaId))
                                .Where(m => !m.IsDeleted).ToList();
                            var (ingresosFisicos, egresosFisicos) = CalcularTotalesMovimientosFisicos(movimientosApertura);
                            // Un egreso sin medio de pago explícito (manual o reversión histórica) se clasificaría por el texto libre de
                            // Observaciones; para el límite se cuenta siempre, o bastaría escribir "transferencia" para que no se
                            // descuente. Es conservador: nunca subestima el efectivo que ya salió.
                            var egresosManualesNoFisicos = movimientosApertura
                                .Where(m => m.Tipo == TipoMovimientoCaja.Egreso && !m.TipoPago.HasValue && !EsMovimientoFisico(m))
                                .Sum(m => m.Monto);
                            var efectivoDisponible = apertura.MontoInicial + ingresosFisicos - egresosFisicos - egresosManualesNoFisicos;
                            if (model.Monto > efectivoDisponible)
                            {
                                throw new InvalidOperationException(
                                    $"El egreso (${model.Monto:N2}) supera el efectivo disponible en la caja (${efectivoDisponible:N2}). Solo un supervisor de caja puede registrarlo.");
                            }
                        }

                        nuevo = new MovimientoCaja
                        {
                            AperturaCajaId = model.AperturaCajaId,
                            FechaMovimiento = DateTime.UtcNow,
                            Tipo = model.Tipo,
                            Concepto = model.Concepto,
                            Monto = model.Monto,
                            Descripcion = model.Descripcion,
                            Referencia = model.Referencia,
                            Usuario = usuario,
                            Observaciones = model.Observaciones,
                            IdempotencyKey = model.IdempotencyKey,
                            CreatedAt = DateTime.UtcNow
                        };

                        _context.MovimientosCaja.Add(nuevo);
                        await _context.SaveChangesAsync();
                        return nuevo;
                    });
                }
                catch (DbUpdateException ex) when (model.IdempotencyKey.HasValue && nuevo != null && EsViolacionIndiceIdempotencia(ex))
                {
                    // Misma clave desde otra apertura/conexión: el índice único gana y se resuelve como reintento.
                    // Solo se suelta la entidad propia (sin ChangeTracker.Clear: puede haber estado del llamador). Una
                    // transacción propia ya fue deshecha al salir de BajoLockDeAperturaAsync; una ambiental no se toca
                    // (la violación de unicidad es de sentencia y no la invalida).
                    _context.Entry(nuevo).State = EntityState.Detached;
                    var ganador = await BuscarMovimientoIdempotenteAsync(model, usuario);
                    if (ganador == null)
                    {
                        throw;
                    }

                    return ganador;
                }

                if (esReintento)
                {
                    return movimiento;
                }

                _logger.LogInformation(
                    "Movimiento registrado: {Tipo} - ${Monto:N2} por {Usuario}",
                    model.Tipo, model.Monto, usuario);

                return movimiento;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al registrar movimiento");
                throw;
            }
        }

        public async Task<List<MovimientoCaja>> ObtenerMovimientosDeAperturaAsync(int aperturaId)
        {
            try
            {
                return await _context.MovimientosCaja
                    .AsNoTracking()
                    .Where(m => m.AperturaCajaId == aperturaId && !m.IsDeleted)
                    .OrderBy(m => m.FechaMovimiento)
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener movimientos de apertura {AperturaId}", aperturaId);
                throw;
            }
        }

        public async Task<decimal> CalcularSaldoActualAsync(int aperturaId)
        {
            try
            {
                var apertura = await ObtenerAperturaPorIdAsync(aperturaId);
                if (apertura == null)
                {
                    return 0;
                }

                var (ingresos, egresos) = await ObtenerTotalesMovimientosAsync(aperturaId);

                return apertura.MontoInicial + ingresos - egresos;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al calcular saldo actual para apertura {AperturaId}", aperturaId);
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<decimal> CalcularSaldoRealAsync(int aperturaId)
        {
            try
            {
                var apertura = await ObtenerAperturaPorIdAsync(aperturaId);
                if (apertura == null)
                {
                    return 0;
                }

                var movimientos = await ObtenerMovimientosDeAperturaAsync(aperturaId);

                // VentaIds cuyo ingreso fue Acreditado: usados para filtrar egresos ReversionVenta
                var ventasConIngresoAcreditado = movimientos
                    .Where(m => m.Tipo == TipoMovimientoCaja.Ingreso
                             && m.EstadoAcreditacion == EstadoAcreditacionMovimientoCaja.Acreditado
                             && m.VentaId.HasValue)
                    .Select(m => m.VentaId!.Value)
                    .ToHashSet();

                // Cheques de esta caja acreditados después, en otra caja vigente: el dinero real se asentó allá
                // (movimiento AcreditacionCheque). Acá no se cuenta de nuevo: el saldo histórico no cambia.
                var acreditadosEnOtraCaja = await ObtenerOrigenesAcreditadosEnOtraCajaAsync(aperturaId, movimientos);

                // Ingresos reales: Acreditados explícitamente o sin estado (movimientos manuales en efectivo)
                var ingresosReales = movimientos
                    .Where(m => m.Tipo == TipoMovimientoCaja.Ingreso
                             && !acreditadosEnOtraCaja.Contains(m.Id)
                             && (m.EstadoAcreditacion == EstadoAcreditacionMovimientoCaja.Acreditado
                              || m.EstadoAcreditacion == null))
                    .Sum(m => m.Monto);

                // Egresos reales: sin estado, NoAplica, o ReversionVenta de un ingreso que era Acreditado
                var egresosReales = movimientos
                    .Where(m => m.Tipo == TipoMovimientoCaja.Egreso
                             && (m.EstadoAcreditacion == null
                              || m.EstadoAcreditacion == EstadoAcreditacionMovimientoCaja.NoAplica
                              || (m.EstadoAcreditacion == EstadoAcreditacionMovimientoCaja.Revertido
                                  && ((m.VentaId.HasValue && ventasConIngresoAcreditado.Contains(m.VentaId.Value))
                                      // B13: reversión de un cheque acreditado asentada en la caja vigente (el ingreso
                                      // acreditado vive en otra caja o es un asiento AcreditacionCheque sin VentaId).
                                      // Solo se crea si el cheque estaba Acreditado, por eso siempre es dinero real.
                                      || m.MovimientoOrigenId.HasValue))))
                    .Sum(m => m.Monto);

                return apertura.MontoInicial + ingresosReales - egresosReales;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al calcular saldo real para apertura {AperturaId}", aperturaId);
                throw;
            }
        }

        /// <summary>
        /// H-CAJA-3. Acredita un ingreso Pendiente bajo el MISMO lock de apertura que el cierre y los altas de
        /// movimientos (H-CAJA-1). Decisión comercial: la caja puede cerrarse con ingresos pendientes, pero una vez
        /// cerrada la acreditación directa se rechaza (cambiaría el saldo histórico de la apertura); su confirmación
        /// posterior requiere una conciliación auditada que NO está implementada. La apertura vencida pero todavía
        /// abierta sigue admitiendo la acreditación (comportamiento previo, sin regla nueva).
        /// </summary>
        /// <inheritdoc/>
        public async Task<MovimientoCaja> AcreditarMovimientoAsync(int movimientoId, string usuario)
        {
            try
            {
                // Lectura previa sin tracking: sólo para conocer la apertura y rechazar temprano lo que no cambia con el lock.
                var previo = await _context.MovimientosCaja
                    .AsNoTracking()
                    .Where(m => m.Id == movimientoId && !m.IsDeleted)
                    .Select(m => new { m.AperturaCajaId, m.Tipo })
                    .FirstOrDefaultAsync();

                if (previo == null)
                {
                    throw new InvalidOperationException("Movimiento no encontrado.");
                }

                if (previo.Tipo != TipoMovimientoCaja.Ingreso)
                {
                    throw new InvalidOperationException("Solo se pueden acreditar movimientos de ingreso.");
                }

                var acreditado = await BajoLockDeAperturaAsync(
                    previo.AperturaCajaId,
                    async () =>
                    {
                        var movimiento = await _context.MovimientosCaja
                            .FirstOrDefaultAsync(m => m.Id == movimientoId && !m.IsDeleted)
                            ?? throw new InvalidOperationException("Movimiento no encontrado.");

                        // Con el lock tomado, el estado definitivo sale de la base: la entidad pudo estar rastreada y obsoleta.
                        await _context.Entry(movimiento).ReloadAsync();

                        if (movimiento.IsDeleted)
                        {
                            throw new InvalidOperationException("Movimiento no encontrado.");
                        }

                        if (movimiento.Tipo != TipoMovimientoCaja.Ingreso)
                        {
                            throw new InvalidOperationException("Solo se pueden acreditar movimientos de ingreso.");
                        }

                        if (movimiento.EstadoAcreditacion != EstadoAcreditacionMovimientoCaja.Pendiente)
                        {
                            throw new InvalidOperationException(
                                $"Solo se puede acreditar un movimiento en estado Pendiente. Estado actual: {movimiento.EstadoAcreditacion}.");
                        }

                        movimiento.EstadoAcreditacion = EstadoAcreditacionMovimientoCaja.Acreditado;

                        // Mismo SaveChanges que la acreditación: no puede quedar acreditado sin su evento. Sin PII del cliente.
                        _auditoria?.AgregarEvento("Caja", "AcreditarMovimiento", $"MovimientoCaja:{movimiento.Id}",
                            $"Apertura={movimiento.AperturaCajaId}; Concepto={movimiento.Concepto}; Medio={movimiento.TipoPago}; Monto={movimiento.Monto:0.00}; Usuario={usuario}");

                        await _context.SaveChangesAsync();
                        return movimiento;
                    },
                    validarVigencia: false,
                    mensajeCerrada: MensajeAcreditacionCajaCerrada);

                _logger.LogInformation(
                    "Movimiento {MovimientoId} acreditado manualmente por {Usuario}",
                    movimientoId, usuario);

                return acreditado;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al acreditar movimiento {MovimientoId}", movimientoId);
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<AperturaCaja?> ObtenerAperturaActivaParaVentaAsync()
        {
            try
            {
                // Excluye aperturas vencidas (de un día comercial anterior): no son válidas para
                // seguir operando, deben cerrarse primero (ver EsAperturaVencida).
                var inicioDiaComercialUtc = InicioDiaComercialUtc;

                // Obtener la primera caja abierta (ordenada por Id para consistencia)
                return await _context.AperturasCaja
                    .Where(a => !a.Cerrada && !a.IsDeleted && a.FechaApertura >= inicioDiaComercialUtc)
                    .OrderBy(a => a.Id)
                    .FirstOrDefaultAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener apertura activa para venta");
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<MovimientoCaja?> RegistrarMovimientoVentaAsync(
            int ventaId,
            string ventaNumero,
            decimal monto,
            TipoPago tipoPago,
            string usuario)
        {
            try
            {
                // Las ventas a crédito personal no generan ingreso inmediato en caja
                // El dinero ingresa cuando el cliente paga las cuotas
                if (tipoPago == TipoPago.CreditoPersonal || tipoPago == TipoPago.CuentaCorriente)
                {
                    _logger.LogDebug(
                        "Venta {VentaNumero} es a crédito/cuenta corriente, no se registra movimiento de caja inmediato",
                        ventaNumero);
                    return null;
                }

                AperturaCaja? apertura = null;
                int? aperturaId = null;
                string? vendedorUserId = null;
                decimal? recargoDebitoAplicado = null;
                decimal importeEnvioIncluido = 0m;

                if (ventaId > 0)
                {
                    var ventaData = await _context.Ventas
                        .AsNoTracking()
                        .Where(v => v.Id == ventaId && !v.IsDeleted)
                        .Select(v => new
                        {
                            v.AperturaCajaId,
                            v.VendedorUserId,
                            v.Total,
                            // Sólo el envío legacy va aparte de Total; el nuevo ya está dentro de Total.
                            CostoEnvio = v.Envio != null && !v.Envio.IncluidoEnTotal ? v.Envio.CostoEnvio : null,
                            RecargoDebitoAplicado = v.DatosTarjeta != null
                                ? v.DatosTarjeta.RecargoAplicado
                                : null
                        })
                        .FirstOrDefaultAsync();

                    if (ventaData != null)
                    {
                        aperturaId = ventaData.AperturaCajaId;
                        vendedorUserId = ventaData.VendedorUserId;
                        // Sólo se anota "incluye envío" si el monto cobrado realmente lo contiene
                        // (Total + envío); trazabilidad del ingreso único de la venta.
                        var envioVenta = VentaMontos.NormalizarImporteEnvio(ventaData.CostoEnvio);
                        if (envioVenta > 0m && monto >= ventaData.Total + envioVenta)
                            importeEnvioIncluido = envioVenta;
                        recargoDebitoAplicado = tipoPago == TipoPago.TarjetaDebito
                            ? ventaData.RecargoDebitoAplicado
                            : null;
                    }
                }

                if (aperturaId.HasValue)
                {
                    apertura = await _context.AperturasCaja
                        .FirstOrDefaultAsync(a => a.Id == aperturaId.Value && !a.IsDeleted);

                    if (apertura == null)
                    {
                        _logger.LogWarning(
                            "Apertura asociada a la venta {VentaNumero} no encontrada o eliminada. AperturaCajaId: {AperturaCajaId}",
                            ventaNumero,
                            aperturaId.Value);
                        throw new InvalidOperationException("Apertura asociada a la venta no encontrada o eliminada.");
                    }
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(vendedorUserId))
                    {
                        _logger.LogWarning(
                            "Venta {VentaNumero} no tiene AperturaCajaId y no hay soporte para resolver apertura activa por UserId.",
                            ventaNumero);
                        throw new InvalidOperationException("No hay apertura activa para el vendedor de la venta.");
                    }

                    _logger.LogWarning(
                        "Venta {VentaNumero} sin AperturaCajaId ni VendedorUserId. Movimiento no trazable.",
                        ventaNumero);
                    throw new InvalidOperationException("Venta no trazable: falta apertura y vendedor.");
                }

                // Determinar el concepto y estado de acreditación según el tipo de pago.
                // Efectivo: acreditado inmediato. Transferencia/MP/Tarjeta: pendiente de confirmación bancaria.
                var (concepto, estadoAcreditacion) = tipoPago switch
                {
                    TipoPago.Efectivo => (ConceptoMovimientoCaja.VentaEfectivo, EstadoAcreditacionMovimientoCaja.Acreditado),
                    TipoPago.Transferencia => (ConceptoMovimientoCaja.VentaTransferencia, EstadoAcreditacionMovimientoCaja.Pendiente),
                    TipoPago.MercadoPago => (ConceptoMovimientoCaja.VentaMercadoPago, EstadoAcreditacionMovimientoCaja.Pendiente),
                    TipoPago.TarjetaDebito or TipoPago.TarjetaCredito or TipoPago.Tarjeta => (ConceptoMovimientoCaja.VentaTarjeta, EstadoAcreditacionMovimientoCaja.Pendiente),
                    TipoPago.Cheque => (ConceptoMovimientoCaja.VentaCheque, EstadoAcreditacionMovimientoCaja.Pendiente),
                    // Canje de nota de crédito: no entra efectivo ni hay nada que acreditar (NoAplica: nunca suma al saldo real).
                    TipoPago.NotaCredito => (ConceptoMovimientoCaja.VentaNotaCredito, EstadoAcreditacionMovimientoCaja.NoAplica),
                    TipoPago.CreditoPersonal or TipoPago.CuentaCorriente => throw new InvalidOperationException(
                        $"Los pagos a crédito no deben llegar aquí, fueron filtrados previamente: {tipoPago}"),
                    _ => throw new NotSupportedException($"Tipo de pago no soportado para movimiento de caja: {tipoPago}")
                };

                var movimiento = await BajoLockDeAperturaAsync(apertura.Id, async () =>
                {
                    var nuevo = new MovimientoCaja
                    {
                        AperturaCajaId = apertura.Id,
                        FechaMovimiento = DateTime.UtcNow,
                        Tipo = TipoMovimientoCaja.Ingreso,
                        Concepto = concepto,
                        EstadoAcreditacion = estadoAcreditacion,
                        TipoPago = tipoPago,
                        VentaId = ventaId,
                        Monto = monto,
                        Descripcion = $"Venta {ventaNumero}",
                        Referencia = ventaNumero,
                        ReferenciaId = ventaId,
                        RecargoDebitoAplicado = recargoDebitoAplicado,
                        MedioPagoDetalle = ResolverMedioPagoDetalle(tipoPago),
                        Usuario = usuario,
                        Observaciones = importeEnvioIncluido > 0m
                            ? $"Pago: {tipoPago} · incluye envío {importeEnvioIncluido.ToString("C2", CultureInfo.GetCultureInfo("es-AR"))}"
                            : $"Pago: {tipoPago}",
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.MovimientosCaja.Add(nuevo);
                    await _context.SaveChangesAsync();
                    return nuevo;
                });

                _logger.LogInformation(
                    "Movimiento de caja registrado para venta {VentaNumero}: ${Monto:N2} ({TipoPago})",
                    ventaNumero, monto, tipoPago);

                return movimiento;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al registrar movimiento de venta {VentaNumero}", ventaNumero);
                throw;
            }
        }

        /// <inheritdoc/>
        public Task<MovimientoCaja?> RegistrarMovimientoCuotaAsync(
            int cuotaId,
            string creditoNumero,
            int numeroCuota,
            decimal monto,
            string medioPago,
            string usuario)
            => RegistrarMovimientoCuotaAsync(
                cuotaId,
                creditoNumero,
                numeroCuota,
                montoBase: monto,
                recargoMedioPago: 0m,
                tipoPago: null,
                medioPago,
                usuario);

        public Task<MovimientoCaja?> RegistrarMovimientoCuotaAsync(
            int cuotaId,
            string creditoNumero,
            int numeroCuota,
            decimal montoBase,
            decimal recargoMedioPago,
            TipoPago? tipoPago,
            string medioPago,
            string usuario)
            => RegistrarMovimientoCuotaCoreAsync(
                cuotaId, creditoNumero, numeroCuota, montoBase, recargoMedioPago, tipoPago, medioPago, usuario,
                aperturaIdCandidata: null);

        /// <inheritdoc/>
        public Task<MovimientoCaja?> RegistrarMovimientoCuotaAsync(
            int cuotaId,
            string creditoNumero,
            int numeroCuota,
            decimal montoBase,
            decimal recargoMedioPago,
            TipoPago? tipoPago,
            string medioPago,
            string usuario,
            int aperturaIdCandidata)
            => RegistrarMovimientoCuotaCoreAsync(
                cuotaId, creditoNumero, numeroCuota, montoBase, recargoMedioPago, tipoPago, medioPago, usuario,
                aperturaIdCandidata);

        private async Task<MovimientoCaja?> RegistrarMovimientoCuotaCoreAsync(
            int cuotaId,
            string creditoNumero,
            int numeroCuota,
            decimal montoBase,
            decimal recargoMedioPago,
            TipoPago? tipoPago,
            string medioPago,
            string usuario,
            int? aperturaIdCandidata)
        {
            // D5: las cuotas de crédito no se cobran con cheque (defensa en profundidad: ya lo rechaza CreditoService).
            if (tipoPago == TipoPago.Cheque
                || MediosPagoCredito.EsCheque(medioPago)
                || (Enum.TryParse<TipoPago>(medioPago?.Trim(), ignoreCase: true, out var tipoDelTexto) && tipoDelTexto == TipoPago.Cheque))
                throw new InvalidOperationException(MediosPagoCredito.MensajeChequeNoAdmitido);

            try
            {
                // El cobro se imputa a la caja abierta del usuario que cobra (mismo criterio que la
                // venta). Antes caía en "la primera caja abierta del sistema": el dinero quedaba en
                // la caja de otro usuario y el cobrador, sin caja asignada, no veía el pago.
                //
                // H-CAJA-4: con candidata resuelta por el llamador NO se vuelve a consultar la apertura acá (esa
                // lectura, bajo la transacción SERIALIZABLE del cobro, deja un RangeS-S que choca con el cierre).
                // Se toma el lock de la apertura de inmediato y BajoLockDeAperturaAsync revalida todo desde la base.
                int aperturaId;
                if (aperturaIdCandidata.HasValue)
                {
                    aperturaId = aperturaIdCandidata.Value;
                }
                else
                {
                    var apertura = await ObtenerAperturaActivaParaUsuarioAsync(usuario);
                    if (apertura == null)
                    {
                        _logger.LogWarning(
                            "El usuario {Usuario} no tiene caja abierta para registrar cobro de cuota {CreditoNumero} #{NumeroCuota}",
                            usuario, creditoNumero, numeroCuota);
                        return null;
                    }

                    aperturaId = apertura.Id;
                }

                var movimiento = await BajoLockDeAperturaAsync(aperturaId, async () =>
                {
                    var nuevo = new MovimientoCaja
                    {
                        AperturaCajaId = aperturaId,
                        FechaMovimiento = DateTime.UtcNow,
                        Tipo = TipoMovimientoCaja.Ingreso,
                        Concepto = ConceptoMovimientoCaja.CobroCuota,
                        Monto = montoBase + recargoMedioPago,
                        ImporteBase = montoBase,
                        RecargoMedioPago = recargoMedioPago > 0 ? recargoMedioPago : null,
                        DescuentoMedioPago = recargoMedioPago < 0 ? -recargoMedioPago : null,
                        TipoPago = tipoPago,
                        MedioPagoDetalle = medioPago,
                        Descripcion = $"Cobro cuota #{numeroCuota} - Crédito {creditoNumero}",
                        Referencia = $"{creditoNumero}-C{numeroCuota}",
                        ReferenciaId = cuotaId,
                        Usuario = usuario,
                        Observaciones = $"Medio de pago: {medioPago}",
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.MovimientosCaja.Add(nuevo);
                    await _context.SaveChangesAsync();
                    return nuevo;
                }, usuarioPropietario: aperturaIdCandidata.HasValue ? usuario : null);

                _logger.LogInformation(
                    "Movimiento de caja registrado para cuota #{NumeroCuota} de crédito {CreditoNumero}: ${Monto:N2} (base ${Base:N2}, ajuste medio ${Ajuste:N2})",
                    numeroCuota, creditoNumero, movimiento.Monto, montoBase, recargoMedioPago);

                return movimiento;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, 
                    "Error al registrar movimiento de cuota #{NumeroCuota} del crédito {CreditoNumero}", 
                    numeroCuota, creditoNumero);
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<MovimientoCaja?> RegistrarMovimientoAnticipoAsync(
            int creditoId,
            string creditoNumero,
            decimal montoAnticipo,
            string usuario,
            int? ventaId = null)
        {
            try
            {
                // Si no hay anticipo, no registrar nada
                if (montoAnticipo <= 0)
                {
                    return null;
                }

                // FIN-ANT-P0 (H-ANT-2): fail-closed. Un anticipo > 0 que no puede asentarse es un error de negocio,
                // nunca un null silencioso (el llamador revierte toda su transacción).
                var apertura = await ObtenerAperturaActivaParaUsuarioAsync(usuario);
                if (apertura == null)
                {
                    _logger.LogWarning(
                        "No hay caja abierta para registrar anticipo del crédito {CreditoNumero}",
                        creditoNumero);
                    throw new InvalidOperationException(
                        $"No se puede registrar el anticipo del crédito {creditoNumero}: el usuario no tiene una caja abierta.");
                }

                // Idempotencia: un reintento para la misma venta no asienta un segundo anticipo.
                if (ventaId.HasValue)
                {
                    var existente = await _context.MovimientosCaja
                        .AsNoTracking()
                        .FirstOrDefaultAsync(m => !m.IsDeleted
                            && m.Tipo == TipoMovimientoCaja.Ingreso
                            && m.Concepto == ConceptoMovimientoCaja.AnticipoCredito
                            && m.VentaId == ventaId.Value);
                    if (existente != null)
                    {
                        _logger.LogWarning(
                            "Anticipo de la venta {VentaId} ya registrado (movimiento {MovimientoId}); no se duplica",
                            ventaId.Value, existente.Id);
                        return existente;
                    }
                }

                var movimiento = await BajoLockDeAperturaAsync(apertura.Id, async () =>
                {
                    var nuevo = new MovimientoCaja
                    {
                        AperturaCajaId = apertura.Id,
                        FechaMovimiento = DateTime.UtcNow,
                        Tipo = TipoMovimientoCaja.Ingreso,
                        Concepto = ConceptoMovimientoCaja.AnticipoCredito,
                        Monto = montoAnticipo,
                        Descripcion = $"Anticipo de crédito {creditoNumero}",
                        Referencia = $"{creditoNumero}-ANT",
                        ReferenciaId = creditoId, // se preserva: para anticipos el ReferenciaId histórico es el crédito
                        VentaId = ventaId,
                        Usuario = usuario,
                        Observaciones = "Pago inicial que reduce el monto a financiar",
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.MovimientosCaja.Add(nuevo);
                    await _context.SaveChangesAsync();
                    return nuevo;
                });

                _logger.LogInformation(
                    "Movimiento de caja registrado para anticipo de crédito {CreditoNumero}: ${Monto:N2}",
                    creditoNumero, montoAnticipo);

                return movimiento;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, 
                    "Error al registrar movimiento de anticipo del crédito {CreditoNumero}", 
                    creditoNumero);
                throw;
            }
        }

        private static string MensajeReversionCajaCerrada(string ventaNumero) =>
            $"No se puede cancelar la venta {ventaNumero}: el ingreso original pertenece a una caja ya cerrada. " +
            "Se requiere un procedimiento de reversión auditada.";

        /// <inheritdoc/>
        public async Task<MovimientoCaja?> RegistrarContramovimientoVentaAsync(
            int ventaId,
            string ventaNumero,
            string motivo,
            string usuario)
        {
            try
            {
                // Solo se revierte el ingreso de la PROPIA venta. ReferenciaId es polimórfico
                // (venta, cuota, crédito, devolución, orden ML...), por lo que nunca alcanza por sí
                // solo para identificar la operación: se exige además concepto de cobro de venta.
                var movimientoOriginal = await _context.MovimientosCaja
                    .Where(IngresoVentaCaja.Directo(ventaId))
                    .OrderBy(m => m.Id)
                    .FirstOrDefaultAsync();

                // Fallback para movimientos históricos sin VentaId: además del concepto de venta,
                // la Referencia textual debe ser el número de ESTA venta.
                if (movimientoOriginal == null)
                {
                    movimientoOriginal = await _context.MovimientosCaja
                        .Where(IngresoVentaCaja.HistoricoSinVenta(ventaId, ventaNumero))
                        .OrderBy(m => m.Id)
                        .FirstOrDefaultAsync();
                }

                if (movimientoOriginal == null)
                {
                    _logger.LogInformation(
                        "Venta {VentaNumero} no tiene MovimientoCaja de ingreso. No se crea contramovimiento.",
                        ventaNumero);
                    return null;
                }

                // Guard: evitar doble reversión
                var yaRevertido = await _context.MovimientosCaja
                    .AnyAsync(m => m.VentaId == ventaId
                                && m.Tipo == TipoMovimientoCaja.Egreso
                                && m.Concepto == ConceptoMovimientoCaja.ReversionVenta
                                && !m.IsDeleted);

                if (yaRevertido)
                {
                    _logger.LogWarning(
                        "Venta {VentaNumero} ya tiene contramovimiento de reversión. No se duplica.",
                        ventaNumero);
                    return null;
                }

                // H-CAJA-2: la apertura original debe existir. Si falta o está eliminada, no se informa éxito dejando
                // una cancelación con efectos monetarios incompletos: se rechaza (el llamador revierte su transacción).
                // La decisión definitiva sobre cerrada/abierta se toma abajo, bajo el lock compartido de la apertura.
                var aperturaOriginal = await _context.AperturasCaja
                    .AsNoTracking()
                    .Where(a => a.Id == movimientoOriginal.AperturaCajaId && !a.IsDeleted)
                    .Select(a => new { a.Cerrada })
                    .FirstOrDefaultAsync();

                if (aperturaOriginal == null)
                {
                    throw new InvalidOperationException(
                        $"No se puede cancelar la venta {ventaNumero}: la caja del ingreso original (apertura " +
                        $"{movimientoOriginal.AperturaCajaId}) no existe o fue eliminada. Se requiere un procedimiento de reversión auditada.");
                }

                // B13: cheque recibido cuya caja ya cerró. La caja cerrada es inmutable (no se reabre ni se agregan movimientos):
                // la contrapartida auditada se asienta en la caja VIGENTE del usuario. Ver CajaService.Cheques.cs.
                var esChequeVenta = movimientoOriginal.Concepto == ConceptoMovimientoCaja.VentaCheque;
                if (esChequeVenta && aperturaOriginal.Cerrada)
                {
                    return await ContramovimientoChequeCajaCerradaAsync(
                        movimientoOriginal.Id, movimientoOriginal.AperturaCajaId, ventaId, ventaNumero, motivo, usuario);
                }

                // H-CAJA-2: la reversión se asienta en la apertura ORIGINAL y sólo si sigue ABIERTA; se relee bajo el
                // lock compartido con el cierre, así que nunca se inserta un egreso en una caja ya cerrada.
                MovimientoCaja? contramovimiento;
                try
                {
                contramovimiento = await BajoLockDeAperturaAsync<MovimientoCaja?>(movimientoOriginal.AperturaCajaId, async () =>
                {
                    // Cheque ya rechazado (releído bajo el lock): su salida ya está asentada (egreso RechazoCheque si estaba
                    // acreditado; ingreso Rechazado, que no suma, si no). Reversar de nuevo duplicaría la salida.
                    await _context.Entry(movimientoOriginal).ReloadAsync();
                    if (await ChequeRechazadoAsync(movimientoOriginal))
                        return null;

                    var nuevo = new MovimientoCaja
                    {
                        AperturaCajaId = movimientoOriginal.AperturaCajaId,
                        FechaMovimiento = DateTime.UtcNow,
                        Tipo = TipoMovimientoCaja.Egreso,
                        Concepto = ConceptoMovimientoCaja.ReversionVenta,
                        EstadoAcreditacion = EstadoAcreditacionMovimientoCaja.Revertido,
                        TipoPago = movimientoOriginal.TipoPago,
                        VentaId = ventaId,
                        Monto = movimientoOriginal.Monto,
                        Descripcion = $"Reversión por cancelación de venta {ventaNumero}",
                        Referencia = ventaNumero,
                        ReferenciaId = ventaId,
                        MedioPagoDetalle = movimientoOriginal.MedioPagoDetalle,
                        Usuario = usuario,
                        Observaciones = $"Contramovimiento del ingreso #{movimientoOriginal.Id}. Motivo: {motivo}",
                        CreatedAt = DateTime.UtcNow
                    };

                    // Un ingreso todavía Pendiente (cheque, tarjeta, transferencia, MP) de una venta cancelada nunca se va a
                    // acreditar: se anula para que no quede como "pendiente de acreditación" ni pueda acreditarse después.
                    // El estado se relee bajo el lock (una acreditación concurrente ya confirmada se respeta). El saldo
                    // total no cambia (el egreso Revertido sigue contrapesando) y el saldo real tampoco (ni el ingreso
                    // Anulado ni su reversión cuentan como dinero cobrado).
                    await _context.Entry(movimientoOriginal).ReloadAsync();
                    if (movimientoOriginal.EstadoAcreditacion == EstadoAcreditacionMovimientoCaja.Pendiente)
                    {
                        movimientoOriginal.EstadoAcreditacion = EstadoAcreditacionMovimientoCaja.Anulado;
                        movimientoOriginal.UpdatedAt = DateTime.UtcNow;
                    }

                    _context.MovimientosCaja.Add(nuevo);
                    await _context.SaveChangesAsync();
                    return nuevo;
                }, validarVigencia: false, mensajeCerrada: MensajeReversionCajaCerrada(ventaNumero));
                }
                catch (InvalidOperationException ex) when (esChequeVenta && ex.Message == MensajeReversionCajaCerrada(ventaNumero))
                {
                    // La caja se cerró entre la lectura y el lock: se sigue por la vía de caja cerrada (B13).
                    return await ContramovimientoChequeCajaCerradaAsync(
                        movimientoOriginal.Id, movimientoOriginal.AperturaCajaId, ventaId, ventaNumero, motivo, usuario);
                }

                if (contramovimiento == null)
                {
                    _logger.LogInformation(
                        "Venta {VentaNumero}: el cheque ya estaba rechazado, no se agrega reversión (la salida ya está asentada).",
                        ventaNumero);
                    return null;
                }

                _logger.LogInformation(
                    "Contramovimiento de caja creado para venta {VentaNumero}: Egreso ${Monto:N2}",
                    ventaNumero, contramovimiento.Monto);

                return contramovimiento;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al registrar contramovimiento de venta {VentaNumero}", ventaNumero);
                throw;
            }
        }

        public async Task<MovimientoCaja> RegistrarMovimientoDevolucionAsync(
            int devolucionId,
            int ventaId,
            string ventaNumero,
            string devolucionNumero,
            decimal monto,
            string usuario)
        {
            try
            {
                if (monto <= 0)
                {
                    throw new InvalidOperationException("El monto del reembolso debe ser mayor a cero.");
                }

                var apertura = await ObtenerAperturaActivaParaUsuarioAsync(usuario);

                if (apertura == null)
                {
                    throw new InvalidOperationException("No hay una caja abierta para registrar el reembolso.");
                }

                // D4: el reembolso sale en efectivo; si la venta se pagó con un cheque que todavía no se cobró (o que el banco
                // rechazó) no hay dinero recibido que devolver. El estado del cheque se valida BAJO el mismo lock que usa el
                // rechazo (la apertura del ingreso del cheque, y luego la caja vigente): rechazo y devolución se serializan.
                var aperturaDelCheque = await ObtenerAperturaDelChequeDeVentaAsync(ventaId);
                // F-4: una venta es "de cheque" por su medio de pago o por tener datos de cheque; se resuelve antes de tomar locks.
                var esVentaCheque = await _context.Ventas.AsNoTracking().AnyAsync(v => v.Id == ventaId && v.TipoPago == TipoPago.Cheque)
                    || await _context.DatosCheque.AsNoTracking().AnyAsync(d => d.VentaId == ventaId && !d.IsDeleted);

                Task<MovimientoCaja> Registrar() => BajoLockDeAperturaAsync(apertura.Id, async () =>
                {
                    await ValidarReembolsoContraChequeAsync(ventaId, ventaNumero, esVentaCheque);

                    // O-1: el reembolso sale en efectivo FÍSICO; bajo el lock de la apertura (sin carrera entre devoluciones
                    // simultáneas) se mide con el mismo criterio que el arqueo y no puede dejar negativo el efectivo esperado.
                    var movimientosApertura = await ObtenerMovimientosDeAperturaAsync(apertura.Id);
                    var (ingresosFisicos, egresosFisicos) = CalcularTotalesMovimientosFisicos(movimientosApertura);
                    var efectivoDisponible = apertura.MontoInicial + ingresosFisicos - egresosFisicos;
                    if (monto > efectivoDisponible)
                    {
                        throw new InvalidOperationException(
                            $"Efectivo insuficiente en la caja para reembolsar: disponible ${Math.Max(efectivoDisponible, 0m):N2}, reembolso solicitado ${monto:N2}.");
                    }

                    var nuevo = new MovimientoCaja
                    {
                        AperturaCajaId = apertura.Id,
                        FechaMovimiento = DateTime.UtcNow,
                        Tipo = TipoMovimientoCaja.Egreso,
                        Concepto = ConceptoMovimientoCaja.DevolucionCliente,
                        // El reembolso sale como efectivo físico de la caja (no hay reversa por el medio original)
                        TipoPago = TipoPago.Efectivo,
                        Monto = monto,
                        Descripcion = $"Reembolso devolución {devolucionNumero}",
                        Referencia = devolucionNumero,
                        ReferenciaId = devolucionId,
                        Usuario = usuario,
                        Observaciones = $"Venta origen: {ventaNumero} (ID {ventaId})",
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.MovimientosCaja.Add(nuevo);
                    await _context.SaveChangesAsync();
                    return nuevo;
                });

                var movimiento = aperturaDelCheque.HasValue
                    ? await BajoLockDeOrigenChequeAsync(aperturaDelCheque.Value, Registrar)
                    : await Registrar();

                _logger.LogInformation(
                    "Movimiento de caja registrado para devolución {DevolucionNumero}: ${Monto:N2}",
                    devolucionNumero, monto);

                return movimiento;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al registrar movimiento de devolución {DevolucionNumero}", devolucionNumero);
                throw;
            }
        }

        /// <summary>
        /// Clave del cobro de la diferencia de un cambio. Es determinística: el índice único de las claves de los movimientos impide cobrar dos veces
        /// la diferencia de la misma devolución.
        /// </summary>
        public static Guid ClaveCobroCambioProducto(int devolucionId) =>
            new(devolucionId, 0x0DE5, 0x0CAB, [0x44, 0x49, 0x46, 0x45, 0x52, 0x45, 0x4E, 0x43]);

        /// <inheritdoc/>
        public async Task<MovimientoCaja> RegistrarCobroCambioProductoAsync(
            int devolucionId,
            string devolucionNumero,
            int ventaId,
            string ventaNumero,
            decimal monto,
            TipoPago medio,
            string usuario)
        {
            if (monto <= 0m)
                throw new InvalidOperationException("La diferencia a cobrar debe ser mayor a cero.");
            if (medio is not (TipoPago.Efectivo or TipoPago.Transferencia))
                throw new InvalidOperationException("La diferencia de un cambio se cobra en efectivo o por transferencia.");

            var apertura = await ObtenerAperturaActivaParaUsuarioAsync(usuario)
                ?? throw new InvalidOperationException("Abrí tu caja para cobrar la diferencia.");
            var clave = ClaveCobroCambioProducto(devolucionId);
            var yaCobrada = $"La devolución {devolucionNumero} ya tiene cobrada su diferencia.";

            MovimientoCaja? nuevo = null;
            try
            {
                var movimiento = await BajoLockDeAperturaAsync(apertura.Id, async () =>
                {
                    if (await _context.MovimientosCaja.AsNoTracking().AnyAsync(m => m.IdempotencyKey == clave))
                        throw new InvalidOperationException(yaCobrada);

                    // El mismo trato que el cobro de una venta con ese medio: el efectivo entra a la caja física y queda acreditado; la
                    // transferencia no es efectivo y queda pendiente de acreditar, como VentaTransferencia.
                    nuevo = new MovimientoCaja
                    {
                        AperturaCajaId = apertura.Id,
                        FechaMovimiento = DateTime.UtcNow,
                        Tipo = TipoMovimientoCaja.Ingreso,
                        Concepto = ConceptoMovimientoCaja.CobroCambioProducto,
                        TipoPago = medio,
                        EstadoAcreditacion = medio == TipoPago.Efectivo
                            ? EstadoAcreditacionMovimientoCaja.Acreditado
                            : EstadoAcreditacionMovimientoCaja.Pendiente,
                        MedioPagoDetalle = ResolverMedioPagoDetalle(medio),
                        Monto = monto,
                        Descripcion = $"Diferencia del cambio {devolucionNumero}",
                        Referencia = devolucionNumero,
                        ReferenciaId = devolucionId,
                        Usuario = usuario,
                        // Sin VentaId: no es un cobro de la venta de origen (no la salda, no se revierte si se cancela ni cuenta para reembolsos).
                        Observaciones = $"Venta origen: {ventaNumero} (ID {ventaId})",
                        IdempotencyKey = clave,
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.MovimientosCaja.Add(nuevo);
                    await _context.SaveChangesAsync();
                    return nuevo;
                }, usuarioPropietario: usuario);

                _logger.LogInformation(
                    "Diferencia de cambio cobrada para devolución {DevolucionNumero}: ${Monto:N2} ({Medio})",
                    devolucionNumero, monto, medio);

                return movimiento;
            }
            catch (DbUpdateException ex) when (nuevo != null && EsViolacionIndiceIdempotencia(ex))
            {
                // Otro envío de la misma devolución ya la cobró: no se cobra dos veces.
                _context.Entry(nuevo).State = EntityState.Detached;
                throw new InvalidOperationException(yaCobrada);
            }
        }

        #endregion

        #region Cierre de Caja

        public async Task<CierreCaja> CerrarCajaAsync(CerrarCajaViewModel model, string usuario)
        {
            try
            {
                // H-CAJA-1: el cierre toma el MISMO lock de apertura que todo alta de movimiento y recién bajo él
                // relee la apertura, lee los movimientos definitivos, calcula, crea el cierre y la marca cerrada,
                // todo en una sola transacción. Un movimiento en vuelo se confirma antes (y entra en los totales) o
                // espera, ve la apertura cerrada y se rechaza.
                var propia = _context.Database.CurrentTransaction == null;
                await using var transaccion = propia ? await _context.Database.BeginTransactionAsync() : null;

                await AperturaCajaConcurrencia.BloquearAsync(_context, model.AperturaCajaId);

                var apertura = await ObtenerAperturaPorIdAsync(model.AperturaCajaId);
                if (apertura == null)
                {
                    throw new InvalidOperationException("Apertura de caja no encontrada");
                }

                // Una entidad ya rastreada (transacción ambiental) puede estar obsoleta: se fuerza el estado de la base.
                await _context.Entry(apertura).ReloadAsync();

                if (apertura.Cerrada)
                {
                    throw new InvalidOperationException("La caja ya está cerrada");
                }

                // Fase 4.8 (D48-04): un cobro en dólares declarado y sin completar es un ingreso en pesos que no existe: no se cierra así.
                await Moneda.CobrosDolaresPendientesCierre.VerificarAsync(_context, model.AperturaCajaId, usuario);

                var movimientos = await ObtenerMovimientosDeAperturaAsync(model.AperturaCajaId);
                var (ingresos, egresos) = CalcularTotalesMovimientosFisicos(movimientos);
                var montoEsperado = apertura.MontoInicial + ingresos - egresos;
                var montoReal = model.EfectivoContado + model.ChequesContados + model.ValesContados;
                var diferencia = montoReal - montoEsperado;

                // L6: cada moneda con su tolerancia y su justificación; todos los problemas del arqueo se informan juntos, pegados a su campo.
                var errores = new Dictionary<string, string>();
                var tieneDiferencia = CajaConstants.HayDiferenciaPesos(diferencia);
                if (tieneDiferencia && string.IsNullOrWhiteSpace(model.JustificacionDiferencia))
                {
                    errores[nameof(CerrarCajaViewModel.JustificacionDiferencia)] = DiferenciaCajaSinJustificacionException.MensajePesos;
                }

                // Fase 4.8: arqueo de dólares billete, independiente del de pesos, bajo el mismo lock y la misma transacción.
                // L6: sin dólares esperados, contar dólares (> 0) es un sobrante: se arquea igual, con esperado 0 y justificación.
                var dolares = await Moneda.CajaDolaresCalculo.CalcularAsync(_context, model.AperturaCajaId);
                var arqueaDolares = dolares.TieneDolares || model.DolaresContados is > 0m;
                decimal? diferenciaDolares = null;
                if (arqueaDolares)
                {
                    if (model.DolaresContados is not { } contados || contados < 0m)
                    {
                        errores[nameof(CerrarCajaViewModel.DolaresContados)] =
                            $"La caja tuvo dólares billete (esperado US$ {dolares.Esperado:N2}): ingresá los dólares contados.";
                    }
                    else
                    {
                        diferenciaDolares = contados - dolares.Esperado;
                        if (CajaConstants.HayDiferenciaDolares(diferenciaDolares) && string.IsNullOrWhiteSpace(model.JustificacionDiferenciaDolares))
                        {
                            errores[nameof(CerrarCajaViewModel.JustificacionDiferenciaDolares)] =
                                $"{(diferenciaDolares.Value < 0 ? "Faltan" : "Sobran")} US$ {Math.Abs(diferenciaDolares.Value):N2} en los dólares: justificá la diferencia para cerrar la caja.";
                        }
                    }
                }

                if (errores.Count > 0)
                {
                    throw new DiferenciaCajaSinJustificacionException(errores);
                }

                var tieneDiferenciaDolares = CajaConstants.HayDiferenciaDolares(diferenciaDolares);

                var cierre = new CierreCaja
                {
                    AperturaCajaId = model.AperturaCajaId,
                    FechaCierre = DateTime.UtcNow,
                    MontoInicialSistema = apertura.MontoInicial,
                    TotalIngresosSistema = ingresos,
                    TotalEgresosSistema = egresos,
                    MontoEsperadoSistema = montoEsperado,
                    EfectivoContado = model.EfectivoContado,
                    ChequesContados = model.ChequesContados,
                    ValesContados = model.ValesContados,
                    MontoTotalReal = montoReal,
                    Diferencia = diferencia,
                    TieneDiferencia = tieneDiferencia,
                    // D-CAJA-7: el mismo criterio en las dos monedas (sin espacios sobrantes y solo si hay diferencia).
                    JustificacionDiferencia = tieneDiferencia ? model.JustificacionDiferencia?.Trim() : null,
                    UsuarioCierre = usuario,
                    ObservacionesCierre = model.ObservacionesCierre,
                    DetalleArqueo = model.DetalleArqueo,
                    ArqueoDolaresInicial = arqueaDolares ? dolares.Inicial : null,
                    ArqueoDolaresIngresos = arqueaDolares ? dolares.Ingresos : null,
                    ArqueoDolaresEgresos = arqueaDolares ? dolares.Egresos : null,
                    ArqueoDolaresEsperado = arqueaDolares ? dolares.Esperado : null,
                    ArqueoDolaresContado = arqueaDolares ? model.DolaresContados : null,
                    ArqueoDolaresDiferencia = diferenciaDolares,
                    ArqueoDolaresJustificacion = tieneDiferenciaDolares ? model.JustificacionDiferenciaDolares?.Trim() : null,
                    CreatedAt = DateTime.UtcNow
                };

                _context.CierresCaja.Add(cierre);

                // SEG-BAJA: el evento se confirma en la misma transacción/SaveChanges que el cierre. Sin PII ni importes
                // de clientes: solo caja, usuario y resultado del arqueo.
                _auditoria?.AgregarEvento("Caja", "CerrarCaja", $"AperturaCaja:{model.AperturaCajaId}",
                    $"Caja={apertura.Caja.Codigo}; Esperado={montoEsperado:0.00}; Real={montoReal:0.00}; Diferencia={diferencia:0.00}; Usuario={usuario}"
                    + (arqueaDolares ? $"; EsperadoUsd={dolares.Esperado:0.00}; ContadoUsd={model.DolaresContados:0.00}; DiferenciaUsd={diferenciaDolares:0.00}" : "")
                    + $"; Justificada={(tieneDiferencia ? "si" : "no aplica")}"
                    + (arqueaDolares ? $"; JustificadaUsd={(tieneDiferenciaDolares ? "si" : "no aplica")}" : ""));

                // Marcar apertura como cerrada
                apertura.Cerrada = true;
                apertura.UpdatedAt = DateTime.UtcNow;

                // Actualizar estado de la caja
                apertura.Caja.Estado = EstadoCaja.Cerrada;
                apertura.Caja.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                if (transaccion != null)
                {
                    await transaccion.CommitAsync();
                }

                _logger.LogInformation(
                    "Caja {Codigo} cerrada por {Usuario}. Diferencia: ${Diferencia:N2}. Diferencia en dólares: {DiferenciaUsd}",
                    apertura.Caja.Codigo, usuario, diferencia, diferenciaDolares is { } du ? $"US$ {du:N2}" : "sin arqueo");

                // Crear notificaciones según resultado
                await CrearNotificacionesCierreAsync(cierre, apertura.Caja);

                return cierre;
            }
            catch (DiferenciaCajaSinJustificacionException ex)
            {
                _logger.LogWarning(
                    "Cierre de caja {AperturaCajaId} rechazado: {Mensaje}",
                    model.AperturaCajaId, ex.Message);
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cerrar caja");
                throw;
            }
        }

        public async Task<CierreCaja?> ObtenerCierrePorIdAsync(int id)
        {
            try
            {
                return await _context.CierresCaja
                    .AsNoTracking()
                    .Include(c => c.AperturaCaja)
                        .ThenInclude(a => a.Caja)
                    .Include(c => c.AperturaCaja)
                        .ThenInclude(a => a.Movimientos)
                    .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener cierre {Id}", id);
                throw;
            }
        }

        public async Task<Dictionary<int, DateTime>> ObtenerUltimosCierresPorCajaAsync(
            IReadOnlyCollection<int>? cajaIds = null)
        {
            try
            {
                var query = _context.CierresCaja
                    .AsNoTracking()
                    .Where(c => !c.IsDeleted && !c.AperturaCaja.IsDeleted);

                if (cajaIds != null)
                {
                    var ids = cajaIds.ToList();
                    query = query.Where(c => ids.Contains(c.AperturaCaja.CajaId));
                }

                return await query
                    .GroupBy(c => c.AperturaCaja.CajaId)
                    .Select(g => new { CajaId = g.Key, UltimoCierre = g.Max(c => c.FechaCierre) })
                    .ToDictionaryAsync(x => x.CajaId, x => x.UltimoCierre);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener últimos cierres por caja");
                throw;
            }
        }

        public async Task<List<CierreCaja>> ObtenerHistorialCierresAsync(
            int? cajaId = null,
            DateTime? fechaDesde = null,
            DateTime? fechaHasta = null)
        {
            try
            {
                var query = _context.CierresCaja
                    .AsNoTracking()
                    .Include(c => c.AperturaCaja)
                        .ThenInclude(a => a.Caja)
                    .Where(c => !c.IsDeleted);

                if (cajaId.HasValue)
                {
                    query = query.Where(c => c.AperturaCaja.CajaId == cajaId.Value);
                }

                if (fechaDesde.HasValue)
                {
                    query = query.Where(c => c.FechaCierre >= fechaDesde.Value);
                }

                if (fechaHasta.HasValue)
                {
                    var fechaHastaFin = fechaHasta.Value.Date.AddDays(1).AddSeconds(-1);
                    query = query.Where(c => c.FechaCierre <= fechaHastaFin);
                }

                return await query
                    .OrderByDescending(c => c.FechaCierre)
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener historial de cierres");
                throw;
            }
        }

        #endregion

        #region Reportes y Estadísticas

public async Task<DetallesAperturaViewModel> ObtenerDetallesAperturaAsync(int aperturaId)
{
    try
    {
        var apertura = await ObtenerAperturaPorIdAsync(aperturaId);
        if (apertura == null)
        {
            throw new InvalidOperationException("Apertura no encontrada");
        }

        var movimientos = await ObtenerMovimientosDeAperturaAsync(aperturaId);

        var ventasDelTurno = await _context.Ventas
            .AsNoTracking()
            .Include(v => v.Cliente)
            .Include(v => v.DatosTarjeta)
            .Include(v => v.Envio)
            .Include(v => v.Detalles)
                .ThenInclude(d => d.Producto)
            .Where(v => v.AperturaCajaId == aperturaId && !v.IsDeleted)
            .OrderByDescending(v => v.FechaVenta)
            .ToListAsync();

        var ventasEfectivas = ventasDelTurno
            .Where(v =>
                v.Estado == EstadoVenta.Confirmada ||
                v.Estado == EstadoVenta.Facturada ||
                v.Estado == EstadoVenta.Entregada)
            .ToList();

        var (totalIngresos, totalEgresos) = CalcularTotalesMovimientos(movimientos);
        var (totalIngresosFisicos, totalEgresosFisicos) = CalcularTotalesMovimientosFisicos(movimientos);
        var totalIngresosDigitales = totalIngresos - totalIngresosFisicos;
        var totalEgresosDigitales = totalEgresos - totalEgresosFisicos;
        var saldoActual = apertura.MontoInicial + totalIngresos - totalEgresos;
        var cajaFisicaEsperada = apertura.MontoInicial + totalIngresosFisicos - totalEgresosFisicos;
        var saldoReal = await CalcularSaldoRealAsync(aperturaId);
        var acreditadosEnOtraCaja = await ObtenerOrigenesAcreditadosEnOtraCajaAsync(aperturaId, movimientos);
        var ingresosAcreditados = movimientos
            .Where(m => m.Tipo == TipoMovimientoCaja.Ingreso
                     && !acreditadosEnOtraCaja.Contains(m.Id)
                     && (m.EstadoAcreditacion == EstadoAcreditacionMovimientoCaja.Acreditado
                      || m.EstadoAcreditacion == null))
            .Sum(m => m.Monto);
        var ingresosPendientes = movimientos
            .Where(m => m.Tipo == TipoMovimientoCaja.Ingreso
                     && m.EstadoAcreditacion == EstadoAcreditacionMovimientoCaja.Pendiente)
            .Sum(m => m.Monto);
        var saldoPendienteAcreditacion = ingresosPendientes;

        var totalesPorTipoPago = ventasEfectivas
            .GroupBy(v => v.TipoPago)
            .Select(g => new TotalPorTipoPagoViewModel
            {
                TipoPago = g.Key switch
                {
                    TipoPago.Tarjeta or TipoPago.TarjetaDebito or TipoPago.TarjetaCredito => "Tarjeta",
                    TipoPago.MercadoPago => "Mercado Pago",
                    TipoPago.Efectivo => "Efectivo",
                    TipoPago.Transferencia => "Transferencia",
                    TipoPago.Cheque => "Cheque",
                    TipoPago.CreditoPersonal => "Crédito Personal",
                    TipoPago.CuentaCorriente => "Cuenta Corriente",
                    TipoPago.NotaCredito => "Nota de crédito",
                    _ => g.Key.ToString()
                },
                Total = g.Sum(v => v.Total),
                RecargoDebitoAplicado = g.Sum(ResolverRecargoDebitoAplicado),
                Cantidad = g.Count(),
                GeneraIngresoInmediato =
                    g.Key != TipoPago.CreditoPersonal &&
                    g.Key != TipoPago.CuentaCorriente
            })
            .GroupBy(x => x.TipoPago)
            .Select(g => new TotalPorTipoPagoViewModel
            {
                TipoPago = g.Key,
                Total = g.Sum(x => x.Total),
                RecargoDebitoAplicado = g.Sum(x => x.RecargoDebitoAplicado),
                Cantidad = g.Sum(x => x.Cantidad),
                GeneraIngresoInmediato = g.All(x => x.GeneraIngresoInmediato)
            })
            .OrderByDescending(x => x.Total)
            .ToList();

        var resumenRealPorMedioPago = movimientos
            .GroupBy(m => ResolverMedioPagoMovimiento(m))
            .Select(g => new ResumenMedioPagoCajaViewModel
            {
                MedioPago = g.Key,
                TotalIngresos = g.Where(m => m.Tipo == TipoMovimientoCaja.Ingreso).Sum(m => m.Monto),
                TotalEgresos  = g.Where(m => m.Tipo == TipoMovimientoCaja.Egreso).Sum(m => m.Monto),
                CantidadMovimientos = g.Count()
            })
            .OrderByDescending(x => x.TotalIngresos)
            .ToList();

        return new DetallesAperturaViewModel
        {
            Apertura = apertura,
            Movimientos = movimientos,
            VentasDelTurno = ventasDelTurno,
            SaldoActual = saldoActual,
            SaldoReal = saldoReal,
            SaldoPendienteAcreditacion = saldoPendienteAcreditacion,
            TotalIngresos = totalIngresos,
            TotalEgresos = totalEgresos,
            TotalIngresosFisicos = totalIngresosFisicos,
            TotalEgresosFisicos = totalEgresosFisicos,
            TotalIngresosDigitales = totalIngresosDigitales,
            TotalEgresosDigitales = totalEgresosDigitales,
            CajaFisicaEsperada = cajaFisicaEsperada,
            TotalRecargoDebito = ventasEfectivas.Sum(ResolverRecargoDebitoAplicado),
            CantidadMovimientos = movimientos.Count,
            TotalesPorTipoPago = totalesPorTipoPago,
            ResumenRealPorMedioPago = resumenRealPorMedioPago,
            MercaderiaMovida = CalcularMercaderiaMovida(ventasEfectivas)
        };
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Error al obtener detalles de apertura {AperturaId}", aperturaId);
        throw;
    }
}

/// <summary>
/// Agrega la mercadería (productos) efectivamente movida en el turno a partir de los
/// detalles de las ventas efectivas. Cálculo puro y testeable: agrupa por producto,
/// suma unidades e importe final y cuenta ventas distintas.
/// </summary>
public static List<MercaderiaMovidaViewModel> CalcularMercaderiaMovida(IEnumerable<Venta> ventasEfectivas)
{
    return ventasEfectivas
        .SelectMany(v => (v.Detalles ?? new List<VentaDetalle>())
            .Where(d => !d.IsDeleted)
            .Select(d => new { Venta = v, Detalle = d }))
        .GroupBy(x => x.Detalle.ProductoId)
        .Select(g => new MercaderiaMovidaViewModel
        {
            ProductoId = g.Key,
            ProductoNombre = g.Select(x => x.Detalle.Producto?.Nombre).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))
                             ?? $"Producto #{g.Key}",
            ProductoCodigo = g.Select(x => x.Detalle.Producto?.Codigo).FirstOrDefault(c => !string.IsNullOrWhiteSpace(c)),
            CantidadTotal = g.Sum(x => x.Detalle.Cantidad),
            ImporteTotal = g.Sum(x => x.Detalle.SubtotalFinal),
            CantidadVentas = g.Select(x => x.Venta.Id).Distinct().Count()
        })
        .OrderByDescending(m => m.ImporteTotal)
        .ToList();
}
        public async Task<ReporteCajaViewModel> GenerarReporteCajaAsync(
            DateTime fechaDesde,
            DateTime fechaHasta,
            int? cajaId = null)
        {
            try
            {
                var query = _context.AperturasCaja
                    .AsNoTracking()
                    .Include(a => a.Caja)
                    .Include(a => a.Movimientos)
                    .Include(a => a.Cierre)
                    .Where(a => !a.IsDeleted &&
                               a.FechaApertura >= fechaDesde &&
                               a.FechaApertura <= fechaHasta);

                if (cajaId.HasValue)
                {
                    query = query.Where(a => a.CajaId == cajaId.Value);
                }

                var aperturas = await query.ToListAsync();

                var totalIngresos = aperturas
                    .SelectMany(a => a.Movimientos)
                    .Where(m => m.Tipo == TipoMovimientoCaja.Ingreso && !m.IsDeleted)
                    .Sum(m => m.Monto);

                var totalEgresos = aperturas
                    .SelectMany(a => a.Movimientos)
                    .Where(m => m.Tipo == TipoMovimientoCaja.Egreso && !m.IsDeleted)
                    .Sum(m => m.Monto);

                var totalDiferencias = aperturas
                    .Where(a => a.Cierre != null)
                    .Sum(a => a.Cierre!.Diferencia);

                return new ReporteCajaViewModel
                {
                    FechaDesde = fechaDesde,
                    FechaHasta = fechaHasta,
                    CajaId = cajaId,
                    Aperturas = aperturas,
                    TotalIngresos = totalIngresos,
                    TotalEgresos = totalEgresos,
                    TotalDiferencias = totalDiferencias,
                    TotalAperturas = aperturas.Count
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar reporte de caja");
                throw;
            }
        }

        public async Task<HistorialCierresViewModel> ObtenerEstadisticasCierresAsync(
            int? cajaId = null,
            DateTime? fechaDesde = null,
            DateTime? fechaHasta = null)
        {
            try
            {
                var cierres = await ObtenerHistorialCierresAsync(cajaId, fechaDesde, fechaHasta);

                var totalCierres = cierres.Count;
                var cierresConDiferencia = cierres.Count(c => c.TieneDiferencia);
                var porcentajeCierresExactos = totalCierres > 0
                    ? ((totalCierres - cierresConDiferencia) / (decimal)totalCierres) * 100
                    : 0;

                var totalDiferenciasPositivas = cierres
                    .Where(c => c.Diferencia > 0)
                    .Sum(c => c.Diferencia);

                var totalDiferenciasNegativas = cierres
                    .Where(c => c.Diferencia < 0)
                    .Sum(c => c.Diferencia);

                return new HistorialCierresViewModel
                {
                    Cierres = cierres,
                    TotalDiferenciasPositivas = totalDiferenciasPositivas,
                    TotalDiferenciasNegativas = totalDiferenciasNegativas,
                    CierresConDiferencia = cierresConDiferencia,
                    TotalCierres = totalCierres,
                    PorcentajeCierresExactos = porcentajeCierresExactos
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener estadísticas de cierres");
                throw;
            }
        }

        #endregion

        #region Métodos Privados Helpers

        private async Task<(decimal Ingresos, decimal Egresos)> ObtenerTotalesMovimientosAsync(int aperturaId)
        {
            var movimientos = await ObtenerMovimientosDeAperturaAsync(aperturaId);
            return CalcularTotalesMovimientos(movimientos);
        }

        private static (decimal Ingresos, decimal Egresos) CalcularTotalesMovimientos(IEnumerable<MovimientoCaja> movimientos)
        {
            // Un ingreso Rechazado (cheque rebotado antes de acreditarse) nunca fue dinero: no suma al saldo total.
            var ingresos = movimientos
                .Where(m => m.Tipo == TipoMovimientoCaja.Ingreso
                         && m.EstadoAcreditacion != EstadoAcreditacionMovimientoCaja.Rechazado)
                .Sum(m => m.Monto);

            var egresos = movimientos
                .Where(m => m.Tipo == TipoMovimientoCaja.Egreso)
                .Sum(m => m.Monto);

            return (ingresos, egresos);
        }

        private static (decimal Ingresos, decimal Egresos) CalcularTotalesMovimientosFisicos(IEnumerable<MovimientoCaja> movimientos)
        {
            var movimientosFisicos = movimientos.Where(EsMovimientoFisico);
            var ingresos = movimientosFisicos
                .Where(m => m.Tipo == TipoMovimientoCaja.Ingreso)
                .Sum(m => m.Monto);

            var egresos = movimientosFisicos
                .Where(m => m.Tipo == TipoMovimientoCaja.Egreso)
                .Sum(m => m.Monto);

            return (ingresos, egresos);
        }

        private static bool EsMovimientoFisico(MovimientoCaja mov)
        {
            if (mov.TipoPago.HasValue)
                return mov.TipoPago.Value == TipoPago.Efectivo;

            if (ResolverMedioPagoMovimiento(mov).Equals("Efectivo", StringComparison.OrdinalIgnoreCase))
                return true;

            return mov.Concepto is ConceptoMovimientoCaja.GastoOperativo
                or ConceptoMovimientoCaja.ExtraccionEfectivo
                or ConceptoMovimientoCaja.DepositoEfectivo
                or ConceptoMovimientoCaja.DevolucionCliente
                or ConceptoMovimientoCaja.AjusteCaja;
        }

        private static decimal ResolverRecargoDebitoAplicado(Venta venta)
        {
            if (venta.DatosTarjeta?.TipoTarjeta != TipoTarjeta.Debito)
                return 0m;

            var recargo = venta.DatosTarjeta.RecargoAplicado.GetValueOrDefault();
            return recargo > 0m ? recargo : 0m;
        }

        private static string ResolverMedioPagoDetalle(TipoPago tipoPago)
        {
            return tipoPago switch
            {
                TipoPago.Efectivo => "Efectivo",
                TipoPago.TarjetaDebito => "Tarjeta débito",
                TipoPago.TarjetaCredito or TipoPago.Tarjeta => "Tarjeta crédito",
                TipoPago.Cheque => "Cheque",
                TipoPago.Transferencia => "Transferencia",
                TipoPago.MercadoPago => "MercadoPago",
                TipoPago.CreditoPersonal => "Crédito Personal",
                TipoPago.CuentaCorriente => "Cuenta Corriente",
                TipoPago.NotaCredito => "Nota de crédito",
                _ => tipoPago.ToString()
            };
        }

        private static string ResolverMedioPagoDesdeTipoPago(TipoPago tipoPago)
        {
            return tipoPago switch
            {
                TipoPago.Efectivo => "Efectivo",
                TipoPago.TarjetaDebito => "Tarjeta Débito",
                TipoPago.TarjetaCredito or TipoPago.Tarjeta => "Tarjeta",
                TipoPago.Cheque => "Cheque",
                TipoPago.Transferencia => "Transferencia",
                TipoPago.MercadoPago => "Mercado Pago",
                TipoPago.CreditoPersonal => "Crédito Personal",
                TipoPago.CuentaCorriente => "Cuenta Corriente",
                TipoPago.NotaCredito => "Nota de crédito",
                _ => tipoPago.ToString()
            };
        }

        // Para movimientos nuevos se usa TipoPago estructurado. Los movimientos previos
        // conservan el fallback por Concepto/Observaciones.
        private static string ResolverMedioPagoMovimiento(MovimientoCaja mov)
        {
            if (mov.TipoPago.HasValue)
                return ResolverMedioPagoDesdeTipoPago(mov.TipoPago.Value);

            return mov.Concepto switch
            {
                ConceptoMovimientoCaja.VentaEfectivo      => "Efectivo",
                ConceptoMovimientoCaja.VentaTarjeta       => "Tarjeta",
                ConceptoMovimientoCaja.VentaCheque        => "Cheque",
                ConceptoMovimientoCaja.DepositoEfectivo   => "Efectivo",
                ConceptoMovimientoCaja.ExtraccionEfectivo => "Efectivo",
                ConceptoMovimientoCaja.GastoOperativo     => "Efectivo",
                ConceptoMovimientoCaja.AjusteCaja         => "Ajuste",
                _                                         => InferirMedioPorObservaciones(mov.Observaciones)
            };
        }

        private static string InferirMedioPorObservaciones(string? observaciones)
        {
            if (string.IsNullOrWhiteSpace(observaciones)) return "Efectivo";
            var obs = observaciones.ToLowerInvariant();
            if (obs.Contains("transferencia"))                            return "Transferencia";
            if (obs.Contains("mercadopago") || obs.Contains("mercado pago")) return "Mercado Pago";
            if (obs.Contains("débito") || obs.Contains("debito"))         return "Tarjeta Débito";
            if (obs.Contains("crédito") || obs.Contains("credito") || obs.Contains("tarjeta")) return "Tarjeta";
            if (obs.Contains("cheque"))                                   return "Cheque";
            return "Efectivo";
        }

        // Validación de negocio (las validaciones de formato están en el ViewModel con DataAnnotations)
        private static void ValidarCaja(CajaViewModel model)
        {
            // Las validaciones [Required] y [StringLength] ya se hacen en el controller via ModelState
            // Aquí solo agregamos validaciones de negocio adicionales si fueran necesarias
            if (string.IsNullOrWhiteSpace(model.Codigo) || string.IsNullOrWhiteSpace(model.Nombre))
            {
                throw new InvalidOperationException("El código y nombre de caja son obligatorios");
            }
        }

        // Roles con permiso de autorización (Roles.CanAuthorize) — reemplaza el literal "Supervisor",
        // un rol que nunca existió en el seeder (RolesPermisosSeeder / Models.Constants.Roles), por lo
        // que las notificaciones de caja (apertura, cierre con/sin diferencia) nunca llegaban a nadie.
        private static readonly string[] RolesAutorizantes = { Roles.SuperAdmin, Roles.Administrador, Roles.Gerente };

        private async Task NotificarRolesAutorizantesAsync(
            TipoNotificacion tipo, string titulo, string mensaje, string url, PrioridadNotificacion prioridad)
        {
            foreach (var rol in RolesAutorizantes)
            {
                await _notificacionService.CrearNotificacionParaRolAsync(rol, tipo, titulo, mensaje, url, prioridad);
            }
        }

        private async Task CrearNotificacionesCierreAsync(CierreCaja cierre, Caja caja)
        {
            try
            {
                // L6: una diferencia en dólares también es una diferencia (antes se notificaba «sin diferencias»).
                var conDiferenciaUsd = CajaConstants.HayDiferenciaDolares(cierre.ArqueoDolaresDiferencia);
                if (cierre.TieneDiferencia || conDiferenciaUsd)
                {
                    var partes = new List<string>();
                    if (cierre.TieneDiferencia)
                        partes.Add($"${Math.Abs(cierre.Diferencia):N2} {(cierre.Diferencia > 0 ? "sobrante" : "faltante")}");
                    if (conDiferenciaUsd)
                        partes.Add($"US$ {Math.Abs(cierre.ArqueoDolaresDiferencia!.Value):N2} {(cierre.ArqueoDolaresDiferencia > 0 ? "sobrante" : "faltante")} en dólares");
                    await NotificarRolesAutorizantesAsync(
                        TipoNotificacion.CierreConDiferencia,
                        "Cierre de Caja con Diferencia",
                        $"Caja {caja.Codigo} cerrada con {string.Join(" y ", partes)}. Usuario: {cierre.UsuarioCierre}",
                        $"/Caja/DetallesCierre/{cierre.Id}",
                        PrioridadNotificacion.Alta
                    );
                }
                else
                {
                    await NotificarRolesAutorizantesAsync(
                        TipoNotificacion.CajaCerrada,
                        "Caja Cerrada",
                        $"Caja {caja.Codigo} cerrada sin diferencias por {cierre.UsuarioCierre}",
                        $"/Caja/DetallesCierre/{cierre.Id}",
                        PrioridadNotificacion.Baja
                    );
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error al crear notificaciones de cierre de caja");
                // No re-lanzar: las notificaciones no deben bloquear el cierre
            }
        }

        #endregion
    }
}
