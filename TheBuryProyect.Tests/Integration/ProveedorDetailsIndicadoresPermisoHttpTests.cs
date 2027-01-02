using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// DEF-008 / N-07: el detalle del proveedor mostraba a cualquiera con <c>proveedores.view</c> cuántas órdenes de compra tiene, cuánto
/// suman y cuántos cheques vigentes se le emitieron. Ahora las órdenes (cantidad y total) exigen <c>ordenescompra.view</c> y los cheques
/// <c>cheques.view</c>; sin el permiso no se muestra el dato.
/// T9-L3: «Le debés» (saldo de la cuenta corriente) es el dato principal solo con <c>cuentasporpagar.view</c> (D11; sin él, «Total en
/// órdenes»), «Cheques vigentes» se muestra solo si hay alguno (D1) y el costo de compra de los productos solo con <c>productos.update</c>,
/// como en el Catálogo (D7: <c>GetProductos</c> ni lo manda sin el permiso).
/// S-02 (D11 A): «Le debés» es la misma cifra que el saldo neto de la cuenta corriente, con su desglose (parcial compartida
/// <c>CuentaPorPagar/_LeDebes</c>), y sin <c>cuentasporpagar.view</c> no llega nada de la deuda.
/// S-01 (tanda 6): «Le debés» pasa a las cifras del encabezado común (<c>proveedor-cifra</c>, antes de las pestañas) con el mismo
/// indicador; sin <c>cuentasporpagar.view</c>, «Total en órdenes» sigue siendo el dato principal de la ficha.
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

        Assert.Matches("class=\"proveedor-cifra\" data-prov-indicador=\"saldo\"", html);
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
        Assert.DoesNotContain("Ver todo en Cuenta corriente", html);
        Assert.DoesNotContain("data-prov-indicador=\"vencido\"", html);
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
        // S-02: el texto del saldo cero es el de la parcial compartida «Le debés» (antes «No tenés deuda con este proveedor.»).
        Assert.Contains("No le debés nada a este proveedor.", html);
    }

    // ── S-02 (D11 A): el mismo «Le debés» que la cuenta corriente, con su desglose ──

    /// <summary>Un proveedor con una factura pagada en parte, una nota de crédito sin usar y un anticipo sin usar, por los servicios reales.</summary>
    private async Task<int> ProveedorConDeudaYAFavorAsync()
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cxp = scope.ServiceProvider.GetRequiredService<ICuentaPorPagarService>();
        var proveedor = new Proveedor { Cuit = Interlocked.Increment(ref _cuit).ToString(), RazonSocial = $"Proveedor S02 {_cuit}", Activo = true };
        var origen = new OrigenFondos { Codigo = "S02-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(), Nombre = "Origen S02", Tipo = TipoOrigenFondos.Efectivo };
        ctx.AddRange(proveedor, origen);
        await ctx.SaveChangesAsync();

        async Task<int> ComprobanteAsync(TipoComprobanteProveedor tipo, string numero, decimal total)
        {
            var r = await cxp.RegistrarComprobanteAsync(new ComprobanteProveedorRequest
            {
                ProveedorId = proveedor.Id, Tipo = tipo, NumeroComprobante = numero, FechaEmision = new DateTime(2026, 11, 2),
                FechaVencimiento = new DateTime(2027, 3, 1), ImporteNeto = total, ImporteIva = 0m, ImporteTotal = total
            }, "tester");
            Assert.True(r.Ok, r.Error);
            return r.Id!.Value;
        }

        var factura = await ComprobanteAsync(TipoComprobanteProveedor.Factura, "A-0001-00007001", 7_013.57m);
        await ComprobanteAsync(TipoComprobanteProveedor.NotaCredito, "A-0001-00007002", 431.29m);
        var pago = await cxp.RegistrarPagoAsync(new PagoProveedorRequest
        {
            ProveedorId = proveedor.Id, Fecha = new DateTime(2026, 11, 10), Medio = MedioPagoProveedor.Transferencia, Monto = 2_000m,
            Referencia = "TRF-S02", OrigenFondosId = origen.Id,
            Imputaciones = [new ImputacionRequest { ComprobanteId = factura, Monto = 2_000m }]
        }, "tester");
        Assert.True(pago.Ok, pago.Error);
        var anticipo = await cxp.RegistrarAnticipoAsync(new AnticipoProveedorRequest
        {
            ProveedorId = proveedor.Id, Fecha = new DateTime(2026, 11, 11), Monto = 318.06m, OrigenFondosId = origen.Id,
            Medio = MedioPagoProveedor.Transferencia, Referencia = "TRF-S02-ANT"
        }, "tester");
        Assert.True(anticipo.Ok, anticipo.Error);
        return proveedor.Id;
    }

    [Fact]
    public async Task ConCuentasPorPagar_LeDebesEsElSaldoNetoDeLaCuentaCorriente_ConElDesglose()
    {
        var id = await ProveedorConDeudaYAFavorAsync();
        decimal saldoNeto;
        using (var scope = factory.Services.CreateScope())
            saldoNeto = (await scope.ServiceProvider.GetRequiredService<ICuentaPorPagarService>().ObtenerEstadoCuentaAsync(id))!.SaldoNeto;
        // Factura 7.013,57 − pago 2.000 = 5.013,57 sin pagar; a favor: nota de crédito 431,29 + anticipo 318,06 = 749,35.
        Assert.Equal(4_264.22m, saldoNeto);

        using var client = await factory.ClienteConPermisosAsync("proveedores.view", "cuentasporpagar.view");
        var html = await LeerAsync(client, $"/Proveedor/Details/{id}");

        var principal = Regex.Match(html, "<div class=\"proveedor-cifra\" data-prov-indicador=\"saldo\">.*?</dl>", RegexOptions.Singleline);
        Assert.True(principal.Success, "falta «Le debés» como dato principal");
        Assert.Matches("<dl class=\"erp-datos\">\\s*<div class=\"erp-total\" data-le-debes>", principal.Value);
        Assert.Contains("<dt class=\"erp-total__etiqueta\">Le debés</dt>", principal.Value);
        Assert.Equal(CuentaPorPagarUiHelper.Moneda(saldoNeto),
            Regex.Match(principal.Value, "data-le-debes-importe>([^<]+)</dd>").Groups[1].Value);
        // En el desglose el signo no se separa de su número (espacio duro).
        static string Importe(decimal valor) => CuentaPorPagarUiHelper.Moneda(valor).Replace(' ', '\u00a0');
        Assert.Equal(
            $"Facturas sin pagar {Importe(5_013.57m)} \u2212 a favor tuyo {Importe(749.35m)} " +
            $"(notas de crédito {Importe(431.29m)} · adelantos {Importe(318.06m)})",
            System.Net.WebUtility.HtmlDecode(Regex.Match(principal.Value, "data-le-debes-desglose>([^<]+)</dd>").Groups[1].Value));
        Assert.Contains($"href=\"/CuentaPorPagar/EstadoCuenta?proveedorId={id}\"", html);
        Assert.Contains("data-ayuda-ancla=\"proveedores-ver-cuenta\"", html);
    }

    [Fact]
    public async Task ConMasAFavorQueFacturas_DiceTenesAFavor()
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var proveedor = new Proveedor { Cuit = Interlocked.Increment(ref _cuit).ToString(), RazonSocial = $"Proveedor a favor {_cuit}", Activo = true };
        ctx.Proveedores.Add(proveedor);
        await ctx.SaveChangesAsync();
        var nc = await scope.ServiceProvider.GetRequiredService<ICuentaPorPagarService>().RegistrarComprobanteAsync(new ComprobanteProveedorRequest
        {
            ProveedorId = proveedor.Id, Tipo = TipoComprobanteProveedor.NotaCredito, NumeroComprobante = "NC-0001-00007003",
            FechaEmision = new DateTime(2026, 11, 2), ImporteNeto = 612.43m, ImporteIva = 0m, ImporteTotal = 612.43m
        }, "tester");
        Assert.True(nc.Ok, nc.Error);

        using var client = await factory.ClienteConPermisosAsync("proveedores.view", "cuentasporpagar.view");
        var html = await LeerAsync(client, $"/Proveedor/Details/{proveedor.Id}");

        Assert.Contains("<dt class=\"erp-total__etiqueta\">Tenés a favor</dt>", html);
        Assert.Matches($"data-le-debes-importe>{Regex.Escape(CuentaPorPagarUiHelper.Moneda(612.43m))}</dd>", html);
        Assert.DoesNotContain("Saldo a tu favor", html);
    }

    [Theory]
    [InlineData("proveedores.view")]
    [InlineData("proveedores.view,ordenescompra.view,cheques.view")]
    public async Task SinCuentasPorPagar_LaFichaNoTraeNadaDeLaDeuda(string permisos)
    {
        var id = await ProveedorConDeudaYAFavorAsync();
        using var client = await factory.ClienteConPermisosAsync(permisos.Split(','));
        var html = await LeerAsync(client, $"/Proveedor/Details/{id}");

        // El texto de «Le debés» también está en la guía de ayuda de la pantalla: se busca el dato, no la palabra.
        Assert.DoesNotContain("data-prov-indicador=\"saldo\"", html);
        Assert.DoesNotContain("data-le-debes", html);
        Assert.DoesNotContain("data-prov-indicador=\"vencido\"", html);
        Assert.DoesNotContain("Ver todo en Cuenta corriente", html);
        foreach (var importe in new[] { 4_264.22m, 5_013.57m, 749.35m, 431.29m, 318.06m })
            Assert.DoesNotContain(CuentaPorPagarUiHelper.Moneda(importe), html);
    }
}
