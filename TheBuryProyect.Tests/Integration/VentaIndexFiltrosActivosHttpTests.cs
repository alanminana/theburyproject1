using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Venta/Index sobre la vista Razor real (SQLite en memoria): los filtros rápidos muestran lo mismo que las pestañas que
/// reemplazan, y todo filtro aplicado se ve y se puede quitar, tenga o no un control en la pantalla. Con el formato del listado de
/// Clientes: el conteo siempre a la vista y una «×» (erp-listado__quitar) por cada filtro aplicado.
/// </summary>
[Collection("HttpIntegration.3")]
public class VentaIndexFiltrosActivosHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private static int _counter = 62000;
    private readonly CustomWebApplicationFactory _factory;

    public VentaIndexFiltrosActivosHttpTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SinFiltros_MuestraTodasYNoOfreceQuitar()
    {
        var seed = await SeedAsync();
        var html = await GetIndexAsync("/Venta/Index");

        Assert.Equal(seed.TotalVentas, Filas(html));
        Assert.DoesNotContain("Quitar filtros", html);
        Assert.DoesNotContain("class=\"erp-listado__quitar\"", html);
        Assert.Matches("aria-current=\"true\">\\s*Todas <span[^>]*>3</span>", html);
        // El conteo siempre a la vista, aunque no haya filtros.
        Assert.Matches("id=\"ventas-conteo\" class=\"erp-listado__aplicados erp-listado__conteo\"[^>]*>\\s*<span>\\s*<strong>3</strong> ventas", html);
    }

    [Fact]
    public async Task FiltroRapidoPorConfirmar_MuestraSoloLasVentasSinConfirmar_SinCambiarLosConteos()
    {
        var seed = await SeedAsync();
        var html = await GetIndexAsync("/Venta/Index?Vista=PorConfirmar");

        Assert.Equal(2, Filas(html));
        Assert.Contains(seed.NumeroCotizacion1, html);
        Assert.Contains(seed.NumeroCotizacion2, html);
        Assert.Matches("aria-current=\"true\">\\s*Por confirmar <span[^>]*>2</span>", html);
        Assert.Matches("Todas <span[^>]*>3</span>", html);
        // No es una búsqueda: no hay nada que quitar. El conteo dice qué se cuenta.
        Assert.DoesNotContain("Quitar filtros", html);
        Assert.DoesNotContain("class=\"erp-listado__quitar\"", html);
        Assert.Matches("<strong>2</strong> ventas por confirmar", html);
    }

    [Theory]
    [InlineData("Buscar={0}")]
    [InlineData("Numero={0}")]
    public async Task Busqueda_DiceQueBuscaYLaConservaAlCambiarDeFiltroRapido(string consulta)
    {
        var seed = await SeedAsync();
        consulta = string.Format(consulta, seed.NumeroCotizacion1);
        var html = await GetIndexAsync($"/Venta/Index?{consulta}");

        Assert.Equal(1, Filas(html));
        Assert.DoesNotContain(seed.NumeroCotizacion2, html);
        Assert.Matches("<strong>1</strong> venta\\b", html);
        Assert.Contains($"aria-label=\"Quitar la búsqueda «{seed.NumeroCotizacion1}»\">", WebUtility.HtmlDecode(html));
        Assert.Contains($"value=\"{seed.NumeroCotizacion1}\"", html);
        Assert.Contains($"href=\"/Venta?{consulta}&amp;Vista=PorConfirmar\"", html);
    }

    [Fact]
    public async Task FiltrosSinControlEnLaPantalla_TambienSeVenYSePuedenQuitar()
    {
        var seed = await SeedAsync();

        var porCliente = await GetIndexAsync($"/Venta/Index?ClienteId={seed.ClienteId}");
        Assert.Matches("<strong>3</strong> ventas", porCliente);
        Assert.Matches("aria-label=\"Quitar el filtro de cliente\">\\s*Cliente: [^<]*FILTROS-ACTIVOS", porCliente);
        Assert.Contains($"name=\"ClienteId\" value=\"{seed.ClienteId}\"", porCliente);

        var porEnvio = WebUtility.HtmlDecode(await GetIndexAsync("/Venta/Index?EstadoEnvio=Entregado"));
        Assert.Contains("0 ventas", porEnvio);
        Assert.Matches("aria-label=\"Quitar el filtro de envío\">\\s*Envío: Entregado", porEnvio);
        Assert.Contains("Quitar filtros", porEnvio);
    }

    [Fact]
    public async Task QuitarFiltros_VuelveAlListadoCompletoEnElMismoFiltroRapido()
    {
        var seed = await SeedAsync();
        var filtrado = await GetIndexAsync($"/Venta/Index?Vista=PorConfirmar&Buscar={seed.NumeroCotizacion1}");
        // La «×» de la búsqueda quita solo la búsqueda: el filtro rápido elegido queda.
        var href = WebUtility.HtmlDecode(Regex.Match(filtrado, "<a class=\"erp-listado__quitar\" href=\"([^\"]*)\" aria-label=\"Quitar la b").Groups[1].Value);
        Assert.Equal("/Venta?Vista=PorConfirmar", href);

        var limpio = await GetIndexAsync(href);
        Assert.Equal(2, Filas(limpio));
        Assert.DoesNotContain("Quitar filtros", limpio);
        Assert.DoesNotContain("class=\"erp-listado__quitar\"", limpio);
    }

    [Fact]
    public async Task SinResultados_ExplicaPorQueYOfreceQuitarLosFiltros()
    {
        await SeedAsync();

        var buscando = await GetIndexAsync("/Venta/Index?Buscar=NO-EXISTE-ZZZ");
        Assert.Contains("No encontramos ventas con esa búsqueda", WebUtility.HtmlDecode(buscando));
        Assert.Contains("Quitar filtros", buscando);

        var porEntregar = await GetIndexAsync("/Venta/Index?Vista=PorEntregar");
        Assert.Contains("No hay entregas pendientes", porEntregar);
        Assert.DoesNotContain("Quitar filtros", porEntregar);
        Assert.Contains("id=\"form-envios-mes\"", porEntregar);
    }

    [Fact]
    public async Task Parcial_DevuelveSoloLosResultados()
    {
        var seed = await SeedAsync();
        var html = await GetIndexAsync($"/Venta/Index?Buscar={seed.NumeroCotizacion1}&parcial=true");

        Assert.StartsWith("<div id=\"ventas-resultados\"", html.TrimStart());
        Assert.Equal(1, Filas(html));
        Assert.DoesNotContain("<html", html);
        // Los enlaces de la región llevan a la pantalla completa.
        Assert.DoesNotContain("parcial", html);
    }

    /// <summary>
    /// erp-tabla-columnas.js mira si la marca está: si saliera en todas, una columna oculta por el usuario reaparecería al recargar.
    /// </summary>
    [Fact]
    public async Task PanelDeColumnas_MarcaComoFijasSoloLasQueNoSePuedenOcultar()
    {
        await SeedAsync();
        var html = await GetIndexAsync("/Venta/Index");

        var items = Regex.Matches(html, "<li class=\"erp-columnas__item\" data-col=\"([^\"]+)\"[^>]*>");
        Assert.True(items.Count > 4);
        Assert.Equal(["numero", "cliente", "estado", "total"],
            items.Where(m => m.Value.Contains("data-protegida")).Select(m => m.Groups[1].Value));
        // Este listado no reemplaza resultados al ordenar: sus encabezados son enlaces comunes.
        Assert.DoesNotContain("data-resultados-link", html);
    }

    private static int Filas(string html) => Regex.Matches(html, "class=\"erp-listado__numero\"").Count;

    private async Task<string> GetIndexAsync(string url)
    {
        var client = _factory.CreateAuthenticatedClient();
        var response = await client.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();
        if (response.StatusCode != HttpStatusCode.OK)
        {
            Assert.Fail($"Status {response.StatusCode} para {url}. Body:\n{body}");
        }
        return body;
    }

    private async Task<SeedResult> SeedAsync()
    {
        await _factory.SeedTestUserAsync();
        var suffix = Interlocked.Increment(ref _counter);

        using var scope = _factory.Services.CreateScope();
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var context = await contextFactory.CreateDbContextAsync();

        // Cada prueba arranca con un conjunto conocido: se limpian las ventas de pruebas anteriores
        // de esta clase (la base es en memoria y exclusiva de este fixture).
        context.Ventas.RemoveRange(await context.Ventas.IgnoreQueryFilters().ToListAsync());
        await context.SaveChangesAsync();

        var cliente = new Cliente
        {
            Nombre = $"ClienteFiltros{suffix}",
            Apellido = "FILTROS-ACTIVOS",
            NumeroDocumento = $"43{suffix}",
            Telefono = "1111-4444",
            Domicilio = "Calle Filtros 123"
        };
        context.Clientes.Add(cliente);
        await context.SaveChangesAsync();

        var fecha = new DateTime(2026, 10, 1, 10, 0, 0, DateTimeKind.Utc);
        Venta Nueva(string numero, EstadoVenta estado) => new()
        {
            ClienteId = cliente.Id,
            Numero = numero,
            FechaVenta = fecha,
            Estado = estado,
            TipoPago = TipoPago.Efectivo,
            Subtotal = 100m,
            IVA = 21m,
            Total = 121m,
            EstadoAutorizacion = EstadoAutorizacionVenta.NoRequiere
        };

        var num1 = $"VFA-{suffix}-A";
        var num2 = $"VFA-{suffix}-B";
        context.Ventas.AddRange(
            Nueva(num1, EstadoVenta.Cotizacion),
            Nueva(num2, EstadoVenta.Presupuesto),
            Nueva($"VFA-{suffix}-C", EstadoVenta.Confirmada));
        await context.SaveChangesAsync();

        return new SeedResult(cliente.Id, num1, num2, 3);
    }

    private sealed record SeedResult(int ClienteId, string NumeroCotizacion1, string NumeroCotizacion2, int TotalVentas);
}
