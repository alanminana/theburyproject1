using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Configuración › Datos y documentos › Calidad de datos por HTTP real (datos sintéticos): quién la ve, qué muestra según el
/// permiso de edición, la búsqueda parcial y la revisión integral (permiso propio y antiforgery).
/// </summary>
[Collection("HttpIntegration")]
public class CalidadDatosHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Url = "/CalidadDatos";
    private static int _seq;

    private readonly CustomWebApplicationFactory _factory;

    public CalidadDatosHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    private async Task<Cliente> ClienteAsync(string apellido, bool revalidar = true)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.RevalidacionCalidadSuspendida = !revalidar;
        var cliente = new Cliente
        {
            TipoDocumento = "DNI",
            NumeroDocumento = (32_000_000 + Interlocked.Increment(ref _seq)).ToString(),
            Apellido = apellido, Nombre = "Ana",
            Domicilio = ValoresProvisionales.DomicilioCliente, Localidad = "Ciudad", CodigoArea = "2226", Telefono = "401234",
            CondicionIva = CondicionIvaCliente.ConsumidorFinal,
        };
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();
        return cliente;
    }

    private async Task<int> AbiertasAsync(int clienteId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.InconsistenciasDatos.CountAsync(i =>
            i.EntidadTipo == EntidadMaestra.Cliente && i.EntidadId == clienteId && i.Estado == EstadoInconsistencia.Abierta);
    }

    [Fact]
    public async Task Index_SinPermiso_DevuelveForbidden()
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.NoPermsUserId);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task Index_SoloVer_MuestraQueFalta_SinEnlaceParaCompletarNiRevisionIntegral()
    {
        await _factory.SeedUserWithCalidadVerAsync();
        var cliente = await ClienteAsync("Soloverqa");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadVerUserId);

        var response = await client.GetAsync($"{Url}?Buscar=Soloverqa");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Soloverqa, Ana", html);
        Assert.Contains("Domicilio provisional «SIN DOMICILIO»", html);
        Assert.Contains("Mientras tanto no se puede: facturación, contrato, pagaré y envío.", html);
        Assert.Contains("Tu rol no permite editarlo", html);
        Assert.DoesNotContain($"/Cliente/Edit/{cliente.Id}", html);
        Assert.DoesNotContain("action=\"/CalidadDatos/Revisar\"", html);
        // Qué se revisa se elige en «Más filtros», con la cantidad de cada maestro.
        Assert.Matches(@"<option value=""Cliente"" selected=""selected"">Clientes \(\d", html);
    }

    [Fact]
    public async Task Index_Parcial_DevuelveSoloLaRegionDeResultados()
    {
        await _factory.SeedUserWithCalidadVerAsync();
        await ClienteAsync("Parcialqa");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadVerUserId);

        var html = WebUtility.HtmlDecode(await (await client.GetAsync($"{Url}?Buscar=Parcialqa&parcial=true")).Content.ReadAsStringAsync());

        Assert.StartsWith("<div id=\"calidad-resultados\">", html.TrimStart());
        Assert.DoesNotContain("<html", html);
        Assert.Contains("Parcialqa, Ana", html);
    }

    [Fact]
    public async Task Index_ConEdicion_EnlazaAlFormularioDelCliente_YVuelveALaPantalla()
    {
        await _factory.SeedUserWithCalidadRevisarAsync();
        var cliente = await ClienteAsync("Enlaceqa");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadRevisarUserId);

        var html = WebUtility.HtmlDecode(await (await client.GetAsync($"{Url}?Buscar=Enlaceqa")).Content.ReadAsStringAsync());

        Assert.Contains($"href=\"/Cliente/Edit/{cliente.Id}?returnUrl=%2FCalidadDatos%3FBuscar%3DEnlaceqa\"", html);
        Assert.Contains("Completar los datos de Enlaceqa, Ana", html);
        Assert.Contains("action=\"/CalidadDatos/Revisar\"", html);
        Assert.Contains("Revisar todos los clientes", html);
    }

    [Fact]
    public async Task Revisar_SoloVer_DevuelveForbidden_YNoAbreNada()
    {
        await _factory.SeedUserWithCalidadVerAsync();
        var cliente = await ClienteAsync("Revisarsinpermisoqa", revalidar: false);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadVerUserId);

        var response = await client.PostAsync($"{Url}/Revisar", Formulario(await TokenAsync(client), "Cliente"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await AbiertasAsync(cliente.Id));
    }

    [Fact]
    public async Task Revisar_SinTokenAntiforgery_SeRechaza()
    {
        await _factory.SeedUserWithCalidadRevisarAsync();
        var cliente = await ClienteAsync("Revisarsintokenqa", revalidar: false);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadRevisarUserId);

        var response = await client.PostAsync($"{Url}/Revisar",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["entidad"] = "Cliente" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await AbiertasAsync(cliente.Id));
    }

    [Fact]
    public async Task Revisar_ConPermiso_AbreLoQueFaltaba_YVuelveConElResultado()
    {
        await _factory.SeedUserWithCalidadRevisarAsync();
        var cliente = await ClienteAsync("Revisarqa", revalidar: false);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadRevisarUserId);
        Assert.Equal(0, await AbiertasAsync(cliente.Id));

        var response = await client.PostAsync($"{Url}/Revisar", Formulario(await TokenAsync(client), "Cliente"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/CalidadDatos?Entidad=Cliente", response.Headers.Location?.OriginalString);
        Assert.Equal(1, await AbiertasAsync(cliente.Id));
        var html = WebUtility.HtmlDecode(await (await client.GetAsync(response.Headers.Location!.OriginalString)).Content.ReadAsStringAsync());
        Assert.Matches("Se revisaron [0-9.,]+ clientes?: [0-9.,]+ datos? nuevos? por completar o revisar", html);
    }

    private static FormUrlEncodedContent Formulario(string token, string entidad) => new(new Dictionary<string, string>
    {
        ["__RequestVerificationToken"] = token,
        ["entidad"] = entidad
    });

    private async Task InconsistenciaAbiertaAsync(EntidadMaestra entidad)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.InconsistenciasDatos.Add(new InconsistenciaDato
        {
            EntidadTipo = entidad, EntidadId = 900_000 + Interlocked.Increment(ref _seq), Regla = "qa-aviso", Campo = "Nombre",
            Gravedad = GravedadInconsistencia.Advertencia, Origen = OrigenInconsistencia.Edicion,
            DetectadaEn = DateTime.UtcNow, UltimaRevisionEn = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    // El aviso de un listado es un botón de su barra de acciones (no un cartel sobre el listado) que lleva a Calidad de datos.
    [Theory]
    // Clientes: con las herramientas del listado, en el encabezado de la última columna (rediseño del listado, 2026-12-29).
    [InlineData("/Cliente", EntidadMaestra.Cliente, "erp-listado__herramientas", "")]
    // Proveedores: igual que Clientes desde que su listado sigue ese formato (2026-12-31).
    [InlineData("/Proveedor", EntidadMaestra.Proveedor, "erp-listado__herramientas", "")]
    // Inventario: junto a los filtros rápidos de la lista (rediseño de Catálogo, 2026-12-27; antes, al lado de las pestañas), y con
    // la lista a la que Calidad de datos ofrece volver (S-24).
    [InlineData("/Catalogo", EntidadMaestra.Producto, "inv-results__acciones", "&amp;volverA=%2FCatalogo")]
    public async Task Listado_ElAvisoEsUnBotonDeLaBarraDeAcciones_QueLlevaACalidadDeDatos(string url, EntidadMaestra entidad, string barra, string volver)
    {
        await _factory.SeedUserWithCalidadVerAsync();
        await InconsistenciaAbiertaAsync(entidad);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadVerUserId);

        var html = await client.GetStringAsync(url);

        var aviso = Regex.Match(html, $"<a [^>]*data-calidad-aviso=\"{entidad}\"[^>]*>(.*?)</a>", RegexOptions.Singleline);
        Assert.True(aviso.Success, "El aviso tiene que ser un enlace.");
        Assert.Contains($"href=\"/CalidadDatos?Entidad={entidad}{volver}\"", aviso.Value);
        var etiqueta = Regex.Match(aviso.Value, "aria-label=\"([^\"]+)\"");
        Assert.Matches(@"^\d[\d.]* por completar: ver cuáles$", WebUtility.HtmlDecode(etiqueta.Groups[1].Value));
        Assert.Matches(@"<span>\d[\d.]* por completar</span>", aviso.Groups[1].Value);
        Assert.DoesNotContain("alert-erp-warning", aviso.Value);

        var inicioBarra = html.LastIndexOf(barra, aviso.Index, StringComparison.Ordinal);
        Assert.True(inicioBarra >= 0, "El aviso tiene que estar en la barra de acciones del listado.");
        Assert.DoesNotContain("</div>", html[inicioBarra..aviso.Index]);
    }

    // S-24 (rediseño de Catálogo): llegando desde el aviso de Inventario, «Volver a Inventario» lleva a esa lista con su filtro, y
    // la búsqueda lo conserva. Una dirección de otro sitio o de otro módulo no se ofrece.
    [Theory]
    [InlineData("/Catalogo?tab=productos&searchTerm=TV", true)]
    [InlineData("/Cliente", false)]
    [InlineData("https://ejemplo.com/Catalogo", false)]
    [InlineData("//ejemplo.com/Catalogo", false)]
    // Revisión de la tanda: el navegador normaliza los segmentos «..» y la dirección saldría de Inventario.
    [InlineData("/Catalogo/../Usuario", false)]
    [InlineData("/Catalogo/%2e%2e/Usuario", false)]
    [InlineData("/Catalogo/%2E%2E/Usuario", false)]
    [InlineData("/Catalogo/./Index", false)]
    public async Task Index_ConVolverA_SoloOfreceVolverAInventario(string volverA, bool ofrece)
    {
        await _factory.SeedUserWithCalidadVerAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadVerUserId);

        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"{Url}?volverA={Uri.EscapeDataString(volverA)}"));

        Assert.Equal(ofrece, html.Contains("Volver a Inventario"));
        Assert.Equal(ofrece, html.Contains("name=\"volverA\""));
        if (ofrece)
        {
            Assert.Contains($"href=\"{volverA}\"", html);
            Assert.Contains($"name=\"volverA\" value=\"{volverA}\"", html);
        }
    }

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var html = await (await client.GetAsync(Url)).Content.ReadAsStringAsync();
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"", RegexOptions.CultureInvariant);
        Assert.True(match.Success, "No se encontró el token antiforgery.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }
}
