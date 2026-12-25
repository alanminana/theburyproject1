using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Tests.Helpers;

/// <summary>
/// Usuario de prueba con un rol propio armado sobre las acciones que siembra <see cref="RolesPermisosSeeder"/> (sin restricciones por
/// nombre de rol), para probar por HTTP cada combinación de permisos. Cada llamada crea un rol y un usuario nuevos.
/// </summary>
internal static class UsuarioConPermisosDePrueba
{
    public static async Task SembrarPermisosAsync(this CustomWebApplicationFactory factory)
    {
        await factory.SeedTestUserAsync();
        using var scope = factory.Services.CreateScope();
        await RolesPermisosSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
    }

    /// <summary>Cliente HTTP de un usuario nuevo con exactamente <paramref name="permisos"/> («modulo.accion», ya sembrados).</summary>
    public static async Task<HttpClient> ClienteConPermisosAsync(this CustomWebApplicationFactory factory, params string[] permisos)
    {
        var (_, cliente) = await UsuarioConPermisosAsync(factory, permisos);
        return cliente;
    }

    /// <summary>Igual que <see cref="ClienteConPermisosAsync"/>, y devuelve también el nombre de usuario (para las auditorías).</summary>
    public static async Task<(ApplicationUser Usuario, HttpClient Cliente)> UsuarioConPermisosAsync(
        this CustomWebApplicationFactory factory, params string[] permisos)
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rol = new IdentityRole($"Prueba{Guid.NewGuid():N}");
        Assert.True((await scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>().CreateAsync(rol)).Succeeded);
        var acciones = await ctx.Set<AccionModulo>().Include(a => a.Modulo).ToListAsync();
        foreach (var permiso in permisos)
        {
            var accion = acciones.SingleOrDefault(a => $"{a.Modulo.Clave}.{a.Clave}" == permiso);
            Assert.True(accion != null, $"No existe la acción sembrada {permiso}.");
            ctx.Add(new RolPermiso { RoleId = rol.Id, ModuloId = accion!.ModuloId, AccionId = accion.Id, ClaimValue = permiso });
        }
        await ctx.SaveChangesAsync();

        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = $"pp_{Guid.NewGuid().ToString("N")[..16]}";
        var usuario = new ApplicationUser { UserName = nombre, Email = $"{nombre}@example.invalid", EmailConfirmed = true, Activo = true };
        Assert.True((await um.CreateAsync(usuario, "Test123!")).Succeeded);
        Assert.True((await um.AddToRoleAsync(usuario, rol.Name!)).Succeeded);
        return (usuario, factory.CreateClientWithUserId(usuario.Id));
    }
}
