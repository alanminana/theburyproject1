using System.Net;
using System.Text;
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
/// Ningún rol sembrado deja un ticket Resuelto sin tickets.resolve, por ninguna vía: ni cambiando el estado (número, texto, mayúsculas, valor
/// fuera del enum) ni mandando los campos de resolución en los demás endpoints que escriben el ticket. Con el permiso, se resuelve solo
/// registrando la resolución.
/// </summary>
[Collection("HttpIntegration.4")]
public class TicketMatrizPorRolHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    // Formas de pedir «Resuelto» en el cuerpo JSON; las que no convierten responden 400.
    private static readonly string[] CuerposResuelto =
    [
        "{\"nuevoEstado\":2}", "{\"NUEVOESTADO\":2}", "{\"nuevoEstado\":\"2\"}", "{\"nuevoEstado\":\"Resuelto\"}", "{\"nuevoEstado\":\"RESUELTO\"}",
        "{\"nuevoEstado\":1,\"nuevoEstado\":2}", "{\"nuevoEstado\":2,\"resolucion\":\"Colada\",\"resueltoPor\":\"otro\"}",
        "{\"nuevoEstado\":99}", "{\"nuevoEstado\":-1}", "{\"nuevoEstado\":null}", "{}"
    ];

    private static readonly string[] EstadosFormulario = ["2", "Resuelto", "RESUELTO", " resuelto ", "99", "-1", ""];

    public static TheoryData<string> TodosLosRoles()
    {
        var datos = new TheoryData<string>();
        foreach (var rol in Roles.GetAllRoles()) datos.Add(rol);
        return datos;
    }

    private static bool Resuelve(string rol) => rol is Roles.SuperAdmin or Roles.Administrador;

    public async Task InitializeAsync()
    {
        await factory.SeedTestUserAsync();
        using var scope = factory.Services.CreateScope();
        await RolesPermisosSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [MemberData(nameof(TodosLosRoles))]
    public async Task Api_CambiarEstado_NuncaResuelve(string rol)
    {
        using var client = await ClienteAsync(rol);

        foreach (var cuerpo in CuerposResuelto)
        {
            var id = await CrearTicketAsync();
            var respuesta = await client.SendAsync(Json(HttpMethod.Patch, $"/api/tickets/{id}/estado", cuerpo));

            Assert.True((int)respuesta.StatusCode is >= 400 and < 500, $"{rol} {cuerpo}: respondió {(int)respuesta.StatusCode}.");
            Assert.Equal((EstadoTicket.EnCurso, null, null, null), await FotoAsync(id));
        }

        // La prohibición es solo para «Resuelto»: el resto de las transiciones sigue igual.
        var otro = await CrearTicketAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(Json(HttpMethod.Patch, $"/api/tickets/{otro}/estado", "{\"nuevoEstado\":3}"))).StatusCode);
        Assert.Equal(EstadoTicket.Cancelado, (await FotoAsync(otro)).Estado);
    }

    [Theory]
    [MemberData(nameof(TodosLosRoles))]
    public async Task Api_Resolucion_SoloConResolve_YConTextoObligatorio(string rol)
    {
        using var client = await ClienteAsync(rol);
        var id = await CrearTicketAsync();

        var vacia = await client.SendAsync(Json(HttpMethod.Patch, $"/api/tickets/{id}/resolucion", "{\"resolucion\":\"  \"}"));
        Assert.False(vacia.IsSuccessStatusCode);
        Assert.Equal((EstadoTicket.EnCurso, null, null, null), await FotoAsync(id));

        var respuesta = await client.SendAsync(Json(HttpMethod.Patch, $"/api/tickets/{id}/resolucion", "{\"resolucion\":\"Listo\"}"));
        var foto = await FotoAsync(id);
        if (Resuelve(rol))
        {
            Assert.Equal(HttpStatusCode.NoContent, respuesta.StatusCode);
            Assert.Equal((EstadoTicket.Resuelto, "Listo"), (foto.Estado, foto.Resolucion));
            Assert.NotNull(foto.ResueltoPor);
            Assert.NotNull(foto.Fecha);
        }
        else
        {
            Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
            Assert.Equal((EstadoTicket.EnCurso, null, null, null), foto);
        }
    }

    [Theory]
    [MemberData(nameof(TodosLosRoles))]
    public async Task Api_OtrosEndpoints_IgnoranLosCamposDeResolucion(string rol)
    {
        using var client = await ClienteAsync(rol);
        const string colados = "\"estado\":2,\"nuevoEstado\":2,\"resolucion\":\"Colada\",\"resueltoPor\":\"otro\",\"fechaResolucion\":\"2026-01-01T00:00:00\"";

        var id = await CrearTicketAsync();
        var editado = await client.SendAsync(Json(HttpMethod.Put, $"/api/tickets/{id}",
            "{\"titulo\":\"Editado\",\"descripcion\":\"Nueva\",\"tipo\":1," + colados + "}"));
        Assert.Equal(HttpStatusCode.NoContent, editado.StatusCode);
        Assert.Equal((EstadoTicket.EnCurso, null, null, null), await FotoAsync(id));

        var item = await client.SendAsync(Json(HttpMethod.Post, $"/api/tickets/{id}/checklist", "{\"descripcion\":\"Paso\",\"orden\":0," + colados + "}"));
        Assert.Equal(HttpStatusCode.OK, item.StatusCode);
        Assert.Equal((EstadoTicket.EnCurso, null, null, null), await FotoAsync(id));

        var titulo = $"alta_{Guid.NewGuid():N}";
        var alta = await client.SendAsync(Json(HttpMethod.Post, "/api/tickets",
            "{\"titulo\":\"" + titulo + "\",\"descripcion\":\"Alta\",\"tipo\":1," + colados + "}"));
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        Assert.Equal((EstadoTicket.Pendiente, null, null, null), await FotoAsync(await IdPorTituloAsync(titulo)));
    }

    [Theory]
    [MemberData(nameof(TodosLosRoles))]
    public async Task Mvc_CambiarEstado_AResuelto_SoloConResolve_IndividualYMasivo(string rol)
    {
        using var client = await ClienteAsync(rol);
        var token = await TokenAsync(client);

        foreach (var estado in EstadosFormulario)
        {
            foreach (var cantidad in new[] { 1, 2 })
            {
                var ids = new List<int>();
                for (var i = 0; i < cantidad; i++) ids.Add(await CrearTicketAsync());

                var respuesta = await client.PostAsync("/Ticket/CambiarEstado", new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["__RequestVerificationToken"] = token, ["TicketIds"] = string.Join(",", ids), ["NuevoEstado"] = estado, ["Descripcion"] = "Por lote"
                }));
                Assert.True((int)respuesta.StatusCode < 500, $"{rol} «{estado}»: respondió {(int)respuesta.StatusCode}.");

                var esperaResuelto = Resuelve(rol) && estado.Trim().Equals("resuelto", StringComparison.OrdinalIgnoreCase) || Resuelve(rol) && estado == "2";
                foreach (var id in ids)
                {
                    var foto = await FotoAsync(id);
                    Assert.Equal(esperaResuelto ? (EstadoTicket.Resuelto, "Por lote") : (EstadoTicket.EnCurso, (string?)null), (foto.Estado, foto.Resolucion));
                }
            }
        }
    }

    private static HttpRequestMessage Json(HttpMethod metodo, string url, string cuerpo) =>
        new(metodo, url) { Content = new StringContent(cuerpo, Encoding.UTF8, "application/json") };

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var login = await (await client.GetAsync("/Identity/Account/Login")).Content.ReadAsStringAsync();
        return WebUtility.HtmlDecode(Regex.Match(login, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    }

    private async Task<HttpClient> ClienteAsync(string rol)
    {
        using var scope = factory.Services.CreateScope();
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = $"tm_{rol}_{Guid.NewGuid():N}"[..28].ToLowerInvariant();
        var usuario = new ApplicationUser { UserName = nombre, Email = $"{nombre}@example.invalid", EmailConfirmed = true, Activo = true };
        Assert.True((await um.CreateAsync(usuario, "Test123!")).Succeeded);
        Assert.True((await um.AddToRoleAsync(usuario, rol)).Succeeded);
        return factory.CreateClientWithUserId(usuario.Id);
    }

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = factory.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<int> CrearTicketAsync() => ConContextoAsync(async ctx =>
    {
        var ticket = new Ticket { Titulo = "Matriz", Descripcion = "Roles", Tipo = TipoTicket.ErrorFuncional, Estado = EstadoTicket.EnCurso };
        ctx.Tickets.Add(ticket);
        await ctx.SaveChangesAsync();
        return ticket.Id;
    });

    private Task<int> IdPorTituloAsync(string titulo) => ConContextoAsync(ctx => ctx.Tickets.Where(t => t.Titulo == titulo).Select(t => t.Id).SingleAsync());

    private Task<(EstadoTicket Estado, string? Resolucion, string? ResueltoPor, DateTime? Fecha)> FotoAsync(int id) => ConContextoAsync(async ctx =>
    {
        var t = await ctx.Tickets.AsNoTracking().SingleAsync(x => x.Id == id);
        return (t.Estado, t.Resolucion, t.ResueltoPor, t.FechaResolucion);
    });
}
