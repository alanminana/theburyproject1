using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tanda de permisos de dólares (L4): el catálogo muestra el equivalente en US$ del precio vigente con el oficial comprador efectivo (D-5),
/// también en la respuesta parcial del filtro por categoría, sin escribir ningún precio. Sin cotización publicada no hay columna y se avisa.
/// </summary>
[Collection("HttpIntegration.4")]
public sealed class CatalogoEquivalenteUsdHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory;

    public CatalogoEquivalenteUsdHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public Task InitializeAsync() => _factory.SeedTestUserAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<AppDbContext> ContextoAsync()
    {
        var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
    }

    private async Task<(int CategoriaId, string Codigo)> SembrarProductoAsync(decimal precio)
    {
        await using var ctx = await ContextoAsync();
        var code = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var cat = new Categoria { Codigo = code, Nombre = "Cat-" + code, Activo = true };
        var marca = new Marca { Codigo = code, Nombre = "Marca-" + code, Activo = true };
        ctx.AddRange(cat, marca);
        await ctx.SaveChangesAsync();
        ctx.Productos.Add(new Producto
        {
            Codigo = "EQ" + code, Nombre = "Equivalente " + code, CategoriaId = cat.Id, MarcaId = marca.Id,
            PrecioCompra = 1000m, PrecioVenta = precio, PorcentajeIVA = 21m, StockActual = 5m, Activo = true
        });
        await ctx.SaveChangesAsync();
        return (cat.Id, "EQ" + code);
    }

    private async Task<int> PublicarOficialAsync(decimal compra)
    {
        await using var ctx = await ContextoAsync();
        var ahora = DateTime.UtcNow;
        var cotizacion = new DolarCotizacion
        {
            Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
            Compra = compra, Venta = compra + 50m, FechaDatoUtc = ahora.AddMinutes(-5), RegistradaUtc = ahora, UltimaVerificacionUtc = ahora
        };
        ctx.CotizacionesDolar.Add(cotizacion);
        await ctx.SaveChangesAsync();
        return cotizacion.Id;
    }

    private async Task OcultarCotizacionesAsync()
    {
        await using var ctx = await ContextoAsync();
        await ctx.CotizacionesDolar.IgnoreQueryFilters().ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true));
    }

    private async Task<decimal> PrecioGuardadoAsync(string codigo)
    {
        await using var ctx = await ContextoAsync();
        return await ctx.Productos.Where(p => p.Codigo == codigo).Select(p => p.PrecioVenta).SingleAsync();
    }

    [Fact]
    public async Task ConCotizacion_ElCatalogoYElFiltroPorCategoriaMuestranElEquivalente_SinTocarElPrecio()
    {
        await OcultarCotizacionesAsync();
        var (categoriaId, codigo) = await SembrarProductoAsync(2830m);
        await PublicarOficialAsync(1415m);
        try
        {
            var client = _factory.CreateAuthenticatedClient();

            foreach (var url in new[] { $"/Catalogo?searchTerm={codigo}", $"/Catalogo?categoriaId={categoriaId}&parcial=true" })
            {
                var respuesta = await client.GetAsync(url);
                Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
                var html = await respuesta.Content.ReadAsStringAsync();
                // Columnas configurables (2026-12-20): el encabezado lleva clave, enlace de orden y asas.
                Assert.Matches("data-col=\"precio-usd\"\\s+class=\"erp-col-config inv-col-num inv-col-equivalente\"", html);
                Assert.Matches("data-resultados-link(=\"\")?>Equivalente US\\$ <span", html);
                Assert.Contains("US$ 2,00", html);
                Assert.Contains("Equivalente US$ al oficial comprador $ 1.415,00", html);
                Assert.Contains(codigo, html);
            }

            Assert.Equal(2830m, await PrecioGuardadoAsync(codigo));
        }
        finally
        {
            await OcultarCotizacionesAsync();
        }
    }

    [Fact]
    public async Task SinCotizacion_NoHayColumna_YSeAvisaPorQue()
    {
        await OcultarCotizacionesAsync();
        var (_, codigo) = await SembrarProductoAsync(1500m);
        var client = _factory.CreateAuthenticatedClient();

        var html = await (await client.GetAsync($"/Catalogo?searchTerm={codigo}")).Content.ReadAsStringAsync();

        Assert.Contains(codigo, html);
        Assert.DoesNotContain("inv-col-equivalente", html);
        Assert.DoesNotContain("data-col=\"precio-usd\"", html);
        Assert.Contains("Sin cotización del dólar publicada: no se muestran equivalentes en US$.", html);
    }
}
