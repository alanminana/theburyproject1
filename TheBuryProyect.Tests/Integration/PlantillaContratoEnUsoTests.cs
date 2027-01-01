using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.Tests.Infrastructure;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Plantilla configurada = contrato impreso: solo la plantilla en uso llega al motor documental, sea cual sea el cambio que la puso en uso.
/// </summary>
public class PlantillaContratoEnUsoTests : DocumentoTestBase
{
    private static readonly DateOnly Hoy = RelojComercial.Sistema.HoyComercial;

    private PlantillaContratoCreditoService Servicio(int diasDesdeHoy = 0)
        => new(Context, NullLogger<PlantillaContratoCreditoService>.Instance, new RelojComercialFake(Hoy.AddDays(diasDesdeHoy)));

    private static PlantillaContratoCreditoViewModel Nueva(string nombre, int desdeHoy, bool activa = true, int? hastaHoy = null) => new()
    {
        Nombre = nombre, Activa = activa, NombreVendedor = $"Empresa {nombre}", DomicilioVendedor = $"Calle {nombre}", CiudadFirma = "Córdoba",
        Jurisdiccion = "Córdoba", TextoContrato = $"CONTRATO {nombre}", TextoPagare = $"PAGARE {nombre}",
        VigenteDesde = Hoy.AddDays(desdeHoy).ToDateTime(TimeOnly.MinValue), VigenteHasta = hastaHoy is int d ? Hoy.AddDays(d).ToDateTime(TimeOnly.MinValue) : null
    };

    /// <summary>Lo que imprime el motor: texto vigente de contrato y pagaré, versión del contrato y nombre de la empresa.</summary>
    private async Task<(string Contrato, string Pagare, int Version, string Empresa)> ImpresoAsync()
    {
        Context.ChangeTracker.Clear();
        async Task<(string Texto, int Version)> TextoAsync(string codigo)
        {
            var plantilla = await PlantillaAsync(codigo);
            return (await Context.PlantillasDocumentoVersion.Where(v => v.PlantillaDocumentoId == plantilla.Id && v.Numero == plantilla.VersionActual)
                .Select(v => v.Contenido).SingleAsync(), plantilla.VersionActual);
        }
        var contrato = await TextoAsync(DocumentoSeeder.CodContratoEstandar);
        return (contrato.Texto, (await TextoAsync(DocumentoSeeder.CodPagareEstandar)).Texto, contrato.Version,
            (await Context.EmpresasConfiguracion.AsNoTracking().SingleAsync()).Nombre);
    }

    [Theory]
    [InlineData("programada", 30, null)]
    [InlineData("vencida", -60, -30)]
    [InlineData("que pierde el desempate", -10, null)]
    public async Task GuardarUnaActivaQueNoEstaEnUso_NoCambiaElImpreso(string caso, int desde, int? hasta)
    {
        await SembrarConfiguracionInicialAsync();
        var antes = await ImpresoAsync();

        await Servicio().GuardarEnListadoAsync(Nueva(caso, desde, hastaHoy: hasta));

        Assert.Equal(antes, await ImpresoAsync());
        var listado = await Servicio().ObtenerListadoAsync();
        Assert.Equal("Plantilla base", listado.Plantillas.Single(p => p.Id == listado.EnUsoId).Nombre);
        Assert.Equal(ImpresoPlantillaContrato.Coincide, listado.Impreso);
    }

    [Fact]
    public async Task ActivarODesactivar_LlevaAlImpresoLaQuePasaAUsarse()
    {
        await SembrarConfiguracionInicialAsync();
        var original = await ImpresoAsync();
        var otra = await Servicio().GuardarEnListadoAsync(Nueva("otra", 0, activa: false));
        Assert.Equal(original, await ImpresoAsync());

        Assert.True((await Servicio().CambiarActivaAsync(otra.Id))!.Activa);
        // El texto es el de la que pasa a usarse; la empresa no cambia: es la única fuente del vendedor (B-8).
        Assert.Equal(("CONTRATO otra", "PAGARE otra", original.Version + 1, original.Empresa), await ImpresoAsync());
        Assert.Equal(original.Empresa, (await Context.PlantillasContratoCredito.AsNoTracking().SingleAsync(p => p.Id == otra.Id)).NombreVendedor);

        Assert.False((await Servicio().CambiarActivaAsync(otra.Id))!.Activa);
        var vuelta = await ImpresoAsync();
        Assert.Equal((original.Contrato, original.Pagare, original.Empresa), (vuelta.Contrato, vuelta.Pagare, vuelta.Empresa));
        Assert.Null(await Servicio().CambiarActivaAsync(99999));
    }

    [Fact]
    public async Task CambiarUnaQueNoEstaEnUso_NoPisaLoEditadoEnDocumentos()
    {
        await SembrarConfiguracionInicialAsync();
        var ajena = await Servicio().GuardarEnListadoAsync(Nueva("ajena", 30));
        await EditarContratoEnDocumentosAsync("TEXTO EDITADO EN DOCUMENTOS");
        var editado = await ImpresoAsync();

        await Servicio().CambiarActivaAsync(ajena.Id);
        ajena.TextoContrato = "otro texto";
        await Servicio().GuardarEnListadoAsync(ajena);

        Assert.Equal(editado, await ImpresoAsync());
        Assert.Equal(ImpresoPlantillaContrato.Difiere, (await Servicio().ObtenerListadoAsync()).Impreso);
    }

    [Fact]
    public async Task ProgramadaQueLlegaASuFecha_SeAnunciaComoDistintaDelImpreso_YSeAplicaUnaSolaVez()
    {
        await SembrarConfiguracionInicialAsync();
        var empresa = (await ImpresoAsync()).Empresa;
        var programada = await Servicio().GuardarEnListadoAsync(Nueva("de mañana", 1));
        Assert.Null(await Servicio().AplicarAlImpresoAsync()); // hoy no hay nada que aplicar

        var listado = await Servicio(diasDesdeHoy: 1).ObtenerListadoAsync();
        Assert.Equal((programada.Id, ImpresoPlantillaContrato.Difiere), (listado.EnUsoId, listado.Impreso));

        Assert.Equal("de mañana", await Servicio(diasDesdeHoy: 1).AplicarAlImpresoAsync());
        var impreso = await ImpresoAsync();
        Assert.Equal(("CONTRATO de mañana", empresa), (impreso.Contrato, impreso.Empresa));
        Assert.Equal(ImpresoPlantillaContrato.Coincide, (await Servicio(diasDesdeHoy: 1).ObtenerListadoAsync()).Impreso);
        Assert.Null(await Servicio(diasDesdeHoy: 1).AplicarAlImpresoAsync());
        Assert.Equal(impreso, await ImpresoAsync());
    }

    [Fact]
    public async Task FormularioUnico_AbreLaQueEstaEnUso_YSoloReemplazaALasDemasSiRigeHoy()
    {
        await SembrarConfiguracionInicialAsync();
        await Servicio().GuardarEnListadoAsync(Nueva("programada", 30));
        Assert.Equal("Plantilla base", (await Servicio().ObtenerParaEdicionAsync()).Nombre);

        // Con fecha futura no apaga a la vigente: hoy se tienen que poder seguir generando contratos.
        await Servicio().GuardarAsync(Nueva("futura", 5));
        Assert.Equal(3, (await Servicio().ObtenerListadoAsync()).Plantillas.Count(p => p.Activa));

        var vigente = await Servicio().GuardarAsync(Nueva("vigente", 0));
        var listado = await Servicio().ObtenerListadoAsync();
        Assert.Equal(vigente.Id, Assert.Single(listado.Plantillas, p => p.Activa).Id);
        Assert.Equal((vigente.Id, ImpresoPlantillaContrato.Coincide), (listado.EnUsoId, listado.Impreso));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public async Task ElTextoSeGuardaConElMismoInterior_YReguardarloNoCreaVersiones(string salto)
    {
        await SembrarConfiguracionInicialAsync();
        var modelo = await Servicio().ObtenerParaEdicionAsync();
        string Con(string salto) => string.Join(salto, "", "PRIMERA  (dos espacios)", "\tcon tabulación ", "", "última", "");
        modelo.TextoContrato = Con(salto);

        var guardada = await Servicio().GuardarEnListadoAsync(modelo);

        var impreso = await ImpresoAsync();
        Assert.Equal(("PRIMERA  (dos espacios)\n\tcon tabulación \n\núltima", 2), (impreso.Contrato, impreso.Version));
        Assert.Equal(impreso.Contrato, guardada.TextoContrato);
        foreach (var otro in new[] { "\n", "\r\n" })
        {
            guardada.TextoContrato = Con(otro);
            await Servicio().GuardarEnListadoAsync(guardada);
        }
        Assert.Equal(impreso, await ImpresoAsync());
    }

    [Fact]
    public async Task ImpresoConPlantillasPropiasDeDocumentos_SeInforma_YNoSePisa()
    {
        await SembrarConfiguracionInicialAsync();
        await EditarContratoEnDocumentosAsync("NO TOCAR");
        var estandar = await PlantillaAsync(DocumentoSeeder.CodContratoEstandar);
        Context.PlantillasDocumento.Add(new PlantillaDocumento
        {
            Codigo = "CONTRATO_VENTA_CREDITO", Nombre = "Contrato propio", TipoDocumentoId = estandar.TipoDocumentoId, VigenteDesde = estandar.VigenteDesde, VersionActual = 1
        });
        await Context.SaveChangesAsync();
        await CrearReglaAsync("Contrato propio", EventosDocumentales.ContratoCreditoSolicitado, null, await PlantillaAsync("CONTRATO_VENTA_CREDITO"));
        var antes = await ImpresoAsync();

        Assert.Equal(ImpresoPlantillaContrato.OtraPlantilla, (await Servicio().ObtenerListadoAsync()).Impreso);
        Assert.Null(await Servicio().AplicarAlImpresoAsync());
        Assert.Equal(antes, await ImpresoAsync());

        // Sin reglas para el evento, el contrato se imprime directamente desde la plantilla.
        await DesactivarReglasSembradasAsync(EventosDocumentales.ContratoCreditoSolicitado);
        Assert.Equal(ImpresoPlantillaContrato.Coincide, (await Servicio().ObtenerListadoAsync()).Impreso);
    }

    private async Task EditarContratoEnDocumentosAsync(string texto)
    {
        var plantilla = await PlantillaAsync(DocumentoSeeder.CodContratoEstandar);
        (await Context.PlantillasDocumentoVersion.SingleAsync(v => v.PlantillaDocumentoId == plantilla.Id && v.Numero == plantilla.VersionActual)).Contenido = texto;
        await Context.SaveChangesAsync();
    }
}

/// <summary>«Plantillas de contrato»: lo que anuncia el cartel, a quién se le ofrece «Aplicar al impreso» y quién puede ejecutarlo.</summary>
[Collection("HttpIntegration")]
public class PlantillaContratoListadoHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string RevisarDatos = "Revisá los campos marcados.";
    private const string Aplicar = "action=\"/PlantillaContratoCredito/AplicarAlImpreso\"";
    private readonly CustomWebApplicationFactory _factory;

    public PlantillaContratoListadoHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task ElCartelDiceSiElImpresoCoincide_YSoloQuienConfiguraPuedeAplicarlo()
    {
        await SembrarAsync();
        using var edita = _factory.CreateClientWithUserId(await UsuarioAsync("configuracion.view", "configuracion.update"));
        using var editaDocumentos = _factory.CreateClientWithUserId(await UsuarioAsync("configuracion.view", "documentos.view", "documentos.managetemplates"));
        using var consulta = _factory.CreateClientWithUserId(await UsuarioAsync("configuracion.view"));

        var html = await HtmlAsync(edita);
        Assert.Contains("pl-banner is-ok", html);
        Assert.Contains("«En uso HTTP» es la plantilla en uso", html);
        Assert.Contains("Activa, sin uso", html);
        Assert.Contains("Programada", html);
        Assert.DoesNotContain(Aplicar, html);

        await ConContextoAsync(c => c.PlantillasDocumentoVersion.ExecuteUpdateAsync(s => s.SetProperty(v => v.Contenido, "TEXTO DISTINTO")));
        html = await HtmlAsync(edita);
        Assert.Contains("pl-banner is-warn", html);
        Assert.Contains(Aplicar, html);
        html = await HtmlAsync(consulta);
        Assert.Contains("pl-banner is-warn", html);
        Assert.DoesNotContain(Aplicar, html);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(consulta, "AplicarAlImpreso")).StatusCode);
        Assert.Contains("pl-banner is-warn", await HtmlAsync(edita));

        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(edita, "AplicarAlImpreso")).StatusCode);
        html = await HtmlAsync(edita);
        Assert.Contains("pl-banner is-ok", html);
        Assert.Contains("Los contratos nuevos se imprimen con la plantilla \"En uso HTTP\".", html);

        await ConContextoAsync(c => c.PlantillasDocumento.Where(p => p.Codigo == DocumentoSeeder.CodContratoEstandar)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Codigo, "CONTRATO_VENTA_CREDITO")));
        html = await HtmlAsync(editaDocumentos);
        Assert.Contains("pl-banner is-info", html);
        Assert.Contains("class=\"pl-banner-link\" href=\"/DocumentosConfig/Plantillas\"", html);
        html = await HtmlAsync(edita);
        Assert.Contains("pl-banner is-info", html);
        Assert.DoesNotContain("pl-banner-link", html);
        Assert.DoesNotContain(Aplicar, html);
    }

    [Fact]
    public async Task Alta_IgnoraElIdEnviado_YEditarOActivarUnaInexistenteNoHaceNada()
    {
        await SembrarAsync();
        using var edita = _factory.CreateClientWithUserId(await UsuarioAsync("configuracion.view", "configuracion.update"));
        var (id, cantidad) = await ConContextoAsync(async c => (await c.PlantillasContratoCredito.MinAsync(p => p.Id), await c.PlantillasContratoCredito.CountAsync()));
        (string, string)[] Campos(int conId) =>
        [
            ("Id", $"{conId}"), ("Nombre", "Enviada"), ("Activa", "false"), ("NombreVendedor", "V"), ("DomicilioVendedor", "D"), ("CiudadFirma", "C"), ("Jurisdiccion", "J"),
            ("TextoContrato", "contrato"), ("TextoPagare", "pagaré"), ("VigenteDesde", "2026-01-01"), ("InteresMoraDiarioPorcentaje", "0")
        ];

        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(edita, "Create", Campos(id))).StatusCode);
        Assert.Equal(cantidad + 1, await ConContextoAsync(c => c.PlantillasContratoCredito.CountAsync()));
        Assert.NotEqual("Enviada", await ConContextoAsync(c => c.PlantillasContratoCredito.Where(p => p.Id == id).Select(p => p.Nombre).SingleAsync()));

        foreach (var (accion, campos) in new[] { ("Edit/99999", Campos(99999)), ("ToggleActiva/99999", []) })
        {
            Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(edita, accion, campos)).StatusCode);
            Assert.Contains("Plantilla no encontrada.", await HtmlAsync(edita));
        }
        Assert.Equal(cantidad + 1, await ConContextoAsync(c => c.PlantillasContratoCredito.CountAsync()));
    }

    /// <summary>B-8: el vendedor se muestra como está en «Datos de la empresa», de solo lectura, y lo que llegue en el envío no se guarda.</summary>
    [Fact]
    public async Task ElFormulario_MuestraElVendedorDeLaEmpresaDeSoloLectura_YLoEnviadoNoSeGuarda()
    {
        await SembrarAsync();
        using var edita = _factory.CreateClientWithUserId(await UsuarioAsync("configuracion.view", "configuracion.update"));
        using var editaDocumentos = _factory.CreateClientWithUserId(
            await UsuarioAsync("configuracion.view", "configuracion.update", "documentos.view", "documentos.managetemplates"));
        var empresa = await ConContextoAsync(c => c.EmpresasConfiguracion.AsNoTracking().OrderBy(e => e.Id).FirstAsync());
        static string Campo(string html, string id) => Regex.Match(html, $"<input[^>]*id=\"{id}\"[^>]*>").Value;

        foreach (var pantalla in new[] { "/PlantillaContratoCredito/Create", "/ConfiguracionContratoCredito" })
        {
            var html = WebUtility.HtmlDecode(await edita.GetStringAsync(pantalla));
            foreach (var id in PlantillaContratoCreditoViewModel.CamposDelVendedor)
            {
                var campo = Campo(html, id);
                Assert.Contains("readonly", campo);
                Assert.DoesNotContain("data-val", campo); // nada que validar en el navegador: no se escribe acá
            }
            Assert.Contains($"value=\"{empresa.Nombre}\"", Campo(html, "NombreVendedor"));
            Assert.Contains($"value=\"{empresa.Domicilio}\"", Campo(html, "DomicilioVendedor"));
            Assert.Contains("Salen de Datos de la empresa y acá no se cambian.", html);
            // Sin el permiso de Datos de la empresa no hay enlace (la guía de ayuda de la página sí nombra el botón).
            Assert.DoesNotContain(">Cambiarlos en Datos de la empresa</a>", html);
            Assert.Contains("Los cambia quien tenga permiso para administrar los documentos.", html);
            Assert.Contains("<a class=\"erp-enlace\" href=\"/DocumentosConfig/Empresa\">Cambiarlos en Datos de la empresa</a>",
                WebUtility.HtmlDecode(await editaDocumentos.GetStringAsync(pantalla)));
        }

        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(edita, "Create",
            ("Id", "0"), ("Nombre", "Formulario HTTP"), ("Activa", "false"), ("NombreVendedor", "Lo del formulario"), ("DomicilioVendedor", "Otra calle"),
            ("DniVendedor", "123"), ("CuitVendedor", "1"), ("CiudadFirma", ""), ("Jurisdiccion", ""), ("TextoContrato", "contrato"), ("TextoPagare", "pagaré"),
            ("VigenteDesde", "2026-01-01"), ("InteresMoraDiarioPorcentaje", "0"))).StatusCode);

        var creada = await ConContextoAsync(c => c.PlantillasContratoCredito.AsNoTracking().SingleAsync(p => p.Nombre == "Formulario HTTP"));
        Assert.Equal((empresa.Nombre, empresa.Domicilio, empresa.Dni, empresa.Cuit, empresa.Ciudad, empresa.Jurisdiccion),
            (creada.NombreVendedor, creada.DomicilioVendedor, creada.DniVendedor, creada.CuitVendedor, creada.CiudadFirma, creada.Jurisdiccion));
        Assert.Equal(empresa.Nombre, await ConContextoAsync(c => c.EmpresasConfiguracion.AsNoTracking().OrderBy(e => e.Id).Select(e => e.Nombre).FirstAsync()));
    }

    [Fact]
    public async Task SiOtraPersonaEstaGuardando_AvisaSinPerderLoEscrito()
    {
        await SembrarAsync();
        var id = await ConContextoAsync(c => c.PlantillasContratoCredito.MinAsync(p => p.Id));
        using var ocupada = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<IPlantillaContratoCreditoService, Ocupada>()));
        using var edita = ocupada.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        edita.DefaultRequestHeaders.Add(TestAuthHandler.UserIdHeader, await UsuarioAsync("configuracion.view", "configuracion.update"));

        foreach (var (accion, conId) in new[] { ("Create", 0), ($"Edit/{id}", id) })
        {
            var respuesta = await PostAsync(edita, accion,
                ("Id", $"{conId}"), ("Nombre", "Lo que escribí"), ("Activa", "true"), ("NombreVendedor", "V"), ("DomicilioVendedor", "D"), ("CiudadFirma", "C"),
                ("Jurisdiccion", "J"), ("TextoContrato", "contrato sin guardar"), ("TextoPagare", "pagaré"), ("VigenteDesde", "2026-01-01"), ("InteresMoraDiarioPorcentaje", "0"));
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
            Assert.Contains(Ocupada.Aviso, html);
            Assert.Contains("contrato sin guardar", html);
            Assert.DoesNotContain(RevisarDatos, html); // los datos están bien: alcanza con el motivo
        }

        var conDatoMal = await PostAsync(edita, $"Edit/{id}", ("Id", $"{id}"), ("Nombre", ""));
        Assert.Contains(RevisarDatos, WebUtility.HtmlDecode(await conDatoMal.Content.ReadAsStringAsync()));

        // «Plantilla de contrato de venta» también muestra el motivo (antes lo tapaba con un «No se pudo guardar» genérico).
        var desdeConfiguracion = await PostEnAsync(edita, "/ConfiguracionContratoCredito",
            ("Id", $"{id}"), ("Nombre", "Lo que escribí"), ("Activa", "true"), ("TextoContrato", "contrato sin guardar"), ("TextoPagare", "pagaré"),
            ("VigenteDesde", "2026-01-01"), ("InteresMoraDiarioPorcentaje", "0"));
        Assert.Equal(HttpStatusCode.OK, desdeConfiguracion.StatusCode);
        var htmlConfiguracion = WebUtility.HtmlDecode(await desdeConfiguracion.Content.ReadAsStringAsync());
        Assert.Contains(Ocupada.Aviso, htmlConfiguracion);
        Assert.Contains("contrato sin guardar", htmlConfiguracion);
        Assert.DoesNotContain("No se pudo guardar la plantilla", htmlConfiguracion);

        foreach (var accion in new[] { $"ToggleActiva/{id}", "AplicarAlImpreso" })
        {
            Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(edita, accion)).StatusCode);
            Assert.Contains(Ocupada.Aviso, await HtmlAsync(edita));
        }
    }

    /// <summary>Lee como el servicio real y, al escribir, encuentra las plantillas reservadas por otra persona hasta agotar la espera.</summary>
    private sealed class Ocupada(AppDbContext context)
        : PlantillaContratoCreditoService(context, NullLogger<PlantillaContratoCreditoService>.Instance), IPlantillaContratoCreditoService
    {
        public const string Aviso = "Otra persona está guardando";
        private static DocumentoException Error() => new(DocumentoErrores.Operacion, Aviso);

        Task<PlantillaContratoCreditoViewModel> IPlantillaContratoCreditoService.GuardarAsync(PlantillaContratoCreditoViewModel model) => throw Error();
        Task<PlantillaContratoCreditoViewModel> IPlantillaContratoCreditoService.GuardarEnListadoAsync(PlantillaContratoCreditoViewModel model) => throw Error();
        Task<PlantillaContratoCreditoViewModel?> IPlantillaContratoCreditoService.CambiarActivaAsync(int id) => throw Error();
        Task<string?> IPlantillaContratoCreditoService.AplicarAlImpresoAsync() => throw Error();
    }

    private async Task SembrarAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await RolesPermisosSeeder.SeedAsync(context, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
        if (await context.PlantillasContratoCredito.AnyAsync(p => p.Nombre == "En uso HTTP"))
            return;

        PlantillaContratoCredito Nueva(string nombre, int dias) => new()
        {
            Nombre = nombre, Activa = true, NombreVendedor = "Vendedor", DomicilioVendedor = "Calle 1", CiudadFirma = "Ciudad", Jurisdiccion = "Jurisdicción",
            TextoContrato = $"contrato {nombre}", TextoPagare = $"pagaré {nombre}", VigenteDesde = RelojComercial.Sistema.InicioDiaComercial.AddDays(dias)
        };
        await context.PlantillasContratoCredito.ExecuteDeleteAsync();
        context.PlantillasContratoCredito.AddRange(Nueva("En uso HTTP", -1), Nueva("Anterior HTTP", -20), Nueva("Programada HTTP", 20));
        await context.SaveChangesAsync();
        await DocumentoSeeder.EnsureAsync(context, NullLogger.Instance);
    }

    private async Task<string> UsuarioAsync(params string[] permisos)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sufijo = Guid.NewGuid().ToString("N")[..10];
        var rol = new IdentityRole($"Plantillas_{sufijo}");
        Assert.True((await scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>().CreateAsync(rol)).Succeeded);
        foreach (var permiso in permisos)
        {
            var partes = permiso.Split('.');
            var accion = await context.AccionesModulo.SingleAsync(a => a.Modulo.Clave == partes[0] && a.Clave == partes[1]);
            context.RolPermisos.Add(new RolPermiso { RoleId = rol.Id, ModuloId = accion.ModuloId, AccionId = accion.Id, ClaimValue = permiso, RowVersion = new byte[8] });
        }
        await context.SaveChangesAsync();

        var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var usuario = new ApplicationUser { UserName = $"pl_{sufijo}", Email = $"pl_{sufijo}@test.com", EmailConfirmed = true, Activo = true };
        Assert.True((await usuarios.CreateAsync(usuario, "Test123!")).Succeeded);
        Assert.True((await usuarios.AddToRoleAsync(usuario, rol.Name!)).Succeeded);
        return usuario.Id;
    }

    private static async Task<string> HtmlAsync(HttpClient client) => WebUtility.HtmlDecode(await client.GetStringAsync("/PlantillaContratoCredito"));

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string accion, params (string Nombre, string Valor)[] campos)
        => PostEnAsync(client, $"/PlantillaContratoCredito/{accion}", campos);

    private static async Task<HttpResponseMessage> PostEnAsync(HttpClient client, string ruta, params (string Nombre, string Valor)[] campos)
    {
        var token = Regex.Match(await client.GetStringAsync("/PlantillaContratoCredito"), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        return await client.PostAsync(ruta, new FormUrlEncodedContent(
            campos.Append(("__RequestVerificationToken", token)).Select(c => new KeyValuePair<string, string>(c.Item1, c.Item2))));
    }

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = _factory.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
