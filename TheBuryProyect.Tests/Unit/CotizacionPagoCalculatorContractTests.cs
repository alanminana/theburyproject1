using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

public sealed partial class CotizacionPagoCalculatorContractTests
{
    [Fact]
    public void CotizacionRequest_PermiteClienteOpcionalYNombreLibre()
    {
        var request = new CotizacionSimulacionRequest
        {
            ClienteId = null,
            NombreClienteLibre = "Cliente mostrador",
            Productos =
            {
                new CotizacionProductoRequest
                {
                    ProductoId = 10,
                    Cantidad = 1
                }
            }
        };

        Assert.Null(request.ClienteId);
        Assert.Equal("Cliente mostrador", request.NombreClienteLibre);
        Assert.True(request.IncluirEfectivo);
        Assert.True(request.IncluirCreditoPersonal);
    }

    [Fact]
    public void CotizacionResultado_RepresentaOpcionDisponible()
    {
        var resultado = new CotizacionMedioPagoResultado
        {
            MedioPago = CotizacionMedioPagoTipo.Efectivo,
            NombreMedioPago = "Efectivo",
            Disponible = true,
            Estado = CotizacionOpcionPagoEstado.Disponible,
            Planes =
            {
                new CotizacionPlanPagoResultado
                {
                    Plan = "1 pago",
                    CantidadCuotas = 1,
                    Total = 100_000m,
                    ValorCuota = 100_000m,
                    Recomendado = true
                }
            }
        };

        Assert.True(resultado.Disponible);
        Assert.Equal(CotizacionOpcionPagoEstado.Disponible, resultado.Estado);
        Assert.Single(resultado.Planes);
    }

    [Fact]
    public void CotizacionResultado_RepresentaOpcionNoDisponibleConMotivo()
    {
        var resultado = new CotizacionMedioPagoResultado
        {
            MedioPago = CotizacionMedioPagoTipo.CreditoPersonal,
            NombreMedioPago = "Credito personal",
            Disponible = false,
            Estado = CotizacionOpcionPagoEstado.BloqueadoPorProducto,
            MotivoNoDisponible = "Producto bloquea credito personal."
        };

        Assert.False(resultado.Disponible);
        Assert.Equal(CotizacionOpcionPagoEstado.BloqueadoPorProducto, resultado.Estado);
        Assert.Contains("bloquea", resultado.MotivoNoDisponible);
    }

    [Fact]
    public void CotizacionResultado_RepresentaAdvertenciasGeneralesYPorProducto()
    {
        var resultado = new CotizacionSimulacionResultado
        {
            Exitoso = true,
            Advertencias = { "Credito personal requiere evaluacion." },
            Productos =
            {
                new CotizacionProductoResultado
                {
                    ProductoId = 7,
                    Codigo = "P-7",
                    Nombre = "Producto",
                    Cantidad = 2,
                    PrecioUnitario = 50_000m,
                    Subtotal = 100_000m,
                    TieneRestricciones = true,
                    Advertencias = { "Limita cuotas." }
                }
            }
        };

        Assert.Contains("requiere evaluacion", resultado.Advertencias[0]);
        Assert.True(resultado.Productos[0].TieneRestricciones);
        Assert.Contains("Limita", resultado.Productos[0].Advertencias[0]);
    }

    [Fact]
    public void CotizacionEnums_RepresentanMediosYEstadosEsperados()
    {
        var medios = Enum.GetValues<CotizacionMedioPagoTipo>();
        var estados = Enum.GetValues<CotizacionOpcionPagoEstado>();

        Assert.Contains(CotizacionMedioPagoTipo.Efectivo, medios);
        Assert.Contains(CotizacionMedioPagoTipo.Transferencia, medios);
        Assert.Contains(CotizacionMedioPagoTipo.TarjetaCredito, medios);
        Assert.Contains(CotizacionMedioPagoTipo.TarjetaDebito, medios);
        Assert.Contains(CotizacionMedioPagoTipo.MercadoPago, medios);
        Assert.Contains(CotizacionMedioPagoTipo.CreditoPersonal, medios);
        Assert.Contains(CotizacionOpcionPagoEstado.RequiereEvaluacion, estados);
        Assert.Contains(CotizacionOpcionPagoEstado.CuotaInactiva, estados);
    }

    [Fact]
    public void CotizacionCalculator_ImplementaContrato()
    {
        ICotizacionPagoCalculator calculator = CreateCalculator();

        Assert.IsType<CotizacionPagoCalculator>(calculator);
    }

    [Fact]
    public async Task CotizacionCalculator_SinProductos_DevuelveErrorControlado()
    {
        var calculator = CreateCalculator();

        var resultado = await calculator.SimularAsync(new CotizacionSimulacionRequest());

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("al menos un producto", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Simular_ProductoValido_CalculaSubtotalYTotalBase()
    {
        var calculator = CreateCalculator();

        var resultado = await calculator.SimularAsync(DefaultRequest());

        Assert.True(resultado.Exitoso);
        Assert.Equal(200_000m, resultado.Subtotal);
        Assert.Equal(200_000m, resultado.TotalBase);
        Assert.Single(resultado.Productos);
    }

    private static FakeServicioVentaPrecioService PreciosServicios() => new(
        (TipoServicioVenta.EnvioCiudad, 4_000m, true),
        (TipoServicioVenta.EnvioRural, 9_000m, true),
        (TipoServicioVenta.Armado3, 5_000m, true),
        (TipoServicioVenta.Armado4, 7_000m, false));

    [Fact]
    public async Task Simular_ConArmadoPorUnidadYEnvio_SumanAlTotalBase()
    {
        var calculator = CreateCalculator(preciosServicios: PreciosServicios());
        var request = new CotizacionSimulacionRequest
        {
            TipoEnvio = TipoServicioVenta.EnvioCiudad,
            Productos =
            {
                new CotizacionProductoRequest { ProductoId = 1, Cantidad = 2, TipoArmado = TipoServicioVenta.Armado3 }
            }
        };

        var resultado = await calculator.SimularAsync(request);

        Assert.True(resultado.Exitoso);
        Assert.Equal(200_000m, resultado.TotalProductos);
        Assert.Equal(10_000m, resultado.TotalArmados);   // 2 unidades x 5.000
        Assert.Equal(4_000m, resultado.ImporteEnvio);
        Assert.Equal(214_000m, resultado.TotalBase);
        var producto = Assert.Single(resultado.Productos);
        Assert.Equal(5_000m, producto.ArmadoPrecioUnitario);
        Assert.Equal(10_000m, producto.ArmadoSubtotal);
    }

    // P-02 / C5: el descuento de efectivo (-5 % en la config por defecto) alcanza a toda la base en V1 y solo a los productos en V2.
    [Theory]
    [InlineData(1, 203_300.0)]   // V1: 214.000 - 5 % de 214.000 (histórico, sin cambios)
    [InlineData(2, 204_000.0)]   // V2: 214.000 - 5 % de 200.000 (productos); armado y envío intactos
    public async Task Simular_DescuentoDeEfectivo_SoloSobreProductosEnV2(int version, double totalEfectivo)
    {
        using var _ = TheBuryProject.Helpers.CriterioFiscalRegistry.UsarParaPruebas(vigente: version);
        var resultado = await CreateCalculator(preciosServicios: PreciosServicios()).SimularAsync(new CotizacionSimulacionRequest
        {
            TipoEnvio = TipoServicioVenta.EnvioCiudad,
            Productos = { new CotizacionProductoRequest { ProductoId = 1, Cantidad = 2, TipoArmado = TipoServicioVenta.Armado3 } }
        });

        Assert.Equal(214_000m, resultado.TotalBase);
        var efectivo = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.Efectivo);
        Assert.Equal((decimal)totalEfectivo, Assert.Single(efectivo.Planes).Total);
        // El recargo/ajuste positivo (transferencia) y las tarjetas no cambian con C5.
        var transferencia = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.Transferencia);
        Assert.Equal(214_000m, Assert.Single(transferencia.Planes).Total);
    }

    [Fact]
    public async Task Simular_ArmadoConCajaCerrada_Rechaza()
    {
        var calculator = CreateCalculator(preciosServicios: PreciosServicios());
        var request = new CotizacionSimulacionRequest
        {
            Productos =
            {
                new CotizacionProductoRequest
                {
                    ProductoId = 1, Cantidad = 1, TipoArmado = TipoServicioVenta.Armado3, EntregaCajaCerrada = true
                }
            }
        };

        var resultado = await calculator.SimularAsync(request);

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("caja cerrada", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Simular_ServicioInactivoOTipoInvalido_Rechaza()
    {
        var calculator = CreateCalculator(preciosServicios: PreciosServicios());

        var inactivo = await calculator.SimularAsync(new CotizacionSimulacionRequest
        {
            Productos = { new CotizacionProductoRequest { ProductoId = 1, Cantidad = 1, TipoArmado = TipoServicioVenta.Armado4 } }
        });
        var envioInvalido = await calculator.SimularAsync(new CotizacionSimulacionRequest
        {
            TipoEnvio = TipoServicioVenta.Armado3,
            Productos = { new CotizacionProductoRequest { ProductoId = 1, Cantidad = 1 } }
        });

        Assert.False(inactivo.Exitoso);
        Assert.False(envioInvalido.Exitoso);
    }

    [Fact]
    public async Task Simular_SinServicios_NoCambiaElTotalBase()
    {
        var resultado = await CreateCalculator(preciosServicios: PreciosServicios())
            .SimularAsync(DefaultRequest());

        Assert.Equal(0m, resultado.TotalArmados);
        Assert.Equal(0m, resultado.ImporteEnvio);
        Assert.Equal(resultado.TotalProductos, resultado.TotalBase);
    }

    [Fact]
    public async Task Simular_SinCliente_PermiteCotizacion()
    {
        var calculator = CreateCalculator();

        var resultado = await calculator.SimularAsync(DefaultRequest(clienteId: null));

        Assert.True(resultado.Exitoso);
        Assert.Empty(resultado.Errores);
    }

    [Fact]
    public async Task Simular_ProductoSinPrecio_DevuelveError()
    {
        var calculator = CreateCalculator(precios: new Dictionary<int, ProductoPrecioVentaResultado?> { [1] = null });

        var resultado = await calculator.SimularAsync(DefaultRequest());

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("precio vigente", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Simular_CantidadInvalida_DevuelveError()
    {
        var calculator = CreateCalculator();

        var resultado = await calculator.SimularAsync(DefaultRequest(cantidad: 0));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("cantidad mayor a cero", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Simular_IncluirEfectivo_GeneraOpcionDisponible()
    {
        var resultado = await CreateCalculator().SimularAsync(DefaultRequest());

        var efectivo = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.Efectivo);
        Assert.True(efectivo.Disponible);
    }

    [Fact]
    public async Task Simular_IncluirTransferencia_GeneraOpcionDisponible()
    {
        var resultado = await CreateCalculator().SimularAsync(DefaultRequest());

        var transferencia = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.Transferencia);
        Assert.True(transferencia.Disponible);
    }

    [Fact]
    public async Task Simular_Efectivo_NoGeneraCuotas()
    {
        var resultado = await CreateCalculator().SimularAsync(DefaultRequest());

        var efectivo = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.Efectivo);
        var plan = Assert.Single(efectivo.Planes);
        Assert.Equal(1, plan.CantidadCuotas);
    }

    [Fact]
    public async Task Simular_Transferencia_NoGeneraCuotas()
    {
        var resultado = await CreateCalculator().SimularAsync(DefaultRequest());

        var transferencia = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.Transferencia);
        var plan = Assert.Single(transferencia.Planes);
        Assert.Equal(1, plan.CantidadCuotas);
    }

    [Fact]
    public async Task Simular_TarjetaCredito_GeneraPlanesActivos()
    {
        var resultado = await CreateCalculator().SimularAsync(DefaultRequest());

        var tarjeta = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.TarjetaCredito);
        Assert.True(tarjeta.Disponible);
        Assert.Contains(tarjeta.Planes, p => p.CantidadCuotas == 3);
    }

    // H2-C1: tarjeta/debito/MercadoPago muestran el total truncado a pesos enteros (el que registra la venta);
    // Efectivo/Transferencia conservan los centavos.
    [Fact]
    public async Task Simular_Tarjeta_TruncaTotalAPesosYEfectivoTransferenciaConservanCentavos()
    {
        var precios = new Dictionary<int, ProductoPrecioVentaResultado?>
        {
            [1] = new ProductoPrecioVentaResultado
            {
                ProductoId = 1,
                Codigo = "P-1",
                Nombre = "Producto 1",
                PrecioVenta = 217_499.99m,
                FuentePrecio = FuentePrecioVigente.ProductoPrecioBase,
                StockActual = 10
            }
        };

        var resultado = await CreateCalculator(precios: precios).SimularAsync(DefaultRequest(cantidad: 1));

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.TarjetaCredito);
        Assert.Equal(239_249m, Assert.Single(credito.Planes, p => p.CantidadCuotas == 3).Total);      // 239.249,99 -> 239.249
        var debito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.TarjetaDebito);
        Assert.Equal(221_849m, Assert.Single(debito.Planes).Total);       // 221.849,99 -> 221.849
        var mp = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.MercadoPago);
        Assert.Equal(224_024m, Assert.Single(mp.Planes).Total);           // 224.024,99 -> 224.024
        var efectivo = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.Efectivo);
        Assert.Equal(206_624.99m, Assert.Single(efectivo.Planes).Total);  // -5%: conserva centavos
        var transferencia = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.Transferencia);
        Assert.Equal(217_499.99m, Assert.Single(transferencia.Planes).Total);
    }

    // P-02 (hallazgo de Codex): con CriterioFiscalV2 vigente el cotizador redondea la base a pesos ANTES del ajuste, igual que la venta
    // directa y la conversión: 217.499,99 -> base 217.500; Efectivo -5 % = 206.625,00 (V1: 206.624,99, ajuste sobre la base con centavos).
    [Fact]
    public async Task Simular_V2_RedondeaLaBaseAntesDelAjusteDelMedio()
    {
        var precios = new Dictionary<int, ProductoPrecioVentaResultado?>
        {
            [1] = new ProductoPrecioVentaResultado
            {
                ProductoId = 1, Codigo = "P-1", Nombre = "Producto 1", PrecioVenta = 217_499.99m,
                FuentePrecio = FuentePrecioVigente.ProductoPrecioBase, StockActual = 10
            }
        };

        using var _ = TheBuryProject.Helpers.CriterioFiscalRegistry.UsarParaPruebas(
            vigente: TheBuryProject.Helpers.CriterioFiscalRegistry.VersionDosRedondeoComercial);
        var resultado = await CreateCalculator(precios: precios).SimularAsync(DefaultRequest(cantidad: 1));

        Assert.Equal(217_500m, resultado.TotalBase);
        var efectivo = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.Efectivo);
        Assert.Equal(206_625m, Assert.Single(efectivo.Planes).Total);
        var transferencia = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.Transferencia);
        Assert.Equal(217_500m, Assert.Single(transferencia.Planes).Total);
    }

    [Fact]
    public async Task Simular_Tarjeta_UsaPlanesActivosAunquePermiteCuotasLegacyEsteApagado()
    {
        var resultado = await CreateCalculator(configuracion: ConfiguracionTarjetasConPlanesYFlagLegacyApagado())
            .SimularAsync(DefaultRequest());

        var tarjeta = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.TarjetaCredito);

        Assert.True(tarjeta.Disponible);
        Assert.Contains(tarjeta.Planes, p => p.Plan.Contains("Visa", StringComparison.OrdinalIgnoreCase) && p.CantidadCuotas == 6);
        Assert.Contains(tarjeta.Planes, p => p.Plan.Contains("Master", StringComparison.OrdinalIgnoreCase) && p.CantidadCuotas == 12);
    }

    [Fact]
    public async Task Simular_Tarjeta_NoMuestraCuotasInactivas()
    {
        var configuracion = DefaultConfiguracion();

        var resultado = await CreateCalculator(configuracion: configuracion).SimularAsync(DefaultRequest());

        var tarjeta = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.TarjetaCredito);
        Assert.DoesNotContain(tarjeta.Planes, p => p.CantidadCuotas == 6);
    }

    [Fact]
    public async Task Simular_Tarjeta_NoMuestraPlanInactivo()
    {
        var resultado = await CreateCalculator().SimularAsync(DefaultRequest(cuotas: new[] { 6 }));

        var tarjeta = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.TarjetaCredito);
        Assert.False(tarjeta.Disponible);
        Assert.Empty(tarjeta.Planes);
    }

    [Fact]
    public async Task Simular_Tarjeta_CalculaValorCuota()
    {
        var resultado = await CreateCalculator().SimularAsync(DefaultRequest(cuotas: new[] { 3 }));

        var tarjeta = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.TarjetaCredito);
        var plan = Assert.Single(tarjeta.Planes);
        Assert.Equal(220_000m, plan.Total);
        Assert.Equal(73_333.33m, plan.ValueOrDefaultCuota());
    }

    [Fact]
    public async Task Simular_Tarjeta_SinEtiquetaPropia_GeneraFormatoSingularPluralConMedioPuntos()
    {
        // Regresión (reporte del usuario, 2026-09-17): en producción los planes de tarjeta no
        // tienen Etiqueta propia (columna NULL en ConfiguracionPagoPlanes) — el calculator arma
        // el label. El formato viejo era "{tarjeta} - {cuotas} pago(s)"; el correcto es
        // "{tarjeta} · 1 pago" / "{tarjeta} · N cuotas", sin "pago(s)" ni guion medio.
        var resultado = await CreateCalculator(configuracion: ConfiguracionTarjetaSinEtiquetaPropia())
            .SimularAsync(DefaultRequest(cuotas: new[] { 1, 3 }));

        var tarjeta = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.TarjetaCredito);
        Assert.Contains(tarjeta.Planes, p => p.Plan == "Visa · 1 pago" && p.CantidadCuotas == 1);
        Assert.Contains(tarjeta.Planes, p => p.Plan == "Visa · 3 cuotas" && p.CantidadCuotas == 3);
        Assert.DoesNotContain(tarjeta.Planes, p => p.Plan.Contains("pago(s)"));
        Assert.DoesNotContain(tarjeta.Planes, p => p.Plan.Contains(" - "));
    }

    [Fact]
    public async Task Simular_TarjetaConfiguracionInactiva_DevuelveNoDisponible()
    {
        var resultado = await CreateCalculator().SimularAsync(DefaultRequest(tarjetaId: 999));

        var tarjeta = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.TarjetaCredito);
        Assert.False(tarjeta.Disponible);
        Assert.Contains("inactiva", tarjeta.MotivoNoDisponible, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Simular_MercadoPago_SiNoHayMapeo_DevuelveAdvertencia()
    {
        var configuracion = DefaultConfiguracion(includeMercadoPago: false);

        var resultado = await CreateCalculator(configuracion: configuracion).SimularAsync(DefaultRequest());

        Assert.DoesNotContain(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.MercadoPago);
        Assert.Contains(resultado.Advertencias, a => a == "Mercado Pago no está configurado.");
    }

    [Fact]
    public async Task Simular_CreditoPersonalSinCliente_DevuelveRequiereClienteOEvaluacion()
    {
        var creditoService = new FakeCreditoSimulacionVentaService();

        var resultado = await CreateCalculator(creditoService: creditoService).SimularAsync(DefaultRequest(clienteId: null));

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        Assert.False(credito.Disponible);
        Assert.Equal(CotizacionOpcionPagoEstado.RequiereCliente, credito.Estado);
        Assert.Equal(0, creditoService.CallCount);
    }

    [Fact]
    public async Task Simular_CreditoPersonalSinCliente_NoInvocaServiciosDeCreditoDefinitivo()
    {
        var creditoService = new FakeCreditoSimulacionVentaService();
        var restriccionService = new FakeProductoCreditoRestriccionService();

        var resultado = await CreateCalculator(
            creditoService: creditoService,
            restriccionService: restriccionService).SimularAsync(DefaultRequest(clienteId: null));

        Assert.True(resultado.Exitoso);
        Assert.Equal(0, creditoService.CallCount);
        Assert.Equal(0, restriccionService.CallCount);
        Assert.Contains(
            resultado.Advertencias,
            a => a.Contains("requiere cliente", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Simular_CreditoPersonal_NoCreaCreditoDefinitivo()
    {
        var resultado = await CreateCalculator().SimularAsync(DefaultRequest(clienteId: 44));

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        Assert.False(credito.Disponible);
        Assert.Equal(CotizacionOpcionPagoEstado.RequiereEvaluacion, credito.Estado);
    }

    [Fact]
    public async Task Simular_CreditoPersonalConCliente_SiNoPuedeEvaluar_DevuelveRequiereEvaluacion()
    {
        var creditoService = new FakeCreditoSimulacionVentaService
        {
            Resultado = CreditoSimulacionVentaResultado.Invalido("La tasa de interes de Credito Personal no esta configurada.")
        };

        var resultado = await CreateCalculator(
            creditoService: creditoService,
            configuracionPagoService: ConfiguracionCreditoPersonalDisponible(cuotasMaximas: 3))
            .SimularAsync(DefaultRequest(clienteId: 44));

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        Assert.False(credito.Disponible);
        Assert.Equal(CotizacionOpcionPagoEstado.RequiereEvaluacion, credito.Estado);
        Assert.Contains("evaluacion", credito.MotivoNoDisponible, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(3, creditoService.CallCount);
    }

    [Fact]
    public async Task Simular_CreditoPersonalConCliente_CuandoServicioCanonicoSimula_DevuelvePlanes()
    {
        var creditoService = new FakeCreditoSimulacionVentaService();

        var resultado = await CreateCalculator(
            creditoService: creditoService,
            configuracionPagoService: ConfiguracionCreditoPersonalDisponible())
            .SimularAsync(DefaultRequest(clienteId: 44, cuotas: new[] { 6 }));

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        Assert.True(credito.Disponible);
        Assert.Equal(CotizacionOpcionPagoEstado.Disponible, credito.Estado);
        var plan = Assert.Single(credito.Planes);
        Assert.Equal(6, plan.CantidadCuotas);
        Assert.Equal(5m, plan.TasaMensual);
        Assert.Equal("CreditoPersonalReadOnly", plan.TipoCalculo);
        Assert.Equal(1, creditoService.CallCount);
        Assert.Equal("Configuración global", credito.FuenteTasaDescripcion);
    }

    [Fact]
    public async Task Simular_CreditoPersonalConCliente_UnaCuota_UsaEtiquetaSingularSinParentesis()
    {
        // Regresión (reporte del usuario, 2026-09-17): "1 pago", nunca "1 cuota(s)"/"1 pago(s)".
        var resultado = await CreateCalculator(
            creditoService: new FakeCreditoSimulacionVentaService(),
            configuracionPagoService: ConfiguracionCreditoPersonalDisponible())
            .SimularAsync(DefaultRequest(clienteId: 44, cuotas: new[] { 1 }));

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        var plan = Assert.Single(credito.Planes);
        Assert.Equal("1 pago", plan.Plan);
    }

    [Fact]
    public async Task Simular_CreditoPersonalConCliente_ConPerfilPreferido_ExponeFuentePerfil()
    {
        var configuracionPagoService = new FakeConfiguracionPagoService
        {
            TasaGlobal = 5m,
            Parametros = new ParametrosCreditoCliente
            {
                TasaMensual = 5m,
                GastosAdministrativos = 0m,
                CuotasMinimas = 1,
                CuotasMaximas = 12,
                PerfilPreferidoId = 9,
                PerfilPreferidoNombre = "Preferencial"
            }
        };

        var resultado = await CreateCalculator(
            creditoService: new FakeCreditoSimulacionVentaService(),
            configuracionPagoService: configuracionPagoService)
            .SimularAsync(DefaultRequest(clienteId: 44, cuotas: new[] { 6 }));

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        Assert.Equal("Perfil de credito: Preferencial", credito.FuenteTasaDescripcion);
    }

    [Fact]
    public async Task Simular_CreditoPersonalConCliente_ConConfiguracionPersonalizada_ExponeFuenteCliente()
    {
        var configuracionPagoService = new FakeConfiguracionPagoService
        {
            TasaGlobal = 5m,
            Parametros = new ParametrosCreditoCliente
            {
                TasaMensual = 5m,
                GastosAdministrativos = 0m,
                CuotasMinimas = 1,
                CuotasMaximas = 12,
                TieneConfiguracionPersonalizada = true,
                PerfilPreferidoId = 9,
                PerfilPreferidoNombre = "Preferencial"
            }
        };

        var resultado = await CreateCalculator(
            creditoService: new FakeCreditoSimulacionVentaService(),
            configuracionPagoService: configuracionPagoService)
            .SimularAsync(DefaultRequest(clienteId: 44, cuotas: new[] { 6 }));

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        Assert.Equal("Configuracion personalizada del cliente", credito.FuenteTasaDescripcion);
    }

    [Fact]
    public async Task Simular_CreditoPersonal_ConTablaPorCuotas_UsaSoloCuotasActivasYDelegaResolucionAlServicioCanonico()
    {
        // ML8: el calculator ya no resuelve ninguna tasa por su cuenta (esGlobalPuro eliminado).
        // Sigue filtrando qué cantidades ofrecer desde los planes activos (UI-only), pero delega
        // 100% la resolución de tasa/fuente a CreditoSimulacionVentaService via ProductoIds/
        // ClienteId — la misma precedencia que usa Configurar Venta.
        var creditoService = new FakeCreditoSimulacionVentaService();

        var resultado = await CreateCalculator(
            creditoService: creditoService,
            configuracionPagoService: ConfiguracionCreditoPersonalDisponible(
                cuotasPorCantidad: new List<CuotaCreditoPersonalViewModel>
                {
                    new() { CantidadCuotas = 1, TasaMensual = 1m, Activo = true },
                    new() { CantidadCuotas = 5, TasaMensual = 10m, Activo = true },
                    new() { CantidadCuotas = 9, TasaMensual = 20m, Activo = false }
                }))
            .SimularAsync(DefaultRequest(clienteId: 44));

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        Assert.True(credito.Disponible);
        Assert.Equal(2, credito.Planes.Count);
        Assert.DoesNotContain(credito.Planes, p => p.CantidadCuotas == 9);

        Assert.Contains(creditoService.Requests, r => r.Cuotas == 1 && r.TasaMensual == null && r.ClienteId == 44 && r.ProductoIds!.Contains(1));
        Assert.Contains(creditoService.Requests, r => r.Cuotas == 5 && r.TasaMensual == null && r.ClienteId == 44 && r.ProductoIds!.Contains(1));
    }

    [Fact]
    public async Task Simular_CreditoPersonal_AnticipoCero_EsValido()
    {
        var resultado = await CreateCalculator(
            creditoService: new FakeCreditoSimulacionVentaService(),
            configuracionPagoService: ConfiguracionCreditoPersonalDisponible())
            .SimularAsync(DefaultRequest(clienteId: 44, cuotas: new[] { 6 }, anticipo: 0m));

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        Assert.True(credito.Disponible);
    }

    [Fact]
    public async Task Simular_CreditoPersonal_AnticipoIgualAlTotal_EsValido()
    {
        var creditoService = new FakeCreditoSimulacionVentaService();

        var resultado = await CreateCalculator(
            creditoService: creditoService,
            configuracionPagoService: ConfiguracionCreditoPersonalDisponible())
            .SimularAsync(DefaultRequest(clienteId: 44, cuotas: new[] { 6 }, anticipo: 200_000m)); // 2 x 100_000

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        Assert.True(credito.Disponible);
        Assert.Contains(creditoService.Requests, r => r.Anticipo == 200_000m);
    }

    [Fact]
    public async Task Simular_CreditoPersonal_AnticipoMayorAlTotal_DevuelveAnticipoInvalido()
    {
        var creditoService = new FakeCreditoSimulacionVentaService();

        var resultado = await CreateCalculator(
            creditoService: creditoService,
            configuracionPagoService: ConfiguracionCreditoPersonalDisponible())
            .SimularAsync(DefaultRequest(clienteId: 44, cuotas: new[] { 6 }, anticipo: 200_000.01m));

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        Assert.False(credito.Disponible);
        Assert.Equal(CotizacionOpcionPagoEstado.AnticipoInvalido, credito.Estado);
        Assert.Contains("no puede superar", credito.MotivoNoDisponible, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, creditoService.CallCount);
    }

    [Fact]
    public async Task Simular_CreditoPersonal_AnticipoNegativo_DevuelveAnticipoInvalido()
    {
        var resultado = await CreateCalculator(
            configuracionPagoService: ConfiguracionCreditoPersonalDisponible())
            .SimularAsync(DefaultRequest(clienteId: 44, cuotas: new[] { 6 }, anticipo: -1m));

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        Assert.False(credito.Disponible);
        Assert.Equal(CotizacionOpcionPagoEstado.AnticipoInvalido, credito.Estado);
    }

    [Fact]
    public async Task Simular_CreditoPersonal_ExponeDesgloseCompletoDelPlanCanonico()
    {
        // El calculator no calcula nada: expone tal cual lo que devuelve el servicio canonico
        // (saldo, recargo, total financiado, vector de cuotas, fuente), sin reconstruirlo.
        var plan = new CreditoSimulacionVentaJson
        {
            totalVenta = 200_000m,
            anticipo = 20_000m,
            montoFinanciado = 180_000m,
            cuotaEstimada = 19_800m,
            tasaAplicada = 10m,
            interesTotal = 18_000m,
            totalAPagar = 198_000m,
            gastosAdministrativos = 0m,
            totalPlan = 198_000m,
            fechaPrimerPago = "2026-08-15",
            fuentePorcentaje = "Producto",
            cuotas = new[]
            {
                new CreditoSimulacionCuotaJson { numeroCuota = 1, capital = 90_000m, interes = 9_000m, total = 99_000m },
                new CreditoSimulacionCuotaJson { numeroCuota = 2, capital = 90_000m, interes = 9_000m, total = 99_000m }
            },
            // CSR-ML6: metadata del plan (qué cuotas se marcaron sin recargo) — el calculator debe
            // propagarla tal cual, no reinterpretarla. No hace falta que sea consistente con los
            // importes de arriba: este test sólo verifica el pass-through del campo.
            cuotasSinRecargo = new[] { 1 }
        };
        var creditoService = new FakeCreditoSimulacionVentaService
        {
            Resultado = CreditoSimulacionVentaResultado.Valido(plan)
        };

        var resultado = await CreateCalculator(
            creditoService: creditoService,
            configuracionPagoService: ConfiguracionCreditoPersonalDisponible())
            .SimularAsync(DefaultRequest(clienteId: 44, cuotas: new[] { 6 }, anticipo: 20_000m));

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        var planResultado = Assert.Single(credito.Planes);

        Assert.Equal(20_000m, planResultado.Anticipo);
        Assert.Equal(180_000m, planResultado.SaldoAFinanciar);
        Assert.Equal(198_000m, planResultado.TotalFinanciado);
        Assert.Equal(198_000m, planResultado.Total); // totalAPagar, NO totalPlan (bug ML7 corregido acá tambien)
        Assert.Equal("Producto", planResultado.FuentePorcentaje);
        Assert.Equal(2, planResultado.Cuotas.Count);
        Assert.Equal(99_000m, planResultado.UltimaCuota);
        Assert.Equal(planResultado.TotalFinanciado, planResultado.Cuotas.Sum(c => c.Total));
        // CSR-ML6: metadata del plan propagada tal cual, no reinterpretada desde Cuotas[].Interes.
        Assert.Equal(new[] { 1 }, planResultado.CuotasSinRecargo);
    }

    [Fact]
    public async Task Simular_CreditoPersonal_ProductoBloqueado_DevuelveBloqueadoPorProducto()
    {
        var creditoService = new FakeCreditoSimulacionVentaService();

        var resultado = await CreateCalculator(
            creditoService: creditoService,
            configuracionPagoService: ConfiguracionCreditoPersonalDisponible(),
            restriccionService: new FakeProductoCreditoRestriccionService
            {
                Resultado = new ProductoCreditoRestriccionResultado
                {
                    Permitido = false,
                    ProductoIdsBloqueantes = new[] { 1 }
                }
            }).SimularAsync(DefaultRequest(clienteId: 44));

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        Assert.False(credito.Disponible);
        Assert.Equal(CotizacionOpcionPagoEstado.BloqueadoPorProducto, credito.Estado);
        Assert.Equal(0, creditoService.CallCount);
    }

    [Fact]
    public async Task Simular_CreditoPersonal_RespetaMaxCuotasProducto()
    {
        var resultado = await CreateCalculator(
            configuracionPagoService: ConfiguracionCreditoPersonalDisponible(),
            restriccionService: new FakeProductoCreditoRestriccionService
            {
                Resultado = new ProductoCreditoRestriccionResultado
                {
                    MaxCuotasCredito = 6,
                    ProductoIdsRestrictivos = new[] { 1 }
                }
            }).SimularAsync(DefaultRequest(clienteId: 44));

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        Assert.True(credito.Disponible);
        Assert.DoesNotContain(credito.Planes, p => p.CantidadCuotas > 6);
        Assert.Contains(credito.Planes, p => p.CantidadCuotas == 6);
    }

    [Fact]
    public async Task Simular_CreditoPersonal_MultiplesProductos_UsaRestriccionMasBaja()
    {
        var precios = DefaultPrecios();
        precios[2] = new ProductoPrecioVentaResultado
        {
            ProductoId = 2,
            Codigo = "P-2",
            Nombre = "Producto 2",
            PrecioVenta = 50_000m,
            FuentePrecio = FuentePrecioVigente.ProductoPrecioBase,
            StockActual = 5
        };
        var request = DefaultRequest(clienteId: 44);
        request.Productos.Add(new CotizacionProductoRequest { ProductoId = 2, Cantidad = 1 });

        var resultado = await CreateCalculator(
            precios: precios,
            configuracionPagoService: ConfiguracionCreditoPersonalDisponible(),
            restriccionService: new FakeProductoCreditoRestriccionService
            {
                Resultado = new ProductoCreditoRestriccionResultado
                {
                    MaxCuotasCredito = 3,
                    ProductoIdsRestrictivos = new[] { 2 }
                }
            }).SimularAsync(request);

        var credito = Assert.Single(resultado.OpcionesPago, o => o.MedioPago == CotizacionMedioPagoTipo.CreditoPersonal);
        Assert.True(credito.Disponible);
        Assert.DoesNotContain(credito.Planes, p => p.CantidadCuotas > 3);
        Assert.Contains(resultado.Advertencias, a => a.Contains("hasta 3 cuotas", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Simular_NoCreaVenta_NoTocaStock_NoRegistraCaja()
    {
        var productoService = new FakeProductoService(DefaultPrecios());
        var configuracionService = new FakeConfiguracionPagoGlobalQueryService(DefaultConfiguracion());
        var creditoService = new FakeCreditoSimulacionVentaService();
        var restriccionService = new FakeProductoCreditoRestriccionService();
        var calculator = new CotizacionPagoCalculator(
            productoService,
            configuracionService,
            creditoService,
            restriccionService,
            new FakeConfiguracionPagoService(),
            new FakeServicioVentaPrecioService(),
            new FakeProductoUnidadService());

        var resultado = await calculator.SimularAsync(DefaultRequest());

        Assert.True(resultado.Exitoso);
        Assert.Equal(1, productoService.ConsultasPrecio);
        Assert.Equal(1, configuracionService.ConsultasConfiguracion);
        Assert.Equal(0, creditoService.CallCount);
        Assert.Equal(0, restriccionService.CallCount);
    }

    private static CotizacionPagoCalculator CreateCalculator(
        Dictionary<int, ProductoPrecioVentaResultado?>? precios = null,
        ConfiguracionPagoGlobalResultado? configuracion = null,
        FakeCreditoSimulacionVentaService? creditoService = null,
        FakeProductoCreditoRestriccionService? restriccionService = null,
        FakeConfiguracionPagoService? configuracionPagoService = null,
        FakeServicioVentaPrecioService? preciosServicios = null) =>
        new(
            new FakeProductoService(precios ?? DefaultPrecios()),
            new FakeConfiguracionPagoGlobalQueryService(configuracion ?? DefaultConfiguracion()),
            creditoService ?? new FakeCreditoSimulacionVentaService(),
            restriccionService ?? new FakeProductoCreditoRestriccionService(),
            configuracionPagoService ?? new FakeConfiguracionPagoService(),
            preciosServicios ?? new FakeServicioVentaPrecioService(),
            new FakeProductoUnidadService());

    // Micro-lote 4: la disponibilidad de cantidades sale SOLO de los planes globales activos. En
    // produccion la configuracion siempre los tiene; el default cubre 1..12 (tasa null = heredar la
    // global) para que los casos que ejercen tasa/cap/perfil tengan cuotas y no sean rechazados.
    private static List<CuotaCreditoPersonalViewModel> PlanesGlobalesPorDefecto() =>
        Enumerable.Range(1, 12)
            .Select(n => new CuotaCreditoPersonalViewModel { CantidadCuotas = n, TasaMensual = null, Activo = true })
            .ToList();

    private static FakeConfiguracionPagoService ConfiguracionCreditoPersonalDisponible(
        int cuotasMinimas = 1,
        int cuotasMaximas = 12,
        List<CuotaCreditoPersonalViewModel>? cuotasPorCantidad = null) =>
        new()
        {
            TasaGlobal = 5m,
            Parametros = new ParametrosCreditoCliente
            {
                TasaMensual = 5m,
                GastosAdministrativos = 0m,
                CuotasMinimas = cuotasMinimas,
                CuotasMaximas = cuotasMaximas
            },
            CuotasCreditoPersonal = cuotasPorCantidad ?? PlanesGlobalesPorDefecto()
        };

    private static CotizacionSimulacionRequest DefaultRequest(
        int cantidad = 2,
        int? clienteId = null,
        int? tarjetaId = null,
        int[]? cuotas = null,
        decimal? anticipo = null) =>
        new()
        {
            ClienteId = clienteId,
            ConfiguracionTarjetaId = tarjetaId,
            CuotasSolicitadas = cuotas,
            Anticipo = anticipo,
            Productos =
            {
                new CotizacionProductoRequest
                {
                    ProductoId = 1,
                    Cantidad = cantidad
                }
            }
        };

    private static Dictionary<int, ProductoPrecioVentaResultado?> DefaultPrecios() =>
        new()
        {
            [1] = new ProductoPrecioVentaResultado
            {
                ProductoId = 1,
                Codigo = "P-1",
                Nombre = "Producto 1",
                PrecioVenta = 100_000m,
                FuentePrecio = FuentePrecioVigente.ProductoPrecioBase,
                StockActual = 10
            }
        };

    private static ConfiguracionPagoGlobalResultado DefaultConfiguracion(
        bool includeMercadoPago = true,
        bool includeCreditoPersonal = false)
    {
        var medios = new List<MedioPagoGlobalDto>
        {
            new()
            {
                Id = 1,
                TipoPago = TipoPago.Efectivo,
                NombreVisible = "Efectivo",
                Activo = true,
                Planes = new List<PlanPagoGlobalConfiguradoDto>
                {
                    Plan(1, 1, TipoPago.Efectivo, cuotas: 1, ajuste: -5m, etiqueta: "Efectivo")
                }
            },
            new()
            {
                Id = 2,
                TipoPago = TipoPago.Transferencia,
                NombreVisible = "Transferencia",
                Activo = true,
                Planes = new List<PlanPagoGlobalConfiguradoDto>
                {
                    Plan(2, 2, TipoPago.Transferencia, cuotas: 1, ajuste: 0m, etiqueta: "Transferencia")
                }
            },
            new()
            {
                Id = 3,
                TipoPago = TipoPago.TarjetaCredito,
                NombreVisible = "Tarjeta credito",
                Activo = true,
                Tarjetas = new List<TarjetaPagoGlobalDto>
                {
                    new()
                    {
                        Id = 10,
                        ConfiguracionPagoId = 3,
                        Nombre = "Visa",
                        TipoTarjeta = TipoTarjeta.Credito,
                        Activa = true,
                        PermiteCuotas = true,
                        CantidadMaximaCuotas = 12
                    }
                },
                Planes = new List<PlanPagoGlobalConfiguradoDto>
                {
                    Plan(3, 3, TipoPago.TarjetaCredito, cuotas: 1, ajuste: 0m, etiqueta: "1 pago", tarjetaId: 10),
                    Plan(4, 3, TipoPago.TarjetaCredito, cuotas: 3, ajuste: 10m, etiqueta: "3 cuotas", tarjetaId: 10)
                }
            },
            new()
            {
                Id = 4,
                TipoPago = TipoPago.TarjetaDebito,
                NombreVisible = "Tarjeta debito",
                Activo = true,
                Tarjetas = new List<TarjetaPagoGlobalDto>
                {
                    new()
                    {
                        Id = 20,
                        ConfiguracionPagoId = 4,
                        Nombre = "Visa Debito",
                        TipoTarjeta = TipoTarjeta.Debito,
                        Activa = true,
                        PermiteCuotas = false
                    }
                },
                Planes = new List<PlanPagoGlobalConfiguradoDto>
                {
                    Plan(5, 4, TipoPago.TarjetaDebito, cuotas: 1, ajuste: 2m, etiqueta: "Debito", tarjetaId: 20)
                }
            }
        };

        if (includeMercadoPago)
        {
            medios.Add(new MedioPagoGlobalDto
            {
                Id = 5,
                TipoPago = TipoPago.MercadoPago,
                NombreVisible = "MercadoPago",
                Activo = true,
                Planes = new List<PlanPagoGlobalConfiguradoDto>
                {
                    Plan(6, 5, TipoPago.MercadoPago, cuotas: 1, ajuste: 3m, etiqueta: "MercadoPago")
                }
            });
        }

        if (includeCreditoPersonal)
        {
            medios.Add(new MedioPagoGlobalDto
            {
                Id = 6,
                TipoPago = TipoPago.CreditoPersonal,
                NombreVisible = "Credito personal",
                Activo = true,
                Planes = new List<PlanPagoGlobalConfiguradoDto>
                {
                    Plan(7, 6, TipoPago.CreditoPersonal, cuotas: 3, ajuste: 0m, etiqueta: "3 cuotas"),
                    Plan(8, 6, TipoPago.CreditoPersonal, cuotas: 6, ajuste: 0m, etiqueta: "6 cuotas"),
                    Plan(9, 6, TipoPago.CreditoPersonal, cuotas: 12, ajuste: 0m, etiqueta: "12 cuotas")
                }
            });
        }

        return new ConfiguracionPagoGlobalResultado { Medios = medios };
    }

    private static ConfiguracionPagoGlobalResultado ConfiguracionTarjetasConPlanesYFlagLegacyApagado() =>
        new()
        {
            Medios = new List<MedioPagoGlobalDto>
            {
                new()
                {
                    Id = 3,
                    TipoPago = TipoPago.TarjetaCredito,
                    NombreVisible = "Tarjeta credito",
                    Activo = true,
                    Tarjetas = new List<TarjetaPagoGlobalDto>
                    {
                        new()
                        {
                            Id = 10,
                            ConfiguracionPagoId = 3,
                            Nombre = "Visa",
                            TipoTarjeta = TipoTarjeta.Credito,
                            Activa = true,
                            PermiteCuotas = false
                        },
                        new()
                        {
                            Id = 20,
                            ConfiguracionPagoId = 3,
                            Nombre = "Master",
                            TipoTarjeta = TipoTarjeta.Credito,
                            Activa = true,
                            PermiteCuotas = false
                        }
                    },
                    Planes = new List<PlanPagoGlobalConfiguradoDto>
                    {
                        Plan(10, 3, TipoPago.TarjetaCredito, cuotas: 1, ajuste: 0m, etiqueta: "1 pago", tarjetaId: 10),
                        Plan(11, 3, TipoPago.TarjetaCredito, cuotas: 6, ajuste: 10m, etiqueta: "6 cuotas", tarjetaId: 10),
                        Plan(20, 3, TipoPago.TarjetaCredito, cuotas: 1, ajuste: 0m, etiqueta: "1 pago", tarjetaId: 20),
                        Plan(21, 3, TipoPago.TarjetaCredito, cuotas: 12, ajuste: 25m, etiqueta: "12 cuotas", tarjetaId: 20)
                    }
                }
            }
        };

    private static ConfiguracionPagoGlobalResultado ConfiguracionTarjetaSinEtiquetaPropia() =>
        new()
        {
            Medios = new List<MedioPagoGlobalDto>
            {
                new()
                {
                    Id = 3,
                    TipoPago = TipoPago.TarjetaCredito,
                    NombreVisible = "Tarjeta credito",
                    Activo = true,
                    Tarjetas = new List<TarjetaPagoGlobalDto>
                    {
                        new()
                        {
                            Id = 10,
                            ConfiguracionPagoId = 3,
                            Nombre = "Visa",
                            TipoTarjeta = TipoTarjeta.Credito,
                            Activa = true,
                            PermiteCuotas = true,
                            CantidadMaximaCuotas = 12
                        }
                    },
                    Planes = new List<PlanPagoGlobalConfiguradoDto>
                    {
                        Plan(3, 3, TipoPago.TarjetaCredito, cuotas: 1, ajuste: 0m, etiqueta: null, tarjetaId: 10),
                        Plan(4, 3, TipoPago.TarjetaCredito, cuotas: 3, ajuste: 10m, etiqueta: null, tarjetaId: 10)
                    }
                }
            }
        };

    private static PlanPagoGlobalConfiguradoDto Plan(
        int id,
        int medioId,
        TipoPago tipoPago,
        int cuotas,
        decimal ajuste,
        string? etiqueta,
        int? tarjetaId = null) =>
        new()
        {
            Id = id,
            ConfiguracionPagoId = medioId,
            ConfiguracionTarjetaId = tarjetaId,
            TipoPago = tipoPago,
            CantidadCuotas = cuotas,
            Activo = true,
            AjustePorcentaje = ajuste,
            Etiqueta = etiqueta,
            Orden = id
        };

    private sealed class FakeConfiguracionPagoGlobalQueryService : IConfiguracionPagoGlobalQueryService
    {
        private readonly ConfiguracionPagoGlobalResultado _resultado;

        public FakeConfiguracionPagoGlobalQueryService(ConfiguracionPagoGlobalResultado resultado)
        {
            _resultado = resultado;
        }

        public int ConsultasConfiguracion { get; private set; }

        public Task<ConfiguracionPagoGlobalResultado> ObtenerActivaParaVentaAsync(
            CancellationToken cancellationToken = default)
        {
            ConsultasConfiguracion++;
            return Task.FromResult(_resultado);
        }
    }

    private sealed class FakeProductoService : IProductoService
    {
        private readonly Dictionary<int, ProductoPrecioVentaResultado?> _precios;

        public FakeProductoService(Dictionary<int, ProductoPrecioVentaResultado?> precios)
        {
            _precios = precios;
        }

        public int ConsultasPrecio { get; private set; }

        public Task<ProductoPrecioVentaResultado?> ObtenerPrecioVigenteParaVentaAsync(int productoId)
        {
            ConsultasPrecio++;
            return Task.FromResult(_precios.GetValueOrDefault(productoId));
        }

        public Task<IEnumerable<Producto>> GetAllAsync() => throw new NotSupportedException();
        public Task<Producto?> GetByIdAsync(int id) => throw new NotSupportedException();
        public Task<Producto?> GetByIdParaHistorialAsync(int id) => throw new NotSupportedException();
        public Task<IEnumerable<Producto>> GetByCategoriaAsync(int categoriaId) => throw new NotSupportedException();
        public Task<IEnumerable<Producto>> GetByMarcaAsync(int marcaId) => throw new NotSupportedException();
        public Task<IEnumerable<Producto>> GetProductosConStockBajoAsync() => throw new NotSupportedException();
        public Task<Producto> CreateAsync(Producto producto) => throw new NotSupportedException();
        public Task<Producto> UpdateAsync(Producto producto) => throw new NotSupportedException();
        public Task<bool> DeleteAsync(int id) => throw new NotSupportedException();
        public Task ResolverIvaVentaAsync(Producto producto) => throw new NotSupportedException();
        public Task<IEnumerable<Producto>> SearchAsync(string? searchTerm = null, int? categoriaId = null, int? marcaId = null, bool stockBajo = false, bool soloActivos = false, string? orderBy = null, string? orderDirection = "asc") => throw new NotSupportedException();
        public Task<List<int>> SearchIdsAsync(string? searchTerm = null, int? categoriaId = null, int? marcaId = null, bool stockBajo = false, bool soloActivos = false) => throw new NotSupportedException();
        public Task<IEnumerable<ProductoVentaDto>> BuscarParaVentaAsync(string term, int take = 20, int? categoriaId = null, int? marcaId = null, bool soloConStock = true, decimal? precioMin = null, decimal? precioMax = null) => throw new NotSupportedException();
        public Task<Producto> ActualizarStockAsync(int id, decimal cantidad) => throw new NotSupportedException();
        public Task<Producto> ActualizarComisionAsync(int id, decimal porcentaje) => throw new NotSupportedException();
        public Task<bool> ToggleDestacadoAsync(int id) => throw new NotSupportedException();
        public Task CambiarTrazabilidadIndividualAsync(int productoId, bool requiereTrazabilidad) => throw new NotSupportedException();
        public Task<bool> ExistsCodigoAsync(string codigo, int? excludeId = null) => throw new NotSupportedException();
    }

    // Ninguno de los tests de este archivo ejercita ProductoUnidadId: ObtenerPorIdAsync nunca se
    // invoca (el calculador sólo lo llama cuando el request trae una unidad elegida).
    private sealed class FakeProductoUnidadService : IProductoUnidadService
    {
        public Task<ProductoUnidad> CrearUnidadAsync(int productoId, string? numeroSerie = null, string? ubicacionActual = null, string? observaciones = null, string? usuario = null) => throw new NotSupportedException();
        public Task<IReadOnlyList<ProductoUnidad>> CrearUnidadesAsync(int productoId, IReadOnlyCollection<string?> numerosSerie, string? ubicacionActual = null, string? observaciones = null, string? usuario = null) => throw new NotSupportedException();
        public Task<IEnumerable<ProductoUnidad>> ObtenerPorProductoAsync(int productoId) => throw new NotSupportedException();
        public Task<ProductoUnidadConciliacionReadModel> ObtenerConciliacionPorProductoAsync(int productoId) => throw new NotSupportedException();
        public Task<decimal> ConciliarStockConUnidadesAsync(int productoId, bool haciaArriba, string motivo, string? usuario = null) => throw new NotSupportedException();
        public Task<IEnumerable<ProductoUnidad>> ObtenerPorProductoFiltradoAsync(int productoId, ProductoUnidadFiltros filtros) => throw new NotSupportedException();
        public Task<ProductoUnidad?> ObtenerPorIdAsync(int productoUnidadId) => Task.FromResult<ProductoUnidad?>(null);
        public Task<IEnumerable<ProductoUnidad>> ObtenerDisponiblesPorProductoAsync(int productoId) => throw new NotSupportedException();
        public Task<IEnumerable<ProductoUnidadMovimiento>> ObtenerHistorialAsync(int productoUnidadId) => throw new NotSupportedException();
        public Task<ProductoUnidad> MarcarVendidaAsync(int productoUnidadId, int ventaDetalleId, int? clienteId = null, string? usuario = null) => throw new NotSupportedException();
        public Task<ProductoUnidad> MarcarFaltanteAsync(int productoUnidadId, string motivo, string? usuario = null) => throw new NotSupportedException();
        public Task<ProductoUnidad> MarcarBajaAsync(int productoUnidadId, string motivo, string? usuario = null) => throw new NotSupportedException();
        public Task<ProductoUnidad> ReintegrarAStockAsync(int productoUnidadId, string motivo, string? usuario = null) => throw new NotSupportedException();
        public Task<ProductoUnidad> RevertirVentaAsync(int productoUnidadId, string motivo, string? usuario = null, string? origenReferencia = null) => throw new NotSupportedException();
        public Task<ProductoUnidad> MarcarDevueltaAsync(int productoUnidadId, string motivo, string? usuario = null) => throw new NotSupportedException();
        public Task<ProductoUnidad> FinalizarReparacionAsync(int productoUnidadId, EstadoUnidad estadoDestino, string motivo, string? usuario = null) => throw new NotSupportedException();
        public Task<ProductoUnidadesGlobalResultado> BuscarUnidadesGlobalAsync(ProductoUnidadesGlobalFiltros filtros) => throw new NotSupportedException();
    }

    private sealed class FakeCreditoSimulacionVentaService : ICreditoSimulacionVentaService
    {
        public CreditoSimulacionVentaResultado Resultado { get; init; } =
            CreditoSimulacionVentaResultado.Valido(new CreditoSimulacionVentaJson
            {
                montoFinanciado = 200_000m,
                cuotaEstimada = 40_000m,
                tasaAplicada = 5m,
                interesTotal = 40_000m,
                totalAPagar = 240_000m,
                gastosAdministrativos = 0m,
                totalPlan = 240_000m,
                fechaPrimerPago = "2026-06-15",
                semaforoEstado = "verde",
                semaforoMensaje = "Condiciones preliminares saludables."
            });

        public int CallCount { get; private set; }
        public List<CreditoSimulacionVentaRequest> Requests { get; } = new();

        public Task<CreditoSimulacionVentaResultado> SimularAsync(
            CreditoSimulacionVentaRequest request,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            Requests.Add(request);
            return Task.FromResult(Resultado);
        }
    }

    private sealed class FakeProductoCreditoRestriccionService : IProductoCreditoRestriccionService
    {
        public ProductoCreditoRestriccionResultado Resultado { get; init; } = new();
        public int CallCount { get; private set; }
        public List<int[]> Requests { get; } = new();

        public Task<ProductoCreditoRestriccionResultado> ResolverAsync(
            IEnumerable<int> productoIds,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            Requests.Add(productoIds.ToArray());
            return Task.FromResult(Resultado);
        }
    }

    private sealed class FakeConfiguracionPagoService : IConfiguracionPagoService
    {
        public decimal? TasaGlobal { get; init; }
        public ParametrosCreditoCliente Parametros { get; init; } = new()
        {
            TasaMensual = 5m,
            GastosAdministrativos = 0m,
            CuotasMinimas = 1,
            CuotasMaximas = 12
        };

        public Task<decimal?> ObtenerTasaInteresMensualCreditoPersonalAsync() => Task.FromResult(TasaGlobal);

        public Task<ParametrosCreditoCliente> ObtenerParametrosCreditoClienteAsync(int clienteId, decimal tasaGlobal) =>
            Task.FromResult(Parametros);

        public Task<List<ConfiguracionPagoViewModel>> GetAllAsync() => throw new NotSupportedException();
        public Task<ConfiguracionPagoViewModel?> GetByIdAsync(int id) => throw new NotSupportedException();
        public Task<ConfiguracionPagoViewModel?> GetByTipoPagoAsync(TipoPago tipoPago) => throw new NotSupportedException();
        public Task<ConfiguracionPagoViewModel> CreateAsync(ConfiguracionPagoViewModel viewModel) => throw new NotSupportedException();
        public Task<ConfiguracionPagoViewModel?> UpdateAsync(int id, ConfiguracionPagoViewModel viewModel) => throw new NotSupportedException();
        public Task<bool> DeleteAsync(int id) => throw new NotSupportedException();
        public Task<List<ConfiguracionTarjetaViewModel>> GetTarjetasActivasAsync() => throw new NotSupportedException();
        public Task<List<TarjetaActivaVentaResultado>> GetTarjetasActivasParaVentaAsync() => throw new NotSupportedException();
        public Task<ConfiguracionTarjetaViewModel?> GetTarjetaByIdAsync(int id) => throw new NotSupportedException();
        public Task<bool> ValidarDescuento(TipoPago tipoPago, decimal descuento) => throw new NotSupportedException();
        public Task<decimal> CalcularRecargo(TipoPago tipoPago, decimal monto) => throw new NotSupportedException();
        public Task<List<PerfilCreditoViewModel>> GetPerfilesCreditoAsync() => throw new NotSupportedException();
        public Task<List<PerfilCreditoViewModel>> GetPerfilesCreditoActivosAsync() => throw new NotSupportedException();
        public Task GuardarCreditoPersonalAsync(CreditoPersonalConfigViewModel config) => throw new NotSupportedException();

        public Task<(int Min, int Max, string Descripcion, string? PerfilNombre)> ResolverRangoCuotasAsync(
            MetodoCalculoCredito metodo, int? perfilId, int? clienteId) => throw new NotSupportedException();

        public Task<MaxCuotasSinInteresResultado?> ObtenerMaxCuotasSinInteresEfectivoAsync(
            int tarjetaId, IEnumerable<int> productoIds) => throw new NotSupportedException();

        public Task<List<MontoPorPuntajeCreditoViewModel>> GetMontosPorPuntajeAsync() => throw new NotSupportedException();

        public Task<(bool Ok, List<string> Errores)> GuardarMontosPorPuntajeAsync(
            List<MontoPorPuntajeCreditoViewModel> items, string usuario) => throw new NotSupportedException();

        // Micro-lote 4: por defecto hay planes globales activos (1..12). Los tests que necesitan
        // "sin planes" o un set puntual lo sobrescriben.
        public List<CuotaCreditoPersonalViewModel> CuotasCreditoPersonal { get; init; } = PlanesGlobalesPorDefecto();

        public Task<List<CuotaCreditoPersonalViewModel>> GetCuotasCreditoPersonalAsync() => Task.FromResult(CuotasCreditoPersonal);

        public Task<List<CuotaCreditoPersonalViewModel>> GetCuotasCreditoPersonalActivasAsync() =>
            Task.FromResult(CuotasCreditoPersonal.Where(c => c.Activo).ToList());

        public async Task<PlanesCreditoPersonalResultado> ResolverPlanesCreditoPersonalAsync(IEnumerable<int> productoIds) =>
            PlanesCreditoPersonalStub.DesdeGlobales(await GetCuotasCreditoPersonalActivasAsync(), TasaGlobal);

        public Task<(bool Ok, List<string> Errores)> GuardarCuotasCreditoPersonalAsync(
            List<CuotaCreditoPersonalViewModel> items, string usuario) => throw new NotSupportedException();
    }
}

internal static class CotizacionPlanPagoResultadoTestExtensions
{
    public static decimal ValueOrDefaultCuota(this CotizacionPlanPagoResultado plan) =>
        plan.ValorCuota.GetValueOrDefault();
}
