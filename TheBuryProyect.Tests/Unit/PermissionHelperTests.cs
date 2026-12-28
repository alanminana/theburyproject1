using System.Security.Claims;
using TheBuryProject.Helpers;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Tests unitarios para PermissionHelper.
/// Función pura — no requiere base de datos ni infraestructura.
/// Cubre TienePermiso, TieneCualquierPermiso, TieneTodosLosPermisos,
/// ObtenerPermisos y EsSuperAdmin.
/// </summary>
public class PermissionHelperTests
{
    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private static ClaimsPrincipal UserAutenticado(string? role = null, string? permissionClaim = null)
    {
        var claims = new List<Claim>();
        if (permissionClaim != null)
            claims.Add(new Claim("Permission", permissionClaim));

        var identity = new ClaimsIdentity(claims, "TestAuth");
        if (role != null)
            identity.AddClaim(new Claim(ClaimTypes.Role, role));

        return new ClaimsPrincipal(identity);
    }

    private static ClaimsPrincipal UserNoAutenticado()
        => new ClaimsPrincipal(new ClaimsIdentity()); // no authentication type = not authenticated

    // =========================================================================
    // TienePermiso
    // =========================================================================

    [Fact]
    public void TienePermiso_UserNull_RetornaFalse()
    {
        Assert.False(((ClaimsPrincipal)null!).TienePermiso("ventas", "view"));
    }

    [Fact]
    public void TienePermiso_UserNoAutenticado_RetornaFalse()
    {
        Assert.False(UserNoAutenticado().TienePermiso("ventas", "view"));
    }

    [Fact]
    public void TienePermiso_SuperAdmin_RetornaTrueSinClaim()
    {
        var user = UserAutenticado(role: "SuperAdmin");
        Assert.True(user.TienePermiso("ventas", "view"));
    }

    [Fact]
    public void TienePermiso_ConClaimCorrecto_RetornaTrue()
    {
        var user = UserAutenticado(permissionClaim: "ventas.view");
        Assert.True(user.TienePermiso("ventas", "view"));
    }

    [Fact]
    public void TienePermiso_SinClaimCorrecto_RetornaFalse()
    {
        var user = UserAutenticado(permissionClaim: "clientes.view");
        Assert.False(user.TienePermiso("ventas", "view"));
    }

    // =========================================================================
    // TieneCualquierPermiso
    // =========================================================================

    [Fact]
    public void TieneCualquierPermiso_UserNull_RetornaFalse()
    {
        Assert.False(((ClaimsPrincipal)null!).TieneCualquierPermiso(("ventas", "view")));
    }

    [Fact]
    public void TieneCualquierPermiso_SuperAdmin_RetornaTrue()
    {
        var user = UserAutenticado(role: "SuperAdmin");
        Assert.True(user.TieneCualquierPermiso(("ventas", "view"), ("clientes", "delete")));
    }

    [Fact]
    public void TieneCualquierPermiso_TieneUnoDeLosDos_RetornaTrue()
    {
        var user = UserAutenticado(permissionClaim: "clientes.view");
        Assert.True(user.TieneCualquierPermiso(("ventas", "view"), ("clientes", "view")));
    }

    [Fact]
    public void TieneCualquierPermiso_NoTieneNinguno_RetornaFalse()
    {
        var user = UserAutenticado(permissionClaim: "reportes.view");
        Assert.False(user.TieneCualquierPermiso(("ventas", "view"), ("clientes", "view")));
    }

    // =========================================================================
    // TieneTodosLosPermisos
    // =========================================================================

    [Fact]
    public void TieneTodosLosPermisos_UserNull_RetornaFalse()
    {
        Assert.False(((ClaimsPrincipal)null!).TieneTodosLosPermisos(("ventas", "view")));
    }

    [Fact]
    public void TieneTodosLosPermisos_SuperAdmin_RetornaTrue()
    {
        var user = UserAutenticado(role: "SuperAdmin");
        Assert.True(user.TieneTodosLosPermisos(("ventas", "view"), ("clientes", "delete")));
    }

    [Fact]
    public void TieneTodosLosPermisos_TieneTodos_RetornaTrue()
    {
        var identity = new ClaimsIdentity(new[]
        {
            new Claim("Permission", "ventas.view"),
            new Claim("Permission", "clientes.view")
        }, "TestAuth");
        var user = new ClaimsPrincipal(identity);

        Assert.True(user.TieneTodosLosPermisos(("ventas", "view"), ("clientes", "view")));
    }

    [Fact]
    public void TieneTodosLosPermisos_FaltaUno_RetornaFalse()
    {
        var user = UserAutenticado(permissionClaim: "ventas.view");
        Assert.False(user.TieneTodosLosPermisos(("ventas", "view"), ("clientes", "view")));
    }

    // =========================================================================
    // ObtenerPermisos
    // =========================================================================

    [Fact]
    public void ObtenerPermisos_UserNull_RetornaVacio()
    {
        var resultado = ((ClaimsPrincipal)null!).ObtenerPermisos();
        Assert.Empty(resultado);
    }

    [Fact]
    public void ObtenerPermisos_ConClaims_RetornaOrdenados()
    {
        var identity = new ClaimsIdentity(new[]
        {
            new Claim("Permission", "ventas.view"),
            new Claim("Permission", "clientes.create"),
            new Claim("Permission", "ventas.view") // duplicate
        }, "TestAuth");
        var user = new ClaimsPrincipal(identity);

        var resultado = user.ObtenerPermisos().ToList();

        Assert.Equal(2, resultado.Count); // deduplicated
        Assert.Equal("clientes.create", resultado[0]); // ordered
        Assert.Equal("ventas.view", resultado[1]);
    }

    // =========================================================================
    // EsSuperAdmin
    // =========================================================================

    [Fact]
    public void EsSuperAdmin_UserNull_RetornaFalse()
    {
        Assert.False(((ClaimsPrincipal)null!).EsSuperAdmin());
    }

    [Fact]
    public void EsSuperAdmin_ConRolSuperAdmin_RetornaTrue()
    {
        var user = UserAutenticado(role: "SuperAdmin");
        Assert.True(user.EsSuperAdmin());
    }

    [Fact]
    public void EsSuperAdmin_ConOtroRol_RetornaFalse()
    {
        var user = UserAutenticado(role: "Admin");
        Assert.False(user.EsSuperAdmin());
    }

    // =========================================================================
    // PuedeAjustarStock / PuedeGenerarOrdenCompra (rediseño de Catálogo, 2026-12-28)
    // El controlador de destino exige el permiso de ver en la clase y el de crear en la acción: con uno solo, el botón terminaría en 403.
    // =========================================================================

    private static ClaimsPrincipal UserConPermisos(params string[] permisos)
        => new(new ClaimsIdentity(permisos.Select(p => new Claim("Permission", p)), "TestAuth"));

    [Theory]
    [InlineData(new[] { "movimientos.view", "movimientos.create" }, true)]
    [InlineData(new[] { "movimientos.create" }, false)]
    [InlineData(new[] { "movimientos.view" }, false)]
    public void PuedeAjustarStock_RequiereVerYCrearMovimientos(string[] permisos, bool esperado)
        => Assert.Equal(esperado, UserConPermisos(permisos).PuedeAjustarStock());

    [Theory]
    [InlineData(new[] { "ordenescompra.view", "ordenescompra.create" }, true)]
    [InlineData(new[] { "ordenescompra.create" }, false)]
    [InlineData(new[] { "ordenescompra.view" }, false)]
    public void PuedeGenerarOrdenCompra_RequiereVerYCrearOrdenes(string[] permisos, bool esperado)
        => Assert.Equal(esperado, UserConPermisos(permisos).PuedeGenerarOrdenCompra());

    [Fact]
    public void PuedeAjustarStockYOrdenCompra_SuperAdminSiempre()
    {
        var user = UserAutenticado(role: "SuperAdmin");
        Assert.True(user.PuedeAjustarStock());
        Assert.True(user.PuedeGenerarOrdenCompra());
    }

    // Las vistas de Inventario muestran «Ajustar stock» y «Generar orden de compra» con los helpers, no con el permiso de crear solo.
    [Theory]
    [InlineData("Views/Catalogo")]
    [InlineData("Views/AlertaStock")]
    [InlineData("Views/Producto")]
    [InlineData("Views/MovimientoStock")]
    public void VistasDeInventario_NoCondicionanAjusteNiCompraSoloConCrear(string carpeta)
    {
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (raiz != null && !File.Exists(Path.Combine(raiz.FullName, "TheBuryProyect.csproj")))
            raiz = raiz.Parent;
        Assert.NotNull(raiz);
        var vistas = Directory.GetFiles(Path.Combine(raiz.FullName, carpeta.Replace('/', Path.DirectorySeparatorChar)), "*.cshtml", SearchOption.AllDirectories);
        Assert.NotEmpty(vistas);
        foreach (var vista in vistas)
        {
            var marcado = File.ReadAllText(vista);
            Assert.DoesNotContain("TienePermiso(\"movimientos\", \"create\")", marcado);
            Assert.DoesNotContain("TienePermiso(\"ordenescompra\", \"create\")", marcado);
        }
    }
}
