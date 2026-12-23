using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// «Control de serie por defecto» de la categoría en el alta de producto, por el pipeline HTTP real:
/// el modal del catálogo publica qué categorías y subcategorías lo tienen (producto-crear-modal.js lo usa para
/// proponer «Requiere número de serie»), y CreateAjax guarda lo que el formulario envía. El servidor no aplica
/// el valor de la categoría cuando el campo no viene: los llamadores que no lo envían siguen creando productos
/// sin número de serie, como antes.
/// </summary>
[Collection("HttpIntegration.2")]
public class ProductoAltaControlSerieHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static int _counter = 96000;
    private readonly CustomWebApplicationFactory _factory;
    private int _categoriaConSerieId;
    private int _subcategoriaSinSerieId;
    private int _subcategoriaConSerieId;
    private int _categoriaSinSerieId;
    private int _marcaId;

    public ProductoAltaControlSerieHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        var n = Interlocked.Increment(ref _counter);
        await using var ctx = await NuevoContextoAsync();
        var conSerie = new Categoria { Codigo = $"CS{n}", Nombre = $"ConSerie{n}", ControlSerieDefault = true };
        var sinSerie = new Categoria { Codigo = $"SS{n}", Nombre = $"SinSerie{n}" };
        var marca = new Marca { Codigo = $"MS{n}", Nombre = $"MarcaSerie{n}" };
        ctx.Categorias.AddRange(conSerie, sinSerie);
        ctx.Marcas.Add(marca);
        await ctx.SaveChangesAsync();

        var subSin = new Categoria { Codigo = $"SSS{n}", Nombre = $"SubSinSerie{n}", ParentId = conSerie.Id };
        var subCon = new Categoria { Codigo = $"SCS{n}", Nombre = $"SubConSerie{n}", ParentId = sinSerie.Id, ControlSerieDefault = true };
        ctx.Categorias.AddRange(subSin, subCon);
        await ctx.SaveChangesAsync();

        _categoriaConSerieId = conSerie.Id;
        _categoriaSinSerieId = sinSerie.Id;
        _subcategoriaSinSerieId = subSin.Id;
        _subcategoriaConSerieId = subCon.Id;
        _marcaId = marca.Id;
    }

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

    private async Task<bool?> CrearYLeerRequiereNumeroSerieAsync(int categoriaId, string? requiereNumeroSerie)
    {
        var codigo = $"PCS-{Interlocked.Increment(ref _counter)}";
        var client = _factory.CreateAuthenticatedClient();
        var campos = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await TokenAsync(client),
            ["Codigo"] = codigo,
            ["Nombre"] = "Producto con serie",
            ["CategoriaId"] = categoriaId.ToString(),
            ["MarcaId"] = _marcaId.ToString(),
            ["PrecioCompra"] = "1000",
            ["PrecioVenta"] = "1500",
            ["PorcentajeIVA"] = "21",
            ["StockActual"] = "0",
            ["StockMinimo"] = "0",
            ["Activo"] = "true",
        };
        if (requiereNumeroSerie != null)
            campos["RequiereNumeroSerie"] = requiereNumeroSerie;

        var resp = await client.PostAsync("/Producto/CreateAjax", new FormUrlEncodedContent(campos));
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var cuerpo = await resp.Content.ReadAsStringAsync();
        Assert.True(JsonDocument.Parse(cuerpo).RootElement.GetProperty("success").GetBoolean(), cuerpo);

        await using var ctx = await NuevoContextoAsync();
        return await ctx.Productos.AsNoTracking()
            .Where(p => p.Codigo == codigo)
            .Select(p => (bool?)p.RequiereNumeroSerie)
            .SingleOrDefaultAsync();
    }

    [Fact]
    public async Task Catalogo_ElAltaPublicaLasCategoriasYSubcategoriasConControlDeSerie()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var html = await (await client.GetAsync("/Catalogo")).Content.ReadAsStringAsync();

        var casilla = Regex.Match(html, "<input[^>]*id=\"prod-create-RequiereNumeroSerie\"[^>]*>", RegexOptions.Singleline);
        Assert.True(casilla.Success, "El alta no renderizó la casilla «Requiere número de serie».");
        Assert.Contains("name=\"RequiereNumeroSerie\"", casilla.Value);
        Assert.DoesNotContain(" checked", casilla.Value);

        var atributo = Regex.Match(casilla.Value, "data-categorias-control-serie=\"([^\"]*)\"");
        Assert.True(atributo.Success, "Falta data-categorias-control-serie en la casilla.");
        var ids = JsonSerializer.Deserialize<int[]>(WebUtility.HtmlDecode(atributo.Groups[1].Value))!;

        Assert.Contains(_categoriaConSerieId, ids);
        Assert.Contains(_subcategoriaConSerieId, ids);
        Assert.DoesNotContain(_categoriaSinSerieId, ids);
        Assert.DoesNotContain(_subcategoriaSinSerieId, ids);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public async Task Alta_GuardaLoQueEnviaElFormulario(string enviado, bool esperado)
    {
        // Con una categoría sin control de serie marcado igual se guarda, y con una que lo tiene se puede desmarcar.
        var categoria = esperado ? _categoriaSinSerieId : _categoriaConSerieId;
        Assert.Equal(esperado, await CrearYLeerRequiereNumeroSerieAsync(categoria, enviado));
    }

    [Fact]
    public async Task Alta_SinElCampo_NoAplicaElControlDeSerieDeLaCategoria()
    {
        Assert.False(await CrearYLeerRequiereNumeroSerieAsync(_categoriaConSerieId, requiereNumeroSerie: null));
    }
}
