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
/// DEF-01. Los casos «Caracterizacion_» fijan lo que hoy puede hacer el rol Vendedor sembrado con los documentos, por acceso directo: no dicen
/// que sea lo deseable (verificar y eliminar dependen de una decisión del propietario), avisan si cambia. El resto comprueba que la ficha del
/// cliente ofrece los documentos exactamente a quien el servidor se los entrega.
/// </summary>
[Collection("HttpIntegration.3")]
public class DocumentosPorRolHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static readonly byte[] Pdf = "%PDF-1.4\n% DEF-01 sintetico\n%%EOF\n"u8.ToArray();
    private static int _dni = 37_100_000;

    public async Task InitializeAsync()
    {
        await factory.SeedTestUserAsync();
        using var scope = factory.Services.CreateScope();
        await RolesPermisosSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Caracterizacion_Vendedor_SubeYDescargaDocumentosDeCualquierCliente_PeroNoLosVerificaRechazaNiElimina()
    {
        var clienteId = await CrearClienteAsync();
        using var client = await ClienteHttpAsync(Roles.Vendedor);
        var token = await TokenAsync(client);

        var verificado = await SubirAsync(client, token, clienteId, TipoDocumentoCliente.DNI);
        var rechazado = await SubirAsync(client, token, clienteId, TipoDocumentoCliente.ReciboSueldo);

        Assert.Equal(Pdf, await client.GetByteArrayAsync($"/DocumentoCliente/Descargar/{verificado}"));
        foreach (var ruta in new[]
                 {
                     $"/DocumentoCliente?clienteId={clienteId}", $"/DocumentoCliente/Details/{verificado}", $"/DocumentoCliente/Upload?clienteId={clienteId}",
                     $"/DocumentoCliente/GetDocumentosByCliente?clienteId={clienteId}", $"/DocumentoCliente/GetDocumentosPartial?clienteId={clienteId}"
                 })
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(ruta)).StatusCode);

        // Verificar, rechazar y eliminar exigen clientes.verifydocs/rejectdocs/deletedocs (DEF-01). P6 (cierre integral): el Vendedor
        // sembrado ya no los recibe, así que se le deniegan y el documento queda como estaba.
        Assert.True(Denegado(await PostAsync(client, token, "/DocumentoCliente/Verificar", ("id", $"{verificado}"))));
        Assert.True(Denegado(await PostAsync(client, token, "/DocumentoCliente/Rechazar", ("id", $"{rechazado}"), ("motivo", "Ilegible"))));
        foreach (var id in new[] { verificado, rechazado })
        {
            Assert.True(Denegado(await PostAsync(client, token, "/DocumentoCliente/Delete", ("id", $"{id}"))));
            Assert.Equal((EstadoDocumento.Pendiente, false), await EstadoAsync(id));
        }
    }

    [Theory]
    [InlineData("GET", "/Documento", true)]
    [InlineData("GET", "/Documento/Ver/2147483647", true)]
    [InlineData("GET", "/Documento/VerPorPago/2147483647", true)]
    [InlineData("GET", "/Documento/VerVarios?ids=2147483647", true)]
    [InlineData("GET", "/Documento/VerGrupo/11111111-1111-1111-1111-111111111111", true)]
    [InlineData("POST", "/Documento/Reimprimir", true)]
    [InlineData("POST", "/Documento/Firmar", true)]
    [InlineData("POST", "/Documento/Regenerar", true)]
    [InlineData("POST", "/Documento/GenerarPendientes", true)]
    [InlineData("POST", "/Documento/GenerarPresupuesto", true)]
    [InlineData("POST", "/Documento/Cancelar", false)]
    [InlineData("GET", "/DocumentosConfig", false)]
    [InlineData("GET", "/DocumentosConfig/Plantillas", false)]
    [InlineData("GET", "/DocumentosConfig/Reglas", false)]
    [InlineData("GET", "/DocumentosConfig/Paquetes", false)]
    [InlineData("GET", "/DocumentosConfig/Tipos", false)]
    [InlineData("GET", "/DocumentosConfig/Empresa", false)]
    [InlineData("POST", "/DocumentosConfig/PlantillaEdit", false)]
    [InlineData("POST", "/DocumentosConfig/ReglaEdit", false)]
    [InlineData("POST", "/DocumentosConfig/TipoEdit", false)]
    [InlineData("GET", "/Credito/ReciboDolares/2147483647", false)]
    [InlineData("GET", "/ContratoVentaCredito/Ver?ventaId=2147483647", true)]
    [InlineData("POST", "/ContratoVentaCredito/Generar", true)]
    public async Task Caracterizacion_Vendedor_DocumentosEmitidos(string metodo, string ruta, bool autorizado)
    {
        using var client = await ClienteHttpAsync(Roles.Vendedor);

        var respuesta = metodo == "GET" ? await client.GetAsync(ruta) : await PostAsync(client, await TokenAsync(client), ruta, ("id", "2147483647"));

        Assert.Equal(autorizado, !Denegado(respuesta));
    }

    [Theory]
    [InlineData(Roles.Administrador, true)]
    [InlineData(Roles.Gerente, true)]
    [InlineData(Roles.Vendedor, true)]
    [InlineData(Roles.Cajero, false)]
    [InlineData(Roles.Contador, false)]
    public async Task FichaDelCliente_OfreceLosDocumentosExactamenteAQuienElServidorSeLosEntrega(string rol, bool ve)
    {
        var clienteId = await CrearClienteAsync();
        var archivo = $"dni_{Guid.NewGuid():N}.pdf";
        var documentoId = await ConContextoAsync(async ctx =>
        {
            var documento = new DocumentoCliente
            {
                ClienteId = clienteId, TipoDocumento = TipoDocumentoCliente.DNI, NombreArchivo = archivo, RutaArchivo = $"uploads/documentos-clientes/{archivo}",
                TipoMIME = "application/pdf", TamanoBytes = 1, Estado = EstadoDocumento.Pendiente
            };
            ctx.Add(documento);
            await ctx.SaveChangesAsync();
            return documento.Id;
        });
        using var client = await ClienteHttpAsync(rol);

        foreach (var ruta in new[] { $"/DocumentoCliente/Descargar/{documentoId}", $"/DocumentoCliente/Details/{documentoId}", $"/DocumentoCliente?clienteId={clienteId}" })
            Assert.Equal(ve, !Denegado(await client.GetAsync(ruta)));

        var respuesta = await client.GetAsync($"/Cliente/Details/{clienteId}");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
        foreach (var marca in new[]
                 {
                     "id=\"tab-documentacion\"", "id=\"panel-documentacion\"", "id=\"uploadDocModal\"", "id=\"rejectDocModal\"", "Ver toda la documentación",
                     // «Ver documento» lleva al detalle, con la vista previa y la descarga (P-41); pide el mismo permiso.
                     $"/DocumentoCliente/Details/{documentoId}", $"/DocumentoCliente?clienteId={clienteId}"
                 })
            Assert.True(html.Contains(marca, StringComparison.Ordinal) == ve, $"{rol}: {marca}");

        // El resto de la ficha, incluido el conteo que forma parte de la aptitud, no depende de ese permiso.
        foreach (var marca in new[] { "id=\"tab-resumen\"", "id=\"tab-credito\"", "id=\"tab-datos\"", "1 pendiente" })
            Assert.Contains(marca, html);
        Assert.DoesNotContain("1 pendientes", html);
    }

    // Al verificar o rechazar desde la pestaña Documentación de la ficha se volvía a Resumen.
    [Theory]
    [InlineData("Verificar")]
    [InlineData("Rechazar")]
    public async Task FichaDelCliente_TrasResolverUnDocumento_VuelveALaPestanaDocumentacion(string accion)
    {
        var clienteId = await CrearClienteAsync();
        using var client = await ClienteHttpAsync(Roles.Gerente);   // P6: el Vendedor ya no resuelve documentos
        var token = await TokenAsync(client);
        await SubirAsync(client, token, clienteId, TipoDocumentoCliente.DNI);

        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/Cliente/Details/{clienteId}"));
        var destino = Regex.Match(html, $"action=\"(/DocumentoCliente/{accion}/[^\"]+)\"").Groups[1].Value;
        var respuesta = await PostAsync(client, token, destino, ("motivo", "Ilegible"));

        Assert.Equal($"/Cliente/Details/{clienteId}#documentacion", respuesta.Headers.Location?.ToString());
    }

    /// <summary>403, o la redirección a acceso denegado.</summary>
    private static bool Denegado(HttpResponseMessage respuesta) =>
        respuesta.StatusCode == HttpStatusCode.Forbidden
        || respuesta.Headers.Location?.ToString().Contains("AccessDenied", StringComparison.OrdinalIgnoreCase) == true;

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var html = await client.GetStringAsync("/Identity/Account/Login");
        return WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string token, string ruta, params (string Clave, string Valor)[] campos)
    {
        var datos = campos.ToDictionary(c => c.Clave, c => c.Valor);
        datos["__RequestVerificationToken"] = token;
        return client.PostAsync(ruta, new FormUrlEncodedContent(datos));
    }

    private async Task<int> SubirAsync(HttpClient client, string token, int clienteId, TipoDocumentoCliente tipo)
    {
        var archivo = new ByteArrayContent(Pdf);
        archivo.Headers.ContentType = new("application/pdf");
        using var cuerpo = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent($"{clienteId}"), "ClienteId" },
            { new StringContent($"{(int)tipo}"), "TipoDocumento" },
            { archivo, "Archivo", "def01.pdf" }
        };
        await client.PostAsync("/DocumentoCliente/Upload", cuerpo);
        return await ConContextoAsync(ctx => ctx.Set<DocumentoCliente>().Where(d => d.ClienteId == clienteId && d.TipoDocumento == tipo).Select(d => d.Id).SingleAsync());
    }

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = factory.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<(EstadoDocumento Estado, bool Eliminado)> EstadoAsync(int id) => ConContextoAsync(async ctx =>
    {
        var d = await ctx.Set<DocumentoCliente>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == id);
        return (d.Estado, d.IsDeleted);
    });

    private Task<int> CrearClienteAsync() => ConContextoAsync(async ctx =>
    {
        var cliente = new Cliente
        {
            Nombre = "Documentos", Apellido = "Rol", TipoDocumento = "DNI", NumeroDocumento = Interlocked.Increment(ref _dni).ToString(),
            Domicilio = "Calle 1", Telefono = "3415551000", NivelRiesgo = NivelRiesgoCredito.AprobadoCondicional, Activo = true
        };
        ctx.Clientes.Add(cliente);
        await ctx.SaveChangesAsync();
        return cliente.Id;
    });

    private async Task<HttpClient> ClienteHttpAsync(string rol)
    {
        using var scope = factory.Services.CreateScope();
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = $"doc_{Guid.NewGuid().ToString("N")[..16]}";
        var usuario = new ApplicationUser { UserName = nombre, Email = $"{nombre}@example.invalid", EmailConfirmed = true, Activo = true };
        Assert.True((await um.CreateAsync(usuario, "Test123!")).Succeeded);
        Assert.True((await um.AddToRoleAsync(usuario, rol)).Succeeded);
        return factory.CreateClientWithUserId(usuario.Id);
    }
}
