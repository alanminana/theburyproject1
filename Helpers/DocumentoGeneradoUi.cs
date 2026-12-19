using TheBuryProject.Models.Enums;

namespace TheBuryProject.Helpers;

/// <summary>Chip del estado de un documento generado (Documento/Index y el componente DocumentosOperacion).</summary>
public static class DocumentoGeneradoUi
{
    public static string ChipClase(EstadoDocumentoGenerado estado) => estado switch
    {
        EstadoDocumentoGenerado.Generado or EstadoDocumentoGenerado.Firmado => "doc-chip doc-chip-ok",
        EstadoDocumentoGenerado.PendienteFirma => "doc-chip doc-chip-warn",
        _ => "doc-chip doc-chip-off"
    };

    public static string EstadoTexto(EstadoDocumentoGenerado estado) => estado switch
    {
        EstadoDocumentoGenerado.Generado => "Generado",
        EstadoDocumentoGenerado.PendienteFirma => "Pendiente de firma",
        EstadoDocumentoGenerado.Firmado => "Firmado",
        EstadoDocumentoGenerado.Cancelado => "Cancelado",
        _ => "Reemplazado"
    };
}
