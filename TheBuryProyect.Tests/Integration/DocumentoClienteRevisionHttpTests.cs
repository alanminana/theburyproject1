using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// SEG-001 / N-06 por HTTP: verificar un documento en un estado que no lo admite no lo cambia y muestra el motivo; rechazar uno
/// verificado deja el rechazo en la auditoría con el actor real y no pisa quién lo verificó.
/// </summary>
[Collection("HttpIntegration.1")]
public class DocumentoClienteRevisionHttpTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static int _dni = 47_100_000;

    public Task InitializeAsync() => factory.SembrarPermisosAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = factory.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<(int ClienteId, int DocumentoId)> CrearDocumentoAsync(EstadoDocumento estado, string? verificadoPor = null) => ConContextoAsync(async ctx =>
    {
        var cliente = new Cliente
        {
            Nombre = "Revision", Apellido = "Documentos", TipoDocumento = "DNI", NumeroDocumento = Interlocked.Increment(ref _dni).ToString(),
            Domicilio = "Calle 1", Telefono = "3415551000", NivelRiesgo = NivelRiesgoCredito.AprobadoCondicional, Activo = true
        };
        ctx.Clientes.Add(cliente);
        await ctx.SaveChangesAsync();
        var archivo = $"seg001_{Guid.NewGuid():N}.pdf";
        var documento = new DocumentoCliente
        {
            ClienteId = cliente.Id, TipoDocumento = TipoDocumentoCliente.DNI, NombreArchivo = archivo, RutaArchivo = $"uploads/documentos-clientes/{archivo}",
            TipoMIME = "application/pdf", TamanoBytes = 1, Estado = estado, VerificadoPor = verificadoPor,
            FechaVerificacion = verificadoPor is null ? null : DateTime.UtcNow
        };
        ctx.Add(documento);
        await ctx.SaveChangesAsync();
        return (cliente.Id, documento.Id);
    });

    private Task<DocumentoCliente> DocumentoAsync(int id) =>
        ConContextoAsync(ctx => ctx.Set<DocumentoCliente>().AsNoTracking().SingleAsync(d => d.Id == id));

    private Task<List<SeguridadEventoAuditoria>> EventosAsync(int documentoId) =>
        ConContextoAsync(ctx => ctx.Set<SeguridadEventoAuditoria>().AsNoTracking()
            .Where(e => e.Entidad == $"DocumentoCliente:{documentoId}").ToListAsync());

    [Fact]
    public async Task Verificar_UnDocumentoVencido_NoLoCambia_YMuestraElMotivo()
    {
        var (_, doc) = await CrearDocumentoAsync(EstadoDocumento.Vencido);
        using var client = await factory.ClienteConPermisosAsync("clientes.viewdocs", "clientes.verifydocs");

        var respuesta = await client.PostFormularioAsync($"/DocumentoCliente/Verificar/{doc}");
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        var pagina = WebUtility.HtmlDecode(await client.GetStringAsync(respuesta.Headers.Location!));

        Assert.Contains("No se puede verificar un documento vencido: solo uno pendiente o rechazado.", pagina);
        Assert.Equal(EstadoDocumento.Vencido, (await DocumentoAsync(doc)).Estado);
        Assert.Empty(await EventosAsync(doc));
    }

    [Fact]
    public async Task Rechazar_UnDocumentoVerificado_ConservaQuienLoVerifico_YAuditaElRechazo()
    {
        var (clienteId, doc) = await CrearDocumentoAsync(EstadoDocumento.Verificado, verificadoPor: "verificador.original");
        var (usuario, client) = await factory.UsuarioConPermisosAsync("clientes.viewdocs", "clientes.rejectdocs");
        using (client)
        {
            var respuesta = await client.PostFormularioAsync($"/DocumentoCliente/Rechazar/{doc}", ("motivo", "El DNI no coincide"));

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            var actual = await DocumentoAsync(doc);
            Assert.Equal((EstadoDocumento.Rechazado, "verificador.original", "El DNI no coincide"), (actual.Estado, actual.VerificadoPor, actual.MotivoRechazo));
            var evento = Assert.Single(await EventosAsync(doc));
            Assert.Equal(("clientes", DocumentoClienteService.AccionAuditoriaRechazar, usuario.Id), (evento.Modulo, evento.Accion, evento.UsuarioId));
            Assert.Equal($"Cliente={clienteId}; Tipo=DNI; EstadoPrevio=Verificado; EstadoNuevo=Rechazado; Actor=testuser; Motivo=El DNI no coincide", evento.Detalle);
        }
    }
}
