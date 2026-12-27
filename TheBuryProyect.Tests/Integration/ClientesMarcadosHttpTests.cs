using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Planillas;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Clientes marcados en el listado, por HTTP real (datos sintéticos): desactivar y reactivar cambian solo a los que cambian, dar de
/// baja sigue la regla de la baja de a uno (H-24: no con créditos vigentes) y dice a quiénes no y por qué, y exportar trae solo a los
/// marcados, activos o no. Cada acción exige lo mismo que su versión de a uno, y la lista de marcados se valida en el servidor.
/// </summary>
[Collection("HttpIntegration")]
public class ClientesMarcadosHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static int _seq;
    private readonly CustomWebApplicationFactory _factory;

    public ClientesMarcadosHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    // El usuario de prueba (SuperAdmin) tiene que existir en la base: sin él no tiene permisos.
    public Task InitializeAsync() => _factory.SeedTestUserAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<Cliente> ClienteAsync(string apellido, bool activo = true)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cliente = new Cliente
        {
            TipoDocumento = "DNI",
            NumeroDocumento = (36_000_000 + Interlocked.Increment(ref _seq)).ToString(),
            Apellido = apellido, Nombre = "Ana",
            Domicilio = "Calle 1 100", Localidad = "Ciudad", Telefono = "02226 401234",
            CondicionIva = CondicionIvaCliente.ConsumidorFinal,
            Activo = activo,
        };
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();
        return cliente;
    }

    private static string Unico(string prefijo) => prefijo + Interlocked.Increment(ref _seq).ToString("D4");

    private async Task<Cliente> LeerAsync(int id)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Clientes.AsNoTracking().IgnoreQueryFilters()
            .SingleAsync(c => c.Id == id);
    }

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var respuesta = await client.GetAsync("/Cliente");
        var html = await respuesta.Content.ReadAsStringAsync();
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"", RegexOptions.CultureInvariant);
        Assert.True(match.Success, $"No se encontró el token antiforgery en /Cliente: {(int)respuesta.StatusCode} {respuesta.Headers.Location} {html[..Math.Min(html.Length, 400)]}");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string url, params (string Clave, string Valor)[] campos)
    {
        var datos = new List<KeyValuePair<string, string>> { new("__RequestVerificationToken", await TokenAsync(client)) };
        datos.AddRange(campos.Select(c => new KeyValuePair<string, string>(c.Clave, c.Valor)));
        return await client.PostAsync(url, new FormUrlEncodedContent(datos));
    }

    /// <summary>Sigue la redirección y devuelve la página (con los avisos de TempData), con el texto decodificado.</summary>
    private static async Task<string> DestinoAsync(HttpClient client, HttpResponseMessage respuesta, string esperado)
    {
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(esperado, respuesta.Headers.Location!.OriginalString);
        return WebUtility.HtmlDecode(await (await client.GetAsync(respuesta.Headers.Location)).Content.ReadAsStringAsync());
    }

    private static bool Denegado(HttpResponseMessage r) =>
        r.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized
        || ((int)r.StatusCode is >= 300 and < 400
            && (r.Headers.Location?.ToString().Contains("AccessDenied", StringComparison.OrdinalIgnoreCase) ?? false));

    [Fact]
    public async Task DesactivarYReactivar_CambiaSoloALosQueCambian_YVuelveAlListadoComoEstaba()
    {
        var activo1 = await ClienteAsync(Unico("Marcqa"));
        var activo2 = await ClienteAsync(Unico("Marcqa"));
        var inactivo = await ClienteAsync(Unico("Marcqa"), activo: false);
        using var client = _factory.CreateAuthenticatedClient();
        const string vuelta = "/Cliente?Estado=todos&PageNumber=2";

        var desactivar = await PostAsync(client, "/Cliente/CambiarActividadMarcados",
            ("ids", $"{activo1.Id},{activo2.Id},{inactivo.Id}"), ("activo", "false"), ("returnUrl", vuelta));
        var pagina = await DestinoAsync(client, desactivar, vuelta);
        Assert.Contains("Se desactivaron 2 clientes. Otro ya estaba inactivo o lo dieron de baja.", pagina);
        Assert.False((await LeerAsync(activo1.Id)).Activo);
        Assert.False((await LeerAsync(activo2.Id)).Activo);
        Assert.False((await LeerAsync(inactivo.Id)).Activo);

        var reactivar = await PostAsync(client, "/Cliente/CambiarActividadMarcados",
            ("ids", $"{activo1.Id}"), ("activo", "true"), ("returnUrl", vuelta));
        Assert.Contains("Se reactivó 1 cliente.", await DestinoAsync(client, reactivar, vuelta));
        Assert.True((await LeerAsync(activo1.Id)).Activo);
        Assert.False((await LeerAsync(activo2.Id)).Activo);

        // Lo que ya estaba así no cambia y se dice.
        var otraVez = await PostAsync(client, "/Cliente/CambiarActividadMarcados",
            ("ids", $"{activo1.Id}"), ("activo", "true"), ("returnUrl", vuelta));
        Assert.Contains("No cambió nada: el cliente marcado ya estaba activo o lo dieron de baja.", await DestinoAsync(client, otraVez, vuelta));
    }

    [Theory]
    [InlineData("", "No hay nada marcado.")]
    [InlineData(" , ", "No hay nada marcado.")]
    [InlineData("{0},abc", "La lista de marcados no es válida: volvé a marcarlos.")]
    [InlineData("{0},0", "La lista de marcados no es válida: volvé a marcarlos.")]
    [InlineData("{0},-4", "La lista de marcados no es válida: volvé a marcarlos.")]
    [InlineData("{0},1.5", "La lista de marcados no es válida: volvé a marcarlos.")]
    public async Task UnaListaDeMarcadosNoValida_NoCambiaNada_YLoDice(string ids, string mensaje)
    {
        var cliente = await ClienteAsync(Unico("Marcqa"));
        using var client = _factory.CreateAuthenticatedClient();

        var respuesta = await PostAsync(client, "/Cliente/CambiarActividadMarcados",
            ("ids", string.Format(System.Globalization.CultureInfo.InvariantCulture, ids, cliente.Id)), ("activo", "false"), ("returnUrl", "/Cliente"));

        Assert.Contains(mensaje, await DestinoAsync(client, respuesta, "/Cliente"));
        Assert.True((await LeerAsync(cliente.Id)).Activo);
    }

    [Fact]
    public async Task UnClienteMarcadoDosVeces_CuentaUnaSola()
    {
        var cliente = await ClienteAsync(Unico("Marcqa"));
        using var client = _factory.CreateAuthenticatedClient();

        var respuesta = await PostAsync(client, "/Cliente/CambiarActividadMarcados",
            ("ids", $"{cliente.Id}, {cliente.Id}"), ("activo", "false"), ("returnUrl", "/Cliente"));

        Assert.Contains("Se desactivó 1 cliente.", await DestinoAsync(client, respuesta, "/Cliente"));
        Assert.False((await LeerAsync(cliente.Id)).Activo);
    }

    [Fact]
    public async Task MasDeQuinientosMarcados_NoCambiaNada_YPideHacerloPorPartes()
    {
        var cliente = await ClienteAsync(Unico("Marcqa"));
        using var client = _factory.CreateAuthenticatedClient();
        var ids = string.Join(",", Enumerable.Range(1_000_000, 500).Append(cliente.Id));

        var respuesta = await PostAsync(client, "/Cliente/EliminarMarcados", ("ids", ids), ("returnUrl", "/Cliente"));

        Assert.Contains("Hay 501 marcados y se pueden procesar hasta 500 de una vez", await DestinoAsync(client, respuesta, "/Cliente"));
        Assert.False((await LeerAsync(cliente.Id)).IsDeleted);
    }

    [Fact]
    public async Task DarDeBaja_BajaALosQuePuede_YDiceAQuienesNoYPorQue()
    {
        var libre1 = await ClienteAsync(Unico("Bajaqa"));
        var conCredito = await ClienteAsync(Unico("Bajaqa"));
        var libre2 = await ClienteAsync(Unico("Bajaqa"), activo: false);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Creditos.Add(new Credito
            {
                ClienteId = conCredito.Id, Numero = Unico("CRE-MARC-"), Estado = EstadoCredito.Activo, SaldoPendiente = 1000m,
            });
            await db.SaveChangesAsync();
        }
        using var client = _factory.CreateAuthenticatedClient();

        var respuesta = await PostAsync(client, "/Cliente/EliminarMarcados",
            ("ids", $"{libre1.Id},{conCredito.Id},{libre2.Id}"), ("returnUrl", "/Cliente"));
        var pagina = await DestinoAsync(client, respuesta, "/Cliente");

        Assert.Contains("Se dieron de baja 2 clientes.", pagina);
        Assert.Contains($"No se dio de baja a {conCredito.Apellido}, Ana (tiene 1 crédito(s) vigente(s) o con deuda pendiente", pagina);
        Assert.Contains("Antes hay que finalizar o cancelar sus créditos y cuotas pendientes.", pagina);
        Assert.True((await LeerAsync(libre1.Id)).IsDeleted);
        Assert.True((await LeerAsync(libre2.Id)).IsDeleted);
        Assert.False((await LeerAsync(conCredito.Id)).IsDeleted);

        // Repetirlo no da de baja dos veces: los ya dados de baja se cuentan aparte.
        var otraVez = await PostAsync(client, "/Cliente/EliminarMarcados", ("ids", $"{libre1.Id}"), ("returnUrl", "/Cliente"));
        Assert.Contains("Uno ya no estaba (dado de baja antes).", await DestinoAsync(client, otraVez, "/Cliente"));
    }

    [Fact]
    public async Task CadaAccion_ExigeLoMismoQueDeAUno()
    {
        var cliente = await ClienteAsync(Unico("Permqa"));
        await _factory.SeedUserWithPlanillasBajarAsync();        // ver y exportar
        await _factory.SeedUserWithPlanillasSinImportarAsync();  // ver y editar
        await _factory.SeedUserWithPlanillasAltasAsync();        // ver, crear y eliminar, sin ser Administrador

        using (var exporta = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasBajarUserId))
        {
            Assert.True(Denegado(await PostAsync(exporta, "/Cliente/CambiarActividadMarcados", ("ids", $"{cliente.Id}"), ("activo", "false"))));
            Assert.True(Denegado(await PostAsync(exporta, "/Cliente/EliminarMarcados", ("ids", $"{cliente.Id}"))));
        }
        using (var edita = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasSinImportarUserId))
        {
            Assert.True(Denegado(await PostAsync(edita, "/Planillas/ExportarMarcados?entidad=Cliente&formato=Csv", ("ids", $"{cliente.Id}"))));
            Assert.True(Denegado(await PostAsync(edita, "/Cliente/EliminarMarcados", ("ids", $"{cliente.Id}"))));
        }
        using (var elimina = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasUserId))
        {
            // clientes.delete sin el rol Administrador o SuperAdmin: la baja de clientes está reservada a esos roles.
            Assert.True(Denegado(await PostAsync(elimina, "/Cliente/EliminarMarcados", ("ids", $"{cliente.Id}"))));
        }

        var despues = await LeerAsync(cliente.Id);
        Assert.True(despues.Activo);
        Assert.False(despues.IsDeleted);
    }

    [Fact]
    public async Task ElListado_OfreceMarcarYSoloLasAccionesQuePuede()
    {
        await ClienteAsync(Unico("Vistaqa"));
        await _factory.SeedUserWithClienteSoloLecturaAsync();
        await _factory.SeedUserWithPlanillasBajarAsync();

        using var admin = _factory.CreateAuthenticatedClient();
        var todo = await (await admin.GetAsync("/Cliente")).Content.ReadAsStringAsync();
        Assert.Contains("data-cliente-marca", todo);
        Assert.Contains("data-cliente-marcados-accion=\"desactivar\"", todo);
        Assert.Contains("data-cliente-marcados-accion=\"baja\"", todo);
        Assert.Contains("formaction=\"/Planillas/ExportarMarcados?entidad=Cliente&amp;formato=Csv\"", todo);

        using var exporta = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasBajarUserId);
        var soloExportar = await (await exporta.GetAsync("/Cliente")).Content.ReadAsStringAsync();
        Assert.Contains("data-cliente-marca", soloExportar);
        Assert.Contains("/Planillas/ExportarMarcados", soloExportar);
        Assert.DoesNotContain("data-cliente-marcados-accion", soloExportar);

        // Sin ninguna acción para los marcados, no hay casillas.
        using var lector = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ClienteSoloLecturaUserId);
        var soloVer = await (await lector.GetAsync("/Cliente")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("data-cliente-marca", soloVer);
        Assert.DoesNotContain("cliente-marcados-form", soloVer);
    }

    [Fact]
    public async Task Exportar_TraeSoloALosMarcados_ActivosOInactivos()
    {
        var activo = await ClienteAsync(Unico("Expoqa"));
        var inactivo = await ClienteAsync(Unico("Expoqa"), activo: false);
        var sinMarcar = await ClienteAsync(Unico("Expoqa"));
        var dadoDeBaja = await ClienteAsync(Unico("Expoqa"));
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var baja = await db.Clientes.SingleAsync(c => c.Id == dadoDeBaja.Id);
            baja.IsDeleted = true;
            await db.SaveChangesAsync();
        }
        var ids = $"{activo.Id},{inactivo.Id},{dadoDeBaja.Id}";

        // Con permiso para modificar por planilla: la planilla para volver a subir.
        using var admin = _factory.CreateAuthenticatedClient();
        var planilla = await PostAsync(admin, "/Planillas/ExportarMarcados?entidad=Cliente&formato=Csv", ("ids", ids));
        Assert.Equal(HttpStatusCode.OK, planilla.StatusCode);
        Assert.StartsWith("clientes-planilla", planilla.Content.Headers.ContentDisposition!.FileNameStar ?? planilla.Content.Headers.ContentDisposition.FileName);
        var csv = Encoding.UTF8.GetString(await planilla.Content.ReadAsByteArrayAsync());
        Assert.Contains(activo.Apellido, csv);
        Assert.Contains(inactivo.Apellido, csv);
        Assert.DoesNotContain(sinMarcar.Apellido, csv);
        Assert.DoesNotContain(dadoDeBaja.Apellido, csv);

        var excel = await PostAsync(admin, "/Planillas/ExportarMarcados?entidad=Cliente&formato=Excel", ("ids", ids));
        Assert.Equal(EscritorPlanilla.TipoExcel, excel.Content.Headers.ContentType!.MediaType);

        // Solo con exportar: la lista para consultar, con los mismos marcados.
        await _factory.SeedUserWithPlanillasBajarAsync();
        using var exporta = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasBajarUserId);
        var lista = await PostAsync(exporta, "/Planillas/ExportarMarcados?entidad=Cliente&formato=Csv", ("ids", ids));
        Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
        Assert.StartsWith("clientes-lista", lista.Content.Headers.ContentDisposition!.FileNameStar ?? lista.Content.Headers.ContentDisposition.FileName);
        var csvLista = Encoding.UTF8.GetString(await lista.Content.ReadAsByteArrayAsync());
        Assert.Contains(activo.Apellido, csvLista);
        Assert.Contains(inactivo.Apellido, csvLista);
        Assert.DoesNotContain(sinMarcar.Apellido, csvLista);

        // Si ninguno sigue en el ERP, no baja un archivo vacío.
        var nada = await PostAsync(admin, "/Planillas/ExportarMarcados?entidad=Cliente&formato=Csv", ("ids", $"{dadoDeBaja.Id}"));
        Assert.Contains("Ninguno de los clientes marcados sigue en el ERP", await DestinoAsync(admin, nada, "/Cliente"));
    }
}
