using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tanda 5 de Proveedores, el comprobante por el pipeline HTTP real:
/// - A-1: sin el paso «¿De qué proveedor?»; el formulario se abre con el buscador y la dirección vieja de ese paso llega al formulario;
/// - B-3: el aviso de factura repetida («A-0001-00001234» y «A-1-1234») es una lectura aparte que no bloquea el alta;
/// - S-05: desde una orden, el panel con los importes de la orden y de lo recibido, y «Volver» a la orden;
/// - adónde se va después de registrar: la orden, el detalle o «usar» la nota de crédito;
/// - S-10 c: el detalle con las acciones arriba, sin secciones vacías y con «Pago n.º».
/// </summary>
public partial class CuentaPorPagarHttpTests
{
    private static (string, string)[] CamposComprobante(int proveedorId, string numero, string tipo = "Factura", int? ordenId = null,
        decimal total = 1210m, params (string, string)[] extra)
    {
        var neto = tipo == "NotaCredito" ? total : Math.Round(total / 1.21m, 2);
        var campos = new List<(string, string)>
        {
            ("ProveedorId", proveedorId.ToString()), ("Tipo", tipo), ("NumeroComprobante", numero), ("FechaEmision", "2026-11-01"),
            ("ImporteNeto", neto.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("ImporteIva", (total - neto).ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("ImporteTotal", total.ToString(System.Globalization.CultureInfo.InvariantCulture))
        };
        if (ordenId.HasValue)
            campos.Add(("OrdenCompraId", ordenId.Value.ToString()));
        campos.AddRange(extra);
        return campos.ToArray();
    }

    [Fact]
    public async Task Crear_SinProveedor_AbreElFormularioConElBuscador_YLaDireccionViejaDelPasoUnoLlegaAlFormulario()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Sin paso uno");
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);

        var vacio = await HtmlAsync(operador, "/CuentaPorPagar/Crear");
        Assert.DoesNotContain("¿De qué proveedor", vacio);
        Assert.DoesNotContain(">Continuar</button>", vacio);
        Assert.Contains("data-cxp-comprobante", vacio);
        Assert.Contains("id=\"ProveedorId-buscar\"", vacio);
        Assert.Matches(@"<input type=""hidden"" id=""ProveedorId"" name=""ProveedorId"" />", vacio);

        // La dirección que armaba el paso 1 (GET con proveedorId, tipo y returnUrl) abre el formulario con el proveedor elegido.
        var viejo = await HtmlAsync(operador, $"/CuentaPorPagar/Crear?proveedorId={prov}&tipo=NotaCredito&returnUrl=%2FCuentaPorPagar");
        Assert.Contains($"<input type=\"hidden\" id=\"ProveedorId\" name=\"ProveedorId\" value=\"{prov}\" />", viejo);
        Assert.Matches("value=\"[^\"]*Sin paso uno[^\"]*\"", viejo);
        Assert.Matches(@"id=""Tipo-NotaCredito"" name=""Tipo"" value=""NotaCredito"" checked=""checked""", viejo);
        Assert.Contains("name=\"returnUrl\" value=\"/CuentaPorPagar\"", viejo);

        var registrar = await PostFormAsync(operador, "/CuentaPorPagar/Crear", CamposComprobante(prov, "SP1-" + prov));
        Assert.Matches(@"^/CuentaPorPagar/Detalle/\d+$", DestinoRedireccion(registrar));
    }

    [Fact]
    public async Task Crear_ConNotaDeCredito_ElVencimientoYLaOrdenVanOcultosYSinEnviarse()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Nota sin vence");
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);

        var html = await HtmlAsync(operador, $"/CuentaPorPagar/Crear?proveedorId={prov}&tipo=NotaCredito");

        Assert.Equal(2, Regex.Matches(html, @"<div class=""erp-campo"" data-cxp-sin-nota-credito hidden=""hidden"">").Count);
        Assert.Matches(@"id=""FechaVencimiento""[^>]*disabled=""disabled""", html);
        Assert.Matches(@"id=""OrdenCompraId""[^>]*disabled=""disabled""", html);
        var factura = await HtmlAsync(operador, $"/CuentaPorPagar/Crear?proveedorId={prov}");
        Assert.DoesNotContain("data-cxp-sin-nota-credito hidden", factura);
        Assert.DoesNotMatch(@"id=""FechaVencimiento""[^>]*disabled", factura);
    }

    [Fact]
    public async Task ComprobantesParecidos_AvisaLaMismaFacturaEscritaDeOtraForma_YNoBloqueaElAlta()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Repetida");
        var cargada = await SembrarComprobanteAsync(prov, "A-0001-00001234", 9000m);
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);

        var resp = await operador.GetAsync($"/CuentaPorPagar/ComprobantesParecidos?proveedorId={prov}&tipo=Factura&numero=A-1-1234");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Contains("no-store", resp.Headers.CacheControl?.ToString());
        using (var json = JsonDocument.Parse(await resp.Content.ReadAsStringAsync()))
        {
            var aviso = Assert.Single(json.RootElement.EnumerateArray().ToList());
            Assert.Equal(cargada, aviso.GetProperty("id").GetInt32());
            Assert.Equal($"/CuentaPorPagar/Detalle/{cargada}", aviso.GetProperty("url").GetString());
            var texto = aviso.GetProperty("texto").GetString()!.Replace('\u00a0', ' ');
            Assert.Matches(@"^Ya cargaste A-0001-00001234 el \d{2}/\d{2}/\d{4} por \$ 9\.000,00$", texto);
        }

        // Otro tipo o un número con otros dígitos: nada que avisar.
        foreach (var url in new[] { $"tipo=NotaCredito&numero=A-1-1234", $"tipo=Factura&numero=A-1-1235", "tipo=Factura&numero=" })
        {
            var otro = await operador.GetStringAsync($"/CuentaPorPagar/ComprobantesParecidos?proveedorId={prov}&{url}");
            Assert.Equal("[]", otro);
        }

        // Es un aviso: el alta con el mismo número escrito de otra forma se registra (la unicidad sigue siendo por texto).
        var alta = await PostFormAsync(operador, "/CuentaPorPagar/Crear", CamposComprobante(prov, "A-1-1234"));
        Assert.Equal(HttpStatusCode.Redirect, alta.StatusCode);
        await using var ctx = await NuevoContextoAsync();
        Assert.Equal(2, await ctx.ComprobantesProveedor.CountAsync(c => c.ProveedorId == prov));
    }

    [Fact]
    public async Task LasLecturasDelFormulario_PidenElPermisoDeRegistrarComprobantes()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Lecturas con permiso");
        using var soloLectura = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpSoloLecturaUserId);
        using var anulador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpAnuladorUserId);

        foreach (var client in new[] { soloLectura, anulador })
        {
            AssertDenegado(await client.GetAsync($"/CuentaPorPagar/ComprobantesParecidos?proveedorId={prov}&tipo=Factura&numero=1"));
            AssertDenegado(await client.GetAsync($"/CuentaPorPagar/OrdenesDelProveedor?proveedorId={prov}"));
        }
    }

    [Fact]
    public async Task OrdenesDelProveedor_SonLasDelProveedorElegido_ParaElCampoOpcional()
    {
        var (prov, oc) = await SembrarProveedorConOrdenAsync("Órdenes del proveedor");
        var (otro, ocOtro) = await SembrarProveedorConOrdenAsync("Otro proveedor");
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);

        async Task<List<(int Id, string? Numero)>> OrdenesAsync(int proveedorId)
        {
            using var json = JsonDocument.Parse(await operador.GetStringAsync($"/CuentaPorPagar/OrdenesDelProveedor?proveedorId={proveedorId}"));
            return json.RootElement.EnumerateArray().Select(o => (o.GetProperty("id").GetInt32(), o.GetProperty("numero").GetString())).ToList();
        }

        Assert.Equal([(oc, "OC-HTTP-" + prov)], await OrdenesAsync(prov));
        Assert.Equal([(ocOtro, "OC-HTTP-" + otro)], await OrdenesAsync(otro));
        Assert.Empty(await OrdenesAsync(0));
    }

    /// <summary>Una orden recibida en parte: 10 × $ 121 pedidas y 4 recibidas, con otra orden del proveedor sin factura.</summary>
    private async Task<(int Proveedor, int Orden, int Otra)> SembrarOrdenRecibidaEnParteAsync(string razon)
    {
        await using var ctx = await NuevoContextoAsync();
        var prov = new Proveedor { Cuit = Interlocked.Increment(ref _cuit).ToString(), RazonSocial = razon + " " + _cuit, Activo = true };
        var codigo = Guid.NewGuid().ToString("N")[..8];
        var categoria = new Categoria { Codigo = codigo, Nombre = "Cat-" + codigo, Activo = true };
        var marca = new Marca { Codigo = codigo, Nombre = "Marca-" + codigo, Activo = true };
        ctx.AddRange(prov, categoria, marca);
        await ctx.SaveChangesAsync();
        var producto = new Producto
        {
            Codigo = codigo, Nombre = "Prod-" + codigo, CategoriaId = categoria.Id, MarcaId = marca.Id, PrecioCompra = 100m, PrecioVenta = 150m,
            PorcentajeIVA = 21m, Activo = true
        };
        ctx.Productos.Add(producto);
        await ctx.SaveChangesAsync();
        var orden = new OrdenCompra
        {
            Numero = "OC-T5-" + prov.Id, ProveedorId = prov.Id, Estado = EstadoOrdenCompra.EnTransito, FechaEmision = DateTime.UtcNow,
            Subtotal = 1210m, Total = 1210m, Iva = 210m,
            Detalles = [new OrdenCompraDetalle { ProductoId = producto.Id, Cantidad = 10, CantidadRecibida = 4, PrecioUnitario = 121m, Subtotal = 1210m, IvaImporte = 210m }]
        };
        var otra = new OrdenCompra
        {
            Numero = "OC-T5B-" + prov.Id, ProveedorId = prov.Id, Estado = EstadoOrdenCompra.Confirmada, FechaEmision = DateTime.UtcNow.AddDays(-1),
            Subtotal = 500m, Total = 500m, Iva = 0m
        };
        ctx.OrdenesCompra.AddRange(orden, otra);
        await ctx.SaveChangesAsync();
        return (prov.Id, orden.Id, otra.Id);
    }

    [Fact]
    public async Task Crear_DesdeUnaOrden_MuestraElPanelConLosImportesDelServidor_YVuelveALaOrden()
    {
        var (prov, oc, otra) = await SembrarOrdenRecibidaEnParteAsync("Panel de la orden");
        using var admin = _factory.CreateAuthenticatedClient();

        var html = await HtmlAsync(admin, $"/CuentaPorPagar/Crear?ordenCompraId={oc}");

        Assert.Contains("<h1 class=\"erp-encabezado__titulo\">Cargar factura de Panel de la orden", html);
        Assert.Contains("CUIT ", html);
        // Sin returnUrl, «Volver» lleva a la ficha de la orden, y el envío la lleva.
        Assert.Contains($"href=\"/OrdenCompra/Details/{oc}\"", html);
        Assert.Contains($"name=\"returnUrl\" value=\"/OrdenCompra/Details/{oc}\"", html);
        Assert.Contains("data-cxp-orden-panel", html);
        // Los importes de la orden y de lo recibido vienen calculados: 4 de 10 a $ 121 = $ 484.
        Assert.Contains("<dd data-cxp-orden-total>$ 1.210,00</dd>", html);
        Assert.Contains("<dd data-cxp-orden-iva>$ 210,00</dd>", html);
        Assert.Contains("(4 de 10)", html);
        Assert.Contains("<dd data-cxp-orden-recibido>$ 484,00</dd>", html);
        Assert.Contains($"<option value=\"{oc}\" selected=\"selected\"", html);
        Assert.Contains($"<option value=\"{otra}\"", html);
        Assert.Contains("data-neto=\"1000.00\" data-iva=\"210.00\"", html);
        // Nunca completa los importes solo (D-03): vienen vacíos hasta que se toca «Usar los importes de la orden».
        Assert.Matches(@"id=""ImporteNeto""[^>]*value=""""", html);
        Assert.Contains("Usar los importes de la orden", html);
        Assert.DoesNotContain("id=\"ProveedorId-buscar\"", html);

        // Con la vuelta que manda la ficha de la orden, al registrar vuelve ahí tal cual, con el aviso.
        var origen = $"/OrdenCompra/Details/{oc}?returnUrl=%2FOrdenCompra";
        var alta = await PostFormAsync(admin, "/CuentaPorPagar/Crear", CamposComprobante(prov, "T5-OC-" + prov, ordenId: oc, extra: ("returnUrl", origen)));
        Assert.Equal(origen, DestinoRedireccion(alta));
        var orden = await HtmlAsync(admin, origen);
        Assert.Contains($"Registraste la factura T5-OC-{prov}", orden);
    }

    [Fact]
    public async Task Crear_DespuesDeGuardar_VaALaOrden_AlDetalle_OAUsarLaNotaDeCredito()
    {
        var (prov, oc) = await SembrarProveedorConOrdenAsync("Destino al guardar");
        using var admin = _factory.CreateAuthenticatedClient();
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);

        // Sin orden: al detalle del comprobante, que ofrece «Pagar» arriba.
        var sinOrden = await PostFormAsync(admin, "/CuentaPorPagar/Crear", CamposComprobante(prov, "T5-D-" + prov));
        var detalleUrl = DestinoRedireccion(sinOrden);
        Assert.Matches(@"^/CuentaPorPagar/Detalle/\d+$", detalleUrl);
        Assert.Contains("/CuentaPorPagar/Pagar?proveedorId=" + prov + "&comprobanteId=", await HtmlAsync(admin, detalleUrl));

        // Con orden y sin vuelta: a la ficha de la orden. Quien no ve órdenes de compra va al detalle.
        Assert.Equal($"/OrdenCompra/Details/{oc}",
            DestinoRedireccion(await PostFormAsync(admin, "/CuentaPorPagar/Crear", CamposComprobante(prov, "T5-O-" + prov, ordenId: oc))));
        Assert.Matches(@"^/CuentaPorPagar/Detalle/\d+$",
            DestinoRedireccion(await PostFormAsync(operador, "/CuentaPorPagar/Crear", CamposComprobante(prov, "T5-O2-" + prov, ordenId: oc))));

        // Nota de crédito con facturas con saldo: a usarla, con la vuelta del alta; sin vuelta, no se manda ninguna.
        var conVuelta = await PostFormAsync(admin, "/CuentaPorPagar/Crear",
            CamposComprobante(prov, "T5-NC-" + prov, "NotaCredito", total: 100m, extra: ("returnUrl", "/CuentaPorPagar")));
        Assert.Matches(@"^/CuentaPorPagar/ImputarNotaCredito/\d+\?returnUrl=%2FCuentaPorPagar$", DestinoRedireccion(conVuelta));
        var sinVuelta = await PostFormAsync(admin, "/CuentaPorPagar/Crear", CamposComprobante(prov, "T5-NC2-" + prov, "NotaCredito", total: 100m));
        Assert.Matches(@"^/CuentaPorPagar/ImputarNotaCredito/\d+$", DestinoRedireccion(sinVuelta));
        Assert.Contains("Ahora podés usarla en sus facturas.", await HtmlAsync(admin, DestinoRedireccion(sinVuelta)));

        // Sin facturas con saldo, la nota de crédito va a su detalle.
        var (solo, _) = await SembrarProveedorConOrdenAsync("Sin facturas");
        Assert.Matches(@"^/CuentaPorPagar/Detalle/\d+$",
            DestinoRedireccion(await PostFormAsync(admin, "/CuentaPorPagar/Crear", CamposComprobante(solo, "T5-NC3-" + solo, "NotaCredito", total: 100m))));
    }

    [Fact]
    public async Task Crear_ElAvisoNoDuplicaElPunto_CuandoElProveedorTerminaEnSA()
    {
        int prov;
        await using (var ctx = await NuevoContextoAsync())
        {
            var p = new Proveedor { Cuit = Interlocked.Increment(ref _cuit).ToString(), RazonSocial = $"Distribuidora {_cuit} S.A.", Activo = true };
            ctx.Proveedores.Add(p);
            await ctx.SaveChangesAsync();
            prov = p.Id;
        }
        using var admin = _factory.CreateAuthenticatedClient();

        var alta = await PostFormAsync(admin, "/CuentaPorPagar/Crear", CamposComprobante(prov, "T5-SA-" + prov));
        var detalle = await HtmlAsync(admin, DestinoRedireccion(alta));

        Assert.Matches(@"Registraste la factura T5-SA-\d+ de Distribuidora \d+ S\.A\.<", detalle);
        Assert.DoesNotContain("S.A..", detalle);
    }

    [Fact]
    public async Task Detalle_AccionesArriba_SinSeccionesVacias_YLosPagosPorNumero()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Detalle tanda 5");
        var factura = await SembrarComprobanteAsync(prov, "T5-DET-" + prov, 1000m);
        var nc = await SembrarComprobanteAsync(prov, "T5-DNC-" + prov, 100m, TipoComprobanteProveedor.NotaCredito);
        using var admin = _factory.CreateAuthenticatedClient();
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);

        var sinPagos = await HtmlAsync(admin, $"/CuentaPorPagar/Detalle/{factura}");
        Assert.DoesNotContain("cxp-pagos-titulo", sinPagos);
        Assert.DoesNotContain("cxp-anticipos-titulo", sinPagos);
        Assert.DoesNotContain("cxp-nc-titulo", sinPagos);
        // Arriba, antes de los datos: «Pagar» y «Más» (con la ficha del proveedor y Anular).
        var encabezado = sinPagos[..sinPagos.IndexOf("<dl class=\"erp-datos\">", StringComparison.Ordinal)];
        Assert.Contains($"/CuentaPorPagar/Pagar?proveedorId={prov}&comprobanteId={factura}&returnUrl=", encabezado);
        Assert.Contains("popovertarget=\"cxp-detalle-mas\"", encabezado);
        Assert.Contains($"href=\"/Proveedor/Details/{prov}?returnUrl=", encabezado);
        Assert.Contains("href=\"#cxp-anular\"", encabezado);
        Assert.Contains("id=\"cxp-anular\"", sinPagos);
        // El proveedor es un enlace a su ficha; sin el permiso de ver proveedores, es texto.
        Assert.Matches($@"<a (class=""erp-enlace"" )?href=""/Proveedor/Details/{prov}\?returnUrl=[^""]+""( class=""erp-enlace"")?>Detalle tanda 5", sinPagos);
        var delOperador = await HtmlAsync(operador, $"/CuentaPorPagar/Detalle/{factura}");
        Assert.DoesNotContain("/Proveedor/Details/", delOperador);
        Assert.DoesNotContain("href=\"#cxp-anular\"", delOperador);

        var pagoId = await PagarAsync(admin, prov, factura, 400m);
        var conPago = await HtmlAsync(admin, $"/CuentaPorPagar/Detalle/{factura}");
        Assert.Contains("cxp-pagos-titulo", conPago);
        Assert.Contains($"href=\"/CuentaPorPagar/Pago/{pagoId}?returnUrl=", conPago);
        Assert.Matches($@">Pago n\.º {pagoId} del \d{{2}}/\d{{2}}/\d{{4}}</a>", conPago);

        // La nota de crédito con saldo: «Usar en facturas» arriba y sin vencimiento si no tiene.
        var nota = await HtmlAsync(admin, $"/CuentaPorPagar/Detalle/{nc}");
        Assert.Contains($"/CuentaPorPagar/ImputarNotaCredito/{nc}?returnUrl=", nota);
        Assert.Contains("Usar en facturas", nota);
        Assert.DoesNotContain("<dt>Vencimiento</dt>", nota);
        Assert.DoesNotContain("/CuentaPorPagar/Pagar?", nota);
    }

    // S-11 en Anular (tanda 5): la ficha manda su vuelta oculta; después de anular se queda en la ficha, con la misma vuelta. Una
    // vuelta que no es local se descarta. Sin motivo, el resumen de errores común (data-erp-errores y erp-errores.js).
    [Fact]
    public async Task Anular_ElComprobanteYElPago_ConservanLaVueltaAlLugar_YUnaVueltaExternaSeDescarta()
    {
        var (prov, _) = await SembrarProveedorConOrdenAsync("Proveedor Vuelta anular S.A.");
        var factura = await SembrarComprobanteAsync(prov, "VA-" + prov + "-1", 300m);
        var otra = await SembrarComprobanteAsync(prov, "VA-" + prov + "-2", 200m);
        var pagada = await SembrarComprobanteAsync(prov, "VA-" + prov + "-3", 100m);
        using var operador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpOperadorUserId);
        using var anulador = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CxpAnuladorUserId);
        var origen = $"/CuentaPorPagar/EstadoCuenta?proveedorId={prov}";
        var vuelta = Uri.EscapeDataString(origen);

        var detalle = await HtmlAsync(anulador, $"/CuentaPorPagar/Detalle/{factura}?returnUrl={vuelta}");
        Assert.Contains($"<input type=\"hidden\" name=\"returnUrl\" value=\"{origen}\" />", detalle);
        var formAnular = Regex.Match(detalle, $"<form[^>]*\"/CuentaPorPagar/Anular/{factura}\"[^>]*>");
        Assert.True(formAnular.Success, "Falta el formulario de anular.");
        Assert.Contains("data-erp-errores", formAnular.Value);
        Assert.Contains("/js/erp-errores.js", detalle);

        var anulada = await PostFormAsync(anulador, $"/CuentaPorPagar/Anular/{factura}", ("motivo", "carga errónea"), ("returnUrl", origen));
        Assert.Equal($"/CuentaPorPagar/Detalle/{factura}?returnUrl={vuelta}", DestinoRedireccion(anulada));
        // El aviso termina con un solo punto aunque el nombre ya lo traiga (CuentaPorPagarUiHelper.Frase).
        var fichaAnulada = await HtmlAsync(anulador, DestinoRedireccion(anulada));
        Assert.Contains("de Proveedor Vuelta anular S.A.", fichaAnulada);
        Assert.DoesNotContain("S.A..", fichaAnulada);
        Assert.Equal(EstadoComprobanteProveedor.Anulado, (await LeerComprobanteAsync(factura)).Estado);

        var externa = await PostFormAsync(anulador, $"/CuentaPorPagar/Anular/{otra}", ("motivo", "carga errónea"), ("returnUrl", "https://otro.example/"));
        Assert.Equal($"/CuentaPorPagar/Detalle/{otra}", DestinoRedireccion(externa));

        var pagoId = await PagarAsync(operador, prov, pagada, 100m);
        var pago = await HtmlAsync(anulador, $"/CuentaPorPagar/Pago/{pagoId}?returnUrl={vuelta}");
        Assert.Contains($"<input type=\"hidden\" name=\"returnUrl\" value=\"{origen}\" />", pago);
        var pagoAnulado = await PostFormAsync(anulador, $"/CuentaPorPagar/AnularPago/{pagoId}", ("motivo", "error de carga"), ("returnUrl", origen));
        Assert.Equal($"/CuentaPorPagar/Pago/{pagoId}?returnUrl={vuelta}", DestinoRedireccion(pagoAnulado));
    }
}
