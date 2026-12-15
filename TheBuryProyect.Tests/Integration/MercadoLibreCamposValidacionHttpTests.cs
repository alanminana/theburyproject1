using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Controllers;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// VALID-L7 — Mercado Libre: respuestas a compradores, devoluciones, lotes de precios y ediciones de publicación.
/// Los valores fuera de regla no deben guardarse ni recortarse en silencio.
/// </summary>
[Collection("HttpIntegration.2")]
public class MercadoLibreCamposValidacionHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static int _counter = 98000;
    private readonly CustomWebApplicationFactory _factory;

    public MercadoLibreCamposValidacionHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync() => await _factory.SeedTestUserAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<AppDbContext> NuevoContextoAsync()
    {
        var scope = _factory.Services.CreateScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        return await factory.CreateDbContextAsync();
    }

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var login = await client.GetAsync("/Identity/Account/Login");
        var match = Regex.Match(await login.Content.ReadAsStringAsync(), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "Sin token antiforgery.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private async Task<HttpResponseMessage> PostAsync(string ruta, Dictionary<string, string> campos)
    {
        var client = _factory.CreateAuthenticatedClient();
        campos["__RequestVerificationToken"] = await TokenAsync(client);
        return await client.PostAsync(ruta, new FormUrlEncodedContent(campos));
    }

    private async Task<(MercadoLibreAccount Cuenta, MercadoLibreListing Listing)> SembrarCuentaYListingAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        await using var ctx = await NuevoContextoAsync();
        var cuenta = new MercadoLibreAccount
        {
            MeliUserId = n,
            Nickname = $"QA{n}",
            AccessTokenEncrypted = "x",
            RefreshTokenEncrypted = "x",
            Activa = true
        };
        ctx.MercadoLibreAccounts.Add(cuenta);
        await ctx.SaveChangesAsync();
        var listing = new MercadoLibreListing
        {
            AccountId = cuenta.Id,
            ItemId = $"MLA{n}",
            Titulo = "Listing QA",
            Precio = 1000m,
            AvailableQuantity = 5,
            Status = "active"
        };
        ctx.MercadoLibreListings.Add(listing);
        await ctx.SaveChangesAsync();
        return (cuenta, listing);
    }

    private async Task<MercadoLibreOrder> SembrarOrdenAsync(int accountId)
    {
        var n = Interlocked.Increment(ref _counter);
        await using var ctx = await NuevoContextoAsync();
        var orden = new MercadoLibreOrder
        {
            AccountId = accountId,
            MeliOrderId = n,
            Status = "paid",
            TotalAmount = 1000m,
            FechaCreacionUtc = DateTime.UtcNow,
            BuyerId = 888
        };
        ctx.MercadoLibreOrders.Add(orden);
        await ctx.SaveChangesAsync();
        return orden;
    }

    // ================= Preguntas =================

    private async Task<MercadoLibreQuestion> SembrarPreguntaAsync()
    {
        var (cuenta, listing) = await SembrarCuentaYListingAsync();
        await using var ctx = await NuevoContextoAsync();
        var pregunta = new MercadoLibreQuestion
        {
            AccountId = cuenta.Id,
            QuestionId = Interlocked.Increment(ref _counter),
            ListingId = listing.Id,
            ItemId = listing.ItemId,
            TextoPregunta = "¿Tienen stock?",
            Estado = MercadoLibreQuestionEstado.Pendiente,
            EsSimulada = false
        };
        ctx.MercadoLibreQuestions.Add(pregunta);
        await ctx.SaveChangesAsync();
        return pregunta;
    }

    private async Task<MercadoLibreQuestion> PreguntaAsync(int id)
    {
        await using var ctx = await NuevoContextoAsync();
        return await ctx.MercadoLibreQuestions.AsNoTracking().SingleAsync(q => q.Id == id);
    }

    [Fact]
    public async Task Pregunta_RespuestaValida_SeGuarda()
    {
        var p = await SembrarPreguntaAsync();

        await PostAsync("/MercadoLibre/PreguntaResponder", new() { ["id"] = p.Id.ToString(), ["respuesta"] = "Sí, hay stock." });

        Assert.Equal("Sí, hay stock.", (await PreguntaAsync(p.Id)).RespuestaTexto);
    }

    [Fact]
    public async Task Pregunta_RespuestaMasLargaQue2000_NoSeRecortaNiSeGuarda()
    {
        var p = await SembrarPreguntaAsync();

        await PostAsync("/MercadoLibre/PreguntaResponder", new() { ["id"] = p.Id.ToString(), ["respuesta"] = new string('x', 2001) });

        var luego = await PreguntaAsync(p.Id);
        Assert.Null(luego.RespuestaTexto);
        Assert.Equal(MercadoLibreQuestionEstado.Pendiente, luego.Estado);
    }

    // ================= Devolución =================

    [Fact]
    public async Task Devolucion_NotaMasLargaQue500_NoSeGuarda()
    {
        var (cuenta, _) = await SembrarCuentaYListingAsync();
        var orden = await SembrarOrdenAsync(cuenta.Id);

        await PostAsync("/MercadoLibre/OrdenDevolucion", new()
        {
            ["id"] = orden.Id.ToString(),
            ["decision"] = ((int)MercadoLibreDevolucionEstado.NoReingresa).ToString(),
            ["nota"] = new string('x', 501)
        });

        await using var ctx = await NuevoContextoAsync();
        var luego = await ctx.MercadoLibreOrders.AsNoTracking().SingleAsync(o => o.Id == orden.Id);
        Assert.Null(luego.DevolucionNota);
        Assert.Equal(MercadoLibreDevolucionEstado.Ninguna, luego.DevolucionEstado);
    }

    // ================= Lote de precios =================

    private static Dictionary<string, string> FormLote() => new()
    {
        ["Nombre"] = "Lote QA",
        ["Origen"] = "0",
        ["ValorAjustePorcentaje"] = "10",
        ["SoloVinculadas"] = "true",
    };

    [Theory]
    [InlineData("PrecioDesde", "-1")]
    [InlineData("PrecioHasta", "30000000")]
    [InlineData("PrecioDesde", "30000000")]
    public async Task LotePrecios_RangoFueraDeRegla_NoSeCrea(string campo, string valor)
    {
        var form = FormLote();
        form[campo] = valor;

        var resp = await PostAsync("/MercadoLibre/AumentoSimular", form);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode); // vuelve al formulario con el error
    }

    [Fact]
    public async Task LotePrecios_DesdeMayorQueHasta_NoSeCrea()
    {
        var form = FormLote();
        form["PrecioDesde"] = "5000";
        form["PrecioHasta"] = "1000";

        var resp = await PostAsync("/MercadoLibre/AumentoSimular", form);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task LotePrecios_Valido_Redirige()
    {
        var form = FormLote();
        form["PrecioDesde"] = "1000";
        form["PrecioHasta"] = "5000";

        var resp = await PostAsync("/MercadoLibre/AumentoSimular", form);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
    }

    // ================= Ediciones de publicación (reglas puras) =================

    [Theory]
    [InlineData(null, null, null, null, true)]
    [InlineData("Título válido", 1500.50, 10, "SKU-1", true)]
    [InlineData("x", 0.01, 0, null, true)]
    [InlineData("12345678901234567890123456789012345678901234567890123456789012345", null, null, null, false)] // 65 > 60
    [InlineData(null, 0.0, null, null, false)]
    [InlineData(null, -5.0, null, null, false)]
    [InlineData(null, 20000000.01, null, null, false)]
    [InlineData(null, 10.123, null, null, false)]
    [InlineData(null, null, -1, null, false)]
    [InlineData(null, null, 1000000, null, false)]
    public void EdicionListing_ValidaTituloPrecioYStock(string? titulo, double? precio, int? stock, string? sku, bool valido)
    {
        var error = MercadoLibreController.ValidarEdicionListing(titulo, precio.HasValue ? (decimal)precio.Value : null, stock, sku);

        Assert.Equal(valido, error == null);
    }

    // I-13: rechazado por ambiguo, el precio llega vacío y vacío significa "sin cambio": hay que cortar y decirlo.
    [Theory]
    [InlineData("/MercadoLibre/ListingEditar", "precio")]
    [InlineData("/MercadoLibre/OrdenLiquidar", "netoReal")]
    public async Task ImporteAmbiguo_AvisaYNoHaceNada(string ruta, string campo)
    {
        var (cuenta, listing) = await SembrarCuentaYListingAsync();
        var id = campo == "precio" ? listing.Id : (await SembrarOrdenAsync(cuenta.Id)).Id;

        var client = _factory.CreateAuthenticatedClient();

        var resp = await client.PostAsync(ruta, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await TokenAsync(client), ["id"] = id.ToString(), [campo] = "9.500"
        }));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        var pantalla = WebUtility.HtmlDecode(await (await client.GetAsync(resp.Headers.Location)).Content.ReadAsStringAsync());
        Assert.Contains("es ambiguo", pantalla);
        await using var ctx = await NuevoContextoAsync();
        Assert.False(await ctx.MovimientosCaja.AnyAsync(m => m.Monto == 9.5m || m.Monto == 9500m));
    }

    [Fact]
    public void EdicionListing_SkuMasLargoQue100_Falla()
        => Assert.NotNull(MercadoLibreController.ValidarEdicionListing(null, null, null, new string('s', 101)));

    [Theory]
    [InlineData(1.0, true)]
    [InlineData(20000000.0, true)]
    [InlineData(0.0, false)]
    [InlineData(-10.0, false)]
    [InlineData(20000000.01, false)]
    [InlineData(10.555, false)]
    public void Liquidacion_ValidaNeto(double neto, bool valido)
        => Assert.Equal(valido, MercadoLibreController.ValidarNetoLiquidacion((decimal)neto) == null);

    // ================= Imágenes (B2 fotos de Mercado Libre, B3 tamaño) =================

    private async Task<MercadoLibrePublicacionBorrador> SembrarBorradorAsync(MercadoLibreBorradorEstado estado, params string[] imagenes)
    {
        var n = Interlocked.Increment(ref _counter);
        await using var ctx = await NuevoContextoAsync();
        var marca = new Marca { Codigo = $"MI{n}", Nombre = $"Marca img {n}", Activo = true };
        ctx.Marcas.Add(marca);
        await ctx.SaveChangesAsync();
        var producto = new Producto { Codigo = $"IMG{n}", Nombre = $"Producto img {n}", CategoriaId = 1, MarcaId = marca.Id, PrecioCompra = 100m, PrecioVenta = 200m };
        ctx.Productos.Add(producto);
        await ctx.SaveChangesAsync();
        var borrador = new MercadoLibrePublicacionBorrador
        {
            ProductoId = producto.Id,
            Titulo = $"Borrador img {n}",
            Precio = 200m,
            Stock = 1,
            Estado = estado,
            ImagenesJson = imagenes.Length == 0 ? null : System.Text.Json.JsonSerializer.Serialize(imagenes)
        };
        ctx.MercadoLibrePublicacionBorradores.Add(borrador);
        await ctx.SaveChangesAsync();
        return borrador;
    }

    /// <summary>PNG de <paramref name="bytes"/> bytes: firma válida y relleno (pasa la validación de contenido, solo falla por tamaño).</summary>
    private static ByteArrayContent Png(int bytes)
    {
        var contenido = new byte[bytes];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(contenido, 0);
        var archivo = new ByteArrayContent(contenido);
        archivo.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        return archivo;
    }

    [Theory]
    [InlineData("borrador")]
    [InlineData("listing")]
    public async Task SubirImagen_MasPesadaQueElMaximo_DiceCuantoPesaYCualEsElMaximo(string destino)
    {
        // B3: el mensaje nombraba el máximo pero no el peso del archivo; el usuario no sabía cuánto achicarlo.
        var client = _factory.CreateAuthenticatedClient();
        using var form = new MultipartFormDataContent
        {
            { new StringContent(await TokenAsync(client)), "__RequestVerificationToken" },
            { Png((int)(5.5 * 1024 * 1024)), "archivo", "grande.png" }
        };
        var ruta = "/MercadoLibre/ListingSubirImagen";
        if (destino == "borrador")
        {
            form.Add(new StringContent((await SembrarBorradorAsync(MercadoLibreBorradorEstado.Borrador)).Id.ToString()), "id");
            ruta = "/MercadoLibre/BorradorSubirImagen";
        }

        var resp = await client.PostAsync(ruta, form);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        using var json = System.Text.Json.JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        Assert.False(json.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal("La imagen pesa 5,5 MB; el máximo es 5 MB.", json.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public async Task BorradorYListing_ExponenElTopeDeImagenDelServidor_ParaQueElNavegadorNoSubaDeMas()
    {
        // B3: el navegador controla el tamaño antes de enviar con el tope que publica el servidor (no un número repetido en el JS).
        var client = _factory.CreateAuthenticatedClient();
        var borrador = await SembrarBorradorAsync(MercadoLibreBorradorEstado.Borrador);
        var (_, listing) = await SembrarCuentaYListingAsync();

        var htmlBorrador = await client.GetStringAsync($"/MercadoLibre/Borrador/{borrador.Id}");
        var htmlListing = await client.GetStringAsync($"/MercadoLibre/Listing/{listing.Id}");

        Assert.Matches(new Regex(@"<div\b[^>]*\bid=""ml-imagenes""[^>]*\bdata-max-bytes=""5242880"""), htmlBorrador);
        Assert.Contains("JPG/PNG, máx. 5 MB", WebUtility.HtmlDecode(htmlBorrador));
        Assert.Matches(new Regex(@"<form\b[^>]*\bdata-ml-listing-img\b[^>]*\bdata-max-bytes=""5242880"""), htmlListing);
    }

    [Fact]
    public async Task BorradorPublicado_MuestraPorHttpsLasFotosDeMercadoLibreQueLlegaronEnHttp_YNoTocaOtrosHosts()
    {
        // B2: la CSP admite https://http2.mlstatic.com y no http; una foto de Mercado Libre guardada en http se pide por https.
        var borrador = await SembrarBorradorAsync(MercadoLibreBorradorEstado.Publicado,
            "http://http2.mlstatic.com/D_NQ_NP_1-O.jpg", "https://http2.mlstatic.com/D_NQ_NP_2-O.jpg", "http://otro.example/x.jpg");

        var html = await _factory.CreateAuthenticatedClient().GetStringAsync($"/MercadoLibre/Borrador/{borrador.Id}");

        var fotos = Regex.Matches(html, @"<img\b[^>]*\bsrc=""([^""]+)""").Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();
        Assert.Contains("https://http2.mlstatic.com/D_NQ_NP_1-O.jpg", fotos);
        Assert.Contains("https://http2.mlstatic.com/D_NQ_NP_2-O.jpg", fotos);
        Assert.Contains("http://otro.example/x.jpg", fotos); // otro host: sin cambios (la CSP lo bloquea y se ve «Sin vista previa»)
        Assert.DoesNotContain(fotos, f => f.StartsWith("http://http2.mlstatic.com", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void TopeDeImagen_EsElMismoQueAplicaLaValidacionDeArchivos()
    {
        // B3: el tope que publica el controlador (data-max-bytes y mensaje) no puede apartarse del que aplica DocumentoValidationHelper.
        static Microsoft.AspNetCore.Http.IFormFile Png(long largo) => new Microsoft.AspNetCore.Http.FormFile(
            new MemoryStream(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }), 0, largo, "archivo", "a.png");

        Assert.True(TheBuryProject.Helpers.DocumentoValidationHelper.ValidateFile(Png(MercadoLibreController.TamanoMaximoImagenMlBytes)).IsValid);
        Assert.Contains("tamaño máximo", TheBuryProject.Helpers.DocumentoValidationHelper.ValidateFile(Png(MercadoLibreController.TamanoMaximoImagenMlBytes + 1)).ErrorMessage);
    }
}
