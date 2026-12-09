using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Moneda;
using Xunit;

namespace TheBuryProject.Tests.Integration;

/// <summary>Fase 4.7.4 (C-13 B): reporte de diferencias de cambio y vinculación manual de comprobantes.</summary>
public sealed partial class OtorgamientoDolaresTests
{
    private DiferenciasCambioService Diferencias() => new(_ctx, _auditoria, _usuario);

    [Fact]
    public async Task F47_Reporte_SeparaDiferenciaDeCambioDePunitoriosYAjustes_ConTotalesYSubtotales()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m, cuotas: 2);
        var servicio = CreditosConAjuste(10m);
        _cotizaciones.Publicar(1_600m);
        await servicio.RegistrarPagoCuotaIndividualAsync(Comando(cuotas[0], 80_000m, "Tarjeta Débito", _cotizaciones.Actual!.Id));  // +30.000, ajuste 8.000
        _cotizaciones.Publicar(800m);
        await servicio.RegistrarPagoCuotaIndividualAsync(Comando(cuotas[1], 40_000m, "Efectivo", _cotizaciones.Actual!.Id));         // −10.000 (efectivo también tiene 10 % en el doble)

        var reporte = await Diferencias().ConsultarAsync(new FiltroDiferenciasCambio(null, null, null, null));

        Assert.Equal(2, reporte.Filas.Count);
        Assert.Equal(30_000m, reporte.Positivas);
        Assert.Equal(-10_000m, reporte.Negativas);
        Assert.Equal(20_000m, reporte.Neto);
        Assert.Equal(12_000m, reporte.TotalAjustes);                      // 8.000 + 4.000: aparte, no es diferencia de cambio
        Assert.Equal(132_000m, reporte.TotalCobrado);
        var primera = reporte.Filas.Single(f => f.DiferenciaCambio > 0m);
        Assert.Equal(50_000m, primera.CuotaAOrigen);
        Assert.Equal(primera.CuotaAOrigen, primera.CapitalAOrigen + primera.InteresAOrigen + primera.GastosAOrigen);
        Assert.Equal(1_000m, primera.TipoCambioOrigen);
        Assert.Equal(1_600m, primera.TipoCambioCobro);
        Assert.Single(reporte.PorCliente);
        Assert.Equal(20_000m, reporte.PorCliente[0].Neto);
        Assert.Single(reporte.PorCredito);
    }

    [Fact]
    public async Task F47_Reporte_FiltraPorCreditoYPeriodo()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        _cotizaciones.Publicar(1_600m);
        await PagarIndividualAsync(cuotas[0], 80_000m);
        var credito = await _ctx.Creditos.ConCreditosEnDolares().AsNoTracking().SingleAsync(c => c.Modalidad == TheBuryProject.Models.Enums.ModalidadCredito.Dolares);
        var hoy = TheBuryProject.Services.RelojComercial.Sistema.HoyComercial;

        Assert.Single((await Diferencias().ConsultarAsync(new FiltroDiferenciasCambio(hoy, hoy, null, credito.Numero))).Filas);
        Assert.Empty((await Diferencias().ConsultarAsync(new FiltroDiferenciasCambio(null, null, null, "NO-EXISTE"))).Filas);
        Assert.Empty((await Diferencias().ConsultarAsync(new FiltroDiferenciasCambio(hoy.AddDays(1), null, null, null))).Filas);
    }

    [Fact]
    public async Task F47_VincularYQuitarComprobante_EsManual_Auditado_YNoTocaElCobro()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(100m);
        _cotizaciones.Publicar(1_600m);
        await PagarIndividualAsync(cuotas[0], 80_000m);
        var pago = await UnicoPagoAsync(cuotas[0]);

        await Assert.ThrowsAsync<ArgumentException>(() => Diferencias().VincularComprobanteAsync(
            new VinculacionComprobante(pago.Id, TipoComprobanteDiferenciaCambio.NotaDebito, " ", new DateOnly(2026, 12, 3), null, null)));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Diferencias().VincularComprobanteAsync(
            new VinculacionComprobante(987_654, TipoComprobanteDiferenciaCambio.NotaDebito, "ND-1", new DateOnly(2026, 12, 3), null, null)));

        var comprobante = await Diferencias().VincularComprobanteAsync(
            new VinculacionComprobante(pago.Id, TipoComprobanteDiferenciaCambio.NotaDebito, "ND 0001-00000123", new DateOnly(2026, 12, 3), 30_000m, "Emitida por el estudio"));

        var reporte = await Diferencias().ConsultarAsync(new FiltroDiferenciasCambio(null, null, null, null));
        var vinculado = Assert.Single(Assert.Single(reporte.Filas).Comprobantes);
        Assert.Equal("ND 0001-00000123", vinculado.Numero);
        Assert.Contains(_auditoria.Eventos, e => e.Accion == DiferenciasCambioService.AccionVincular && e.Detalle!.Contains("no emite"));

        await Diferencias().QuitarComprobanteAsync(comprobante.Id, "Cargado por error");
        Assert.Empty(Assert.Single((await Diferencias().ConsultarAsync(new FiltroDiferenciasCambio(null, null, null, null))).Filas).Comprobantes);
        Assert.Contains(_auditoria.Eventos, e => e.Accion == DiferenciasCambioService.AccionQuitar);

        var despues = await UnicoPagoAsync(cuotas[0]);                     // el cobro no cambió
        Assert.Equal(pago.DiferenciaCambio, despues.DiferenciaCambio);
        Assert.Equal(pago.ImporteCobrado, despues.ImporteCobrado);
        Assert.Equal(pago.RowVersion, despues.RowVersion);
    }
}
