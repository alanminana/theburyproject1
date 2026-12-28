using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Columnas configurables de Inventario › Productos (2026-12-20). El servidor arma encabezado, celdas y panel con la misma lista:
/// cada celda tiene su encabezado, las ocultas por defecto salen marcadas (la página sin JavaScript ya muestra lo de siempre), los
/// pesos quedan fijos para «Ver en USD», con USD el dólar va antes que su par en pesos, y el costo solo lo recibe quien edita
/// productos. Misma colección que CatalogoEquivalenteUsdHttpTests: las dos publican y ocultan cotizaciones.
/// </summary>
[Collection("HttpIntegration.4")]
public sealed class CatalogoColumnasHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory;

    public CatalogoColumnasHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        await _factory.SeedUserWithProductoSoloLecturaAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<AppDbContext> ContextoAsync()
    {
        var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
    }

    private async Task<string> SembrarProductoAsync(decimal? precioCompraUsd = null)
    {
        await using var ctx = await ContextoAsync();
        var code = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var cat = new Categoria { Codigo = code, Nombre = "Cat-" + code, Activo = true };
        var marca = new Marca { Codigo = code, Nombre = "Marca-" + code, Activo = true };
        ctx.AddRange(cat, marca);
        await ctx.SaveChangesAsync();
        ctx.Productos.Add(new Producto
        {
            Codigo = "COL" + code, Nombre = "Columnas " + code, CategoriaId = cat.Id, MarcaId = marca.Id,
            PrecioCompra = 1000m, PrecioVenta = 3200m, PorcentajeIVA = 21m, StockActual = 5m, Activo = true
        });
        await ctx.SaveChangesAsync();
        if (precioCompraUsd is { } usd)
        {
            // Referencia en dólares como la deja la dolarización, escrita directo: pasar el catálogo a modo dolarizado cambiaría el
            // estado de las demás pruebas, y la vista solo depende de la referencia.
            await ctx.Productos.Where(p => p.Codigo == "COL" + code)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.PrecioCompraUsd, usd));
        }
        return "COL" + code;
    }

    private async Task PublicarOficialAsync(decimal compra)
    {
        await using var ctx = await ContextoAsync();
        var ahora = DateTime.UtcNow;
        ctx.CotizacionesDolar.Add(new DolarCotizacion
        {
            Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
            Compra = compra, Venta = compra + 50m, FechaDatoUtc = ahora.AddMinutes(-5), RegistradaUtc = ahora, UltimaVerificacionUtc = ahora
        });
        await ctx.SaveChangesAsync();
    }

    private async Task OcultarCotizacionesAsync()
    {
        await using var ctx = await ContextoAsync();
        await ctx.CotizacionesDolar.IgnoreQueryFilters().ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true));
    }

    private async Task FijarMonedaVisibleAsync(string usuarioId, CodigoMoneda? moneda)
    {
        await using var ctx = await ContextoAsync();
        await ctx.PreferenciasMonedaUsuario.Where(p => p.UsuarioId == usuarioId).ExecuteDeleteAsync();
        if (moneda is { } m)
        {
            ctx.PreferenciasMonedaUsuario.Add(new PreferenciaMonedaUsuario { UsuarioId = usuarioId, MonedaVisualizacion = m });
            await ctx.SaveChangesAsync();
        }
    }

    private static async Task<string> LeerAsync(HttpClient client, string url)
    {
        var respuesta = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return await respuesta.Content.ReadAsStringAsync();
    }

    private static string Entre(string html, string desde, string hasta)
    {
        var inicio = html.IndexOf(desde, StringComparison.Ordinal);
        Assert.True(inicio >= 0, $"No está «{desde}».");
        var fin = html.IndexOf(hasta, inicio, StringComparison.Ordinal);
        return html[inicio..fin];
    }

    private static string[] Columnas(string fragmento, string etiquetas) =>
        Regex.Matches(fragmento, $@"<(?:{etiquetas})\b[^>]*\bdata-col=""([^""]+)""").Select(m => m.Groups[1].Value).ToArray();

    private static string Etiqueta(string fragmento, string elemento, string clave) =>
        Regex.Match(fragmento, $@"<{elemento}\b[^>]*\bdata-col=""{Regex.Escape(clave)}""[^>]*>").Value;

    private static readonly string[] TodasConCosto =
    [
        "seleccion", "producto", "codigo", "categoria", "marca", "stock", "precio", "precio-usd", "base", "base-usd",
        "costo", "costo-usd", "margen", "comision", "acciones"
    ];

    [Fact]
    public async Task ConCotizacion_EncabezadoCeldasYPanelUsanLaMismaLista_YLasOcultasPorDefectoSalenMarcadas()
    {
        await OcultarCotizacionesAsync();
        var codigo = await SembrarProductoAsync();
        await PublicarOficialAsync(1600m);
        try
        {
            var html = await LeerAsync(_factory.CreateAuthenticatedClient(), $"/Catalogo?searchTerm={codigo}");

            var encabezado = Entre(html, "inv-table--productos", "</thead>");
            var fila = Entre(html, $"data-producto-codigo=\"{codigo}\"", "</tr>");
            var panel = Entre(html, "id=\"catalogo-columnas\"", "</ol>");

            Assert.Equal(TodasConCosto, Columnas(encabezado, "th"));
            Assert.Equal(TodasConCosto, Columnas(fila, "td|th"));
            Assert.Equal(TodasConCosto[2..^1], Columnas(panel, "li"));
            // Acá todas se pueden ocultar: con la marca de columna fija, el script descartaría la preferencia al recargar.
            Assert.DoesNotContain("data-protegida", panel);
            // Producto: columna principal con ancho elegible, con borde en su encabezado y su fila en el panel (sin data-col).
            Assert.Contains("data-col-fija=\"producto\"", panel);
            Assert.Contains("data-col-borde", Entre(encabezado, "data-col=\"producto\"", "</th>"));

            foreach (var oculta in new[] { "codigo", "categoria", "marca", "base", "base-usd", "costo", "costo-usd" })
            {
                Assert.Contains("data-col-oculta", Etiqueta(encabezado, "th", oculta));
                Assert.Contains("data-col-oculta", Etiqueta(fila, "td", oculta));
            }
            foreach (var visible in new[] { "stock", "precio", "precio-usd", "margen", "comision" })
            {
                Assert.DoesNotContain("data-col-oculta", Etiqueta(encabezado, "th", visible));
                Assert.DoesNotContain("data-col-oculta", Etiqueta(fila, "td", visible));
            }
            // Fuera de la tarjeta: lo que solo existe en la tabla.
            Assert.Contains("data-col-extra", Etiqueta(fila, "td", "margen"));
            Assert.DoesNotContain("data-col-extra", Etiqueta(fila, "td", "comision"));

            // Los pesos no se convierten con «Ver en USD»: el equivalente tiene su propia columna.
            foreach (var pesos in new[] { "precio", "base", "costo" })
                Assert.Contains("data-moneda-fija", Etiqueta(fila, "td", pesos));

            Assert.Contains("data-moneda-principal=\"ARS\"", html);
            Assert.Contains("US$ 2,00", fila);   // precio vigente 3.200 / 1.600
            Assert.Contains("US$ 0,625", fila);  // costo 1.000 / 1.600
            // Solo la columna ordenada lleva aria-sort.
            Assert.Single(Regex.Matches(encabezado, "aria-sort="));
        }
        finally
        {
            await OcultarCotizacionesAsync();
        }
    }

    [Fact]
    public async Task ConVerEnUsd_CadaImporteEnDolaresVaAntesQueSuParEnPesos_TambienEnLaRespuestaParcial()
    {
        await OcultarCotizacionesAsync();
        var codigo = await SembrarProductoAsync();
        await PublicarOficialAsync(1600m);
        await FijarMonedaVisibleAsync(TestAuthHandler.UserId, CodigoMoneda.USD);
        try
        {
            var client = _factory.CreateAuthenticatedClient();
            foreach (var url in new[] { $"/Catalogo?searchTerm={codigo}", $"/Catalogo?searchTerm={codigo}&parcial=true" })
            {
                var html = await LeerAsync(client, url);
                var encabezado = Columnas(Entre(html, "inv-table--productos", "</thead>"), "th");
                var fila = Columnas(Entre(html, $"data-producto-codigo=\"{codigo}\"", "</tr>"), "td|th");

                Assert.Contains("data-moneda-principal=\"USD\"", html);
                Assert.Equal(encabezado, fila);
                Assert.True(Array.IndexOf(encabezado, "precio-usd") < Array.IndexOf(encabezado, "precio"));
                Assert.True(Array.IndexOf(encabezado, "base-usd") < Array.IndexOf(encabezado, "base"));
                Assert.True(Array.IndexOf(encabezado, "costo-usd") < Array.IndexOf(encabezado, "costo"));
            }
        }
        finally
        {
            await FijarMonedaVisibleAsync(TestAuthHandler.UserId, null);
            await OcultarCotizacionesAsync();
        }
    }

    [Fact]
    public async Task SinPermisoDeEdicion_NoRecibeColumnasDeCosto_NiEnElPanel()
    {
        await OcultarCotizacionesAsync();
        var codigo = await SembrarProductoAsync();
        await PublicarOficialAsync(1600m);
        try
        {
            var html = await LeerAsync(_factory.CreateClientWithUserId(CustomWebApplicationFactory.ProductoSoloLecturaUserId), $"/Catalogo?searchTerm={codigo}");

            Assert.Contains(codigo, html);
            Assert.DoesNotContain("data-col=\"costo\"", html);
            Assert.DoesNotContain("data-col=\"costo-usd\"", html);
            Assert.Contains("data-col=\"margen\"", html);
            Assert.Contains("data-col=\"base-usd\"", html);
        }
        finally
        {
            await OcultarCotizacionesAsync();
        }
    }

    [Fact]
    public async Task CatalogoDolarizado_LaLineaDeCostoDeLaTarjeta_SoloLaRecibeQuienPuedeVerElCosto()
    {
        // Con el catálogo dolarizado, la tarjeta (teléfono y tablet) muestra «Costo $ … · ref. US$ …» dentro del precio. Es el mismo
        // dato que las columnas Costo y Costo US$: la misma restricción en cualquier dispositivo (pedido del propietario 2026-12-20).
        await OcultarCotizacionesAsync();
        var codigo = await SembrarProductoAsync(precioCompraUsd: 0.66m);
        var url = $"/Catalogo?searchTerm={codigo}";

        var conPermiso = Entre(await LeerAsync(_factory.CreateAuthenticatedClient(), url), $"data-producto-codigo=\"{codigo}\"", "</tr>");
        var sinPermiso = Entre(
            await LeerAsync(_factory.CreateClientWithUserId(CustomWebApplicationFactory.ProductoSoloLecturaUserId), url),
            $"data-producto-codigo=\"{codigo}\"", "</tr>");

        Assert.Contains("Costo $", conPermiso);
        Assert.Contains("US$ 0,66", conPermiso);
        Assert.DoesNotContain("Costo $", sinPermiso);
        Assert.DoesNotContain("0,66", sinPermiso);
        // El margen sigue a la vista de todos (decisión del propietario).
        Assert.Contains("Margen sobre costo", sinPermiso);
    }

    [Fact]
    public async Task SinCotizacion_NoHayColumnasEnDolares_NiEnElPanel()
    {
        await OcultarCotizacionesAsync();
        var codigo = await SembrarProductoAsync();

        var html = await LeerAsync(_factory.CreateAuthenticatedClient(), $"/Catalogo?searchTerm={codigo}");

        Assert.Equal(
            new[] { "seleccion", "producto", "codigo", "categoria", "marca", "stock", "precio", "base", "costo", "margen", "comision", "acciones" },
            Columnas(Entre(html, $"data-producto-codigo=\"{codigo}\"", "</tr>"), "td|th"));
        foreach (var dolares in new[] { "precio-usd", "base-usd", "costo-usd" })
            Assert.DoesNotContain($"data-col=\"{dolares}\"", html);
        // Sin equivalentes, el precio en pesos vuelve a convertirse con «Ver en USD» como antes.
        Assert.DoesNotContain("data-moneda-fija", Etiqueta(Entre(html, $"data-producto-codigo=\"{codigo}\"", "</tr>"), "td", "precio"));
    }
}
