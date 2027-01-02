using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Validation;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tanda 2 de Proveedores, por HTTP real: S-13, la fila del listado ofrece «Eliminar proveedor» solo si la baja lo aceptaría y, si no,
/// «Desactivar proveedor»; el servidor rechaza igual un POST forzado, y los avisos nombran al proveedor. S-11, eliminar o desactivar desde
/// la fila vuelve a la dirección de origen (returnUrl local, con la búsqueda y los filtros; uno de otro sitio se ignora), y las acciones
/// del encabezado del proveedor llevan la dirección de la pestaña en la que se está. P-10, el alta devuelve la ficha como destino.
/// Datos sintéticos; cada prueba busca por un nombre propio.
/// </summary>
[Collection("HttpIntegration.1")]
public class ProveedorEliminarYVolverHttpTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static long _cuit = 3_074_000_000;

    private static readonly string[] Listado = ["proveedores.view", "proveedores.update", "proveedores.delete"];

    public Task InitializeAsync() => factory.SembrarPermisosAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static string Marca() => "Vueltaqa" + Guid.NewGuid().ToString("N")[..8];

    /// <summary>Un CUIT nuevo con el dígito verificador bien (el alta lo controla).</summary>
    private static string NuevoCuit()
    {
        var diez = Interlocked.Increment(ref _cuit).ToString("D10");
        return diez + CuilCuitArgentinoAttribute.CalcularVerificador(diez);
    }

    private async Task<int> ProveedorAsync(string nombre, bool activo = true, bool conOrden = false)
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var proveedor = new Proveedor { Cuit = NuevoCuit(), RazonSocial = nombre, Activo = activo };
        ctx.Proveedores.Add(proveedor);
        await ctx.SaveChangesAsync();
        if (conOrden)
        {
            ctx.OrdenesCompra.Add(new OrdenCompra
            {
                Numero = $"OC-VQ-{proveedor.Id}", ProveedorId = proveedor.Id, Estado = EstadoOrdenCompra.Borrador, FechaEmision = DateTime.UtcNow
            });
            await ctx.SaveChangesAsync();
        }
        return proveedor.Id;
    }

    private async Task<bool> EliminadoAsync(int id)
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await ctx.Proveedores.IgnoreQueryFilters().AsNoTracking().Where(p => p.Id == id).Select(p => p.IsDeleted).SingleAsync();
    }

    private static async Task<string> PaginaAsync(HttpClient client, string ruta)
    {
        var respuesta = await client.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private static string Fila(string html, int id)
    {
        var m = Regex.Match(html, $"<tr data-proveedor-row-id=\"{id}\".*?</tr>", RegexOptions.Singleline);
        Assert.True(m.Success, $"falta la fila del proveedor {id}");
        return m.Value;
    }

    /// <summary>El formulario de la fila que va a <c>/Proveedor/{accion}/{id}</c> (el form tag helper pone el action al final).</summary>
    private static string? Formulario(string fila, string accion, int id)
    {
        var m = Regex.Match(fila, $"<form [^>]*action=\"/Proveedor/{accion}/{id}\"[^>]*>.*?</form>", RegexOptions.Singleline);
        return m.Success ? m.Value : null;
    }

    private static string Valor(string formulario, string nombre) =>
        Regex.Match(formulario, $"name=\"{nombre}\" value=\"([^\"]*)\"").Groups[1].Value;

    private static string Destino(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        return respuesta.Headers.Location!.OriginalString;
    }

    // ── S-13: qué ofrece el «Más» de la fila ──

    [Fact]
    public async Task LaFila_OfreceEliminarSoloSinHistoria_YDesactivarOReactivarSegunElEstado()
    {
        var marca = Marca();
        var sinHistoria = await ProveedorAsync($"{marca} Sin historia");
        var conOrden = await ProveedorAsync($"{marca} Con orden", conOrden: true);
        var inactivoConOrden = await ProveedorAsync($"{marca} Inactivo con orden", activo: false, conOrden: true);
        var inactivoSinHistoria = await ProveedorAsync($"{marca} Inactivo sin historia", activo: false);
        var listado = $"/Proveedor?searchTerm={marca}&estado=todos";
        using var client = await factory.ClienteConPermisosAsync(Listado);

        var html = await PaginaAsync(client, listado);

        // S-15 (tanda 6): el «Más» de la fila ofrece «Desactivar» a todo activo y «Eliminar» solo al que no tiene historia.
        // Sin historia: «Eliminar», con la vuelta a esta misma dirección, y también «Desactivar».
        var fila = Fila(html, sinHistoria);
        var eliminar = Formulario(fila, "Delete", sinHistoria);
        Assert.NotNull(eliminar);
        Assert.Contains("data-proveedor-delete-form", eliminar);
        Assert.Contains("data-ayuda-ancla=\"proveedores-eliminar\"", eliminar);
        Assert.Equal(listado, Valor(eliminar!, "returnUrl"));
        Assert.Equal("false", Valor(Formulario(fila, "CambiarActividad", sinHistoria)!, "activo"));

        // Con una orden: no se puede eliminar; se ofrece «Desactivar» con su confirmación, la versión y la vuelta.
        fila = Fila(html, conOrden);
        Assert.DoesNotContain("data-proveedor-delete-form", fila);
        Assert.Contains($"popovertarget=\"proveedor-mas-{conOrden}\"", fila);
        var desactivar = Formulario(fila, "CambiarActividad", conOrden);
        Assert.NotNull(desactivar);
        Assert.Equal("false", Valor(desactivar!, "activo"));
        Assert.NotEmpty(Valor(desactivar!, "rowVersion"));
        Assert.Equal(listado, Valor(desactivar!, "returnUrl"));
        Assert.Contains($"data-confirm=\"«{marca} Con orden» queda inactivo:", desactivar);
        Assert.Contains("data-confirm-title=\"Desactivar el proveedor\"", desactivar);
        Assert.Contains("data-prevent-double-submit", desactivar);
        Assert.Contains("__RequestVerificationToken", desactivar);

        // Inactivo con historia: «Reactivar» (sin confirmación, porque no borra nada) y no «Eliminar». Inactivo sin historia: se
        // puede eliminar.
        fila = Fila(html, inactivoConOrden);
        var reactivar = Formulario(fila, "CambiarActividad", inactivoConOrden);
        Assert.NotNull(reactivar);
        Assert.Equal("true", Valor(reactivar!, "activo"));
        Assert.DoesNotContain("data-confirm", reactivar);
        Assert.DoesNotContain("data-proveedor-delete-form", fila);
        Assert.NotNull(Formulario(Fila(html, inactivoSinHistoria), "Delete", inactivoSinHistoria));
    }

    [Fact]
    public async Task SinPermisoDeEliminar_LaFilaDesactiva_YSinElDeEditarNoHayMas()
    {
        var marca = Marca();
        var sinHistoria = await ProveedorAsync($"{marca} Sin historia");
        var conOrden = await ProveedorAsync($"{marca} Con orden", conOrden: true);

        using (var soloEditar = await factory.ClienteConPermisosAsync("proveedores.view", "proveedores.update"))
        {
            var html = await PaginaAsync(soloEditar, $"/Proveedor?searchTerm={marca}");
            Assert.DoesNotContain("data-proveedor-delete-form", html);
            Assert.NotNull(Formulario(Fila(html, sinHistoria), "CambiarActividad", sinHistoria));
            Assert.NotNull(Formulario(Fila(html, conOrden), "CambiarActividad", conOrden));
        }

        using var soloEliminar = await factory.ClienteConPermisosAsync("proveedores.view", "proveedores.delete");
        var pagina = await PaginaAsync(soloEliminar, $"/Proveedor?searchTerm={marca}");
        Assert.NotNull(Formulario(Fila(pagina, sinHistoria), "Delete", sinHistoria));
        var fila = Fila(pagina, conOrden);
        Assert.DoesNotContain("popovertarget=", fila);
        Assert.DoesNotContain("CambiarActividad", fila);
    }

    [Fact]
    public async Task EnLaBusquedaEnVivo_LaVueltaEsElListadoEntero_SinParcial()
    {
        var marca = Marca();
        var id = await ProveedorAsync($"{marca} En vivo");
        using var client = await factory.ClienteConPermisosAsync(Listado);

        var html = await PaginaAsync(client, $"/Proveedor?searchTerm={marca}&parcial=true&orderBy=razonsocial&orderDirection=desc");

        Assert.Equal($"/Proveedor?searchTerm={marca}&orderBy=razonsocial&orderDirection=desc",
            Valor(Formulario(Fila(html, id), "Delete", id)!, "returnUrl"));
    }

    // ── S-13 y S-11: eliminar desde la fila ──

    [Fact]
    public async Task Eliminar_VuelveAlListadoDeOrigen_YNombraAlProveedor()
    {
        var marca = Marca();
        var id = await ProveedorAsync($"{marca} Se elimina");
        var origen = $"/Proveedor?searchTerm={marca}&estado=todos&pageNumber=1";
        using var client = await factory.ClienteConPermisosAsync(Listado);

        var destino = Destino(await client.PostFormularioAsync($"/Proveedor/Delete/{id}", ("returnUrl", origen)));

        Assert.Equal(origen, destino);
        Assert.True(await EliminadoAsync(id));
        Assert.Contains($"Se eliminó a «{marca} Se elimina».", await PaginaAsync(client, destino));
    }

    [Theory]
    [InlineData("https://ejemplo.invalid/Proveedor")]
    [InlineData("//ejemplo.invalid/Proveedor")]
    [InlineData("/\\ejemplo.invalid/Proveedor")]
    [InlineData("")]
    public async Task Eliminar_ConUnaVueltaQueNoEsDeEsteSitio_VaAlListado(string returnUrl)
    {
        var id = await ProveedorAsync($"{Marca()} Externo");
        using var client = await factory.ClienteConPermisosAsync(Listado);

        var destino = Destino(await client.PostFormularioAsync($"/Proveedor/Delete/{id}", ("returnUrl", returnUrl)));

        Assert.Equal("/Proveedor", destino);
        Assert.True(await EliminadoAsync(id));
    }

    [Fact]
    public async Task Eliminar_ForzadoConHistoria_SeRechazaIgual_YElAvisoNombraAlProveedor()
    {
        var marca = Marca();
        var id = await ProveedorAsync($"{marca} Con orden", conOrden: true);
        var origen = $"/Proveedor?searchTerm={marca}";
        using var client = await factory.ClienteConPermisosAsync(Listado);

        var destino = Destino(await client.PostFormularioAsync($"/Proveedor/Delete/{id}", ("returnUrl", origen)));

        Assert.Equal(origen, destino);
        Assert.False(await EliminadoAsync(id));
        Assert.Contains($"No se puede eliminar a «{marca} Con orden» porque tiene órdenes de compra asociadas.", await PaginaAsync(client, destino));
    }

    [Fact]
    public async Task Eliminar_SinPermiso_Da403()
    {
        var id = await ProveedorAsync($"{Marca()} Protegido");
        using var client = await factory.ClienteConPermisosAsync("proveedores.view", "proveedores.update");

        var respuesta = await client.PostFormularioAsync($"/Proveedor/Delete/{id}", ("returnUrl", "/Proveedor"));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.False(await EliminadoAsync(id));
    }

    // ── S-11: desactivar desde la fila vuelve al listado; desde la ficha, a la ficha ──

    [Fact]
    public async Task DesactivarDesdeLaFila_VuelveAlListadoDeOrigen_YConUnaVueltaExternaALaFicha()
    {
        var marca = Marca();
        var id = await ProveedorAsync($"{marca} Se desactiva", conOrden: true);
        var otro = await ProveedorAsync($"{marca} Otro", conOrden: true);
        var listado = $"/Proveedor?searchTerm={marca}";
        using var client = await factory.ClienteConPermisosAsync(Listado);
        var html = await PaginaAsync(client, listado);
        var formulario = Formulario(Fila(html, id), "CambiarActividad", id)!;

        var destino = Destino(await client.PostFormularioAsync($"/Proveedor/CambiarActividad/{id}",
            ("activo", "false"), ("rowVersion", Valor(formulario, "rowVersion")), ("returnUrl", Valor(formulario, "returnUrl"))));

        Assert.Equal(listado, destino);
        Assert.Contains($"Desactivaste a {marca} Se desactiva.", await PaginaAsync(client, destino));

        formulario = Formulario(Fila(html, otro), "CambiarActividad", otro)!;
        destino = Destino(await client.PostFormularioAsync($"/Proveedor/CambiarActividad/{otro}",
            ("activo", "false"), ("rowVersion", Valor(formulario, "rowVersion")), ("returnUrl", "https://ejemplo.invalid/")));
        Assert.Equal($"/Proveedor/Details/{otro}", destino);
    }

    // ── P-10: el alta abre la ficha; la edición sigue recargando ──

    [Fact]
    public async Task Alta_DevuelveLaFichaComoDestino_YLaFichaMuestraElAviso()
    {
        var nombre = $"{Marca()} Nuevo";
        using var client = await factory.ClienteConPermisosAsync("proveedores.view", "proveedores.create");

        var alta = await client.PostFormularioAsync("/Proveedor/CreateAjax", ("Cuit", NuevoCuit()), ("RazonSocial", nombre), ("Activo", "true"));
        Assert.Equal(HttpStatusCode.OK, alta.StatusCode);
        using var json = JsonDocument.Parse(await alta.Content.ReadAsStringAsync());
        var raiz = json.RootElement;
        Assert.True(raiz.GetProperty("success").GetBoolean());
        var id = raiz.GetProperty("entity").GetProperty("id").GetInt32();
        Assert.Equal(nombre, raiz.GetProperty("entity").GetProperty("razonSocial").GetString());
        Assert.Equal($"Cargaste a {nombre}.", raiz.GetProperty("message").GetString());
        var redirectUrl = raiz.GetProperty("redirectUrl").GetString();
        Assert.Equal($"/Proveedor/Details/{id}", redirectUrl);

        var ficha = await PaginaAsync(client, redirectUrl!);
        Assert.Contains($"Cargaste a {nombre}.", ficha);
        Assert.Contains($"<title>Ficha de {nombre} - TheBuryProject</title>", ficha);

    }

    [Fact]
    public async Task Edicion_NoTraeDestino_ElPanelRecargaLaPantallaDeLaQueSeAbrio()
    {
        // Sembrado por el contexto: SQLite no genera la versión de fila en el alta por HTTP y la edición la exige.
        var nombre = $"{Marca()} Editado";
        var id = await ProveedorAsync(nombre);
        using var client = await factory.ClienteConPermisosAsync("proveedores.view", "proveedores.update");
        using var datos = JsonDocument.Parse(await client.GetStringAsync($"/Proveedor/GetEditData/{id}"));
        var data = datos.RootElement.GetProperty("data");

        var edicion = await client.PostFormularioAsync("/Proveedor/EditAjax",
            ("Id", id.ToString()), ("RowVersion", data.GetProperty("rowVersion").GetString()!), ("Cuit", data.GetProperty("cuit").GetString()!),
            ("RazonSocial", nombre + " bis"), ("Activo", "true"));

        var texto = await edicion.Content.ReadAsStringAsync();
        using var editado = JsonDocument.Parse(texto);
        Assert.True(editado.RootElement.GetProperty("success").GetBoolean(), texto);
        Assert.False(editado.RootElement.TryGetProperty("redirectUrl", out _));
        Assert.Equal($"Guardaste los cambios de {nombre} bis.", editado.RootElement.GetProperty("message").GetString());
    }

    // ── S-11: las acciones del encabezado del proveedor llevan la dirección de la pestaña ──

    [Fact]
    public async Task LasAccionesDelEncabezado_LlevanLaDireccionDeLaPestanaEnLaQueSeEsta()
    {
        var id = await ProveedorAsync($"{Marca()} Encabezado");
        using var client = await factory.ClienteConPermisosAsync("proveedores.view", "ordenescompra.view", "ordenescompra.create",
            "cuentasporpagar.view", "cuentasporpagar.pay", "cuentasporpagar.createinvoice");

        foreach (var pestana in new[] { $"/Proveedor/Details/{id}", $"/OrdenCompra?ProveedorId={id}&FichaProveedor=true", $"/CuentaPorPagar/EstadoCuenta?proveedorId={id}" })
        {
            var html = await PaginaAsync(client, pestana);
            var encabezado = Regex.Match(html, "<section class=\"proveedor-contexto.*?</section>", RegexOptions.Singleline);
            Assert.True(encabezado.Success, $"falta el encabezado del proveedor en {pestana}");

            var acciones = Regex.Matches(encabezado.Value,
                    "href=\"/(?<accion>OrdenCompra/Create|CuentaPorPagar/(?:Pagar|Crear|Anticipar|Antiguedad))\\?(?<query>[^\"]*)\"")
                .Select(m => (Accion: m.Groups["accion"].Value, Query: QueryHelpers.ParseQuery(m.Groups["query"].Value)))
                .ToList();

            Assert.Equal(
                new[] { "CuentaPorPagar/Anticipar", "CuentaPorPagar/Antiguedad", "CuentaPorPagar/Crear", "CuentaPorPagar/Pagar", "OrdenCompra/Create" },
                acciones.Select(a => a.Accion).Distinct().Order(StringComparer.Ordinal));
            foreach (var (accion, query) in acciones)
            {
                Assert.Equal(id.ToString(), query["proveedorId"].ToString());
                Assert.True(query["returnUrl"].ToString() == pestana, $"{accion} en {pestana} vuelve a «{query["returnUrl"]}»");
            }
        }
    }
}
