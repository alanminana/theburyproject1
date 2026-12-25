using System.Net;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// DEF-008 / N-07: el detalle del proveedor mostraba a cualquiera con <c>proveedores.view</c> cuántas órdenes de compra tiene, cuánto
/// suman y cuántos cheques vigentes se le emitieron. Ahora las órdenes (cantidad y total) exigen <c>ordenescompra.view</c> y los cheques
/// <c>cheques.view</c>; sin el permiso no se muestra la tarjeta ni el dato.
/// </summary>
[Collection("HttpIntegration.1")]
public class ProveedorDetailsIndicadoresPermisoHttpTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static long _cuit = 30_700_000_000;
    private int _proveedorId;

    // Importes que no aparecen en ninguna otra parte de la página.
    private const decimal TotalOrdenes = 987_654.32m;
    private const string TotalOrdenesTexto = "987.654,32";

    public async Task InitializeAsync()
    {
        await factory.SembrarPermisosAsync();
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var proveedor = new Proveedor { Cuit = Interlocked.Increment(ref _cuit).ToString(), RazonSocial = $"Proveedor DEF008 {_cuit}", Activo = true };
        ctx.Proveedores.Add(proveedor);
        await ctx.SaveChangesAsync();
        ctx.OrdenesCompra.Add(new OrdenCompra
        {
            Numero = $"OC-DEF008-{proveedor.Id}", ProveedorId = proveedor.Id, Estado = EstadoOrdenCompra.Confirmada,
            FechaEmision = DateTime.UtcNow, Total = TotalOrdenes
        });
        ctx.Cheques.Add(new Cheque { Numero = $"CH-DEF008-{proveedor.Id}", Banco = "Banco DEF008", Monto = 10m, ProveedorId = proveedor.Id, Estado = EstadoCheque.Emitido });
        await ctx.SaveChangesAsync();
        _proveedorId = proveedor.Id;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<string> DetalleAsync(params string[] permisos)
    {
        using var client = await factory.ClienteConPermisosAsync(permisos);
        var respuesta = await client.GetAsync($"/Proveedor/Details/{_proveedorId}");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return await respuesta.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task SoloConVerProveedores_NoMuestraOrdenesNiCheques()
    {
        var html = await DetalleAsync("proveedores.view");

        Assert.DoesNotContain("data-prov-indicador=\"ordenes\"", html);
        Assert.DoesNotContain("data-prov-indicador=\"total-ordenes\"", html);
        Assert.DoesNotContain("data-prov-indicador=\"cheques\"", html);
        Assert.DoesNotContain(TotalOrdenesTexto, html);
        Assert.DoesNotContain("Cheques vigentes", html);
        Assert.Contains("Cobertura", html);   // lo que no depende de otro módulo sigue
        Assert.Contains(Grilla(null), html);
    }

    [Fact]
    public async Task ConVerOrdenesDeCompra_MuestraCantidadYTotal_PeroNoLosCheques()
    {
        var html = await DetalleAsync("proveedores.view", "ordenescompra.view");

        Assert.Contains("data-prov-indicador=\"ordenes\"", html);
        Assert.Contains("data-prov-indicador=\"total-ordenes\"", html);
        Assert.Contains(TotalOrdenesTexto, html);
        Assert.DoesNotContain("data-prov-indicador=\"cheques\"", html);
        Assert.Contains(Grilla("xl:grid-cols-3"), html);   // tres tarjetas: sin hueco a la derecha en pantalla ancha
    }

    [Fact]
    public async Task ConVerCheques_MuestraLosChequesVigentes_PeroNoLasOrdenes()
    {
        var html = await DetalleAsync("proveedores.view", "cheques.view");

        Assert.Contains("data-prov-indicador=\"cheques\"", html);
        Assert.Contains("Cheques vigentes", html);
        Assert.DoesNotContain("data-prov-indicador=\"ordenes\"", html);
        Assert.DoesNotContain(TotalOrdenesTexto, html);
        Assert.Contains(Grilla(null), html);
    }

    [Fact]
    public async Task ConAmbosPermisos_MuestraLasTresTarjetas()
    {
        var html = await DetalleAsync("proveedores.view", "ordenescompra.view", "cheques.view");

        Assert.Contains("data-prov-indicador=\"ordenes\"", html);
        Assert.Contains("data-prov-indicador=\"total-ordenes\"", html);
        Assert.Contains("data-prov-indicador=\"cheques\"", html);
        Assert.Contains(Grilla("xl:grid-cols-4"), html);
    }

    /// <summary>La grilla de indicadores toma tantas columnas anchas como tarjetas hay (con una o dos, las dos de siempre).</summary>
    private static string Grilla(string? columnasAnchas) =>
        columnasAnchas is null ? "<dl class=\"grid grid-cols-2 gap-3\">" : $"<dl class=\"grid grid-cols-2 gap-3 {columnasAnchas}\">";
}
