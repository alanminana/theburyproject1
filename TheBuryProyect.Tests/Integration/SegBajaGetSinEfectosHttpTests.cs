using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// SEG-BAJA (auditoría dinámica 2026-10-28): los GET no deben tener efectos secundarios. Reimprimir pasó a POST
/// con antiforgery (ver DocumentosDescuentoPermisoHttpTests); CuotasVencidas es lectura pura y se fija aquí.
/// </summary>
[Collection("HttpIntegration.2")]
public sealed class SegBajaGetSinEfectosHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public SegBajaGetSinEfectosHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task CuotasVencidas_Get_NoEscribeEnBaseDeDatos()
    {
        await _factory.SeedUserWithCreditoViewPermissionAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CreditoViewPermsUserId);

        var antes = await HuellaAsync();
        var response = await client.GetAsync("/Credito/CuotasVencidas");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var despues = await HuellaAsync();

        Assert.Equal(antes, despues);
    }

    [Fact]
    public async Task CuotasVencidas_PostNoEstaPermitido()
    {
        await _factory.SeedUserWithCreditoViewPermissionAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CreditoViewPermsUserId);
        using var vacio = new FormUrlEncodedContent(Array.Empty<KeyValuePair<string, string>>());
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.PostAsync("/Credito/CuotasVencidas", vacio)).StatusCode);
    }

    // Documentación armada como el listado de Clientes: la lista por cliente y la de un cliente se leen sin escribir, con
    // «Más filtros», el conteo y, en cada fila, la ventana del cliente y los botones de sus documentos.
    [Fact]
    public async Task Documentacion_Get_PorClienteYDeUnCliente_RenderizaElListado_SinEscribir()
    {
        await _factory.SeedTestUserAsync();
        int clienteId, documentoId;
        using (var scope = _factory.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var documento = new DocumentoCliente
            {
                TipoDocumento = TipoDocumentoCliente.DNI, NombreArchivo = "dni.pdf", RutaArchivo = "uploads/documentos-clientes/segbaja-sin-archivo.pdf",
                TipoMIME = "application/pdf", TamanoBytes = 10, Estado = EstadoDocumento.Pendiente,
                Cliente = new Cliente
                {
                    Nombre = "Listado", Apellido = "Documentos", TipoDocumento = "DNI", NumeroDocumento = "39400123", Domicilio = "Calle 1",
                    Telefono = "3415551000", NivelRiesgo = NivelRiesgoCredito.AprobadoCondicional, Activo = true
                }
            };
            ctx.Add(documento);
            await ctx.SaveChangesAsync();
            (clienteId, documentoId) = (documento.ClienteId, documento.Id);
        }

        using var client = _factory.CreateAuthenticatedClient();
        var antes = await HuellaDocumentosAsync();

        var agrupada = await client.GetStringAsync("/DocumentoCliente");
        Assert.Contains("popovertarget=\"documentos-filtros\"", agrupada);
        Assert.Contains("id=\"documentos-conteo\"", agrupada);
        Assert.Contains("class=\"erp-tabla erp-listado__tabla documento-listado__tabla\"", agrupada);
        Assert.Contains($"data-documento-abrir-cliente=\"{clienteId}\"", agrupada);
        Assert.Contains($"<dialog id=\"modal-cliente-{clienteId}\"", agrupada);

        var deUnCliente = await client.GetStringAsync($"/DocumentoCliente?clienteId={clienteId}");
        Assert.Contains($"data-documento-rechazar=\"/DocumentoCliente/Rechazar/{documentoId}", deUnCliente);
        Assert.Contains("erp-listado__quitar", deUnCliente);

        Assert.Equal(antes, await HuellaDocumentosAsync());
    }

    private async Task<(int Documentos, int Eventos, DateTime? Ultimo)> HuellaDocumentosAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (
            await ctx.Set<DocumentoCliente>().IgnoreQueryFilters().CountAsync(),
            await ctx.SeguridadEventosAuditoria.CountAsync(),
            await ctx.Set<DocumentoCliente>().IgnoreQueryFilters().MaxAsync(d => (DateTime?)d.UpdatedAt));
    }

    private async Task<(int Alertas, int Cuotas, int Eventos, DateTime? UltimaCuota)> HuellaAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (
            await ctx.AlertasCobranza.IgnoreQueryFilters().CountAsync(),
            await ctx.Cuotas.IgnoreQueryFilters().CountAsync(),
            await ctx.SeguridadEventosAuditoria.CountAsync(),
            await ctx.Cuotas.IgnoreQueryFilters().MaxAsync(c => (DateTime?)c.UpdatedAt));
    }
}
