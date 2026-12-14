using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// SEC-06: (A) las acciones sobre cuentas y roles que cambian el acceso dejan un evento de auditoría, y solo cuando cambiaron algo;
/// (B) la edición de usuario no activa ni desactiva cuentas sin usuarios.delete, el permiso que exigen las acciones dedicadas.
/// </summary>
[Collection("HttpIntegration.3")]
public class UsuariosAuditoriaYActivoHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private readonly string _sfx = Guid.NewGuid().ToString("N")[..8];
    private string _administradorId = null!;

    public async Task InitializeAsync()
    {
        await factory.SeedTestUserAsync();
        using (var scope = factory.Services.CreateScope())
        {
            await RolesPermisosSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(),
                scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
        }
        _administradorId = (await CrearUsuarioAsync("adm", rol: Roles.Administrador)).Id;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // ───────────── A. Auditoría ─────────────

    [Fact]
    public async Task Desactivar_DejaUnEvento_YRepetidaNoAgregaOtro()
    {
        var user = await CrearUsuarioAsync("desact");
        using var client = factory.CreateAuthenticatedClient();

        await PostAsync(client, "/Usuarios/Desactivar", ("id", user.Id));
        await PostAsync(client, "/Usuarios/Desactivar", ("id", user.Id));

        var evento = Assert.Single(await EventosAsync($"Usuario \"{user.UserName}\""));
        Assert.Equal(("Seguridad", "Desactivar"), (evento.Modulo, evento.Accion));
        Assert.Equal(TestAuthHandler.UserId, evento.UsuarioId);
        Assert.False((await LeerAsync(user.Id)).Activo);
    }

    [Fact]
    public async Task Baja_DejaElMotivoEnElEvento_YRepetidaNoAgregaOtro()
    {
        var user = await CrearUsuarioAsync("baja");
        using var client = factory.CreateAuthenticatedClient();

        await PostAsync(client, "/Usuarios/Delete", ("id", user.Id), ("motivo", "Renuncia"));
        await PostAsync(client, "/Usuarios/Delete", ("id", user.Id), ("motivo", "Otro"));

        var evento = Assert.Single(await EventosAsync($"Usuario \"{user.UserName}\""));
        Assert.Equal("Desactivar", evento.Accion);
        Assert.Contains("Motivo: Renuncia", evento.Detalle);
    }

    [Fact]
    public async Task Reactivar_ConUnMotivoHistoricoLargo_ElDetalleEntraEnLaColumna()
    {
        var user = await CrearUsuarioAsync("largo", u => { u.Activo = false; u.MotivoDesactivacion = new string('m', 3000); });
        using var client = factory.CreateAuthenticatedClient();

        await PostAsync(client, "/Usuarios/Reactivar", ("id", user.Id));

        // SQLite no aplica el largo: en SQL Server un detalle de más de 1000 hace fallar el registro y el evento se pierde.
        Assert.InRange(Assert.Single(await EventosAsync($"Usuario \"{user.UserName}\"")).Detalle!.Length, 1, 1000);
    }

    [Fact]
    public async Task Reactivar_ConservaEnElEventoLaBajaQueBorra_YSobreUnActivoNoRegistra()
    {
        var baja = new DateTime(2026, 3, 10, 1, 30, 0, DateTimeKind.Utc);
        var user = await CrearUsuarioAsync("react", u =>
        {
            u.Activo = false;
            u.FechaDesactivacion = baja;
            u.DesactivadoPor = "jefa";
            u.MotivoDesactivacion = "Licencia larga";
        });
        using var client = factory.CreateAuthenticatedClient();

        await PostAsync(client, "/Usuarios/Reactivar", ("id", user.Id));
        await PostAsync(client, "/Usuarios/Reactivar", ("id", user.Id));

        var evento = Assert.Single(await EventosAsync($"Usuario \"{user.UserName}\""));
        Assert.Equal("Reactivar", evento.Accion);
        Assert.Contains($"{baja.AHoraComercial():dd/MM/yyyy HH:mm}, por jefa. Motivo: Licencia larga", evento.Detalle);
        Assert.StartsWith("Reactivación de usuario. Baja anterior: 09/03/2026", evento.Detalle);
        var despues = await LeerAsync(user.Id);
        Assert.True(despues.Activo);
        Assert.Null(despues.MotivoDesactivacion);
    }

    [Fact]
    public async Task ConfirmarEmail_DejaUnEvento_YYaConfirmadoNoAgregaOtro()
    {
        var user = await CrearUsuarioAsync("mail", u => u.EmailConfirmed = false);
        using var client = factory.CreateAuthenticatedClient();

        await PostAsync(client, "/Usuarios/ConfirmarEmail", ("id", user.Id));
        await PostAsync(client, "/Usuarios/ConfirmarEmail", ("id", user.Id));

        var evento = Assert.Single(await EventosAsync($"Usuario \"{user.UserName}\""));
        Assert.Equal("Confirmar email", evento.Accion);
        Assert.True((await LeerAsync(user.Id)).EmailConfirmed);
    }

    [Fact]
    public async Task ToggleRolActivo_RegistraSoloLosCambiosReales()
    {
        var (rolId, nombre) = await CrearRolAsync("toggle");
        using var client = factory.CreateAuthenticatedClient();

        foreach (var activo in new[] { "true", "false", "false", "true" })
            await PostAsync(client, "/Seguridad/ToggleRolActivo", ("id", rolId), ("activo", activo));

        Assert.Equal(["Desactivar", "Activar"], (await EventosAsync($"Rol \"{nombre}\"")).Select(e => e.Accion));
    }

    [Fact]
    public async Task DeleteRol_DejaElNombreEnElEvento_YSiNoSeBorraNoRegistra()
    {
        var (libreId, libre) = await CrearRolAsync("libre");
        var (enUsoId, enUso) = await CrearRolAsync("enuso");
        await CrearUsuarioAsync("conrol", rol: enUso);
        using var client = factory.CreateAuthenticatedClient();

        await PostAsync(client, "/Seguridad/DeleteRol", ("id", libreId));
        await PostAsync(client, "/Seguridad/DeleteRol", ("id", enUsoId));

        Assert.Equal("Eliminar", Assert.Single(await EventosAsync($"Rol \"{libre}\"")).Accion);
        Assert.Empty(await EventosAsync($"Rol \"{enUso}\""));
        Assert.Empty(await EventosAsync($"Rol \"{libreId}\""));
        await ConContextoAsync(async ctx =>
        {
            Assert.False(await ctx.Roles.AnyAsync(r => r.Id == libreId));
            Assert.True(await ctx.Roles.AnyAsync(r => r.Id == enUsoId));
            return 0;
        });
    }

    [Theory]
    [InlineData("/Usuarios/Desactivar", true)]
    [InlineData("/Usuarios/Delete", true)]
    [InlineData("/Usuarios/Reactivar", false)]
    public async Task SinUsuariosDelete_LasAccionesDedicadasNoCambianNiRegistran(string ruta, bool activo)
    {
        var user = await CrearUsuarioAsync("dedic", u => u.Activo = activo);
        using var client = factory.CreateClientWithUserId(_administradorId);

        var respuesta = await PostAsync(client, ruta, ("id", user.Id));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal(activo, (await LeerAsync(user.Id)).Activo);
        Assert.Empty(await EventosAsync($"Usuario \"{user.UserName}\""));
    }

    // ───────────── B. Activo en la edición ─────────────

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EditUsuario_SinUsuariosDelete_CambiarActivoSeRechazaSinGuardarNadaMas(bool activo)
    {
        var user = await CrearUsuarioAsync("sinperm", u =>
        {
            u.Activo = activo;
            if (!activo) { u.DesactivadoPor = "jefa"; u.MotivoDesactivacion = "Licencia"; u.FechaDesactivacion = new DateTime(2026, 3, 10); }
        }, Roles.Vendedor);
        var antes = await LeerAsync(user.Id);
        using var client = factory.CreateClientWithUserId(_administradorId);
        var campos = await FormularioAsync(client, user.Id);
        campos["Nombre"] = "Intruso";
        campos["Email"] = $"otro_{_sfx}@example.invalid";
        campos["RolesSeleccionados"] = Roles.Cajero;
        campos["Activo"] = activo ? "false" : "true";

        var respuesta = await client.PostAsync("/Seguridad/EditUsuario", new FormUrlEncodedContent(campos));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        var despues = await LeerAsync(user.Id);
        Assert.Equal((antes.Activo, antes.Nombre, antes.Email, antes.MotivoDesactivacion, antes.DesactivadoPor, antes.SecurityStamp, antes.ConcurrencyStamp),
            (despues.Activo, despues.Nombre, despues.Email, despues.MotivoDesactivacion, despues.DesactivadoPor, despues.SecurityStamp, despues.ConcurrencyStamp));
        Assert.Equal([Roles.Vendedor], await RolesAsync(user.Id));

        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
        Assert.Contains("No tenés permiso para activar o desactivar usuarios. No se guardó ningún cambio.", html);
        // La pantalla vuelve a mostrar el estado guardado, no el pedido.
        Assert.Equal(activo ? "true" : "false", Campo(html, "Activo"));
        var evento = Assert.Single(await EventosAsync($"Usuario \"{user.UserName}\""));
        Assert.Contains("Denegad", evento.Accion + evento.Detalle);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EditUsuario_SinUsuariosDelete_ElFormularioNormalGuardaElRestoSinTocarActivo(bool activo)
    {
        var user = await CrearUsuarioAsync("normal", u => { u.Activo = activo; u.MotivoDesactivacion = activo ? null : "Licencia"; }, Roles.Vendedor);
        using var client = factory.CreateClientWithUserId(_administradorId);
        var html = await client.GetStringAsync($"/Seguridad/EditUsuario/{user.Id}");

        var casilla = Regex.Match(html, "<input type=\"checkbox\" id=\"Activo\"[^>]*>").Value;
        Assert.Contains("disabled", casilla);
        Assert.DoesNotContain("name=", casilla);
        Assert.Equal(activo, casilla.Contains("checked"));
        Assert.Contains("aria-describedby=\"activoSoloLectura\"", casilla);
        Assert.Contains("id=\"activoSoloLectura\"", html);

        var campos = Campos(html);
        campos["Nombre"] = "Guardado";
        campos["Email"] = $"nuevo{activo}_{_sfx}@example.invalid";
        campos["RolesSeleccionados"] = Roles.Vendedor;
        var respuesta = await client.PostAsync("/Seguridad/EditUsuario", new FormUrlEncodedContent(campos));

        Assert.Equal(HttpStatusCode.Found, respuesta.StatusCode);
        var despues = await LeerAsync(user.Id);
        Assert.Equal((activo, "Guardado", $"nuevo{activo}_{_sfx}@example.invalid"), (despues.Activo, despues.Nombre, despues.Email));
        Assert.Equal(activo ? null : "Licencia", despues.MotivoDesactivacion);
    }

    [Fact]
    public async Task EditUsuario_ConUsuariosDelete_SigueActivandoYDesactivando()
    {
        var user = await CrearUsuarioAsync("conperm");
        using var client = factory.CreateAuthenticatedClient();
        var html = await client.GetStringAsync($"/Seguridad/EditUsuario/{user.Id}");
        Assert.DoesNotContain("activoSoloLectura", html);
        Assert.DoesNotContain("disabled", Regex.Match(html, "<input[^>]*id=\"Activo\"[^>]*>").Value);

        foreach (var activo in new[] { false, true })
        {
            var campos = await FormularioAsync(client, user.Id);
            campos["Activo"] = activo ? "true" : "false";
            var respuesta = await client.PostAsync("/Seguridad/EditUsuario", new FormUrlEncodedContent(campos));
            Assert.Equal(HttpStatusCode.Found, respuesta.StatusCode);
            Assert.Equal(activo, (await LeerAsync(user.Id)).Activo);
        }
    }

    // ───────────── Infraestructura ─────────────

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string ruta, params (string Clave, string Valor)[] campos)
    {
        var datos = campos.ToDictionary(c => c.Clave, c => c.Valor);
        datos["__RequestVerificationToken"] = Campo(await client.GetStringAsync("/Identity/Account/Login"), "__RequestVerificationToken")!;
        return await client.PostAsync(ruta, new FormUrlEncodedContent(datos));
    }

    private static async Task<Dictionary<string, string>> FormularioAsync(HttpClient client, string userId) =>
        Campos(await client.GetStringAsync($"/Seguridad/EditUsuario/{userId}"));

    /// <summary>Lo que el navegador mandaría de la ficha abierta (sin roles, que cada prueba elige).</summary>
    private static Dictionary<string, string> Campos(string html)
    {
        html = WebUtility.HtmlDecode(html);
        return new[] { "__RequestVerificationToken", "Id", "RowVersion", "UserName", "Email", "Nombre", "Apellido", "Activo" }
            .ToDictionary(c => c, c => Campo(html, c) ?? string.Empty);
    }

    private static string? Campo(string html, string nombre)
    {
        var input = Regex.Match(html, $"<input[^>]*name=\"{nombre}\"[^>]*>");
        var valor = Regex.Match(input.Value, "value=\"([^\"]*)\"");
        return valor.Success ? WebUtility.HtmlDecode(valor.Groups[1].Value) : null;
    }

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = factory.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private async Task<ApplicationUser> CrearUsuarioAsync(string prefijo, Action<ApplicationUser>? ajustar = null, string? rol = null)
    {
        using var scope = factory.Services.CreateScope();
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = $"{prefijo}_{Guid.NewGuid().ToString("N")[..10]}";
        var user = new ApplicationUser
        {
            UserName = nombre, Email = $"{nombre}@example.invalid", EmailConfirmed = true, Activo = true, Nombre = "Nombre", Apellido = "Apellido"
        };
        ajustar?.Invoke(user);
        Assert.True((await um.CreateAsync(user, "Test123!")).Succeeded);
        if (rol != null) Assert.True((await um.AddToRoleAsync(user, rol)).Succeeded);
        return user;
    }

    private async Task<(string Id, string Nombre)> CrearRolAsync(string prefijo)
    {
        using var scope = factory.Services.CreateScope();
        var rol = new IdentityRole($"{prefijo}_{Guid.NewGuid().ToString("N")[..10]}");
        Assert.True((await scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>().CreateAsync(rol)).Succeeded);
        return (rol.Id, rol.Name!);
    }

    private Task<ApplicationUser> LeerAsync(string id) => ConContextoAsync(ctx => ctx.Users.AsNoTracking().SingleAsync(u => u.Id == id));

    private Task<List<string>> RolesAsync(string userId) => ConContextoAsync(ctx =>
        ctx.UserRoles.Where(r => r.UserId == userId).Join(ctx.Roles, u => u.RoleId, r => r.Id, (_, r) => r.Name!).ToListAsync());

    private Task<List<SeguridadEventoAuditoria>> EventosAsync(string entidad) => ConContextoAsync(ctx =>
        ctx.SeguridadEventosAuditoria.AsNoTracking().Where(e => e.Entidad == entidad).OrderBy(e => e.Id).ToListAsync());
}
