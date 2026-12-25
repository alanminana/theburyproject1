using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Invalidación de un contrato de venta a crédito: borrado lógico del registro y cancelación de los documentos vigentes que el motor
    /// documental emitió con él (contrato, pagaré). Si quedaran vigentes, el contrato que se genere después los tomaría como «ya emitidos»
    /// (idempotencia del motor) y se imprimiría con los datos del contrato invalidado. La usan la reconfiguración del crédito, el cambio de
    /// forma de pago y la regeneración de un contrato en dólares al que le cancelaron un documento. El llamador guarda y confirma la
    /// transacción.
    /// </summary>
    internal static class ContratoVentaCreditoInvalidacion
    {
        public const string ModuloAuditoria = "documentos";
        public const string AccionAuditoria = "CancelarPorInvalidacionContrato";

        /// <summary>
        /// SEG-002 / N-01: si entre los documentos a cancelar hay alguno Firmado, el usuario actual necesita
        /// <c>documentos.regeneratesigned</c> (el criterio de <c>DocumentoService.RegenerarAsync</c>); sin él se lanza
        /// <see cref="ContratoConDocumentosFirmadosException"/> ANTES de modificar nada. Sin <paramref name="usuarioActual"/> no hay a quién
        /// atribuirle el permiso y un firmado no se cancela. Cada documento cancelado deja un evento de auditoría (número, estado previo,
        /// actor y motivo) que se guarda con el mismo SaveChanges del llamador.
        /// </summary>
        public static async Task InvalidarAsync(
            AppDbContext context, ContratoVentaCredito contrato, string usuario, DateTime ahoraUtc, string motivo,
            ICurrentUserService? usuarioActual, ISeguridadAuditoriaService? auditoria)
        {
            var documentos = await context.DocumentosGenerados
                .Where(d => d.VentaId == contrato.VentaId
                    && d.EventoOrigen == EventosDocumentales.ContratoCreditoSolicitado
                    && d.Estado != EstadoDocumentoGenerado.Cancelado
                    && d.Estado != EstadoDocumentoGenerado.Reemplazado)
                .OrderBy(d => d.Id)
                .ToListAsync();

            var firmados = documentos.Where(d => d.Estado == EstadoDocumentoGenerado.Firmado).Select(d => d.Numero).ToList();
            if (firmados.Count > 0 && usuarioActual?.HasPermission("documentos", "regeneratesigned") != true)
                throw new ContratoConDocumentosFirmadosException(firmados);

            contrato.IsDeleted = true;
            foreach (var documento in documentos)
            {
                var estadoPrevio = documento.Estado;
                documento.Estado = EstadoDocumentoGenerado.Cancelado;
                documento.CanceladoPor = usuario;
                documento.FechaCancelacionUtc = ahoraUtc;
                documento.MotivoCancelacion = motivo;

                var detalle = $"Numero={documento.Numero}; EstadoPrevio={estadoPrevio}; Contrato={contrato.NumeroContrato}; " +
                    $"Venta={contrato.VentaId}; Actor={usuario}; Motivo={motivo}";
                auditoria?.AgregarEvento(ModuloAuditoria, AccionAuditoria, $"{nameof(DocumentoGenerado)}:{documento.Id}",
                    detalle.Length > 1000 ? detalle[..1000] : detalle);
            }
        }
    }
}
