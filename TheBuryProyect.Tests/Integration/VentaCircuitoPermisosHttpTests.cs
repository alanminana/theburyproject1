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

    private sealed record VentaSembrada(int VentaId, int ProductoId, int ClienteId, int? CreditoId);

    /// <summary>Presupuesto en efectivo de 2 × 1.000 (sin IVA ni descuentos), del vendedor indicado (null = histórico sin vendedor).</summary>
    private Task<VentaSembrada> SeedVentaAsync(string? vendedorUserId, EstadoVenta estado = EstadoVenta.Presupuesto, bool conCredito = false) =>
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
