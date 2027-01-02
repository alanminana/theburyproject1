using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Las decisiones de una venta son diálogos del detalle. <c>?accion=</c> (listado y direcciones viejas) abre el suyo al cargar, y solo
/// si la acción se ofrece a ese usuario en ese estado: el enlace no habilita nada.
/// </summary>
[Collection("HttpIntegration.3")]
public class VentaDetailsAccionDirectaHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string TestUser = "testuser"; // ClaimTypes.Name que emite TestAuthHandler para todos (turno propio)
    private static int _counter = 83000;
    private readonly CustomWebApplicationFactory _factory;

    public VentaDetailsAccionDirectaHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Theory]
    [InlineData("autorizar", EstadoVenta.Presupuesto, "modal-autorizar-venta")]
    [InlineData("rechazar", EstadoVenta.Presupuesto, "modal-rechazar-venta")]
    [InlineData("cancelar", EstadoVenta.Confirmada, "modal-cancelar-venta")]
    [InlineData("facturar", EstadoVenta.Confirmada, "facturar-modal")]
    [InlineData("envio", EstadoVenta.Confirmada, "modal-actualizar-envio")]
    [InlineData("anular-factura", EstadoVenta.Facturada, "modal-anular-factura")]
    public async Task AccionOfrecida_AbreSoloSuDialogo(string accion, EstadoVenta estado, string dialogo)
    {
        await PrepararAsync();
        var ventaId = await SembrarVentaAsync(estado, porAutorizar: estado == EstadoVenta.Presupuesto);
        using var client = _factory.CreateAuthenticatedClient();

        Assert.Equal([dialogo], AbiertosAlCargar(await HtmlAsync(client, $"/Venta/Details/{ventaId}?accion={accion}")));
        Assert.Empty(AbiertosAlCargar(await HtmlAsync(client, $"/Venta/Details/{ventaId}")));
    }

    [Theory]
    [InlineData("eliminar")]
    [InlineData("modal-cancelar-venta")]
    [InlineData("\" data-dialogo-al-cargar=\"")]
    public async Task ValorFueraDeLaLista_NoAbreNada(string accion)
    {
        await PrepararAsync();
        var ventaId = await SembrarVentaAsync(EstadoVenta.Confirmada);
        using var client = _factory.CreateAuthenticatedClient();

        Assert.Empty(AbiertosAlCargar(await HtmlAsync(client, $"/Venta/Details/{ventaId}?accion={Uri.EscapeDataString(accion)}")));
    }

    [Theory]
    [InlineData("autorizar", EstadoVenta.Presupuesto)]
    [InlineData("rechazar", EstadoVenta.Presupuesto)]
    [InlineData("facturar", EstadoVenta.Confirmada)]
    [InlineData("cancelar", EstadoVenta.Confirmada)]
    [InlineData("envio", EstadoVenta.Confirmada)]
    [InlineData("anular-factura", EstadoVenta.Facturada)]
    public async Task SinElPermisoDeLaAccion_NoAbreNada_NiDejaElFormularioEnLaPagina(string accion, EstadoVenta estado)
    {
        await PrepararAsync();
        var ventaId = await SembrarVentaAsync(estado, porAutorizar: estado == EstadoVenta.Presupuesto);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoVendedorUserId);

        var html = await HtmlAsync(client, $"/Venta/Details/{ventaId}?accion={accion}");

        Assert.Empty(AbiertosAlCargar(html));
        Assert.DoesNotMatch("action=\"/Venta/(Autorizar|Rechazar|Facturar|Cancelar|CambiarEstadoEnvio|AnularFactura)", html);
    }

    [Fact]
    public async Task ConFacturaVigente_SeAnulaLaFactura_YRecienDespuesSePuedeCancelar()
    {
        await PrepararAsync();
        var ventaId = await SembrarVentaAsync(EstadoVenta.Facturada);
        using var client = _factory.CreateAuthenticatedClient();

        var facturada = await HtmlAsync(client, $"/Venta/Details/{ventaId}?accion=cancelar");
        Assert.Empty(AbiertosAlCargar(facturada));
        Assert.DoesNotContain("id=\"modal-cancelar-venta\"", facturada);
        Assert.Contains("data-dialogo-abrir=\"modal-anular-factura\"", facturada);
        Assert.Contains("data-open-devolucion-modal", facturada);

        var response = await client.PostAsync("/Venta/AnularFactura", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Campo(facturada, "__RequestVerificationToken"),
            ["facturaId"] = Campo(facturada, "facturaId"),
            ["motivo"] = "Tipo equivocado"
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        // Vuelve a Confirmada: ahí sí se ofrece cancelar.
        Assert.Equal(["modal-cancelar-venta"], AbiertosAlCargar(await HtmlAsync(client, $"/Venta/Details/{ventaId}?accion=cancelar")));
    }

    [Theory]
    [InlineData("Autorizar", EstadoVenta.Presupuesto, "autorizar")]
    [InlineData("Rechazar", EstadoVenta.Presupuesto, "rechazar")]
    [InlineData("Cancelar", EstadoVenta.Confirmada, "cancelar")]
    public async Task DireccionVieja_LlevaAlDialogoDelDetalle_ConElPermisoDeSiempre(string pagina, EstadoVenta estado, string accion)
    {
        await PrepararAsync();
        var ventaId = await SembrarVentaAsync(estado, porAutorizar: estado == EstadoVenta.Presupuesto);
        using var admin = _factory.CreateAuthenticatedClient();
        using var vendedor = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CircuitoVendedorUserId);

        var response = await admin.GetAsync($"/Venta/{pagina}/{ventaId}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Venta/Details/{ventaId}?accion={accion}", response.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.Forbidden, (await vendedor.GetAsync($"/Venta/{pagina}/{ventaId}")).StatusCode);
    }

    [Fact]
    public async Task DesdePorEntregar_ElEnlaceVuelveAEsaVista_YCambiarElEnvioLoConserva()
    {
        await PrepararAsync();
        var ventaId = await SembrarVentaAsync(EstadoVenta.Confirmada);
        using var client = _factory.CreateAuthenticatedClient();

        var html = await HtmlAsync(client, $"/Venta/Details/{ventaId}?volverA=envios");
        // «‹ Volver a …» común (Shared/_Volver, STANDARD §4), con el destino y el texto de siempre.
        Assert.Matches("<a href=\"/Venta\\?Vista=PorEntregar\" class=\"btn-erp-secondary erp-volver__enlace\" data-erp-volver>\\s*<span[^>]*>arrow_back</span>\\s*<span>Volver a Por entregar</span>", html);
        Assert.Equal("envios", Campo(html, "volverA"));

        var sinVista = await HtmlAsync(client, $"/Venta/Details/{ventaId}");
        Assert.DoesNotContain("Vista=PorEntregar\" class=\"btn-erp-secondary erp-volver__enlace\"", sinVista);
        Assert.Matches("<a href=\"/Venta\" class=\"btn-erp-secondary erp-volver__enlace\" data-erp-volver>\\s*<span[^>]*>arrow_back</span>\\s*<span>Volver a Ventas</span>", sinVista);
    }

    [Fact]
    public async Task PantallaPrincipal_SoloConVuelta_YArribaDeLasPestanasDelModulo()
    {
        using var client = _factory.CreateAuthenticatedClient();

        // Abierta desde el menú: sin «Volver» (decisión del propietario, 2027-01-02).
        Assert.DoesNotContain("data-erp-volver", await HtmlAsync(client, "/Venta"));

        // Llegando desde otra pantalla: una sola vez y antes de las pestañas del módulo (STANDARD §4). Con el formato del listado de
        // Clientes, las pestañas van en la tarjeta del listado (SinBarraModulo): la vista dibuja «Volver» y _Layout no dibuja su barra.
        var conVuelta = await HtmlAsync(client, "/Venta?returnUrl=%2FCliente");
        Assert.Single(Regex.Matches(conVuelta, "data-erp-volver>"));
        Assert.Matches("<a href=\"/Cliente\" class=\"btn-erp-secondary erp-volver__enlace\" data-erp-volver>\\s*<span[^>]*>arrow_back</span>\\s*<span>Volver a Clientes</span>", conVuelta);
        Assert.DoesNotContain("data-modulo-barra", conVuelta);
        var pestanas = conVuelta.IndexOf("data-modulo-tabs", StringComparison.Ordinal);
        Assert.True(pestanas > 0, "Ventas dibuja las pestañas del módulo en la tarjeta del listado.");
        Assert.True(conVuelta.IndexOf("data-erp-volver", StringComparison.Ordinal) < pestanas, "«Volver» va antes de las pestañas del módulo.");
    }

    // ---------------------------------------------------------------- helpers

    private static string[] AbiertosAlCargar(string html) =>
        Regex.Matches(html, "<dialog\\b[^>]*>").Select(m => m.Value).Where(d => Regex.IsMatch(d, "\\sdata-dialogo-al-cargar\\b"))
            .Select(d => Regex.Match(d, "\\sid=\"([^\"]+)\"").Groups[1].Value).ToArray();

    private static string Campo(string html, string nombre)
    {
        var campo = Regex.Match(html, $"<input\\b[^>]*\\bname=\"{Regex.Escape(nombre)}\"[^>]*\\bvalue=\"([^\"]*)\"");
        Assert.True(campo.Success, $"No está el campo {nombre}.");
        return WebUtility.HtmlDecode(campo.Groups[1].Value);
    }

    private static async Task<string> HtmlAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    private async Task PrepararAsync()
    {
        await _factory.SeedTestUserAsync();
        await _factory.SeedUsuariosCircuitoAsync();
        await using var context = await ContextoAsync();
        if (await context.AperturasCaja.AnyAsync(a => !a.Cerrada && a.UsuarioApertura == TestUser))
            return;
        context.AperturasCaja.Add(new AperturaCaja
        {
            Caja = new Caja { Codigo = "CAJA-ACC-DIR", Nombre = "Caja acción directa", RowVersion = new byte[8] },
            UsuarioApertura = TestUser, RowVersion = new byte[8]
        });
        await context.SaveChangesAsync();
    }

    /// <summary>Venta en efectivo con envío pendiente; la facturada lleva su factura vigente.</summary>
    private async Task<int> SembrarVentaAsync(EstadoVenta estado, bool porAutorizar = false)
    {
        await using var context = await ContextoAsync();
        var n = Interlocked.Increment(ref _counter);
        var venta = new Venta
        {
            Cliente = new Cliente
            {
                Nombre = $"Directa{n}", Apellido = "ACCION", NumeroDocumento = $"{n}", Telefono = "1111-2222", Domicilio = "Calle 1"
            },
            Numero = $"VAD-{n}", FechaVenta = DateTime.UtcNow, Estado = estado, TipoPago = TipoPago.Efectivo,
            Subtotal = 1000m, Total = 1000m, VendedorUserId = CustomWebApplicationFactory.CircuitoVendedorUserId,
            RequiereAutorizacion = porAutorizar,
            EstadoAutorizacion = porAutorizar ? EstadoAutorizacionVenta.PendienteAutorizacion : EstadoAutorizacionVenta.NoRequiere,
            Envio = new VentaEnvio { Destinatario = "Quien recibe", Domicilio = "Calle 1" }
        };
        venta.Detalles.Add(new VentaDetalle
        {
            Producto = new Producto
            {
                Codigo = $"PAD{n}", Nombre = $"Producto directa {n}", PrecioCompra = 600m, PrecioVenta = 1000m, StockActual = 10, Activo = true,
                Categoria = new Categoria { Codigo = $"CAD{n}", Nombre = $"Categoría {n}", Activo = true },
                Marca = new Marca { Codigo = $"MAD{n}", Nombre = $"Marca {n}", Activo = true }
            },
            Cantidad = 1, PrecioUnitario = 1000m, Subtotal = 1000m, SubtotalFinalNeto = 1000m, SubtotalFinal = 1000m
        });
        if (estado == EstadoVenta.Facturada)
            venta.Facturas.Add(new Factura { Numero = $"FAD-{n}", Tipo = TipoFactura.B, Subtotal = 1000m, Total = 1000m });
        context.Ventas.Add(venta);
        await context.SaveChangesAsync();
        return venta.Id;
    }

    private Task<AppDbContext> ContextoAsync() =>
        _factory.Services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
}
