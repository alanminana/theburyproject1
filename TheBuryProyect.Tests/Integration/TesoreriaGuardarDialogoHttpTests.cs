using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels.Shared;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// S-03 (P-08): «+ Crear otra cuenta» crea una cuenta de pago desde el pago o el adelanto con un POST a Tesoreria/Guardar desde un
/// diálogo. Con <c>X-Requested-With: XMLHttpRequest</c> la respuesta es JSON: <c>{ success: true, id, nombre }</c> o
/// <c>{ success: false, errors: { Campo: [...], "": [...] } }</c> con el mismo mensaje del servicio; sin ese encabezado no cambia nada
/// (redirección o la vista con el error). Los permisos son los de siempre (tesoreria.view en la clase y tesoreria.configure en la
/// acción), y el parcial Tesoreria/_NuevoOrigenDialogo solo se dibuja con los dos. Por el pipeline HTTP real y Razor real.
/// </summary>
[Collection("HttpIntegration")]
public class TesoreriaGuardarDialogoHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string SoloConfigurarUserId = "test-tes-dialogo-solo-configurar-id";
    private const string Parcial = "~/Views/Tesoreria/_NuevoOrigenDialogo.cshtml";
    private static int _seq;
    private readonly CustomWebApplicationFactory _factory;

    public TesoreriaGuardarDialogoHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        await _factory.SeedUserWithTesoreriaSoloVerAsync();
        await _factory.SeedUserWithTesoreriaConfiguradorAsync();
        await SembrarUsuarioAsync(SoloConfigurarUserId, 9611, "tesoreria.configure");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static string NuevoCodigo() => "DLG-" + Interlocked.Increment(ref _seq);

    // ── Guardar desde el diálogo ───────────────────────────────────────────────

    [Fact]
    public async Task ConElEncabezado_CreaLaCuentaActiva_YDevuelveSuIdYSuNombre()
    {
        var codigo = NuevoCodigo();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.TesoreriaConfiguradorUserId);

        var resp = await PostAsync(client, ajax: true,
            ("Nombre", "  Banco Diálogo cuenta corriente  "), ("Tipo", "2"), ("Codigo", codigo.ToLowerInvariant()), ("Activo", "true"));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("application/json", resp.Content.Headers.ContentType?.MediaType);
        var json = await JsonAsync(resp);
        Assert.True(json.GetProperty("success").GetBoolean());
        Assert.Equal("Banco Diálogo cuenta corriente", json.GetProperty("nombre").GetString());

        await using var ctx = await NuevoContextoAsync();
        var origen = await ctx.OrigenesFondos.AsNoTracking().SingleAsync(o => o.Codigo == codigo);
        Assert.Equal(origen.Id, json.GetProperty("id").GetInt32());
        Assert.Equal(("Banco Diálogo cuenta corriente", TipoOrigenFondos.CuentaBancaria, true, 0),
            (origen.Nombre, origen.Tipo, origen.Activo, origen.Orden));
    }

    [Fact]
    public async Task SinElEncabezado_LaRespuestaDeSiempreNoCambia()
    {
        var codigo = NuevoCodigo();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.TesoreriaConfiguradorUserId);

        var crear = await PostAsync(client, ajax: false, ("Nombre", "Caja sin diálogo"), ("Tipo", "1"), ("Codigo", codigo), ("Activo", "true"));
        Assert.Equal(HttpStatusCode.Redirect, crear.StatusCode);
        Assert.Equal("/Tesoreria", crear.Headers.Location?.OriginalString);

        var repetido = await PostAsync(client, ajax: false, ("Nombre", "Repetida"), ("Tipo", "1"), ("Codigo", codigo), ("Activo", "true"));
        Assert.Equal(HttpStatusCode.OK, repetido.StatusCode);
        Assert.Equal("text/html", repetido.Content.Headers.ContentType?.MediaType);
        Assert.Contains($"Ya existe un origen de fondos con el código {codigo}.", WebUtility.HtmlDecode(await repetido.Content.ReadAsStringAsync()));

        await using var ctx = await NuevoContextoAsync();
        Assert.Equal(1, await ctx.OrigenesFondos.CountAsync(o => o.Codigo == codigo));
    }

    public static TheoryData<string, string, string, string, string> Rechazos => new()
    {
        // código, nombre, tipo, campo, mensaje del servicio
        { "", "Sin código", "1", "Codigo", "El código es obligatorio." },
        { "CON ESPACIO", "Con espacio", "1", "Codigo", "El código admite letras, números, guion y guion bajo (hasta 30 caracteres)." },
        { "DLG-SIN-NOMBRE", "   ", "1", "Nombre", "El nombre es obligatorio." },
        { "DLG-NOMBRE-LARGO", new string('n', 101), "1", "Nombre", "El nombre no puede superar los 100 caracteres." },
        // «El tipo de origen no es válido.» no llega por HTTP: un número fuera del enum no se vincula y queda el valor por omisión.
    };

    [Theory]
    [MemberData(nameof(Rechazos))]
    public async Task ConElEncabezado_UnRechazo_LlevaElMismoMensajeDelServicioJuntoASuCampo(
        string codigo, string nombre, string tipo, string campo, string mensaje)
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.TesoreriaConfiguradorUserId);

        var resp = await PostAsync(client, ajax: true, ("Nombre", nombre), ("Tipo", tipo), ("Codigo", codigo), ("Activo", "true"));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = await JsonAsync(resp);
        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal(new Dictionary<string, string[]> { [campo] = [mensaje] }, Errores(json));

        var codigoGuardado = codigo.ToUpperInvariant();
        await using var ctx = await NuevoContextoAsync();
        Assert.False(await ctx.OrigenesFondos.AnyAsync(o => o.Nombre == nombre || (codigoGuardado != "" && o.Codigo == codigoGuardado)));
    }

    [Fact]
    public async Task ConElEncabezado_UnCodigoRepetido_VaJuntoAlCodigo_YLoQueNoEsDeUnCampoVaArriba()
    {
        var codigo = NuevoCodigo();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.TesoreriaConfiguradorUserId);
        Assert.True((await JsonAsync(await PostAsync(client, ajax: true, ("Nombre", "Primera"), ("Tipo", "3"), ("Codigo", codigo), ("Activo", "true"))))
            .GetProperty("success").GetBoolean());

        var repetido = await JsonAsync(await PostAsync(client, ajax: true,
            ("Nombre", "Segunda"), ("Tipo", "3"), ("Codigo", codigo.ToLowerInvariant()), ("Activo", "true")));
        Assert.False(repetido.GetProperty("success").GetBoolean());
        Assert.Equal(new Dictionary<string, string[]> { ["Codigo"] = [$"Ya existe un origen de fondos con el código {codigo}."] }, Errores(repetido));

        // Un origen que no existe (Id inventado): el mensaje del servicio no es de un campo del diálogo, va arriba ("").
        var inexistente = await JsonAsync(await PostAsync(client, ajax: true,
            ("Id", "987654"), ("Nombre", "Fantasma"), ("Tipo", "3"), ("Codigo", NuevoCodigo()), ("Activo", "true")));
        Assert.False(inexistente.GetProperty("success").GetBoolean());
        Assert.Equal(new Dictionary<string, string[]> { [""] = ["El origen de fondos no existe."] }, Errores(inexistente));

        await using var ctx = await NuevoContextoAsync();
        Assert.Equal(1, await ctx.OrigenesFondos.CountAsync(o => o.Codigo == codigo));
        Assert.False(await ctx.OrigenesFondos.AnyAsync(o => o.Nombre == "Segunda" || o.Nombre == "Fantasma"));
    }

    [Theory]
    [InlineData(CustomWebApplicationFactory.TesoreriaSoloVerUserId)] // ve Tesorería, no configura
    [InlineData(SoloConfigurarUserId)]                                // configura, pero sin tesoreria.view no entra al controller
    [InlineData("test-tes-dialogo-sin-permisos-id")]                  // no existe: sin permisos
    public async Task ConElEncabezado_SinLosDosPermisos_403_YNoCreaNada(string userId)
    {
        var codigo = NuevoCodigo();
        using var client = _factory.CreateClientWithUserId(userId);

        var resp = await PostAsync(client, ajax: true, ("Nombre", "No debe crearse"), ("Tipo", "1"), ("Codigo", codigo), ("Activo", "true"));

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        await using var ctx = await NuevoContextoAsync();
        Assert.False(await ctx.OrigenesFondos.AnyAsync(o => o.Codigo == codigo));
    }

    [Fact]
    public async Task ConElEncabezado_SinAntiforgery_SeRechaza_YNoCreaNada()
    {
        var codigo = NuevoCodigo();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.TesoreriaConfiguradorUserId);
        using var req = new HttpRequestMessage(HttpMethod.Post, "/Tesoreria/Guardar")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            { ["Nombre"] = "Sin token", ["Tipo"] = "1", ["Codigo"] = codigo, ["Activo"] = "true" })
        };
        req.Headers.Add("X-Requested-With", "XMLHttpRequest");

        var resp = await client.SendAsync(req);

        Assert.True(resp.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Forbidden, $"Llegó {(int)resp.StatusCode}.");
        await using var ctx = await NuevoContextoAsync();
        Assert.False(await ctx.OrigenesFondos.AnyAsync(o => o.Codigo == codigo));
    }

    // ── El parcial ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task ElParcial_ConVerYConfigurar_DibujaElBotonYElDialogoEnUnaPlantilla()
    {
        var html = await RenderizarAsync(new NuevoOrigenDialogoVista("OrigenFondosId"), Usuario("tesoreria.view", "tesoreria.configure"));

        Assert.Contains("data-tes-nueva-cuenta=\"OrigenFondosId\"", html);
        Assert.Matches(@"<button type=""button"" class=""btn-erp-secondary btn-erp-sm"" data-dialogo-abrir=""tes-nueva-cuenta-OrigenFondosId"">[\s\S]*?Crear otra cuenta\s*</button>", html);
        Assert.Contains("<div role=\"status\" data-tes-nueva-cuenta-aviso></div>", html);

        // El formulario del diálogo va dentro de un <template>: dentro del formulario del pago, el navegador lo descartaría.
        var plantilla = Regex.Match(html, @"<template data-tes-nueva-cuenta-plantilla>([\s\S]*)</template>");
        Assert.True(plantilla.Success, "Falta la plantilla del diálogo.");
        var dialogo = plantilla.Groups[1].Value;
        Assert.Contains("<dialog id=\"tes-nueva-cuenta-OrigenFondosId\" class=\"erp-dialogo erp-legible\" aria-labelledby=\"tes-nueva-cuenta-OrigenFondosId-titulo\">", dialogo);
        Assert.Matches(@"<form action=""/Tesoreria/Guardar"" method=""post"" novalidate", dialogo);
        Assert.Single(Regex.Matches(dialogo, "name=\"__RequestVerificationToken\""));
        Assert.Contains("<input type=\"hidden\" name=\"Activo\" value=\"true\" />", dialogo);
        Assert.DoesNotContain("<form", html[..plantilla.Index]);

        // Nombre, tipo y código a la vista, cada uno con su etiqueta, su lugar para el error y los límites del servicio.
        foreach (var (id, nombre, largo) in new[] { ("nombre", "Nombre", 100), ("codigo", "Codigo", 30) })
        {
            Assert.Contains($"<label for=\"tes-nueva-cuenta-OrigenFondosId-{id}\">", dialogo);
            Assert.Matches($@"<input id=""tes-nueva-cuenta-OrigenFondosId-{id}"" name=""{nombre}"" type=""text"" maxlength=""{largo}"" required", dialogo);
            Assert.Contains($"<p id=\"tes-nueva-cuenta-OrigenFondosId-{id}-error\" class=\"erp-campo__error\"></p>", dialogo);
        }
        Assert.Contains("autofocus", Regex.Match(dialogo, @"<input id=""tes-nueva-cuenta-OrigenFondosId-nombre""[^>]*>").Value);
        Assert.Equal(new[] { "Efectivo", "Cuenta bancaria", "Otro" },
            Regex.Matches(dialogo, @"<input type=""radio""[^>]*name=""Tipo""[^>]*/>\s*([^<]+?)\s*</label>").Select(m => m.Groups[1].Value));
        Assert.Matches(@"name=""Tipo"" value=""3"" checked=""checked""", dialogo); // como el alta de Tesorería: Otro
        Assert.Contains("data-dialogo-cerrar>Cancelar</button>", dialogo);

        Assert.Matches(@"<script src=""/js/tesoreria-nueva-cuenta\.js\?v=[^""]+"" defer></script>", html);
        Assert.DoesNotMatch(@"\son(click|change|submit|input)\s*=|\sstyle=""", html);
    }

    [Fact]
    public async Task ElParcial_EnElEstadoVacio_DiceCrearUnaCuentaYEsLaAccionPrincipal()
    {
        var html = await RenderizarAsync(new NuevoOrigenDialogoVista("OrigenFondosId") { SinCuentas = true, Volver = "/CuentaPorPagar/Pagar?proveedorId=3" },
            Usuario("tesoreria.view", "tesoreria.configure"));

        Assert.Matches(@"<button type=""button"" class=""btn-erp-primary"" data-dialogo-abrir=""tes-nueva-cuenta-OrigenFondosId"">[\s\S]*?Crear una cuenta\s*</button>", html);
        Assert.DoesNotContain("Crear otra cuenta", html);
        // Sin select, al guardar se va a la pantalla por GET: recargar reenviaría un pago rechazado.
        Assert.Contains(@"data-tes-nueva-cuenta-volver=""/CuentaPorPagar/Pagar?proveedorId=3""", html);
    }

    public static TheoryData<string[]> SinLosDos => new()
    {
        Array.Empty<string>(),
        new[] { "tesoreria.view" },
        new[] { "tesoreria.configure" },
        new[] { "cuentasporpagar.pay", "cuentasporpagar.view" },
    };

    [Theory]
    [MemberData(nameof(SinLosDos))]
    public async Task ElParcial_SinVerYConfigurar_NoDibujaNada(string[] permisos)
    {
        var html = await RenderizarAsync(new NuevoOrigenDialogoVista("OrigenFondosId"), Usuario(permisos));

        Assert.Equal(string.Empty, html.Trim());
    }

    [Fact]
    public async Task ElParcial_SinSesion_NoDibujaNada()
    {
        var html = await RenderizarAsync(new NuevoOrigenDialogoVista("OrigenFondosId"), new ClaimsPrincipal(new ClaimsIdentity()));

        Assert.Equal(string.Empty, html.Trim());
    }

    // ── helpers ────────────────────────────────────────────────────────────────

    private async Task<AppDbContext> NuevoContextoAsync()
    {
        var scope = _factory.Services.CreateScope();
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        return await contextFactory.CreateDbContextAsync();
    }

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var login = await client.GetAsync("/Identity/Account/Login");
        var match = Regex.Match(await login.Content.ReadAsStringAsync(), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "Sin token antiforgery.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    // Como el diálogo: el token va en el cuerpo (el campo oculto del formulario) y, si es el diálogo, con X-Requested-With.
    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, bool ajax, params (string Campo, string Valor)[] campos)
    {
        var cuerpo = campos.Select(c => new KeyValuePair<string, string>(c.Campo, c.Valor))
            .Append(new KeyValuePair<string, string>("__RequestVerificationToken", await TokenAsync(client)));
        using var req = new HttpRequestMessage(HttpMethod.Post, "/Tesoreria/Guardar") { Content = new FormUrlEncodedContent(cuerpo) };
        if (ajax)
            req.Headers.Add("X-Requested-With", "XMLHttpRequest");
        return await client.SendAsync(req);
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage resp)
    {
        Assert.Equal("application/json", resp.Content.Headers.ContentType?.MediaType);
        return JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    private static Dictionary<string, string[]> Errores(JsonElement json) =>
        json.GetProperty("errors").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(m => m.GetString()!).ToArray());

    private static ClaimsPrincipal Usuario(params string[] permisos) =>
        new(new ClaimsIdentity(
            permisos.Select(p => new Claim("Permission", p)).Append(new Claim(ClaimTypes.Name, "prueba-dialogo")), "Test"));

    private async Task<string> RenderizarAsync(NuevoOrigenDialogoVista modelo, ClaimsPrincipal usuario)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var httpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = sp, User = usuario };
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var vista = sp.GetRequiredService<IRazorViewEngine>().GetView(executingFilePath: null, viewPath: Parcial, isMainPage: false);
        Assert.True(vista.Success, $"No se encontró {Parcial}.");

        var viewData = new ViewDataDictionary<NuevoOrigenDialogoVista>(new EmptyModelMetadataProvider(), new ModelStateDictionary())
        {
            Model = modelo
        };
        await using var writer = new StringWriter();
        var tempData = new TempDataDictionary(httpContext, sp.GetRequiredService<ITempDataProvider>());
        await vista.View.RenderAsync(new ViewContext(actionContext, vista.View, viewData, tempData, writer, new HtmlHelperOptions()));
        return writer.ToString();
    }

    private async Task SembrarUsuarioAsync(string userId, int moduloId, params string[] permisos)
    {
        await using var db = await NuevoContextoAsync();
        if (await db.Users.AnyAsync(u => u.Id == userId))
            return;

        var roleId = userId + "-role";
        db.Roles.Add(new IdentityRole { Id = roleId, Name = roleId, NormalizedName = roleId.ToUpperInvariant() });
        db.Users.Add(new ApplicationUser
        {
            Id = userId, UserName = userId, NormalizedUserName = userId.ToUpperInvariant(),
            Email = $"{userId}@test.local", NormalizedEmail = $"{userId}@test.local".ToUpperInvariant(),
            Activo = true, RowVersion = new byte[8],
        });
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = userId, RoleId = roleId });
        db.ModulosSistema.Add(new ModuloSistema { Id = moduloId, Nombre = roleId, Clave = $"{roleId}-test", Orden = 0, RowVersion = new byte[8] });
        for (var i = 0; i < permisos.Length; i++)
        {
            db.AccionesModulo.Add(new AccionModulo
            {
                Id = moduloId - i, ModuloId = moduloId, Nombre = permisos[i], Clave = $"permission-{i}", Orden = i, RowVersion = new byte[8],
            });
            db.RolPermisos.Add(new RolPermiso
            {
                RoleId = roleId, ModuloId = moduloId, AccionId = moduloId - i, ClaimValue = permisos[i], IsDeleted = false, RowVersion = new byte[8],
            });
        }
        await db.SaveChangesAsync();
    }
}
