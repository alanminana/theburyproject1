using AutoMapper;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Validators;
using TheBuryProject.ViewModels;
using TheBuryProject.ViewModels.Requests;
using TheBuryProject.ViewModels.Responses;

namespace TheBuryProject.Services
{
    public class VentaService : IVentaService
    {
        /// <summary>Longitud máxima del campo MotivoAutorizacion en la entidad Venta.</summary>
        private const int MaxLongitudMotivoAutorizacion = 1000;

        // VALID-L1: tope de los motivos que escribe el usuario, alineado con las columnas (Venta.MotivoCancelacion y
        // Factura.MotivoAnulacion = 500; Venta.MotivoRechazo = 1000).
        private const int MaxLongitudMotivoCancelacion = 500;
        private const int MaxLongitudMotivoAnulacionFactura = 500;
        private const int MaxLongitudMotivoRechazo = 1000;

        private static void ValidarLongitudMotivo(string? motivo, int maximo)
        {
            if (motivo != null && motivo.Trim().Length > maximo)
            {
                throw new InvalidOperationException($"El motivo no puede superar los {maximo} caracteres.");
            }
        }

        private readonly AppDbContext _context;
        private readonly IMapper _mapper;
        private readonly ILogger<VentaService> _logger;
        private readonly IPrecioVigenteResolver _precioVigenteResolver;
        private readonly IAlertaStockService _alertaStockService;
        private readonly IMovimientoStockService _movimientoStockService;
        private readonly IFinancialCalculationService _financialService;
        private readonly IVentaValidator _validator;
        private readonly VentaNumberGenerator _numberGenerator;
        private readonly ICurrentUserService _currentUserService;
        private readonly IValidacionVentaService _validacionVentaService;
        private readonly ICajaService _cajaService;
        private readonly ICreditoDisponibleService _creditoDisponibleService;
        private readonly IContratoVentaCreditoService _contratoVentaCreditoService;
        private readonly IConfiguracionPagoService _configuracionPagoService;
        private readonly IProductoCreditoRestriccionService _productoCreditoRestriccionService;
        private readonly IProductoUnidadService? _productoUnidadService;
        private readonly IRelojComercial _reloj;
        private readonly IDocumentoService? _documentoService;
        private readonly ISeguridadAuditoriaService? _auditoria;
        private readonly ICompuertaCreditosDolarizados? _compuertaDolares;
        private readonly ICotizacionDeudaProvider? _cotizacionesDolares;
        private readonly ICriteriosDolares? _criteriosDolares;

        public VentaService(
            AppDbContext context,
            IMapper mapper,
            ILogger<VentaService> logger,
            IAlertaStockService alertaStockService,
            IMovimientoStockService movimientoStockService,
            IFinancialCalculationService financialService,
            IVentaValidator validator,
            VentaNumberGenerator numberGenerator,
            IPrecioVigenteResolver precioVigenteResolver,
            ICurrentUserService currentUserService,
            IValidacionVentaService validacionVentaService,
            ICajaService cajaService,
            ICreditoDisponibleService creditoDisponibleService,
            IContratoVentaCreditoService contratoVentaCreditoService,
            IConfiguracionPagoService configuracionPagoService,
            IProductoCreditoRestriccionService? productoCreditoRestriccionService = null,
            IProductoUnidadService? productoUnidadService = null,
            IRelojComercial? reloj = null,
            IDocumentoService? documentoService = null,
            ISeguridadAuditoriaService? auditoria = null,
            ICompuertaCreditosDolarizados? compuertaDolares = null,
            ICotizacionDeudaProvider? cotizacionesDolares = null,
            IHabilitacionCreditosDolares? habilitacionDolares = null,
            ICajaDolaresService? cajaDolares = null,
            ConfirmacionEsperada? confirmacionEsperada = null,
            ICriteriosDolares? criteriosDolares = null)
        {
            _criteriosDolares = criteriosDolares;
            _confirmacionEsperada = confirmacionEsperada;
            _cajaDolares = cajaDolares;
            _habilitacionDolares = habilitacionDolares;
            _auditoria = auditoria;
            _compuertaDolares = compuertaDolares;
            _cotizacionesDolares = cotizacionesDolares;
            _context = context;
            _mapper = mapper;
            _logger = logger;
            _alertaStockService = alertaStockService;
            _movimientoStockService = movimientoStockService;
            _financialService = financialService;
            _validator = validator;
            _numberGenerator = numberGenerator;
            _precioVigenteResolver = precioVigenteResolver;
            _currentUserService = currentUserService;
            _validacionVentaService = validacionVentaService;
            _cajaService = cajaService;
            _creditoDisponibleService = creditoDisponibleService;
            _contratoVentaCreditoService = contratoVentaCreditoService;
            _configuracionPagoService = configuracionPagoService;
            _productoCreditoRestriccionService =
                productoCreditoRestriccionService ?? new ProductoCreditoRestriccionService(context);
            _productoUnidadService = productoUnidadService;
            // PUN-ML7: fuente única de "hoy" para el vencimiento de la 1ª cuota cuando no hay
            // Credito.FechaPrimeraCuota configurada. La inyección obligatoria sería preferible, pero
            // ~18 archivos de test de VentaService (muy fuera del alcance de esta corrección)
            // construyen este servicio sin pasar reloj — el fallback es inerte en producción
            // (Program.cs registra IRelojComercial como Singleton; DI siempre lo resuelve) y solo se
            // alcanza ahí.
            _reloj = reloj ?? RelojComercial.Sistema;
            // Opcional por la misma razón que el reloj: los tests que construyen VentaService a mano no
            // lo pasan (sin motor documental no se emite ningún documento); en producción DI siempre lo resuelve.
            _documentoService = documentoService;
        }

        #region Consultas

        public async Task<List<VentaViewModel>> GetAllAsync(VentaFilterViewModel? filter = null)
        {
            var query = _context.Ventas
                .ConCreditosEnDolares()
                .AsNoTracking()
                .Include(v => v.Cliente)
                .Include(v => v.Credito)
                .Include(v => v.Detalles.Where(d => !d.IsDeleted && d.Producto != null && !d.Producto.IsDeleted)).ThenInclude(d => d.Producto)
                .Include(v => v.DatosTarjeta)
                .Include(v => v.DatosCheque)
                .Include(v => v.Envio)
                .Where(v =>
                    !v.IsDeleted &&
                    // H-24: las ventas de clientes dados de baja siguen visibles (histórico)
                    (v.Credito == null || (!v.Credito.IsDeleted && v.Credito.Cliente != null)))
                .AsQueryable();

            query = AplicarFiltros(query, filter);

            var ventas = await query
                .OrderByDescending(v => v.FechaVenta)
                .ThenByDescending(v => v.Id)
                .ToListAsync();

            return _mapper.Map<List<VentaViewModel>>(ventas);
        }

        public async Task<VentaViewModel?> GetByIdAsync(int id)
        {
            _logger.LogDebug("GetByIdAsync venta {Id} requested", id);
            var venta = await _context.Ventas
                .ConCreditosEnDolares()
                .AsNoTracking()
                .Include(v => v.Cliente)
                .Include(v => v.Credito)
                .Include(v => v.Detalles.Where(d => !d.IsDeleted)).ThenInclude(d => d.Producto)
                .Include(v => v.Facturas)
                .Include(v => v.DatosTarjeta).ThenInclude(dt => dt!.ConfiguracionTarjeta)
                .Include(v => v.DatosCheque)
                .Include(v => v.Envio)
                .FirstOrDefaultAsync(v =>
                    v.Id == id &&
                    !v.IsDeleted &&
                    // H-24: las ventas de clientes dados de baja siguen visibles (histórico)
                    (v.Credito == null || (!v.Credito.IsDeleted && v.Credito.Cliente != null)));

            if (venta == null)
            {
                _logger.LogWarning("GetByIdAsync venta {Id} not found or deleted", id);
                return null;
            }

            var viewModel = _mapper.Map<VentaViewModel>(venta);

            if (viewModel.Facturas.Any(f => !f.Anulada))
            {
                viewModel.ResumenAlicuotasFactura = FacturaAlicuotaResumenBuilder.Build(
                    viewModel.Detalles, viewModel.ImporteEnvioIncluido, CriterioDe(venta));
            }

            // Enriquecer código de unidad para detalles trazables (Fase 8.2.S)
            var unidadIds = viewModel.Detalles
                .Where(d => d.ProductoUnidadId.HasValue)
                .Select(d => d.ProductoUnidadId!.Value)
                .ToList();
            if (unidadIds.Any())
            {
                var unidades = await _context.ProductoUnidades
                    .Where(u => unidadIds.Contains(u.Id) && !u.IsDeleted)
                    .Select(u => new { u.Id, u.CodigoInternoUnidad, u.NumeroSerie })
                    .ToListAsync();
                foreach (var det in viewModel.Detalles.Where(d => d.ProductoUnidadId.HasValue))
                {
                    var u = unidades.FirstOrDefault(x => x.Id == det.ProductoUnidadId!.Value);
                    if (u != null)
                    {
                        det.ProductoUnidadCodigoInterno = u.CodigoInternoUnidad;
                        det.ProductoUnidadNumeroSerie = u.NumeroSerie;
                    }
                }
            }

            // Mapear estado del crédito para control de flujo en la vista
            if (venta.Credito != null)
            {
                viewModel.CreditoEstado = venta.Credito.Estado;
            }

            // VENTA-CREDITO-DATOS-HYDRATION: autoridad vigente es Credito (no
            // la tabla legacy VentaCreditoCuotas, ya eliminada — ver
            // VENTA-DETAILS-H2-AUDIT). El gate ya no exige cuotas generadas: un crédito
            // Configurado sin cuotas todavía tiene datos de plan válidos en Credito. Se
            // reutilizan CreditoConfigurado/CreditoGenerado (ya calculados arriba desde
            // CreditoEstado + FechaConfiguracionCredito) en vez de re-derivar el mismo
            // criterio acá: un crédito PendienteConfiguracion NO debe hidratar datos,
            // aunque Credito ya exista (MontoAprobado viene pre-cargado desde la venta
            // antes de configurarse — ver Credito.AnticipoPreseleccionado).
            if (viewModel.CreditoConfigurado || viewModel.CreditoGenerado)
            {
                viewModel.DatosCreditoPersonall = await ObtenerDatosCreditoVentaAsync(id);
            }

            _logger.LogDebug(
                "GetByIdAsync venta {Id} loaded. Detalles:{Detalles} Facturas:{Facturas} TipoPago:{TipoPago}",
                id,
                venta.Detalles.Count(d => !d.IsDeleted),
                venta.Facturas.Count(f => !f.IsDeleted),
                venta.TipoPago);

            return viewModel;
        }

        #endregion

        #region Crear y Actualizar

        public async Task<VentaViewModel> CreateAsync(VentaViewModel viewModel)
        {
            await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_context);

            ValidarTipoPagoTarjetaNoPermitidoEnVentaNueva(viewModel.TipoPago);

            if (!PuedeAplicarDescuentos())
            {
                ExigirSinDescuentosSinPermiso(viewModel);
            }

            var currentUserName = _currentUserService.GetUsername();
            var currentUserId = await ObtenerUserIdActualAsync();

            // FIN-S-018: una clave Guid.Empty colisionaria entre operaciones no relacionadas; se rechaza siempre.
            if (viewModel.IdempotencyKey == Guid.Empty)
            {
                throw new InvalidOperationException("La clave de la operación no es válida. Recargue el formulario.");
            }

            // FIN-S-018: reintento o doble envio del mismo formulario => se devuelve la venta ya creada (aun con la caja
            // cerrada: no se escribe nada), sin crear otra ni consumir otro numero.
            if (viewModel.IdempotencyKey.HasValue)
            {
                var previa = await BuscarVentaIdempotenteAsync(viewModel, currentUserId);
                if (previa != null)
                {
                    return previa;
                }
            }

            // Fase 4.9 (circuito vendedor / cajero): el vendedor sin turno propio prepara la venta en la caja de su padrón que abrió el cajero.
            // Confirmar y cobrar siguen exigiendo el turno propio de quien lo hace.
            var aperturaActiva = (_currentUserService.IsAuthenticated()
                    ? await AperturaParaPrepararVenta.ResolverAsync(_context, _cajaService, _reloj, currentUserName, currentUserId)
                    : null)
                ?? throw new InvalidOperationException(
                    "No se puede registrar la venta: no hay una caja abierta para el usuario actual ni una caja de su padrón abierta hoy. " +
                    "Abra una caja (o pida al cajero que abra la suya) antes de realizar ventas.");

            IDbContextTransaction? transaction = null;

            try
            {
                var venta = _mapper.Map<Venta>(viewModel);
                // Quién fijó las condiciones de la venta (independiente de quién la autoriza después).
                venta.UsuarioSolicita = currentUserName;
                VentaContactoLibre.ValidarVenta(venta);

                // FIN-S-002: el estado inicial siempre lo fija el servidor; el cliente no puede
                // saltar el flujo Confirmar/Facturar enviando un Estado distinto en el POST.
                venta.Estado = EstadoVenta.Cotizacion;

                // FIN-S-002: FechaVenta no puede ser retroactiva más de 1 día ni futura.
                venta.FechaVenta = ResolverFechaVenta(viewModel.FechaVenta, DateTime.UtcNow, null);

                // FIN-S-002 (A1): el CreditoId del POST no se asocia a la venta, pero sí se usa para
                // evaluar cupos; debe ser un crédito vigente del mismo cliente.
                if (viewModel.TipoPago == TipoPago.CreditoPersonal)
                {
                    await ValidarCreditoReferenciadoPerteneceAlClienteAsync(viewModel.ClienteId, viewModel.CreditoId);
                }

                venta.IdempotencyKey = viewModel.IdempotencyKey;
                // P-02 / P5: la operación nace con el criterio fiscal vigente y lo conserva (los reportes la releen con esa versión).
                CriterioFiscalRegistry.Estampar(venta);
                venta.IdempotencyHuella = viewModel.IdempotencyKey.HasValue ? HuellaEfectiva(viewModel) : null;
                venta.AperturaCajaId = aperturaActiva.Id;

                var vendedorResuelto = await ResolverVendedorAsync(currentUserId, currentUserName);
                venta.VendedorUserId = vendedorResuelto.UserId;
                venta.VendedorNombre = vendedorResuelto.Nombre;

                // Enforcement "vendedor vende en su caja": el vendedor debe pertenecer al padrón
                // de la caja de la apertura activa (bypass admin; estricto: sin padrón ⇒ solo admin).
                await ValidarVendedorHabilitadoEnCajaAsync(venta.VendedorUserId, aperturaActiva.CajaId);

                // DEC-13 y DEC-04: un cliente o producto inactivo no inicia una venta nueva.
                await CalidadDatos.RestriccionesOperativas.ExigirClienteActivoAsync(_context, venta.ClienteId, "registrar una venta nueva");
                await CalidadDatos.RestriccionesOperativas.ExigirProductosActivosAsync(
                    _context, viewModel.Detalles.Select(d => d.ProductoId), "registrar una venta nueva");

                AgregarDetalles(venta, viewModel.Detalles);

                await AplicarPrecioVigenteADetallesAsync(venta);

                var envioServicio = await AplicarServiciosAsync(venta, viewModel);
                CalcularTotales(venta, envioServicio);
                // H10 (D4): Efectivo/Transferencia cobran el plan de 1 pago configurado, igual que la venta del cotizador.
                await AplicarAjusteMedioUnPagoAsync(venta, envioServicio);
                DiscriminarRecargoEnNetoEIva(venta, venta.Detalles, ServiciosExactos(venta, envioServicio));
                // En modo dolarizado, un cambio de cotización mientras se preparaba la venta se confirma antes de crearla.
                await ExigirConfirmacionDeImportesAsync(venta, viewModel, VentaImportesCatalogo.VentaNueva(), envioServicio);
                // Fase 4.9: venta en USD: la cotización con la que se calcularon los importes debe ser la que vio el vendedor.
                ExigirCotizacionPactoMostrada(venta, viewModel.CotizacionPactoMostradaId);
                PactoVentaUsd.CompletarTotal(venta);
                // El número se reserva recién acá: la reserva se confirma sola, así que pedir una confirmación de importes
                // antes no puede dejar un hueco en la numeración.
                // FIN-S-002: usar venta.Estado (fijado por el servidor arriba) para determinar
                // el prefijo del número; nunca viewModel.Estado que viene del cliente.
                venta.Numero = await _numberGenerator.GenerarNumeroAsync(venta.Estado);
                await ValidarChequeContraVentaAsync(venta, viewModel);
                await CalcularComisionesAsync(venta);
                await NormalizarYValidarNotaCreditoAsync(venta);

                if (venta.TipoPago == TipoPago.CreditoPersonal)
                {
                    await ValidarCondicionesPagoCarritoAsync(venta);
                }

                await CapturarSnapshotLimiteCreditoAsync(venta);

                // Validación unificada para crédito personal
                ValidacionVentaResult? validacion = null;
                if (viewModel.TipoPago == TipoPago.CreditoPersonal)
                {
                    validacion = await _validacionVentaService.ValidarVentaCreditoPersonalAsync(
                        viewModel.ClienteId, 
                        venta.Total, 
                        viewModel.CreditoId);

                    // E2: Si NoViable, rechazar guardado completamente (salvo excepción aplicable).
                    AplicarExcepcionDocumentalSiCorresponde(
                        validacion,
                        viewModel.AplicarExcepcionDocumental,
                        viewModel.MotivoExcepcionDocumentalCreate,
                        currentUserName);

                    await AplicarResultadoValidacionAsync(venta, validacion, currentUserName);
                }

                transaction = await _context.Database.BeginTransactionAsync();

                if (viewModel.TipoPago == TipoPago.Cheque && viewModel.DatosCheque != null)
                    await ValidarChequeDuplicadoBajoLockAsync(0, viewModel.DatosCheque);

                _context.Ventas.Add(venta);
                // FIN-S-002: usar venta.Estado (puede haber sido actualizado por
                // AplicarResultadoValidacionAsync) en lugar de viewModel.Estado.
                await GuardarVentaConReintentoNumeroAsync(venta, venta.Estado);

                // Para crédito personal, crear el crédito inmediatamente después de guardar la venta
                if (viewModel.TipoPago == TipoPago.CreditoPersonal && 
                    venta.Estado == EstadoVenta.PendienteFinanciacion &&
                    !venta.CreditoId.HasValue)
                {
                    await CrearCreditoPendienteParaVentaAsync(venta);
                }

                // Solo guardar datos adicionales de crédito si no hay requisitos pendientes
                if (venta.Estado != EstadoVenta.PendienteRequisitos && 
                    venta.Estado != EstadoVenta.PendienteFinanciacion)
                {
                    await GuardarDatosAdicionales(venta.Id, viewModel);
                }

                await transaction.CommitAsync();

                var resultado = _mapper.Map<VentaViewModel>(venta);
                resultado.CreditoId = venta.CreditoId; // Asegurar que el CreditoId se propague

                _logger.LogInformation("Venta {Numero} creada exitosamente. Estado: {Estado}", venta.Numero, venta.Estado);
                return resultado;
            }
            catch (DbUpdateException ex) when (viewModel.IdempotencyKey.HasValue && EsViolacionIndiceIdempotenciaVenta(ex))
            {
                // Dos envios simultaneos con la misma clave: el indice unico dejo pasar solo uno. Este se deshace y se
                // resuelve como reintento devolviendo la venta ganadora.
                if (transaction != null)
                {
                    await transaction.RollbackAsync();
                }

                foreach (var entrada in _context.ChangeTracker.Entries().Where(e => e.State == EntityState.Added).ToList())
                {
                    entrada.State = EntityState.Detached;
                }

                var ganadora = await BuscarVentaIdempotenteAsync(viewModel, currentUserId);
                if (ganadora == null)
                {
                    throw;
                }

                _logger.LogInformation("Venta duplicada por doble envio resuelta como reintento. Clave:{Clave}", viewModel.IdempotencyKey);
                return ganadora;
            }
            catch (Exception ex)
            {
                if (transaction != null)
                {
                    await transaction.RollbackAsync();
                }

                _logger.LogError(ex, "Error al crear venta");
                throw;
            }
            finally
            {
                if (transaction != null)
                {
                    await transaction.DisposeAsync();
                }
            }
        }

        // La del formulario completo (la fija el controlador) tiene prioridad; sin ella, la derivada del modelo.
        private static string Recortar(string? valor, int max) =>
            string.IsNullOrEmpty(valor) ? string.Empty : (valor.Length <= max ? valor : valor[..max]);

        private static string HuellaEfectiva(VentaViewModel vm) =>
            string.IsNullOrEmpty(vm.HuellaSolicitud) ? HuellaDeSolicitud(vm) : vm.HuellaSolicitud;

        /// <summary>
        /// FIN-S-018. Huella estable del contenido funcional de un alta (lo que el operador decide, no lo que calcula el
        /// servidor): cliente, medio de pago, descuento general, anticipo, envio y cada linea (producto, cantidad, precio,
        /// descuento, armado, unidad, entrega). El orden de las lineas no la altera.
        /// </summary>
        internal static string HuellaDeSolicitud(VentaViewModel vm)
        {
            static string N(decimal d) => d.ToString("0.####", CultureInfo.InvariantCulture);

            var lineas = vm.Detalles
                .Select(d => string.Join("|",
                    d.ProductoId, d.Cantidad, N(d.PrecioUnitario), N(d.Descuento), d.TipoArmado?.ToString() ?? "-",
                    d.EnviarADomicilio ? 1 : 0, d.ProductoUnidadId?.ToString(CultureInfo.InvariantCulture) ?? "-",
                    d.TipoPago?.ToString() ?? "-", d.ProductoCondicionPagoPlanId?.ToString(CultureInfo.InvariantCulture) ?? "-"))
                .OrderBy(l => l, StringComparer.Ordinal);

            var canonico = string.Join("\n", new[]
            {
                vm.ClienteId.ToString(CultureInfo.InvariantCulture), vm.TipoPago.ToString(), N(vm.Descuento),
                vm.TipoPago == TipoPago.NotaCredito ? vm.NotaCreditoId?.ToString(CultureInfo.InvariantCulture) ?? "-" : "-",
                vm.Anticipo.HasValue ? N(vm.Anticipo.Value) : "-", vm.TieneEnvio ? "1" : "0", vm.Observaciones ?? string.Empty
            }.Concat(lineas));

            return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(canonico)));
        }

        internal const string IndiceIdempotenciaVenta = "IX_Ventas_IdempotencyKey";

        /// <summary>
        /// FIN-S-018. True solo si la excepcion es la violacion del indice unico de la clave de idempotencia (SQL Server:
        /// nombre del indice en el mensaje; SQLite: columna Ventas.IdempotencyKey). Cualquier otra unicidad (p. ej. el numero
        /// de venta) NO lo es y sigue su propio camino.
        /// </summary>
        internal static bool EsViolacionIndiceIdempotenciaVenta(DbUpdateException ex)
        {
            for (Exception? actual = ex; actual != null; actual = actual.InnerException)
            {
                var mensaje = actual.Message;
                if (mensaje.Contains(IndiceIdempotenciaVenta, StringComparison.OrdinalIgnoreCase)
                    || mensaje.Contains("Ventas.IdempotencyKey", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// FIN-S-018. Resuelve un reintento: si ya existe una venta con la clave, la devuelve cuando la intencion coincide
        /// (mismo vendedor, cliente y tipo de pago) y rechaza si difiere o si esa venta fue dada de baja.
        /// </summary>
        private async Task<VentaViewModel?> BuscarVentaIdempotenteAsync(VentaViewModel viewModel, string? currentUserId)
        {
            var existente = await _context.Ventas
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Include(v => v.Detalles)
                .FirstOrDefaultAsync(v => v.IdempotencyKey == viewModel.IdempotencyKey);

            if (existente == null)
            {
                return null;
            }

            // La intencion es la misma solo si es el mismo vendedor Y el mismo contenido (cliente, medio de pago, carrito,
            // descuentos...). Con otro carrito no se responde exito con la venta anterior: se le pide al operador una operacion nueva.
            var mismaIntencion = !existente.IsDeleted
                && existente.VendedorUserId == currentUserId
                && string.Equals(existente.IdempotencyHuella, HuellaEfectiva(viewModel), StringComparison.Ordinal);

            if (!mismaIntencion)
            {
                throw new InvalidOperationException(
                    "La clave de la operación ya fue usada con un carrito o datos distintos. Recargue el formulario para registrar una venta nueva.");
            }

            var resultado = _mapper.Map<VentaViewModel>(existente);
            resultado.CreditoId = existente.CreditoId;
            return resultado;
        }

        private async Task GuardarVentaConReintentoNumeroAsync(Venta venta, EstadoVenta estado)
        {
            // Con altas simultáneas el número "máximo + 1" colisiona (el anterior todavía no está confirmado). El índice único
            // impide el duplicado; para que no se agoten los reintentos se escalona cada uno con una espera aleatoria creciente.
            const int maxIntentos = 10;

            for (var intento = 1; intento <= maxIntentos; intento++)
            {
                try
                {
                    await _context.SaveChangesAsync();
                    return;
                }
                catch (DbUpdateException ex) when (EsUnidadEnOtraVenta(ex))
                {
                    // No es un choque de número: con otro número volvería a fallar y cada intento gasta uno.
                    throw await RechazoUnidadEnOtraVentaAsync(venta, ex);
                }
                catch (DbUpdateException ex) when (!EsViolacionIndiceIdempotenciaVenta(ex) && EsErrorNumeroVentaDuplicado(ex) && intento < maxIntentos)
                {
                    var numeroAnterior = venta.Numero;
                    await Task.Delay(Random.Shared.Next(5, 25 * intento + 10));
                    venta.Numero = await _numberGenerator.GenerarNumeroAsync(estado);

                    _logger.LogWarning(
                        ex,
                        "Colisión de número de venta detectada. Reintentando con nuevo número. Intento:{Intento} NumeroAnterior:{NumeroAnterior} NumeroNuevo:{NumeroNuevo}",
                        intento,
                        numeroAnterior,
                        venta.Numero);
                }
            }

            throw new InvalidOperationException(
                "No se pudo generar un número de venta único tras varios reintentos. Intentá nuevamente.");
        }

        internal const string IndiceUnidadVendida = "UX_VentaDetalles_ProductoUnidadId";

        /// <summary>
        /// True solo si el índice único que impide la misma unidad física en dos ventas rechazó el guardado
        /// (SQL Server: nombre del índice; SQLite: columna VentaDetalles.ProductoUnidadId). También lo usa la conversión de cotizaciones.
        /// </summary>
        internal static bool EsUnidadEnOtraVenta(DbUpdateException ex)
        {
            var mensaje = ex.InnerException?.Message ?? ex.Message;
            return mensaje.Contains(IndiceUnidadVendida, StringComparison.OrdinalIgnoreCase)
                || mensaje.Contains("VentaDetalles.ProductoUnidadId", StringComparison.OrdinalIgnoreCase);
        }

        private async Task<InvalidOperationException> RechazoUnidadEnOtraVentaAsync(Venta venta, DbUpdateException ex)
        {
            _logger.LogWarning(ex, "Venta {VentaId}: una unidad física elegida ya está en otra venta", venta.Id);

            var unidadIds = venta.Detalles
                .Where(d => !d.IsDeleted && d.ProductoUnidadId.HasValue)
                .Select(d => d.ProductoUnidadId!.Value)
                .ToList();
            // SQL Server informa la clave repetida entre paréntesis. No se busca en VentaDetalles: la transacción que falló todavía retiene
            // la clave del índice, y esa lectura se interbloqueaba con quien estaba eliminando la venta que tenía la unidad.
            var repetidaId = unidadIds.Count == 1 ? unidadIds[0]
                : Regex.Match(ex.InnerException?.Message ?? ex.Message, @"\((\d+)\)") is { Success: true } clave
                    && int.TryParse(clave.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0;
            var codigo = unidadIds.Count(u => u == repetidaId) == 1
                ? await _context.ProductoUnidades.AsNoTracking().Where(u => u.Id == repetidaId).Select(u => u.CodigoInternoUnidad).FirstOrDefaultAsync()
                : null;

            return new InvalidOperationException(codigo != null
                ? $"La unidad '{codigo}' ya está en otra venta. Quitá la línea y elegí otra unidad."
                : "Una unidad elegida ya está en otra línea o en otra venta. Quitá la línea y elegí otra unidad.");
        }

        private async Task CapturarSnapshotLimiteCreditoAsync(Venta venta)
        {
            if (venta.TipoPago != TipoPago.CreditoPersonal)
            {
                return;
            }

            var cliente = await _context.Clientes
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == venta.ClienteId && !c.IsDeleted);

            if (cliente == null)
            {
                return;
            }

            var config = await _context.ClientesCreditoConfiguraciones
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.ClienteId == cliente.Id);

            // El límite aplicado sale SIEMPRE de la misma resolución que el cupo real
            // (CreditoDisponibleService.ResolverLimiteAsync): puntaje de comportamiento (0–5) con override
            // manual, preset del cliente, override absoluto, excepción vigente y monto máximo personalizado.
            // Si falta el preset configurado no se bloquea acá: el snapshot queda sin límite y la validación
            // unificada de crédito informa el problema al usuario.
            CreditoDisponibleService.LimiteResuelto resuelto;
            try
            {
                resuelto = await CreditoDisponibleService.ResolverLimiteAsync(_context, cliente, config, DateTime.UtcNow);
            }
            catch (CreditoDisponibleException ex)
            {
                _logger.LogWarning(ex, "No se pudo capturar el snapshot de límite de crédito para la venta del cliente {ClienteId}", cliente.Id);
                venta.PuntajeAlMomento = PuntajeCreditoEfectivo.Resolver(cliente.PuntajeCliente, config?.NivelCreditoManual);
                return;
            }

            venta.PuntajeAlMomento = resuelto.NivelFinal;
            venta.PresetIdAlMomento = resuelto.PresetId;
            venta.OverrideAlMomento = resuelto.Override;
            venta.ExcepcionAlMomento = resuelto.ExcepcionDelta > 0m ? resuelto.ExcepcionDelta : null;
            venta.LimiteAplicado = resuelto.Limite > 0m ? resuelto.Limite : null;
        }

        private static bool EsErrorNumeroVentaDuplicado(DbUpdateException ex)
        {
            var mensaje = ex.InnerException?.Message ?? ex.Message;
            if (string.IsNullOrWhiteSpace(mensaje))
            {
                return false;
            }

            var mensajeNormalizado = mensaje.ToLower(CultureInfo.InvariantCulture);
            return mensajeNormalizado.Contains("ix_ventas_numero")
                   || mensajeNormalizado.Contains("duplicate key")
                   || mensajeNormalizado.Contains("duplicado")
                   || mensajeNormalizado.Contains("2601")
                   || mensajeNormalizado.Contains("2627");
        }

        /// <summary>
        /// Aplica el resultado de la validación de crédito a la venta.
        /// NOTA: Si NoViable=true, esta función no debe ser llamada (se rechaza antes).
        /// Para crédito personal aprobable:
        /// - Crea el crédito en estado PendienteConfiguracion
        /// - Pone la venta en estado PendienteFinanciacion
        /// </summary>
        // VENTA-COTIZACION-REWORK-03: pública (antes privada) para que CotizacionConversionService
        // la reutilice vía IVentaService en vez de duplicar esta lógica — ver XML doc en
        // IVentaService.AplicarResultadoValidacionAsync.
        public async Task AplicarResultadoValidacionAsync(
            Venta venta,
            ValidacionVentaResult validacion,
            string usuarioActual)
        {
            // Seguridad: NoViable nunca debería llegar aquí, pero por si acaso
            if (validacion.NoViable)
            {
                throw new InvalidOperationException(
                    $"Error interno: Se intentó aplicar validación NoViable. {validacion.MensajeResumen}");
            }

            // D-02: si además faltan referencias verificadas, la excepción documental NO autoriza la venta por sí sola: la
            // venta queda pendiente de la autorización de un segundo usuario (RequiereAutorizacion sigue en true).
            if (validacion.ExcepcionDocumentalAutorizada && !validacion.RequiereAutorizacion)
            {
                // Un solo lugar para el invariante «Autorizada => ninguna razón vigente sin autorizar».
                if (validacion.RazonesAutorizacion.Any(r => !r.Autorizada))
                {
                    throw new InvalidOperationException("Error interno: la venta no puede quedar Autorizada con razones sin autorizar.");
                }

                var fechaAutorizacion = DateTime.UtcNow;
                venta.RequiereAutorizacion = true;
                venta.Estado = EstadoVenta.PendienteFinanciacion;
                venta.EstadoAutorizacion = EstadoAutorizacionVenta.Autorizada;
                venta.UsuarioAutoriza = usuarioActual;
                venta.FechaAutorizacion = fechaAutorizacion;
                venta.MotivoAutorizacion =
                    $"EXCEPCION_DOC|{fechaAutorizacion:O}|{usuarioActual}|{validacion.MotivoExcepcionDocumentalAutorizada}";
                SellarRazonesExceptuadasEnAlta(validacion, usuarioActual, fechaAutorizacion);
                venta.RazonesAutorizacionJson = SerializarRazonesAutorizacion(validacion);

                _logger.LogWarning(
                    "Venta autorizada al registrar excepción documental. Usuario:{Usuario} Razones:{Razones}",
                    usuarioActual,
                    validacion.MensajeResumen);
            }
            else if (validacion.RequiereAutorizacion)
            {
                // E2: Guardar venta en estado PendienteAutorizacion con razones persistidas
                venta.RequiereAutorizacion = true;
                venta.Estado = EstadoVenta.PendienteFinanciacion; // También PendienteFinanciacion
                venta.EstadoAutorizacion = EstadoAutorizacionVenta.PendienteAutorizacion;
                venta.FechaSolicitudAutorizacion = DateTime.UtcNow;
                SellarRazonesExceptuadasEnAlta(validacion, usuarioActual, DateTime.UtcNow);
                venta.RazonesAutorizacionJson = SerializarRazonesAutorizacion(validacion);

                _logger.LogInformation(
                    "Venta requiere autorización. Razones: {Razones}",
                    validacion.MensajeResumen);
            }
            else
            {
                // Aprobable - Crear crédito y poner venta en PendienteFinanciacion
                venta.RequiereAutorizacion = false;
                venta.EstadoAutorizacion = EstadoAutorizacionVenta.NoRequiere;
                venta.Estado = EstadoVenta.PendienteFinanciacion;
                
                _logger.LogInformation(
                    "Venta con crédito personal aprobable. Estado: {Estado}. Crédito será creado después de persistir.",
                    venta.Estado);
            }

            await Task.CompletedTask;
        }

        // VENTA-COTIZACION-EXCEPCION-01: desacoplada de VentaViewModel (antes recibía el
        // viewModel completo) para que CotizacionConversionService pueda invocar la MISMA
        // regla desde CotizacionConversionRequest sin depender del modelo de Venta ni
        // duplicar esta decisión — ver AplicarExcepcionDocumentalSiCorresponde más abajo.
        private bool PuedeAplicarExcepcionDocumental(
            bool aplicarExcepcionDocumental,
            string? motivoExcepcionDocumental,
            ValidacionVentaResult validacion)
        {
            if (!aplicarExcepcionDocumental)
            {
                _logger.LogWarning("Excepción documental: AplicarExcepcionDocumental={Valor}", aplicarExcepcionDocumental);
                return false;
            }

            if (string.IsNullOrWhiteSpace(motivoExcepcionDocumental))
            {
                _logger.LogWarning("Excepción documental: MotivoExcepcionDocumentalCreate vacío");
                return false;
            }

            // La excepción es una autorización definitiva, por lo que requiere el mismo
            // permiso que autorizar una venta. El permiso requestexception ya no alcanza.
            var tieneAutorizar = _currentUserService.HasPermission("ventas", "authorize");
            _logger.LogWarning(
                "Excepción documental: usuario={Usuario} ventas.authorize={Autorizar}",
                _currentUserService.GetUsername(), tieneAutorizar);

            if (!tieneAutorizar)
            {
                _logger.LogWarning("Excepción documental: usuario sin ventas.authorize");
                return false;
            }

            var tipos = validacion.RequisitosPendientes.Select(r => r.Tipo.ToString()).ToList();
            _logger.LogWarning("Excepción: RequisitosPendientes tipos=[{Tipos}]", string.Join(", ", tipos));

            // Tipos excepcionables: documentacion faltante y decisiones crediticias
            // autorizables (sin limite o exceso de cupo por puntaje).
            var todosPermitidos = validacion.RequisitosPendientes.Any()
                                  && validacion.RequisitosPendientes.All(EsRequisitoExcepcionableEnCreate);

            _logger.LogWarning("Excepción: TodosPermitidos={Resultado}", todosPermitidos);

            return todosPermitidos;
        }

        private static bool EsRequisitoExcepcionableEnCreate(RequisitoPendiente requisito)
        {
            return requisito.Tipo == TipoRequisitoPendiente.DocumentacionFaltante
                   || requisito.Tipo == TipoRequisitoPendiente.SinLimiteCredito
                   || EsClienteNoAptoPorCupoAutorizable(requisito);
        }

        private static bool EsClienteNoAptoPorCupoAutorizable(RequisitoPendiente requisito)
        {
            if (requisito.Tipo != TipoRequisitoPendiente.ClienteNoApto ||
                string.IsNullOrWhiteSpace(requisito.Descripcion))
            {
                return false;
            }

            var descripcion = requisito.Descripcion.ToLower(CultureInfo.InvariantCulture);
            var mencionaCreditoDisponible = descripcion.Contains("credito disponible") ||
                                             descripcion.Contains("crédito disponible");
            var mencionaCupo = descripcion.Contains("cupo");

            return descripcion.Contains("excede") && (mencionaCreditoDisponible || mencionaCupo)
                   || descripcion.Contains("cupo insuficiente");
        }

        /// <summary>
        /// Convierte los requisitos excepcionados en una autorización registrada en el
        /// mismo acto. No debe volver a pedirse aprobación desde el detalle de la venta.
        /// </summary>
        private static void AplicarExcepcionDocumentalComoAutorizada(
            ValidacionVentaResult validacion,
            string motivoExcepcion)
        {
            var requisitosExcepcionados = validacion.RequisitosPendientes
                .Where(EsRequisitoExcepcionableEnCreate)
                .ToList();

            // D-02: la excepción documental/de cupo sólo levanta lo que cubre. Las referencias insuficientes y cualquier otra
            // razón vigente (punitorio, mora no bloqueante...) conservan su propia autorización; nunca se dan por autorizadas
            // acá. Más abajo, RequiereAutorizacion se calcula sobre TODAS las razones que sigan sin autorizar.
            validacion.NoViable = false;
            validacion.PendienteRequisitos = false;
            validacion.ExcepcionDocumentalAutorizada = true;
            validacion.MotivoExcepcionDocumentalAutorizada = motivoExcepcion;
            validacion.RequisitosPendientes = validacion.RequisitosPendientes
                .Where(r => !EsRequisitoExcepcionableEnCreate(r))
                .ToList();

            foreach (var requisito in requisitosExcepcionados)
            {
                validacion.RazonesAutorizacion.Add(new RazonAutorizacion
                {
                    Tipo = MapearTipoRazonExcepcionDocumentalCreate(requisito),
                    Descripcion = requisito.Descripcion,
                    DetalleAdicional = $"Excepción solicitada en creación: {motivoExcepcion}",
                    Autorizada = true,
                    MotivoAutorizacion = motivoExcepcion
                });
            }

            // Invariante: la venta solo queda Autorizada si ninguna razón vigente está sin autorizar.
            validacion.RequiereAutorizacion = validacion.RazonesAutorizacion.Any(r => !r.Autorizada);
        }

        private static TipoRazonAutorizacion MapearTipoRazonExcepcionDocumentalCreate(RequisitoPendiente requisito)
        {
            return requisito.Tipo switch
            {
                TipoRequisitoPendiente.DocumentacionFaltante => TipoRazonAutorizacion.DocumentacionVencida,
                _ => TipoRazonAutorizacion.ExcedeCupo
            };
        }

        /// <summary>
        /// VENTA-COTIZACION-EXCEPCION-01: misma decisión que CreateAsync tomaba inline (antes de
        /// esta extracción) al encontrar <c>validacion.NoViable</c> — expuesta en <see
        /// cref="IVentaService"/> para que CotizacionConversionService la reutilice al convertir
        /// una cotización con Crédito personal, en vez de reimplementar el gate de permiso
        /// (ventas.authorize), el alcance excepcionable (documentación/cupo, nunca mora) o el
        /// mensaje de rechazo. Si <paramref name="validacion"/> no es NoViable, no hace nada.
        /// Si lo es y la excepción no corresponde (falta el permiso, falta el motivo, o hay algún
        /// requisito pendiente que no es excepcionable), lanza InvalidOperationException con el
        /// mismo mensaje que ya usa CreateAsync — el caller decide qué hacer con eso (CreateAsync
        /// deja que se propague; CotizacionConversionService la traduce a un resultado Fallido).
        /// </summary>
        public void AplicarExcepcionDocumentalSiCorresponde(
            ValidacionVentaResult validacion,
            bool aplicarExcepcionDocumental,
            string? motivoExcepcionDocumental,
            string usuarioActual)
        {
            if (!validacion.NoViable)
            {
                return;
            }

            if (PuedeAplicarExcepcionDocumental(aplicarExcepcionDocumental, motivoExcepcionDocumental, validacion))
            {
                var motivoExcepcion = motivoExcepcionDocumental!.Trim();
                AplicarExcepcionDocumentalComoAutorizada(validacion, motivoExcepcion);

                _logger.LogWarning(
                    "Venta autorizada por excepción documental. Usuario:{Usuario}",
                    usuarioActual);
            }
            else
            {
                throw new InvalidOperationException(
                    $"No es posible crear la venta con crédito personal. {validacion.MensajeResumen}");
            }
        }

        /// <summary>
        /// Crea el crédito para una venta con CreditoPersonal después de que la venta fue guardada.
        /// VENTA-COTIZACION-REWORK-03: pública (antes privada) — ver XML doc en
        /// IVentaService.CrearCreditoPendienteParaVentaAsync.
        /// </summary>
        public async Task CrearCreditoPendienteParaVentaAsync(Venta venta)
        {
            // H-24: se serializa con la baja del cliente (lock de la fila de Clientes) y se rechaza si ya fue dado de baja.
            await using var transaccionCredito = _context.Database.CurrentTransaction == null
                ? await _context.Database.BeginTransactionAsync()
                : null;
            if (venta.ClienteId is int clienteDelCredito)
            {
                await ClienteConcurrencia.BloquearAsync(_context, clienteDelCredito);
                if (!await ClienteConcurrencia.EstaActivoAsync(_context, clienteDelCredito))
                    throw new InvalidOperationException("Cliente no encontrado o dado de baja: no se puede crear el crédito.");
            }

            // Generar número de crédito
            // 4.6: el número se deriva del último Id de TODA la tabla (créditos en dólares y eliminados incluidos): el índice único IX_Creditos_Numero
            // abarca todas las filas y, con el filtro SoloPesosFijos, un crédito en dólares posterior hacía repetir el número (falla real del laboratorio).
            var ultimoIdCredito = await _context.Creditos.ConEliminadosYCreditosEnDolares()
                .OrderByDescending(c => c.Id)
                .Select(c => (int?)c.Id)
                .FirstOrDefaultAsync();
            var numeroSecuencial = (ultimoIdCredito ?? 0) + 1;
            var prefijoCredito = await PrefijosNumeracion.ObtenerAsync(_context, TipoPrefijoNumeracion.Credito);
            var numeroCredito = $"{prefijoCredito}-{DateTime.UtcNow:yyyyMM}-{numeroSecuencial:D6}";

            // Obtener puntaje de riesgo del cliente
            var cliente = await _context.Clientes.FindAsync(venta.ClienteId);
            var puntajeRiesgo = cliente?.PuntajeRiesgo ?? 0;

            // Si la venta viene de una cotización donde ya se había elegido una cantidad
            // de cuotas y/o un anticipo, precargarlos acá para no perderlos al llegar a
            // ConfigurarVenta (CreditoController.ConfigurarVenta ya usa credito.CantidadCuotas y
            // credito.AnticipoPreseleccionado como defaults). Es intención, no autoridad: se
            // recalcula todo server-side al confirmar el crédito.
            var intencionCotizacion = venta.CotizacionOrigenId.HasValue
                ? await _context.Cotizaciones
                    .Where(c => c.Id == venta.CotizacionOrigenId.Value)
                    .Select(c => new { c.CantidadCuotasSeleccionada, c.Anticipo })
                    .FirstOrDefaultAsync()
                : null;

            var credito = new Credito
            {
                ClienteId = venta.ClienteId ?? throw new InvalidOperationException("El crédito requiere un cliente registrado."),
                Numero = numeroCredito,
                MontoSolicitado = venta.Total,
                MontoAprobado = venta.Total,
                SaldoPendiente = venta.Total,
                TasaInteres = 0, // Se configurará después
                CantidadCuotas = intencionCotizacion?.CantidadCuotasSeleccionada.GetValueOrDefault() ?? 0, // 0 si no viene de cotización
                AnticipoPreseleccionado = intencionCotizacion?.Anticipo ?? 0m,
                Estado = EstadoCredito.PendienteConfiguracion,
                FechaSolicitud = DateTime.UtcNow,
                PuntajeRiesgoInicial = puntajeRiesgo
            };

            _context.Creditos.Add(credito);
            await _context.SaveChangesAsync();

            // Asociar crédito a la venta
            venta.CreditoId = credito.Id;
            await _context.SaveChangesAsync();
            if (transaccionCredito != null)
                await transaccionCredito.CommitAsync();

            _logger.LogInformation(
                "Crédito {NumeroCredito} (PendienteConfiguracion) creado y asociado a venta {VentaId}. CuotasPreseleccionadas:{Cuotas} AnticipoPreseleccionado:{Anticipo}",
                numeroCredito, venta.Id, credito.CantidadCuotas, credito.AnticipoPreseleccionado);
        }

        private const string MensajeVentaModificada = "La venta fue modificada por otro usuario. Recargá la página y volvé a intentar.";

        public async Task<VentaViewModel?> UpdateAsync(int id, VentaViewModel viewModel)
        {
            await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_context);

            _logger.LogDebug(
                "UpdateAsync venta {Id} start. Detalles:{Detalles} RowVersion:{RowVersionLength} TipoPago:{TipoPago}",
                id,
                viewModel.Detalles.Count,
                viewModel.RowVersion?.Length ?? 0,
                viewModel.TipoPago);

            // Con otro medio de pago la venta suelta el crédito que tenía reservado. El crédito se bloquea antes de leer la venta, en
            // el mismo orden que configurar, confirmar y cancelar (Crédito -> Venta).
            var creditoReservado = viewModel.TipoPago == TipoPago.CreditoPersonal
                ? null
                : await _context.Ventas.AsNoTracking()
                    .Where(v => v.Id == id && !v.IsDeleted)
                    .Select(v => v.CreditoId)
                    .FirstOrDefaultAsync();
            await using var txCredito = creditoReservado.HasValue && _context.Database.CurrentTransaction == null
                ? await _context.Database.BeginTransactionAsync()
                : null;
            if (creditoReservado.HasValue)
                await CreditoConcurrencia.BloquearAsync(_context, creditoReservado.Value);

            var venta = await _context.Ventas
                .Include(v => v.Detalles)
                .Include(v => v.DatosTarjeta)
                .Include(v => v.Envio)
                .FirstOrDefaultAsync(v => v.Id == id && !v.IsDeleted);

            if (venta == null)
            {
                _logger.LogWarning("UpdateAsync venta {Id} not found or deleted", id);
                return null;
            }

            if (viewModel.TipoPago != TipoPago.CreditoPersonal && venta.CreditoId != creditoReservado)
                throw new InvalidOperationException(MensajeVentaModificada);

            var medioAnterior = venta.TipoPago;
            ValidarTipoPagoTarjetaNoPermitidoEnEdicion(venta.TipoPago, viewModel.TipoPago);

            // El último editor de condiciones (Create/Edit/Configurar) no puede ser el segundo usuario de las referencias,
            // aunque después otro usuario autorice otra razón (eso actualiza UpdatedBy pero no este dato).
            venta.UsuarioSolicita = _currentUserService.GetUsername();

            _logger.LogDebug(
                "UpdateAsync venta {Id} loaded. Estado:{Estado} Autorizacion:{EstadoAutorizacion} Detalles:{Detalles}",
                id,
                venta.Estado,
                venta.EstadoAutorizacion,
                venta.Detalles.Count(d => !d.IsDeleted));

            _validator.ValidarEstadoParaEdicion(venta);

            // D-02: total vigente al abrir la edición; si cambia, una autorización por referencias deja de valer.
            var totalAnterior = venta.Total;

            // VENTA-DESCUENTO-LINEA-LEGACY-EDIT-GUARD: corre antes de cualquier operación que
            // toque venta.Detalles (ActualizarDetalles hace soft-delete + recreate total, sin
            // match línea-a-línea). Si bloquea, todavía no se mutó nada.
            ValidarSinDescuentosLegacyAmbiguos(venta);

            if (viewModel.RowVersion == null || viewModel.RowVersion.Length == 0)
                throw new InvalidOperationException("Falta información de concurrencia (RowVersion). Recargá la venta e intentá nuevamente.");

            // Diagnóstico de concurrencia: venta.RowVersion es el valor recién leído de la
            // base (línea 706-709, en esta misma request); viewModel.RowVersion es el que
            // trajo el formulario. Si ya difieren acá, algo bumpeó la fila entre que el
            // navegador sembró/sincronizó ese hidden y este submit — útil para diferenciar
            // un conflicto real de otro usuario de un desincronizado propio (p.ej. el
            // configurador de crédito embebido) antes de llegar al catch de más abajo.
            if (!venta.RowVersion.AsSpan().SequenceEqual(viewModel.RowVersion))
            {
                _logger.LogWarning(
                    "UpdateAsync venta {Id} RowVersion ya desincronizado antes de SaveChanges. Actual(DB):{Actual} Enviado(form):{Enviado}",
                    id,
                    Convert.ToBase64String(venta.RowVersion),
                    Convert.ToBase64String(viewModel.RowVersion));
            }

            _context.Entry(venta).Property(v => v.RowVersion).OriginalValue = viewModel.RowVersion;

            // DESCUENTO-PERMISO-01: antes de tocar descuentos/detalles (ver región de la política). También si el formulario los mostró en
            // solo lectura (el permiso se otorgó con la página ya abierta): el 0 que envía no es una decisión de quitar el descuento.
            var conservarDescuentos = !PuedeAplicarDescuentos() || viewModel.DescuentosSoloLectura;
            if (conservarDescuentos)
            {
                ConservarDescuentosPersistidosSinPermiso(venta, viewModel);
            }

            // D-06: los importes guardados se toman antes de que la edición recree las líneas.
            var importesGuardados = VentaImportesCatalogo.Capturar(venta);

            // DEC-13 y DEC-04: editar no es un camino para venderle a un cliente inactivo ni agregar un producto inactivo. Lo que
            // ya estaba en la venta se conserva (no se rechaza una edición por un dato que no cambió).
            if (viewModel.ClienteId != venta.ClienteId)
                await CalidadDatos.RestriccionesOperativas.ExigirClienteActivoAsync(_context, viewModel.ClienteId, "pasar la venta a ese cliente");
            var productosPrevios = venta.Detalles.Where(d => !d.IsDeleted).Select(d => d.ProductoId).ToHashSet();
            await CalidadDatos.RestriccionesOperativas.ExigirProductosActivosAsync(
                _context, viewModel.Detalles.Select(d => d.ProductoId).Where(id => !productosPrevios.Contains(id)), "agregar a la venta");

            ActualizarDatosVenta(venta, viewModel);
            await ValidarTrazabilidadDetallesVMAsync(venta.Id, viewModel.Detalles);
            ActualizarDetalles(venta, viewModel.Detalles);
            VentaContactoLibre.ValidarVenta(venta);

            await AplicarPrecioVigenteADetallesAsync(venta);

            var envioServicio = await AplicarServiciosAsync(venta, viewModel);
            CalcularTotales(venta, envioServicio, descuentoGeneralConservado: conservarDescuentos);
            // INVARIANTE: CalcularTotales siempre debe preceder a SincronizarDatosTarjetaEdicionAsync.
            // CalcularTotales establece venta.Total desde los ítems (base limpia).
            // Si el orden se invierte o se agrega otra llamada al ajuste después, el ajuste se compone.
            await SincronizarDatosTarjetaEdicionAsync(venta, viewModel);
            await SincronizarDatosChequeEdicionAsync(venta, viewModel);
            // CalcularTotales volvió a la base de lista, así que se reaplica (una sola vez) el descuento/recargo de
            // Efectivo/Transferencia: la misma regla que Create y que la conversión de la cotización (H10, D4).
            await AplicarAjusteMedioUnPagoAsync(venta, envioServicio);
            DiscriminarRecargoEnNetoEIva(venta, venta.Detalles, ServiciosExactos(venta, envioServicio));
            // Con los totales ya definitivos, y antes de las validaciones que dependen de ellos (cheque, nota de crédito,
            // crédito): si cambió un precio del catálogo, el usuario ve la comparación y no un error derivado.
            await ExigirConfirmacionDeImportesAsync(venta, viewModel, importesGuardados, envioServicio);
            await SincronizarEnvioEdicionAsync(venta, viewModel);
            // Fase 4.9: venta en USD: la cotización con la que se recalcularon los importes debe ser la que vio el vendedor.
            ExigirCotizacionPactoMostrada(venta, viewModel.CotizacionPactoMostradaId);
            PactoVentaUsd.CompletarTotal(venta);
            await ValidarChequeContraVentaAsync(venta, viewModel);
            await CalcularComisionesAsync(venta);
            await NormalizarYValidarNotaCreditoAsync(venta);

            // Venta sin crédito asociado todavía (p.ej. convertida desde cotización): este
            // edit es la primera vez que se establece el crédito, así que corre la misma
            // validación de aptitud + excepción documental que CreateAsync, en vez del guard
            // genérico de VerificarAutorizacionSiCorrespondeAsync (que asume crédito ya evaluado).
            if (viewModel.TipoPago == TipoPago.CreditoPersonal && !venta.CreditoId.HasValue)
            {
                await CapturarSnapshotLimiteCreditoAsync(venta);

                var validacion = await _validacionVentaService.ValidarVentaCreditoPersonalAsync(
                    venta.ClienteId ?? throw new InvalidOperationException("El crédito requiere un cliente registrado."), venta.Total, venta.CreditoId);

                if (validacion.NoViable)
                {
                    if (PuedeAplicarExcepcionDocumental(viewModel.AplicarExcepcionDocumental, viewModel.MotivoExcepcionDocumentalCreate, validacion))
                    {
                        var motivoExcepcion = viewModel.MotivoExcepcionDocumentalCreate!.Trim();
                        AplicarExcepcionDocumentalComoAutorizada(validacion, motivoExcepcion);

                        _logger.LogWarning(
                            "UpdateAsync venta {Id} autorizada por excepción documental. Cliente:{ClienteId} Usuario:{Usuario}",
                            id,
                            venta.ClienteId,
                            _currentUserService.GetUsername());
                    }
                    else
                    {
                        throw new InvalidOperationException(
                            $"No es posible actualizar la venta con crédito personal. {validacion.MensajeResumen}");
                    }
                }

                RetirarAutorizacionDelCreditoAnterior(venta);
                await AplicarResultadoValidacionAsync(venta, validacion, _currentUserService.GetUsername());
            }
            else if (viewModel.TipoPago == TipoPago.CreditoPersonal)
            {
                await VerificarAutorizacionSiCorrespondeAsync(venta, viewModel, totalAnterior);
            }
            else if (medioAnterior == TipoPago.CreditoPersonal || await ArrastraCreditoLiberableAsync(venta))
            {
                await SoltarCreditoPorCambioDeMedioAsync(venta);
            }

            IDbContextTransaction? txCheque = null;
            try
            {
                if (viewModel.TipoPago == TipoPago.Cheque && viewModel.DatosCheque != null)
                {
                    if (_context.Database.CurrentTransaction == null)
                        txCheque = await _context.Database.BeginTransactionAsync();
                    await ValidarChequeDuplicadoBajoLockAsync(venta.Id, viewModel.DatosCheque);
                }

                _logger.LogDebug(
                    "UpdateAsync venta {Id} before SaveChanges. Subtotal:{Subtotal} Total:{Total} DetallesTotal:{DetallesTotal} DetallesActivos:{DetallesActivos}",
                    id,
                    venta.Subtotal,
                    venta.Total,
                    venta.Detalles.Count,
                    venta.Detalles.Count(d => !d.IsDeleted));
                _logger.LogInformation(
                    "ConfirmarVentaCreditoAsync venta {Id} antes de SaveChanges. Estado:{Estado}",
                    id,
                    venta.Estado);
                await _context.SaveChangesAsync();
                if (txCheque != null)
                    await txCheque.CommitAsync();
                if (txCredito != null)
                    await txCredito.CommitAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                _logger.LogWarning("UpdateAsync venta {Id} concurrency conflict", id);
                throw new InvalidOperationException(MensajeVentaModificada);
            }
            catch (DbUpdateException ex) when (EsUnidadEnOtraVenta(ex))
            {
                throw await RechazoUnidadEnOtraVentaAsync(venta, ex);
            }
            finally
            {
                if (txCheque != null)
                    await txCheque.DisposeAsync();
            }

            _logger.LogInformation("Venta {Id} actualizada exitosamente", id);

            if (viewModel.TipoPago == TipoPago.CreditoPersonal &&
                venta.Estado == EstadoVenta.PendienteFinanciacion &&
                !venta.CreditoId.HasValue)
            {
                await CrearCreditoPendienteParaVentaAsync(venta);
            }

            return _mapper.Map<VentaViewModel>(venta);
        }

        private async Task ExigirConfirmacionDeImportesAsync(
            Venta venta, VentaViewModel viewModel, VentaImportesCatalogo guardados, decimal importeEnvio)
        {
            var dolarizado = (await ReferenciaMonetaria.LeerAsync(_context)).Dolarizado;
            var comparacion = guardados.Comparar(venta, viewModel, importeEnvio, dolarizado);
            if (comparacion == null || string.Equals(comparacion.Huella, viewModel.ConfirmacionImportes, StringComparison.Ordinal))
                return;

            // Lo recalculado queda en memoria: se descarta para que ningún guardado posterior de la solicitud lo persista.
            _context.ChangeTracker.Clear();
            throw new CambioDeImportesSinConfirmarException(comparacion);
        }

        public async Task<bool> DeleteAsync(int id)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Orden de bloqueo del proyecto: Crédito → Venta → líneas, como al cancelar. El CreditoId se lee sin lock y se
                // re-verifica con la venta ya bloqueada. El estado que se valida es el que ya nadie puede cambiar.
                var creditoIdBloqueado = await _context.Ventas
                    .AsNoTracking()
                    .Where(v => v.Id == id && !v.IsDeleted)
                    .Select(v => v.CreditoId)
                    .FirstOrDefaultAsync();
                if (creditoIdBloqueado.HasValue)
                    await CreditoConcurrencia.BloquearAsync(_context, creditoIdBloqueado.Value);

                if (await VentaConcurrencia.BloquearYObtenerEstadoAsync(_context, id) == null)
                    return false;
                await RefrescarVentaRastreadaTrasLockAsync(id);
                var venta = await _context.Ventas.Include(v => v.Detalles).FirstAsync(v => v.Id == id);

                _validator.ValidarEstadoParaEliminacion(venta);

                if (venta.CreditoId != creditoIdBloqueado)
                    throw new InvalidOperationException("La venta cambió mientras se eliminaba. Revisá su estado actual antes de volver a intentarlo.");

                // El crédito sin confirmar que la venta reservaba deja de ocupar cupo, con la misma regla que al cancelarla (#431), y la
                // autorización que esperaba deja de esperar. Un cobro (anticipo o cuota) no se borra con la venta: se rechaza.
                if (venta.CreditoId.HasValue)
                {
                    const string accion = "eliminar";
                    await AsegurarSinAnticipoCobradoParaCancelarAsync(venta, accion);
                    await AsegurarSinPagosAplicadosParaCancelarAsync(venta, accion);
                    if (!await LiberarCreditoSinConfirmarAsync(venta, $"Liberado: se eliminó la venta {venta.Numero}"))
                        throw new InvalidOperationException("El crédito de esta venta ya está confirmado: la venta no se puede eliminar.");
                }
                CerrarAutorizacionPendiente(venta, "se eliminó la venta");

                // Las líneas se dan de baja con la venta: UX_VentaDetalles_ProductoUnidadId solo cuenta las vigentes y, si quedaran, su
                // unidad física no podría venderse nunca más. Sin confirmar no se descontó stock: no hay nada que reponer.
                venta.IsDeleted = true;
                foreach (var detalle in venta.Detalles)
                    detalle.IsDeleted = true;
                await _context.SaveChangesAsync();

                // Una venta convertida desde una cotización con la regla anterior (la conversión marcaba la unidad Vendida sin confirmar) la
                // devuelve a stock; con la regla vigente no hay nada que revertir. Va después de las líneas: al revés podría interbloquearse
                // con quien choca con la unidad y lee su código (RechazoUnidadEnOtraVentaAsync).
                await RevertirUnidadesVentaAsync(venta, "Venta eliminada sin confirmar", "EliminacionVenta");
                await transaction.CommitAsync();
            }
            catch (Exception ex) when (ex is DbUpdateConcurrencyException || CreditoService.EsConflictoTransitorioDeBase(ex))
            {
                _logger.LogWarning(ex, "Venta {Id}: otra operación la cambió mientras se eliminaba", id);
                throw new InvalidOperationException("La venta cambió mientras se eliminaba. Revisá su estado actual antes de volver a intentarlo.");
            }

            _logger.LogInformation("Venta {Id} eliminada", id);
            return true;
        }

        #endregion

        #region Flujo de Venta

        /// <summary>
        /// H-24: confirmar una venta es una operación NUEVA y no se admite sobre un cliente dado de baja. Toma el lock del cliente
        /// (orden Crédito -> Cliente -> Venta, el mismo que usa la baja) y comprueba bajo ese lock que sigue activo,
        /// de modo que una baja concurrente no se cuele entre la comprobación y el descuento de stock / asiento de caja.
        /// Las ventas ya confirmadas/facturadas/entregadas no se vuelven a evaluar acá (su reintento se rechaza por estado).
        /// </summary>
        private async Task AsegurarClienteActivoParaConfirmarAsync(int ventaId)
        {
            var refs = await _context.Ventas
                .AsNoTracking()
                .Where(v => v.Id == ventaId && !v.IsDeleted)
                .Select(v => new { v.ClienteId, v.Estado })
                .FirstOrDefaultAsync();
            if (refs?.ClienteId is not int clienteId ||
                refs.Estado is EstadoVenta.Confirmada or EstadoVenta.Facturada or EstadoVenta.Entregada)
                return;

            await ClienteConcurrencia.BloquearAsync(_context, clienteId);
            if (!await ClienteConcurrencia.EstaActivoAsync(_context, clienteId))
                throw new InvalidOperationException("El cliente de la venta fue dado de baja: no se puede confirmar la venta.");
        }

        public Task<bool> ConfirmarVentaAsync(int id) => ConfirmarVentaAsync(id, null);

        public Task<bool> ConfirmarVentaAsync(int id, CobroDolaresConfirmacion? cobroDolares) =>
            ConfirmarVentaAsync(id, cobroDolares, claveOperacion: null);

        public async Task<bool> ConfirmarVentaAsync(int id, CobroDolaresConfirmacion? cobroDolares, Guid? claveOperacion)
        {
            if (claveOperacion == Guid.Empty)
                throw new InvalidOperationException("La clave de la operación no es válida: recargá la pantalla y volvé a confirmar.");
            if (cobroDolares is not null)
                ExigirCobroEnDolaresDisponible();

            await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_context);

            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var confirmada = await ConfirmarVentaEnTransaccionAsync(id, cobroDolares, claveOperacion, facturaEnElMismoPaso: false);
                if (!confirmada)
                    return false;

                await transaction.CommitAsync();

                _logger.LogInformation("ConfirmarVentaAsync venta {Id} confirmada exitosamente", id);
                return true;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "ConfirmarVentaAsync error al confirmar venta {Id}", id);
                // Una carrera técnica con otra operación sobre la venta no llega al usuario con el texto del motor (en inglés).
                if (VentaConcurrencia.EsCarreraConOtraOperacion(ex))
                    throw new InvalidOperationException(VentaConcurrencia.MensajeOperacionSimultanea);
                throw;
            }
        }

        /// <summary>
        /// Fase 4.9: confirmar y facturar en UNA transacción. Si la facturación falla se revierte también la confirmación (stock,
        /// caja, dólares recibidos): la venta vuelve a su estado previo y el reintento es limpio. Con <paramref name="claveOperacion"/>,
        /// un reintento del mismo envío sobre la venta ya procesada no repite nada.
        /// </summary>
        public async Task<ResultadoConfirmarYFacturar> ConfirmarYFacturarAsync(
            int id, CobroDolaresConfirmacion? cobroDolares, FacturaViewModel facturaViewModel, Guid? claveOperacion)
        {
            // Antes de cualquier efecto: tipo inválido o clave vacía => nada se procesa.
            TipoFacturaEmision.Validar(facturaViewModel.Tipo);
            if (claveOperacion == Guid.Empty)
                throw new InvalidOperationException("La clave de la operación no es válida: recargá la pantalla y volvé a confirmar.");
            if (cobroDolares is not null)
                ExigirCobroEnDolaresDisponible();

            await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_context);
            using var transaction = await _context.Database.BeginTransactionAsync();
            using var rastreo = new RastreoRevertible(_context);
            try
            {
                // Orden de locks de la confirmación (Cliente -> Venta). El lock de la venta serializa dos envíos simultáneos:
                // el segundo despierta con la venta ya confirmada (y su clave) y no la vuelve a procesar.
                await AsegurarClienteActivoParaConfirmarAsync(id);
                var estado = await VentaConcurrencia.BloquearYObtenerEstadoAsync(_context, id);
                if (estado == null)
                    return new ResultadoConfirmarYFacturar(false, false, false, null);

                var previa = await _context.Ventas.AsNoTracking()
                    .Where(v => v.Id == id)
                    .Select(v => new { v.ClaveConfirmacion, v.TipoPago })
                    .FirstAsync();

                if (previa.TipoPago == TipoPago.CreditoPersonal)
                    throw new InvalidOperationException(
                        "Las ventas con crédito personal no se pueden facturar en un solo paso. Use el flujo de confirmación con contrato.");

                // La clave identifica UN envío de UNA venta: usada por otra venta, no se procesa nada (el índice único cubre la carrera).
                if (claveOperacion is { } claveUsada && previa.ClaveConfirmacion != claveUsada
                    && await _context.Ventas.AsNoTracking().AnyAsync(v => v.ClaveConfirmacion == claveUsada && v.Id != id))
                    throw new InvalidOperationException(MensajeClaveConfirmacionReutilizada);

                if (claveOperacion is { } clave && previa.ClaveConfirmacion == clave
                    && estado is EstadoVenta.Confirmada or EstadoVenta.Facturada or EstadoVenta.Entregada)
                {
                    // Reintento del MISMO envío. Si quedó confirmada sin factura (confirmada antes de esta fase por el camino de
                    // dos pasos), solo se factura; si ya estaba facturada no se hace nada. Solo con los MISMOS datos (cobro y factura).
                    await ExigirReintentoCompatibleAsync(id, estado.Value, cobroDolares, facturaViewModel);
                    var facturadaAhora = false;
                    if (estado == EstadoVenta.Confirmada)
                        facturadaAhora = await FacturarVentaBajoLocksAsync(id, facturaViewModel);
                    await transaction.CommitAsync();
                    _logger.LogInformation("ConfirmarYFacturar venta {Id}: reintento del mismo envío; facturada ahora: {Facturada}", id, facturadaAhora);
                    return new ResultadoConfirmarYFacturar(true, estado != EstadoVenta.Confirmada || facturadaAhora,
                        YaProcesada: !facturadaAhora, await NumeroFacturaVigenteAsync(id));
                }

                if (!await ConfirmarVentaEnTransaccionAsync(id, cobroDolares, claveOperacion, facturaEnElMismoPaso: true))
                    return new ResultadoConfirmarYFacturar(false, false, false, null);

                // Misma transacción: si la factura no se puede emitir, se revierte la confirmación completa.
                if (!await FacturarVentaBajoLocksAsync(id, facturaViewModel))
                    throw new InvalidOperationException("No se pudo generar la factura; la venta no se confirmó.");

                await transaction.CommitAsync();
                _logger.LogInformation("ConfirmarYFacturar venta {Id} confirmada y facturada en una transacción", id);
                return new ResultadoConfirmarYFacturar(true, true, false, await NumeroFacturaVigenteAsync(id));
            }
            catch (Exception ex)
            {
                var baseRevertida = false;
                try
                {
                    await transaction.RollbackAsync();
                    baseRevertida = true;
                }
                catch (Exception rollbackEx)
                {
                    _logger.LogError(rollbackEx, "No se pudo revertir confirmar y facturar de la venta {Id}", id);
                }
                if (baseRevertida)
                    await rastreo.RestaurarAsync();
                _logger.LogWarning(ex, "ConfirmarYFacturar venta {Id} revertida", id);
                if (ex is DbUpdateException && (ex.InnerException?.Message.Contains("IX_Ventas_ClaveConfirmacion", StringComparison.Ordinal) ?? false))
                    throw new InvalidOperationException(MensajeClaveConfirmacionReutilizada, ex);
                throw;
            }
        }

        internal const string MensajeClaveConfirmacionReutilizada =
            "La clave de esta operación ya se usó con otros datos. No se registró nada: recargá la venta y volvé a confirmar.";

        /// <summary>
        /// Reintento de «Confirmar y facturar» con la misma clave: solo se acepta si pide lo mismo que se procesó (lo persistido manda).
        /// Cobro en dólares: la recepción de ESA venta con esa clave de cobro, el mismo importe y la misma cotización. Sin cobro en dólares: la
        /// venta no tiene dólares recibidos. Factura ya emitida: del mismo tipo.
        /// </summary>
        private async Task ExigirReintentoCompatibleAsync(int id, EstadoVenta estado, CobroDolaresConfirmacion? cobroDolares, FacturaViewModel facturaViewModel)
        {
            var recepciones = await _context.MovimientosCajaDolares.AsNoTracking()
                .Where(m => m.VentaId == id && !m.IsDeleted && m.MovimientoCajaPesosId != null)
                .Select(m => new { m.IdempotencyKey, m.MontoUsd, m.TipoCambioCotizacionId, m.EquivalentePesos, m.VueltoPesos })
                .ToListAsync();
            // Etapa 2: también el modo. Un pago mixto dejó los dólares cubriendo menos que lo cobrado; uno en dólares, todo.
            var cobradoEnCaja = recepciones.Count == 1 && cobroDolares is not null
                ? (await _context.MovimientosCaja.AsNoTracking().Where(IngresoVentaCaja.Directo(id)).Select(m => m.Monto).ToListAsync()).Sum()
                : 0m;
            var cobroCompatible = cobroDolares is null
                ? recepciones.Count == 0
                : recepciones.Count == 1 && recepciones[0].IdempotencyKey == cobroDolares.IdempotencyKey
                    && recepciones[0].MontoUsd == cobroDolares.MontoUsd && recepciones[0].TipoCambioCotizacionId == cobroDolares.CotizacionAceptadaId
                    && ((recepciones[0].EquivalentePesos ?? 0m) - (recepciones[0].VueltoPesos ?? 0m) < cobradoEnCaja) == cobroDolares.RestoEnPesos;
            if (!cobroCompatible)
                throw new InvalidOperationException(MensajeClaveConfirmacionReutilizada);

            if (estado != EstadoVenta.Confirmada)
            {
                var tipoEmitido = await _context.Facturas.AsNoTracking()
                    .Where(f => f.VentaId == id && !f.IsDeleted && !f.Anulada)
                    .OrderByDescending(f => f.Id)
                    .Select(f => (TipoFactura?)f.Tipo)
                    .FirstOrDefaultAsync();
                if (tipoEmitido is { } tipo && tipo != facturaViewModel.Tipo)
                    throw new InvalidOperationException(MensajeClaveConfirmacionReutilizada);
            }
        }

        private Task<string?> NumeroFacturaVigenteAsync(int ventaId) =>
            _context.Facturas.AsNoTracking()
                .Where(f => f.VentaId == ventaId && !f.IsDeleted && !f.Anulada)
                .OrderByDescending(f => f.Id)
                .Select(f => (string?)f.Numero)
                .FirstOrDefaultAsync();

        /// <summary>Tramo de la confirmación que corre dentro de la transacción del llamador (no la abre ni la confirma).</summary>
        private async Task<bool> ConfirmarVentaEnTransaccionAsync(
            int id, CobroDolaresConfirmacion? cobroDolares, Guid? claveOperacion, bool facturaEnElMismoPaso)
        {
            {
                var aperturaActiva = await AsegurarCajaAbiertaParaUsuarioActualAsync(
                    "No se puede confirmar la venta sin una caja abierta para el usuario actual.");
                _logger.LogInformation("ConfirmarVentaAsync inicio venta {Id}", id);
                await AsegurarClienteActivoParaConfirmarAsync(id);
                // Cierre residual 2026-12-15 (A2): la fila de la venta se toma ANTES de leerla y de tocar el stock, en el orden Cliente -> Venta ->
                // productos de «Confirmar y facturar», eliminar y cancelar. Antes se descontaba el stock y recién al guardar se tocaba la venta,
                // mientras cancelar toma la venta y después los productos: sin RCSI, a la vez, se interbloqueaban. Ahora la que llega segunda
                // espera y valida el estado que dejó la otra (mensaje de negocio, sin efectos). Dentro de «Confirmar y facturar» ya está tomada.
                if (await VentaConcurrencia.BloquearYObtenerEstadoAsync(_context, id) == null)
                {
                    _logger.LogWarning("ConfirmarVentaAsync venta {Id} no encontrada", id);
                    return false;
                }
                await RefrescarVentaRastreadaTrasLockAsync(id);
                var venta = await CargarVentaCompleta(id);
                if (venta == null)
                {
                    _logger.LogWarning("ConfirmarVentaAsync venta {Id} no encontrada", id);
                    return false;
                }


                _logger.LogInformation(
                    "ConfirmarVentaAsync venta {Id} cargada. Estado:{Estado} TipoPago:{TipoPago} Detalles:{Detalles}",
                    id,
                    venta.Estado,
                    venta.TipoPago,
                    venta.Detalles.Count(d => !d.IsDeleted));

                // Guard: medios que requieren snapshot de datos de pago (Fase 7.1)
                if (TipoPagoRequiereDatosTarjeta(venta.TipoPago) && venta.DatosTarjeta == null)
                {
                    throw new InvalidOperationException(
                        $"No se puede confirmar la venta: el medio de pago '{venta.TipoPago}' requiere datos de tarjeta y no han sido completados.");
                }

                // Un cheque sin sus datos (banco, número, importe, vencimiento) no es trazable en caja ni en cartera.
                if (venta.TipoPago == TipoPago.Cheque && (venta.DatosCheque == null || venta.DatosCheque.IsDeleted))
                {
                    throw new InvalidOperationException(
                        "No se puede confirmar la venta: el medio de pago 'Cheque' requiere los datos del cheque y no han sido completados.");
                }

                // D3: el ingreso de caja es el total a cobrar; un cheque por otro importe no concilia con el valor físico.
                if (venta.TipoPago == TipoPago.Cheque && venta.DatosCheque != null)
                {
                    ValidarMontoChequeContraTotal(venta.DatosCheque.Monto, venta.TotalACobrar,
                        "No se puede confirmar la venta");
                }

                // Fase 4.9: la venta que revisó quien confirma (pantalla de confirmación) es la que se confirma.
                ExigirConfirmacionEsperada(venta, venta.Credito);

                // Validación previa del estado
                VentaContactoLibre.ValidarVenta(venta);
                _validator.ValidarEstadoParaConfirmacion(venta);
                _validator.ValidarStock(venta);
                // Fase 4.9: el pacto en USD queda fijo con la cotización vigente (si cambió, no se confirma).
                await ExigirPactoUsdVigenteAsync(venta, facturaEnElMismoPaso);

                // H4-E2: la nota de crédito se revalida con el estado y el total de HOY (pudo agotarse o vencer desde que se
                // armó la venta). El descuento atómico del saldo ocurre abajo, con la venta ya confirmada.
                if (venta.TipoPago == TipoPago.NotaCredito)
                    await NotaCreditoCanje.ValidarSeleccionAsync(_context, venta.NotaCreditoId, venta.ClienteId, venta.TotalACobrar);

                // Para crédito personal, re-validar requisitos antes de confirmar
                if (venta.TipoPago == TipoPago.CreditoPersonal)
                {
                    await AsegurarSnapshotLimiteCreditoAsync(venta);

                    var validacion = await _validacionVentaService.ValidarConfirmacionVentaAsync(id);
                    
                    if (validacion.PendienteRequisitos)
                    {
                        _logger.LogWarning(
                            "ConfirmarVentaAsync venta {Id} pendiente requisitos. Motivo:{Motivo}",
                            id,
                            validacion.MensajeResumen);
                        throw new InvalidOperationException(
                            $"No se puede confirmar la venta. {validacion.MensajeResumen}");
                    }

                    ExigirAutorizacionDeReferencias(venta, validacion);
                    ExigirTodasLasRazonesAutorizadas(venta, validacion);

                    await ValidarCupoDisponibleEnConfirmacionAsync(venta, venta.Total);
                    await ValidarContratoCreditoPersonalGeneradoAsync(venta);
                }
                else
                {
                    _validator.ValidarAutorizacion(venta);
                }

                venta.AperturaCajaId = aperturaActiva.Id;

                await ValidarUnidadesYDescontarStockAsync(venta);

                await GenerarAlertasStockBajo(venta);

                MarcarVentaConfirmada(venta);
                venta.ClaveConfirmacion = claveOperacion;

                _logger.LogInformation(
                    "ConfirmarVentaAsync venta {Id} antes de SaveChanges. Estado:{Estado}",
                    id,
                    venta.Estado);
                await _context.SaveChangesAsync();

                // H4-E2: canje de la nota de crédito en la MISMA transacción que la confirmación (stock, estado y caja):
                // si el saldo ya no alcanza (otra venta la consumió), se revierte todo.
                if (venta.TipoPago == TipoPago.NotaCredito)
                    await NotaCreditoCanje.ConsumirAsync(_context, venta, _currentUserService.GetUsername(), _auditoria);

                // Registrar movimiento de caja al confirmar para ventas con cobro inmediato
                // (Efectivo, Tarjeta, Cheque, Transferencia, MercadoPago).
                // Las ventas a crédito personal y cuenta corriente no generan ingreso inmediato.
                // Se registra TotalACobrar (productos + envío): un único ingreso por venta, así la
                // reversión por cancelación (que espeja ese movimiento) devuelve también el envío.
                if (venta.TipoPago != TipoPago.CreditoPersonal &&
                    venta.TipoPago != TipoPago.CuentaCorriente)
                {
                    var usuario = _currentUserService.GetUsername();
                    await _cajaService.RegistrarMovimientoVentaAsync(
                        venta.Id,
                        venta.Numero,
                        venta.TotalACobrar,
                        venta.TipoPago,
                        usuario);

                    // Fase 4.8: moneda de cobro elegida antes de confirmar. Los dólares se reciben en esta misma transacción: si la recepción
                    // se rechaza (cotización cambiada, dólares que no cubren el total, vuelto sobre el tope, pesos insuficientes), no se confirma nada.
                    if (cobroDolares is not null)
                    {
                        if (venta.TipoPago != TipoPago.Efectivo)
                            throw new InvalidOperationException("Solo una venta en efectivo se puede cobrar en dólares billete al confirmarla.");
                        await _cajaDolares!.RecibirAsync(
                            new RecepcionDolares(aperturaActiva.Id, cobroDolares.MontoUsd, venta.Id, null,
                                cobroDolares.CotizacionAceptadaId, cobroDolares.IdempotencyKey, ExigeCubrirTodo: !cobroDolares.RestoEnPesos,
                                // Fase 4.9: venta en USD: los billetes cubren el total PACTADO en dólares.
                                TotalPactadoUsd: venta.MonedaComercial == CodigoMoneda.USD ? venta.TotalPactadoUsd : null,
                                // Etapa 2 (decisión 4): «Pesos y dólares»: el resto ya ingresó en pesos con el movimiento de la venta.
                                RestoEnPesos: cobroDolares.RestoEnPesos),
                            usuario);
                    }
                }
                else if (cobroDolares is not null)
                {
                    throw new InvalidOperationException("Solo una venta en efectivo se puede cobrar en dólares billete al confirmarla.");
                }

                await EmitirDocumentosVentaConfirmadaAsync(venta);
                return true;
            }
        }

        /// <summary>Cobro en dólares al confirmar: caja en dólares disponible (compuerta) y permiso de movimientos de caja, como la recepción posterior.</summary>
        private void ExigirCobroEnDolaresDisponible()
        {
            if (_cajaDolares is null)
                throw new InvalidOperationException("La caja en dólares no está disponible en esta instalación.");
            if (_cajaDolares.MotivoNoDisponible() is { } motivo)
                throw new InvalidOperationException("La caja en dólares no está disponible: " + motivo);
            if (!_currentUserService.HasPermission("caja", "movements"))
                throw new InvalidOperationException("Para cobrar en dólares billete hace falta el permiso de movimientos de caja (caja.movements).");
        }

        // Tramo común de ConfirmarVentaAsync y ConfirmarVentaCreditoAsync (mismo orden en ambos).
        private async Task ValidarUnidadesYDescontarStockAsync(Venta venta)
        {
            // H-01: el número «VTA-…» se asigna ANTES de que caja y stock copien el número como texto.
            await _numberGenerator.AsegurarNumeroDeVentaAsync(venta);
            var marcadasAntes = await UnidadesMarcadasAntesDeConfirmarAsync(venta.Id);
            await ValidarUnidadesTrazablesAsync(venta, marcadasAntes);
            await DescontarStockYRegistrarMovimientos(venta);
            await MarcarUnidadesVendidasAsync(venta, marcadasAntes);
        }

        private static void MarcarVentaConfirmada(Venta venta)
        {
            venta.Estado = EstadoVenta.Confirmada;
            venta.FechaConfirmacion = DateTime.UtcNow;
            // Limpiar requisitos pendientes al confirmar
            venta.RequisitosPendientesJson = null;
        }

        /// <summary>
        /// Confirma una venta con crédito personal ya configurado: genera cuotas y marca crédito como Generado.
        /// Este método asume que el crédito ya pasó por ConfigurarVenta (estado = Configurado).
        /// </summary>
        public async Task<bool> ConfirmarVentaCreditoAsync(int id)
        {
            await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_context);

            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var aperturaActiva = await AsegurarCajaAbiertaParaUsuarioActualAsync(
                    "No se puede confirmar la venta sin una caja abierta para el usuario actual.");
                _logger.LogInformation("ConfirmarVentaCreditoAsync inicio venta {Id}", id);

                // FIN-ANT-P0: mismo orden de locks que CancelarVentaAsync (Crédito -> Venta). Confirmar y cancelar la
                // misma venta se serializan: la cancelación que espera el lock del crédito lee, al despertar, la
                // venta ya confirmada Y su anticipo asentado (el commit es atómico), nunca un estado previo al asiento.
                var creditoIdBloqueado = await _context.Ventas
                    .AsNoTracking()
                    .Where(v => v.Id == id && !v.IsDeleted)
                    .Select(v => v.CreditoId)
                    .FirstOrDefaultAsync();
                if (creditoIdBloqueado.HasValue)
                    await CreditoConcurrencia.BloquearAsync(_context, creditoIdBloqueado.Value);
                // H-24: luego el lock del cliente (orden Crédito -> Cliente -> Venta, el de la baja y el del scoring de los cobros);
                // un cliente dado de baja no financia ventas nuevas.
                await AsegurarClienteActivoParaConfirmarAsync(id);
                await _context.Ventas
                    .Where(v => v.Id == id && !v.IsDeleted)
                    .ExecuteUpdateAsync(s => s.SetProperty(v => v.UpdatedAt, DateTime.UtcNow));
                await RefrescarVentaRastreadaTrasLockAsync(id);

                var venta = await CargarVentaCompleta(id);
                if (venta == null)
                {
                    _logger.LogWarning("ConfirmarVentaCreditoAsync venta {Id} no encontrada", id);
                    return false;
                }

                if (venta.CreditoId != creditoIdBloqueado)
                    throw new InvalidOperationException(
                        "El crédito de la venta cambió mientras se confirmaba. Reintentá la confirmación.");

                // FIN-ANT-P0: una venta ya confirmada/cerrada no se vuelve a confirmar (un reintento o un doble clic
                // no puede descontar stock, regenerar cuotas ni asentar un segundo anticipo).
                if (venta.Estado is EstadoVenta.Confirmada or EstadoVenta.Facturada
                    or EstadoVenta.Entregada or EstadoVenta.Cancelada)
                {
                    throw new InvalidOperationException(
                        $"No se puede confirmar la venta con crédito: ya está en estado {venta.Estado}.");
                }

                _logger.LogInformation(
                    "ConfirmarVentaCreditoAsync venta {Id} cargada. Estado:{Estado} TipoPago:{TipoPago} CreditoId:{CreditoId}",
                    id,
                    venta.Estado,
                    venta.TipoPago,
                    venta.CreditoId);

                if (venta.TipoPago != TipoPago.CreditoPersonal)
                    throw new InvalidOperationException("Esta venta no es de tipo Crédito Personal.");

                venta.AperturaCajaId = aperturaActiva.Id;

                _logger.LogInformation(
                    "ConfirmarVentaCreditoAsync venta {Id} CreditoId:{CreditoId}",
                    id,
                    venta.CreditoId);
                if (!venta.CreditoId.HasValue)
                    throw new InvalidOperationException("La venta no tiene un crédito asociado.");

                var credito = await _context.Creditos.ConCreditosEnDolares().FirstOrDefaultAsync(c => c.Id == venta.CreditoId.Value);
                _logger.LogInformation(
                    "ConfirmarVentaCreditoAsync venta {Id} credito encontrado:{Encontrado} Estado:{Estado}",
                    id,
                    credito != null,
                    credito?.Estado);
                if (credito == null)
                    throw new InvalidOperationException("Crédito no encontrado.");

                // Fase 4: un crédito en dólares solo se otorga con la compuerta abierta y con la cotización que el cliente aceptó todavía vigente.
                var esCreditoEnDolares = credito.Modalidad == ModalidadCredito.Dolares;
                // Fase 4.9: la venta que revisó quien confirma (pantalla de confirmación) es la que se confirma.
                ExigirConfirmacionEsperada(venta, credito);
                if (esCreditoEnDolares)
                    await AutorizarOtorgamientoEnDolaresAsync(credito, venta);
                // Fase 4.9 (D49-P1): venta pactada en USD: pacto vigente y financiación coherente con la venta (si no, se reconfigura).
                var anticipoPacto = await ExigirFinanciacionPactoUsdCoherenteAsync(venta, credito);
                // Recibir el anticipo en dólares billete es un cobro en dólares: mismas exigencias (compuerta y caja.movements) que el contado.
                if (anticipoPacto?.Billete is not null)
                    ExigirCobroEnDolaresDisponible();

                await AsegurarSnapshotLimiteCreditoAsync(venta);

                // No se revalida cupo acá: el cupo se reserva y se autoriza (si excede el límite)
                // desde la creación de la venta a crédito, y el crédito ya cuenta como "vigente"
                // desde entonces (docs/credito-fase-3-cuenta-disponible.md, sección F). Volver a
                // bloquear por cupo en este punto duplica -y contradice- el gate canónico de
                // ValidacionVentaService.ValidarConfirmacionVentaAsync, que explícitamente excluye
                // la categoría "Cupo" al confirmar (ValidarSinCupoAsync).

                // Permitir confirmar si el crédito está Configurado O si la venta tiene el flag
                if (credito.Estado != EstadoCredito.Configurado && !venta.FechaConfiguracionCredito.HasValue)
                    throw new InvalidOperationException(
                        $"El crédito debe estar en estado Configurado para confirmar. Estado actual: {credito.Estado}");

                // Si el crédito no está en Configurado pero la venta tiene el flag, corregir el estado
                if (credito.Estado != EstadoCredito.Configurado && venta.FechaConfiguracionCredito.HasValue)
                {
                    _logger.LogWarning(
                        "Corrigiendo estado de crédito {CreditoId} de {EstadoActual} a Configurado (flag presente en venta)",
                        credito.Id, credito.Estado);
                    credito.Estado = EstadoCredito.Configurado;
                }

                if (credito.TasaInteres < 0m)
                    throw new ConfiguracionFaltanteException(FaltaConfiguracion.RecargoGeneral,
                        "El recargo del crédito personal es negativo. " +
                        "Revisalo en Configuración → Créditos y mora → Crédito personal antes de confirmar la venta.");

                // CSR-ML4: mismo plan global que ya valida la cantidad de cuotas contra los
                // productos de la venta — se reutiliza para persistir las cuotas (abajo) sin
                // volver a consultar la configuración.
                var planCreditoVenta = await ValidarCuotasCreditoPersonalPorProductoAsync(venta, credito);

                // Validar stock antes de confirmar
                _validator.ValidarStock(venta);
                _validator.ValidarAutorizacion(venta);
                // D-02: referencias verificadas y toda razón de autorización vigente HOY (una autorización previa que no las
                // cubría no sirve).
                var validacionVigente = await _validacionVentaService.ValidarConfirmacionVentaAsync(id);
                // Un bloqueo vigente hoy que NO es solo documentación faltante (mora bloqueante, cliente no apto) no se levanta
                // con ninguna autorización previa ni excepción: se rechaza también en el servicio, para que ningún llamador
                // confirme un crédito que el cliente ya no puede recibir (el controller ya lo rechazaba). La documentación
                // faltante sigue resolviéndose en el controller (excepción documental al confirmar o ya registrada), que es
                // quien decide si corresponde; el servicio no la reinterpreta.
                var soloDocumentacionFaltante = validacionVigente.RequisitosPendientes.Count > 0
                    && validacionVigente.RequisitosPendientes.All(r => r.Tipo == TipoRequisitoPendiente.DocumentacionFaltante);
                if ((validacionVigente.NoViable || validacionVigente.PendienteRequisitos) && !soloDocumentacionFaltante)
                {
                    throw new InvalidOperationException(
                        $"No se puede confirmar la venta. {validacionVigente.MensajeResumen}");
                }

                ExigirAutorizacionDeReferencias(venta, validacionVigente);
                ExigirTodasLasRazonesAutorizadas(venta, validacionVigente);
                // Etapa 2 (E-04): el contrato se exige también en dólares (se emite donde C-12 está abierto, con texto provisorio mientras no se apruebe).
                await ValidarContratoCreditoPersonalGeneradoAsync(venta);

                await ValidarUnidadesYDescontarStockAsync(venta);

                // Generar las cuotas del crédito
                await GenerarCuotasCreditoAsync(credito, venta.Total, planCreditoVenta?.CuotasSinRecargo);

                // Marcar crédito como Generado
                credito.Estado = EstadoCredito.Generado;
                credito.FechaAprobacion = DateTime.UtcNow;

                await GenerarAlertasStockBajo(venta);

                MarcarVentaConfirmada(venta);

                _logger.LogInformation(
                    "ConfirmarVentaCreditoAsync venta {Id} antes de SaveChanges. Estado:{Estado}",
                    id,
                    venta.Estado);
                await _context.SaveChangesAsync();

                // Registrar anticipo en caja si lo hay (anticipo = total venta - monto financiado)
                var anticipo = venta.Total - credito.MontoAprobado;
                if (anticipo > 0)
                {
                    var usuario = _currentUserService.GetUsername();
                    // FIN-ANT-P0 (H-ANT-2): el anticipo es obligatorio. El servicio lanza si no hay caja abierta;
                    // además se verifica el resultado, de modo que una confirmación nunca termine sin su ingreso.
                    var movimientoAnticipo = await _cajaService.RegistrarMovimientoAnticipoAsync(
                        credito.Id,
                        credito.Numero,
                        anticipo,
                        usuario,
                        venta.Id);
                    if (movimientoAnticipo == null || movimientoAnticipo.Id <= 0)
                        throw new InvalidOperationException(
                            $"No se pudo registrar el anticipo de ${anticipo:N2} en caja; la venta no se confirmó.");
                    // D49-P1: en una venta pactada en USD el asiento debe ser ESTE anticipo, en ESTA caja (el registro reconoce uno previo de la venta),
                    // porque los billetes se reciben contra él.
                    if (anticipoPacto is not null && (movimientoAnticipo.AperturaCajaId != aperturaActiva.Id || movimientoAnticipo.Monto != anticipo
                        || movimientoAnticipo.ReferenciaId != credito.Id))
                        throw new InvalidOperationException(
                            "El anticipo registrado en caja no coincide con el de esta confirmación; la venta no se confirmó.");

                    // Fase 4.9 (D49-P1): anticipo en dólares billete, en la misma transacción y contra ese ingreso, a la cotización del pacto.
                    if (anticipoPacto?.Billete is { } billeteAnticipo)
                        await _cajaDolares!.RecibirAnticipoPactoAsync(
                            new Moneda.AnticipoBilletePacto(aperturaActiva.Id, venta.Id, credito.Id, movimientoAnticipo.Id, billeteAnticipo), usuario);
                }

                // Etapa 2 (C-12): los documentos de un crédito en dólares los decide el motor documental (solo donde C-12 está abierto).
                await EmitirDocumentosVentaConfirmadaAsync(venta);

                // Última comprobación antes de confirmar: si la cotización cambió durante la confirmación, se revierte todo.
                if (esCreditoEnDolares)
                    await ExigirCotizacionAceptadaVigenteAsync(credito);

                await transaction.CommitAsync();
                _logger.LogInformation("ConfirmarVentaCreditoAsync venta {Id} confirmada", id);

                _logger.LogInformation(
                    "Venta {VentaId} confirmada con crédito {CreditoId} generado ({Cuotas} cuotas)",
                    id, credito.Id, credito.CantidadCuotas);
                return true;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "ConfirmarVentaCreditoAsync error al confirmar venta con crédito {Id}", id);
                throw;
            }
        }

        /// <summary>
        /// Genera las cuotas del crédito según la configuración del plan: recargo TOTAL
        /// (no interés compuesto mensual) sobre el monto financiado, vía el cálculo
        /// canónico de <see cref="IFinancialCalculationService.SimularPlanCredito"/>. El
        /// monto financiado ya es neto de anticipo (<see cref="Credito.MontoAprobado"/>),
        /// así que se simula con anticipo 0 — SaldoAFinanciar da igual al monto financiado.
        /// </summary>
        /// <param name="cuotasSinRecargo">
        /// CSR-ML4: vector del plan global resuelto por el caller (<see cref="ValidarCuotasCreditoPersonalPorProductoAsync"/>),
        /// nunca recalculado acá. Se persiste tal cual en el vector devuelto por SimularPlanCredito —
        /// una vez creadas las cuotas, un cambio posterior de la configuración global no las afecta
        /// (no hay ningún camino que vuelva a leer la configuración para una cuota ya persistida).
        /// </param>
        private async Task GenerarCuotasCreditoAsync(
            Credito credito, decimal montoVenta, IReadOnlyList<int>? cuotasSinRecargo)
        {
            if (credito.Modalidad == ModalidadCredito.Dolares)
            {
                GenerarCuotasCreditoEnDolares(credito, cuotasSinRecargo);
                await Task.CompletedTask;
                return;
            }

            var montoFinanciado = credito.MontoAprobado > 0 ? credito.MontoAprobado : montoVenta;
            // PUN-ML7: fecha comercial única (antes DateTime.Today) para el fallback sin
            // Credito.FechaPrimeraCuota configurada.
            var fechaCuota = credito.FechaPrimeraCuota ?? _reloj.InicioDiaComercial.AddMonths(1);

            var plan = _financialService.SimularPlanCredito(
                montoFinanciado,
                0m,
                credito.CantidadCuotas,
                credito.TasaInteres,
                0m,
                fechaCuota,
                cuotasSinRecargo: cuotasSinRecargo);

            credito.MontoCuota = plan.CuotaEstimada;
            credito.TotalAPagar = plan.TotalAPagar;
            credito.SaldoPendiente = plan.MontoFinanciado;

            // Crear las cuotas a partir del vector exacto del plan (última absorbe el residuo)
            foreach (var item in plan.Cuotas)
            {
                var cuota = new Cuota
                {
                    CreditoId = credito.Id,
                    NumeroCuota = item.NumeroCuota,
                    MontoCapital = item.Capital,
                    MontoInteres = item.Interes,
                    MontoTotal = item.Total,
                    FechaVencimiento = fechaCuota,
                    Estado = EstadoCuota.Pendiente
                };
                _context.Cuotas.Add(cuota);
                fechaCuota = fechaCuota.AddMonths(1);
            }

            await Task.CompletedTask;
        }

        /// <summary>
        /// Cuotas de un crédito en dólares (fase 4, C-02): el plan sale del capital ya convertido UNA vez al otorgar (<see cref="Credito.MontoFinanciadoUsd"/>)
        /// con el mismo motor de siempre (<see cref="IFinancialCalculationService.SimularPlanCredito"/>, dos decimales, el residuo en la última cuota). La deuda vive
        /// en las columnas <c>*Usd</c>; las columnas en pesos guardan el equivalente CONGELADO a la cotización de origen y solo informan (no son deuda).
        /// </summary>
        private void GenerarCuotasCreditoEnDolares(Credito credito, IReadOnlyList<int>? cuotasSinRecargo)
        {
            var capitalUsd = credito.MontoFinanciadoUsd ?? throw new InvalidOperationException("El crédito en dólares no tiene capital financiado en dólares.");
            var cotizacion = credito.TipoCambioOrigen ?? throw new InvalidOperationException("El crédito en dólares no tiene cotización de origen.");
            var fechaCuota = credito.FechaPrimeraCuota ?? _reloj.InicioDiaComercial.AddMonths(1);

            var plan = _financialService.SimularPlanCredito(
                capitalUsd, 0m, credito.CantidadCuotas, credito.TasaInteres, 0m, fechaCuota, cuotasSinRecargo: cuotasSinRecargo);

            // 4.7: gastos financiados (ya convertidos UNA vez al otorgar, Credito.GastosAdministrativosUsd) como componente aparte; no se reconvierten.
            var gastosUsd = credito.GastosAdministrativosUsd ?? 0m;
            var cuotasPlan = Moneda.CreditoDolaresCalculador.PlanConGastos(
                plan.Cuotas.Select(c => (c.NumeroCuota, c.Capital, c.Interes)), gastosUsd);
            var totalPlanUsd = cuotasPlan.Sum(c => c.Total);

            credito.MontoCuota = Moneda.CreditoDolaresCalculador.ImporteEnPesos(cuotasPlan[0].Total, cotizacion);
            credito.TotalAPagar = Moneda.CreditoDolaresCalculador.ImporteEnPesos(totalPlanUsd, cotizacion);
            credito.SaldoPendienteUsd = plan.MontoFinanciado;

            foreach (var item in cuotasPlan)
            {
                var totalPesos = Moneda.CreditoDolaresCalculador.ImporteEnPesos(item.Total, cotizacion);
                var capitalPesos = Math.Min(totalPesos, Moneda.CreditoDolaresCalculador.ImporteEnPesos(item.Capital, cotizacion));
                _context.Cuotas.Add(new Cuota
                {
                    CreditoId = credito.Id,
                    NumeroCuota = item.NumeroCuota,
                    MontoCapitalUsd = item.Capital,
                    MontoInteresUsd = item.Interes,
                    MontoGastosUsd = gastosUsd > 0m ? item.Gastos : null,
                    MontoTotalUsd = item.Total,
                    MontoPagadoUsd = 0m,
                    MontoCapital = capitalPesos,
                    MontoInteres = totalPesos - capitalPesos,
                    MontoTotal = totalPesos,
                    FechaVencimiento = fechaCuota,
                    Estado = EstadoCuota.Pendiente
                });
                fechaCuota = fechaCuota.AddMonths(1);
            }
        }

        /// <summary>
        /// Última barrera antes de otorgar un crédito en dólares: la compuerta debe estar abierta (laboratorio, sin lectores pendientes, habilitado por
        /// un SuperAdmin), el cliente tiene que haber aceptado expresamente y la cotización que aceptó tiene que seguir vigente. Si cambió, no se otorga:
        /// hay que volver a configurar para que el cliente acepte la nueva (C-01 B). Nada se guardó todavía.
        /// </summary>
        private readonly IHabilitacionCreditosDolares? _habilitacionDolares;
        private readonly ICajaDolaresService? _cajaDolares;

        private async Task AutorizarOtorgamientoEnDolaresAsync(Credito credito, Venta venta)
        {
            if (_habilitacionDolares is null)
                throw new CreditoDolarizadoNoHabilitadoException(PermisosDolares.MotivoNoDisponible);

            // C-15 ajustada (fase 4.9): si quien configuró el crédito (con creditos.otorgardolarizado) dejó registrada su autorización, quien confirma
            // no necesita el permiso: alcanza con la habilitación global y del plan. Sin ningún registro (créditos configurados antes de esta regla)
            // se mantiene la regla anterior: el permiso lo necesita quien confirma. Un registro incompleto no se acepta.
            var camposAutorizacion = new[]
            {
                credito.AutorizacionDolaresPor, credito.AutorizacionDolaresUserId,
                credito.AutorizacionDolaresUtc?.ToString("O"), credito.AutorizacionDolaresHuella
            };
            var autorizacionRegistrada = camposAutorizacion.All(c => !string.IsNullOrWhiteSpace(c));
            if (!autorizacionRegistrada && camposAutorizacion.Any(c => !string.IsNullOrWhiteSpace(c)))
                throw new InvalidOperationException(MensajeAutorizacionDolaresInvalidada);

            var motivoHabilitacion = autorizacionRegistrada
                ? await _habilitacionDolares.MotivoHabilitacionSinPermisoAsync(credito.CantidadCuotas)
                : await _habilitacionDolares.MotivoParaOtorgarAsync(credito.CantidadCuotas);
            if (motivoHabilitacion is not null)
                throw new CreditoDolarizadoNoHabilitadoException(motivoHabilitacion);
            if (_compuertaDolares is null || _cotizacionesDolares is null)
                throw new CreditoDolarizadoNoHabilitadoException(PermisosDolares.MotivoNoDisponible);

            await _compuertaDolares.AutorizarAsync(OperacionCreditoDolares.Otorgar);

            // Ninguna carga manual de cotización se intercala hasta el commit (el bloqueo vive toda la transacción).
            await MonedaBloqueo.TomarAsync(_context, MonedaBloqueo.CargaManual);

            if (string.IsNullOrWhiteSpace(credito.AceptacionDolaresPor) || credito.AceptacionDolaresUtc is null)
                throw new InvalidOperationException("El crédito en dólares no tiene la aceptación expresa del cliente. Volvé a configurarlo.");

            await ExigirCotizacionAceptadaVigenteAsync(credito);

            // Lo autorizado tiene que ser lo que se confirma: importes, moneda, cotización, plan, cliente y demás condiciones financieras (con la
            // venta y el crédito ya bloqueados y las condiciones del plan leídas ahora). Si algo cambió, la autorización quedó invalidada.
            if (autorizacionRegistrada)
            {
                var planActual = await _habilitacionDolares.ObtenerCondicionesAsync(credito.CantidadCuotas);
                var huellaActual = VentaHuellaCondiciones.Calcular(venta, credito, planActual);
                if (!string.Equals(huellaActual, credito.AutorizacionDolaresHuella, StringComparison.Ordinal))
                {
                    _logger.LogWarning(
                        "Crédito en dólares {CreditoId} (venta {VentaId}): las condiciones cambiaron desde la autorización de {Usuario}; no se confirma",
                        credito.Id, venta.Id, credito.AutorizacionDolaresPor);
                    throw new InvalidOperationException(MensajeAutorizacionDolaresInvalidada);
                }
            }
        }

        private readonly ConfirmacionEsperada? _confirmacionEsperada;

        /// <summary>
        /// Fase 4.9: si la confirmación viene de la pantalla de confirmación de solo lectura, la huella de la venta (y su crédito) que vio quien
        /// confirma tiene que coincidir con la actual, leída después de los bloqueos. Si no, no se confirma nada.
        /// </summary>
        private void ExigirConfirmacionEsperada(Venta venta, Credito? credito)
        {
            if (string.IsNullOrWhiteSpace(_confirmacionEsperada?.HuellaVenta))
                return;
            if (!string.Equals(VentaHuellaCondiciones.Calcular(venta, credito, null), _confirmacionEsperada.HuellaVenta, StringComparison.Ordinal))
                throw new InvalidOperationException(ConfirmacionEsperada.MensajeVentaCambio);
        }

        /// <summary>Fase 4.9: huella de la venta y su crédito tal como se confirmarían (la muestra la pantalla de confirmación).</summary>
        public async Task<string?> CalcularHuellaConfirmacionAsync(int id)
        {
            var venta = await CargarVentaCompleta(id);
            return venta is null ? null : VentaHuellaCondiciones.Calcular(venta, venta.Credito, null);
        }

        /// <summary>Aviso anticipado de autorización en dólares invalidada (solo lectura; ver <see cref="IVentaService.MotivoAutorizacionDolaresInvalidadaAsync"/>).</summary>
        public async Task<string?> MotivoAutorizacionDolaresInvalidadaAsync(int id)
        {
            var venta = await CargarVentaCompleta(id);
            var credito = venta?.Credito;
            if (venta is null || credito is null || credito.Modalidad != ModalidadCredito.Dolares || _habilitacionDolares is null)
                return null;

            var camposAutorizacion = new[]
            {
                credito.AutorizacionDolaresPor, credito.AutorizacionDolaresUserId,
                credito.AutorizacionDolaresUtc?.ToString("O"), credito.AutorizacionDolaresHuella
            };
            if (camposAutorizacion.All(string.IsNullOrWhiteSpace))
                return null;
            if (camposAutorizacion.Any(string.IsNullOrWhiteSpace))
                return MensajeAutorizacionDolaresInvalidada;

            var planActual = await _habilitacionDolares.ObtenerCondicionesAsync(credito.CantidadCuotas);
            return string.Equals(VentaHuellaCondiciones.Calcular(venta, credito, planActual), credito.AutorizacionDolaresHuella, StringComparison.Ordinal)
                ? null
                : MensajeAutorizacionDolaresInvalidada;
        }

        internal const string MensajeAutorizacionDolaresInvalidada =
            "Las condiciones del crédito en dólares cambiaron desde que se autorizaron (importes, moneda, cotización, plan o cliente). " +
            "No se confirmó nada: alguien con el permiso para otorgar créditos en dólares tiene que volver a configurarlo.";

        /// <summary>La cotización que el cliente aceptó tiene que seguir siendo la vigente; se llama al empezar y otra vez justo antes del commit.</summary>
        private async Task ExigirCotizacionAceptadaVigenteAsync(Credito credito)
        {
            var vigente = await _cotizacionesDolares!.ObtenerAsync();
            if (vigente is null || vigente.Estado != EstadoCotizacionDolar.Vigente)
                throw new CreditoDolarizadoNoHabilitadoException(CompuertaCreditosDolarizados.MotivoSinCotizacionVigente);

            if (vigente.Id != credito.TipoCambioOrigenId || vigente.Compra != credito.TipoCambioOrigen)
                throw new CotizacionCambioDuranteOtorgamientoException(
                    // La aceptación es de un registro de cotización: uno nuevo con el mismo valor también pide aceptarla otra vez (el texto no dice «cambió de X a X»).
                    (vigente.Compra == credito.TipoCambioOrigen
                        ? $"Se registró una cotización del dólar nueva (con el mismo valor, {vigente.Compra:N4}) desde que el cliente aceptó el plan. "
                        : $"La cotización del dólar cambió de {credito.TipoCambioOrigen:N4} a {vigente.Compra:N4} desde que el cliente aceptó el plan. ") +
                    "Volvé a configurar el crédito para mostrarle la cotización nueva y registrar su aceptación.",
                    vigente.Compra, vigente.Id);
        }

        /// <summary>
        /// Cancelar la venta de un crédito en dólares: pasa por la compuerta con la operación «anular», que no depende de C-12, de la habilitación ni de
        /// la cotización (deshacer nunca queda bloqueado por lo que hace falta para otorgar). Las restricciones son EXACTAMENTE las de pesos (C-11 original):
        /// devoluciones vivas, anticipo cobrado y pagos aplicados rechazan la cancelación (no hay reverso aprobado) y esas guardias ya ven los cobros en dólares;
        /// un crédito otorgado sin ningún cobro no tiene nada que revertir en dólares, así que no necesita una definición financiera nueva.
        /// </summary>
        private async Task PrepararCancelacionCreditoAsync(Credito credito)
        {
            if (credito.Modalidad != ModalidadCredito.Dolares)
                return;

            if (credito.Estado == EstadoCredito.Cancelado)
                return;

            if (_compuertaDolares is null)
                throw new CreditoDolarizadoNoHabilitadoException(PermisosDolares.MotivoNoDisponible);

            await _compuertaDolares.AutorizarAsync(OperacionCreditoDolares.Anular);
        }

        public async Task AsociarCreditoAVentaAsync(int ventaId, int creditoId)
        {
            var venta = await _context.Ventas
                .FirstOrDefaultAsync(v => v.Id == ventaId && !v.IsDeleted);
            if (venta == null)
                throw new InvalidOperationException(VentaConstants.ErrorMessages.VENTA_NO_ENCONTRADA);

            if (!venta.ClienteId.HasValue)
                throw new InvalidOperationException("El crédito requiere un cliente registrado.");

            venta.CreditoId = creditoId;
            await _context.SaveChangesAsync();
        }

        public async Task<bool> PrepararVentaDesdeCotizacionAsync(int id)
        {
            var venta = await _context.Ventas
                .FirstOrDefaultAsync(v => v.Id == id && !v.IsDeleted);

            if (venta == null)
                return false;

            if (venta.Estado != EstadoVenta.Cotizacion)
            {
                throw new InvalidOperationException(
                    $"Esta venta no necesita prepararse. Estado actual: {venta.Estado.GetDisplayName()}.");
            }

            venta.Estado = EstadoVenta.Presupuesto;
            venta.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            _logger.LogInformation("Venta {Id} preparada desde cotización", id);
            return true;
        }

        public Task<bool> CancelarVentaAsync(int id, string motivo) =>
            CancelarVentaCoreAsync(id, motivo, esElegible: null, limiteActividadUtc: null);

        /// <summary>
        /// H2-C2: vencimiento por falta de movimiento. Decide la regla única (<see cref="VencimientoCreditoRegla"/>), primero sin locks
        /// y de nuevo con los locks tomados (orden Crédito → Venta): lo que una operación real ganó entre una lectura y otra (configurar,
        /// confirmar, cobrar el anticipo, editar) ya no se vence. La venta a crédito vigente se cancela EXACTAMENTE como la baja manual
        /// (mismas guardias, misma liberación de cupo); el crédito que ya no usa ninguna venta se libera solo. Idempotente: un crédito ya
        /// liberado deja de estar en la población y vuelve con Vencido = false.
        /// </summary>
        public async Task<VencimientoCreditoResultado> VencerCreditoSinActividadAsync(int creditoId, DateTime ahoraUtc, int plazoDias)
        {
            if (plazoDias < 1)
                throw new ArgumentOutOfRangeException(nameof(plazoDias), plazoDias, "El plazo de vencimiento debe ser de al menos un día.");

            var previa = (await VencimientoCreditoRegla.EvaluarAsync(_context, ahoraUtc, plazoDias, creditoId)).SingleOrDefault();
            if (previa is null)
                return VencimientoCreditoResultado.Omitido(creditoId, null, NoReservaCupo);
            if (previa.Resultado != ResultadoVencimientoCredito.Venceria)
                return VencimientoCreditoResultado.Omitido(creditoId, previa.VentaId, previa.Motivo);

            return previa.Caso is CasoVencimientoCredito.BorradorSinPlan or CasoVencimientoCredito.PlanSinContrato
                ? await VencerVentaSinActividadAsync(previa, ahoraUtc, plazoDias)
                : await LiberarCreditoSinVentaVigenteAsync(previa, ahoraUtc, plazoDias);
        }

        private const string NoReservaCupo = "el crédito ya no reserva cupo sin confirmar";
        private const string CambioMientrasSeRevisaba = "la venta tuvo movimiento o cambió de paso mientras se revisaba";

        private async Task<VencimientoCreditoResultado> VencerVentaSinActividadAsync(
            EvaluacionVencimientoCredito previa, DateTime ahoraUtc, int plazoDias)
        {
            var ventaId = previa.VentaId!.Value;
            string? descarte = null;

            var cancelada = await CancelarVentaCoreAsync(ventaId, VencimientoSinActividadTexto.MotivoVenta(plazoDias), async venta =>
            {
                // Con los locks tomados: misma regla, sobre lo que ya nadie puede cambiar. La actividad propia de la venta ya la verificó
                // el UPDATE del lock (que la acaba de sellar); acá cuentan la del crédito y las operaciones reales.
                var bajoLock = (await VencimientoCreditoRegla.EvaluarAsync(
                    _context, ahoraUtc, plazoDias, previa.CreditoId, actividadVerificadaVentaId: venta.Id)).SingleOrDefault();
                if (bajoLock is null || venta.CreditoId != previa.CreditoId)
                {
                    descarte = NoReservaCupo;
                    return false;
                }
                if (bajoLock.Resultado != ResultadoVencimientoCredito.Venceria || bajoLock.VentaId != venta.Id
                    || bajoLock.Caso is not (CasoVencimientoCredito.BorradorSinPlan or CasoVencimientoCredito.PlanSinContrato))
                {
                    descarte = bajoLock.Resultado == ResultadoVencimientoCredito.Venceria ? CambioMientrasSeRevisaba : bajoLock.Motivo;
                    return false;
                }

                AuditarVencimiento(previa, plazoDias, $"Venta:{venta.Id}");
                return true;
            }, ahoraUtc.AddDays(-plazoDias),
            motivoCredito: VencimientoSinActividadTexto.MotivoCredito(plazoDias, $"venció la venta {previa.VentaNumero}"));

            return cancelada
                ? new VencimientoCreditoResultado(true, previa.CreditoId, ventaId, true, null)
                : VencimientoCreditoResultado.Omitido(previa.CreditoId, ventaId, descarte ?? CambioMientrasSeRevisaba);
        }

        /// <summary>
        /// Crédito sin confirmar que ya no usa ninguna venta vigente: la venta se canceló, se eliminó o pasó a otra forma de pago. Con
        /// la venta todavía en la base se libera bajo el lock Crédito → Venta, con la misma liberación del cambio de medio (#431), y se
        /// cierra su autorización pendiente. Con la venta eliminada solo queda el crédito: se cancela bajo su lock, con la misma
        /// compuerta de dólares, y se audita «LiberarCredito».
        /// </summary>
        private async Task<VencimientoCreditoResultado> LiberarCreditoSinVentaVigenteAsync(
            EvaluacionVencimientoCredito previa, DateTime ahoraUtc, int plazoDias)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                await CreditoConcurrencia.BloquearAsync(_context, previa.CreditoId);

                var ventaId = previa.VentaId!.Value;
                if (previa.Caso != CasoVencimientoCredito.VentaEliminada
                    && await VentaConcurrencia.BloquearYObtenerEstadoAsync(_context, ventaId) == null)
                    return VencimientoCreditoResultado.Omitido(previa.CreditoId, ventaId, CambioMientrasSeRevisaba);

                var bajoLock = (await VencimientoCreditoRegla.EvaluarAsync(_context, ahoraUtc, plazoDias, previa.CreditoId)).SingleOrDefault();
                if (bajoLock is null)
                    return VencimientoCreditoResultado.Omitido(previa.CreditoId, previa.VentaId, NoReservaCupo);
                if (bajoLock.Resultado != ResultadoVencimientoCredito.Venceria || bajoLock.Caso != previa.Caso || bajoLock.VentaId != previa.VentaId)
                    return VencimientoCreditoResultado.Omitido(previa.CreditoId, previa.VentaId,
                        bajoLock.Resultado == ResultadoVencimientoCredito.Venceria ? CambioMientrasSeRevisaba : bajoLock.Motivo);

                var causa = previa.Caso switch
                {
                    CasoVencimientoCredito.VentaCancelada => $"la venta {previa.VentaNumero} ya estaba cancelada",
                    CasoVencimientoCredito.VentaConOtroMedio => $"la venta {previa.VentaNumero} ya no era a crédito",
                    _ => $"la venta {previa.VentaNumero} se había eliminado"
                };
                var motivo = VencimientoSinActividadTexto.MotivoCredito(plazoDias, causa);

                if (previa.Caso == CasoVencimientoCredito.VentaEliminada)
                {
                    var credito = await _context.Creditos
                        .ConCreditosEnDolares()
                        .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted))
                        .FirstAsync(c => c.Id == previa.CreditoId && !c.IsDeleted);
                    if (!VentaPactoUsdSaveGuard.CreditoConfigurable(credito.Estado))
                        return VencimientoCreditoResultado.Omitido(previa.CreditoId, previa.VentaId, NoReservaCupo);

                    var estadoPrevio = credito.Estado;
                    var saldo = credito.SaldoPendiente;
                    await PrepararCancelacionCreditoAsync(credito);
                    CancelarCreditoAsociadoAVenta(credito, motivo);
                    _auditoria?.AgregarEvento("Ventas", "LiberarCredito", $"Credito:{credito.Id}",
                        $"VentaEliminada={previa.VentaId}; Numero={previa.VentaNumero}; Credito={credito.Id}; Resultado=liberado; " +
                        $"EstadoPrevio={estadoPrevio}; Saldo={saldo.ToString("0.00", CultureInfo.InvariantCulture)}; Motivo={motivo}");
                    AuditarVencimiento(previa, plazoDias, $"Credito:{credito.Id}");
                }
                else
                {
                    await RefrescarVentaRastreadaTrasLockAsync(ventaId);
                    var venta = await _context.Ventas.FirstAsync(v => v.Id == ventaId);
                    if (venta.CreditoId != previa.CreditoId)
                        return VencimientoCreditoResultado.Omitido(previa.CreditoId, previa.VentaId, NoReservaCupo);

                    // Las guardias del cambio de medio; la regla ya lo excluyó, esto es defensa en profundidad con los locks tomados.
                    const string accion = "liberar el crédito de";
                    await AsegurarSinAnticipoCobradoParaCancelarAsync(venta, accion);
                    await AsegurarSinPagosAplicadosParaCancelarAsync(venta, accion);
                    if (!await LiberarCreditoSinConfirmarAsync(venta, motivo))
                        return VencimientoCreditoResultado.Omitido(previa.CreditoId, previa.VentaId, "el crédito ya está confirmado");

                    CerrarAutorizacionPendiente(venta, "venció sin actividad el crédito que la venta ya no usaba");
                    // Una venta que pasó a otro medio antes de #431 pudo quedar en «Falta el plan de crédito»: sin el crédito, vuelve a ser
                    // una venta común (si no, no se podría confirmar, eliminar ni destrabar editándola). La cancelada no cambia.
                    QuedaComoVentaSinCredito(venta);
                    AuditarVencimiento(previa, plazoDias, $"Venta:{venta.Id}");
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                _logger.LogInformation("Crédito {CreditoId} liberado por vencimiento sin actividad ({Caso})", previa.CreditoId, previa.Caso);
                return new VencimientoCreditoResultado(true, previa.CreditoId, previa.VentaId, false, null);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogWarning(ex, "No se liberó el crédito {CreditoId} por vencimiento sin actividad", previa.CreditoId);
                if (VentaConcurrencia.EsCarreraConOtraOperacion(ex))
                    throw new InvalidOperationException(VentaConcurrencia.MensajeOperacionSimultanea);
                throw;
            }
        }

        /// <summary>Evento propio del vencimiento (además de CancelarVenta / LiberarCredito), en la misma transacción.</summary>
        private void AuditarVencimiento(EvaluacionVencimientoCredito evaluacion, int plazoDias, string entidad)
        {
            var cupo = evaluacion.EnDolares
                ? $"US$ {(evaluacion.CupoDolares ?? 0m).ToString("0.00", CultureInfo.InvariantCulture)}"
                : evaluacion.CupoPesos.ToString("0.00", CultureInfo.InvariantCulture);
            _auditoria?.AgregarEvento("Ventas", "VencimientoSinActividad", entidad,
                $"Caso={evaluacion.Caso}; Credito={evaluacion.CreditoId}; Venta={evaluacion.VentaId?.ToString(CultureInfo.InvariantCulture) ?? "-"}" +
                $"{(evaluacion.VentaNumero is { } numero ? $" ({numero})" : "")}; Plazo={plazoDias} días; " +
                $"UltimaActividad={evaluacion.UltimaActividadUtc.ToString("O", CultureInfo.InvariantCulture)}; DiasSinActividad={evaluacion.DiasSinActividad}; " +
                $"CupoLiberado={cupo}; AutorizacionCerrada={(evaluacion.CierraAutorizacion ? "si" : "no")}; Usuario={_currentUserService.GetUsername()}");
        }

        private async Task<bool> CancelarVentaCoreAsync(
            int id, string motivo, Func<Venta, Task<bool>>? esElegible, DateTime? limiteActividadUtc, string? motivoCredito = null)
        {
            await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_context);

            ValidarLongitudMotivo(motivo, MaxLongitudMotivoCancelacion);

            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                // QA-FIN-CONC-P0: lock del CRÉDITO antes que el de la venta (orden Crédito → Venta, el mismo
                // que sigue el pago). Es el recurso compartido con RegistrarPagoCuotaAsync/PagarCuotasAsync:
                // mientras esta transacción lo retiene ningún pago puede confirmar, y un pago ya en vuelo
                // se espera aquí a que commitee, de modo que la guardia de abajo lo ve. El CreditoId se lee
                // sin lock; se re-verifica contra la venta ya bloqueada.
                var creditoIdBloqueado = await _context.Ventas
                    .AsNoTracking()
                    .Where(v => v.Id == id && !v.IsDeleted)
                    .Select(v => v.CreditoId)
                    .FirstOrDefaultAsync();
                if (creditoIdBloqueado.HasValue)
                    await CreditoConcurrencia.BloquearAsync(_context, creditoIdBloqueado.Value);

                // Toma el lock de fila de la venta antes de leerla: dos cancelaciones simultáneas
                // se serializan y la segunda ve el estado ya confirmado (no duplica stock ni caja).
                var reclamables = _context.Ventas
                    .Where(v => v.Id == id && !v.IsDeleted && v.Estado != EstadoVenta.Cancelada);
                if (limiteActividadUtc.HasValue)
                {
                    // H2-C2: vencimiento sin actividad. Paso de la venta (sin plan, o con plan y sin contrato) y antigüedad de su
                    // movimiento y de su autorización se verifican en el mismo UPDATE que toma el lock: una edición, configuración o
                    // autorización concurrente (que sella UpdatedAt) lo descarta.
                    var limite = limiteActividadUtc.Value;
                    reclamables = reclamables.Where(v =>
                        (v.Estado == EstadoVenta.PendienteFinanciacion || v.Estado == EstadoVenta.Presupuesto)
                        && (v.UpdatedAt ?? v.CreatedAt) <= limite
                        && (v.FechaSolicitudAutorizacion == null || v.FechaSolicitudAutorizacion <= limite)
                        && (v.FechaAutorizacion == null || v.FechaAutorizacion <= limite));
                }

                var reclamada = await reclamables
                    .ExecuteUpdateAsync(s => s.SetProperty(v => v.UpdatedAt, DateTime.UtcNow));
                if (limiteActividadUtc.HasValue && reclamada == 0)
                    return false;
                await RefrescarVentaRastreadaTrasLockAsync(id);

                var venta = await CargarVentaCompleta(id);
                if (venta == null)
                    return false;

                // H2-C2: con los locks ya tomados, la cancelación condicionada (vencimiento de borradores) se aborta
                // sin efectos si la venta dejó de cumplir la condición. El rollback deshace el UPDATE del lock.
                if (esElegible != null && !await esElegible(venta))
                    return false;

                _validator.ValidarNoEstaCancelada(venta);
                if (reclamada == 0)
                    throw new InvalidOperationException(VentaConstants.ErrorMessages.VENTA_YA_CANCELADA);

                if (venta.CreditoId != creditoIdBloqueado)
                    throw new InvalidOperationException(
                        "El crédito de la venta cambió mientras se cancelaba. Reintentá la cancelación.");

                // FIN-DEV-P0 (H-DEV-2): con la fila de la venta ya bloqueada (UPDATE de arriba) ninguna devolución
                // puede crearse ni completarse en paralelo (comparten ese lock), así que esta lectura es exacta.
                // Se rechaza ANTES de devolver stock, anular facturas o asentar contramovimientos.
                await AsegurarSinDevolucionesVivasParaCancelarAsync(venta);

                // FIN-ANT-P0 (H-ANT-1): un anticipo cobrado no se revierte solo; se rechaza antes de tocar nada.
                await AsegurarSinAnticipoCobradoParaCancelarAsync(venta);

                // Con el crédito bloqueado esta guardia es exacta (ya no es TOCTOU).
                await AsegurarSinPagosAplicadosParaCancelarAsync(venta);

                var estadoOriginal = venta.Estado;
                var stockDevueltoPorMercadoLibre = false;

                if (venta.Estado == EstadoVenta.Confirmada || venta.Estado == EstadoVenta.Facturada)
                {
                    // P13: si Mercado Libre ya reingresó el stock de la orden, la venta se cancela sin volver a sumarlo.
                    stockDevueltoPorMercadoLibre = await MercadoLibreStockDevuelto.ExisteAsync(_context, venta);
                    if (!stockDevueltoPorMercadoLibre)
                        await DevolverStock(venta, motivo);
                    await RevertirUnidadesVentaAsync(venta, motivo);
                }

                if (venta.TipoPago == TipoPago.CreditoPersonal)
                {
                    // Si la venta fue confirmada, restaurar el crédito
                    if (venta.Estado == EstadoVenta.Confirmada || venta.Estado == EstadoVenta.Facturada)
                    {
                        await RestaurarCreditoPersonall(venta);
                    }
                    else
                    {
                        // Si la venta nunca fue confirmada, el crédito reservado se cancela con el motivo real.
                        await LimpiarDatosCreditoVentaAsync(venta, motivoCredito ?? $"Cancelado: se canceló la venta {venta.Numero}");
                    }
                }
                else if (!await LiberarCreditoSinConfirmarAsync(venta, $"Liberado: se canceló la venta {venta.Numero}"))
                {
                    _logger.LogWarning(
                        "La venta {VentaId} se cancela con otro medio de pago y su crédito {CreditoId} ya está confirmado: el crédito no se toca.",
                        venta.Id, venta.CreditoId);
                }

                CerrarAutorizacionPendiente(venta, "se canceló la venta");

                DesvincularUnidadesDeDetallesCancelados(venta);

                if (venta.Estado == EstadoVenta.Facturada)
                {
                    var factura = await _context.Facturas
                        .FirstOrDefaultAsync(f => f.VentaId == venta.Id && !f.IsDeleted && !f.Anulada);

                    if (factura != null)
                    {
                        // El motivo se copia a la factura con un prefijo: se recorta para no pasar el límite de su columna.
                        var motivoFactura = $"Venta cancelada: {motivo.Trim()}";
                        MarcarFacturaAnulada(factura, motivoFactura.Length > MaxLongitudMotivoAnulacionFactura
                            ? motivoFactura[..MaxLongitudMotivoAnulacionFactura]
                            : motivoFactura);
                    }
                    else
                        _logger.LogWarning("Venta {Id} está Facturada pero no tiene factura activa al cancelar.", id);
                }

                venta.Estado = EstadoVenta.Cancelada;
                venta.FechaCancelacion = DateTime.UtcNow;
                venta.MotivoCancelacion = motivo;

                // SEG-BAJA: el evento viaja en el mismo SaveChanges/transacción que la cancelación.
                _auditoria?.AgregarEvento("Ventas", "CancelarVenta", $"Venta:{venta.Id}",
                    $"Numero={venta.Numero}; EstadoPrevio={estadoOriginal}; Usuario={_currentUserService.GetUsername()}; " +
                    (stockDevueltoPorMercadoLibre ? "Stock=ya reingresado por Mercado Libre, no se suma otra vez; " : "") +
                    $"Motivo={Recortar(motivo, 500)}");

                // Defensa en profundidad: se repite la guardia inmediatamente antes de persistir (consulta
                // sin tracking: ve la base, no el change tracker). Con el lock del crédito no debería
                // cambiar nada; si algún escritor ajeno al lock introdujo un pago, no se cancela.
                await AsegurarSinPagosAplicadosParaCancelarAsync(venta);
                await AsegurarSinAnticipoCobradoParaCancelarAsync(venta);

                // Una venta cancelada no se entrega: el envío asociado deja de figurar como pendiente.
                var envioAsociado = await _context.VentaEnvios
                    .FirstOrDefaultAsync(e => e.VentaId == venta.Id && !e.IsDeleted);
                if (envioAsociado != null
                    && envioAsociado.Estado != EstadoEnvio.Entregado
                    && envioAsociado.Estado != EstadoEnvio.Cancelado)
                {
                    envioAsociado.Estado = EstadoEnvio.Cancelado;
                    envioAsociado.UpdatedAt = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();

                // Sin confirmar no se descontó stock ni se marcó ninguna unidad, salvo en una venta convertida desde una cotización con la
                // regla anterior: su unidad quedó Vendida y vuelve a stock (el stock agregado no se toca). Va después de las líneas, como al eliminar.
                if (EstaSinConfirmar(estadoOriginal))
                    await DevolverUnidadesMarcadasAntesDeConfirmarAsync(venta.Id, motivo, "CancelacionVenta");

                // Crear contramovimiento de caja para ventas que tuvieron ingreso inmediato
                if (estadoOriginal == EstadoVenta.Confirmada || estadoOriginal == EstadoVenta.Facturada)
                {
                    var usuario = _currentUserService.GetUsername();
                    // H4-E2: la nota de crédito canjeada recupera su saldo (idempotente por venta).
                    if (venta.TipoPago == TipoPago.NotaCredito)
                        await NotaCreditoCanje.RevertirAsync(_context, venta, motivo, usuario, _auditoria);
                    await _cajaService.RegistrarContramovimientoVentaAsync(
                        venta.Id,
                        venta.Numero,
                        motivo,
                        usuario);
                }

                await transaction.CommitAsync();

                _logger.LogInformation("Venta {Id} cancelada. Motivo: {Motivo}", id, motivo);
                return true;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Error al cancelar venta {Id}", id);
                // Una carrera técnica con otra operación sobre la venta no llega al usuario con el texto del motor (en inglés).
                if (VentaConcurrencia.EsCarreraConOtraOperacion(ex))
                    throw new InvalidOperationException(VentaConcurrencia.MensajeOperacionSimultanea);
                throw;
            }
        }

        /// <summary>
        /// Regla comercial FIN-DEV-P0: una venta con devoluciones Pendiente, EnRevision, Aprobada o Completada no
        /// puede cancelarse (la devolución ya movió, o va a mover, stock y dinero; cancelar los duplicaría).
        /// Las Rechazadas y Canceladas son históricas: nunca generan efectos de stock ni de caja (Completar exige
        /// Aprobada; Rechazar anula su nota de crédito). Consulta explícita sin soft-deleted y sin tracking.
        /// </summary>
        private async Task AsegurarSinDevolucionesVivasParaCancelarAsync(Venta venta)
        {
            var vivas = await _context.Devoluciones
                .AsNoTracking()
                .Where(d => d.VentaId == venta.Id && !d.IsDeleted
                            && (d.Estado == EstadoDevolucion.Pendiente
                                || d.Estado == EstadoDevolucion.EnRevision
                                || d.Estado == EstadoDevolucion.Aprobada
                                || d.Estado == EstadoDevolucion.Completada))
                .OrderBy(d => d.Id)
                .Select(d => new { d.NumeroDevolucion, d.Estado })
                .ToListAsync();

            if (vivas.Count == 0)
                return;

            var detalle = string.Join(", ", vivas.Select(d => $"{d.NumeroDevolucion} ({d.Estado})"));
            throw new InvalidOperationException(
                $"No se puede cancelar la venta {venta.Numero}: tiene devoluciones registradas ({detalle}). " +
                "Una venta con devoluciones pendientes, aprobadas o completadas no puede cancelarse; " +
                "rechazá o cancelá las devoluciones que aún no se completaron.");
        }

        /// <summary>
        /// Regla comercial FIN-ANT-P0 (H-ANT-1): una venta con un anticipo efectivamente cobrado NO se cancela
        /// automáticamente; requiere un procedimiento separado de devolución auditada (no implementado).
        /// Vínculos que se reconocen, siempre sobre ingresos vigentes de concepto AnticipoCredito:
        ///  - anticipos nuevos: <c>MovimientoCaja.VentaId == venta.Id</c>;
        ///  - anticipos históricos (<c>VentaId == null</c>): <c>ReferenciaId</c> es el CRÉDITO (campo polimórfico).
        ///    Como <c>Venta.CreditoId</c> no es único, si otra venta no cancelada comparte el crédito la asociación
        ///    es ambigua: no se atribuye al azar, se rechaza (fail-closed) con un mensaje que lo indica.
        /// Acreditaciones Rechazado/Anulado/Revertido no cuentan como cobradas. Consultas sin tracking.
        /// </summary>
        private async Task AsegurarSinAnticipoCobradoParaCancelarAsync(Venta venta, string accion = "cancelar")
        {
            var anticipos = _context.MovimientosCaja
                .AsNoTracking()
                .Where(m => !m.IsDeleted
                            && m.Tipo == TipoMovimientoCaja.Ingreso
                            && m.Concepto == ConceptoMovimientoCaja.AnticipoCredito
                            && m.EstadoAcreditacion != EstadoAcreditacionMovimientoCaja.Rechazado
                            && m.EstadoAcreditacion != EstadoAcreditacionMovimientoCaja.Anulado
                            && m.EstadoAcreditacion != EstadoAcreditacionMovimientoCaja.Revertido);

            var montoDirecto = (await anticipos
                .Where(m => m.VentaId == venta.Id)
                .Select(m => (decimal?)m.Monto)
                .ToListAsync()).Sum() ?? 0m;

            var montoHistorico = 0m;
            var ambiguo = false;
            if (venta.CreditoId.HasValue)
            {
                var creditoId = venta.CreditoId.Value;
                montoHistorico = (await anticipos
                    .Where(m => m.VentaId == null && m.ReferenciaId == creditoId)
                    .Select(m => (decimal?)m.Monto)
                    .ToListAsync()).Sum() ?? 0m;

                if (montoHistorico > 0m)
                {
                    ambiguo = await _context.Ventas
                        .AsNoTracking()
                        .AnyAsync(v => v.CreditoId == creditoId && v.Id != venta.Id && !v.IsDeleted
                                       && v.Estado != EstadoVenta.Cancelada);
                }
            }

            if (montoDirecto <= 0m && montoHistorico <= 0m)
                return;

            _logger.LogWarning(
                "No se puede {Accion} la venta {VentaId}: tiene un anticipo cobrado (directo ${Directo:N2}, histórico ${Historico:N2}, ambiguo {Ambiguo}); requiere devolución auditada.",
                accion, venta.Id, montoDirecto, montoHistorico, ambiguo);

            var total = montoDirecto + montoHistorico;
            throw new InvalidOperationException(
                ambiguo
                    ? $"No se puede {accion} la venta {venta.Numero}: el crédito asociado tiene un anticipo cobrado de ${total:N2} " +
                      "que no puede atribuirse con certeza a una sola venta. Requiere un procedimiento separado de devolución auditada (no disponible todavía)."
                    : $"No se puede {accion} la venta {venta.Numero}: tiene un anticipo cobrado de ${total:N2}. " +
                      "Requiere un procedimiento separado de devolución auditada del anticipo (no disponible todavía).");
        }

        /// <summary>
        /// Una venta financiada con pagos aplicados solo puede cancelarse mediante una reversión
        /// auditada de esos pagos (no implementada). Mientras tanto la cancelación se rechaza
        /// ANTES de escribir cualquier cosa. Detecta pagos por tres vías independientes: ledger
        /// de PagosCuota vigente, cuotas con importe imputado (legado sin ledger) y cobros de
        /// cuota en caja referenciados a cuotas del crédito.
        /// </summary>
        private async Task AsegurarSinPagosAplicadosParaCancelarAsync(Venta venta, string accion = "cancelar")
        {
            if (!venta.CreditoId.HasValue)
                return;

            var creditoId = venta.CreditoId.Value;

            // Fase 4: con ConCreditosEnDolares se ven también los cobros de un crédito en dólares (sin esto la guardia los pasaría por alto).
            var cuotasConPago = await _context.Cuotas
                .ConCreditosEnDolares()
                .AsNoTracking()
                .Where(c => c.CreditoId == creditoId && !c.IsDeleted
                    && (c.MontoPagado > 0m
                        || (c.MontoPagadoUsd ?? 0m) > 0m
                        || c.Estado == EstadoCuota.Pagada
                        || c.Estado == EstadoCuota.Parcial))
                .AnyAsync();

            var pagosEnLedger = cuotasConPago || await _context.PagosCuota
                .ConCreditosEnDolares()
                .AsNoTracking()
                .AnyAsync(p => !p.IsDeleted
                    && p.Estado == EstadoPagoCuota.Aplicado
                    && p.Cuota.CreditoId == creditoId);

            var cobrosEnCaja = pagosEnLedger || await _context.MovimientosCaja
                .AsNoTracking()
                .AnyAsync(m => !m.IsDeleted
                    && m.Tipo == TipoMovimientoCaja.Ingreso
                    && m.Concepto == ConceptoMovimientoCaja.CobroCuota
                    && m.ReferenciaId != null
                    && _context.Cuotas.ConCreditosEnDolares().Any(c => c.Id == m.ReferenciaId && c.CreditoId == creditoId));

            if (!cobrosEnCaja)
                return;

            _logger.LogWarning(
                "No se puede {Accion} la venta {VentaId}: el crédito {CreditoId} tiene pagos aplicados y no existe reversión auditada.",
                accion, venta.Id, creditoId);

            throw new InvalidOperationException(
                $"No se puede {accion} la venta: el crédito asociado tiene pagos aplicados. " +
                "Requiere una reversión auditada de los pagos (no disponible todavía).");
        }

        /// <summary>
        /// FIN-FACT-P0 (H-FACT-1). Factura, cambio de estado de la venta e ingreso de caja de respaldo son UNA sola
        /// unidad atómica, bajo los locks de la venta y de la apertura. Antes, el <c>SaveChanges</c> de la factura
        /// commiteaba sin transacción ni lock y el ingreso de respaldo se asentaba después: una cancelación en esa
        /// ventana no encontraba ingreso que contra-asentar y el ingreso posterior quedaba huérfano sobre una venta
        /// Cancelada. Orden de locks (el mismo que la cancelación): Crédito → Venta → Apertura.
        ///
        /// FIN-FACT-HARDENING-P0. La operación es atómica también frente a un llamador que captura la excepción y sigue:
        ///  - sin transacción ambiental abre y confirma la propia (y la revierte si falla);
        ///  - con transacción ambiental NO la confirma ni la revierte: abre un SAVEPOINT propio y, si falla, revierte
        ///    SOLO hasta él (factura, estado e ingreso parcial desaparecen; lo que el llamador hizo antes sigue en su
        ///    transacción). Así el llamador no puede confirmar una factura sin su asiento financiero. Si el proveedor no
        ///    soporta savepoints no hay forma segura de deshacer parcialmente: se propaga la excepción y el llamador
        ///    debe abortar su transacción completa.
        /// En ambos casos el change tracker se devuelve al estado coherente con la base (ver <see cref="RastreoRevertible"/>).
        /// </summary>
        public async Task<bool> FacturarVentaAsync(int id, FacturaViewModel facturaViewModel)
        {
            // Antes de abrir transacción, locks o tocar caja: solo A/B/C emiten una factura nueva.
            TipoFacturaEmision.Validar(facturaViewModel.Tipo);

            var ambiental = _context.Database.CurrentTransaction;
            var propia = ambiental == null;
            await using var transaction = propia ? await _context.Database.BeginTransactionAsync() : null;

            Func<Task>? revertirAlPuntoPrevio = null;
            if (!propia)
            {
                revertirAlPuntoPrevio = await CrearPuntoDeReversionAsync(ambiental!);
                if (revertirAlPuntoPrevio == null)
                    throw new InvalidOperationException(
                        "No se puede facturar dentro de una transacción externa que no admite savepoints: " +
                        "un fallo parcial dejaría una factura sin su asiento financiero.");
            }

            using var rastreo = new RastreoRevertible(_context);
            try
            {
                var resultado = await FacturarVentaBajoLocksAsync(id, facturaViewModel);
                if (transaction != null)
                    await transaction.CommitAsync();
                return resultado;
            }
            catch (Exception original)
            {
                bool baseRevertida = false;
                try
                {
                    if (transaction != null)
                    {
                        await transaction.RollbackAsync();
                        baseRevertida = true;
                    }
                    else if (revertirAlPuntoPrevio != null)
                    {
                        await revertirAlPuntoPrevio();
                        baseRevertida = true;
                    }
                }
                catch (Exception rollbackEx)
                {
                    // La transacción ya está inutilizada (p. ej. víctima de deadlock): manda la excepción original.
                    _logger.LogError(rollbackEx, "No se pudo revertir la facturación de la venta {Id} tras {Error}", id, original.Message);
                }

                // Solo si la base volvió al estado previo se alinea el tracker (la recarga lee ese estado).
                if (baseRevertida)
                    await rastreo.RestaurarAsync();
                throw;
            }
        }

        /// <summary>
        /// Crea un savepoint en la transacción ambiental y devuelve la acción que revierte hasta él (sin cerrar la
        /// transacción). EF Core desactiva <c>SupportsSavepoints</c> en SQL Server cuando la conexión usa
        /// MultipleActiveResultSets (el caso de esta aplicación), así que en ese caso se usa T-SQL directo
        /// (<c>SAVE TRANSACTION</c> / <c>ROLLBACK TRANSACTION nombre</c>); el nombre es un GUID hexadecimal generado acá
        /// (no hay entrada externa). <c>null</c> si el proveedor no ofrece ningún mecanismo.
        /// </summary>
        private async Task<Func<Task>?> CrearPuntoDeReversionAsync(IDbContextTransaction ambiental)
        {
            var nombre = "fact_" + Guid.NewGuid().ToString("N")[..12];

            if (ambiental.SupportsSavepoints)
            {
                await ambiental.CreateSavepointAsync(nombre);
                return () => ambiental.RollbackToSavepointAsync(nombre);
            }

            if (_context.Database.IsSqlServer())
            {
#pragma warning disable EF1002, EF1003 // identificador generado localmente (hex), no parametrizable
                await _context.Database.ExecuteSqlRawAsync("SAVE TRANSACTION " + nombre);
                return async () => await _context.Database.ExecuteSqlRawAsync("ROLLBACK TRANSACTION " + nombre);
#pragma warning restore EF1002, EF1003
            }

            return null;
        }

        /// <summary>
        /// FIN-S-002: defensa en profundidad. Una venta a crédito sólo se factura si su crédito es del mismo cliente,
        /// ya pasó por configuración + confirmación (cuotas generadas) y está en un estado explícitamente permitido:
        /// Generado (lo deja Confirmar), Activo o Finalizado (evolución por cobros). Cualquier otro (Aprobado, Solicitado,
        /// Configurado, etc.) se deniega aunque tenga cuotas. Confirmar ya lo garantiza; esto evita facturar un dato legado o manipulado que llegó a Confirmada por otra vía.
        /// </summary>
        private async Task ValidarCreditoGeneradoParaFacturarAsync(Venta venta)
        {
            if (venta.TipoPago != TipoPago.CreditoPersonal)
                return;

            var creditoId = venta.CreditoId;
            // D49-P1: una venta pactada en USD puede financiarse con un crédito en dólares; la comprobación los incluye (solo existencia y estado).
            var valido = creditoId.HasValue
                && await _context.Creditos.ConCreditosEnDolares().AsNoTracking().AnyAsync(c =>
                    c.Id == creditoId.Value
                    && c.ClienteId == venta.ClienteId
                    && !c.IsDeleted
                    && (c.Estado == EstadoCredito.Generado
                        || c.Estado == EstadoCredito.Activo
                        || c.Estado == EstadoCredito.Finalizado))
                && await _context.Cuotas.ConCreditosEnDolares().AsNoTracking().AnyAsync(q => q.CreditoId == creditoId.Value && !q.IsDeleted);

            if (!valido)
            {
                throw new InvalidOperationException(
                    "No se puede facturar la venta: su crédito no está generado (falta configuración/confirmación) " +
                    "o no pertenece al cliente de la venta.");
            }
        }

        private async Task<bool> FacturarVentaBajoLocksAsync(int id, FacturaViewModel facturaViewModel)
        {
            var aperturaActiva = await AsegurarCajaAbiertaParaUsuarioActualAsync(
                "No se puede facturar la venta sin una caja abierta para el usuario actual.");

            // 1) Crédito (solo si la venta lo tiene): mismo primer lock que la cancelación.
            var creditoIdBloqueado = await _context.Ventas
                .AsNoTracking()
                .Where(v => v.Id == id && !v.IsDeleted)
                .Select(v => v.CreditoId)
                .FirstOrDefaultAsync();
            if (creditoIdBloqueado.HasValue)
                await CreditoConcurrencia.BloquearAsync(_context, creditoIdBloqueado.Value);

            // 2) Venta: serializa contra cancelación, devolución y otra facturación de la misma venta. La entidad
            //    se carga DESPUÉS de tomar el lock, así que ve el estado definitivo.
            if (await VentaConcurrencia.BloquearYObtenerEstadoAsync(_context, id) == null)
                return false;

            var venta = await _context.Ventas
                .Include(v => v.Facturas)
                .Include(v => v.Envio)
                .Include(v => v.Detalles)
                .FirstOrDefaultAsync(v => v.Id == id && !v.IsDeleted);

            if (venta == null)
                return false;

            if (venta.CreditoId != creditoIdBloqueado)
                throw new InvalidOperationException(
                    "El crédito de la venta cambió mientras se facturaba. Reintentá la facturación.");

            VentaContactoLibre.ValidarVenta(venta);
            // Una venta Cancelada/Facturada (p. ej. la perdedora de una carrera) se rechaza sin factura ni ingreso.
            _validator.ValidarEstadoParaFacturacion(venta);
            _validator.ValidarAutorizacion(venta);
            // DEC-12 y DEC-10: sin la condición frente al IVA ni el domicilio real no se emite la factura.
            await CalidadDatos.RestriccionesOperativas.ExigirDatosParaFacturarAsync(_context, venta.ClienteId);
            await ValidarContratoCreditoPersonalGeneradoAsync(venta);
            await ValidarCreditoGeneradoParaFacturarAsync(venta);

            // 3) Apertura (último lock de la cadena): el cierre de caja toma el mismo. Se relee de la base y se
            //    rechaza si se cerró mientras tanto, de modo que la factura nunca quede atribuida a una caja cerrada.
            await AperturaCajaConcurrencia.BloquearAsync(_context, aperturaActiva.Id);
            var aperturaVigente = await AperturaCajaConcurrencia.LeerAsync(_context, aperturaActiva.Id);
            if (aperturaVigente == null || aperturaVigente.Cerrada)
                throw new InvalidOperationException(
                    "No se puede facturar la venta: la caja del usuario ya fue cerrada.");

            venta.AperturaCajaId = aperturaActiva.Id;

            // VALID-L1: la fecha de emisión la tipea el usuario. No puede ser futura ni anterior a la venta que se
            // factura: una factura no precede a la operación que comprueba. Se tolera un día en ambos extremos por el
            // huso horario: FechaVenta se guarda en UTC y el formulario de facturación propone DateTime.Today (hora
            // local), así que entre las 21:00 y las 24:00 de Argentina el día UTC ya es el siguiente.
            // P-02 / C15: los días se comparan como días comerciales argentinos (FechaVenta es un instante UTC).
            var hoyUtc = FechaComercial.DiaComercial(DateTime.UtcNow);
            var diaVenta = FechaComercial.DiaComercial(venta.FechaVenta);
            var emision = facturaViewModel.FechaEmision.Date;
            var desde = (diaVenta > hoyUtc ? hoyUtc : diaVenta).AddDays(-1);
            if (emision > hoyUtc.AddDays(1) || emision < desde)
            {
                throw new InvalidOperationException(
                    $"La fecha de emisión debe estar entre el {desde:dd/MM/yyyy} y hoy (la factura no puede ser anterior a la venta).");
            }

            var factura = _mapper.Map<Factura>(facturaViewModel);
            factura.VentaId = venta.Id;
            factura.Numero = await _numberGenerator.GenerarNumeroFacturaAsync(factura.Tipo);
            // H5-I: ventas confirmadas antes de discriminar el recargo: se completa aquí (idempotente) para que la factura cierre.
            var detallesFactura = await _context.VentaDetalles.Where(d => d.VentaId == venta.Id && !d.IsDeleted).ToListAsync();
            DiscriminarRecargoEnNetoEIva(venta, detallesFactura);
            // Ventas nacidas de una cotización y confirmadas antes de normalizar la conversión: Subtotal con IVA incluido y
            // el ajuste del medio de pago sin discriminar. Se normaliza aquí (idempotente) para que neto + IVA == total.
            var envioIncluidoFactura = await _context.VentaEnvios
                .Where(e => e.VentaId == venta.Id && !e.IsDeleted && e.IncluidoEnTotal)
                .Select(e => (decimal?)e.CostoEnvio)
                .FirstOrDefaultAsync();
            NormalizarNetoEIvaDesdeTotal(
                venta,
                detallesFactura,
                detallesFactura.Sum(d => d.ArmadoSubtotal) + VentaMontos.NormalizarImporteEnvio(envioIncluidoFactura));
            factura.Subtotal = venta.Subtotal;
            factura.IVA = venta.IVA;
            // El comprobante cubre el total facturable (hoy = Venta.Total, sin envío): ver
            // VentaMontos. Distinto de TotalACobrar, que es lo que se recibe (productos + envío).
            factura.Total = venta.TotalFacturable;

            // Fase 4.9 (VP-05): venta pactada en USD: la factura es en pesos y guarda APARTE la cotización con la que se emite: la PACTADA. Al contado
            // se confirma y factura en el mismo paso; financiada (D49-P1) puede facturarse después y sigue usando la pactada. Es un criterio PROVISORIO
            // de laboratorio: el criterio fiscal definitivo es del contador (D48-03, C-13).
            if (venta.MonedaComercial == CodigoMoneda.USD)
            {
                if (venta.CotizacionPactada is null || venta.CotizacionPactadaId is null || venta.TotalPactadoUsd is null)
                    throw new InvalidOperationException("La venta en dólares no tiene su pacto completo: no se puede facturar.");
                factura.CotizacionFactura = venta.CotizacionPactada;
                factura.CotizacionFacturaId = venta.CotizacionPactadaId;
                factura.CotizacionFacturaFuente = venta.CotizacionPactadaFuente;
                factura.CotizacionFacturaFechaUtc = venta.CotizacionPactadaFechaUtc;
                factura.TotalPactadoUsd = venta.TotalPactadoUsd;
            }

            _context.Facturas.Add(factura);

            venta.Estado = EstadoVenta.Facturada;
            venta.FechaFacturacion = DateTime.UtcNow;
            await CompletarComisionesFaltantesAsync(venta);

            await _context.SaveChangesAsync();

            // Fallback: si la venta se confirmó antes del fix que registra al confirmar,
            // registrar ahora para no perder el movimiento.
            // H4-E2: el canje de nota de crédito solo se asienta al confirmar (consume saldo y movimiento juntos); el
            // fallback no lo reproduce.
            if (venta.TipoPago != TipoPago.CreditoPersonal &&
                venta.TipoPago != TipoPago.CuentaCorriente &&
                venta.TipoPago != TipoPago.NotaCredito)
            {
                // Mismo criterio que la cancelación (IngresoVentaCaja): ReferenciaId es polimórfico, así que un
                // ingreso ajeno (p. ej. el cobro de una cuota con id == id de la venta) no cuenta como el de la venta.
                var yaRegistrado = await _context.MovimientosCaja.AnyAsync(IngresoVentaCaja.Directo(venta.Id))
                    || await _context.MovimientosCaja.AnyAsync(IngresoVentaCaja.HistoricoSinVenta(venta.Id, venta.Numero));

                if (!yaRegistrado)
                {
                    var usuario = _currentUserService.GetUsername();
                    await _cajaService.RegistrarMovimientoVentaAsync(
                        venta.Id,
                        venta.Numero,
                        venta.TotalACobrar,
                        venta.TipoPago,
                        usuario);
                }
            }

            _logger.LogInformation("Venta {Id} facturada con factura {NumeroFactura}", id, factura.Numero);
            return true;
        }

        /// <summary>
        /// H4-E2. Con medio "Nota de crédito" exige una nota válida del cliente que cubra el total a cobrar; con cualquier
        /// otro medio descarta la selección. Chequeo temprano de Crear/Editar: el consumo real se decide al confirmar.
        /// </summary>
        private async Task NormalizarYValidarNotaCreditoAsync(Venta venta)
        {
            if (venta.TipoPago != TipoPago.NotaCredito)
            {
                venta.NotaCreditoId = null;
                return;
            }

            await NotaCreditoCanje.ValidarSeleccionAsync(_context, venta.NotaCreditoId, venta.ClienteId, venta.TotalACobrar);
        }

        private async Task<AperturaCaja> AsegurarCajaAbiertaParaUsuarioActualAsync(string mensajeError)
        {
            if (!_currentUserService.IsAuthenticated())
            {
                throw new InvalidOperationException(mensajeError);
            }

            var currentUserName = _currentUserService.GetUsername();
            var aperturaActiva = await _cajaService.ObtenerAperturaActivaParaUsuarioAsync(currentUserName);
            if (aperturaActiva == null)
            {
                throw new InvalidOperationException(mensajeError);
            }

            return aperturaActiva;
        }

        private async Task ValidarContratoCreditoPersonalGeneradoAsync(Venta venta)
        {
            if (venta.TipoPago != TipoPago.CreditoPersonal)
                return;

            if (!await _contratoVentaCreditoService.ExisteContratoGeneradoAsync(venta.Id))
            {
                // H10: contrato ya emitido (PDF verificado en la base) pero sin archivo en el servidor (copia restaurada sin
                // App_Data, otro directorio de contenido). No es "falta generarlo": se regenera desde sus datos guardados.
                // Etapa 2: en dólares también llega acá si le cancelaron el contrato o el pagaré; la salida es la misma (generarlo de nuevo).
                var archivoPerdido = await _context.ContratosVentaCredito.ConCreditosEnDolares().AsNoTracking().AnyAsync(c =>
                    c.VentaId == venta.Id
                    && c.EstadoDocumento == EstadoDocumento.Verificado
                    && c.RutaArchivo != null && c.RutaArchivo != string.Empty);

                throw new InvalidOperationException(archivoPerdido
                    ? "El contrato de esta venta figura emitido, pero no está disponible para imprimir: falta su archivo PDF en el " +
                      "servidor (por ejemplo, tras restaurar una copia sin la carpeta de contratos) o se canceló el contrato o el pagaré " +
                      "emitidos. Abrí «Ver contrato» en el detalle de la venta, generalo de nuevo y reintentá."
                    : "Debe generar e imprimir el Contrato de Venta antes de continuar.");
            }

            // Reglas documentales que exigen firma para continuar (configurable por regla, apagado por defecto).
            if (_documentoService != null)
            {
                var sinFirmar = await _documentoService.ObtenerBloqueantesDeFirmaAsync(venta.Id);
                if (sinFirmar.Count > 0)
                {
                    throw new InvalidOperationException(
                        "Hay documentos pendientes de firma que deben firmarse antes de continuar: " +
                        string.Join(", ", sinFirmar.Select(d => $"{d.TipoDocumento.Nombre} {d.Numero}")) + ".");
                }
            }
        }

        /// <summary>
        /// Dispara el evento VENTA_CONFIRMADA dentro de la transacción de la confirmación. Un documento
        /// OBLIGATORIO que no pueda generarse lanza y revierte la confirmación; los no obligatorios
        /// quedan como error recuperable (se registran y se pueden reintentar desde la venta).
        /// </summary>
        private async Task EmitirDocumentosVentaConfirmadaAsync(Venta venta)
        {
            if (_documentoService == null)
                return;

            var resultado = await _documentoService.ProcesarEventoAsync(new DocumentoEventoRequest
            {
                Evento = EventosDocumentales.VentaConfirmada,
                Origen = new DocumentoOrigen { VentaId = venta.Id }
            });

            foreach (var error in resultado.Errores)
            {
                _logger.LogWarning(
                    "Venta {VentaId}: documento no obligatorio no generado ({Codigo}): {Mensaje}",
                    venta.Id, error.Codigo, error.Mensaje);
            }
        }

        private async Task ValidarCondicionesPagoCarritoAsync(Venta venta)
        {
            var productoIds = venta.Detalles
                .Where(d => !d.IsDeleted)
                .Select(d => d.ProductoId)
                .Distinct()
                .ToArray();

            if (productoIds.Length == 0)
            {
                return;
            }

            if (venta.TipoPago != TipoPago.CreditoPersonal)
            {
                return;
            }

            var creditoResultado = await _productoCreditoRestriccionService.ResolverAsync(productoIds);
            if (!creditoResultado.Permitido)
            {
                throw new CondicionesPagoVentaException(
                    await CrearMensajeBloqueoCreditoProductoAsync(creditoResultado));
            }
        }

        /// <summary>
        /// Valida el rango/plan de cuotas de Crédito Personal contra los productos de la venta y
        /// devuelve el plan global efectivamente resuelto para <c>credito.CantidadCuotas</c>
        /// (CSR-ML4), para que el caller (<see cref="GenerarCuotasCreditoAsync"/>) persista las
        /// cuotas con el mismo <c>CuotasSinRecargo</c> sin volver a consultar la configuración.
        /// <c>null</c> cuando no hay contexto de productos o rige la configuración única global
        /// (legado, sin tabla de planes): en ambos casos no hay exclusiones que transportar.
        /// </summary>
        private async Task<PlanCuotaCreditoPersonal?> ValidarCuotasCreditoPersonalPorProductoAsync(Venta venta, Credito credito)
        {
            if (venta.TipoPago != TipoPago.CreditoPersonal)
            {
                return null;
            }

            var productoIds = venta.Detalles
                .Where(d => !d.IsDeleted)
                .Select(d => d.ProductoId)
                .Distinct()
                .ToArray();

            if (productoIds.Length == 0)
            {
                return null;
            }

            var metodo = credito.MetodoCalculoAplicado ?? MetodoCalculoCredito.Global;
            var (minBase, maxBase, descripcionMetodo, _) =
                await _configuracionPagoService.ResolverRangoCuotasAsync(
                    metodo,
                    credito.PerfilCreditoAplicadoId,
                    venta.ClienteId);

            var resultado = await _productoCreditoRestriccionService.ResolverAsync(productoIds);

            if (!resultado.Permitido)
            {
                throw new CondicionesPagoVentaException(
                    await CrearMensajeBloqueoCreditoProductoAsync(resultado));
            }

            var maxEfectivo = resultado.MaxCuotasCredito.HasValue
                ? Math.Min(maxBase, resultado.MaxCuotasCredito.Value)
                : maxBase;

            if (minBase > maxEfectivo)
            {
                throw new CondicionesPagoVentaException(
                    $"No se puede confirmar la venta con CréditoPersonal. " +
                    $"El rango de cuotas queda inválido: mínimo {minBase}, máximo efectivo {maxEfectivo}.");
            }

            if (credito.CantidadCuotas < minBase || credito.CantidadCuotas > maxEfectivo)
            {
                throw new CondicionesPagoVentaException(
                    $"No se puede confirmar la venta con CréditoPersonal. " +
                    $"La cantidad de cuotas configurada ({credito.CantidadCuotas}) debe estar entre {minBase} y {maxEfectivo} " +
                    $"según el método '{descripcionMetodo}' y las restricciones por producto.");
            }

            // Gate final antes de generar el crédito: la cantidad debe pertenecer a la
            // intersección real de los productos. El rango min/max no alcanza porque describe un
            // intervalo continuo y los planes son un conjunto discreto de cantidades.
            var planesVenta = await _configuracionPagoService.ResolverPlanesCreditoPersonalAsync(productoIds);

            if (!planesVenta.EsValido)
            {
                throw new CondicionesPagoVentaException(
                    $"No se puede confirmar la venta con CréditoPersonal. {planesVenta.MensajeRechazo}", planesVenta.Falta);
            }

            if (planesVenta.RigeConfiguracionUnicaGlobal)
            {
                return null;
            }

            var planCredito = planesVenta.BuscarPlan(credito.CantidadCuotas);
            if (planCredito is null)
            {
                var habilitadas = string.Join(", ", planesVenta.Planes.Select(p => p.CantidadCuotas));
                throw new CondicionesPagoVentaException(
                    $"No se puede confirmar la venta con CréditoPersonal. " +
                    $"La cantidad de cuotas configurada ({credito.CantidadCuotas}) no está habilitada para los " +
                    $"productos de esta venta. Cantidades disponibles: {habilitadas}.");
            }

            return planCredito;
        }

        private async Task<string> CrearMensajeBloqueoCreditoProductoAsync(
            ProductoCreditoRestriccionResultado resultado)
        {
            var nombres = await ObtenerNombresProductosAsync(resultado.ProductoIdsBloqueantes);
            var detalles = nombres.Count == 0
                ? "Hay productos incompatibles con CreditoPersonal."
                : string.Join(", ", nombres.Values.Select(nombre => $"{nombre}: bloquea CreditoPersonal."));

            return $"No se puede crear o confirmar la venta con {TipoPago.CreditoPersonal}. {detalles}";
        }

        private async Task<Dictionary<int, string>> ObtenerNombresProductosAsync(IEnumerable<int> productoIds)
        {
            var ids = productoIds
                .Where(id => id > 0)
                .Distinct()
                .ToArray();

            if (ids.Length == 0)
            {
                return new Dictionary<int, string>();
            }

            return await _context.Productos
                .AsNoTracking()
                .Where(p => ids.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => p.Nombre);
        }

        private static void MarcarFacturaAnulada(Factura factura, string motivo)
        {
            factura.Anulada = true;
            factura.FechaAnulacion = DateTime.UtcNow;
            factura.MotivoAnulacion = motivo.Trim();
            factura.UpdatedAt = DateTime.UtcNow;
        }

        public async Task<int?> AnularFacturaAsync(int facturaId, string motivo)
        {
            if (string.IsNullOrWhiteSpace(motivo))
            {
                throw new ArgumentException("Debe indicar el motivo de anulación.", nameof(motivo));
            }

            ValidarLongitudMotivo(motivo, MaxLongitudMotivoAnulacionFactura);

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var factura = await _context.Facturas
                    .Include(f => f.Venta)
                    .FirstOrDefaultAsync(f => f.Id == facturaId && !f.IsDeleted);

                if (factura == null)
                {
                    return null;
                }

                if (factura.Anulada)
                {
                    throw new InvalidOperationException("La factura ya fue anulada.");
                }

                MarcarFacturaAnulada(factura, motivo);

                var venta = factura.Venta;
                if (venta != null && !venta.IsDeleted && venta.Estado == EstadoVenta.Facturada)
                {
                    var tieneOtrasFacturasActivas = await _context.Facturas
                        .AnyAsync(f =>
                            f.VentaId == venta.Id &&
                            f.Id != factura.Id &&
                            !f.IsDeleted &&
                            !f.Anulada);

                    if (!tieneOtrasFacturasActivas)
                    {
                        venta.Estado = EstadoVenta.Confirmada;
                        venta.FechaFacturacion = null;
                        venta.UpdatedAt = DateTime.UtcNow;
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                _logger.LogInformation(
                    "Factura {FacturaId} anulada para venta {VentaId}. Motivo: {Motivo}",
                    factura.Id,
                    factura.VentaId,
                    factura.MotivoAnulacion);

                return factura.VentaId;
            }
            catch (DbUpdateConcurrencyException ex)
            {
                // Otra operación guardó primero la factura o su venta: esta no anula nada y la primera queda como estaba.
                _logger.LogWarning(ex, "Conflicto al anular la factura {FacturaId}", facturaId);
                await transaction.RollbackAsync();
                throw new InvalidOperationException(
                    "La factura o su venta cambiaron mientras la anulabas. Recargá la venta y revisá si ya está anulada.");
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }


        #endregion

        #region Autorización

        public Task<bool> AutorizarVentaAsync(int id, string usuarioAutoriza, string motivo) =>
            AutorizarVentaAsync(id, usuarioAutoriza, motivo, null);

        /// <summary>
        /// Autoriza razones de una venta pendiente. Cada razón se autoriza de forma expresa y por separado:
        /// <paramref name="razonesAutorizadas"/> indica cuáles cubre este acto. La venta solo pasa a Autorizada cuando TODAS
        /// las razones presentes tienen su autorización; si queda alguna sin autorizar sigue PendienteAutorizacion.
        /// Sin parámetro (null) se autorizan todas las razones pendientes, salvo que entre ellas esté «referencias
        /// insuficientes»: esa excepción nunca se da por implícita y exige el parámetro con ella incluida.
        /// </summary>
        public async Task<bool> AutorizarVentaAsync(
            int id, string usuarioAutoriza, string motivo, IReadOnlyCollection<TipoRazonAutorizacion>? razonesAutorizadas)
        {
            ValidarLongitudMotivo(motivo, MaxLongitudMotivoAutorizacion);

            // E3: Motivo/observación es obligatorio
            if (string.IsNullOrWhiteSpace(motivo))
            {
                throw new ArgumentException(
                    "El motivo/observación es obligatorio para autorizar una venta.",
                    nameof(motivo));
            }

            // E3: Solo se puede autorizar si está en PendienteAutorizacion
            var venta = await ObtenerVentaPendienteAutorizacionAsync(id);
            if (venta == null)
                return false;

            // FASE 5E/5G: el usuario que creó la venta no puede autorizarla,
            // salvo que además tenga el permiso ventas.authorize (segundo control ya cubierto por el permiso).
            // CreatedBy (interceptor de auditoría) es la fuente confiable del creador;
            // UsuarioSolicita queda null en el flujo real y no sirve para esta validación.
            ValidarCreadorDistintoDeQuienAutoriza(venta, usuarioAutoriza,
                "La venta debe ser autorizada por un usuario distinto al que la creó.");

            var razones = VentaRazonesAutorizacionJson.Leer(venta.RazonesAutorizacionJson);
            // Un JSON que no es la lista estructurada de razones (ventas anteriores a la trazabilidad, otro formato) no se
            // reescribe ni se separa por razón: se autoriza como siempre y el JSON queda intacto.
            var estructurado = razones.Count > 0 && razones.All(r => Enum.IsDefined(r.Tipo));
            if (!estructurado)
            {
                razones = new List<RazonAutorizacion>();
            }

            var pendientes = razones.Where(r => !r.Autorizada).ToList();

            List<RazonAutorizacion> aAutorizar;
            if (!estructurado)
            {
                aAutorizar = new List<RazonAutorizacion>();
            }
            else if (razonesAutorizadas == null)
            {
                if (pendientes.Any(r => r.Tipo == TipoRazonAutorizacion.ReferenciasInsuficientes))
                {
                    throw new InvalidOperationException(
                        "La excepción por referencias insuficientes debe confirmarse de forma expresa e individual: indicá las razones que autorizás, incluida «Referencias verificadas insuficientes».");
                }

                aAutorizar = pendientes;
            }
            else
            {
                var tipos = razonesAutorizadas.ToList();
                if (tipos.Count == 0)
                {
                    throw new InvalidOperationException("Debe indicar al menos una razón a autorizar.");
                }

                if (tipos.Any(t => !Enum.IsDefined(t)) || tipos.Distinct().Count() != tipos.Count)
                {
                    throw new InvalidOperationException("La lista de razones a autorizar no es válida: hay tipos desconocidos o repetidos.");
                }

                aAutorizar = new List<RazonAutorizacion>();
                foreach (var tipo in tipos)
                {
                    var razon = pendientes.FirstOrDefault(r => r.Tipo == tipo);
                    if (razon == null)
                    {
                        throw new InvalidOperationException(
                            $"La razón «{new RazonAutorizacion { Tipo = tipo }.TipoDisplay}» no está pendiente de autorización en esta venta.");
                    }

                    aAutorizar.Add(razon);
                }
            }

            // D-02: la autorización de referencias insuficientes exige un SEGUNDO usuario con ventas.authorize: el creador
            // (o quien la modificó) no puede autorizarla ni siquiera teniendo el permiso.
            var autorizaReferencias = aAutorizar.Any(r => r.Tipo == TipoRazonAutorizacion.ReferenciasInsuficientes);
            if (autorizaReferencias)
            {
                ValidarSegundoUsuarioParaReferencias(venta, usuarioAutoriza);
            }

            var fechaUtc = DateTime.UtcNow;
            var motivoNormalizado = motivo.Trim();
            foreach (var razon in aAutorizar)
            {
                razon.Autorizada = true;
                razon.AutorizadaPor = usuarioAutoriza;
                razon.FechaAutorizacion = fechaUtc;
                razon.MotivoAutorizacion = motivoNormalizado;
            }

            // Sin JSON estructurado (ventas anteriores a la trazabilidad) no hay razones que separar: se autoriza como siempre.
            if (razones.Count > 0)
            {
                venta.RazonesAutorizacionJson = VentaRazonesAutorizacionJson.Serializar(razones);
            }

            // E3: Registrar auditoría completa (una entrada por razón autorizada, en el mismo SaveChanges)
            foreach (var razon in aAutorizar)
            {
                var accion = razon.Tipo == TipoRazonAutorizacion.ReferenciasInsuficientes
                    ? "AutorizarExcepcionReferencias"
                    : "AutorizarRazonVenta";
                _auditoria?.AgregarEvento("Ventas", accion, $"Venta:{venta.Id}",
                    $"Razón {razon.Tipo}; autorizó {usuarioAutoriza}; solicitó {venta.CreatedBy}; cliente {venta.ClienteId}; total {venta.Total.ToString("0.00", CultureInfo.InvariantCulture)}; motivo: {motivoNormalizado}");
            }

            var quedanSinAutorizar = razones.Any(r => !r.Autorizada);
            if (!quedanSinAutorizar)
            {
                venta.EstadoAutorizacion = EstadoAutorizacionVenta.Autorizada;
                venta.UsuarioAutoriza = usuarioAutoriza;
                venta.FechaAutorizacion = fechaUtc;
                venta.MotivoAutorizacion = motivoNormalizado;
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "Venta {Id}: {Usuario} autorizó {Razones}. Estado {Estado}. Motivo: {Motivo}",
                id, usuarioAutoriza, string.Join(",", aAutorizar.Select(r => r.Tipo)), venta.EstadoAutorizacion, motivoNormalizado);
            return true;
        }

        public async Task<bool> RechazarVentaAsync(int id, string usuarioAutoriza, string motivo)
        {
            ValidarLongitudMotivo(motivo, MaxLongitudMotivoRechazo);

            var venta = await ObtenerVentaPendienteAutorizacionAsync(id);
            if (venta == null)
                return false;

            venta.EstadoAutorizacion = EstadoAutorizacionVenta.Rechazada;
            venta.UsuarioAutoriza = usuarioAutoriza;
            venta.FechaAutorizacion = DateTime.UtcNow;
            venta.MotivoRechazo = motivo;

            // Limpiar datos de crédito al rechazar para evitar "créditos fantasma"
            await LimpiarDatosCreditoVentaAsync(venta, $"Cancelado: no se autorizó la venta {venta.Numero}");

            await _context.SaveChangesAsync();

            _logger.LogInformation("Venta {Id} rechazada por {Usuario}. Motivo: {Motivo}", id, usuarioAutoriza, motivo);
            return true;
        }

        public async Task<bool> RegistrarExcepcionDocumentalAsync(int id, string usuarioAutoriza, string motivo)
        {
            if (string.IsNullOrWhiteSpace(usuarioAutoriza) || string.IsNullOrWhiteSpace(motivo))
            {
                return false;
            }

            var venta = await _context.Ventas
                .FirstOrDefaultAsync(v => v.Id == id && !v.IsDeleted);

            if (venta == null)
            {
                return false;
            }

            // FASE 5F/5G: el usuario que creó la venta no puede registrar la excepción documental,
            // salvo que además tenga el permiso ventas.authorize.
            // Mismo criterio que AutorizarVentaAsync (CreatedBy es la fuente confiable del creador).
            ValidarCreadorDistintoDeQuienAutoriza(venta, usuarioAutoriza,
                "La excepción documental debe ser registrada por un usuario distinto al que creó la venta.");

            var fechaUtc = DateTime.UtcNow;
            var motivoNormalizado = motivo.Trim();
            var traza = $"EXCEPCION_DOC|{fechaUtc:O}|{usuarioAutoriza}|{motivoNormalizado}";

            venta.UsuarioAutoriza = usuarioAutoriza;
            venta.FechaAutorizacion = fechaUtc;

            if (string.IsNullOrWhiteSpace(venta.MotivoAutorizacion))
            {
                venta.MotivoAutorizacion = traza;
            }
            else
            {
                var compuesto = $"{venta.MotivoAutorizacion}\n{traza}";
                venta.MotivoAutorizacion = compuesto.Length <= MaxLongitudMotivoAutorizacion
                    ? compuesto
                    : traza.Length <= MaxLongitudMotivoAutorizacion
                        ? traza
                        : traza.Substring(0, MaxLongitudMotivoAutorizacion);
            }

            await _context.SaveChangesAsync();

            _logger.LogWarning(
                "Excepción documental registrada en venta {Id} por {Usuario}. Motivo: {Motivo}",
                id,
                usuarioAutoriza,
                motivoNormalizado);

            return true;
        }

        /// <summary>
        /// Cancela el crédito asociado a una venta rechazada o cancelada para liberar cupo. <paramref name="motivo"/> queda en las
        /// observaciones del crédito: dice por qué (cancelación a mano, rechazo de la autorización o vencimiento sin actividad).
        /// </summary>
        private async Task LimpiarDatosCreditoVentaAsync(Venta venta, string motivo)
        {
            // Cancelar el crédito asociado para liberar cupo (evita "créditos fantasma" vigentes)
            if (venta.CreditoId.HasValue)
            {
                var credito = venta.Credito ?? await _context.Creditos
                    .ConCreditosEnDolares()
                    .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted))
                    .FirstOrDefaultAsync(c => c.Id == venta.CreditoId.Value && !c.IsDeleted);

                if (credito != null)
                {
                    await PrepararCancelacionCreditoAsync(credito);
                    CancelarCreditoAsociadoAVenta(credito, motivo);
                }
            }

            // Limpiar asociación con crédito
            venta.CreditoId = null;

            _logger.LogInformation("Datos de crédito limpiados para venta {VentaId}", venta.Id);
        }

        /// <summary>
        /// Libera el crédito que la venta tiene reservado y todavía no se confirmó: lo cancela, con lo que deja de ocupar cupo, y lo
        /// desvincula. Uno ya confirmado o desembolsado no se toca y devuelve false. Si otra venta vigente usa el mismo crédito, solo se
        /// desvincula. Uno en dólares pasa por la misma compuerta que la cancelación. El llamador verifica cobros y guarda.
        /// </summary>
        private async Task<bool> LiberarCreditoSinConfirmarAsync(Venta venta, string motivo)
        {
            if (venta.CreditoId is not { } creditoId)
                return true;

            var loUsaOtraVenta = await _context.Ventas.AsNoTracking().AnyAsync(v =>
                v.CreditoId == creditoId && v.Id != venta.Id && !v.IsDeleted && v.Estado != EstadoVenta.Cancelada);
            var detalle = "Resultado=desvinculado, lo usa otra venta";
            if (!loUsaOtraVenta)
            {
                var credito = await _context.Creditos
                    .ConCreditosEnDolares()
                    .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted))
                    .FirstOrDefaultAsync(c => c.Id == creditoId && !c.IsDeleted);
                if (credito is null or { Estado: EstadoCredito.Cancelado or EstadoCredito.Rechazado })
                {
                    detalle = "Resultado=desvinculado, ya no estaba vigente";
                }
                else if (VentaPactoUsdSaveGuard.CreditoConfigurable(credito.Estado))
                {
                    detalle = $"Resultado=liberado; EstadoPrevio={credito.Estado}; Saldo={credito.SaldoPendiente.ToString("0.00", CultureInfo.InvariantCulture)}";
                    await PrepararCancelacionCreditoAsync(credito);
                    CancelarCreditoAsociadoAVenta(credito, motivo);
                }
                else
                {
                    return false;
                }
            }

            _auditoria?.AgregarEvento("Ventas", "LiberarCredito", $"Venta:{venta.Id}",
                $"Numero={venta.Numero}; Credito={creditoId}; {detalle}; Motivo={motivo}");
            venta.CreditoId = null;
            return true;
        }

        /// <summary>
        /// La venta ya era de otro medio de pago y arrastra un crédito de un cambio anterior a esta regla. Si sigue sin confirmarse y sin
        /// cobros, se libera al guardar. Si no, no se toca, y tampoco impide guardar: la forma de pago no está cambiando.
        /// </summary>
        private async Task<bool> ArrastraCreditoLiberableAsync(Venta venta)
        {
            if (venta.CreditoId is not { } creditoId)
                return false;

            var estado = await _context.Creditos.ConCreditosEnDolares().AsNoTracking()
                .Where(c => c.Id == creditoId && !c.IsDeleted)
                .Select(c => (EstadoCredito?)c.Estado)
                .FirstOrDefaultAsync();
            if (estado is { } vigente and not (EstadoCredito.Cancelado or EstadoCredito.Rechazado) && !VentaPactoUsdSaveGuard.CreditoConfigurable(vigente))
                return false;

            try
            {
                await AsegurarSinAnticipoCobradoParaCancelarAsync(venta);
                await AsegurarSinPagosAplicadosParaCancelarAsync(venta);
                return true;
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "La venta {VentaId} arrastra el crédito {CreditoId} con cobros: no se libera.", venta.Id, creditoId);
                return false;
            }
        }

        /// <summary>
        /// La venta pasa a otro medio de pago: suelta el crédito reservado, junto con su contrato y la autorización que esperaba, y queda
        /// «Por confirmar» como cualquier otra venta sin crédito.
        /// </summary>
        private async Task SoltarCreditoPorCambioDeMedioAsync(Venta venta)
        {
            const string accion = "cambiar la forma de pago de";
            await AsegurarSinAnticipoCobradoParaCancelarAsync(venta, accion);
            await AsegurarSinPagosAplicadosParaCancelarAsync(venta, accion);

            if (!await LiberarCreditoSinConfirmarAsync(venta, $"Liberado: la venta {venta.Numero} cambió de forma de pago"))
                throw new InvalidOperationException("El crédito de esta venta ya está confirmado: no se puede cambiar la forma de pago.");

            // El contrato sin confirmar era de ese crédito. Si la venta vuelve a ser a crédito, se genera otro con las condiciones nuevas.
            // SEG-002: con un documento firmado y sin «Regenerar firmados» lanza ContratoConDocumentosFirmadosException (InvalidOperationException)
            // antes de que la edición guarde nada: el cambio de forma de pago se rechaza entero.
            var contrato = await _context.ContratosVentaCredito.ConCreditosEnDolares().FirstOrDefaultAsync(c => c.VentaId == venta.Id);
            if (contrato != null)
                await ContratoVentaCreditoInvalidacion.InvalidarAsync(_context, contrato, _currentUserService.GetUsername(), DateTime.UtcNow,
                    $"La venta cambió de forma de pago: el contrato {contrato.NumeroContrato} quedó invalidado.", _currentUserService, _auditoria);

            CerrarAutorizacionPendiente(venta, "la venta cambió de forma de pago");
            QuedaComoVentaSinCredito(venta);
        }

        /// <summary>
        /// Sin crédito, la venta deja el paso de financiación y queda como cualquier otra venta sin crédito. Una venta cancelada no cambia.
        /// </summary>
        private static void QuedaComoVentaSinCredito(Venta venta)
        {
            venta.FechaConfiguracionCredito = null;
            if (venta.Estado is EstadoVenta.PendienteFinanciacion or EstadoVenta.Presupuesto)
                venta.Estado = EstadoVenta.Cotizacion;
        }

        /// <summary>
        /// Una autorización pendiente que ya no hace falta deja de esperar respuesta. No se da por autorizada ni por rechazada: las razones,
        /// quién la pidió y cuándo quedan en la venta y en la auditoría.
        /// </summary>
        private void CerrarAutorizacionPendiente(Venta venta, string causa)
        {
            if (venta.EstadoAutorizacion != EstadoAutorizacionVenta.PendienteAutorizacion)
                return;

            _auditoria?.AgregarEvento("Ventas", "CerrarAutorizacionPendiente", $"Venta:{venta.Id}",
                $"Causa={causa}; {DescribirAutorizacion(venta)}");
            venta.RequiereAutorizacion = false;
            venta.EstadoAutorizacion = EstadoAutorizacionVenta.NoRequiere;
        }

        /// <summary>
        /// La autorización registrada fue para un crédito que esta venta ya no tiene: no vale para el que se va a crear. Queda en la auditoría.
        /// </summary>
        private void RetirarAutorizacionDelCreditoAnterior(Venta venta)
        {
            if (venta.EstadoAutorizacion == EstadoAutorizacionVenta.NoRequiere
                && string.IsNullOrWhiteSpace(venta.RazonesAutorizacionJson)
                && string.IsNullOrWhiteSpace(venta.MotivoAutorizacion))
                return;

            _auditoria?.AgregarEvento("Ventas", "RetirarAutorizacionAnterior", $"Venta:{venta.Id}",
                $"Causa=la venta va a tener un crédito nuevo; {DescribirAutorizacion(venta)}");
            venta.RazonesAutorizacionJson = null;
            venta.UsuarioAutoriza = null;
            venta.FechaAutorizacion = null;
            venta.MotivoAutorizacion = null;
        }

        private string DescribirAutorizacion(Venta venta)
        {
            // Al editar, UsuarioSolicita ya es quien guarda ahora: quien la había pedido es el valor leído de la base.
            var pidio = _context.Entry(venta).Property(v => v.UsuarioSolicita).OriginalValue ?? venta.CreatedBy;
            static string Fecha(DateTime? fecha) => fecha?.ToString("O", CultureInfo.InvariantCulture) ?? "-";
            var razones = VentaRazonesAutorizacionJson.Leer(venta.RazonesAutorizacionJson).Select(r => r.Autorizada
                ? $"{r.Tipo} (autorizó {r.AutorizadaPor} {Fecha(r.FechaAutorizacion)})"
                : r.Tipo.ToString());
            var texto = $"Estado={venta.EstadoAutorizacion}; Solicitada={Fecha(venta.FechaSolicitudAutorizacion)}; Pidio={pidio}; " +
                $"Razones={string.Join(", ", razones)}; Resolvio={venta.UsuarioAutoriza ?? "-"} {Fecha(venta.FechaAutorizacion)}; Motivo={venta.MotivoAutorizacion ?? venta.MotivoRechazo}";
            return Recortar(texto, 850);
        }

        #endregion

        #region Métodos de Cálculo - Tarjetas

        public async Task<DatosTarjetaViewModel> CalcularCuotasTarjetaAsync(int tarjetaId, decimal monto, int cuotas)
        {
            var configuracion = await _context.ConfiguracionesTarjeta
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == tarjetaId && !t.IsDeleted);
            if (configuracion == null)
                throw new InvalidOperationException("Configuración de tarjeta no encontrada");

            if (!configuracion.Activa)
                throw new InvalidOperationException("La tarjeta seleccionada no está disponible");

            var resultado = new DatosTarjetaViewModel
            {
                ConfiguracionTarjetaId = tarjetaId,
                NombreTarjeta = configuracion.NombreTarjeta,
                TipoTarjeta = configuracion.TipoTarjeta,
                CantidadCuotas = cuotas,
                TipoCuota = configuracion.TipoCuota
            };

            if (configuracion.TipoCuota == TipoCuotaTarjeta.SinInteres)
            {
                resultado.TasaInteres = 0;
                resultado.MontoCuota = monto / cuotas;
                resultado.MontoTotalConInteres = monto;
            }
            else if (configuracion.TipoCuota == TipoCuotaTarjeta.ConInteres &&
                     configuracion.TasaInteresesMensual.HasValue)
            {
                var tasaDecimal = configuracion.TasaInteresesMensual.Value / 100;
                resultado.TasaInteres = configuracion.TasaInteresesMensual.Value;

                resultado.MontoCuota = _financialService.CalcularCuotaSistemaFrances(
                    monto, tasaDecimal, cuotas);
                resultado.MontoTotalConInteres = resultado.MontoCuota.Value * cuotas;
            }
            else if (configuracion.TipoCuota == TipoCuotaTarjeta.ConInteres)
            {
                throw new InvalidOperationException("La tarjeta con interés no tiene tasa configurada");
            }

            return resultado;
        }

        public Task<bool> GuardarDatosTarjetaAsync(int ventaId, DatosTarjetaViewModel datosTarjeta) =>
            GuardarDatosTarjetaAsync(ventaId, datosTarjeta, importeEnvioAunSinGuardar: null);

        /// <param name="importeEnvioAunSinGuardar">
        /// Envío incluido en el total que todavía no se persistió (el alta de la venta guarda la tarjeta ANTES que el envío). Con
        /// null se lee el envío ya guardado de la venta. P-02 (V2): sirve para discriminar el recargo con los servicios EXACTOS,
        /// igual que Create/Edit/comprobante/reporte; sin él el recargo se repartía sobre servicios inferidos y el neto/IVA
        /// persistido podía diferir un centavo del comprobante.
        /// </param>
        private async Task<bool> GuardarDatosTarjetaAsync(int ventaId, DatosTarjetaViewModel datosTarjeta, decimal? importeEnvioAunSinGuardar)
        {
            var venta = await _context.Ventas
                .FirstOrDefaultAsync(v => v.Id == ventaId && !v.IsDeleted);
            if (venta == null)
                return false;

            // Guard: evita duplicar recargo de débito o reemplazar snapshot silenciosamente
            // en una segunda llamada (bug confirmado en Fase 6.2).
            var yaExiste = await _context.DatosTarjeta
                .AnyAsync(d => d.VentaId == ventaId && !d.IsDeleted);
            if (yaExiste)
                return false;

            var datosTarjetaEntity = _mapper.Map<DatosTarjeta>(datosTarjeta);
            datosTarjetaEntity.VentaId = ventaId;
            await AplicarSnapshotDatosTarjetaAsync(venta, datosTarjetaEntity, datosTarjeta);

            _context.DatosTarjeta.Add(datosTarjetaEntity);
            var detallesVenta = await _context.VentaDetalles.Where(d => d.VentaId == ventaId && !d.IsDeleted).ToListAsync();
            var envioIncluido = importeEnvioAunSinGuardar
                ?? await _context.VentaEnvios
                    .Where(e => e.VentaId == ventaId && !e.IsDeleted && e.IncluidoEnTotal)
                    .Select(e => (decimal?)e.CostoEnvio)
                    .FirstOrDefaultAsync();
            var serviciosExactos = RedondearMoneda(detallesVenta.Sum(d => d.ArmadoSubtotal) + VentaMontos.NormalizarImporteEnvio(envioIncluido));
            DiscriminarRecargoEnNetoEIva(venta, detallesVenta, serviciosExactos);
            await _context.SaveChangesAsync();

            return true;
        }

        private async Task AplicarSnapshotDatosTarjetaAsync(
            Venta venta,
            DatosTarjeta datosTarjetaEntity,
            DatosTarjetaViewModel datosTarjeta)
        {
            LimpiarSnapshotDatosTarjeta(datosTarjetaEntity);

            ConfiguracionTarjeta? configuracionTarjeta = null;
            if (datosTarjeta.ConfiguracionTarjetaId.HasValue)
            {
                configuracionTarjeta = await _context.ConfiguracionesTarjeta
                    .AsNoTracking()
                    .FirstOrDefaultAsync(t => t.Id == datosTarjeta.ConfiguracionTarjetaId.Value && !t.IsDeleted);

                if (configuracionTarjeta == null)
                    throw new InvalidOperationException("Configuracion de tarjeta no encontrada");

                if (!configuracionTarjeta.Activa)
                    throw new InvalidOperationException("La tarjeta seleccionada no esta disponible");
            }

            var planGlobal = await ValidarYObtenerPlanPagoGlobalAsync(
                datosTarjeta.ConfiguracionPagoPlanId,
                venta.TipoPago,
                datosTarjeta.ConfiguracionTarjetaId);

            ProductoCondicionPagoPlan? planSeleccionado = null;
            if (planGlobal != null)
            {
                // Fase 7.7: el plan global es la fuente canonica; cualquier plan por producto
                // que llegue por compatibilidad legacy no debe validar, bloquear ni ajustar la venta nueva.
                datosTarjetaEntity.ProductoCondicionPagoPlanId = null;
            }
            else if (datosTarjeta.ProductoCondicionPagoPlanId.HasValue)
            {
                planSeleccionado = await ValidarYObtenerPlanPagoAsync(datosTarjeta.ProductoCondicionPagoPlanId.Value, venta.TipoPago);
            }

            var tipoTarjeta = configuracionTarjeta?.TipoTarjeta ?? datosTarjeta.TipoTarjeta;
            if (configuracionTarjeta != null)
            {
                ValidarTarjetaCorrespondeATipoPago(configuracionTarjeta, venta.TipoPago);
                datosTarjetaEntity.ConfiguracionTarjetaId = configuracionTarjeta.Id;
                datosTarjetaEntity.NombreTarjeta = configuracionTarjeta.NombreTarjeta;
                datosTarjetaEntity.TipoTarjeta = configuracionTarjeta.TipoTarjeta;
                datosTarjetaEntity.TipoCuota = configuracionTarjeta.TipoCuota;
            }

            if (tipoTarjeta == TipoTarjeta.Credito &&
                datosTarjeta.CantidadCuotas.HasValue &&
                datosTarjeta.ConfiguracionTarjetaId.HasValue)
            {
                if (planGlobal == null)
                {
                    // Sin plan, la tasa de la tarjeta es la única fuente de la cuota: una tarjeta «con interés» sin tasa se rechaza.
                    var calculado = await CalcularCuotasTarjetaAsync(
                        datosTarjeta.ConfiguracionTarjetaId.Value,
                        venta.Total,
                        datosTarjeta.CantidadCuotas.Value
                    );

                    datosTarjetaEntity.TasaInteres = calculado.TasaInteres;
                    datosTarjetaEntity.MontoCuota = calculado.MontoCuota;
                    datosTarjetaEntity.MontoTotalConInteres = calculado.MontoTotalConInteres;
                }
                else
                {
                    // O-1: con plan global, el recargo, el total y la cuota salen del plan (AplicarAjustePagoGlobal, más abajo, pisa
                    // cuota y total). La tasa de la tarjeta no interviene, así que no se exige: queda como dato solo si está cargada
                    // (0 si la tarjeta es sin interés), igual que antes; nunca se inventa.
                    datosTarjetaEntity.TasaInteres = configuracionTarjeta!.TipoCuota switch
                    {
                        TipoCuotaTarjeta.SinInteres => 0m,
                        TipoCuotaTarjeta.ConInteres => configuracionTarjeta.TasaInteresesMensual,
                        _ => null
                    };
                }
            }

            if (planGlobal == null &&
                tipoTarjeta == TipoTarjeta.Debito &&
                configuracionTarjeta is
                {
                    TieneRecargoDebito: true,
                    PorcentajeRecargoDebito: > 0m
                })
            {
                var recargo = RedondearMoneda(
                    venta.Total * (configuracionTarjeta.PorcentajeRecargoDebito.Value / 100m));

                datosTarjetaEntity.RecargoAplicado = recargo;
                venta.Total = TruncarAPesos(venta.Total + recargo, venta);
            }

            // Skip global plan if per-item plans already applied on detalles (avoid double adjustment).
            var tieneAjustesPorItem = venta.Detalles.Any(d =>
                !d.IsDeleted && d.ProductoCondicionPagoPlanId != null);

            if (planSeleccionado != null && !tieneAjustesPorItem)
            {
                var montoAjuste = RedondearMoneda(venta.Total * planSeleccionado.AjustePorcentaje / 100m);
                venta.Total = TruncarAPesos(venta.Total + montoAjuste, venta);
                datosTarjetaEntity.PorcentajeAjustePlanAplicado = planSeleccionado.AjustePorcentaje;
                datosTarjetaEntity.MontoAjustePlanAplicado = montoAjuste;
            }

            if (planGlobal != null)
            {
                AplicarAjustePagoGlobal(venta, datosTarjetaEntity, planGlobal);
            }
        }

        private static void LimpiarSnapshotDatosTarjeta(DatosTarjeta datosTarjeta)
        {
            datosTarjeta.TipoCuota = null;
            datosTarjeta.TasaInteres = null;
            datosTarjeta.MontoCuota = null;
            datosTarjeta.MontoTotalConInteres = null;
            datosTarjeta.RecargoAplicado = null;
            datosTarjeta.PorcentajeAjustePlanAplicado = null;
            datosTarjeta.MontoAjustePlanAplicado = null;
            datosTarjeta.PorcentajeAjustePagoAplicado = null;
            datosTarjeta.MontoAjustePagoAplicado = null;
            datosTarjeta.NombrePlanPagoSnapshot = null;
        }

        private async Task<ConfiguracionPagoPlan?> ValidarYObtenerPlanPagoGlobalAsync(
            int? planId,
            TipoPago tipoPagoVenta,
            int? configuracionTarjetaId)
        {
            if (!TipoPagoRequiereDatosTarjeta(tipoPagoVenta))
            {
                if (planId.HasValue)
                    throw new InvalidOperationException("El medio de pago elegido no admite plan global.");

                return null;
            }

            if (!planId.HasValue)
            {
                if (await ExistenPlanesGlobalesActivosAsync(tipoPagoVenta, configuracionTarjetaId))
                    throw new InvalidOperationException("Debe seleccionar un plan de pago para el medio elegido.");

                return null;
            }

            var plan = await _context.ConfiguracionPagoPlanes
                .Include(p => p.ConfiguracionPago)
                .Include(p => p.ConfiguracionTarjeta)
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == planId.Value && !p.IsDeleted);

            if (plan == null)
                throw new InvalidOperationException("El plan global de pago seleccionado no existe.");

            if (!plan.Activo)
                throw new InvalidOperationException("El plan global de pago seleccionado no esta disponible.");

            if (plan.ConfiguracionPago == null || plan.ConfiguracionPago.IsDeleted || !plan.ConfiguracionPago.Activo)
                throw new InvalidOperationException("El medio de pago del plan global no esta disponible.");

            if (plan.TipoPago != tipoPagoVenta || plan.ConfiguracionPago.TipoPago != tipoPagoVenta)
                throw new InvalidOperationException("El plan global seleccionado no corresponde al medio de pago elegido.");

            if (plan.ConfiguracionTarjetaId.HasValue)
            {
                if (!configuracionTarjetaId.HasValue || plan.ConfiguracionTarjetaId.Value != configuracionTarjetaId.Value)
                    throw new InvalidOperationException("El plan global seleccionado no corresponde a la tarjeta elegida.");

                if (plan.ConfiguracionTarjeta == null || plan.ConfiguracionTarjeta.IsDeleted || !plan.ConfiguracionTarjeta.Activa)
                    throw new InvalidOperationException("La tarjeta del plan global seleccionado no esta disponible.");

                ValidarTarjetaCorrespondeATipoPago(plan.ConfiguracionTarjeta, tipoPagoVenta);
            }

            return plan;
        }

        private async Task<bool> ExistenPlanesGlobalesActivosAsync(TipoPago tipoPagoVenta, int? configuracionTarjetaId)
        {
            var query = _context.ConfiguracionPagoPlanes
                .AsNoTracking()
                .Where(p => !p.IsDeleted && p.Activo && p.TipoPago == tipoPagoVenta)
                .Where(p => p.ConfiguracionPago.Activo && !p.ConfiguracionPago.IsDeleted);

            if (configuracionTarjetaId.HasValue)
            {
                query = query.Where(p => p.ConfiguracionTarjetaId == null || p.ConfiguracionTarjetaId == configuracionTarjetaId.Value);
            }
            else
            {
                query = query.Where(p => p.ConfiguracionTarjetaId == null);
            }

            return await query.AnyAsync();
        }

        private static void ValidarTarjetaCorrespondeATipoPago(ConfiguracionTarjeta tarjeta, TipoPago tipoPagoVenta)
        {
            var tarjetaEsperada = tipoPagoVenta switch
            {
                TipoPago.TarjetaCredito => TipoTarjeta.Credito,
                TipoPago.TarjetaDebito => TipoTarjeta.Debito,
                _ => (TipoTarjeta?)null
            };

            if (tarjetaEsperada.HasValue && tarjeta.TipoTarjeta != tarjetaEsperada.Value)
                throw new InvalidOperationException("La tarjeta seleccionada no corresponde al medio de pago elegido.");
        }

        // INVARIANTE: este método debe llamarse una sola vez por operación de guardado/actualización.
        // Usa venta.Total como base para el cálculo. Una segunda llamada sin reset previo
        // (CalcularTotales) compoundría el ajuste: e.g. +10% sobre 1000 → 1100, luego +10% sobre 1100 → 1210.
        // En UpdateAsync, CalcularTotales garantiza la base limpia antes de cada llamada.
        private static void AplicarAjustePagoGlobal(
            Venta venta,
            DatosTarjeta datosTarjeta,
            ConfiguracionPagoPlan plan)
        {
            var resultado = ConfiguracionPagoGlobalRules.Calcular(new AjustePagoGlobalRequest
            {
                BaseVenta = venta.Total,
                PorcentajeAjuste = plan.AjustePorcentaje,
                CantidadCuotas = plan.CantidadCuotas,
                MedioActivo = plan.ConfiguracionPago.Activo,
                TarjetaActiva = plan.ConfiguracionTarjeta?.Activa,
                PlanActivo = plan.Activo
            });

            if (!resultado.EsValido)
                throw new InvalidOperationException(resultado.Mensaje ?? "El plan global de pago no es valido.");

            venta.Total = TruncarAPesos(resultado.TotalFinal, venta);
            datosTarjeta.ConfiguracionPagoPlanId = plan.Id;
            datosTarjeta.CantidadCuotas = plan.CantidadCuotas;
            datosTarjeta.PorcentajeAjustePagoAplicado = resultado.PorcentajeAjuste;
            datosTarjeta.MontoAjustePagoAplicado = resultado.MontoAjuste;
            datosTarjeta.MontoCuota = resultado.ValorCuota;
            datosTarjeta.MontoTotalConInteres = resultado.TotalFinal;
            datosTarjeta.NombrePlanPagoSnapshot = CrearNombrePlanPagoSnapshot(plan);
        }

        private async Task SincronizarDatosTarjetaEdicionAsync(Venta venta, VentaViewModel viewModel)
        {
            if (!TipoPagoRequiereDatosTarjeta(viewModel.TipoPago))
            {
                if (venta.DatosTarjeta != null)
                {
                    _context.DatosTarjeta.Remove(venta.DatosTarjeta);
                    venta.DatosTarjeta = null;
                }

                return;
            }

            if (viewModel.DatosTarjeta == null)
            {
                throw new InvalidOperationException(
                    $"El medio de pago '{viewModel.TipoPago}' requiere datos de tarjeta.");
            }

            var datosTarjeta = venta.DatosTarjeta;
            if (datosTarjeta == null)
            {
                datosTarjeta = _mapper.Map<DatosTarjeta>(viewModel.DatosTarjeta);
                datosTarjeta.VentaId = venta.Id;
                venta.DatosTarjeta = datosTarjeta;
                _context.DatosTarjeta.Add(datosTarjeta);
            }
            else
            {
                ActualizarDatosTarjetaDesdeViewModel(datosTarjeta, viewModel.DatosTarjeta);
            }

            await AplicarSnapshotDatosTarjetaAsync(venta, datosTarjeta, viewModel.DatosTarjeta);
        }

        /// <summary>
        /// H2-B2 P4: alta/edición/baja del snapshot del cheque al editar la venta (mismo criterio que tarjeta).
        /// Antes UpdateAsync lo ignoraba: cambiar el medio a Cheque en Venta/Edit no guardaba los datos y
        /// Confirmar quedaba sin salida ("requiere los datos del cheque"). No toca montos ni caja.
        /// </summary>
        private async Task SincronizarDatosChequeEdicionAsync(Venta venta, VentaViewModel viewModel)
        {
            // IgnoreQueryFilters: la relación es 1:1 con índice único por VentaId; una fila dada de baja se reutiliza.
            var existente = await _context.DatosCheque.IgnoreQueryFilters()
                .FirstOrDefaultAsync(d => d.VentaId == venta.Id);

            if (viewModel.TipoPago != TipoPago.Cheque)
            {
                if (existente != null)
                    _context.DatosCheque.Remove(existente);
                return;
            }

            if (viewModel.DatosCheque == null)
            {
                throw new InvalidOperationException(
                    "El medio de pago 'Cheque' requiere los datos del cheque (número, banco, titular, fechas e importe).");
            }

            var origen = viewModel.DatosCheque;
            if (existente == null)
            {
                var nuevo = _mapper.Map<DatosCheque>(origen);
                nuevo.Id = 0;
                nuevo.VentaId = venta.Id;
                _context.DatosCheque.Add(nuevo);
                return;
            }

            existente.IsDeleted = false;
            existente.NumeroCheque = ChequeDuplicados.Normalizar(origen.NumeroCheque);
            existente.Banco = ChequeDuplicados.Normalizar(origen.Banco);
            existente.Titular = origen.Titular;
            existente.CUIT = origen.CUIT;
            existente.FechaEmision = origen.FechaEmision;
            existente.FechaVencimiento = origen.FechaVencimiento;
            existente.Monto = origen.Monto;
            existente.Observaciones = origen.Observaciones;
        }

        /// <summary>
        /// Alta/edición/baja del envío 1:1 de la venta al editar. La existencia de
        /// venta.Envio, no un flag en Venta, es la autoridad — igual patrón que
        /// SincronizarDatosTarjetaEdicionAsync. No toca Total/IVA/crédito: el importe de envío
        /// (CostoEnvio) es un concepto separado que se suma en Venta.TotalACobrar. Sólo se
        /// llega acá en estados previos a la confirmación (ValidarEstadoParaEdicion), así que el
        /// importe no puede cambiar después de registrado el cobro.
        /// </summary>
        private async Task SincronizarEnvioEdicionAsync(Venta venta, VentaViewModel viewModel)
        {
            if (!viewModel.TieneEnvio)
            {
                if (venta.Envio != null)
                {
                    _context.VentaEnvios.Remove(venta.Envio);
                    venta.Envio = null;
                }

                return;
            }

            if (viewModel.Envio == null)
            {
                throw new InvalidOperationException(
                    "Marcaste que la venta tiene envío pero faltan los datos de entrega.");
            }

            var envio = venta.Envio;
            if (envio == null)
            {
                envio = _mapper.Map<VentaEnvio>(viewModel.Envio);
                envio.VentaId = venta.Id;
                envio.Estado = EstadoEnvio.Pendiente;
                venta.Envio = envio;
                _context.VentaEnvios.Add(envio);
            }
            else
            {
                ActualizarEnvioDesdeViewModel(envio, viewModel.Envio);
            }

            // Costo estándar de entrega congelado con el tipo vigente; el costo real cargado aparte se conserva.
            envio.CostoEstandarServicio = await CostoEstandarEnvioAsync(envio);
        }

        /// <summary>Snapshot del costo estándar de entrega: solo para envíos del modelo nuevo (con tipo, dentro del total).</summary>
        private async Task<decimal?> CostoEstandarEnvioAsync(VentaEnvio envio) =>
            envio.IncluidoEnTotal && envio.TipoEnvio.HasValue
                ? await ServiciosVentaPrecios.ObtenerCostoAsync(_context, envio.TipoEnvio.Value)
                : null;

        private static void ActualizarEnvioDesdeViewModel(VentaEnvio destino, VentaEnvioViewModel origen)
        {
            destino.Destinatario = origen.Destinatario;
            destino.Telefono = origen.Telefono;
            destino.Domicilio = origen.Domicilio;
            destino.Localidad = origen.Localidad;
            destino.Provincia = origen.Provincia;
            destino.CodigoPostal = origen.CodigoPostal;
            destino.Transportista = origen.Transportista;
            destino.CostoEnvio = origen.CostoEnvio.HasValue ? Math.Max(0m, origen.CostoEnvio.Value) : null;
            destino.TipoEnvio = origen.TipoEnvio;
            destino.IncluidoEnTotal = origen.IncluidoEnTotal;
            destino.FechaProgramada = origen.FechaProgramada;
            destino.Observaciones = origen.Observaciones;
            // Estado, NumeroSeguimiento y las fechas de despacho/entrega NO se editan
            // desde acá: son autoridad exclusiva de VentaEnvioService.CambiarEstadoAsync.
        }

        private static bool TipoPagoRequiereDatosTarjeta(TipoPago tipoPago) =>
            tipoPago is TipoPago.TarjetaCredito or TipoPago.TarjetaDebito or TipoPago.MercadoPago;

        private static void ValidarTipoPagoTarjetaNoPermitidoEnVentaNueva(TipoPago tipoPago)
        {
            if (tipoPago == TipoPago.Tarjeta)
            {
                throw new InvalidOperationException(
                    "El medio de pago Tarjeta es historico y ambiguo. Use Tarjeta Credito o Tarjeta Debito.");
            }
        }

        private static void ValidarTipoPagoTarjetaNoPermitidoEnEdicion(
            TipoPago tipoPagoActual,
            TipoPago tipoPagoSolicitado)
        {
            if (tipoPagoSolicitado == TipoPago.Tarjeta && tipoPagoActual != TipoPago.Tarjeta)
            {
                throw new InvalidOperationException(
                    "El medio de pago Tarjeta es historico y ambiguo. Use Tarjeta Credito o Tarjeta Debito.");
            }
        }

        private static void ActualizarDatosTarjetaDesdeViewModel(
            DatosTarjeta destino,
            DatosTarjetaViewModel origen)
        {
            destino.ConfiguracionTarjetaId = origen.ConfiguracionTarjetaId;
            destino.ConfiguracionPagoPlanId = origen.ConfiguracionPagoPlanId;
            destino.NombreTarjeta = origen.NombreTarjeta;
            destino.TipoTarjeta = origen.TipoTarjeta;
            destino.CantidadCuotas = origen.CantidadCuotas;
            destino.ProductoCondicionPagoPlanId = origen.ProductoCondicionPagoPlanId;
            destino.TipoCuota = origen.TipoCuota;
            destino.NumeroAutorizacion = origen.NumeroAutorizacion;
            destino.Observaciones = origen.Observaciones;
        }

        private static string CrearNombrePlanPagoSnapshot(ConfiguracionPagoPlan plan)
        {
            if (!string.IsNullOrWhiteSpace(plan.Etiqueta))
                return plan.Etiqueta.Trim();

            return plan.CantidadCuotas == 1
                ? "1 pago"
                : $"{plan.CantidadCuotas} cuotas";
        }

        private async Task<ProductoCondicionPagoPlan> ValidarYObtenerPlanPagoAsync(int planId, TipoPago tipoPagoVenta)
        {
            var plan = await _context.ProductoCondicionPagoPlanes
                .Include(p => p.ProductoCondicionPago)
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == planId && !p.IsDeleted);

            if (plan == null)
                throw new InvalidOperationException("El plan de pago seleccionado no existe.");

            if (!plan.Activo)
                throw new InvalidOperationException("El plan de pago seleccionado no está disponible.");

            if (!TipoPagoRequiereDatosTarjeta(plan.ProductoCondicionPago.TipoPago))
                throw new InvalidOperationException("El plan seleccionado no corresponde a un medio de pago de tarjeta.");

            if (plan.ProductoCondicionPago.TipoPago != tipoPagoVenta)
                throw new InvalidOperationException("El plan seleccionado no corresponde al medio de pago elegido.");

            return plan;
        }

        #endregion

        #region Métodos de Cálculo - Crédito Personal

        /// <summary>
        /// VENTA-CREDITO-DATOS-HYDRATION: autoridad vigente para el detalle de crédito
        /// personal de una venta es <see cref="Credito"/> + <see cref="Credito.Cuotas"/>.
        /// La tabla legacy VentaCreditoCuotas (ya eliminada) no se lee más acá; ver
        /// auditoría VENTA-DETAILS-H2-AUDIT. Único consumidor de este
        /// método es <see cref="GetByIdAsync"/> (Venta/Details), por lo que no se mantiene
        /// fallback a la tabla legacy.
        ///
        /// Antes de que existan cuotas generadas (Credito.Estado == Configurado, aún sin
        /// confirmar la venta) los campos de plan (MontoAprobado, CantidadCuotas,
        /// TasaInteres, FechaPrimeraCuota) ya están persistidos y se devuelven tal cual;
        /// MontoCuota/TotalAPagar/InteresTotal/Cuotas quedan en su valor "aún no
        /// calculado" (0 / vacío) porque solo se completan en
        /// <c>VentaService.GenerarCuotasCreditoAsync</c> al confirmar la venta — no se
        /// recalculan acá para no inventar un cronograma que todavía no existe.
        /// </summary>
        public async Task<DatosCreditoPersonallViewModel?> ObtenerDatosCreditoVentaAsync(int ventaId)
        {
            var venta = await _context.Ventas
                .ConCreditosEnDolares()
                .AsNoTracking()
                .Include(v => v.Credito)
                    .ThenInclude(c => c!.Cliente)
                .Include(v => v.Credito)
                    .ThenInclude(c => c!.Cuotas.Where(cu => !cu.IsDeleted).OrderBy(cu => cu.NumeroCuota))
                .FirstOrDefaultAsync(v => v.Id == ventaId &&
                                          !v.IsDeleted &&
                                          v.CreditoId != null &&
                                          v.Credito != null &&
                                          !v.Credito.IsDeleted &&
                                          v.Credito.Cliente != null);

            if (venta?.Credito == null)
                return null;

            var credito = venta.Credito;
            var cuotas = credito.Cuotas.OrderBy(c => c.NumeroCuota).ToList();
            var cuotasGeneradas = cuotas.Count > 0;
            var montoAFinanciar = credito.MontoAprobado;
            var enDolares = credito.Modalidad == ModalidadCredito.Dolares;

            // Cronograma cuota-a-cuota: Saldo = capital remanente después de aplicar cada
            // cuota (amortización), reconstruido desde Cuota.MontoCapital porque la entidad
            // Cuota no persiste un saldo corrido propio.
            var saldoCorrido = montoAFinanciar;
            var saldoCorridoUsd = credito.MontoFinanciadoUsd ?? 0m;
            var cuotasViewModel = new List<VentaCreditoCuotaViewModel>();
            foreach (var cuota in cuotas)
            {
                saldoCorrido = Math.Max(0m, saldoCorrido - cuota.MontoCapital);
                if (enDolares)
                    saldoCorridoUsd = Math.Max(0m, saldoCorridoUsd - (cuota.MontoCapitalUsd ?? 0m));
                cuotasViewModel.Add(new VentaCreditoCuotaViewModel
                {
                    Moneda = credito.Modalidad,
                    MontoUsd = enDolares ? cuota.MontoTotalUsd : null,
                    SaldoUsd = enDolares ? saldoCorridoUsd : null,
                    MontoPagadoUsd = enDolares ? cuota.MontoPagadoUsd : null,
                    Id = cuota.Id,
                    VentaId = venta.Id,
                    CreditoId = cuota.CreditoId,
                    NumeroCuota = cuota.NumeroCuota,
                    FechaVencimiento = cuota.FechaVencimiento,
                    Monto = cuota.MontoTotal,
                    Saldo = saldoCorrido,
                    Pagada = cuota.Estado == EstadoCuota.Pagada,
                    FechaPago = cuota.FechaPago,
                    MontoPagado = cuota.MontoPagado
                });
            }

            var resultado = new DatosCreditoPersonallViewModel
            {
                CreditoId = credito.Id,
                CreditoNumero = credito.Numero,
                CreditoTotalAsignado = credito.MontoAprobado,
                CreditoDisponible = credito.SaldoPendiente,
                MontoAFinanciar = montoAFinanciar,
                CantidadCuotas = credito.CantidadCuotas,
                MontoCuota = credito.MontoCuota,
                TasaInteresMensual = credito.TasaInteres,
                TotalAPagar = credito.TotalAPagar,
                InteresTotal = cuotasGeneradas ? credito.TotalAPagar - montoAFinanciar : 0m,
                SaldoRestante = credito.SaldoPendiente,
                FechaPrimeraCuota = cuotasGeneradas
                    ? cuotas[0].FechaVencimiento
                    : credito.FechaPrimeraCuota ?? RelojComercial.Sistema.InicioDiaComercial.AddMonths(1),
                Cuotas = cuotasViewModel
            };

            if (enDolares)
            {
                // Dólares: el capital, las cuotas y los totales se informan en dólares; las columnas en pesos son el equivalente congelado al origen.
                // El anticipo se paga en pesos y es lo que NO se financió: total de la venta menos el monto financiado en pesos.
                resultado.Modalidad = ModalidadCredito.Dolares;
                resultado.TipoCambioOrigen = credito.TipoCambioOrigen;
                resultado.MontoAFinanciarUsd = credito.MontoFinanciadoUsd;
                resultado.MontoCuotaUsd = cuotasGeneradas ? cuotas[0].MontoTotalUsd : null;
                resultado.TotalAPagarUsd = cuotasGeneradas ? cuotas.Sum(c => c.MontoTotalUsd ?? 0m) : null;
                resultado.InteresTotalUsd = cuotasGeneradas ? cuotas.Sum(c => c.MontoInteresUsd ?? 0m) : null;
                resultado.SaldoRestanteUsd = credito.SaldoPendienteUsd;
                resultado.AnticipoPesos = Math.Max(0m, venta.Total - credito.MontoAprobado);
            }

            return resultado;
        }

        public async Task<CalculoTotalesVentaResponse> CalcularTotalesPreviewAsync(List<DetalleCalculoVentaRequest> detalles, decimal descuentoGeneral, bool descuentoEsPorcentaje)
        {
            return await CalcularTotalesInternoAsync(detalles, descuentoGeneral, descuentoEsPorcentaje);
        }

        public Task<CalculoTotalesVentaResponse> CalcularTotalesPreviewConPagoGlobalAsync(
            List<DetalleCalculoVentaRequest> detalles,
            decimal descuentoGeneral,
            bool descuentoEsPorcentaje,
            TipoPago tipoPago,
            int? configuracionTarjetaId,
            int? configuracionPagoPlanId)
        {
            return CalcularTotalesPreviewCoreAsync(
                detalles, descuentoGeneral, descuentoEsPorcentaje, tipoPago,
                configuracionTarjetaId, configuracionPagoPlanId, tipoEnvio: null, ventaId: null);
        }

        public async Task<CalculoTotalesVentaResponse> CalcularTotalesPreviewConServiciosAsync(CalcularTotalesVentaRequest request)
        {
            // Fase 4.9: con moneda comercial USD, los precios publicados en USD se llevan a pesos con la cotización del pacto ANTES de
            // calcular (mismo criterio que el guardado), así lo que se muestra es lo que se guarda.
            var (cotizacion, motivo, publicados) = await PrepararPreviewMonedaAsync(
                request.MonedaComercial, request.TipoPago, request.Detalles, request.VentaId);
            var response = await CalcularTotalesPreviewCoreAsync(
                request.Detalles, request.DescuentoGeneral, request.DescuentoEsPorcentaje, request.TipoPago,
                request.TarjetaId, request.ConfiguracionPagoPlanId, request.TipoEnvio, request.VentaId, request.DescuentosSoloLectura);
            response.Moneda = ResumirMoneda(response, request.MonedaComercial, request.Detalles, cotizacion, motivo, publicados);
            return response;
        }

        /// <summary>Precio publicado en USD de un producto (lista vigente o, si no hay lista, el del producto). Null si no tiene.</summary>
        private static decimal? UsdPublicado(PrecioVigenteResultado? precioVigente, Producto? producto) =>
            precioVigente is { EsFallbackProductoBase: false, PrecioListaUsd: { } usdLista } ? usdLista : producto?.PrecioVentaUsd;

        private async Task<(CotizacionPacto? Cotizacion, string? Motivo, HashSet<int> Publicados)> PrepararPreviewMonedaAsync(
            CodigoMoneda moneda, TipoPago tipoPago, List<DetalleCalculoVentaRequest> detalles, int? ventaId = null)
        {
            var publicados = new HashSet<int>();
            if (_cajaDolares is null || ProveedorPacto() is null)
                return (null, moneda == CodigoMoneda.USD ? "Las ventas en dólares no están disponibles en esta instalación." : null, publicados);
            // En pesos la cotización solo alimenta equivalentes informativos: no depende de ningún permiso.
            if (moneda == CodigoMoneda.USD && MotivoFacturacionUsdPendiente() is not null)
                return (null, CriteriosPendientesDolares.VentaEnDolaresPendiente, publicados);
            // Igual que al guardar (ExigirPermisoPactarSiSeElige): editar una venta que ya estaba pactada en dólares no exige el permiso.
            if (moneda == CodigoMoneda.USD
                && !_currentUserService.HasPermission(PermisosDolares.ModuloVentas, PermisosDolares.AccionPactarDolares)
                && !(ventaId is { } id && await _context.Ventas.AsNoTracking().AnyAsync(v => v.Id == id && v.MonedaComercial == CodigoMoneda.USD)))
                return (null, PermisosDolares.MotivoSinPactarDolares, publicados);
            var cotizacion = await ProveedorPacto()!.ObtenerVigenteAsync();
            if (cotizacion is null)
                return (null, CriteriosPendientesDolares.SinCotizacionAlDia, publicados);
            if (moneda != CodigoMoneda.USD)
                return (cotizacion, null, publicados);
            if (PactoVentaUsd.MotivoMedioNoPermitido(tipoPago) is { } medio)
                return (null, medio, publicados);

            if (!(await Moneda.ReferenciaMonetaria.LeerAsync(_context)).Dolarizado)
                return (cotizacion, null, publicados);
            var ids = detalles.Where(d => d.ProductoId > 0).Select(d => d.ProductoId).Distinct().ToList();
            var vigentes = await _precioVigenteResolver.ResolverBatchAsync(ids);
            var productos = await _context.Productos.AsNoTracking().Where(p => ids.Contains(p.Id))
                .Select(p => new { p.Id, p.PrecioVentaUsd }).ToDictionaryAsync(p => p.Id, p => p.PrecioVentaUsd);
            foreach (var detalle in detalles)
            {
                vigentes.TryGetValue(detalle.ProductoId, out var vigente);
                if (PactoVentaUsd.UsdPublicado(vigente, productos.GetValueOrDefault(detalle.ProductoId)) is { } usd)
                {
                    detalle.PrecioUnitario = PactoVentaUsd.PesosDesdeUsdPublicado(usd, cotizacion.Valor);
                    publicados.Add(detalle.ProductoId);
                }
            }
            return (cotizacion, null, publicados);
        }

        private static ResumenMonedaVentaResponse? ResumirMoneda(
            CalculoTotalesVentaResponse response, CodigoMoneda moneda, List<DetalleCalculoVentaRequest> detalles,
            CotizacionPacto? cotizacion, string? motivo, HashSet<int> publicados)
        {
            if (cotizacion is null && motivo is null)
                return null;
            var resumen = new ResumenMonedaVentaResponse { MonedaComercial = moneda.ToString(), Motivo = motivo };
            var totalPesos = response.TotalConAjustePagoGlobal ?? response.TotalConRecargoDebito ?? response.TotalConAjusteItems ?? response.Total;
            resumen.TotalPesos = totalPesos;
            if (cotizacion is null || motivo is not null)
                return resumen;

            var q = cotizacion.Valor;
            decimal? Usd(decimal pesos) => PactoVentaUsd.TotalUsd(pesos, q);
            resumen.Disponible = true;
            resumen.Cotizacion = q;
            resumen.CotizacionId = cotizacion.Id;
            resumen.CotizacionFuente = cotizacion.Fuente;
            resumen.CotizacionFechaUtc = cotizacion.FechaDatoUtc;
            resumen.TotalUsd = Usd(totalPesos);
            resumen.DescuentoUsd = response.DescuentoGeneralAplicado > 0m ? Usd(response.DescuentoGeneralAplicado) : null;
            var ajuste = response.AjustePagoGlobalAplicado != 0m ? response.AjustePagoGlobalAplicado : response.RecargoDebitoAplicado ?? 0m;
            resumen.AjusteMedioPagoPesos = ajuste != 0m ? ajuste : null;
            resumen.AjusteMedioPagoUsd = ajuste != 0m ? Usd(ajuste) : null;
            resumen.ArmadosUsd = response.TotalArmados > 0m ? Usd(response.TotalArmados) : null;
            resumen.EnvioUsd = response.ImporteEnvio > 0m ? Usd(response.ImporteEnvio) : null;
            for (var i = 0; i < detalles.Count && i < response.Detalles.Count; i++)
            {
                var d = detalles[i];
                var subtotal = response.Detalles[i].Subtotal; // sin el descuento general, que se muestra aparte (DescuentoUsd)
                resumen.Lineas.Add(new LineaMonedaVentaResponse
                {
                    ProductoId = d.ProductoId,
                    PrecioUnitarioPesos = d.PrecioUnitario,
                    PrecioUnitarioUsd = Usd(d.PrecioUnitario),
                    SubtotalPesos = subtotal,
                    SubtotalUsd = Usd(subtotal),
                    PrecioPublicadoUsd = publicados.Contains(d.ProductoId)
                });
            }
            return resumen;
        }

        private async Task<CalculoTotalesVentaResponse> CalcularTotalesPreviewCoreAsync(
            List<DetalleCalculoVentaRequest> detalles,
            decimal descuentoGeneral,
            bool descuentoEsPorcentaje,
            TipoPago tipoPago,
            int? configuracionTarjetaId,
            int? configuracionPagoPlanId,
            TipoServicioVenta? tipoEnvio,
            int? ventaId,
            bool descuentosSoloLectura = false)
        {
            var response = await CalcularTotalesInternoAsync(detalles, descuentoGeneral, descuentoEsPorcentaje, tipoEnvio, ventaId, descuentosSoloLectura);
            var plan = await ValidarYObtenerPlanPagoGlobalAsync(configuracionPagoPlanId, tipoPago, configuracionTarjetaId);

            if (plan == null)
            {
                // H10 (D4): Efectivo/Transferencia no eligen plan; el servidor aplica el de 1 pago configurado (como Create).
                var ajusteUnPago = await AjusteMedioUnPago.ResolverAsync(
                    _context, tipoPago, response.Total, CriterioFiscalRegistry.Vigente, response.TotalArmados + response.ImporteEnvio);
                if (ajusteUnPago != null)
                {
                    response.AjustePagoGlobalAplicado = ajusteUnPago.MontoAjuste;
                    response.PorcentajeAjustePagoGlobalAplicado = ajusteUnPago.PorcentajeAjuste;
                    response.TotalConAjustePagoGlobal = ajusteUnPago.TotalFinal;
                    response.Total = ajusteUnPago.TotalFinal;

                    // Misma discriminacion en neto e IVA que Create (DiscriminarRecargoEnNetoEIva): Subtotal + IVA = Total.
                    var ventaPreview = new Venta { Subtotal = response.Subtotal, IVA = response.IVA, Total = response.Total, CriterioFiscalVersion = CriterioFiscalRegistry.VersionVigente, AlicuotaServiciosSnapshot = CriterioFiscalRegistry.Vigente.AlicuotaServicios };
                    DiscriminarRecargoEnNetoEIva(ventaPreview, response.Detalles.Select(d => new VentaDetalle
                    {
                        PorcentajeIVA = d.PorcentajeIVA,
                        SubtotalFinal = d.SubtotalFinal,
                        SubtotalFinalNeto = d.SubtotalFinalNeto,
                        SubtotalFinalIVA = d.SubtotalFinalIVA
                    }), RedondearMoneda(response.TotalArmados + response.ImporteEnvio));
                    response.Subtotal = ventaPreview.Subtotal;
                    response.IVA = ventaPreview.IVA;
                }

                return response;
            }

            var resultado = ConfiguracionPagoGlobalRules.Calcular(new AjustePagoGlobalRequest
            {
                BaseVenta = response.Total,
                PorcentajeAjuste = plan.AjustePorcentaje,
                CantidadCuotas = plan.CantidadCuotas,
                MedioActivo = plan.ConfiguracionPago.Activo,
                TarjetaActiva = plan.ConfiguracionTarjeta?.Activa,
                PlanActivo = plan.Activo
            });

            if (!resultado.EsValido)
                throw new InvalidOperationException(resultado.Mensaje ?? "El plan global de pago no es valido.");

            response.AjustePagoGlobalAplicado = resultado.MontoAjuste;
            response.PorcentajeAjustePagoGlobalAplicado = resultado.PorcentajeAjuste;
            response.TotalConAjustePagoGlobal = resultado.TotalFinal;
            response.CantidadCuotasPagoGlobal = resultado.CantidadCuotas;
            response.ValorCuotaPagoGlobal = resultado.ValorCuota;
            response.NombrePlanPagoGlobal = CrearNombrePlanPagoSnapshot(plan);
            response.Total = TruncarAPesos(resultado.TotalFinal);
            response.TotalConAjustePagoGlobal = response.Total;

            return response;
        }

        #endregion

        #region Métodos Auxiliares - Cheques

        /// <summary>Tolerancia de centavos al comparar el monto del cheque con el total a cobrar (D3).</summary>
        internal const decimal ToleranciaMontoCheque = 0.01m;

        /// <summary>D3: la venta tiene un único medio de pago, así que el cheque debe cubrir exactamente el total a cobrar.</summary>
        internal static void ValidarMontoChequeContraTotal(decimal montoCheque, decimal totalACobrar, string prefijo)
        {
            if (Math.Abs(montoCheque - totalACobrar) > ToleranciaMontoCheque)
            {
                throw new InvalidOperationException(
                    $"{prefijo}: el monto del cheque ({montoCheque.ToString("C2", CultureInfo.GetCultureInfo("es-AR"))}) " +
                    $"debe coincidir con el total a cobrar de la venta ({totalACobrar.ToString("C2", CultureInfo.GetCultureInfo("es-AR"))}).");
            }
        }

        /// <summary>
        /// D3 + D6-c al guardar (Crear/Editar): monto == total a cobrar y banco+número no repetidos entre ventas vigentes.
        /// No hace nada si la venta no es con cheque o no trae datos (esa falta la rechaza el guardado/la confirmación).
        /// </summary>
        private async Task ValidarChequeContraVentaAsync(Venta venta, VentaViewModel viewModel)
        {
            if (viewModel.TipoPago != TipoPago.Cheque || viewModel.DatosCheque == null)
                return;

            var datos = viewModel.DatosCheque;
            ValidarMontoChequeContraTotal(datos.Monto, venta.TotalACobrar, "No se puede guardar la venta");
        }

        /// <summary>
        /// D6-c: banco + número (normalizados) no repetidos entre ventas vigentes ni en cuotas ya cobradas. Se llama DENTRO de la
        /// transacción que inserta el cheque, tras tomar el lock de aplicación de la clave: dos altas concurrentes del mismo cheque
        /// se serializan y la segunda ve a la primera. Sin transacción abierta no hay lock y el chequeo no es confiable (se exige).
        /// </summary>
        private async Task ValidarChequeDuplicadoBajoLockAsync(int ventaId, DatosChequeViewModel datos)
        {
            if (_context.Database.CurrentTransaction == null)
                throw new InvalidOperationException("El chequeo de cheque duplicado requiere una transacción abierta.");

            var banco = ChequeDuplicados.Normalizar(datos.Banco);
            var numero = ChequeDuplicados.Normalizar(datos.NumeroCheque);
            await ChequeDuplicados.BloquearAsync(_context, banco, numero);

            var duplicado = await _context.DatosCheque.AsNoTracking()
                .Where(d => !d.IsDeleted && d.VentaId != ventaId && d.Banco == banco && d.NumeroCheque == numero
                         && !d.Venta.IsDeleted && d.Venta.Estado != EstadoVenta.Cancelada)
                .Select(d => d.Venta.Numero)
                .FirstOrDefaultAsync();
            if (duplicado != null)
            {
                throw new InvalidOperationException(
                    $"El cheque {banco} N° {numero} ya está registrado en la venta {duplicado}. No se puede cobrar dos veces.");
            }

            // Solo lectura de cobros históricos de cuota con cheque (hoy ya no se pueden crear): no se reutiliza en una venta.
            if (await ChequeDuplicados.ExisteEnCuotasAsync(_context, banco, numero))
            {
                throw new InvalidOperationException(
                    $"El cheque {banco} N° {numero} ya se usó para cobrar una cuota. No se puede cobrar dos veces.");
            }
        }

        public async Task<bool> GuardarDatosChequeAsync(int ventaId, DatosChequeViewModel datosCheque)
        {
            var venta = await _context.Ventas
                .FirstOrDefaultAsync(v => v.Id == ventaId && !v.IsDeleted);
            if (venta == null)
                return false;

            var yaExiste = await _context.DatosCheque
                .AnyAsync(d => d.VentaId == ventaId && !d.IsDeleted);
            if (yaExiste)
                return false;

            var datosChequeEntity = _mapper.Map<DatosCheque>(datosCheque);
            datosChequeEntity.VentaId = ventaId;

            _context.DatosCheque.Add(datosChequeEntity);
            await _context.SaveChangesAsync();

            return true;
        }

        #endregion

        #region Métodos Privados - Helpers

        private async Task<string?> ObtenerUserIdActualAsync()
        {
            var userId = _currentUserService.GetUserId();

            // Fallback: si no hay claim de ID, buscar por username en DB
            if (userId == "system")
            {
                var userName = _currentUserService.GetUsername();
                if (userName != "Sistema")
                {
                    userId = await _context.Users
                        .AsNoTracking()
                        .Where(u => u.UserName == userName)
                        .Select(u => u.Id)
                        .FirstOrDefaultAsync();
                }
            }

            return userId;
        }

        // Regla de negocio: el vendedor de una venta es SIEMPRE el usuario logueado; no se delega
        // ni se puede elegir otro (un VendedorUserId que llegue en el formulario se ignora).
        private async Task<(string? UserId, string Nombre)> ResolverVendedorAsync(
            string? currentUserId,
            string currentUserName)
        {
            if (string.IsNullOrWhiteSpace(currentUserId))
            {
                currentUserId = await ObtenerUserIdActualAsync();
            }

            return (currentUserId, currentUserName);
        }

        /// <summary>
        /// Enforcement "cada usuario sobre su propia caja" para ventas: el vendedor de la venta
        /// debe estar asignado al padrón de la caja de la apertura. Los roles supervisores
        /// (SuperAdmin/Administrador/Gerente) están exentos. Estricto: caja sin padrón ⇒ solo supervisor.
        /// El padrón se gestiona desde la edición de caja (CajaVendedores).
        /// </summary>
        private async Task ValidarVendedorHabilitadoEnCajaAsync(string? vendedorUserId, int cajaId)
        {
            // El vendedor siempre es el usuario logueado. Los roles supervisores —los mismos que
            // antes podían delegar vendedor— quedan exentos del padrón para no bloquearse a sí mismos.
            if (_currentUserService.IsInRole(Roles.SuperAdmin)
                || _currentUserService.IsInRole(Roles.Administrador)
                || _currentUserService.IsInRole(Roles.Gerente))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(vendedorUserId))
            {
                return;
            }

            var habilitado = await _context.CajaVendedores
                .AsNoTracking()
                .AnyAsync(cv => cv.CajaId == cajaId
                                && cv.VendedorUserId == vendedorUserId
                                && !cv.IsDeleted);

            if (!habilitado)
            {
                throw new InvalidOperationException(
                    "El vendedor no está habilitado para vender en esta caja. " +
                    "Asigná el vendedor a la caja desde la edición de caja.");
            }
        }

        private IQueryable<Venta> AplicarFiltros(IQueryable<Venta> query, VentaFilterViewModel? filter)
        {
            if (filter == null)
                return query;

            if (filter.ClienteId.HasValue)
                query = query.Where(v => v.ClienteId == filter.ClienteId.Value);

            if (!string.IsNullOrEmpty(filter.Numero))
                query = query.Where(v => v.Numero.Contains(filter.Numero));

            // «Pérez Juan» y «Juan Pérez» encuentran al mismo cliente: cada palabra tiene que estar en algún campo.
            foreach (var palabra in (filter.Buscar ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(6))
            {
                query = query.Where(v => v.Numero.Contains(palabra)
                    || (v.Cliente != null && (v.Cliente.Nombre.Contains(palabra)
                        || v.Cliente.Apellido.Contains(palabra)
                        || v.Cliente.NumeroDocumento.Contains(palabra))));
            }

            // P-02 / C15: el filtro son DÍAS comerciales argentinos; FechaVenta es un instante UTC. «Hasta» incluye el día completo.
            if (filter.FechaDesde.HasValue)
            {
                var desdeUtc = FechaComercial.InicioDiaUtc(filter.FechaDesde.Value);
                query = query.Where(v => v.FechaVenta >= desdeUtc);
            }

            if (filter.FechaHasta.HasValue)
            {
                var hastaExclusivoUtc = FechaComercial.InicioDiaUtc(filter.FechaHasta.Value.Date.AddDays(1));
                query = query.Where(v => v.FechaVenta < hastaExclusivoUtc);
            }

            if (filter.Estado.HasValue)
                query = query.Where(v => v.Estado == filter.Estado.Value);

            if (filter.TipoPago.HasValue)
                query = query.Where(v => v.TipoPago == filter.TipoPago.Value);

            if (filter.EstadoAutorizacion.HasValue)
                query = query.Where(v => v.EstadoAutorizacion == filter.EstadoAutorizacion.Value);

            if (filter.EstadoEnvio.HasValue)
                query = query.Where(v => v.Envio != null && v.Envio.Estado == filter.EstadoEnvio.Value);

            return query;
        }

        /// <summary>
        /// El lock de fila de la venta (ExecuteUpdate de UpdatedAt) cambia su RowVersion en la base sin pasar por el
        /// change tracker. Si la venta ya estaba rastreada en este contexto (p. ej. Edit la actualiza y luego confirma en
        /// la misma request), CargarVentaCompleta devolvería esa instancia con el RowVersion viejo y el siguiente
        /// SaveChanges fallaría con DbUpdateConcurrencyException ("el stock fue modificado por otro usuario").
        /// Recargar la instancia rastreada deja su RowVersion alineado con el lock recién tomado.
        /// </summary>
        private async Task RefrescarVentaRastreadaTrasLockAsync(int ventaId)
        {
            var rastreada = _context.ChangeTracker.Entries<Venta>().FirstOrDefault(e => e.Entity.Id == ventaId);
            if (rastreada != null)
                await rastreada.ReloadAsync();
        }

        public async Task<IReadOnlyList<Models.NotaCreditoDisponibleDto>> ObtenerNotasCreditoDisponiblesAsync(int clienteId)
        {
            var ahora = DateTime.UtcNow;
            return await _context.NotasCredito
                .AsNoTracking()
                .Where(nc => nc.ClienteId == clienteId
                             && !nc.IsDeleted
                             && (nc.MontoTotal - nc.MontoUtilizado) > 0m
                             && (nc.FechaVencimiento == null || nc.FechaVencimiento >= ahora)
                             && (nc.Estado == EstadoNotaCredito.Vigente || nc.Estado == EstadoNotaCredito.UtilizadaParcialmente)
                             && !_context.Devoluciones.Any(d => d.Id == nc.DevolucionId
                                 && NotaCreditoCanje.EstadosOrigenNoConcretados.Contains(d.Venta.Estado)))
                .OrderBy(nc => nc.FechaEmision)
                .Select(nc => new Models.NotaCreditoDisponibleDto(
                    nc.Id, nc.NumeroNotaCredito, nc.MontoTotal - nc.MontoUtilizado, nc.FechaEmision, nc.FechaVencimiento))
                .ToListAsync();
        }

        private async Task<Venta?> CargarVentaCompleta(int id)
        {
            return await _context.Ventas
                .ConCreditosEnDolares()
                .Include(v => v.Detalles.Where(d => !d.IsDeleted && d.Producto != null && !d.Producto.IsDeleted)).ThenInclude(d => d.Producto)
                .Include(v => v.DatosTarjeta)
                .Include(v => v.DatosCheque)
                .Include(v => v.Envio)
                .Include(v => v.Credito)
                .Include(v => v.Cliente)
                .FirstOrDefaultAsync(v =>
                    v.Id == id &&
                    !v.IsDeleted &&
                    // H-24: las ventas de clientes dados de baja siguen visibles (histórico)
                    (v.Credito == null || (!v.Credito.IsDeleted && v.Credito.Cliente != null)));
        }

        private async Task<Venta?> ObtenerVentaPendienteAutorizacionAsync(int id)
        {
            var venta = await _context.Ventas
                .FirstOrDefaultAsync(v => v.Id == id && !v.IsDeleted);
            if (venta == null)
                return null;

            _validator.ValidarEstadoAutorizacion(venta, EstadoAutorizacionVenta.PendienteAutorizacion);
            return venta;
        }

        #region Trazabilidad individual (Fase 8.2.E)

        // Valida trazabilidad desde el viewmodel antes de persistir (usado en UpdateAsync). Fase 8.2.S.
        // Acumula todos los motivos y lanza una sola excepción: el operador ve de una vez todas
        // las líneas a corregir en lugar de descubrirlas de a una, guardado por guardado.
        private async Task ValidarTrazabilidadDetallesVMAsync(int ventaId, List<VentaDetalleViewModel> detallesVM)
        {
            var motivos = new List<string>();
            var marcadasAntes = await UnidadesMarcadasAntesDeConfirmarAsync(ventaId);

            var unidadIds = detallesVM
                .Where(d => d.ProductoUnidadId.HasValue)
                .Select(d => d.ProductoUnidadId!.Value)
                .ToList();

            var duplicadas = unidadIds
                .GroupBy(id => id)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();

            if (duplicadas.Any())
                motivos.Add(
                    $"La venta contiene unidades duplicadas en distintas líneas: {string.Join(", ", duplicadas)}.");

            foreach (var detalleVM in detallesVM)
            {
                var producto = await _context.Productos
                    .FirstOrDefaultAsync(p => p.Id == detalleVM.ProductoId && !p.IsDeleted);
                if (producto == null)
                    continue;

                var motivo = await ObtenerMotivoTrazabilidadInvalidaAsync(detalleVM, producto, marcadasAntes);
                if (motivo != null)
                    motivos.Add(motivo);
            }

            if (motivos.Count > 0)
                throw new InvalidOperationException(string.Join(" ", motivos));
        }

        /// <summary>
        /// Devuelve el motivo por el que una línea incumple las reglas de trazabilidad, o null si
        /// es válida. Los mensajes están redactados para el operador: dicen qué falla y cómo
        /// resolverlo desde la pantalla de venta.
        /// </summary>
        private async Task<string?> ObtenerMotivoTrazabilidadInvalidaAsync(
            VentaDetalleViewModel detalleVM,
            Producto producto,
            IReadOnlySet<int> marcadasAntes)
        {
            if (detalleVM.ProductoUnidadId.HasValue)
            {
                // Venta con unidad física: válida tanto para RequiereNumeroSerie=true como false
                var unidad = await _context.ProductoUnidades
                    .FirstOrDefaultAsync(u => u.Id == detalleVM.ProductoUnidadId.Value && !u.IsDeleted);

                if (unidad == null)
                    return "La unidad seleccionada no está disponible para la venta.";

                if (unidad.ProductoId != detalleVM.ProductoId)
                    return $"La unidad '{unidad.CodigoInternoUnidad}' no pertenece al producto '{producto.Nombre}'.";

                if (unidad.Estado != EstadoUnidad.EnStock && !marcadasAntes.Contains(unidad.Id))
                    return $"La unidad '{unidad.CodigoInternoUnidad}' no está disponible (estado: {unidad.Estado}).";

                if (detalleVM.Cantidad != 1)
                    return $"Una unidad física seleccionada solo puede venderse con cantidad 1. Producto: '{producto.Nombre}'.";

                return null;
            }

            if (producto.RequiereNumeroSerie)
            {
                // Modo estricto: exige unidad física siempre
                return $"Este producto requiere unidad física. Seleccioná una unidad registrada para venderlo. Producto: '{producto.Nombre}'.";
            }

            // Modo flexible sin unidad física: validar stock no trazado
            var unidadesEnStock = await _context.ProductoUnidades
                .CountAsync(u => u.ProductoId == detalleVM.ProductoId
                              && u.Estado == EstadoUnidad.EnStock
                              && !u.IsDeleted);

            var stockNoTrazado = producto.StockActual - unidadesEnStock;

            if (stockNoTrazado >= detalleVM.Cantidad)
                return null;

            var contexto =
                $"Producto: '{producto.Nombre}' (stock común: {stockNoTrazado:0.##}, " +
                $"pedido: {detalleVM.Cantidad}, unidades identificadas: {unidadesEnStock}).";

            // Con unidades físicas registradas el operador sí tiene salida desde la pantalla:
            // elegir en la línea una de esas unidades.
            return unidadesEnStock > 0
                ? $"No alcanza el stock común. {contexto} Elegí una unidad identificada en ese producto."
                : $"No alcanza el stock común. {contexto} Registrá el ingreso de stock del producto antes de guardar.";
        }

        private async Task ValidarUnidadesTrazablesAsync(Venta venta, IReadOnlySet<int> marcadasAntes)
        {
            var detallesActivos = venta.Detalles.Where(d => !d.IsDeleted).ToList();

            var unidadesInformadas = detallesActivos
                .Where(d => d.ProductoUnidadId.HasValue)
                .Select(d => d.ProductoUnidadId!.Value)
                .ToList();

            var duplicadas = unidadesInformadas
                .GroupBy(id => id)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();

            if (duplicadas.Any())
                throw new InvalidOperationException(
                    $"La venta contiene unidades duplicadas en distintas líneas: {string.Join(", ", duplicadas)}.");

            foreach (var detalle in detallesActivos)
            {
                var producto = detalle.Producto;
                if (producto == null)
                    continue;

                if (detalle.ProductoUnidadId.HasValue)
                {
                    // Venta con unidad física: válida tanto para RequiereNumeroSerie=true como false
                    var unidad = await _context.ProductoUnidades
                        .FirstOrDefaultAsync(u => u.Id == detalle.ProductoUnidadId.Value && !u.IsDeleted);

                    if (unidad == null)
                        throw new InvalidOperationException(
                            $"La unidad seleccionada no está disponible para la venta.");

                    if (unidad.ProductoId != detalle.ProductoId)
                        throw new InvalidOperationException(
                            $"La unidad '{unidad.CodigoInternoUnidad}' no pertenece al producto '{producto.Nombre}'.");

                    if (unidad.Estado != EstadoUnidad.EnStock && !marcadasAntes.Contains(unidad.Id))
                        throw new InvalidOperationException(
                            $"La unidad '{unidad.CodigoInternoUnidad}' no está disponible (estado: {unidad.Estado}).");

                    if (detalle.Cantidad != 1)
                        throw new InvalidOperationException(
                            $"Una unidad física seleccionada solo puede venderse con cantidad 1. Producto: '{producto.Nombre}'.");
                }
                else if (producto.RequiereNumeroSerie)
                {
                    // Modo estricto: exige unidad física siempre
                    throw new InvalidOperationException(
                        $"Este producto requiere unidad física. Seleccioná una unidad registrada para venderlo. Producto: '{producto.Nombre}'.");
                }
                else
                {
                    // Modo flexible sin unidad física: validar stock no trazado
                    var unidadesEnStock = await _context.ProductoUnidades
                        .CountAsync(u => u.ProductoId == detalle.ProductoId
                                      && u.Estado == EstadoUnidad.EnStock
                                      && !u.IsDeleted);

                    var stockNoTrazado = producto.StockActual - unidadesEnStock;

                    if (stockNoTrazado < detalle.Cantidad)
                        throw new InvalidOperationException(
                            $"No alcanza el stock común. Elegí una unidad identificada en ese producto. " +
                            $"Producto: '{producto.Nombre}' (stock común: {stockNoTrazado}, pedido: {detalle.Cantidad}).");
                }
            }
        }

        private async Task MarcarUnidadesVendidasAsync(Venta venta, IReadOnlySet<int> marcadasAntes)
        {
            if (_productoUnidadService == null)
                return;

            var usuario = _currentUserService.GetUsername();
            var lineas = venta.Detalles.Where(d => !d.IsDeleted && d.ProductoUnidadId.HasValue).ToList();

            foreach (var detalle in lineas)
            {
                var unidadId = detalle.ProductoUnidadId!.Value;
                if (marcadasAntes.Contains(unidadId))
                {
                    // Ya Vendida por la conversión anterior, con su movimiento: no se marca otra vez. Queda ligada a la línea vigente (una
                    // edición recrea las líneas) y al cliente de la venta.
                    var yaVendida = await _context.ProductoUnidades.FirstAsync(u => u.Id == unidadId);
                    yaVendida.VentaDetalleId = detalle.Id;
                    yaVendida.ClienteId = venta.ClienteId;
                    continue;
                }

                await _productoUnidadService.MarcarVendidaAsync(
                    unidadId,
                    detalle.Id,
                    venta.ClienteId,
                    usuario);
            }

            // La que una edición quitó de la venta antes de confirmarla vuelve a stock.
            foreach (var quitada in marcadasAntes.Where(id => lineas.All(d => d.ProductoUnidadId != id)))
            {
                await _productoUnidadService.RevertirVentaAsync(
                    quitada,
                    "Unidad quitada de la venta antes de confirmarla",
                    usuario,
                    $"ConfirmacionVenta:{venta.Id}");
            }
        }

        private static bool EstaSinConfirmar(EstadoVenta estado) =>
            estado is EstadoVenta.Cotizacion or EstadoVenta.Presupuesto
                or EstadoVenta.PendienteRequisitos or EstadoVenta.PendienteFinanciacion;

        /// <summary>
        /// Unidades que la conversión desde el Cotizador marcó Vendidas con la regla anterior al cierre del 2026-12-15 (la conversión las
        /// marcaba al crear la venta, sin confirmarla): Vendidas y ligadas a una línea de esta venta, vigente o dada de baja por una edición.
        /// Solo se consulta para una venta sin confirmar; con la regla vigente no hay ninguna. La confirmación y la edición las aceptan como
        /// propias; una unidad Vendida ligada a otra venta sigue rechazada.
        /// </summary>
        private async Task<IReadOnlySet<int>> UnidadesMarcadasAntesDeConfirmarAsync(int ventaId) =>
            (await _context.ProductoUnidades
                .AsNoTracking()
                .Where(u => !u.IsDeleted && u.Estado == EstadoUnidad.Vendida
                         && u.VentaDetalle != null && u.VentaDetalle.VentaId == ventaId)
                .Select(u => u.Id)
                .ToListAsync())
            .ToHashSet();

        /// <summary>Venta sin confirmar que se cancela: devuelve a stock las unidades marcadas con la regla anterior (sin tocar el stock agregado).</summary>
        private async Task DevolverUnidadesMarcadasAntesDeConfirmarAsync(int ventaId, string motivo, string origen)
        {
            if (_productoUnidadService == null)
                return;

            var usuario = _currentUserService.GetUsername();
            foreach (var unidadId in await UnidadesMarcadasAntesDeConfirmarAsync(ventaId))
                await _productoUnidadService.RevertirVentaAsync(unidadId, motivo, usuario, $"{origen}:{ventaId}");
        }

        private async Task RevertirUnidadesVentaAsync(Venta venta, string motivo, string origen = "CancelacionVenta")
        {
            if (_productoUnidadService == null)
                return;

            var detalleIds = venta.Detalles
                .Where(d => venta.IsDeleted || !d.IsDeleted)
                .Select(d => d.Id)
                .ToList();

            if (!detalleIds.Any())
                return;

            var usuario = _currentUserService.GetUsername();

            var unidades = await _context.ProductoUnidades
                .Where(u => u.VentaDetalleId.HasValue
                         && detalleIds.Contains(u.VentaDetalleId.Value)
                         && u.Estado == EstadoUnidad.Vendida
                         && !u.IsDeleted)
                .ToListAsync();

            foreach (var unidad in unidades)
            {
                await _productoUnidadService.RevertirVentaAsync(
                    unidad.Id,
                    motivo,
                    usuario,
                    $"{origen}:{venta.Id}");
            }
        }

        private static void DesvincularUnidadesDeDetallesCancelados(Venta venta)
        {
            foreach (var detalle in venta.Detalles.Where(d => !d.IsDeleted && d.ProductoUnidadId.HasValue))
            {
                detalle.ProductoUnidadId = null;
            }
        }

        #endregion

        /// <summary>
        /// Bruto de la línea (precio × cantidad) menos el descuento porcentual (0-100) de línea
        /// aplicado sobre ese bruto. VENTA-CREDITO-ELEGIBILIDAD-DESCUENTO-FIX: única fórmula para
        /// "Descuento" de línea en las cuatro autoridades de VentaService (persistencia,
        /// preview síncrono legacy, preview asíncrono y fallback de GetTotalVentaAsync). El
        /// porcentaje se clampea a [0,100] como defensa adicional a la validación de rango de los
        /// DTOs públicos (DetalleCalculoVentaRequest, VentaDetalleViewModel).
        /// </summary>
        private static decimal CalcularSubtotalLineaConDescuento(decimal precioUnitario, decimal cantidad, decimal descuentoPorcentaje)
        {
            var bruto = precioUnitario * cantidad;
            var porcentaje = Math.Clamp(descuentoPorcentaje, 0m, 100m);
            var descuentoImporte = bruto * porcentaje / 100m;
            return Math.Max(0m, bruto - descuentoImporte);
        }

        /// <summary>
        /// Regla de negocio: el total de una venta se lleva a pesos enteros con el criterio fiscal de la venta: V1 trunca (9,99 → 9);
        /// V2 redondea comercialmente (hasta $0,50 hacia abajo, desde $0,51 hacia arriba).
        /// </summary>
        private static decimal TruncarAPesos(decimal value, Venta? venta = null) =>
            CriterioDe(venta).TruncarAPesos(value);

        /// <summary>P-02 / P5: criterio fiscal de la operación (su versión persistida); sin operación, el vigente.</summary>
        private static ICriterioFiscal CriterioDe(Venta? venta) =>
            venta == null ? CriterioFiscalRegistry.Vigente : CriterioFiscalRegistry.Resolver(venta);

        #region Permiso independiente de descuentos (ventas.discount)

        // DESCUENTO-PERMISO-01: otorgar, subir o modificar un descuento comercial manual (de línea
        // o general) requiere ventas.discount, un permiso independiente: ni ventas.create/update ni
        // invoice lo implican. La decisión la toma SIEMPRE el servidor con el usuario autenticado;
        // ningún campo oculto ni bandera del navegador la sustituye. Sin permiso:
        //  - Create: cualquier descuento ≠ 0 se rechaza.
        //  - Update: los descuentos persistidos se CONSERVAN (el formulario sin permiso los muestra en
        //    solo lectura y los envía en 0: la reconstrucción de detalles no debe borrarlos);
        //    un valor entrante distinto de 0 y de lo persistido se rechaza.
        //  - Preview: igual que Update, resolviendo lo persistido por (ventaId, producto).
        // Los ajustes del medio de pago (recargo/descuento por plan) son otro concepto y NO pasan
        // por esta política: no son descuentos comerciales manuales.

        private bool PuedeAplicarDescuentos() =>
            _currentUserService.HasPermission(
                VentaConstants.PermisoDescuento.Modulo,
                VentaConstants.PermisoDescuento.Accion);

        private DescuentoNoAutorizadoException CrearRechazoDescuentoNoAutorizado(string contexto)
        {
            _logger.LogWarning(
                "Intento de aplicar o modificar descuentos sin el permiso {Permiso}. Usuario:{Usuario} Contexto:{Contexto}",
                VentaConstants.PermisoDescuento.Claim,
                _currentUserService.GetUsername(),
                contexto);

            return new DescuentoNoAutorizadoException(VentaConstants.PermisoDescuento.MensajeSinPermiso);
        }

        /// <summary>
        /// Create sin permiso: no existe descuento persistido que conservar, así que todo descuento
        /// (general o de línea) debe llegar en 0.
        /// </summary>
        private void ExigirSinDescuentosSinPermiso(VentaViewModel viewModel)
        {
            if (viewModel.Descuento != 0m || viewModel.Detalles.Any(d => d.Descuento != 0m))
            {
                throw CrearRechazoDescuentoNoAutorizado("Create");
            }
        }

        /// <summary>
        /// Update sin permiso: reemplaza los descuentos entrantes por los persistidos. Debe correr
        /// ANTES de <see cref="ActualizarDetalles"/> (que hace soft-delete + recreate) y de
        /// <see cref="ActualizarDatosVenta"/>.
        /// </summary>
        private void ConservarDescuentosPersistidosSinPermiso(Venta venta, VentaViewModel viewModel)
        {
            viewModel.Descuento = ResolverDescuentoSinPermiso(
                viewModel.Descuento, venta.Descuento, "Update/general");

            var resueltos = ResolverDescuentosLineaSinPermiso(
                viewModel.Detalles.Select(d => (d.Id, d.ProductoId, (decimal)d.Cantidad, d.Descuento)).ToList(),
                venta.Detalles.Where(d => !d.IsDeleted),
                "Update/linea");

            for (var i = 0; i < viewModel.Detalles.Count; i++)
            {
                viewModel.Detalles[i].Descuento = resueltos[i];
            }
        }

        /// <summary>
        /// Valor entrante == 0 → "no enviado", se conserva lo persistido; == persistido → sin
        /// cambio; cualquier otro valor intenta crear/modificar un descuento y se rechaza.
        /// </summary>
        private decimal ResolverDescuentoSinPermiso(decimal entrante, decimal persistido, string contexto)
        {
            if (entrante == 0m || entrante == persistido)
            {
                return persistido;
            }

            throw CrearRechazoDescuentoNoAutorizado(contexto);
        }

        /// <summary>
        /// Resuelve el descuento de cada línea entrante contra las líneas persistidas de la venta:
        /// 1) por Id exacto (misma venta, mismo producto, cada Id una sola vez; es lo que envía el wizard);
        /// 2) para las líneas sin Id válido, por producto SOLO si no hay ambigüedad (una línea entrante y
        ///    una persistida sin usar), o si ninguna persistida pendiente de ese producto tiene descuento;
        /// 3) una línea sin correspondiente persistido (producto nuevo) solo admite 0.
        /// Si hay descuentos persistidos que no pueden asignarse de forma unívoca se rechaza (fail-closed):
        /// emparejar "por orden" podía trasladar el descuento de una línea borrada a otra del mismo producto.
        /// Tampoco se puede AUMENTAR la cantidad de una línea con descuento: el porcentaje se conserva, pero
        /// el importe descontado crecería con las unidades agregadas (las unidades extra van en una línea nueva).
        /// </summary>
        private List<decimal> ResolverDescuentosLineaSinPermiso(
            IReadOnlyList<(int Id, int ProductoId, decimal Cantidad, decimal Descuento)> entrantes,
            IEnumerable<VentaDetalle> persistidas,
            string contexto)
        {
            var persistidasLista = persistidas.OrderBy(d => d.Id).ToList();
            var usadas = new HashSet<int>();
            var asignado = new decimal?[entrantes.Count];
            var cantidadPersistida = new decimal[entrantes.Count];

            for (var i = 0; i < entrantes.Count; i++)
            {
                var entrante = entrantes[i];
                if (entrante.Id <= 0)
                {
                    continue;
                }

                var persistida = persistidasLista.FirstOrDefault(p =>
                    p.Id == entrante.Id && p.ProductoId == entrante.ProductoId && !usadas.Contains(p.Id));
                if (persistida != null)
                {
                    usadas.Add(persistida.Id);
                    asignado[i] = persistida.Descuento;
                    cantidadPersistida[i] = persistida.Cantidad;
                }
            }

            foreach (var grupo in Enumerable.Range(0, entrantes.Count)
                         .Where(i => asignado[i] == null)
                         .GroupBy(i => entrantes[i].ProductoId))
            {
                var indices = grupo.ToList();
                var pendientes = persistidasLista
                    .Where(p => p.ProductoId == grupo.Key && !usadas.Contains(p.Id))
                    .ToList();

                if (pendientes.Count == 0 || pendientes.All(p => p.Descuento == 0m))
                {
                    // Línea nueva, o producto sin descuentos persistidos que preservar ni mezclar.
                    indices.ForEach(i => asignado[i] = 0m);
                }
                else if (indices.Count == 1 && pendientes.Count == 1)
                {
                    usadas.Add(pendientes[0].Id);
                    asignado[indices[0]] = pendientes[0].Descuento;
                    cantidadPersistida[indices[0]] = pendientes[0].Cantidad;
                }
                else
                {
                    throw new InvalidOperationException(
                        "No se puede determinar a qué línea corresponde cada descuento existente de este producto. Recargá la venta e intentá nuevamente.");
                }
            }

            var resueltos = new List<decimal>(entrantes.Count);
            for (var i = 0; i < entrantes.Count; i++)
            {
                var descuento = ResolverDescuentoSinPermiso(entrantes[i].Descuento, asignado[i] ?? 0m, contexto);

                if (descuento > 0m && entrantes[i].Cantidad > cantidadPersistida[i])
                {
                    _logger.LogWarning(
                        "Intento de aumentar la cantidad de una línea con descuento sin el permiso {Permiso}. Usuario:{Usuario} Contexto:{Contexto}",
                        VentaConstants.PermisoDescuento.Claim,
                        _currentUserService.GetUsername(),
                        contexto);
                    throw new DescuentoNoAutorizadoException(
                        "No tenés permiso para aumentar la cantidad de una línea con descuento. Agregá las unidades como una línea nueva o pedí a un usuario con permiso de descuentos que la modifique.");
                }

                resueltos.Add(descuento);
            }

            return resueltos;
        }

        #endregion

        /// <summary>
        /// FIN-R2: rechaza descuentos que no pueden representarse de forma coherente. Antes se persistían
        /// tal cual y solo se recortaban al calcular (Descuento=999999 → Total=0 con Descuento=999999 en
        /// la fila; Descuento negativo → total sin cambios con Descuento negativo persistido). No
        /// introduce umbrales: solo exige 0 ≤ descuento de línea ≤ 100 % y 0 ≤ descuento general ≤ subtotal
        /// de productos (igual que CotizacionPagoCalculator). El descuento igual al subtotal (100 %) sigue
        /// permitido, como ya lo permite el descuento de línea del 100 %.
        /// </summary>
        private static void ValidarDescuentosVenta(Venta venta, List<VentaDetalle> detallesActivos, bool descuentoGeneralConservado = false)
        {
            if (detallesActivos.Any(d => d.Descuento < 0m || d.Descuento > 100m))
            {
                throw new InvalidOperationException("El descuento de línea debe estar entre 0 y 100.");
            }

            if (venta.Descuento < 0m)
            {
                throw new InvalidOperationException("El descuento general no puede ser negativo.");
            }

            var subtotalProductos = RedondearMoneda(detallesActivos.Sum(d => d.Subtotal));
            if (RedondearMoneda(venta.Descuento) > subtotalProductos)
            {
                throw new InvalidOperationException(descuentoGeneralConservado
                    ? "La venta tiene un descuento general que supera el subtotal resultante de los productos. Pedí a un usuario con permiso de descuentos que lo ajuste antes de guardar."
                    : "El descuento general no puede superar el subtotal de los productos.");
            }
        }

        /// <summary>
        /// Descuenta los centavos truncados del IVA (y, si no alcanza, del neto) para que
        /// Subtotal + IVA siga cerrando contra el Total redondeado.
        /// </summary>
        private static (decimal Subtotal, decimal IVA) AbsorberTruncadoEnNetoEIva(decimal subtotal, decimal iva, decimal truncado)
        {
            // Residuo negativo (solo criterio fiscal V2: total redondeado hacia arriba): ver RecargoMedioPagoIva.AbsorberRedondeo.
            if (truncado < 0m)
            {
                var (neto, ivaAjustado) = RecargoMedioPagoIva.AbsorberRedondeo(subtotal, iva, truncado);
                return (neto, ivaAjustado);
            }

            var deIva = Math.Min(truncado, iva);
            return (subtotal - (truncado - deIva), iva - deIva);
        }

        /// <summary>
        /// H10 (D4 de docs/iva-recargos-verificacion.md). Aplica sobre <see cref="Venta.Total"/> (base limpia, recién salida de
        /// <c>CalcularTotales</c>) el descuento o recargo del plan general de 1 pago de Efectivo / Transferencia: misma fuente
        /// (<see cref="AjusteMedioUnPago"/>) que usa la conversión de una cotización, de modo que una venta directa y una venta
        /// cotizada con el mismo medio cobran el mismo importe. Deja el porcentaje y el monto persistidos (los lee la caja y el
        /// comprobante) o ambos en null si no hay plan, el ajuste es 0 o el medio no es Efectivo/Transferencia. No es idempotente
        /// sobre un Total ya ajustado: se llama una vez por operación, justo después de <c>CalcularTotales</c>.
        /// </summary>
        private async Task AplicarAjusteMedioUnPagoAsync(Venta venta, decimal importeEnvio = 0m)
        {
            venta.AjusteMedioPagoPorcentaje = null;
            venta.AjusteMedioPagoMonto = null;
            if (!AjusteMedioUnPago.Aplica(venta.TipoPago))
                return;

            var ajuste = await AjusteMedioUnPago.ResolverAsync(
                _context, venta.TipoPago, venta.Total, CriterioDe(venta),
                RedondearMoneda(venta.Detalles.Where(d => !d.IsDeleted).Sum(d => d.ArmadoSubtotal) + importeEnvio));
            if (ajuste == null)
                return;

            venta.AjusteMedioPagoPorcentaje = ajuste.PorcentajeAjuste;
            venta.AjusteMedioPagoMonto = ajuste.MontoAjuste;
            venta.Total = ajuste.TotalFinal;
        }

        /// <summary>
        /// H5-I: el ajuste del medio de pago (débito, tarjeta en cuotas con interés, recargo o descuento de
        /// Efectivo/Transferencia) forma parte del total cobrado y se discrimina con IVA: Subtotal + IVA == Total.
        /// Detecta el ajuste como <c>Total - (Subtotal + IVA)</c> (CalcularTotales deja Subtotal + IVA == total de los ítems
        /// truncado) y lo reparte entre alícuotas proporcionalmente al bruto de cada una (<see cref="RecargoMedioPagoIva"/>).
        /// Un recargo suma neto e IVA; un descuento los resta (reduce la base imponible, igual que un descuento de línea).
        /// Idempotente: tras aplicarlo la diferencia es 0. No toca ventas de cotización con Subtotal bruto (convención
        /// distinta, Subtotal + IVA &gt; Total): esas se normalizan con <see cref="NormalizarNetoEIvaDesdeTotal"/>.
        /// </summary>
        /// <summary>Bruto exacto de armados + envío de la venta (con IVA incluido), tal como lo suman <c>CalcularTotales</c> y la conversión.</summary>
        private static decimal ServiciosExactos(Venta venta, decimal importeEnvio) =>
            RedondearMoneda(venta.Detalles.Where(d => !d.IsDeleted).Sum(d => d.ArmadoSubtotal) + importeEnvio);

        internal static void DiscriminarRecargoEnNetoEIva(Venta venta, IEnumerable<VentaDetalle> detalles, decimal? serviciosExactos = null)
        {
            var lineas = detalles.Where(d => !d.IsDeleted).ToList();
            var baseNetoIva = venta.Subtotal + venta.IVA;
            var ajuste = venta.Total - baseNetoIva;
            if (Math.Abs(ajuste) < 0.005m || baseNetoIva <= 0m)
                return;

            // Convención de CalcularTotales: Subtotal = Σ neto final (+ neto de servicios). Si no coincide (cotización),
            // no se reinterpreta el dato.
            var brutoLineas = lineas.Sum(d => d.SubtotalFinal);
            var servicios = Math.Max(0m, baseNetoIva - brutoLineas);
            // P-02 (V2): los servicios son los exactos (armados + envío), no lo que queda de la base ya redondeada a pesos; así venta
            // directa, conversión, comprobante y reporte discriminan lo mismo. V1 conserva la inferencia histórica.
            var serviciosParaReparto = CriterioDe(venta).DescuentoDeMedioSoloSobreProductos && serviciosExactos.HasValue
                ? serviciosExactos.Value
                : servicios;
            var (serviciosNeto, serviciosIva) = CriterioDe(venta).SepararServicios(servicios);
            var subtotalEsperado = lineas.Sum(d => d.SubtotalFinalNeto) + serviciosNeto;
            if (Math.Abs(venta.Subtotal - subtotalEsperado) > 1m)
                return;

            var bases = lineas.Select(d => (d.PorcentajeIVA, d.SubtotalFinal)).ToList();
            // C5 (V2): un descuento del medio de pago no alcanza a los servicios; solo un recargo los incluye en el reparto.
            var excluirServicios = ajuste < 0m && CriterioDe(venta).DescuentoDeMedioSoloSobreProductos;
            if (serviciosParaReparto > 0m && !excluirServicios)
                bases.Add((CriterioDe(venta).AlicuotaServicios, serviciosParaReparto));

            var signo = ajuste > 0m ? 1m : -1m;
            var partes = CriterioDe(venta).Repartir(bases, Math.Abs(ajuste));
            venta.Subtotal += signo * partes.Sum(p => p.Neto);
            venta.IVA += signo * partes.Sum(p => p.Iva);
        }

        /// <summary>
        /// Deja <c>Subtotal</c> (neto) e <c>IVA</c> de una venta con <c>Subtotal + IVA == Total</c> a partir de sus líneas y de
        /// <see cref="Venta.Total"/>, para las ventas nacidas de una cotización: la conversión guardaba <c>Subtotal</c> con IVA
        /// incluido (<c>Subtotal == Total</c>) y el IVA sin tocar por el descuento/recargo del medio de pago, de modo que la
        /// factura no cerraba (neto + IVA &gt; total en un descuento, IVA sin el recargo en una transferencia). El ajuste del
        /// medio de pago se discrimina con <see cref="RecargoMedioPagoIva.Discriminar"/> (mismo criterio que
        /// <see cref="DiscriminarRecargoEnNetoEIva"/>). <paramref name="serviciosEnTotal"/> son los armados y el envío incluidos en
        /// el total (precio final con IVA a la alícuota de los servicios). Idempotente. Devuelve false (sin tocar nada) si la
        /// venta ya cierra o si alguna línea no tiene snapshot de IVA (venta legacy).
        /// </summary>
        internal static bool NormalizarNetoEIvaDesdeTotal(Venta venta, IEnumerable<VentaDetalle> detalles, decimal serviciosEnTotal)
        {
            var lineas = detalles.Where(d => !d.IsDeleted).ToList();
            // Total <= 0 (venta sin importe cobrado, p. ej. descuento del 100 %): no hay nada que discriminar, no se toca.
            if (lineas.Count == 0 || venta.Total <= 0m || Math.Abs(venta.Subtotal + venta.IVA - venta.Total) < 0.005m)
                return false;

            if (lineas.Any(d => d.SubtotalFinal <= 0m || (d.SubtotalFinalNeto == 0m && d.SubtotalFinalIVA == 0m && d.PorcentajeIVA > 0m)))
                return false;

            var items = lineas
                .Select(d => (d.PorcentajeIVA, Bruto: d.SubtotalFinal, Neto: d.SubtotalFinalNeto, Iva: d.SubtotalFinalIVA))
                .ToList();
            if (serviciosEnTotal > 0m)
            {
                var (neto, iva) = CriterioDe(venta).SepararServicios(serviciosEnTotal);
                items.Add((CriterioDe(venta).AlicuotaServicios, serviciosEnTotal, neto, iva));
            }

            var resultado = CriterioDe(venta).Discriminar(
                venta.Total, items,
                new RecargoMedioPagoIva.AjusteMedioContexto(
                    venta.AjusteMedioPagoMonto,
                    CriterioDe(venta).DescuentoDeMedioSoloSobreProductos ? serviciosEnTotal : 0m,
                    CriterioDe(venta).AlicuotaServicios));
            venta.Subtotal = resultado.Neto;
            venta.IVA = resultado.Iva;
            return true;
        }

        /// <summary>
        /// Total = productos (con descuentos) + armados + envío. Los servicios (armados y envío) son precios
        /// finales con IVA incluido a la alícuota por defecto, no reciben descuentos y quedan dentro de
        /// Total para que el recargo del medio de pago (que se aplica después sobre Total) los alcance.
        /// </summary>
        /// <param name="importeEnvio">Precio del envío resuelto por <see cref="AplicarServiciosAsync"/> (0 si no hay).</param>
        private void CalcularTotales(Venta venta, decimal importeEnvio = 0m, bool descuentoGeneralConservado = false)
        {
            var detallesList = venta.Detalles.Where(d => !d.IsDeleted).ToList();

            foreach (var detalle in detallesList)
            {
                detalle.Subtotal = CalcularSubtotalLineaConDescuento(detalle.PrecioUnitario, detalle.Cantidad, detalle.Descuento);
                AplicarSnapshotIvaMontos(detalle);
            }

            ValidarDescuentosVenta(venta, detallesList, descuentoGeneralConservado);

            AplicarProrrateoDescuentoGeneral(detallesList, venta.Descuento);

            var servicios = RedondearMoneda(detallesList.Sum(d => d.ArmadoSubtotal) + importeEnvio);
            var (serviciosNeto, serviciosIva) = CriterioDe(venta).SepararServicios(servicios);

            var totalConCentavos = detallesList.Sum(d => d.SubtotalFinal) + servicios;
            venta.Total = TruncarAPesos(totalConCentavos, venta);

            // VALID-L1: el total no puede superar el tope de monto del ERP (el mismo de [MontoArgentino]). Sin tope,
            // una cantidad absurda (p. ej. int.MaxValue) producía una venta de billones. Se valida el total y no la
            // cantidad: no inventa un límite de unidades y cubre cualquier combinación cantidad x precio.
            if (venta.Total > Validation.MontoArgentinoAttribute.Maximo)
            {
                throw new InvalidOperationException(
                    $"El total de la venta no puede superar ${Validation.MontoArgentinoAttribute.Maximo:N0}. Revise cantidades y precios.");
            }

            (venta.Subtotal, venta.IVA) = AbsorberTruncadoEnNetoEIva(
                detallesList.Sum(d => d.SubtotalFinalNeto) + serviciosNeto,
                detallesList.Sum(d => d.SubtotalFinalIVA) + serviciosIva,
                totalConCentavos - venta.Total);
        }

        /// <summary>
        /// Resuelve server-side el precio de armados (por línea) y envío desde los precios globales y los
        /// congela en la venta: nunca se confía en importes enviados por el cliente. Devuelve el precio del
        /// envío (0 si no hay). Reglas: armado y envío son opcionales; "caja cerrada" excluye el armado;
        /// el armado se cobra por unidad (precio × cantidad).
        /// </summary>
        private async Task<decimal> AplicarServiciosAsync(Venta venta, VentaViewModel viewModel)
        {
            var precios = new Dictionary<TipoServicioVenta, decimal>();

            async Task<decimal> PrecioAsync(TipoServicioVenta tipo)
            {
                if (!precios.TryGetValue(tipo, out var precio))
                {
                    precio = await ServiciosVentaPrecios.ObtenerPrecioAsync(_context, tipo);
                    precios[tipo] = precio;
                }

                return precio;
            }

            foreach (var detalle in venta.Detalles.Where(d => !d.IsDeleted))
            {
                detalle.ArmadoPrecioUnitario = 0m;
                detalle.ArmadoSubtotal = 0m;
                // Costo estándar de armado (snapshot por unidad). El costo real, si se cargó, no se toca acá.
                detalle.ArmadoCostoUnitarioEstandar = 0m;

                if (detalle.TipoArmado == null)
                    continue;

                if (detalle.EntregaCajaCerrada)
                    throw new InvalidOperationException(
                        "Un producto entregado en caja cerrada no puede llevar armado.");

                if (!detalle.TipoArmado.Value.EsArmado())
                    throw new InvalidOperationException("El tipo de armado seleccionado no es válido.");

                var precio = await PrecioAsync(detalle.TipoArmado.Value);
                detalle.ArmadoPrecioUnitario = precio;
                detalle.ArmadoSubtotal = RedondearMoneda(precio * detalle.Cantidad);
                detalle.ArmadoCostoUnitarioEstandar = await ServiciosVentaPrecios.ObtenerCostoAsync(_context, detalle.TipoArmado.Value);
            }

            if (!viewModel.TieneEnvio)
            {
                // Sin envío la selección de productos no significa nada: se deja el default.
                foreach (var linea in venta.Detalles.Where(d => !d.IsDeleted))
                    linea.EnviarADomicilio = true;
                return 0m;
            }

            if (viewModel.Envio == null)
                throw new InvalidOperationException(
                    "Marcaste que la venta tiene envío pero faltan los datos de entrega.");

            var tipoEnvio = viewModel.Envio.TipoEnvio;
            if (tipoEnvio == null || !tipoEnvio.Value.EsEnvio())
                throw new InvalidOperationException("Seleccioná el tipo de envío (Ciudad o Rural).");

            // El envío viaja con al menos un producto: elegir cuáles es opcional (default: todos),
            // pero no se puede enviar "nada".
            var lineasActivas = venta.Detalles.Where(d => !d.IsDeleted).ToList();
            if (lineasActivas.Count > 0 && !lineasActivas.Any(d => d.EnviarADomicilio))
                throw new InvalidOperationException(
                    "Elegí al menos un producto para enviar a domicilio.");

            var importeEnvio = await PrecioAsync(tipoEnvio.Value);
            viewModel.Envio.CostoEnvio = importeEnvio;
            viewModel.Envio.IncluidoEnTotal = true;
            return importeEnvio;
        }

        /// <summary>
        /// VENTA-DESCUENTO-LINEA-LEGACY-EDIT-GUARD: bloquea la edición de una venta si alguna
        /// línea activa persistida (ANTES de este Update, nunca desde viewModel.Detalles) fue
        /// guardada bajo la semántica legacy de "Descuento" como importe absoluto (pre
        /// VENTA-CREDITO-ELEGIBILIDAD-DESCUENTO-FIX / 662b499), o si su Subtotal persistido no
        /// se puede reconciliar de forma inequívoca con ningún modelo. El audit previo
        /// (VENTA-DESCUENTO-LINEA-LEGACY-EDIT-GUARD-AUDIT) confirmó que el POST no envía
        /// VentaDetalleId ni existe dirty-tracking por línea — ActualizarDetalles hace
        /// soft-delete total + recreate, así que no hay forma segura de distinguir "valor legacy
        /// reenviado sin tocar" de "valor conscientemente editado por el operador". Debe correr
        /// antes de ActualizarDetalles/CalcularTotales: si bloquea, no se mutó nada.
        /// </summary>
        private static void ValidarSinDescuentosLegacyAmbiguos(Venta venta)
        {
            var haySemanticaBloqueante = venta.Detalles
                .Where(d => !d.IsDeleted)
                .Select(d => ClasificarSemanticaDescuentoLineaPersistida(
                    d.PrecioUnitario, d.Cantidad, d.Descuento, d.Subtotal))
                .Any(s => s is SemanticaDescuentoLinea.LegacyAbsoluto or SemanticaDescuentoLinea.Ambigua);

            if (haySemanticaBloqueante)
            {
                throw new InvalidOperationException(
                    "No se puede guardar esta venta porque contiene descuentos de línea creados con una versión anterior del sistema. Revisá la operación antes de continuar.");
            }
        }

        private enum SemanticaDescuentoLinea
        {
            SinDescuento,
            LegacyAbsoluto,
            Porcentaje,
            Ambigua
        }

        /// <summary>
        /// Clasifica, de forma determinista y fail-closed, la semántica de "Descuento" de una
        /// línea ya persistida — reconciliando su Subtotal guardado contra los dos modelos
        /// posibles: legacy (importe absoluto, pre 662b499) y porcentual (modelo vigente, ver
        /// <see cref="CalcularSubtotalLineaConDescuento"/>). No usa fecha, CotizacionOrigenId ni
        /// magnitud de Descuento como autoridad — el audit demostró que ninguno de esos criterios
        /// es confiable (hay descuentos legacy absolutos con valores dentro de rango 0-100).
        /// </summary>
        private static SemanticaDescuentoLinea ClasificarSemanticaDescuentoLineaPersistida(
            decimal precioUnitario, int cantidad, decimal descuento, decimal subtotalPersistido)
        {
            if (descuento == 0m)
            {
                return SemanticaDescuentoLinea.SinDescuento;
            }

            // Ambos modelos usan Math.Max(0, ...)/clamp para no dar negativo: un Subtotal
            // persistido en 0 es estructuralmente ambiguo (puede venir de un importe absoluto
            // legacy >= bruto, o de un 100% porcentual actual) y no puede reconciliarse contra
            // los valores exactos de PrecioUnitario/Cantidad/Descuento. Fail closed siempre.
            if (subtotalPersistido == 0m)
            {
                return SemanticaDescuentoLinea.Ambigua;
            }

            var bruto = precioUnitario * cantidad;
            var subtotalAbsoluto = Math.Max(0m, bruto - descuento);
            var subtotalPorcentual = RedondearMoneda(
                CalcularSubtotalLineaConDescuento(precioUnitario, cantidad, descuento));

            var coincideAbsoluto = subtotalPersistido == subtotalAbsoluto;
            var coincidePorcentual = subtotalPersistido == subtotalPorcentual;

            if (coincideAbsoluto && coincidePorcentual)
            {
                // p.ej. bruto == 100: ambas fórmulas coinciden algebraicamente para cualquier
                // descuento en [0,100].
                return SemanticaDescuentoLinea.Ambigua;
            }

            if (coincideAbsoluto)
            {
                return SemanticaDescuentoLinea.LegacyAbsoluto;
            }

            if (coincidePorcentual)
            {
                return SemanticaDescuentoLinea.Porcentaje;
            }

            // No reconcilia con ningún modelo — no "arreglar" automáticamente, fail closed.
            return SemanticaDescuentoLinea.Ambigua;
        }

        private async Task CalcularComisionesAsync(Venta venta)
        {
            var detalles = venta.Detalles.Where(d => !d.IsDeleted).ToList();
            if (detalles.Count == 0)
            {
                return;
            }

            var productoIds = detalles.Select(d => d.ProductoId).Distinct().ToList();
            var comisionesPorProductoId = await _context.Productos
                .AsNoTracking()
                .Where(p => productoIds.Contains(p.Id) && !p.IsDeleted)
                .Select(p => new { p.Id, p.ComisionPorcentaje })
                .ToDictionaryAsync(p => p.Id, p => p.ComisionPorcentaje);

            foreach (var detalle in detalles)
            {
                comisionesPorProductoId.TryGetValue(detalle.ProductoId, out var porcentaje);
                var baseComision = detalle.SubtotalFinal > 0m ? detalle.SubtotalFinal : detalle.Subtotal;

                detalle.ComisionPorcentajeAplicada = porcentaje;
                detalle.ComisionMonto = VentaComisionCalculator.Calcular(baseComision, porcentaje);
            }
        }

        /// <summary>
        /// Al facturar: completa la comisión de las líneas que llegaron en cero (venta nacida por un camino
        /// que no la calcula, p. ej. conversión de cotización anterior a este fix, o producto sin comisión al
        /// momento de crearla). Nunca pisa una comisión ya calculada: es un snapshot del momento de la venta.
        /// </summary>
        private async Task CompletarComisionesFaltantesAsync(Venta venta)
        {
            var pendientes = venta.Detalles
                .Where(d => !d.IsDeleted && d.ComisionPorcentajeAplicada == 0m && d.ComisionMonto == 0m)
                .ToList();
            if (pendientes.Count == 0)
            {
                return;
            }

            var productoIds = pendientes.Select(d => d.ProductoId).Distinct().ToList();
            var comisionesPorProductoId = await _context.Productos
                .AsNoTracking()
                .Where(p => productoIds.Contains(p.Id) && !p.IsDeleted && p.ComisionPorcentaje > 0m)
                .Select(p => new { p.Id, p.ComisionPorcentaje })
                .ToDictionaryAsync(p => p.Id, p => p.ComisionPorcentaje);

            foreach (var detalle in pendientes)
            {
                if (!comisionesPorProductoId.TryGetValue(detalle.ProductoId, out var porcentaje))
                {
                    continue;
                }

                var baseComision = detalle.SubtotalFinal > 0m ? detalle.SubtotalFinal : detalle.Subtotal;
                detalle.ComisionPorcentajeAplicada = porcentaje;
                detalle.ComisionMonto = VentaComisionCalculator.Calcular(baseComision, porcentaje);
            }
        }

        private async Task<CalculoTotalesVentaResponse> CalcularTotalesInternoAsync(
            IEnumerable<DetalleCalculoVentaRequest> detalles,
            decimal descuentoGeneral,
            bool descuentoEsPorcentaje,
            TipoServicioVenta? tipoEnvio = null,
            int? ventaId = null,
            bool descuentosSoloLectura = false)
        {
            var detallesList = detalles.ToList();

            // DESCUENTO-PERMISO-01: sin ventas.discount el preview no acepta descuentos del cliente;
            // para una venta existente (ventaId) usa los persistidos, de modo que los totales
            // mostrados coincidan con los que guardará UpdateAsync. Lo mismo si la pantalla los muestra en solo lectura.
            var puedeDescuentos = PuedeAplicarDescuentos() && !descuentosSoloLectura;
            var descuentosLinea = detallesList.Select(d => d.Descuento).ToList();
            if (!puedeDescuentos)
            {
                (descuentosLinea, descuentoGeneral, descuentoEsPorcentaje) =
                    await ResolverDescuentosPreviewSinPermisoAsync(
                        detallesList, descuentoGeneral, descuentoEsPorcentaje, ventaId);
            }
            var productoIds = detallesList
                .Where(d => d.ProductoId > 0)
                .Select(d => d.ProductoId)
                .Distinct()
                .ToList();

            var productos = productoIds.Count == 0
                ? new Dictionary<int, Producto>()
                : await _context.Productos
                    .AsNoTracking()
                    .Include(p => p.AlicuotaIVA)
                    .Include(p => p.Categoria)
                        .ThenInclude(c => c.AlicuotaIVA)
                    .Where(p => productoIds.Contains(p.Id) && !p.IsDeleted)
                    .ToDictionaryAsync(p => p.Id);

            var detallesCalculados = new List<DetalleCalculoTotalesVentaResponse>();

            for (var indice = 0; indice < detallesList.Count; indice++)
            {
                var detalle = detallesList[indice];
                var subtotalFinal = RedondearMoneda(CalcularSubtotalLineaConDescuento(detalle.PrecioUnitario, detalle.Cantidad, descuentosLinea[indice]));
                var ivaSnapshot = ResolverSnapshotIvaPreview(detalle.ProductoId, productos);
                var (subtotalNeto, subtotalIva) = SepararNetoIva(subtotalFinal, ivaSnapshot.Porcentaje);

                var armadoPrecio = 0m;
                if (detalle.TipoArmado.HasValue)
                {
                    if (detalle.EntregaCajaCerrada)
                        throw new InvalidOperationException(
                            "Un producto entregado en caja cerrada no puede llevar armado.");
                    if (!detalle.TipoArmado.Value.EsArmado())
                        throw new InvalidOperationException("El tipo de armado seleccionado no es válido.");

                    armadoPrecio = await ServiciosVentaPrecios.ObtenerPrecioAsync(_context, detalle.TipoArmado.Value);
                }

                detallesCalculados.Add(new DetalleCalculoTotalesVentaResponse
                {
                    ProductoId = detalle.ProductoId,
                    PorcentajeIVA = ivaSnapshot.Porcentaje,
                    AlicuotaIVAId = ivaSnapshot.AlicuotaId,
                    AlicuotaIVANombre = ivaSnapshot.AlicuotaNombre,
                    SubtotalNeto = subtotalNeto,
                    SubtotalIVA = subtotalIva,
                    Subtotal = subtotalFinal,
                    ArmadoPrecioUnitario = armadoPrecio,
                    ArmadoSubtotal = RedondearMoneda(armadoPrecio * detalle.Cantidad)
                });
            }

            var importeEnvio = 0m;
            if (tipoEnvio.HasValue)
            {
                if (!tipoEnvio.Value.EsEnvio())
                    throw new InvalidOperationException("Seleccioná el tipo de envío (Ciudad o Rural).");

                importeEnvio = await ServiciosVentaPrecios.ObtenerPrecioAsync(_context, tipoEnvio.Value);
            }

            var total = detallesCalculados.Sum(d => d.Subtotal);
            var descuentoCalculado = descuentoEsPorcentaje
                ? RedondearMoneda(total * (descuentoGeneral / 100m))
                : RedondearMoneda(descuentoGeneral);

            descuentoCalculado = AplicarProrrateoDescuentoGeneral(detallesCalculados, descuentoCalculado);

            var totalProductos = detallesCalculados.Sum(d => d.SubtotalFinal);
            var totalArmados = RedondearMoneda(detallesCalculados.Sum(d => d.ArmadoSubtotal));
            var (serviciosNeto, serviciosIva) = CriterioFiscalRegistry.Vigente.SepararServicios(RedondearMoneda(totalArmados + importeEnvio));

            var totalBase = totalProductos + totalArmados + importeEnvio;
            var totalTruncado = TruncarAPesos(totalBase);
            var (subtotalCierre, ivaCierre) = AbsorberTruncadoEnNetoEIva(
                detallesCalculados.Sum(d => d.SubtotalFinalNeto) + serviciosNeto,
                detallesCalculados.Sum(d => d.SubtotalFinalIVA) + serviciosIva,
                totalBase - totalTruncado);
            return new CalculoTotalesVentaResponse
            {
                Subtotal = subtotalCierre,
                DescuentoGeneralAplicado = descuentoCalculado,
                IVA = ivaCierre,
                Total = totalTruncado,
                Detalles = detallesCalculados,
                AjusteItemsAplicado = 0m,
                TotalProductos = totalProductos,
                TotalArmados = totalArmados,
                ImporteEnvio = importeEnvio
            };
        }

        private async Task<(List<decimal> DescuentosLinea, decimal DescuentoGeneral, bool EsPorcentaje)> ResolverDescuentosPreviewSinPermisoAsync(
            List<DetalleCalculoVentaRequest> detalles,
            decimal descuentoGeneral,
            bool descuentoEsPorcentaje,
            int? ventaId)
        {
            Venta? persistida = null;
            // El ventaId existe para el wizard de edición: solo se honra si el usuario puede editar ESA venta (ventas.update, o
            // ventas.editdraft sobre su borrador), así uno de solo lectura no infiere descuentos de ventas ajenas por diferencia.
            if (ventaId.HasValue
                && await new VentaEdicionAutorizacion(_context, _currentUserService).MotivoParaNoEditarAsync(ventaId.Value) is null)
            {
                persistida = await _context.Ventas
                    .AsNoTracking()
                    .Include(v => v.Detalles)
                    .FirstOrDefaultAsync(v => v.Id == ventaId.Value && !v.IsDeleted);
            }

            var lineas = ResolverDescuentosLineaSinPermiso(
                detalles.Select(d => (d.LineaId ?? 0, d.ProductoId, d.Cantidad, d.Descuento)).ToList(),
                persistida?.Detalles.Where(d => !d.IsDeleted) ?? Enumerable.Empty<VentaDetalle>(),
                "Preview/linea");

            // El general persistido es un importe; el entrante solo se acepta en 0 (o igual al
            // persistido cuando viene como importe).
            var generalPersistido = persistida?.Descuento ?? 0m;
            if (descuentoGeneral != 0m && !(!descuentoEsPorcentaje && descuentoGeneral == generalPersistido))
            {
                throw CrearRechazoDescuentoNoAutorizado("Preview/general");
            }

            // Igual que UpdateAsync: un general conservado que supera el subtotal resultante no se guarda,
            // así que el preview lo informa en vez de recortarlo en silencio.
            if (generalPersistido > 0m)
            {
                var subtotalProductos = RedondearMoneda(detalles.Select((d, i) =>
                    CalcularSubtotalLineaConDescuento(d.PrecioUnitario, d.Cantidad, lineas[i])).Sum());
                if (RedondearMoneda(generalPersistido) > subtotalProductos)
                {
                    throw new InvalidOperationException(
                        "La venta tiene un descuento general que supera el subtotal resultante de los productos. Pedí a un usuario con permiso de descuentos que lo ajuste antes de guardar.");
                }
            }

            return (lineas, generalPersistido, false);
        }

        private (decimal Porcentaje, int? AlicuotaId, string? AlicuotaNombre) ResolverSnapshotIvaPreview(
            int productoId,
            IReadOnlyDictionary<int, Producto> productos)
        {
            if (productoId <= 0 || !productos.TryGetValue(productoId, out var producto))
            {
                _logger.LogWarning(
                    "Preview de totales de venta usando IVA legacy 21%. ProductoId:{ProductoId} no informado o no encontrado.",
                    productoId);
                return (ProductoIvaResolver.PorcentajeDefault, null, "IVA 21% (legacy)");
            }

            return CrearSnapshotIva(producto);
        }

        private static void AplicarSnapshotIvaMontos(VentaDetalle detalle)
        {
            var porcentaje = TieneSnapshotIva(detalle)
                ? detalle.PorcentajeIVA
                : ProductoIvaResolver.PorcentajeDefault;

            detalle.PorcentajeIVA = porcentaje;

            var precioFinal = RedondearMoneda(detalle.PrecioUnitario);
            var subtotalFinal = RedondearMoneda(detalle.Subtotal);

            (detalle.PrecioUnitarioNeto, detalle.IVAUnitario) = SepararNetoIva(precioFinal, porcentaje);
            (detalle.SubtotalNeto, detalle.SubtotalIVA) = SepararNetoIva(subtotalFinal, porcentaje);
        }

        /// <summary>Separa un importe con IVA incluido en (neto, iva). Con alícuota 0 todo es neto.</summary>
        private static (decimal Neto, decimal Iva) SepararNetoIva(decimal bruto, decimal porcentajeIva)
        {
            if (porcentajeIva <= 0m)
                return (bruto, 0m);

            var neto = RedondearMoneda(bruto / (1m + (porcentajeIva / 100m)));
            return (neto, RedondearMoneda(bruto - neto));
        }

        private static decimal AplicarProrrateoDescuentoGeneral<T>(List<T> detalles, decimal descuentoGeneral)
            where T : class, ILineaConIvaProrrateable
        {
            var totalBruto = detalles.Sum(d => d.Subtotal);
            var descuento = totalBruto > 0m
                ? RedondearMoneda(Math.Min(Math.Max(0m, descuentoGeneral), totalBruto))
                : 0m;

            if (descuento <= 0m || totalBruto <= 0m)
            {
                foreach (var detalle in detalles)
                {
                    detalle.DescuentoGeneralProrrateado = 0m;
                    detalle.SubtotalFinalNeto = detalle.SubtotalNeto;
                    detalle.SubtotalFinalIVA = detalle.SubtotalIVA;
                    detalle.SubtotalFinal = detalle.Subtotal;
                }

                return 0m;
            }

            foreach (var detalle in detalles)
            {
                detalle.DescuentoGeneralProrrateado = RedondearMoneda(descuento * detalle.Subtotal / totalBruto);
            }

            AjustarDiferenciaProrrateo(
                detalles,
                descuento,
                d => d.Subtotal,
                d => d.DescuentoGeneralProrrateado,
                (d, value) => d.DescuentoGeneralProrrateado = value);

            foreach (var detalle in detalles)
            {
                detalle.SubtotalFinal = RedondearMoneda(Math.Max(0m, detalle.Subtotal - detalle.DescuentoGeneralProrrateado));
                AplicarMontosFinalesIva(detalle);
            }

            return descuento;
        }

        private static void AplicarMontosFinalesIva(ILineaConIvaProrrateable detalle)
        {
            (detalle.SubtotalFinalNeto, detalle.SubtotalFinalIVA) =
                SepararNetoIva(detalle.SubtotalFinal, detalle.PorcentajeIVA);
        }

        private static void AjustarDiferenciaProrrateo<T>(
            List<T> detalles,
            decimal descuento,
            Func<T, decimal> subtotalSelector,
            Func<T, decimal> descuentoSelector,
            Action<T, decimal> setDescuento)
        {
            if (detalles.Count == 0)
            {
                return;
            }

            var diferencia = RedondearMoneda(descuento - detalles.Sum(descuentoSelector));
            if (diferencia == 0m)
            {
                return;
            }

            var ajuste = detalles
                .OrderByDescending(subtotalSelector)
                .First();

            setDescuento(ajuste, RedondearMoneda(descuentoSelector(ajuste) + diferencia));
        }

        private static bool TieneSnapshotIva(VentaDetalle detalle)
        {
            return detalle.PorcentajeIVA > 0m
                   || detalle.PrecioUnitarioNeto > 0m
                   || detalle.SubtotalNeto > 0m
                   || detalle.SubtotalIVA > 0m
                   || detalle.AlicuotaIVAId.HasValue
                   || !string.IsNullOrWhiteSpace(detalle.AlicuotaIVANombre);
        }

        private static decimal RedondearMoneda(decimal value) =>
            Math.Round(value, 2, MidpointRounding.AwayFromZero);

        /// <summary>
        /// FIN-S-002: FechaVenta no puede ser futura ni retroactiva más de 1 día (día UTC). Una fecha
        /// fuera de rango se reemplaza por <paramref name="fallback"/>; una fecha con el mismo día que la
        /// ya persistida se acepta siempre, para no bloquear editar ventas históricas.
        /// </summary>
        internal static DateTime ResolverFechaVenta(DateTime entrante, DateTime fallback, DateTime? persistida, DateTime? ahoraUtc = null)
        {
            // P-02 / C15: la fecha se guarda SIEMPRE como instante UTC (ver FechaComercial) y los días se comparan como días
            // COMERCIALES argentinos: una fecha de formulario (sin hora) es el día elegido y se combina con la hora comercial actual.
            var ahora = ahoraUtc ?? DateTime.UtcNow;
            var hoy = FechaComercial.DiaComercial(ahora);
            var instante = FechaComercial.InstanteUtcDeVenta(entrante, ahora);
            var dia = FechaComercial.DiaComercial(instante);
            var enRango = dia >= hoy.AddDays(-1) && dia <= hoy.AddDays(1);
            // Editar sin cambiar el día conserva el instante ya persistido (no se reescribe la hora de una venta histórica).
            if (persistida.HasValue && dia == FechaComercial.DiaComercial(persistida.Value))
                return persistida.Value;
            return enRango ? instante : fallback;
        }

        private async Task ValidarCreditoReferenciadoPerteneceAlClienteAsync(int clienteId, int? creditoId)
        {
            if (!creditoId.HasValue)
                return;

            var valido = await _context.Creditos.AsNoTracking()
                .AnyAsync(c => c.Id == creditoId.Value && c.ClienteId == clienteId && !c.IsDeleted);
            if (!valido)
            {
                throw new InvalidOperationException(
                    "El crédito indicado no existe o no pertenece al cliente de la venta.");
            }
        }

        private void ActualizarDatosVenta(Venta venta, VentaViewModel viewModel)
        {
            _logger.LogDebug(
                "ActualizarDatosVenta venta {Id}. ClienteId:{ClienteId} TipoPago:{TipoPago} CreditoId:{CreditoId} Descuento:{Descuento}",
                venta.Id,
                viewModel.ClienteId,
                viewModel.TipoPago,
                viewModel.CreditoId,
                viewModel.Descuento);

            var clienteIdEntrante = viewModel.ClienteId > 0 ? viewModel.ClienteId : (int?)null;

            // FIN-S-002 (A2): con un crédito ya asociado, cambiar el cliente dejaría el crédito
            // de un cliente colgado de la venta de otro.
            if (venta.CreditoId.HasValue && clienteIdEntrante != venta.ClienteId)
            {
                throw new InvalidOperationException(
                    "No se puede cambiar el cliente de una venta que ya tiene un crédito asociado.");
            }

            venta.ClienteId = clienteIdEntrante;
            // FIN-S-002 (F1): misma política que CreateAsync; fuera de rango se conserva la fecha persistida.
            venta.FechaVenta = ResolverFechaVenta(viewModel.FechaVenta, venta.FechaVenta, venta.FechaVenta);
            venta.TipoPago = viewModel.TipoPago;
            // Fase 4.9: la moneda comercial la elige el vendedor mientras la venta es editable (el pacto lo recalcula el servidor).
            venta.MonedaComercial = viewModel.MonedaComercial;
            // H4-E2: la nota de crédito solo acompaña al medio "Nota de crédito"; con otro medio se descarta.
            venta.NotaCreditoId = viewModel.TipoPago == TipoPago.NotaCredito ? viewModel.NotaCreditoId : null;
            venta.Descuento = viewModel.Descuento;
            venta.Observaciones = viewModel.Observaciones;
            // CreditoId NO se copia del viewModel: es una asociación de sistema, gestionada
            // exclusivamente por CrearCreditoPendienteParaVentaAsync/ConfigurarCreditoAsync/
            // la cancelación de crédito, nunca por un campo de formulario. El wizard de Venta
            // no renderiza ningún <input> para CreditoId (no es editable por el operador), así
            // que viewModel.CreditoId siempre llega null en un submit real. Copiarlo acá pisaba
            // el CreditoId ya persistido en cada guardado, generando un crédito huérfano
            // PendienteConfiguracion nuevo en cada edición de una venta que ya tenía uno
            // configurado (bug real, no sólo del configurador embebido).
        }

        private void ActualizarDetalles(Venta venta, List<VentaDetalleViewModel> detallesVM)
        {
            var existentes = venta.Detalles.Count(d => !d.IsDeleted);
            _logger.LogDebug(
                "ActualizarDetalles venta {Id}. Existentes:{Existentes} Entrantes:{Entrantes}",
                venta.Id,
                existentes,
                detallesVM.Count);

            // Snapshot histórico de identidad de las líneas actuales, para conservarlo al recrear
            // (patrón soft-delete + recreate). Se conserva sólo si la línea entrante corresponde a la
            // misma línea (Id) y al mismo producto; si el producto se reemplaza, se recaptura en
            // AplicarPrecioVigenteADetallesAsync. Micro-lote 5.
            var snapshotIdentidadPrevio = venta.Detalles
                .Where(d => !d.IsDeleted && d.Id != 0)
                .ToDictionary(
                    d => d.Id,
                    d => (d.ProductoId, d.ProductoNombreAlMomento, d.ProductoCodigoAlMomento));

            // Costo real de armado cargado por venta (H12). Se conserva SOLO si la línea entrante es inequívocamente la
            // misma que la persistida: por Id persistido (con mismo producto, tipo y cantidad) o, sin Id, cuando la terna
            // (producto, tipo de armado, cantidad) es única tanto entre las líneas previas como entre las entrantes.
            // Con líneas duplicadas o cualquier cambio, el costo real no se traslada y vuelve al estándar (nunca se
            // atribuye a otro trabajo). Las líneas previas salen de la base, no del cliente.
            var armadosPrevios = venta.Detalles
                .Where(d => !d.IsDeleted && d.TipoArmado.HasValue && !d.EntregaCajaCerrada)
                .Select(d => (d.Id, d.ProductoId, TipoArmado: d.TipoArmado!.Value, d.Cantidad, Costo: d.ArmadoCostoReal))
                .ToList();
            var ternasEntrantes = detallesVM
                .Where(v => v.TipoArmado.HasValue && !v.EntregaCajaCerrada)
                .GroupBy(v => (v.ProductoId, TipoArmado: v.TipoArmado!.Value, v.Cantidad))
                .ToDictionary(g => g.Key, g => g.Count());

            foreach (var existente in venta.Detalles.Where(d => !d.IsDeleted))
            {
                existente.IsDeleted = true;
            }

            foreach (var detalleVM in detallesVM)
            {
                var detalle = _mapper.Map<VentaDetalle>(detalleVM);
                NormalizarPagoPorItemLegacy(detalle);
                detalle.VentaId = venta.Id;

                if (detalle.TipoArmado.HasValue && !detalle.EntregaCajaCerrada)
                {
                    var terna = (detalle.ProductoId, TipoArmado: detalle.TipoArmado.Value, detalle.Cantidad);
                    var mismaTerna = armadosPrevios
                        .Where(p => p.ProductoId == terna.ProductoId && p.TipoArmado == terna.TipoArmado && p.Cantidad == terna.Cantidad)
                        .ToList();

                    if (detalleVM.Id != 0 && mismaTerna.Any(p => p.Id == detalleVM.Id))
                        detalle.ArmadoCostoReal = mismaTerna.First(p => p.Id == detalleVM.Id).Costo;
                    else if (mismaTerna.Count == 1 && ternasEntrantes.GetValueOrDefault(terna) == 1)
                        detalle.ArmadoCostoReal = mismaTerna[0].Costo;
                }

                if (detalleVM.Id != 0 &&
                    snapshotIdentidadPrevio.TryGetValue(detalleVM.Id, out var previo) &&
                    previo.ProductoId == detalle.ProductoId)
                {
                    detalle.ProductoNombreAlMomento = previo.ProductoNombreAlMomento;
                    detalle.ProductoCodigoAlMomento = previo.ProductoCodigoAlMomento;
                }

                venta.Detalles.Add(detalle);
            }
        }

        private void AgregarDetalles(Venta venta, List<VentaDetalleViewModel> detallesVM)
        {
            foreach (var detalleVM in detallesVM)
            {
                var detalle = _mapper.Map<VentaDetalle>(detalleVM);
                NormalizarPagoPorItemLegacy(detalle);
                detalle.Venta = venta;
                venta.Detalles.Add(detalle);
            }
        }

        private static void NormalizarPagoPorItemLegacy(VentaDetalle detalle)
        {
            detalle.TipoPago = null;
            detalle.ProductoCondicionPagoPlanId = null;
            detalle.PorcentajeAjustePlanAplicado = null;
            detalle.MontoAjustePlanAplicado = null;
        }

        private async Task DescontarStockYRegistrarMovimientos(Venta venta)
        {
            var usuario = _currentUserService.GetUsername();

            var referencia = $"Venta {venta.Numero}";
            var clienteNombre = venta.Cliente != null
                ? $"{venta.Cliente.Nombre} {venta.Cliente.Apellido}".Trim()
                : venta.NombreClienteLibre?.Trim();
            var motivo = $"Confirmación de venta - Cliente: {(string.IsNullOrWhiteSpace(clienteNombre) ? "(sin cliente)" : clienteNombre)}";

            var salidas = venta.Detalles
                .Where(d => !d.IsDeleted)
                .Select(d => (d.ProductoId, (decimal)d.Cantidad, (string?)referencia))
                .ToList();
            var costos = venta.Detalles
                .Where(d => !d.IsDeleted)
                .Select(d => new MovimientoStockCostoLinea(
                    d.ProductoId,
                    d.Cantidad,
                    referencia,
                    d.CostoUnitarioAlMomento,
                    "VentaDetalleSnapshot"))
                .ToList();

            await _movimientoStockService.RegistrarSalidasAsync(
                salidas,
                motivo,
                usuario,
                costos);
        }

        private async Task DevolverStock(Venta venta, string motivo)
        {
            var usuario = _currentUserService.GetUsername();

            var referencia = $"Cancelación Venta {venta.Numero}";

            var entradas = venta.Detalles
                .Where(d => !d.IsDeleted)
                .Select(d => (d.ProductoId, (decimal)d.Cantidad, (string?)referencia))
                .ToList();
            var costos = venta.Detalles
                .Where(d => !d.IsDeleted)
                .Select(d => new MovimientoStockCostoLinea(
                    d.ProductoId,
                    d.Cantidad,
                    referencia,
                    d.CostoUnitarioAlMomento,
                    "VentaDetalleSnapshot"))
                .ToList();

            await _movimientoStockService.RegistrarEntradasAsync(
                entradas,
                motivo,
                usuario,
                costos: costos);
        }

        private async Task AplicarPrecioVigenteADetallesAsync(Venta venta)
        {
            var detalles = venta.Detalles.Where(d => !d.IsDeleted).ToList();
            if (detalles.Count == 0)
            {
                _logger.LogDebug("AplicarPrecioVigenteADetallesAsync venta {Id} sin detalles activos", venta.Id);
                return;
            }

            var productoIds = detalles.Select(d => d.ProductoId).Distinct().ToList();
            var preciosVigentes = await _precioVigenteResolver.ResolverBatchAsync(productoIds);
            _logger.LogDebug(
                "AplicarPrecioVigenteADetallesAsync venta {Id} productos:{Productos}",
                venta.Id,
                productoIds.Count);

            var productos = await _context.Productos
                .AsNoTracking()
                .Include(p => p.AlicuotaIVA)
                .Include(p => p.Categoria)
                    .ThenInclude(c => c.AlicuotaIVA)
                .Where(p => productoIds.Contains(p.Id) && !p.IsDeleted)
                .ToDictionaryAsync(p => p.Id);

            var cache = new Dictionary<int, decimal>();
            var ivaCache = new Dictionary<int, (decimal Porcentaje, int? AlicuotaId, string? AlicuotaNombre)>();
            // Fase 4.9 (VP-03): venta en USD con el catálogo dolarizado: el precio publicado en USD manda; sus pesos son su equivalente a la
            // cotización pactada (el catálogo no se toca: sin revaluación). Sin precio en USD, el precio en pesos de siempre.
            var pacto = await PrepararPactoUsdAsync(venta);
            var referencia = await Moneda.ReferenciaMonetaria.LeerAsync(_context);

            foreach (var detalle in detalles)
            {
                if (!cache.TryGetValue(detalle.ProductoId, out var precioUnitario))
                {
                    preciosVigentes.TryGetValue(detalle.ProductoId, out var precioVigente);
                    precioUnitario = precioVigente?.PrecioFinalConIva
                        ?? productos.GetValueOrDefault(detalle.ProductoId)?.PrecioVenta ?? 0m;
                    if (pacto is not null && referencia.Dolarizado)
                    {
                        var usdPublicado = PactoVentaUsd.UsdPublicado(precioVigente, productos.GetValueOrDefault(detalle.ProductoId)?.PrecioVentaUsd);
                        if (usdPublicado is { } usd)
                            precioUnitario = PactoVentaUsd.PesosDesdeUsdPublicado(usd, pacto.Valor);
                    }
                    cache[detalle.ProductoId] = precioUnitario;
                }

                detalle.PrecioUnitario = precioUnitario;

                if (!ivaCache.TryGetValue(detalle.ProductoId, out var ivaSnapshot))
                {
                    productos.TryGetValue(detalle.ProductoId, out var producto);
                    ivaSnapshot = CrearSnapshotIva(producto);
                    ivaCache[detalle.ProductoId] = ivaSnapshot;
                }

                detalle.PorcentajeIVA = ivaSnapshot.Porcentaje;
                detalle.AlicuotaIVAId = ivaSnapshot.AlicuotaId;
                detalle.AlicuotaIVANombre = ivaSnapshot.AlicuotaNombre;

                productos.TryGetValue(detalle.ProductoId, out var productoCosto);
                var costoUnitario = RedondearMoneda(productoCosto?.PrecioCompra ?? 0m);
                detalle.CostoUnitarioAlMomento = costoUnitario;
                detalle.CostoTotalAlMomento = RedondearMoneda(costoUnitario * detalle.Cantidad);

                // Snapshot histórico de la identidad del producto (Micro-lote 5). Pegajoso: sólo se
                // captura si la línea aún no lo tiene (línea nueva o producto reemplazado). Las líneas
                // conservadas al editar ya traen su snapshot desde ActualizarDetalles.
                if (VentaDetalleProductoSnapshot.NecesitaCaptura(detalle))
                    VentaDetalleProductoSnapshot.Capturar(detalle, productoCosto);
            }

            referencia.Sellar(venta, detalles);
            if (pacto is not null)
            {
                // La venta en USD se muestra y se traza con SU cotización (la pactada), no con la aplicada a los precios.
                venta.CotizacionAplicada = pacto.Valor;
                foreach (var linea in detalles)
                    linea.PrecioUnitarioUsd = ConversionPrecios.AUsd(linea.PrecioUnitario, pacto.Valor);
            }
        }

        private ICotizacionPactoProvider? ProveedorPacto() =>
            _cotizacionesDolares is null ? null : new CotizacionPactoProvider(_context, _cotizacionesDolares);

        /// <summary>
        /// Fase 4.9: las ventas en dólares exigen los servicios del pacto y el criterio fiscal VP-05 resuelto (o el laboratorio). El permiso de pactar
        /// (<see cref="ExigirPermisoPactarSiSeElige"/>) se exige al elegir la moneda, no al confirmar: así el circuito Vendedor → Cajero → Gerente
        /// confirma una venta ya pactada con sus permisos de siempre. Cobrar en billetes exige, aparte, el permiso de la caja en dólares.
        /// </summary>
        private void ExigirVentasEnDolaresDisponibles()
        {
            if (_cajaDolares is null || ProveedorPacto() is null)
                throw new InvalidOperationException("Las ventas en dólares no están disponibles en esta instalación.");
            if (MotivoFacturacionUsdPendiente() is { } criterio)
                throw new InvalidOperationException("Las ventas en dólares no están disponibles: " + criterio);
        }

        /// <summary>
        /// Permiso <c>ventas.pactardolares</c>: lo exige ELEGIR la moneda comercial en dólares (una venta nueva o una en pesos que pasa a dólares).
        /// Editar una venta que ya estaba pactada en dólares no lo vuelve a exigir.
        /// </summary>
        private void ExigirPermisoPactarSiSeElige(Venta venta)
        {
            var entrada = _context.Entry(venta);
            var yaPactada = entrada.State is EntityState.Modified or EntityState.Unchanged
                && Equals(entrada.Property(v => v.MonedaComercial).OriginalValue, CodigoMoneda.USD);
            if (!yaPactada && !_currentUserService.HasPermission(PermisosDolares.ModuloVentas, PermisosDolares.AccionPactarDolares))
                throw new InvalidOperationException(PermisosDolares.MotivoSinPactarDolares);
        }

        /// <summary>
        /// A10 (T7): el criterio fiscal de la factura de una venta en dólares (cotización y mención, C-13/VP-05) lo define el contador. Fuera del
        /// laboratorio la venta en dólares sigue cerrada aunque la instalación esté autorizada. Sin el servicio de instalación se falla cerrado.
        /// </summary>
        private string? MotivoFacturacionUsdPendiente() =>
            _criteriosDolares is null
                ? PermisosDolares.MotivoNoDisponible
                : _criteriosDolares.MotivoCriterioPendiente(CriterioPendienteDolares.FacturacionDeVentasEnDolares);

        /// <summary>
        /// Fase 4.9: en una venta en USD fija la cotización vigente con la que se calculan sus importes (VP-04). En una venta en pesos limpia
        /// cualquier pacto. Null si la venta es en pesos.
        /// </summary>
        private async Task<CotizacionPacto?> PrepararPactoUsdAsync(Venta venta)
        {
            if (venta.MonedaComercial != CodigoMoneda.USD)
            {
                PactoVentaUsd.Limpiar(venta);
                return null;
            }
            ExigirVentasEnDolaresDisponibles();
            ExigirPermisoPactarSiSeElige(venta);
            if (PactoVentaUsd.MotivoMedioNoPermitido(venta.TipoPago) is { } motivo)
                throw new InvalidOperationException(motivo);
            var cotizacion = await ProveedorPacto()!.ObtenerVigenteAsync()
                ?? throw new ConfiguracionFaltanteException(FaltaConfiguracion.CotizacionDolar,
                    "No hay una cotización del dólar vigente: no se puede operar una venta en dólares. Actualizá la cotización y volvé a intentar.");
            PactoVentaUsd.FijarCotizacion(venta, cotizacion);
            return cotizacion;
        }

        /// <summary>
        /// Fase 4.9: reconfirmación. Si la cotización con la que se recalcularon los importes no es la que se mostró al vendedor, no se guarda:
        /// se vuelve a mostrar con los importes nuevos.
        /// </summary>
        private void ExigirCotizacionPactoMostrada(Venta venta, int? mostradaId)
        {
            if (venta.MonedaComercial != CodigoMoneda.USD || venta.CotizacionPactadaId == mostradaId)
                return;
            var vigente = new CotizacionPacto(venta.CotizacionPactada!.Value, venta.CotizacionPactadaId!.Value,
                venta.CotizacionPactadaFuente ?? string.Empty, venta.CotizacionPactadaFechaUtc ?? DateTime.UtcNow);
            _context.ChangeTracker.Clear();
            throw new CotizacionPactoCambiadaException(
                $"La cotización del dólar cambió (ahora $ {vigente.Valor:N2}): los importes de la venta en dólares se recalcularon. " +
                "Revisalos y volvé a guardar o confirmar.", vigente);
        }

        /// <summary>
        /// Fase 4.9 (D49-P1): al confirmar una venta en USD financiada, el pacto sigue VIGENTE y el crédito se configuró con él: el anticipo (pesos y
        /// US$) y, en un crédito en dólares, el capital en US$ (total pactado menos anticipo) y la cotización de origen coinciden con la venta tal como
        /// está ahora. Cualquier diferencia (la venta se editó, cambió la cotización) exige volver a configurar el crédito. Null si la venta es en pesos.
        /// </summary>
        private async Task<Moneda.PactoVentaUsd.AnticipoPacto?> ExigirFinanciacionPactoUsdCoherenteAsync(Venta venta, Credito credito)
        {
            const string reconfigurar =
                "La financiación no coincide con la venta en dólares (la venta o su cotización cambiaron desde que se configuró): volvé a configurar el crédito.";
            if (venta.MonedaComercial != CodigoMoneda.USD)
            {
                if (credito.AnticipoPactoUsd is not null || credito.CotizacionPactoVentaId is not null)
                    throw new InvalidOperationException(reconfigurar);
                return null;
            }
            ExigirVentasEnDolaresDisponibles();
            // Ninguna carga manual de cotización se intercala hasta el final de la confirmación.
            await Moneda.MonedaBloqueo.TomarAsync(_context, Moneda.MonedaBloqueo.CargaManual);
            var vigente = await ProveedorPacto()!.ObtenerVigenteAsync();
            if (vigente is null || vigente.Id != venta.CotizacionPactadaId || venta.CotizacionPactada is not { } q || venta.TotalPactadoUsd is not { } totalUsd)
                throw new CotizacionPactoCambiadaException(
                    vigente is null
                        ? "No hay una cotización del dólar vigente: la venta en dólares no se puede confirmar."
                        : $"La cotización del dólar cambió desde que se calcularon los importes de esta venta (de $ {venta.CotizacionPactada:N2} a $ {vigente.Valor:N2}). " +
                          "Abrí la venta, revisá los importes con la cotización nueva, guardala y volvé a configurar el crédito.", vigente);
            if (credito.CotizacionPactoVentaId != venta.CotizacionPactadaId || credito.AnticipoPactoUsd is not { } anticipoUsd
                || venta.TotalACobrar != venta.Total || totalUsd != Moneda.PactoVentaUsd.TotalUsd(venta.TotalACobrar, q))
                throw new InvalidOperationException(reconfigurar);

            var anticipoPesos = venta.Total - credito.MontoAprobado;
            if (anticipoPesos < 0m)
                throw new InvalidOperationException(reconfigurar);
            // Etapa 2: un anticipo mixto se reconstruye desde lo persistido (el anticipo en US$ supera a los billetes).
            Moneda.PactoVentaUsd.AnticipoPacto esperado;
            try
            {
                esperado = Moneda.PactoVentaUsd.ReconstruirAnticipo(anticipoPesos, credito.AnticipoBilletePactoUsd, anticipoUsd, q);
            }
            catch (InvalidOperationException)
            {
                throw new InvalidOperationException(reconfigurar);
            }
            var capitalUsd = Moneda.PactoVentaUsd.CapitalUsd(totalUsd, esperado);
            if (esperado.Pesos != anticipoPesos || esperado.Usd != anticipoUsd || capitalUsd < 0.01m)
                throw new InvalidOperationException(reconfigurar);
            if (credito.Modalidad == ModalidadCredito.Dolares
                && (credito.MontoFinanciadoUsd != capitalUsd || credito.TipoCambioOrigenId != venta.CotizacionPactadaId))
                throw new InvalidOperationException(reconfigurar);
            return esperado;
        }

        /// <summary>
        /// Fase 4.9: al confirmar una venta en USD el pacto queda fijo con la cotización VIGENTE (VP-04): si la que se usó para calcular sus
        /// importes ya no lo es, no se confirma y se pide revisar. El total pactado se verifica contra el total a cobrar.
        /// </summary>
        private async Task ExigirPactoUsdVigenteAsync(Venta venta, bool facturaEnElMismoPaso)
        {
            if (venta.MonedaComercial != CodigoMoneda.USD)
                return;
            ExigirVentasEnDolaresDisponibles();
            if (!facturaEnElMismoPaso)
                throw new InvalidOperationException(
                    "Una venta en dólares se confirma y se factura en el mismo paso (VP-05): usá «Confirmar y facturar».");
            if (PactoVentaUsd.MotivoMedioNoPermitido(venta.TipoPago) is { } motivo)
                throw new InvalidOperationException(motivo);
            var vigente = await ProveedorPacto()!.ObtenerVigenteAsync();
            if (vigente is null || vigente.Id != venta.CotizacionPactadaId || venta.CotizacionPactada is not { } q)
                throw new CotizacionPactoCambiadaException(
                    vigente is null
                        ? "No hay una cotización del dólar vigente: la venta en dólares no se puede confirmar."
                        : $"La cotización del dólar cambió desde que se calcularon los importes de esta venta (de $ {venta.CotizacionPactada:N2} a $ {vigente.Valor:N2}). " +
                          "Abrí la venta, revisá los importes con la cotización nueva y confirmá otra vez.", vigente);
            if (venta.TotalPactadoUsd != PactoVentaUsd.TotalUsd(venta.TotalACobrar, q))
                throw new InvalidOperationException("El total pactado en dólares no coincide con el total de la venta. Abrí la venta y guardala otra vez.");
        }

        private static (decimal Porcentaje, int? AlicuotaId, string? AlicuotaNombre) CrearSnapshotIva(Producto? producto)
        {
            if (producto == null)
                return (ProductoIvaResolver.PorcentajeDefault, null, "IVA 21% (legacy)");

            var porcentaje = ProductoIvaResolver.ResolverPorcentajeIVAProducto(producto);

            if (producto.AlicuotaIVA is { Activa: true, IsDeleted: false })
                return (porcentaje, producto.AlicuotaIVAId, producto.AlicuotaIVA.Nombre);

            if (producto.Categoria?.AlicuotaIVA is { Activa: true, IsDeleted: false })
                return (porcentaje, producto.Categoria.AlicuotaIVAId, producto.Categoria.AlicuotaIVA.Nombre);

            return (porcentaje, null, $"IVA {porcentaje:0.##}%");
        }

        private async Task RestaurarCreditoPersonall(Venta venta)
        {
            if (!venta.CreditoId.HasValue)
                return;

            var credito = await _context.Creditos
                .ConCreditosEnDolares()
                .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted))
                .FirstOrDefaultAsync(c => c.Id == venta.CreditoId!.Value &&
                                          !c.IsDeleted &&
                                          c.Cliente != null);
            if (credito == null)
                return;

            await PrepararCancelacionCreditoAsync(credito);
            CancelarCreditoAsociadoAVenta(credito, $"Cancelado por baja de venta {venta.Numero}");

            _logger.LogInformation(
                "Crédito {CreditoId} cancelado por cancelación de venta {VentaId}.",
                credito.Id, venta.Id);
        }

        /// <summary>
        /// Cancela por completo el crédito asociado a una venta dada de baja (cancelada o rechazada),
        /// dejándolo fuera de EstadosVigentes para que libere cupo (CreditoDisponibleService).
        /// </summary>
        private static void CancelarCreditoAsociadoAVenta(Credito credito, string motivo)
        {
            if (credito.Estado == EstadoCredito.Cancelado)
                return;

            credito.Estado = EstadoCredito.Cancelado;
            credito.FechaFinalizacion = DateTime.UtcNow;
            credito.SaldoPendiente = 0m;
            if (credito.Modalidad == ModalidadCredito.Dolares)
                credito.SaldoPendienteUsd = 0m;
            credito.Observaciones = string.IsNullOrWhiteSpace(credito.Observaciones)
                ? motivo
                : $"{credito.Observaciones}\n{motivo}";

            foreach (var cuota in credito.Cuotas.Where(c => c.Estado != EstadoCuota.Pagada && c.Estado != EstadoCuota.Cancelada))
            {
                cuota.Estado = EstadoCuota.Cancelada;
            }
        }

        private async Task GenerarAlertasStockBajo(Venta venta)
        {
            var productoIds = venta.Detalles
                .Where(d => !d.IsDeleted)
                .Select(d => d.ProductoId)
                .Distinct()
                .ToList();

            await _alertaStockService.VerificarYGenerarAlertasAsync(productoIds);
        }

        // PUN-ML10-F: se agrega Unidad/MontoAsociado/DiasAsociado al snapshot de auditoría
        // (aditivo — nadie deserializa este JSON de vuelta a un tipo fuerte hoy) para que el
        // registro conserve con qué unidad se mostró/decidió la razón, sin perder Tipo.
        private static string SerializarRazonesAutorizacion(ValidacionVentaResult validacion) =>
            VentaRazonesAutorizacionJson.Serializar(validacion.RazonesAutorizacion);

        /// <summary>
        /// D-02: las razones exceptuadas en el alta (excepción documental/de cupo) ya tienen su autorización: se marcan por
        /// razón con el usuario y la fecha del acto. Las demás (incluida «referencias») quedan sin autorizar.
        /// </summary>
        private static void SellarRazonesExceptuadasEnAlta(ValidacionVentaResult validacion, string usuario, DateTime fechaUtc)
        {
            foreach (var razon in validacion.RazonesAutorizacion.Where(r => r.Autorizada && r.AutorizadaPor == null))
            {
                razon.AutorizadaPor = usuario;
                razon.FechaAutorizacion = fechaUtc;
            }
        }

        // CreatedBy (interceptor de auditoría) es la fuente confiable del creador. El creador sólo puede
        // autorizar si además tiene el permiso ventas.authorize.
        private void ValidarCreadorDistintoDeQuienAutoriza(Venta venta, string usuarioAutoriza, string mensaje)
        {
            if (!string.IsNullOrWhiteSpace(venta.CreatedBy) &&
                string.Equals(venta.CreatedBy, usuarioAutoriza, StringComparison.OrdinalIgnoreCase) &&
                !_currentUserService.HasPermission("ventas", "authorize"))
            {
                throw new InvalidOperationException(mensaje);
            }
        }

        /// <summary>
        /// D-02: segundo control. Quien autoriza referencias insuficientes debe tener ventas.authorize y ser distinto de
        /// quien creó la venta y de quien la modificó por última vez; si no se puede determinar quién la creó, se
        /// rechaza (opción conservadora).
        /// </summary>
        private void ValidarSegundoUsuarioParaReferencias(Venta venta, string usuarioAutoriza)
        {
            const string mensaje =
                "La excepción por referencias insuficientes debe autorizarla un segundo usuario con permiso de autorizar ventas, distinto de quien creó o modificó la venta.";

            // Quien modificó la venta: el último editor de condiciones (UsuarioSolicita) cuando está registrado (ahí UpdatedBy
            // no cuenta: lo actualiza también cada autorización parcial). Sin editor registrado (venta anterior al registro) se
            // compara con UpdatedBy de forma estricta: nunca se infiere el editor a partir de quién autorizó razones.
            var editorRegistrado = !string.IsNullOrWhiteSpace(venta.UsuarioSolicita);

            if (string.IsNullOrWhiteSpace(usuarioAutoriza)
                || string.IsNullOrWhiteSpace(venta.CreatedBy)
                || string.Equals(venta.CreatedBy, usuarioAutoriza, StringComparison.OrdinalIgnoreCase)
                || string.Equals(venta.UsuarioSolicita, usuarioAutoriza, StringComparison.OrdinalIgnoreCase)
                || (!editorRegistrado && string.Equals(venta.UpdatedBy, usuarioAutoriza, StringComparison.OrdinalIgnoreCase))
                || !_currentUserService.HasPermission("ventas", "authorize"))
            {
                throw new InvalidOperationException(mensaje);
            }
        }

        public async Task AsegurarReferenciasAutorizadasAsync(int ventaId)
        {
            var venta = await _context.Ventas
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == ventaId && !v.IsDeleted);
            if (venta == null || venta.TipoPago != TipoPago.CreditoPersonal || !venta.ClienteId.HasValue)
            {
                return;
            }

            var validacion = await _validacionVentaService.ValidarConfirmacionVentaAsync(ventaId);
            ExigirAutorizacionDeReferencias(venta, validacion);
            ExigirTodasLasRazonesAutorizadas(venta, validacion);
        }

        /// <summary>
        /// D-02: gate de confirmación. Si el cliente no alcanza el mínimo de referencias verificadas, la venta sólo avanza con
        /// una autorización registrada que cubrió esa razón (<see cref="VentaAutorizacionReferencias"/>). Una autorización
        /// anterior que no la contemplaba (las referencias se dieron de baja o dejaron de estar verificadas después) no sirve.
        /// </summary>
        internal static void ExigirAutorizacionDeReferencias(Venta venta, ValidacionVentaResult validacion)
        {
            var faltan = validacion.RazonesAutorizacion.FirstOrDefault(r => r.Tipo == TipoRazonAutorizacion.ReferenciasInsuficientes);
            if (faltan == null)
            {
                return;
            }

            // La razón de referencias tiene su propia autorización expresa. Si está dada pero la venta sigue pendiente por otra
            // razón, el bloqueo que corresponde es el de esa otra razón (lo informa el chequeo general de autorización).
            var cubierta = venta.EstadoAutorizacion is EstadoAutorizacionVenta.Autorizada or EstadoAutorizacionVenta.PendienteAutorizacion
                && VentaAutorizacionReferencias.ReferenciasAutorizadas(venta.RazonesAutorizacionJson);
            if (!cubierta)
            {
                throw MarcarAutorizacionDesactualizada(
                    new InvalidOperationException(
                        $"{faltan.Descripcion}. La venta a crédito personal requiere la autorización de un segundo usuario con permiso de autorizar ventas antes de continuar."),
                    venta);
            }
        }

        /// <summary>
        /// Clave de <see cref="Exception.Data"/> con la que el gate avisa que la venta figura Autorizada pero hoy hay razones sin
        /// autorizar: la única salida es guardar la venta de nuevo (ReconciliarRazonesVigentesEnEdicion la devuelve a pendiente).
        /// El tipo de la excepción no cambia, solo se agrega la marca; el gate sigue bloqueando igual.
        /// </summary>
        public const string ClaveAutorizacionDesactualizada = "AutorizacionDesactualizada";

        private static InvalidOperationException MarcarAutorizacionDesactualizada(InvalidOperationException ex, Venta venta)
        {
            if (venta.EstadoAutorizacion == EstadoAutorizacionVenta.Autorizada)
            {
                ex.Data[ClaveAutorizacionDesactualizada] = true;
            }

            return ex;
        }

        /// <summary>
        /// D-02: la venta solo avanza (confirmar, facturar) con TODAS sus razones autorizadas: el estado Autorizada solo se
        /// alcanza cuando cada razón tiene su autorización, y si no, el mensaje nombra las que faltan.
        /// </summary>
        internal static void ExigirTodasLasRazonesAutorizadas(Venta venta, ValidacionVentaResult validacion)
        {
            // Cada razón VIGENTE hoy necesita su autorización expresa en el JSON (no alcanza el estado global: pudo aparecer una
            // razón nueva, p. ej. una mora no bloqueante, después de autorizar otra).
            var sinAutorizar = VentaRazonesAutorizacionJson.VigentesSinAutorizar(venta.RazonesAutorizacionJson, validacion.RazonesAutorizacion);
            if (!validacion.RequiereAutorizacion && sinAutorizar.Count == 0)
            {
                return;
            }

            if (venta.EstadoAutorizacion != EstadoAutorizacionVenta.Autorizada || sinAutorizar.Count > 0)
            {
                var faltan = sinAutorizar.Count > 0
                    ? string.Join("; ", sinAutorizar.Select(r => r.TipoDisplay))
                    : VentaRazonesAutorizacionJson.DescribirPendientes(venta.RazonesAutorizacionJson);
                throw MarcarAutorizacionDesactualizada(
                    new InvalidOperationException(
                        string.IsNullOrWhiteSpace(faltan)
                            ? $"La venta requiere autorización. {validacion.MensajeResumen}"
                            : $"La venta requiere autorización. Falta autorizar: {faltan}. Guardá la venta de nuevo para pedir la autorización. {validacion.MensajeResumen}"),
                    venta);
            }
        }

        /// <summary>
        /// Invariante «Autorizada => ninguna razón vigente sin autorizar» en la edición: si la venta sigue Autorizada pero hoy
        /// hay una razón vigente (p. ej. mora no bloqueante) sin su autorización, vuelve a pendiente y conserva solo las
        /// autorizaciones de las razones que siguen vigentes.
        /// </summary>
        private void ReconciliarRazonesVigentesEnEdicion(Venta venta, ValidacionVentaResult validacion)
        {
            if (venta.EstadoAutorizacion != EstadoAutorizacionVenta.Autorizada)
            {
                return;
            }

            var sinAutorizar = VentaRazonesAutorizacionJson.VigentesSinAutorizar(venta.RazonesAutorizacionJson, validacion.RazonesAutorizacion);
            if (sinAutorizar.Count == 0)
            {
                return;
            }

            _auditoria?.AgregarEvento("Ventas", "InvalidarAutorizacionRazonNueva", $"Venta:{venta.Id}",
                $"La venta estaba autorizada pero hoy hay razones sin autorizar ({string.Join(", ", sinAutorizar.Select(r => r.Tipo))}): vuelve a pendiente");
            venta.RazonesAutorizacionJson = VentaRazonesAutorizacionJson.Serializar(
                VentaRazonesAutorizacionJson.ConAutorizacionPrevia(venta.RazonesAutorizacionJson, validacion.RazonesAutorizacion));
            venta.EstadoAutorizacion = EstadoAutorizacionVenta.PendienteAutorizacion;
            venta.FechaSolicitudAutorizacion = DateTime.UtcNow;
            venta.UsuarioAutoriza = null;
            venta.FechaAutorizacion = null;
            venta.MotivoAutorizacion = null;
            venta.RequiereAutorizacion = true;
        }

        private async Task VerificarAutorizacionSiCorrespondeAsync(Venta venta, VentaViewModel viewModel, decimal totalAnterior)
        {
            if (viewModel.TipoPago == TipoPago.CreditoPersonal)
            {
                // Usar el servicio de validación unificado
                // FIN-S-002 (A2): cliente canónico de la entidad, nunca el del POST. Se evalúa el cupo
                // general (creditoId null), como hacía el flujo real, donde el form no envía CreditoId:
                // el crédito propio de la venta (PendienteConfiguracion/Configurado) no es un crédito
                // "Activo" contra el cual medir el cupo y marcaría NoViable, pisando RequiereAutorizacion.
                var validacion = await _validacionVentaService.ValidarVentaCreditoPersonalAsync(
                    venta.ClienteId ?? throw new InvalidOperationException("El crédito requiere un cliente registrado."),
                    venta.Total,
                    null);

                venta.RequiereAutorizacion = validacion.RequiereAutorizacion;

                if (venta.RequiereAutorizacion &&
                    venta.EstadoAutorizacion == EstadoAutorizacionVenta.NoRequiere)
                {
                    venta.EstadoAutorizacion = EstadoAutorizacionVenta.PendienteAutorizacion;
                    venta.FechaSolicitudAutorizacion = DateTime.UtcNow;
                }

                AplicarAutorizacionDeReferenciasEnEdicion(venta, validacion, totalAnterior);
                ReconciliarRazonesVigentesEnEdicion(venta, validacion);
            }
        }

        /// <summary>
        /// D-02: en la edición de una venta que ya tiene crédito, la excepción por referencias vale sólo para esta venta y
        /// estas condiciones. Si faltan referencias y la venta estaba autorizada sin que esa autorización las cubriera, o
        /// cambió el monto desde que se autorizó, la autorización se invalida y vuelve a quedar pendiente de un segundo
        /// usuario. El cliente no puede cambiar una vez que existe el crédito (ver ActualizarDatosVenta).
        /// </summary>
        private void AplicarAutorizacionDeReferenciasEnEdicion(Venta venta, ValidacionVentaResult validacion, decimal totalAnterior)
        {
            if (!validacion.RazonesAutorizacion.Any(r => r.Tipo == TipoRazonAutorizacion.ReferenciasInsuficientes))
            {
                // Hoy las referencias alcanzan. Si el monto cambió, la excepción que se dio para el monto anterior ya no
                // puede volver a valer: se retira esa razón de lo autorizado, de modo que si las referencias vuelven a
                // faltar se exija un segundo usuario nuevo para el monto actual (la fecha y el usuario originales quedan
                // en la auditoría).
                // Solo se retira la razon de referencias (con su autorizacion); las demas razones conservan la suya.
                if (venta.Total != totalAnterior
                    && ((venta.EstadoAutorizacion == EstadoAutorizacionVenta.Autorizada
                            && VentaAutorizacionReferencias.ContieneReferencias(venta.RazonesAutorizacionJson))
                        || (venta.EstadoAutorizacion == EstadoAutorizacionVenta.PendienteAutorizacion
                            && VentaAutorizacionReferencias.ReferenciasAutorizadas(venta.RazonesAutorizacionJson))))
                {
                    _auditoria?.AgregarEvento("Ventas", "InvalidarExcepcionReferencias", $"Venta:{venta.Id}",
                        $"El total cambió de {totalAnterior.ToString("0.00", CultureInfo.InvariantCulture)} a {venta.Total.ToString("0.00", CultureInfo.InvariantCulture)} con las referencias ya suficientes: la excepción de {venta.UsuarioAutoriza} por referencias deja de valer para este monto");
                    venta.RazonesAutorizacionJson = VentaAutorizacionReferencias.QuitarReferencias(venta.RazonesAutorizacionJson);
                }

                return;
            }

            var cubria = venta.EstadoAutorizacion is EstadoAutorizacionVenta.Autorizada or EstadoAutorizacionVenta.PendienteAutorizacion
                && VentaAutorizacionReferencias.ReferenciasAutorizadas(venta.RazonesAutorizacionJson);

            if (cubria && venta.Total == totalAnterior)
            {
                return; // misma venta, mismas condiciones: la autorización vigente sigue valiendo
            }

            if (venta.EstadoAutorizacion == EstadoAutorizacionVenta.Rechazada)
            {
                return; // una venta rechazada no se reabre por editarla
            }

            if (venta.EstadoAutorizacion == EstadoAutorizacionVenta.Autorizada)
            {
                _auditoria?.AgregarEvento("Ventas", "InvalidarExcepcionReferencias", $"Venta:{venta.Id}",
                    cubria
                        ? $"El total cambió de {totalAnterior.ToString("0.00", CultureInfo.InvariantCulture)} a {venta.Total.ToString("0.00", CultureInfo.InvariantCulture)}: se invalida la autorización de {venta.UsuarioAutoriza}"
                        : $"Las referencias verificadas dejaron de alcanzar y la autorización de {venta.UsuarioAutoriza} no las contemplaba");
                venta.EstadoAutorizacion = EstadoAutorizacionVenta.PendienteAutorizacion;
                venta.FechaSolicitudAutorizacion = DateTime.UtcNow;
                venta.UsuarioAutoriza = null;
                venta.FechaAutorizacion = null;
                venta.MotivoAutorizacion = null;
            }

            venta.RequiereAutorizacion = true;
            venta.RazonesAutorizacionJson = SerializarRazonesAutorizacion(validacion);
        }

        private async Task GuardarDatosAdicionales(int ventaId, VentaViewModel viewModel)
        {
            if (viewModel.DatosTarjeta != null && TipoPagoRequiereDatosTarjeta(viewModel.TipoPago))
            {
                var envioPendiente = viewModel.TieneEnvio && viewModel.Envio is { IncluidoEnTotal: true }
                    ? viewModel.Envio.CostoEnvio
                    : 0m;
                await GuardarDatosTarjetaAsync(ventaId, viewModel.DatosTarjeta, envioPendiente);
            }

            if (viewModel.DatosCheque != null && viewModel.TipoPago == TipoPago.Cheque)
            {
                await GuardarDatosChequeAsync(ventaId, viewModel.DatosCheque);
            }

            if (viewModel.TieneEnvio && viewModel.Envio != null)
            {
                await GuardarEnvioAsync(ventaId, viewModel.Envio);
            }
        }

        /// <summary>
        /// Alta del envío al crear la venta (equivalente a GuardarDatosTarjetaAsync para
        /// DatosTarjeta). Idempotente igual que su par: si ya existe un envío para la
        /// venta, no lo duplica ni lo pisa en silencio.
        /// </summary>
        private async Task<bool> GuardarEnvioAsync(int ventaId, VentaEnvioViewModel datosEnvio)
        {
            var yaExiste = await _context.VentaEnvios
                .AnyAsync(e => e.VentaId == ventaId && !e.IsDeleted);
            if (yaExiste)
                return false;

            var envio = _mapper.Map<VentaEnvio>(datosEnvio);
            envio.VentaId = ventaId;
            envio.Estado = EstadoEnvio.Pendiente;
            envio.CostoEstandarServicio = await CostoEstandarEnvioAsync(envio);

            _context.VentaEnvios.Add(envio);
            await _context.SaveChangesAsync();

            return true;
        }

        private async Task AsegurarSnapshotLimiteCreditoAsync(Venta venta)
        {
            if (venta.TipoPago != TipoPago.CreditoPersonal)
            {
                return;
            }

            if (venta.LimiteAplicado.HasValue)
            {
                return;
            }

            await CapturarSnapshotLimiteCreditoAsync(venta);
        }

        private async Task ValidarCupoDisponibleEnConfirmacionAsync(Venta venta, decimal montoOperacion)
        {
            if (venta.TipoPago != TipoPago.CreditoPersonal || montoOperacion <= 0m)
            {
                return;
            }

            try
            {
                var disponible = await _creditoDisponibleService.CalcularDisponibleAsync(venta.ClienteId ?? throw new InvalidOperationException("El crédito requiere un cliente registrado."));

                if (disponible.Limite <= 0m)
                {
                    _logger.LogDebug(
                        "Validación de cupo omitida en venta {VentaId}: límite efectivo no configurado (<= 0).",
                        venta.Id);
                    return;
                }

                // El crédito propio de esta venta ya cuenta como "vigente" dentro de SaldoVigente
                // (CalcularDisponibleAsync suma todos los créditos no finalizados/rechazados/cancelados
                // del cliente, y ese crédito ya existe en PendienteConfiguracion/Configurado antes de
                // confirmar). Hay que recalcular el disponible excluyendo su propio saldo del total
                // vigente y volver a aplicar el mismo clamp a 0 -no simplemente sumarle el saldo propio
                // al Disponible ya clampeado, porque eso perdería el exceso cuando OTRA deuda ya supera
                // el límite por sí sola-. Sin esto, el crédito se descuenta dos veces (una como saldo
                // vigente, otra como monto requerido de esta misma operación) y el cupo aparece en $0
                // aunque el cliente no tenga ninguna otra deuda.
                var saldoVigenteExcluyendoPropio = disponible.SaldoVigente;
                var creditoPropio = venta.Credito;

                if (creditoPropio != null
                    && creditoPropio.SaldoPendiente > 0m
                    && creditoPropio.Estado is not (EstadoCredito.Finalizado or EstadoCredito.Rechazado or EstadoCredito.Cancelado))
                {
                    // Un crédito en dólares consume cupo por su saldo en dólares a la cotización del día (C-10), igual que en CalcularDisponibleAsync.
                    var saldoPropio = creditoPropio.SaldoPendiente;
                    if (creditoPropio.Modalidad == ModalidadCredito.Dolares)
                    {
                        var cotizacionDelDia = _cotizacionesDolares is null ? null : (await _cotizacionesDolares.ObtenerAsync())?.Compra;
                        saldoPropio = ValuacionDeuda.SaldoCreditoEnPesos(
                            creditoPropio.Modalidad, creditoPropio.SaldoPendiente, creditoPropio.SaldoPendienteUsd, cotizacionDelDia, creditoPropio.TipoCambioOrigen);
                    }
                    saldoVigenteExcluyendoPropio -= saldoPropio;
                }

                var disponibleParaEstaOperacion = Math.Max(0m, disponible.Limite - saldoVigenteExcluyendoPropio);

                if (montoOperacion > disponibleParaEstaOperacion)
                {
                    throw new InvalidOperationException(
                        $"Cupo de crédito insuficiente para confirmar la venta. " +
                        $"Disponible actual: ${disponibleParaEstaOperacion:N2}, requerido: ${montoOperacion:N2}. " +
                        $"Fórmula aplicada: Disponible = LímiteEfectivo - SaldoPendienteVigente (excluyendo el crédito propio de esta venta; no suma cuotas futuras por separado ni mora adicional)."
                    );
                }
            }
            catch (CreditoDisponibleException ex)
            {
                _logger.LogWarning(
                    ex,
                    "No se pudo calcular cupo disponible para validar venta {VentaId}. Se mantiene validación legacy por saldo de crédito asociado.",
                    venta.Id);
            }
        }

        #endregion

        #region Resolución de Totales

        public async Task<decimal?> GetTotalVentaAsync(int ventaId)
        {
            var venta = await _context.Ventas
                .Include(v => v.Detalles)
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == ventaId && !v.IsDeleted);

            if (venta == null)
                return null;

            if (venta.Total > 0)
                return venta.Total;

            var detalles = (venta.Detalles ?? new List<VentaDetalle>())
                .Where(d => !d.IsDeleted)
                .ToList();

            if (detalles.Count == 0)
            {
                // Último recurso: consulta directa si la navegación no trajo datos
                detalles = await _context.VentaDetalles
                    .AsNoTracking()
                    .Where(d => d.VentaId == ventaId && !d.IsDeleted)
                    .ToListAsync();
            }

            if (detalles.Count == 0)
                return 0m;

            var subtotal = detalles.Sum(d =>
                d.Subtotal > 0
                    ? d.Subtotal
                    : CalcularSubtotalLineaConDescuento(d.PrecioUnitario, d.Cantidad, d.Descuento));

            var subtotalConDescuento = subtotal - venta.Descuento;
            return Math.Max(0m, subtotalConDescuento);
        }

        #endregion
    }
}
