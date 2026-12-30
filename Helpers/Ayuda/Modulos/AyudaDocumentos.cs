namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías de Documentos: la pantalla de documentos emitidos y el bloque «Documentos» del detalle de cada operación.
    /// Sin recorridos: imprimir y firmar se hace en el detalle de una operación concreta, y regenerar o cancelar no se deshace
    /// (motivos en <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>).
    /// </summary>
    internal static class AyudaDocumentos
    {
        public const string Clave = "documentos";

        private static readonly PermisoAyuda DocumentosVer = new("documentos", "view");
        private static readonly PermisoAyuda DocumentosGenerar = new("documentos", "generate");
        private static readonly PermisoAyuda DocumentosCancelar = new("documentos", "cancel");

        private static readonly PantallaAyuda DocumentoIndex = new("Documento", "Index");
        private static readonly PantallaAyuda VentaDetalle = new("Venta", "Details");
        private static readonly PantallaAyuda CreditoDetalle = new("Credito", "Details");
        private static readonly PantallaAyuda CotizacionDetalle = new("Cotizacion", "Detalles");
        private static readonly PantallaAyuda PagarCuota = new("Credito", "PagarCuota");

        private const string Componente = "Views/Shared/Components/DocumentosOperacion/Default.cshtml";

        public static readonly ModuloAyuda Modulo = new(Clave, "Documentos", "description",
            "Cómo encontrar y volver a imprimir un documento, imprimir y firmar los de una operación y corregir uno emitido.");

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("documentos-buscar-reimprimir", Clave, "Buscar y reimprimir un documento",
                "Encontrar un documento emitido, mirarlo y volver a imprimirlo.",
                ["documentos", "buscar documento", "reimprimir", "copia", "recibo", "contrato", "pagare", "presupuesto", "pendientes de firma",
                 "anulados", "reemplazado"],
                [DocumentosVer], [DocumentoIndex],
                "~/Views/Ayuda/Guias/Documentos/_BuscarReimprimir.cshtml", null, [],
                ["Views/Documento/Index.cshtml", "Helpers/DocumentoGeneradoUi.cs", "Controllers/DocumentoController.cs (Index, Ver, Reimprimir)"]),
            new("documentos-imprimir-firmar", Clave, "Imprimir y firmar los documentos de una operación",
                "Imprimir los documentos de una venta o un crédito y anotar quién los firmó.",
                ["imprimir", "firmar", "firma", "registrar firma", "contrato", "pagare", "falta firmar", "documentos de la venta",
                 "generar pendientes", "presupuesto", "firma dibujada"],
                [DocumentosVer], [DocumentoIndex, VentaDetalle, CreditoDetalle, CotizacionDetalle, PagarCuota],
                "~/Views/Ayuda/Guias/Documentos/_ImprimirFirmar.cshtml", null, [],
                [Componente, "wwwroot/js/documentos-firma.js", "Controllers/DocumentoController.cs (Firmar, GenerarPendientes, GenerarPresupuesto)"]),
            new("documentos-regenerar-cancelar", Clave, "Regenerar o cancelar un documento",
                "Corregir un documento emitido con uno nuevo, o dejarlo sin efecto.",
                ["regenerar", "cancelar documento", "anular documento", "corregir documento", "reemplazado", "error en el contrato", "motivo",
                 "documento firmado"],
                [DocumentosGenerar, DocumentosCancelar], [DocumentoIndex, VentaDetalle, CreditoDetalle, CotizacionDetalle],
                "~/Views/Ayuda/Guias/Documentos/_RegenerarCancelar.cshtml", null, [],
                [Componente, "Controllers/DocumentoController.cs (Cancelar, Regenerar)", "Services/Documentos/DocumentoService.cs"])
        ];
    }
}
