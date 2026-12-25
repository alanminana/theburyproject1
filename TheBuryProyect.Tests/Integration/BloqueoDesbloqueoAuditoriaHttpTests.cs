using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Areas.Identity.Pages.Account;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.Tests.Infrastructure;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// DEF-011: el bloqueo automático por intentos, el administrativo y el desbloqueo son eventos distintos. El desbloqueo exige motivo
/// (hasta 250 caracteres, validado en el servidor) y cada evento lleva actor, usuario afectado (id y nombre), motivo y fecha (la del
/// evento). Un intento de ingreso sobre una cuenta bloqueada por un administrador ya no se registra «por intentos fallidos».
/// </summary>
[Collection("HttpIntegration.3")]
public sealed class BloqueoDesbloqueoAuditoriaHttpTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string Clave = "Correcta-123!aA";
    // UsuariosController exige usuarios.view en la clase y usuarios.update en cada acción de bloqueo.

    public Task InitializeAsync() => factory.SembrarPermisosAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<ApplicationUser> CuentaAsync(DateTimeOffset? bloqueadaHasta = null)
    {
        using var scope = factory.Services.CreateScope();
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = $"def011_{Guid.NewGuid().ToString("N")[..10]}";
        var user = new ApplicationUser { UserName = nombre, Email = $"{nombre}@example.invalid", EmailConfirmed = true, Activo = true, LockoutEnabled = true };
        Assert.True((await um.CreateAsync(user, Clave)).Succeeded);
        if (bloqueadaHasta != null)
            Assert.True((await um.SetLockoutEndDateAsync(user, bloqueadaHasta)).Succeeded);
        return user;
    }

    private async Task<DateTimeOffset?> FinBloqueoAsync(string id)
    {
        using var scope = factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AsNoTracking().SingleAsync(u => u.Id == id)).LockoutEnd;
    }

    private async Task<List<SeguridadEventoAuditoria>> EventosAsync(string accion, string entidad)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().SeguridadEventosAuditoria.AsNoTracking()
            .Where(e => e.Accion == accion && e.Entidad == entidad).ToListAsync();
    }

    private static async Task<(bool Exito, string[] Errores)> LeerJsonAsync(HttpResponseMessage respuesta)
    {
        using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var errores = json.RootElement.TryGetProperty("errors", out var lista) ? lista.EnumerateArray().Select(e => e.GetString()!).ToArray() : [];
        return (json.RootElement.GetProperty("success").GetBoolean(), errores);
    }

    private HttpClient ClienteAnonimo()
    {
        var c = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        c.DefaultRequestHeaders.Add(TestAuthHandler.AnonimoHeader, "1");
        return c;
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string usuario, string clave)
    {
        var html = await (await client.GetAsync("/Identity/Account/Login")).Content.ReadAsStringAsync();
        var token = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        return await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Input.UserName"] = usuario,
            ["Input.Password"] = clave
        }));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Desbloquear_SinMotivo_SeRechazaYLaCuentaSigueBloqueada(string motivo)
    {
        var cuenta = await CuentaAsync(DateTimeOffset.MaxValue);
        var (_, client) = await factory.UsuarioConPermisosAsync("usuarios.view", "usuarios.update");
        using (client)
        {
            var respuesta = await client.PostFormularioAsync("/Usuarios/Desbloquear", ("id", cuenta.Id), ("motivo", motivo));

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            var (exito, errores) = await LeerJsonAsync(respuesta);
            Assert.False(exito);
            Assert.Equal(DesbloquearUsuarioViewModel.MensajeMotivoRequerido, Assert.Single(errores));
        }
        Assert.Equal(DateTimeOffset.MaxValue, await FinBloqueoAsync(cuenta.Id));
        Assert.Empty(await EventosAsync("Desbloquear", $"Usuario \"{cuenta.UserName}\""));
    }

    [Fact]
    public async Task Desbloquear_ConUnMotivoDeMasDe250Caracteres_SeRechaza()
    {
        var cuenta = await CuentaAsync(DateTimeOffset.MaxValue);
        var (_, client) = await factory.UsuarioConPermisosAsync("usuarios.view", "usuarios.update");
        using (client)
        {
            var respuesta = await client.PostFormularioAsync("/Usuarios/Desbloquear", ("id", cuenta.Id), ("motivo", new string('x', 251)));

            var (exito, errores) = await LeerJsonAsync(respuesta);
            Assert.False(exito);
            Assert.Equal(DesbloquearUsuarioViewModel.MensajeMotivoLargo, Assert.Single(errores));
        }
        Assert.Equal(DateTimeOffset.MaxValue, await FinBloqueoAsync(cuenta.Id));
    }

    [Fact]
    public async Task Desbloquear_ConMotivo_LevantaElBloqueo_YAuditaActorUsuarioMotivoYElBloqueoLevantado()
    {
        var cuenta = await CuentaAsync(DateTimeOffset.MaxValue);
        var (actor, client) = await factory.UsuarioConPermisosAsync("usuarios.view", "usuarios.update");
        using (client)
        {
            var respuesta = await client.PostFormularioAsync("/Usuarios/Desbloquear", ("id", cuenta.Id), ("motivo", "  Habló con soporte  "));

            Assert.True((await LeerJsonAsync(respuesta)).Exito);
        }
        Assert.Null(await FinBloqueoAsync(cuenta.Id));
        var evento = Assert.Single(await EventosAsync("Desbloquear", $"Usuario \"{cuenta.UserName}\""));
        Assert.Equal("Seguridad", evento.Modulo);
        Assert.Equal(actor.Id, evento.UsuarioId);
        Assert.Contains($"UsuarioId={cuenta.Id};", evento.Detalle);
        Assert.Contains($"Usuario={cuenta.UserName};", evento.Detalle);
        Assert.Contains("Motivo=Habló con soporte;", evento.Detalle);
        Assert.Contains("BloqueoLevantado=Administrativo (indefinida);", evento.Detalle);
        Assert.Contains("Actor=", evento.Detalle);
        Assert.True(evento.FechaEvento > DateTime.UtcNow.AddMinutes(-5));
    }

    [Fact]
    public async Task Desbloquear_UnBloqueoPorIntentos_LoIndicaEnLaAuditoria()
    {
        var cuenta = await CuentaAsync(DateTimeOffset.UtcNow.AddMinutes(5));
        var (_, client) = await factory.UsuarioConPermisosAsync("usuarios.view", "usuarios.update");
        using (client)
            Assert.True((await LeerJsonAsync(await client.PostFormularioAsync("/Usuarios/Desbloquear", ("id", cuenta.Id), ("motivo", "Olvidó la clave")))).Exito);

        var evento = Assert.Single(await EventosAsync("Desbloquear", $"Usuario \"{cuenta.UserName}\""));
        Assert.Contains("BloqueoLevantado=PorIntentos (hasta ", evento.Detalle);
    }

    [Fact]
    public async Task ElModalDeDesbloqueo_PideElMotivo_YMuestraQueBloqueoTiene()
    {
        var cuenta = await CuentaAsync(DateTimeOffset.MaxValue);
        var (_, client) = await factory.UsuarioConPermisosAsync("usuarios.view", "usuarios.update");
        using (client)
        {
            var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/Usuarios/Desbloquear?id={cuenta.Id}"));

            Assert.Contains("id=\"formUnlockUser\"", html);
            Assert.Matches("<textarea id=\"unlockMotivo\" name=\"motivo\"[^>]*maxlength=\"250\"", html);
            Assert.Contains("Bloqueado por un administrador, sin fecha de fin.", html);
            Assert.Contains($"name=\"id\" value=\"{cuenta.Id}\"", html);
        }
    }

    [Fact]
    public async Task Desbloquear_SinPermisoDeActualizarUsuarios_Devuelve403YNoCambiaNada()
    {
        var cuenta = await CuentaAsync(DateTimeOffset.MaxValue);
        using var client = await factory.ClienteConPermisosAsync("usuarios.view");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/Usuarios/Desbloquear?id={cuenta.Id}")).StatusCode);
        var respuesta = await client.PostFormularioAsync("/Usuarios/Desbloquear", ("id", cuenta.Id), ("motivo", "intento"));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal(DateTimeOffset.MaxValue, await FinBloqueoAsync(cuenta.Id));
    }

    [Fact]
    public async Task Bloquear_AuditaElTipoAdministrativo_ConUsuarioMotivoVigenciaYActor()
    {
        var cuenta = await CuentaAsync();
        var (actor, client) = await factory.UsuarioConPermisosAsync("usuarios.view", "usuarios.update");
        using (client)
        {
            var respuesta = await client.PostFormularioAsync("/Usuarios/Bloquear",
                ("UserId", cuenta.Id), ("UserName", cuenta.UserName!), ("MotivoBloqueo", "Dejó la empresa"));
            Assert.True((await LeerJsonAsync(respuesta)).Exito);
        }

        var evento = Assert.Single(await EventosAsync("Bloquear", $"Usuario \"{cuenta.UserName}\""));
        Assert.Equal(actor.Id, evento.UsuarioId);
        Assert.Contains("Tipo=Administrativo;", evento.Detalle);
        Assert.Contains($"UsuarioId={cuenta.Id};", evento.Detalle);
        Assert.Contains($"Usuario={cuenta.UserName};", evento.Detalle);
        Assert.Contains("Motivo=Dejó la empresa;", evento.Detalle);
        Assert.Contains("Vigencia=indefinida;", evento.Detalle);
        Assert.Contains("Actor=", evento.Detalle);
    }

    [Fact]
    public async Task BloqueoMasivo_DejaUnEventoPorCuenta_ConSuMotivo()
    {
        var (a, b) = (await CuentaAsync(), await CuentaAsync());
        var (_, client) = await factory.UsuarioConPermisosAsync("usuarios.view", "usuarios.update");
        using (client)
            await client.PostFormularioAsync("/Usuarios/BulkAction", ("ids", $"{a.Id},{b.Id}"), ("accion", "bloquear"));

        foreach (var cuenta in new[] { a, b })
        {
            Assert.Equal(DateTimeOffset.MaxValue, await FinBloqueoAsync(cuenta.Id));
            var evento = Assert.Single(await EventosAsync("Bloquear", $"Usuario \"{cuenta.UserName}\""));
            Assert.Contains($"UsuarioId={cuenta.Id};", evento.Detalle);
            Assert.Contains("Motivo=Bloqueo masivo desde Seguridad.;", evento.Detalle);
            Assert.Contains("Vigencia=indefinida;", evento.Detalle);
        }
    }

    [Fact]
    public async Task BloqueoMasivo_ReemplazaUnBloqueoPorIntentos_YDejaSinCambiosUnoAdministrativo()
    {
        // El bloqueo por intentos vence solo en minutos: si el masivo lo dejara «sin cambios», la cuenta volvería a entrar.
        var porIntentos = await CuentaAsync(DateTimeOffset.UtcNow.AddMinutes(5));
        var administrativo = await CuentaAsync(DateTimeOffset.MaxValue);
        var (_, client) = await factory.UsuarioConPermisosAsync("usuarios.view", "usuarios.update");
        using (client)
            await client.PostFormularioAsync("/Usuarios/BulkAction", ("ids", $"{porIntentos.Id},{administrativo.Id}"), ("accion", "bloquear"));

        Assert.Equal(DateTimeOffset.MaxValue, await FinBloqueoAsync(porIntentos.Id));
        var evento = Assert.Single(await EventosAsync("Bloquear", $"Usuario \"{porIntentos.UserName}\""));
        Assert.Contains("Motivo=Bloqueo masivo desde Seguridad.;", evento.Detalle);
        Assert.Empty(await EventosAsync("Bloquear", $"Usuario \"{administrativo.UserName}\""));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ingreso_ConLaCuentaBloqueadaPorUnAdministrador_TieneSuPropioEvento_NoElDeIntentosFallidos(bool conFecha)
    {
        var cuenta = await CuentaAsync(conFecha ? DateTimeOffset.UtcNow.AddDays(3) : DateTimeOffset.MaxValue);
        using var client = ClienteAnonimo();

        var respuesta = await LoginAsync(client, cuenta.UserName!, Clave);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("Lockout", respuesta.Headers.Location!.OriginalString);
        var evento = Assert.Single(await EventosAsync(LoginModel.AccionAuditoriaIngresoConBloqueoAdministrativo, $"Usuario:{cuenta.Id}"));
        Assert.StartsWith("Intento de ingreso con la cuenta bloqueada por un administrador. Vigencia: ", evento.Detalle);
        Assert.Contains(conFecha ? "Vigencia: hasta " : "Vigencia: indefinida.", evento.Detalle);
        Assert.Empty(await EventosAsync(LoginModel.AccionAuditoriaBloqueoPorIntentos, $"Usuario:{cuenta.Id}"));
    }

    [Fact]
    public async Task Ingreso_TrasLosIntentosFallidos_RegistraElBloqueoPorIntentos_NoElAdministrativo()
    {
        var cuenta = await CuentaAsync();
        using var client = ClienteAnonimo();
        for (var i = 0; i < 5; i++)
            await LoginAsync(client, cuenta.UserName!, "mala-clave");

        var evento = Assert.Single(await EventosAsync(LoginModel.AccionAuditoriaBloqueoPorIntentos, $"Usuario:{cuenta.Id}"));
        Assert.StartsWith("Cuenta bloqueada por intentos fallidos. Vigencia: hasta ", evento.Detalle);
        Assert.Empty(await EventosAsync(LoginModel.AccionAuditoriaIngresoConBloqueoAdministrativo, $"Usuario:{cuenta.Id}"));
    }
}
