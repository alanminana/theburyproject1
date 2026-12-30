namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías y recorridos de Documentos: la pantalla de documentos emitidos y el bloque «Documentos» del detalle de cada operación.
    /// Los recorridos son los de la pantalla de documentos emitidos. Imprimir, firmar, regenerar y cancelar se hacen en el bloque de una
    /// operación concreta, que todavía no tiene anclas (<c>docs/ui/ayuda/manual-usuario/recorridos-clientes-notas.md</c>).
    /// </summary>
    internal static class AyudaDocumentos
    {
        public const string Clave = "documentos";

        private static readonly PermisoAyuda DocumentosVer = new("documentos", "view");
        private static readonly PermisoAyuda DocumentosReimprimir = new("documentos", "reprint");
        private static readonly PermisoAyuda DocumentosGenerar = new("documentos", "generate");
        private static readonly PermisoAyuda DocumentosCancelar = new("documentos", "cancel");

        private static readonly PantallaAyuda DocumentoIndex = new("Documento", "Index");
        private static readonly PantallaAyuda VentaDetalle = new("Venta", "Details");
        private static readonly PantallaAyuda CreditoDetalle = new("Credito", "Details");
        private static readonly PantallaAyuda CotizacionDetalle = new("Cotizacion", "Detalles");
        private static readonly PantallaAyuda PagarCuota = new("Credito", "PagarCuota");

        private const string Componente = "Views/Shared/Components/DocumentosOperacion/Default.cshtml";
        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"documentos-{nombre}\"]";

        public static readonly ModuloAyuda Modulo = new(Clave, "Documentos", "description",
            "Cómo encontrar y volver a imprimir un documento, imprimir y firmar los de una operación y corregir uno emitido.");

        // Los suma AyudaClientes.Recorridos mientras CatalogoAyuda.Recorridos no los junte (ver allí).
        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            new("documentos-buscar", "Buscar un documento", Introduccion, DocumentoIndex, [DocumentosVer], ["Views/Documento/Index.cshtml"],
                [
                    new(Ancla("vistas"), "Las vistas",
                        "«Todos», «Pendientes de firma», «Finalizados» y «Anulados» separan los documentos por su estado. Cada una muestra cuántos hay."),
                    new(Ancla("filtros"), "Buscá",
                        "Escribí el número del documento o el nombre del cliente en «Número o cliente». «Tipo», «Estado», «Desde» y «Hasta» afinan la búsqueda (en el celular, abrilos con «Más filtros»). «Filtrar» aplica lo que elegiste y «Limpiar» lo borra.",
                        AccionPaso.Completar),
                    new(Ancla("ver"), "Mirarlo", "«Ver» abre el documento en otra pestaña, sin imprimir nada. El recorrido termina acá.")
                ]),
            new("documentos-reimprimir", "Reimprimir un documento", Introduccion, DocumentoIndex, [DocumentosVer], ["Views/Documento/Index.cshtml"],
                [
                    new("#Texto", "Buscá", "Escribí el número del documento o el nombre del cliente.", AccionPaso.Completar),
                    new(Ancla("imprimir"), "Imprimir",
                        "Tocá «Imprimir» en su fila: abre la copia en otra pestaña y queda anotado que se volvió a imprimir. El recorrido termina acá: imprimís vos.")
                ],
                PermisosTarea: [DocumentosReimprimir])
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("documentos-buscar-reimprimir", Clave, "Buscar y reimprimir un documento",
                "Encontrar un documento emitido, mirarlo y volver a imprimirlo.",
                ["documentos", "buscar documento", "reimprimir", "copia", "recibo", "contrato", "pagare", "presupuesto", "pendientes de firma",
                 "anulados", "reemplazado"],
                [DocumentosVer], [DocumentoIndex],
                "~/Views/Ayuda/Guias/Documentos/_BuscarReimprimir.cshtml", "documentos-buscar", [],
                ["Views/Documento/Index.cshtml", "Helpers/DocumentoGeneradoUi.cs", "Controllers/DocumentoController.cs (Index, Ver, Reimprimir)"],
                OtrosRecorridos: ["documentos-reimprimir"]),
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
