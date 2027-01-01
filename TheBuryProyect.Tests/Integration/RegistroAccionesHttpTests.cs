using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Tests.Infrastructure;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Pedido del propietario (2026-12-31): un usuario trabajó en el sistema y la auditoría solo mostró su salida. Solo tenía lo
/// que cada módulo registraba a mano; ahora <c>RegistroAccionesFilter</c> deja cada cambio que termina bien, a nombre de quien lo
/// hizo y cambia algo en la base, sin duplicar el evento propio del módulo; la entrada al sistema también queda; y la pestaña se lee en castellano.
/// </summary>
[Collection("HttpIntegration.3")]
public sealed class RegistroAccionesHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory;

    public RegistroAccionesHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        await _factory.SeedUserWithListaPrecioAdminAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>El último evento registrado: lo que se pide después se cuenta desde ahí.</summary>
    private async Task<int> UltimoEventoAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.SeguridadEventosAuditoria.AsNoTracking().Select(e => (int?)e.Id).MaxAsync() ?? 0;
    }

    private async Task<List<SeguridadEventoAuditoria>> EventosDesdeAsync(int ultimo)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.SeguridadEventosAuditoria.AsNoTracking().Where(e => e.Id > ultimo).ToListAsync();
    }

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var html = await (await client.GetAsync("/Identity/Account/Login")).Content.ReadAsStringAsync();
        var m = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(m.Success, "Sin token antiforgery.");
        return WebUtility.HtmlDecode(m.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string url, params (string, string)[] campos)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new FormUrlEncodedContent(campos.Select(c => new KeyValuePair<string, string>(c.Item1, c.Item2)))
        };
        req.Headers.Add("RequestVerificationToken", await TokenAsync(client));
        return await client.SendAsync(req);
    }

    private static string Codigo() => "RA" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    [Fact]
    public async Task UnCambioQueTerminaBien_QuedaEnLaAuditoriaANombreDeQuienLoHizo()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var codigo = Codigo();
        var desde = await UltimoEventoAsync();

        var resp = await PostAsync(client, "/Marca/CreateAjax", ("Codigo", codigo), ("Nombre", "Marca " + codigo), ("Activo", "true"));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Contains("\"success\":true", await resp.Content.ReadAsStringAsync());
        int idMarca;
        using (var scope = _factory.Services.CreateScope())
            idMarca = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Marcas.Where(m => m.Codigo == codigo).Select(m => m.Id).SingleAsync();

        var evento = Assert.Single(await EventosDesdeAsync(desde));
        Assert.Equal("Inventario", evento.Modulo);
        Assert.Equal("Crear", evento.Accion);
        Assert.Equal($"Marca {idMarca}", evento.Entidad);
        Assert.Equal("testuser", evento.UsuarioNombre);
        Assert.Equal(TestAuthHandler.UserId, evento.UsuarioId);
    }

    [Fact]
    public async Task UnCambioQueNoSeHizo_NoQuedaEnLaAuditoria()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var desde = await UltimoEventoAsync();

        // Validación: { success = false }.
        var invalido = await PostAsync(client, "/Marca/CreateAjax", ("Codigo", ""), ("Nombre", ""));
        Assert.Contains("\"success\":false", await invalido.Content.ReadAsStringAsync());
        // Inexistente: TempData["Error"] y vuelta al listado.
        var inexistente = await PostAsync(client, "/Marca/Delete/99999999");
        Assert.Equal(HttpStatusCode.Redirect, inexistente.StatusCode);
        // Sin token antiforgery: no llega a la acción.
        var sinToken = await client.PostAsync("/Marca/CreateAjax", new FormUrlEncodedContent(new Dictionary<string, string> { ["Codigo"] = Codigo(), ["Nombre"] = "x" }));
        Assert.Equal(HttpStatusCode.BadRequest, sinToken.StatusCode);

        Assert.Empty(await EventosDesdeAsync(desde));
    }

    [Fact]
    public async Task UnaPantallaQueDiceHechoSinCambiarNada_NoQuedaEnLaAuditoria()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var desde = await UltimoEventoAsync();

        // La pantalla responde «Venta eliminada exitosamente» aunque la venta no exista: no se escribió ninguna fila.
        var resp = await PostAsync(client, "/Venta/Delete/99999999");

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Empty(await EventosDesdeAsync(desde));
    }

    [Fact]
    public async Task SiElModuloYaRegistroSuEvento_NoSeAgregaOtro()
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.ListaPrecioAdminUserId);
        var codigo = Codigo();
        var desde = await UltimoEventoAsync();

        var alta = await PostAsync(client, "/ListaPrecio/Crear",
            ("Nombre", "Lista " + codigo), ("Codigo", codigo), ("Tipo", "Contado"), ("Orden", "3"), ("Activa", "true"),
            ("EsPredeterminada", "false"), ("ReglaRedondeo", ""));

        Assert.Equal(HttpStatusCode.Redirect, alta.StatusCode);
        var evento = Assert.Single(await EventosDesdeAsync(desde));
        Assert.Equal("crear-lista", evento.Accion);
    }

    /// <summary>
    /// B-6: guardar los límites por puntaje desde Clientes deja un solo evento, el de Configuración con el valor de antes y el de
    /// después. Antes el registro automático sumaba el suyo, porque el evento propio quedaba en otro módulo.
    /// </summary>
    [Fact]
    public async Task LimitesPorPuntaje_DesdeClientes_DejaUnSoloEvento()
    {
        var base_ = 1_000_000 + Random.Shared.Next(1, 900) * 1_000;
        var campos = Enumerable.Range(0, 6).SelectMany(p => new[]
        {
            ($"Items[{p}].Puntaje", p.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ($"Items[{p}].LimiteMonto", (base_ + p * 1_000).ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ($"Items[{p}].Activo", "true"),
        }).ToArray();

        using var client = _factory.CreateAuthenticatedClient();
        var desde = await UltimoEventoAsync();
        var resp = await PostAsync(client, "/Cliente/LimitesPorPuntajeGuardar", campos);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Contains("\"ok\":true", await resp.Content.ReadAsStringAsync());
        var evento = Assert.Single(await EventosDesdeAsync(desde));
        Assert.Equal("LimitesPorPuntajeCredito", evento.Accion);
        Assert.Equal("Configuración", TheBuryProject.Helpers.RotulosAuditoria.Modulo(evento.Modulo));
        Assert.Contains("Puntaje 0", evento.Detalle);
    }

    /// <summary>
    /// B-6 (R10): guardar Crédito personal cambiando dos secciones deja un evento por cada una, con el valor de antes y el de
    /// después. Antes solo quedaba el de las referencias: el módulo ya había dejado uno y el registro automático no agregaba el suyo.
    /// </summary>
    [Fact]
    public async Task CreditoPersonal_ConDosSeccionesCambiadas_DejaUnEventoPorCadaUna()
    {
        decimal tasaAntes;
        int referenciasAntes;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var medio = await db.ConfiguracionesPago.FirstOrDefaultAsync(c => c.TipoPago == TheBuryProject.Models.Enums.TipoPago.CreditoPersonal);
            if (medio == null)
            {
                medio = new ConfiguracionPago { TipoPago = TheBuryProject.Models.Enums.TipoPago.CreditoPersonal, Nombre = "Crédito personal" };
                db.ConfiguracionesPago.Add(medio);
            }
            medio.IsDeleted = false;
            medio.Activo = true;
            medio.TasaInteresMensualCreditoPersonal ??= 3m;
            await db.SaveChangesAsync();
            tasaAntes = medio.TasaInteresMensualCreditoPersonal.Value;
            var aptitud = scope.ServiceProvider.GetRequiredService<TheBuryProject.Services.Interfaces.IClienteAptitudService>();
            referenciasAntes = (await aptitud.GetReferenciasCreditoAsync()).ReferenciasVerificadasMinimas;
        }
        var tasaNueva = tasaAntes + 1.5m;
        var referenciasNuevas = referenciasAntes >= 5 ? referenciasAntes - 1 : referenciasAntes + 1;

        using var client = _factory.CreateAuthenticatedClient();
        var desde = await UltimoEventoAsync();
        var resp = await PostAsync(client, "/ConfiguracionPago/CreditoPersonal",
            ("DefaultsGlobales.TasaMensual", tasaNueva.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("DefaultsGlobales.GastosAdministrativos", "0"),
            ("DefaultsGlobales.MinCuotas", "1"),
            ("DefaultsGlobales.MaxCuotas", "12"),
            ("ReferenciasCredito.ReferenciasVerificadasMinimas", referenciasNuevas.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        var eventos = await EventosDesdeAsync(desde);
        var recargo = Assert.Single(eventos, e => e.Accion == "RecargoGeneralCreditoPersonal");
        Assert.Contains($"Recargo general: {tasaAntes.ToString("0.####", System.Globalization.CultureInfo.GetCultureInfo("es-AR"))} % → " +
                        $"{tasaNueva.ToString("0.####", System.Globalization.CultureInfo.GetCultureInfo("es-AR"))} %", recargo.Detalle);
        var referencias = Assert.Single(eventos, e => e.Accion == "ReferenciasMinimasCredito");
        Assert.Contains($"{referenciasAntes} -> {referenciasNuevas}", referencias.Detalle);
        Assert.All(eventos, e =>
        {
            Assert.Equal("Configuración", TheBuryProject.Helpers.RotulosAuditoria.Modulo(e.Modulo));
            Assert.Equal("testuser", e.UsuarioNombre);
        });
        // El registro automático no agrega el suyo: los del módulo ya dicen qué cambió.
        Assert.DoesNotContain(eventos, e => e.Accion == "Guardar crédito personal");
    }

    [Fact]
    public async Task LaEntradaAlSistema_QuedaANombreDeQuienEntro()
    {
        const string nombre = "usr-entrada-auditoria";
        const string clave = "Correcta-123!aA";
        string userId;
        using (var scope = _factory.Services.CreateScope())
        {
            var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = nombre, Email = "entrada@auditoria.test", Activo = true, EmailConfirmed = true };
            var r = await um.CreateAsync(user, clave);
            Assert.True(r.Succeeded, string.Join(";", r.Errors.Select(e => e.Description)));
            userId = user.Id;
        }

        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(TestAuthHandler.AnonimoHeader, "1");
        var desde = await UltimoEventoAsync();
        var resp = await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await TokenAsync(client),
            ["Input.UserName"] = nombre,
            ["Input.Password"] = clave,
        }));

        Assert.True(resp.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.OK, $"Login -> {(int)resp.StatusCode}");
        var evento = Assert.Single(await EventosDesdeAsync(desde), e => e.Accion == "Login");
        Assert.Equal(nombre, evento.UsuarioNombre);
        Assert.Equal(userId, evento.UsuarioId);
        Assert.Equal($"Usuario:{userId}", evento.Entidad);
    }

    [Fact]
    public async Task CambiarElTelefonoEnMiPerfil_QuedaEnLaAuditoria()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var html = await client.GetStringAsync("/Identity/Account/Manage");
        var token = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        var desde = await UltimoEventoAsync();

        var resp = await client.PostAsync("/Identity/Account/Manage", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Input.PhoneNumber"] = "011 4" + Random.Shared.Next(100, 999) + "-" + Random.Shared.Next(1000, 9999),
        }));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        var evento = Assert.Single(await EventosDesdeAsync(desde));
        Assert.Equal("EditarPerfil", evento.Accion);
        Assert.Equal($"Usuario:{TestAuthHandler.UserId}", evento.Entidad);
        Assert.Equal("testuser", evento.UsuarioNombre);
    }

    [Fact]
    public async Task LaPestanaAuditoria_MuestraQuienYQueEnCastellano()
    {
        string userId;
        using (var scope = _factory.Services.CreateScope())
        {
            var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = "usr-pestana-auditoria", Email = "pestana@auditoria.test", Activo = true };
            Assert.True((await um.CreateAsync(user, "Correcta-123!aA")).Succeeded);
            userId = user.Id;

            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.SeguridadEventosAuditoria.AddRange(
                new SeguridadEventoAuditoria { UsuarioNombre = "Sistema", UsuarioId = "system", Modulo = "Seguridad", Accion = "LoginFallido", Entidad = $"Usuario:{userId}", Detalle = "Credenciales inválidas" },
                new SeguridadEventoAuditoria { UsuarioNombre = "Sistema", UsuarioId = "system", Modulo = "calidaddatos", Accion = "correct", Entidad = "Cliente", Detalle = "Planilla 11 aplicada" },
                new SeguridadEventoAuditoria { UsuarioNombre = "usr-pestana-auditoria", UsuarioId = userId, Modulo = "Seguridad", Accion = "Logout", Entidad = $"Usuario:{userId}" });
            await db.SaveChangesAsync();
        }

        using var client = _factory.CreateAuthenticatedClient();
        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/Seguridad?tab=auditoria"));

        Assert.Contains("Contraseña incorrecta", html);
        Assert.Contains("Sin sesión", html);
        Assert.Contains("Automático", html);
        Assert.Contains("Corregir datos", html);
        Assert.Contains("Calidad de datos", html);
        Assert.Contains("Salir del sistema", html);
        Assert.Contains("Usuario «usr-pestana-auditoria»", html);
        Assert.DoesNotContain($"Usuario:{userId}", html);
        Assert.DoesNotContain(">LoginFallido<", html);
        Assert.DoesNotContain(">calidaddatos<", html);
    }
}
