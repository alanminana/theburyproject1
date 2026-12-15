using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// A4: importes y porcentajes enviados como texto en un cuerpo JSON. Las opciones JSON web leen "1.500" como 1,5 sin aviso, cuando quien
/// lo escribió pudo querer 1500. Solicitud directa (sin navegador: las pantallas mandan números) a cada endpoint con importes en el cuerpo:
/// el texto ambiguo es un 400 con el mensaje y sin efecto (nada calculado, simulado, guardado ni aplicado); un número sigue igual que antes.
/// </summary>
[Collection("HttpIntegration.3")]
public class ImportesJsonAmbiguosHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static int _contador;

    private readonly CustomWebApplicationFactory _factory;

    public ImportesJsonAmbiguosHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public Task InitializeAsync() => _factory.SeedTestUserAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // ------------------------------------------------------------------ api/ventas/CalcularTotalesVenta

    private static string CuerpoTotales(int productoId, string precio = "1000", string descuento = "0", string descuentoGeneral = "0") =>
        $$"""{"detalles":[{"productoId":{{productoId}},"cantidad":2,"precioUnitario":{{precio}},"descuento":{{descuento}}}],"descuentoGeneral":{{descuentoGeneral}},"descuentoEsPorcentaje":true,"tipoPago":0}""";

    [Theory]
    [InlineData("precio", "1.500")]
    [InlineData("precio", "1,500")]
    [InlineData("descuento", "1.500")]
    [InlineData("general", "1.500")]
    [InlineData("general", "-1.500")]
    public async Task VentaTotales_ConTextoAmbiguo_400ConMensajeYSinCalcular(string campo, string texto)
    {
        var producto = await SembrarProductoAsync();
        using var client = _factory.CreateAuthenticatedClient();
        var valor = $"\"{texto}\"";

        var (codigo, cuerpo) = await PostJsonAsync(client, "/api/ventas/CalcularTotalesVenta", campo switch
        {
            "precio" => CuerpoTotales(producto.Id, precio: valor),
            "descuento" => CuerpoTotales(producto.Id, descuento: valor),
            _ => CuerpoTotales(producto.Id, descuentoGeneral: valor)
        });

        AssertRechazado(codigo, cuerpo, texto);
        Assert.DoesNotContain("\"total\"", cuerpo);
    }

    [Theory]
    [InlineData("1500", 3000)]
    [InlineData("\"1500\"", 3000)]
    [InlineData("1.500", 3)]
    public async Task VentaTotales_ConNumeroOTextoClaro_CalculaComoAntes(string precio, int total)
    {
        var producto = await SembrarProductoAsync();
        using var client = _factory.CreateAuthenticatedClient();

        var (codigo, cuerpo) = await PostJsonAsync(client, "/api/ventas/CalcularTotalesVenta", CuerpoTotales(producto.Id, precio: precio));

        Assert.True(codigo == HttpStatusCode.OK, cuerpo);
        Assert.Equal(total, JsonDocument.Parse(cuerpo).RootElement.GetProperty("total").GetDecimal());
    }

    // ------------------------------------------------------------------ CambiosPrecios/SimularCambioRapido y AplicarRapido (sin [ApiController])

    private static string CuerpoRapido(Sembrado sembrado, string porcentaje) =>
        $$"""{"modo":"seleccionados","porcentaje":{{porcentaje}},"productoIds":[{{sembrado.Id}}],"listasPrecioIds":[{{sembrado.ListaId}}]}""";

    [Theory]
    [InlineData("SimularCambioRapido", "1.500")]
    [InlineData("SimularCambioRapido", "1,500")]
    [InlineData("AplicarRapido", "1.500")]
    [InlineData("AplicarRapido", "-1.500")]
    public async Task CambioRapido_ConPorcentajeAmbiguo_400ConMensajeSinSimularNiAplicar(string accion, string texto)
    {
        var producto = await SembrarProductoAsync();
        var antes = await FotoPreciosAsync(producto);
        using var client = _factory.CreateAuthenticatedClient();

        var (codigo, cuerpo) = await PostJsonAsync(client, $"/CambiosPrecios/{accion}", CuerpoRapido(producto, $"\"{texto}\""));

        AssertRechazado(codigo, cuerpo, texto);
        Assert.Equal(antes, await FotoPreciosAsync(producto));
    }

    [Theory]
    [InlineData("SimularCambioRapido")]
    [InlineData("AplicarRapido")]
    public async Task CambioRapido_ConPorcentajeNumero_SigueComoAntes(string accion)
    {
        var producto = await SembrarProductoAsync();
        var antes = await FotoPreciosAsync(producto);
        using var client = _factory.CreateAuthenticatedClient();

        var (codigo, cuerpo) = await PostJsonAsync(client, $"/CambiosPrecios/{accion}", CuerpoRapido(producto, "10"));

        Assert.True(codigo == HttpStatusCode.OK, cuerpo);
        Assert.True(JsonDocument.Parse(cuerpo).RootElement.GetProperty("success").GetBoolean(), cuerpo);
        Assert.Equal(antes.Lotes + 1, (await FotoPreciosAsync(producto)).Lotes);
    }

    // ------------------------------------------------------------------ Catalogo/SimularCambioPrecios y AplicarCambioPrecioDirecto (JSON)

    private static string CuerpoSimulacion(int productoId, string valor) =>
        $$"""{"nombre":"A4","tipoCambio":"Porcentaje","valor":{{valor}},"listasIds":[],"categoriasIds":[],"marcasIds":[],"productosIds":[{{productoId}}],"redondeo":"none"}""";

    private static string CuerpoDirecto(int productoId, string valor) =>
        $$"""{"alcance":"seleccionados","valorPorcentaje":{{valor}},"productoIdsText":"{{productoId}}","tipoCambio":"porcentaje","redondeo":"none","motivo":"A4","cantidadEsperada":1}""";

    [Theory]
    [InlineData("SimularCambioPrecios", "1.500")]
    [InlineData("SimularCambioPrecios", "1,500")]
    [InlineData("AplicarCambioPrecioDirecto", "1.500")]
    [InlineData("AplicarCambioPrecioDirecto", "12,345")]
    public async Task CatalogoPrecios_ConValorAmbiguo_400ConElMensajeEnErrorYSinAplicar(string accion, string texto)
    {
        var producto = await SembrarProductoAsync();
        var antes = await FotoPreciosAsync(producto);
        using var client = _factory.CreateAuthenticatedClient();
        var valor = $"\"{texto}\"";

        var (codigo, cuerpo) = await PostJsonAsync(client, $"/Catalogo/{accion}",
            accion == "SimularCambioPrecios" ? CuerpoSimulacion(producto.Id, valor) : CuerpoDirecto(producto.Id, valor));

        AssertRechazado(codigo, cuerpo, texto);
        // La pantalla (precio-aumento-modal.js) muestra la propiedad «error»: ahí tiene que estar el motivo.
        Assert.StartsWith($"El valor \"{texto}\" es ambiguo", JsonDocument.Parse(cuerpo).RootElement.GetProperty("error").GetString());
        Assert.Equal(antes, await FotoPreciosAsync(producto));
    }

    [Fact]
    public async Task CatalogoSimular_ConValorNumero_SimulaComoAntes()
    {
        var producto = await SembrarProductoAsync();
        using var client = _factory.CreateAuthenticatedClient();

        var (codigo, cuerpo) = await PostJsonAsync(client, "/Catalogo/SimularCambioPrecios", CuerpoSimulacion(producto.Id, "10"));

        Assert.True(codigo == HttpStatusCode.OK, cuerpo);
        var raiz = JsonDocument.Parse(cuerpo).RootElement;
        Assert.Equal(10m, raiz.GetProperty("valor").GetDecimal());
        Assert.Equal(1100m, raiz.GetProperty("filas")[0].GetProperty("precioNuevo").GetDecimal());
    }

    [Fact]
    public async Task CatalogoDirecto_ConValorNumero_AplicaComoAntes()
    {
        var producto = await SembrarProductoAsync();
        using var client = _factory.CreateAuthenticatedClient();

        var (codigo, cuerpo) = await PostJsonAsync(client, "/Catalogo/AplicarCambioPrecioDirecto", CuerpoDirecto(producto.Id, "10"));

        Assert.True(codigo == HttpStatusCode.OK, cuerpo);
        Assert.Equal(1100m, (await FotoPreciosAsync(producto)).PrecioVenta);
    }

    // Un cuerpo inválido por otra causa conserva su respuesta genérica (no se exponen mensajes técnicos del lector JSON).
    [Fact]
    public async Task CatalogoPrecios_CuerpoInvalidoPorOtraCausa_ConservaElMensajeGenerico()
    {
        var producto = await SembrarProductoAsync();
        using var client = _factory.CreateAuthenticatedClient();

        var (codigo, cuerpo) = await PostJsonAsync(client, "/Catalogo/SimularCambioPrecios", CuerpoSimulacion(producto.Id, "\"abc\""));

        Assert.Equal(HttpStatusCode.BadRequest, codigo);
        Assert.Equal("Datos de solicitud inválidos", JsonDocument.Parse(cuerpo).RootElement.GetProperty("error").GetString());
    }

    // ------------------------------------------------------------------ api/cotizacion/simular y guardar

    public static TheoryData<string, string> SimulacionAmbigua() => new()
    {
        { "anticipo", "1.500" },
        { "descuentoGeneralPorcentaje", "1.500" },
        { "descuentoGeneralImporte", "1,500" },
        { "linea.descuentoPorcentaje", "1.500" },
        { "linea.descuentoImporte", "-1.500" },
    };

    private static string CuerpoCotizacion(int productoId, string? campo = null, string? valor = null)
    {
        var linea = campo?.StartsWith("linea.") == true ? $",\"{campo["linea.".Length..]}\":{valor}" : string.Empty;
        var raiz = campo is not null && !campo.StartsWith("linea.") ? $",\"{campo}\":{valor}" : string.Empty;
        return $$"""{"productos":[{"productoId":{{productoId}},"cantidad":1{{linea}}}]{{raiz}}}""";
    }

    [Theory]
    [MemberData(nameof(SimulacionAmbigua))]
    public async Task CotizacionSimular_ConTextoAmbiguo_400ConMensaje(string campo, string texto)
    {
        var producto = await SembrarProductoAsync();
        using var client = _factory.CreateAuthenticatedClient();

        var (codigo, cuerpo) = await PostJsonAsync(client, "/api/cotizacion/simular", CuerpoCotizacion(producto.Id, campo, $"\"{texto}\""));

        AssertRechazado(codigo, cuerpo, texto);
    }

    [Fact]
    public async Task CotizacionSimular_ConNumero_SimulaComoAntes()
    {
        var producto = await SembrarProductoAsync();
        using var client = _factory.CreateAuthenticatedClient();

        var (codigo, cuerpo) = await PostJsonAsync(client, "/api/cotizacion/simular", CuerpoCotizacion(producto.Id, "linea.descuentoImporte", "100"));

        Assert.True(codigo == HttpStatusCode.OK, cuerpo);
        Assert.Equal(900m, JsonDocument.Parse(cuerpo).RootElement.GetProperty("totalBase").GetDecimal());
    }

    [Theory]
    [InlineData("totalMostrado", "1.500")]
    [InlineData("totalMostrado", "1,500")]
    [InlineData("descuentoGeneralImporte", "1.500")]
    public async Task CotizacionGuardar_ConTextoAmbiguo_400ConMensajeYNoGuarda(string campo, string texto)
    {
        var producto = await SembrarProductoAsync();
        var antes = await ContarAsync(c => c.Cotizaciones.IgnoreQueryFilters().CountAsync());
        using var client = _factory.CreateAuthenticatedClient();
        var valor = $"\"{texto}\"";
        var simulacion = campo == "totalMostrado" ? CuerpoCotizacion(producto.Id) : CuerpoCotizacion(producto.Id, campo, valor);
        var total = campo == "totalMostrado" ? valor : "1000";

        var (codigo, cuerpo) = await PostJsonAsync(client, "/api/cotizacion/guardar", $$"""{"simulacion":{{simulacion}},"totalMostrado":{{total}}}""");

        AssertRechazado(codigo, cuerpo, texto);
        Assert.Equal(antes, await ContarAsync(c => c.Cotizaciones.IgnoreQueryFilters().CountAsync()));
    }

    [Fact]
    public async Task CotizacionGuardar_ConNumero_GuardaComoAntes()
    {
        var producto = await SembrarProductoAsync();
        var antes = await ContarAsync(c => c.Cotizaciones.IgnoreQueryFilters().CountAsync());
        using var client = _factory.CreateAuthenticatedClient();

        var (codigo, cuerpo) = await PostJsonAsync(client, "/api/cotizacion/guardar",
            $$"""{"simulacion":{{CuerpoCotizacion(producto.Id, "descuentoGeneralImporte", "100")}},"totalMostrado":900}""");

        Assert.True(codigo == HttpStatusCode.OK, cuerpo);
        Assert.Equal(antes + 1, await ContarAsync(c => c.Cotizaciones.IgnoreQueryFilters().CountAsync()));
    }

    // ------------------------------------------------------------------ api/cotizacion/{id}/conversion/preflight y convertir

    [Theory]
    [InlineData("convertir", "1.500")]
    [InlineData("convertir", "1,500")]
    [InlineData("preflight", "1.500")]
    public async Task CotizacionConversion_ConCostoDeEnvioAmbiguo_400ConMensajeYNoConvierte(string paso, string texto)
    {
        var cotizacion = await SembrarCotizacionAsync();
        var ventasAntes = await ContarAsync(c => c.Ventas.IgnoreQueryFilters().CountAsync());
        using var client = _factory.CreateAuthenticatedClient();

        var (codigo, cuerpo) = await PostJsonAsync(client, $"/api/cotizacion/{cotizacion}/conversion/{paso}",
            $$"""{"usarPrecioCotizado":true,"confirmarAdvertencias":true,"envioCostoEnvio":"{{texto}}"}""");

        AssertRechazado(codigo, cuerpo, texto);
        Assert.Equal(EstadoCotizacion.Emitida, await ContarAsync(c => c.Cotizaciones.Where(x => x.Id == cotizacion).Select(x => x.Estado).SingleAsync()));
        Assert.Equal(ventasAntes, await ContarAsync(c => c.Ventas.IgnoreQueryFilters().CountAsync()));
    }

    [Fact]
    public async Task CotizacionConversion_ConCostoDeEnvioNumero_ConvierteComoAntes()
    {
        var cotizacion = await SembrarCotizacionAsync();
        using var client = _factory.CreateAuthenticatedClient();

        var (codigo, cuerpo) = await PostJsonAsync(client, $"/api/cotizacion/{cotizacion}/conversion/convertir",
            """{"usarPrecioCotizado":true,"confirmarAdvertencias":true,"envioCostoEnvio":1500}""");

        Assert.True(codigo == HttpStatusCode.OK, cuerpo);
        Assert.Equal(EstadoCotizacion.ConvertidaAVenta,
            await ContarAsync(c => c.Cotizaciones.Where(x => x.Id == cotizacion).Select(x => x.Estado).SingleAsync()));
    }

    // ------------------------------------------------------------------ ayudas

    private sealed record Sembrado(int Id, int ListaId);

    private sealed record FotoPrecios(decimal PrecioVenta, decimal PrecioLista, int Lotes, int Eventos);

    private static void AssertRechazado(HttpStatusCode codigo, string cuerpo, string texto)
    {
        Assert.True(codigo == HttpStatusCode.BadRequest, $"Esperaba 400 y fue {(int)codigo}: {cuerpo}");
        var textos = Textos(JsonDocument.Parse(cuerpo).RootElement).ToList();
        Assert.True(textos.Any(t => t.StartsWith($"El valor \"{texto}\" es ambiguo", StringComparison.Ordinal)),
            $"La respuesta no trae el motivo del importe ambiguo: {cuerpo}");
    }

    private static IEnumerable<string> Textos(JsonElement elemento) => elemento.ValueKind switch
    {
        JsonValueKind.String => new[] { elemento.GetString()! },
        JsonValueKind.Object => elemento.EnumerateObject().SelectMany(p => Textos(p.Value)),
        JsonValueKind.Array => elemento.EnumerateArray().SelectMany(Textos),
        _ => Array.Empty<string>()
    };

    private async Task<(HttpStatusCode Codigo, string Cuerpo)> PostJsonAsync(HttpClient client, string url, string json)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        pedido.Headers.Add("RequestVerificationToken", await TokenAsync(client));
        var respuesta = await client.SendAsync(pedido);
        return (respuesta.StatusCode, await respuesta.Content.ReadAsStringAsync());
    }

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var html = await client.GetStringAsync("/CambiosPrecios/Simular");
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success, "No se encontró el token antiforgery.");
        return WebUtility.HtmlDecode(token.Groups[1].Value);
    }

    private Task<Sembrado> SembrarProductoAsync() => ConContextoAsync(async c =>
    {
        var n = Interlocked.Increment(ref _contador);
        var producto = new Producto
        {
            Codigo = $"A4J{n}", Nombre = $"Producto importe JSON {n}", PrecioCompra = 600m, PrecioVenta = 1000m, PorcentajeIVA = 0m,
            StockActual = 100m, Activo = true,
            Categoria = new Categoria { Codigo = $"A4C{n}", Nombre = $"Categoría importe JSON {n}", Activo = true },
            Marca = new Marca { Codigo = $"A4M{n}", Nombre = $"Marca importe JSON {n}", Activo = true }
        };
        var lista = new ListaPrecio { Codigo = $"A4L{n}", Nombre = $"Lista importe JSON {n}", Activa = true, RowVersion = new byte[8] };
        c.Productos.Add(producto);
        c.ListasPrecios.Add(lista);
        await c.SaveChangesAsync();
        c.ProductosPrecios.Add(new ProductoPrecioLista
        {
            ProductoId = producto.Id, ListaId = lista.Id, Precio = 1000m, Costo = 600m, MargenPorcentaje = 40m,
            VigenciaDesde = DateTime.UtcNow.AddDays(-1), EsVigente = true, RowVersion = new byte[8]
        });
        await c.SaveChangesAsync();
        return new Sembrado(producto.Id, lista.Id);
    });

    private async Task<int> SembrarCotizacionAsync()
    {
        var sembrado = await SembrarProductoAsync();
        return await ConContextoAsync(c => GuardarCotizacionAsync(c, sembrado.Id));
    }

    private static async Task<int> GuardarCotizacionAsync(AppDbContext c, int productoId)
    {
        var producto = await c.Productos.SingleAsync(p => p.Id == productoId);
        var n = Interlocked.Increment(ref _contador);
        var cotizacion = new Cotizacion
        {
            Numero = $"CA4J-{n}", MedioPagoSeleccionado = CotizacionMedioPagoTipo.Efectivo, TotalBase = 1000m, Subtotal = 1000m,
            Cliente = new Cliente
            {
                Nombre = "Importe", Apellido = "JSON", NumeroDocumento = $"44{n:000000}", Telefono = "1111-2222", Domicilio = "Calle 44"
            },
            Detalles =
            {
                new CotizacionDetalle
                {
                    ProductoId = producto.Id, NombreProductoSnapshot = producto.Nombre, CodigoProductoSnapshot = producto.Codigo,
                    PrecioUnitarioSnapshot = 1000m, Cantidad = 1, Subtotal = 1000m
                }
            }
        };
        c.Cotizaciones.Add(cotizacion);
        await c.SaveChangesAsync();
        return cotizacion.Id;
    }

    private Task<FotoPrecios> FotoPreciosAsync(Sembrado sembrado) => ConContextoAsync(async c => new FotoPrecios(
        await c.Productos.Where(p => p.Id == sembrado.Id).Select(p => p.PrecioVenta).SingleAsync(),
        await c.ProductosPrecios.Where(p => p.ProductoId == sembrado.Id && p.ListaId == sembrado.ListaId && p.EsVigente)
            .OrderByDescending(p => p.Id).Select(p => p.Precio).FirstAsync(),
        await c.PriceChangeBatches.IgnoreQueryFilters().CountAsync(),
        await c.CambioPrecioEventos.IgnoreQueryFilters().CountAsync()));

    private Task<T> ContarAsync<T>(Func<AppDbContext, Task<T>> consulta) => ConContextoAsync(consulta);

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = _factory.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
