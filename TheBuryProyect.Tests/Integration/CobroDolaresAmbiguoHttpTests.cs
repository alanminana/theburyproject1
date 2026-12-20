using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// «1.500» como dólares billete puede ser 1,5 o 1500. Solicitud directa (sin navegador) a las tres entradas que confirman con moneda de
/// cobro: Venta/Edit, Venta/Confirmacion y api/cotizacion/{id}/conversion/convertir. Si se eligieron dólares no se confirma nada; si se
/// cobra en pesos, ese campo no se usa y no bloquea. La compuerta real no abre acá (Testing + SQLite): se reemplaza solo en esta fábrica.
/// </summary>
[Collection("HttpIntegration.2")]
public class CobroDolaresAmbiguoHttpTests : IClassFixture<CobroDolaresAmbiguoHttpTests.FabricaConDolares>, IAsyncLifetime
{
    private const decimal Cotizacion = 2_000m;
    private const int CotizacionId = 77;
    private const string TestUser = "testuser";
    private static int _contador;

    private readonly FabricaConDolares _factory;

    public CobroDolaresAmbiguoHttpTests(FabricaConDolares factory) => _factory = factory;

    public sealed class FabricaConDolares : CustomWebApplicationFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(s =>
            {
                s.AddSingleton<IPermisosDolares, CompuertaAbierta>();
                s.AddScoped<ICotizacionDeudaProvider, CotizacionFija>();
            });
        }
    }

    private sealed class CompuertaAbierta : IPermisosDolares
    {
        public string? MotivoSinCajaDolares() => null;
        public string? MotivoSinPactarDolares() => null;
    }

    private sealed class CotizacionFija : ICotizacionDeudaProvider
    {
        public Task<CotizacionDeuda?> ObtenerAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<CotizacionDeuda?>(new CotizacionDeuda(Cotizacion, CotizacionId, DateTime.UtcNow, EstadoCotizacionDolar.Vigente));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        await ConContextoAsync(async c =>
        {
            if (await c.AperturasCaja.AnyAsync(a => !a.Cerrada && a.UsuarioApertura == TestUser)) return 0;
            c.AperturasCaja.Add(new AperturaCaja
            {
                Caja = new Caja { Codigo = "CAJA-USD-AMB", Nombre = "Caja dólares ambiguos", Estado = EstadoCaja.Abierta },
                UsuarioApertura = TestUser, MontoInicial = 100_000m
            });
            return await c.SaveChangesAsync();
        });
    }

    // ------------------------------------------------------------------ Venta/Edit y Venta/Confirmacion (formulario)

    public static TheoryData<string, string, string> EntradasConAmbiguo()
    {
        var datos = new TheoryData<string, string, string>();
        foreach (var entrada in new[] { "Edit", "Confirmacion" })
            foreach (var accion in new[] { "confirmar", "confirmar-facturar" })
                foreach (var texto in new[] { "1.500", "1,500" })
                    datos.Add(entrada, accion, texto);
        return datos;
    }

    // US$ 1,50 × 2.000 = $ 3.000: el importe mal leído alcanza justo para confirmar la venta, que es el peor caso.
    [Theory]
    [MemberData(nameof(EntradasConAmbiguo))]
    public async Task EnDolares_ConImporteAmbiguo_NoConfirmaNiGuardaNada(string entrada, string accion, string texto)
    {
        var venta = await SembrarVentaAsync(total: 3_000m);
        var antes = await FotoAsync(venta);
        using var client = _factory.CreateAuthenticatedClient();

        var html = await EnviarAsync(client, entrada, venta, accion, "USD", texto);

        Assert.Equal(antes, await FotoAsync(venta));
        Assert.Contains($"El valor \"{texto}\" es ambiguo", html);
    }

    [Theory]
    [MemberData(nameof(EntradasConAmbiguo))]
    public async Task EnPesos_ElImporteEnDolaresSinUsar_NoBloquea(string entrada, string accion, string texto)
    {
        var venta = await SembrarVentaAsync(total: 3_000m);
        using var client = _factory.CreateAuthenticatedClient();

        var html = await EnviarAsync(client, entrada, venta, accion, "ARS", texto);

        var foto = await FotoAsync(venta);
        Assert.Equal((accion == "confirmar" ? EstadoVenta.Confirmada : EstadoVenta.Facturada, 99m, 1, (decimal?)null),
            (foto.Estado, foto.Stock, foto.MovimientosPesos, foto.DolaresRecibidos));
        Assert.DoesNotContain("es ambiguo", html);
    }

    [Theory]
    [InlineData("Edit", "1.500,00", 1500)]
    [InlineData("Edit", "1500", 1500)]
    [InlineData("Edit", "15,5", 15.5)]
    [InlineData("Edit", "1.50", 1.5)]
    [InlineData("Confirmacion", "1.500,00", 1500)]
    [InlineData("Confirmacion", "1500", 1500)]
    [InlineData("Confirmacion", "15,5", 15.5)]
    [InlineData("Confirmacion", "1.50", 1.5)]
    public async Task EnDolares_ConImporteClaro_ConfirmaYRecibeEseImporte(string entrada, string texto, double esperado)
    {
        var usd = (decimal)esperado;
        var venta = await SembrarVentaAsync(total: usd * Cotizacion);
        using var client = _factory.CreateAuthenticatedClient();

        await EnviarAsync(client, entrada, venta, "confirmar", "USD", texto);

        var foto = await FotoAsync(venta);
        Assert.Equal((EstadoVenta.Confirmada, (decimal?)usd), (foto.Estado, foto.DolaresRecibidos));
    }

    // El reintento del mismo envío no vuelve a mirar el importe: la venta ya quedó confirmada con esa clave.
    [Theory]
    [InlineData("Edit")]
    [InlineData("Confirmacion")]
    public async Task ReintentoDelMismoEnvio_NoSeRepiteNiSeRechazaPorElImporte(string entrada)
    {
        var venta = await SembrarVentaAsync(total: 3_000m);
        using var client = _factory.CreateAuthenticatedClient();
        var clave = Guid.NewGuid();
        await EnviarAsync(client, entrada, venta, "confirmar", "USD", "1.50", clave);
        var confirmada = await FotoAsync(venta);
        Assert.Equal((EstadoVenta.Confirmada, (decimal?)1.5m), (confirmada.Estado, confirmada.DolaresRecibidos));

        var html = await EnviarAsync(client, entrada, venta, "confirmar", "USD", "1.500", clave);

        Assert.Equal(confirmada, await FotoAsync(venta));
        Assert.Contains("no se repitió nada", html);
    }

    // ------------------------------------------------------------------ api/cotizacion/{id}/conversion/convertir (JSON)

    [Theory]
    [InlineData("""{"moneda":"USD","montoUsd":"1.500",#}""", false)]
    [InlineData("""{"moneda":"USD","montoUsd":"1.500",#}""", true)]
    [InlineData("""{"montoUsd":"1.500",#,"moneda":"usd"}""", false)]
    [InlineData("""{"Moneda":"USD","MontoUsd":"1\u002e500",#}""", false)]
    [InlineData("""{"moneda":"USD","montoUsd":"1,500",#}""", false)]
    public async Task Conversion_EnDolares_ConTextoAmbiguo_400SinCrearLaVenta(string cobro, bool facturar)
    {
        var cotizacion = await SembrarCotizacionAsync(total: 3_000m);
        using var client = _factory.CreateAuthenticatedClient();

        var (codigo, cuerpo) = await ConvertirAsync(client, cotizacion.Id, cobro, facturar);

        Assert.Equal(new FotoConversion(EstadoCotizacion.Emitida, null, 100m, null), await FotoConversionAsync(cotizacion));
        Assert.Equal(HttpStatusCode.BadRequest, codigo);
        Assert.Contains(cobro.Contains("1,500") ? "montoUsd" : "es ambiguo", cuerpo);
    }

    [Theory]
    [InlineData("""{"moneda":"ARS","montoUsd":"1.500",#}""")]
    [InlineData("""{"montoUsd":"1.500",#}""")]
    public async Task Conversion_EnPesos_ElImporteEnDolaresSinUsar_NoBloquea(string cobro)
    {
        var cotizacion = await SembrarCotizacionAsync(total: 3_000m);
        using var client = _factory.CreateAuthenticatedClient();

        var (codigo, cuerpo) = await ConvertirAsync(client, cotizacion.Id, cobro);

        Assert.True(codigo == HttpStatusCode.OK, cuerpo);
        Assert.Equal(new FotoConversion(EstadoCotizacion.ConvertidaAVenta, EstadoVenta.Confirmada, 99m, null), await FotoConversionAsync(cotizacion));
    }

    // El cliente real (moneda-cobro.js) manda un número JSON, que no es ambiguo; los textos claros siguen como hasta ahora.
    [Theory]
    [InlineData("1.500", 1.5)]
    [InlineData("1.5", 1.5)]
    [InlineData("1500", 1500)]
    [InlineData("\"1500\"", 1500)]
    [InlineData("\"15.5\"", 15.5)]
    public async Task Conversion_EnDolares_ConNumeroOTextoClaro_ConfirmaYRecibeEseImporte(string montoJson, double esperado)
    {
        var usd = (decimal)esperado;
        var cotizacion = await SembrarCotizacionAsync(total: usd * Cotizacion);
        using var client = _factory.CreateAuthenticatedClient();

        var (codigo, cuerpo) = await ConvertirAsync(client, cotizacion.Id, $$"""{"moneda":"USD","montoUsd":{{montoJson}},#}""");

        Assert.True(codigo == HttpStatusCode.OK, cuerpo);
        Assert.Equal(new FotoConversion(EstadoCotizacion.ConvertidaAVenta, EstadoVenta.Confirmada, 99m, usd), await FotoConversionAsync(cotizacion));
    }

    // ------------------------------------------------------------------ datos y envíos

    private sealed record VentaSembrada(int Id, int ProductoId, int ClienteId, decimal Total);

    private sealed record Foto(EstadoVenta Estado, string? Observaciones, decimal Stock, int MovimientosPesos, decimal? DolaresRecibidos, int Facturas);

    private sealed record CotizacionSembrada(int Id, int ProductoId);

    private sealed record FotoConversion(EstadoCotizacion Cotizacion, EstadoVenta? Venta, decimal Stock, decimal? DolaresRecibidos);

    private static async Task<Producto> ProductoAsync(AppDbContext c, decimal precio)
    {
        var n = Interlocked.Increment(ref _contador);
        var producto = new Producto
        {
            Codigo = $"AMB{n}", Nombre = $"Producto ambiguo {n}", PrecioCompra = 100m, PrecioVenta = precio, PorcentajeIVA = 0m, StockActual = 100m,
            Activo = true, Categoria = new Categoria { Codigo = $"CAM{n}", Nombre = $"Categoría ambigua {n}", Activo = true },
            Marca = new Marca { Codigo = $"MAM{n}", Nombre = $"Marca ambigua {n}", Activo = true }
        };
        c.Productos.Add(producto);
        await c.SaveChangesAsync();
        return producto;
    }

    private static Cliente NuevoCliente() => new()
    {
        Nombre = "Dolar", Apellido = "AMBIGUO", NumeroDocumento = $"77{Interlocked.Increment(ref _contador):000000}", Telefono = "1111-2222", Domicilio = "Calle 77"
    };

    private Task<VentaSembrada> SembrarVentaAsync(decimal total) => ConContextoAsync(async c =>
    {
        var producto = await ProductoAsync(c, total);
        var cliente = NuevoCliente();
        var venta = new Venta
        {
            Cliente = cliente, Numero = $"VAMB-{producto.Id}", FechaVenta = DateTime.UtcNow, Estado = EstadoVenta.Presupuesto, TipoPago = TipoPago.Efectivo,
            Subtotal = total, Total = total, EstadoAutorizacion = EstadoAutorizacionVenta.NoRequiere, Observaciones = "original"
        };
        venta.Detalles.Add(new VentaDetalle
        {
            ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = total, Subtotal = total, SubtotalFinalNeto = total, SubtotalFinal = total
        });
        c.Ventas.Add(venta);
        await c.SaveChangesAsync();
        return new VentaSembrada(venta.Id, producto.Id, cliente.Id, total);
    });

    private Task<CotizacionSembrada> SembrarCotizacionAsync(decimal total) => ConContextoAsync(async c =>
    {
        var producto = await ProductoAsync(c, total);
        var cotizacion = new Cotizacion
        {
            Numero = $"CAMB-{producto.Id}", Cliente = NuevoCliente(), MedioPagoSeleccionado = CotizacionMedioPagoTipo.Efectivo, TotalBase = total, Subtotal = total,
            Detalles = { new CotizacionDetalle
            {
                ProductoId = producto.Id, NombreProductoSnapshot = producto.Nombre, CodigoProductoSnapshot = producto.Codigo,
                PrecioUnitarioSnapshot = total, Cantidad = 1, Subtotal = total
            } }
        };
        c.Cotizaciones.Add(cotizacion);
        await c.SaveChangesAsync();
        return new CotizacionSembrada(cotizacion.Id, producto.Id);
    });

    private Task<Foto> FotoAsync(VentaSembrada venta) => ConContextoAsync(async c =>
    {
        var v = await c.Ventas.AsNoTracking().SingleAsync(x => x.Id == venta.Id);
        return new Foto(v.Estado, v.Observaciones,
            await c.Productos.Where(p => p.Id == venta.ProductoId).Select(p => p.StockActual).SingleAsync(),
            await c.MovimientosCaja.CountAsync(m => m.VentaId == venta.Id && m.Concepto != ConceptoMovimientoCaja.CambioMoneda),
            (await c.MovimientosCajaDolares.Where(m => m.VentaId == venta.Id).Select(m => (decimal?)m.MontoUsd).ToListAsync()).SingleOrDefault(),
            await c.Facturas.CountAsync(f => f.VentaId == venta.Id));
    });

    private Task<FotoConversion> FotoConversionAsync(CotizacionSembrada cotizacion) => ConContextoAsync(async c =>
    {
        var guardada = await c.Cotizaciones.AsNoTracking().SingleAsync(x => x.Id == cotizacion.Id);
        var venta = await c.Ventas.AsNoTracking().SingleOrDefaultAsync(v => v.Detalles.Any(d => d.ProductoId == cotizacion.ProductoId));
        return new FotoConversion(guardada.Estado, venta?.Estado,
            await c.Productos.Where(p => p.Id == cotizacion.ProductoId).Select(p => p.StockActual).SingleAsync(),
            venta is null ? null : (await c.MovimientosCajaDolares.Where(m => m.VentaId == venta.Id).Select(m => (decimal?)m.MontoUsd).ToListAsync()).SingleOrDefault());
    });

    /// <summary>Envía el formulario y devuelve el HTML que termina viendo el operador (sigue la redirección, si la hay).</summary>
    private async Task<string> EnviarAsync(
        HttpClient client, string entrada, VentaSembrada venta, string accion, string moneda, string montoUsd, Guid? clave = null)
    {
        // La pantalla de detalle sirve el token aunque la venta ya esté confirmada (reintento).
        var token = Regex.Match(await client.GetStringAsync($"/Venta/Details/{venta.Id}"), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        var form = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token),
            ["accionConfirmacion"] = accion, ["tipoFactura"] = "B", ["claveConfirmacion"] = (clave ?? Guid.NewGuid()).ToString(),
            ["CobroDolares.Moneda"] = moneda, ["CobroDolares.MontoUsd"] = montoUsd,
            ["CobroDolares.CotizacionId"] = CotizacionId.ToString(), ["CobroDolares.Clave"] = Guid.NewGuid().ToString()
        };
        if (entrada == "Edit")
        {
            var total = venta.Total.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            form["RowVersion"] = Convert.ToBase64String(await ConContextoAsync(c => c.Ventas.Where(v => v.Id == venta.Id).Select(v => v.RowVersion).SingleAsync()));
            foreach (var (campo, valor) in new[]
                     {
                         ("Id", venta.Id.ToString()), ("ClienteId", venta.ClienteId.ToString()), ("FechaVenta", DateTime.UtcNow.ToString("yyyy-MM-dd")),
                         ("Estado", ((int)EstadoVenta.Presupuesto).ToString()), ("TipoPago", ((int)TipoPago.Efectivo).ToString()), ("Observaciones", "editada"),
                         ("Detalles[0].ProductoId", venta.ProductoId.ToString()), ("Detalles[0].Cantidad", "1"),
                         ("Detalles[0].PrecioUnitario", total), ("Detalles[0].Subtotal", total)
                     })
                form[campo] = valor;
        }
        else
        {
            var pantalla = await client.GetAsync($"/Venta/Confirmacion/{venta.Id}");
            form["huella"] = pantalla.StatusCode == HttpStatusCode.OK
                ? Regex.Match(await pantalla.Content.ReadAsStringAsync(), "name=\"huella\" value=\"([0-9a-f]{64})\"").Groups[1].Value
                : new string('a', 64);
        }

        var respuesta = await client.PostAsync($"/Venta/{entrada}/{venta.Id}", new FormUrlEncodedContent(form));
        if (respuesta.StatusCode == HttpStatusCode.Redirect)
            respuesta = await client.GetAsync(respuesta.Headers.Location);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private static async Task<(HttpStatusCode Codigo, string Cuerpo)> ConvertirAsync(HttpClient client, int cotizacionId, string cobro, bool facturar = false)
    {
        var cobroCompleto = cobro.Replace("#", $"\"cotizacionId\":{CotizacionId},\"clave\":\"{Guid.NewGuid()}\"");
        var json = $"{{\"confirmarVenta\":true,\"confirmarAdvertencias\":true,\"facturar\":{(facturar ? "true" : "false")},\"cobroDolares\":{cobroCompleto}}}";
        var respuesta = await client.PostAsync($"/api/cotizacion/{cotizacionId}/conversion/convertir", new StringContent(json, Encoding.UTF8, "application/json"));
        return (respuesta.StatusCode, Regex.Unescape(await respuesta.Content.ReadAsStringAsync()));
    }

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = _factory.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
