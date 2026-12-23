using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// VTA-UX-01: lo que paga el cliente por la diferencia de un cambio por otro producto es un concepto propio de caja. Tiene su nombre en la
/// conciliación, en efectivo es caja física y por transferencia no (igual que el cobro de una venta) y nunca es un cobro de la venta de origen.
/// </summary>
public class CajaCobroCambioProductoTests
{
    private static MovimientoCaja Cobro(int id, TipoPago medio) => new()
    {
        Id = id, AperturaCajaId = 1, Tipo = TipoMovimientoCaja.Ingreso, Concepto = ConceptoMovimientoCaja.CobroCambioProducto, TipoPago = medio,
        EstadoAcreditacion = medio == TipoPago.Efectivo ? EstadoAcreditacionMovimientoCaja.Acreditado : EstadoAcreditacionMovimientoCaja.Pendiente,
        Monto = 50m, Referencia = "DEV-1", ReferenciaId = 7, FechaMovimiento = DateTime.UtcNow
    };

    [Fact]
    public void EnLaConciliacion_TieneSuNombre_YEnEfectivoEsCajaFisica_PorTransferenciaNo()
    {
        var (efectivo, transferencia) = (Cobro(1, TipoPago.Efectivo), Cobro(2, TipoPago.Transferencia));
        var detalle = new DetallesAperturaViewModel
        {
            Apertura = new AperturaCaja { Id = 1, MontoInicial = 0m },
            Movimientos = new List<MovimientoCaja> { efectivo, transferencia },
            VentasDelTurno = new List<Venta>(),
            ResumenRealPorMedioPago = new List<ResumenMedioPagoCajaViewModel>()
        };

        var vm = CajaConciliacionBuilder.Build(detalle, null, puedeOperar: true);

        var filas = vm.Movimientos.ToDictionary(f => f.MovimientoId);
        Assert.All(filas.Values, f => Assert.Equal("Cobro de diferencia de un cambio", f.Concepto));
        Assert.Equal((true, CategoriaImpactoCaja.CajaFisica), (filas[1].ImpactaCajaFisica, filas[1].CategoriaImpacto));
        Assert.Equal((false, CategoriaImpactoCaja.CuentaBancaria), (filas[2].ImpactaCajaFisica, filas[2].CategoriaImpacto));
        Assert.True(CajaConciliacionBuilder.EsMovimientoFisico(efectivo));
        Assert.False(CajaConciliacionBuilder.EsMovimientoFisico(transferencia));
    }

    [Fact]
    public void NoEsUnCobroDeLaVentaDeOrigen()
    {
        Assert.DoesNotContain(ConceptoMovimientoCaja.CobroCambioProducto, IngresoVentaCaja.Conceptos);
        // Su número es nuevo: no reutiliza el de ningún concepto que ya está guardado en la base.
        Assert.Equal(22, (int)ConceptoMovimientoCaja.CobroCambioProducto);
        Assert.Single(Enum.GetValues<ConceptoMovimientoCaja>(), c => (int)c == 22);
    }

    [Fact]
    public void LaClaveDelCobro_EsUnaPorDevolucion_YNoChocaConLaDelReembolsoEnDolares()
    {
        Assert.Equal(CajaService.ClaveCobroCambioProducto(5), CajaService.ClaveCobroCambioProducto(5));
        Assert.NotEqual(CajaService.ClaveCobroCambioProducto(5), CajaService.ClaveCobroCambioProducto(6));
        Assert.NotEqual(CajaService.ClaveCobroCambioProducto(5), TheBuryProject.Services.Moneda.ReembolsoDolares.Clave(5));
    }
}
