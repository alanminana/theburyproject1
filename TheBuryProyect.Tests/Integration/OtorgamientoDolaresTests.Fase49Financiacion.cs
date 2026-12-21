using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Services.Validators;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;
using TheBuryProject.ViewModels.Requests;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.9 (D49-P1): financiación de una venta pactada en dólares con el motor de créditos existente. El anticipo (pesos o dólares billete) se
/// convierte UNA vez a la cotización del pacto; el capital en US$ es el total pactado menos ese anticipo y nunca se reconvierte; cada moneda
/// cierra por su lado; las modalidades existentes (cuotas fijas en pesos, cuotas en dólares) no cambian; la factura queda en pesos con la
/// cotización del pacto (criterio provisorio de laboratorio).
/// </summary>
public sealed partial class OtorgamientoDolaresTests
{
    private VentaService VentasPacto()
    {
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        var creditoDisponible = new CreditoDisponibleService(_ctx, NullLogger<CreditoDisponibleService>.Instance, _cotizaciones);
        var garante = new GaranteService(_ctx, NullLogger<GaranteService>.Instance);
        var aptitud = new ClienteAptitudService(_ctx, NullLogger<ClienteAptitudService>.Instance, creditoDisponible, garante);
        var validacion = new ValidacionVentaService(_ctx, aptitud, new FakeSituacionCrediticiaBcraService(), NullLogger<ValidacionVentaService>.Instance);
        return new VentaService(
            _ctx, mapper, NullLogger<VentaService>.Instance,
            new StubAlertaStock(), new StubMovimientoStock(), new FinancialCalculationService(), new VentaValidator(),
            new VentaNumberGenerator(_ctx, NullLogger<VentaNumberGenerator>.Instance),
            new PrecioVigenteResolver(_ctx), _usuario, validacion, _caja, creditoDisponible,
            new StubContratoVentaCreditoService(), new StubConfiguracionPagoServiceVenta(),
            compuertaDolares: _compuerta, cotizacionesDolares: _cotizaciones, habilitacionDolares: _habilitacion, cajaDolares: CajaDolares(), criteriosDolares: new TheBuryProject.Tests.Helpers.CriteriosDolaresDePrueba());
    }

    /// <summary>Registros de cotización para las FK del pacto (la cotización vigente la decide el doble <see cref="CotizacionControlada"/>).</summary>
    private async Task SembrarRegistrosCotizacionAsync()
    {
        for (var id = 1; id <= 6; id++)
        {
            if (await _ctx.CotizacionesDolar.AnyAsync(c => c.Id == id)) continue;
            _ctx.CotizacionesDolar.Add(new DolarCotizacion
            {
                Id = id, Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
                Compra = Cotizacion, Venta = Cotizacion + 40m, FechaDatoUtc = DateTime.UtcNow, RegistradaUtc = DateTime.UtcNow, UltimaVerificacionUtc = DateTime.UtcNow
            });
        }
        await _ctx.SaveChangesAsync();
        _ctx.ChangeTracker.Clear();
    }

    /// <summary>Venta a crédito pactada en USD por el camino real (CreateAsync), con su crédito PendienteConfiguracion.</summary>
    private async Task<(int VentaId, int CreditoId, decimal Total, decimal TotalUsd, decimal Q)> NuevaVentaPactadaAsync(int cantidad = 3)
    {
        await SembrarAsync();
        await SembrarRegistrosCotizacionAsync();
        _caja.AsentarAnticipos = true;
        var creada = await VentasPacto().CreateAsync(new VentaViewModel
        {
            ClienteId = _cliente.Id, FechaVenta = DateTime.UtcNow, Estado = EstadoVenta.Cotizacion, TipoPago = TipoPago.CreditoPersonal,
            MonedaComercial = CodigoMoneda.USD, CotizacionPactoMostradaId = _cotizaciones.Actual!.Id,
            Detalles = [new() { ProductoId = _producto.Id, Cantidad = cantidad, PrecioUnitario = 1_000m, Subtotal = 1_000m * cantidad }]
        });
        var venta = await VentaAsync(creada.Id);
        Assert.Equal(CodigoMoneda.USD, venta.MonedaComercial);
        Assert.NotNull(venta.CreditoId);
        return (venta.Id, venta.CreditoId!.Value, venta.Total, venta.TotalPactadoUsd!.Value, venta.CotizacionPactada!.Value);
    }

    private ConfiguracionCreditoComando ComandoPacto(
        (int VentaId, int CreditoId, decimal Total, decimal TotalUsd, decimal Q) v, ModalidadCredito modalidad, decimal anticipoPesos = 0m,
        decimal? billete = null, int cuotas = 3, int? mostrada = null, bool mixto = false)
    {
        var b = Comando(v.VentaId, v.CreditoId, v.Total, modalidad, anticipoPesos, cuotas);
        return new ConfiguracionCreditoComando
        {
            CreditoId = b.CreditoId, VentaId = b.VentaId, Monto = b.Monto, Anticipo = b.Anticipo, CantidadCuotas = b.CantidadCuotas,
            TasaMensual = b.TasaMensual, GastosAdministrativos = b.GastosAdministrativos, FechaPrimeraCuota = b.FechaPrimeraCuota,
            MetodoCalculo = b.MetodoCalculo, FuenteConfiguracion = b.FuenteConfiguracion, CuotasMinPermitidas = b.CuotasMinPermitidas,
            CuotasMaxPermitidas = b.CuotasMaxPermitidas, Modalidad = b.Modalidad, AceptaDolares = b.AceptaDolares,
            TipoCambioAceptadoId = b.TipoCambioAceptadoId, AnticipoBilleteUsd = billete, AnticipoMixto = mixto,
            CotizacionPactoMostradaId = mostrada ?? _cotizaciones.Actual?.Id
        };
    }

    private async Task<int> MovimientosCajaAsync()
    {
        _ctx.ChangeTracker.Clear();
        return await _ctx.MovimientosCaja.AsNoTracking().CountAsync() + await _ctx.MovimientosCajaDolares.AsNoTracking().CountAsync();
    }

    /// <summary>
    /// La pantalla muestra cada renglón en las dos monedas y el descuento general aparte: el renglón en dólares sale del mismo subtotal
    /// que el de pesos, sin ese descuento, para no restarlo dos veces a la vista.
    /// </summary>
    [Fact]
    public async Task VistaPrevia_ConDescuentoGeneral_ElRenglonEnDolaresYElDePesosSonElMismoSubtotal()
    {
        await SembrarAsync();
        await SembrarRegistrosCotizacionAsync();

        var vista = await VentasPacto().CalcularTotalesPreviewConServiciosAsync(new CalcularTotalesVentaRequest
        {
            TipoPago = TipoPago.CreditoPersonal, MonedaComercial = CodigoMoneda.USD, DescuentoGeneral = 300m,
            Detalles = [new() { ProductoId = _producto.Id, Cantidad = 3, PrecioUnitario = 1_000m }]
        });

        var q = vista.Moneda!.Cotizacion!.Value;
        var renglon = Assert.Single(vista.Moneda.Lineas);
        Assert.Equal(3_000m, vista.Detalles.Single().Subtotal);
        Assert.Equal((3_000m, (decimal?)PactoVentaUsd.TotalUsd(3_000m, q)), (renglon.SubtotalPesos, renglon.SubtotalUsd));
        Assert.Equal(PactoVentaUsd.TotalUsd(300m, q), vista.Moneda.DescuentoUsd);
        Assert.Equal((2_700m, (decimal?)PactoVentaUsd.TotalUsd(2_700m, q)), (vista.Moneda.TotalPesos, vista.Moneda.TotalUsd));
    }

    [Fact]
    public async Task Pacto_AnticipoEnPesos_EnDolares_CapitalEsPactadoMenosAnticipo_SinReconvertir()
    {
        var v = await NuevaVentaPactadaAsync();
        await _creditos.ConfigurarCreditoAsync(ComandoPacto(v, ModalidadCredito.Dolares, anticipoPesos: 1_234.56m));

        var credito = await CreditoAsync(v.CreditoId);
        var anticipoUsd = PactoVentaUsd.TotalUsd(1_234.56m, v.Q);
        Assert.Equal(EstadoCredito.Configurado, credito.Estado);
        Assert.Equal(v.Total - 1_234.56m, credito.MontoAprobado);
        Assert.Equal(anticipoUsd, credito.AnticipoPactoUsd);
        Assert.Null(credito.AnticipoBilletePactoUsd);
        // Cada moneda cierra por su lado: el capital en US$ sale del pactado, no de convertir los pesos financiados.
        Assert.Equal(v.TotalUsd - anticipoUsd, credito.MontoFinanciadoUsd);
        Assert.Equal(v.TotalUsd, credito.AnticipoPactoUsd + credito.MontoFinanciadoUsd);
        Assert.Equal(((decimal?)v.Q, (int?)_cotizaciones.Actual!.Id), (credito.TipoCambioOrigen, credito.TipoCambioOrigenId));
        Assert.Equal(_cotizaciones.Actual.Id, credito.CotizacionPactoVentaId);

        Assert.True(await VentasPacto().ConfirmarVentaCreditoAsync(v.VentaId));

        credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(EstadoCredito.Generado, credito.Estado);
        Assert.Equal(credito.MontoFinanciadoUsd, credito.Cuotas.Sum(c => c.MontoCapitalUsd));
        _ctx.ChangeTracker.Clear();
        var anticipo = await _ctx.MovimientosCaja.AsNoTracking().SingleAsync(m => m.Concepto == ConceptoMovimientoCaja.AnticipoCredito);
        Assert.Equal(1_234.56m, anticipo.Monto);
        Assert.False(await _ctx.MovimientosCajaDolares.AsNoTracking().AnyAsync());
    }

    [Fact]
    public async Task Pacto_AnticipoEnBilletes_EnDolares_LaCajaRecibeLosDolaresContraElAnticipoEnPesos()
    {
        var v = await NuevaVentaPactadaAsync();
        await _creditos.ConfigurarCreditoAsync(ComandoPacto(v, ModalidadCredito.Dolares, anticipoPesos: 999_999m, billete: 1.25m));

        var credito = await CreditoAsync(v.CreditoId);
        // El anticipo en pesos informado se ignora: manda el equivalente de los billetes a la cotización del pacto.
        var pesos = decimal.Round(1.25m * v.Q, 2, MidpointRounding.AwayFromZero);
        Assert.Equal(v.Total - pesos, credito.MontoAprobado);
        Assert.Equal((1.25m, 1.25m), (credito.AnticipoPactoUsd!.Value, credito.AnticipoBilletePactoUsd!.Value));
        Assert.Equal(v.TotalUsd - 1.25m, credito.MontoFinanciadoUsd);

        Assert.True(await VentasPacto().ConfirmarVentaCreditoAsync(v.VentaId));

        _ctx.ChangeTracker.Clear();
        var anticipo = await _ctx.MovimientosCaja.AsNoTracking().SingleAsync(m => m.Concepto == ConceptoMovimientoCaja.AnticipoCredito);
        var cambio = await _ctx.MovimientosCaja.AsNoTracking().SingleAsync(m => m.Concepto == ConceptoMovimientoCaja.CambioMoneda);
        var dolares = await _ctx.MovimientosCajaDolares.AsNoTracking().SingleAsync();
        Assert.Equal((TipoMovimientoCaja.Ingreso, pesos), (anticipo.Tipo, anticipo.Monto));
        Assert.Equal((TipoMovimientoCaja.Egreso, pesos), (cambio.Tipo, cambio.Monto));
        Assert.Equal((ConceptoMovimientoCaja.AnticipoCredito, 1.25m, (decimal?)v.Q, (int?)v.VentaId, (decimal?)0m),
            (dolares.Concepto, dolares.MontoUsd, dolares.TipoCambio, dolares.VentaId, dolares.VueltoPesos));
        Assert.Equal(cambio.Id, dolares.MovimientoCajaPesosId);
        Assert.Equal(_cotizaciones.Actual!.Id, dolares.TipoCambioCotizacionId);
    }

    [Fact]
    public async Task Pacto_AnticipoEnBilletes_ConCuotasEnPesos_FinanciaLosPesosRestantes_SinCapitalEnDolares()
    {
        var v = await NuevaVentaPactadaAsync();
        await _creditos.ConfigurarCreditoAsync(ComandoPacto(v, ModalidadCredito.PesosFijos, billete: 1m));

        var credito = await CreditoAsync(v.CreditoId);
        var pesos = decimal.Round(1m * v.Q, 2, MidpointRounding.AwayFromZero);
        Assert.Equal(ModalidadCredito.PesosFijos, credito.Modalidad);
        Assert.Equal(v.Total - pesos, credito.MontoAprobado);
        Assert.Null(credito.MontoFinanciadoUsd);
        Assert.Equal((1m, 1m), (credito.AnticipoPactoUsd!.Value, credito.AnticipoBilletePactoUsd!.Value));

        Assert.True(await VentasPacto().ConfirmarVentaCreditoAsync(v.VentaId));

        credito = await CreditoAsync(v.CreditoId);
        Assert.All(credito.Cuotas, c => Assert.Null(c.MontoCapitalUsd));
        _ctx.ChangeTracker.Clear();
        Assert.Equal(1m, (await _ctx.MovimientosCajaDolares.AsNoTracking().SingleAsync()).MontoUsd);
    }

    [Fact]
    public async Task Pacto_AnticipoEnBilletes_SinPermisoDeMovimientosDeCaja_NoConfirma_NiMueveCaja()
    {
        // Codex N2 (F1): recibir el anticipo en billetes es un cobro en dólares: exige caja.movements como el contado, antes de cualquier efecto.
        var v = await NuevaVentaPactadaAsync();
        await _creditos.ConfigurarCreditoAsync(ComandoPacto(v, ModalidadCredito.PesosFijos, billete: 1m));
        ComoUsuario("cajero.sin.movimientos", superAdmin: false);

        var ex = await Assert.ThrowsAnyAsync<InvalidOperationException>(() => VentasPacto().ConfirmarVentaCreditoAsync(v.VentaId));

        Assert.Contains("caja.movements", ex.Message);
        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(EstadoCredito.Configurado, credito.Estado);
        Assert.Empty(credito.Cuotas);
        Assert.NotEqual(EstadoVenta.Confirmada, (await VentaAsync(v.VentaId)).Estado);
        Assert.Equal(0, await MovimientosCajaAsync());

        // Con el permiso, el mismo usuario confirma.
        _usuario.Permisos.Add("caja.movements");
        Assert.True(await VentasPacto().ConfirmarVentaCreditoAsync(v.VentaId));
    }

    [Theory]
    [InlineData(1_234.57, 1_000.00)]
    [InlineData(1_234.57, 0.01)]
    [InlineData(987.65, 333.33)]
    public async Task Pacto_Redondeo_CadaMonedaCierraPorSuLado(double cotizacion, double anticipoPesos)
    {
        _cotizaciones.Publicar((decimal)cotizacion);
        var v = await NuevaVentaPactadaAsync(cantidad: 7);
        var anticipo = (decimal)anticipoPesos;
        await _creditos.ConfigurarCreditoAsync(ComandoPacto(v, ModalidadCredito.Dolares, anticipoPesos: anticipo, cuotas: 5));

        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(v.Total, anticipo + credito.MontoAprobado);
        Assert.Equal(v.TotalUsd, credito.AnticipoPactoUsd + credito.MontoFinanciadoUsd);
        Assert.Equal(PactoVentaUsd.TotalUsd(anticipo, v.Q), credito.AnticipoPactoUsd);

        Assert.True(await VentasPacto().ConfirmarVentaCreditoAsync(v.VentaId));
        credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(credito.MontoFinanciadoUsd, credito.Cuotas.Sum(c => c.MontoCapitalUsd));
    }

    [Fact]
    public async Task Pacto_AnticipoQueCubreTodoElPactado_SeRechaza_SinConfigurar()
    {
        var v = await NuevaVentaPactadaAsync();

        await Assert.ThrowsAnyAsync<InvalidOperationException>(
            () => _creditos.ConfigurarCreditoAsync(ComandoPacto(v, ModalidadCredito.Dolares, billete: v.TotalUsd)));

        var credito = await CreditoAsync(v.CreditoId);
        Assert.NotEqual(EstadoCredito.Configurado, credito.Estado);
        Assert.Null(credito.AnticipoPactoUsd);
    }

    [Fact]
    public async Task Pacto_ConCotizacionMostradaDistinta_NoConfigura()
    {
        var v = await NuevaVentaPactadaAsync();

        await Assert.ThrowsAnyAsync<InvalidOperationException>(
            () => _creditos.ConfigurarCreditoAsync(ComandoPacto(v, ModalidadCredito.Dolares, anticipoPesos: 500m, mostrada: 5)));

        Assert.Null((await CreditoAsync(v.CreditoId)).AnticipoPactoUsd);
    }

    [Fact]
    public async Task Pacto_BilletesEnUnaVentaEnPesos_SeRechaza()
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();

        var b = Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.PesosFijos, 0m, 3);
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => _creditos.ConfigurarCreditoAsync(new ConfiguracionCreditoComando
        {
            CreditoId = b.CreditoId, VentaId = b.VentaId, Monto = b.Monto, Anticipo = 0m, CantidadCuotas = 3, TasaMensual = b.TasaMensual,
            FechaPrimeraCuota = b.FechaPrimeraCuota, MetodoCalculo = b.MetodoCalculo, FuenteConfiguracion = b.FuenteConfiguracion,
            CuotasMinPermitidas = 1, CuotasMaxPermitidas = 24, Modalidad = ModalidadCredito.PesosFijos, AnticipoBilleteUsd = 1m
        }));

        Assert.Null((await CreditoAsync(v.CreditoId)).AnticipoPactoUsd);
    }

    // En dólares rechaza primero el control de la cotización aceptada (fase 4.2); en pesos, el del pacto. En ambos casos nada se mueve.
    [Theory]
    [InlineData(ModalidadCredito.Dolares)]
    [InlineData(ModalidadCredito.PesosFijos)]
    public async Task Pacto_SiCambiaLaCotizacionDespuesDeConfigurar_NoConfirma_NiMueveCaja(ModalidadCredito modalidad)
    {
        var v = await NuevaVentaPactadaAsync();
        await _creditos.ConfigurarCreditoAsync(ComandoPacto(v, modalidad, billete: 1m));
        _cotizaciones.Publicar(1_100m);

        var ex = await Assert.ThrowsAnyAsync<InvalidOperationException>(() => VentasPacto().ConfirmarVentaCreditoAsync(v.VentaId));
        Assert.True(ex is CotizacionPactoCambiadaException or CotizacionCambioDuranteOtorgamientoException, ex.GetType().Name);

        Assert.Equal(EstadoCredito.Configurado, (await CreditoAsync(v.CreditoId)).Estado);
        Assert.NotEqual(EstadoVenta.Confirmada, (await VentaAsync(v.VentaId)).Estado);
        Assert.Equal(0, await MovimientosCajaAsync());
    }

    [Fact]
    public async Task Pacto_FinanciacionIncoherenteConLaVenta_NoConfirma_YPideReconfigurar()
    {
        var v = await NuevaVentaPactadaAsync();
        await _creditos.ConfigurarCreditoAsync(ComandoPacto(v, ModalidadCredito.Dolares, anticipoPesos: 1_000m));
        // Simula una financiación desalineada (venta editada por otro camino): el anticipo en US$ ya no es el de los pesos.
        var credito = await _ctx.Creditos.ConCreditosEnDolares().FirstAsync(c => c.Id == v.CreditoId);
        credito.AnticipoPactoUsd += 0.01m;
        await _ctx.SaveChangesAsync();
        _ctx.ChangeTracker.Clear();

        var ex = await Assert.ThrowsAnyAsync<InvalidOperationException>(() => VentasPacto().ConfirmarVentaCreditoAsync(v.VentaId));

        // Desde C-15 ajustada lo detecta primero la huella de la autorización (el anticipo cambió después de autorizar); ambos rechazos piden reconfigurar.
        Assert.Contains("configurar", ex.Message);
        Assert.Equal(EstadoCredito.Configurado, (await CreditoAsync(v.CreditoId)).Estado);
        Assert.Equal(0, await MovimientosCajaAsync());
    }

    [Fact]
    public async Task Pacto_SiFallaLaRecepcionDeLosBilletes_NoQuedaNada_NiElAnticipoEnPesos()
    {
        var v = await NuevaVentaPactadaAsync();
        await _creditos.ConfigurarCreditoAsync(ComandoPacto(v, ModalidadCredito.Dolares, billete: 1m));
        var ventas = VentasPacto();
        _compuertaCaja.Abierta = false;   // la caja en dólares se cierra entre configurar y confirmar

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => ventas.ConfirmarVentaCreditoAsync(v.VentaId));

        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(EstadoCredito.Configurado, credito.Estado);
        Assert.Empty(credito.Cuotas);
        Assert.NotEqual(EstadoVenta.Confirmada, (await VentaAsync(v.VentaId)).Estado);
        Assert.Equal(0, await MovimientosCajaAsync());
    }

    [Fact]
    public async Task Pacto_ConfirmadoEsInmutable_ElAnticipoNoSePuedeCambiar()
    {
        var v = await NuevaVentaPactadaAsync();
        await _creditos.ConfigurarCreditoAsync(ComandoPacto(v, ModalidadCredito.Dolares, anticipoPesos: 1_000m));
        Assert.True(await VentasPacto().ConfirmarVentaCreditoAsync(v.VentaId));

        _ctx.ChangeTracker.Clear();
        var credito = await _ctx.Creditos.ConCreditosEnDolares().FirstAsync(c => c.Id == v.CreditoId);
        credito.AnticipoPactoUsd = 0m;

        await Assert.ThrowsAsync<PactoUsdInmutableException>(() => _ctx.SaveChangesAsync());
    }

    [Fact]
    public async Task Pacto_FacturaDeLaVentaFinanciada_EnPesos_ConLaCotizacionDelPacto()
    {
        var v = await NuevaVentaPactadaAsync();
        await _creditos.ConfigurarCreditoAsync(ComandoPacto(v, ModalidadCredito.Dolares, anticipoPesos: 1_000m));
        Assert.True(await VentasPacto().ConfirmarVentaCreditoAsync(v.VentaId));
        _ctx.ChangeTracker.Clear();
        // La cotización vigente puede cambiar después de confirmar: la factura sigue usando la del pacto (criterio provisorio).
        _cotizaciones.Publicar(1_100m);

        Assert.True(await VentasPacto().FacturarVentaAsync(v.VentaId,
            new FacturaViewModel { VentaId = v.VentaId, Tipo = TipoFactura.B, FechaEmision = RelojComercial.Sistema.InicioDiaComercial }));

        _ctx.ChangeTracker.Clear();
        var factura = await _ctx.Facturas.AsNoTracking().SingleAsync(f => f.VentaId == v.VentaId);
        Assert.Equal(v.Total, factura.Total);
        Assert.Equal(((decimal?)v.Q, (decimal?)v.TotalUsd), (factura.CotizacionFactura, factura.TotalPactadoUsd));
    }
}
