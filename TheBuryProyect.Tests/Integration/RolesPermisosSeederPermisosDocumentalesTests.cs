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
/// otorga por EQUIVALENCIA (misma regla que scripts/sql/def01-permisos-documentales.sql): los recibe cualquier rol, del sistema o propio,
/// que tenga vigente el permiso con el que ya hacía la acción (clientes.update o documentos.generate). Así nadie gana ni pierde acceso, en
/// una base nueva o en una existente con roles ajustados. Un permiso quitado desde Seguridad no se revive.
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
    public async Task Seed_UnRolPropioRecibePorEquivalenciaSoloLoQueYaPodiaHacer()
    {
        await SembrarAsync();
        var conEquivalentes = await CrearRolPropioAsync("PropioDef01", ("clientes", "update"), ("documentos", "generate"));
        var soloVer = await CrearRolPropioAsync("PropioDef01Ver", ("clientes", "view"), ("documentos", "view"));

        await SembrarAsync();

        Assert.Equal(
            new[] { "clientes.deletedocs", "clientes.rejectdocs", "clientes.update", "clientes.verifydocs", "documentos.generate", "documentos.regeneratesigned" },
            await ClaimsActivosPorIdAsync(conEquivalentes));
        Assert.Equal(new[] { "clientes.view", "documentos.view" }, await ClaimsActivosPorIdAsync(soloVer));
    }

    // Revisión de Codex (cand2): una base anterior a DEF-01 en la que el propietario le quitó «clientes.update» o
    // «documentos.generate» a un rol del sistema. Al correr el sembrador (servicio migrate) ese rol no debe ganar la acción.
    [Theory]
    [InlineData(Roles.Vendedor, "clientes.update", new[] { "clientes.verifydocs", "clientes.rejectdocs", "clientes.deletedocs" })]
    [InlineData(Roles.Vendedor, "documentos.generate", new[] { "documentos.regeneratesigned" })]
    [InlineData(Roles.Gerente, "clientes.update", new[] { "clientes.verifydocs", "clientes.rejectdocs", "clientes.deletedocs" })]
    [InlineData(Roles.Administrador, "documentos.generate", new[] { "documentos.regeneratesigned" })]
    public async Task Reseed_EnUnaBaseAnteriorUnRolSinElEquivalenteNoGanaElPermisoNuevo(string rol, string equivalente, string[] nuevos)
    {
        await SembrarAsync();
        var roleId = await _context.Roles.Where(r => r.Name == rol).Select(r => r.Id).SingleAsync();
        await SimularBaseAnteriorADef01Async();

        var quitado = await _context.RolPermisos.SingleAsync(rp => rp.RoleId == roleId && rp.ClaimValue == equivalente && !rp.IsDeleted);
        quitado.IsDeleted = true;
        await _context.SaveChangesAsync();

        await SembrarAsync();

        _context.ChangeTracker.Clear();
        var claims = await ClaimsActivosPorIdAsync(roleId);
        Assert.DoesNotContain(equivalente, claims);
        foreach (var nuevo in nuevos)
            Assert.DoesNotContain(nuevo, claims);
    }

    [Theory]
    [InlineData(Roles.Vendedor)]
    [InlineData(Roles.Gerente)]
    [InlineData(Roles.Administrador)]
    public async Task Reseed_EnUnaBaseAnteriorQuienTieneElEquivalenteRecibeLosPermisosNuevos(string rol)
    {
        await SembrarAsync();
        var roleId = await _context.Roles.Where(r => r.Name == rol).Select(r => r.Id).SingleAsync();
        await SimularBaseAnteriorADef01Async();

        await SembrarAsync();

        var claims = await ClaimsActivosPorIdAsync(roleId);
        foreach (var (nuevo, _) in Equivalencias)
            Assert.Contains(nuevo, claims);
    }

    // Una base sembrada antes de DEF-01 no tiene ninguna fila de los permisos nuevos.
    private async Task SimularBaseAnteriorADef01Async()
    {
        var nuevos = Equivalencias.Select(e => e.Nuevo).ToArray();
        _context.RolPermisos.RemoveRange(await _context.RolPermisos.IgnoreQueryFilters().Where(rp => nuevos.Contains(rp.ClaimValue)).ToListAsync());
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }

    private async Task<string> CrearRolPropioAsync(string nombre, params (string Modulo, string Accion)[] permisos)
    {
        var rol = new IdentityRole { Id = Guid.NewGuid().ToString(), Name = nombre, NormalizedName = nombre.ToUpperInvariant() };
        _context.Roles.Add(rol);
        foreach (var (modulo, accionClave) in permisos)
        {
            var accion = await _context.AccionesModulo.Include(a => a.Modulo).SingleAsync(a => a.Modulo.Clave == modulo && a.Clave == accionClave);
            _context.RolPermisos.Add(new RolPermiso { RoleId = rol.Id, ModuloId = accion.ModuloId, AccionId = accion.Id, ClaimValue = $"{modulo}.{accionClave}" });
        }
        await _context.SaveChangesAsync();
        return rol.Id;
    }

    private async Task<string[]> ClaimsActivosPorIdAsync(string roleId) =>
        (await _context.RolPermisos.Where(rp => rp.RoleId == roleId && !rp.IsDeleted).Select(rp => rp.ClaimValue).ToListAsync())
            .OrderBy(c => c, StringComparer.Ordinal).ToArray();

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
