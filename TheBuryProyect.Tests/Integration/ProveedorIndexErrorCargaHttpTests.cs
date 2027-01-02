using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// B7 R9: si la consulta del listado de Proveedores fallaba, el aviso era un toast que se ocultaba a los 5 s y debajo quedaba
/// «Todavía no cargaste proveedores» con el alta como CTA: parecía que no había datos. Ahora el error es un estado propio,
/// persistente, con «Reintentar» sobre los mismos filtros y sin el alta; el listado vacío real no cambia.
/// </summary>
[Collection("HttpIntegration.3")]
public class ProveedorIndexErrorCargaHttpTests : IClassFixture<ProveedorIndexErrorCargaHttpTests.FabricaConListadoQueFalla>
{
    private readonly FabricaConListadoQueFalla _factory;

    public ProveedorIndexErrorCargaHttpTests(FabricaConListadoQueFalla factory) => _factory = factory;

    public sealed class FabricaConListadoQueFalla : CustomWebApplicationFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(s => s.AddScoped<IProveedorService, ProveedorServiceQueFalla>());
        }
    }

    /// <summary>La base no responde: la búsqueda paginada lanza, como un timeout de SQL.</summary>
    private sealed class ProveedorServiceQueFalla : IProveedorService
    {
        public Task<ProveedorPaginaResultado> SearchPagedAsync(string? searchTerm, bool? activo, string? orderBy,
            string? orderDirection, int pageNumber, int pageSize, IReadOnlyCollection<int>? idsPermitidos = null) =>
            throw new InvalidOperationException("Simulación: la base no respondió.");

        public Task<IEnumerable<Proveedor>> GetAllAsync() => throw new NotImplementedException();
        public Task<Proveedor?> GetByIdAsync(int id) => throw new NotImplementedException();
        public Task CreateAsync(Proveedor proveedor) => throw new NotImplementedException();
        public Task UpdateAsync(Proveedor proveedor) => throw new NotImplementedException();
        public Task<bool> DeleteAsync(int id) => throw new NotImplementedException();
        public Task<ProveedorBaja?> EliminarAsync(int id) => throw new NotImplementedException();
        public Task<IReadOnlyDictionary<int, MotivoNoEliminarProveedor>> MotivosParaNoEliminarAsync(IReadOnlyCollection<int> ids) =>
            throw new NotImplementedException();
        public Task<ProveedorActividad?> GetActividadAsync(int id) => throw new NotImplementedException();
        public Task<ProveedorCambioActividad?> CambiarActividadAsync(int id, bool activo, byte[] rowVersion) => throw new NotImplementedException();
        public Task<bool> ExistsCuitAsync(string cuit, int? excludeId = null) => throw new NotImplementedException();
        public Task<IEnumerable<Proveedor>> SearchAsync(string? searchTerm = null, bool soloActivos = false,
            string? orderBy = null, string? orderDirection = "asc", IReadOnlyCollection<int>? idsPermitidos = null) =>
            throw new NotImplementedException();
        public Task<List<ProveedorProducto>> GetProductosProveedorAsync(int proveedorId) => throw new NotImplementedException();
        // El listado lee las órdenes abiertas antes de la búsqueda (S-15): responden vacías, y lo que falla es la búsqueda paginada.
        public Task<IReadOnlyDictionary<int, OrdenesAbiertasProveedor>> ObtenerOrdenesAbiertasAsync(IReadOnlyCollection<int>? proveedorIds = null) =>
            Task.FromResult<IReadOnlyDictionary<int, OrdenesAbiertasProveedor>>(new Dictionary<int, OrdenesAbiertasProveedor>());
        public Task<List<ProductoProveedorDto>> GetProductosActivosProveedorAsync(int proveedorId) => throw new NotImplementedException();
        public Task<IReadOnlyList<ProveedorSugerido>> BuscarParaElegirAsync(string? texto, bool soloActivos, int? productoId, int cantidad,
            CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<ProveedorProductoAsociado?> AsociarProductoAsync(int proveedorId, int productoId) => throw new NotImplementedException();
    }

    private async Task<string> GetIndexAsync(string url)
    {
        await _factory.SeedTestUserAsync();
        var respuesta = await _factory.CreateAuthenticatedClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return await respuesta.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task CargaFallida_MuestraErrorPersistente_NoElEstadoVacio()
    {
        var html = await GetIndexAsync("/Proveedor");

        var bloque = Regex.Match(html, "<div[^>]*data-proveedor-error-carga[^>]*>");
        Assert.True(bloque.Success, "falta el estado de error de carga");
        Assert.Contains("role=\"alert\"", bloque.Value);
        Assert.DoesNotContain("toast-msg", bloque.Value); // shared-ui.js oculta los .toast-msg a los 5 s
        Assert.Contains("No pudimos cargar los proveedores", html);

        Assert.DoesNotContain("Todavía no cargaste proveedores", html);
        Assert.DoesNotContain("Ningún proveedor coincide", html);
        Assert.DoesNotMatch(@">\s*0\s+proveedores\b", html);
        // Sin el alta como si el listado estuviera vacío (los botones del drawer usan otra acción: close/submit).
        Assert.DoesNotContain("data-proveedor-modal-action=\"open\" data-proveedor-modal=\"create\"", html);
        Assert.DoesNotMatch("<div[^>]*toast-msg[^>]*>[^<]*<span[^>]*>error</span>", html);
    }

    [Fact]
    public async Task CargaFallida_ReintentarConservaLosFiltros()
    {
        var html = await GetIndexAsync("/Proveedor?searchTerm=acme&estado=inactivos&orderBy=cuit&orderDirection=desc&pageNumber=2");

        var reintentar = Regex.Match(html, "<a[^>]*href=\"([^\"]*)\"[^>]*>\\s*<span[^>]*>refresh</span>\\s*Reintentar", RegexOptions.Singleline);
        Assert.True(reintentar.Success, "falta «Reintentar»");
        var href = WebUtility.HtmlDecode(reintentar.Groups[1].Value);
        Assert.StartsWith("/Proveedor", href);
        Assert.Contains("searchTerm=acme", href);
        Assert.Contains("estado=inactivos", href);
        Assert.Contains("orderBy=cuit", href);
        Assert.Contains("orderDirection=desc", href);
        Assert.Contains("pageNumber=2", href);

        // El formulario de búsqueda sigue mostrando lo que se pidió y lleva el estado elegido (en «Mostrar», dentro de «Más filtros»).
        Assert.Matches("id=\"filtro-buscar\"[^>]*value=\"acme\"", html);
        Assert.Matches("<select id=\"proveedor-filtro-estado\" name=\"estado\"[^>]*>.*?<option value=\"inactivos\" selected=\"selected\"",
            Regex.Replace(html, @"\s+", " "));
    }
}

/// <summary>El listado vacío real sigue siendo el estado vacío con el alta (sin el error de carga).</summary>
[Collection("HttpIntegration.3")]
public class ProveedorIndexVacioHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ProveedorIndexVacioHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task SinProveedores_MuestraElEstadoVacioConElAlta()
    {
        await _factory.SeedTestUserAsync();
        var respuesta = await _factory.CreateAuthenticatedClient().GetAsync("/Proveedor");
        var html = await respuesta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("Todavía no cargaste proveedores", html);
        Assert.Contains("data-proveedor-modal-action=\"open\" data-proveedor-modal=\"create\"", html);
        Assert.Matches(@">\s*0\s+proveedores\b", html);
        Assert.DoesNotContain("data-proveedor-error-carga", html);
        Assert.DoesNotContain("No pudimos cargar los proveedores", html);
    }
}
