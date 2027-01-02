using System.Net;
using System.Text.RegularExpressions;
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
/// B-9, lo que faltaba: «Configurar…» también en «Configurar crédito» abierto fuera de una venta cuando el guardado se rechaza por el
/// recargo general (con la vuelta a esta pantalla por GET, no a la dirección del POST), y «Volver» de Dólar de hoy después de sus
/// acciones. Base propia: sin recargo general del crédito personal. Ninguna prueba consulta la fuente del dólar.
/// </summary>
[Collection("HttpIntegration.1")]
public class ConfigurarFaltanteVueltaHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string Origen = "/Venta/Edit/7";
    private const string Externa = "https://otro.sitio/";
    private static int _counter = 92700;
    private readonly CustomWebApplicationFactory _factory;
    private readonly string _sfx = Guid.NewGuid().ToString("N")[..8];

    public ConfigurarFaltanteVueltaHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await RolesPermisosSeeder.SeedAsync(context, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
        // Lo que se prueba: no hay recargo general del crédito personal.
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
    public async Task ConfigurarCredito_FueraDeLaVenta_SinRecargoGeneral_ElAvisoOfreceConfigurar_SoloAQuienPuedeGuardarlo()
    {
        var vendedor = await CrearUsuarioAsync(Roles.Vendedor);
        var ventaId = await SeedVentaAsync(vendedor);
        var (creditoId, clienteId) = await ConContextoAsync(c => c.Ventas.Where(v => v.Id == ventaId)
            .Select(v => new ValueTuple<int, int>(v.CreditoId!.Value, v.ClienteId!.Value)).SingleAsync());
        var vueltaDeLaPantalla = $"/Venta/Details/{ventaId}";
        // La vuelta es esta pantalla por GET (con su propia vuelta), no la dirección del POST.
        var estaPantalla = $"/Credito/ConfigurarVenta/{creditoId}?ventaId={ventaId}&returnUrl={Uri.EscapeDataString(vueltaDeLaPantalla)}";

        foreach (var (usuario, conEnlace) in new[] { (vendedor, false), (await CrearUsuarioAsync(Roles.SuperAdmin), true) })
        {
            using var client = _factory.CreateClientWithUserId(usuario);
            using var resp = await PostConfigurarAsync(client, creditoId, ventaId, clienteId, vueltaDeLaPantalla);
            var cuerpo = await resp.Content.ReadAsStringAsync();
            Assert.True(resp.StatusCode == HttpStatusCode.BadRequest, $"HTTP {(int)resp.StatusCode}: {cuerpo}");
            var html = WebUtility.HtmlDecode(cuerpo);

            // El texto no cambia: lo buscan las pruebas y las guías.
            Assert.Contains("Falta cargar el recargo general del crédito personal.", html);
            if (!conEnlace)
            {
                Assert.DoesNotContain("data-configurar-faltante=\"RecargoGeneral\"", html);
                continue;
            }

            var aviso = Regex.Match(html, "<div class=\"alert alert-bad\" role=\"alert\"[^>]*data-credito-rechazo-configurar>.*?</div>", RegexOptions.Singleline);
            Assert.True(aviso.Success, "El rechazo no se dibujó en el aviso con «Configurar…».");
            Assert.Contains("Falta cargar el recargo general del crédito personal.", aviso.Value);
            Assert.Contains(
                $"href=\"/ConfiguracionPago/CreditoPersonal?returnUrl={Uri.EscapeDataString(estaPantalla)}#recargo-general\"", aviso.Value);
            Assert.Contains("data-configurar-faltante=\"RecargoGeneral\">Configurar el recargo general</a>", aviso.Value);
            // Un solo aviso del rechazo: el resumen de errores de siempre no lo repite.
            Assert.Single(Regex.Matches(html, "Falta cargar el recargo general del crédito personal\\."));
        }
    }

    [Theory]
    [InlineData("Actualizar")]
    [InlineData("CargarManual")]
    [InlineData("FinalizarManual")]
    [InlineData("ConfirmarRechazada")]
    public async Task DolarDeHoy_CadaAccion_ConservaLaVueltaLocal_NoUnaExterna_YSinVueltaQuedaComoAntes(string accion)
    {
        using var client = _factory.CreateAuthenticatedClient();
        var token = await TokenAsync(client);
        // «Actualizar ahora» sin consultar la fuente: se acaba de consultar y el servicio pide esperar un minuto.
        var intentosAntes = accion == "Actualizar" ? await SembrarConsultaRecienteAsync() : 0;

        foreach (var (vuelta, esperada) in new (string?, string)[]
                 {
                     (Origen, $"/ConfiguracionMoneda?tab=hoy&returnUrl={Uri.EscapeDataString(Origen)}"),
                     (Externa, "/ConfiguracionMoneda?tab=hoy"),
                     (null, "/ConfiguracionMoneda?tab=hoy")
                 })
        {
            var campos = CamposDolar(accion, token);
            if (vuelta is not null)
                campos["returnUrl"] = vuelta;

            using var resp = await client.PostAsync($"/ConfiguracionMoneda/{accion}", new FormUrlEncodedContent(campos));

            Assert.True(resp.StatusCode == HttpStatusCode.Redirect,
                $"{accion} con vuelta «{vuelta}»: HTTP {(int)resp.StatusCode}: {await resp.Content.ReadAsStringAsync()}");
            Assert.Equal(esperada, resp.Headers.Location!.OriginalString);
        }

        if (accion == "Actualizar")
            Assert.Equal(intentosAntes, await ConContextoAsync(c => c.IntentosActualizacionDolar.CountAsync()));
    }

    [Fact]
    public async Task DolarDeHoy_LosFormulariosLlevanLaVuelta_SoloSiEsLocal()
    {
        using var client = _factory.CreateAuthenticatedClient();
        const string oculto = "<input type=\"hidden\" name=\"returnUrl\" value=\"/Venta/Edit/7\" />";

        var conVuelta = await HtmlAsync(await client.GetAsync($"/ConfiguracionMoneda?tab=hoy&returnUrl={Uri.EscapeDataString(Origen)}"));
        // «Actualizar ahora» y «Cargar a mano» (quitar el valor a mano y aceptar el rechazado aparecen solo en su estado).
        Assert.True(Regex.Matches(conVuelta, Regex.Escape(oculto)).Count >= 2, "Los formularios de Dólar de hoy no llevan la vuelta.");
        Assert.Contains(VolverAlOrigen, conVuelta);

        foreach (var sinVuelta in new[] { "/ConfiguracionMoneda?tab=hoy", $"/ConfiguracionMoneda?tab=hoy&returnUrl={Uri.EscapeDataString(Externa)}" })
        {
            var html = await HtmlAsync(await client.GetAsync(sinVuelta));
            Assert.DoesNotContain("name=\"returnUrl\"", html);
            Assert.DoesNotContain("otro.sitio", html);
        }
    }

    [Fact]
    public async Task DolarDeHoy_CargaManualRechazada_VuelveConLaVentanaYConservaVolver()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var campos = CamposDolar("CargarManual", await TokenAsync(client));
        campos["Manual.Motivo"] = "no";
        campos["returnUrl"] = Origen;

        var html = await HtmlAsync(await client.PostAsync("/ConfiguracionMoneda/CargarManual", new FormUrlEncodedContent(campos)));

        Assert.Contains("No se guardaron los cambios", html);
        Assert.Matches("<dialog id=\"dolar-manual\"[^>]*data-dialogo-al-cargar", html);
        Assert.Contains(VolverAlOrigen, html);
        Assert.Contains("<input type=\"hidden\" name=\"returnUrl\" value=\"/Venta/Edit/7\" />", html);
    }

    // ---------------------------------------------------------------- helpers

    // «‹ Volver a …» común (Shared/_VolverAlLugar), arriba de la pantalla, hacia la pantalla de origen.
    private const string VolverAlOrigen = "<a href=\"/Venta/Edit/7\" class=\"btn-erp-secondary erp-volver__enlace\" data-erp-volver>";

    private static Dictionary<string, string> CamposDolar(string accion, string token)
    {
        var campos = new Dictionary<string, string> { ["__RequestVerificationToken"] = token };
        switch (accion)
        {
            case "CargarManual":
                // Siempre el mismo valor: sin variación respecto del que ya está cargado.
                campos["Manual.Compra"] = "1575.50";
                campos["Manual.Vigencia"] = "indefinida";
                campos["Manual.Motivo"] = "Valor publicado por el banco";
                campos["Manual.ConfirmaVariacion"] = "false";
                break;
            case "FinalizarManual":
            case "ConfirmarRechazada":
                // Ninguna cotización ni rechazo con ese id: la acción se rechaza y vuelve a Dólar de hoy igual.
                campos["id"] = "0";
                break;
        }
        return campos;
    }

    /// <summary>Una consulta de hace un instante a la fuente configurada; devuelve cuántas hay.</summary>
    private Task<int> SembrarConsultaRecienteAsync() => ConContextoAsync(async c =>
    {
        var fuente = await c.ConfiguracionesMoneda.Select(m => m.FuenteAutomatica).SingleAsync();
        c.IntentosActualizacionDolar.Add(new DolarActualizacionIntento
        {
            FechaUtc = DateTime.UtcNow,
            Fuente = fuente,
            Disparador = DisparadorActualizacionDolar.Usuario,
            Usuario = "prueba",
            Resultado = ResultadoActualizacionDolar.SinCambios,
            Mensaje = "Consulta de prueba"
        });
        await c.SaveChangesAsync();
        return await c.IntentosActualizacionDolar.CountAsync();
    });

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var html = await client.GetStringAsync("/ConfiguracionMoneda");
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success, "La pantalla no incluye el token antiforgery.");
        return WebUtility.HtmlDecode(token.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> PostConfigurarAsync(HttpClient client, int creditoId, int ventaId, int clienteId, string returnUrl)
    {
        var login = await client.GetAsync("/Identity/Account/Login");
        var token = Regex.Match(await login.Content.ReadAsStringAsync(), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success, $"Sin token antiforgery (HTTP {(int)login.StatusCode}).");

        return await client.PostAsync("/Credito/ConfigurarVenta", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value),
            ["CreditoId"] = creditoId.ToString(),
            ["VentaId"] = ventaId.ToString(),
            ["ClienteId"] = clienteId.ToString(),
            ["ClienteNombre"] = "Cliente Formulario",
            ["Monto"] = "1000",
            ["Anticipo"] = "0",
            ["CantidadCuotas"] = "1",
            ["FechaPrimeraCuota"] = DateTime.UtcNow.AddMonths(1).ToString("yyyy-MM-dd"),
            ["MetodoCalculo"] = ((int)MetodoCalculoCredito.Global).ToString(),
            ["FuenteConfiguracion"] = ((int)FuenteConfiguracionCredito.Global).ToString(),
            ["returnUrl"] = returnUrl
        }));
    }

    private static async Task<string> HtmlAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private async Task<string> CrearUsuarioAsync(string rol)
    {
        using var scope = _factory.Services.CreateScope();
        var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = $"cfv{Interlocked.Increment(ref _counter)}{_sfx}";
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
            Nombre = $"Cliente{n}", Apellido = "VUELTA", TipoDocumento = "DNI", NumeroDocumento = $"32{n}", Domicilio = "Calle 1",
            Telefono = "1122334455", Localidad = "Ciudad"
        };
        var producto = new Producto
        {
            Codigo = $"PCF{n}", Nombre = $"Producto {n}", Categoria = new Categoria { Codigo = $"CCF{n}", Nombre = $"Categoría {n}", Activo = true },
            Marca = new Marca { Codigo = $"MCF{n}", Nombre = $"Marca {n}", Activo = true }, PrecioCompra = 600m, PrecioVenta = 1000m,
            StockActual = 10, Activo = true
        };
        var credito = new Credito
        {
            Cliente = cliente, Numero = $"CRE-CF-{n}", MontoSolicitado = 1000m, MontoAprobado = 1000m, SaldoPendiente = 1000m, TasaInteres = 0m,
            CantidadCuotas = 1, MontoCuota = 1000m, TotalAPagar = 1000m, FechaPrimeraCuota = DateTime.UtcNow.Date.AddMonths(1),
            Estado = EstadoCredito.Configurado
        };
        credito.Cuotas.Add(new Cuota { NumeroCuota = 1, MontoCapital = 1000m, MontoTotal = 1000m, FechaVencimiento = credito.FechaPrimeraCuota.Value });
        var venta = new Venta
        {
            Cliente = cliente, Credito = credito, Numero = $"VCF-{n}", FechaVenta = DateTime.UtcNow, Estado = EstadoVenta.Presupuesto,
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
