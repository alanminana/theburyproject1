using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Validators;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services;

public sealed class CotizacionConversionService : ICotizacionConversionService
{
    private readonly AppDbContext _context;
    private readonly VentaNumberGenerator _numberGenerator;
    private readonly IPrecioVigenteResolver _precioResolver;
    // VENTA-COTIZACION-REWORK-03 (auditoría en vivo del usuario, 2026-09-15): Crédito personal
    // reutiliza la MISMA evaluación de autorización y creación de crédito que ya usa
    // VentaService.CreateAsync — antes esta clase hardcodeaba RequiereAutorizacion=false/
    // EstadoAutorizacion=NoRequiere para CUALQUIER medio (incluido Crédito personal) y nunca
    // creaba el Credito real, un segundo camino de autorización no auditado que contradecía lo
    // que la misma venta habría mostrado creada desde Venta/Create. Ningún otro medio de pago
    // cambia de comportamiento.
    private readonly IValidacionVentaService _validacionVentaService;
    private readonly IVentaService _ventaService;
    private readonly ICurrentUserService _currentUserService;
    // COTIZACION-MIVENTA-02: ambos de sólo lectura para el preflight — ninguno persiste ni
    // reserva nada (ValidarStock lee Producto.StockActual en memoria;
    // ObtenerAperturaActivaParaUsuarioAsync ya se usa como chequeo puro en
    // AsegurarCajaAbiertaParaUsuarioActualAsync).
    private readonly IVentaValidator _ventaValidator;
    private readonly ICajaService _cajaService;
    // PROBLEMA 1 (contrato de Crédito personal — pedido del usuario 2026-09-17, §7): sólo
    // lectura, para enriquecer (nunca bloquear más de lo que ya bloquea) el aviso de Crédito
    // personal con los datos contractuales del cliente que YA sabemos que van a faltar.
    private readonly IContratoVentaCreditoService _contratoVentaCreditoService;
    private readonly ILogger<CotizacionConversionService> _logger;
    // Fase 4.9: presupuestos en USD (opcionales: sin ellos un presupuesto en USD no se convierte).
    private readonly ICotizacionPactoProvider? _cotizacionPacto;
    private readonly ICriteriosDolares? _criteriosDolares;
    private readonly IRelojComercial _reloj;

    /// <summary>
    /// Fase 4.9: cotización con la que se convierte un presupuesto en USD. La del presupuesto si sigue vigente; si cambió, la vigente solo si se
    /// le mostró al operador (reconfirmación). Devuelve un resultado fallido (sin efectos) en cualquier otro caso.
    /// </summary>
    private async Task<(CotizacionPacto? Pacto, CotizacionConversionResultado? Rechazo)> ResolverPactoConversionAsync(
        Cotizacion cotizacion, CotizacionConversionRequest request, CancellationToken cancellationToken)
    {
        if (_cotizacionPacto is null || _criteriosDolares is null)
            return (null, CotizacionConversionResultado.Fallido(cotizacion.Id, ["Las ventas en dólares no están disponibles en esta instalación."]));
        // Convertir un presupuesto en dólares crea una venta pactada en dólares: mismo criterio fiscal (VP-05) y mismo permiso que elegir la moneda.
        if (_criteriosDolares.MotivoCriterioPendiente(CriterioPendienteDolares.FacturacionDeVentasEnDolares) is { } criterio)
            return (null, CotizacionConversionResultado.Fallido(cotizacion.Id, ["Las ventas en dólares no están disponibles: " + criterio]));
        if (!_currentUserService.HasPermission(PermisosDolares.ModuloVentas, PermisosDolares.AccionPactarDolares))
            return (null, CotizacionConversionResultado.Fallido(cotizacion.Id, [PermisosDolares.MotivoSinPactarDolares]));
        if (request.ConfirmarVenta)
            return (null, CotizacionConversionResultado.Fallido(cotizacion.Id,
                ["Un presupuesto en dólares se convierte en una venta sin confirmar: confirmala y facturala desde la venta, donde se elige el cobro."]));
        if (PactoVentaUsd.MotivoMedioNoPermitido(MapearTipoPago(cotizacion.MedioPagoSeleccionado)) is { } medio)
            return (null, CotizacionConversionResultado.Fallido(cotizacion.Id, [medio]));
        var vigente = await _cotizacionPacto.ObtenerVigenteAsync(cancellationToken);
        if (vigente is null)
            return (null, new CotizacionConversionResultado
            {
                Exitoso = false,
                CotizacionId = cotizacion.Id,
                Errores = [MensajeSinCotizacionVigente],
                // B-9: se arregla cargando el dólar de hoy.
                Falta = FaltaConfiguracion.CotizacionDolar
            });
        if (vigente.Id != cotizacion.CotizacionPactadaId && request.CotizacionPactoMostradaId != vigente.Id)
            return (null, new CotizacionConversionResultado
            {
                Exitoso = false,
                CotizacionId = cotizacion.Id,
                CotizacionDolarCambio = true,
                CotizacionVigente = vigente.Valor,
                CotizacionVigenteId = vigente.Id,
                Errores =
                [
                    $"La cotización del dólar cambió desde el presupuesto (de $ {cotizacion.CotizacionPactada:N2} a $ {vigente.Valor:N2}). " +
                    "Los precios en dólares se conservan; sus pesos se recalculan con la cotización vigente. Revisá el importe y confirmá la conversión."
                ]
            });
        return (vigente, null);
    }

    public CotizacionConversionService(
        AppDbContext context,
        VentaNumberGenerator numberGenerator,
        IPrecioVigenteResolver precioResolver,
        IValidacionVentaService validacionVentaService,
        IVentaService ventaService,
        ICurrentUserService currentUserService,
        IVentaValidator ventaValidator,
        ICajaService cajaService,
        IContratoVentaCreditoService contratoVentaCreditoService,
        IProductoUnidadService productoUnidadService,
        ILogger<CotizacionConversionService> logger,
        ICotizacionPactoProvider? cotizacionPacto = null,
        ICriteriosDolares? criteriosDolares = null,
        IRelojComercial? reloj = null)
    {
        _reloj = reloj ?? RelojComercial.Sistema;
        _cotizacionPacto = cotizacionPacto;
        _criteriosDolares = criteriosDolares;
        _context = context;
        _numberGenerator = numberGenerator;
        _precioResolver = precioResolver;
        _validacionVentaService = validacionVentaService;
        _ventaService = ventaService;
        _currentUserService = currentUserService;
        _ventaValidator = ventaValidator;
        _cajaService = cajaService;
        _contratoVentaCreditoService = contratoVentaCreditoService;
        // productoUnidadService queda sin uso: desde el cierre del 2026-12-15 la conversión no marca la unidad (la marca la confirmación).
        // Se conserva en la firma porque los dobles de prueba construyen este servicio con argumentos posicionales.
        _logger = logger;
    }

    private const string MensajeConversionSinPermisoDescuento =
        "Esta cotización incluye descuentos manuales. Para convertirla en venta necesitás el permiso «Aplicar descuentos».";

    // El mismo texto en la vista previa y en la conversión; los dos suman «Configurar el dólar de hoy» (B-9).
    private const string MensajeSinCotizacionVigente =
        "No hay una cotización del dólar vigente: el presupuesto en dólares no se puede convertir. Actualizá la cotización y volvé a intentar.";

    private static bool TieneDescuentosManuales(Cotizacion cotizacion) =>
        cotizacion.Detalles.Any(d =>
            (d.DescuentoImporteSnapshot ?? 0m) > 0m || (d.DescuentoPorcentajeSnapshot ?? 0m) > 0m)
        || ResolverDescuentoGeneralCotizado(cotizacion) > 0m;

    /// <summary>
    /// Descuento general (sobre el total de productos) que se cotizó. La cotización no lo guarda como
    /// campo propio: persiste <c>DescuentoTotal</c> (líneas + general) y el subtotal de cada línea ya
    /// descontado, así que el general es lo que falta para llegar de la suma de líneas a
    /// <c>Subtotal - DescuentoTotal</c>. Nunca negativo (cotizaciones viejas o inconsistentes = 0).
    /// </summary>
    private static decimal ResolverDescuentoGeneralCotizado(Cotizacion cotizacion)
    {
        var sumaLineas = cotizacion.Detalles.Sum(d => d.Subtotal);
        return Math.Max(0m, Redondear(sumaLineas - (cotizacion.Subtotal - cotizacion.DescuentoTotal)));
    }

    private bool PuedeAplicarDescuentos() =>
        _currentUserService.HasPermission(
            VentaConstants.PermisoDescuento.Modulo, VentaConstants.PermisoDescuento.Accion);

    public async Task<CotizacionConversionPreviewResultado> PreviewConversionAsync(
        int cotizacionId,
        CancellationToken cancellationToken = default)
    {
        // Se lee ANTES que los precios: si cambia en el medio, la referencia queda vieja y la conversión se rechaza.
        var referencia = await ReferenciaMonetaria.LeerAsync(_context, cancellationToken);
        var referenciaVista = referencia.Token;

        var cotizacion = await _context.Cotizaciones
            .Include(c => c.Detalles)
            .FirstOrDefaultAsync(c => c.Id == cotizacionId, cancellationToken);

        if (cotizacion is null)
        {
            return new CotizacionConversionPreviewResultado
            {
                Convertible = false,
                CotizacionId = cotizacionId,
                Errores = { $"La cotización {cotizacionId} no existe." }
            };
        }

        var errores = new List<string>();
        var advertencias = new List<string>();

        ValidarEstadoConvertible(cotizacion, errores);

        var clienteId = cotizacion.ClienteId;
        var clienteFaltante = clienteId is null && ErrorContactoLibre(cotizacion) != null;
        // Sólo bloquea el preview (Convertible=false) cuando el medio es Crédito personal: ese caso
        // necesita un cliente real ya asignado para evaluar riesgo/contrato, no un simple override.
        // Para el resto de los medios, ConvertirAsync ya acepta ClienteIdOverride (ver
        // Convertir_SinClienteConOverride_Convierte); marcarlo acá como error no-recuperable
        // contradecía al propio flujo de la UI, que ofrece buscar y asignar un cliente en el mismo
        // modal para resolver justo esta condición — el botón quedaba deshabilitado para siempre.
        if (clienteFaltante && cotizacion.MedioPagoSeleccionado == CotizacionMedioPagoTipo.CreditoPersonal)
            errores.Add("La cotización no tiene cliente asignado. Asignar un cliente es obligatorio para crear la venta.");

        var productoIds = cotizacion.Detalles.Select(d => d.ProductoId).Distinct().ToList();

        Dictionary<int, Producto> productos = new();
        IReadOnlyDictionary<int, PrecioVigenteResultado> preciosActuales = new Dictionary<int, PrecioVigenteResultado>();

        if (productoIds.Count > 0)
        {
            productos = await _context.Productos
                .Where(p => productoIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, cancellationToken);

            if (!errores.Any())
            {
                preciosActuales = await _precioResolver.ResolverBatchAsync(
                    productoIds, listaId: null, fecha: null, cancellationToken);
            }
        }

        // Fase 4.9: un presupuesto en USD se revisa en dólares (los US$ de cada línea son el contrato; sus pesos dependen de la cotización) y
        // contra la cotización vigente, que es con la que se convertiría (reconfirmación si cambió).
        var enUsd = cotizacion.MonedaComercial == CodigoMoneda.USD;
        var vigenteUsd = enUsd && _cotizacionPacto is not null ? await _cotizacionPacto.ObtenerVigenteAsync(cancellationToken) : null;
        var cotizacionCambio = enUsd && vigenteUsd is not null && vigenteUsd.Id != cotizacion.CotizacionPactadaId;
        FaltaConfiguracion? falta = null;
        if (enUsd && vigenteUsd is null)
        {
            errores.Add(MensajeSinCotizacionVigente);
            // B-9: con el proveedor de cotizaciones disponible, se arregla cargando el dólar de hoy.
            if (_cotizacionPacto is not null)
                falta = FaltaConfiguracion.CotizacionDolar;
        }

        var detallesPreview = new List<CotizacionConversionDetallePreview>();
        bool hayCambiosDePrecios = false;
        bool hayProductosTrazables = false;

        foreach (var detalle in cotizacion.Detalles)
        {
            productos.TryGetValue(detalle.ProductoId, out var producto);
            preciosActuales.TryGetValue(detalle.ProductoId, out var precioActualResult);

            var activo = producto?.Activo ?? false;
            if (!activo)
                errores.Add($"El producto '{detalle.NombreProductoSnapshot}' (ID {detalle.ProductoId}) ya no está activo.");

            decimal? precioActual = precioActualResult?.PrecioFinalConIva;
            bool precioCambio = precioActual.HasValue
                && Math.Abs(precioActual.Value - detalle.PrecioUnitarioSnapshot) > 0.01m;
            decimal? cotizadoUsd = null, actualUsd = null;
            if (enUsd)
            {
                cotizadoUsd = detalle.PrecioUnitarioPactadoUsd;
                // US$ contractual = publicado al centavo (mismo redondeo que el simulador y el pacto).
                actualUsd = referencia.Dolarizado
                    ? PactoVentaUsd.UsdPublicado(precioActualResult, producto?.PrecioVentaUsd) is { } publicado
                        ? decimal.Round(publicado, PactoVentaUsd.DecimalesUsd, MidpointRounding.AwayFromZero) : null
                    : precioActual is { } pesosHoy && vigenteUsd is not null ? PactoVentaUsd.TotalUsd(pesosHoy, vigenteUsd.Valor) : null;
                precioCambio = cotizadoUsd.HasValue && actualUsd.HasValue && cotizadoUsd.Value != actualUsd.Value;
            }

            // Ya elegida en la cotización (ProductoUnidadId): no hace falta advertir. Se revalida al convertir y
            // la marca Vendida la confirmación de la venta, igual que en la venta directa.
            bool requiereUnidad = (producto?.RequiereNumeroSerie ?? false) && !detalle.ProductoUnidadId.HasValue;

            var detalleAdvertencias = new List<string>();
            if (precioCambio)
            {
                hayCambiosDePrecios = true;
                detalleAdvertencias.Add(enUsd
                    ? $"El precio en dólares cambió de US$ {cotizadoUsd:N2} a US$ {actualUsd:N2}."
                    : $"El precio cambió de {detalle.PrecioUnitarioSnapshot:C} a {precioActual:C}.");
            }
            if (requiereUnidad)
            {
                hayProductosTrazables = true;
                detalleAdvertencias.Add("Requiere selección de unidad física antes de confirmar la venta.");
            }

            // En USD la diferencia en pesos mezclaría el cambio de precio con el de cotización: se informa en dólares.
            decimal? diferenciaUnitaria = precioActual.HasValue && !enUsd
                ? precioActual.Value - detalle.PrecioUnitarioSnapshot
                : null;
            decimal? diferenciaUnitariaUsd = cotizadoUsd.HasValue && actualUsd.HasValue ? actualUsd.Value - cotizadoUsd.Value : null;
            decimal? diferenciaTotal = diferenciaUnitaria.HasValue
                ? diferenciaUnitaria.Value * (int)detalle.Cantidad
                : null;

            detallesPreview.Add(new CotizacionConversionDetallePreview
            {
                ProductoId = detalle.ProductoId,
                CodigoProducto = detalle.CodigoProductoSnapshot,
                NombreProducto = detalle.NombreProductoSnapshot,
                Cantidad = (int)detalle.Cantidad,
                PrecioCotizado = detalle.PrecioUnitarioSnapshot,
                PrecioActual = precioActual,
                ProductoActivo = activo,
                PrecioCambio = precioCambio,
                RequiereUnidadFisica = requiereUnidad,
                DiferenciaUnitaria = diferenciaUnitaria,
                DiferenciaTotal = diferenciaTotal,
                PrecioCotizadoUsd = cotizadoUsd,
                PrecioActualUsd = actualUsd,
                DiferenciaUnitariaUsd = diferenciaUnitariaUsd,
                DiferenciaTotalUsd = diferenciaUnitariaUsd * (int)detalle.Cantidad,
                Advertencias = detalleAdvertencias
            });
        }

        if (hayCambiosDePrecios)
            advertencias.Add("Uno o más precios cambiaron desde que se emitió la cotización. Revisar antes de confirmar la venta.");
        if (cotizacionCambio)
            advertencias.Add($"La cotización del dólar cambió desde el presupuesto (de $ {cotizacion.CotizacionPactada:N2} a $ {vigenteUsd!.Valor:N2}). " +
                             "Con el precio cotizado se conservan los US$ de cada producto y sus pesos se recalculan con la vigente; se pedirá reconfirmar.");

        if (hayProductosTrazables)
            advertencias.Add("Hay productos que requieren selección de unidad física. Deberán asignarse antes de confirmar la venta.");

        var vencida = EsVencida(cotizacion);

        return new CotizacionConversionPreviewResultado
        {
            Convertible = errores.Count == 0,
            Errores = errores,
            Advertencias = advertencias,
            CotizacionId = cotizacionId,
            EstadoCotizacion = cotizacion.Estado,
            ClienteId = clienteId,
            ClienteFaltante = clienteFaltante,
            CotizacionVencida = vencida,
            HayCambiosDePrecios = hayCambiosDePrecios,
            ReferenciaMonetaria = referenciaVista,
            HayProductosTrazables = hayProductosTrazables,
            TotalCotizado = cotizacion.TotalSeleccionado ?? cotizacion.TotalBase,
            ImporteEnvio = cotizacion.ImporteEnvio,
            TotalACobrar = cotizacion.TotalACobrar,
            AnticipoCotizado = cotizacion.Anticipo,
            MonedaComercial = cotizacion.MonedaComercial,
            TotalPactadoUsd = cotizacion.TotalPactadoUsd,
            CotizacionPresupuesto = cotizacion.CotizacionPactada,
            CotizacionVigente = vigenteUsd?.Valor,
            CotizacionCambio = cotizacionCambio,
            Falta = falta,
            Detalles = detallesPreview
        };
    }

    // COTIZACION-MIVENTA-02: sólo lectura — no abre transacción, no persiste nada, no reserva
    // caja ni cupo. Reutiliza las MISMAS reglas que ConfirmarVentaAsync exige después de crear
    // (IVentaValidator.ValidarStock, ICajaService.ObtenerAperturaActivaParaUsuarioAsync) para
    // poder avisar ANTES de crear la Venta — "Confirmar Mi Venta" nunca debe crear una Venta que
    // ya sabíamos no iba a poder confirmarse.
    public async Task<CotizacionMiVentaPreflightResultado> PreflightConversionAsync(
        int cotizacionId,
        CotizacionConversionRequest request,
        string usuario,
        CancellationToken cancellationToken = default)
    {
        var bloqueos = new List<CotizacionMiVentaBloqueo>();

        var cotizacion = await _context.Cotizaciones
            .Include(c => c.Detalles)
            .FirstOrDefaultAsync(c => c.Id == cotizacionId, cancellationToken);

        if (cotizacion is null)
        {
            bloqueos.Add(new CotizacionMiVentaBloqueo { Codigo = "no_encontrada", Mensaje = $"La cotización {cotizacionId} no existe." });
            return new CotizacionMiVentaPreflightResultado { Listo = false, Bloqueos = bloqueos };
        }

        var erroresEstado = new List<string>();
        ValidarEstadoConvertible(cotizacion, erroresEstado);
        foreach (var error in erroresEstado)
            bloqueos.Add(new CotizacionMiVentaBloqueo { Codigo = "cotizacion_invalida", Mensaje = error });

        if (TieneDescuentosManuales(cotizacion) && !PuedeAplicarDescuentos())
            bloqueos.Add(new CotizacionMiVentaBloqueo { Codigo = "sin_permiso_descuento", Mensaje = MensajeConversionSinPermisoDescuento });

        // Fase 4.9: un presupuesto en dólares se convierte en una venta sin confirmar (el cobro en dólares se elige en la venta).
        if (cotizacion.MonedaComercial == CodigoMoneda.USD)
            bloqueos.Add(new CotizacionMiVentaBloqueo
            {
                Codigo = "presupuesto_usd",
                Mensaje = "Un presupuesto en dólares se cobra y se factura desde la venta.",
                AccionSugerida = "Completar después"
            });

        var clienteId = request.ClienteIdOverride ?? cotizacion.ClienteId;
        if (clienteId is null && ErrorContactoLibre(cotizacion) is { } errorContacto)
            bloqueos.Add(new CotizacionMiVentaBloqueo { Codigo = "sin_cliente", Mensaje = errorContacto });

        var tipoPago = MapearTipoPago(cotizacion.MedioPagoSeleccionado);
        var esCreditoPersonal = tipoPago == TipoPago.CreditoPersonal;

        // VentaValidator.ValidarEstadoParaConfirmacion sólo acepta Cotización/Presupuesto/
        // PendienteRequisitos, y AplicarResultadoValidacionAsync deja toda venta de Crédito
        // personal en PendienteFinanciacion — confirmar en el mismo paso es estructuralmente
        // imposible hasta configurar el plan en el wizard (Credito/ConfigurarVenta). No es una
        // ambigüedad de negocio: es una regla real ya existente, se reporta tal cual es.
        if (esCreditoPersonal)
        {
            var mensaje = "El crédito personal se completa en la venta: plan, primera cuota y contrato.";

            // §7 del pedido: NO bloquea más de lo que ya bloquea arriba (Crédito personal
            // nunca puede confirmarse en un paso, ver comentario de más arriba) — sólo
            // adelanta, sin inventar nada, que el contrato que el wizard va a exigir después
            // también le va a faltar completar datos del cliente. Misma regla que
            // ContratoVentaCreditoService.ValidarDatosParaGenerarAsync exige sobre el Cliente,
            // corrida acá sobre el cliente ya persistido (todavía no existe Venta/Crédito).
            if (clienteId.HasValue)
            {
                var clienteParaContrato = await _context.Clientes
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == clienteId.Value, cancellationToken);
                var validacionContrato = _contratoVentaCreditoService.ValidarDatosClienteParaContrato(clienteParaContrato);
                if (!validacionContrato.EsValido)
                {
                    mensaje += " Además, para el contrato de Crédito personal también van a faltar estos datos del cliente: "
                        + string.Join(" ", validacionContrato.Errores);
                }
            }

            bloqueos.Add(new CotizacionMiVentaBloqueo
            {
                Codigo = "credito_personal_requiere_wizard",
                Mensaje = mensaje,
                AccionSugerida = "Completar después"
            });
        }

        // Stock: misma regla que corre ConfirmarVentaAsync después de crear (VentaValidator.
        // ValidarStock), corrida ahora sobre una Venta en memoria, sin persistir nada.
        var productoIds = cotizacion.Detalles.Select(d => d.ProductoId).Distinct().ToList();
        if (productoIds.Count > 0)
        {
            var productosStock = await _context.Productos
                .Where(p => productoIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, cancellationToken);

            var ventaEnMemoria = new Venta();
            foreach (var detalle in cotizacion.Detalles)
            {
                productosStock.TryGetValue(detalle.ProductoId, out var producto);
                ventaEnMemoria.Detalles.Add(new VentaDetalle
                {
                    ProductoId = detalle.ProductoId,
                    Cantidad = (int)detalle.Cantidad,
                    Producto = producto!
                });
            }

            try
            {
                _ventaValidator.ValidarStock(ventaEnMemoria);
            }
            catch (InvalidOperationException ex)
            {
                bloqueos.Add(new CotizacionMiVentaBloqueo { Codigo = "stock", Mensaje = ex.Message });
            }
        }

        // Caja: mismo chequeo que AsegurarCajaAbiertaParaUsuarioActualAsync corre dentro de
        // ConfirmarVentaAsync, sin lanzar — acá sólo se consulta.
        var apertura = await _cajaService.ObtenerAperturaActivaParaUsuarioAsync(usuario);
        if (apertura is null)
        {
            bloqueos.Add(new CotizacionMiVentaBloqueo
            {
                Codigo = "sin_caja",
                Mensaje = "No hay una caja abierta a tu nombre. Confirmar la venta requiere una caja abierta.",
                AccionSugerida = "Abrir caja"
            });
        }

        // Permisos: mismos que ya exigen los atributos [PermisoRequerido] de VentaController
        // que ConfirmarYFacturarSiCorrespondeAsync termina invocando — se revalidan igual ahí,
        // esto sólo evita crear una Venta que después ese mismo método va a dejar sin confirmar.
        const string modulo = "ventas";
        // Ronda de seguridad 4.9: confirmar exige ventas.confirm (ya no basta ventas.update).
        if (!_currentUserService.HasPermission(modulo, "confirm"))
            bloqueos.Add(new CotizacionMiVentaBloqueo { Codigo = "sin_permiso_confirmar", Mensaje = "No tenés permiso para confirmar ventas." });

        if (request.Facturar && !TipoFacturaEmision.EsPermitido(request.TipoFactura))
            bloqueos.Add(new CotizacionMiVentaBloqueo { Codigo = "tipo_factura_invalido", Mensaje = TipoFacturaEmision.MensajeInvalido });

        if (request.Facturar && !_currentUserService.HasPermission(modulo, "invoice"))
            bloqueos.Add(new CotizacionMiVentaBloqueo { Codigo = "sin_permiso_facturar", Mensaje = "No tenés permiso para facturar." });

        return new CotizacionMiVentaPreflightResultado
        {
            Listo = bloqueos.Count == 0,
            EsCreditoPersonal = esCreditoPersonal,
            Bloqueos = bloqueos
        };
    }

    // COTIZACION-MIVENTA-02: preview de Subtotal/IVA/alícuotas ANTES de crear la Venta, con el
    // mismo cálculo que ConvertirAVentaAsync usa para los VentaDetalle reales (ConstruirDetalles)
    // envuelto en el mismo builder que ya usa VentaController.Facturar GET
    // (FacturaAlicuotaResumenBuilder.Build) — no es una segunda implementación de IVA.
    public async Task<CotizacionFacturaPreviewResultado> PreviewFacturaAsync(
        int cotizacionId,
        CancellationToken cancellationToken = default)
    {
        var cotizacion = await _context.Cotizaciones
            .Include(c => c.Detalles)
            .FirstOrDefaultAsync(c => c.Id == cotizacionId, cancellationToken);

        if (cotizacion is null)
            return new CotizacionFacturaPreviewResultado { Exitoso = false, Errores = { $"La cotización {cotizacionId} no existe." } };

        var productoIds = cotizacion.Detalles.Select(d => d.ProductoId).Distinct().ToList();
        var productos = new Dictionary<int, Producto>();
        if (productoIds.Count > 0)
        {
            productos = await _context.Productos
                .Include(p => p.AlicuotaIVA)
                .Include(p => p.Categoria)
                    .ThenInclude(c => c.AlicuotaIVA)
                .Where(p => productoIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, cancellationToken);
        }

        var detalles = ConstruirDetalles(
            cotizacion,
            new CotizacionConversionRequest { UsarPrecioCotizado = true },
            new Dictionary<int, PrecioVigenteResultado>(),
            productos);

        var detalleViewModels = detalles.Select(d => new VentaDetalleViewModel
        {
            PorcentajeIVA = d.PorcentajeIVA,
            AlicuotaIVANombre = d.AlicuotaIVANombre,
            Subtotal = d.Subtotal,
            SubtotalNeto = d.SubtotalNeto,
            SubtotalIVA = d.SubtotalIVA,
            SubtotalFinalNeto = d.SubtotalFinalNeto,
            SubtotalFinalIVA = d.SubtotalFinalIVA,
            SubtotalFinal = d.SubtotalFinal,
            DescuentoGeneralProrrateado = d.DescuentoGeneralProrrateado,
            ArmadoSubtotal = d.ArmadoSubtotal
        }).ToList();

        // Mismo criterio que ConvertirAVentaAsync (sin el ajuste del medio de pago, que depende del plan): Subtotal es el
        // neto, IVA su desglose y Total el importe con IVA, de modo que Subtotal + IVA == Total.
        var serviciosEnTotal = detalles.Sum(d => d.ArmadoSubtotal)
            + (cotizacion.EnvioIncluidoEnTotal ? cotizacion.ImporteEnvio : 0m);
        var (serviciosNeto, serviciosIva) = serviciosEnTotal > 0m ? CriterioFiscalRegistry.Vigente.SepararServicios(serviciosEnTotal) : (0m, 0m);
        var subtotal = detalles.Sum(d => d.SubtotalFinalNeto) + serviciosNeto;
        var iva = detalles.Sum(d => d.SubtotalFinalIVA) + serviciosIva;
        var totalConCentavos = detalles.Sum(d => d.SubtotalFinal) + serviciosEnTotal;
        // P-02: misma base redondeada que la conversión real; el residuo se absorbe en el IVA (Neto + IVA == Total). En V1 es 0.
        var total = CriterioFiscalRegistry.Vigente.RedondearBaseAntesDeAjuste(totalConCentavos);
        (subtotal, iva) = CriterioFiscalRegistry.Vigente.AbsorberTruncado(subtotal, iva, totalConCentavos - total);

        return new CotizacionFacturaPreviewResultado
        {
            Exitoso = true,
            Subtotal = subtotal,
            IVA = iva,
            Total = total,
            ResumenAlicuotas = FacturaAlicuotaResumenBuilder.Build(
                detalleViewModels, cotizacion.EnvioIncluidoEnTotal ? cotizacion.ImporteEnvio : 0m)
        };
    }

    public async Task<CotizacionConversionResultado> ConvertirAVentaAsync(
        int cotizacionId,
        CotizacionConversionRequest request,
        string usuario,
        CancellationToken cancellationToken = default)
    {
        await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_context);

        // Validación previa fuera de la transacción
        var cotizacion = await _context.Cotizaciones
            .Include(c => c.Detalles)
            .FirstOrDefaultAsync(c => c.Id == cotizacionId, cancellationToken);

        if (cotizacion is null)
            return CotizacionConversionResultado.Fallido(cotizacionId, [$"La cotización {cotizacionId} no existe."]);

        var erroresEstado = new List<string>();
        ValidarEstadoConvertible(cotizacion, erroresEstado);
        if (erroresEstado.Count > 0)
            return CotizacionConversionResultado.Fallido(cotizacionId, erroresEstado);

        // DESCUENTO-PERMISO-01: la conversión traslada el descuento manual de la cotización a las
        // líneas de la venta; sin ventas.discount no se puede usar este camino para aplicarlo.
        if (TieneDescuentosManuales(cotizacion) && !PuedeAplicarDescuentos())
        {
            _logger.LogWarning(
                "Conversión de cotización {CotizacionId} rechazada: tiene descuentos y falta el permiso {Permiso}. Usuario:{Usuario}",
                cotizacionId,
                VentaConstants.PermisoDescuento.Claim,
                _currentUserService.GetUsername());
            return CotizacionConversionResultado.Fallido(cotizacionId, [MensajeConversionSinPermisoDescuento]);
        }

        CotizacionPacto? pactoUsd = null;
        if (cotizacion.MonedaComercial == CodigoMoneda.USD)
        {
            var (pacto, rechazo) = await ResolverPactoConversionAsync(cotizacion, request, cancellationToken);
            if (rechazo is not null)
                return rechazo;
            pactoUsd = pacto;
        }

        // Antes de crear la venta (y mucho antes de confirmarla): si se pidió facturar con un tipo
        // que no emite una factura nueva, no se persiste nada.
        if (request.ConfirmarVenta && request.Facturar && !TipoFacturaEmision.EsPermitido(request.TipoFactura))
            return CotizacionConversionResultado.Fallido(cotizacionId, [TipoFacturaEmision.MensajeInvalido]);

        // Resolver cliente: override tiene prioridad sobre cotización
        var clienteId = request.ClienteIdOverride ?? cotizacion.ClienteId;
        if (clienteId is null && ErrorContactoLibre(cotizacion) is { } errorContacto)
            return CotizacionConversionResultado.Fallido(cotizacionId, [errorContacto]);
        if (clienteId.HasValue && !await _context.Clientes.AnyAsync(c => c.Id == clienteId && !c.IsDeleted, cancellationToken))
            return CotizacionConversionResultado.Fallido(cotizacionId, ["El cliente seleccionado no existe o está eliminado."]);
        // DEC-13: convertir crea una venta (y quizá un crédito) nuevos; un cliente inactivo no los inicia.
        try
        {
            await CalidadDatos.RestriccionesOperativas.ExigirClienteActivoAsync(_context, clienteId, "convertir la cotización en una venta", cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return CotizacionConversionResultado.Fallido(cotizacionId, [ex.Message]);
        }

        // Obtener precios actuales
        var productoIds = cotizacion.Detalles.Select(d => d.ProductoId).Distinct().ToList();
        IReadOnlyDictionary<int, PrecioVigenteResultado> preciosActuales = new Dictionary<int, PrecioVigenteResultado>();
        if (productoIds.Count > 0)
            preciosActuales = await _precioResolver.ResolverBatchAsync(productoIds, null, null, cancellationToken);

        // Cargar productos con IVA (necesario para verificación de activos y cálculo de IVA en detalles)
        Dictionary<int, Producto> productos = new();
        var productosInactivos = new List<string>();
        if (productoIds.Count > 0)
        {
            productos = await _context.Productos
                .Include(p => p.AlicuotaIVA)
                .Include(p => p.Categoria)
                    .ThenInclude(c => c.AlicuotaIVA)
                .Where(p => productoIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, cancellationToken);

            foreach (var detalle in cotizacion.Detalles)
            {
                if (productos.TryGetValue(detalle.ProductoId, out var prod) && !prod.Activo)
                    productosInactivos.Add($"El producto '{detalle.NombreProductoSnapshot}' ya no está activo.");
            }
        }

        if (productosInactivos.Count > 0)
            return CotizacionConversionResultado.Fallido(cotizacionId, productosInactivos);

        // Evaluar advertencias según política de precios y opciones del request
        // Con precio ACTUAL en modo dolarizado, aceptar las advertencias vale para la cotización del dólar que se vio.
        // Con el precio cotizado el importe sale de la cotización guardada y el dólar no lo cambia.
        if (!request.UsarPrecioCotizado)
        {
            var vigente = await ReferenciaMonetaria.LeerAsync(_context, cancellationToken);
            if (vigente.Dolarizado && request.ReferenciaVista != vigente.Token)
                return CotizacionConversionResultado.Fallido(cotizacionId,
                    ["La cotización del dólar cambió desde la vista previa: los precios actuales son otros. No se convirtió nada: volvé a abrir la vista previa y revisalos."]);
        }

        var advertencias = EvaluarAdvertencias(cotizacion, preciosActuales, request);
        if (advertencias.Count > 0 && !request.ConfirmarAdvertencias)
            return CotizacionConversionResultado.Fallido(cotizacionId,
                ["Hay advertencias que deben confirmarse antes de continuar. Revisar el preview y enviar ConfirmarAdvertencias = true."]);

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Recargar dentro de transacción para evitar doble conversión concurrente
            var cotizacionEnTx = await _context.Cotizaciones
                .Include(c => c.Detalles)
                .Include(c => c.Cliente)
                .FirstOrDefaultAsync(c => c.Id == cotizacionId, cancellationToken);

            if (cotizacionEnTx is null || cotizacionEnTx.Estado != EstadoCotizacion.Emitida)
                return CotizacionConversionResultado.Fallido(cotizacionId,
                    [$"La cotización ya no está en estado Emitida (estado actual: {cotizacionEnTx?.Estado}). Puede haber sido convertida concurrentemente."]);

            // Fase 4.9: ninguna carga manual de cotización se intercala; la vigente tiene que seguir siendo la que se resolvió arriba.
            if (pactoUsd is not null)
            {
                await MonedaBloqueo.TomarAsync(_context, MonedaBloqueo.CargaManual);
                if ((await _cotizacionPacto!.ObtenerVigenteAsync(cancellationToken))?.Id != pactoUsd.Id)
                    return CotizacionConversionResultado.Fallido(cotizacionId,
                        ["La cotización del dólar cambió mientras se convertía el presupuesto. No se convirtió nada: volvé a intentarlo."]);
            }

            if (clienteId is null && ErrorContactoLibre(cotizacionEnTx) is { } errorContactoEnTx)
                return CotizacionConversionResultado.Fallido(cotizacionId, [errorContactoEnTx]);

            var numero = await _numberGenerator.GenerarNumeroAsync(EstadoVenta.Confirmada);

            var tipoPago = MapearTipoPago(cotizacionEnTx.MedioPagoSeleccionado);
            var vendedorUserId = await UsuarioIdAutenticadoAsync(cancellationToken);

            var venta = new Venta
            {
                Numero = numero,
                // P-02 / P5: la venta nace con el criterio fiscal vigente y lo conserva.
                CriterioFiscalVersion = CriterioFiscalRegistry.VersionVigente,
                AlicuotaServiciosSnapshot = CriterioFiscalRegistry.Vigente.AlicuotaServicios,
                ClienteId = clienteId,
                NombreClienteLibre = clienteId is null ? cotizacionEnTx.NombreClienteLibre?.Trim() : null,
                DniClienteLibre = clienteId is null ? cotizacionEnTx.DniClienteLibre : null,
                TipoDocumentoClienteLibre = clienteId is null ? cotizacionEnTx.TipoDocumentoClienteLibre : null,
                TelefonoClienteLibre = clienteId is null ? cotizacionEnTx.TelefonoClienteLibre?.Trim() : null,
                FechaVenta = DateTime.UtcNow,
                Estado = EstadoVenta.Cotizacion,
                TipoPago = tipoPago,
                AperturaCajaId = null,
                // Fase 4.9 (circuito de permisos): la venta convertida es del usuario autenticado que la prepara (mismo criterio que
                // VentaService.CreateAsync); con ventas.editdraft solo él la puede modificar después.
                VendedorUserId = vendedorUserId,
                VendedorNombre = usuario,
                Observaciones = ConstruirObservaciones(cotizacionEnTx, request),
                EstadoAutorizacion = EstadoAutorizacionVenta.NoRequiere,
                RequiereAutorizacion = false,
                CotizacionOrigenId = cotizacionId
            };

            if (pactoUsd is not null)
            {
                venta.MonedaComercial = CodigoMoneda.USD;
                PactoVentaUsd.FijarCotizacion(venta, pactoUsd);
            }
            var catalogoDolarizado = pactoUsd is not null && (await ReferenciaMonetaria.LeerAsync(_context, cancellationToken)).Dolarizado;
            var detalles = ConstruirDetalles(cotizacionEnTx, request, preciosActuales, productos, pactoUsd?.Valor, catalogoDolarizado);

            var erroresUnidades = await ValidarUnidadesFisicasAsync(detalles, productos, cancellationToken);
            if (erroresUnidades.Count > 0)
                return CotizacionConversionResultado.Fallido(cotizacionId, erroresUnidades);

            // Descuento general cotizado: se prorratea entre las líneas (igual que Venta/Create) y queda
            // en Venta.Descuento. Se limita al total de productos por si cambiaron los precios.
            var descuentoGeneral = Math.Min(
                ResolverDescuentoGeneralCotizado(cotizacionEnTx), detalles.Sum(d => d.Subtotal));
            AplicarDescuentoGeneral(detalles, descuentoGeneral);

            venta.Subtotal = detalles.Sum(d => d.Subtotal);
            venta.Descuento = descuentoGeneral;
            venta.IVA = detalles.Sum(d => d.SubtotalFinalIVA);

            // Armados y envío del modelo nuevo viajan dentro del total (con IVA incluido a la alícuota
            // general); una cotización anterior deja el envío aparte (VentaEnvio.IncluidoEnTotal = false).
            var serviciosEnTotal = detalles.Sum(d => d.ArmadoSubtotal)
                + (cotizacionEnTx.EnvioIncluidoEnTotal ? cotizacionEnTx.ImporteEnvio : 0m);
            if (serviciosEnTotal > 0m)
            {
                venta.Subtotal += serviciosEnTotal;
                venta.IVA += CriterioFiscalRegistry.Resolver(venta).SepararServicios(serviciosEnTotal).Iva;
            }
            // P-02: mismo orden que la venta directa (CalcularTotales): la base se redondea a pesos con el criterio fiscal de la
            // venta ANTES de aplicar el ajuste del medio de pago. En V1 no cambia nada (conserva el orden histórico).
            venta.Total = CriterioFiscalRegistry.Resolver(venta).RedondearBaseAntesDeAjuste(venta.Subtotal - venta.Descuento);

            // Efectivo / Transferencia: el cotizador muestra el descuento o recargo del plan general del medio
            // ("Total a cobrar"); la venta debe quedar por ese mismo importe. Tarjeta/débito/digital lo aplican
            // en GuardarDatosTarjetaAsync, y el crédito personal no lleva ajuste de medio.
            if (AjusteMedioUnPago.Aplica(tipoPago))
            {
                var ajuste = await AjusteMedioUnPago.ResolverAsync(
                    _context, tipoPago, venta.Total, CriterioFiscalRegistry.Resolver(venta), serviciosEnTotal, cancellationToken);
                if (ajuste != null)
                {
                    venta.AjusteMedioPagoPorcentaje = ajuste.PorcentajeAjuste;
                    venta.AjusteMedioPagoMonto = ajuste.MontoAjuste;
                    venta.Total = ajuste.TotalFinal;
                    advertencias.Add(ajuste.PorcentajeAjuste < 0m
                        ? $"Se aplicó el descuento de {Math.Abs(ajuste.PorcentajeAjuste):0.##}% por pago en {tipoPago}."
                        : $"Se aplicó el recargo de {ajuste.PorcentajeAjuste:0.##}% por pago en {tipoPago}.");
                }
            }

            foreach (var detalle in detalles)
                venta.Detalles.Add(detalle);

            // Subtotal (neto) + IVA == Total también con el descuento/recargo de Efectivo/Transferencia: antes la venta
            // guardaba Subtotal con IVA incluido y el IVA sin ajustar, y la factura no cerraba (QA H9-M4).
            VentaService.NormalizarNetoEIvaDesdeTotal(venta, detalles, serviciosEnTotal);

            // Crédito personal: evaluar con la MISMA fuente de verdad que Venta/Create
            // (IValidacionVentaService) y aplicar el resultado con la misma lógica
            // (IVentaService.AplicarResultadoValidacionAsync) — nunca hardcodear NoRequiere acá.
            // NoViable (ni siquiera autorizable) rechaza la conversión con ESA alternativa, SALVO
            // que el operador haya solicitado la misma excepción documental que ya existe en
            // Venta/Create (request.AplicarExcepcionDocumental) y corresponda según la MISMA regla
            // (permiso ventas.authorize + alcance excepcionable: documentación/cupo, nunca mora —
            // ver IVentaService.AplicarExcepcionDocumentalSiCorresponde, que decide esto en un solo
            // lugar para CreateAsync y para esta conversión, sin duplicar el criterio).
            var excepcionDocumentalAplicada = false;
            if (tipoPago == TipoPago.CreditoPersonal)
            {
                var validacionCredito = await _validacionVentaService.ValidarVentaCreditoPersonalAsync(
                    clienteId ?? throw new InvalidOperationException("El crédito requiere un cliente registrado."), venta.Total, creditoId: null);

                if (validacionCredito.NoViable)
                {
                    try
                    {
                        _ventaService.AplicarExcepcionDocumentalSiCorresponde(
                            validacionCredito,
                            request.AplicarExcepcionDocumental,
                            request.MotivoExcepcionDocumental,
                            usuario);
                    }
                    catch (InvalidOperationException)
                    {
                        return CotizacionConversionResultado.Fallido(cotizacionId,
                            [$"Crédito personal no está disponible para este cliente en este momento: {validacionCredito.MensajeResumen}. Elegí otro medio de pago o resolvé la situación crediticia del cliente antes de continuar."]);
                    }

                    excepcionDocumentalAplicada = validacionCredito.ExcepcionDocumentalAutorizada;
                }

                await _ventaService.AplicarResultadoValidacionAsync(venta, validacionCredito, usuario);
            }

            // La intención de envío declarada en el simulador ("TieneEnvio") produce un
            // VentaEnvio Pendiente precargado con el domicilio del cliente, editable
            // después desde el paso Envío del wizard. El importe (VentaEnvio.CostoEnvio) NO se
            // suma a venta.Total: es un concepto separado que se suma en Venta.TotalACobrar.
            if (cotizacionEnTx.TieneEnvio)
            {
                var cliente = cotizacionEnTx.Cliente;
                // COTIZACION-MIVENTA-01: el modal de envío del Cotizador puede mandar overrides
                // reales (mismos campos de VentaEnvio/VentaEnvioViewModel que ya usa el paso
                // Envío de Venta/Create); si no llegan (o llegan vacíos) se completa con el
                // domicilio del Cliente, igual que antes.
                venta.Envio = new VentaEnvio
                {
                    Estado = EstadoEnvio.Pendiente,
                    Destinatario = !string.IsNullOrWhiteSpace(request.EnvioDestinatario)
                        ? request.EnvioDestinatario!.Trim()
                        : (cliente != null ? $"{cliente.Apellido}, {cliente.Nombre}" : venta.NombreClienteLibre ?? string.Empty),
                    Telefono = !string.IsNullOrWhiteSpace(request.EnvioTelefono)
                        ? request.EnvioTelefono!.Trim()
                        : cliente != null ? TelefonoCliente.Completo(cliente.CodigoArea, cliente.Telefono) : venta.TelefonoClienteLibre,
                    Domicilio = !string.IsNullOrWhiteSpace(request.EnvioDomicilio)
                        ? request.EnvioDomicilio!.Trim()
                        : (cliente?.Domicilio ?? string.Empty),
                    Localidad = !string.IsNullOrWhiteSpace(request.EnvioLocalidad)
                        ? request.EnvioLocalidad!.Trim()
                        : cliente?.Localidad,
                    Provincia = !string.IsNullOrWhiteSpace(request.EnvioProvincia)
                        ? request.EnvioProvincia!.Trim()
                        : cliente?.Provincia,
                    CodigoPostal = !string.IsNullOrWhiteSpace(request.EnvioCodigoPostal)
                        ? request.EnvioCodigoPostal!.Trim()
                        : cliente?.CodigoPostal,
                    Transportista = string.IsNullOrWhiteSpace(request.EnvioTransportista)
                        ? null
                        : request.EnvioTransportista!.Trim(),
                    // El importe viaja desde la Cotización persistida (fuente de verdad); el request
                    // (modal del Cotizador, misma sesión) sólo lo sobreescribe si llega explícito.
                    // Nunca negativo: un envío no puede restar del total a cobrar.
                    // Modelo nuevo: el tipo y el precio global quedaron congelados en la cotización y
                    // el importe ya está dentro del total. Cotización anterior: importe aparte.
                    TipoEnvio = cotizacionEnTx.TipoEnvio,
                    IncluidoEnTotal = cotizacionEnTx.EnvioIncluidoEnTotal,
                    CostoEnvio = cotizacionEnTx.EnvioIncluidoEnTotal
                        ? (cotizacionEnTx.ImporteEnvio > 0m ? cotizacionEnTx.ImporteEnvio : null)
                        : ResolverCostoEnvioConversion(request.EnvioCostoEnvio, cotizacionEnTx.CostoEnvio),
                    FechaProgramada = request.EnvioFechaProgramada,
                    Observaciones = string.IsNullOrWhiteSpace(request.EnvioObservaciones)
                        ? null
                        : request.EnvioObservaciones!.Trim()
                };
            }

            // Costo estandar de entrega/armado vigente al convertir (snapshot; no viaja en la cotizacion).
            foreach (var linea in venta.Detalles.Where(d => d.TipoArmado.HasValue && !d.EntregaCajaCerrada))
                linea.ArmadoCostoUnitarioEstandar = await ServiciosVentaPrecios.ObtenerCostoAsync(_context, linea.TipoArmado!.Value);
            if (venta.Envio is { IncluidoEnTotal: true, TipoEnvio: not null } envioConvertido)
                envioConvertido.CostoEstandarServicio = await ServiciosVentaPrecios.ObtenerCostoAsync(_context, envioConvertido.TipoEnvio!.Value);

            // Con el precio que quedó en la venta (el cotizado o el vigente) y la cotización del dólar de ahora.
            (await ReferenciaMonetaria.LeerAsync(_context, cancellationToken)).Sellar(venta, venta.Detalles);
            if (pactoUsd is not null)
            {
                // Igual que la venta en USD directa: se traza con su cotización pactada y el total pactado sale del total a cobrar.
                venta.CotizacionAplicada = pactoUsd.Valor;
                foreach (var linea in venta.Detalles)
                    linea.PrecioUnitarioUsd = ConversionPrecios.AUsd(linea.PrecioUnitario, pactoUsd.Valor);
                PactoVentaUsd.CompletarTotal(venta);
            }

            _context.Ventas.Add(venta);
            cotizacionEnTx.Estado = EstadoCotizacion.ConvertidaAVenta;

            await _context.SaveChangesAsync(cancellationToken);

            // La unidad física elegida queda EnStock: la marca Vendida la confirmación (en un paso, abajo, o después), igual que en la
            // venta directa (decisión del propietario, cierre 2026-12-15). Mientras tanto, el índice único UX_VentaDetalles_ProductoUnidadId
            // impide que otra línea vigente la tome. Cancelar o eliminar esta venta solo desvincula la línea.

            // Tarjeta: la cotización sólo guarda el texto del plan elegido ("Visa · 3 cuotas"). Sin los
            // datos de tarjeta de la venta (tarjeta + plan global) ConfirmarVentaAsync la rechaza, así que
            // se resuelven acá contra la configuración vigente y se guardan con el mismo método que usa
            // el wizard (GuardarDatosTarjetaAsync). Si no se pueden resolver, la venta queda creada para
            // completarlos en el wizard y se avisa.
            if (tipoPago is TipoPago.TarjetaCredito or TipoPago.TarjetaDebito or TipoPago.MercadoPago)
            {
                var avisoTarjeta = await AplicarDatosTarjetaDesdeCotizacionAsync(venta, cotizacionEnTx, tipoPago, cancellationToken);
                if (avisoTarjeta != null)
                    advertencias.Add(avisoTarjeta);
                else
                {
                    // H5-I: el recargo/interés de la tarjeta (ya sumado a Total) lleva su IVA en Venta.IVA.
                    VentaService.NormalizarNetoEIvaDesdeTotal(venta, venta.Detalles, serviciosEnTotal);
                    await _context.SaveChangesAsync(cancellationToken);
                }
            }

            // Igual que CreateAsync: el Credito real recién puede crearse con venta.Id ya
            // asignado, y sólo si la venta quedó aprobable (no si quedó pendiente de
            // autorización) — misma condición, misma lógica, sin duplicarla. Precarga cuotas/
            // anticipo intencionados desde esta cotización (venta.CotizacionOrigenId, seteado
            // arriba) automáticamente, igual que cuando la venta se crea directo desde
            // Venta/Create con una cotización de origen.
            if (tipoPago == TipoPago.CreditoPersonal
                && venta.Estado == EstadoVenta.PendienteFinanciacion
                && (!venta.RequiereAutorizacion || venta.EstadoAutorizacion == EstadoAutorizacionVenta.Autorizada)
                && !venta.CreditoId.HasValue)
            {
                await _ventaService.CrearCreditoPendienteParaVentaAsync(venta);
            }

            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Cotización {CotizacionId} convertida a Venta {VentaId} ({Numero}) por {Usuario}",
                cotizacionId, venta.Id, venta.Numero, usuario);

            // COTIZACION-MIVENTA-01: Confirmar/Facturar son pasos POSTERIORES a la creación
            // (misma secuencia y mismos métodos que VentaController.EjecutarConfirmarYFacturarAsync
            // usa hoy desde Venta/Edit), cada uno en su propia transacción — no se abre una nueva
            // transacción acá para no romper ese mismo patrón. Nunca se intenta si el estado de la
            // venta no lo permite (crédito personal siempre queda PendienteFinanciacion, igual que
            // Venta/Create) ni si el usuario no tiene el permiso real que ya exige VentaController.
            var (ventaConfirmada, facturada, mensajeConfirmacion) = await ConfirmarYFacturarSiCorrespondeAsync(
                venta, request);

            return new CotizacionConversionResultado
            {
                Exitoso = true,
                CotizacionId = cotizacionId,
                VentaId = venta.Id,
                NumeroVenta = venta.Numero,
                EstadoVenta = venta.Estado,
                CreditoId = venta.CreditoId,
                Advertencias = advertencias,
                ExcepcionDocumentalAplicada = excepcionDocumentalAplicada,
                VentaConfirmada = ventaConfirmada,
                Facturada = facturada,
                MensajeConfirmacion = mensajeConfirmacion
            };
        }
        catch (DbUpdateException ex) when (VentaService.EsUnidadEnOtraVenta(ex))
        {
            // Otra venta guardó la misma unidad entre la revalidación y este guardado: es un rechazo de negocio, no un error técnico.
            await transaction.RollbackAsync(cancellationToken);
            _context.ChangeTracker.Clear();
            _logger.LogWarning(ex, "Cotización {CotizacionId}: una unidad física elegida ya está en otra venta", cotizacionId);
            var unidadIds = cotizacion.Detalles
                .Where(d => d.ProductoUnidadId.HasValue)
                .Select(d => d.ProductoUnidadId!.Value)
                .ToList();
            var codigos = await _context.VentaDetalles
                .AsNoTracking()
                .Where(d => !d.IsDeleted && d.ProductoUnidadId.HasValue && unidadIds.Contains(d.ProductoUnidadId.Value))
                .Select(d => d.ProductoUnidad!.CodigoInternoUnidad)
                .ToListAsync(cancellationToken);
            return CotizacionConversionResultado.Fallido(cotizacionId, [codigos.Count == 1
                ? MensajeUnidadEnOtraVenta(codigos[0])
                : "Una unidad elegida ya está en otra venta: no se convirtió nada. Cotizá otra unidad o cancelá esa venta."]);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "Error al convertir cotización {CotizacionId} a venta", cotizacionId);
            return CotizacionConversionResultado.Fallido(cotizacionId,
                ["Ocurrió un error interno al crear la venta. Intente nuevamente."]);
        }
    }

    // COTIZACION-MIVENTA-01: mismo par de llamadas y mismo orden que
    // VentaController.EjecutarConfirmarYFacturarAsync (Confirmar → Facturar), reutilizando
    // los dos métodos ya existentes de IVentaService sin reimplementar ninguna regla de
    // negocio. Nunca lanza: cualquier motivo por el que no se pudo confirmar/facturar
    // (estado de la venta, falta de permiso) se devuelve como mensaje, para que la cotización
    // recién convertida nunca quede en un estado ambiguo para el frontend.
    private async Task<(bool VentaConfirmada, bool Facturada, string? Mensaje)> ConfirmarYFacturarSiCorrespondeAsync(
        Venta venta,
        CotizacionConversionRequest request)
    {
        if (!request.ConfirmarVenta)
            return (false, false, null);

        const string modulo = "ventas";
        const string accionActualizar = "confirm"; // ventas.confirm: única facultad que confirma
        const string accionFacturar = "invoice";

        if (!_currentUserService.HasPermission(modulo, accionActualizar))
            return (false, false, "No tenés permiso para confirmar la venta. Quedó creada; podés confirmarla desde Venta/Edit.");

        // Fase 4.9: con «Facturar» (y el permiso), confirmar, cobrar y facturar van en UNA transacción: si la factura falla, la venta
        // queda creada sin confirmar (nada de stock, caja ni cobro) y se puede reintentar desde Venta/Edit.
        if (request.Facturar && _currentUserService.HasPermission(modulo, accionFacturar))
        {
            try
            {
                var facturaViewModel = new FacturaViewModel
                {
                    VentaId = venta.Id,
                    FechaEmision = RelojComercial.Sistema.InicioDiaComercial,
                    Tipo = request.TipoFactura
                };
                var resultado = await _ventaService.ConfirmarYFacturarAsync(
                    venta.Id, request.CobroDolares?.ACobro(), facturaViewModel, claveOperacion: null);
                return resultado.Confirmada
                    ? (true, resultado.Facturada, null)
                    : (false, false, "No se pudo confirmar la venta.");
            }
            catch (InvalidOperationException ex)
            {
                return (false, false, ex.Message + " La venta quedó creada sin confirmar: podés completarla desde Venta/Edit.");
            }
        }

        bool ventaConfirmada;
        try
        {
            // Fase 4.8: con «Dólares billete» la recepción va en la misma transacción que la confirmación; si se rechaza, la venta queda sin confirmar.
            ventaConfirmada = await _ventaService.ConfirmarVentaAsync(venta.Id, request.CobroDolares?.ACobro());
        }
        catch (InvalidOperationException ex)
        {
            // Ej.: crédito personal pendiente de configurar el plan (mismo camino que
            // Venta/Create, que en ese caso redirige a Credito/ConfigurarVenta en vez de
            // confirmar) o autorización pendiente — no es un error, es el estado real.
            return (false, false, ex.Message);
        }

        if (!ventaConfirmada)
            return (false, false, "No se pudo confirmar la venta.");

        if (!request.Facturar)
            return (true, false, null);

        return (true, false, "La venta se confirmó pero no tenés permiso para facturar. Podés facturarla desde Venta/Details.");
    }

    private static decimal? ResolverCostoEnvioConversion(decimal? costoRequest, decimal? costoCotizacion)
    {
        var importe = VentaMontos.NormalizarImporteEnvio(costoRequest ?? costoCotizacion);
        return importe > 0m ? importe : null;
    }

    private static List<string> EvaluarAdvertencias(
        Cotizacion cotizacion,
        IReadOnlyDictionary<int, PrecioVigenteResultado> preciosActuales,
        CotizacionConversionRequest request)
    {
        var advertencias = new List<string>();

        // Cambio de precios solo es advertencia "fuerte" si vamos a usar el precio cotizado. Fase 4.9: no en un presupuesto en USD, que con el
        // precio cotizado conserva los US$ de cada línea (comparar pesos mezclaría el cambio de cotización; el preview lo informa en US$).
        if (request.UsarPrecioCotizado && cotizacion.MonedaComercial != CodigoMoneda.USD)
        {
            bool hayCambios = cotizacion.Detalles.Any(d =>
                preciosActuales.TryGetValue(d.ProductoId, out var p)
                && Math.Abs(p.PrecioFinalConIva - d.PrecioUnitarioSnapshot) > 0.01m);

            if (hayCambios)
                advertencias.Add("Uno o más precios cambiaron desde que se emitió la cotización. Revisar antes de confirmar la venta.");
        }

        return advertencias;
    }

    // Solo un usuario real queda como dueño: sin sesión ("system") o con un id que no es un usuario, la venta queda sin vendedor
    // (y entonces solo la edita quien tenga ventas.update), en lugar de romper la clave foránea.
    private async Task<string?> UsuarioIdAutenticadoAsync(CancellationToken cancellationToken)
    {
        // Sin servicio de usuario (dobles de prueba) no hay dueño, igual que sin sesión.
        var userId = _currentUserService?.GetUserId();
        if (string.IsNullOrWhiteSpace(userId) || userId == "system")
            return null;
        return await _context.Users.AsNoTracking().AnyAsync(u => u.Id == userId, cancellationToken) ? userId : null;
    }

    private void ValidarEstadoConvertible(Cotizacion cotizacion, List<string> errores)
    {
        switch (cotizacion.Estado)
        {
            case EstadoCotizacion.ConvertidaAVenta:
                errores.Add("La cotización ya fue convertida a venta.");
                return;
            case EstadoCotizacion.Cancelada:
                errores.Add("La cotización está cancelada y no puede convertirse.");
                return;
            case EstadoCotizacion.Vencida:
                errores.Add("La cotización está vencida y no puede convertirse.");
                return;
            case EstadoCotizacion.Borrador:
                errores.Add("La cotización es un borrador. Solo se pueden convertir cotizaciones en estado Emitida.");
                return;
        }

        if (EsVencida(cotizacion))
            errores.Add("La cotización ha vencido (fecha de vencimiento superada) y no puede convertirse.");
    }

    /// <summary>Vence al terminar su día en Argentina, como las cuotas: el día del vencimiento todavía se puede convertir.</summary>
    private bool EsVencida(Cotizacion cotizacion) => cotizacion.FechaVencimiento < _reloj.InicioDiaComercial;

    private async Task<string?> AplicarDatosTarjetaDesdeCotizacionAsync(
        Venta venta,
        Cotizacion cotizacion,
        TipoPago tipoPago,
        CancellationToken cancellationToken)
    {
        const string avisoWizard = "No se pudo completar automáticamente la tarjeta y el plan de pago de la cotización. Completá los datos de tarjeta en la venta antes de confirmar.";

        if (tipoPago == TipoPago.MercadoPago)
            return await AplicarDatosMercadoPagoDesdeCotizacionAsync(venta, cotizacion, avisoWizard, cancellationToken);

        var nombreTarjeta = cotizacion.PlanSeleccionado?.Split('·')[0].Trim();
        if (string.IsNullOrWhiteSpace(nombreTarjeta) || !cotizacion.CantidadCuotasSeleccionada.HasValue)
            return avisoWizard;

        var tipoTarjeta = tipoPago == TipoPago.TarjetaCredito ? TipoTarjeta.Credito : TipoTarjeta.Debito;
        var cuotas = cotizacion.CantidadCuotasSeleccionada.Value;

        var tarjeta = await _context.ConfiguracionesTarjeta
            .AsNoTracking()
            .Where(t => !t.IsDeleted && t.Activa && t.TipoTarjeta == tipoTarjeta
                && t.ConfiguracionPago.TipoPago == tipoPago
                && t.NombreTarjeta == nombreTarjeta)
            .FirstOrDefaultAsync(cancellationToken);
        if (tarjeta == null)
            return avisoWizard;

        // Plan propio de la tarjeta con esas cuotas; si no hay, el plan general del medio.
        var plan = await _context.ConfiguracionPagoPlanes
            .AsNoTracking()
            .Where(p => !p.IsDeleted && p.Activo && p.TipoPago == tipoPago && p.CantidadCuotas == cuotas
                && (p.ConfiguracionTarjetaId == tarjeta.Id || p.ConfiguracionTarjetaId == null))
            .OrderByDescending(p => p.ConfiguracionTarjetaId == tarjeta.Id)
            .ThenBy(p => p.Orden)
            .FirstOrDefaultAsync(cancellationToken);
        if (plan == null)
            return avisoWizard;

        try
        {
            var guardado = await _ventaService.GuardarDatosTarjetaAsync(venta.Id, new DatosTarjetaViewModel
            {
                VentaId = venta.Id,
                ConfiguracionTarjetaId = tarjeta.Id,
                NombreTarjeta = tarjeta.NombreTarjeta,
                TipoTarjeta = tarjeta.TipoTarjeta,
                ConfiguracionPagoPlanId = plan.Id,
                CantidadCuotas = plan.CantidadCuotas
            });
            return guardado ? null : avisoWizard;
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "No se pudieron guardar los datos de tarjeta de la cotización {Numero}", cotizacion.Numero);
            return avisoWizard;
        }
    }

    // MercadoPago no tiene tarjeta configurada: el wizard guarda "Mercado Pago" / Débito y, sólo si el
    // medio tiene planes globales activos, el plan de un pago (o de las cuotas cotizadas). Si hay planes
    // activos y ninguno coincide, GuardarDatosTarjetaAsync lo rechaza y la venta queda para el wizard.
    private async Task<string?> AplicarDatosMercadoPagoDesdeCotizacionAsync(
        Venta venta,
        Cotizacion cotizacion,
        string avisoWizard,
        CancellationToken cancellationToken)
    {
        var cuotas = cotizacion.CantidadCuotasSeleccionada ?? 1;

        var plan = await _context.ConfiguracionPagoPlanes
            .AsNoTracking()
            .Where(p => !p.IsDeleted && p.Activo && p.TipoPago == TipoPago.MercadoPago
                && p.ConfiguracionTarjetaId == null && p.CantidadCuotas == cuotas
                && p.ConfiguracionPago.Activo && !p.ConfiguracionPago.IsDeleted)
            .OrderBy(p => p.Orden)
            .FirstOrDefaultAsync(cancellationToken);

        try
        {
            var guardado = await _ventaService.GuardarDatosTarjetaAsync(venta.Id, new DatosTarjetaViewModel
            {
                VentaId = venta.Id,
                NombreTarjeta = "Mercado Pago",
                TipoTarjeta = TipoTarjeta.Debito,
                ConfiguracionPagoPlanId = plan?.Id,
                CantidadCuotas = plan?.CantidadCuotas
            });
            return guardado ? null : avisoWizard;
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "No se pudieron guardar los datos de MercadoPago de la cotización {Numero}", cotizacion.Numero);
            return avisoWizard;
        }
    }

    private static TipoPago MapearTipoPago(CotizacionMedioPagoTipo? medioPago) =>
        medioPago switch
        {
            CotizacionMedioPagoTipo.Efectivo => TipoPago.Efectivo,
            CotizacionMedioPagoTipo.Transferencia => TipoPago.Transferencia,
            CotizacionMedioPagoTipo.TarjetaCredito => TipoPago.TarjetaCredito,
            CotizacionMedioPagoTipo.TarjetaDebito => TipoPago.TarjetaDebito,
            CotizacionMedioPagoTipo.MercadoPago => TipoPago.MercadoPago,
            CotizacionMedioPagoTipo.CreditoPersonal => TipoPago.CreditoPersonal,
            _ => TipoPago.Efectivo
        };

    private static string? ConstruirObservaciones(Cotizacion cotizacion, CotizacionConversionRequest request)
    {
        var partes = new List<string>();
        partes.Add($"Viene de la cotización {cotizacion.Numero}.");

        // Fase 4.9: en un presupuesto en USD el plan referencial se anota en US$ a la cotización del presupuesto (texto histórico).
        var qUsd = cotizacion.MonedaComercial == CodigoMoneda.USD && cotizacion.CotizacionPactada is > 0m ? cotizacion.CotizacionPactada : null;
        // La observación se imprime en el comprobante. Un solo pago en pesos no agrega nada: el importe ya está en la venta. En dólares sí,
        // porque la venta toma la cotización de su día y no la del presupuesto.
        if (cotizacion.CantidadCuotasSeleccionada is > 1 || cotizacion.Anticipo > 0m || (qUsd != null && cotizacion.CantidadCuotasSeleccionada != null))
        {
            var cuotas = cotizacion.CantidadCuotasSeleccionada ?? 1;
            // «De referencia»: el plan definitivo es el de la venta, que se puede cambiar antes de confirmar.
            var cuotaInfo = $"Plan cotizado, de referencia: {(cuotas == 1 ? "un pago" : $"{cuotas} cuotas")}";
            string Importe(decimal pesos) => qUsd is { } q ? $"US$ {PactoVentaUsd.TotalUsd(pesos, q):N2}" : pesos.ToString("C");
            if (cotizacion.ValorCuotaSeleccionada.HasValue)
                cuotaInfo += $" de {Importe(cotizacion.ValorCuotaSeleccionada.Value)}";
            if (cotizacion.Anticipo > 0m)
                cuotaInfo += $", anticipo {Importe(cotizacion.Anticipo)}";
            if (qUsd is { } cotizacionPresupuesto)
                cuotaInfo += $" (dólar a $ {cotizacionPresupuesto:N2})";
            partes.Add(cuotaInfo + ".");
        }

        if (!string.IsNullOrWhiteSpace(cotizacion.Observaciones))
            partes.Add(cotizacion.Observaciones);

        if (!string.IsNullOrWhiteSpace(request.ObservacionesAdicionales))
            partes.Add(request.ObservacionesAdicionales);

        var resultado = string.Join(" ", partes);
        return resultado.Length > 500 ? resultado[..500] : resultado;
    }

    private static void AplicarDescuentoGeneral(List<VentaDetalle> detalles, decimal descuentoGeneral)
    {
        var totalBruto = detalles.Sum(d => d.Subtotal);
        if (descuentoGeneral <= 0m || totalBruto <= 0m)
            return;

        foreach (var d in detalles)
            d.DescuentoGeneralProrrateado = Redondear(descuentoGeneral * d.Subtotal / totalBruto);

        var diferencia = Redondear(descuentoGeneral - detalles.Sum(d => d.DescuentoGeneralProrrateado));
        if (diferencia != 0m)
            detalles.OrderByDescending(d => d.Subtotal).First().DescuentoGeneralProrrateado += diferencia;

        foreach (var d in detalles)
        {
            d.SubtotalFinal = Redondear(Math.Max(0m, d.Subtotal - d.DescuentoGeneralProrrateado));
            d.SubtotalFinalNeto = d.PorcentajeIVA > 0m
                ? Redondear(d.SubtotalFinal / (1m + d.PorcentajeIVA / 100m))
                : d.SubtotalFinal;
            d.SubtotalFinalIVA = Redondear(d.SubtotalFinal - d.SubtotalFinalNeto);
            d.ComisionMonto = VentaComisionCalculator.Calcular(d.SubtotalFinal, d.ComisionPorcentajeAplicada);
        }
    }

    private static List<VentaDetalle> ConstruirDetalles(
        Cotizacion cotizacion,
        CotizacionConversionRequest request,
        IReadOnlyDictionary<int, PrecioVigenteResultado> preciosActuales,
        IReadOnlyDictionary<int, Producto> productos,
        decimal? cotizacionPactoUsd = null,
        bool catalogoDolarizado = false)
    {
        var detalles = new List<VentaDetalle>();

        foreach (var detalle in cotizacion.Detalles)
        {
            decimal precioUnitario = detalle.PrecioUnitarioSnapshot;

            if (!request.UsarPrecioCotizado
                && preciosActuales.TryGetValue(detalle.ProductoId, out var actual)
                && actual.PrecioFinalConIva > 0)
            {
                precioUnitario = actual.PrecioFinalConIva;
            }

            // Fase 4.9: presupuesto en USD. Con el precio cotizado se conserva el precio CONTRACTUAL en US$ de la línea y sus pesos salen de la
            // cotización de la conversión; con el precio actual manda el publicado en US$ hoy (mismo criterio que la venta en USD).
            if (cotizacionPactoUsd is { } q)
            {
                preciosActuales.TryGetValue(detalle.ProductoId, out var vigenteUsd);
                productos.TryGetValue(detalle.ProductoId, out var productoUsd);
                var usd = request.UsarPrecioCotizado
                    ? detalle.PrecioUnitarioPactadoUsd
                    : catalogoDolarizado ? PactoVentaUsd.UsdPublicado(vigenteUsd, productoUsd?.PrecioVentaUsd) : null;
                if (usd is { } precioUsd)
                    precioUnitario = PactoVentaUsd.PesosDesdeUsdPublicado(precioUsd, q);
            }

            int cantidad = (int)detalle.Cantidad;
            decimal bruto = precioUnitario * cantidad;
            // El cotizador suma el descuento por porcentaje (sobre el bruto de la línea) y el de importe
            // (CotizacionPagoCalculator.CalcularDescuentoProducto); acá se reproduce exactamente para que
            // la venta quede por el mismo importe cotizado. Antes sólo se leía el importe y un descuento
            // por % se perdía en silencio (la venta salía más cara que la cotización).
            decimal descuentoImporte = Math.Min(
                bruto,
                Redondear((detalle.DescuentoImporteSnapshot ?? 0m)
                    + Redondear(bruto * (detalle.DescuentoPorcentajeSnapshot ?? 0m) / 100m)));
            decimal subtotal = Redondear(bruto - descuentoImporte);

            // VENTA-CREDITO-ELEGIBILIDAD-DESCUENTO-FIX: VentaDetalle.Descuento es porcentaje
            // (0-100) en toda la autoridad de VentaService (CalcularSubtotalLineaConDescuento).
            // DescuentoImporteSnapshot es un contrato propio de Cotización (pesos ya resueltos por
            // CotizacionPagoCalculator) que no se toca acá; se normaliza a su porcentaje equivalente
            // sólo al escribirlo en VentaDetalle.Descuento, para que una edición posterior de la
            // venta (VentaService.CalcularTotales) no reinterprete el mismo número como otra unidad.
            decimal descuento = bruto > 0m
                ? Math.Min(100m, Redondear(descuentoImporte / bruto * 100m))
                : 0m;

            // Resolver IVA desde la fuente canónica del producto
            productos.TryGetValue(detalle.ProductoId, out var producto);
            decimal porcentajeIva = producto is not null
                ? ProductoIvaResolver.ResolverPorcentajeIVAProducto(producto)
                : ProductoIvaResolver.PorcentajeDefault;

            int? alicuotaId = null;
            string? alicuotaNombre = null;
            if (producto?.AlicuotaIVA is { Activa: true, IsDeleted: false })
            {
                alicuotaId = producto.AlicuotaIVAId;
                alicuotaNombre = producto.AlicuotaIVA.Nombre;
            }
            else if (producto?.Categoria?.AlicuotaIVA is { Activa: true, IsDeleted: false })
            {
                alicuotaId = producto.Categoria.AlicuotaIVAId;
                alicuotaNombre = producto.Categoria.AlicuotaIVA.Nombre;
            }

            // Descomponer precio (ya incluye IVA) en neto + IVA
            decimal precioNeto, ivaUnitario, subtotalNeto, subtotalIva;
            if (porcentajeIva > 0m)
            {
                var divisor = 1m + porcentajeIva / 100m;
                precioNeto = Redondear(precioUnitario / divisor);
                ivaUnitario = Redondear(precioUnitario - precioNeto);
                subtotalNeto = Redondear(subtotal / divisor);
                subtotalIva = Redondear(subtotal - subtotalNeto);
            }
            else
            {
                precioNeto = precioUnitario;
                ivaUnitario = 0m;
                subtotalNeto = subtotal;
                subtotalIva = 0m;
            }

            var nuevoDetalle = new VentaDetalle
            {
                ProductoId = detalle.ProductoId,
                Cantidad = cantidad,
                PrecioUnitario = precioUnitario,
                Descuento = descuento,
                Subtotal = subtotal,
                PorcentajeIVA = porcentajeIva,
                AlicuotaIVAId = alicuotaId,
                AlicuotaIVANombre = alicuotaNombre,
                PrecioUnitarioNeto = precioNeto,
                IVAUnitario = ivaUnitario,
                SubtotalNeto = subtotalNeto,
                SubtotalIVA = subtotalIva,
                DescuentoGeneralProrrateado = 0m,
                SubtotalFinalNeto = subtotalNeto,
                SubtotalFinalIVA = subtotalIva,
                SubtotalFinal = subtotal,
                // Misma fórmula y fuente (Producto.ComisionPorcentaje) que Venta/Create, para que el
                // reporte de comisiones vea esta venta (ticket 9).
                ComisionPorcentajeAplicada = producto?.ComisionPorcentaje ?? 0m,
                ComisionMonto = VentaComisionCalculator.Calcular(subtotal, producto?.ComisionPorcentaje ?? 0m),
                // Auditoría funcional (H-14): el costo se congela al convertir (mismo criterio que Venta/Create);
                // con 0 el reporte caía al PrecioCompra VIGENTE y la ganancia de ventas viejas cambiaba al
                // modificar el costo del producto.
                CostoUnitarioAlMomento = Redondear(producto?.PrecioCompra ?? 0m),
                CostoTotalAlMomento = Redondear((producto?.PrecioCompra ?? 0m) * cantidad),
                // Armado congelado en la cotización (precio global de ese momento, por unidad).
                TipoArmado = detalle.TipoArmado,
                EntregaCajaCerrada = detalle.EntregaCajaCerrada,
                ArmadoPrecioUnitario = detalle.ArmadoPrecioUnitario,
                ArmadoSubtotal = detalle.ArmadoSubtotal,
                // Unidad física elegida en la cotización (si la hay): se revalida al convertir y queda EnStock;
                // la marca Vendida la confirmación de la venta.
                ProductoUnidadId = detalle.ProductoUnidadId
            };

            // Snapshot histórico de identidad (Micro-lote 5): del Producto de BD al momento de convertir;
            // si ya no existe, cae al snapshot que la propia cotización conservó.
            VentaDetalleProductoSnapshot.Capturar(
                nuevoDetalle, producto, detalle.NombreProductoSnapshot, detalle.CodigoProductoSnapshot);

            detalles.Add(nuevoDetalle);
        }

        return detalles;
    }

    // Revalida disponibilidad al momento de convertir (la cotización sólo referenció la unidad, sin
    // reservarla): puede haber cambiado de estado desde que se simuló o se guardó. Mismas reglas que
    // VentaService.ValidarUnidadesTrazablesAsync para Venta/Create, sin lanzar — acá se traduce a
    // errores de conversión para que ConvertirAVentaAsync pueda devolver un Fallido prolijo. Además,
    // ninguna línea vigente de otra venta puede tenerla (el índice único lo rechazaría al guardar).
    private async Task<List<string>> ValidarUnidadesFisicasAsync(
        List<VentaDetalle> detalles,
        IReadOnlyDictionary<int, Producto> productos,
        CancellationToken cancellationToken)
    {
        var errores = new List<string>();

        var duplicadas = detalles
            .Where(d => d.ProductoUnidadId.HasValue)
            .GroupBy(d => d.ProductoUnidadId!.Value)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        if (duplicadas.Count > 0)
            errores.Add($"La venta contiene unidades físicas duplicadas en distintas líneas: {string.Join(", ", duplicadas)}.");

        foreach (var detalle in detalles)
        {
            productos.TryGetValue(detalle.ProductoId, out var producto);
            if (producto is null) continue;

            if (detalle.ProductoUnidadId.HasValue)
            {
                var unidad = await _context.ProductoUnidades
                    .FirstOrDefaultAsync(u => u.Id == detalle.ProductoUnidadId.Value && !u.IsDeleted, cancellationToken);

                if (unidad is null)
                    errores.Add("La unidad física seleccionada ya no está disponible para la venta.");
                else if (unidad.ProductoId != detalle.ProductoId)
                    errores.Add($"La unidad '{unidad.CodigoInternoUnidad}' no pertenece al producto '{producto.Nombre}'.");
                else if (unidad.Estado != EstadoUnidad.EnStock)
                    errores.Add($"La unidad '{unidad.CodigoInternoUnidad}' no está disponible (estado: {unidad.Estado}).");
                else if (await _context.VentaDetalles.AnyAsync(d => !d.IsDeleted && d.ProductoUnidadId == unidad.Id, cancellationToken))
                    errores.Add(MensajeUnidadEnOtraVenta(unidad.CodigoInternoUnidad));
                else if (detalle.Cantidad != 1)
                    errores.Add($"Una unidad física seleccionada sólo puede venderse con cantidad 1. Producto: '{producto.Nombre}'.");
            }
            else if (producto.RequiereNumeroSerie)
            {
                errores.Add($"'{producto.Nombre}' requiere seleccionar una unidad física antes de confirmar la venta.");
            }
        }

        return errores;
    }

    private static string MensajeUnidadEnOtraVenta(string codigo) =>
        $"La unidad '{codigo}' ya está en otra venta: no se convirtió nada. Cotizá otra unidad o cancelá esa venta.";

    private static string? ErrorContactoLibre(Cotizacion cotizacion) =>
        VentaContactoLibre.Validar(
            cotizacion.MedioPagoSeleccionado != CotizacionMedioPagoTipo.CreditoPersonal,
            cotizacion.NombreClienteLibre, cotizacion.TipoDocumentoClienteLibre, cotizacion.DniClienteLibre, cotizacion.TelefonoClienteLibre);

    private static decimal Redondear(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
