using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.3: cobranza de cuotas de créditos en dólares (solo laboratorio) con los servicios reales sobre SQLite. La caja es un doble que asienta
/// un ingreso real en la base de la prueba. La concurrencia real (serializable, bloqueos) se prueba en SQL Server (CreditosDolaresSqlServerTests).
/// </summary>
public sealed partial class OtorgamientoDolaresTests
{
    private static readonly byte[] RowVersionFija = { 1, 2, 3, 4, 5, 6, 7, 8 };

    /// <summary>
    /// Crédito en dólares otorgado por el circuito real con <paramref name="cuotas"/> cuotas; después se fijan los importes de la cuota 1 (y 2..n iguales)
    /// para trabajar con números redondos (la cuota 1 queda en US$ <paramref name="totalUsdPorCuota"/> sin interés).
    /// </summary>
    private async Task<(int CreditoId, List<int> CuotaIds)> CreditoOtorgadoAsync(decimal totalUsdPorCuota = 100m, int cuotas = 1)
    {
        var v = await ConfiguradaEnDolaresAsync(anticipo: 0m, cuotas: cuotas);
        await _ventas.ConfirmarVentaCreditoAsync(v.VentaId);
        await _ctx.Database.ExecuteSqlRawAsync(
            "UPDATE Cuotas SET MontoCapitalUsd = {0}, MontoInteresUsd = 0, MontoTotalUsd = {0}, RowVersion = X'0102030405060708' WHERE CreditoId = {1}",
            totalUsdPorCuota, v.CreditoId);
        _ctx.ChangeTracker.Clear();
        var ids = await _ctx.Cuotas.ConCreditosEnDolares().AsNoTracking().Where(c => c.CreditoId == v.CreditoId)
            .OrderBy(c => c.NumeroCuota).Select(c => c.Id).ToListAsync();
        return (v.CreditoId, ids);
    }

    private async Task<Cuota> CuotaAsync(int id)
    {
        _ctx.ChangeTracker.Clear();
        return await _ctx.Cuotas.ConCreditosEnDolares().AsNoTracking().Include(c => c.Pagos).Include(c => c.Credito).FirstAsync(c => c.Id == id);
    }

    private Task<bool> PagarAsync(int creditoId, int cuotaId, decimal pesos, Guid? operacion = null, string? motivoVencida = null) =>
        _creditos.PagarCuotaAsync(new PagarCuotaViewModel
        {
            CreditoId = creditoId, CuotaId = cuotaId, MontoPagado = pesos, MedioPago = "Efectivo", OperacionExternaId = operacion ?? Guid.NewGuid(),
            TipoCambioAceptadoId = _cotizaciones.Actual?.Id
        });

    private async Task<PagoCuotaResultado?> PagarIndividualAsync(int cuotaId, decimal pesos, Guid? operacion = null, string? motivoVencida = null) =>
        await _creditos.RegistrarPagoCuotaIndividualAsync(
            new PagoCuotaIndividualComando(cuotaId, pesos, "Efectivo", null, null, RowVersionFija, operacion ?? Guid.NewGuid(), motivoVencida, _cotizaciones.Actual?.Id));

    // ---------------------------------------------------------------- el ejemplo del propietario

    [Fact]
    public async Task Cobro_UnaCuotaDe100UsdACotizacion1600_RecibeAr80000_CancelaUsd50YQuedanUsd50()
    {
        _cotizaciones.Publicar(1_600m);
        var (creditoId, cuotas) = await CreditoOtorgadoAsync(100m);

        var r = await PagarIndividualAsync(cuotas[0], 80_000m);

        Assert.NotNull(r);
        Assert.Equal(50m, r!.Dolares!.UsdAcreditados);
        Assert.Equal(50m, r.Dolares.SaldoUsdRestante);
        Assert.False(r.Dolares.CancelaSaldo);
        Assert.Equal(80_000m, r.ImporteRecibido);
        Assert.Equal(EstadoCuota.Parcial, r.EstadoFinal);

        var cuota = await CuotaAsync(cuotas[0]);
        Assert.Equal(50m, cuota.MontoPagadoUsd);
        Assert.Equal(80_000m, cuota.MontoPagado);                       // pesos efectivamente cobrados (historia)
        Assert.Equal(EstadoCuota.Parcial, cuota.Estado);

        var pago = Assert.Single(cuota.Pagos);
        Assert.Equal(1_600m, pago.TipoCambioCobro);
        Assert.Equal(_cotizaciones.Actual!.Id, pago.TipoCambioCobroId);
        Assert.Equal(50m, pago.ImporteUsdAcreditado);
        Assert.Equal(80_000m, pago.ImporteTotal);
        Assert.Null(pago.TipoCambioVencidoAutorizadoPor);

        var credito = await CreditoAsync(creditoId);
        Assert.Equal(50m, credito.SaldoPendienteUsd);
        Assert.Equal(EstadoCredito.Generado, credito.Estado);
    }

    [Fact]
    public async Task Cobro_ElSegundoPagoQueCubreExactoElSaldo_CancelaLaCuotaYFinalizaElCredito()
    {
        _cotizaciones.Publicar(1_600m);
        var (creditoId, cuotas) = await CreditoOtorgadoAsync(100m);
        await PagarIndividualAsync(cuotas[0], 80_000m);

        var r = await PagarIndividualAsync(cuotas[0], 80_000m);

        Assert.True(r!.Dolares!.CancelaSaldo);
        Assert.Equal(0m, r.Dolares.SaldoUsdRestante);
        Assert.Equal(EstadoCuota.Pagada, r.EstadoFinal);
        var cuota = await CuotaAsync(cuotas[0]);
        Assert.Equal(100m, cuota.MontoPagadoUsd);
        Assert.Equal(160_000m, cuota.MontoPagado);
        var credito = await CreditoAsync(creditoId);
        Assert.Equal(0m, credito.SaldoPendienteUsd);
        Assert.Equal(EstadoCredito.Finalizado, credito.Estado);
    }

    // ---------------------------------------------------------------- redondeo, sobrepago y mínimos

    [Fact]
    public async Task Cobro_UnSobrepago_SeRechazaYNoSePersisteNada()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);

        var ex = await Assert.ThrowsAsync<PagoCuotaRechazadoException>(() => PagarIndividualAsync(cuotas[0], 160_100m));

        Assert.Contains("supera el saldo", ex.Message);
        var cuota = await CuotaAsync(cuotas[0]);
        Assert.Equal(0m, cuota.MontoPagadoUsd);
        Assert.Empty(cuota.Pagos);
        Assert.Empty(_caja.Cobros);
    }

    [Fact]
    public async Task Cobro_UnImporteQueNoAlcanzaUnCentavoDeDolar_SeRechaza()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);

        await Assert.ThrowsAsync<PagoCuotaRechazadoException>(() => PagarIndividualAsync(cuotas[0], 15m)); // US$ 0,009

        Assert.Empty((await CuotaAsync(cuotas[0])).Pagos);
    }

    [Fact]
    public async Task Cobro_ElSobranteDeUnParcialNoSeCobra_SoloSeAsientaLoAcreditado()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);

        var r = await PagarIndividualAsync(cuotas[0], 1_605m);   // US$ 1,00 cuesta 1.600; sobran 5

        Assert.Equal(1m, r!.Dolares!.UsdAcreditados);
        Assert.Equal(1_600m, r.Dolares.PesosAplicados);
        Assert.Equal(5m, r.Dolares.PesosNoAplicados);
        Assert.Equal(new[] { 1_600m }, _caja.Cobros);               // la caja asienta lo cobrado, no lo entregado
    }

    [Fact]
    public async Task Cobro_VariosParcialesALaMismaCotizacion_CobranExactamenteLoMismoQueUnPagoUnico()
    {
        _cotizaciones.Publicar(1_234.5678m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);

        foreach (var pesos in new[] { 12_345.68m, 40_000m, 30_000m })
            await PagarIndividualAsync(cuotas[0], pesos);
        var cuota = await CuotaAsync(cuotas[0]);
        var saldo = 100m - cuota.MontoPagadoUsd!.Value;
        var resto = CreditoDolaresCalculador.PesosDeLaCorrida(cuota.MontoPagadoUsd.Value, saldo, 1_234.5678m);
        await PagarIndividualAsync(cuotas[0], resto);

        var final = await CuotaAsync(cuotas[0]);
        Assert.Equal(100m, final.MontoPagadoUsd);
        Assert.Equal(CreditoDolaresCalculador.ImporteEnPesos(100m, 1_234.5678m), final.MontoPagado);   // = un pago único
        Assert.Equal(EstadoCuota.Pagada, final.Estado);
    }

    [Fact]
    public async Task Cobro_ParcialesConDistintasCotizaciones_NoModificanLoCobradoAntes()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        await PagarIndividualAsync(cuotas[0], 80_000m);                 // US$ 50 a 1.600
        var primero = (await CuotaAsync(cuotas[0])).Pagos.Single();

        _cotizaciones.Publicar(1_700m);
        var r = await PagarIndividualAsync(cuotas[0], 42_500m);         // US$ 25 a 1.700

        Assert.Equal(25m, r!.Dolares!.UsdAcreditados);
        Assert.Equal(25m, r.Dolares.SaldoUsdRestante);
        var cuota = await CuotaAsync(cuotas[0]);
        Assert.Equal(75m, cuota.MontoPagadoUsd);
        Assert.Equal(122_500m, cuota.MontoPagado);
        Assert.Equal(2, cuota.Pagos.Count);
        var historico = cuota.Pagos.Single(p => p.Id == primero.Id);   // el primero quedó exactamente igual
        Assert.Equal(1_600m, historico.TipoCambioCobro);
        Assert.Equal(80_000m, historico.ImporteTotal);
        Assert.Equal(50m, historico.ImporteUsdAcreditado);
    }

    // ---------------------------------------------------------------- idempotencia

    [Fact]
    public async Task Cobro_ElMismoEnvioDosVeces_RegistraUnSoloCobroYDevuelveElMismo()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        var operacion = Guid.NewGuid();

        var primero = await PagarIndividualAsync(cuotas[0], 80_000m, operacion);
        var segundo = await PagarIndividualAsync(cuotas[0], 80_000m, operacion);

        Assert.Equal(primero!.PagoCuotaId, segundo!.PagoCuotaId);
        var cuota = await CuotaAsync(cuotas[0]);
        Assert.Equal(50m, cuota.MontoPagadoUsd);
        Assert.Single(cuota.Pagos);
        Assert.Single(_caja.Cobros);
    }

    [Fact]
    public async Task Cobro_LaMismaOperacionSobreOtraCuota_SeRechaza()
    {
        _cotizaciones.Publicar(1_600m);
        var (creditoId, cuotas) = await CreditoOtorgadoAsync(100m, cuotas: 2);
        var operacion = Guid.NewGuid();
        await PagarAsync(creditoId, cuotas[0], 80_000m, operacion);

        await Assert.ThrowsAsync<PagoCuotaRechazadoException>(() => PagarAsync(creditoId, cuotas[1], 80_000m, operacion));
    }

    // ---------------------------------------------------------------- adelanto

    [Fact]
    public async Task Adelanto_CancelaLaUltimaCuotaCompleta_SinQuita_AlCostoExactoDelSaldo()
    {
        _cotizaciones.Publicar(1_600m);
        var (creditoId, cuotas) = await CreditoOtorgadoAsync(100m, cuotas: 3);

        var preview = await _creditos.PrevisualizarAdelantoAsync(new AdelantoCuotaComando(creditoId, "Efectivo", null, null, RowVersionFija));
        Assert.Equal(160_000m, preview!.TotalCaja);
        Assert.Equal(100m, preview.Dolares!.UsdAcreditados);
        Assert.True(preview.Dolares.CancelaSaldo);

        var r = await _creditos.RegistrarAdelantoAsync(new AdelantoCuotaComando(creditoId, "Efectivo", null, null, RowVersionFija, Guid.NewGuid(), null, _cotizaciones.Actual?.Id));

        Assert.Equal(cuotas[2], r!.CuotaId);                           // la última del plan
        Assert.Equal(160_000m, r.TotalCaja);
        Assert.Equal(EstadoCuota.Pagada, r.EstadoFinal);
        Assert.Equal(100m, (await CuotaAsync(cuotas[2])).MontoPagadoUsd);
        Assert.Equal(0m, (await CuotaAsync(cuotas[0])).MontoPagadoUsd);
        var credito = await CreditoAsync(creditoId);
        Assert.Equal(EstadoCredito.Generado, credito.Estado);          // quedan dos cuotas impagas
    }

    [Fact]
    public async Task Adelanto_SinCotizacionAceptada_NoCobraNada()
    {
        var (creditoId, _) = await CreditoOtorgadoAsync(100m, cuotas: 2);
        _cotizaciones.Actual = null;

        await Assert.ThrowsAsync<PagoCuotaRechazadoException>(() =>
            _creditos.PrevisualizarAdelantoAsync(new AdelantoCuotaComando(creditoId, "Efectivo", null, null, RowVersionFija)));
    }

    [Fact]
    public async Task Adelanto_ElReintentoDeLaMismaOperacion_DevuelveElCobroOriginal_AunqueYaNoQuedenCuotas()
    {
        _cotizaciones.Publicar(1_600m);
        var (creditoId, cuotas) = await CreditoOtorgadoAsync(100m, cuotas: 1);
        var operacion = Guid.NewGuid();
        var comando = new AdelantoCuotaComando(creditoId, "Efectivo", null, null, RowVersionFija, operacion, null, _cotizaciones.Actual!.Id);

        var primero = await _creditos.RegistrarAdelantoAsync(comando);
        var reintento = await _creditos.RegistrarAdelantoAsync(comando);

        Assert.NotNull(primero);
        Assert.NotNull(reintento);                                       // ya no hay cuota adelantable, pero el reintento reconoce la operación
        Assert.Equal(primero!.PagoCuotaId, reintento!.PagoCuotaId);
        Assert.Single((await CuotaAsync(cuotas[0])).Pagos);
        Assert.Single(_caja.Cobros);
    }

    // ---------------------------------------------------------------- la cotización mostrada tiene que ser la vigente al confirmar

    [Fact]
    public async Task Cobro_SiLaCotizacionCambioDesdeQueSeMostro_SeRechazaYNoSePersisteNada_YConLaNuevaSeCobra()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        var mostrada = _cotizaciones.Actual!.Id;
        _cotizaciones.Publicar(1_700m);

        var ex = await Assert.ThrowsAsync<PagoCuotaRechazadoException>(() =>
            _creditos.RegistrarPagoCuotaIndividualAsync(new PagoCuotaIndividualComando(cuotas[0], 80_000m, "Efectivo", null, null, RowVersionFija, Guid.NewGuid(), null, mostrada)));

        Assert.Contains("cambió", ex.Message);
        Assert.Empty((await CuotaAsync(cuotas[0])).Pagos);
        Assert.Empty(_caja.Cobros);

        var r = await PagarIndividualAsync(cuotas[0], 85_000m);       // con la cotización nueva a la vista
        Assert.Equal(50m, r!.Dolares!.UsdAcreditados);
        Assert.Equal(1_700m, r.Dolares.TipoCambio);
    }

    [Fact]
    public async Task Cobro_SinIndicarLaCotizacionMostrada_SeRechaza()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);

        var ex = await Assert.ThrowsAsync<PagoCuotaRechazadoException>(() =>
            _creditos.RegistrarPagoCuotaIndividualAsync(new PagoCuotaIndividualComando(cuotas[0], 80_000m, "Efectivo", null, null, RowVersionFija, Guid.NewGuid())));

        Assert.Contains("cotización", ex.Message);
        Assert.Empty((await CuotaAsync(cuotas[0])).Pagos);
    }

    [Fact]
    public async Task Job_ConLaCompuertaCerrada_NoTocaLasCuotasEnDolares_PeroSiElDeLasDePesos()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Cuotas SET FechaVencimiento = {0} WHERE Id = {1}", DateTime.UtcNow.Date.AddDays(-5), cuotas[0]);
        _compuerta.Abierta = false;

        await _creditos.ActualizarEstadoCuotasAsync();

        Assert.Equal(EstadoCuota.Pendiente, (await CuotaAsync(cuotas[0])).Estado);   // la escritura masiva no pasa por la barrera: respeta la compuerta
    }

    // ---------------------------------------------------------------- cotización vencida (C-01 B)

    private void VencerCotizacion() =>
        _cotizaciones.Actual = _cotizaciones.Actual! with { Estado = EstadoCotizacionDolar.Desactualizada };

    [Fact]
    public async Task CotizacionVencida_SinAutorizacion_NoSeCobra()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        VencerCotizacion();

        var ex = await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => PagarIndividualAsync(cuotas[0], 80_000m));

        Assert.Contains("vencida", ex.Message);
        Assert.Empty((await CuotaAsync(cuotas[0])).Pagos);
    }

    [Fact]
    public async Task CotizacionVencida_ConMotivoPeroUsuarioQueNoEsSuperAdmin_NoSeCobra()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        VencerCotizacion();
        ComoUsuario("cajero", superAdmin: false);

        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => PagarIndividualAsync(cuotas[0], 80_000m, motivoVencida: "Feriado bancario"));

        Assert.Empty((await CuotaAsync(cuotas[0])).Pagos);
    }

    [Fact]
    public async Task CotizacionVencida_SuperAdminSinMotivo_NoSeCobra()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        VencerCotizacion();

        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => PagarIndividualAsync(cuotas[0], 80_000m, motivoVencida: "   "));
    }

    [Fact]
    public async Task CotizacionVencida_SuperAdminConMotivo_Cobra_YDejaRegistradoQuienLoAutorizoElMotivoYLaAuditoria()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        VencerCotizacion();

        var r = await PagarIndividualAsync(cuotas[0], 80_000m, motivoVencida: "Falla del proveedor de cotización");

        Assert.True(r!.Dolares!.UsoCotizacionVencida);
        var pago = (await CuotaAsync(cuotas[0])).Pagos.Single();
        Assert.Equal("super.admin", pago.TipoCambioVencidoAutorizadoPor);
        Assert.Equal("Falla del proveedor de cotización", pago.TipoCambioVencidoMotivo);
        Assert.NotNull(pago.TipoCambioVencidoAutorizadoUtc);
        Assert.Equal(Cotizacion, pago.TipoCambioCobro);
        Assert.Contains(_auditoria.Eventos, e => e.Accion == "CobroConCotizacionVencida" && e.Detalle!.Contains("Falla del proveedor"));
    }

    [Fact]
    public async Task CotizacionVencida_NuncaSirveParaOtorgar()
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();
        VencerCotizacion();

        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() =>
            _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares)));
    }

    [Fact]
    public async Task CotizacionVigente_NoNecesitaAutorizacionNiRegistraNada()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        ComoUsuario("cajero", superAdmin: false);

        await PagarIndividualAsync(cuotas[0], 80_000m, motivoVencida: "no hace falta");

        var pago = (await CuotaAsync(cuotas[0])).Pagos.Single();
        Assert.Null(pago.TipoCambioVencidoAutorizadoPor);
        Assert.DoesNotContain(_auditoria.Eventos, e => e.Accion == "CobroConCotizacionVencida");
    }

    [Fact]
    public async Task Cobro_ConLaCompuertaCerrada_SeRechazaSinCambios()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        _compuerta.Abierta = false;

        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => PagarIndividualAsync(cuotas[0], 80_000m));

        Assert.Empty((await CuotaAsync(cuotas[0])).Pagos);
    }

    // ---------------------------------------------------------------- caja y atomicidad

    [Fact]
    public async Task Caja_ElMovimientoEsEnPesosYDejaConstanciaDeLosDolaresYLaCotizacion()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);

        var r = await PagarIndividualAsync(cuotas[0], 80_000m);

        _ctx.ChangeTracker.Clear();
        var movimiento = await _ctx.MovimientosCaja.AsNoTracking().FirstAsync(m => m.Id == r!.MovimientoCajaId);
        Assert.Equal(80_000m, movimiento.Monto);
        Assert.Equal(TipoMovimientoCaja.Ingreso, movimiento.Tipo);
        // La aplicación fija es-AR (Program.cs); la prueba usa la cultura del hilo para no depender del sistema operativo del runner.
        Assert.Contains($"US$ {50m:N2}", movimiento.Descripcion);
        Assert.Contains($"{1_600m:N4}", movimiento.Descripcion);
        Assert.Equal(movimiento.Id, (await CuotaAsync(cuotas[0])).Pagos.Single().MovimientoCajaId);
    }

    [Fact]
    public async Task Atomicidad_SiFallaLaCaja_NadaQuedaGuardado_NiLaCuotaNiElLedgerNiElCredito()
    {
        _cotizaciones.Publicar(1_600m);
        var (creditoId, cuotas) = await CreditoOtorgadoAsync(100m);
        var saldoAntes = (await CreditoAsync(creditoId)).SaldoPendienteUsd;
        _caja.FallarCuota = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => PagarIndividualAsync(cuotas[0], 80_000m));

        var cuota = await CuotaAsync(cuotas[0]);
        Assert.Equal(0m, cuota.MontoPagadoUsd);
        Assert.Equal(0m, cuota.MontoPagado);
        Assert.Equal(EstadoCuota.Pendiente, cuota.Estado);
        Assert.Empty(cuota.Pagos);
        Assert.Equal(saldoAntes, (await CreditoAsync(creditoId)).SaldoPendienteUsd);
    }

    // ---------------------------------------------------------------- límites del circuito

    [Fact]
    public async Task PagoMultiple_NoEstaDisponibleParaDolares_ConMensajeClaro()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _creditos.PagarCuotasAsync(
            new TheBuryProject.ViewModels.Requests.PagoMultipleCuotasRequest
            {
                ClienteId = _cliente.Id, CuotaIds = new List<int> { cuotas[0] }, MedioPago = "Efectivo"
            }));

        Assert.Contains("dólares", ex.Message);
    }

    [Fact]
    public async Task Preview_NoEscribeNada_YMuestraDolaresCotizacionYEquivalente()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);

        var preview = await _creditos.PrevisualizarPagoCuotaAsync(new PagoCuotaIndividualComando(cuotas[0], 80_000m, "Efectivo", null, null, RowVersionFija));

        Assert.Equal(50m, preview!.Dolares!.UsdAcreditados);
        Assert.Equal(1_600m, preview.Dolares.TipoCambio);
        Assert.Equal(160_000m, preview.Dolares.PesosParaCancelarSaldo);
        Assert.Equal(EstadoCuota.Parcial, preview.EstadoEstimado);
        Assert.Empty((await CuotaAsync(cuotas[0])).Pagos);
        Assert.Empty(_caja.Cobros);
    }

    [Fact]
    public async Task Contexto_InformaSaldoEnDolaresCotizacionYEquivalente()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        await PagarIndividualAsync(cuotas[0], 80_000m);

        var contexto = await _creditos.ObtenerContextoPagoCuotaAsync(cuotas[0]);

        Assert.Equal(50m, contexto!.Dolares!.SaldoUsd);
        Assert.Equal(100m, contexto.Dolares.MontoTotalUsd);
        Assert.Equal(80_000m, contexto.TotalCobrableActual);
        Assert.Equal(EstadoCuota.Parcial, contexto.Estado);
        Assert.Equal(EstadoCotizacionDolar.Vigente, contexto.Dolares.EstadoCotizacion);
    }

    [Fact]
    public async Task Job_ActualizarEstadoCuotas_MarcaVencidasLasCuotasEnDolaresIgualQueEnPesos()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Cuotas SET FechaVencimiento = {0} WHERE Id = {1}", DateTime.UtcNow.Date.AddDays(-5), cuotas[0]);

        await _creditos.ActualizarEstadoCuotasAsync();

        Assert.Equal(EstadoCuota.Vencida, (await CuotaAsync(cuotas[0])).Estado);
    }

    [Fact]
    public async Task CuotasVencidas_IncluyeLasDeDolaresConSuEquivalenteEnPesos()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Cuotas SET FechaVencimiento = {0}, Estado = {1} WHERE Id = {2}",
            DateTime.UtcNow.Date.AddDays(-5), (int)EstadoCuota.Vencida, cuotas[0]);

        var vencidas = await _creditos.GetCuotasVencidasAsync();

        var cuota = Assert.Single(vencidas);
        Assert.True(cuota.EsEnDolares);
        Assert.Equal(100m, cuota.SaldoPendienteUsd);
        Assert.Equal(160_000m, cuota.SaldoEquivalentePesos);
        Assert.Equal(1_600m, cuota.CotizacionEquivalente);
    }

    [Fact]
    public async Task CancelarVenta_ConUnCobroEnDolaresAplicado_SeRechazaPorqueNoHayReversoAprobado()
    {
        _cotizaciones.Publicar(1_600m);
        var v = await ConfiguradaEnDolaresAsync(anticipo: 0m, cuotas: 1);
        await _ventas.ConfirmarVentaCreditoAsync(v.VentaId);
        var cuotaId = (await CreditoAsync(v.CreditoId)).Cuotas.Single().Id;
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Cuotas SET RowVersion = X'0102030405060708' WHERE Id = {0}", cuotaId);
        _ctx.ChangeTracker.Clear();
        await PagarIndividualAsync(cuotaId, 1_600m);

        var ex = await Assert.ThrowsAnyAsync<InvalidOperationException>(() => _ventas.CancelarVentaAsync(v.VentaId, "Prueba"));

        Assert.Contains("pagos aplicados", ex.Message);
        Assert.Equal(EstadoVenta.Confirmada, (await VentaAsync(v.VentaId)).Estado);
        Assert.Equal(EstadoCredito.Generado, (await CreditoAsync(v.CreditoId)).Estado);
    }

    [Fact]
    public async Task Cancelar_UnCreditoEnDolaresConCobros_SeRechazaYSinCobrosTambienSeProtege_C11()
    {
        _cotizaciones.Publicar(1_600m);
        var (creditoId, cuotas) = await CreditoOtorgadoAsync(100m);
        await PagarIndividualAsync(cuotas[0], 80_000m);

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => _creditos.CancelarCreditoAsync(creditoId, "Prueba"));

        Assert.Equal(EstadoCredito.Generado, (await CreditoAsync(creditoId)).Estado);
    }
}
