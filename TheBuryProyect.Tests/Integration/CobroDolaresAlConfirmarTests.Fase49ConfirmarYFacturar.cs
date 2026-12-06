using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.9 (lote 1): «Confirmar y facturar» en UNA transacción y con clave de envío. Si la factura falla no queda nada confirmado (stock,
/// caja, dólares); un reintento del mismo envío no duplica venta, factura, stock ni cobro. El stock aquí es un doble (no descuenta):
/// su descuento real y la carrera de dos envíos se prueban en SQL Server (ConfirmarYFacturarSqlServerTests).
/// </summary>
public sealed partial class CobroDolaresAlConfirmarTests
{
    private static FacturaViewModel Factura(int ventaId, DateTime? emision = null) => new()
    {
        VentaId = ventaId,
        Tipo = TipoFactura.B,
        FechaEmision = emision ?? RelojComercial.Sistema.InicioDiaComercial
    };

    private sealed record Efectos(EstadoVenta Estado, int Facturas, int MovimientosPesos, int MovimientosDolares, decimal Stock);

    private async Task<Efectos> EfectosAsync(int ventaId)
    {
        _context.ChangeTracker.Clear();
        var venta = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == ventaId);
        var productoId = await _context.VentaDetalles.AsNoTracking().Where(d => d.VentaId == ventaId).Select(d => d.ProductoId).SingleAsync();
        return new Efectos(
            venta.Estado,
            await _context.Facturas.AsNoTracking().CountAsync(f => f.VentaId == ventaId),
            await _context.MovimientosCaja.AsNoTracking().CountAsync(),
            await _context.MovimientosCajaDolares.AsNoTracking().CountAsync(),
            await _context.Productos.AsNoTracking().Where(p => p.Id == productoId).Select(p => p.StockActual).SingleAsync());
    }

    [Fact]
    public async Task ConfirmarYFacturar_ConDolares_ConfirmaCobraYFacturaEnUnaOperacion()
    {
        await AbrirAsync(pesos: 10_000m);
        var venta = await PresupuestoAsync(145_500m);

        var r = await Ventas().ConfirmarYFacturarAsync(venta.Id, Cobro(150m), Factura(venta.Id), Guid.NewGuid());

        Assert.True(r.Confirmada);
        Assert.True(r.Facturada);
        Assert.False(r.YaProcesada);
        Assert.False(string.IsNullOrEmpty(r.NumeroFactura));
        var e = await EfectosAsync(venta.Id);
        Assert.Equal(EstadoVenta.Facturada, e.Estado);
        Assert.Equal(1, e.Facturas);
        Assert.Equal(1, e.MovimientosDolares);
    }

    [Fact]
    public async Task ConfirmarYFacturar_SiLaFacturaFalla_NoQuedaNadaConfirmado_YElReintentoEsLimpio()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await PresupuestoAsync(145_500m);
        var clave = Guid.NewGuid();
        var servicio = Ventas();

        // Fecha de emisión futura: la factura se rechaza DESPUÉS de haber confirmado, cobrado y descontado stock en la transacción.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            servicio.ConfirmarYFacturarAsync(venta.Id, Cobro(150m, clave: Guid.NewGuid()), Factura(venta.Id, new DateTime(2999, 1, 1)), clave));

        await AsertarSinEfectosAsync(venta.Id, apertura.Id, fondo: 10_000m);
        var sinEfectos = await EfectosAsync(venta.Id);
        Assert.Equal((EstadoVenta.Presupuesto, 0), (sinEfectos.Estado, sinEfectos.Facturas));
        Assert.Null(await _context.Ventas.AsNoTracking().Where(v => v.Id == venta.Id).Select(v => v.ClaveConfirmacion).SingleAsync());

        // Reintento con el mismo envío y una fecha válida: se procesa una sola vez.
        var r = await servicio.ConfirmarYFacturarAsync(venta.Id, Cobro(150m), Factura(venta.Id), clave);
        Assert.True(r.Facturada);
        var e = await EfectosAsync(venta.Id);
        Assert.Equal((EstadoVenta.Facturada, 1, 1), (e.Estado, e.Facturas, e.MovimientosDolares));
    }

    [Fact]
    public async Task ConfirmarYFacturar_ReintentoDelMismoEnvio_NoRepiteNada()
    {
        await AbrirAsync(pesos: 10_000m);
        var venta = await PresupuestoAsync(145_500m);
        var clave = Guid.NewGuid();
        var cobro = Cobro(150m);

        var primera = await Ventas().ConfirmarYFacturarAsync(venta.Id, cobro, Factura(venta.Id), clave);
        var antes = await EfectosAsync(venta.Id);

        // Doble clic, «volver» del navegador o reintento por un corte: mismo envío, otro contexto.
        var segunda = await Ventas().ConfirmarYFacturarAsync(venta.Id, cobro, Factura(venta.Id), clave);

        Assert.True(segunda.YaProcesada);
        Assert.Equal(primera.NumeroFactura, segunda.NumeroFactura);
        Assert.Equal(antes, await EfectosAsync(venta.Id));
    }

    [Fact]
    public async Task ConfirmarYFacturar_OtroEnvioSobreLaVentaYaFacturada_SeRechazaSinEfectos()
    {
        await AbrirAsync(pesos: 10_000m);
        var venta = await PresupuestoAsync(145_500m);
        await Ventas().ConfirmarYFacturarAsync(venta.Id, cobroDolares: null, Factura(venta.Id), Guid.NewGuid());
        var antes = await EfectosAsync(venta.Id);

        await Assert.ThrowsAnyAsync<Exception>(() =>
            Ventas().ConfirmarYFacturarAsync(venta.Id, cobroDolares: null, Factura(venta.Id), Guid.NewGuid()));

        Assert.Equal(antes, await EfectosAsync(venta.Id));
    }

    [Fact]
    public async Task ConfirmarYFacturar_VentaConfirmadaPorElMismoEnvioSinFactura_SoloFactura()
    {
        // Caso de recuperación: el mismo envío dejó la venta confirmada pero sin factura (camino de dos pasos anterior a esta fase).
        await AbrirAsync(pesos: 10_000m);
        var venta = await PresupuestoAsync(145_500m);
        var clave = Guid.NewGuid();
        Assert.True(await Ventas().ConfirmarVentaAsync(venta.Id, cobroDolares: null, claveOperacion: clave));
        var confirmada = await EfectosAsync(venta.Id);

        var r = await Ventas().ConfirmarYFacturarAsync(venta.Id, cobroDolares: null, Factura(venta.Id), clave);

        Assert.True(r.Facturada);
        Assert.False(r.YaProcesada);
        var e = await EfectosAsync(venta.Id);
        Assert.Equal(EstadoVenta.Facturada, e.Estado);
        Assert.Equal(1, e.Facturas);
        Assert.Equal(confirmada.MovimientosPesos, e.MovimientosPesos);
        Assert.Equal(confirmada.Stock, e.Stock);
    }

    [Fact]
    public async Task ConfirmarYFacturar_ClaveVacia_SeRechazaAntesDeTocarNada()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await PresupuestoAsync(145_500m);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Ventas().ConfirmarYFacturarAsync(venta.Id, Cobro(150m), Factura(venta.Id), Guid.Empty));

        await AsertarSinEfectosAsync(venta.Id, apertura.Id, fondo: 10_000m);
    }

    // ---- Clave idempotente reutilizada con datos incompatibles: se rechaza sin efectos (no devuelve «ya procesada» de otra operación).

    [Fact]
    public async Task ConfirmarYFacturar_ClaveDeOtraVenta_SeRechazaSinEfectos()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var primera = await PresupuestoAsync(145_500m);
        var segunda = await PresupuestoAsync(145_500m);
        var clave = Guid.NewGuid();
        await Ventas().ConfirmarYFacturarAsync(primera.Id, cobroDolares: null, Factura(primera.Id), clave);
        var antes = await EfectosAsync(segunda.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Ventas().ConfirmarYFacturarAsync(segunda.Id, cobroDolares: null, Factura(segunda.Id), clave));

        Assert.Equal(VentaService.MensajeClaveConfirmacionReutilizada, ex.Message);
        Assert.Equal(antes, await EfectosAsync(segunda.Id));
        Assert.Null(await _context.Ventas.AsNoTracking().Where(v => v.Id == segunda.Id).Select(v => v.ClaveConfirmacion).SingleAsync());
    }

    public static TheoryData<string> CobrosIncompatibles => new() { "otro-monto", "otra-clave-de-cobro", "sin-cobro", "otra-cotizacion" };

    [Theory]
    [MemberData(nameof(CobrosIncompatibles))]
    public async Task ConfirmarYFacturar_MismaClave_ConOtroCobro_SeRechazaSinEfectos(string variante)
    {
        await AbrirAsync(pesos: 10_000m);
        var venta = await PresupuestoAsync(145_500m);
        var clave = Guid.NewGuid();
        var cobro = Cobro(150m);
        await Ventas().ConfirmarYFacturarAsync(venta.Id, cobro, Factura(venta.Id), clave);
        var antes = await EfectosAsync(venta.Id);

        TheBuryProject.Services.Moneda.CobroDolaresConfirmacion? otro = variante switch
        {
            "otro-monto" => cobro with { MontoUsd = 160m },
            "otra-clave-de-cobro" => cobro with { IdempotencyKey = Guid.NewGuid() },
            "otra-cotizacion" => cobro with { CotizacionAceptadaId = CotizacionId + 1 },
            _ => null
        };
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Ventas().ConfirmarYFacturarAsync(venta.Id, otro, Factura(venta.Id), clave));

        Assert.Equal(VentaService.MensajeClaveConfirmacionReutilizada, ex.Message);
        Assert.Equal(antes, await EfectosAsync(venta.Id));
    }

    [Fact]
    public async Task ConfirmarYFacturar_MismaClave_SinCobroPrevio_YAhoraConDolares_SeRechaza()
    {
        await AbrirAsync(pesos: 10_000m);
        var venta = await PresupuestoAsync(145_500m);
        var clave = Guid.NewGuid();
        await Ventas().ConfirmarYFacturarAsync(venta.Id, cobroDolares: null, Factura(venta.Id), clave);
        var antes = await EfectosAsync(venta.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Ventas().ConfirmarYFacturarAsync(venta.Id, Cobro(150m), Factura(venta.Id), clave));

        Assert.Equal(VentaService.MensajeClaveConfirmacionReutilizada, ex.Message);
        Assert.Equal(antes, await EfectosAsync(venta.Id));
    }

    [Fact]
    public async Task ConfirmarYFacturar_MismaClave_ConOtroTipoDeFactura_SeRechaza()
    {
        await AbrirAsync(pesos: 10_000m);
        var venta = await PresupuestoAsync(145_500m);
        var clave = Guid.NewGuid();
        await Ventas().ConfirmarYFacturarAsync(venta.Id, cobroDolares: null, Factura(venta.Id), clave);
        var antes = await EfectosAsync(venta.Id);
        var otraFactura = Factura(venta.Id);
        otraFactura.Tipo = TipoFactura.C;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Ventas().ConfirmarYFacturarAsync(venta.Id, cobroDolares: null, otraFactura, clave));

        Assert.Equal(VentaService.MensajeClaveConfirmacionReutilizada, ex.Message);
        Assert.Equal(antes, await EfectosAsync(venta.Id));
    }
}
