using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Exceptions;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// SEG-002 / N-01: cambiar la forma de pago de una venta a crédito invalida su contrato y cancela los documentos vigentes que se
/// emitieron con él. Con alguno Firmado hace falta «Regenerar firmados»: sin el permiso, el cambio se rechaza entero (la venta, el
/// crédito, el contrato y los documentos quedan como estaban). Cada documento cancelado queda en la auditoría, firmado o no.
/// </summary>
public partial class VentaReferenciasCreditoServiceTests
{
    private static int _secuenciaDocumentoContrato = 30_000;

    /// <summary>Venta a crédito con el plan configurado, su contrato y un contrato y un pagaré emitidos (el pagaré con <paramref name="estadoPagare"/>).</summary>
    private async Task<(int VentaId, int CreditoId, int ContratoDocId, int PagareDocId)> VentaConContratoEmitidoAsync(EstadoDocumentoGenerado estadoPagare)
    {
        var id = await CrearVentaACreditoAsync();
        var creditoId = (await VentaAsync(id)).CreditoId!.Value;
        await CambiarCreditoAsync(creditoId, EstadoCredito.Configurado);
        await _ctx.Ventas.Where(v => v.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(v => v.Estado, EstadoVenta.Presupuesto).SetProperty(v => v.FechaConfiguracionCredito, DateTime.UtcNow));
        var plantilla = new PlantillaContratoCredito
        {
            Nombre = "P", NombreVendedor = "V", DomicilioVendedor = "D", CuitVendedor = "1", CiudadFirma = "C", Jurisdiccion = "J",
            TextoContrato = "c", TextoPagare = "p"
        };
        _ctx.Add(plantilla);
        await _ctx.SaveChangesAsync();
        _ctx.ContratosVentaCredito.Add(new ContratoVentaCredito
        {
            VentaId = id, CreditoId = creditoId, ClienteId = _cliente.Id, PlantillaContratoCreditoId = plantilla.Id, NumeroContrato = "CT-1",
            NumeroPagare = "PG-1", UsuarioGeneracion = "x", TextoContratoSnapshot = "c", TextoPagareSnapshot = "p", DatosSnapshotJson = "{}"
        });
        await _ctx.SaveChangesAsync();

        var contratoDoc = await EmitirDocumentoContratoAsync(id, creditoId, "CONTRATO", EstadoDocumentoGenerado.Generado);
        var pagareDoc = await EmitirDocumentoContratoAsync(id, creditoId, "PAGARE", estadoPagare);
        _ctx.ChangeTracker.Clear();
        _auditoria.Eventos.Clear();
        return (id, creditoId, contratoDoc, pagareDoc);
    }

    private async Task<int> EmitirDocumentoContratoAsync(int ventaId, int creditoId, string codigo, EstadoDocumentoGenerado estado)
    {
        var n = Interlocked.Increment(ref _secuenciaDocumentoContrato);
        var tipo = new TipoDocumento { Codigo = $"{codigo}{n}", Nombre = $"{codigo} {n}", Prefijo = $"S{n}" };
        _ctx.TiposDocumento.Add(tipo);
        await _ctx.SaveChangesAsync();
        var plantilla = new PlantillaDocumento { TipoDocumentoId = tipo.Id, Codigo = $"P{codigo}{n}", Nombre = $"Plantilla {codigo} {n}", VersionActual = 1 };
        _ctx.PlantillasDocumento.Add(plantilla);
        await _ctx.SaveChangesAsync();
        var version = new PlantillaDocumentoVersion { PlantillaDocumentoId = plantilla.Id, Numero = 1, Contenido = codigo };
        _ctx.PlantillasDocumentoVersion.Add(version);
        await _ctx.SaveChangesAsync();
        var doc = new DocumentoGenerado
        {
            TipoDocumentoId = tipo.Id, PlantillaDocumentoId = plantilla.Id, PlantillaDocumentoVersionId = version.Id, Numero = $"{codigo}-{n}",
            VentaId = ventaId, CreditoId = creditoId, ClienteId = _cliente.Id, EventoOrigen = EventosDocumentales.ContratoCreditoSolicitado,
            ClaveIdempotencia = $"seg002|{n}", Estado = estado, FechaGeneracionUtc = DateTime.UtcNow, UsuarioGeneracion = "x",
            ContenidoRenderizado = codigo, DatosSnapshotJson = "{}", ContentHash = "h"
        };
        _ctx.DocumentosGenerados.Add(doc);
        await _ctx.SaveChangesAsync();
        return doc.Id;
    }

    private Task<EstadoDocumentoGenerado> EstadoDocumentoAsync(int id) =>
        _ctx.DocumentosGenerados.AsNoTracking().Where(d => d.Id == id).Select(d => d.Estado).SingleAsync();

    [Fact]
    public async Task CambiarDeMedio_ConElPagareFirmado_SinRegenerarFirmados_SeRechazaSinTocarNada()
    {
        var (id, creditoId, contratoDoc, pagareDoc) = await VentaConContratoEmitidoAsync(EstadoDocumentoGenerado.Firmado);

        var error = await Assert.ThrowsAsync<ContratoConDocumentosFirmadosException>(() => GuardarConAsync(id, TipoPago.Efectivo));
        _ctx.ChangeTracker.Clear();

        Assert.Contains("Regenerar firmados", error.Message);
        Assert.Contains("PAGARE-", error.Message);
        var venta = await VentaAsync(id);
        Assert.Equal((TipoPago.CreditoPersonal, (int?)creditoId, EstadoVenta.Presupuesto), (venta.TipoPago, venta.CreditoId, venta.Estado));
        Assert.Equal(EstadoCredito.Configurado, (await CreditoAsync(creditoId)).Estado);
        Assert.True(await _ctx.ContratosVentaCredito.AnyAsync(c => c.VentaId == id));
        Assert.Equal(EstadoDocumentoGenerado.Firmado, await EstadoDocumentoAsync(pagareDoc));
        Assert.Equal(EstadoDocumentoGenerado.Generado, await EstadoDocumentoAsync(contratoDoc));
        Assert.DoesNotContain(_auditoria.Eventos, e => e.Accion == ContratoVentaCreditoInvalidacion.AccionAuditoria);
    }

    [Fact]
    public async Task CambiarDeMedio_ConElPagareFirmado_ConRegenerarFirmados_CancelaYAuditaCadaDocumento()
    {
        var (id, creditoId, contratoDoc, pagareDoc) = await VentaConContratoEmitidoAsync(EstadoDocumentoGenerado.Firmado);
        ComoUsuario("gerente.docs", autoriza: false);
        _usuario.Permisos.Add("documentos.regeneratesigned");

        var venta = await GuardarConAsync(id, TipoPago.Efectivo);

        Assert.Null(venta.CreditoId);
        Assert.Equal(EstadoCredito.Cancelado, (await CreditoAsync(creditoId)).Estado);
        Assert.Equal(EstadoDocumentoGenerado.Cancelado, await EstadoDocumentoAsync(pagareDoc));
        Assert.Equal(EstadoDocumentoGenerado.Cancelado, await EstadoDocumentoAsync(contratoDoc));
        var eventos = _auditoria.Eventos.Where(e => e.Accion == ContratoVentaCreditoInvalidacion.AccionAuditoria).ToList();
        Assert.Equal(2, eventos.Count);
        var firmado = Assert.Single(eventos, e => e.Entidad == $"DocumentoGenerado:{pagareDoc}");
        Assert.Contains("EstadoPrevio=Firmado;", firmado.Detalle);
        Assert.Contains("Contrato=CT-1;", firmado.Detalle);
        Assert.Contains("Actor=gerente.docs;", firmado.Detalle);
        Assert.Contains("cambió de forma de pago", firmado.Detalle);
        Assert.Contains("EstadoPrevio=Generado;", Assert.Single(eventos, e => e.Entidad == $"DocumentoGenerado:{contratoDoc}").Detalle);
    }

    [Fact]
    public async Task CambiarDeMedio_SinDocumentosFirmados_SinElPermiso_CancelaComoAntesYAudita()
    {
        var (id, _, contratoDoc, pagareDoc) = await VentaConContratoEmitidoAsync(EstadoDocumentoGenerado.Generado);

        var venta = await GuardarConAsync(id, TipoPago.Transferencia);

        Assert.Null(venta.CreditoId);
        Assert.Equal(EstadoDocumentoGenerado.Cancelado, await EstadoDocumentoAsync(pagareDoc));
        Assert.Equal(EstadoDocumentoGenerado.Cancelado, await EstadoDocumentoAsync(contratoDoc));
        Assert.Equal(2, _auditoria.Eventos.Count(e => e.Accion == ContratoVentaCreditoInvalidacion.AccionAuditoria
            && e.Detalle!.Contains("EstadoPrevio=Generado;")));
    }
}
