using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Constants;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Permisos por defecto de los módulos Mora y Precios: Gerente gestiona cobranza y precios (sin configurar mora ni
/// administrar listas), Cajero y Contador solo consultan mora, Vendedor no recibe ninguno de los dos.
/// </summary>
[Collection("HttpIntegration.2")]
public class PermisosMoraPreciosPorRolTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public PermisosMoraPreciosPorRolTests(CustomWebApplicationFactory factory) => _factory = factory;

    private async Task<HashSet<string>> ClaimsDelRolAsync(string rol)
    {
        await _factory.SeedTestUserAsync();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await RolesPermisosSeeder.SeedAsync(context, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());

        var roleId = await context.Roles.Where(r => r.Name == rol).Select(r => r.Id).SingleAsync();
        return (await context.RolPermisos
                .Where(p => p.RoleId == roleId && !p.IsDeleted)
                .Select(p => p.ClaimValue)
                .ToListAsync())
            .ToHashSet();
    }

    [Fact]
    public async Task Gerente_GestionaMoraYPrecios_PeroNoConfiguraNiAdministraListas()
    {
        var claims = await ClaimsDelRolAsync(Roles.Gerente);

        Assert.Contains("mora.view", claims);
        Assert.Contains("mora.manage", claims);
        Assert.DoesNotContain("mora.config", claims);
        Assert.Contains("precios.view", claims);
        Assert.Contains("precios.simulate", claims);
        Assert.Contains("precios.apply", claims);
        Assert.Contains("precios.revert", claims);
        Assert.DoesNotContain("precios.create", claims);
        Assert.DoesNotContain("precios.update", claims);
        Assert.DoesNotContain("precios.delete", claims);
    }

    [Fact]
    public async Task Gerente_VeYBajaProductos_SinEditarlos_NiCambiarPreciosPorPlanilla()
    {
        // Q-13 y N-34 (T5): ve el catálogo y baja sus planillas de consulta; la planilla de precios (D6) no le llega por el bloque «precios».
        var claims = await ClaimsDelRolAsync(Roles.Gerente);

        Assert.Contains("productos.view", claims);
        Assert.Contains("productos.export", claims);
        Assert.DoesNotContain("productos.update", claims);
        Assert.DoesNotContain("productos.importar", claims);
        Assert.DoesNotContain("precios.importar", claims);
    }

    [Theory]
    [InlineData(Roles.SuperAdmin)]
    [InlineData(Roles.Administrador)]
    public async Task SuperAdminYAdministrador_CambianPreciosPorPlanilla(string rol)
    {
        // D6: «Planillas: cambiar precios por planilla» solo en SuperAdmin y Administrador en una instalación nueva.
        var claims = await ClaimsDelRolAsync(rol);

        Assert.Contains("precios.importar", claims);
        Assert.Contains("precios.apply", claims);
    }

    [Theory]
    [InlineData(Roles.Vendedor)]
    [InlineData(Roles.Cajero)]
    [InlineData(Roles.Contador)]
    [InlineData(Roles.Repositor)]
    [InlineData(Roles.Tecnico)]
    public async Task ElRestoDeLosRoles_NoCambiaPreciosPorPlanilla(string rol)
    {
        var claims = await ClaimsDelRolAsync(rol);

        Assert.DoesNotContain("precios.importar", claims);
    }

    [Theory]
    [InlineData("Cajero")]
    [InlineData("Contador")]
    public async Task CajeroYContador_SoloVenMora(string rol)
    {
        var claims = await ClaimsDelRolAsync(rol);

        Assert.Contains("mora.view", claims);
        Assert.DoesNotContain("mora.manage", claims);
        Assert.DoesNotContain("mora.config", claims);
    }

    [Fact]
    public async Task Vendedor_NoRecibeMoraNiPreciosPorDefecto()
    {
        var claims = await ClaimsDelRolAsync(Roles.Vendedor);

        Assert.DoesNotContain(claims, c => c.StartsWith("mora.") || c.StartsWith("precios."));
    }
}
