using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// S-07 y A-4 (rediseño de Proveedores, tanda 4) por el pipeline HTTP real: desde el formulario de la orden de compra se agrega un
/// producto a los del proveedor sin dejar la orden (POST OrdenCompra/AsociarProducto, con proveedores.update, antiforgery e
/// idempotente), la regla de la orden no cambia (un proveedor con productos asociados no acepta otros) y el costo de compra llega al
/// formulario solo con el permiso de A-4. Los permisos van en roles propios: ninguna regla depende del nombre del rol.
/// </summary>
[Collection("HttpIntegration.1")]
public class OrdenCompraFormularioHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static int _counter = 97000;
    private int _proveedorId;
    private int _otroProveedorId;
    private int _productoId;
    private int _productoDelOtroId;
    private int _productoInactivoId;

    public async Task InitializeAsync()
    {
        await factory.SembrarPermisosAsync();
        var n = Interlocked.Increment(ref _counter);
        await using var ctx = await NuevoContextoAsync();
        var cat = new Categoria { Codigo = $"COF{n}", Nombre = $"CatOF{n}" };
        var mar = new Marca { Codigo = $"MOF{n}", Nombre = $"MarOF{n}" };
        ctx.Categorias.Add(cat);
        ctx.Marcas.Add(mar);
        await ctx.SaveChangesAsync();

        Producto NuevoProducto(string sufijo, bool activo = true) => new()
        {
            Codigo = $"POF-{n}-{sufijo}", Nombre = $"Producto OF {n} {sufijo}", PrecioCompra = 1234.5m, PrecioVenta = 2000m,
            PorcentajeIVA = 21m, StockActual = 10m, CategoriaId = cat.Id, MarcaId = mar.Id, Activo = activo,
        };
        var producto = NuevoProducto("A");
        var delOtro = NuevoProducto("B");
        var inactivo = NuevoProducto("C", activo: false);
        var proveedor = new Proveedor { Cuit = $"3070{n:D7}", RazonSocial = $"Proveedor OF {n}" };
        var otro = new Proveedor { Cuit = $"3071{n:D7}", RazonSocial = $"Otro proveedor OF {n} S.R.L." };
        ctx.Productos.AddRange(producto, delOtro, inactivo);
        ctx.Proveedores.AddRange(proveedor, otro);
        await ctx.SaveChangesAsync();
        // El otro proveedor tiene productos asociados: solo acepta esos (la regla de siempre de la orden).
        ctx.ProveedorProductos.Add(new ProveedorProducto { ProveedorId = otro.Id, ProductoId = delOtro.Id });
        await ctx.SaveChangesAsync();

        _proveedorId = proveedor.Id;
        _otroProveedorId = otro.Id;
        _productoId = producto.Id;
        _productoDelOtroId = delOtro.Id;
        _productoInactivoId = inactivo.Id;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<AppDbContext> NuevoContextoAsync()
    {
        var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
    }

    private static bool Denegado(HttpResponseMessage r) =>
        r.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized
        || r.Headers.Location?.ToString().Contains("AccessDenied", StringComparison.OrdinalIgnoreCase) == true;

    private static Task<HttpResponseMessage> AsociarAsync(HttpClient client, int proveedorId, int productoId) =>
        client.PostFormularioAsync("/OrdenCompra/AsociarProducto", ("proveedorId", proveedorId.ToString()), ("productoId", productoId.ToString()));

    private async Task<List<ProveedorProducto>> AsociacionesAsync(int proveedorId, int productoId)
    {
        await using var ctx = await NuevoContextoAsync();
        return await ctx.ProveedorProductos.IgnoreQueryFilters().AsNoTracking()
            .Where(pp => pp.ProveedorId == proveedorId && pp.ProductoId == productoId)
            .ToListAsync();
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage r) =>
        JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;

    [Fact]
    public async Task Asociar_SinProveedoresUpdate_SeRechazaYNoAsocia()
    {
        var client = await factory.ClienteConPermisosAsync("ordenescompra.view", "ordenescompra.create", "proveedores.view");

        Assert.True(Denegado(await AsociarAsync(client, _otroProveedorId, _productoId)));

        Assert.Empty(await AsociacionesAsync(_otroProveedorId, _productoId));
    }

    [Fact]
    public async Task Asociar_SinToken_SeRechazaYNoAsocia()
    {
        var client = await factory.ClienteConPermisosAsync("ordenescompra.view", "proveedores.update");

        var respuesta = await client.PostAsync("/OrdenCompra/AsociarProducto", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["proveedorId"] = _otroProveedorId.ToString(),
            ["productoId"] = _productoId.ToString(),
        }));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Empty(await AsociacionesAsync(_otroProveedorId, _productoId));
    }

    [Fact]
    public async Task Asociar_ConProveedoresUpdate_AgregaUnaSolaVez()
    {
        var client = await factory.ClienteConPermisosAsync("ordenescompra.view", "proveedores.update");

        var primera = await AsociarAsync(client, _otroProveedorId, _productoId);
        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        var json = await JsonAsync(primera);
        Assert.True(json.GetProperty("success").GetBoolean());
        Assert.False(json.GetProperty("yaEstaba").GetBoolean());
        var mensaje = json.GetProperty("mensaje").GetString()!;
        Assert.Contains("ya está entre los productos de", mensaje);
        // El nombre termina en punto (S.R.L.): la oración no lleva otro.
        Assert.EndsWith("S.R.L.", mensaje);
        Assert.DoesNotContain("..", mensaje);

        // Idempotente: un segundo envío (doble clic, reintento) no duplica ni falla.
        var segunda = await AsociarAsync(client, _otroProveedorId, _productoId);
        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        Assert.True((await JsonAsync(segunda)).GetProperty("yaEstaba").GetBoolean());

        var asociaciones = await AsociacionesAsync(_otroProveedorId, _productoId);
        Assert.Single(asociaciones);
        Assert.False(asociaciones[0].IsDeleted);
    }

    [Fact]
    public async Task Asociar_UnaAsociacionDadaDeBaja_SeRestaura()
    {
        await using (var ctx = await NuevoContextoAsync())
        {
            ctx.ProveedorProductos.Add(new ProveedorProducto { ProveedorId = _otroProveedorId, ProductoId = _productoId, IsDeleted = true });
            await ctx.SaveChangesAsync();
        }
        var client = await factory.ClienteConPermisosAsync("ordenescompra.view", "proveedores.update");

        var respuesta = await AsociarAsync(client, _otroProveedorId, _productoId);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.False((await JsonAsync(respuesta)).GetProperty("yaEstaba").GetBoolean());
        var asociaciones = await AsociacionesAsync(_otroProveedorId, _productoId);
        Assert.Single(asociaciones);
        Assert.False(asociaciones[0].IsDeleted);
    }

    [Fact]
    public async Task Asociar_ProductoInactivo_LoDiceYNoAsocia()
    {
        var client = await factory.ClienteConPermisosAsync("ordenescompra.view", "proveedores.update");

        var respuesta = await AsociarAsync(client, _otroProveedorId, _productoInactivoId);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var json = await JsonAsync(respuesta);
        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Contains("está inactivo", json.GetProperty("error").GetString());
        Assert.Empty(await AsociacionesAsync(_otroProveedorId, _productoInactivoId));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-5, 999999)]
    public async Task Asociar_ProveedorOProductoInexistente_Devuelve404SinAsociar(int proveedor, int producto)
    {
        var client = await factory.ClienteConPermisosAsync("ordenescompra.view", "proveedores.update");
        var proveedorId = proveedor == 1 ? _otroProveedorId : proveedor;
        var productoId = producto == 1 ? _productoId : producto;

        var respuesta = await AsociarAsync(client, proveedorId, productoId);

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.False((await JsonAsync(respuesta)).GetProperty("success").GetBoolean());
        Assert.Empty(await AsociacionesAsync(_otroProveedorId, _productoId));
    }

    // OC-11 y S-07: la orden con un producto que no es del proveedor elegido se rechaza como siempre, pero vuelve con sus líneas (no se
    // pierde lo cargado); agregado el producto a los del proveedor, la misma orden se guarda.
    [Fact]
    public async Task CambiarDeProveedor_ConservaLasLineas_YAlAsociarSeGuarda()
    {
        var client = await factory.ClienteConPermisosAsync("ordenescompra.view", "ordenescompra.create", "proveedores.update");
        (string, string)[] Orden(string numero) =>
        [
            ("Numero", numero),
            ("FechaEmision", DateTime.UtcNow.ToString("yyyy-MM-dd")),
            ("ProveedorId", _otroProveedorId.ToString()),
            ("Estado", "Borrador"),
            ("Detalles[0].ProductoId", _productoId.ToString()),
            ("Detalles[0].ProductoNombre", $"Producto {_productoId}"),
            ("Detalles[0].Cantidad", "3"),
            ("Detalles[0].PrecioUnitario", "1500,50"),
            ("Detalles[1].ProductoId", _productoDelOtroId.ToString()),
            ("Detalles[1].Cantidad", "2"),
            ("Detalles[1].PrecioUnitario", "100"),
        ];
        var numero = $"OCOF-{Interlocked.Increment(ref _counter)}";

        var rechazada = await client.PostFormularioAsync("/OrdenCompra/Create", Orden(numero));
        Assert.Equal(HttpStatusCode.OK, rechazada.StatusCode);
        var html = await rechazada.Content.ReadAsStringAsync();
        Assert.Contains("id=\"banner-errores\"", html);
        var detalles = Regex.Match(html, "<script id=\"ordencompra-detalles-data\" type=\"application/json\">(.*?)</script>", RegexOptions.Singleline);
        Assert.True(detalles.Success, "La orden rechazada no volvió con sus líneas.");
        var lineas = JsonDocument.Parse(detalles.Groups[1].Value).RootElement;
        Assert.Equal(2, lineas.GetArrayLength());
        Assert.Equal(_productoId, lineas[0].GetProperty("productoId").GetInt32());
        Assert.Equal(1500.50m, lineas[0].GetProperty("precioUnitario").GetDecimal());
        // El formulario ofrece asociar en el lugar: quien lo usa tiene proveedores.update.
        Assert.Contains("data-oc-asociar-url=\"/OrdenCompra/AsociarProducto\"", html);

        Assert.Equal(HttpStatusCode.OK, (await AsociarAsync(client, _otroProveedorId, _productoId)).StatusCode);

        var guardada = await client.PostFormularioAsync("/OrdenCompra/Create", Orden(numero));
        Assert.True(guardada.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found, $"Esperaba redirect y fue {(int)guardada.StatusCode}.");
        await using var ctx = await NuevoContextoAsync();
        var orden = await ctx.OrdenesCompra.AsNoTracking().Include(o => o.Detalles)
            .SingleAsync(o => o.ProveedorId == _otroProveedorId && o.Detalles.Any(d => d.ProductoId == _productoId));
        Assert.Equal(2, orden.Detalles.Count);
    }

    // B-5: el alta manda el número vacío (lo pone el sistema al guardar). Como string no anulable, el enlace de datos lo trataba como
    // obligatorio y la orden armada en la pantalla no se podía guardar.
    [Fact]
    public async Task ElAlta_ConElNumeroVacio_SeGuardaYElNumeroLoPoneElSistema()
    {
        var client = await factory.ClienteConPermisosAsync("ordenescompra.view", "ordenescompra.create");
        var cantidad = $"{Interlocked.Increment(ref _counter) % 900 + 7}";

        var respuesta = await client.PostFormularioAsync("/OrdenCompra/Create",
            ("Numero", ""),
            ("FechaEmision", DateTime.UtcNow.ToString("yyyy-MM-dd")),
            ("ProveedorId", _proveedorId.ToString()),
            ("Estado", "Borrador"),
            ("Detalles[0].ProductoId", _productoId.ToString()),
            ("Detalles[0].Cantidad", cantidad),
            ("Detalles[0].PrecioUnitario", "100"));

        Assert.True(respuesta.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found,
            $"Esperaba redirect y fue {(int)respuesta.StatusCode}.");
        await using var ctx = await NuevoContextoAsync();
        var orden = await ctx.OrdenesCompra.AsNoTracking()
            .SingleAsync(o => o.ProveedorId == _proveedorId && o.Detalles.Any(d => d.ProductoId == _productoId && d.Cantidad == int.Parse(cantidad)));
        Assert.False(string.IsNullOrWhiteSpace(orden.Numero));
    }

    [Fact]
    public async Task ElFormulario_SinProveedoresUpdate_NoOfreceAsociar()
    {
        var client = await factory.ClienteConPermisosAsync("ordenescompra.view", "ordenescompra.create", "proveedores.view");

        var html = await client.GetStringAsync("/OrdenCompra/Create");

        // Razor siempre escribe los data-*: sin el permiso va vacío y el formulario no ofrece asociar.
        Assert.Contains("data-oc-asociar-url=\"\"", html);
        Assert.DoesNotContain("/OrdenCompra/AsociarProducto", html);
        Assert.Contains("id=\"ProveedorId-buscar\"", html);
    }

    // A-4: quien arma la orden (ordenescompra.create) ve el costo de compra aunque no pueda editar productos; quien no puede abrir el
    // formulario no recibe nada.
    [Fact]
    public async Task ElCosto_LlegaAlFormularioConOrdenesCompraCreate()
    {
        var client = await factory.ClienteConPermisosAsync("ordenescompra.view", "ordenescompra.create");

        var html = await client.GetStringAsync($"/OrdenCompra/Create?productoId={_productoId}");

        var productos = Regex.Match(html, "<script id=\"ordencompra-productos-data\" type=\"application/json\">(.*?)</script>", RegexOptions.Singleline);
        Assert.True(productos.Success);
        var producto = JsonDocument.Parse(productos.Groups[1].Value).RootElement.EnumerateArray()
            .Single(p => p.GetProperty("id").GetInt32() == _productoId);
        Assert.Equal(1234.5m, producto.GetProperty("precioCompra").GetDecimal());
        // El producto traído llega con su costo como precio de la línea.
        var detalles = Regex.Match(html, "<script id=\"ordencompra-detalles-data\" type=\"application/json\">(.*?)</script>", RegexOptions.Singleline);
        Assert.Equal(1234.5m, JsonDocument.Parse(detalles.Groups[1].Value).RootElement[0].GetProperty("precioUnitario").GetDecimal());
    }

    [Fact]
    public async Task ElCosto_SinPermisoParaArmarLaOrden_NoSeMandaPorElFormulario()
    {
        var client = await factory.ClienteConPermisosAsync("ordenescompra.view");

        var respuesta = await client.GetAsync($"/OrdenCompra/Create?productoId={_productoId}");

        Assert.True(Denegado(respuesta), $"HTTP {(int)respuesta.StatusCode}");
        Assert.DoesNotContain("precioCompra", await respuesta.Content.ReadAsStringAsync());
    }
}
