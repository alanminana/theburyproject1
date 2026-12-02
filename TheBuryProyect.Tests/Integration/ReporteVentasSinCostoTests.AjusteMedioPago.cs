using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Integration;

// El recargo o descuento del medio de pago de una línea sin costo tampoco es ganancia ni pérdida.
public sealed partial class ReporteVentasSinCostoTests
{
    // Dos líneas de $121 ($100 netos): una con costo $40 y otra sin costo.
    [Theory]
    [InlineData(266.20, 110, 70)]  // recargo 10 %
    [InlineData(217.80, 90, 50)]   // descuento 10 %
    public async Task VentaMixta_ElAjusteDelMedioDePagoSeReparteEntreLasLineas(
        double total, int ingresoSinCosto, int ganancia)
    {
        var venta = await VentaMixtaAsync();
        await AjustarAsync(venta, (decimal)total);

        var item = Assert.Single((await ReporteAsync()).Ventas);

        Assert.Equal(((decimal)ingresoSinCosto, (decimal)ganancia), (item.IngresoNetoSinCosto, item.Ganancia));
        Assert.Equal(Math.Round(ganancia / (item.IngresoNeto - ingresoSinCosto) * 100m, 4), Math.Round(item.MargenPorcentaje, 4));
    }

    // Con un armado de $121 en la línea con costo y $24,20 de descuento: V1 lo reparte también sobre el servicio;
    // V2 (C5) solo sobre los productos.
    [Theory]
    [InlineData(1, 93.33)]
    [InlineData(2, 90)]
    public async Task VentaMixta_ConServicios_ElDescuentoSigueElCriterioFiscalDeLaVenta(int version, double ingresoSinCosto)
    {
        var venta = await VentaMixtaAsync(version, armado: 121m);
        await AjustarAsync(venta, 363m - 24.20m);

        var item = Assert.Single((await ReporteAsync()).Ventas);

        Assert.Equal((decimal)ingresoSinCosto, item.IngresoNetoSinCosto);
        Assert.Equal(item.IngresoNeto - item.IngresoNetoSinCosto - 40m, item.Ganancia);
    }

    [Fact]
    public async Task VentaMixta_ElRecargoDeDebitoSigueFueraDeTodo()
    {
        var venta = await VentaMixtaAsync();
        venta.TipoPago = TipoPago.TarjetaDebito;
        venta.DatosTarjeta = new DatosTarjeta
        {
            NombreTarjeta = "Débito", TipoTarjeta = TipoTarjeta.Debito, RecargoAplicado = 24.20m
        };
        await AjustarAsync(venta, 266.20m);

        var item = Assert.Single((await ReporteAsync()).Ventas);

        Assert.Equal((200m, 100m, 60m), (item.IngresoNeto, item.IngresoNetoSinCosto, item.Ganancia));
    }

    [Theory]
    [InlineData(266.20)]
    [InlineData(217.80)]
    public async Task VentaMixtaConAjuste_DevolverTodo_DejaLaGananciaEnCero(double total)
    {
        var conCosto = await ProductoAsync(costoActual: 60m);
        var sinCosto = await ProductoAsync(costoActual: 75m);
        var venta = await VentaAsync((conCosto, 40m), (sinCosto, 0m));
        await AjustarAsync(venta, (decimal)total);
        await DevolucionAsync(venta, conCosto, 1, (decimal)total / 2m);
        await DevolucionAsync(venta, sinCosto, 1, (decimal)total / 2m);

        Assert.Equal(0m, (await ReporteAsync()).TotalGanancia);
    }

    // El kardex y la rentabilidad usan el mismo costo para lo devuelto: el registrado, repartido entre las unidades.
    [Theory]
    [InlineData(new[] { 40, 0 }, 2, 20.00, 40.00, "CostoParcialRegistrado")]
    [InlineData(new[] { 40, 0 }, 1, 20.00, 20.00, "CostoParcialRegistrado")]
    [InlineData(new[] { 40, 0, 0 }, 3, 13.33, 40.00, "CostoParcialRegistrado")]
    [InlineData(new[] { 40, 30 }, 2, 35.00, 70.00, "VentaDetalleSnapshot")]
    [InlineData(new[] { 0, 0 }, 2, 0.00, 0.00, "SinCostoRegistrado")]
    public async Task CostoDeLoDevuelto_EsElMismoEnElKardexYEnLaRentabilidad(
        int[] costos, int devueltas, double unitario, double total, string fuente)
    {
        var producto = await ProductoAsync(costoActual: 60m);
        var venta = await VentaAsync(costos.Select(c => (producto, (decimal)c)).ToArray());
        await DevolucionAsync(venta, producto, devueltas, 121m * devueltas);
        _context.ChangeTracker.Clear();
        var movimientos = new MovimientoStockService(_context, NullLogger<MovimientoStockService>.Instance);

        var lineas = await _context.VentaDetalles.AsNoTracking().Where(d => d.VentaId == venta.Id).ToListAsync();
        var costo = VentasNetas.CostoDeDevolucion(lineas, devueltas);
        var movimiento = Assert.Single(await movimientos.RegistrarEntradasAsync(
            [(producto.Id, (decimal)devueltas, "Devolución")], "Devolución", "qa",
            costos: [costo.ComoLineaDeMovimiento(producto.Id, devueltas, "Devolución")]));

        Assert.Equal(((decimal)unitario, (decimal)total, fuente),
            (movimiento.CostoUnitarioAlMomento, movimiento.CostoTotalAlMomento, movimiento.FuenteCosto));
        Assert.Equal((decimal)total, Math.Round((await ReporteAsync()).TotalCostoDevuelto, 2));
    }

    // Regla ya documentada: el recargo de débito no es ganancia en ningún informe.
    [Fact]
    public async Task VentasAgrupadas_ConRecargoDeDebito_CoincidenConElReportePrincipal()
    {
        var venta = await VentaMixtaAsync();
        venta.TipoPago = TipoPago.TarjetaDebito;
        venta.DatosTarjeta = new DatosTarjeta
        {
            NombreTarjeta = "Débito", TipoTarjeta = TipoTarjeta.Debito, RecargoAplicado = 24.20m
        };
        await AjustarAsync(venta, 266.20m);
        var principal = (await ReporteAsync()).TotalGanancia;
        _context.ChangeTracker.Clear();

        var porDia = await _reporte.ObtenerVentasAgrupadasAsync(Hoy, Hoy, "dia");

        Assert.Equal((60m, 60m), (principal, porDia.Sum(g => g.Ganancia)));
    }

    private async Task<Venta> VentaMixtaAsync(int version = 1, decimal armado = 0m)
    {
        var venta = await VentaAsync((await ProductoAsync(60m), 40m), (await ProductoAsync(75m), 0m));
        venta.CriterioFiscalVersion = version;
        if (armado > 0m)
        {
            var linea = venta.Detalles.First(d => d.CostoUnitarioAlMomento > 0m);
            linea.TipoArmado = TipoServicioVenta.Armado1;
            linea.ArmadoPrecioUnitario = linea.ArmadoSubtotal = armado;
            venta.Total += armado;
            venta.Subtotal += 100m;
            venta.IVA += 21m;
        }

        await _context.SaveChangesAsync();
        return venta;
    }

    /// <summary>Aplica el ajuste del medio de pago igual que la venta: cambia el total y se discrimina en la cabecera.</summary>
    private async Task AjustarAsync(Venta venta, decimal total)
    {
        var servicios = venta.Detalles.Sum(d => d.ArmadoSubtotal);
        venta.Total = total;
        VentaService.DiscriminarRecargoEnNetoEIva(venta, venta.Detalles, servicios);
        await _context.SaveChangesAsync();
    }
}
