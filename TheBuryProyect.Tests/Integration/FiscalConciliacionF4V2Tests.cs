using Microsoft.EntityFrameworkCore;
using TheBuryProject.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// MON-03: la conciliación integral F4 (caja, ventas, facturas, devoluciones, notas de crédito, cobro de cuotas y cada reporte, con descuento y
/// recargo del medio de pago, plan de tarjeta, crédito personal y alícuotas de 21 % y 10,5 %) corrida con el criterio fiscal V2 REAL vigente,
/// el que estampan las operaciones nuevas desde la puesta en marcha. La clase base la corre con V1. Hereda todas sus pruebas con los mismos
/// importes escritos a mano: en el escenario los totales son pesos enteros, así que el redondeo comercial de V2 no los cambia. Los dos casos de
/// centavos (999,99) toman el redondeo del criterio vigente: V1 trunca a 999 y V2 redondea a 1.000, y en los dos se reintegra exactamente lo cobrado.
/// </summary>
public sealed class FiscalConciliacionF4V2Tests : FiscalConciliacionF4Tests, IDisposable
{
    // Se fija antes del constructor de la base y fluye a cada método de prueba (AsyncLocal): ninguna otra clase lo ve.
    private readonly IDisposable _v2 = CriterioFiscalRegistry.UsarParaPruebas(vigente: CriterioFiscalRegistry.VersionDosRedondeoComercial);

    [Fact]
    public void ElCriterioVigenteEnEstaClase_EsElV2Real()
    {
        Assert.Equal(CriterioFiscalRegistry.VersionDosRedondeoComercial, CriterioFiscalRegistry.VersionVigente);
        Assert.IsType<CriterioFiscalV2>(CriterioFiscalRegistry.Vigente);
    }

    /// <summary>
    /// Las ventas del escenario que pasan por <c>VentaService.CreateAsync</c> nacen con V2; la de crédito personal, que el escenario inserta a mano,
    /// queda en V1 como una operación histórica. Prueba que el resto de la clase concilia operaciones V2 de verdad.
    /// </summary>
    [Fact]
    public async Task ElEscenario_NaceConV2_SalvoLaVentaQueSeSiembraAMano()
    {
        var e = await SeedEscenarioAsync();

        var versiones = await _context.Ventas.AsNoTracking().ToDictionaryAsync(v => v.Id, v => v.CriterioFiscalVersion);
        Assert.All(new[] { e.V1, e.V2, e.V3, e.V5 }, id => Assert.Equal(CriterioFiscalRegistry.VersionDosRedondeoComercial, versiones[id]));
        Assert.Equal(CriterioFiscalRegistry.VersionInicial, versiones[e.V4]);
    }

    void IDisposable.Dispose()
    {
        _v2.Dispose();
        Dispose();
    }
}
