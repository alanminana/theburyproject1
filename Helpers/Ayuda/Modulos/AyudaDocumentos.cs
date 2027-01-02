namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías y recorridos de Documentos: la pantalla de documentos emitidos y el bloque «Documentos» del detalle de cada operación.
    /// Imprimir, firmar, regenerar y cancelar se hacen en el bloque de una operación concreta (el componente <c>DocumentosOperacion</c>):
    /// esos recorridos empiezan en Créditos, porque la pantalla de inicio no puede pedir un id, y llegan al detalle del crédito con los
    /// pasos de <see cref="AyudaClientes.HastaElCredito"/>. El mismo bloque está en el detalle de la venta y de la cotización.
    /// </summary>
    internal static class AyudaDocumentos
    {
        public const string Clave = "documentos";

        private static readonly PermisoAyuda DocumentosVer = new("documentos", "view");
        private static readonly PermisoAyuda DocumentosReimprimir = new("documentos", "reprint");
        private static readonly PermisoAyuda DocumentosGenerar = new("documentos", "generate");
        private static readonly PermisoAyuda DocumentosCancelar = new("documentos", "cancel");
        private static readonly PermisoAyuda DocumentosFirmar = new("documentos", "sign");
        private static readonly PermisoAyuda CreditosVer = new("creditos", "view");

        private static readonly PantallaAyuda DocumentoIndex = new("Documento", "Index");
        private static readonly PantallaAyuda VentaDetalle = new("Venta", "Details");
        private static readonly PantallaAyuda CreditoDetalle = new("Credito", "Details");
        private static readonly PantallaAyuda CotizacionDetalle = new("Cotizacion", "Detalles");
        private static readonly PantallaAyuda PagarCuota = new("Credito", "PagarCuota");
        private static readonly PantallaAyuda CreditoIndex = new("Credito", "Index");

        private const string Componente = "Views/Shared/Components/DocumentosOperacion/Default.cshtml";
        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"documentos-{nombre}\"]";

        // El listado de documentos emitidos: la búsqueda y «Más filtros» en la pantalla; las vistas, la tabla y las páginas en su región
        // de resultados (se vuelve a pedir sola al buscar).
        private static readonly string[] VistasListado = ["Views/Documento/Index.cshtml", "Views/Documento/_DocumentosResultados.cshtml"];

        private static readonly string[] VistasOperacion = [.. AyudaClientes.VistasCredito, Componente];

        private static readonly PasoRecorrido MasAcciones = new(Ancla("mas-acciones"), "Más acciones",
            "En el documento, tocá «Más acciones». Se abren las acciones que podés hacer con ese documento.", AccionPaso.Tocar,
            Pantalla: CreditoDetalle);

        public static readonly ModuloAyuda Modulo = new(Clave, "Documentos", "description",
            "Cómo encontrar y volver a imprimir un documento, imprimir y firmar los de una operación y corregir uno emitido.");

        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            new("documentos-buscar", "Buscar un documento", Introduccion, DocumentoIndex, [DocumentosVer], VistasListado,
                [
                    new(Ancla("vistas"), "Las vistas",
                        "«Todos», «Pendientes de firma», «Finalizados» y «Anulados» separan los documentos por su estado. Cada una muestra cuántos hay."),
                    new(Ancla("filtros"), "Buscá",
                        "Escribí el número del documento o el nombre del cliente en «Número o cliente»: la lista se achica mientras escribís. En «Más filtros» elegís el «Tipo», el «Estado» y las fechas «Desde» y «Hasta», y tocás «Aplicar filtros». Cada filtro aplicado queda arriba de la lista: tocalo para quitarlo.",
                        AccionPaso.Completar),
                    new(Ancla("ver"), "Mirarlo", "«Ver» abre el documento en otra pestaña, sin imprimir nada. El recorrido termina acá.")
                ],
                Requisito: new("al menos un documento emitido", "cotizacion-numerar")),
            new("documentos-reimprimir", "Reimprimir un documento", Introduccion, DocumentoIndex, [DocumentosVer], VistasListado,
                [
                    new("#Texto", "Buscá", "Escribí el número del documento o el nombre del cliente: la lista se achica mientras escribís.", AccionPaso.Completar),
                    new(Ancla("imprimir"), "Imprimir",
                        "Tocá «Imprimir» en su fila: abre la copia en otra pestaña y queda anotado que se volvió a imprimir. El recorrido termina acá: imprimís vos.")
                ],
                PermisosTarea: [DocumentosReimprimir],
                Requisito: new("al menos un documento emitido", "cotizacion-numerar")),
            new("documentos-imprimir-operacion", "Imprimir los documentos de un crédito", Introduccion, CreditoIndex, [CreditosVer],
                VistasOperacion,
                [
                    .. AyudaClientes.HastaElCredito,
                    new(Ancla("operacion"), "Los documentos",
                        "En «Documentos» están los del crédito, como el contrato y el pagaré, cada uno con su estado. «Pendiente de firma» marca los que esperan la firma.",
                        Pantalla: CreditoDetalle),
                    new(Ancla("generar"), "Generar pendientes",
                        "Si falta alguno, «Generar pendientes» lo emite con los datos de ahora. No repite los que ya están.",
                        Opcional: true, Pantalla: CreditoDetalle),
                    new(Ancla("op-imprimir"), "Imprimir",
                        "«Imprimir» abre el documento en otra pestaña, listo para imprimir, y deja anotado que se imprimió. «Ver» lo muestra sin anotar nada. El recorrido termina acá: imprimís vos.",
                        Pantalla: CreditoDetalle)
                ],
                PermisosTarea: [DocumentosReimprimir],
                Requisito: new("un crédito con sus documentos, como el contrato y el pagaré", "venta-credito")),
            new("documentos-firmar", "Registrar la firma de un documento", Introduccion, CreditoIndex, [CreditosVer], VistasOperacion,
                [
                    .. AyudaClientes.HastaElCredito,
                    MasAcciones,
                    new(Ancla("firmar"), "Quién firma",
                        "Elegí quién firma y, si querés, escribí su nombre. Si firma en la pantalla, que dibuje la firma en el recuadro. Después seguí con «Siguiente».",
                        AccionPaso.Completar, Pantalla: CreditoDetalle),
                    new(Ancla("firmar-confirmar"), "Registrar firma",
                        "Tocá «Registrar firma»: queda anotado quién firmó y cuándo. El recorrido termina acá: lo registrás vos.", Pantalla: CreditoDetalle)
                ],
                PermisosTarea: [DocumentosFirmar],
                Requisito: new("un crédito con un documento pendiente de firma", "venta-credito")),
            new("documentos-regenerar", "Regenerar un documento", Introduccion, CreditoIndex, [CreditosVer], VistasOperacion,
                [
                    .. AyudaClientes.HastaElCredito,
                    MasAcciones,
                    new(Ancla("regenerar"), "El motivo",
                        "Escribí por qué se regenera (al menos 5 letras). Si el documento ya está firmado, marcá «Está firmado: confirmo reemplazarlo».",
                        AccionPaso.Completar, Pantalla: CreditoDetalle),
                    new(Ancla("regenerar-confirmar"), "Regenerar",
                        "Tocá «Regenerar» y confirmá: se emite un documento nuevo con la plantilla y los datos de ahora, y este queda como Reemplazado. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: CreditoDetalle)
                ],
                PermisosTarea: [DocumentosGenerar],
                Requisito: new("un crédito con un documento emitido", "venta-credito")),
            new("documentos-cancelar", "Cancelar un documento", Introduccion, CreditoIndex, [CreditosVer], VistasOperacion,
                [
                    .. AyudaClientes.HastaElCredito,
                    MasAcciones,
                    new(Ancla("cancelar"), "El motivo",
                        "Escribí por qué se cancela (al menos 5 letras). Para corregir un dato conviene «Regenerar»: cancelar deja la operación sin ese documento.",
                        AccionPaso.Completar, Pantalla: CreditoDetalle),
                    new(Ancla("cancelar-confirmar"), "Cancelar documento",
                        "Tocá «Cancelar documento» y confirmá: queda sin efecto, no se borra, y se vuelve a emitir con «Generar pendientes». No se deshace. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: CreditoDetalle)
                ],
                PermisosTarea: [DocumentosCancelar],
                Requisito: new("un crédito con un documento emitido", "venta-credito"))
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("documentos-buscar-reimprimir", Clave, "Buscar y reimprimir un documento",
                "Encontrar un documento emitido, mirarlo y volver a imprimirlo.",
                ["documentos", "buscar documento", "reimprimir", "copia", "recibo", "contrato", "pagare", "presupuesto", "pendientes de firma",
                 "anulados", "reemplazado"],
                [DocumentosVer], [DocumentoIndex],
                "~/Views/Ayuda/Guias/Documentos/_BuscarReimprimir.cshtml", "documentos-buscar", [],
                [.. VistasListado, "Helpers/DocumentoGeneradoUi.cs", "Controllers/DocumentoController.cs (Index, Ver, Reimprimir)"],
                OtrosRecorridos: ["documentos-reimprimir"]),
            new("documentos-imprimir-firmar", Clave, "Imprimir y firmar los documentos de una operación",
                "Imprimir los documentos de una venta o un crédito y anotar quién los firmó.",
                ["imprimir", "firmar", "firma", "registrar firma", "contrato", "pagare", "falta firmar", "documentos de la venta",
                 "generar pendientes", "presupuesto", "firma dibujada"],
                [DocumentosVer], [DocumentoIndex, VentaDetalle, CreditoDetalle, CotizacionDetalle, PagarCuota],
                "~/Views/Ayuda/Guias/Documentos/_ImprimirFirmar.cshtml", "documentos-imprimir-operacion", [],
                [Componente, "wwwroot/js/documentos-firma.js", "Controllers/DocumentoController.cs (Firmar, GenerarPendientes, GenerarPresupuesto)"],
                OtrosRecorridos: ["documentos-firmar"]),
            new("documentos-regenerar-cancelar", Clave, "Regenerar o cancelar un documento",
                "Corregir un documento emitido con uno nuevo, o dejarlo sin efecto.",
                ["regenerar", "cancelar documento", "anular documento", "corregir documento", "reemplazado", "error en el contrato", "motivo",
                 "documento firmado"],
                [DocumentosGenerar, DocumentosCancelar], [DocumentoIndex, VentaDetalle, CreditoDetalle, CotizacionDetalle],
                "~/Views/Ayuda/Guias/Documentos/_RegenerarCancelar.cshtml", "documentos-regenerar", [],
                [Componente, "Controllers/DocumentoController.cs (Cancelar, Regenerar)", "Services/Documentos/DocumentoService.cs"],
                OtrosRecorridos: ["documentos-cancelar"])
        ];
    }
}
