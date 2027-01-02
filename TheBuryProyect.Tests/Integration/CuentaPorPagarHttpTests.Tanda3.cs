using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tanda 3 de Proveedores (el pago), por el pipeline HTTP real:
/// - CXP-16: «Pagar facturas» (Pagar) y «Adelantar dinero» (Anticipar) son dos modos de «Registrar pago», cada uno con su envío y su
///   clave de idempotencia;
/// - P-02 y S-10(b): lo que está a favor se ve en el pago y «Usar en facturas» vuelve al pago con los saldos nuevos;
/// - S-03: la factura elegida va primera aunque no venga el proveedor, y la cuenta que la persona usó la última vez va primera.
/// </summary>
public partial class CuentaPorPagarHttpTests
{
    private static int _codigoTanda3;

    private static string Moneda(decimal importe) => CuentaPorPagarUiHelper.Moneda(importe).Replace('\u00a0', ' ');

    /// <summary>El valor de la clave de idempotencia del único formulario de dinero de la pantalla.</summary>
    private static string ClaveDe(string html)
    {
        var claves = Regex.Matches(html, @"<input type=""hidden"" name=""ClaveIdempotencia"" value=""([^""]+)"" />");
        return Assert.Single(claves).Groups[1].Value;
    }

    /// <summary>La etiqueta &lt;a&gt; completa del enlace con ese texto.</summary>
    private static string EnlaceDe(string html, string texto)
    {
        var enlace = Regex.Match(html, $@"<a\b[^>]*>\s*{Regex.Escape(texto)}\s*</a>").Value;
        Assert.False(string.IsNullOrEmpty(enlace), $"sin el enlace «{texto}»");
        return Regex.Match(enlace, @"^<a\b[^>]*>").Value;
    }

    /// <summary>A dónde envía cada formulario POST de Cuentas por pagar de la pantalla.</summary>
    private static string[] EnviosDe(string html) =>
        Regex.Matches(html, @"<form\b[^>]*>").Select(m => m.Value)
            .Where(f => f.Contains("method=\"post\"", StringComparison.Ordinal))
            .Select(f => Regex.Match(f, @"action=""([^""]*)""").Groups[1].Value)
            .Where(a => a.StartsWith("/CuentaPorPagar/", StringComparison.Ordinal)) // el layout tiene el de «Salir»
            .ToArray();

    /// <summary>Las opciones del select «Origen de los fondos», sin la primera («Elegí un origen…»).</summary>
    private static List<(string Valor, string Texto, bool Elegida)> OpcionesDeOrigen(string html)
    {
        var select = Regex.Match(html, @"<select id=""OrigenFondosId""[\s\S]*?</select>").Value;
        Assert.False(string.IsNullOrEmpty(select), "sin «Origen de los fondos»");
        return Regex.Matches(select, @"<option value=""(\d+)""( selected=""selected"")?>([^<]*)</option>")
            .Select(m => (m.Groups[1].Value, m.Groups[3].Value.Trim(), m.Groups[2].Success))
            .ToList();
    }

    [Fact]
    public async Task UsarUnaNotaDeCreditoDesdeElPago_VuelveAlPagoConLosSaldosNuevos()
    {
        // La vuelta al pago con los saldos nuevos: factura de 1.000 y nota de crédito de 300 a favor; le debés 700.
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor Vuelta al pago");
        var factura = await SembrarComprobanteAsync(prov, "T3V-" + prov + "-F", 1000m);
        var nc = await SembrarComprobanteAsync(prov, "T3V-" + prov + "-NC", 300m, TipoComprobanteProveedor.NotaCredito);
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);
        var pagar = $"/CuentaPorPagar/Pagar?proveedorId={prov}";

        // En el pago: «Le debés» 700 con su desglose y «Tenés $ 300,00 a favor» con la nota y «Usar en facturas», que vuelve acá.
        var antes = await HtmlAsync(operador, pagar);
        Assert.Equal(("Le debés", Moneda(700m)), LeDebesDe(antes, "pago antes"));
        Assert.Contains("data-le-debes-desglose", antes);
        Assert.Contains("data-cxp-a-favor", antes);
        Assert.Contains($"Tenés {Moneda(300m)} a favor", antes);
        Assert.Matches($@"Nota de crédito T3V-{prov}-NC · <strong>{Regex.Escape(Moneda(300m))}</strong>", antes);
        var usar = $"/CuentaPorPagar/ImputarNotaCredito/{nc}?returnUrl={Uri.EscapeDataString(pagar)}";
        Assert.Contains($"href=\"{usar}\"", antes);

        // «Usar la nota de crédito …»: la sugerencia ya cargada (los 300 en la factura), el botón con el importe y «Volver a Registrar pago».
        var pantalla = await HtmlAsync(operador, usar);
        Assert.Contains($"Usar la nota de crédito T3V-{prov}-NC de ", pantalla);
        Assert.Matches(@"<input type=""number"" id=""imputaciones_0__Monto""[^>]*value=""300(\.0+)?""", pantalla);
        Assert.Contains($"Usar<span data-cxp-submit-importe=\" \"> {Moneda(300m)}</span>", pantalla);
        Assert.Contains("Volver a Registrar pago", pantalla);
        Assert.Contains($"<input type=\"hidden\" name=\"returnUrl\" value=\"{pagar}\" />", pantalla);
        Assert.Contains($"<a href=\"{pagar}\" class=\"btn-erp-ghost\">Cancelar</a>", pantalla);

        // Al guardar se vuelve al pago, con el aviso de lo aplicado.
        var resp = await PostFormAsync(operador, $"/CuentaPorPagar/ImputarNotaCredito/{nc}", ("claveIdempotencia", "t3v-" + prov),
            ("imputaciones[0].ComprobanteId", factura.ToString()), ("imputaciones[0].Monto", "300"), ("returnUrl", pagar));
        Assert.Equal(pagar, DestinoRedireccion(resp));

        // De vuelta en el pago: ya no hay nada a favor ni desglose, y la factura tiene el saldo nuevo (700). «Le debés» sigue en 700:
        // lo que estaba a favor ya estaba restado.
        var despues = await HtmlAsync(operador, pagar);
        Assert.Contains($"Usaste la nota de crédito T3V-{prov}-NC", despues);
        Assert.Equal(("Le debés", Moneda(700m)), LeDebesDe(despues, "pago después"));
        Assert.DoesNotContain("data-le-debes-desglose", despues);
        Assert.DoesNotContain("data-cxp-a-favor", despues);
        Assert.Matches($@"<input type=""number"" id=""Imputaciones_0__Monto""[^>]*max=""700(\.0+)?""", despues);
        Assert.Equal(700m, (await LeerComprobanteAsync(factura)).SaldoPendiente);

        // Sin vuelta, como siempre: a la nota de crédito.
        var otraNc = await SembrarComprobanteAsync(prov, "T3V-" + prov + "-NC2", 50m, TipoComprobanteProveedor.NotaCredito);
        var sinVuelta = await PostFormAsync(operador, $"/CuentaPorPagar/ImputarNotaCredito/{otraNc}", ("claveIdempotencia", "t3v2-" + prov),
            ("imputaciones[0].ComprobanteId", factura.ToString()), ("imputaciones[0].Monto", "50"));
        Assert.Equal($"/CuentaPorPagar/Detalle/{otraNc}", DestinoRedireccion(sinVuelta));
    }

    [Fact]
    public async Task UsarUnAdelantoDesdeElPago_VuelveAlPago_YLaSugerenciaVaDeLaFacturaMasViejaALaMasNueva()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor Adelanto al pago");
        var vieja = await SembrarComprobanteAsync(prov, "T3A-" + prov + "-1", 400m);
        var nueva = await SembrarComprobanteAsync(prov, "T3A-" + prov + "-2", 500m);
        await using (var ctx = await NuevoContextoAsync())
        {
            // La más vieja vence antes; la nueva vence después.
            (await ctx.ComprobantesProveedor.SingleAsync(c => c.Id == vieja)).FechaVencimiento = new DateTime(2026, 10, 1);
            (await ctx.ComprobantesProveedor.SingleAsync(c => c.Id == nueva)).FechaVencimiento = new DateTime(2026, 12, 1);
            await ctx.SaveChangesAsync();
        }
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);
        var anticipoId = IdDeRedireccion(await PostFormAsync(operador, "/CuentaPorPagar/Anticipar", ("ProveedorId", prov.ToString()),
            ("ClaveIdempotencia", "t3a-" + prov), ("Fecha", "2026-11-01"), ("Monto", "600"), ("OrigenFondosId", _origenId.ToString()),
            ("Medio", "Transferencia")));
        var pagar = $"/CuentaPorPagar/Pagar?proveedorId={prov}";

        var antes = await HtmlAsync(operador, pagar);
        Assert.Contains($"Tenés {Moneda(600m)} a favor", antes);
        var usar = $"/CuentaPorPagar/AplicarAnticipo/{anticipoId}?returnUrl={Uri.EscapeDataString(pagar)}";
        Assert.Contains($"href=\"{usar}\"", antes);

        // Recién registrado el adelanto no hay aplicación reciente: la sugerencia completa la vieja (400) y el resto va a la nueva (200).
        var pantalla = await HtmlAsync(operador, usar);
        Assert.Contains($"Usar el adelanto n.º {anticipoId} del 01/11/2026 de ", pantalla);
        Assert.Matches($@"name=""imputaciones\[0\]\.ComprobanteId"" value=""{vieja}""", pantalla);
        Assert.Matches(@"id=""imputaciones_0__Monto""[^>]*value=""400(\.0+)?""", pantalla);
        Assert.Matches($@"name=""imputaciones\[1\]\.ComprobanteId"" value=""{nueva}""", pantalla);
        Assert.Matches(@"id=""imputaciones_1__Monto""[^>]*value=""200(\.0+)?""", pantalla);

        var resp = await PostFormAsync(operador, $"/CuentaPorPagar/AplicarAnticipo/{anticipoId}", ("claveIdempotencia", "t3a-apl-" + prov),
            ("imputaciones[0].ComprobanteId", vieja.ToString()), ("imputaciones[0].Monto", "400"),
            ("imputaciones[1].ComprobanteId", nueva.ToString()), ("imputaciones[1].Monto", "200"), ("returnUrl", pagar));
        Assert.Equal(pagar, DestinoRedireccion(resp));
        var despues = await HtmlAsync(operador, pagar);
        Assert.DoesNotContain("data-cxp-a-favor", despues);
        Assert.Equal(("Le debés", Moneda(300m)), LeDebesDe(despues, "pago después del adelanto"));

        // Con una aplicación reciente de este adelanto no se sugiere nada (B-1): volver y enviar no la repite sin que se note.
        var otroAnticipo = IdDeRedireccion(await PostFormAsync(operador, "/CuentaPorPagar/Anticipar", ("ProveedorId", prov.ToString()),
            ("ClaveIdempotencia", "t3a2-" + prov), ("Fecha", "2026-11-02"), ("Monto", "100"), ("OrigenFondosId", _origenId.ToString()),
            ("Medio", "Transferencia")));
        Assert.Equal(HttpStatusCode.Redirect, (await PostFormAsync(operador, $"/CuentaPorPagar/AplicarAnticipo/{otroAnticipo}",
            ("claveIdempotencia", "t3a2-apl-" + prov), ("imputaciones[0].ComprobanteId", nueva.ToString()), ("imputaciones[0].Monto", "40"))).StatusCode);
        var conReciente = await HtmlAsync(operador, $"/CuentaPorPagar/AplicarAnticipo/{otroAnticipo}");
        Assert.NotNull(AvisoReciente(conReciente));
        Assert.DoesNotMatch(@"<input type=""number"" id=""imputaciones_0__Monto""[^>]*value=""\d", conReciente);
    }

    [Fact]
    public async Task LasDosClavesDeLaPaginaDePago_CadaModoEnviaConLaSuya_YReenviarLaMismaNoDuplica()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor Dos claves");
        var factura = await SembrarComprobanteAsync(prov, "T3K-" + prov, 800m);
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);

        // Los dos modos, con el mismo encabezado: «Pagar facturas» elegido en Pagar y «Adelantar dinero» en Anticipar.
        var pago = await HtmlAsync(operador, $"/CuentaPorPagar/Pagar?proveedorId={prov}");
        var adelanto = await HtmlAsync(operador, $"/CuentaPorPagar/Anticipar?proveedorId={prov}");
        foreach (var (html, elegido) in new[] { (pago, "Pagar facturas"), (adelanto, "Adelantar dinero") })
        {
            foreach (var (texto, destino) in new[] { ("Pagar facturas", "Pagar"), ("Adelantar dinero", "Anticipar") })
            {
                var enlace = EnlaceDe(html, texto);
                Assert.Contains("class=\"modulo-subtab\"", enlace);
                Assert.Contains($"href=\"/CuentaPorPagar/{destino}?proveedorId={prov}\"", enlace);
                Assert.Equal(texto == elegido, enlace.Contains("aria-current=\"page\"", StringComparison.Ordinal));
            }
        }
        foreach (var html in new[] { pago, adelanto })
        {
            Assert.Contains("Pagar a Proveedor Dos claves", html);
            Assert.Matches(@"data-cxp-pago-cuit>CUIT \d{2}-\d{8}-\d<", html);
            Assert.Contains("max=\"", Regex.Match(html, @"<input id=""Fecha""[^>]*>").Value);
        }
        Assert.Equal(new[] { "/CuentaPorPagar/Pagar" }, EnviosDe(pago));
        Assert.Equal(new[] { "/CuentaPorPagar/Anticipar" }, EnviosDe(adelanto));
        Assert.Contains("Este adelanto no sale de la Caja de ventas.", adelanto);
        Assert.Contains("Este pago no sale de la Caja de ventas.", pago);

        // Cada modo con su propia clave.
        var clavePago = ClaveDe(pago);
        var claveAdelanto = ClaveDe(adelanto);
        Assert.NotEqual(clavePago, claveAdelanto);

        (string, string)[] Pago() => new[]
        {
            ("ProveedorId", prov.ToString()), ("ClaveIdempotencia", clavePago), ("Fecha", "2026-11-05"), ("OrigenFondosId", _origenId.ToString()),
            ("Medio", "Transferencia"), ("Monto", "300"), ("Imputaciones[0].ComprobanteId", factura.ToString()), ("Imputaciones[0].Monto", "300")
        };
        (string, string)[] Adelanto() => new[]
        {
            ("ProveedorId", prov.ToString()), ("ClaveIdempotencia", claveAdelanto), ("Fecha", "2026-11-05"), ("Monto", "150"),
            ("OrigenFondosId", _origenId.ToString()), ("Medio", "Transferencia")
        };

        var primerPago = DestinoRedireccion(await PostFormAsync(operador, "/CuentaPorPagar/Pagar", Pago()));
        var primerAdelanto = DestinoRedireccion(await PostFormAsync(operador, "/CuentaPorPagar/Anticipar", Adelanto()));
        // Reenviar lo mismo (misma clave) lleva a lo ya registrado, sin duplicar.
        Assert.Equal(primerPago, DestinoRedireccion(await PostFormAsync(operador, "/CuentaPorPagar/Pagar", Pago())));
        Assert.Equal(primerAdelanto, DestinoRedireccion(await PostFormAsync(operador, "/CuentaPorPagar/Anticipar", Adelanto())));
        Assert.Matches(@"^/CuentaPorPagar/Pago/\d+$", primerPago);
        Assert.Matches(@"^/CuentaPorPagar/Anticipo/\d+$", primerAdelanto);

        await using var ctx = await NuevoContextoAsync();
        Assert.Equal(1, await ctx.PagosProveedor.CountAsync(p => p.ProveedorId == prov));
        Assert.Equal(1, await ctx.AnticiposProveedor.CountAsync(a => a.ProveedorId == prov));
        Assert.Equal(500m, (await LeerComprobanteAsync(factura)).SaldoPendiente);
    }

    [Fact]
    public async Task Pagar_SoloConElComprobante_TomaSuProveedor_YLaFacturaVaPrimeraConSuSaldo()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor Solo comprobante");
        var primera = await SembrarComprobanteAsync(prov, "T3C-" + prov + "-1", 100m);
        var elegida = await SembrarComprobanteAsync(prov, "T3C-" + prov + "-2", 250m);
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);

        var html = await HtmlAsync(operador, $"/CuentaPorPagar/Pagar?comprobanteId={elegida}");
        Assert.Contains("Pagar a Proveedor Solo comprobante", html);
        Assert.Contains($"<input type=\"hidden\" name=\"ProveedorId\" value=\"{prov}\" />", html);
        Assert.Matches($@"name=""Imputaciones\[0\]\.ComprobanteId"" value=""{elegida}""", html);
        Assert.Matches($@"name=""Imputaciones\[1\]\.ComprobanteId"" value=""{primera}""", html);
        Assert.Matches(@"id=""Imputaciones_0__Monto""[^>]*value=""250(\.0+)?""", html);
        Assert.Contains($"Registrar pago<span data-cxp-submit-importe=\" de \"> de {Moneda(250m)}</span>", html);

        // Un comprobante que no existe: la pantalla pide el proveedor, con el buscador (S-04) y no con un desplegable de todos.
        var sinProveedor = await HtmlAsync(operador, "/CuentaPorPagar/Pagar?comprobanteId=999999");
        Assert.Contains("¿A qué proveedor le pagás?", sinProveedor);
        Assert.Contains("data-proveedor-buscador data-proveedor-destino=\"#proveedorId\"", sinProveedor);
        Assert.Contains("data-proveedor-solo-activos", sinProveedor);
        Assert.DoesNotContain("<select id=\"proveedorId\"", sinProveedor);
        Assert.Contains("¿A qué proveedor le adelantás?", await HtmlAsync(operador, "/CuentaPorPagar/Anticipar"));
    }

    [Fact]
    public async Task ElOrigen_ConVariasCuentasLaUltimaQueUsasteVaPrimeraSinElegir_YAlRechazarSeRespetaLoElegido()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor Ultimo origen");
        var factura = await SembrarComprobanteAsync(prov, "T3O-" + prov, 900m);
        int miOrigen;
        await using (var ctx = await NuevoContextoAsync())
        {
            var origen = new OrigenFondos
            {
                Codigo = "T3O" + Interlocked.Increment(ref _codigoTanda3), Nombre = "Banco Tanda 3", Tipo = TipoOrigenFondos.CuentaBancaria, Activo = true
            };
            ctx.OrigenesFondos.Add(origen);
            await ctx.SaveChangesAsync();
            miOrigen = origen.Id;
        }
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);
        Assert.Equal(HttpStatusCode.Redirect, (await PostFormAsync(operador, "/CuentaPorPagar/Pagar", ("ProveedorId", prov.ToString()),
            ("ClaveIdempotencia", "t3o-" + prov), ("Fecha", "2026-11-05"), ("OrigenFondosId", miOrigen.ToString()), ("Medio", "Transferencia"),
            ("Monto", "100"), ("Imputaciones[0].ComprobanteId", factura.ToString()), ("Imputaciones[0].Monto", "100"))).StatusCode);

        // Hay al menos dos cuentas activas (la de siempre y esta): ninguna va elegida y la última que usó la persona va primera.
        foreach (var url in new[] { $"/CuentaPorPagar/Pagar?proveedorId={prov}", $"/CuentaPorPagar/Anticipar?proveedorId={prov}" })
        {
            var opciones = OpcionesDeOrigen(await HtmlAsync(operador, url));
            Assert.True(opciones.Count >= 2);
            Assert.Equal((miOrigen.ToString(), "Banco Tanda 3 (la última que usaste)", false), opciones[0]);
            Assert.DoesNotContain(opciones, o => o.Elegida);
            Assert.Single(opciones, o => o.Texto.Contains("la última que usaste"));
        }

        // Rechazado el envío (sin fecha), se respeta la cuenta elegida.
        var rechazo = await PostFormAsync(operador, "/CuentaPorPagar/Pagar", ("ProveedorId", prov.ToString()), ("ClaveIdempotencia", "t3o2-" + prov),
            ("OrigenFondosId", _origenId.ToString()), ("Medio", "Efectivo"), ("Monto", "100"),
            ("Imputaciones[0].ComprobanteId", factura.ToString()), ("Imputaciones[0].Monto", "100"));
        Assert.Equal(HttpStatusCode.OK, rechazo.StatusCode);
        var rechazado = WebUtility.HtmlDecode(await rechazo.Content.ReadAsStringAsync());
        var elegidas = OpcionesDeOrigen(rechazado).Where(o => o.Elegida).ToList();
        Assert.Equal(_origenId.ToString(), Assert.Single(elegidas).Valor);
        Assert.Matches(@"<input type=""radio"" id=""Medio-Efectivo"" name=""Medio"" value=""Efectivo"" checked=""checked""", rechazado);

        await using (var ctx = await NuevoContextoAsync())
        {
            // La cuenta de esta prueba no queda como otra cuenta activa para las demás.
            (await ctx.OrigenesFondos.SingleAsync(o => o.Id == miOrigen)).Activo = false;
            await ctx.SaveChangesAsync();
        }
    }
}
