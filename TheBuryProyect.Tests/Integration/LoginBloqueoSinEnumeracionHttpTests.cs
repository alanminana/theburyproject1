using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// R-D4 (decisión del propietario, 2026-12-15): una contraseña incorrecta durante un bloqueo mostraba «Acceso bloqueado
/// temporalmente», lo que confirmaba que la cuenta existe (con un usuario inexistente sale el mensaje genérico). Ahora ve lo
/// mismo que un usuario inexistente; el bloqueo sigue (con la contraseña correcta tampoco entra) y queda auditado.
/// Clase propia (base propia): los intentos con un usuario inexistente se auditan agrupados por IP y ventana, y no deben
/// mezclarse con los de SegBajaAuditoriaAccesoYCajaTests.
/// </summary>
[Collection("HttpIntegration.3")]
public sealed class LoginBloqueoSinEnumeracionHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string MensajeGenerico = "Usuario o contraseña incorrectos.";
    private readonly CustomWebApplicationFactory _factory;

    public LoginBloqueoSinEnumeracionHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    private HttpClient ClienteAnonimo()
    {
        var c = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        c.DefaultRequestHeaders.Add(TestAuthHandler.AnonimoHeader, "1");
        return c;
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string usuario, string clave)
    {
        var html = await (await client.GetAsync("/Identity/Account/Login")).Content.ReadAsStringAsync();
        var m = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(m.Success, "sin token antiforgery en el login");
        return await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(m.Groups[1].Value),
            ["Input.UserName"] = usuario,
            ["Input.Password"] = clave
        }));
    }

    [Fact]
    public async Task ContrasenaIncorrectaDuranteUnBloqueo_VeElMismoMensajeQueUnUsuarioInexistente_YElBloqueoSigue()
    {
        const string nombre = "usr-lockout-rd4";
        const string correcta = "Correcta-123!aA";
        string userId;
        using (var scope = _factory.Services.CreateScope())
        {
            var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = nombre, Email = "lock-rd4@segbaja.test", Activo = true, EmailConfirmed = true, LockoutEnabled = true };
            var r = await um.CreateAsync(user, correcta);
            Assert.True(r.Succeeded, string.Join(";", r.Errors.Select(e => e.Description)));
            userId = user.Id;
        }

        using var client = ClienteAnonimo();
        for (var i = 0; i < 5; i++)
            await LoginAsync(client, nombre, "mala-clave");

        var bloqueada = await LoginAsync(client, nombre, "otra-mala-clave");
        var inexistente = await LoginAsync(client, "usr-que-no-existe-rd4", "otra-mala-clave");
        foreach (var respuesta in new[] { bloqueada, inexistente })
        {
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
            Assert.Contains(MensajeGenerico, html);
            Assert.DoesNotContain("bloquead", html, StringComparison.OrdinalIgnoreCase);
        }

        // El bloqueo sigue vigente: con la contraseña correcta no entra y ve el aviso de bloqueo.
        var conLaCorrecta = await LoginAsync(client, nombre, correcta);
        Assert.Equal(HttpStatusCode.Redirect, conLaCorrecta.StatusCode);
        Assert.Contains("Lockout", conLaCorrecta.Headers.Location!.OriginalString);

        using var verificar = _factory.Services.CreateScope();
        var userManager = verificar.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True(await userManager.IsLockedOutAsync((await userManager.FindByIdAsync(userId))!));
        var db = verificar.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await db.SeguridadEventosAuditoria.AsNoTracking().AnyAsync(e => e.Accion == "Bloqueo" && e.Entidad == $"Usuario:{userId}"));
    }
}
