using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// O-1 (aceptación del propietario, 2026-12-15), flujo «Confirmar Mi Venta»: con una tarjeta «con interés» sin tasa mensual cuyo recargo
/// sale de sus planes (1, 3 y 6 cuotas con +5 %, +12 % y +20 %), la cotización en 3 cuotas se convertía pero la venta quedaba sin
/// confirmar («el medio de pago requiere datos de tarjeta»): guardar los datos de tarjeta exigía la tasa aunque el plan ya define el
/// recargo. Recorre la pila real (conversión, guardado de tarjeta, confirmación, factura y caja) por HTTP.
/// </summary>
[Collection("HttpIntegration.4")]
public class TarjetaConInteresSinTasaConversionHttpTests
{
    [Fact]
    public async Task CotizacionEnTresCuotas_ConTarjetaConInteresSinTasaYConPlanes_SeConfirmaYFacturaConElRecargoDelPlan()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.SeedTestUserAsync();
        using var client = factory.CreateClient();
        int cotizacionId, plan3Id, aperturaId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var medio = new ConfiguracionPago { TipoPago = TipoPago.TarjetaCredito, Nombre = "Tarjeta de crédito", Activo = true };
            var tarjeta = new ConfiguracionTarjeta
            {
                ConfiguracionPago = medio, NombreTarjeta = "Tarjeta Planes", TipoTarjeta = TipoTarjeta.Credito, Activa = true,
                PermiteCuotas = true, CantidadMaximaCuotas = 6, TipoCuota = TipoCuotaTarjeta.ConInteres, TasaInteresesMensual = null
            };
            ConfiguracionPagoPlan Plan(int cuotas, decimal ajuste) => new()
            {
                ConfiguracionPago = medio, ConfiguracionTarjeta = tarjeta, TipoPago = TipoPago.TarjetaCredito, CantidadCuotas = cuotas,
                AjustePorcentaje = ajuste, Etiqueta = $"{cuotas} cuotas +{ajuste}", Activo = true, Orden = cuotas
            };
            var plan3 = Plan(3, 12m);
            var producto = new Producto { Codigo = "O1", Nombre = "Heladera O-1", PrecioVenta = 1000m, StockActual = 10,
                Categoria = new Categoria { Nombre = "Línea blanca" }, Marca = new Marca { Nombre = "Prueba" } };
            var apertura = new AperturaCaja { Caja = new Caja { Codigo = "O1", Nombre = "Caja O-1", Estado = EstadoCaja.Abierta }, UsuarioApertura = "testuser" };
            db.AddRange(medio, tarjeta, Plan(1, 5m), plan3, Plan(6, 20m), producto, apertura);
            await db.SaveChangesAsync();
            var cotizacion = new Cotizacion
            {
                Numero = "COT-O1", NombreClienteLibre = "Ana Libre", DniClienteLibre = "30111222", TelefonoClienteLibre = "1122334455",
                MedioPagoSeleccionado = CotizacionMedioPagoTipo.TarjetaCredito, PlanSeleccionado = "Tarjeta Planes · 3 cuotas",
                CantidadCuotasSeleccionada = 3, TotalBase = 2000m, Subtotal = 2000m,
                Detalles = { new CotizacionDetalle { ProductoId = producto.Id, NombreProductoSnapshot = producto.Nombre,
                    CodigoProductoSnapshot = producto.Codigo, PrecioUnitarioSnapshot = 1000m, Cantidad = 2, Subtotal = 2000m } }
            };
            db.Cotizaciones.Add(cotizacion);
            await db.SaveChangesAsync();
            (cotizacionId, plan3Id, aperturaId) = (cotizacion.Id, plan3.Id, apertura.Id);
        }

        var request = new CotizacionConversionRequest { ConfirmarVenta = true, Facturar = true, ConfirmarAdvertencias = true };
        var response = await client.PostAsJsonAsync($"/api/cotizacion/{cotizacionId}/conversion/convertir", request);

        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var resultado = await response.Content.ReadFromJsonAsync<CotizacionConversionResultado>();
        Assert.True(resultado!.VentaConfirmada, resultado.MensajeConfirmacion);
        Assert.True(resultado.Facturada, resultado.MensajeConfirmacion);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var venta = await db.Ventas.Include(v => v.DatosTarjeta).Include(v => v.Facturas).SingleAsync();
            Assert.Equal(2_240m, venta.Total);
            var datos = venta.DatosTarjeta!;
            Assert.Equal((plan3Id, 3, 12m, 240m), (datos.ConfiguracionPagoPlanId, datos.CantidadCuotas, datos.PorcentajeAjustePagoAplicado, datos.MontoAjustePagoAplicado));
            Assert.Null(datos.TasaInteres);
            Assert.Single(venta.Facturas);
            Assert.Equal(venta.TotalACobrar, (await db.MovimientosCaja.SingleAsync(m => m.VentaId == venta.Id && m.AperturaCajaId == aperturaId)).Monto);
        }
    }
}
