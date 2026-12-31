using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Configuración → Inicio (/Configuracion): se entra con el permiso de cualquier sección. Con secciones de dos grupos o más muestra
/// lo que falta y el mapa; con un solo grupo lleva a su primera sección; sin ninguna, acceso denegado. El menú de usuario la
/// ofrece solo a quien puede abrir algo.
/// </summary>
[Collection("HttpIntegration.1")]
public class ConfiguracionInicioHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly string _sfx = Guid.NewGuid().ToString("N")[..8];

    public ConfiguracionInicioHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await RolesPermisosSeeder.SeedAsync(context, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task SuperAdmin_VeInicio_ConElMapaYLaEntradaDelMenu()
    {
        using var client = _factory.CreateAuthenticatedClient();

        using var resp = await client.GetAsync("/Configuracion");
        var html = await resp.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Contains("data-cfg-inicio", html);
        foreach (var grupo in new[] { "ventas-cobros", "dolar", "creditos-mora", "datos-documentos" })
            Assert.Contains($"id=\"cfg-grupo-{grupo}\"", html);
        Assert.Contains("href=\"/DocumentosConfig/Empresa\"", html);
        Assert.Contains("href=\"/Configuracion\"", html); // menú de usuario y pestaña Inicio
        // Una base de prueba sin recargo general: se avisa y se ofrece el lugar donde se carga.
        Assert.Contains("Falta configurar", html);
        Assert.Contains("href=\"/ConfiguracionPago/CreditoPersonal#recargo-general\"", html);
    }

    [Fact]
    public async Task ConUnSoloGrupo_LlevaASuPrimeraSeccion()
    {
        using var client = await ClienteConPermisosAsync("documentos.managerules");

        using var resp = await client.GetAsync("/Configuracion");

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/DocumentosConfig", resp.Headers.Location?.ToString());
    }

    // Sin configuracion.view ya hay entrada: antes, quien tenía solo Documentos y Dólar no veía «Configuración» en el menú.
    [Fact]
    public async Task SinElPermisoGeneral_ConDosAreas_EntraAInicio_YSoloVeLoSuyo()
    {
        using var client = await ClienteConPermisosAsync("documentos.managerules", "moneda.view");

        using var resp = await client.GetAsync("/Configuracion");
        var html = await resp.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Contains("href=\"/Configuracion\"", html);
        Assert.Contains("href=\"/DocumentosConfig\"", html);
        Assert.DoesNotContain("href=\"/ConfiguracionPago/MediosPago\"", html);
        Assert.DoesNotContain("recargo general", html);
        Assert.DoesNotContain(">Configurar<", html);
    }

    [Fact]
    public async Task SinNingunaSeccion_AccesoDenegado_YSinEntradaEnElMenu()
    {
        using var client = await ClienteConPermisosAsync("ventas.view");

        using var resp = await client.GetAsync("/Configuracion");
        Assert.True(resp.StatusCode is HttpStatusCode.Forbidden
            || (resp.Headers.Location?.ToString().Contains("AccessDenied", StringComparison.OrdinalIgnoreCase) ?? false),
            $"Debía negarse y fue HTTP {(int)resp.StatusCode}.");

        using var otra = await client.GetAsync("/Venta");
        Assert.Equal(HttpStatusCode.OK, otra.StatusCode);
        Assert.DoesNotContain("href=\"/Configuracion\"", await otra.Content.ReadAsStringAsync());
    }

    private async Task<HttpClient> ClienteConPermisosAsync(params string[] permisos)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var nombre = $"CfgIni_{string.Join("_", permisos.Select(p => p.Replace('.', '-')))}_{_sfx}";
        var roleId = Guid.NewGuid().ToString();
        context.Roles.Add(new IdentityRole { Id = roleId, Name = nombre, NormalizedName = nombre.ToUpperInvariant() });
        await context.SaveChangesAsync();
        foreach (var claim in permisos)
        {
            var partes = claim.Split('.', 2);
            var accion = await context.AccionesModulo.Include(a => a.Modulo)
                .SingleAsync(a => a.Modulo.Clave == partes[0] && a.Clave == partes[1]);
            context.RolPermisos.Add(new RolPermiso
            {
                RoleId = roleId, ModuloId = accion.ModuloId, AccionId = accion.Id,
                ClaimValue = claim, IsDeleted = false, RowVersion = new byte[8]
            });
        }
        await context.SaveChangesAsync();

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = $"u_{nombre}", Email = $"u_{nombre}@test.com", EmailConfirmed = true, Activo = true };
        Assert.True((await userManager.CreateAsync(user, "Test123!")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, nombre)).Succeeded);
        return _factory.CreateClientWithUserId(user.Id);
    }
}
