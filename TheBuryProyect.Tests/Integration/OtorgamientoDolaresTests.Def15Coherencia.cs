using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;
using Xunit;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// DEF-15: coherencia contable interna de las diferencias de cambio con cobros reales (servicios sobre SQLite). Las pruebas de la fase 4.7 cubren cada
/// caso por separado; esta junta en un mismo crédito cobros parciales a tres cotizaciones (sube, baja y medio centavo) y otro con recargo del medio a
/// una cotización con cuatro decimales, y comprueba que todo cierra: cada cobro, la cuota entera a origen, la caja y el reporte con sus subtotales.
/// </summary>
public sealed partial class OtorgamientoDolaresTests
{
    [Fact]
    public async Task Def15_CobrosParcialesACotizacionesDistintas_CuadranConLaCuotaLaCajaYElReporte()
    {
        var (_, cuotas) = await CreditoOtorgadoAsync(50m, cuotas: 2);   // US$ 50 por cuota a la cotización de origen 1.000: $ 50.000 cada una

        _cotizaciones.Publicar(1_600m);
        await PagarIndividualAsync(cuotas[0], 16_000m);                  // US$ 10 a 1.600: +6.000
        _cotizaciones.Publicar(800m);
        await PagarIndividualAsync(cuotas[0], 16_000m);                  // US$ 20 a 800: −4.000
        _cotizaciones.Publicar(1_000.5m);
        await PagarIndividualAsync(cuotas[0], 20_010m);                  // US$ 20 a 1.000,50: +10
        _cotizaciones.Publicar(1_234.5678m);
        await CreditosConAjuste(10m).RegistrarPagoCuotaIndividualAsync(
            Comando(cuotas[1], 61_728.39m, "Tarjeta Débito", _cotizaciones.Actual!.Id));   // US$ 50 a 1.234,5678 con 10 % de recargo

        _ctx.ChangeTracker.Clear();
        var pagos = await _ctx.PagosCuota.ConCreditosEnDolares().AsNoTracking()
            .Where(p => cuotas.Contains(p.CuotaId)).OrderBy(p => p.Id).ToListAsync();
        Assert.Equal(4, pagos.Count);
        Assert.All(pagos, p =>
        {
            Assert.Equal(p.ImporteAplicadoCuota, p.ImporteCuotaAOrigen + p.DiferenciaCambio);                          // cuota = origen + diferencia
            Assert.Equal(p.ImporteTotal, (p.ImporteAplicadoCuota ?? 0m) + (p.ImporteAplicadoPunitorio ?? 0m));         // deuda cancelada
            Assert.Equal(p.ImporteCobrado, p.ImporteTotal + (p.ImporteAjusteMedioPago ?? 0m));                         // lo que entra a caja
        });

        // La cuota 1, cobrada en tres partes a tres cotizaciones, vale a origen exactamente lo que valía entera.
        var primera = pagos.Where(p => p.CuotaId == cuotas[0]).ToList();
        Assert.Equal(50m, primera.Sum(p => p.ImporteAplicadoCuotaUsd));
        Assert.Equal(50_000m, primera.Sum(p => p.ImporteCuotaAOrigen));
        Assert.Equal(new decimal?[] { 6_000m, -4_000m, 10m }, primera.Select(p => p.DiferenciaCambio));
        Assert.Equal(EstadoCuota.Pagada, (await CuotaAsync(cuotas[0])).Estado);

        var segunda = Assert.Single(pagos, p => p.CuotaId == cuotas[1]);
        Assert.Equal(50m, segunda.ImporteAplicadoCuotaUsd);
        Assert.Equal(50_000m, segunda.ImporteCuotaAOrigen);
        Assert.Equal(11_728.39m, segunda.DiferenciaCambio);
        Assert.Equal(6_172.84m, segunda.ImporteAjusteMedioPago);         // el recargo va aparte: no es diferencia de cambio

        var reporte = await Diferencias().ConsultarAsync(new FiltroDiferenciasCambio(null, null, null, null));
        Assert.Equal(4, reporte.Filas.Count);
        Assert.Equal(17_738.39m, reporte.Positivas);                      // 6.000 + 10 + 11.728,39
        Assert.Equal(-4_000m, reporte.Negativas);
        Assert.Equal(pagos.Sum(p => p.DiferenciaCambio), reporte.Neto);
        Assert.Equal(_caja.Cobros.Sum(), reporte.TotalCobrado);            // el reporte suma lo mismo que entró a la caja
        Assert.Equal(pagos.Sum(p => p.ImporteAjusteMedioPago ?? 0m), reporte.TotalAjustes);
        Assert.All(reporte.Filas, f =>
        {
            Assert.Equal(f.CuotaAOrigen, f.CapitalAOrigen + f.InteresAOrigen + f.GastosAOrigen);
            Assert.Equal(f.Cobrado, f.PesosCuota + f.PesosPunitorio + f.AjusteMedioPago);
        });
        Assert.Equal(reporte.Neto, Assert.Single(reporte.PorCredito).Neto);
        Assert.Equal(reporte.Neto, reporte.PorMes.Sum(m => m.Neto));
        Assert.Equal(reporte.Neto, reporte.PorCliente.Sum(c => c.Neto));
    }
}
