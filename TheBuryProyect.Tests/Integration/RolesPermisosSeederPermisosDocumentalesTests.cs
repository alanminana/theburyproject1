using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// DEF-01 (A6): el sembrador declara clientes.verifydocs, clientes.rejectdocs, clientes.deletedocs y documentos.regeneratesigned y los
/// asigna a los roles que ya podían hacer esa acción (clientes.update y documentos.generate), así nadie gana ni pierde acceso en una base
/// nueva. Un permiso quitado desde Seguridad no se revive y los roles propios no los reciben del sembrador (en una base existente los otorga
/// el script scripts/sql/def01-permisos-documentales.sql por equivalencia).
/// </summary>
public class RolesPermisosSeederPermisosDocumentalesTests : IDisposable
{
    private static readonly (string Nuevo, string Equivalente)[] Equivalencias =
    [
        ("clientes.verifydocs", "clientes.update"),
        ("clientes.rejectdocs", "clientes.update"),
        ("clientes.deletedocs", "clientes.update"),
        ("documentos.regeneratesigned", "documentos.generate")
    ];

    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;

    public RolesPermisosSeederPermisosDocumentalesTests()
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

    [Theory]
    [InlineData("clientes", "verifydocs", "Verificar documentos", 11)]
    [InlineData("clientes", "rejectdocs", "Rechazar documentos", 12)]
    [InlineData("clientes", "deletedocs", "Eliminar documentos", 13)]
    [InlineData("documentos", "regeneratesigned", "Regenerar firmados", 9)]
    public async Task Seed_DeclaraLasAccionesNuevas(string modulo, string clave, string nombre, int orden)
    {
        await SembrarAsync();

        var accion = await _context.AccionesModulo.Include(a => a.Modulo).SingleAsync(a => a.Modulo.Clave == modulo && a.Clave == clave);

        Assert.Equal(nombre, accion.Nombre);
        Assert.Equal(orden, accion.Orden);
        Assert.True(accion.Activa);
    }

    [Theory]
    [InlineData(Roles.SuperAdmin, true, true)]
    [InlineData(Roles.Administrador, true, true)]
    [InlineData(Roles.Gerente, true, true)]
    [InlineData(Roles.Vendedor, true, true)]
    [InlineData(Roles.Cajero, false, false)]
    [InlineData(Roles.Repositor, false, false)]
    [InlineData(Roles.Tecnico, false, false)]
    [InlineData(Roles.Contador, false, false)]
    public async Task Seed_AsignaCadaPermisoNuevoAQuienYaTeniaElEquivalente(string rol, bool documentosCliente, bool regenerarFirmados)
    {
        await SembrarAsync();
        var claims = await ClaimsActivosAsync(rol);

        foreach (var (nuevo, equivalente) in Equivalencias)
        {
            var esperado = nuevo.StartsWith("clientes.", StringComparison.Ordinal) ? documentosCliente : regenerarFirmados;
            Assert.True(claims.Contains(nuevo) == esperado, $"{rol}: {nuevo} debería ser {esperado}.");
            Assert.True(claims.Contains(nuevo) == claims.Contains(equivalente), $"{rol}: {nuevo} no coincide con {equivalente}.");
        }
    }

    [Theory]
    [InlineData(Roles.Vendedor, "clientes.verifydocs")]
    [InlineData(Roles.Vendedor, "documentos.regeneratesigned")]
    [InlineData(Roles.Gerente, "clientes.deletedocs")]
    [InlineData(Roles.Gerente, "documentos.regeneratesigned")]
    [InlineData(Roles.Administrador, "clientes.rejectdocs")]
    public async Task Reseed_NoReviveUnPermisoDocumentalQuitadoDesdeSeguridad(string rol, string claim)
    {
        await SembrarAsync();
        var roleId = await _context.Roles.Where(r => r.Name == rol).Select(r => r.Id).SingleAsync();

        // Como lo quita RolService.RemovePermissionFromRoleAsync (baja lógica).
        var permiso = await _context.RolPermisos.SingleAsync(rp => rp.RoleId == roleId && rp.ClaimValue == claim && !rp.IsDeleted);
        permiso.IsDeleted = true;
        await _context.SaveChangesAsync();

        await SembrarAsync();
        await SembrarAsync();

        _context.ChangeTracker.Clear();
        Assert.False(await _context.RolPermisos.AnyAsync(rp => rp.RoleId == roleId && rp.ClaimValue == claim && !rp.IsDeleted),
            $"El sembrador reintrodujo {claim} quitado a {rol}.");
        Assert.Equal(1, await _context.RolPermisos.IgnoreQueryFilters().CountAsync(rp => rp.RoleId == roleId && rp.ClaimValue == claim));
    }

    [Fact]
    public async Task Seed_UnRolPropioNoRecibeLosPermisosNuevosDelSembrador()
    {
        await SembrarAsync();
        var propio = new IdentityRole { Id = Guid.NewGuid().ToString(), Name = "PropioDef01", NormalizedName = "PROPIODEF01" };
        _context.Roles.Add(propio);
        var acciones = await _context.AccionesModulo.Include(a => a.Modulo)
            .Where(a => (a.Modulo.Clave == "clientes" && a.Clave == "update") || (a.Modulo.Clave == "documentos" && a.Clave == "generate"))
            .ToListAsync();
        Assert.Equal(2, acciones.Count);
        _context.RolPermisos.AddRange(acciones.Select(a => new RolPermiso
        {
            RoleId = propio.Id, ModuloId = a.ModuloId, AccionId = a.Id, ClaimValue = $"{a.Modulo.Clave}.{a.Clave}"
        }));
        await _context.SaveChangesAsync();

        await SembrarAsync();

        var claims = await _context.RolPermisos.Where(rp => rp.RoleId == propio.Id && !rp.IsDeleted).Select(rp => rp.ClaimValue).OrderBy(c => c).ToListAsync();
        Assert.Equal(new[] { "clientes.update", "documentos.generate" }, claims);
    }

    private async Task<HashSet<string>> ClaimsActivosAsync(string rol)
    {
        var roleId = await _context.Roles.Where(r => r.Name == rol).Select(r => r.Id).SingleAsync();
        return (await _context.RolPermisos.Where(rp => rp.RoleId == roleId && !rp.IsDeleted).Select(rp => rp.ClaimValue).ToListAsync())
            .ToHashSet(StringComparer.Ordinal);
    }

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
