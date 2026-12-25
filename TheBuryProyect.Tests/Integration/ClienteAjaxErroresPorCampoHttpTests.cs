using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// DEF-002 del requerimiento maestro (2026-12-25): el alta y la edición del drawer de clientes (CreateAjax, EditAjax)
/// devuelven los errores por campo, con la misma forma que Proveedor: <c>errors = { "Campo": [mensajes] }</c> y la clave
/// <c>""</c> para los generales. Se conservan <c>success</c> y, al guardar, <c>id</c> y <c>nombre</c>.
/// Por el pipeline HTTP real (antiforgery + autorización + binding + servicio).
/// </summary>
[Collection("HttpIntegration.4")]
public class ClienteAjaxErroresPorCampoHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static int _counter = 95000;
    private readonly CustomWebApplicationFactory _factory;

    public ClienteAjaxErroresPorCampoHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync() => await _factory.SeedTestUserAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static string NuevoDni() => (40_000_000 + Interlocked.Increment(ref _counter)).ToString();

    private async Task<AppDbContext> NuevoContextoAsync()
    {
        var scope = _factory.Services.CreateScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        return await factory.CreateDbContextAsync();
    }

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var login = await client.GetAsync("/Identity/Account/Login");
        var match = Regex.Match(await login.Content.ReadAsStringAsync(), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "Sin token antiforgery.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static Dictionary<string, string> FormAlta(string dni) => new()
    {
        ["TipoDocumento"] = "DNI",
        ["NumeroDocumento"] = dni,
        ["Apellido"] = "Pérez",
        ["Nombre"] = "Juan",
        ["Domicilio"] = "Calle Falsa 123",
        ["CondicionIva"] = "ConsumidorFinal",
    };

    private async Task<JsonElement> PostAsync(string url, Dictionary<string, string> campos)
    {
        var client = _factory.CreateAuthenticatedClient();
        campos["__RequestVerificationToken"] = await TokenAsync(client);
        var resp = await client.PostAsync(url, new FormUrlEncodedContent(campos));
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        return JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    private static string[] Mensajes(JsonElement errors, string campo)
    {
        Assert.Equal(JsonValueKind.Object, errors.ValueKind);
        Assert.True(errors.TryGetProperty(campo, out var lista), $"Falta la clave \"{campo}\" en errors: {errors}");
        Assert.Equal(JsonValueKind.Array, lista.ValueKind);
        return lista.EnumerateArray().Select(m => m.GetString()!).ToArray();
    }

    private async Task<(int Id, string Dni)> SembrarClienteAsync()
    {
        var dni = NuevoDni();
        await using var ctx = await NuevoContextoAsync();
        var cliente = new Cliente
        {
            Nombre = "Editable", Apellido = "Errores", NumeroDocumento = dni, TipoDocumento = "DNI",
            NivelRiesgo = NivelRiesgoCredito.AprobadoTotal, Domicilio = "Calle 1"
        };
        ctx.Clientes.Add(cliente);
        await ctx.SaveChangesAsync();
        return (cliente.Id, dni);
    }

    private async Task<Dictionary<string, string>> FormEdicionAsync(int id, string dni)
    {
        await using var ctx = await NuevoContextoAsync();
        var rowVersion = await ctx.Clientes.AsNoTracking().Where(x => x.Id == id).Select(x => x.RowVersion).SingleAsync();
        return new Dictionary<string, string>
        {
            ["Id"] = id.ToString(),
            ["RowVersion"] = Convert.ToBase64String(rowVersion),
            ["TipoDocumento"] = "DNI",
            ["NumeroDocumento"] = dni,
            ["Apellido"] = "Errores",
            ["Nombre"] = "Editable",
            ["Domicilio"] = "Calle 1",
            ["CondicionIva"] = "ConsumidorFinal",
            ["NivelRiesgo"] = ((int)NivelRiesgoCredito.AprobadoTotal).ToString(),
        };
    }

    [Fact]
    public async Task CreateAjax_ConCamposInvalidos_DevuelveLosErroresPorCampoConElNombreDelCampo()
    {
        var form = FormAlta(NuevoDni());
        form.Remove("Apellido");
        form.Remove("Domicilio");

        var json = await PostAsync("/Cliente/CreateAjax", form);

        Assert.False(json.GetProperty("success").GetBoolean());
        var errors = json.GetProperty("errors");
        Assert.Contains("El apellido es requerido", Mensajes(errors, "Apellido"));
        Assert.Contains("El domicilio es requerido", Mensajes(errors, "Domicilio"));
        Assert.False(errors.TryGetProperty("Nombre", out _), "Un campo válido no debe aparecer en errors.");
    }

    [Fact]
    public async Task CreateAjax_DocumentoRepetido_DevuelveElErrorDelServicioEnLaClaveGeneral()
    {
        var dni = NuevoDni();
        var alta = await PostAsync("/Cliente/CreateAjax", FormAlta(dni));
        Assert.True(alta.GetProperty("success").GetBoolean(), alta.ToString());
        Assert.True(alta.GetProperty("id").GetInt32() > 0);
        // La clave se conserva (su valor depende de cómo la base calcula el nombre completo).
        Assert.True(alta.TryGetProperty("nombre", out _), alta.ToString());

        var repetida = await PostAsync("/Cliente/CreateAjax", FormAlta(dni));

        Assert.False(repetida.GetProperty("success").GetBoolean());
        Assert.Equal(new[] { "Ya existe un cliente con ese tipo y número de documento." }, Mensajes(repetida.GetProperty("errors"), ""));
    }

    [Fact]
    public async Task EditAjax_ConCampoInvalido_DevuelveLosErroresPorCampoYNoGuarda()
    {
        var (id, dni) = await SembrarClienteAsync();
        var form = await FormEdicionAsync(id, dni);
        form["Apellido"] = "";

        var json = await PostAsync("/Cliente/EditAjax", form);

        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Contains("El apellido es requerido", Mensajes(json.GetProperty("errors"), "Apellido"));
        await using var ctx = await NuevoContextoAsync();
        Assert.Equal("Errores", (await ctx.Clientes.AsNoTracking().SingleAsync(c => c.Id == id)).Apellido);
    }

    [Fact]
    public async Task EditAjax_Valido_ConservaSuccessIdYNombre()
    {
        var (id, dni) = await SembrarClienteAsync();
        var form = await FormEdicionAsync(id, dni);
        form["Telefono"] = "1144556677";

        var json = await PostAsync("/Cliente/EditAjax", form);

        Assert.True(json.GetProperty("success").GetBoolean(), json.ToString());
        Assert.Equal(id, json.GetProperty("id").GetInt32());
        Assert.True(json.TryGetProperty("nombre", out _), json.ToString());
    }
}
