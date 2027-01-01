using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// A3 (cierre integral): las cantidades a recepcionar de una orden de compra son enteras. Una cantidad como «9,5» no se
/// enlazaba al int y quedaba en 0: con dos líneas («2» y «9,5») se recibían las 2 unidades y la otra línea se descartaba sin
/// avisar. Ahora, si el enlace de alguna cantidad falla, no se recibe nada y se informa.
/// </summary>
[Collection("HttpIntegration.3")]
public class OrdenCompraRecepcionEnterosHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string MensajeEnteros = "Las cantidades a recepcionar deben ser números enteros.";

    private readonly CustomWebApplicationFactory _factory;

    public OrdenCompraRecepcionEnterosHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Semilla(int OrdenId, int DetalleA, int ProductoA, int DetalleB, int ProductoB);

    private async Task<Semilla> SeedOrdenConfirmadaDosLineasAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var context = await contextFactory.CreateDbContextAsync();

        var sufijo = Guid.NewGuid().ToString("N")[..8];
        var proveedor = new Proveedor { Cuit = sufijo + "123", RazonSocial = "Proveedor-" + sufijo, Activo = true };
        var categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true };
        var marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true };
        context.AddRange(proveedor, categoria, marca);
        await context.SaveChangesAsync();

        Producto NuevoProducto(string letra) => new()
        {
            Codigo = sufijo + letra, Nombre = $"Prod{letra}-" + sufijo, CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 10m, PrecioVenta = 15m, PorcentajeIVA = 21m, Activo = true
        };
        var productoA = NuevoProducto("A");
        var productoB = NuevoProducto("B");
        context.Productos.AddRange(productoA, productoB);
        await context.SaveChangesAsync();

        var orden = new OrdenCompra
        {
            Numero = $"OC-{DateTime.UtcNow.Year}-{sufijo}", ProveedorId = proveedor.Id, Estado = EstadoOrdenCompra.Confirmada,
            FechaEmision = DateTime.UtcNow, RowVersion = new byte[8],
            Detalles = new List<OrdenCompraDetalle>
            {
                new() { ProductoId = productoA.Id, Cantidad = 5, PrecioUnitario = 100m, Subtotal = 500m },
                new() { ProductoId = productoB.Id, Cantidad = 10, PrecioUnitario = 100m, Subtotal = 1000m }
            }
        };
        context.OrdenesCompra.Add(orden);
        await context.SaveChangesAsync();

        var detalleA = orden.Detalles.Single(d => d.ProductoId == productoA.Id);
        var detalleB = orden.Detalles.Single(d => d.ProductoId == productoB.Id);
        return new Semilla(orden.Id, detalleA.Id, productoA.Id, detalleB.Id, productoB.Id);
    }

    private sealed record Estado(EstadoOrdenCompra Orden, int RecibidaA, int RecibidaB, decimal StockA, decimal StockB, int Movimientos);

    private async Task<Estado> LeerAsync(Semilla s)
    {
        using var scope = _factory.Services.CreateScope();
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var context = await contextFactory.CreateDbContextAsync();
        var orden = await context.OrdenesCompra.Include(o => o.Detalles).AsNoTracking().SingleAsync(o => o.Id == s.OrdenId);
        var stock = await context.Productos.AsNoTracking()
            .Where(p => p.Id == s.ProductoA || p.Id == s.ProductoB)
            .ToDictionaryAsync(p => p.Id, p => p.StockActual);
        var movimientos = await context.MovimientosStock.AsNoTracking().CountAsync(m => m.OrdenCompraId == s.OrdenId);
        return new Estado(
            orden.Estado,
            orden.Detalles.Single(d => d.Id == s.DetalleA).CantidadRecibida,
            orden.Detalles.Single(d => d.Id == s.DetalleB).CantidadRecibida,
            stock[s.ProductoA], stock[s.ProductoB], movimientos);
    }

    /// <summary>Envía el formulario de recepción tal como lo arma Details (token y rowVersion leídos de la página).</summary>
    private async Task<(HttpResponseMessage Respuesta, string PantallaSiguiente)> RecepcionarAsync(
        HttpClient client, Semilla s, string cantidadA, string cantidadB)
    {
        var details = await client.GetAsync($"/OrdenCompra/Details/{s.OrdenId}");
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
        var html = await details.Content.ReadAsStringAsync();
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        var rowVersion = Regex.Match(html, "name=\"rowVersion\" value=\"([^\"]*)\"");
        Assert.True(token.Success, "No se encontró el token antiforgery.");
        Assert.True(rowVersion.Success, "No se encontró el rowVersion del formulario de recepción.");

        var respuesta = await client.PostAsync($"/OrdenCompra/Recepcionar/{s.OrdenId}", new FormUrlEncodedContent(new List<KeyValuePair<string, string>>
        {
            new("__RequestVerificationToken", WebUtility.HtmlDecode(token.Groups[1].Value)),
            new("id", s.OrdenId.ToString()),
            new("rowVersion", WebUtility.HtmlDecode(rowVersion.Groups[1].Value)),
            new("detalles[0].DetalleId", s.DetalleA.ToString()),
            new("detalles[0].ProductoId", s.ProductoA.ToString()),
            new("detalles[0].CantidadARecepcionar", cantidadA),
            new("detalles[1].DetalleId", s.DetalleB.ToString()),
            new("detalles[1].ProductoId", s.ProductoB.ToString()),
            new("detalles[1].CantidadARecepcionar", cantidadB)
        }));

        Assert.True(respuesta.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found,
            $"Esperaba redirect y fue {(int)respuesta.StatusCode}.");
        Assert.Equal($"/OrdenCompra/Details/{s.OrdenId}", respuesta.Headers.Location?.OriginalString);
        var siguiente = WebUtility.HtmlDecode(await client.GetStringAsync(respuesta.Headers.Location));
        return (respuesta, siguiente);
    }

    [Theory]
    [InlineData("9,5")]
    [InlineData("9.5")]
    public async Task Recepcionar_ConUnaCantidadNoEntera_NoRecibeNingunaLineaEInforma(string cantidadNoEntera)
    {
        await _factory.SeedUserWithOrdenCompraConRecepcionAsync();
        var s = await SeedOrdenConfirmadaDosLineasAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.OrdenCompraConRecepcionUserId);

        var (_, pantalla) = await RecepcionarAsync(client, s, "2", cantidadNoEntera);

        // Nada recibido: ni la línea entera ni la otra; sin stock ni movimientos.
        Assert.Equal(new Estado(EstadoOrdenCompra.Confirmada, 0, 0, 0m, 0m, 0), await LeerAsync(s));
        Assert.Contains(MensajeEnteros, pantalla);
        Assert.DoesNotContain("Recibiste mercadería", pantalla);
        Assert.DoesNotContain("Recibiste la mercadería", pantalla);
    }

    [Fact]
    public async Task Recepcionar_ConCantidadesEnteras_RecibeAmbasLineas()
    {
        await _factory.SeedUserWithOrdenCompraConRecepcionAsync();
        var s = await SeedOrdenConfirmadaDosLineasAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.OrdenCompraConRecepcionUserId);

        var (_, pantalla) = await RecepcionarAsync(client, s, "2", "3");

        Assert.Equal(new Estado(EstadoOrdenCompra.EnTransito, 2, 3, 2m, 3m, 2), await LeerAsync(s));
        // P-32: el aviso nombra la orden y, como llegó una parte, dice que falta el resto.
        Assert.Contains("Recibiste mercadería de la orden", pantalla);
        Assert.Contains("Falta recibir el resto.", pantalla);
    }

    [Fact]
    public async Task Recepcionar_LineaVacia_CuentaComoCeroYRecibeLaOtra()
    {
        // Un campo vacío es «nada que recepcionar» en esa línea (el formulario lo muestra como 0): no es una cantidad no entera.
        await _factory.SeedUserWithOrdenCompraConRecepcionAsync();
        var s = await SeedOrdenConfirmadaDosLineasAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.OrdenCompraConRecepcionUserId);

        var (_, pantalla) = await RecepcionarAsync(client, s, "2", "");

        Assert.Equal(new Estado(EstadoOrdenCompra.EnTransito, 2, 0, 2m, 0m, 1), await LeerAsync(s));
        // P-32: el aviso nombra la orden y, como llegó una parte, dice que falta el resto.
        Assert.Contains("Recibiste mercadería de la orden", pantalla);
        Assert.Contains("Falta recibir el resto.", pantalla);
    }
}
