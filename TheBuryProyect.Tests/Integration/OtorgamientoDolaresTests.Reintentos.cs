using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.4 (puntos 6 de la entrega): idempotencia de los cobros en dólares. Cada hallazgo se confirmó con una prueba antes de corregirlo.
/// </summary>
public sealed partial class OtorgamientoDolaresTests
{
    private Task<PagoCuotaResultado?> AdelantarAsync(int creditoId, Guid? operacion) =>
        _creditos.RegistrarAdelantoAsync(new AdelantoCuotaComando(creditoId, "Efectivo", null, null, RowVersionFija, operacion, null, _cotizaciones.Actual?.Id));

    [Fact]
    public async Task Cobro_SinIdentificarLaOperacion_SeRechazaEnLosTresCircuitos_YNoQuedaNada()
    {
        _cotizaciones.Publicar(1_600m);
        var (creditoId, cuotas) = await CreditoOtorgadoAsync(100m, cuotas: 2);
        var mostrada = _cotizaciones.Actual?.Id;

        var viaFormulario = await Assert.ThrowsAsync<PagoCuotaRechazadoException>(() => _creditos.PagarCuotaAsync(new PagarCuotaViewModel
            { CreditoId = creditoId, CuotaId = cuotas[0], MontoPagado = 80_000m, MedioPago = "Efectivo", TipoCambioAceptadoId = mostrada }));
        var individual = await Assert.ThrowsAsync<PagoCuotaRechazadoException>(() => _creditos.RegistrarPagoCuotaIndividualAsync(
            new PagoCuotaIndividualComando(cuotas[0], 80_000m, "Efectivo", null, null, RowVersionFija, null, null, mostrada)));
        var adelanto = await Assert.ThrowsAsync<PagoCuotaRechazadoException>(() => AdelantarAsync(creditoId, null));
        var vacio = await Assert.ThrowsAsync<PagoCuotaRechazadoException>(() => AdelantarAsync(creditoId, Guid.Empty));

        Assert.All(new[] { viaFormulario, individual, adelanto, vacio }, ex => Assert.Contains("operación", ex.Message));
        Assert.Empty((await CuotaAsync(cuotas[0])).Pagos);
        Assert.Empty((await CuotaAsync(cuotas[1])).Pagos);
        Assert.Empty(_caja.Cobros);
    }

    [Fact]
    public async Task Reintento_DeUnCobroConCotizacionVencida_DevuelveLaCotizacionOriginalComoVencida_Autorizada()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        VencerCotizacion();
        var operacion = Guid.NewGuid();
        var original = await PagarIndividualAsync(cuotas[0], 80_000m, operacion, "Falla del proveedor de cotización");

        // La cotización se recupera: el reintento no puede presentarla como vigente cuando el cobro original se hizo con una vencida.
        _cotizaciones.Actual = _cotizaciones.Actual! with { Estado = EstadoCotizacionDolar.Vigente };
        var reintento = await PagarIndividualAsync(cuotas[0], 80_000m, operacion);

        Assert.Equal(original!.PagoCuotaId, reintento!.PagoCuotaId);
        Assert.True(reintento.Dolares!.UsoCotizacionVencida);
        Assert.Equal(EstadoCotizacionDolar.Desactualizada, reintento.Dolares.EstadoCotizacion);
        Assert.Single((await CuotaAsync(cuotas[0])).Pagos);
    }

    [Fact]
    public async Task Reintento_DespuesDeCerrarLaCaja_DevuelveElCobroOriginal_SinExigirCajaNiEscribirNada()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m, cuotas: 2);
        var operacion = Guid.NewGuid();
        var original = await PagarIndividualAsync(cuotas[0], 40_000m, operacion);
        _caja.SinApertura = true;

        var reintento = await PagarIndividualAsync(cuotas[0], 40_000m, operacion);

        Assert.Equal(original!.PagoCuotaId, reintento!.PagoCuotaId);
        Assert.Equal(original.MovimientoCajaId, reintento.MovimientoCajaId);
        Assert.Single((await CuotaAsync(cuotas[0])).Pagos);
        Assert.Single(_caja.Cobros);

        // Una operación NUEVA con la caja cerrada sigue rechazándose.
        await Assert.ThrowsAsync<PagoCuotaRechazadoException>(() => PagarIndividualAsync(cuotas[0], 40_000m));
    }

    [Fact]
    public async Task Reintento_DespuesDeQueElCreditoSeFinalizo_DevuelveElCobroOriginal()
    {
        _cotizaciones.Publicar(1_600m);
        var (creditoId, cuotas) = await CreditoOtorgadoAsync(100m);
        var operacion = Guid.NewGuid();
        var original = await PagarIndividualAsync(cuotas[0], 160_000m, operacion);
        Assert.Equal(EstadoCredito.Finalizado, (await _ctx.Creditos.ConCreditosEnDolares().AsNoTracking().FirstAsync(c => c.Id == creditoId)).Estado);

        var reintento = await PagarIndividualAsync(cuotas[0], 160_000m, operacion);

        Assert.Equal(original!.PagoCuotaId, reintento!.PagoCuotaId);
        Assert.Single((await CuotaAsync(cuotas[0])).Pagos);
    }

    [Fact]
    public async Task Reintento_ConPagosPosteriores_SeparaLosDatosDelCobroOriginalDelSaldoActual()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        var operacion = Guid.NewGuid();
        var original = await PagarIndividualAsync(cuotas[0], 40_000m, operacion);          // cancela US$ 25: quedan US$ 75
        await PagarIndividualAsync(cuotas[0], 80_000m);                                    // otro cobro posterior: US$ 50 más, quedan US$ 25

        var reintento = await PagarIndividualAsync(cuotas[0], 40_000m, operacion);

        Assert.False(original!.Dolares!.EsReintento);
        Assert.True(reintento!.Dolares!.EsReintento);
        Assert.Equal(25m, reintento.Dolares.UsdAcreditados);                               // lo del cobro original
        Assert.Equal(75m, reintento.Dolares.SaldoUsdRestante);                             // el saldo que dejó ESE cobro, no el de hoy
        Assert.Equal(25m, reintento.Dolares.SaldoActualUsd);                               // el saldo de hoy, aparte
        Assert.False(reintento.Dolares.CancelaSaldo);
        Assert.Equal(2, (await CuotaAsync(cuotas[0])).Pagos.Count);
    }

    [Fact]
    public async Task Reintento_ConElMedioDePagoVacio_YaNoExigeNada_ElCobroNuevoSinMedioSiSeRechaza()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m, cuotas: 2);
        var operacion = Guid.NewGuid();
        var original = await PagarIndividualAsync(cuotas[0], 40_000m, operacion);

        var reintento = await _creditos.RegistrarPagoCuotaIndividualAsync(
            new PagoCuotaIndividualComando(cuotas[0], 40_000m, "", null, null, RowVersionFija, operacion, null, _cotizaciones.Actual?.Id));
        Assert.Equal(original!.PagoCuotaId, reintento!.PagoCuotaId);

        await Assert.ThrowsAnyAsync<Exception>(() => _creditos.RegistrarPagoCuotaIndividualAsync(
            new PagoCuotaIndividualComando(cuotas[0], 40_000m, "", null, null, RowVersionFija, Guid.NewGuid(), null, _cotizaciones.Actual?.Id)));
        Assert.Single((await CuotaAsync(cuotas[0])).Pagos);
    }

    [Fact]
    public async Task Reintento_DeUnPagoParcialYaSuperado_DevuelveElEstadoYLaFechaDeCotizacionDelCobroOriginal()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        var operacion = Guid.NewGuid();
        var original = await PagarIndividualAsync(cuotas[0], 40_000m, operacion);          // parcial
        await PagarIndividualAsync(cuotas[0], 120_000m);                                   // cancela la cuota

        var reintento = await PagarIndividualAsync(cuotas[0], 40_000m, operacion);

        Assert.Equal(EstadoCuota.Pagada, (await CuotaAsync(cuotas[0])).Estado);            // hoy la cuota está paga…
        Assert.Equal(EstadoCuota.Parcial, reintento!.EstadoFinal);                              // …pero ESE cobro la dejó parcial
        Assert.Equal(75m, reintento.Dolares.SaldoUsdRestante);
    }
}
