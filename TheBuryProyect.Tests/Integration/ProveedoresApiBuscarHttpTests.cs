using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// S-04, por HTTP real: <c>GET /api/proveedores/buscar</c>, las sugerencias del buscador de proveedor (Shared/_BuscadorProveedor).
/// Alcanza con ver proveedores, órdenes de compra o cuentas por pagar (quien paga puede no tener proveedores.view); sin ninguno, 403.
/// Busca por nombre, contacto y CUIT con o sin guiones, marca los inactivos o los deja afuera, pone primero a los que tienen el
/// producto pedido y no consulta con menos de dos letras.
/// </summary>
[Collection("HttpIntegration.1")]
public class ProveedoresApiBuscarHttpTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static long _cuit = 30_740_000_000;

    public Task InitializeAsync() => factory.SembrarPermisosAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private sealed record Sugerido(int Id, string Nombre, string Cuit, string? Contacto, bool Activo, bool TieneProducto);

    private sealed record Sembrado(string Marca, int ActivoId, int InactivoId, int ConProductoId, int ProductoId, string CuitActivo);

    /// <summary>Tres proveedores con una marca única en el nombre: uno activo, uno inactivo y uno activo con el producto asociado.</summary>
    private async Task<Sembrado> SembrarAsync()
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var marca = "Bq" + Guid.NewGuid().ToString("N")[..6];
        var codigo = Guid.NewGuid().ToString("N")[..8];
        var producto = new Producto
        {
            Codigo = codigo, Nombre = "Producto " + codigo, PrecioCompra = 10m, PrecioVenta = 15m, PorcentajeIVA = 21m, Activo = true,
            Categoria = new Categoria { Codigo = codigo, Nombre = "Cat-" + codigo, Activo = true },
            Marca = new Marca { Codigo = codigo, Nombre = "Marca-" + codigo, Activo = true }
        };
        var activo = new Proveedor { Cuit = Interlocked.Increment(ref _cuit).ToString(), RazonSocial = $"{marca} Activo", Contacto = $"Contacto {marca}", Activo = true };
        var inactivo = new Proveedor { Cuit = Interlocked.Increment(ref _cuit).ToString(), RazonSocial = $"{marca} Inactivo", Activo = false };
        var conProducto = new Proveedor
        {
            Cuit = Interlocked.Increment(ref _cuit).ToString(), RazonSocial = $"{marca} Zeta con producto", Activo = true,
            ProveedorProductos = [new ProveedorProducto { Producto = producto }]
        };
        ctx.Proveedores.AddRange(activo, inactivo, conProducto);
        await ctx.SaveChangesAsync();
        return new Sembrado(marca, activo.Id, inactivo.Id, conProducto.Id, producto.Id, activo.Cuit);
    }

    private static async Task<List<Sugerido>> BuscarAsync(HttpClient client, string consulta)
    {
        var respuesta = await client.GetAsync("/api/proveedores/buscar?" + consulta);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<List<Sugerido>>())!;
    }

    [Theory]
    [InlineData("proveedores.view")]
    [InlineData("ordenescompra.view")]
    [InlineData("cuentasporpagar.view")]
    public async Task ConCualquieraDeLosPermisosDeVer_Busca_PorNombreYMarcaLosInactivos(string permiso)
    {
        var s = await SembrarAsync();
        using var client = await factory.ClienteConPermisosAsync(permiso);

        var encontrados = await BuscarAsync(client, $"q={s.Marca}");

        // Activos primero y por nombre; el inactivo al final, marcado.
        Assert.Equal([s.ActivoId, s.ConProductoId, s.InactivoId], encontrados.Select(p => p.Id));
        Assert.False(encontrados.Single(p => p.Id == s.InactivoId).Activo);
        Assert.Equal($"Contacto {s.Marca}", encontrados[0].Contacto);
        Assert.All(encontrados, p => Assert.False(p.TieneProducto));
    }

    [Fact]
    public async Task SinNingunoDeLosPermisos_Da403()
    {
        await SembrarAsync();
        using var client = await factory.ClienteConPermisosAsync("clientes.view");

        var respuesta = await client.GetAsync("/api/proveedores/buscar?q=Bq");

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task PorCuitConGuionesYPorContacto_ConElCuitFormateado()
    {
        var s = await SembrarAsync();
        using var client = await factory.ClienteConPermisosAsync("cuentasporpagar.view");
        var c = s.CuitActivo;
        var conGuiones = $"{c[..2]}-{c[2..10]}-{c[10]}";

        var porCuit = await BuscarAsync(client, $"q={Uri.EscapeDataString(conGuiones)}");
        var porContacto = await BuscarAsync(client, $"q={Uri.EscapeDataString("contacto " + s.Marca.ToLowerInvariant())}");

        Assert.Equal(s.ActivoId, Assert.Single(porCuit).Id);
        Assert.Equal(conGuiones, porCuit[0].Cuit);
        Assert.Equal(s.ActivoId, Assert.Single(porContacto).Id);
    }

    [Fact]
    public async Task SoloActivos_DejaAfueraAlInactivo_YElProductoPonePrimeroAQuienLoTiene()
    {
        var s = await SembrarAsync();
        using var client = await factory.ClienteConPermisosAsync("ordenescompra.view");

        var encontrados = await BuscarAsync(client, $"q={s.Marca}&soloActivos=true&productoId={s.ProductoId}");

        Assert.Equal([s.ConProductoId, s.ActivoId], encontrados.Select(p => p.Id));
        Assert.True(encontrados[0].TieneProducto);
        Assert.False(encontrados[1].TieneProducto);
    }

    [Theory]
    [InlineData("q=B")]
    [InlineData("q=")]
    [InlineData("q=-%20.")]
    public async Task ConMenosDeDosLetrasONumeros_NoBusca(string consulta)
    {
        await SembrarAsync();
        using var client = await factory.ClienteConPermisosAsync("proveedores.view");

        Assert.Empty(await BuscarAsync(client, consulta));
    }
}
