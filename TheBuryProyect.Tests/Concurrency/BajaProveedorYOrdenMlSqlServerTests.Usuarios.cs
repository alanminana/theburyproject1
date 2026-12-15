using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

/// <summary>
/// Cierre final, B7 R5: la edición de un usuario y la confirmación de su email, a la vez, en SQL Server real (hasta ahora solo en SQLite).
/// Cada operación sigue la secuencia del controlador (SeguridadController.Edit y UsuariosController.ConfirmarEmail): dentro de la guardia del
/// último SuperAdmin, que en SQL Server serializa con UPDLOCK. Nadie pisa el cambio del otro, quien pierde recibe un mensaje y no un error técnico.
/// </summary>
public partial class BajaProveedorYOrdenMlSqlServerTests
{
    private const string EscrituraDeUsuario = "UPDATE [AspNetUsers]";
    private const string UsuarioModificado = "El usuario fue modificado por otro usuario. Recargá los datos antes de guardar nuevamente.";

    [SqlServerConcFact(DisplayName = "[USR-01] dos ediciones del mismo usuario abiertas con la misma versión: se guarda una y la otra recibe «modificado por otro usuario»")]
    public async Task Usuario_DosEdicionesSimultaneas()
    {
        var (userId, version) = await SembrarUsuarioAsync();

        var r = await EnCarreraAsync(EscrituraDeUsuario, s => EditarUsuarioAsync(s, userId, version, "Primera"), s => EditarUsuarioAsync(s, userId, version, "Segunda"));

        // La segunda espera el lock de la guardia y, al entrar, relee el usuario: su versión ya no es la vigente.
        Assert.Equal(("OK", UsuarioModificado, true), r);
        Assert.Equal(("Primera", false), await FotoUsuarioAsync(userId));
    }

    [SqlServerConcFact(DisplayName = "[USR-02] confirmar el email mientras otro edita el usuario con la versión anterior: el email queda confirmado y la edición recibe «modificado por otro usuario»")]
    public async Task Usuario_ConfirmarEmailMientrasSeEdita()
    {
        var (userId, version) = await SembrarUsuarioAsync();

        var r = await EnCarreraAsync(EscrituraDeUsuario, s => ConfirmarEmailAsync(s, userId), s => EditarUsuarioAsync(s, userId, version, "Editado"));

        Assert.Equal(("OK", UsuarioModificado, true), r);
        Assert.Equal(("Original", true), await FotoUsuarioAsync(userId));
    }

    [SqlServerConcFact(DisplayName = "[USR-03] editar el usuario mientras otro confirma su email: la edición queda, la confirmación no pisa nada y avisa sin error técnico")]
    public async Task Usuario_EditarMientrasSeConfirmaEmail()
    {
        var (userId, version) = await SembrarUsuarioAsync();

        var r = await EnCarreraAsync(EscrituraDeUsuario, s => EditarUsuarioAsync(s, userId, version, "Editado"), s => ConfirmarEmailAsync(s, userId));

        Assert.Equal("OK", r.Primera);
        Assert.True(r.SegundaEspero);
        // Quien confirma ya había leído el usuario (como el controlador, antes de la guardia): o confirma sobre lo guardado o lo rechaza
        // por concurrencia. Nunca un error técnico ni la edición revertida.
        Assert.DoesNotContain("ERROR TÉCNICO", r.Segunda);
        var (nombre, confirmado) = await FotoUsuarioAsync(userId);
        Assert.Equal("Editado", nombre);
        Assert.Equal(r.Segunda == "OK", confirmado);
        output.WriteLine($"USR-03: la confirmación respondió «{r.Segunda}»; email confirmado: {confirmado}.");
    }

    private async Task<(string UserId, byte[] Version)> SembrarUsuarioAsync()
    {
        using var scope = fx.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = "usr" + Guid.NewGuid().ToString("N")[..10];
        var user = new ApplicationUser { UserName = nombre, Email = nombre + "@example.invalid", Nombre = "Original", Activo = true };
        var creado = await userManager.CreateAsync(user);
        Assert.True(creado.Succeeded, string.Join(", ", creado.Errors.Select(e => e.Description)));
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var version = await ctx.Users.AsNoTracking().Where(u => u.Id == user.Id).Select(u => u.RowVersion).SingleAsync();
        return (user.Id, version);
    }

    /// <summary>SeguridadController.Edit: la edición entra a la guardia con la versión con la que se abrió el formulario.</summary>
    private static async Task<string> EditarUsuarioAsync(IServiceProvider s, string userId, byte[] version, string nombre)
    {
        var guardia = s.GetRequiredService<IGuardiaPrivilegiosService>();
        var usuarios = s.GetRequiredService<IUsuarioService>();
        var actual = await s.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(userId);
        UsuarioUpdateResult? resultado = null;
        var guardiaResultado = await guardia.EjecutarConservandoSuperAdminAsync(async () =>
        {
            resultado = await usuarios.UpdateUsuarioAsync(new UsuarioUpdateRequest
            {
                UserId = userId, UserName = actual!.UserName!, Email = actual.Email!, Nombre = nombre, Activo = true,
                RolesDeseados = [], RowVersion = version, EditadoPor = ConcCurrentUser.Usuario
            });
            return resultado.Ok;
        }, [userId]);
        if (resultado is null) return guardiaResultado.Motivo ?? "sin resultado";
        return resultado.Ok ? "OK" : string.Join(" ", resultado.Errors);
    }

    /// <summary>UsuariosController.ConfirmarEmail: lee el usuario, revisa si ya estaba confirmado y confirma dentro de la guardia.</summary>
    private static async Task<string> ConfirmarEmailAsync(IServiceProvider s, string userId)
    {
        var userManager = s.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(userId);
        if (user!.EmailConfirmed) return "El email ya estaba confirmado";
        var result = IdentityResult.Failed();
        var guardiaResultado = await s.GetRequiredService<IGuardiaPrivilegiosService>().EjecutarConservandoSuperAdminAsync(async () =>
        {
            var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
            result = await userManager.ConfirmEmailAsync(user, token);
            return result.Succeeded;
        }, [user.Id]);
        if (!guardiaResultado.Permitido) return guardiaResultado.Motivo!;
        return result.Succeeded ? "OK" : "Error al confirmar el email: " + string.Join(", ", result.Errors.Select(e => e.Code));
    }

    private async Task<(string? Nombre, bool EmailConfirmado)> FotoUsuarioAsync(string userId)
    {
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await ctx.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => new ValueTuple<string?, bool>(u.Nombre, u.EmailConfirmed)).SingleAsync();
    }
}
