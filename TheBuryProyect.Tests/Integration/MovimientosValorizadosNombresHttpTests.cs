using System.Net;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Movimientos valorizados mostraba los nombres internos del origen del costo y de la referencia («VentaDetalleSnapshot»,
/// «AjusteUnidad:Baja») en el filtro, en la tabla y en el Excel. El valor del filtro sigue siendo el interno.
/// </summary>
[Collection("HttpIntegration.4")]
public class MovimientosValorizadosNombresHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    [Fact]
    public async Task PantallaYExcel_MuestranNombresLegibles_YElFiltroConservaElValor()
    {
        await factory.SeedTestUserAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var producto = new Producto
            {
                Codigo = "QA-MV", Nombre = "Producto MV", PrecioCompra = 10m, PrecioVenta = 20m, Activo = true,
                Categoria = new Categoria { Codigo = "QAMV", Nombre = "QA MV" }, Marca = new Marca { Codigo = "QAMV", Nombre = "QA MV" }
            };
            ctx.Productos.Add(producto);
            foreach (var fuente in FuenteCostoUi.Todas)
            {
                ctx.MovimientosStock.Add(new MovimientoStock
                {
                    Producto = producto, Tipo = TipoMovimiento.Salida, Cantidad = 1m, StockAnterior = 2m, StockNuevo = 1m,
                    CostoUnitarioAlMomento = 10m, CostoTotalAlMomento = 10m, FuenteCosto = fuente, Referencia = "AjusteUnidad:Baja"
                });
            }
            await ctx.SaveChangesAsync();
        }
        var client = factory.CreateAuthenticatedClient();

        var token = Regex.Match(await client.GetStringAsync("/Reporte/MovimientosValorizados"), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        var respuesta = await client.PostAsync("/Reporte/MovimientosValorizados", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value), ["FuenteCosto"] = "VentaDetalleSnapshot"
        }));
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
        var excel = await client.GetByteArrayAsync("/Reporte/ExportarMovimientosValorizadosExcel");

        Assert.Contains("<option value=\"VentaDetalleSnapshot\" selected=\"selected\">Venta</option>", html);
        Assert.Contains(">Venta</td>", html);
        Assert.Contains("Baja de unidad", html);
        Assert.DoesNotContain("AjusteUnidad:", html);
        Assert.All(FuenteCostoUi.Todas, f => Assert.DoesNotContain($">{f}<", html));

        using var libro = new XLWorkbook(new MemoryStream(excel));
        var textos = libro.Worksheet(1).CellsUsed().Select(c => c.GetString()).ToHashSet();
        Assert.All(FuenteCostoUi.Todas, f => Assert.Contains(FuenteCostoUi.Legible(f), textos));
        Assert.Contains("Baja de unidad", textos);
        Assert.DoesNotContain(textos, t => FuenteCostoUi.Todas.Contains(t) || t.StartsWith("AjusteUnidad:", StringComparison.Ordinal));
    }
}
