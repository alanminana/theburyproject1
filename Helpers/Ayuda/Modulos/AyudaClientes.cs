namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías y recorridos de Clientes: las pestañas Clientes, Créditos, Cobranza y mora y Documentación, más Calidad de datos (que está en
    /// Configuración, pero se abre también desde el listado de clientes). <see cref="CatalogoAyuda"/> los junta con los demás módulos.
    /// Matriz y motivos de cada tarea sin recorrido: <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>.
    /// </summary>
    internal static class AyudaClientes
    {
        public const string Clave = "clientes";

        private static readonly PermisoAyuda ClientesVer = new("clientes", "view");
        private static readonly PermisoAyuda ClientesCrear = new("clientes", "create");
        private static readonly PermisoAyuda ClientesEditar = new("clientes", "update"); // la pantalla dice «edit»: es el mismo permiso (PermissionAliasHelper)
        private static readonly PermisoAyuda ClientesEliminar = new("clientes", "delete");
        private static readonly PermisoAyuda ClientesExportar = new("clientes", "export");
        private static readonly PermisoAyuda ClientesLimites = new("clientes", "managecreditlimits");
        private static readonly PermisoAyuda ClientesBcra = new("clientes", "consultbcra");
        private static readonly PermisoAyuda DocsVer = new("clientes", "viewdocs");
        private static readonly PermisoAyuda DocsSubir = new("clientes", "uploaddocs");
        private static readonly PermisoAyuda DocsVerificar = new("clientes", "verifydocs");
        private static readonly PermisoAyuda DocsRechazar = new("clientes", "rejectdocs");
        private static readonly PermisoAyuda DocsEliminar = new("clientes", "deletedocs");
        private static readonly PermisoAyuda CreditosVer = new("creditos", "view");
        private static readonly PermisoAyuda CreditosAprobar = new("creditos", "approve");
        private static readonly PermisoAyuda CuotasPagar = new("cobranzas", "payinstallment");
        private static readonly PermisoAyuda PunitorioAplicar = new("cobranzas", "applyfine");
        private static readonly PermisoAyuda PunitorioAnular = new("cobranzas", "revertfine");
        private static readonly PermisoAyuda CobranzasMora = new("cobranzas", "viewarrears");
        private static readonly PermisoAyuda MoraVer = new("mora", "view");
        private static readonly PermisoAyuda MoraGestionar = new("mora", "manage");
        private static readonly PermisoAyuda CalidadVer = new("calidaddatos", "view");

        private static readonly PantallaAyuda ClienteIndex = new("Cliente", "Index");
        private static readonly PantallaAyuda ClienteDetails = new("Cliente", "Details");
        private static readonly PantallaAyuda ClienteCreate = new("Cliente", "Create");
        private static readonly PantallaAyuda ClienteEdit = new("Cliente", "Edit");
        private static readonly PantallaAyuda ClienteDelete = new("Cliente", "Delete");
        private static readonly PantallaAyuda CreditoIndex = new("Credito", "Index");
        private static readonly PantallaAyuda CreditoDetails = new("Credito", "Details");
        private static readonly PantallaAyuda CuotasVencidas = new("Credito", "CuotasVencidas");
        private static readonly PantallaAyuda PagarCuota = new("Credito", "PagarCuota");
        private static readonly PantallaAyuda AdelantarCuota = new("Credito", "AdelantarCuota");
        private static readonly PantallaAyuda ConfigurarVenta = new("Credito", "ConfigurarVenta");
        private static readonly PantallaAyuda ContratoPreparar = new("ContratoVentaCredito", "Preparar");
        private static readonly PantallaAyuda MoraIndex = new("Mora", "Index");
        private static readonly PantallaAyuda ClientesMora = new("Mora", "ClientesMora");
        private static readonly PantallaAyuda MoraAlertas = new("Mora", "Alertas");
        private static readonly PantallaAyuda MoraLogs = new("Mora", "Logs");
        private static readonly PantallaAyuda FichaMora = new("Mora", "FichaCliente");
        private static readonly PantallaAyuda DocIndex = new("DocumentoCliente", "Index");
        private static readonly PantallaAyuda DocDetails = new("DocumentoCliente", "Details");
        private static readonly PantallaAyuda DocUpload = new("DocumentoCliente", "Upload");
        private static readonly PantallaAyuda CalidadIndex = new("CalidadDatos", "Index");
        private static readonly PantallaAyuda CalidadCorregir = new("CalidadDatos", "Corregir");
        private static readonly PantallaAyuda CalidadCorreccion = new("CalidadDatos", "Correccion");

        private const string Carpeta = "~/Views/Ayuda/Guias/Clientes/";
        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"clientes-{nombre}\"]";

        public static readonly ModuloAyuda Modulo = new(Clave, "Clientes", "group",
            "Cómo cargar y buscar clientes, revisar su crédito, cobrar cuotas, seguir la mora y cargar su documentación.");

        // Ninguno empieza en una pantalla que necesita saber de qué cliente o crédito se trata: arrancan en el listado de su pestaña.
        // El alta y la modificación usan el panel de modal-form-base.js, que durante un recorrido no se cierra con Esc ni retiene Tab.
        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            new("clientes-alta", "Dar de alta un cliente", Introduccion, ClienteIndex, [ClientesVer],
                ["Views/Cliente/Index_tw.cshtml", "Views/Cliente/_ClienteFormPartial.cshtml", "Views/Cliente/_ClienteFormCampos.cshtml"],
                [
                    new(Ancla("nuevo"), "Nuevo cliente", "Tocá «Nuevo cliente». Se abre un panel que te pide los datos por pasos.", AccionPaso.Tocar),
                    new("#form-tabs", "Los pasos",
                        "Arriba están los pasos del alta, empezando por «Personales». Cada uno muestra si ya está completo."),
                    new("#t-personal", "Los datos personales",
                        "Completá el documento, el apellido y el nombre, que están marcados con asterisco, y lo demás que tengas.", AccionPaso.Completar),
                    new("#cliente-wizard-next", "Seguir",
                        "Tocá «Siguiente» para pasar al paso que sigue: si falta algo, te lo marca. Con «Anterior» volvés. En el último aparece «Crear cliente». El recorrido termina acá: guardás vos.")
                ]),
            new("clientes-modificar", "Modificar los datos de un cliente", Introduccion, ClienteIndex, [ClientesVer],
                ["Views/Cliente/Index_tw.cshtml", "Views/Cliente/_ClientesResultados.cshtml", "Views/Cliente/_ClienteFormPartial.cshtml",
                 "Views/Cliente/_ClienteFormCampos.cshtml"],
                [
                    new(Ancla("editar"), "Editar", "Buscá al cliente y tocá «Editar» en su fila. Se abre un panel con sus datos.", AccionPaso.Tocar),
                    new("#form-tabs", "Las pestañas",
                        "Tocá la pestaña del dato que querés cambiar, por ejemplo «Contacto» para el teléfono. Podés ir y volver entre ellas.",
                        AccionPaso.Completar),
                    new(Ancla("guardar-cambios"), "Guardar",
                        "Cuando termines, tocá «Guardar cambios». El recorrido termina acá: guardás vos.")
                ]),
            new("clientes-pagar-cuota", "Pagar una cuota", Introduccion, CreditoIndex, [CreditosVer],
                ["Views/Credito/Index_tw.cshtml", "Views/Credito/_PanelClientePartial.cshtml", "Views/Credito/Details_tw.cshtml",
                 "Views/Credito/PagarCuota_tw.cshtml"],
                [
                    new("[data-credito-user-toggle]", "Abrí el cliente",
                        "Tocá la tarjeta del cliente para ver sus créditos y seguí con «Siguiente». Si no está a la vista, cerrá el recorrido y buscalo con «Buscar».",
                        AccionPaso.Completar),
                    new("[data-credito-credit-toggle]", "Abrí el crédito",
                        "Tocá el crédito de la cuota para ver sus cuotas.", AccionPaso.Tocar),
                    new(Ancla("credito-detalle"), "El detalle del crédito",
                        "Tocá «Ver detalle del crédito».", AccionPaso.Tocar),
                    new(Ancla("pagar-cuota"), "Pagá la cuota",
                        "Tocá «Pagar cuota»: abre la próxima cuota que se puede cobrar.", AccionPaso.Tocar, Pantalla: CreditoDetails),
                    new(Ancla("pago-datos"), "Los datos del pago",
                        "Escribí cuánto paga el cliente (puede ser una parte; «Pagar total» pone el total cobrable) y elegí cómo paga.",
                        AccionPaso.Completar, Pantalla: PagarCuota),
                    new(Ancla("pago-vista-previa"), "La vista previa",
                        "Antes de confirmar, revisá cuánto va al punitorio y al capital, el recargo del medio de pago y cómo queda la cuota.",
                        Pantalla: PagarCuota),
                    new("[data-pago-confirmar]", "Confirmar",
                        "Cuando esté todo, tocá «Confirmar pago». Hace falta una caja abierta y el pago entra en ella. El recorrido termina acá: confirmás vos.",
                        Pantalla: PagarCuota)
                ]),
            new("clientes-mora-promesa", "Registrar una promesa de pago", Introduccion, ClientesMora, [CobranzasMora, MoraVer],
                ["Views/Mora/ClientesMora.cshtml", "Views/Mora/FichaCliente.cshtml"],
                [
                    new("[data-mora-accion=\"ver-ficha\"]", "Abrí la ficha",
                        "Tocá «Ver ficha» en el cliente con el que hablaste.", AccionPaso.Tocar),
                    new("[data-mora-gestion=\"promesa\"]", "Registrar promesa",
                        "En «Registrar gestión», abrí «Registrar promesa» y seguí con «Siguiente». Si hay más de una alerta, elegí la que corresponde.",
                        AccionPaso.Completar, Pantalla: FichaMora),
                    new("#pr-fecha", "Fecha prometida", "Elegí el día en que el cliente prometió pagar.", AccionPaso.Completar, Pantalla: FichaMora),
                    new("#pr-monto", "Monto prometido", "Escribí cuánto prometió. Viene propuesto el total de la deuda.",
                        AccionPaso.Completar, Pantalla: FichaMora),
                    new("#pr-obs", "Observaciones", "Contá lo que acordaron. Son obligatorias.", AccionPaso.Completar, Pantalla: FichaMora),
                    new(Ancla("promesa-guardar"), "Guardar",
                        "Cuando esté todo, tocá «Guardar promesa». El recorrido termina acá: guardás vos.", Pantalla: FichaMora)
                ]),
            new("clientes-documentos-subir", "Subir un documento", Introduccion, DocIndex, [DocsVer],
                ["Views/DocumentoCliente/Index_tw.cshtml"],
                [
                    // La ventana es un <dialog> (showModal): Driver.js dibuja el globo dentro de su capa superior.
                    new("[data-documento-open-upload]", "Abrí la carga", "Tocá «Subir documento».", AccionPaso.Tocar),
                    new("#modal-upload-clienteId", "Cliente", "Elegí el cliente.", AccionPaso.Completar),
                    new("#modal-upload-tipoDocumento", "Tipo de documento", "Elegí qué documento es.", AccionPaso.Completar),
                    new("#modal-dropZone", "Archivo",
                        "Tocá el recuadro y elegí el archivo, o arrastralo. PDF, JPG o PNG, de hasta 5 MB.", AccionPaso.Completar),
                    new("#modal-upload-fecha-vencimiento", "Vencimiento",
                        "Si el documento vence, poné la fecha. Si no vence, dejalo vacío.", AccionPaso.Completar),
                    new("#btn-submit-upload-modal", "Subir",
                        "Cuando esté todo, tocá «Subir documento». Queda pendiente hasta que alguien lo verifique. El recorrido termina acá: subís vos.")
                ])
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("clientes-alta", Clave, "Dar de alta un cliente",
                "Cargar a una persona nueva, paso por paso, para venderle o darle crédito.",
                ["nuevo cliente", "alta", "cargar cliente", "crear cliente", "registrar cliente", "dni", "cuil", "cuit", "conyuge", "domicilio", "telefono"],
                [ClientesCrear], [ClienteIndex, ClienteCreate],
                Carpeta + "_AltaCliente.cshtml", "clientes-alta", [],
                ["Views/Cliente/Index_tw.cshtml", "Views/Cliente/_ClienteFormPartial.cshtml", "Views/Cliente/_ClienteFormCampos.cshtml",
                 "wwwroot/js/cliente-modal.js", "Controllers/ClienteController.cs (CreateAjax)", "Services/ClienteService.cs"]),
            new("clientes-buscar-ficha", Clave, "Buscar un cliente y leer su ficha",
                "Encontrar a un cliente y ver su crédito, su documentación y sus datos.",
                ["buscar cliente", "ficha", "ficha del cliente", "inactivos", "posible duplicado", "area pendiente", "aptitud", "imprimir ficha"],
                [ClientesVer], [ClienteIndex, ClienteDetails],
                Carpeta + "_BuscarYFicha.cshtml", null, [],
                ["Views/Cliente/Index_tw.cshtml", "Views/Cliente/_ClientesResultados.cshtml", "Views/Cliente/Details_tw.cshtml",
                 "wwwroot/js/cliente-index.js", "wwwroot/js/cliente-details.js"]),
            new("clientes-modificar", Clave, "Modificar los datos de un cliente",
                "Corregir o completar los datos personales, de contacto o laborales de un cliente.",
                ["editar cliente", "modificar cliente", "cambiar datos", "corregir cliente", "cliente activo", "desactivar cliente"],
                [ClientesEditar], [ClienteIndex, ClienteDetails, ClienteEdit],
                Carpeta + "_ModificarCliente.cshtml", "clientes-modificar", [],
                ["Views/Cliente/Edit_tw.cshtml", "Views/Cliente/_ClienteFormPartial.cshtml", "Views/Cliente/_ClienteFormCampos.cshtml",
                 "Controllers/ClienteController.cs (Edit, EditAjax)", "Services/ClienteService.cs"]),
            new("clientes-revisar-credito", Clave, "Revisar el crédito de un cliente",
                "Ver si puede comprar a crédito y actualizar la aptitud, el BCRA, el puntaje y el garante.",
                ["aptitud", "apto", "no apto", "cupo", "limite de credito", "bcra", "puntaje", "scoring", "puntaje manual", "limites por puntaje",
                 "garante", "recalcular"],
                [ClientesEditar, ClientesLimites, ClientesBcra], [ClienteDetails, ClienteIndex],
                Carpeta + "_RevisarCredito.cshtml", null, [],
                ["Views/Cliente/Details_tw.cshtml", "Views/Cliente/_LimitesPorPuntajeModal_tw.cshtml", "wwwroot/js/cliente-details.js",
                 "wwwroot/js/cliente-garante.js", "Controllers/ClienteController.cs"]),
            new("clientes-referencias", Clave, "Cargar las referencias de un cliente",
                "Anotar a quienes conocen al cliente y registrar si se las pudo verificar.",
                ["referencias", "referencia personal", "referencia laboral", "referencia comercial", "verificar referencia", "verificada"],
                [ClientesEditar], [ClienteDetails],
                Carpeta + "_Referencias.cshtml", null, [],
                ["Views/Cliente/Details_tw.cshtml", "Views/ClienteReferencia/_ClienteReferenciasLista.cshtml", "wwwroot/js/cliente-referencias.js"]),
            new("clientes-datos-contrato", Clave, "Completar los datos del cliente para el contrato",
                "Cargar los datos que le faltan al cliente para el contrato de un crédito personal.",
                ["contrato", "datos faltantes", "completar datos", "credito personal", "datos contractuales"],
                [ClientesEditar], [ConfigurarVenta, ContratoPreparar, ClienteEdit],
                Carpeta + "_DatosContrato.cshtml", null, [],
                ["Views/Shared/_CompletarDatosClienteModal.cshtml", "wwwroot/js/cliente-datos-contractuales.js",
                 "Views/Credito/ConfigurarVenta_tw.cshtml", "Views/ContratoVentaCredito/Preparar.cshtml"]),
            new("clientes-marcados", Clave, "Actuar sobre varios clientes marcados",
                "Exportar, desactivar, reactivar o dar de baja a varios clientes juntos.",
                ["marcar", "varios clientes", "seleccionar clientes", "desactivar", "reactivar", "exportar marcados", "baja masiva"],
                [ClientesExportar, ClientesEditar, ClientesEliminar], [ClienteIndex],
                Carpeta + "_ClientesMarcados.cshtml", null, [],
                ["Views/Cliente/Index_tw.cshtml", "Views/Cliente/_ClientesResultados.cshtml", "wwwroot/js/cliente-index.js",
                 "Controllers/ClienteController.cs (CambiarActividadMarcados, EliminarMarcados)"]),
            new("clientes-baja", Clave, "Dar de baja un cliente",
                "Sacar de la lista a un cliente que no se usa más. No se puede deshacer.",
                ["baja", "dar de baja", "eliminar cliente", "borrar cliente", "cliente duplicado"],
                [ClientesEliminar], [ClienteIndex, ClienteDetails, ClienteDelete],
                Carpeta + "_BajaCliente.cshtml", null, [],
                ["Views/Cliente/Delete_tw.cshtml", "Views/Cliente/Details_tw.cshtml", "Controllers/ClienteController.cs (Delete)",
                 "Services/ClienteService.cs (H-24)"]),
            new("clientes-creditos-consultar", Clave, "Consultar la cartera de créditos",
                "Ver los créditos de los clientes, cuánto deben y qué cuotas están vencidas.",
                ["creditos", "cartera", "cuotas", "cuotas vencidas", "en mora", "saldo pendiente", "plan de cuotas", "detalle del credito"],
                [CreditosVer], [CreditoIndex, CreditoDetails, CuotasVencidas],
                Carpeta + "_ConsultarCreditos.cshtml", null, [],
                ["Views/Credito/Index_tw.cshtml", "Views/Credito/_PanelClientePartial.cshtml", "Views/Credito/Details_tw.cshtml",
                 "wwwroot/js/credito-index.js"]),
            new("clientes-pagar-cuota", Clave, "Pagar o adelantar cuotas",
                "Cobrar una cuota de un crédito, entera o en parte, varias juntas, o adelantar la última.",
                ["pagar cuota", "cobrar cuota", "pago parcial", "pagar total", "adelantar", "adelanto", "cuota vencida", "medio de pago",
                 "varias cuotas", "cobranza"],
                [CuotasPagar], [CreditoIndex, CreditoDetails, PagarCuota, AdelantarCuota, CuotasVencidas],
                Carpeta + "_PagarCuota.cshtml", "clientes-pagar-cuota", [],
                ["Views/Credito/PagarCuota_tw.cshtml", "wwwroot/js/credito-pagar-cuota.js", "Views/Credito/AdelantarCuota_tw.cshtml",
                 "Views/Credito/_PanelClientePartial.cshtml", "Controllers/CreditoController.cs (PagarCuota, AdelantarCuota, RegistrarPagoMultiple)",
                 "Services/CreditoService.cs"]),
            new("clientes-punitorio", Clave, "Aplicar o anular un punitorio",
                "Ver el recargo por atraso de una cuota y aplicarlo o anularlo.",
                ["punitorio", "recargo por atraso", "interes por mora", "aplicar punitorio", "anular punitorio"],
                [PunitorioAplicar, PunitorioAnular], [CreditoDetails],
                Carpeta + "_Punitorio.cshtml", null, [],
                ["Views/Credito/_PunitorioCuotaDetallePartial.cshtml", "wwwroot/js/credito-details.js",
                 "Controllers/CreditoController.cs (AplicarPunitorioCuota, AnularPunitorioCuota)"]),
            new("clientes-aprobar-cancelar-credito", Clave, "Aprobar, rechazar o cancelar un crédito",
                "Decidir sobre un crédito que quedó pendiente o cancelar uno vigente. Cancelar no se deshace.",
                ["aprobar credito", "rechazar credito", "cancelar credito", "solicitado", "anular cuotas"],
                [CreditosAprobar], [CreditoDetails],
                Carpeta + "_AprobarCancelarCredito.cshtml", null, [],
                ["Views/Credito/Details_tw.cshtml", "Controllers/CreditoController.cs (Aprobar, Rechazar, Cancelar)"]),
            new("clientes-mora-seguir", Clave, "Seguir la cobranza y la mora",
                "Ver qué clientes deben cuotas vencidas, las alertas y el proceso de mora.",
                ["mora", "cobranza", "morosos", "deudores", "alertas de mora", "clientes en mora", "proceso de mora", "registro de procesos"],
                [MoraVer], [MoraIndex, ClientesMora, MoraAlertas, MoraLogs],
                Carpeta + "_SeguirMora.cshtml", null, [],
                ["Views/Mora/Index.cshtml", "Views/Mora/ClientesMora.cshtml", "Views/Mora/Alertas.cshtml", "Views/Mora/Logs.cshtml",
                 "Helpers/NavegacionModulos.cs"]),
            new("clientes-mora-gestionar", Clave, "Gestionar a un cliente en mora",
                "Anotar los llamados, las promesas de pago y los acuerdos con un cliente que debe cuotas.",
                ["gestion de mora", "llamado", "contacto", "promesa de pago", "acuerdo de pago", "refinanciar", "incumplido", "ficha de mora"],
                [MoraGestionar], [ClientesMora, FichaMora],
                Carpeta + "_GestionarMora.cshtml", "clientes-mora-promesa", [],
                ["Views/Mora/FichaCliente.cshtml",
                 "Controllers/MoraController.cs (RegistrarContacto, RegistrarPromesa, CrearAcuerdo, CambiarEstadoAcuerdo, RegistrarPagoAcuerdo)"]),
            new("clientes-documentos-buscar", Clave, "Buscar y revisar documentos de clientes",
                "Ver qué documentos tiene cada cliente, cuáles faltan verificar y cuáles vencieron.",
                ["documentacion", "documentos", "legajo", "dni", "recibo de sueldo", "pendientes", "vencidos", "descargar documento"],
                [DocsVer], [DocIndex, DocDetails, ClienteDetails],
                Carpeta + "_BuscarDocumentos.cshtml", null, [],
                ["Views/DocumentoCliente/Index_tw.cshtml", "Views/DocumentoCliente/_DocumentoFila.cshtml", "Views/DocumentoCliente/Details_tw.cshtml"]),
            new("clientes-documentos-subir", Clave, "Subir, verificar o rechazar un documento",
                "Cargar un documento del cliente y dejar asentado si está bien.",
                ["subir documento", "cargar documento", "adjuntar", "verificar documento", "rechazar documento", "reemplazar", "eliminar documento",
                 "vencimiento"],
                [DocsSubir, DocsVerificar, DocsRechazar, DocsEliminar], [DocIndex, DocDetails, DocUpload, ClienteDetails],
                Carpeta + "_SubirDocumento.cshtml", "clientes-documentos-subir", [],
                ["Views/DocumentoCliente/Index_tw.cshtml", "wwwroot/js/documento-upload-modal.js", "Views/DocumentoCliente/_DocumentoFila.cshtml",
                 "Views/Cliente/Details_tw.cshtml", "Controllers/DocumentoClienteController.cs", "ViewModels/DocumentoClienteViewModel.cs"]),
            new("clientes-calidad-datos", Clave, "Revisar y corregir la calidad de los datos",
                "Encontrar los registros con datos que faltan o están mal escritos y completarlos, uno por uno o con una planilla.",
                ["calidad de datos", "datos incompletos", "por completar", "faltan datos", "corregir con planilla", "localidades", "lista oficial",
                 "revisar todo"],
                [CalidadVer], [CalidadIndex, CalidadCorregir, CalidadCorreccion, ClienteIndex],
                Carpeta + "_CalidadDatos.cshtml", null, [],
                ["Views/CalidadDatos/Index.cshtml", "Views/CalidadDatos/_CalidadResultados.cshtml", "Views/CalidadDatos/Corregir.cshtml",
                 "Views/CalidadDatos/Correccion.cshtml", "Controllers/CalidadDatosController.cs", "Helpers/NavegacionConfiguracion.cs"])
        ];
    }
}
