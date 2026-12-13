using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// GLOB-05 — Publicaciones de Mercado Libre: la vista real no puede tener formularios anidados (el parser HTML
/// ignora el &lt;form&gt; interno y su &lt;/form&gt; cierra el externo), y cada control debe pertenecer a su formulario.
/// Los envíos se reproducen con los campos del formulario renderizado; vincular y desvincular son solo locales.
/// </summary>
[Collection("HttpIntegration.2")]
public class MercadoLibreListingsFormulariosHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string FormSync = "ml-sync-form";

    private static int _counter = 99500;
    private readonly CustomWebApplicationFactory _factory;

    public MercadoLibreListingsFormulariosHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync() => await _factory.SeedTestUserAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private sealed record Formulario(Dictionary<string, string> Atributos)
    {
        public List<(string Tag, Dictionary<string, string> Atributos)> Controles { get; } = new();

        public string Atributo(string nombre) => Atributos.GetValueOrDefault(nombre, "");

        public Dictionary<string, string> Campos() => Controles
            .Where(c => c.Tag == "input" && c.Atributos.ContainsKey("name") && c.Atributos.GetValueOrDefault("type") != "checkbox")
            .ToDictionary(c => c.Atributos["name"], c => c.Atributos.GetValueOrDefault("value", ""));

        public bool TieneSubmit => Controles.Any(c => c.Tag == "button" && c.Atributos.GetValueOrDefault("type") == "submit");
    }

    /// <summary>Formularios del HTML con sus controles (por anidamiento o atributo form). Falla si hay anidados.</summary>
    private static List<Formulario> LeerFormularios(string html)
    {
        html = Regex.Replace(html, @"<script\b[\s\S]*?</script>|<!--[\s\S]*?-->", "");
        var formularios = new List<Formulario>();
        var externos = new List<(string Tag, Dictionary<string, string> Atributos)>();
        Formulario? actual = null;

        foreach (Match m in Regex.Matches(html, @"<(?<cierre>/?)(?<tag>form|input|select|button)\b(?<attrs>(?:[^>""']|""[^""]*""|'[^']*')*)>"))
        {
            var tag = m.Groups["tag"].Value;
            if (m.Groups["cierre"].Value == "/")
            {
                if (tag == "form") actual = null;
                continue;
            }

            var atributos = Regex.Matches(m.Groups["attrs"].Value, @"([^\s=/]+)(?:\s*=\s*""([^""]*)"")?")
                .ToDictionary(a => a.Groups[1].Value, a => WebUtility.HtmlDecode(a.Groups[2].Value));

            if (tag == "form")
            {
                Assert.True(actual == null, $"<form> anidado: {m.Value} dentro del form action=\"{actual?.Atributo("action")}\".");
                actual = new Formulario(atributos);
                formularios.Add(actual);
            }
            else if (atributos.ContainsKey("form"))
                externos.Add((tag, atributos));
            else
                actual?.Controles.Add((tag, atributos));
        }

        foreach (var control in externos)
            formularios.Single(f => f.Atributo("id") == control.Atributos["form"]).Controles.Add(control);

        return formularios;
    }

    private async Task<AppDbContext> NuevoContextoAsync()
    {
        var scope = _factory.Services.CreateScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        return await factory.CreateDbContextAsync();
    }

    private sealed record Datos(int ProductoId, int Vinculada, int Sugerida, int SinSugerencia, int VinculadaDespues);

    /// <summary>El orden por título reproduce filas vinculadas antes y después de los formularios de vinculación.</summary>
    private async Task<Datos> SembrarAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        await using var ctx = await NuevoContextoAsync();
        var marca = new Marca { Codigo = $"M{n}", Nombre = $"Marca {n}", Activo = true };
        var cuenta = new MercadoLibreAccount
        {
            MeliUserId = n,
            Nickname = $"QA{n}",
            AccessTokenEncrypted = "x",
            RefreshTokenEncrypted = "x",
            Activa = true
        };
        ctx.AddRange(marca, cuenta);
        await ctx.SaveChangesAsync();

        var producto = new Producto
        {
            Codigo = $"SKU{n}",
            Nombre = $"Producto {n}",
            CategoriaId = 1, // seed de AppDbContext
            MarcaId = marca.Id,
            PrecioCompra = 100m,
            PrecioVenta = 200m
        };
        ctx.Productos.Add(producto);
        await ctx.SaveChangesAsync();

        MercadoLibreListing Listing(string orden, int? productoId = null, string? sku = null) => new()
        {
            AccountId = cuenta.Id,
            ItemId = $"MLA{n}{orden}",
            Titulo = $"{orden} listing {n}",
            Precio = 1000m,
            Status = "active",
            ProductoId = productoId,
            SellerSku = sku
        };

        var filas = new[]
        {
            Listing("A", producto.Id),
            Listing("B", sku: producto.Codigo),
            Listing("C"),
            Listing("D", producto.Id)
        };
        ctx.MercadoLibreListings.AddRange(filas);
        await ctx.SaveChangesAsync();
        return new Datos(producto.Id, filas[0].Id, filas[1].Id, filas[2].Id, filas[3].Id);
    }

    private static async Task<List<Formulario>> FormulariosDeListingsAsync(HttpClient client)
    {
        var respuesta = await client.GetAsync("/MercadoLibre/Listings");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return LeerFormularios(await respuesta.Content.ReadAsStringAsync());
    }

    private static Formulario FormDe(List<Formulario> formularios, string accion, int listingId) =>
        Assert.Single(formularios, f => f.Atributo("action") == $"/MercadoLibre/{accion}"
                                        && f.Campos().GetValueOrDefault("listingId") == listingId.ToString());

    [Fact]
    public async Task Listings_SinFormulariosAnidados_YCadaControlEnSuFormulario()
    {
        var datos = await SembrarAsync();

        var formularios = await FormulariosDeListingsAsync(_factory.CreateAuthenticatedClient());

        var sync = Assert.Single(formularios, f => f.Atributo("id") == FormSync);
        Assert.Equal("/MercadoLibre/SyncPreview", sync.Atributo("action"));
        Assert.Contains("__RequestVerificationToken", sync.Campos().Keys);
        Assert.Contains(sync.Controles, c => c.Tag == "select" && c.Atributos["name"] == "tipo");
        Assert.Equal(2, sync.Controles.Count(c => c.Tag == "button" && c.Atributos.GetValueOrDefault("type") == "submit"));
        var seleccionables = sync.Controles
            .Where(c => c.Atributos.GetValueOrDefault("name") == "listingIds")
            .Select(c => c.Atributos["value"])
            .ToList();
        Assert.Contains(datos.Vinculada.ToString(), seleccionables);
        Assert.Contains(datos.VinculadaDespues.ToString(), seleccionables);

        foreach (var (listingId, productoId) in new[] { (datos.Sugerida, datos.ProductoId.ToString()), (datos.SinSugerencia, "") })
        {
            var vincular = FormDe(formularios, "Vincular", listingId);
            Assert.Equal("post", vincular.Atributo("method"));
            Assert.Equal(productoId, vincular.Campos()["productoId"]);
            Assert.Contains("__RequestVerificationToken", vincular.Campos().Keys);
            Assert.True(vincular.TieneSubmit);
        }

        foreach (var listingId in new[] { datos.Vinculada, datos.VinculadaDespues })
        {
            var desvincular = FormDe(formularios, "Desvincular", listingId);
            Assert.Equal("ml-unlink-form", desvincular.Atributo("class"));
            Assert.Equal("¿Desvincular esta publicación del producto?", desvincular.Atributo("data-confirm"));
            Assert.Contains("__RequestVerificationToken", desvincular.Campos().Keys);
        }
    }

    [Fact]
    public async Task Listings_LosContadoresNoDependenDelFiltroElegido()
    {
        await SembrarAsync();
        int total, vinculadas;
        await using (var ctx = await NuevoContextoAsync())
        {
            total = await ctx.MercadoLibreListings.CountAsync();
            vinculadas = await ctx.MercadoLibreListings.CountAsync(l => l.ProductoId != null);
        }
        Assert.InRange(vinculadas, 1, total - 1); // si no, el caso no distingue lista filtrada de total
        var client = _factory.CreateAuthenticatedClient();

        foreach (var filtro in new[] { "", "?filtro=vinculadas", "?filtro=sin-vincular", "?filtro=con-variaciones", "?filtro=con-error" })
        {
            var html = WebUtility.HtmlDecode(await client.GetStringAsync("/MercadoLibre/Listings" + filtro));
            Assert.Contains($"{total} importadas · {vinculadas} vinculadas · {total - vinculadas} sin vincular", html);
            Assert.Contains($"Todas <span class=\"cnt\">{total}</span>", html);
            Assert.Contains($"Vinculadas <span class=\"cnt\">{vinculadas}</span>", html);
            Assert.Contains($"Sin vincular <span class=\"cnt\">{total - vinculadas}</span>", html);
            // Un filtro sin resultados no puede decir que no hay publicaciones importadas.
            Assert.DoesNotContain("No hay publicaciones importadas", html);
        }
        Assert.Contains("Ninguna publicación coincide con este filtro",
            WebUtility.HtmlDecode(await client.GetStringAsync("/MercadoLibre/Listings?filtro=con-error")));
    }

    [Fact]
    public async Task Listings_EnvioDeLosFormulariosRenderizados_VinculaYDesvincula()
    {
        var datos = await SembrarAsync();
        var client = _factory.CreateAuthenticatedClient();
        var formularios = await FormulariosDeListingsAsync(client);

        var vincular = await client.PostAsync("/MercadoLibre/Vincular",
            new FormUrlEncodedContent(FormDe(formularios, "Vincular", datos.Sugerida).Campos()));
        var desvincular = await client.PostAsync("/MercadoLibre/Desvincular",
            new FormUrlEncodedContent(FormDe(formularios, "Desvincular", datos.Vinculada).Campos()));

        Assert.Equal(HttpStatusCode.Redirect, vincular.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, desvincular.StatusCode);
        await using var ctx = await NuevoContextoAsync();
        var luego = await ctx.MercadoLibreListings.AsNoTracking()
            .Where(l => l.Id == datos.Sugerida || l.Id == datos.Vinculada)
            .ToDictionaryAsync(l => l.Id, l => l.ProductoId);
        Assert.Equal(datos.ProductoId, luego[datos.Sugerida]);
        Assert.Null(luego[datos.Vinculada]);
    }
}
