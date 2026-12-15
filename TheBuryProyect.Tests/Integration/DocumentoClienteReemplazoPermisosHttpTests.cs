using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// A6, decisión del propietario (C-1, 2026-12-15): reemplazar un documento de cliente da de baja el anterior, igual que Eliminar, así que exige
/// clientes.uploaddocs y clientes.deletedocs. Lo controla el servidor (pantalla y envío) y la interfaz solo ofrece «Reemplazar» con los dos.
/// Los permisos se asignan a roles propios: ninguna regla depende del nombre del rol. El documento anterior queda en la base, dado de baja y
/// con quién y cuándo lo reemplazó.
/// </summary>
[Collection("HttpIntegration.3")]
public class DocumentoClienteReemplazoPermisosHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static readonly byte[] Pdf = "%PDF-1.4\n% reemplazo sintetico\n%%EOF\n"u8.ToArray();
    private static int _dni = 37_300_000;

    private const string Ver = "clientes.view";
    private const string VerDocs = "clientes.viewdocs";
    private const string Subir = "clientes.uploaddocs";
    private const string Eliminar = "clientes.deletedocs";

    public async Task InitializeAsync()
    {
        await factory.SeedTestUserAsync();
        using var scope = factory.Services.CreateScope();
        await RolesPermisosSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task SubirSinEliminar_NoPuedeReemplazar_YElDocumentoAnteriorQuedaIntacto()
    {
        var (clienteId, anteriorId) = await ClienteConDocumentoAsync();
        var (client, _) = await ClienteConPermisosAsync(Ver, VerDocs, Subir);
        var token = await TokenAsync(client);

        Assert.True(Denegado(await client.GetAsync($"/DocumentoCliente/Upload?clienteId={clienteId}&replaceId={anteriorId}")));
        Assert.True(Denegado(await ReemplazarAsync(client, token, clienteId, anteriorId)));

        Assert.False((await DocumentoAsync(anteriorId)).IsDeleted);
        Assert.Equal(1, await CantidadAsync(clienteId));
    }

    [Fact]
    public async Task EliminarSinSubir_NoPuedeReemplazar()
    {
        var (clienteId, anteriorId) = await ClienteConDocumentoAsync();
        var (client, _) = await ClienteConPermisosAsync(Ver, VerDocs, Eliminar);
        var token = await TokenAsync(client);

        Assert.True(Denegado(await client.GetAsync($"/DocumentoCliente/Upload?clienteId={clienteId}&replaceId={anteriorId}")));
        Assert.True(Denegado(await ReemplazarAsync(client, token, clienteId, anteriorId)));

        Assert.False((await DocumentoAsync(anteriorId)).IsDeleted);
        Assert.Equal(1, await CantidadAsync(clienteId));
    }

    [Fact]
    public async Task SubirYEliminar_Reemplaza_YElAnteriorQuedaDadoDeBajaConQuienYCuando()
    {
        var (clienteId, anteriorId) = await ClienteConDocumentoAsync();
        var (client, _) = await ClienteConPermisosAsync(Ver, VerDocs, Subir, Eliminar);
        var token = await TokenAsync(client);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/DocumentoCliente/Upload?clienteId={clienteId}&replaceId={anteriorId}")).StatusCode);
        var respuesta = await ReemplazarAsync(client, token, clienteId, anteriorId);
        Assert.False(Denegado(respuesta), $"HTTP {(int)respuesta.StatusCode}");

        // El anterior no se borra de la base: queda dado de baja, con el usuario autenticado y la fecha del reemplazo
        // (el arnés autentica siempre con el nombre «testuser»; el rol y los permisos son los del usuario creado).
        var anterior = await DocumentoAsync(anteriorId);
        Assert.True(anterior.IsDeleted);
        Assert.Equal("testuser", anterior.UpdatedBy);
        Assert.NotNull(anterior.UpdatedAt);
        Assert.Equal(2, await CantidadAsync(clienteId));
        Assert.Equal(1, await CantidadAsync(clienteId, soloVigentes: true));
    }

    [Fact]
    public async Task SubirSinEliminar_SigueSubiendoDocumentosNuevos()
    {
        var clienteId = await CrearClienteAsync();
        var (client, _) = await ClienteConPermisosAsync(Ver, VerDocs, Subir);
        var token = await TokenAsync(client);

        var respuesta = await SubirAsync(client, token, clienteId, TipoDocumentoCliente.DNI, reemplazarId: null);

        Assert.False(Denegado(respuesta), $"HTTP {(int)respuesta.StatusCode}");
        Assert.Equal(1, await CantidadAsync(clienteId, soloVigentes: true));
    }

    [Theory]
    [InlineData(new[] { Ver, VerDocs, Subir }, false)]
    [InlineData(new[] { Ver, VerDocs, Eliminar }, false)]
    [InlineData(new[] { Ver, VerDocs, Subir, Eliminar }, true)]
    public async Task LasPantallasOfrecenReemplazarSoloConSubirYEliminar(string[] permisos, bool ofrece)
    {
        var (clienteId, anteriorId) = await ClienteConDocumentoAsync();
        var (client, _) = await ClienteConPermisosAsync(permisos);

        // Ficha del cliente, pestaña Documentación; detalle del documento; listado de documentos del cliente.
        var pantallas = new (string Ruta, string Marca)[]
        {
            ($"/Cliente/Details/{clienteId}", $"data-replace-id=\"{anteriorId}\""),
            ($"/DocumentoCliente/Details/{anteriorId}", $"replaceId={anteriorId}"),
            ($"/DocumentoCliente?clienteId={clienteId}", $"data-documento-replace-id=\"{anteriorId}\""),
        };
        foreach (var (ruta, marca) in pantallas)
        {
            using var resp = await client.GetAsync(ruta);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var html = await resp.Content.ReadAsStringAsync();
            Assert.True(html.Contains(marca, StringComparison.Ordinal) == ofrece,
                $"{string.Join("+", permisos)}: {ruta} {(ofrece ? "debía" : "no debía")} ofrecer Reemplazar ({marca}).");
        }
    }

    private static bool Denegado(HttpResponseMessage r) =>
        r.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized
        || r.Headers.Location?.ToString().Contains("AccessDenied", StringComparison.OrdinalIgnoreCase) == true;

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var html = await client.GetStringAsync("/Identity/Account/Login");
        return WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    }

    private static Task<HttpResponseMessage> ReemplazarAsync(HttpClient client, string token, int clienteId, int anteriorId) =>
        SubirAsync(client, token, clienteId, TipoDocumentoCliente.DNI, anteriorId);

    private static async Task<HttpResponseMessage> SubirAsync(HttpClient client, string token, int clienteId, TipoDocumentoCliente tipo, int? reemplazarId)
    {
        var archivo = new ByteArrayContent(Pdf);
        archivo.Headers.ContentType = new("application/pdf");
        using var cuerpo = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent($"{clienteId}"), "ClienteId" },
            { new StringContent($"{(int)tipo}"), "TipoDocumento" },
            { archivo, "Archivo", "reemplazo.pdf" }
        };
        if (reemplazarId is int id)
        {
            cuerpo.Add(new StringContent("true"), "ReemplazarExistente");
            cuerpo.Add(new StringContent($"{id}"), "DocumentoAReemplazarId");
        }
        return await client.PostAsync("/DocumentoCliente/Upload", cuerpo);
    }

    /// <summary>Cliente con un documento pendiente subido por un usuario que puede subir (el que después se intenta reemplazar).</summary>
    private async Task<(int ClienteId, int DocumentoId)> ClienteConDocumentoAsync()
    {
        var clienteId = await CrearClienteAsync();
        var (client, _) = await ClienteConPermisosAsync(Ver, VerDocs, Subir);
        var respuesta = await SubirAsync(client, await TokenAsync(client), clienteId, TipoDocumentoCliente.DNI, reemplazarId: null);
        Assert.False(Denegado(respuesta), $"HTTP {(int)respuesta.StatusCode}");
        var id = await ConContextoAsync(ctx => ctx.Set<DocumentoCliente>().Where(d => d.ClienteId == clienteId).Select(d => d.Id).SingleAsync());
        return (clienteId, id);
    }

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = factory.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<DocumentoCliente> DocumentoAsync(int id) =>
        ConContextoAsync(ctx => ctx.Set<DocumentoCliente>().IgnoreQueryFilters().AsNoTracking().SingleAsync(d => d.Id == id));

    private Task<int> CantidadAsync(int clienteId, bool soloVigentes = false) => ConContextoAsync(ctx =>
        ctx.Set<DocumentoCliente>().IgnoreQueryFilters().CountAsync(d => d.ClienteId == clienteId && (!soloVigentes || !d.IsDeleted)));

    private Task<int> CrearClienteAsync() => ConContextoAsync(async ctx =>
    {
        var cliente = new Cliente
        {
            Nombre = "Reemplazo", Apellido = "Permisos", TipoDocumento = "DNI", NumeroDocumento = Interlocked.Increment(ref _dni).ToString(),
            Domicilio = "Calle 1", Telefono = "3415551000", NivelRiesgo = NivelRiesgoCredito.AprobadoCondicional, Activo = true
        };
        ctx.Clientes.Add(cliente);
        await ctx.SaveChangesAsync();
        return cliente.Id;
    });

    /// <summary>Rol propio con exactamente esos permisos y un usuario en él: la regla no depende de ningún rol sembrado.</summary>
    private async Task<(HttpClient Client, string Usuario)> ClienteConPermisosAsync(params string[] permisos)
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sufijo = Guid.NewGuid().ToString("N")[..10];
        var rol = $"Reemplazo_{sufijo}";
        var roleId = Guid.NewGuid().ToString();
        ctx.Roles.Add(new IdentityRole { Id = roleId, Name = rol, NormalizedName = rol.ToUpperInvariant() });
        await ctx.SaveChangesAsync();
        foreach (var claim in permisos)
        {
            var partes = claim.Split('.', 2);
            var accion = await ctx.AccionesModulo.Include(a => a.Modulo).SingleAsync(a => a.Modulo.Clave == partes[0] && a.Clave == partes[1]);
            ctx.RolPermisos.Add(new RolPermiso
            {
                RoleId = roleId, ModuloId = accion.ModuloId, AccionId = accion.Id, ClaimValue = claim, IsDeleted = false, RowVersion = new byte[8]
            });
        }
        await ctx.SaveChangesAsync();

        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = $"rmp_{sufijo}";
        var usuario = new ApplicationUser { UserName = nombre, Email = $"{nombre}@example.invalid", EmailConfirmed = true, Activo = true };
        Assert.True((await um.CreateAsync(usuario, "Test123!")).Succeeded);
        Assert.True((await um.AddToRoleAsync(usuario, rol)).Succeeded);
        return (factory.CreateClientWithUserId(usuario.Id), nombre);
    }
}
