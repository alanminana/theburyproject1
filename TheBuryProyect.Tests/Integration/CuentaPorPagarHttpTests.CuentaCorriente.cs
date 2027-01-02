using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tanda 7 de Proveedores (S-12, P-27, CXP-14, CXP-20), por el pipeline HTTP real:
/// - la cuenta corriente muestra los últimos 3 meses si no se elige otro período, con el saldo anterior en la primera fila;
/// - con más de 50 movimientos va en páginas, cada una empieza con el saldo de la anterior y se puede ver todo en una;
/// - lo que está a favor sin usar, con «Usar en facturas» solo con cuentasporpagar.pay;
/// - el pago y el adelanto con su número, y la orden de pago con lo que hace falta en el papel.
/// </summary>
public partial class CuentaPorPagarHttpTests
{
    private DateTime HoyComercial()
    {
        using var scope = _factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IRelojComercial>().InicioDiaComercial.Date;
    }

    private async Task<int> SembrarComprobanteDelDiaAsync(int proveedorId, string numero, decimal total, DateTime fecha,
        TipoComprobanteProveedor tipo = TipoComprobanteProveedor.Factura)
    {
        await using var ctx = await NuevoContextoAsync();
        var c = new ComprobanteProveedor
        {
            ProveedorId = proveedorId, Tipo = tipo, NumeroComprobante = numero, FechaEmision = fecha,
            ImporteNeto = total, ImporteIva = 0m, ImporteTotal = total, SaldoPendiente = total, Estado = EstadoComprobanteProveedor.Pendiente
        };
        ctx.ComprobantesProveedor.Add(c);
        await ctx.SaveChangesAsync();
        return c.Id;
    }

    /// <summary>La página ya decodificada: Razor escribe «º» o «á» de una expresión como entidades (&amp;#xBA;).</summary>
    private static async Task<string> LeerPaginaAsync(HttpClient client, string url)
    {
        var resp = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        return WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
    }

    /// <summary>La tabla de movimientos (sin «Comprobantes con saldo» ni «A favor sin usar», que también nombran comprobantes).</summary>
    private static string TablaDeMovimientos(string html)
    {
        var inicio = html.IndexOf("aria-label=\"Movimientos del estado de cuenta\"", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "Sin la tabla de movimientos.");
        var fin = html.IndexOf("</table>", inicio, StringComparison.Ordinal);
        return html[inicio..fin];
    }

    private static string FilaSaldoInicial(string html)
    {
        var m = Regex.Match(html, @"<tr class=""cxp-cuenta__saldo-inicial"" data-cxp-saldo-inicial>(.*?)</tr>", RegexOptions.Singleline);
        Assert.True(m.Success, "Sin la fila del saldo anterior.");
        return m.Groups[1].Value;
    }

    [Fact]
    public async Task CuentaCorriente_SinPeriodo_SonLosUltimos3Meses_YLaPrimeraFilaEsElSaldoAnterior()
    {
        var hoy = HoyComercial();
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor período");
        await SembrarComprobanteDelDiaAsync(prov, "CC-" + prov + "-VIEJA", 1000m, hoy.AddDays(-200));
        await SembrarComprobanteDelDiaAsync(prov, "CC-" + prov + "-NUEVA", 500m, hoy.AddDays(-10));
        using var client = _factory.CreateAuthenticatedClient();

        var tresMeses = await LeerPaginaAsync(client, $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}");
        var desde = CuentaPorPagarUiHelper.Fecha(hoy.AddMonths(-3));
        Assert.Contains("aria-current=\"true\">Últimos 3 meses</a>", tresMeses);
        Assert.Contains("Desde el " + desde, tresMeses);
        Assert.Contains("Saldo anterior al " + desde, FilaSaldoInicial(tresMeses));
        Assert.Contains("1.000,00", FilaSaldoInicial(tresMeses));
        var movimientos = TablaDeMovimientos(tresMeses);
        Assert.DoesNotContain("CC-" + prov + "-VIEJA", movimientos);
        Assert.Contains("CC-" + prov + "-NUEVA", movimientos);
        Assert.Contains("1.500,00", movimientos);
        // Q-42: las fechas se aplican con «Ver», en un formulario GET; nada se envía al cambiar un campo.
        Assert.Contains("<label for=\"ec-desde\">Desde</label>", tresMeses);
        Assert.Matches(@"<form[^>]*method=""get""[^>]*aria-label=""Otras fechas""", tresMeses);
        Assert.Contains($"value=\"{hoy.AddMonths(-3):yyyy-MM-dd}\"", tresMeses);

        var todo = await LeerPaginaAsync(client, $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}&periodo=todo");
        Assert.Contains("aria-current=\"true\">Todo</a>", todo);
        Assert.Contains("Todos los movimientos", todo);
        Assert.DoesNotContain("data-cxp-saldo-inicial", todo);
        Assert.Contains("CC-" + prov + "-VIEJA", TablaDeMovimientos(todo));

        // Fechas escritas, al revés: se dan vuelta, ningún botón queda elegido y la primera fila es el saldo anterior al «Desde».
        var d = hoy.AddDays(-15);
        var h = hoy.AddDays(-250);
        var otras = await LeerPaginaAsync(client,
            $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}&desde={d:yyyy-MM-dd}&hasta={h:yyyy-MM-dd}");
        Assert.DoesNotContain("aria-current=\"true\"", Regex.Match(otras, @"aria-label=""Período de los movimientos"">(.*?)</nav>", RegexOptions.Singleline).Value);
        Assert.Contains($"Del {CuentaPorPagarUiHelper.Fecha(h)} al {CuentaPorPagarUiHelper.Fecha(d)}", otras);
        Assert.Contains("Saldo anterior al " + CuentaPorPagarUiHelper.Fecha(h), FilaSaldoInicial(otras));
        Assert.Contains("CC-" + prov + "-VIEJA", TablaDeMovimientos(otras));
        Assert.DoesNotContain("CC-" + prov + "-NUEVA", TablaDeMovimientos(otras));

        // «Le debés» es uno solo y es el de hoy, elija el período que elija.
        Assert.Equal(LeDebesDe(tresMeses, "3 meses").Importe, LeDebesDe(otras, "otras fechas").Importe);
    }

    [Fact]
    public async Task CuentaCorriente_UnPeriodoSinMovimientos_LoDice_YMuestraElSaldoAnterior()
    {
        var hoy = HoyComercial();
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor sin movimientos recientes");
        await SembrarComprobanteDelDiaAsync(prov, "CC-" + prov + "-VIEJA", 800m, hoy.AddDays(-200));
        using var client = _factory.CreateAuthenticatedClient();

        var html = await LeerPaginaAsync(client, $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}");

        Assert.Contains("data-cxp-vacio-periodo", html);
        Assert.Contains("800,00", FilaSaldoInicial(html));
        Assert.DoesNotContain("data-cxp-vacio>", html);
    }

    [Fact]
    public async Task CuentaCorriente_ConMasDe50Movimientos_EntraPorLoMasReciente_CadaPaginaSigueDeLaAnterior_YSePuedeVerTodoEnUna()
    {
        var hoy = HoyComercial();
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor con páginas");
        for (var i = 0; i < 60; i++)
            await SembrarComprobanteDelDiaAsync(prov, $"PG-{prov}-{i:D3}", 100m, hoy.AddDays(-60 + i));
        using var client = _factory.CreateAuthenticatedClient();
        var url = $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}&periodo=todo";

        // Sin página, la última: los 50 más recientes, que terminan en el saldo de hoy; la primera tiene los 10 de antes.
        var ultima = await LeerPaginaAsync(client, url);
        Assert.Contains("Página 2 de 2", ultima);
        Assert.Contains("rel=\"prev\"", ultima);
        Assert.Contains("pagina=1", ultima);
        Assert.Contains("data-action=\"print\"", ultima);
        Assert.Contains("Imprimir estado de cuenta", ultima);
        Assert.Contains("Se imprime esta página: movimientos 11 a 60 de 60.", ultima);
        Assert.Contains("Ver todo el período en una página", ultima);
        Assert.Contains("Viene de la página 1", FilaSaldoInicial(ultima));
        Assert.Contains("1.000,00", FilaSaldoInicial(ultima));
        Assert.Equal(50, Regex.Matches(TablaDeMovimientos(ultima), $"PG-{prov}-").Count);
        Assert.Contains("6.000,00", TablaDeMovimientos(ultima));
        Assert.Equal(Regex.Matches(TablaDeMovimientos(ultima), $"PG-{prov}-\\d+").Select(m => m.Value),
            Regex.Matches(TablaDeMovimientos(await LeerPaginaAsync(client, url + "&pagina=2")), $"PG-{prov}-\\d+").Select(m => m.Value));

        var primera = await LeerPaginaAsync(client, url + "&pagina=1");
        Assert.Contains("Página 1 de 2", primera);
        Assert.Contains("rel=\"next\"", primera);
        Assert.Contains("pagina=2", primera);
        Assert.Contains("Se imprime esta página: movimientos 1 a 10 de 60.", primera);
        Assert.DoesNotContain("data-cxp-saldo-inicial", primera);
        Assert.Equal(10, Regex.Matches(TablaDeMovimientos(primera), $"PG-{prov}-").Count);

        var una = await LeerPaginaAsync(client, url + "&enUnaPagina=true");
        Assert.DoesNotContain("Páginas de movimientos", una);
        Assert.DoesNotContain("Se imprime esta página", una);
        Assert.Contains("Ver de a 50", una);
        Assert.Equal(60, Regex.Matches(TablaDeMovimientos(una), $"PG-{prov}-").Count);
    }

    [Fact]
    public async Task CuentaCorriente_ConVuelta_MuestraVolver_YLaConservaAlCambiarDePeriodoYDePagina()
    {
        var hoy = HoyComercial();
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor con vuelta");
        for (var i = 0; i < 55; i++)
            await SembrarComprobanteDelDiaAsync(prov, $"VU-{prov}-{i:D3}", 100m, hoy.AddDays(-60 + i));
        using var client = _factory.CreateAuthenticatedClient();

        foreach (var origen in new[] { $"/CuentaPorPagar?ProveedorId={prov}", $"/CuentaPorPagar/Antiguedad?proveedorId={prov}" })
        {
            var vuelta = Uri.EscapeDataString(origen);
            var html = await LeerPaginaAsync(client, $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}&returnUrl={vuelta}");

            // «‹ Volver a …» (Shared/_Volver) con el rótulo de su pantalla (Helpers/VueltaAlLugar: Facturas o Por proveedor).
            Assert.Matches($@"<a href=""{Regex.Escape(origen)}"" class=""btn-erp-secondary erp-volver__enlace"" data-erp-volver>\s*<span[^>]*>arrow_back</span>\s*<span>{Regex.Escape(VueltaAlLugar.Texto(origen))}</span>", html);
            // Se conserva en los botones de período, en «Otras fechas», en las páginas y en «Ver todo el período en una página».
            Assert.Contains($"href=\"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}&returnUrl={vuelta}\"", html);
            Assert.Contains($"href=\"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}&periodo=anio&returnUrl={vuelta}\"", html);
            Assert.Contains($"href=\"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}&periodo=todo&returnUrl={vuelta}\"", html);
            Assert.Contains($"<input type=\"hidden\" name=\"returnUrl\" value=\"{origen}\" />", html);
            Assert.Contains($"href=\"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}&pagina=1&returnUrl={vuelta}\"", html);
            Assert.Contains($"href=\"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}&enUnaPagina=true&returnUrl={vuelta}\"", html);

            // En otra página sigue estando.
            var pagina1 = await LeerPaginaAsync(client, $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}&pagina=1&returnUrl={vuelta}");
            Assert.Contains($"<a href=\"{origen}\" class=\"btn-erp-secondary erp-volver__enlace\" data-erp-volver>", pagina1);
            Assert.Contains($"href=\"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}&pagina=2&returnUrl={vuelta}\"", pagina1);
        }

        // Sin vuelta, o con una de otro sitio, «‹ Volver a …» va a Proveedores (como la miga y las otras pestañas de la ficha) y no se
        // arrastra nada.
        foreach (var url in new[] { $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}",
                     $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}&returnUrl={Uri.EscapeDataString("https://ejemplo.test/")}" })
        {
            var html = await LeerPaginaAsync(client, url);
            Assert.Matches(@"<a href=""/Proveedor"" class=""btn-erp-secondary erp-volver__enlace"" data-erp-volver>\s*<span[^>]*>arrow_back</span>\s*<span>Volver a Proveedores</span>", html);
            var arriba = Regex.Match(html, @"id=""cxp-estado-cuenta"".*?id=""cxp-ec-saldos""", RegexOptions.Singleline);
            Assert.True(arriba.Success, "Sin el principio de la cuenta corriente.");
            Assert.DoesNotContain(">arrow_back</span>", arriba.Value);
            Assert.DoesNotContain("name=\"returnUrl\"", html);
            Assert.DoesNotContain("href=\"https://ejemplo.test", html);
        }
    }

    [Fact]
    public async Task CuentaCorriente_LoAFavorSinUsar_ConUsarEnFacturas_SoloConPermisoDePagar()
    {
        var hoy = HoyComercial();
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor a favor");
        await SembrarComprobanteDelDiaAsync(prov, "AF-" + prov + "-F", 1000m, hoy.AddDays(-5));
        var nc = await SembrarComprobanteDelDiaAsync(prov, "AF-" + prov + "-NC", 150m, hoy.AddDays(-5), TipoComprobanteProveedor.NotaCredito);
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);
        Assert.Equal(HttpStatusCode.Redirect, (await PostFormAsync(operador, "/CuentaPorPagar/Anticipar", ("ProveedorId", prov.ToString()),
            ("ClaveIdempotencia", "af-ant-" + prov), ("Fecha", hoy.AddDays(-4).ToString("yyyy-MM-dd")), ("Monto", "100"),
            ("OrigenFondosId", _origenId.ToString()), ("Medio", "Transferencia"))).StatusCode);
        int adelanto;
        await using (var ctx = await NuevoContextoAsync())
            adelanto = (await ctx.AnticiposProveedor.AsNoTracking().SingleAsync(a => a.ProveedorId == prov)).Id;
        var vuelta = Uri.EscapeDataString($"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}");

        var html = await LeerPaginaAsync(operador, $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}");
        Assert.Contains("aria-label=\"Lo que tenés a favor sin usar\"", html);
        Assert.Contains($"href=\"/CuentaPorPagar/ImputarNotaCredito/{nc}?returnUrl={vuelta}\"", html);
        Assert.Contains($"href=\"/CuentaPorPagar/AplicarAnticipo/{adelanto}?returnUrl={vuelta}\"", html);
        Assert.Contains("Adelanto n.º " + adelanto, html);
        // CXP-20: ya no hay una tabla aparte con todos los adelantos; el vocabulario es «adelanto».
        Assert.DoesNotContain("Anticipos al proveedor", html);
        Assert.DoesNotContain("Anticipos sin aplicar", html);

        using var soloLectura = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpSoloLecturaUserId);
        var sinPagar = await LeerPaginaAsync(soloLectura, $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}");
        var aFavor = Regex.Match(sinPagar, @"aria-label=""Lo que tenés a favor sin usar"".*?</table>", RegexOptions.Singleline);
        Assert.True(aFavor.Success, "Sin «A favor sin usar».");
        Assert.Contains("Adelanto n.º " + adelanto, aFavor.Value);
        Assert.DoesNotContain("Usar en facturas", aFavor.Value);
        Assert.DoesNotContain("/CuentaPorPagar/AplicarAnticipo/", sinPagar);
        Assert.DoesNotContain("/CuentaPorPagar/ImputarNotaCredito/", sinPagar);
    }

    [Fact]
    public async Task Pago_LlevaSuNumero_ElEnlaceALaFichaConPermiso_YLaOrdenDePagoImpresa()
    {
        int prov;
        await using (var ctx = await NuevoContextoAsync())
        {
            var p = new Proveedor
            {
                Cuit = Interlocked.Increment(ref _cuit).ToString(), RazonSocial = "Proveedor orden de pago " + _cuit, Activo = true,
                Direccion = "Calle de prueba 100", Ciudad = "Ciudad de prueba", Provincia = "Provincia de prueba"
            };
            ctx.Proveedores.Add(p);
            await ctx.SaveChangesAsync();
            prov = p.Id;
        }
        var factura = await SembrarComprobanteAsync(prov, "OP-" + prov + "-F", 1000m);
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);
        var pago = await PagarAsync(operador, prov, factura, 400m, ("Referencia", "TRF-OP"));
        using var admin = _factory.CreateAuthenticatedClient();

        var html = await LeerPaginaAsync(admin, $"/CuentaPorPagar/Pago/{pago}");
        Assert.Matches($@"<title>[^<]*Pago n\.º {pago} a Proveedor orden de pago", html);
        Assert.Contains($"href=\"/Proveedor/Details/{prov}\"", html);
        Assert.Contains("data-action=\"print\"", html);
        Assert.Contains("Imprimir orden de pago", html);
        // En el papel: el título, el CUIT, la dirección, los comprobantes y las firmas.
        Assert.Contains("Orden de pago", html);
        Assert.Contains("CUIT ", html);
        Assert.Contains("Calle de prueba 100, Ciudad de prueba, Provincia de prueba", html);
        Assert.Contains("OP-" + prov + "-F", html);
        Assert.Contains("TRF-OP", html);
        Assert.Contains("Firma y aclaración de quien paga", html);

        // Sin proveedores.view, el nombre del proveedor es texto.
        var sinFicha = await LeerPaginaAsync(operador, $"/CuentaPorPagar/Pago/{pago}");
        Assert.DoesNotContain($"href=\"/Proveedor/Details/{prov}\"", sinFicha);
        Assert.Contains("Pago n.º " + pago, sinFicha);

        // En la cuenta corriente, el pago se nombra igual.
        var cuenta = await LeerPaginaAsync(admin, $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}&periodo=todo");
        Assert.Contains("Pago n.º " + pago, TablaDeMovimientos(cuenta));
    }

    [Fact]
    public async Task Adelanto_LlevaSuNumero_YDiceAdelantoEnLugarDeAnticipo()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor adelanto");
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);
        Assert.Equal(HttpStatusCode.Redirect, (await PostFormAsync(operador, "/CuentaPorPagar/Anticipar", ("ProveedorId", prov.ToString()),
            ("ClaveIdempotencia", "ad-num-" + prov), ("Fecha", HoyComercial().ToString("yyyy-MM-dd")), ("Monto", "100"),
            ("OrigenFondosId", _origenId.ToString()), ("Medio", "Transferencia"))).StatusCode);
        int adelanto;
        await using (var ctx = await NuevoContextoAsync())
            adelanto = (await ctx.AnticiposProveedor.AsNoTracking().SingleAsync(a => a.ProveedorId == prov)).Id;
        using var admin = _factory.CreateAuthenticatedClient();

        var html = await LeerPaginaAsync(admin, $"/CuentaPorPagar/Anticipo/{adelanto}");

        Assert.Matches($@"<title>[^<]*Adelanto n\.º {adelanto} a Proveedor adelanto", html);
        Assert.Contains("Importe del adelanto", html);
        Assert.Contains("Anular adelanto", html);
        Assert.Contains($"href=\"/Proveedor/Details/{prov}\"", html);
        Assert.DoesNotContain("Anular anticipo", html);
        Assert.DoesNotContain("Anticipo a ", html);
    }
}
