using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Concurrency;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tanda de permisos de dólares (2026-12-19), por HTTP y con intentos directos: las operaciones con dólares billete exigen caja.dolares en el
/// atributo de cada acción (además de caja.movements y el padrón), descartar un cobro declarado no lo exige (nunca bloquea un cierre), y la página de
/// la autorización general de la instalación (A10) ya no existe. Un rechazo no produce efectos.
/// </summary>
[Collection("HttpIntegration.4")]
public sealed class PermisosDolaresHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory;

    public PermisosDolaresHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        await _factory.SeedUsuariosPermisosDolaresAsync();
        await _factory.SeedUserWithVentaSinDescuentoAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<(int Movimientos, int Pendientes, int Traslados)> HuellaDolaresAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await context.MovimientosCajaDolares.CountAsync(), await context.CobrosDolaresPendientes.CountAsync(),
            await context.TrasladosDolares.CountAsync());
    }

    [Theory]
    [InlineData("/CajaDolares/RegistrarMovimiento?aperturaId=1", false)]
    [InlineData("/CajaDolares/Recibir?ventaId=1", false)]
    [InlineData("/CajaDolares/Trasladar?aperturaId=1", false)]
    [InlineData("/CajaDolares/RegistrarMovimiento", true)]
    [InlineData("/CajaDolares/Recibir", true)]
    [InlineData("/CajaDolares/Declarar", true)]
    [InlineData("/CajaDolares/Trasladar", true)]
    [InlineData("/CajaDolares/RecibirTraslado", true)]
    [InlineData("/CajaDolares/AnularTraslado", true)]
    public async Task CajeroConMovimientosSinCajaDolares_NoOperaDolaresBillete_NiPorPostDirecto(string url, bool post)
    {
        var antes = await HuellaDolaresAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.DolaresCajeroSinPermisoUserId);

        var respuesta = post
            ? await client.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["AperturaCajaId"] = "1", ["aperturaId"] = "1", ["ventaId"] = "1", ["id"] = "1", ["MontoUsd"] = "10",
                ["Tipo"] = "0", ["Concepto"] = "0", ["IdempotencyKey"] = Guid.NewGuid().ToString(), ["motivo"] = "intento directo"
            }))
            : await client.GetAsync(url);

        Assert.True(respuesta.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect,
            $"{url}: se esperaba acceso denegado y llegó {(int)respuesta.StatusCode}.");
        if (respuesta.StatusCode == HttpStatusCode.Redirect)
            Assert.Contains("AccessDenied", respuesta.Headers.Location?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(antes, await HuellaDolaresAsync());
    }

    [Fact]
    public async Task DescartarUnCobroDeclarado_NoExigeCajaDolares_LlegaALaAccion()
    {
        // Sin cobro declarado la acción responde «ya se resolvió» (redirección a la operación), no acceso denegado: el permiso de dólares
        // no la bloquea, así quien cierra la caja siempre puede resolver el pendiente. Va con el token antiforgery de una página real, para que
        // la respuesta salga de la acción y no del filtro antiforgery (que respondería 400 sin llegar a ella).
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.DolaresCajeroSinPermisoUserId);
        var pagina = await client.GetAsync("/Caja");
        Assert.Equal(HttpStatusCode.OK, pagina.StatusCode);
        var token = Token(await pagina.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrEmpty(token), "La página de Caja no trajo el token antiforgery.");

        var respuesta = await client.PostAsync("/CajaDolares/Descartar", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token, ["id"] = "999999", ["ventaId"] = "999999", ["motivo"] = "se cobró en pesos"
        }));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        var destino = respuesta.Headers.Location?.ToString() ?? string.Empty;
        Assert.DoesNotContain("AccessDenied", destino, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("/Venta/Details/999999", destino, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task DescartarRechazado_SinCajaDolares_VuelveALaCaja_NoARecibir()
    {
        // Revisión de Codex (tanda de dólares): un motivo que pasa el minlength del formulario pero no el del servicio (con espacios) hacía
        // volver a Recibir, que exige caja.dolares: el cajero terminaba en acceso denegado con el pendiente bloqueando el cierre.
        const string usuario = CustomWebApplicationFactory.DolaresCajeroSinPermisoUserId;
        int aperturaId, pendienteId, ventaId;
        using (var scope = _factory.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            aperturaId = await ConcSeed.SembrarAperturaAsync(ctx, usuario);
            var apertura = await ctx.AperturasCaja.FirstAsync(a => a.Id == aperturaId);
            ctx.CajaVendedores.Add(new CajaVendedor { CajaId = apertura.CajaId, VendedorUserId = usuario });
            ventaId = 800000 + aperturaId;
            var pendiente = new CobroDolaresPendiente { AperturaCajaId = aperturaId, VentaId = ventaId, Operacion = "Venta QA descarte", Usuario = "cajero" };
            ctx.CobrosDolaresPendientes.Add(pendiente);
            await ctx.SaveChangesAsync();
            pendienteId = pendiente.Id;
        }

        using var client = _factory.CreateClientWithUserId(usuario);
        var token = Token(await (await client.GetAsync("/Caja")).Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrEmpty(token), "La página de Caja no trajo el token antiforgery.");

        var respuesta = await client.PostAsync("/CajaDolares/Descartar", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token, ["id"] = pendienteId.ToString(), ["ventaId"] = ventaId.ToString(), ["motivo"] = "  abc  "
        }));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        var destino = respuesta.Headers.Location?.ToString() ?? string.Empty;
        Assert.Contains($"/Caja/DetallesApertura/{aperturaId}", destino, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(destino)).StatusCode);

        using var verificacion = _factory.Services.CreateScope();
        var estado = await verificacion.ServiceProvider.GetRequiredService<AppDbContext>().CobrosDolaresPendientes.AsNoTracking()
            .Where(p => p.Id == pendienteId).Select(p => p.Estado).SingleAsync();
        Assert.Equal(EstadoCobroDolaresPendiente.Pendiente, estado);
    }

    [Fact]
    public async Task VentaPactadaEnDolares_YaCobrada_NoOfreceRecibirDolares_YRecibirMuestraLaRegla()
    {
        // Fase 4.9: los dólares de una venta pactada en USD se reciben al confirmarla. Details ofrecía «Recibir dólares billete» (que declaraba un
        // pendiente que bloquea el cierre) y Recibir decía «la venta sigue en pesos», para una recepción que el servidor siempre rechaza.
        int usd, pesos;
        using (var scope = _factory.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var aperturaId = await ConcSeed.SembrarAperturaAsync(ctx, "testuser");
            var cliente = new Cliente
            {
                Nombre = "Pactada", Apellido = "DOLARES", NumeroDocumento = $"48{aperturaId:D6}", Telefono = "1111-2222", Domicilio = "Calle 49"
            };
            var cotizacion = new DolarCotizacion
            {
                Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
                Compra = 1000m, Venta = 1040m, FechaDatoUtc = DateTime.UtcNow, RegistradaUtc = DateTime.UtcNow, UltimaVerificacionUtc = DateTime.UtcNow
            };
            ctx.Clientes.Add(cliente);
            ctx.CotizacionesDolar.Add(cotizacion);
            await ctx.SaveChangesAsync();

            async Task<int> CobradaAsync(bool enDolares)
            {
                var venta = new Venta
                {
                    ClienteId = cliente.Id, Numero = $"VQA49-{aperturaId}-{(enDolares ? "USD" : "ARS")}", FechaVenta = DateTime.UtcNow,
                    Estado = enDolares ? EstadoVenta.Facturada : EstadoVenta.Confirmada, TipoPago = TipoPago.Efectivo,
                    Subtotal = 2000m, Descuento = 0m, IVA = 0m, Total = 2000m, EstadoAutorizacion = EstadoAutorizacionVenta.NoRequiere,
                    VendedorNombre = "vendedor"
                };
                if (enDolares)
                {
                    venta.MonedaComercial = CodigoMoneda.USD;
                    venta.TotalPactadoUsd = 2m;
                    venta.CotizacionPactada = 1000m;
                    venta.CotizacionPactadaId = cotizacion.Id;
                }
                ctx.Ventas.Add(venta);
                await ctx.SaveChangesAsync();
                ctx.MovimientosCaja.Add(new MovimientoCaja
                {
                    AperturaCajaId = aperturaId, Tipo = TipoMovimientoCaja.Ingreso, Concepto = ConceptoMovimientoCaja.VentaEfectivo, Monto = 2000m,
                    Descripcion = "Venta", Referencia = venta.Numero, VentaId = venta.Id, TipoPago = TipoPago.Efectivo, Usuario = "testuser",
                    FechaMovimiento = DateTime.UtcNow
                });
                await ctx.SaveChangesAsync();
                return venta.Id;
            }

            usd = await CobradaAsync(enDolares: true);
            pesos = await CobradaAsync(enDolares: false);
        }

        using var client = _factory.CreateClient();
        var detalleUsd = WebUtility.HtmlDecode(await client.GetStringAsync($"/Venta/Details/{usd}"));
        Assert.DoesNotContain("Recibir dólares billete", detalleUsd);
        Assert.DoesNotContain($"/CajaDolares/Declarar?ventaId={usd}", detalleUsd);
        // Control: la venta en pesos conserva la recepción posterior.
        var detallePesos = WebUtility.HtmlDecode(await client.GetStringAsync($"/Venta/Details/{pesos}"));
        Assert.Contains($"/CajaDolares/Declarar?ventaId={pesos}", detallePesos);
        Assert.Contains("Recibir dólares billete", detallePesos);

        var recibir = await client.GetAsync($"/CajaDolares/Recibir?ventaId={usd}");
        Assert.Equal(HttpStatusCode.OK, recibir.StatusCode);
        var html = WebUtility.HtmlDecode(await recibir.Content.ReadAsStringAsync());
        Assert.Contains("La venta está pactada en dólares.", html);
        Assert.Contains(CajaDolaresService.MotivoVentaPactadaUsd, html);
        Assert.DoesNotContain("La venta sigue en pesos", html);
        Assert.DoesNotContain("name=\"MontoUsd\"", html);
        Assert.Contains("La venta sigue en pesos", WebUtility.HtmlDecode(await client.GetStringAsync($"/CajaDolares/Recibir?ventaId={pesos}")));
    }

    [Fact]
    public async Task CajeroConCajaDolares_PasaElAtributo()
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.DolaresCajeroConPermisoUserId);

        var respuesta = await client.GetAsync("/CajaDolares/RegistrarMovimiento?aperturaId=999999");

        Assert.NotEqual(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.DoesNotContain("AccessDenied", respuesta.Headers.Location?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    // ---------------------------------------------------------------- Créditos en dólares en Crédito personal (L2, D-2)

    private async Task<bool> GlobalHabilitadoAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await context.ConfiguracionesMoneda.AsNoTracking().Where(c => c.Id == ConfiguracionMoneda.IdUnico)
            .Select(c => c.CreditosEnDolaresHabilitados).SingleAsync();
    }

    private static string Token(string html) =>
        WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);

    [Fact]
    public async Task CreditosDolares_QuienTieneConfiguracionUpdate_LosCambiaDesdeCreditoPersonal_ConMotivoYAuditoria()
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.DolaresConfiguraCreditosUserId);
        var pagina = await client.GetAsync("/ConfiguracionPago/CreditoPersonal");
        Assert.Equal(HttpStatusCode.OK, pagina.StatusCode);
        var html = await pagina.Content.ReadAsStringAsync();
        Assert.Contains("data-creditos-dolares", html);
        Assert.Contains("data-form-global", html);
        Assert.DoesNotContain("AUTORIZAR", html);
        var antes = await GlobalHabilitadoAsync();
        const string motivo = "Prueba HTTP de la sección de Crédito personal";

        async Task<HttpResponseMessage> CambiarAsync(bool habilitar, string texto) =>
            await client.PostAsync("/ConfiguracionPago/CreditosDolaresGlobal", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = Token(html), ["habilitar"] = habilitar.ToString().ToLowerInvariant(), ["motivo"] = texto
            }));

        try
        {
            var respuesta = await CambiarAsync(!antes, motivo);

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            var destino = respuesta.Headers.Location?.ToString() ?? string.Empty;
            Assert.Contains("/ConfiguracionPago/CreditoPersonal", destino, StringComparison.OrdinalIgnoreCase);
            Assert.EndsWith("#s8", destino);
            Assert.Equal(!antes, await GlobalHabilitadoAsync());
            using var scope = _factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.True(await context.SeguridadEventosAuditoria.AsNoTracking().AnyAsync(e =>
                e.Accion == HabilitacionCreditosDolares.AccionGlobal && e.Detalle!.Contains(motivo)));
        }
        finally
        {
            await CambiarAsync(antes, "Restituye el valor de la prueba");
        }
        Assert.Equal(antes, await GlobalHabilitadoAsync());
    }

    [Theory]
    [InlineData("/ConfiguracionPago/CreditosDolaresGlobal")]
    [InlineData("/ConfiguracionPago/CreditosDolaresPlan/1")]
    [InlineData("/ConfiguracionPago/CreditosDolaresCondiciones/1")]
    public async Task CreditosDolares_SinConfiguracionUpdate_NoSeCambianNiPorPostDirecto(string url)
    {
        var antes = await GlobalHabilitadoAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.DolaresCajeroConPermisoUserId);

        var respuesta = await client.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["habilitar"] = (!antes).ToString().ToLowerInvariant(), ["permiteDolares"] = "true", ["tasaMensualUsd"] = "10",
            ["motivo"] = "intento directo sin permiso"
        }));

        Assert.True(respuesta.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect,
            $"{url}: se esperaba acceso denegado y llegó {(int)respuesta.StatusCode}.");
        if (respuesta.StatusCode == HttpStatusCode.Redirect)
            Assert.Contains("AccessDenied", respuesta.Headers.Location?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(antes, await GlobalHabilitadoAsync());
    }

    [Theory]
    [InlineData("/Configuracion/CreditosDolares", false)]
    [InlineData("/Configuracion/CreditosDolares/Instalacion/Autorizar", true)]
    [InlineData("/Configuracion/CreditosDolares/Instalacion/Revocar", true)]
    [InlineData("/Configuracion/CreditosDolares/Global", true)]
    [InlineData("/CreditosDolares", false)]
    public async Task LaPaginaDeLaAutorizacionGeneral_YaNoExiste(string url, bool post)
    {
        using var client = _factory.CreateClient();

        var respuesta = post
            ? await client.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string> { ["motivo"] = "x", ["confirmacion"] = "AUTORIZAR" }))
            : await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    // ------------------------------------------------------------------ L5: monedas de la venta y del presupuesto

    [Fact]
    public async Task SinPermisoDePactar_NoSeOfreceLaOpcionDeDolares_NiEnElPresupuestoNiEnLaVenta()
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.VentaSinDescuentoUserId);

        var cotizador = await client.GetStringAsync("/Cotizacion");
        Assert.DoesNotContain("data-cotizacion-moneda-opcion", cotizador);
        Assert.Contains("data-cotizacion-moneda-resumen", cotizador);

        // TestAuthHandler: el nombre de usuario de cualquier cliente de prueba es «testuser».
        await AbrirCajaAsync("testuser");
        var venta = await client.GetStringAsync("/Venta/Create");
        Assert.Contains("data-cotizacion-simulador", venta);
        Assert.DoesNotContain("data-cotizacion-moneda-opcion", venta);
        Assert.DoesNotContain("MonedaComercial", venta);
    }

    [Fact]
    public async Task PreferenciaUsd_ConVp05Pendiente_LaVentaNuevaArrancaEnPesos()
    {
        // Hallazgo de la revisión: la preferencia de visualización USD sugería pactar en dólares aunque el servidor lo rechazara al guardar.
        // Fuera del laboratorio (estas pruebas) VP-05 está pendiente: aun con el permiso de pactar, el alta arranca en pesos y «Dólares» no se
        // puede elegir.
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ahora = DateTime.UtcNow;
        var cotizacion = new DolarCotizacion
        {
            Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
            Compra = 1_200m, Venta = 1_250m, FechaDatoUtc = ahora.AddMinutes(-5), RegistradaUtc = ahora, UltimaVerificacionUtc = ahora
        };
        context.CotizacionesDolar.Add(cotizacion);
        var preferenciaPrevia = await context.PreferenciasMonedaUsuario.FindAsync(TestAuthHandler.UserId);
        var monedaPrevia = preferenciaPrevia?.MonedaVisualizacion;
        if (preferenciaPrevia is null)
            context.PreferenciasMonedaUsuario.Add(new PreferenciaMonedaUsuario { UsuarioId = TestAuthHandler.UserId, MonedaVisualizacion = CodigoMoneda.USD });
        else
            preferenciaPrevia.MonedaVisualizacion = CodigoMoneda.USD;
        await context.SaveChangesAsync();
        try
        {
            await AbrirCajaAsync("testuser");
            var client = _factory.CreateAuthenticatedClient();

            var venta = await client.GetStringAsync("/Venta/Create");

            string Opcion(CodigoMoneda moneda) => Assert.Single(System.Text.RegularExpressions.Regex.Matches(
                venta, $"<input[^>]*name=\"cotizacion-moneda\"[^>]*value=\"{(int)moneda}\"[^>]*>")).Value;
            Assert.Contains("checked", Opcion(CodigoMoneda.ARS));
            Assert.DoesNotContain("checked", Opcion(CodigoMoneda.USD));
            Assert.Contains("disabled", Opcion(CodigoMoneda.USD));
        }
        finally
        {
            cotizacion.IsDeleted = true;
            var preferencia = await context.PreferenciasMonedaUsuario.FindAsync(TestAuthHandler.UserId);
            if (monedaPrevia is { } previa)
                preferencia!.MonedaVisualizacion = previa;
            else if (preferencia is not null)
                context.PreferenciasMonedaUsuario.Remove(preferencia);
            await context.SaveChangesAsync();
        }
    }

    private async Task AbrirCajaAsync(string usuario)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (await context.AperturasCaja.AnyAsync(a => !a.Cerrada && a.UsuarioApertura == usuario))
            return;
        var caja = new Caja { Codigo = "CAJA-L5-" + Guid.NewGuid().ToString("N")[..6], Nombre = "Caja monedas de la venta", RowVersion = new byte[8] };
        context.Cajas.Add(caja);
        await context.SaveChangesAsync();
        context.AperturasCaja.Add(new AperturaCaja { CajaId = caja.Id, UsuarioApertura = usuario, MontoInicial = 0m, RowVersion = new byte[8] });
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task ConPermisoDePactar_ElCotizadorOfreceLaMonedaDelPresupuesto()
    {
        var client = _factory.CreateAuthenticatedClient();

        var cotizador = await client.GetStringAsync("/Cotizacion");

        Assert.Contains("data-cotizacion-moneda-opcion", cotizador);
    }
}
