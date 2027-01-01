using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// S-01, P-26 y P-30: «Desactivar» y «Reactivar» desde la ficha del proveedor, por HTTP real. Van por un POST propio
/// (<c>Proveedor/CambiarActividad</c>) que cambia solo el estado: el guardado del formulario de edición (EditAjax) borra y vuelve a crear
/// los productos, marcas y categorías asociados. Exige <c>proveedores.update</c> y antiforgery, controla la versión que vio la persona y
/// vuelve a la ficha con un aviso que nombra al proveedor. A un proveedor inactivo no se le ofrece «Nueva orden» en ninguna de las tres
/// pestañas de su ficha (el servidor la rechaza al guardar), y quien puede editarlo tiene «Reactivar» como acción principal.
/// </summary>
[Collection("HttpIntegration.1")]
public class ProveedorCambiarActividadHttpTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static long _cuit = 30_720_000_000;

    private static readonly string[] Ordenes = ["ordenescompra.view", "ordenescompra.create"];

    public Task InitializeAsync() => factory.SembrarPermisosAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<(int Id, string Nombre)> ProveedorAsync(bool activo = true)
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cuit = Interlocked.Increment(ref _cuit).ToString();
        var codigo = Guid.NewGuid().ToString("N")[..8];
        var categoria = new Categoria { Codigo = codigo, Nombre = "Cat-" + codigo, Activo = true };
        var marca = new Marca { Codigo = codigo, Nombre = "Marca-" + codigo, Activo = true };
        var producto = new Producto
        {
            Codigo = codigo, Nombre = "Producto " + codigo, PrecioCompra = 10m, PrecioVenta = 15m, PorcentajeIVA = 21m, Activo = true,
            Categoria = categoria, Marca = marca
        };
        var proveedor = new Proveedor
        {
            Cuit = cuit, RazonSocial = $"Proveedor Estado {cuit}", Activo = activo,
            ProveedorProductos = [new ProveedorProducto { Producto = producto }],
            ProveedorMarcas = [new ProveedorMarca { Marca = marca }],
            ProveedorCategorias = [new ProveedorCategoria { Categoria = categoria }]
        };
        ctx.Proveedores.Add(proveedor);
        await ctx.SaveChangesAsync();
        return (proveedor.Id, proveedor.RazonSocial);
    }

    private async Task<(bool Activo, byte[] Version, string Asociaciones)> LeerAsync(int id)
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var p = await ctx.Proveedores.AsNoTracking().SingleAsync(x => x.Id == id);
        // Con su Id: si se borraran y volvieran a crear, cambiarían.
        var productos = await ctx.ProveedorProductos.AsNoTracking().IgnoreQueryFilters().Where(x => x.ProveedorId == id)
            .OrderBy(x => x.Id).Select(x => $"P{x.Id}:{x.ProductoId}:{x.IsDeleted}").ToListAsync();
        var marcas = await ctx.Set<ProveedorMarca>().AsNoTracking().IgnoreQueryFilters().Where(x => x.ProveedorId == id)
            .OrderBy(x => x.Id).Select(x => $"M{x.Id}:{x.MarcaId}:{x.IsDeleted}").ToListAsync();
        var categorias = await ctx.Set<ProveedorCategoria>().AsNoTracking().IgnoreQueryFilters().Where(x => x.ProveedorId == id)
            .OrderBy(x => x.Id).Select(x => $"C{x.Id}:{x.CategoriaId}:{x.IsDeleted}").ToListAsync();
        return (p.Activo, p.RowVersion, string.Join(",", productos.Concat(marcas).Concat(categorias)));
    }

    private static async Task<string> PaginaAsync(HttpClient client, string ruta)
    {
        var respuesta = await client.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        // Los textos con tilde y la versión (base64) salen codificados: se comparan ya decodificados.
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    /// <summary>El formulario de Desactivar o Reactivar de la página (null si no lo hay).</summary>
    private static string? Formulario(string html)
    {
        var m = Regex.Match(html, "<form id=\"proveedor-actividad\".*?</form>", RegexOptions.Singleline);
        return m.Success ? m.Value : null;
    }

    private static string Version(string formulario) =>
        Regex.Match(formulario, "name=\"rowVersion\" value=\"([^\"]+)\"").Groups[1].Value;

    private static Task<HttpResponseMessage> CambiarAsync(HttpClient client, int id, bool activo, string version) =>
        client.PostFormularioAsync($"/Proveedor/CambiarActividad/{id}", ("activo", activo ? "true" : "false"), ("rowVersion", version));

    // S-11: el enlace lleva además la dirección de la pestaña (returnUrl); se busca por el proveedor, con o sin lo que sigue.
    private static string NuevaOrden(int id) => $"href=\"/OrdenCompra/Create\\?proveedorId={id}(&|\")";

    [Fact]
    public async Task ConPermiso_DesactivaYReactivaDesdeLaFicha_SinTocarLasAsociaciones()
    {
        var (id, nombre) = await ProveedorAsync();
        var antes = (await LeerAsync(id)).Asociaciones;
        Assert.Equal(3, antes.Split(',').Length);
        using var client = await factory.ClienteConPermisosAsync([.. Ordenes, "proveedores.view", "proveedores.update"]);

        // Activo: «Nueva orden» es la principal y «Desactivar proveedor» está en «Más», con su confirmación.
        var ficha = await PaginaAsync(client, $"/Proveedor/Details/{id}");
        Assert.Matches(NuevaOrden(id), ficha);
        Assert.Contains("data-ayuda-ancla=\"proveedores-ficha-desactivar\"", ficha);
        Assert.DoesNotContain("data-ayuda-ancla=\"proveedores-ficha-reactivar\"", ficha);
        var desactivar = Formulario(ficha);
        Assert.NotNull(desactivar);
        Assert.Contains("name=\"activo\" value=\"false\"", desactivar);
        Assert.Contains($"data-confirm=\"«{nombre}» queda inactivo: no se le pueden hacer órdenes de compra ni reclamos nuevos. Las órdenes que ya tiene abiertas siguen", desactivar);
        Assert.Contains("Lo podés reactivar cuando quieras", desactivar);
        Assert.Contains("data-confirm-title=\"Desactivar el proveedor\"", desactivar);
        Assert.Contains("data-confirm-label=\"Sí, desactivar\"", desactivar);
        Assert.Contains("data-prevent-double-submit", desactivar);

        var respuesta = await CambiarAsync(client, id, activo: false, Version(desactivar!));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal($"/Proveedor/Details/{id}", respuesta.Headers.Location!.OriginalString);
        var inactivo = await LeerAsync(id);
        Assert.False(inactivo.Activo);
        Assert.Equal(antes, inactivo.Asociaciones);

        // Inactivo: sin «Nueva orden»; «Reactivar» es la principal, sin confirmación.
        ficha = await PaginaAsync(client, respuesta.Headers.Location!.OriginalString);
        Assert.Contains($"Desactivaste a {nombre}.", ficha);
        Assert.Contains(">Inactivo</span>", ficha);
        Assert.DoesNotMatch(NuevaOrden(id), ficha);
        Assert.Contains("Está inactivo: no se le pueden hacer órdenes de compra nuevas.", ficha);
        Assert.Contains("data-ayuda-ancla=\"proveedores-ficha-reactivar\"", ficha);
        Assert.DoesNotContain("data-ayuda-ancla=\"proveedores-ficha-desactivar\"", ficha);
        var reactivar = Formulario(ficha);
        Assert.Contains("name=\"activo\" value=\"true\"", reactivar);
        Assert.DoesNotContain("data-confirm", reactivar);

        respuesta = await CambiarAsync(client, id, activo: true, Version(reactivar!));

        Assert.Equal($"/Proveedor/Details/{id}", respuesta.Headers.Location!.OriginalString);
        ficha = await PaginaAsync(client, respuesta.Headers.Location!.OriginalString);
        Assert.Contains($"Reactivaste a {nombre}.", ficha);
        Assert.Matches(NuevaOrden(id), ficha);
        var activo = await LeerAsync(id);
        Assert.True(activo.Activo);
        Assert.Equal(antes, activo.Asociaciones);
    }

    [Fact]
    public async Task SinPermisoDeEditar_Da403_YNoOfreceDesactivar()
    {
        var (id, _) = await ProveedorAsync();
        var version = Convert.ToBase64String((await LeerAsync(id)).Version);
        using var client = await factory.ClienteConPermisosAsync([.. Ordenes, "proveedores.view"]);

        var ficha = await PaginaAsync(client, $"/Proveedor/Details/{id}");
        Assert.Null(Formulario(ficha));
        // El botón, por su ancla: el texto «Desactivar proveedor» también está en la guía de ayuda que incluye la ficha.
        Assert.DoesNotContain("data-ayuda-ancla=\"proveedores-ficha-desactivar\"", ficha);

        var respuesta = await CambiarAsync(client, id, activo: false, version);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.True((await LeerAsync(id)).Activo);
    }

    [Fact]
    public async Task SinAntiforgery_SeRechaza_YNoCambiaNada()
    {
        var (id, _) = await ProveedorAsync();
        var version = Convert.ToBase64String((await LeerAsync(id)).Version);
        using var client = await factory.ClienteConPermisosAsync("proveedores.view", "proveedores.update");

        var respuesta = await client.PostAsync($"/Proveedor/CambiarActividad/{id}", new FormUrlEncodedContent(
            [new("activo", "false"), new("rowVersion", version)]));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.True((await LeerAsync(id)).Activo);
    }

    [Fact]
    public async Task ConUnaVersionVieja_NoCambia_YLoDiceEnLaFicha()
    {
        var (id, nombre) = await ProveedorAsync();
        var vieja = Convert.ToBase64String((await LeerAsync(id)).Version.Select(b => (byte)(b ^ 0xFF)).ToArray());
        using var client = await factory.ClienteConPermisosAsync("proveedores.view", "proveedores.update");

        var respuesta = await CambiarAsync(client, id, activo: false, vieja);

        Assert.Equal($"/Proveedor/Details/{id}", respuesta.Headers.Location!.OriginalString);
        Assert.Contains($"No cambió nada: otra persona modificó a {nombre}", await PaginaAsync(client, respuesta.Headers.Location!.OriginalString));
        Assert.True((await LeerAsync(id)).Activo);
    }

    [Theory]
    [InlineData("")]
    [InlineData("no-es-base64")]
    public async Task SinUnaVersionValida_NoCambia_YLoDice(string version)
    {
        var (id, _) = await ProveedorAsync();
        using var client = await factory.ClienteConPermisosAsync("proveedores.view", "proveedores.update");

        var respuesta = await CambiarAsync(client, id, activo: false, version);

        Assert.Equal($"/Proveedor/Details/{id}", respuesta.Headers.Location!.OriginalString);
        Assert.Contains("No se pudo desactivar al proveedor: faltan datos de la ficha.", await PaginaAsync(client, respuesta.Headers.Location!.OriginalString));
        Assert.True((await LeerAsync(id)).Activo);
    }

    [Fact]
    public async Task UnProveedorQueYaEstabaInactivo_NoCambia_YLoDice()
    {
        var (id, nombre) = await ProveedorAsync(activo: false);
        var version = Convert.ToBase64String((await LeerAsync(id)).Version);
        using var client = await factory.ClienteConPermisosAsync("proveedores.view", "proveedores.update");

        var respuesta = await CambiarAsync(client, id, activo: false, version);

        Assert.Contains($"{nombre} ya estaba inactivo: no cambió nada.", await PaginaAsync(client, respuesta.Headers.Location!.OriginalString));
        Assert.False((await LeerAsync(id)).Activo);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ProveedorInactivo_SinNuevaOrdenEnLasTresPestanas_YReactivarSoloConPermiso(bool puedeEditar)
    {
        var (id, _) = await ProveedorAsync(activo: false);
        string[] permisos = ["proveedores.view", "cuentasporpagar.view", .. Ordenes];
        using var client = await factory.ClienteConPermisosAsync(puedeEditar ? [.. permisos, "proveedores.update"] : permisos);

        foreach (var ruta in new[] { $"/Proveedor/Details/{id}", $"/OrdenCompra?ProveedorId={id}&FichaProveedor=true", $"/CuentaPorPagar/EstadoCuenta?proveedorId={id}" })
        {
            var pagina = await PaginaAsync(client, ruta);
            Assert.Contains("data-proveedor-contexto", pagina);
            Assert.DoesNotMatch(NuevaOrden(id), pagina);
            Assert.Contains(">Inactivo</span>", pagina);
            Assert.Contains("Está inactivo: no se le pueden hacer órdenes de compra nuevas.", pagina);
            if (puedeEditar)
            {
                Assert.Matches("<button type=\"submit\" form=\"proveedor-actividad\" class=\"btn-erp-primary", pagina);
                Assert.Contains("name=\"activo\" value=\"true\"", Formulario(pagina));
            }
            else
            {
                Assert.Null(Formulario(pagina));
                Assert.DoesNotContain("proveedores-ficha-reactivar", pagina);
            }
        }
    }

    [Fact]
    public async Task ProveedorActivo_OfreceNuevaOrdenYDesactivarEnLasTresPestanas()
    {
        var (id, _) = await ProveedorAsync();
        using var client = await factory.ClienteConPermisosAsync(["proveedores.view", "proveedores.update", "cuentasporpagar.view", .. Ordenes]);

        foreach (var ruta in new[] { $"/Proveedor/Details/{id}", $"/OrdenCompra?ProveedorId={id}&FichaProveedor=true", $"/CuentaPorPagar/EstadoCuenta?proveedorId={id}" })
        {
            var pagina = await PaginaAsync(client, ruta);
            Assert.Matches(NuevaOrden(id), pagina);
            Assert.Contains(">Activo</span>", pagina);
            Assert.DoesNotContain("Está inactivo", pagina);
            Assert.Contains("data-ayuda-ancla=\"proveedores-ficha-desactivar\"", pagina);
            Assert.Contains("name=\"activo\" value=\"false\"", Formulario(pagina));
        }
    }
}
