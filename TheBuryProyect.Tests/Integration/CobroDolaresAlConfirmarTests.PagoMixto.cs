using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Etapa 2 de dolarización, decisión 4 del propietario (2026-12-14): pagos mixtos permitidos (reemplaza a D49-04). «Pesos y dólares» al confirmar:
/// el cliente entrega una parte en dólares billete y el resto en pesos en efectivo, en la misma confirmación; no queda un cobro en dólares pendiente.
/// </summary>
public sealed partial class CobroDolaresAlConfirmarTests
{
    private static CobroDolaresConfirmacion Mixto(decimal usd, Guid? clave = null) => new(usd, CotizacionId, clave ?? Guid.NewGuid(), RestoEnPesos: true);

    [Fact]
    public async Task PagoMixto_VentaEnPesos_DolaresYPesosEnLaMismaConfirmacion_SinCobroPendiente_YElCierreConcilia()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await PresupuestoAsync(145_500m);

        Assert.True(await Ventas().ConfirmarVentaAsync(venta.Id, Mixto(100m)));   // US$ 100 = $ 100.000; resto $ 45.500 en pesos

        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoVenta.Confirmada, await EstadoAsync(venta.Id));
        // Pesos: fondo 10.000 + venta 145.500 − cambio 100.000 = 55.500 (los 45.500 que el cliente pagó en pesos).
        Assert.Equal(55_500m, await _caja.CalcularSaldoActualAsync(apertura.Id));
        var recepcion = await _context.MovimientosCajaDolares.AsNoTracking().SingleAsync();
        Assert.Equal((100m, (decimal?)100_000m, (decimal?)0m), (recepcion.MontoUsd, recepcion.EquivalentePesos, recepcion.VueltoPesos));
        Assert.False(await _context.CobrosDolaresPendientes.AsNoTracking().AnyAsync());

        var cierre = await _caja.CerrarCajaAsync(
            new CerrarCajaViewModel { AperturaCajaId = apertura.Id, EfectivoContado = 55_500m, DolaresContados = 100m }, Cajero);
        Assert.False(cierre.TieneDiferencia);
        // El comprobante interno (en pesos) dice con qué se pagó la parte en dólares.
        Assert.Equal("Recibido en dólares billete: US$ 100,00 a $ 1.000,00 = $ 100.000,00.",
            await TheBuryProject.Services.Moneda.CobroEnDolaresComprobante.TextoAsync(_context, venta.Id));
    }

    [Fact]
    public void ComprobanteInterno_SinDolares_NoDiceNada_YConVueltoLoInforma()
    {
        Assert.Null(TheBuryProject.Services.Moneda.CobroEnDolaresComprobante.Texto([]));
        Assert.Equal("Recibido en dólares billete: US$ 50,00 a $ 1.000,00 = $ 50.000,00 (vuelto en pesos: $ 500,00).",
            TheBuryProject.Services.Moneda.CobroEnDolaresComprobante.Texto([new(50m, 50_000m, 500m, 1_000m)]));
        Assert.Equal("Recibido en dólares billete: US$ 30,00 = $ 31.000,00.",   // dos cotizaciones distintas: no se elige una
            TheBuryProject.Services.Moneda.CobroEnDolaresComprobante.Texto([new(10m, 10_000m, 0m, 1_000m), new(20m, 21_000m, null, 1_050m)]));
    }

    [Fact]
    public async Task PagoMixto_ConDolaresQueCubrenTodo_NoConfirmaNada_YPideDolaresBillete()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await PresupuestoAsync(145_500m);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Ventas().ConfirmarVentaAsync(venta.Id, Mixto(150m)));

        Assert.Contains("elegí «Dólares billete»", ex.Message);
        await AsertarSinEfectosAsync(venta.Id, apertura.Id, 10_000m);
    }

    [Fact]
    public async Task PagoMixto_VentaEnUsd_ParteEnDolaresALaCotizacionDelPacto_RestoEnPesos()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await CrearAsync(CodigoMoneda.USD);   // US$ 145,50 pactados = $ 145.500

        var r = await VentasUsd().ConfirmarYFacturarAsync(venta.Id, Mixto(100m), Factura(venta.Id), Guid.NewGuid());

        Assert.True(r.Facturada);
        _context.ChangeTracker.Clear();
        Assert.Equal(10_000m + 45_500m, await _caja.CalcularSaldoActualAsync(apertura.Id));
        var recepcion = await _context.MovimientosCajaDolares.AsNoTracking().SingleAsync();
        Assert.Equal((100m, (decimal?)Cotizacion, (decimal?)100_000m), (recepcion.MontoUsd, recepcion.TipoCambio, recepcion.EquivalentePesos));
        Assert.False(await _context.CobrosDolaresPendientes.AsNoTracking().AnyAsync());
    }

    [Fact]
    public async Task PagoMixto_VentaEnUsd_ConDolaresQueCubrenElPactado_NoConfirmaNada()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await CrearAsync(CodigoMoneda.USD);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => VentasUsd().ConfirmarYFacturarAsync(venta.Id, Mixto(145.50m), Factura(venta.Id), Guid.NewGuid()));

        Assert.Contains("elegí «Dólares billete»", ex.Message);
        await AsertarUsdSinEfectosAsync(venta, apertura.Id, 10_000m);
    }

    [Fact]
    public async Task PagoMixto_ReintentoConLaMismaClave_ExigeElMismoModo()
    {
        await AbrirAsync(pesos: 10_000m);
        var venta = await PresupuestoAsync(145_500m);
        var clave = Guid.NewGuid();
        var mixto = Mixto(100m);
        var primera = await Ventas().ConfirmarYFacturarAsync(venta.Id, mixto, Factura(venta.Id), clave);

        var segunda = await Ventas().ConfirmarYFacturarAsync(venta.Id, mixto, Factura(venta.Id), clave);
        Assert.True(segunda.YaProcesada);
        Assert.Equal(primera.NumeroFactura, segunda.NumeroFactura);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Ventas().ConfirmarYFacturarAsync(venta.Id, mixto with { RestoEnPesos = false }, Factura(venta.Id), clave));
        Assert.Equal(VentaService.MensajeClaveConfirmacionReutilizada, ex.Message);
    }

    [Fact]
    public async Task PagoMixto_SoloComoPrimeraRecepcionDeLaVenta()
    {
        var apertura = await AbrirAsync(pesos: 200_000m);
        var venta = await PresupuestoAsync(145_500m);
        Assert.True(await Ventas().ConfirmarVentaAsync(venta.Id, Mixto(50m)));

        // Una segunda recepción «mixta» volvería a convertir pesos ya cobrados: se rechaza.
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Dolares().RecibirAsync(
            new RecepcionDolares(apertura.Id, 20m, venta.Id, null, CotizacionId, Guid.NewGuid(), RestoEnPesos: true), Cajero));
        Assert.Contains("ya recibió dólares", ex.Message);
        Assert.Equal(1, await _context.MovimientosCajaDolares.AsNoTracking().CountAsync());
    }

    [Theory]
    [InlineData("MIX", true, true)]
    [InlineData("USD", true, false)]
    [InlineData("ARS", false, false)]
    public void Formulario_PesosYDolares_EsUnCobroEnDolaresConRestoEnPesos(string moneda, bool dolares, bool mixto)
    {
        var formulario = new CobroDolaresFormulario { Moneda = moneda, MontoUsd = 10m, CotizacionId = CotizacionId, Clave = Guid.NewGuid() };

        Assert.Equal(dolares, formulario.EligioDolares);
        Assert.Equal(mixto, formulario.ACobro()?.RestoEnPesos ?? false);
    }
}
