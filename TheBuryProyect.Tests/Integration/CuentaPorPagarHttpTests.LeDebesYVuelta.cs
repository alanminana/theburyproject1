using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tanda 2 de Proveedores, por el pipeline HTTP real:
/// - S-02: «Le debés» es la misma cifra en el listado filtrado por el proveedor, el pago, la cuenta corriente y la antigüedad;
/// - S-11: la vuelta al lugar (returnUrl) se usa solo si es local, en «Cancelar», en el envío rechazado y después de guardar, en
///   Registrar pago y en Tesorería; una dirección de otro sitio se ignora.
/// </summary>
public partial class CuentaPorPagarHttpTests
{
    private static int _codigoVuelta;

    /// <summary>El rótulo y el importe de «Le debés» (parcial _LeDebes): tiene que haber uno solo en la pantalla.</summary>
    private static (string Etiqueta, string Importe) LeDebesDe(string html, string url)
    {
        Assert.Single(Regex.Matches(html, "data-le-debes-importe"));
        var m = Regex.Match(html, @"<dt class=""erp-total__etiqueta"">([^<]+)</dt>\s*<dd class=""erp-total__importe"" data-le-debes-importe>([^<]+)</dd>");
        Assert.True(m.Success, $"{url}: sin «Le debés».");
        return (m.Groups[1].Value.Trim(), m.Groups[2].Value.Trim());
    }

    private async Task<int> PagarAsync(HttpClient client, int proveedorId, int facturaId, decimal monto, params (string, string)[] extra)
    {
        var campos = new List<(string, string)>
        {
            ("ProveedorId", proveedorId.ToString()), ("Fecha", "2026-11-05"), ("OrigenFondosId", _origenId.ToString()), ("Medio", "Transferencia"),
            ("Monto", monto.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("Imputaciones[0].ComprobanteId", facturaId.ToString()),
            ("Imputaciones[0].Monto", monto.ToString(System.Globalization.CultureInfo.InvariantCulture))
        };
        campos.AddRange(extra);
        var resp = await PostFormAsync(client, "/CuentaPorPagar/Pagar", campos.ToArray());
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        await using var ctx = await NuevoContextoAsync();
        return (await ctx.PagosProveedor.AsNoTracking().Where(p => p.ProveedorId == proveedorId).OrderByDescending(p => p.Id).FirstAsync()).Id;
    }

    [Fact]
    public async Task LeDebes_EsLaMismaCifraEnElListadoDelProveedorElPagoLaCuentaCorrienteYLaAntiguedad()
    {
        // Una factura de 1.000 con un pago de 400, una nota de crédito de 150 sin aplicar y un anticipo de 100: le debés 350.
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor Le debés");
        var factura = await SembrarComprobanteAsync(prov, "LD-" + prov + "-F", 1000m);
        await SembrarComprobanteAsync(prov, "LD-" + prov + "-NC", 150m, TipoComprobanteProveedor.NotaCredito);
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);
        await PagarAsync(operador, prov, factura, 400m);
        Assert.Equal(HttpStatusCode.Redirect, (await PostFormAsync(operador, "/CuentaPorPagar/Anticipar", ("ProveedorId", prov.ToString()),
            ("ClaveIdempotencia", "ld-ant-" + prov), ("Fecha", "2026-11-06"), ("Monto", "100"), ("OrigenFondosId", _origenId.ToString()),
            ("Medio", "Transferencia"))).StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var servicio = scope.ServiceProvider.GetRequiredService<ICuentaPorPagarService>();
            var deuda = await servicio.ObtenerDeudaAsync(prov);
            Assert.Equal(350m, deuda.LeDebes);
            Assert.Equal((await servicio.ObtenerEstadoCuentaAsync(prov))!.SaldoNeto, deuda.LeDebes);
            // La antigüedad: los tramos son las facturas sin pagar; lo que está a favor va aparte y, restado, da «Le debés».
            var linea = Assert.Single((await servicio.ObtenerAntiguedadAsync(prov)).Proveedores);
            Assert.Equal((600m, 250m), (linea.Total, linea.AFavorSinAplicar));
            Assert.Equal(deuda.LeDebes, linea.Total - linea.AFavorSinAplicar);
        }

        var esperado = CuentaPorPagarUiHelper.Moneda(350m).Replace('\u00a0', ' ');
        foreach (var url in new[]
                 {
                     $"/CuentaPorPagar?ProveedorId={prov}", $"/CuentaPorPagar/Pagar?proveedorId={prov}",
                     $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}", $"/CuentaPorPagar/Antiguedad?proveedorId={prov}"
                 })
        {
            var html = await HtmlAsync(operador, url);
            Assert.Equal(("Le debés", esperado), LeDebesDe(html, url));
            Assert.Contains("a favor tuyo", html); // el desglose: hay notas de crédito y anticipos sin aplicar
        }

        // La búsqueda no cambia «Le debés»: solo la lista.
        var buscado = await HtmlAsync(operador, $"/CuentaPorPagar?ProveedorId={prov}&Busqueda=NO-EXISTE");
        Assert.Equal(("Le debés", esperado), LeDebesDe(buscado, "búsqueda sin resultados"));
        // En el pago, «Le debés» con su desglose y, debajo, solo cuántas facturas quedan sin pagar: el importe ya está en el desglose.
        var pago = await HtmlAsync(operador, $"/CuentaPorPagar/Pagar?proveedorId={prov}");
        Assert.Equal(("Le debés", esperado), LeDebesDe(pago, "pago"));
        Assert.Contains("Es 1 factura sin pagar.", pago);
        // Sin proveedor, el listado habla de todos: «Les debés» (o «Tenés a favor», si lo de las otras pruebas diera negativo).
        Assert.Contains(LeDebesDe(await HtmlAsync(operador, "/CuentaPorPagar"), "todos").Etiqueta, new[] { "Les debés", "Tenés a favor" });
    }

    [Fact]
    public async Task EstadosYVocabulario_LaInsigniaElFiltroYLaCuentaCorrienteUsanLosMismosNombres()
    {
        // P-33: «Sin pagar», «Pago parcial», «Pagada», «Anulada»; el filtro rápido «Pagadas». P-34: «Compras y cargos» y «Pagos y créditos».
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor Estados");
        var sinPagar = await SembrarComprobanteAsync(prov, "EST-" + prov + "-1", 500m);
        var parcial = await SembrarComprobanteAsync(prov, "EST-" + prov + "-2", 500m);
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);
        await PagarAsync(operador, prov, parcial, 100m);

        var listado = await HtmlAsync(operador, $"/CuentaPorPagar?ProveedorId={prov}");
        Assert.Contains(">Sin pagar</span>", listado);
        Assert.Contains(">Pago parcial</span>", listado);
        Assert.Contains(">Pagadas</a>", listado);
        Assert.DoesNotContain(">Pagados</a>", listado);
        Assert.DoesNotContain(">Pendiente</span>", listado);

        var detalle = await HtmlAsync(operador, $"/CuentaPorPagar/Detalle/{sinPagar}");
        Assert.Contains(">Sin pagar</span>", detalle);

        var cuenta = await HtmlAsync(operador, $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}");
        Assert.Contains(">Compras y cargos</th>", cuenta);
        Assert.Contains(">Pagos y créditos</th>", cuenta);
        Assert.Contains(">Facturas sin pagar</dt>", cuenta);
        Assert.Equal(2, Regex.Matches(cuenta, "Ya restado en «Le debés»").Count);
    }

    [Theory]
    [InlineData("https://otro.sitio/robar")]
    [InlineData("//otro.sitio")]
    [InlineData("/\\otro.sitio")]
    public async Task Pagar_UnaVueltaAOtroSitio_SeIgnoraEnCancelarYDespuesDeGuardar(string externa)
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor Vuelta externa");
        var factura = await SembrarComprobanteAsync(prov, "VE-" + prov, 300m);
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);

        var form = await HtmlAsync(operador, $"/CuentaPorPagar/Pagar?proveedorId={prov}&returnUrl={Uri.EscapeDataString(externa)}");
        Assert.DoesNotContain("otro.sitio", form);
        Assert.Contains("<a href=\"/CuentaPorPagar\" class=\"btn-erp-ghost\">Cancelar</a>", form);

        var resp = await PostFormAsync(operador, "/CuentaPorPagar/Pagar", ("ProveedorId", prov.ToString()), ("Fecha", "2026-11-05"),
            ("OrigenFondosId", _origenId.ToString()), ("Medio", "Transferencia"), ("Monto", "300"), ("Imputaciones[0].ComprobanteId", factura.ToString()),
            ("Imputaciones[0].Monto", "300"), ("returnUrl", externa));
        var destino = DestinoRedireccion(resp);
        Assert.Matches(@"^/CuentaPorPagar/Pago/\d+$", destino); // va adonde iba siempre, sin la vuelta
    }

    [Fact]
    public async Task Pagar_UnaVueltaLocal_SeUsaEnCancelarEnElRechazoYDespuesDeGuardar()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor Vuelta local");
        var factura = await SembrarComprobanteAsync(prov, "VL-" + prov, 300m);
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);
        var origen = $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}";

        // La fila «Pagar» de la cuenta corriente lleva la vuelta a la cuenta corriente.
        var cuenta = await HtmlAsync(operador, origen);
        Assert.Contains($"/CuentaPorPagar/Pagar?proveedorId={prov}&comprobanteId={factura}&returnUrl={Uri.EscapeDataString(origen)}", cuenta);

        var form = await HtmlAsync(operador, $"/CuentaPorPagar/Pagar?proveedorId={prov}&comprobanteId={factura}&returnUrl={Uri.EscapeDataString(origen)}");
        Assert.Contains($"<a href=\"{origen}\" class=\"btn-erp-ghost\">Cancelar</a>", form);
        Assert.Contains("Volver a la cuenta corriente", form);
        Assert.Contains($"<input type=\"hidden\" name=\"returnUrl\" value=\"{origen}\" />", form);

        // Rechazado (sin origen de los fondos): el formulario vuelve con la misma vuelta.
        var rechazo = await PostFormAsync(operador, "/CuentaPorPagar/Pagar", ("ProveedorId", prov.ToString()), ("Fecha", "2026-11-05"),
            ("Medio", "Transferencia"), ("Monto", "300"), ("Imputaciones[0].ComprobanteId", factura.ToString()), ("Imputaciones[0].Monto", "300"),
            ("returnUrl", origen));
        Assert.Equal(HttpStatusCode.OK, rechazo.StatusCode);
        var rechazado = WebUtility.HtmlDecode(await rechazo.Content.ReadAsStringAsync());
        Assert.Contains($"<a href=\"{origen}\" class=\"btn-erp-ghost\">Cancelar</a>", rechazado);
        Assert.Contains($"<input type=\"hidden\" name=\"returnUrl\" value=\"{origen}\" />", rechazado);

        // Guardado: va al pago, como siempre, con la vuelta; el pago ofrece volver a la cuenta corriente.
        var pagoId = await PagarAsync(operador, prov, factura, 300m, ("returnUrl", origen));
        await using (var ctx = await NuevoContextoAsync())
            Assert.Equal(1, await ctx.PagosProveedor.CountAsync(p => p.ProveedorId == prov));
        var pago = await HtmlAsync(operador, $"/CuentaPorPagar/Pago/{pagoId}?returnUrl={Uri.EscapeDataString(origen)}");
        Assert.Contains($"<a href=\"{origen}\" class=\"btn-erp-secondary erp-volver__enlace\" data-erp-volver>", pago);
        Assert.Contains("Volver a la cuenta corriente", pago);
    }

    [Fact]
    public async Task Pagar_DespuesDeGuardar_LaRedireccionLlevaLaVueltaYElAvisoNombraAlProveedor()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor Aviso");
        var factura = await SembrarComprobanteAsync(prov, "AV-" + prov, 250m);
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);
        var origen = $"/CuentaPorPagar?ProveedorId={prov}&Busqueda=AV";

        var resp = await PostFormAsync(operador, "/CuentaPorPagar/Pagar", ("ProveedorId", prov.ToString()), ("Fecha", "2026-11-05"),
            ("OrigenFondosId", _origenId.ToString()), ("Medio", "Transferencia"), ("Monto", "250"), ("Imputaciones[0].ComprobanteId", factura.ToString()),
            ("Imputaciones[0].Monto", "250"), ("returnUrl", origen));
        var destino = DestinoRedireccion(resp);
        Assert.Matches(@"^/CuentaPorPagar/Pago/\d+\?returnUrl=", destino);
        Assert.EndsWith("returnUrl=" + Uri.EscapeDataString(origen), destino);

        var pago = await HtmlAsync(operador, destino);
        Assert.Contains("Registraste el pago de " + CuentaPorPagarUiHelper.Moneda(250m).Replace('\u00a0', ' ') + " a Proveedor Aviso", pago);
        Assert.Contains("Volver a Facturas", pago);
    }

    [Theory]
    [InlineData("https://otro.sitio")]
    [InlineData("//otro.sitio")]
    public async Task Tesoreria_UnaVueltaAOtroSitio_SeIgnoraEnCancelarYDespuesDeGuardar(string externa)
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.TesoreriaConfiguradorUserId);

        // Desde la tanda 7, «Crear» es la ventana «Nueva cuenta de pago» de Pagos hechos: una vuelta de otro sitio no se usa.
        Assert.Equal("/Tesoreria?cuentas=nueva", DestinoRedireccion(await client.GetAsync($"/Tesoreria/Crear?returnUrl={Uri.EscapeDataString(externa)}")));

        var codigo = "RX" + Interlocked.Increment(ref _codigoVuelta);
        var resp = await PostFormAsync(client, "/Tesoreria/Guardar", ("Codigo", codigo), ("Nombre", "Vuelta externa"), ("Tipo", "2"),
            ("Orden", "1"), ("Activo", "true"), ("returnUrl", externa));
        Assert.Equal("/Tesoreria", DestinoRedireccion(resp));
    }

    [Fact]
    public async Task Tesoreria_LaVueltaConElPeriodo_SeUsaEnCancelarDespuesDeGuardarYDespuesDeEliminar()
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.TesoreriaConfiguradorUserId);
        var origen = "/Tesoreria?desde=2026-10-01&hasta=2026-10-31";

        // Tanda 7: las cuentas se cargan en la ventana de Pagos hechos; su formulario vuelve a la lista de cuentas con el período.
        var listado = await HtmlAsync(client, origen);
        Assert.Contains($"name=\"returnUrl\" value=\"{origen}&cuentas=lista\"", listado);
        // Las direcciones de antes abren esa ventana y conservan el período.
        Assert.Equal(origen + "&cuentas=nueva", DestinoRedireccion(await client.GetAsync("/Tesoreria/Crear?returnUrl=" + Uri.EscapeDataString(origen))));

        var codigo = "RL" + Interlocked.Increment(ref _codigoVuelta);
        var guardar = await PostFormAsync(client, "/Tesoreria/Guardar", ("Codigo", codigo), ("Nombre", "Vuelta con período"), ("Tipo", "2"),
            ("Orden", "1"), ("Activo", "true"), ("returnUrl", origen));
        Assert.Equal(origen, DestinoRedireccion(guardar));

        int id;
        await using (var ctx = await NuevoContextoAsync())
            id = (await ctx.OrigenesFondos.AsNoTracking().SingleAsync(o => o.Codigo == codigo)).Id;
        // «Editar» abre la ventana de esa cuenta en el mismo período, y «Eliminar» vuelve a ese período.
        Assert.Equal($"{origen}&cuentas=editar&id={id}",
            DestinoRedireccion(await client.GetAsync($"/Tesoreria/Editar/{id}?returnUrl=" + Uri.EscapeDataString(origen))));
        var eliminar = await PostFormAsync(client, $"/Tesoreria/Eliminar/{id}", ("returnUrl", origen));
        Assert.Equal(origen, DestinoRedireccion(eliminar));
        await using (var ctx = await NuevoContextoAsync())
            Assert.True((await ctx.OrigenesFondos.AsNoTracking().SingleAsync(o => o.Id == id)).IsDeleted);
    }
}
