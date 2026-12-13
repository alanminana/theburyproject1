using System.Net;
using System.Net.Http.Json;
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
/// «Resolver» un ticket exige tickets.resolve y una resolución escrita. En el cambio masivo (/Ticket/CambiarEstado) el permiso se decide dentro
/// del handler, según el estado destino: la matriz de permisos por atributo no lo ve y hace falta esta prueba. Roles reales del sembrador:
/// Vendedor tiene changestatus y no resolve; Administrador tiene los dos.
/// </summary>
[Collection("HttpIntegration.4")]
public class TicketResolverPermisoHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private string _vendedor = null!;
    private string _administrador = null!;
    private int _ticketId;

    public async Task InitializeAsync()
    {
        await factory.SeedTestUserAsync();
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await RolesPermisosSeeder.SeedAsync(ctx, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
        _vendedor = await CrearUsuarioAsync(scope, Roles.Vendedor);
        _administrador = await CrearUsuarioAsync(scope, Roles.Administrador);
        var ticket = new Ticket { Titulo = "Resolver", Descripcion = "Permiso", Tipo = TipoTicket.ErrorFuncional, Estado = EstadoTicket.EnCurso };
        ctx.Tickets.Add(ticket);
        await ctx.SaveChangesAsync();
        _ticketId = ticket.Id;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CambioMasivo_AResuelto_SinResolve_NoCambiaNada_PeroSiPuedeCancelar()
    {
        using var vendedor = factory.CreateClientWithUserId(_vendedor);

        await CambiarEstadoMasivoAsync(vendedor, EstadoTicket.Resuelto, "Listo");
        Assert.Equal((EstadoTicket.EnCurso, null), await FotoAsync());

        await CambiarEstadoMasivoAsync(vendedor, EstadoTicket.Cancelado, null);
        Assert.Equal((EstadoTicket.Cancelado, null), await FotoAsync());
    }

    [Fact]
    public async Task CambioMasivo_AResuelto_ConResolve_ExigeLaResolucionYLaGuarda()
    {
        using var administrador = factory.CreateClientWithUserId(_administrador);

        await CambiarEstadoMasivoAsync(administrador, EstadoTicket.Resuelto, " ");
        Assert.Equal((EstadoTicket.EnCurso, null), await FotoAsync());

        await CambiarEstadoMasivoAsync(administrador, EstadoTicket.Resuelto, "Se corrigió");
        Assert.Equal((EstadoTicket.Resuelto, "Se corrigió"), await FotoAsync());
    }

    [Fact]
    public async Task Api_Resolucion_SinResolve_EsDenegada()
    {
        using var vendedor = factory.CreateClientWithUserId(_vendedor);

        var respuesta = await vendedor.PatchAsJsonAsync($"/api/tickets/{_ticketId}/resolucion", new { resolucion = "Listo" });

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal((EstadoTicket.EnCurso, null), await FotoAsync());
    }

    [Fact]
    public async Task Api_Estado_AResuelto_SinResolve_NoResuelveElTicket()
    {
        using var vendedor = factory.CreateClientWithUserId(_vendedor);

        var respuesta = await vendedor.PatchAsJsonAsync($"/api/tickets/{_ticketId}/estado", new { nuevoEstado = (int)EstadoTicket.Resuelto });

        Assert.Equal((EstadoTicket.EnCurso, null), await FotoAsync());
        Assert.False(respuesta.IsSuccessStatusCode, $"Respondió {(int)respuesta.StatusCode}.");
    }

    private async Task CambiarEstadoMasivoAsync(HttpClient client, EstadoTicket estado, string? descripcion)
    {
        var login = await (await client.GetAsync("/Identity/Account/Login")).Content.ReadAsStringAsync();
        var token = WebUtility.HtmlDecode(Regex.Match(login, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        var respuesta = await client.PostAsync("/Ticket/CambiarEstado", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token, ["TicketIds"] = _ticketId.ToString(), ["NuevoEstado"] = estado.ToString(),
            ["Descripcion"] = descripcion ?? ""
        }));
        Assert.True(respuesta.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.OK, $"Respondió {(int)respuesta.StatusCode}.");
    }

    private async Task<(EstadoTicket, string?)> FotoAsync()
    {
        using var scope = factory.Services.CreateScope();
        var t = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Tickets.AsNoTracking().SingleAsync(x => x.Id == _ticketId);
        return (t.Estado, t.Resolucion);
    }

    private static async Task<string> CrearUsuarioAsync(IServiceScope scope, string rol)
    {
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = $"tk_{rol}_{Guid.NewGuid():N}"[..24].ToLowerInvariant();
        var usuario = new ApplicationUser { UserName = nombre, Email = $"{nombre}@example.invalid", EmailConfirmed = true, Activo = true };
        Assert.True((await um.CreateAsync(usuario, "Test123!")).Succeeded);
        Assert.True((await um.AddToRoleAsync(usuario, rol)).Succeeded);
        return usuario.Id;
    }
}
