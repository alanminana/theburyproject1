using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.9 (circuito de permisos definitivo) sobre el pipeline HTTP + Razor real, con los perfiles definitivos de Vendedor
/// (ventas.editdraft, sin ventas.update ni invoice) y Cajero (ventas.confirm + invoice, sin create, update ni creditos.configure):
/// acceso directo a endpoints, borradores ajenos e históricos sin vendedor, pantalla de confirmación de solo lectura, confirmación sin
/// permiso y cambios de la venta posteriores a la revisión del cajero.
/// </summary>
[Collection("HttpIntegration.3")]
public class VentaCircuitoPermisosHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string TestUser = "testuser"; // ClaimTypes.Name que emite TestAuthHandler para todos (turno propio)
    private static int _counter = 49900;
    private readonly CustomWebApplicationFactory _factory;

    public VentaCircuitoPermisosHttpTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    // ---------------------------------------------------------------- ventas.editdraft

    [Fact]
    public async Task Vendedor_EditaSuBorrador_PeroNoElAjeno_NiUnoHistoricoSinVendedor()
    {
        await PrepararAsync();
        var propia = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        var ajena = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoOtroVendedorUserId);
        var historica = await SeedVentaAsync(vendedorUserId: null);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoVendedorUserId);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/Venta/Edit/{propia.VentaId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/Venta/Edit/{ajena.VentaId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/Venta/Edit/{historica.VentaId}")).StatusCode);
    }

    [Fact]
    public async Task Vendedor_PostDirectoSobreBorradorAjeno_403_YNoModificaNada()
    {
        await PrepararAsync();
        var propia = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        var ajena = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoOtroVendedorUserId);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoVendedorUserId);
        var token = await TokenAsync(client, $"/Venta/Edit/{propia.VentaId}");
        var totalAntes = await TotalAsync(ajena.VentaId);

        var form = FormVenta(token, ajena, cantidad: 5);
        var edit = await client.PostAsync($"/Venta/Edit/{ajena.VentaId}", new FormUrlEncodedContent(form));
        var ajax = await client.PostAsync($"/Venta/EditAjax/{ajena.VentaId}", new FormUrlEncodedContent(form));
        var preparar = await client.PostAsync($"/Venta/PrepararVenta/{ajena.VentaId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token, ["id"] = ajena.VentaId.ToString() }));

        Assert.Equal(HttpStatusCode.Forbidden, edit.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ajax.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, preparar.StatusCode);
        Assert.Equal(totalAntes, await TotalAsync(ajena.VentaId));
        Assert.Equal(EstadoVenta.Presupuesto, await EstadoAsync(ajena.VentaId));
    }

    [Fact]
    public async Task Vendedor_BorradorPropioYaConfirmado_NoSeEdita_VuelveAlDetalle()
    {
        await PrepararAsync();
        var confirmada = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId, EstadoVenta.Confirmada);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoVendedorUserId);

        var response = await client.GetAsync($"/Venta/Edit/{confirmada.VentaId}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains($"/Venta/Details/{confirmada.VentaId}", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Vendedor_NoConfiguraElCreditoNiGeneraElContratoDeUnaVentaAjena()
    {
        await PrepararAsync();
        var ajena = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoOtroVendedorUserId, conCredito: true);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoVendedorUserId);
        var propia = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        var token = await TokenAsync(client, $"/Venta/Edit/{propia.VentaId}");

        var configurar = await client.GetAsync($"/Credito/ConfigurarVenta/{ajena.CreditoId}?ventaId={ajena.VentaId}&embedded=true");
        // Con la venta PROPIA en la solicitud: manda la venta persistida del crédito (ajena).
        var configurarConVentaPropia = await client.GetAsync($"/Credito/ConfigurarVenta/{ajena.CreditoId}?ventaId={propia.VentaId}&embedded=true");
        var contrato = await client.PostAsync($"/ContratoVentaCredito/Generar?ventaId={ajena.VentaId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));

        Assert.Equal(HttpStatusCode.Forbidden, configurar.StatusCode);
        // Ids cruzados: lo rechaza antes la validación de la relación crédito-venta (409), sin devolver el formulario ni datos.
        Assert.Equal(HttpStatusCode.Conflict, configurarConVentaPropia.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, contrato.StatusCode);
    }

    // ---------------------------------------------------------------- ventas.confirm

    [Fact]
    public async Task Cajero_NoPuedeEditarNiConfigurarCreditos_PeroVeLaConfirmacionDeSoloLectura()
    {
        await PrepararAsync();
        var venta = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoCajeroUserId);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/Venta/Edit/{venta.VentaId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/Venta/Create")).StatusCode);

        var detalle = await client.GetStringAsync($"/Venta/Details/{venta.VentaId}");
        Assert.Contains($"/Venta/Confirmacion/{venta.VentaId}", detalle);
        Assert.DoesNotContain($"href=\"/Venta/Edit/{venta.VentaId}\"", detalle);

        var html = await client.GetStringAsync($"/Venta/Confirmacion/{venta.VentaId}");
        Assert.Matches("name=\"huella\" value=\"[0-9a-f]{64}\"", html);
        // Solo lectura: ningún campo editable de la venta (líneas, cliente, precios, crédito).
        Assert.DoesNotContain("name=\"Detalles[", html);
        Assert.DoesNotContain("name=\"ClienteId\"", html);
        Assert.Contains("name=\"accionConfirmacion\" value=\"confirmar-facturar\"", html);
    }

    [Fact]
    public async Task Cajero_ConfirmaYFactura_LaVentaRevisada()
    {
        await PrepararAsync();
        var venta = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoCajeroUserId);
        var (token, huella) = await PantallaConfirmacionAsync(client, venta.VentaId);

        var response = await client.PostAsync($"/Venta/Confirmacion/{venta.VentaId}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token, ["huella"] = huella, ["accionConfirmacion"] = "confirmar-facturar",
            ["tipoFactura"] = ((int)TipoFactura.B).ToString(), ["claveConfirmacion"] = Guid.NewGuid().ToString()
        }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(EstadoVenta.Facturada, await EstadoAsync(venta.VentaId));
    }

    [Fact]
    public async Task Cajero_SiLaVentaCambioDespuesDeRevisarla_NoSeConfirmaNada()
    {
        await PrepararAsync();
        var venta = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoCajeroUserId);
        var (token, huella) = await PantallaConfirmacionAsync(client, venta.VentaId);
        // El vendedor cambia la cantidad (y el total) mientras el cajero revisa.
        await ConContextoAsync(c => c.Database.ExecuteSqlRawAsync(
            "UPDATE VentaDetalles SET Cantidad = 3, Subtotal = 3000, SubtotalFinal = 3000 WHERE VentaId = {0}", venta.VentaId));
        await ConContextoAsync(c => c.Database.ExecuteSqlRawAsync("UPDATE Ventas SET Subtotal = 3000, Total = 3000 WHERE Id = {0}", venta.VentaId));

        var response = await client.PostAsync($"/Venta/Confirmacion/{venta.VentaId}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token, ["huella"] = huella, ["accionConfirmacion"] = "confirmar",
            ["claveConfirmacion"] = Guid.NewGuid().ToString()
        }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(EstadoVenta.Presupuesto, await EstadoAsync(venta.VentaId));
    }

    [Fact]
    public async Task Cajero_SinHuella_OConHuellaInventada_NoConfirma()
    {
        await PrepararAsync();
        var venta = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoCajeroUserId);
        var (token, _) = await PantallaConfirmacionAsync(client, venta.VentaId);

        foreach (var huella in new[] { "", new string('a', 64) })
        {
            var response = await client.PostAsync($"/Venta/Confirmacion/{venta.VentaId}", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token, ["huella"] = huella, ["accionConfirmacion"] = "confirmar",
                ["claveConfirmacion"] = Guid.NewGuid().ToString()
            }));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal(EstadoVenta.Presupuesto, await EstadoAsync(venta.VentaId));
        }
    }

    [Fact]
    public async Task Cajero_PorElEndpointAnteriorDeConfirmar_NoSeSaltaLaRevision()
    {
        await PrepararAsync();
        var venta = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoCajeroUserId);
        var (token, _) = await PantallaConfirmacionAsync(client, venta.VentaId);

        var response = await client.PostAsync($"/Venta/Confirmar/{venta.VentaId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));

        // El endpoint anterior exige ventas.confirm Y ventas.create: el cajero (solo confirm) confirma únicamente desde la pantalla de revisión.
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(EstadoVenta.Presupuesto, await EstadoAsync(venta.VentaId));
    }

    // ---------------------------------------------------------------- ventas.create ya no confirma

    [Fact]
    public async Task Vendedor_ConCreateYTurnoPropio_NoConfirmaPorNingunaVia()
    {
        await PrepararAsync();   // abre el turno del usuario de prueba: el vendedor TIENE turno propio
        var propia = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoVendedorUserId);
        var token = await TokenAsync(client, $"/Venta/Edit/{propia.VentaId}");
        var vacio = new Dictionary<string, string> { ["__RequestVerificationToken"] = token };

        // Endpoint anterior y pantalla de confirmación: sin ventas.confirm.
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"/Venta/Confirmar/{propia.VentaId}", new FormUrlEncodedContent(vacio))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/Venta/Confirmacion/{propia.VentaId}")).StatusCode);
        var conHuella = new Dictionary<string, string>(vacio)
        {
            ["huella"] = new string('a', 64), ["accionConfirmacion"] = "confirmar", ["claveConfirmacion"] = Guid.NewGuid().ToString()
        };
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"/Venta/Confirmacion/{propia.VentaId}", new FormUrlEncodedContent(conHuella))).StatusCode);

        // «Confirmar venta» encadenado desde el asistente de edición: se guarda, pero NO se confirma.
        var form = FormVenta(token, propia, cantidad: 3);
        form["accionConfirmacion"] = "confirmar";
        form["RowVersion"] = Convert.ToBase64String(await RowVersionAsync(propia.VentaId));
        var edit = await client.PostAsync($"/Venta/Edit/{propia.VentaId}", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
        Assert.Contains($"/Venta/Details/{propia.VentaId}", edit.Headers.Location!.OriginalString);

        Assert.Equal(EstadoVenta.Presupuesto, await EstadoAsync(propia.VentaId));
        Assert.Equal(0, await MovimientosDeCajaDeVentaAsync(propia.VentaId));
    }

    // Las acciones de cobro se ofrecen solo si se pueden usar: permiso, turno de caja propio y venta autorizada.
    [Theory]
    [InlineData(CustomWebApplicationFactory.CircuitoGerenteUserId, EstadoAutorizacionVenta.NoRequiere, true, true, null)]
    [InlineData(CustomWebApplicationFactory.CircuitoGerenteUserId, EstadoAutorizacionVenta.Autorizada, true, true, null)]
    [InlineData(CustomWebApplicationFactory.CircuitoGerenteUserId, EstadoAutorizacionVenta.PendienteAutorizacion, true, false, "Falta autorizar esta venta")]
    [InlineData(CustomWebApplicationFactory.CircuitoGerenteUserId, EstadoAutorizacionVenta.Rechazada, true, false, "la autorización fue rechazada")]
    [InlineData(CustomWebApplicationFactory.CircuitoGerenteUserId, EstadoAutorizacionVenta.NoRequiere, false, false, "primero abrí tu caja")]
    [InlineData(CustomWebApplicationFactory.CircuitoVendedorUserId, EstadoAutorizacionVenta.NoRequiere, true, false, null)]
    public async Task CompletarVenta_OfreceCobrarSoloCuandoSePuede(
        string usuario, EstadoAutorizacionVenta autorizacion, bool conTurno, bool ofrece, string? motivo)
    {
        await PrepararAsync();
        var venta = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        await FijarAutorizacionAsync(venta.VentaId, autorizacion);
        using var client = _factory.CreateClientWithUserId(usuario);

        string html;
        await (conTurno ? FijarTurnoAsync(true) : FijarTurnoAjenoAsync(usuario));
        try { html = WebUtility.HtmlDecode(await client.GetStringAsync($"/Venta/Edit/{venta.VentaId}")); }
        finally { await FijarTurnoAsync(true); }

        Assert.Equal(ofrece, html.Contains("value=\"confirmar\"", StringComparison.Ordinal));
        Assert.Equal(ofrece, html.Contains("id=\"chk-facturar\"", StringComparison.Ordinal));
        Assert.Contains(ofrece ? "Revisar y confirmar" : "Guardar cambios", html);
        Assert.Equal(motivo != null, html.Contains("data-motivo-sin-cobro", StringComparison.Ordinal));
        if (motivo != null) Assert.Contains(motivo, html);
    }

    // Lo oculto en pantalla tampoco pasa por una solicitud directa: ni confirma, ni factura, ni mueve la caja.
    [Theory]
    [InlineData(EstadoAutorizacionVenta.PendienteAutorizacion, true)]
    [InlineData(EstadoAutorizacionVenta.Rechazada, true)]
    [InlineData(EstadoAutorizacionVenta.NoRequiere, false)]
    public async Task Gerente_VentaSinAutorizarOSinTurno_NoSeCobraPorNingunaVia(EstadoAutorizacionVenta autorizacion, bool conTurno)
    {
        await PrepararAsync();
        var venta = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoGerenteUserId);
        var (token, huella) = await PantallaConfirmacionAsync(client, venta.VentaId);
        await FijarAutorizacionAsync(venta.VentaId, autorizacion);

        await FijarTurnoAsync(conTurno);
        try
        {
            var vacio = new Dictionary<string, string> { ["__RequestVerificationToken"] = token };
            await client.PostAsync($"/Venta/Confirmar/{venta.VentaId}", new FormUrlEncodedContent(vacio));
            await client.PostAsync($"/Venta/Confirmacion/{venta.VentaId}", new FormUrlEncodedContent(new Dictionary<string, string>(vacio)
            {
                ["huella"] = huella, ["accionConfirmacion"] = "confirmar-facturar", ["tipoFactura"] = ((int)TipoFactura.B).ToString(),
                ["claveConfirmacion"] = Guid.NewGuid().ToString()
            }));
            var form = FormVenta(token, venta, cantidad: 2);
            form["accionConfirmacion"] = "confirmar-facturar";
            form["RowVersion"] = Convert.ToBase64String(await RowVersionAsync(venta.VentaId));
            await client.PostAsync($"/Venta/Edit/{venta.VentaId}", new FormUrlEncodedContent(form));
        }
        finally { await FijarTurnoAsync(true); }

        Assert.Equal(EstadoVenta.Presupuesto, await EstadoAsync(venta.VentaId));
        Assert.Equal(0, await MovimientosDeCajaDeVentaAsync(venta.VentaId));
        Assert.Equal(0, await ConContextoAsync(c => c.Facturas.CountAsync(f => f.VentaId == venta.VentaId)));
    }

    [Theory]
    [InlineData(EstadoVenta.Confirmada)]
    [InlineData(EstadoVenta.Facturada)]
    [InlineData(EstadoVenta.Cancelada)]
    public async Task Gerente_VentaQueYaNoEstaPorConfirmar_NoSeVuelveACobrar(EstadoVenta estado)
    {
        await PrepararAsync();
        var venta = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId, estado);
        var otra = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoGerenteUserId);
        var token = await TokenAsync(client, $"/Venta/Edit/{otra.VentaId}");

        await client.PostAsync($"/Venta/Confirmar/{venta.VentaId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));

        Assert.Equal(estado, await EstadoAsync(venta.VentaId));
        Assert.Equal(0, await MovimientosDeCajaDeVentaAsync(venta.VentaId));
        Assert.DoesNotContain($"/Venta/Confirmacion/{venta.VentaId}", await client.GetStringAsync($"/Venta/Details/{venta.VentaId}"));
    }

    // Cotizador: quien no cobra tiene una sola acción principal, guardar; «Cobrar ahora» no se muestra (con crédito prepara el contrato).
    [Fact]
    public async Task Cotizador_SinPermisoDeCobro_LaAccionPrincipalEsGuardar()
    {
        await PrepararAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoVendedorUserId);

        var html = await client.GetStringAsync("/Venta/Create");

        Assert.Contains("data-puede-cobrar=\"false\"", html);
        Assert.Contains("data-puede-facturar=\"false\"", html);
        Assert.Matches("<button id=\"cotizacion-continuar\"[^>]*class=\"[^\"]*\\bhidden\\b", html);
        Assert.Matches("<button id=\"btn-cotizar-siguiente\"[^>]*class=\"btn-erp-primary\"[^>]*>Guardar y continuar</button>", html);
    }

    [Fact]
    public async Task Gerente_ConCreateYConfirm_ConservaElEndpointDeConfirmarSinPantallaDeRevision()
    {
        await PrepararAsync();
        var venta = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoGerenteUserId);
        var token = await TokenAsync(client, $"/Venta/Edit/{venta.VentaId}");

        var response = await client.PostAsync($"/Venta/Confirmar/{venta.VentaId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(EstadoVenta.Confirmada, await EstadoAsync(venta.VentaId));
    }

    [Theory]
    [InlineData(CustomWebApplicationFactory.CircuitoVendedorUserId, true)]
    // Crea ventas sin permisos de Cotizaciones: el cotizador le respondería 403 en todo, así que carga la venta en el formulario por pasos.
    [InlineData(CustomWebApplicationFactory.CircuitoGerenteUserId, false)]
    public async Task NuevaVenta_AbreElCotizadorSoloAQuienPuedeUsarlo(string usuario, bool cotizador)
    {
        await PrepararAsync();
        using var client = _factory.CreateClientWithUserId(usuario);

        var html = await client.GetStringAsync("/Venta/Create");

        Assert.Equal(cotizador, html.Contains("data-cotizacion-simulador", StringComparison.Ordinal));
        Assert.Equal(!cotizador, html.Contains("id=\"venta-form\"", StringComparison.Ordinal));
        Assert.Equal(!cotizador, html.Contains("name=\"IdempotencyKey\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PantallaDeConfirmacion_BloqueaElDobleEnvio_YNoOfreceEditar()
    {
        await PrepararAsync();
        var venta = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoCajeroUserId);

        var html = await client.GetStringAsync($"/Venta/Confirmacion/{venta.VentaId}");

        // El anti doble envío lo aplica shared-ui.js a todo formulario marcado: se deshabilita el botón recién después de un envío válido.
        Assert.Matches("<form[^>]*id=\"form-confirmacion\"[^>]*data-prevent-double-submit|<form[^>]*data-prevent-double-submit[^>]*id=\"form-confirmacion\"", html);
        Assert.Contains("name=\"claveConfirmacion\"", html);
        var layout = await client.GetStringAsync($"/Venta/Details/{venta.VentaId}");
        Assert.Contains("shared-ui.js", layout);
    }

    [Fact]
    public async Task CajeroSinFacturar_PideConfirmarYFacturar_SoloConfirma_SinFactura()
    {
        await PrepararAsync();
        var venta = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoCajeroSinFacturarUserId);
        var (token, huella) = await PantallaConfirmacionAsync(client, venta.VentaId);

        await client.PostAsync($"/Venta/Confirmacion/{venta.VentaId}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token, ["huella"] = huella, ["accionConfirmacion"] = "confirmar-facturar",
            ["tipoFactura"] = ((int)TipoFactura.B).ToString(), ["claveConfirmacion"] = Guid.NewGuid().ToString()
        }));

        Assert.Equal(EstadoVenta.Confirmada, await EstadoAsync(venta.VentaId));
    }

    [Fact]
    public async Task SinConfirmNiCreate_LaPantallaDeConfirmacionEs403()
    {
        await PrepararAsync();
        await _factory.SeedUserWithVentaSoloActualizarAsync();
        var venta = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.VentaSoloActualizarUserId);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/Venta/Confirmacion/{venta.VentaId}")).StatusCode);
    }

    // ---------------------------------------------------------------- VP-05: venta en dólares de cobro inmediato

    [Fact]
    public async Task Confirmacion_VentaEnDolaresDeCobroInmediato_NoOfreceConfirmarSinFacturar()
    {
        await PrepararAsync();
        var enDolares = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId, enDolares: true);
        var enPesos = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoCajeroUserId);

        // El servidor rechaza confirmar sin facturar una venta en dólares: la pantalla solo ofrece confirmar y facturar, y dice por qué.
        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/Venta/Confirmacion/{enDolares.VentaId}"));
        Assert.DoesNotContain("name=\"accionConfirmacion\" value=\"confirmar\"", html);
        Assert.DoesNotContain("Confirmar sin facturar", html);
        Assert.Contains("name=\"accionConfirmacion\" value=\"confirmar-facturar\"", html);
        Assert.Contains("Venta en dólares: se confirma y se factura (en pesos) en el mismo paso.", html);

        // Una venta en pesos conserva las dos opciones.
        var pesos = WebUtility.HtmlDecode(await client.GetStringAsync($"/Venta/Confirmacion/{enPesos.VentaId}"));
        Assert.Contains("name=\"accionConfirmacion\" value=\"confirmar\"", pesos);
        Assert.Contains("name=\"accionConfirmacion\" value=\"confirmar-facturar\"", pesos);
        Assert.DoesNotContain("id=\"confirmacion-factura-obligatoria\"", pesos);
    }

    [Fact]
    public async Task Confirmacion_VentaEnDolares_SinPermisoDeFacturar_MuestraElBloqueo_YNoOfreceConfirmar()
    {
        await PrepararAsync();
        var venta = await SeedVentaAsync(CustomWebApplicationFactory.CircuitoVendedorUserId, enDolares: true);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoCajeroSinFacturarUserId);

        // Sin ventas.invoice, «Confirmar y cobrar» sería confirmar sin facturar, que el servidor rechaza: no se ofrece ningún envío.
        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/Venta/Confirmacion/{venta.VentaId}"));
        Assert.Contains("id=\"confirmacion-bloqueos\"", html);
        Assert.Contains("Una venta en dólares se confirma y se factura en el mismo paso: la confirma un usuario con permiso para facturar.", html);
        Assert.DoesNotContain("name=\"accionConfirmacion\"", html);
        Assert.Equal(EstadoVenta.Presupuesto, await EstadoAsync(venta.VentaId));
    }

    // ---------------------------------------------------------------- helpers

    private async Task PrepararAsync()
    {
        await _factory.SeedUsuariosCircuitoAsync();
        await ConContextoAsync(async context =>
        {
            if (await context.AperturasCaja.AnyAsync(a => !a.Cerrada && a.UsuarioApertura == TestUser))
                return 0;
            var caja = new Caja { Codigo = "CAJA-CIRC-49", Nombre = "Caja circuito 4.9", IsDeleted = false, RowVersion = new byte[8] };
            context.Cajas.Add(caja);
            await context.SaveChangesAsync();
            context.AperturasCaja.Add(new AperturaCaja
            {
                CajaId = caja.Id, UsuarioApertura = TestUser, MontoInicial = 0m, Cerrada = false, IsDeleted = false, RowVersion = new byte[8]
            });
            await context.SaveChangesAsync();
            return 0;
        });
    }

    private Task<int> FijarAutorizacionAsync(int ventaId, EstadoAutorizacionVenta estado) => ConContextoAsync(c =>
        c.Ventas.Where(v => v.Id == ventaId).ExecuteUpdateAsync(v => v
            .SetProperty(x => x.EstadoAutorizacion, estado)
            .SetProperty(x => x.RequiereAutorizacion, estado != EstadoAutorizacionVenta.NoRequiere)));

    /// <summary>Abre o cierra el turno del usuario de prueba (el fixture es compartido: cada prueba lo deja abierto).</summary>
    private Task<int> FijarTurnoAsync(bool abierto) => ConContextoAsync(c =>
        c.AperturasCaja.ExecuteUpdateAsync(a => a.SetProperty(x => x.Cerrada, !abierto).SetProperty(x => x.UsuarioApertura, TestUser)));

    /// <summary>La caja la abrió otra persona y el usuario es de su padrón: puede preparar la venta, no cobrarla.</summary>
    private Task<int> FijarTurnoAjenoAsync(string usuarioId) => ConContextoAsync(async c =>
    {
        var apertura = await c.AperturasCaja.SingleAsync();
        apertura.UsuarioApertura = "otra-persona";
        if (!await c.CajaVendedores.AnyAsync(v => v.CajaId == apertura.CajaId && v.VendedorUserId == usuarioId))
            c.CajaVendedores.Add(new CajaVendedor { CajaId = apertura.CajaId, VendedorUserId = usuarioId, RowVersion = new byte[8] });
        return await c.SaveChangesAsync();
    });

    private sealed record VentaSembrada(int VentaId, int ProductoId, int ClienteId, int? CreditoId);

    /// <summary>
    /// Presupuesto en efectivo de 2 × 1.000 (sin IVA ni descuentos), del vendedor indicado (null = histórico sin vendedor). Con
    /// <paramref name="enDolares"/>, pactado en US$ 2 a $ 1.000 (solo lo que lee la pantalla de confirmación).
    /// </summary>
    private Task<VentaSembrada> SeedVentaAsync(
        string? vendedorUserId, EstadoVenta estado = EstadoVenta.Presupuesto, bool conCredito = false, bool enDolares = false) =>
        ConContextoAsync(async context =>
        {
            var suffix = Interlocked.Increment(ref _counter);
            var marca = new Marca { Codigo = $"MC{suffix}", Nombre = $"Marca circuito {suffix}", Activo = true };
            var categoria = new Categoria { Codigo = $"CC{suffix}", Nombre = $"Categoria circuito {suffix}", Activo = true };
            var cliente = new Cliente
            {
                Nombre = $"Circuito{suffix}", Apellido = "PERMISOS", NumeroDocumento = $"49{suffix}",
                Telefono = "1111-2222", Domicilio = "Calle Circuito 49"
            };
            context.Marcas.Add(marca);
            context.Categorias.Add(categoria);
            context.Clientes.Add(cliente);
            await context.SaveChangesAsync();

            var producto = new Producto
            {
                Codigo = $"PC{suffix}", Nombre = $"ProductoCircuito{suffix}", CategoriaId = categoria.Id, MarcaId = marca.Id,
                PrecioCompra = 600m, PrecioVenta = 1000m, PorcentajeIVA = 0m, StockActual = 100, Activo = true
            };
            context.Productos.Add(producto);
            await context.SaveChangesAsync();

            Credito? credito = null;
            if (conCredito)
            {
                credito = new Credito
                {
                    ClienteId = cliente.Id, Numero = $"CRE-C49-{suffix}", MontoSolicitado = 2000m, MontoAprobado = 2000m,
                    CantidadCuotas = 3, Estado = EstadoCredito.PendienteConfiguracion
                };
                context.Creditos.Add(credito);
                await context.SaveChangesAsync();
            }

            var venta = new Venta
            {
                ClienteId = cliente.Id, Numero = $"VC49-{suffix}", FechaVenta = DateTime.UtcNow, Estado = estado,
                TipoPago = conCredito ? TipoPago.CreditoPersonal : TipoPago.Efectivo,
                Subtotal = 2000m, Descuento = 0m, IVA = 0m, Total = 2000m,
                EstadoAutorizacion = EstadoAutorizacionVenta.NoRequiere, VendedorUserId = vendedorUserId, VendedorNombre = "vendedor",
                CreditoId = credito?.Id
            };
            if (enDolares)
            {
                // CK_Ventas_PactoUsdCompleto: la cotización pactada va con su registro.
                var cotizacion = new DolarCotizacion
                {
                    Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
                    Compra = 1000m, Venta = 1040m, FechaDatoUtc = DateTime.UtcNow, RegistradaUtc = DateTime.UtcNow, UltimaVerificacionUtc = DateTime.UtcNow
                };
                context.CotizacionesDolar.Add(cotizacion);
                await context.SaveChangesAsync();
                venta.MonedaComercial = CodigoMoneda.USD;
                venta.TotalPactadoUsd = 2m;
                venta.CotizacionPactada = 1000m;
                venta.CotizacionPactadaId = cotizacion.Id;
            }
            venta.Detalles.Add(new VentaDetalle
            {
                ProductoId = producto.Id, Cantidad = 2, PrecioUnitario = 1000m, Subtotal = 2000m, PorcentajeIVA = 0m,
                SubtotalFinalNeto = 2000m, SubtotalFinalIVA = 0m, SubtotalFinal = 2000m
            });
            context.Ventas.Add(venta);
            await context.SaveChangesAsync();
            return new VentaSembrada(venta.Id, producto.Id, cliente.Id, credito?.Id);
        });

    private static Dictionary<string, string> FormVenta(string token, VentaSembrada venta, int cantidad) => new()
    {
        ["__RequestVerificationToken"] = token,
        ["Id"] = venta.VentaId.ToString(),
        ["ClienteId"] = venta.ClienteId.ToString(),
        ["FechaVenta"] = DateTime.UtcNow.ToString("yyyy-MM-dd"),
        ["Estado"] = ((int)EstadoVenta.Presupuesto).ToString(),
        ["TipoPago"] = ((int)TipoPago.Efectivo).ToString(),
        ["Detalles[0].ProductoId"] = venta.ProductoId.ToString(),
        ["Detalles[0].Cantidad"] = cantidad.ToString(),
        ["Detalles[0].PrecioUnitario"] = "1000",
        ["Detalles[0].Subtotal"] = (cantidad * 1000).ToString(),
        ["accionConfirmacion"] = "guardar"
    };

    private static async Task<(string Token, string Huella)> PantallaConfirmacionAsync(HttpClient client, int ventaId)
    {
        var response = await client.GetAsync($"/Venta/Confirmacion/{ventaId}");
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        var huella = Regex.Match(html, "name=\"huella\" value=\"([0-9a-f]{64})\"");
        Assert.True(token.Success && huella.Success, "La pantalla de confirmación no trae el token o la huella.");
        return (WebUtility.HtmlDecode(token.Groups[1].Value), huella.Groups[1].Value);
    }

    private static async Task<string> TokenAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "No se encontró el token antiforgery.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private Task<EstadoVenta> EstadoAsync(int ventaId) => ConContextoAsync(async c =>
        (await c.Ventas.AsNoTracking().SingleAsync(v => v.Id == ventaId)).Estado);

    private Task<byte[]> RowVersionAsync(int ventaId) => ConContextoAsync(async c =>
        (await c.Ventas.AsNoTracking().SingleAsync(v => v.Id == ventaId)).RowVersion);

    private Task<int> MovimientosDeCajaDeVentaAsync(int ventaId) => ConContextoAsync(c =>
        c.MovimientosCaja.AsNoTracking().CountAsync(m => m.ReferenciaId == ventaId));

    private Task<decimal> TotalAsync(int ventaId) => ConContextoAsync(async c =>
        (await c.Ventas.AsNoTracking().SingleAsync(v => v.Id == ventaId)).Total);

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = _factory.Services.CreateScope();
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var context = await contextFactory.CreateDbContextAsync();
        return await accion(context);
    }
}
