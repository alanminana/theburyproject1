using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Q-43: el permiso «importar» de Clientes, Proveedores y Productos sirve para «Subir planilla», que crea y cambia. Solo cambió su
/// nombre visible: la clave es la misma y el seeder, al arrancar, actualiza el nombre en una base que ya tenía el de antes, sin
/// migración, sin duplicar la acción y sin quitarle el permiso a ningún rol.
/// </summary>
public class RolesPermisosSeederPlanillasTests : IDisposable
{
    private const string NombreNuevo = "Planillas: subir planillas (crear o cambiar datos)";
    private const string NombreDeAntes = "Planillas: cambiar datos por planilla";
    private static readonly string[] Modulos = ["clientes", "proveedores", "productos"];

    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;

    public RolesPermisosSeederPlanillasTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task Seed_LlamaAlPermisoDePlanillas_SubirPlanillas_EnLosTresMaestros()
    {
        await SembrarAsync();

        var acciones = await AccionesImportarAsync();
        Assert.Equal(Modulos.Order(), acciones.Select(a => a.Modulo.Clave).Order());
        Assert.All(acciones, a => Assert.Equal(NombreNuevo, a.Nombre));
    }

    [Fact]
    public async Task Seed_EnUnaBaseConElNombreDeAntes_LoActualiza_SinDuplicarNiQuitarPermisos()
    {
        await SembrarAsync();
        foreach (var accion in await AccionesImportarAsync())
            accion.Nombre = NombreDeAntes;
        await _context.SaveChangesAsync();
        var acciones = await _context.AccionesModulo.IgnoreQueryFilters().CountAsync();
        var permisos = await PermisosImportarAsync();
        Assert.NotEmpty(permisos);

        _context.ChangeTracker.Clear();
        await SembrarAsync();
        _context.ChangeTracker.Clear();

        Assert.All(await AccionesImportarAsync(), a => Assert.Equal(NombreNuevo, a.Nombre));
        Assert.Equal(acciones, await _context.AccionesModulo.IgnoreQueryFilters().CountAsync());
        Assert.Equal(permisos, await PermisosImportarAsync());
    }

    private Task<List<TheBuryProject.Models.Entities.AccionModulo>> AccionesImportarAsync() => _context.AccionesModulo
        .Include(a => a.Modulo)
        .Where(a => Modulos.Contains(a.Modulo.Clave) && a.Clave == "importar")
        .ToListAsync();

    private Task<List<string>> PermisosImportarAsync() => _context.RolPermisos
        .Where(rp => !rp.IsDeleted && rp.ClaimValue.EndsWith(".importar") && !rp.ClaimValue.StartsWith("precios."))
        .OrderBy(rp => rp.RoleId).ThenBy(rp => rp.ClaimValue)
        .Select(rp => rp.RoleId + "|" + rp.ClaimValue)
        .ToListAsync();

    private async Task SembrarAsync()
    {
        var roleManager = new RoleManager<IdentityRole>(
            new RoleStore<IdentityRole>(_context),
            Array.Empty<IRoleValidator<IdentityRole>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            NullLogger<RoleManager<IdentityRole>>.Instance);

        await RolesPermisosSeeder.SeedAsync(_context, roleManager);
    }
}
