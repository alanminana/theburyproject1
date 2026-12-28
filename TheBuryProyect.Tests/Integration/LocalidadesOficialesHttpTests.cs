using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Planillas;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Q-44 por HTTP real (datos sintéticos): el buscador de localidades, la corrección automática de clientes con la lista oficial
/// (vista previa, aplicar una vez, sin tocar otros datos ni la fecha de actualización, conflicto si el cliente cambió) y la
/// descarga a pedido. Clase propia: la lista sembrada cambiaría lo que ven las demás pruebas de Calidad de datos.
/// </summary>
[Collection("HttpIntegration.1")]
public class LocalidadesOficialesHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private static int _seq;
    private readonly CustomWebApplicationFactory _factory;

    public LocalidadesOficialesHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Sugerencia(string Nombre, string Provincia, string? Departamento);

    private async Task SembrarListaAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await CatalogoGeograficoPrueba.SembrarAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private async Task<T> LeerAsync<T>(Func<AppDbContext, Task<T>> consulta)
    {
        using var scope = _factory.Services.CreateScope();
        return await consulta(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private async Task CambiarAsync(Func<AppDbContext, Task> cambio)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await cambio(db);
        await db.SaveChangesAsync();
    }

    private static readonly DateTime FechaDatos = new(2025, 3, 10, 12, 0, 0, DateTimeKind.Utc);

    private async Task<Cliente> ClienteAsync(string apellido, string? localidad, string? provincia)
    {
        var cliente = new Cliente
        {
            TipoDocumento = "DNI",
            NumeroDocumento = (34_000_000 + Interlocked.Increment(ref _seq)).ToString(),
            Apellido = apellido, Nombre = "Ana",
            Domicilio = "Belgrano 742", Localidad = localidad, Provincia = provincia, Telefono = "02226 401234",
            CondicionIva = CondicionIvaCliente.ConsumidorFinal,
            FechaUltimaActualizacionDatos = FechaDatos,
            Activo = true,
        };
        await CambiarAsync(db => { db.Clientes.Add(cliente); return Task.CompletedTask; });
        return cliente;
    }

    /// <summary>El token de un formulario de Calidad de datos que el usuario ve: el listado o, sin acciones ahí, la corrección con planilla.</summary>
    private static async Task<string> TokenAsync(HttpClient client)
    {
        foreach (var ruta in new[] { "/CalidadDatos/Index?Entidad=Cliente", "/CalidadDatos/Corregir?Entidad=Cliente" })
        {
            var html = await (await client.GetAsync(ruta)).Content.ReadAsStringAsync();
            var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"", RegexOptions.CultureInvariant);
            if (match.Success)
                return WebUtility.HtmlDecode(match.Groups[1].Value);
        }
        Assert.Fail("No se encontró el token antiforgery.");
        return string.Empty;
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string ruta, string? token = null) =>
        await client.PostAsync(ruta, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token ?? await TokenAsync(client),
        }));

    private static int LoteDe(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        var match = Regex.Match(respuesta.Headers.Location!.OriginalString, @"/CalidadDatos/Correccion/(\d+)$");
        Assert.True(match.Success, $"No llevó a la vista previa: {respuesta.Headers.Location}");
        return int.Parse(match.Groups[1].Value);
    }

    private static async Task<string> PaginaAsync(HttpClient client, string ruta) =>
        WebUtility.HtmlDecode(await (await client.GetAsync(ruta)).Content.ReadAsStringAsync());

    // ---- Buscador ------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Buscar_SinSesion_NoResponde()
    {
        using var client = _factory.CreateAuthenticatedClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.AnonimoHeader, "1");

        var respuesta = await client.GetAsync("/api/localidades/buscar?q=lanus");

        Assert.True(respuesta.StatusCode == HttpStatusCode.Unauthorized
            || (respuesta.StatusCode == HttpStatusCode.Redirect && respuesta.Headers.Location!.OriginalString.Contains("/Identity/Account/Login")),
            $"Respondió {(int)respuesta.StatusCode}");
    }

    [Fact]
    public async Task Buscar_SugiereLaListaOficial_FiltraPorProvincia_YLimitaLaCantidad()
    {
        await SembrarListaAsync();
        await _factory.SeedUserWithCalidadVerAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadVerUserId);

        var respuesta = await client.GetAsync("/api/localidades/buscar?q=lan&provincia=Buenos%20Aires");
        var lanus = await respuesta.Content.ReadFromJsonAsync<List<Sugerencia>>();

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.False(respuesta.Headers.Contains("X-Lista-Oficial"));
        Assert.Equal(["Lanús Este", "Lanús Oeste"], lanus!.Select(s => s.Nombre).ToArray());
        Assert.All(lanus!, s => Assert.Equal(("Buenos Aires", "Lanús"), (s.Provincia, s.Departamento)));

        var palermo = await client.GetFromJsonAsync<List<Sugerencia>>("/api/localidades/buscar?q=palermo&provincia=CABA");
        Assert.Equal("Ciudad Autónoma de Buenos Aires", Assert.Single(palermo!).Provincia);

        Assert.Single((await client.GetFromJsonAsync<List<Sugerencia>>("/api/localidades/buscar?q=an&take=1"))!);
        Assert.True((await client.GetFromJsonAsync<List<Sugerencia>>("/api/localidades/buscar?q=an&take=500"))!.Count <= 20);
        Assert.Empty((await client.GetFromJsonAsync<List<Sugerencia>>("/api/localidades/buscar?q=l"))!);
        Assert.Empty((await client.GetFromJsonAsync<List<Sugerencia>>($"/api/localidades/buscar?q={new string('a', 101)}"))!);
    }

    [Fact]
    public async Task Buscar_SinLaListaDescargada_LoAvisaYNoSugiere()
    {
        await CambiarAsync(async db =>
        {
            await db.LocalidadesOficiales.ExecuteDeleteAsync();
            (await db.CatalogoGeograficoEstado.SingleAsync()).Revision = null;
        });
        await _factory.SeedUserWithCalidadVerAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadVerUserId);

        var respuesta = await client.GetAsync("/api/localidades/buscar?q=lanus");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("sin-descargar", Assert.Single(respuesta.Headers.GetValues("X-Lista-Oficial")));
        Assert.Empty((await respuesta.Content.ReadFromJsonAsync<List<Sugerencia>>())!);
    }

    // ---- Corrección automática ----------------------------------------------------------------------------------------

    [Fact]
    public async Task Corregir_ArmaUnaVistaPrevia_YAplicarCambiaSoloLocalidadYProvincia()
    {
        await SembrarListaAsync();
        await _factory.SeedUserWithCalidadCorregirAsync();
        var escritura = await ClienteAsync("Locqa Escritura", "SAN MIGUEL DEL MONTE", "Buenos Aires");
        var caba = await ClienteAsync("Locqa Caba", "Palermo", "CABA");
        var sinProvincia = await ClienteAsync("Locqa Sinprov", "LOBOS", null);
        var partido = await ClienteAsync("Locqa Partido", "MONTE", "Buenos Aires");
        var bien = await ClienteAsync("Locqa Bien", "San Miguel del Monte", "Buenos Aires");
        var otraProvincia = await ClienteAsync("Locqa Otraprov", "Lanús Este", "Capital Federal");
        var antes = await LeerAsync(db => db.Clientes.AsNoTracking().SingleAsync(c => c.Id == escritura.Id));
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);

        var listado = await PaginaAsync(client, "/CalidadDatos/Index?Entidad=Cliente");
        Assert.Contains("Lista oficial de localidades: 14", listado);
        Assert.Contains("Corregir localidades con la lista oficial", listado);
        Assert.Contains("action=\"/CalidadDatos/CorregirLocalidades\"", listado);

        var lote = LoteDe(await PostAsync(client, "/CalidadDatos/CorregirLocalidades"));

        var previa = await PaginaAsync(client, $"/CalidadDatos/Correccion/{lote}");
        Assert.Contains("Revisá los cambios antes de aplicarlos", previa);
        Assert.Contains("corrección automática con la lista oficial de localidades", previa);
        Assert.Contains("Volver a Calidad de datos", previa);
        Assert.Contains("SAN MIGUEL DEL MONTE", previa);
        Assert.Contains("para revisar a mano", previa);
        Assert.Contains("Escriben un partido o departamento en lugar de la localidad", previa);
        // Recibe el nombre oficial de su provincia, pero la localidad sigue para revisar: cuenta entre las de revisar a mano.
        Assert.Contains("Quedan 2 clientes para revisar a mano", previa);
        Assert.Contains("La localidad figura en otra provincia", previa);
        Assert.DoesNotContain("Volver a las planillas", previa);
        Assert.Equal("SAN MIGUEL DEL MONTE", await LeerAsync(db => db.Clientes.Where(c => c.Id == escritura.Id).Select(c => c.Localidad).SingleAsync()));
        var registrado = await LeerAsync(db => db.ImportacionLotes.Include(l => l.Items).SingleAsync(l => l.Id == lote));
        Assert.Equal("localidades-oficiales", registrado.SistemaOrigen);
        Assert.Contains(registrado.Items, i => i.EntidadId == escritura.Id);
        Assert.DoesNotContain(registrado.Items, i => i.EntidadId == partido.Id || i.EntidadId == bien.Id);

        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, $"/CalidadDatos/Aplicar/{lote}")).StatusCode);

        var clientes = await LeerAsync(db => db.Clientes.AsNoTracking().Where(c => c.Apellido.StartsWith("Locqa")).ToDictionaryAsync(c => c.Id));
        Assert.Equal(("San Miguel del Monte", "Buenos Aires"), (clientes[escritura.Id].Localidad, clientes[escritura.Id].Provincia));
        Assert.Equal(("Palermo", "Ciudad Autónoma de Buenos Aires"), (clientes[caba.Id].Localidad, clientes[caba.Id].Provincia));
        Assert.Equal(("Lobos", "Buenos Aires"), (clientes[sinProvincia.Id].Localidad, clientes[sinProvincia.Id].Provincia));
        Assert.Equal(("MONTE", "Buenos Aires"), (clientes[partido.Id].Localidad, clientes[partido.Id].Provincia));
        Assert.Equal(("San Miguel del Monte", "Buenos Aires"), (clientes[bien.Id].Localidad, clientes[bien.Id].Provincia));
        Assert.Equal(("Lanús Este", "Ciudad Autónoma de Buenos Aires"), (clientes[otraProvincia.Id].Localidad, clientes[otraProvincia.Id].Provincia));

        // Solo cambian localidad y provincia: el aviso de «datos desactualizados» no se apaga por la corrección.
        var despues = clientes[escritura.Id];
        Assert.Equal(FechaDatos, despues.FechaUltimaActualizacionDatos);
        Assert.Equal((antes.Domicilio, antes.Telefono, antes.CondicionIva, antes.Activo, antes.NivelRiesgo),
            (despues.Domicilio, despues.Telefono, despues.CondicionIva, despues.Activo, despues.NivelRiesgo));
        Assert.False(await LeerAsync(db => db.InconsistenciasDatos.AnyAsync(i => i.EntidadTipo == EntidadMaestra.Cliente
            && i.EntidadId == escritura.Id && i.Regla == "CLI-LOC-ESCRITURA" && i.Estado == EstadoInconsistencia.Abierta)));

        var resultado = await PaginaAsync(client, $"/CalidadDatos/Correccion/{lote}");
        Assert.Contains("Resultado de la corrección", resultado);
        Assert.DoesNotContain("action=\"/CalidadDatos/Aplicar/", resultado);
    }

    [Fact]
    public async Task UnClienteQueCambiaEntreLaVistaPreviaYAplicar_NoSePisa()
    {
        await SembrarListaAsync();
        await _factory.SeedUserWithCalidadCorregirAsync();
        var cliente = await ClienteAsync("Locqa Conflicto", "LANUS ESTE", "Buenos Aires");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        var lote = LoteDe(await PostAsync(client, "/CalidadDatos/CorregirLocalidades"));

        await CambiarAsync(async db => (await db.Clientes.SingleAsync(c => c.Id == cliente.Id)).Localidad = "Remedios de Escalada");
        await PostAsync(client, $"/CalidadDatos/Aplicar/{lote}");

        Assert.Equal("Remedios de Escalada", await LeerAsync(db => db.Clientes.Where(c => c.Id == cliente.Id).Select(c => c.Localidad).SingleAsync()));
        Assert.Contains("Cambió después de preparar la corrección", await PaginaAsync(client, $"/CalidadDatos/Correccion/{lote}"));
    }

    [Fact]
    public async Task DescartarLaCorreccion_VuelveACalidadDeDatos_SinCambiarNada()
    {
        await SembrarListaAsync();
        await _factory.SeedUserWithCalidadCorregirAsync();
        var cliente = await ClienteAsync("Locqa Descartar", "LOBOS", "Buenos Aires");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        var lote = LoteDe(await PostAsync(client, "/CalidadDatos/CorregirLocalidades"));

        var respuesta = await PostAsync(client, $"/CalidadDatos/Descartar/{lote}");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Matches(@"^/CalidadDatos(/Index)?\?Entidad=Cliente$", respuesta.Headers.Location!.OriginalString);
        Assert.Contains("Se descartó la corrección: no se cambió ningún dato.", await PaginaAsync(client, respuesta.Headers.Location.OriginalString));
        Assert.Equal("LOBOS", await LeerAsync(db => db.Clientes.Where(c => c.Id == cliente.Id).Select(c => c.Localidad).SingleAsync()));
    }

    [Fact]
    public async Task LaCorreccionAutomatica_AplicaSoloLoSeguro_FirmaSistema_YSinPendientesNoArmaOtra()
    {
        await SembrarListaAsync();
        await _factory.SeedUserWithCalidadCorregirAsync();
        var escritura = await ClienteAsync("Locqa Auto", "SAN MIGUEL DEL MONTE", "Buenos Aires");
        var sinProvincia = await ClienteAsync("Locqa Autosinprov", "LOBOS", null);
        var partido = await ClienteAsync("Locqa Autopartido", "MONTE", "Buenos Aires");
        var ids = new[] { escritura.Id, sinProvincia.Id, partido.Id };
        try
        {
            var lote = await CorregirSolaAsync();

            Assert.NotNull(lote);
            Assert.Equal(EstadoImportacionLote.Aplicado, lote!.Estado);
            Assert.Equal(PlanillaService.UsuarioCorreccionAutomatica, lote.Usuario);
            Assert.Equal(PlanillaService.OrigenCorreccionLocalidades, lote.SistemaOrigen);
            var clientes = await LeerAsync(db => db.Clientes.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id));
            Assert.Equal(("San Miguel del Monte", "Buenos Aires"), (clientes[escritura.Id].Localidad, clientes[escritura.Id].Provincia));
            Assert.Equal(("Lobos", "Buenos Aires"), (clientes[sinProvincia.Id].Localidad, clientes[sinProvincia.Id].Provincia));
            // Lo dudoso no se toca: sigue para revisar a mano.
            Assert.Equal(("MONTE", "Buenos Aires"), (clientes[partido.Id].Localidad, clientes[partido.Id].Provincia));
            Assert.Equal(FechaDatos, clientes[escritura.Id].FechaUltimaActualizacionDatos);

            // Sin nada seguro pendiente, la vuelta siguiente no arma otro lote.
            var lotes = await LeerAsync(db => db.ImportacionLotes.CountAsync());
            Assert.Null(await CorregirSolaAsync());
            Assert.Equal(lotes, await LeerAsync(db => db.ImportacionLotes.CountAsync()));

            using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
            Assert.Contains("Última corrección automática:", await PaginaAsync(client, "/CalidadDatos/Index?Entidad=Cliente"));
        }
        finally
        {
            // Los demás casos cuentan los clientes para revisar: este no deja ninguno.
            await CambiarAsync(async db =>
            {
                foreach (var c in await db.Clientes.Where(c => ids.Contains(c.Id)).ToListAsync())
                    c.IsDeleted = true;
            });
        }
    }

    private async Task<ImportacionLote?> CorregirSolaAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PlanillaService>().CorregirLocalidadesAutomaticamenteAsync();
    }

    [Fact]
    public async Task Corregir_SinNadaParaCorregir_VuelveConElAviso_YSinPermisoSeRechaza()
    {
        await SembrarListaAsync();
        await _factory.SeedUserWithCalidadCorregirAsync();
        await _factory.SeedUserWithCalidadVerAsync();
        using var corregir = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        using var ver = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadVerUserId);
        var token = await TokenAsync(corregir);

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(corregir, "/CalidadDatos/CorregirLocalidades", token: "invalido")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(ver, "/CalidadDatos/CorregirLocalidades", token)).StatusCode);
        // El botón (su formulario): el texto también aparece en la sugerencia del aviso de escritura.
        Assert.DoesNotContain("action=\"/CalidadDatos/CorregirLocalidades\"", await PaginaAsync(ver, "/CalidadDatos/Index?Entidad=Cliente"));
    }

    [Fact]
    public async Task Corregir_SinLaListaDescargada_NoArmaNada()
    {
        await CambiarAsync(async db =>
        {
            await db.LocalidadesOficiales.ExecuteDeleteAsync();
            (await db.CatalogoGeograficoEstado.SingleAsync()).Revision = null;
        });
        await _factory.SeedUserWithCalidadCorregirAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        var lotes = await LeerAsync(db => db.ImportacionLotes.CountAsync());

        var listado = await PaginaAsync(client, "/CalidadDatos/Index?Entidad=Cliente");
        Assert.Contains("todavía no se descargó", listado);
        Assert.DoesNotContain("action=\"/CalidadDatos/CorregirLocalidades\"", listado);

        var respuesta = await PostAsync(client, "/CalidadDatos/CorregirLocalidades");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.StartsWith("/CalidadDatos", respuesta.Headers.Location!.OriginalString);
        Assert.Contains("Todavía no se descargó la lista oficial", await PaginaAsync(client, respuesta.Headers.Location.OriginalString));
        // Tampoco la corrección automática: sin la lista no hay contra qué comparar.
        Assert.Null(await CorregirSolaAsync());
        Assert.Equal(lotes, await LeerAsync(db => db.ImportacionLotes.CountAsync()));
    }

    // ---- Descarga a pedido ----------------------------------------------------------------------------------------------

    [Fact]
    public async Task ActualizarLaLista_SinSalidaAInternet_AnotaElErrorYConservaLoAnterior()
    {
        await SembrarListaAsync();
        await _factory.SeedUserWithCalidadRevisarAsync();
        await _factory.SeedUserWithCalidadCorregirAsync();
        using var revisar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadRevisarUserId);
        using var corregir = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        var revision = await LeerAsync(db => db.CatalogoGeograficoEstado.Select(e => e.Revision).SingleAsync());

        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(corregir, "/CalidadDatos/ActualizarLocalidades")).StatusCode);
        var respuesta = await PostAsync(revisar, "/CalidadDatos/ActualizarLocalidades");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("No se pudo conectar con la API Georef.", await PaginaAsync(revisar, respuesta.Headers.Location!.OriginalString));
        var estado = await LeerAsync(db => db.CatalogoGeograficoEstado.AsNoTracking().SingleAsync());
        Assert.Equal(revision, estado.Revision);
        Assert.Equal(ResultadoActualizacionCatalogo.Error, estado.UltimoResultado);
        Assert.Equal(CatalogoGeograficoPrueba.Localidades().Count, await LeerAsync(db => db.LocalidadesOficiales.CountAsync()));
        Assert.Contains("Último intento sin éxito", await PaginaAsync(revisar, "/CalidadDatos/Index?Entidad=Cliente"));
    }
}
