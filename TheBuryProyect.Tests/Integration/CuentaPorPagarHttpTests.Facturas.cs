using System.Text.RegularExpressions;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tanda 7 de Proveedores, por el pipeline HTTP real: «Facturas» y «Por proveedor», las vistas de «Facturas y pagos».
/// - CXP-05: el proveedor de cada fila abre su ficha solo con <c>proveedores.view</c> (lo decide el servidor);
/// - P-21 y P-33: la búsqueda encuentra al proveedor y cada filtro rápido trae su cantidad, también en la búsqueda en vivo;
/// - S-09: «Por proveedor» dibuja las pestañas en su tarjeta y cada fila lleva a la cuenta corriente con la vuelta a este lugar.
/// </summary>
public partial class CuentaPorPagarHttpTests
{
    [Fact]
    public async Task Facturas_ElProveedorDeLaFilaAbreSuFicha_SoloConPermisoDeVerProveedores()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor con ficha");
        await SembrarComprobanteAsync(prov, "FICHA-" + prov, 100m);
        using var admin = _factory.CreateAuthenticatedClient();
        using var soloCuentas = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpSoloLecturaUserId);
        var vuelta = Uri.EscapeDataString($"/CuentaPorPagar?ProveedorId={prov}");
        var ficha = $"href=\"/Proveedor/Details/{prov}?returnUrl={vuelta}\"";
        var enlace = new Regex(@"<a class=""erp-enlace erp-listado__cliente cxp-listado__proveedor"" data-cxp-proveedor " + Regex.Escape(ficha) + ">");

        foreach (var url in new[] { $"/CuentaPorPagar?ProveedorId={prov}", $"/CuentaPorPagar?ProveedorId={prov}&parcial=true" })
        {
            var conPermiso = await HtmlAsync(admin, url);
            Assert.Matches(enlace, conPermiso);
            Assert.Contains("Ficha del proveedor", conPermiso);

            // Solo cuentasporpagar.view: el nombre, sin enlace ni «Ficha del proveedor» (la ficha le daría 403).
            var sinPermiso = await HtmlAsync(soloCuentas, url);
            Assert.DoesNotContain("data-cxp-proveedor", sinPermiso);
            Assert.DoesNotContain("/Proveedor/Details/", sinPermiso);
            Assert.DoesNotContain("Ficha del proveedor", sinPermiso);
            Assert.Matches(@"<span class=""erp-listado__cliente cxp-listado__proveedor"">Proveedor con ficha \d+</span>", sinPermiso);
        }
    }

    [Fact]
    public async Task Facturas_LaBusquedaPorProveedorYLaCantidadDeCadaFiltroLlegan_TambienEnLaBusquedaEnVivo()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Distribuidora Buscada");
        var (otro, _) = await SembrarProveedorConOrdenAsync("Otro proveedor");
        await SembrarComprobanteAsync(prov, "BUS-" + prov + "-1", 100m);
        await SembrarComprobanteAsync(prov, "BUS-" + prov + "-2", 200m);
        await SembrarComprobanteAsync(prov, "BUS-" + prov + "-NC", 50m, TipoComprobanteProveedor.NotaCredito);
        await SembrarComprobanteAsync(otro, "BUS-" + otro + "-1", 300m);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpSoloLecturaUserId);
        await using (var ctx = await NuevoContextoAsync())
        {
            // Un nombre que solo tiene este proveedor (la base de la prueba es compartida).
            var razon = ctx.Proveedores.Single(p => p.Id == prov).RazonSocial;
            var region = await HtmlAsync(client, $"/CuentaPorPagar?Busqueda={Uri.EscapeDataString(razon.ToLowerInvariant())}&parcial=true");

            Assert.Contains($"BUS-{prov}-1", region);
            Assert.Contains($"BUS-{prov}-NC", region);
            Assert.DoesNotContain($"BUS-{otro}-1", region);
            Assert.Contains("data-cxp-cantidad=\"3\"", region);
            // Por pagar: las dos facturas; vencidas, ninguna (no tienen vencimiento). «Pagadas» y «Todas», sin cantidad.
            Assert.Contains(">Por pagar <span class=\"erp-filtros-rapidos__cantidad\">2</span></a>", region);
            Assert.Contains(">Vencidas <span class=\"erp-filtros-rapidos__cantidad\">0</span></a>", region);
            Assert.Contains(">Pagadas</a>", region);
            Assert.Contains(">Todas</a>", region);
            // «Todas», sin filtro: por emisión, y el conteo lo dice.
            Assert.Contains("Ordenados por emisión: primero los más nuevos.", region);
            Assert.Contains("data-col=\"fecha\" aria-sort=\"descending\"", region);
        }

        var porPagar = await HtmlAsync(client, $"/CuentaPorPagar?ProveedorId={prov}&SoloPorPagar=true&parcial=true");
        Assert.Contains("data-cxp-cantidad=\"2\"", porPagar);
        Assert.Contains("Ordenados por vencimiento: primero los que vencen antes y, al final, los que no tienen vencimiento.", porPagar);
        Assert.Contains("data-col=\"vence\" aria-sort=\"ascending\"", porPagar);
        Assert.DoesNotContain("aria-sort=\"descending\"", porPagar);
    }

    [Fact]
    public async Task PorProveedor_DibujaLasPestanasEnSuTarjeta_YCadaFilaLlevaALaCuentaCorrienteConLaVuelta()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor por antigüedad");
        await SembrarComprobanteAsync(prov, "ANT-" + prov, 100m);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpSoloLecturaUserId);

        var html = await HtmlAsync(client, $"/CuentaPorPagar/Antiguedad?proveedorId={prov}");

        Assert.Contains("<title>Por proveedor", html);
        Assert.Matches(@"<a class=""modulo-subtab""[^>]*aria-current=""page""[^>]*>\s*Por proveedor\s*</a>", html);
        Assert.DoesNotContain("Ruta de navegación", html);
        Assert.Contains(">A favor sin usar</th>", html);
        var vuelta = Uri.EscapeDataString($"/CuentaPorPagar/Antiguedad?proveedorId={prov}");
        Assert.Contains($"href=\"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}&returnUrl={vuelta}\"", html);
    }
}
