using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Configuración → Crédito personal por el pipeline HTTP real (D8 de la reevaluación de Configuración):
/// «Guardar cambios» guarda la página entera o nada (DF-4), y «Agregar un plan» y «Agregar un perfil» guardan solo lo suyo,
/// aunque otra sección tenga algo que el servidor rechazaría (U-R13).
/// </summary>
[Collection("HttpIntegration.4")]
public class CreditoPersonalGuardadoHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly string _sfx = Guid.NewGuid().ToString("N")[..6];

    public CreditoPersonalGuardadoHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync() => await _factory.SeedTestUserAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Guardar_ConUnPasoRechazadoAlFinal_NoDejaGuardadoNingunoDeLosAnteriores()
    {
        await SembrarRecargoGeneralAsync(5m);
        using var client = Cliente();

        // Un plan que ya no existe (la pantalla quedó abierta mientras lo quitaban): el controlador lo deja pasar, el guardado
        // de los planes lo crea de nuevo y el de sus cuotas sin recargo lo rechaza. Antes quedaban guardados el recargo general
        // (9 %) y el plan, aunque la pantalla dijera «No se guardaron los cambios».
        var campos = await CamposAsync(client);
        campos.Add(new("DefaultsGlobales.TasaMensual", "9"));
        campos.Add(new("DefaultsGlobales.GastosAdministrativos", "0"));
        campos.Add(new("DefaultsGlobales.MinCuotas", "1"));
        campos.Add(new("DefaultsGlobales.MaxCuotas", "12"));
        campos.Add(new("CuotasCreditoPersonal[0].Id", "987654"));
        campos.Add(new("CuotasCreditoPersonal[0].CantidadCuotas", "47"));
        campos.Add(new("CuotasCreditoPersonal[0].TasaMensual", "2"));
        campos.Add(new("CuotasCreditoPersonal[0].Activo", "true"));
        campos.Add(new("CuotasCreditoPersonal[0].Orden", "47"));

        using var resp = await client.PostAsync("/ConfiguracionPago/CreditoPersonal", new FormUrlEncodedContent(campos));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Contains("El plan de crédito personal elegido no existe", WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync()));
        Assert.Equal(5m, await LeerRecargoGeneralAsync());
        Assert.Null(await LeerPlanAsync(47));
    }

    [Fact]
    public async Task AgregarPlan_GuardaSoloElPlan_AunqueLosCuposGuardadosNoSeanValidos()
    {
        await SembrarRecargoGeneralAsync(5m);
        await SembrarCuposDesparejosAsync();
        using var client = Cliente();

        var campos = await CamposAsync(client);
        campos.Add(new("nuevaCuotaCantidad", "37"));
        campos.Add(new("nuevaCuotaTasaMensual", "3"));
        campos.Add(new("nuevaCuotaActivo", "true"));
        using var resp = await client.PostAsync("/ConfiguracionPago/AgregarPlanCreditoPersonal", new FormUrlEncodedContent(campos));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.EndsWith("#s2", resp.Headers.Location!.ToString());
        var plan = await LeerPlanAsync(37);
        Assert.NotNull(plan);
        Assert.Equal(3m, plan!.TasaMensual);
        Assert.True(plan.Activo);
        Assert.Equal(5m, await LeerRecargoGeneralAsync());
    }

    [Fact]
    public async Task AgregarPlan_ConUnaCantidadQueYaTienePlan_SeRechazaYNoCambiaElPlanGuardado()
    {
        await SembrarPlanAsync(41, 3m);
        using var client = Cliente();

        var campos = await CamposAsync(client);
        campos.Add(new("nuevaCuotaCantidad", "41"));
        campos.Add(new("nuevaCuotaTasaMensual", "9"));
        using var resp = await client.PostAsync("/ConfiguracionPago/AgregarPlanCreditoPersonal", new FormUrlEncodedContent(campos));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var html = WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
        Assert.Contains("Ya hay un plan de 41 cuotas", html);
        // La ventana vuelve abierta con lo escrito; la página no queda marcada como rechazada.
        Assert.Matches("<dialog id=\"m-cuota\"[^>]*data-dialogo-al-cargar", html);
        Assert.Matches("id=\"nuevaCuotaTasaMensual\"[^>]*value=\"9\"", html);
        Assert.Contains("data-cfg-rechazado=\"no\"", html);
        Assert.Equal(3m, (await LeerPlanAsync(41))!.TasaMensual);
    }

    [Fact]
    public async Task AgregarPlan_ConElMedioEliminado_SeRechaza()
    {
        await SembrarRecargoGeneralAsync(5m);
        await MarcarMedioEliminadoAsync(true);
        try
        {
            using var client = Cliente();
            var campos = await CamposAsync(client);
            campos.Add(new("nuevaCuotaCantidad", "43"));
            using var resp = await client.PostAsync("/ConfiguracionPago/AgregarPlanCreditoPersonal", new FormUrlEncodedContent(campos));

            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            Assert.Contains("El medio de pago Crédito personal está eliminado", WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync()));
            Assert.Null(await LeerPlanAsync(43));
        }
        finally
        {
            await MarcarMedioEliminadoAsync(false);
        }
    }

    [Fact]
    public async Task AgregarPerfil_GuardaSoloElPerfil_YRechazaUnNombreRepetido()
    {
        await SembrarRecargoGeneralAsync(5m);
        using var client = Cliente();
        var nombre = $"Perfil {_sfx}";

        var campos = await CamposAsync(client);
        campos.Add(new("nuevoPerfilNombre", nombre));
        campos.Add(new("nuevoPerfilMinCuotas", "2"));
        campos.Add(new("nuevoPerfilMaxCuotas", "6"));
        campos.Add(new("nuevoPerfilActivo", "true"));
        using (var resp = await client.PostAsync("/ConfiguracionPago/AgregarPerfilCreditoPersonal", new FormUrlEncodedContent(campos)))
        {
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
            Assert.EndsWith("#s4", resp.Headers.Location!.ToString());
        }

        var repetido = await CamposAsync(client);
        repetido.Add(new("nuevoPerfilNombre", nombre.ToUpperInvariant()));
        repetido.Add(new("nuevoPerfilMinCuotas", "1"));
        repetido.Add(new("nuevoPerfilMaxCuotas", "24"));
        using (var resp = await client.PostAsync("/ConfiguracionPago/AgregarPerfilCreditoPersonal", new FormUrlEncodedContent(repetido)))
        {
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            Assert.Contains($"Ya hay un perfil «{nombre.ToUpperInvariant()}»", WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync()));
        }

        using var scope = _factory.Services.CreateScope();
        var perfiles = await scope.ServiceProvider.GetRequiredService<AppDbContext>().PerfilesCredito.AsNoTracking()
            .Where(p => p.Nombre.ToUpper() == nombre.ToUpper()).ToListAsync();
        var perfil = Assert.Single(perfiles);
        Assert.Equal((2, 6), (perfil.MinCuotas, perfil.MaxCuotas));
        Assert.Equal(5m, await LeerRecargoGeneralAsync());
    }

    [Fact]
    public async Task Guardar_NoLeeLosCamposDeLasVentanasDeAlta_NiPisaUnPerfilConElMismoNombre()
    {
        await SembrarRecargoGeneralAsync(5m);
        using var client = Cliente();
        var nombre = $"Perfil {_sfx}";
        var alta = await CamposAsync(client);
        alta.Add(new("nuevoPerfilNombre", nombre));
        alta.Add(new("nuevoPerfilMinCuotas", "2"));
        alta.Add(new("nuevoPerfilMaxCuotas", "6"));
        alta.Add(new("nuevoPerfilActivo", "true"));
        using (var resp = await client.PostAsync("/ConfiguracionPago/AgregarPerfilCreditoPersonal", new FormUrlEncodedContent(alta)))
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);

        // Las ventanas de alta están dentro del formulario de la página: lo que quedó escrito en ellas (un alta rechazada que
        // «Descartar» devolvió) viaja con «Guardar cambios». Se guarda la página y nada de eso.
        var campos = await CamposAsync(client);
        campos.Add(new("DefaultsGlobales.TasaMensual", "6"));
        campos.Add(new("DefaultsGlobales.GastosAdministrativos", "0"));
        campos.Add(new("DefaultsGlobales.MinCuotas", "1"));
        campos.Add(new("DefaultsGlobales.MaxCuotas", "12"));
        campos.Add(new("nuevoPerfilNombre", nombre));
        campos.Add(new("nuevoPerfilMinCuotas", "9"));
        campos.Add(new("nuevoPerfilMaxCuotas", "12"));
        campos.Add(new("nuevaCuotaCantidad", "46"));
        campos.Add(new("nuevaCuotaTasaMensual", "3"));
        using (var resp = await client.PostAsync("/ConfiguracionPago/CreditoPersonal", new FormUrlEncodedContent(campos)))
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);

        Assert.Equal(6m, await LeerRecargoGeneralAsync());
        Assert.Null(await LeerPlanAsync(46));
        using var scope = _factory.Services.CreateScope();
        var perfil = await scope.ServiceProvider.GetRequiredService<AppDbContext>().PerfilesCredito.AsNoTracking()
            .SingleAsync(p => p.Nombre == nombre);
        Assert.Equal((2, 6), (perfil.MinCuotas, perfil.MaxCuotas));
    }

    private HttpClient Cliente() => _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<List<KeyValuePair<string, string>>> CamposAsync(HttpClient client)
    {
        var html = await (await client.GetAsync("/Identity/Account/Login")).Content.ReadAsStringAsync();
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success, "Sin token antiforgery.");
        return [new("__RequestVerificationToken", WebUtility.HtmlDecode(token.Groups[1].Value))];
    }

    private async Task SembrarRecargoGeneralAsync(decimal tasa)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var medio = await context.ConfiguracionesPago.FirstOrDefaultAsync(c => c.TipoPago == TipoPago.CreditoPersonal);
        if (medio == null)
        {
            medio = new ConfiguracionPago { TipoPago = TipoPago.CreditoPersonal, Nombre = "CreditoPersonal", Activo = true, CreatedAt = DateTime.UtcNow };
            context.ConfiguracionesPago.Add(medio);
        }
        medio.TasaInteresMensualCreditoPersonal = tasa;
        await context.SaveChangesAsync();
    }

    private async Task<decimal?> LeerRecargoGeneralAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().ConfiguracionesPago.AsNoTracking()
            .Where(c => c.TipoPago == TipoPago.CreditoPersonal)
            .Select(c => c.TasaInteresMensualCreditoPersonal)
            .SingleAsync();
    }

    private async Task MarcarMedioEliminadoAsync(bool eliminado)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var medio = await context.ConfiguracionesPago.SingleAsync(c => c.TipoPago == TipoPago.CreditoPersonal);
        medio.IsDeleted = eliminado;
        await context.SaveChangesAsync();
    }

    // Los cupos bajan del puntaje 0 al 1: el guardado de la página entera los rechaza.
    private Task SembrarCuposDesparejosAsync() => SembrarCuposAsync(p => p == 0 ? 500_000m : 100_000m);

    private async Task SembrarCuposAsync(Func<int, decimal> limite)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var existentes = await context.PuntajesCreditoLimite.ToListAsync();
        for (var p = 0; p <= 5; p++)
        {
            var fila = existentes.FirstOrDefault(x => x.Puntaje == p);
            if (fila == null)
                context.PuntajesCreditoLimite.Add(new PuntajeCreditoLimite { Puntaje = p, LimiteMonto = limite(p), Activo = true, FechaActualizacion = DateTime.UtcNow, UsuarioActualizacion = "seed" });
            else
            {
                fila.LimiteMonto = limite(p);
                fila.Activo = true;
            }
        }
        await context.SaveChangesAsync();
    }

    private async Task SembrarPlanAsync(int cuotas, decimal tasa)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.ConfiguracionCreditoPersonalCuotas.Add(new ConfiguracionCreditoPersonalCuota
        {
            CantidadCuotas = cuotas, TasaMensual = tasa, Activo = true, Orden = cuotas,
            FechaActualizacion = DateTime.UtcNow, UsuarioActualizacion = "seed"
        });
        await context.SaveChangesAsync();
    }

    private async Task<ConfiguracionCreditoPersonalCuota?> LeerPlanAsync(int cuotas)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().ConfiguracionCreditoPersonalCuotas.AsNoTracking()
            .SingleOrDefaultAsync(c => c.CantidadCuotas == cuotas);
    }
}
