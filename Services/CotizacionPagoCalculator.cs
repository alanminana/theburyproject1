using TheBuryProject.Helpers;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services;

public sealed class CotizacionPagoCalculator : ICotizacionPagoCalculator
{
    // La cantidad de una línea es un entero que viaja del navegador: sin tope, 2.000 millones de unidades
    // desbordaban los importes o generaban totales absurdos.
    internal const int CantidadMaximaPorLinea = 999_999;

    private readonly IProductoService _productoService;
    private readonly IConfiguracionPagoGlobalQueryService _configuracionPagoGlobalQueryService;
    private readonly ICreditoSimulacionVentaService _creditoSimulacionVentaService;
    private readonly IProductoCreditoRestriccionService _productoCreditoRestriccionService;
    private readonly IConfiguracionPagoService _configuracionPagoService;
    private readonly IServicioVentaPrecioService _servicioVentaPrecioService;
    private readonly IProductoUnidadService _productoUnidadService;
    // Fase 4.9: presupuesto en USD (opcionales: sin ellos el presupuesto solo puede ser en pesos).
    private readonly TheBuryProject.Data.AppDbContext? _context;
    private readonly Moneda.ICotizacionPactoProvider? _cotizacionPacto;
    private readonly Moneda.IPermisosDolares? _permisosDolares;
    private readonly Moneda.ICriteriosDolares? _criteriosDolares;

    public CotizacionPagoCalculator(
        IProductoService productoService,
        IConfiguracionPagoGlobalQueryService configuracionPagoGlobalQueryService,
        ICreditoSimulacionVentaService creditoSimulacionVentaService,
        IProductoCreditoRestriccionService productoCreditoRestriccionService,
        IConfiguracionPagoService configuracionPagoService,
        IServicioVentaPrecioService servicioVentaPrecioService,
        IProductoUnidadService productoUnidadService,
        TheBuryProject.Data.AppDbContext? context = null,
        Moneda.ICotizacionPactoProvider? cotizacionPacto = null,
        Moneda.IPermisosDolares? permisosDolares = null,
        Moneda.ICriteriosDolares? criteriosDolares = null)
    {
        _criteriosDolares = criteriosDolares;
        _context = context;
        _cotizacionPacto = cotizacionPacto;
        _permisosDolares = permisosDolares;
        _productoService = productoService;
        _configuracionPagoGlobalQueryService = configuracionPagoGlobalQueryService;
        _creditoSimulacionVentaService = creditoSimulacionVentaService;
        _productoCreditoRestriccionService = productoCreditoRestriccionService;
        _configuracionPagoService = configuracionPagoService;
        _servicioVentaPrecioService = servicioVentaPrecioService;
        _productoUnidadService = productoUnidadService;
    }

    public async Task<CotizacionSimulacionResultado> SimularAsync(
        CotizacionSimulacionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var fechaCalculo = request.FechaCotizacion ?? RelojComercial.Sistema.InicioDiaComercial;

        if (request.Productos.Count == 0)
        {
            return new CotizacionSimulacionResultado
            {
                Exitoso = false,
                FechaCalculo = fechaCalculo,
                Errores = { "Debe agregar al menos un producto para cotizar." }
            };
        }

        var errores = new List<string>();
        var advertencias = new List<string>();
        var productosResultado = new List<CotizacionProductoResultado>();
        // Fase 4.9: cotización vigente para el presupuesto en USD (y para el equivalente informativo de uno en pesos).
        var moneda = await ResolverMonedaAsync(request.MonedaComercial, errores, cancellationToken);
        var pactoUsd = request.MonedaComercial == CodigoMoneda.USD && moneda?.Disponible == true ? moneda.Cotizacion : null;
        var subtotal = 0m;
        var descuentoTotal = 0m;
        var totalArmados = 0m;

        // Precios globales de armados/envío: se resuelven acá, nunca se aceptan importes del cliente.
        var preciosServicios = (await _servicioVentaPrecioService.ListarAsync())
            .ToDictionary(s => s.Tipo);

        // Unidades físicas ya usadas por una línea anterior de ESTA misma cotización (no reserva
        // stock: sólo evita elegir la misma unidad dos veces dentro de la misma simulación).
        var unidadesUsadas = new HashSet<int>();

        foreach (var producto in request.Productos)
        {
            if (producto.ProductoId <= 0)
            {
                errores.Add("Todos los productos de la cotizacion deben tener un ProductoId valido.");
                continue;
            }

            if (producto.Cantidad <= 0)
            {
                errores.Add("Todos los productos de la cotizacion deben tener una cantidad mayor a cero.");
                continue;
            }

            if (producto.Cantidad > CantidadMaximaPorLinea)
            {
                errores.Add($"La cantidad de cada producto no puede superar {CantidadMaximaPorLinea:N0}.");
                continue;
            }

            var precio = await _productoService.ObtenerPrecioVigenteParaVentaAsync(producto.ProductoId);
            if (precio == null)
            {
                errores.Add($"El producto {producto.ProductoId} no tiene precio vigente para venta.");
                continue;
            }

            var precioUnitario = RedondearMoneda(precio.PrecioVenta);
            // VP-03 (mismo criterio que la venta en USD): con el catálogo dolarizado manda el precio publicado en US$ y sus pesos son su
            // equivalente a la cotización vigente; sin precio en US$, el precio en pesos de siempre convertido.
            decimal? precioUnitarioUsd = null;
            if (pactoUsd is { } q)
            {
                if (moneda!.CatalogoDolarizado && precio.PrecioUsdPublicado is { } usdPublicado)
                {
                    precioUnitario = Moneda.PactoVentaUsd.PesosDesdeUsdPublicado(usdPublicado, q);
                    precioUnitarioUsd = decimal.Round(usdPublicado, Moneda.PactoVentaUsd.DecimalesUsd, MidpointRounding.AwayFromZero);
                }
                else
                {
                    // El precio contractual de la línea es el US$ al centavo y sus pesos salen de él (como al convertir con el precio cotizado):
                    // si no, guardar y convertir con la misma cotización darían totales distintos (Codex N2, F2).
                    precioUnitarioUsd = Moneda.PactoVentaUsd.TotalUsd(precioUnitario, q);
                    precioUnitario = Moneda.PactoVentaUsd.PesosDesdeUsdPublicado(precioUnitarioUsd.Value, q);
                }
            }
            var subtotalProductoBruto = RedondearMoneda(precioUnitario * producto.Cantidad);
            var descuentoProducto = CalcularDescuentoProducto(producto, subtotalProductoBruto, errores);
            var subtotalProducto = RedondearMoneda(subtotalProductoBruto - descuentoProducto);

            if (producto.PrecioManual.HasValue)
            {
                advertencias.Add(
                    $"Precio manual para producto {producto.ProductoId} no soportado en Cotizacion V1B; se uso precio vigente.");
            }

            decimal armadoUnitario = 0m;
            var armadoSubtotal = 0m;
            if (producto.TipoArmado.HasValue)
            {
                if (producto.EntregaCajaCerrada)
                    errores.Add("Un producto entregado en caja cerrada no puede llevar armado.");
                else if (!producto.TipoArmado.Value.EsArmado())
                    errores.Add("El tipo de armado seleccionado no es válido.");
                else if (!preciosServicios.TryGetValue(producto.TipoArmado.Value, out var srv) || !srv.Activo)
                    errores.Add($"{producto.TipoArmado.Value.NombreVisible()} no está disponible.");
                else
                {
                    armadoUnitario = RedondearMoneda(srv.Precio);
                    armadoSubtotal = RedondearMoneda(armadoUnitario * producto.Cantidad);
                    totalArmados += armadoSubtotal;
                }
            }

            string? unidadEtiqueta = null;
            if (producto.ProductoUnidadId.HasValue)
            {
                var productoUnidadId = producto.ProductoUnidadId.Value;
                if (producto.Cantidad != 1)
                    errores.Add($"Una unidad física seleccionada sólo puede cotizarse con cantidad 1. Producto: '{precio.Nombre}'.");
                else if (unidadesUsadas.Contains(productoUnidadId))
                    errores.Add($"La unidad física seleccionada para '{precio.Nombre}' ya está elegida en otra línea de esta cotización.");
                else
                {
                    var unidad = await _productoUnidadService.ObtenerPorIdAsync(productoUnidadId);
                    if (unidad is null)
                        errores.Add($"La unidad física seleccionada para '{precio.Nombre}' ya no está disponible.");
                    else if (unidad.ProductoId != producto.ProductoId)
                        errores.Add($"La unidad '{unidad.CodigoInternoUnidad}' no pertenece al producto '{precio.Nombre}'.");
                    else if (unidad.Estado != EstadoUnidad.EnStock)
                        errores.Add($"La unidad '{unidad.CodigoInternoUnidad}' no está disponible (estado: {unidad.Estado}).");
                    else
                    {
                        unidadesUsadas.Add(productoUnidadId);
                        unidadEtiqueta = string.IsNullOrWhiteSpace(unidad.NumeroSerie)
                            ? unidad.CodigoInternoUnidad
                            : $"{unidad.CodigoInternoUnidad} · NS {unidad.NumeroSerie}";
                    }
                }
            }
            else if (precio.RequiereNumeroSerie)
            {
                errores.Add($"'{precio.Nombre}' requiere seleccionar una unidad física antes de cotizar.");
            }

            subtotal += subtotalProductoBruto;
            descuentoTotal += descuentoProducto;

            productosResultado.Add(new CotizacionProductoResultado
            {
                ProductoId = precio.ProductoId,
                Codigo = precio.Codigo,
                Nombre = precio.Nombre,
                Cantidad = producto.Cantidad,
                PrecioUnitario = precioUnitario,
                PrecioUnitarioUsd = precioUnitarioUsd,
                Subtotal = subtotalProducto,
                SubtotalUsd = pactoUsd is { } cotizacionLinea ? Moneda.PactoVentaUsd.TotalUsd(subtotalProducto, cotizacionLinea) : null,
                TipoArmado = producto.TipoArmado,
                EntregaCajaCerrada = producto.EntregaCajaCerrada,
                ArmadoPrecioUnitario = armadoUnitario,
                ArmadoSubtotal = armadoSubtotal,
                ProductoUnidadId = producto.ProductoUnidadId,
                ProductoUnidadEtiqueta = unidadEtiqueta
            });
        }

        var descuentoGeneral = CalcularDescuentoGeneral(request, subtotal - descuentoTotal, errores);
        descuentoTotal = RedondearMoneda(descuentoTotal + descuentoGeneral);
        var totalProductos = RedondearMoneda(subtotal - descuentoTotal);

        var importeEnvio = 0m;
        if (request.TipoEnvio.HasValue)
        {
            if (!request.TipoEnvio.Value.EsEnvio())
                errores.Add("Seleccioná el tipo de envío (Ciudad o Rural).");
            else if (!preciosServicios.TryGetValue(request.TipoEnvio.Value, out var srvEnvio) || !srvEnvio.Activo)
                errores.Add($"{request.TipoEnvio.Value.NombreVisible()} no está disponible.");
            else
                importeEnvio = RedondearMoneda(srvEnvio.Precio);
        }

        // Armados y envío entran en la base: el recargo del plan de pago los alcanza (igual que Venta).
        // P-02: la base se redondea a pesos con el criterio fiscal vigente ANTES del ajuste del medio de pago, igual que la venta
        // directa y la conversión (en V1 no cambia nada: conserva el orden histórico, ajuste sobre la base con centavos).
        var totalBase = CriterioFiscalRegistry.Vigente.RedondearBaseAntesDeAjuste(
            RedondearMoneda(totalProductos + totalArmados + importeEnvio));

        var opciones = new List<CotizacionMedioPagoResultado>();
        ConfiguracionPagoGlobalResultado? configuracion = null;

        if (errores.Count == 0)
        {
            configuracion = await _configuracionPagoGlobalQueryService.ObtenerActivaParaVentaAsync(cancellationToken);
            AgregarOpcionesBasicas(request, configuracion, totalBase, totalArmados + importeEnvio, opciones);
            AgregarOpcionesTarjeta(request, configuracion, totalBase, opciones);
            AgregarMercadoPago(request, configuracion, totalBase, opciones, advertencias);
            await AgregarCreditoPersonalAsync(
                request,
                fechaCalculo,
                totalBase,
                opciones,
                advertencias,
                cancellationToken);
        }

        // Equivalentes en US$ de cada opción, a la misma cotización (el motor de cada medio calcula en pesos, como siempre).
        if (moneda?.Cotizacion is { } cotizacionEquivalente)
        {
            foreach (var plan in opciones.SelectMany(o => o.Planes))
            {
                plan.TotalUsd = Moneda.PactoVentaUsd.TotalUsd(plan.Total, cotizacionEquivalente);
                plan.ValorCuotaUsd = plan.ValorCuota is { } cuota ? Moneda.PactoVentaUsd.TotalUsd(cuota, cotizacionEquivalente) : null;
            }
        }

        return new CotizacionSimulacionResultado
        {
            Exitoso = errores.Count == 0,
            FechaCalculo = fechaCalculo,
            Moneda = moneda is null ? null : new CotizacionSimulacionMoneda
            {
                Moneda = request.MonedaComercial,
                Disponible = moneda.Disponible,
                Motivo = moneda.Motivo,
                Cotizacion = moneda.Cotizacion,
                CotizacionId = moneda.CotizacionId,
                Fuente = moneda.Fuente,
                FechaUtc = moneda.FechaUtc,
                TotalBaseUsd = moneda.Cotizacion is { } qTotal ? Moneda.PactoVentaUsd.TotalUsd(totalBase, qTotal) : null
            },
            Errores = errores,
            Falta = moneda?.Falta,
            Advertencias = advertencias,
            Productos = productosResultado,
            OpcionesPago = opciones,
            Subtotal = RedondearMoneda(subtotal),
            DescuentoTotal = descuentoTotal,
            TotalBase = totalBase,
            TotalProductos = totalProductos,
            TotalArmados = totalArmados,
            ImporteEnvio = importeEnvio,
            TipoEnvio = request.TipoEnvio
        };
    }

    private sealed record MonedaSimulacion(
        bool Disponible, string? Motivo, decimal? Cotizacion, int? CotizacionId, string? Fuente, DateTime? FechaUtc, bool CatalogoDolarizado,
        FaltaConfiguracion? Falta = null);

    /// <summary>
    /// Fase 4.9: cotización con la que se calcula. En USD exige el criterio VP-05 (el mismo que la venta y la conversión: un presupuesto en dólares
    /// que no se puede convertir en venta no se emite), el permiso de pactar en dólares (ventas.pactardolares) y una cotización VIGENTE
    /// (si no, error: el presupuesto no se puede calcular en dólares). En pesos solo agrega el equivalente informativo cuando hay cotización vigente.
    /// </summary>
    private async Task<MonedaSimulacion?> ResolverMonedaAsync(CodigoMoneda monedaPedida, List<string> errores, CancellationToken cancellationToken)
    {
        if (_cotizacionPacto is null)
        {
            if (monedaPedida == CodigoMoneda.USD)
                errores.Add("Los presupuestos en dólares no están disponibles en esta instalación.");
            return null;
        }
        var motivo = monedaPedida == CodigoMoneda.USD
            ? (_permisosDolares is null || _criteriosDolares is null
                ? Moneda.PermisosDolares.MotivoNoDisponible
                : _criteriosDolares.MotivoCriterioPendiente(Moneda.CriterioPendienteDolares.FacturacionDeVentasEnDolares)
                  ?? _permisosDolares.MotivoSinPactarDolares())
            : null;
        var vigente = motivo is null ? await _cotizacionPacto.ObtenerVigenteAsync(cancellationToken) : null;
        FaltaConfiguracion? falta = null;
        if (motivo is null && vigente is null)
        {
            motivo = "no hay una cotización del dólar vigente.";
            falta = FaltaConfiguracion.CotizacionDolar;
        }
        if (monedaPedida == CodigoMoneda.USD && motivo is not null)
        {
            errores.Add("No se puede calcular el presupuesto en dólares: " + motivo);
            return new MonedaSimulacion(false, motivo, null, null, null, null, false, falta);
        }
        if (vigente is null)
            return null;
        var dolarizado = _context is not null && (await Moneda.ReferenciaMonetaria.LeerAsync(_context, cancellationToken)).Dolarizado;
        return new MonedaSimulacion(true, null, vigente.Valor, vigente.Id, vigente.Fuente, vigente.FechaDatoUtc, dolarizado);
    }

    private static decimal CalcularDescuentoProducto(
        CotizacionProductoRequest producto,
        decimal subtotalProducto,
        List<string> errores)
    {
        var descuento = 0m;

        if (producto.DescuentoPorcentaje.HasValue)
        {
            if (producto.DescuentoPorcentaje < 0m || producto.DescuentoPorcentaje > 100m)
            {
                errores.Add($"El descuento porcentual del producto {producto.ProductoId} debe estar entre 0 y 100.");
            }
            else
            {
                descuento += RedondearMoneda(subtotalProducto * producto.DescuentoPorcentaje.Value / 100m);
            }
        }

        if (producto.DescuentoImporte.HasValue)
        {
            if (producto.DescuentoImporte < 0m)
            {
                errores.Add($"El descuento por importe del producto {producto.ProductoId} no puede ser negativo.");
            }
            else
            {
                descuento += RedondearMoneda(producto.DescuentoImporte.Value);
            }
        }

        if (descuento > subtotalProducto)
        {
            errores.Add($"El descuento del producto {producto.ProductoId} no puede superar su subtotal.");
        }

        return descuento;
    }

    private static decimal CalcularDescuentoGeneral(
        CotizacionSimulacionRequest request,
        decimal baseDescuento,
        List<string> errores)
    {
        var descuento = 0m;

        if (request.DescuentoGeneralPorcentaje.HasValue)
        {
            if (request.DescuentoGeneralPorcentaje < 0m || request.DescuentoGeneralPorcentaje > 100m)
            {
                errores.Add("El descuento general porcentual debe estar entre 0 y 100.");
            }
            else
            {
                descuento += RedondearMoneda(baseDescuento * request.DescuentoGeneralPorcentaje.Value / 100m);
            }
        }

        if (request.DescuentoGeneralImporte.HasValue)
        {
            if (request.DescuentoGeneralImporte < 0m)
            {
                errores.Add("El descuento general por importe no puede ser negativo.");
            }
            else
            {
                descuento += RedondearMoneda(request.DescuentoGeneralImporte.Value);
            }
        }

        if (descuento > baseDescuento)
        {
            errores.Add("El descuento general no puede superar el total de productos.");
        }

        return descuento;
    }

    private static void AgregarOpcionesBasicas(
        CotizacionSimulacionRequest request,
        ConfiguracionPagoGlobalResultado configuracion,
        decimal totalBase,
        decimal serviciosEnBase,
        List<CotizacionMedioPagoResultado> opciones)
    {
        if (request.IncluirEfectivo)
        {
            opciones.Add(CrearOpcionUnPago(
                CotizacionMedioPagoTipo.Efectivo,
                "Efectivo",
                BuscarMedio(configuracion, TipoPago.Efectivo),
                totalBase,
                mostrarDisponibleSinConfiguracion: true,
                serviciosEnBase: serviciosEnBase));
        }

        if (request.IncluirTransferencia)
        {
            opciones.Add(CrearOpcionUnPago(
                CotizacionMedioPagoTipo.Transferencia,
                "Transferencia",
                BuscarMedio(configuracion, TipoPago.Transferencia),
                totalBase,
                mostrarDisponibleSinConfiguracion: true,
                serviciosEnBase: serviciosEnBase));
        }
    }

    private static void AgregarOpcionesTarjeta(
        CotizacionSimulacionRequest request,
        ConfiguracionPagoGlobalResultado configuracion,
        decimal totalBase,
        List<CotizacionMedioPagoResultado> opciones)
    {
        if (request.IncluirTarjetaCredito)
        {
            opciones.Add(CrearOpcionTarjeta(
                request,
                BuscarMedio(configuracion, TipoPago.TarjetaCredito),
                TipoTarjeta.Credito,
                CotizacionMedioPagoTipo.TarjetaCredito,
                "Tarjeta credito",
                totalBase));
        }

        if (request.IncluirTarjetaDebito)
        {
            opciones.Add(CrearOpcionTarjeta(
                request,
                BuscarMedio(configuracion, TipoPago.TarjetaDebito),
                TipoTarjeta.Debito,
                CotizacionMedioPagoTipo.TarjetaDebito,
                "Tarjeta debito",
                totalBase));
        }
    }

    private static void AgregarMercadoPago(
        CotizacionSimulacionRequest request,
        ConfiguracionPagoGlobalResultado configuracion,
        decimal totalBase,
        List<CotizacionMedioPagoResultado> opciones,
        List<string> advertencias)
    {
        if (!request.IncluirMercadoPago)
            return;

        var medio = BuscarMedio(configuracion, TipoPago.MercadoPago);
        if (medio == null)
        {
            advertencias.Add("Mercado Pago no está configurado.");
            return;
        }

        opciones.Add(CrearOpcionUnPago(
            CotizacionMedioPagoTipo.MercadoPago,
            medio.NombreVisible,
            medio,
            totalBase,
            mostrarDisponibleSinConfiguracion: false,
            truncarAPesos: true));
    }

    private async Task AgregarCreditoPersonalAsync(
        CotizacionSimulacionRequest request,
        DateTime fechaCalculo,
        decimal totalBase,
        List<CotizacionMedioPagoResultado> opciones,
        List<string> advertencias,
        CancellationToken cancellationToken)
    {
        if (!request.IncluirCreditoPersonal)
            return;

        // Autoridad del anticipo: se valida acá (server-side, contra el totalBase ya resuelto de
        // precios reales) antes de tocar cliente/planes. Se aplica antes del recargo dentro de
        // FinancialCalculationService.SimularPlanCredito (via CreditoSimulacionVentaService):
        // este calculator nunca resta el anticipo por su cuenta.
        var anticipoVal = request.Anticipo ?? 0m;
        if (anticipoVal < 0m || anticipoVal > totalBase)
        {
            var motivoAnticipo = anticipoVal < 0m
                ? "El anticipo no puede ser negativo."
                : "El anticipo no puede superar el total cotizado.";
            advertencias.Add(motivoAnticipo);
            opciones.Add(new CotizacionMedioPagoResultado
            {
                MedioPago = CotizacionMedioPagoTipo.CreditoPersonal,
                NombreMedioPago = "Credito personal",
                Disponible = false,
                Estado = CotizacionOpcionPagoEstado.AnticipoInvalido,
                MotivoNoDisponible = motivoAnticipo
            });
            return;
        }

        if (!request.ClienteId.HasValue)
        {
            const string advertenciaSinCliente = "Crédito personal requiere cliente y evaluación antes de confirmar.";
            advertencias.Add(advertenciaSinCliente);

            opciones.Add(new CotizacionMedioPagoResultado
            {
                MedioPago = CotizacionMedioPagoTipo.CreditoPersonal,
                NombreMedioPago = "Credito personal",
                Disponible = false,
                Estado = CotizacionOpcionPagoEstado.RequiereCliente,
                MotivoNoDisponible = "Crédito personal requiere cliente para evaluación."
            });
            return;
        }

        var restricciones = await _productoCreditoRestriccionService.ResolverAsync(
            request.Productos.Select(p => p.ProductoId),
            cancellationToken);

        if (!restricciones.Permitido)
        {
            var productos = string.Join(", ", restricciones.ProductoIdsBloqueantes.Select(id => $"#{id}"));
            var motivo = $"Credito personal bloqueado por producto(s): {productos}.";
            advertencias.Add(motivo);

            opciones.Add(new CotizacionMedioPagoResultado
            {
                MedioPago = CotizacionMedioPagoTipo.CreditoPersonal,
                NombreMedioPago = "Credito personal",
                Disponible = false,
                Estado = CotizacionOpcionPagoEstado.BloqueadoPorProducto,
                MotivoNoDisponible = motivo
            });
            return;
        }

        var tasaGlobal = await _configuracionPagoService.ObtenerTasaInteresMensualCreditoPersonalAsync();
        if (tasaGlobal == null)
        {
            const string motivo = "La tasa de interes de Credito personal no esta configurada.";
            advertencias.Add(motivo);
            opciones.Add(CrearCreditoRequiereEvaluacion(motivo));
            return;
        }

        var parametros = await _configuracionPagoService.ObtenerParametrosCreditoClienteAsync(
            request.ClienteId.Value,
            tasaGlobal.Value);

        var cuotasMax = restricciones.MaxCuotasCredito.HasValue
            ? Math.Min(parametros.CuotasMaximas, restricciones.MaxCuotasCredito.Value)
            : parametros.CuotasMaximas;

        var cuotasSolicitadas = request.CuotasSolicitadas?
            .Where(c => c > 0)
            .ToHashSet();

        // Disponibilidad de cantidades: SIEMPRE desde los planes activos (resolucion canonica unica).
        // Sin planes no hay cuotas: no existe fallback a un rango.
        var planesVenta = await _configuracionPagoService.ResolverPlanesCreditoPersonalAsync(
            request.Productos.Select(p => p.ProductoId));

        // Sin planes globales activos o interseccion vacia entre productos: no financiable. No se
        // simula con un rango, que ofreceria cuotas que ningun plan habilita.
        if (!planesVenta.EsValido)
        {
            advertencias.Add(planesVenta.MensajeRechazo!);
            opciones.Add(new CotizacionMedioPagoResultado
            {
                MedioPago = CotizacionMedioPagoTipo.CreditoPersonal,
                NombreMedioPago = "Credito personal",
                Disponible = false,
                Estado = CotizacionOpcionPagoEstado.BloqueadoPorProducto,
                MotivoNoDisponible = planesVenta.MensajeRechazo
            });
            return;
        }

        // El cliente/perfil/producto solo REDUCEN (cap maximo, ya consolidado en cuotasMax): nunca
        // crean cantidades. Las cantidades ofrecidas son un subconjunto de los planes activos.
        var cuotasBase = planesVenta.Planes
            .Select(c => c.CantidadCuotas)
            .Where(c => c <= cuotasMax)
            .ToList();

        var cuotasCandidatas = cuotasBase
            .Where(c => cuotasSolicitadas == null || cuotasSolicitadas.Contains(c))
            .ToList();

        if (cuotasCandidatas.Count == 0)
        {
            var motivo = restricciones.MaxCuotasCredito.HasValue
                ? $"No hay cuotas de credito personal disponibles dentro del limite por producto de {restricciones.MaxCuotasCredito.Value} cuotas."
                : "No hay cuotas de credito personal configuradas para simular.";
            advertencias.Add(motivo);
            opciones.Add(CrearCreditoRequiereEvaluacion(motivo));
            return;
        }

        var planes = new List<CotizacionPlanPagoResultado>();
        var fechaPrimeraCuota = fechaCalculo.AddMonths(1).ToString("yyyy-MM-dd");
        var productoIdsVenta = request.Productos.Select(p => p.ProductoId).ToList();

        foreach (var cuotas in cuotasCandidatas)
        {
            // Resolución de tasa/plan 100% delegada a CreditoSimulacionVentaService (misma
            // precedencia plan/cliente/global que usa Configurar Venta): este calculator no decide
            // ninguna tasa por su cuenta, solo pasa ProductoIds/ClienteId y la Fuente ya resuelta
            // para el cliente (mismo default que usa el GET de ConfigurarVenta).
            var simulacion = await _creditoSimulacionVentaService.SimularAsync(
                new CreditoSimulacionVentaRequest
                {
                    TotalVenta = totalBase,
                    Anticipo = anticipoVal,
                    Cuotas = cuotas,
                    ClienteId = request.ClienteId,
                    ProductoIds = productoIdsVenta,
                    MetodoCalculo = MetodoCalculoCredito.AutomaticoPorCliente,
                    FuenteConfiguracion = parametros.Fuente,
                    GastosAdministrativos = parametros.GastosAdministrativos,
                    FechaPrimeraCuota = fechaPrimeraCuota
                },
                cancellationToken);

            if (!simulacion.EsValido || simulacion.Plan is null)
            {
                advertencias.Add(simulacion.Error?.error ?? "No se pudo simular credito personal.");
                continue;
            }

            planes.Add(CrearPlanCreditoPersonal(cuotas, simulacion.Plan, restricciones));
        }

        if (planes.Count == 0)
        {
            const string motivo = "Credito personal requiere evaluacion: no se pudo calcular un plan disponible.";
            opciones.Add(CrearCreditoRequiereEvaluacion(motivo));
            return;
        }

        if (restricciones.MaxCuotasCredito.HasValue)
        {
            advertencias.Add($"Credito personal limitado por producto hasta {restricciones.MaxCuotasCredito.Value} cuotas.");
        }

        opciones.Add(new CotizacionMedioPagoResultado
        {
            MedioPago = CotizacionMedioPagoTipo.CreditoPersonal,
            NombreMedioPago = "Credito personal",
            Disponible = true,
            Estado = CotizacionOpcionPagoEstado.Disponible,
            FuenteTasaDescripcion = ResolverFuenteTasaDescripcion(parametros),
            Planes = planes
        });
    }

    private static string ResolverFuenteTasaDescripcion(ParametrosCreditoCliente parametros)
    {
        if (parametros.TieneConfiguracionPersonalizada)
            return "Configuracion personalizada del cliente";

        if (parametros.PerfilPreferidoId.HasValue)
            return $"Perfil de credito: {parametros.PerfilPreferidoNombre}";

        return "Configuración global";
    }

    private static CotizacionMedioPagoResultado CrearOpcionUnPago(
        CotizacionMedioPagoTipo tipo,
        string nombre,
        MedioPagoGlobalDto? medio,
        decimal totalBase,
        bool mostrarDisponibleSinConfiguracion,
        bool truncarAPesos = false,
        decimal serviciosEnBase = 0m)
    {
        if (medio == null && !mostrarDisponibleSinConfiguracion)
        {
            return CrearNoDisponible(tipo, nombre, "No hay configuración activa para este medio de pago.");
        }

        var plan = medio?.Planes.FirstOrDefault(p => p.EsPlanGeneral && p.CantidadCuotas == 1)
            ?? medio?.Planes.FirstOrDefault(p => p.EsPlanGeneral);
        var ajuste = plan?.AjustePorcentaje ?? 0m;
        var calculo = ConfiguracionPagoGlobalRules.Calcular(new AjustePagoGlobalRequest
        {
            BaseVenta = totalBase,
            // P-02 / C5: con V2 el descuento de Efectivo/Transferencia no alcanza a envío ni armado (V1: toda la base).
            BaseSujetaAAjuste = AjusteMedioUnPago.BaseSujetaAAjuste(CriterioFiscalRegistry.Vigente, ajuste, totalBase, serviciosEnBase),
            PorcentajeAjuste = ajuste,
            CantidadCuotas = 1,
            MedioActivo = medio?.Activo ?? true,
            PlanActivo = plan?.Activo
        });

        if (!calculo.EsValido)
        {
            return CrearNoDisponible(tipo, nombre, calculo.Mensaje ?? "El medio de pago no esta disponible.");
        }

        return new CotizacionMedioPagoResultado
        {
            MedioPago = tipo,
            NombreMedioPago = medio?.NombreVisible ?? nombre,
            Disponible = true,
            Estado = CotizacionOpcionPagoEstado.Disponible,
            Planes =
            {
                CrearPlanResultado(plan?.Etiqueta ?? "1 pago", calculo, truncarAPesos)
            }
        };
    }

    private static CotizacionMedioPagoResultado CrearOpcionTarjeta(
        CotizacionSimulacionRequest request,
        MedioPagoGlobalDto? medio,
        TipoTarjeta tipoTarjeta,
        CotizacionMedioPagoTipo tipo,
        string nombre,
        decimal totalBase)
    {
        if (medio == null)
            return CrearNoDisponible(tipo, nombre, "No hay configuración activa para este medio de pago.");

        var tarjetas = medio.Tarjetas
            .Where(t => t.TipoTarjeta == tipoTarjeta)
            .Where(t => !request.ConfiguracionTarjetaId.HasValue || t.Id == request.ConfiguracionTarjetaId.Value)
            .ToList();

        if (request.ConfiguracionTarjetaId.HasValue && tarjetas.Count == 0)
        {
            return CrearNoDisponible(tipo, nombre, "La tarjeta solicitada no existe, esta inactiva o no corresponde al medio de pago.");
        }

        var cuotasSolicitadas = request.CuotasSolicitadas?
            .Where(c => c > 0)
            .ToHashSet();

        var planes = new List<CotizacionPlanPagoResultado>();
        foreach (var tarjeta in tarjetas)
        {
            var planesTarjeta = medio.Planes
                .Where(p => p.ConfiguracionTarjetaId == tarjeta.Id || p.EsPlanGeneral)
                .Where(p => cuotasSolicitadas == null || cuotasSolicitadas.Contains(p.CantidadCuotas))
                .OrderBy(p => p.Orden)
                .ThenBy(p => p.CantidadCuotas)
                .ToList();

            foreach (var plan in planesTarjeta)
            {
                if (tarjeta.CantidadMaximaCuotas.HasValue && plan.CantidadCuotas > tarjeta.CantidadMaximaCuotas.Value)
                    continue;

                var calculo = ConfiguracionPagoGlobalRules.Calcular(new AjustePagoGlobalRequest
                {
                    BaseVenta = totalBase,
                    PorcentajeAjuste = plan.AjustePorcentaje,
                    CantidadCuotas = plan.CantidadCuotas,
                    MedioActivo = medio.Activo,
                    TarjetaActiva = tarjeta.Activa,
                    PlanActivo = plan.Activo
                });

                if (calculo.EsValido)
                {
                    var cuotasTexto = plan.CantidadCuotas > 1 ? $"{plan.CantidadCuotas} cuotas" : "1 pago";
                    var etiqueta = string.IsNullOrWhiteSpace(plan.Etiqueta)
                        ? $"{tarjeta.Nombre} · {cuotasTexto}"
                        : $"{tarjeta.Nombre} · {plan.Etiqueta}";
                    planes.Add(CrearPlanResultado(etiqueta, calculo, truncarAPesos: true));
                }
            }
        }

        if (planes.Count == 0)
        {
            return CrearNoDisponible(tipo, medio.NombreVisible, "No hay planes activos disponibles para la tarjeta solicitada.");
        }

        return new CotizacionMedioPagoResultado
        {
            MedioPago = tipo,
            NombreMedioPago = medio.NombreVisible,
            Disponible = true,
            Estado = CotizacionOpcionPagoEstado.Disponible,
            Planes = planes
        };
    }

    private static CotizacionPlanPagoResultado CrearPlanResultado(
        string plan,
        AjustePagoGlobalResultado calculo,
        bool truncarAPesos = false) =>
        new()
        {
            Plan = plan,
            CantidadCuotas = calculo.CantidadCuotas,
            RecargoPorcentaje = calculo.PorcentajeAjuste > 0m ? calculo.PorcentajeAjuste : 0m,
            DescuentoPorcentaje = calculo.PorcentajeAjuste < 0m ? Math.Abs(calculo.PorcentajeAjuste) : 0m,
            InteresPorcentaje = calculo.PorcentajeAjuste > 0m ? calculo.PorcentajeAjuste : 0m,
            // Tarjeta/débito/digital: la venta registra Venta.Total truncado a pesos enteros
            // (VentaService.TruncarAPesos). El cotizador muestra y persiste ese mismo total para que
            // cotización -> venta -> caja -> factura den un único importe. Efectivo/Transferencia conservan centavos.
            Total = truncarAPesos ? CriterioFiscalRegistry.Vigente.TruncarAPesos(calculo.TotalFinal) : calculo.TotalFinal,
            ValorCuota = calculo.ValorCuota,
            Recomendado = calculo.CantidadCuotas == 1 && calculo.PorcentajeAjuste <= 0m
        };

    private static CotizacionMedioPagoResultado CrearNoDisponible(
        CotizacionMedioPagoTipo tipo,
        string nombre,
        string motivo) =>
        new()
        {
            MedioPago = tipo,
            NombreMedioPago = nombre,
            Disponible = false,
            Estado = CotizacionOpcionPagoEstado.NoDisponible,
            MotivoNoDisponible = motivo
        };

    private static CotizacionMedioPagoResultado CrearCreditoRequiereEvaluacion(string motivo) =>
        new()
        {
            MedioPago = CotizacionMedioPagoTipo.CreditoPersonal,
            NombreMedioPago = "Credito personal",
            Disponible = false,
            Estado = CotizacionOpcionPagoEstado.RequiereEvaluacion,
            MotivoNoDisponible = motivo
        };

    private static CotizacionPlanPagoResultado CrearPlanCreditoPersonal(
        int cuotas,
        CreditoSimulacionVentaJson plan,
        ProductoCreditoRestriccionResultado restricciones)
    {
        var advertencias = new List<string>();
        if (restricciones.MaxCuotasCredito.HasValue)
        {
            advertencias.Add($"Limite por producto: hasta {restricciones.MaxCuotasCredito.Value} cuotas.");
        }

        var vector = plan.cuotas
            .Select(c => new CotizacionPlanCuotaResultado
            {
                NumeroCuota = c.numeroCuota,
                Capital = c.capital,
                Interes = c.interes,
                Total = c.total
            })
            .ToList();

        return new CotizacionPlanPagoResultado
        {
            Plan = cuotas > 1 ? $"{cuotas} cuotas" : "1 pago",
            CantidadCuotas = cuotas,
            TasaMensual = plan.tasaAplicada,
            InteresPorcentaje = plan.tasaAplicada,
            CostoFinancieroTotal = plan.interesTotal,
            TipoCalculo = "CreditoPersonalReadOnly",
            // Total a pagar en cuotas (sin gastos administrativos, que no se financian en cuotas):
            // totalAPagar, no totalPlan. Debe cerrar exacto contra la suma del vector de cuotas.
            Total = RedondearMoneda(plan.totalAPagar),
            ValorCuota = RedondearMoneda(plan.cuotaEstimada),
            Anticipo = plan.anticipo,
            SaldoAFinanciar = plan.montoFinanciado,
            TotalFinanciado = plan.totalAPagar,
            UltimaCuota = vector.Count > 0 ? vector[^1].Total : null,
            FuentePorcentaje = plan.fuentePorcentaje,
            Cuotas = vector,
            CuotasSinRecargo = plan.cuotasSinRecargo,
            Advertencias = advertencias
        };
    }

    private static MedioPagoGlobalDto? BuscarMedio(
        ConfiguracionPagoGlobalResultado configuracion,
        TipoPago tipoPago) =>
        configuracion.Medios.FirstOrDefault(m => m.TipoPago == tipoPago);

    private static decimal RedondearMoneda(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
