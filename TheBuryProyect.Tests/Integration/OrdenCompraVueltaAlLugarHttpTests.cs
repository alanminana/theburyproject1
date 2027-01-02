using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// S-11 y P-32 de Proveedores (tanda 2), por el pipeline HTTP real: lo que se hace desde la fila del listado o desde la ficha de una
/// orden vuelve al mismo lugar (returnUrl local, con la búsqueda y los filtros), una dirección de otro sitio se ignora, eliminar no
/// vuelve a la orden eliminada, los mensajes nombran la orden, y el filtro «Proveedor» del listado general no convierte la pantalla
/// en la pestaña de la ficha del proveedor (descubrimiento, parte 1, §8.1).
/// </summary>
[Collection("HttpIntegration.3")]
public class OrdenCompraVueltaAlLugarHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory;

    public OrdenCompraVueltaAlLugarHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public Task InitializeAsync() => _factory.SeedTestUserAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private sealed record Sembrado(int OrdenId, string Numero, int ProveedorId, string Proveedor, int ProductoId);

    private async Task<Sembrado> SembrarAsync(EstadoOrdenCompra estado = EstadoOrdenCompra.Borrador)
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

        var producto = new Producto
        {
            Codigo = sufijo, Nombre = "Prod-" + sufijo, CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 10m, PrecioVenta = 15m, PorcentajeIVA = 21m, Activo = true
        };
        context.Productos.Add(producto);
        await context.SaveChangesAsync();

        var orden = new OrdenCompra
        {
            Numero = $"OC-{DateTime.UtcNow.Year}-{sufijo}", ProveedorId = proveedor.Id, Estado = estado,
            FechaEmision = DateTime.UtcNow, RowVersion = new byte[8],
            Detalles = new List<OrdenCompraDetalle>
            {
                new() { ProductoId = producto.Id, Cantidad = 5, PrecioUnitario = 100m, Subtotal = 500m }
            }
        };
        context.OrdenesCompra.Add(orden);
        await context.SaveChangesAsync();
        return new Sembrado(orden.Id, orden.Numero, proveedor.Id, proveedor.RazonSocial, producto.Id);
    }

    private async Task<(EstadoOrdenCompra Estado, bool Eliminada)> LeerAsync(int id)
    {
        using var scope = _factory.Services.CreateScope();
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var context = await contextFactory.CreateDbContextAsync();
        var o = await context.OrdenesCompra.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == id);
        return (o.Estado, o.IsDeleted);
    }

    /// <summary>La pantalla, decodificada (el ERP codifica las tildes y los «&» de las direcciones).</summary>
    private static async Task<string> HtmlAsync(HttpClient client, string ruta)
    {
        var respuesta = await client.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private static string Token(string html)
    {
        var m = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(m.Success, "No se encontró el token antiforgery.");
        return m.Groups[1].Value;
    }

    /// <summary>Los returnUrl ocultos de la pantalla.</summary>
    private static List<string> VueltasOcultas(string html) =>
        Regex.Matches(html, "name=\"returnUrl\" value=\"([^\"]*)\"").Select(m => m.Groups[1].Value).ToList();

    // «‹ Volver a …» (Shared/_Volver, arriba de la pantalla): el enlace a <paramref name="href"/> con su texto.
    private static string VolverA(string href, string texto) =>
        $"<a href=\"{Regex.Escape(href)}\" class=\"btn-erp-secondary erp-volver__enlace\" data-erp-volver>\\s*<span[^>]*>arrow_back</span>\\s*<span>{Regex.Escape(texto)}</span>";

    // Sin vuelta válida, la ficha y el alta vuelven a la pestaña del módulo (VueltaAlLugar.Madre).
    private static readonly string VolverALasOrdenes = VolverA("/OrdenCompra", "Volver a Órdenes de compra");

    private static string Ubicacion(HttpResponseMessage respuesta)
    {
        Assert.True(respuesta.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found,
            $"Esperaba redirect y fue {(int)respuesta.StatusCode}.");
        return respuesta.Headers.Location!.OriginalString;
    }

    private static Task<HttpResponseMessage> CambiarEstadoAsync(HttpClient client, string token, int id, EstadoOrdenCompra nuevo,
        string? returnUrl, bool desdeIndex)
    {
        var campos = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["id"] = id.ToString(),
            ["nuevoEstado"] = ((int)nuevo).ToString()
        };
        if (desdeIndex) campos["desdeIndex"] = "true";
        if (returnUrl is not null) campos["returnUrl"] = returnUrl;
        return client.PostAsync("/OrdenCompra/CambiarEstado", new FormUrlEncodedContent(campos));
    }

    private static Task<HttpResponseMessage> EliminarAsync(HttpClient client, string token, int id, string? returnUrl)
    {
        var campos = new Dictionary<string, string> { ["__RequestVerificationToken"] = token, ["Id"] = id.ToString() };
        if (returnUrl is not null) campos["returnUrl"] = returnUrl;
        return client.PostAsync($"/OrdenCompra/Delete/{id}", new FormUrlEncodedContent(campos));
    }

    [Fact]
    public async Task CambiarEstado_DesdeLaFila_VuelveAlListadoConSuBusquedaYSusFiltros()
    {
        var s = await SembrarAsync();
        using var client = _factory.CreateAuthenticatedClient();
        var listado = $"/OrdenCompra?SearchTerm={s.Numero}&ProveedorId={s.ProveedorId}";

        // La búsqueda en vivo dibuja las filas con ?parcial=true: la vuelta es la pantalla entera, sin «parcial».
        var filas = await HtmlAsync(client, listado + "&parcial=true");
        var vueltas = VueltasOcultas(filas);
        Assert.NotEmpty(vueltas);
        Assert.All(vueltas, v => Assert.Equal(listado, v));
        // El número y «Ver» abren la ficha con la misma vuelta.
        Assert.Contains($"href=\"/OrdenCompra/Details/{s.OrdenId}?returnUrl={Uri.EscapeDataString(listado)}\"", filas);

        var token = Token(await HtmlAsync(client, listado));
        var respuesta = await CambiarEstadoAsync(client, token, s.OrdenId, EstadoOrdenCompra.Enviada, listado, desdeIndex: true);

        Assert.Equal(listado, Ubicacion(respuesta));
        Assert.Equal(EstadoOrdenCompra.Enviada, (await LeerAsync(s.OrdenId)).Estado);
        var pantalla = await HtmlAsync(client, listado);
        Assert.Contains($"La orden {s.Numero} quedó Enviada.", pantalla);
    }

    [Fact]
    public async Task CambiarEstado_DesdeLaFicha_SeQuedaEnLaFichaConSuVuelta()
    {
        var s = await SembrarAsync();
        using var client = _factory.CreateAuthenticatedClient();
        var listado = $"/OrdenCompra?SearchTerm={s.Numero}";
        var ficha = $"/OrdenCompra/Details/{s.OrdenId}?returnUrl={Uri.EscapeDataString(listado)}";

        var html = await HtmlAsync(client, ficha);
        // «‹ Volver a las órdenes de compra» lleva al listado del que se salió; la miga sigue yendo al listado general.
        Assert.Matches(VolverA(listado, "Volver a las órdenes de compra"), html);
        Assert.Contains("<a class=\"erp-enlace\" href=\"/OrdenCompra\">Órdenes de compra</a>", html);
        // Sus formularios vuelven a la ficha misma, con su vuelta.
        var vueltas = VueltasOcultas(html);
        Assert.NotEmpty(vueltas);
        Assert.All(vueltas, v => Assert.Equal(ficha, v));

        var respuesta = await CambiarEstadoAsync(client, Token(html), s.OrdenId, EstadoOrdenCompra.Enviada, ficha, desdeIndex: false);

        Assert.Equal(ficha, Ubicacion(respuesta));
        var pantalla = await HtmlAsync(client, ficha);
        Assert.Contains($"La orden {s.Numero} quedó Enviada.", pantalla);
    }

    [Fact]
    public async Task LaFicha_NoSeOfreceASiMismaComoVuelta()
    {
        var s = await SembrarAsync();
        using var client = _factory.CreateAuthenticatedClient();

        var html = await HtmlAsync(client, $"/OrdenCompra/Details/{s.OrdenId}?returnUrl={Uri.EscapeDataString($"/OrdenCompra/Details/{s.OrdenId}")}");

        // «‹ Volver a …» no lleva a la orden misma: va a Órdenes de compra.
        Assert.Matches(VolverALasOrdenes, html);
        Assert.DoesNotContain($"href=\"/OrdenCompra/Details/{s.OrdenId}\" class=\"btn-erp-secondary erp-volver__enlace\"", html);
    }

    [Theory]
    [InlineData("https://otro.sitio")]
    [InlineData("//otro.sitio")]
    [InlineData("/\\otro.sitio")]
    public async Task UnReturnUrlDeOtroSitio_SeIgnora(string externo)
    {
        var s = await SembrarAsync();
        var otra = await SembrarAsync();
        using var client = _factory.CreateAuthenticatedClient();

        // Ninguna pantalla lo ofrece como vuelta ni lo lleva oculto: «‹ Volver a …» de la ficha y del alta va a Órdenes de compra, y
        // el de eliminar y su salida van a la ficha de la orden, como antes.
        var ficha = await HtmlAsync(client, $"/OrdenCompra/Details/{s.OrdenId}?returnUrl={Uri.EscapeDataString(externo)}");
        var alta = await HtmlAsync(client, $"/OrdenCompra/Create?returnUrl={Uri.EscapeDataString(externo)}");
        var eliminarPagina = await HtmlAsync(client, $"/OrdenCompra/Delete/{s.OrdenId}?returnUrl={Uri.EscapeDataString(externo)}");
        Assert.Matches(VolverALasOrdenes, ficha);
        Assert.Matches(VolverALasOrdenes, alta);
        Assert.Matches(VolverA($"/OrdenCompra/Details/{s.OrdenId}", "Volver a la orden"), eliminarPagina);
        foreach (var html in new[] { ficha, alta, eliminarPagina })
        {
            Assert.DoesNotContain($"href=\"{externo}\"", html);
            Assert.DoesNotContain($"value=\"{externo}\"", html);
        }
        Assert.Contains("<a href=\"/OrdenCompra\" class=\"btn-erp-ghost\" data-oc-salir>Cancelar</a>", alta);
        Assert.Contains($"<a href=\"/OrdenCompra/Details/{s.OrdenId}\" class=\"btn-erp-secondary\">Volver a la orden</a>", eliminarPagina);

        var token = Token(ficha);
        // Sin una vuelta válida, como antes: desde la fila al listado general, desde la ficha a la ficha.
        var desdeFila = await CambiarEstadoAsync(client, token, s.OrdenId, EstadoOrdenCompra.Enviada, externo, desdeIndex: true);
        Assert.Equal("/OrdenCompra", Ubicacion(desdeFila));
        var desdeFicha = await CambiarEstadoAsync(client, token, s.OrdenId, EstadoOrdenCompra.Confirmada, externo, desdeIndex: false);
        Assert.Equal($"/OrdenCompra/Details/{s.OrdenId}", Ubicacion(desdeFicha));
        Assert.Equal(EstadoOrdenCompra.Confirmada, (await LeerAsync(s.OrdenId)).Estado);

        var eliminar = await EliminarAsync(client, token, otra.OrdenId, externo);
        Assert.Equal("/OrdenCompra", Ubicacion(eliminar));
        Assert.True((await LeerAsync(otra.OrdenId)).Eliminada);
    }

    [Fact]
    public async Task Eliminar_VuelveAlListadoDeOrigen_NuncaALaOrdenEliminada()
    {
        var desdeListado = await SembrarAsync();
        var desdeFicha = await SembrarAsync();
        var fichaSinVuelta = await SembrarAsync();
        using var client = _factory.CreateAuthenticatedClient();
        var listado = $"/OrdenCompra?SearchTerm=OC&ProveedorId={desdeListado.ProveedorId}";

        // La página de eliminar: la salida sin eliminar nombra el destino y la vuelta viaja oculta.
        var pagina = await HtmlAsync(client, $"/OrdenCompra/Delete/{desdeListado.OrdenId}?returnUrl={Uri.EscapeDataString(listado)}");
        Assert.Contains($"<a href=\"{listado}\" class=\"btn-erp-secondary\">Volver a las órdenes de compra</a>", pagina);
        Assert.Equal([listado], VueltasOcultas(pagina));
        var token = Token(pagina);

        var r1 = await EliminarAsync(client, token, desdeListado.OrdenId, listado);
        Assert.Equal(listado, Ubicacion(r1));
        Assert.Contains($"Se eliminó la orden {desdeListado.Numero}.", await HtmlAsync(client, listado));

        // Desde la ficha de la orden: se vuelve adonde volvía la ficha, no a la orden que ya no está.
        var ficha = $"/OrdenCompra/Details/{desdeFicha.OrdenId}?returnUrl={Uri.EscapeDataString(listado)}";
        var sinEliminar = await HtmlAsync(client, $"/OrdenCompra/Delete/{desdeFicha.OrdenId}?returnUrl={Uri.EscapeDataString(ficha)}");
        Assert.Contains($"<a href=\"{ficha}\" class=\"btn-erp-secondary\">Volver a la orden</a>", sinEliminar);
        var r2 = await EliminarAsync(client, token, desdeFicha.OrdenId, ficha);
        Assert.Equal(listado, Ubicacion(r2));

        var r3 = await EliminarAsync(client, token, fichaSinVuelta.OrdenId, $"/OrdenCompra/Details/{fichaSinVuelta.OrdenId}");
        Assert.Equal("/OrdenCompra", Ubicacion(r3));

        Assert.True((await LeerAsync(desdeListado.OrdenId)).Eliminada);
        Assert.True((await LeerAsync(desdeFicha.OrdenId)).Eliminada);
        Assert.True((await LeerAsync(fichaSinVuelta.OrdenId)).Eliminada);
    }

    [Fact]
    public async Task Crear_NombraLaOrdenYSuFichaConservaLaVuelta()
    {
        var s = await SembrarAsync();
        using var client = _factory.CreateAuthenticatedClient();
        var fichaProveedor = $"/Proveedor/Details/{s.ProveedorId}";

        var alta = await HtmlAsync(client, $"/OrdenCompra/Create?proveedorId={s.ProveedorId}&returnUrl={Uri.EscapeDataString(fichaProveedor)}");
        // «Cancelar» y «‹ Volver al proveedor» llevan a la ficha del proveedor; la vuelta viaja oculta.
        Assert.Contains($"<a href=\"{fichaProveedor}\" class=\"btn-erp-ghost\" data-oc-salir>Cancelar</a>", alta);
        Assert.Contains("Volver al proveedor", alta);
        Assert.Equal([fichaProveedor], VueltasOcultas(alta));

        var numero = $"OCVL-{Guid.NewGuid():N}"[..14];
        var respuesta = await client.PostAsync("/OrdenCompra/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(alta),
            ["Numero"] = numero,
            ["FechaEmision"] = DateTime.UtcNow.ToString("yyyy-MM-dd"),
            ["ProveedorId"] = s.ProveedorId.ToString(),
            ["Estado"] = "Borrador",
            ["proveedorFijo"] = "true",
            ["returnUrl"] = fichaProveedor,
            ["Detalles[0].ProductoId"] = s.ProductoId.ToString(),
            ["Detalles[0].Cantidad"] = "2",
            ["Detalles[0].PrecioUnitario"] = "100",
        }));

        var ubicacion = Ubicacion(respuesta);
        Assert.Matches($"^/OrdenCompra/Details/\\d+\\?returnUrl={Regex.Escape(Uri.EscapeDataString(fichaProveedor))}$", ubicacion);
        var ficha = await HtmlAsync(client, ubicacion);
        Assert.Contains($"Creaste la orden {numero}.", ficha);
        Assert.Contains("Volver al proveedor", ficha);
    }

    [Fact]
    public async Task ElFiltroProveedorDelListadoGeneral_NoEsLaPestanaDeLaFicha()
    {
        var s = await SembrarAsync();
        using var client = _factory.CreateAuthenticatedClient();

        // Filtro del listado general: la barra del módulo, el selector de proveedor con su valor y sin la ficha del proveedor.
        var filtrado = await HtmlAsync(client, $"/OrdenCompra?ProveedorId={s.ProveedorId}");
        Assert.DoesNotContain("data-proveedor-contexto", filtrado);
        Assert.Contains("id=\"oc-filtro-proveedor\"", filtrado);
        // OC-04: el buscador de proveedor, con el nombre del elegido ya escrito.
        Assert.Contains("id=\"oc-filtro-proveedor-buscar\"", filtrado);
        Assert.Contains($"value=\"{s.Proveedor}\"", filtrado);
        Assert.Contains(s.Numero, filtrado);

        // La pestaña «Órdenes de compra» de la ficha: el proveedor es el contexto y la vuelta de cada fila lo conserva.
        var pestana = $"/OrdenCompra?ProveedorId={s.ProveedorId}&FichaProveedor=true";
        var html = await HtmlAsync(client, pestana);
        Assert.Contains("data-proveedor-contexto", html);
        Assert.DoesNotContain("id=\"oc-filtro-proveedor\"", html);
        Assert.Contains("name=\"FichaProveedor\" value=\"true\"", html);
        Assert.Contains(pestana, VueltasOcultas(html));

        // La ficha de la orden abierta desde la pestaña vuelve a «las órdenes de» ese proveedor.
        var ficha = await HtmlAsync(client, $"/OrdenCompra/Details/{s.OrdenId}?returnUrl={Uri.EscapeDataString(pestana)}");
        Assert.Contains($"Volver a las órdenes de {s.Proveedor}", ficha);
    }
}
