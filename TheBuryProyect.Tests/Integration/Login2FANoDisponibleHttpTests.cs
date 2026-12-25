using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Areas.Identity.Pages.Account;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// SEG-005 / N-08: una cuenta con 2FA activo y la contraseña correcta caía en «Usuario o contraseña incorrectos» (el ERP no ofrece el
/// segundo paso). Ahora ve «No se pudo ingresar con esta cuenta. Contactá al administrador.», no entra y queda un evento de auditoría
/// propio. Con la contraseña incorrecta sigue el mensaje genérico (sin revelar que la cuenta existe ni que tiene 2FA). No se habilita
/// el 2FA. Clase propia (base propia), como LoginBloqueoSinEnumeracionHttpTests.
/// </summary>
[Collection("HttpIntegration.3")]
public sealed class Login2FANoDisponibleHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private const string MensajeGenerico = "Usuario o contraseña incorrectos.";

    private HttpClient ClienteAnonimo()
    {
        var c = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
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
    public async Task CuentaCon2FA_ConLaContrasenaCorrecta_NoEntra_VeElAvisoYQuedaAuditado()
    {
        const string nombre = "usr-2fa-seg005";
        const string correcta = "Correcta-123!aA";
        string userId;
        using (var scope = factory.Services.CreateScope())
        {
            var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = nombre, Email = "seg005@segbaja.test", Activo = true, EmailConfirmed = true, LockoutEnabled = true };
            var r = await um.CreateAsync(user, correcta);
            Assert.True(r.Succeeded, string.Join(";", r.Errors.Select(e => e.Description)));
            Assert.True((await um.SetTwoFactorEnabledAsync(user, true)).Succeeded);
            userId = user.Id;
        }

        using var client = ClienteAnonimo();
        var conLaCorrecta = await LoginAsync(client, nombre, correcta);
        var conUnaIncorrecta = await LoginAsync(client, nombre, "mala-clave");

        Assert.Equal(HttpStatusCode.OK, conLaCorrecta.StatusCode);
        var html = WebUtility.HtmlDecode(await conLaCorrecta.Content.ReadAsStringAsync());
        Assert.Contains("No se pudo ingresar con esta cuenta. Contactá al administrador.", html);
        Assert.DoesNotContain(MensajeGenerico, html);
        // No se abre una sesión, y el estado parcial de 2FA que dejó PasswordSignInAsync se descarta (su cookie sale vencida).
        var cookies = conLaCorrecta.Headers.TryGetValues("Set-Cookie", out var valores) ? valores.ToList() : [];
        Assert.DoesNotContain(cookies, c => c.StartsWith(".AspNetCore.Identity.Application=", StringComparison.Ordinal));
        var ultimaDe2FA = cookies.LastOrDefault(c => c.StartsWith("Identity.TwoFactorUserId=", StringComparison.Ordinal));
        if (ultimaDe2FA != null)
            Assert.Contains("expires=Thu, 01 Jan 1970", ultimaDe2FA, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(HttpStatusCode.OK, conUnaIncorrecta.StatusCode);
        var htmlIncorrecta = WebUtility.HtmlDecode(await conUnaIncorrecta.Content.ReadAsStringAsync());
        Assert.Contains(MensajeGenerico, htmlIncorrecta);
        // La página ya trae un «Contactá al administrador.» fijo en su ayuda: se busca el aviso completo.
        Assert.DoesNotContain("No se pudo ingresar con esta cuenta. Contactá al administrador.", htmlIncorrecta);

        using var verificar = factory.Services.CreateScope();
        var db = verificar.ServiceProvider.GetRequiredService<AppDbContext>();
        var evento = Assert.Single(await db.SeguridadEventosAuditoria.AsNoTracking()
            .Where(e => e.Accion == LoginModel.AccionAuditoria2FANoDisponible && e.Entidad == $"Usuario:{userId}").ToListAsync());
        Assert.Equal("Seguridad", evento.Modulo);
        Assert.Equal("La cuenta tiene 2FA activo y el 2FA no está disponible", evento.Detalle);
        Assert.True((await verificar.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(userId))!.TwoFactorEnabled);
    }
}
