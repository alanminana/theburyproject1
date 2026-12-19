using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// P0-1 (auditoría frontend 2026-12-18): el modal de edición del catálogo enviaba el costo real (PrecioCompra) en 0
/// cuando su JavaScript no recalculaba el oculto, y el servidor lo persistía. Ahora, si llega la compra con IVA
/// (PrecioCompraTotalConIva), EditAjax resuelve el costo desde sus componentes antes del control de precios.apply.
/// Pruebas por HTTP real: binding del formulario, permisos, validación y ausencia de escrituras en los rechazos.
/// </summary>
[Collection("HttpIntegration.1")]
public class ProductoCostoRealHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private const int ProductoId = 9110;
    private readonly CustomWebApplicationFactory _factory;

    public ProductoCostoRealHttpTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SinPreciosApply_OcultoEnCeroConComponentesSinCambios_GuardaLosDatosYConservaElCosto()
    {
        await SeedProductoAsync();
        await _factory.SeedUserWithProductoEditSinCostoEnvioAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ProductoEditSinCostoEnvioUserId);

        var (status, json) = await EditAjaxAsync(client, nombre: "Nombre nuevo", ocultoPrecioCompra: "0", compraConIva: "1000.00");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(json.RootElement.GetProperty("success").GetBoolean(), json.RootElement.ToString());
        var p = await ProductoAsync();
        Assert.Equal("Nombre nuevo", p.Nombre);
        Assert.Equal(1000m, p.PrecioCompra);
        Assert.Equal(0, await ContarHistoricosAsync());
    }

    [Fact]
    public async Task SinPreciosApply_CambiarLaCompraConIva_EsRechazadoAunqueElOcultoTraigaElCostoGuardado()
    {
        await SeedProductoAsync();
        await _factory.SeedUserWithProductoEditSinCostoEnvioAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ProductoEditSinCostoEnvioUserId);

        var (status, json) = await EditAjaxAsync(client, nombre: "Nombre nuevo", ocultoPrecioCompra: "1000.00", compraConIva: "900.00");

        Assert.Equal(HttpStatusCode.Forbidden, status);
        Assert.False(json.RootElement.GetProperty("success").GetBoolean());
        var p = await ProductoAsync();
        Assert.Equal("Producto costo real", p.Nombre);
        Assert.Equal(1000m, p.PrecioCompra);
        Assert.Equal(0, await ContarHistoricosAsync());
    }

    [Fact]
    public async Task ConCostoEnvioSinPreciosApply_CambiarElEnvioCambiaElCosto_YExigePreciosApply()
    {
        // El envío es parte del costo real: con productos.editshippingcost pero sin precios.apply, cambiarlo
        // modifica PrecioCompra y se rechaza (igual que cuando el oculto del JS sí sumaba el envío nuevo).
        await SeedProductoAsync();
        await _factory.SeedUserWithProductoEditConCostoEnvioAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ProductoEditConCostoEnvioUserId);

        var (status, _) = await EditAjaxAsync(client, nombre: "Producto costo real", ocultoPrecioCompra: "1050.00", compraConIva: "1000.00",
            costoEnvio: "50");

        Assert.Equal(HttpStatusCode.Forbidden, status);
        var p = await ProductoAsync();
        Assert.Equal(1000m, p.PrecioCompra);
        Assert.Equal(0m, p.CostoEnvio);
    }

    [Fact]
    public async Task ConPreciosApply_CompraConIvaEnFormatoArgentino_GuardaLaSumaDeLosComponentes()
    {
        await SeedProductoAsync();
        await _factory.SeedUserWithProductoEditConPreciosAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ProductoEditConPreciosUserId);

        var (status, json) = await EditAjaxAsync(client, nombre: "Producto costo real", ocultoPrecioCompra: "0", compraConIva: "1.200,50",
            percepciones: "9,50");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(json.RootElement.GetProperty("success").GetBoolean(), json.RootElement.ToString());
        var p = await ProductoAsync();
        Assert.Equal(1210m, p.PrecioCompra);
        Assert.Equal(9.5m, p.PercepcionesCompra);
        Assert.Equal(1, await ContarHistoricosAsync());
    }

    [Fact]
    public async Task ConPreciosApply_CompraConIvaVacia_RigeElContratoAnteriorDelOculto()
    {
        await SeedProductoAsync();
        await _factory.SeedUserWithProductoEditConPreciosAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ProductoEditConPreciosUserId);

        var (status, json) = await EditAjaxAsync(client, nombre: "Producto costo real", ocultoPrecioCompra: "1100", compraConIva: "");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(json.RootElement.GetProperty("success").GetBoolean(), json.RootElement.ToString());
        Assert.Equal(1100m, (await ProductoAsync()).PrecioCompra);
    }

    [Theory]
    [InlineData("abc", "0", "1000")]
    [InlineData("-5", "0", "1000")]
    [InlineData("20000000", "1", "1000")] // cada campo es válido, pero el costo real supera el máximo
    public async Task ConPreciosApply_CompraConIvaInvalida_NoPersisteNada(string compraConIva, string percepciones, string oculto)
    {
        await SeedProductoAsync();
        await _factory.SeedUserWithProductoEditConPreciosAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ProductoEditConPreciosUserId);

        var (status, json) = await EditAjaxAsync(client, nombre: "Nombre nuevo", ocultoPrecioCompra: oculto, compraConIva: compraConIva,
            percepciones: percepciones);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.False(json.RootElement.GetProperty("success").GetBoolean());
        Assert.True(json.RootElement.GetProperty("errors").TryGetProperty("PrecioCompraTotalConIva", out _), json.RootElement.ToString());
        var p = await ProductoAsync();
        Assert.Equal("Producto costo real", p.Nombre);
        Assert.Equal(1000m, p.PrecioCompra);
        Assert.Equal(0, await ContarHistoricosAsync());
    }

    [Theory]
    [InlineData("21000000")] // supera el máximo: con gastos históricos mayores al costo, el JS suma más que lo guardado
    [InlineData("abc")]
    // Segunda revisión Codex: los extremos de decimal no pueden desbordar la comparación con el costo resuelto (antes, 500).
    [InlineData("-79228162514264337593543950335")]
    [InlineData("79228162514264337593543950335")]
    public async Task SinPreciosApply_OcultoInvalidoConComponentesSinCambios_GuardaYConservaElCosto(string oculto)
    {
        // Revisión Codex: el oculto PrecioCompra solo se compara cuando llega la compra con IVA. Antes, su validación
        // ([MontoArgentino]) cortaba la edición en ModelState aunque el costo resuelto fuera el guardado.
        await SeedProductoAsync();
        await FijarCostoAsync(costo: 19_000_000m, envio: 11_000_000m, percepciones: 10_000_000m);
        await _factory.SeedUserWithProductoEditSinCostoEnvioAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ProductoEditSinCostoEnvioUserId);

        // Lo que muestra el formulario: compra = max(0, costo - gastos) = 0 y los gastos guardados.
        var (status, json) = await EditAjaxAsync(client, nombre: "Nombre nuevo", ocultoPrecioCompra: oculto, compraConIva: "0",
            costoEnvio: "11000000", percepciones: "10000000");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(json.RootElement.GetProperty("success").GetBoolean(), json.RootElement.ToString());
        var p = await ProductoAsync();
        Assert.Equal("Nombre nuevo", p.Nombre);
        Assert.Equal(19_000_000m, p.PrecioCompra);
        Assert.Equal(0, await ContarHistoricosAsync());
    }

    [Fact]
    public async Task ConPreciosApply_SinCompraConIva_ElOcultoFueraDeRangoSigueRechazado()
    {
        // Contrato anterior (sin compra con IVA): el oculto es el costo y conserva su validación.
        await SeedProductoAsync();
        await _factory.SeedUserWithProductoEditConPreciosAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ProductoEditConPreciosUserId);

        var (status, json) = await EditAjaxAsync(client, nombre: "Nombre nuevo", ocultoPrecioCompra: "21000000", compraConIva: "");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.False(json.RootElement.GetProperty("success").GetBoolean());
        Assert.True(json.RootElement.GetProperty("errors").TryGetProperty("PrecioCompra", out _), json.RootElement.ToString());
        Assert.Equal(1000m, (await ProductoAsync()).PrecioCompra);
    }

    // ── helpers ──────────────────────────────────────────────────────────

    private async Task<(HttpStatusCode, JsonDocument)> EditAjaxAsync(
        HttpClient client, string nombre, string ocultoPrecioCompra, string compraConIva,
        string costoEnvio = "0", string percepciones = "0", string otros = "0")
    {
        var token = await TokenAsync(client, "/Catalogo");
        byte[] rowVersion;
        await using (var db = await NewContextAsync())
            rowVersion = (await db.Productos.AsNoTracking().FirstAsync(p => p.Id == ProductoId)).RowVersion;

        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Id"] = ProductoId.ToString(),
            ["Codigo"] = "QA-COSTO-REAL",
            ["Nombre"] = nombre,
            ["CategoriaId"] = "9110",
            ["MarcaId"] = "9110",
            ["PrecioCompra"] = ocultoPrecioCompra,
            ["PrecioCompraTotalConIva"] = compraConIva,
            ["CostoEnvio"] = costoEnvio,
            ["PercepcionesCompra"] = percepciones,
            ["OtrosCostosCompra"] = otros,
            ["PrecioVenta"] = "1500",
            ["PorcentajeIVA"] = "21",
            ["StockMinimo"] = "0",
            ["StockActual"] = "10",
            ["Activo"] = "true",
            ["RowVersion"] = Convert.ToBase64String(rowVersion)
        });
        var response = await client.PostAsync($"/Producto/EditAjax?id={ProductoId}", form);
        var body = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body));
    }

    private static async Task<string> TokenAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, $"No se encontró el token antiforgery en {url}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private async Task<AppDbContext> NewContextAsync()
    {
        var scope = _factory.Services.CreateScope();
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        return await contextFactory.CreateDbContextAsync();
    }

    private async Task SeedProductoAsync()
    {
        await using var db = await NewContextAsync();
        var producto = await db.Productos.FirstOrDefaultAsync(p => p.Id == ProductoId);
        if (producto == null)
        {
            db.Categorias.Add(new Categoria { Id = 9110, Nombre = "Cat costo real", RowVersion = new byte[8] });
            db.Marcas.Add(new Marca { Id = 9110, Nombre = "Marca costo real", RowVersion = new byte[8] });
            await db.SaveChangesAsync();
            producto = new Producto
            {
                Id = ProductoId,
                Codigo = "QA-COSTO-REAL",
                Nombre = "Producto costo real",
                CategoriaId = 9110,
                MarcaId = 9110,
                PrecioVenta = 1500m,
                PorcentajeIVA = 21m,
                StockActual = 10m,
                Activo = true,
                RowVersion = new byte[8]
            };
            db.Productos.Add(producto);
        }

        // Estado inicial determinista para cada test (la fábrica comparte la base entre tests).
        producto.Nombre = "Producto costo real";
        producto.PrecioCompra = 1000m;
        producto.PrecioVenta = 1500m;
        producto.CostoEnvio = 0m;
        producto.PercepcionesCompra = 0m;
        producto.OtrosCostosCompra = 0m;
        producto.StockActual = 10m;
        db.PreciosHistoricos.RemoveRange(db.PreciosHistoricos.Where(h => h.ProductoId == ProductoId));
        await db.SaveChangesAsync();
    }

    private async Task FijarCostoAsync(decimal costo, decimal envio, decimal percepciones)
    {
        await using var db = await NewContextAsync();
        var producto = await db.Productos.FirstAsync(p => p.Id == ProductoId);
        producto.PrecioCompra = costo;
        producto.CostoEnvio = envio;
        producto.PercepcionesCompra = percepciones;
        await db.SaveChangesAsync();
    }

    private async Task<int> ContarHistoricosAsync()
    {
        await using var db = await NewContextAsync();
        return await db.PreciosHistoricos.CountAsync(h => h.ProductoId == ProductoId);
    }

    private async Task<Producto> ProductoAsync()
    {
        await using var db = await NewContextAsync();
        return await db.Productos.AsNoTracking().FirstAsync(x => x.Id == ProductoId);
    }
}
