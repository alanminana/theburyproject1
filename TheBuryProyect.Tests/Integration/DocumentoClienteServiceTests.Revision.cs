using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// SEG-001 / N-06 (P6 bis): se verifica un documento pendiente o rechazado y se rechaza uno pendiente o verificado; cualquier otro
/// estado se rechaza sin cambios. El rechazo no pisa VerificadoPor. Cada verificación y cada rechazo dejan un evento de auditoría (actor,
/// documento, cliente, estado previo y nuevo, motivo) en el mismo guardado que el cambio.
/// </summary>
public partial class DocumentoClienteServiceTests
{
    private sealed class AuditoriaEnContexto(AppDbContext context) : ISeguridadAuditoriaService
    {
        public void AgregarEvento(string modulo, string accion, string entidad, string? detalle = null) =>
            context.SeguridadEventosAuditoria.Add(new SeguridadEventoAuditoria
            {
                Modulo = modulo, Accion = accion, Entidad = entidad, Detalle = detalle, UsuarioNombre = "tester"
            });

        public Task RegistrarEventoAsync(string modulo, string accion, string entidad, string? detalle = null) =>
            throw new NotSupportedException();

        public Task<AuditoriaQueryResult> ConsultarEventosAsync(string? usuario = null, string? modulo = null,
            string? accion = null, DateOnly? desde = null, DateOnly? hasta = null, int skip = 0, int? take = null) =>
            throw new NotSupportedException();
    }

    private Task<List<SeguridadEventoAuditoria>> EventosRevisionAsync(int documentoId) =>
        _context.SeguridadEventosAuditoria.AsNoTracking()
            .Where(e => e.Entidad == $"DocumentoCliente:{documentoId}")
            .OrderBy(e => e.Id)
            .ToListAsync();

    private async Task<DocumentoCliente> DocumentoAsync(int id)
    {
        _context.ChangeTracker.Clear();
        return await _context.DocumentosCliente.AsNoTracking().SingleAsync(d => d.Id == id);
    }

    [Theory]
    [InlineData(EstadoDocumento.Verificado)]
    [InlineData(EstadoDocumento.Vencido)]
    public async Task Verificar_DesdeUnEstadoNoPermitido_SeRechazaSinCambiosNiAuditoria(EstadoDocumento estado)
    {
        var cliente = await SeedClienteAsync();
        var doc = await SeedDocumentoAsync(cliente.Id, estado: estado);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.VerificarAsync(doc.Id, "auditor01"));

        Assert.True(error.Data.Contains(DocumentoClienteService.MensajeParaUsuario));
        Assert.Contains("solo uno pendiente o rechazado", error.Message);
        var actual = await DocumentoAsync(doc.Id);
        Assert.Equal((estado, (string?)null), (actual.Estado, actual.VerificadoPor));
        Assert.Empty(await EventosRevisionAsync(doc.Id));
    }

    [Theory]
    [InlineData(EstadoDocumento.Rechazado)]
    [InlineData(EstadoDocumento.Vencido)]
    public async Task Rechazar_DesdeUnEstadoNoPermitido_SeRechazaSinCambiosNiAuditoria(EstadoDocumento estado)
    {
        var cliente = await SeedClienteAsync();
        var doc = await SeedDocumentoAsync(cliente.Id, estado: estado);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.RechazarAsync(doc.Id, "Ilegible", "revisor01"));

        Assert.True(error.Data.Contains(DocumentoClienteService.MensajeParaUsuario));
        Assert.Contains("solo uno pendiente o verificado", error.Message);
        Assert.Equal(estado, (await DocumentoAsync(doc.Id)).Estado);
        Assert.Empty(await EventosRevisionAsync(doc.Id));
    }

    [Fact]
    public async Task VerificarUnRechazado_Y_RechazarUnVerificado_EstanPermitidosYQuedanAuditados()
    {
        var cliente = await SeedClienteAsync();
        var doc = await SeedDocumentoAsync(cliente.Id, TipoDocumentoCliente.DNI);

        await _service.VerificarAsync(doc.Id, "auditor01", "Coincide con el original");
        await _service.RechazarAsync(doc.Id, "La foto no corresponde", "revisor02");
        var tras = await DocumentoAsync(doc.Id);
        await _service.VerificarAsync(doc.Id, "auditor03");

        // El rechazo no pisó la verificación anterior.
        Assert.Equal((EstadoDocumento.Rechazado, "auditor01"), (tras.Estado, tras.VerificadoPor));
        Assert.Equal("La foto no corresponde", tras.MotivoRechazo);
        var final = await DocumentoAsync(doc.Id);
        Assert.Equal((EstadoDocumento.Verificado, "auditor03", (string?)null), (final.Estado, final.VerificadoPor, final.MotivoRechazo));

        var eventos = await EventosRevisionAsync(doc.Id);
        Assert.Equal(
            new[] { DocumentoClienteService.AccionAuditoriaVerificar, DocumentoClienteService.AccionAuditoriaRechazar, DocumentoClienteService.AccionAuditoriaVerificar },
            eventos.Select(e => e.Accion).ToArray());
        Assert.All(eventos, e => Assert.Equal("clientes", e.Modulo));
        Assert.Equal($"Cliente={cliente.Id}; Tipo=DNI; EstadoPrevio=Pendiente; EstadoNuevo=Verificado; Actor=auditor01; Motivo=Coincide con el original",
            eventos[0].Detalle);
        Assert.Equal($"Cliente={cliente.Id}; Tipo=DNI; EstadoPrevio=Verificado; EstadoNuevo=Rechazado; Actor=revisor02; Motivo=La foto no corresponde",
            eventos[1].Detalle);
        Assert.Contains("EstadoPrevio=Rechazado; EstadoNuevo=Verificado; Actor=auditor03;", eventos[2].Detalle);
    }

    [Fact]
    public async Task VerificarTodos_AuditaCadaDocumento()
    {
        var cliente = await SeedClienteAsync();
        var d1 = await SeedDocumentoAsync(cliente.Id, TipoDocumentoCliente.DNI);
        var d2 = await SeedDocumentoAsync(cliente.Id, TipoDocumentoCliente.ReciboSueldo);

        Assert.Equal(2, await _service.VerificarTodosAsync(cliente.Id, "supervisor"));

        foreach (var id in new[] { d1.Id, d2.Id })
        {
            var evento = Assert.Single(await EventosRevisionAsync(id));
            Assert.Equal(DocumentoClienteService.AccionAuditoriaVerificar, evento.Accion);
            Assert.Contains("EstadoPrevio=Pendiente; EstadoNuevo=Verificado; Actor=supervisor;", evento.Detalle);
        }
    }

    [Fact]
    public async Task Batch_AplicaLasMismasTransiciones_NoPisaVerificadoPor_YAuditaSoloLosExitosos()
    {
        var cliente = await SeedClienteAsync();
        var rechazado = await SeedDocumentoAsync(cliente.Id, TipoDocumentoCliente.DNI, EstadoDocumento.Rechazado);
        var vencido = await SeedDocumentoAsync(cliente.Id, TipoDocumentoCliente.ReciboSueldo, EstadoDocumento.Vencido);

        var verificacion = await _service.VerificarBatchAsync([rechazado.Id, vencido.Id], "auditor1");

        Assert.Equal((1, 1), (verificacion.Exitosos, verificacion.Fallidos));
        Assert.Equal(vencido.Id, Assert.Single(verificacion.Errores).Id);
        Assert.Contains("vencido", verificacion.Errores[0].Mensaje);
        Assert.Equal(EstadoDocumento.Verificado, (await DocumentoAsync(rechazado.Id)).Estado);
        Assert.Empty(await EventosRevisionAsync(vencido.Id));

        // Ahora el verificado se puede rechazar en lote; el vencido no.
        var rechazo = await _service.RechazarBatchAsync([rechazado.Id, vencido.Id], "Datos ilegibles", "revisor1");

        Assert.Equal((1, 1), (rechazo.Exitosos, rechazo.Fallidos));
        var tras = await DocumentoAsync(rechazado.Id);
        Assert.Equal((EstadoDocumento.Rechazado, "auditor1", "Datos ilegibles"), (tras.Estado, tras.VerificadoPor, tras.MotivoRechazo));
        var eventos = await EventosRevisionAsync(rechazado.Id);
        Assert.Equal(2, eventos.Count);
        Assert.Contains("EstadoPrevio=Rechazado; EstadoNuevo=Verificado; Actor=auditor1;", eventos[0].Detalle);
        Assert.Contains("EstadoPrevio=Verificado; EstadoNuevo=Rechazado; Actor=revisor1; Motivo=Datos ilegibles", eventos[1].Detalle);
        Assert.Empty(await EventosRevisionAsync(vencido.Id));
    }
}
