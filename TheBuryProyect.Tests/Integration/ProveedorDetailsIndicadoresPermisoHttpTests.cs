using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// DEF-008 / N-07: el detalle del proveedor mostraba a cualquiera con <c>proveedores.view</c> cuántas órdenes de compra tiene, cuánto
/// suman y cuántos cheques vigentes se le emitieron. Ahora las órdenes (cantidad y total) exigen <c>ordenescompra.view</c> y los cheques
/// <c>cheques.view</c>; sin el permiso no se muestra el dato.
/// T9-L3: «Le debés» (saldo de la cuenta corriente) es el dato principal solo con <c>cuentasporpagar.view</c> (D11; sin él, «Total en
/// órdenes»), «Cheques vigentes» se muestra solo si hay alguno (D1) y el costo de compra de los productos solo con <c>productos.update</c>,
/// como en el Catálogo (D7: <c>GetProductos</c> ni lo manda sin el permiso).
/// </summary>
[Collection("HttpIntegration.1")]
public class ProveedorDetailsIndicadoresPermisoHttpTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static long _cuit = 30_700_000_000;
    private static int _usuario;
    private int _proveedorId;
    private int _sinMovimientosId;

    // Importes que no aparecen en ninguna otra parte de la página.
    private const decimal TotalOrdenes = 987_654.32m;
    private const string TotalOrdenesTexto = "987.654,32";
    private const decimal Facturado = 123_456.78m;
    private const string SaldoTexto = "123.456,78";
    private const decimal Costo = 4_321.57m;

    public async Task InitializeAsync()
    {
        await factory.SembrarPermisosAsync();
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var proveedor = new Proveedor { Cuit = Interlocked.Increment(ref _cuit).ToString(), RazonSocial = $"Proveedor DEF008 {_cuit}", Activo = true };
        var sinMovimientos = new Proveedor { Cuit = Interlocked.Increment(ref _cuit).ToString(), RazonSocial = $"Proveedor sin movimientos {_cuit}", Activo = true };
        ctx.Proveedores.AddRange(proveedor, sinMovimientos);
        var codigo = Guid.NewGuid().ToString("N")[..8];
        var producto = new Producto
        {
            Codigo = codigo, Nombre = "Producto DEF008 " + codigo, PrecioCompra = Costo, PrecioVenta = 9_999m, PorcentajeIVA = 21m, Activo = true,
            Categoria = new Categoria { Codigo = codigo, Nombre = "Cat-" + codigo, Activo = true },
            Marca = new Marca { Codigo = codigo, Nombre = "Marca-" + codigo, Activo = true }
        };
        ctx.Productos.Add(producto);
        await ctx.SaveChangesAsync();
        ctx.OrdenesCompra.Add(new OrdenCompra
        {
            Numero = $"OC-DEF008-{proveedor.Id}", ProveedorId = proveedor.Id, Estado = EstadoOrdenCompra.Confirmada,
            FechaEmision = DateTime.UtcNow, Total = TotalOrdenes
        });
        ctx.Cheques.Add(new Cheque { Numero = $"CH-DEF008-{proveedor.Id}", Banco = "Banco DEF008", Monto = 10m, ProveedorId = proveedor.Id, Estado = EstadoCheque.Emitido });
        ctx.ComprobantesProveedor.Add(new ComprobanteProveedor
        {
            ProveedorId = proveedor.Id, Tipo = TipoComprobanteProveedor.Factura, NumeroComprobante = $"FC-DEF008-{proveedor.Id}",
            FechaEmision = DateTime.UtcNow.Date, ImporteNeto = Facturado, ImporteIva = 0m, ImporteTotal = Facturado, SaldoPendiente = Facturado,
            Estado = EstadoComprobanteProveedor.Pendiente
        });
        ctx.ProveedorProductos.Add(new ProveedorProducto { ProveedorId = proveedor.Id, ProductoId = producto.Id });
        await ctx.SaveChangesAsync();
        _proveedorId = proveedor.Id;
        _sinMovimientosId = sinMovimientos.Id;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<string> DetalleAsync(params string[] permisos)
    {
        using var client = await factory.ClienteConPermisosAsync(permisos);
        return await LeerAsync(client, $"/Proveedor/Details/{_proveedorId}");
    }

    private static async Task<string> LeerAsync(HttpClient client, string ruta)
    {
        var respuesta = await client.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        // Los textos con tilde salen codificados («deb&#xE9;s»): se comparan ya decodificados.
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    /// <summary>Un usuario con un solo rol del sembrador, sin permisos agregados a mano.</summary>
    private async Task<HttpClient> ClienteConRolAsync(string rol)
    {
        using var scope = factory.Services.CreateScope();
        var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = $"prov-{rol.ToLowerInvariant()}-{Interlocked.Increment(ref _usuario)}-{Guid.NewGuid():N}"[..40];
        var usuario = new ApplicationUser { UserName = nombre, Email = $"{nombre}@example.invalid", EmailConfirmed = true, Activo = true };
        Assert.True((await usuarios.CreateAsync(usuario, "Test123!")).Succeeded);
        Assert.True((await usuarios.AddToRoleAsync(usuario, rol)).Succeeded);
        return factory.CreateClientWithUserId(usuario.Id);
    }

    [Fact]
    public async Task SoloConVerProveedores_NoMuestraOrdenesChequesNiSaldo()
    {
        var html = await DetalleAsync("proveedores.view");

        Assert.DoesNotContain("data-prov-indicador=\"ordenes\"", html);
        Assert.DoesNotContain("data-prov-indicador=\"total-ordenes\"", html);
        Assert.DoesNotContain("data-prov-indicador=\"cheques\"", html);
        Assert.DoesNotContain("data-prov-indicador=\"saldo\"", html);
        Assert.DoesNotContain(TotalOrdenesTexto, html);
        Assert.DoesNotContain(SaldoTexto, html);
        Assert.DoesNotContain("Cheques vigentes", html);
        // Lo que no depende de otro módulo sigue.
        Assert.Contains("data-prov-indicador=\"compra\"", html);
        Assert.Contains("Qué le compramos", html);
    }

    [Fact]
    public async Task ConVerOrdenesDeCompra_TotalEnOrdenesEsElDatoPrincipal_SinCheques()
    {
        var html = await DetalleAsync("proveedores.view", "ordenescompra.view");

        Assert.Contains("data-prov-indicador=\"ordenes\"", html);
        Assert.Matches("class=\"proveedor-ficha__principal\" data-prov-indicador=\"total-ordenes\"", html);
        Assert.Contains(TotalOrdenesTexto, html);
        Assert.Contains("No es lo que le debés.", html);
        Assert.DoesNotContain("data-prov-indicador=\"cheques\"", html);
        Assert.DoesNotContain("data-prov-indicador=\"saldo\"", html);
    }

    [Fact]
    public async Task ConVerCheques_MuestraLosChequesVigentes_PeroNoLasOrdenes()
    {
        var html = await DetalleAsync("proveedores.view", "cheques.view");

        Assert.Contains("data-prov-indicador=\"cheques\"", html);
        Assert.Contains("Cheques vigentes", html);
        Assert.DoesNotContain("data-prov-indicador=\"ordenes\"", html);
        Assert.DoesNotContain(TotalOrdenesTexto, html);
    }

    [Fact]
    public async Task ConCuentasPorPagar_LeDebesEsElDatoPrincipal_YElTotalEnOrdenesQuedaComoDato()
    {
        var html = await DetalleAsync("proveedores.view", "ordenescompra.view", "cuentasporpagar.view");

        Assert.Matches("class=\"proveedor-ficha__principal\" data-prov-indicador=\"saldo\"", html);
        Assert.Contains("Le debés", html);
        Assert.Contains(SaldoTexto, html);
        Assert.Contains($"href=\"/CuentaPorPagar/EstadoCuenta?proveedorId={_proveedorId}\"", html);
        Assert.DoesNotContain("class=\"proveedor-ficha__principal\" data-prov-indicador=\"total-ordenes\"", html);
        Assert.Matches("<div data-prov-indicador=\"total-ordenes\">\\s*<dt>Total en órdenes</dt>", html);
        Assert.Contains(TotalOrdenesTexto, html);
    }

    [Fact]
    public async Task Administrador_VeLeDebesLosChequesYElCosto()
    {
        using var client = await ClienteConRolAsync(Roles.Administrador);
        var html = await LeerAsync(client, $"/Proveedor/Details/{_proveedorId}");

        Assert.Contains("data-prov-indicador=\"saldo\"", html);
        Assert.Contains(SaldoTexto, html);
        Assert.Contains("data-prov-indicador=\"cheques\"", html);
        Assert.Contains("data-puede-ver-costo=\"true\"", html);
        Assert.Contains(">Costo</th>", html);

        var json = await LeerAsync(client, $"/Proveedor/GetProductos/{_proveedorId}");
        Assert.Contains("\"precio\":4321.57", json);
    }

    [Fact]
    public async Task GerenteSinCuentasPorPagar_VeElTotalEnOrdenes_SinSaldoNiCosto()
    {
        using var client = await ClienteConRolAsync(Roles.Gerente);
        var html = await LeerAsync(client, $"/Proveedor/Details/{_proveedorId}");

        Assert.DoesNotContain("data-prov-indicador=\"saldo\"", html);
        Assert.DoesNotContain(SaldoTexto, html);
        Assert.DoesNotContain("Ver la cuenta corriente", html);
        Assert.Matches("class=\"proveedor-ficha__principal\" data-prov-indicador=\"total-ordenes\"", html);
        Assert.Contains(TotalOrdenesTexto, html);
        Assert.Contains("data-puede-ver-costo=\"false\"", html);
        Assert.DoesNotContain(">Costo</th>", html);

        var json = await LeerAsync(client, $"/Proveedor/GetProductos/{_proveedorId}");
        Assert.Contains("Producto DEF008", json);
        Assert.DoesNotContain("\"precio\"", json);
        Assert.DoesNotContain("4321", json);
    }

    [Fact]
    public async Task ContadorSinEditarProductos_VeLeDebes_PeroNoElCosto()
    {
        using var client = await ClienteConRolAsync(Roles.Contador);
        var html = await LeerAsync(client, $"/Proveedor/Details/{_proveedorId}");

        Assert.Contains("data-prov-indicador=\"saldo\"", html);
        Assert.Contains(SaldoTexto, html);
        Assert.DoesNotContain("data-prov-indicador=\"cheques\"", html);
        Assert.Contains("data-puede-ver-costo=\"false\"", html);
        Assert.DoesNotContain(">Costo</th>", html);

        var json = await LeerAsync(client, $"/Proveedor/GetProductos/{_proveedorId}");
        Assert.Contains("Producto DEF008", json);
        Assert.DoesNotContain("\"precio\"", json);
    }

    [Fact]
    public async Task SinChequesVigentesNiComprobantes_NoMuestraLosChequesYElSaldoEsCero()
    {
        using var client = await ClienteConRolAsync(Roles.Administrador);
        var html = await LeerAsync(client, $"/Proveedor/Details/{_sinMovimientosId}");

        // D1: con cheques.view pero sin cheques vigentes, el dato no se muestra (no hay pantalla para cargarlos).
        Assert.DoesNotContain("data-prov-indicador=\"cheques\"", html);
        Assert.DoesNotContain("Cheques vigentes", html);
        Assert.Contains("data-prov-indicador=\"saldo\"", html);
        Assert.Contains("No tenés deuda con este proveedor.", html);
    }
}
