using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// B7 R5: si confirmar el email perdía contra otra edición del mismo usuario, el administrador leía «Error al confirmar el email:
/// Optimistic concurrency failure, object has been modified.». Ahora los errores de Identity salen en español (descriptor propio
/// registrado en DI, mismos códigos) y la confirmación del email da el mismo aviso que la baja.
/// </summary>
[Collection("HttpIntegration.4")]
public class IdentityErroresEnEspanolHttpTests : IClassFixture<IdentityErroresEnEspanolHttpTests.FabricaConConflicto>
{
    private const string PrefijoConflicto = "conflicto_";
    private static int _contador;

    private readonly FabricaConConflicto _factory;

    public IdentityErroresEnEspanolHttpTests(FabricaConConflicto factory) => _factory = factory;

    public sealed class FabricaConConflicto : CustomWebApplicationFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<UserManager<ApplicationUser>>();
                services.AddScoped<UserManager<ApplicationUser>, UserManagerConConflicto>();
            });
        }
    }

    /// <summary>
    /// Para los usuarios «conflicto_*» devuelve lo mismo que UserStore ante DbUpdateConcurrencyException (otra edición ganó):
    /// SQLite no aplica el RowVersion como SQL Server; la carrera real está en Concurrency/ (USR-01..03).
    /// </summary>
    public sealed class UserManagerConConflicto(
        IUserStore<ApplicationUser> store, IOptions<IdentityOptions> optionsAccessor,
        IPasswordHasher<ApplicationUser> passwordHasher, IEnumerable<IUserValidator<ApplicationUser>> userValidators,
        IEnumerable<IPasswordValidator<ApplicationUser>> passwordValidators, ILookupNormalizer keyNormalizer,
        IdentityErrorDescriber errors, IServiceProvider services, ILogger<UserManager<ApplicationUser>> logger)
        : UserManager<ApplicationUser>(store, optionsAccessor, passwordHasher, userValidators, passwordValidators, keyNormalizer,
            errors, services, logger)
    {
        private static bool EnConflicto(ApplicationUser user) => user.UserName?.StartsWith(PrefijoConflicto) == true;

        public override Task<IdentityResult> ConfirmEmailAsync(ApplicationUser user, string token) =>
            EnConflicto(user)
                ? Task.FromResult(IdentityResult.Failed(ErrorDescriber.ConcurrencyFailure()))
                : base.ConfirmEmailAsync(user, token);

        public override Task<IdentityResult> UpdateAsync(ApplicationUser user) =>
            EnConflicto(user) && user.Activo
                ? Task.FromResult(IdentityResult.Failed(ErrorDescriber.ConcurrencyFailure()))
                : base.UpdateAsync(user);
    }

    private async Task<string> CrearUsuarioAsync(bool activo)
    {
        await _factory.SeedTestUserAsync();
        using var scope = _factory.Services.CreateScope();
        var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = $"{PrefijoConflicto}{Interlocked.Increment(ref _contador)}_{Guid.NewGuid():N}"[..30];
        // Se crea inactivo: UpdateAsync del doble solo simula el conflicto al grabar un usuario activo (Reactivar).
        var user = new ApplicationUser { UserName = nombre, Email = nombre + "@qa.test", EmailConfirmed = false, Activo = activo };
        var creado = await usuarios.CreateAsync(user, "Abcdef1");
        Assert.True(creado.Succeeded, string.Join(", ", creado.Errors.Select(e => e.Description)));
        return user.Id;
    }

    /// <summary>POST con antiforgery y lectura del aviso (TempData) en la pantalla a la que redirige.</summary>
    private async Task<string> PostYLeerAvisoAsync(string ruta)
    {
        var client = _factory.CreateAuthenticatedClient();
        var login = await client.GetStringAsync("/Identity/Account/Login");
        var token = Regex.Match(login, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success);
        var respuesta = await client.PostAsync(ruta, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value)
        }));
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await client.GetStringAsync(respuesta.Headers.Location));
    }

    [Fact]
    public async Task ConfirmarEmail_PerdidoContraOtraEdicion_AvisaEnEspanol()
    {
        var id = await CrearUsuarioAsync(activo: false);

        var html = await PostYLeerAvisoAsync($"/Usuarios/ConfirmarEmail/{id}");

        Assert.DoesNotContain("Optimistic", html);
        Assert.Contains("Otra operación modificó el usuario al mismo tiempo: no se confirmó el email. Revisá su estado antes de reintentar.", html);
    }

    [Fact]
    public async Task Reactivar_PerdidoContraOtraEdicion_AvisaEnEspanol()
    {
        var id = await CrearUsuarioAsync(activo: false);

        var html = await PostYLeerAvisoAsync($"/Usuarios/Reactivar/{id}");

        Assert.DoesNotContain("Optimistic", html);
        Assert.Contains("No se guardó el cambio: otra operación modificó el mismo registro al mismo tiempo.", html);
    }

    [Fact]
    public void LosErroresDeIdentityDeLaAppEstanEnEspanol_YConservanSuCodigo()
    {
        using var scope = _factory.Services.CreateScope();
        var deLaApp = scope.ServiceProvider.GetRequiredService<IdentityErrorDescriber>();
        Assert.Same(deLaApp.GetType(), scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().ErrorDescriber.GetType());
        Assert.Same(deLaApp.GetType(), scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>().ErrorDescriber.GetType());

        var original = new IdentityErrorDescriber();
        var metodos = typeof(IdentityErrorDescriber)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => m.IsVirtual && m.DeclaringType == typeof(IdentityErrorDescriber) && m.ReturnType == typeof(IdentityError))
            .ToList();
        Assert.True(metodos.Count >= 22, "Identity cambió su descriptor: revisar IdentityErrorDescriberEs");

        var enIngles = new List<string>();
        foreach (var m in metodos)
        {
            var args = m.GetParameters().Select(p => p.ParameterType == typeof(int) ? (object)8 : "valor").ToArray();
            var esperado = (IdentityError)m.Invoke(original, args)!;
            var obtenido = (IdentityError)m.Invoke(deLaApp, args)!;
            Assert.Equal(esperado.Code, obtenido.Code);
            if (obtenido.Description == esperado.Description)
                enIngles.Add($"{m.Name}: {obtenido.Description}");
        }

        Assert.True(enIngles.Count == 0, "Errores de Identity sin traducir: " + string.Join(" | ", enIngles));
    }
}
