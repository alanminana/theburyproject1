using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Integration;

public class UsuarioServiceUpdateTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly UsuarioService _service;

    public UsuarioServiceUpdateTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        var roleStore = new RoleStore<IdentityRole>(_context);
        _roleManager = new RoleManager<IdentityRole>(
            roleStore,
            new[] { new RoleValidator<IdentityRole>() },
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            NullLogger<RoleManager<IdentityRole>>.Instance);

        var userStore = new UserStore<ApplicationUser>(_context);
        _userManager = new UserManager<ApplicationUser>(
            userStore,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            NullLogger<UserManager<ApplicationUser>>.Instance);

        _service = new UsuarioService(_userManager, _context, Microsoft.Extensions.Logging.Abstractions.NullLogger<TheBuryProject.Services.UsuarioService>.Instance);
    }

    public void Dispose()
    {
        _userManager.Dispose();
        _roleManager.Dispose();
        _context.Dispose();
        _connection.Dispose();
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private async Task<ApplicationUser> SeedUser(string userName, string email, bool activo = true)
    {
        var user = new ApplicationUser
        {
            UserName = userName,
            Email = email,
            Activo = activo,
            Nombre = "Test",
            Apellido = "User"
        };
        var result = await _userManager.CreateAsync(user, "Test123!");
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));
        return user;
    }

    private async Task SeedRole(string roleName)
    {
        var result = await _roleManager.CreateAsync(new IdentityRole(roleName));
        Assert.True(result.Succeeded);
    }

    private UsuarioUpdateRequest BuildRequest(ApplicationUser user, List<string>? roles = null)
    {
        return new UsuarioUpdateRequest
        {
            UserId = user.Id,
            UserName = user.UserName!,
            Email = user.Email!,
            Nombre = user.Nombre,
            Apellido = user.Apellido,
            Telefono = user.Telefono,
            SucursalId = user.SucursalId,
            SucursalNombre = user.Sucursal,
            Activo = user.Activo,
            RolesDeseados = roles ?? [],
            RowVersion = user.RowVersion,
            EditadoPor = "admin-test"
        };
    }

    // -------------------------------------------------------------------------
    // 1. Actualiza datos básicos del usuario
    // -------------------------------------------------------------------------

    [Fact]
    public async Task UpdateUsuario_ActualizaDatosBasicos()
    {
        var user = await SeedUser("juan", "juan@test.com");

        var request = BuildRequest(user);
        request = request with
        {
            UserName = "juan_updated",
            Email = "juan_new@test.com",
            Nombre = "Juan",
            Apellido = "Pérez"
        };

        var result = await _service.UpdateUsuarioAsync(request);

        Assert.True(result.Ok);

        var updated = await _userManager.FindByIdAsync(user.Id);
        Assert.Equal("juan_updated", updated!.UserName);
        Assert.Equal("juan_new@test.com", updated.Email);
        Assert.Equal("Juan", updated.Nombre);
        Assert.Equal("Pérez", updated.Apellido);
    }

    [Fact]
    public async Task UpdateUsuario_RowVersionVieja_DevuelveConflictoYNoModifica()
    {
        var user = await SeedUser("conflicto", "conflicto@test.com");

        var request = BuildRequest(user) with
        {
            Nombre = "Pisado",
            RowVersion = new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 }
        };

        var result = await _service.UpdateUsuarioAsync(request);

        Assert.False(result.Ok);
        Assert.True(result.ConcurrencyConflict);
        _context.ChangeTracker.Clear();
        var persisted = await _userManager.FindByIdAsync(user.Id);
        Assert.Equal("Test", persisted!.Nombre);
    }

    [Fact]
    public async Task UpdateUsuario_SinRowVersion_DevuelveConflicto()
    {
        var user = await SeedUser("sinversion", "sinversion@test.com");

        var result = await _service.UpdateUsuarioAsync(BuildRequest(user) with { RowVersion = null! });

        Assert.True(result.ConcurrencyConflict);
    }

    // -------------------------------------------------------------------------
    // 2. Asigna roles correctamente
    // -------------------------------------------------------------------------

    [Fact]
    public async Task UpdateUsuario_AsignaRoles()
    {
        var user = await SeedUser("maria", "maria@test.com");
        await SeedRole("Admin");
        await SeedRole("Vendedor");

        var request = BuildRequest(user, ["Admin", "Vendedor"]);

        var result = await _service.UpdateUsuarioAsync(request);

        Assert.True(result.Ok);

        var roles = await _userManager.GetRolesAsync(user);
        Assert.Contains("Admin", roles);
        Assert.Contains("Vendedor", roles);
    }

    // -------------------------------------------------------------------------
    // 3. Remueve roles que ya no están en la lista
    // -------------------------------------------------------------------------

    [Fact]
    public async Task UpdateUsuario_RemueveRolesNoDeseados()
    {
        var user = await SeedUser("pedro", "pedro@test.com");
        await SeedRole("Admin");
        await SeedRole("Cajero");
        await _userManager.AddToRoleAsync(user, "Admin");
        await _userManager.AddToRoleAsync(user, "Cajero");

        // Refresh RowVersion after role changes
        await _context.Entry(user).ReloadAsync();

        var request = BuildRequest(user, ["Admin"]); // Solo Admin, sin Cajero

        var result = await _service.UpdateUsuarioAsync(request);

        Assert.True(result.Ok);

        var roles = await _userManager.GetRolesAsync(user);
        Assert.Contains("Admin", roles);
        Assert.DoesNotContain("Cajero", roles);
    }

    // -------------------------------------------------------------------------
    // 4. Tracking de desactivación
    // -------------------------------------------------------------------------

    [Fact]
    public async Task UpdateUsuario_DesactivaConTracking()
    {
        var user = await SeedUser("carlos", "carlos@test.com", activo: true);

        var request = BuildRequest(user) with { Activo = false, PuedeCambiarActivo = true };

        var result = await _service.UpdateUsuarioAsync(request);

        Assert.True(result.Ok);

        var updated = await _userManager.FindByIdAsync(user.Id);
        Assert.False(updated!.Activo);
        Assert.NotNull(updated.FechaDesactivacion);
        Assert.Equal("admin-test", updated.DesactivadoPor);
    }

    // -------------------------------------------------------------------------
    // 5. Tracking de reactivación
    // -------------------------------------------------------------------------

    [Fact]
    public async Task UpdateUsuario_ReactivaLimpiaTracking()
    {
        var user = await SeedUser("lucia", "lucia@test.com", activo: false);
        user.FechaDesactivacion = DateTime.UtcNow.AddDays(-5);
        user.DesactivadoPor = "otro-admin";
        user.MotivoDesactivacion = "motivo previo";
        await _userManager.UpdateAsync(user);
        await _context.Entry(user).ReloadAsync();

        var request = BuildRequest(user) with { Activo = true, PuedeCambiarActivo = true };

        var result = await _service.UpdateUsuarioAsync(request);

        Assert.True(result.Ok);

        var updated = await _userManager.FindByIdAsync(user.Id);
        Assert.True(updated!.Activo);
        Assert.Null(updated.FechaDesactivacion);
        Assert.Null(updated.DesactivadoPor);
        Assert.Null(updated.MotivoDesactivacion);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateUsuario_SinPermisoDeActivo_RechazaSinGuardarNada(bool activo)
    {
        var user = await SeedUser("sinpermiso", "sinpermiso@test.com", activo: activo);

        var result = await _service.UpdateUsuarioAsync(BuildRequest(user) with { Activo = !activo, Nombre = "Cambiado" });

        Assert.True(result.CambioDeActivoDenegado);
        Assert.False(result.Ok);
        await _context.SaveChangesAsync(); // nada quedó pendiente en el contexto
        var guardado = await _context.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id);
        Assert.Equal(activo, guardado.Activo);
        Assert.NotEqual("Cambiado", guardado.Nombre);
    }

    /// <summary>Otra operación desactivó la cuenta después de que el contexto la cargó: la decisión usa lo guardado, no la copia rastreada.</summary>
    [Fact]
    public async Task UpdateUsuario_SinPermisoDeActivo_DecideContraElValorGuardado()
    {
        var user = await SeedUser("releido", "releido@test.com", activo: true);
        var request = BuildRequest(user);
        await _context.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Activo, false));
        Assert.True((await _userManager.FindByIdAsync(user.Id))!.Activo);

        var result = await _service.UpdateUsuarioAsync(request);

        Assert.True(result.CambioDeActivoDenegado);
        Assert.False((await _context.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id)).Activo);
    }

    // -------------------------------------------------------------------------
    // 6. Usuario no encontrado retorna error
    // -------------------------------------------------------------------------

    [Fact]
    public async Task UpdateUsuario_UsuarioNoExiste_RetornaError()
    {
        var request = new UsuarioUpdateRequest
        {
            UserId = "inexistente",
            UserName = "x",
            Email = "x@test.com",
            RolesDeseados = [],
            RowVersion = [1, 2, 3],
            EditadoPor = "admin"
        };

        var result = await _service.UpdateUsuarioAsync(request);

        Assert.False(result.Ok);
        Assert.NotEmpty(result.Errors);
    }

    // -------------------------------------------------------------------------
    // 7. Atomicidad: update + roles en misma transacción
    // -------------------------------------------------------------------------

    [Fact]
    public async Task UpdateUsuario_ActualizaDatosYRolesAtomicamente()
    {
        var user = await SeedUser("atomico", "atomico@test.com");
        await SeedRole("Gerente");

        var request = BuildRequest(user, ["Gerente"]) with
        {
            UserName = "atomico_v2",
            Nombre = "Atómico",
            Activo = true
        };

        var result = await _service.UpdateUsuarioAsync(request);

        Assert.True(result.Ok);

        var updated = await _userManager.FindByIdAsync(user.Id);
        Assert.Equal("atomico_v2", updated!.UserName);
        Assert.Equal("Atómico", updated.Nombre);

        var roles = await _userManager.GetRolesAsync(updated);
        Assert.Single(roles);
        Assert.Equal("Gerente", roles[0]);
    }

    // =========================================================================
    // GetUsuariosConRolesAsync
    // =========================================================================

    [Fact]
    public async Task GetUsuariosConRoles_SinInactivos_DevuelveSoloActivos()
    {
        await SeedUser("usr_activo", "ua@test.com", activo: true);
        await SeedUser("usr_inactivo", "ui@test.com", activo: false);

        var lista = await _service.GetUsuariosConRolesAsync(incluirInactivos: false);

        Assert.All(lista, u => Assert.True(u.Activo));
    }

    [Fact]
    public async Task GetUsuariosConRoles_IncluyendoInactivos_DevuelveTodos()
    {
        await SeedUser("usr_a", "ua2@test.com", activo: true);
        await SeedUser("usr_i", "ui2@test.com", activo: false);

        var lista = await _service.GetUsuariosConRolesAsync(incluirInactivos: true);

        Assert.Equal(2, lista.Count);
    }

    [Fact]
    public async Task GetUsuariosConRoles_UsuarioConRol_DevuelveRolEnLista()
    {
        var user = await SeedUser("conrol", "conrol@test.com");
        await SeedRole("Vendedor");
        await _userManager.AddToRoleAsync(user, "Vendedor");

        var lista = await _service.GetUsuariosConRolesAsync();

        var resumen = lista.First(u => u.UserName == "conrol");
        Assert.Contains("Vendedor", resumen.Roles);
    }

    // =========================================================================
    // ValidarUnicidadUsuarioAsync
    // =========================================================================

    [Fact]
    public async Task ValidarUnicidad_UserNameYEmailLibres_SinErrores()
    {
        var errors = await _service.ValidarUnicidadUsuarioAsync(
            "nuevo-id", "nuevouser", "nuevo@test.com");

        Assert.Empty(errors);
    }

    [Fact]
    public async Task ValidarUnicidad_UserNameOcupado_RetornaError()
    {
        await SeedUser("ocupado", "libre@test.com");

        var errors = await _service.ValidarUnicidadUsuarioAsync(
            "otro-id", "ocupado", "diferente@test.com");

        Assert.Single(errors);
        Assert.Equal("UserName", errors[0].Campo);
    }

    [Fact]
    public async Task ValidarUnicidad_EmailOcupado_RetornaError()
    {
        await SeedUser("libre2", "ocupado@test.com");

        var errors = await _service.ValidarUnicidadUsuarioAsync(
            "otro-id", "libreuser", "ocupado@test.com");

        Assert.Single(errors);
        Assert.Equal("Email", errors[0].Campo);
    }

    [Fact]
    public async Task ValidarUnicidad_MismoUsuario_SinErrores()
    {
        // El mismo user puede tener su propio userName/email sin conflicto
        var user = await SeedUser("mismouser", "mismo@test.com");

        var errors = await _service.ValidarUnicidadUsuarioAsync(
            user.Id, "mismouser", "mismo@test.com");

        Assert.Empty(errors);
    }

    // =========================================================================
    // GetUsuarioSelectListAsync
    // =========================================================================

    [Fact]
    public async Task GetUsuarioSelectList_SinUsuarios_RetornaVacio()
    {
        var lista = await _service.GetUsuarioSelectListAsync();
        Assert.Empty(lista);
    }

    [Fact]
    public async Task GetUsuarioSelectList_ConUsuarios_DevuelveIdYUsername()
    {
        var user = await SeedUser("vendedor1", "v1@test.com");

        var lista = await _service.GetUsuarioSelectListAsync();

        Assert.Single(lista);
        Assert.Equal(user.Id, lista[0].Id);
        Assert.Equal("vendedor1", lista[0].UserName);
    }

    [Fact]
    public async Task GetUsuarioSelectList_OrdenadoPorUsername()
    {
        await SeedUser("zzz_user", "zzz@test.com");
        await SeedUser("aaa_user", "aaa@test.com");

        var lista = await _service.GetUsuarioSelectListAsync();

        Assert.Equal("aaa_user", lista[0].UserName);
        Assert.Equal("zzz_user", lista[1].UserName);
    }

    // =========================================================================
    // GetUsuariosPorRolAsync
    // =========================================================================

    [Fact]
    public async Task GetUsuariosPorRol_RolVacio_DevuelveVacio()
    {
        await SeedRole("SinMiembros");

        var lista = await _service.GetUsuariosPorRolAsync("SinMiembros");

        Assert.Empty(lista);
    }

    [Fact]
    public async Task GetUsuariosPorRol_ConUsuariosEnRol_DevuelveEsos()
    {
        var u1 = await SeedUser("rol_user1", "ru1@test.com");
        var u2 = await SeedUser("rol_user2", "ru2@test.com");
        await SeedUser("sin_rol", "sr@test.com");
        await SeedRole("Cajero");
        await _userManager.AddToRoleAsync(u1, "Cajero");
        await _userManager.AddToRoleAsync(u2, "Cajero");

        var lista = await _service.GetUsuariosPorRolAsync("Cajero");

        Assert.Equal(2, lista.Count);
        Assert.All(lista, u => Assert.True(u.Id == u1.Id || u.Id == u2.Id));
    }
}
