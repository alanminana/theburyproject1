using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// H-QA02-2: la columna «Cliente / venta» de Producto/Unidades mostraba el id interno de la línea (#VentaDetalleId)
/// como si fuera el número de venta. Ahora muestra el número de la venta y lo enlaza a su detalle solo si el usuario
/// puede ver ventas. Prueba por HTTP real: consulta, mapeo y vista Razor.
/// </summary>
[Collection("HttpIntegration.1")]
public class ProductoUnidadesVentaHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private const int ProductoId = 9111;
    private const string NumeroVenta = "VTA-QA-9111";
    private readonly CustomWebApplicationFactory _factory;

    public ProductoUnidadesVentaHttpTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SinVentasView_MuestraElNumeroDeVentaSinEnlace()
    {
        var ventaId = await SeedUnidadVendidaAsync();
        await _factory.SeedUserWithProductoEditSinCostoEnvioAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ProductoEditSinCostoEnvioUserId);

        var html = await GetUnidadesAsync(client);

        Assert.Contains(NumeroVenta, html);
        Assert.DoesNotContain($"/Venta/Details/{ventaId}\"", html);
    }

    [Fact]
    public async Task ConVentasView_EnlazaElNumeroDeVentaASuDetalle()
    {
        var ventaId = await SeedUnidadVendidaAsync();
        await _factory.SeedUserWithProductoVerConVentasAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ProductoVerConVentasUserId);

        var html = await GetUnidadesAsync(client);

        Assert.Contains($"href=\"/Venta/Details/{ventaId}\"", html);
        Assert.Contains($">{NumeroVenta}</a>", html);
    }

    private async Task<string> GetUnidadesAsync(HttpClient client)
    {
        var response = await client.GetAsync($"/Producto/Unidades/{ProductoId}");
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // El id interno de la línea ya no se muestra como si fuera el número de la venta.
        Assert.DoesNotMatch(@"·\s*#\d+", html);
        return html;
    }

    private async Task<AppDbContext> NewContextAsync()
    {
        var scope = _factory.Services.CreateScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        return await factory.CreateDbContextAsync();
    }

    /// <summary>Producto con una unidad vendida en una venta confirmada. Idempotente: la fábrica comparte la base.</summary>
    private async Task<int> SeedUnidadVendidaAsync()
    {
        await using var db = await NewContextAsync();
        var existente = await db.Ventas.AsNoTracking().FirstOrDefaultAsync(v => v.Numero == NumeroVenta);
        if (existente != null)
            return existente.Id;

        db.Categorias.Add(new Categoria { Id = 9111, Nombre = "Cat unidades venta", RowVersion = new byte[8] });
        db.Marcas.Add(new Marca { Id = 9111, Nombre = "Marca unidades venta", RowVersion = new byte[8] });
        db.Productos.Add(new Producto
        {
            Id = ProductoId, Codigo = "QA-UNI-VTA", Nombre = "Producto unidades venta", CategoriaId = 9111, MarcaId = 9111,
            PrecioCompra = 100m, PrecioVenta = 150m, PorcentajeIVA = 21m, StockActual = 0m, RequiereNumeroSerie = true,
            Activo = true, RowVersion = new byte[8]
        });
        var cliente = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = "91110001", Apellido = "Unidades", Nombre = "Ana",
            NombreCompleto = "Unidades Ana", Telefono = "0000", Domicilio = "Base de integración", Activo = true,
            NivelRiesgo = NivelRiesgoCredito.AprobadoTotal, RowVersion = new byte[8]
        };
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();

        var venta = new Venta
        {
            ClienteId = cliente.Id, Numero = NumeroVenta, Estado = EstadoVenta.Confirmada, TipoPago = TipoPago.Efectivo,
            Total = 150m, FechaVenta = DateTime.UtcNow, RowVersion = new byte[8]
        };
        db.Ventas.Add(venta);
        await db.SaveChangesAsync();

        var unidad = new ProductoUnidad
        {
            ProductoId = ProductoId, CodigoInternoUnidad = "QA-UNI-VTA-U-0001", NumeroSerie = "SN-QA-9111",
            Estado = EstadoUnidad.Vendida, FechaIngreso = DateTime.UtcNow.AddDays(-2), FechaVenta = DateTime.UtcNow,
            ClienteId = cliente.Id, RowVersion = new byte[8]
        };
        db.ProductoUnidades.Add(unidad);
        await db.SaveChangesAsync();

        var detalle = new VentaDetalle
        {
            VentaId = venta.Id, ProductoId = ProductoId, Cantidad = 1, PrecioUnitario = 150m, Subtotal = 150m,
            CostoUnitarioAlMomento = 100m, CostoTotalAlMomento = 100m, ProductoUnidadId = unidad.Id, RowVersion = new byte[8]
        };
        db.VentaDetalles.Add(detalle);
        await db.SaveChangesAsync();

        unidad.VentaDetalleId = detalle.Id;
        await db.SaveChangesAsync();
        return venta.Id;
    }
}
