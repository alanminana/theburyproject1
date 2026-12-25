using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>DEF-22 / DEF-18 — bajas pedidas directo al endpoint: la baja de usuario no se reescribe y un crédito con pagos no se elimina.</summary>
[Collection("HttpIntegration.2")]
public class BajasRepetidasHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static int _contador = 98000;
    private readonly CustomWebApplicationFactory _factory;

    public BajasRepetidasHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public Task InitializeAsync() => _factory.SeedTestUserAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<(HttpStatusCode Status, string Html)> PostAsync(string ruta, Dictionary<string, string> campos)
    {
        var client = _factory.CreateAuthenticatedClient();
        var login = await client.GetAsync("/Identity/Account/Login");
        var token = Regex.Match(await login.Content.ReadAsStringAsync(), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        var resp = await client.PostAsync(ruta, new FormUrlEncodedContent(campos));
        return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
    }

    private async Task<ApplicationUser> UsuarioAsync(string id)
    {
        using var scope = _factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(id))!;
    }

    private async Task<string> CrearUsuarioAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = $"qa_baja_{Interlocked.Increment(ref _contador)}";
        var user = new ApplicationUser { UserName = nombre, Email = nombre + "@qa.test", Activo = true };
        Assert.True((await usuarios.CreateAsync(user, "Abcdef1")).Succeeded);
        return user.Id;
    }

    [Fact]
    public async Task BajaRepetidaDeUsuario_ConservaFechaAutorMotivoYSello()
    {
        var id = await CrearUsuarioAsync();
        await PostAsync($"/Usuarios/Delete/{id}", new() { ["id"] = id, ["motivo"] = "Motivo original" });
        var primera = await UsuarioAsync(id);
        Assert.False(primera.Activo);
        Assert.NotNull(primera.FechaDesactivacion);
        Assert.Equal("Motivo original", primera.MotivoDesactivacion);

        await PostAsync($"/Usuarios/Delete/{id}", new() { ["id"] = id, ["motivo"] = "Otro motivo" });
        await PostAsync($"/Usuarios/Delete/{id}", new() { ["id"] = id });

        var despues = await UsuarioAsync(id);
        Assert.Equal(primera.FechaDesactivacion, despues.FechaDesactivacion);
        Assert.Equal(primera.DesactivadoPor, despues.DesactivadoPor);
        Assert.Equal("Motivo original", despues.MotivoDesactivacion);
        Assert.Equal(primera.SecurityStamp, despues.SecurityStamp);
        Assert.Equal(primera.ConcurrencyStamp, despues.ConcurrencyStamp);
    }

    // DEF-006: la baja de créditos se retiró (ninguna pantalla la enlazaba). La ruta ya no existe: ni la pantalla ni el POST
    // directo, que antes rechazaba la baja de un crédito con pagos, pueden tocar un crédito.
    [Fact]
    public async Task BajaDeCredito_LaRutaFueRetirada_NoExisteNiModificaNada()
    {
        int creditoId;
        using (var scope = _factory.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var sufijo = Interlocked.Increment(ref _contador).ToString();
            var cliente = new Cliente
            {
                TipoDocumento = "DNI", NumeroDocumento = "77" + sufijo, Nombre = "Baja", Apellido = "QA" + sufijo,
                Telefono = "0", Domicilio = "QA"
            };
            var credito = new Credito
            {
                Cliente = cliente, Numero = "CRB" + sufijo, Estado = EstadoCredito.Solicitado,
                MontoSolicitado = 900m, SaldoPendiente = 600m, CantidadCuotas = 1, FechaSolicitud = DateTime.UtcNow
            };
            credito.Cuotas.Add(new Cuota
            {
                NumeroCuota = 1, MontoCapital = 900m, MontoTotal = 900m, MontoPagado = 300m,
                Estado = EstadoCuota.Parcial, FechaVencimiento = DateTime.UtcNow.AddMonths(1)
            });
            ctx.Creditos.Add(credito);
            await ctx.SaveChangesAsync();
            creditoId = credito.Id;
        }

        var (estadoPost, _) = await PostAsync($"/Credito/Delete/{creditoId}", new() { ["id"] = creditoId.ToString() });
        Assert.Equal(HttpStatusCode.NotFound, estadoPost);

        using var check = _factory.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<AppDbContext>();
        var despues = await db.Creditos.AsNoTracking().Include(c => c.Cuotas).FirstAsync(c => c.Id == creditoId);
        Assert.False(despues.IsDeleted);
        Assert.Equal(600m, despues.SaldoPendiente);
        var cuota = Assert.Single(despues.Cuotas);
        Assert.False(cuota.IsDeleted);
        Assert.Equal((EstadoCuota.Parcial, 300m), (cuota.Estado, cuota.MontoPagado));

        var client = _factory.CreateAuthenticatedClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Credito/Delete/{creditoId}")).StatusCode);
    }
}
