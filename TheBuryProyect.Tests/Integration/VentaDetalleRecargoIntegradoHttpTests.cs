using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// P9-A (decisión del propietario, 2026-12-15): en una venta con recargo que nace de una cotización, el detalle mostraba el recargo
/// nominal del plan con centavos (medido en V2: $516.037,13 contra $516.037,00 del comprobante, con el mismo total) y, con envío o
/// armado, lo repetía en dos renglones. Debe mostrar el recargo que integra el total (el mismo que el comprobante) una sola vez,
/// sin cambiar ningún importe guardado ni cobrado. Recorre la pila real: conversión, confirmación, factura, detalle y comprobante.
/// </summary>
[Collection("HttpIntegration.4")]
public class VentaDetalleRecargoIntegradoHttpTests
{
    // Con envío: 2 × $1.000 de productos + $1.500 de envío incluido; recargo del plan +12,33 % = $431,55 nominal.
    // Sin envío: $2.000 de productos; recargo nominal $246,60.
    [Theory]
    [InlineData(true, 3_500, 431.55)]
    [InlineData(false, 2_000, 246.60)]
    public async Task VentaDeCotizacionConRecargoDelPlan_ElDetalleMuestraElRecargoDelComprobanteUnaSolaVez(bool conEnvio, int baseOperacion, double nominalEsperado)
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.SeedTestUserAsync();
        using var client = factory.CreateClient();
        var cotizacionId = await SembrarCotizacionAsync(factory, conEnvio);

        var conversion = await client.PostAsJsonAsync($"/api/cotizacion/{cotizacionId}/conversion/convertir",
            new CotizacionConversionRequest { ConfirmarVenta = true, Facturar = true, ConfirmarAdvertencias = true, EnvioDomicilio = "Calle 1" });
        Assert.True(conversion.IsSuccessStatusCode, await conversion.Content.ReadAsStringAsync());
        var resultado = await conversion.Content.ReadFromJsonAsync<CotizacionConversionResultado>();
        Assert.True(resultado!.Facturada, resultado.MensajeConfirmacion);

        int ventaId, facturaId;
        decimal total, nominal;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var venta = await db.Ventas.Include(v => v.DatosTarjeta).Include(v => v.Facturas).Include(v => v.Envio).AsNoTracking().SingleAsync();
            Assert.Equal(conEnvio, venta.Envio is { IncluidoEnTotal: true, CostoEnvio: 1_500m });
            (ventaId, facturaId, total, nominal) = (venta.Id, venta.Facturas.Single().Id, venta.Total, venta.DatosTarjeta!.MontoAjustePagoAplicado!.Value);
        }
        var integrado = total - baseOperacion;
        // Precondición del defecto: el monto guardado del plan tiene centavos que el total, redondeado a pesos, no incluye.
        Assert.Equal((decimal)nominalEsperado, nominal);
        Assert.NotEqual(nominal, integrado);

        var comprobante = await HtmlAsync(client, $"/Venta/ComprobanteFactura?facturaId={facturaId}");
        var detalle = await HtmlAsync(client, $"/Venta/Details/{ventaId}");

        var delComprobante = Importe(Regex.Match(comprobante, @"Recargo del medio de pago incluido:[^<]*</span><strong>([^<]+)</strong>"));
        Assert.Equal(integrado, delComprobante);

        var renglonPlan = Regex.Match(detalle, @"data-ajuste-plan[^>]*>\s*<span[^>]*>([^<]*)</span>\s*<span[^>]*>([^<]*)</span>");
        Assert.True(renglonPlan.Success, "falta el renglón del plan");
        Assert.Single(Regex.Matches(detalle, "data-ajuste-plan"));
        if (conEnvio)
        {
            // Una sola vez y con el importe del comprobante: en el desglose de la operación (productos, envío y recargo suman el
            // total); el renglón del plan solo indica el porcentaje.
            Assert.Equal(integrado, Importe(Regex.Match(detalle, @"id=""venta-op-recargo""[^>]*>([^<]+)<")));
            Assert.DoesNotContain("$", renglonPlan.Groups[2].Value);
            Assert.Contains("12,33", renglonPlan.Groups[2].Value.Replace('.', ','));
        }
        else
        {
            // Sin servicios no hay desglose: el renglón del plan muestra el importe que integra el total.
            Assert.DoesNotContain("venta-op-recargo", detalle);
            Assert.Equal(integrado, Importe(Regex.Match(renglonPlan.Groups[2].Value, "(.+)")));
        }
        Assert.DoesNotContain(MontoSinSimbolo(nominal), detalle);
    }

    private static async Task<int> SembrarCotizacionAsync(CustomWebApplicationFactory factory, bool conEnvio)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var medio = new ConfiguracionPago { TipoPago = TipoPago.TarjetaCredito, Nombre = "Tarjeta de crédito", Activo = true };
        var tarjeta = new ConfiguracionTarjeta
        {
            ConfiguracionPago = medio, NombreTarjeta = "Visa P9", TipoTarjeta = TipoTarjeta.Credito, Activa = true,
            PermiteCuotas = true, CantidadMaximaCuotas = 3, TipoCuota = TipoCuotaTarjeta.SinInteres
        };
        var plan = new ConfiguracionPagoPlan
        {
            ConfiguracionPago = medio, ConfiguracionTarjeta = tarjeta, TipoPago = TipoPago.TarjetaCredito, CantidadCuotas = 3,
            AjustePorcentaje = 12.33m, Etiqueta = "3 cuotas", Activo = true
        };
        var producto = new Producto { Codigo = "P9", Nombre = "Mesa P9", PrecioVenta = 1000m, StockActual = 10,
            Categoria = new Categoria { Nombre = "Muebles" }, Marca = new Marca { Nombre = "Prueba" } };
        var apertura = new AperturaCaja { Caja = new Caja { Codigo = "P9", Nombre = "Caja P9", Estado = EstadoCaja.Abierta }, UsuarioApertura = "testuser" };
        db.AddRange(medio, tarjeta, plan, producto, apertura);
        await db.SaveChangesAsync();

        var cotizacion = new Cotizacion
        {
            Numero = "COT-P9", NombreClienteLibre = "Ana Libre", DniClienteLibre = "30111222", TelefonoClienteLibre = "1122334455",
            MedioPagoSeleccionado = CotizacionMedioPagoTipo.TarjetaCredito, PlanSeleccionado = "Visa P9 · 3 cuotas", CantidadCuotasSeleccionada = 3,
            TieneEnvio = conEnvio, CostoEnvio = conEnvio ? 1_500m : null, TipoEnvio = conEnvio ? TipoServicioVenta.EnvioCiudad : null,
            EnvioIncluidoEnTotal = true, TotalBase = conEnvio ? 3_500m : 2_000m, Subtotal = 2_000m,
            Detalles = { new CotizacionDetalle { ProductoId = producto.Id, NombreProductoSnapshot = producto.Nombre,
                CodigoProductoSnapshot = producto.Codigo, PrecioUnitarioSnapshot = 1000m, Cantidad = 2, Subtotal = 2_000m } }
        };
        db.Cotizaciones.Add(cotizacion);
        await db.SaveChangesAsync();
        return cotizacion.Id;
    }

    private static async Task<string> HtmlAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        var html = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url}: {(int)response.StatusCode}");
        return WebUtility.HtmlDecode(html);
    }

    /// <summary>Importe de un texto con formato de moneda, con coma o punto decimal.</summary>
    private static decimal Importe(Match m)
    {
        Assert.True(m.Success, "no se encontró el importe");
        var digitos = Regex.Replace(m.Groups[1].Value, @"[^\d,.\-]", "");
        var decimalSep = digitos.LastIndexOfAny(new[] { ',', '.' });
        var normalizado = decimalSep < 0 ? digitos
            : Regex.Replace(digitos[..decimalSep], @"[,.]", "") + "." + digitos[(decimalSep + 1)..];
        return decimal.Parse(normalizado, CultureInfo.InvariantCulture);
    }

    private static string MontoSinSimbolo(decimal monto) => monto.ToString("N2", CultureInfo.GetCultureInfo("es-AR"));
}
