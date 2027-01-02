using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// B-9: un rechazo por configuración faltante ofrece «Configurar…» (con la vuelta a la pantalla de origen) solo a quien puede guardar en el
/// destino. El Vendedor ve el mismo mensaje de siempre, sin enlace. Base propia: sin plantilla de contrato activa ni recargo general.
/// </summary>
[Collection("HttpIntegration.1")]
public class RechazoConfiguracionFaltanteHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static int _counter = 91700;
    private readonly CustomWebApplicationFactory _factory;
    private readonly string _sfx = Guid.NewGuid().ToString("N")[..8];

    public RechazoConfiguracionFaltanteHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await RolesPermisosSeeder.SeedAsync(context, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
        // Lo que se prueba: no hay plantilla del contrato activa ni recargo general del crédito personal.
        await context.PlantillasContratoCredito.Where(p => p.Activa).ExecuteUpdateAsync(p => p.SetProperty(x => x.Activa, false));
        await context.ConfiguracionesPago.Where(c => c.TipoPago == TipoPago.CreditoPersonal)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.TasaInteresMensualCreditoPersonal, (decimal?)null));
        var politica = await context.ConfiguracionesCredito.FirstOrDefaultAsync();
        if (politica is null)
            context.ConfiguracionesCredito.Add(politica = new ConfiguracionCredito());
        politica.ReferenciasVerificadasMinimas = 0;
        await context.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Contrato_SinPlantilla_QuienConfiguraVeElEnlaceConVuelta_ElVendedorElAvisoDeSiempre()
    {
        var vendedor = await CrearUsuarioAsync(Roles.Vendedor);
        var ventaId = await SeedVentaAsync(vendedor);
        var preparar = $"/ContratoVentaCredito/Preparar?ventaId={ventaId}";
        const string faltante = "No existe una plantilla activa y vigente para contrato de crédito.";
        const string aviso = "La plantilla del contrato la corrige un administrador, en Configuración.";

        using (var client = _factory.CreateClientWithUserId(vendedor))
        {
            var html = await HtmlAsync(await client.GetAsync(preparar));
            Assert.Contains(faltante, html);
            Assert.Contains(aviso, html);
            Assert.DoesNotContain("data-configurar-faltante", html);
        }

        using (var client = _factory.CreateClientWithUserId(await CrearUsuarioAsync(Roles.SuperAdmin)))
        {
            var html = await HtmlAsync(await client.GetAsync(preparar));
            Assert.Contains(faltante, html);
            Assert.Contains($"href=\"/ConfiguracionContratoCredito?returnUrl={Uri.EscapeDataString(preparar)}\"", html);
            Assert.Contains("data-configurar-faltante=\"PlantillaContrato\">Configurar la plantilla del contrato</a>", html);
            // Lo arregla él mismo: no se le dice que lo pida a un administrador.
            Assert.DoesNotContain(aviso, html);
        }

        // La pantalla de destino ofrece «Volver» a la de origen.
        using (var client = _factory.CreateAuthenticatedClient())
        {
            var html = await HtmlAsync(await client.GetAsync($"/ConfiguracionContratoCredito?returnUrl={Uri.EscapeDataString(preparar)}"));
            Assert.Matches($"<a href=\"{System.Text.RegularExpressions.Regex.Escape(preparar)}\" class=\"btn-erp-secondary erp-volver__enlace\" data-erp-volver>\\s*<span[^>]*>arrow_back</span>\\s*<span>Volver", html);
            // La miga «Crédito personal» sigue yendo a Crédito personal, no a la pantalla de origen.
            Assert.Contains("<a class=\"erp-enlace\" href=\"/ConfiguracionPago/CreditoPersonal\">Crédito personal</a>", html);
        }
    }

    [Fact]
    public async Task CuotasDeLaVenta_SinRecargoGeneral_ElJsonTraeConfigurar_SoloParaQuienPuedeGuardarlo()
    {
        var vendedor = await CrearUsuarioAsync(Roles.Vendedor);
        var ventaId = await SeedVentaAsync(vendedor);
        var creditoId = await ConContextoAsync(c => c.Ventas.Where(v => v.Id == ventaId).Select(v => v.CreditoId!.Value).SingleAsync());
        var url = $"/Credito/ConfigurarVenta/{creditoId}?ventaId={ventaId}&embedded=true";

        foreach (var (usuario, conEnlace) in new[] { (vendedor, false), (await CrearUsuarioAsync(Roles.SuperAdmin), true) })
        {
            using var client = _factory.CreateClientWithUserId(usuario);
            using var resp = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
            using var json = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            // El texto no cambia: lo buscan las pruebas y las guías.
            Assert.StartsWith("Falta cargar el recargo general del crédito personal.", json.RootElement.GetProperty("message").GetString());
            var configurar = json.RootElement.GetProperty("configurar");
            if (!conEnlace)
            {
                Assert.Equal(JsonValueKind.Null, configurar.ValueKind);
                continue;
            }
            Assert.Equal("Configurar el recargo general", configurar.GetProperty("texto").GetString());
            // Sin vuelta: la suma el navegador con la dirección de la venta (configurar-faltante.js).
            Assert.Equal("/ConfiguracionPago/CreditoPersonal#recargo-general", configurar.GetProperty("url").GetString());
        }
    }

    [Fact]
    public async Task CuotasDeLaVenta_SinRecargoGeneral_FueraDelAsistente_ElDetalleDeLaVentaOfreceConfigurar()
    {
        var ventaId = await SeedVentaAsync(await CrearUsuarioAsync(Roles.Vendedor));
        var creditoId = await ConContextoAsync(c => c.Ventas.Where(v => v.Id == ventaId).Select(v => v.CreditoId!.Value).SingleAsync());
        using var client = _factory.CreateAuthenticatedClient();

        using var resp = await client.GetAsync($"/Credito/ConfigurarVenta/{creditoId}?ventaId={ventaId}");
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        var detalle = resp.Headers.Location!.OriginalString;
        Assert.Equal($"/Venta/Details/{ventaId}", detalle);

        var html = await HtmlAsync(await client.GetAsync(detalle));
        Assert.Contains("Falta cargar el recargo general del crédito personal.", html);
        Assert.Contains($"href=\"/ConfiguracionPago/CreditoPersonal?returnUrl={Uri.EscapeDataString(detalle)}#recargo-general\"", html);

        // La nota se consumió con su error: la próxima vez el detalle no muestra el enlace.
        Assert.DoesNotContain("data-configurar-faltante", await HtmlAsync(await client.GetAsync(detalle)));
    }

    [Fact]
    public async Task DolarDeHoy_ConVuelta_OfreceVolver_YSinVueltaOConOtraDireccionNo()
    {
        using var client = _factory.CreateAuthenticatedClient();
        const string origen = "/Venta/Edit/7";
        const string volver = "<a href=\"/Venta/Edit/7\" class=\"btn-erp-secondary erp-volver__enlace\" data-erp-volver>";

        Assert.Contains(volver, await HtmlAsync(await client.GetAsync($"/ConfiguracionMoneda?tab=hoy&returnUrl={Uri.EscapeDataString(origen)}")));
        Assert.DoesNotContain("otro.sitio", await HtmlAsync(await client.GetAsync("/ConfiguracionMoneda?tab=hoy&returnUrl=https%3A%2F%2Fotro.sitio%2F")));
    }

    [Fact]
    public async Task DatosDeLaEmpresa_ConVuelta_OfrecenVolver_YSinVueltaNo()
    {
        using var client = _factory.CreateAuthenticatedClient();
        const string origen = "/ContratoVentaCredito/Preparar?ventaId=7";

        var conVuelta = await HtmlAsync(await client.GetAsync($"/DocumentosConfig/Empresa?returnUrl={Uri.EscapeDataString(origen)}"));
        Assert.Contains($"<a href=\"{origen}\" class=\"btn-erp-secondary erp-volver__enlace\" data-erp-volver>", conVuelta);
        Assert.Contains($"name=\"returnUrl\" value=\"{origen}\"", conVuelta);

        var externa = await HtmlAsync(await client.GetAsync("/DocumentosConfig/Empresa?returnUrl=https%3A%2F%2Fotro.sitio%2F"));
        Assert.DoesNotContain("otro.sitio", externa);
        Assert.DoesNotContain("name=\"returnUrl\"", externa);
    }

    // ---------------------------------------------------------------- helpers

    private static async Task<string> HtmlAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private async Task<string> CrearUsuarioAsync(string rol)
    {
        using var scope = _factory.Services.CreateScope();
        var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = $"rcf{Interlocked.Increment(ref _counter)}{_sfx}";
        var usuario = new ApplicationUser { UserName = nombre, Email = $"{nombre}@test.com", EmailConfirmed = true, Activo = true };
        Assert.True((await usuarios.CreateAsync(usuario, "Test123!")).Succeeded);
        Assert.True((await usuarios.AddToRoleAsync(usuario, rol)).Succeeded);
        return usuario.Id;
    }

    /// <summary>Borrador a crédito ya configurado, con todos los datos del cliente y sin contrato.</summary>
    private Task<int> SeedVentaAsync(string vendedorUserId) => ConContextoAsync(async context =>
    {
        var n = Interlocked.Increment(ref _counter);
        var cliente = new Cliente
        {
            Nombre = $"Cliente{n}", Apellido = "RECHAZO", TipoDocumento = "DNI", NumeroDocumento = $"31{n}", Domicilio = "Calle 1",
            Telefono = "1122334455", Localidad = "Ciudad"
        };
        var producto = new Producto
        {
            Codigo = $"PRC{n}", Nombre = $"Producto {n}", Categoria = new Categoria { Codigo = $"CRC{n}", Nombre = $"Categoría {n}", Activo = true },
            Marca = new Marca { Codigo = $"MRC{n}", Nombre = $"Marca {n}", Activo = true }, PrecioCompra = 600m, PrecioVenta = 1000m,
            StockActual = 10, Activo = true
        };
        var credito = new Credito
        {
            Cliente = cliente, Numero = $"CRE-RC-{n}", MontoSolicitado = 1000m, MontoAprobado = 1000m, SaldoPendiente = 1000m, TasaInteres = 0m,
            CantidadCuotas = 1, MontoCuota = 1000m, TotalAPagar = 1000m, FechaPrimeraCuota = DateTime.UtcNow.Date.AddMonths(1),
            Estado = EstadoCredito.Configurado
        };
        credito.Cuotas.Add(new Cuota { NumeroCuota = 1, MontoCapital = 1000m, MontoTotal = 1000m, FechaVencimiento = credito.FechaPrimeraCuota.Value });
        var venta = new Venta
        {
            Cliente = cliente, Credito = credito, Numero = $"VRC-{n}", FechaVenta = DateTime.UtcNow, Estado = EstadoVenta.Presupuesto,
            TipoPago = TipoPago.CreditoPersonal, Subtotal = 1000m, Total = 1000m, EstadoAutorizacion = EstadoAutorizacionVenta.NoRequiere,
            FechaConfiguracionCredito = DateTime.UtcNow, VendedorUserId = vendedorUserId, VendedorNombre = "vendedor"
        };
        venta.Detalles.Add(new VentaDetalle
        {
            Producto = producto, Cantidad = 1, PrecioUnitario = 1000m, Subtotal = 1000m, SubtotalFinalNeto = 1000m, SubtotalFinal = 1000m
        });
        context.Ventas.Add(venta);
        await context.SaveChangesAsync();
        return venta.Id;
    });

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = _factory.Services.CreateScope();
        await using var context = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
        return await accion(context);
    }
}
