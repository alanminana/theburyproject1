using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Paridad entre completar una venta (/Venta/Edit) y un alta que el servidor devolvió con errores (POST /Venta/Create): las dos
/// muestran el mismo formulario (_VentaWizardForm) por el pipeline HTTP + Razor real, con los mismos cuatro pasos y componentes.
/// Las únicas diferencias son las del modo: destino del envío, clave de idempotencia y botones. También verifica el guard de
/// estado no editable. Repetible; no requiere navegador ni credenciales reales.
/// </summary>
[Collection("HttpIntegration.4")]
public class VentaCrearEditarParidadHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string TestUser = "testuser";
    private static int _counter = 41000;
    private readonly CustomWebApplicationFactory _factory;

    public VentaCrearEditarParidadHttpTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    // Ids/estructura que ambas pantallas deben renderizar (contrato de paridad real).
    private static readonly string[] Pasos = { "productos", "pago", "entrega", "revisar" };
    private static readonly string[] Bloques = { "cliente", "productos", "pago", "credito", "envio", "revision" };

    private static readonly string[] ComponentesCompartidos =
    {
        "id=\"venta-form\"", "id=\"select-tipo-pago\"", "id=\"tbody-detalles\"",
        "id=\"btn-confirmar\"", "id=\"panel-tarjeta\"", "id=\"panel-cheque\"",
        "id=\"panel-nota-credito\"", "id=\"panel-planes-pago\"",
        "id=\"panel-verificacion-crediticia\"", "id=\"panel-documentacion-faltante\"",
        "id=\"detalles-hidden-inputs\"", "id=\"modal-documentacion\"",
        "id=\"total-final\"", "id=\"hdn-total\"", "data-mobile-total"
    };

    [Fact]
    public async Task AltaConErrores_VuelveAlMismoFormularioConLoCargado()
    {
        await _factory.SeedTestUserAsync();
        await SeedCajaAbiertaAsync();
        var (_, clienteNombre, _) = await SeedVentaEditableAsync(EstadoVenta.Presupuesto);
        var client = _factory.CreateAuthenticatedClient();
        var clave = Guid.NewGuid();

        var html = await AltaConErroresAsync(client, clienteNombre, clave);

        AssertCuatroPasos(html);
        foreach (var id in ComponentesCompartidos)
        {
            Assert.Contains(id, html);
        }

        // Propio del alta: envía a Create con su clave, ofrece una sola acción y avisa qué falta.
        Assert.Matches("<form[^>]*id=\"venta-form\"[^>]*action=\"/Venta/Create\"|<form[^>]*action=\"/Venta/Create\"[^>]*id=\"venta-form\"", html);
        Assert.Contains(clave.ToString(), html);
        Assert.Contains("id=\"banner-errores\"", html);
        Assert.Contains("Guardar venta", html);
        Assert.DoesNotContain("id=\"btn-guardar-sin-confirmar\"", html);
        Assert.DoesNotContain("name=\"claveConfirmacion\"", html);
        // No se pierde lo cargado: la semilla del navegador se emite también en el alta.
        Assert.Contains("id=\"venta-inicial-json\"", html);
    }

    [Fact]
    public async Task Edit_RenderizaElFormularioDeCuatroPasos_YPrecargaLaVenta()
    {
        await _factory.SeedTestUserAsync();
        await SeedCajaAbiertaAsync();
        var (ventaId, clienteNombre, productoNombre) = await SeedVentaEditableAsync(EstadoVenta.Presupuesto);
        var client = _factory.CreateAuthenticatedClient();

        var response = await client.GetAsync($"/Venta/Edit/{ventaId}");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("id=\"venta-edit-page\"", html);
        AssertCuatroPasos(html);
        foreach (var id in ComponentesCompartidos)
        {
            Assert.Contains(id, html);
        }

        // Edición separa confirmar de guardar el borrador; ambos submits conservan su intención.
        Assert.Contains("Confirmar y cobrar", html);
        Assert.Contains("Guardar sin confirmar", html);
        Assert.Contains("id=\"btn-confirmar\" name=\"accionConfirmacion\" value=\"confirmar\"", html);
        Assert.Contains("id=\"btn-guardar-sin-confirmar\" name=\"accionConfirmacion\" value=\"guardar\"", html);
        Assert.Contains("name=\"claveConfirmacion\"", html);
        Assert.Contains("id=\"venta-inicial-json\"", html);
        Assert.Contains("window.ventaInicial", html);
        // Precarga real del cliente y del producto en el seed.
        Assert.Contains(clienteNombre, html);
        Assert.Contains(productoNombre, html);
    }

    [Theory]
    [InlineData("", "revisar")]                 // venta completa: abre en «Revisar»
    [InlineData("?paso=pago", "pago")]          // «Completar después» de Nueva venta
    [InlineData("?paso=entrega", "entrega")]
    [InlineData("?paso=productos", "productos")]
    [InlineData("?paso=%22%3E%3Cscript%3E", "revisar")] // fuera de la lista cerrada: se ignora
    [InlineData("?paso=credito", "revisar")]
    public async Task Edit_AbreEnElPasoPedido_SoloSiEsUnoDeLosCuatro(string consulta, string esperado)
    {
        await _factory.SeedTestUserAsync();
        await SeedCajaAbiertaAsync();
        var (ventaId, _, _) = await SeedVentaEditableAsync(EstadoVenta.Presupuesto);
        var client = _factory.CreateAuthenticatedClient();

        var html = await (await client.GetAsync($"/Venta/Edit/{ventaId}{consulta}")).Content.ReadAsStringAsync();

        Assert.Contains($"data-paso-activo=\"{esperado}\"", html);
        // Solo ese paso llega visible.
        foreach (var paso in Pasos)
        {
            var seccion = System.Text.RegularExpressions.Regex.Match(html, $"<section[^>]*id=\"paso-{paso}\"[^>]*>").Value;
            Assert.Equal(paso != esperado, seccion.Contains(" hidden", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Edit_ConChequeSinDatos_AbreEnFormaDePago()
    {
        await _factory.SeedTestUserAsync();
        await SeedCajaAbiertaAsync();
        var (ventaId, _, _) = await SeedVentaEditableAsync(EstadoVenta.Presupuesto);
        using (var scope = _factory.Services.CreateScope())
        {
            await using var context = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
            (await context.Ventas.SingleAsync(v => v.Id == ventaId)).TipoPago = TipoPago.Cheque;
            await context.SaveChangesAsync();
        }
        var client = _factory.CreateAuthenticatedClient();

        var html = await (await client.GetAsync($"/Venta/Edit/{ventaId}")).Content.ReadAsStringAsync();

        Assert.Contains("data-paso-activo=\"pago\"", html);
    }

    [Fact]
    public async Task Edit_VentaConCheque_PrecargaLosDatosDelChequeEnElFormulario()
    {
        await _factory.SeedTestUserAsync();
        await SeedCajaAbiertaAsync();
        var (ventaId, _, _) = await SeedVentaEditableAsync(EstadoVenta.Presupuesto, conCheque: true);
        var client = _factory.CreateAuthenticatedClient();

        var html = await (await client.GetAsync($"/Venta/Edit/{ventaId}")).Content.ReadAsStringAsync();

        Assert.Contains("value=\"00045678\"", html);
        Assert.Contains("value=\"Banco Cheque QA\"", html);
        Assert.Contains("value=\"Titular Cheque QA\"", html);
        Assert.Contains("value=\"20-12345678-6\"", html);
        Assert.Contains("value=\"2026-07-20\"", html);
        Assert.Contains("value=\"2026-08-19\"", html);
        Assert.Contains("value=\"121.00\"", html);
    }

    [Fact]
    public async Task AltaConErroresYEdicion_RenderizanElMismoConjuntoDePasosYComponentes()
    {
        await _factory.SeedTestUserAsync();
        await SeedCajaAbiertaAsync();
        var (ventaId, clienteNombre, _) = await SeedVentaEditableAsync(EstadoVenta.Presupuesto);
        var client = _factory.CreateAuthenticatedClient();

        var altaHtml = await AltaConErroresAsync(client, clienteNombre, Guid.NewGuid());
        var editHtml = await (await client.GetAsync($"/Venta/Edit/{ventaId}")).Content.ReadAsStringAsync();

        AssertCuatroPasos(altaHtml);
        AssertCuatroPasos(editHtml);
        foreach (var id in ComponentesCompartidos)
        {
            Assert.Contains(id, altaHtml);
            Assert.Contains(id, editHtml);
        }
    }

    [Fact]
    public async Task Edit_VentaNoEditable_RedirigeAlDetalleSinRenderizarForm()
    {
        await _factory.SeedTestUserAsync();
        await SeedCajaAbiertaAsync();
        var (ventaId, _, _) = await SeedVentaEditableAsync(EstadoVenta.Confirmada);
        var client = _factory.CreateAuthenticatedClient();

        var response = await client.GetAsync($"/Venta/Edit/{ventaId}");

        // El guard de estado redirige (no editable) — no renderiza el form de edición.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Venta/Details", response.Headers.Location?.OriginalString ?? string.Empty);
    }

    private static void AssertCuatroPasos(string html)
    {
        foreach (var paso in Pasos)
        {
            Assert.Contains($"data-step=\"{paso}\"", html);
            Assert.Contains($"id=\"paso-{paso}\"", html);
        }
        Assert.Equal(Pasos.Length, System.Text.RegularExpressions.Regex.Matches(html, "data-step=\"").Count);

        foreach (var bloque in Bloques)
        {
            Assert.Contains($"id=\"step-panel-{bloque}\"", html);
        }
    }

    /// <summary>POST de alta sin productos: el servidor lo rechaza y devuelve el formulario con lo enviado.</summary>
    private async Task<string> AltaConErroresAsync(HttpClient client, string clienteNombre, Guid clave)
    {
        int clienteId;
        using (var scope = _factory.Services.CreateScope())
        {
            await using var context = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
            clienteId = await context.Clientes.Where(x => x.Nombre == clienteNombre).Select(x => x.Id).SingleAsync();
        }

        var login = await (await client.GetAsync("/Identity/Account/Login")).Content.ReadAsStringAsync();
        var token = System.Text.RegularExpressions.Regex.Match(login, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        var respuesta = await client.PostAsync("/Venta/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token),
            ["IdempotencyKey"] = clave.ToString(),
            ["Estado"] = EstadoVenta.Presupuesto.ToString(),
            ["ClienteId"] = clienteId.ToString(),
            ["FechaVenta"] = DateTime.UtcNow.ToString("yyyy-MM-dd"),
            ["TipoPago"] = TipoPago.Efectivo.ToString()
        }));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return await respuesta.Content.ReadAsStringAsync();
    }

    private async Task SeedCajaAbiertaAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var context = await contextFactory.CreateDbContextAsync();

        if (await context.AperturasCaja.AnyAsync(a => !a.Cerrada && a.UsuarioApertura == TestUser))
        {
            return;
        }

        var caja = new Caja
        {
            Codigo = "CAJA-PARIDAD",
            Nombre = "Caja Paridad Crear/Editar",
            IsDeleted = false,
            RowVersion = new byte[8]
        };
        context.Cajas.Add(caja);
        await context.SaveChangesAsync();

        context.AperturasCaja.Add(new AperturaCaja
        {
            CajaId = caja.Id,
            UsuarioApertura = TestUser,
            MontoInicial = 0m,
            Cerrada = false,
            IsDeleted = false,
            RowVersion = new byte[8]
        });
        await context.SaveChangesAsync();
    }

    private async Task<(int VentaId, string ClienteNombre, string ProductoNombre)> SeedVentaEditableAsync(EstadoVenta estado, bool conCheque = false)
    {
        var suffix = Interlocked.Increment(ref _counter);

        using var scope = _factory.Services.CreateScope();
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var context = await contextFactory.CreateDbContextAsync();

        var marca = new Marca { Codigo = $"MP{suffix}", Nombre = $"Marca {suffix}", Activo = true };
        var categoria = new Categoria { Codigo = $"CP{suffix}", Nombre = $"Categoria {suffix}", Activo = true };
        var clienteNombre = $"ClienteParidad{suffix}";
        var cliente = new Cliente
        {
            Nombre = clienteNombre,
            Apellido = "FIX-RV-PARIDAD",
            NumeroDocumento = $"40{suffix}",
            Telefono = "1111-2222",
            Domicilio = "Calle Paridad 123"
        };

        context.Marcas.Add(marca);
        context.Categorias.Add(categoria);
        context.Clientes.Add(cliente);
        await context.SaveChangesAsync();

        var productoNombre = $"ProductoParidad{suffix}";
        var producto = new Producto
        {
            Codigo = $"PP{suffix}",
            Nombre = productoNombre,
            CategoriaId = categoria.Id,
            MarcaId = marca.Id,
            PrecioCompra = 100m,
            PrecioVenta = 121m,
            PorcentajeIVA = 21m,
            Activo = true
        };
        context.Productos.Add(producto);
        await context.SaveChangesAsync();

        var venta = new Venta
        {
            ClienteId = cliente.Id,
            Numero = $"VP-{suffix}",
            FechaVenta = new DateTime(2026, 7, 24, 10, 0, 0, DateTimeKind.Utc),
            Estado = estado,
            TipoPago = conCheque ? TipoPago.Cheque : TipoPago.Efectivo,
            Subtotal = 100m,
            IVA = 21m,
            Total = 121m,
            EstadoAutorizacion = EstadoAutorizacionVenta.NoRequiere
        };
        venta.Detalles.Add(new VentaDetalle
        {
            ProductoId = producto.Id,
            Cantidad = 1,
            PrecioUnitario = 121m,
            Subtotal = 121m,
            PorcentajeIVA = 21m,
            AlicuotaIVANombre = "IVA 21%",
            SubtotalFinalNeto = 100m,
            SubtotalFinalIVA = 21m,
            SubtotalFinal = 121m
        });

        if (conCheque)
        {
            venta.DatosCheque = new DatosCheque
            {
                NumeroCheque = "00045678",
                Banco = "Banco Cheque QA",
                Titular = "Titular Cheque QA",
                CUIT = "20-12345678-6",
                FechaEmision = new DateTime(2026, 7, 20, 0, 0, 0, DateTimeKind.Utc),
                FechaVencimiento = new DateTime(2026, 8, 19, 0, 0, 0, DateTimeKind.Utc),
                Monto = 121m,
                Observaciones = "obs"
            };
        }

        context.Ventas.Add(venta);
        await context.SaveChangesAsync();

        return (venta.Id, clienteNombre, productoNombre);
    }
}
