using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>Altas de producto y lotes de precios en modo dolarizado, por las mismas rutas que usa la aplicación.</summary>
public partial class DolarizacionHttpTests
{
    [Fact]
    public async Task Dolarizado_AltaDeProducto_ExigeLaCotizacionAplicada_YDerivaLasReferencias()
    {
        await FijarModoAsync(dolarizado: true);
        try
        {
            using var client = _factory.CreateClient();
            var (categoria, marca) = await ClasificacionAsync();
            var codigo = "ALTA-" + Guid.NewGuid().ToString("N")[..8];
            var html = await client.GetStringAsync("/ServiciosVenta");
            var antiforgery = Antiforgery(html);
            var declarado = await TokenAsync();
            Dictionary<string, string> Campos(string? token)
            {
                var campos = new Dictionary<string, string>
                {
                    ["__RequestVerificationToken"] = antiforgery, ["Codigo"] = codigo, ["Nombre"] = "Alta en dólares",
                    ["CategoriaId"] = categoria.ToString(CultureInfo.InvariantCulture),
                    ["MarcaId"] = marca.ToString(CultureInfo.InvariantCulture),
                    ["PrecioCompra"] = "1234,56", ["PrecioVenta"] = "2500", ["PorcentajeIVA"] = "21",
                    ["StockActual"] = "3", ["StockMinimo"] = "1", ["Activo"] = "true"
                };
                if (token != null)
                    campos["TokenMonetario"] = token;
                return campos;
            }

            foreach (var token in new[] { null, "1:999999" })
            {
                var rechazo = Regex.Unescape(await PostAsync(client, "/Producto/CreateAjax", Campos(token)));
                Assert.Contains("\"success\":false", rechazo);
                Assert.Contains("La cotización aplicada o el modo monetario cambiaron", rechazo);
                await ConContextoAsync(async context =>
                {
                    Assert.False(await context.Productos.IgnoreQueryFilters().AnyAsync(p => p.Codigo == codigo));
                    Assert.False(await context.MovimientosStock.AnyAsync(m => m.Producto.Codigo == codigo));
                });
            }

            var alta = await PostAsync(client, "/Producto/CreateAjax", Campos(declarado));

            Assert.Contains("\"success\":true", alta);
            await ConContextoAsync(async context =>
            {
                var producto = await context.Productos.AsNoTracking().SingleAsync(p => p.Codigo == codigo);
                Assert.Equal((1_234.56m, (decimal?)1.23456m, 2_500m, (decimal?)2.5m),
                    (producto.PrecioCompra, producto.PrecioCompraUsd, producto.PrecioVenta, producto.PrecioVentaUsd));
                Assert.Equal(((decimal?)0m, (decimal?)0m, (decimal?)0m),
                    (producto.CostoEnvioUsd, producto.PercepcionesCompraUsd, producto.OtrosCostosCompraUsd));
                var movimiento = await context.MovimientosStock.AsNoTracking().SingleAsync(m => m.ProductoId == producto.Id);
                Assert.Equal(1_234.56m, movimiento.CostoUnitarioAlMomento);
            });
        }
        finally
        {
            await FijarModoAsync(dolarizado: false);
        }
    }

    [Fact]
    public async Task Dolarizado_AltaDesdeMercadoLibre_ExigeLaCotizacion_VinculaYNoPublicaNada()
    {
        await FijarModoAsync(dolarizado: true);
        try
        {
            using var client = _factory.CreateClient();
            var (categoria, marca) = await ClasificacionAsync();
            var codigo = "ML-" + Guid.NewGuid().ToString("N")[..8];
            var listingId = 0;
            await ConContextoAsync(async context =>
            {
                var cuenta = new MercadoLibreAccount
                {
                    MeliUserId = Random.Shared.Next(1, int.MaxValue), Nickname = "QA",
                    AccessTokenEncrypted = "sin-uso", RefreshTokenEncrypted = "sin-uso", Activa = false
                };
                var listing = new MercadoLibreListing
                {
                    Account = cuenta, ItemId = "MLA" + codigo, Titulo = "Publicación de prueba", Precio = 15_000m,
                    AvailableQuantity = 2, Status = "paused"
                };
                context.Add(listing);
                await context.SaveChangesAsync();
                listingId = listing.Id;
            });
            var pagina = await client.GetStringAsync($"/MercadoLibre/ListingCrearProducto/{listingId}");
            Assert.Contains("name=\"token-monetario\"", pagina);
            Assert.Contains("token-monetario.js", pagina);
            var antiforgery = Antiforgery(pagina);
            var declarado = await TokenAsync();
            Dictionary<string, string> Campos(string? token)
            {
                var campos = new Dictionary<string, string>
                {
                    ["__RequestVerificationToken"] = antiforgery,
                    ["ListingId"] = listingId.ToString(CultureInfo.InvariantCulture),
                    ["Codigo"] = codigo, ["Nombre"] = "Desde publicación",
                    ["CategoriaId"] = categoria.ToString(CultureInfo.InvariantCulture),
                    ["MarcaId"] = marca.ToString(CultureInfo.InvariantCulture),
                    ["PrecioCompra"] = "9000", ["PrecioVenta"] = "15000", ["PorcentajeIVA"] = "21", ["StockInicial"] = "2"
                };
                if (token != null)
                    campos["TokenMonetario"] = token;
                return campos;
            }

            var rechazo = await PostAsync(client, "/MercadoLibre/ListingCrearProducto", Campos(null));
            Assert.Contains("La cotización aplicada o el modo monetario cambiaron", rechazo);
            await ConContextoAsync(async context =>
            {
                Assert.False(await context.Productos.IgnoreQueryFilters().AnyAsync(p => p.Codigo == codigo));
                Assert.Null((await context.MercadoLibreListings.AsNoTracking().SingleAsync(l => l.Id == listingId)).ProductoId);
            });

            await PostAsync(client, "/MercadoLibre/ListingCrearProducto", Campos(declarado));

            await ConContextoAsync(async context =>
            {
                var producto = await context.Productos.AsNoTracking().SingleAsync(p => p.Codigo == codigo);
                Assert.Equal(((decimal?)9m, (decimal?)15m), (producto.PrecioCompraUsd, producto.PrecioVentaUsd));
                var listing = await context.MercadoLibreListings.AsNoTracking().SingleAsync(l => l.Id == listingId);
                Assert.Equal((producto.Id, 15_000m, "paused"), (listing.ProductoId, listing.Precio, listing.Status));
                // Solo la operación local: nada que escriba en Mercado Libre.
                Assert.Equal(["CrearProductoDesdeListing"], await context.MercadoLibreSyncLogs.AsNoTracking()
                    .Where(l => l.ListingId == listingId).Select(l => l.Operacion).ToListAsync());
            });
        }
        finally
        {
            await FijarModoAsync(dolarizado: false);
        }
    }

    [Fact]
    public async Task Dolarizado_LoteDePrecios_SeSimulaApruebaAplicaYRevierte_DesdeLasPantallas()
    {
        await FijarModoAsync(dolarizado: true);
        try
        {
            using var client = _factory.CreateClient();
            var (categoria, marca) = await ClasificacionAsync();
            var productoId = 0;
            var listaId = 0;
            await ConContextoAsync(async context =>
            {
                var sufijo = Guid.NewGuid().ToString("N")[..8];
                var lista = new ListaPrecio { Codigo = "L" + sufijo, Nombre = "Lista " + sufijo, Activa = true };
                var producto = new Producto
                {
                    Codigo = "LOTE-" + sufijo, Nombre = "Producto de lote", CategoriaId = categoria, MarcaId = marca,
                    PrecioCompra = 600m, PrecioCompraUsd = 0.6m, PrecioVenta = 1_000m, PrecioVentaUsd = 1m,
                    CostoEnvioUsd = 0m, PercepcionesCompraUsd = 0m, OtrosCostosCompraUsd = 0m
                };
                var fila = new ProductoPrecioLista
                {
                    Producto = producto, Lista = lista, VigenciaDesde = DateTime.UtcNow.AddDays(-1), EsVigente = true,
                    Precio = 900m, PrecioUsd = 0.9m, Costo = 600m, CostoUsd = 0.6m, MargenValor = 300m
                };
                context.Add(fila);
                context.ProyeccionSuspendida = true;
                await context.SaveChangesAsync();
                (productoId, listaId) = (producto.Id, lista.Id);
            });
            var antiforgery = Antiforgery(await client.GetStringAsync("/ServiciosVenta"));
            async Task<(decimal, decimal?)> VigenteAsync()
            {
                (decimal, decimal?) valor = default;
                await ConContextoAsync(async context =>
                {
                    var fila = await context.ProductosPrecios.AsNoTracking()
                        .SingleAsync(p => p.ProductoId == productoId && p.ListaId == listaId && p.EsVigente);
                    valor = (fila.Precio, fila.PrecioUsd);
                });
                return valor;
            }

            await PostAsync(client, "/CambiosPrecios/SimularDesdeCatalogo", new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = antiforgery, ["Alcance"] = "seleccionados",
                ["ProductoIdsText"] = productoId.ToString(CultureInfo.InvariantCulture),
                ["ListasPrecioIds"] = listaId.ToString(CultureInfo.InvariantCulture),
                ["ValorInput"] = "10", ["TipoCambio"] = "porcentaje"
            });
            var lote = 0;
            await ConContextoAsync(async context => lote = await context.PriceChangeBatches.AsNoTracking()
                .Where(b => b.Items.Any(i => i.ProductoId == productoId)).Select(b => b.Id).SingleAsync());
            Assert.Equal((900m, (decimal?)0.9m), await VigenteAsync());

            await PostAsync(client, $"/CambiosPrecios/Aprobar/{lote}", await CamposDeLoteAsync(antiforgery, lote));
            await PostAsync(client, $"/CambiosPrecios/AplicarConfirmed/{lote}", await CamposDeLoteAsync(antiforgery, lote));

            await AssertEstadoDeLoteAsync(lote, EstadoBatch.Aplicado);
            Assert.Equal((990m, (decimal?)0.99m), await VigenteAsync());

            var reversion = await CamposDeLoteAsync(antiforgery, lote);
            reversion["motivo"] = "Prueba de reversión";
            await PostAsync(client, $"/CambiosPrecios/RevertirConfirmed/{lote}", reversion);

            await AssertEstadoDeLoteAsync(lote, EstadoBatch.Revertido);
            Assert.Equal((900m, (decimal?)0.9m), await VigenteAsync());
        }
        finally
        {
            await FijarModoAsync(dolarizado: false);
        }
    }

    private async Task AssertEstadoDeLoteAsync(int lote, EstadoBatch esperado) => await ConContextoAsync(async context =>
        Assert.Equal(esperado,
            (await context.PriceChangeBatches.AsNoTracking().SingleAsync(b => b.Id == lote)).Estado));

    private async Task<Dictionary<string, string>> CamposDeLoteAsync(string antiforgery, int lote)
    {
        var version = string.Empty;
        await ConContextoAsync(async context => version = Convert.ToBase64String(
            (await context.PriceChangeBatches.AsNoTracking().SingleAsync(b => b.Id == lote)).RowVersion));
        return new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = antiforgery, ["rowVersion"] = version
        };
    }

    private async Task<(int Categoria, int Marca)> ClasificacionAsync()
    {
        (int, int) ids = default;
        await ConContextoAsync(async context =>
        {
            var sufijo = Guid.NewGuid().ToString("N")[..8];
            var categoria = new Categoria { Codigo = "C" + sufijo, Nombre = "Categoría " + sufijo, Activo = true };
            var marca = new Marca { Codigo = "M" + sufijo, Nombre = "Marca " + sufijo, Activo = true };
            context.AddRange(categoria, marca);
            await context.SaveChangesAsync();
            ids = (categoria.Id, marca.Id);
        });
        return ids;
    }

    private async Task<string> TokenAsync()
    {
        var token = string.Empty;
        await ConContextoAsync(async context =>
            token = (await Services.Moneda.ReferenciaMonetaria.LeerAsync(context)).Token);
        return token;
    }

    private async Task ConContextoAsync(Func<AppDbContext, Task> accion)
    {
        using var scope = _factory.Services.CreateScope();
        await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private static async Task<string> PostAsync(HttpClient client, string url, Dictionary<string, string> campos)
    {
        var respuesta = await client.PostAsync(url, new FormUrlEncodedContent(campos));
        Assert.True((int)respuesta.StatusCode < 400, $"{url}: {(int)respuesta.StatusCode}");
        return System.Net.WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }
}
