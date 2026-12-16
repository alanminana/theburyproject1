using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Documentos;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Invalidación de un contrato de venta a crédito: borrado lógico del registro y cancelación de los documentos vigentes que el motor
    /// documental emitió con él (contrato, pagaré). Si quedaran vigentes, el contrato que se genere después los tomaría como «ya emitidos»
    /// (idempotencia del motor) y se imprimiría con los datos del contrato invalidado. La usan la reconfiguración del crédito y la
    /// regeneración de un contrato en dólares al que le cancelaron un documento. El llamador guarda y confirma la transacción.
    /// </summary>
    internal static class ContratoVentaCreditoInvalidacion
    {
        public static async Task InvalidarAsync(
            AppDbContext context, ContratoVentaCredito contrato, string usuario, DateTime ahoraUtc, string motivo)
        {
            contrato.IsDeleted = true;

            var documentos = await context.DocumentosGenerados
                .Where(d => d.VentaId == contrato.VentaId
                    && d.EventoOrigen == EventosDocumentales.ContratoCreditoSolicitado
                    && d.Estado != EstadoDocumentoGenerado.Cancelado
                    && d.Estado != EstadoDocumentoGenerado.Reemplazado)
                .ToListAsync();
            foreach (var documento in documentos)
            {
                documento.Estado = EstadoDocumentoGenerado.Cancelado;
                documento.CanceladoPor = usuario;
                documento.FechaCancelacionUtc = ahoraUtc;
                documento.MotivoCancelacion = motivo;
            }
        }
    }
}
